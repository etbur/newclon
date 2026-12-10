using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using MySqlConnector;
using Dapper;

namespace CleaningManagmentSystem.Pages.Dashboard.OutsourceDashboard
{
    public class OutsourceIndexModel : PageModel
    {
        private readonly string _cs;
        public string  UserName         { get; set; } = "";
        public string? CompanyName      { get; set; }
        public int     CompanyId        { get; set; }
        public int     TotalReceipts    { get; set; }
        public int     ApprovedReceipts { get; set; }
        public int     BilledReceipts   { get; set; }
        public decimal TotalAmount      { get; set; }
        public int     LinkedDriversCount { get; set; }
        public List<dynamic> RecentReceipts { get; set; } = new();
        public List<dynamic> CompanyDrivers { get; set; } = new();
        public List<dynamic> RecentTrips    { get; set; } = new();

        public OutsourceIndexModel(IConfiguration cfg) => _cs = cfg.GetConnectionString("DefaultConnection") ?? "";

        public IActionResult OnGet()
        {
            var userName = HttpContext.Session.GetString("UserName");
            var userRole = (HttpContext.Session.GetString("UserRole") ?? "").ToLower();
            var userId   = HttpContext.Session.GetInt32("UserId") ?? 0;
            if (string.IsNullOrEmpty(userName) || (userRole != "outsource" && userRole != "manager" && userRole != "superadmin" && userRole != "devadmin"))
                return RedirectToPage("/Login");
            UserName = userName;
            Load(userId);
            return Page();
        }

        private void Load(int userId)
        {
            try
            {
                using var db = new MySqlConnection(_cs);
                var userEmail = HttpContext.Session.GetString("UserEmail") ?? "";
                var uName     = HttpContext.Session.GetString("UserName") ?? "";
                var sessionCoId = HttpContext.Session.GetInt32("OutsourceCompanyId") ?? 0;

                dynamic? co = null;
                if (sessionCoId > 0)
                {
                    co = db.QueryFirstOrDefault<dynamic>(
                        "SELECT id, company_name FROM outsource_companies WHERE id=@Id AND (status != 'Inactive' OR status IS NULL)",
                        new { Id = sessionCoId });
                }

                if (co == null && userId > 0)
                {
                    var userCoId = db.ExecuteScalar<int?>("SELECT outsource_company_id FROM users WHERE id=@uid", new { uid = userId });
                    if (userCoId.HasValue && userCoId.Value > 0)
                    {
                        co = db.QueryFirstOrDefault<dynamic>(
                            "SELECT id, company_name FROM outsource_companies WHERE id=@Id AND (status != 'Inactive' OR status IS NULL)",
                            new { Id = userCoId.Value });
                    }
                }

                if (co == null && userId > 0)
                {
                    co = db.QueryFirstOrDefault<dynamic>(
                        "SELECT id, company_name FROM outsource_companies WHERE user_id=@uid AND (status != 'Inactive' OR status IS NULL)",
                        new { uid = userId });
                }

                if (co == null && !string.IsNullOrEmpty(userEmail))
                {
                    co = db.QueryFirstOrDefault<dynamic>(
                        "SELECT id, company_name FROM outsource_companies WHERE email=@Email AND (status != 'Inactive' OR status IS NULL)",
                        new { Email = userEmail });
                }

                if (co == null && !string.IsNullOrEmpty(uName))
                {
                    co = db.QueryFirstOrDefault<dynamic>(
                        "SELECT id, company_name FROM outsource_companies WHERE company_name LIKE @n AND (status != 'Inactive' OR status IS NULL) LIMIT 1",
                        new { n = $"%{uName}%" });
                }
                if (co == null)
                {
                    co = db.QueryFirstOrDefault<dynamic>(
                        "SELECT id, company_name FROM outsource_companies WHERE (status != 'Inactive' OR status IS NULL) ORDER BY id ASC LIMIT 1");
                }
                if (co == null) return;
                CompanyId   = (int)co.id;
                CompanyName = (string)co.company_name;

                var driverFilter = @"(r.company_id = @cid 
                    OR r.driver_id IN (SELECT u.id FROM users u WHERE u.outsource_company_id = @cid)
                    OR r.driver_name IN (SELECT u.name FROM users u WHERE u.outsource_company_id = @cid)
                    OR r.plate_number IN (SELECT v.plate_number FROM vehicles v JOIN users u ON (v.driver_user_id = u.id OR v.driver_id = u.id) WHERE u.outsource_company_id = @cid))";

                var stats = db.QueryFirstOrDefault<dynamic>(
                    $@"SELECT COUNT(*) AS total,
                        SUM(CASE WHEN r.status='Approved' THEN 1 ELSE 0 END) AS approved,
                        SUM(CASE WHEN r.status IN ('Billed','Paid') THEN 1 ELSE 0 END) AS billed,
                        SUM(COALESCE(r.kilogram * r.price, 0)) AS totalAmt
                      FROM outsource_receipts r WHERE {driverFilter}",
                    new { cid = CompanyId });
                if (stats != null)
                {
                    TotalReceipts    = (int)(stats.total    ?? 0);
                    ApprovedReceipts = (int)(stats.approved ?? 0);
                    BilledReceipts   = (int)(stats.billed   ?? 0);
                    TotalAmount      = (decimal)(stats.totalAmt ?? 0m);
                }

                LinkedDriversCount = db.ExecuteScalar<int>(
                    "SELECT COUNT(*) FROM users WHERE outsource_company_id = @cid AND is_active = 1",
                    new { cid = CompanyId });

                RecentReceipts = db.Query<dynamic>(
                    $@"SELECT r.id,
                             COALESCE(r.receipt_number, CONCAT('RCP-', LPAD(r.id, 5, '0'))) AS receipt_number,
                             r.receipt_date, r.wereda_name, r.driver_name, r.plate_number,
                             r.kilogram, ROUND(COALESCE(r.kilogram * r.price, 0), 2) AS total_amount, r.status
                      FROM outsource_receipts r WHERE {driverFilter}
                      ORDER BY r.receipt_date DESC, r.id DESC LIMIT 10",
                    new { cid = CompanyId }).ToList();

                CompanyDrivers = db.Query<dynamic>(@"
                    SELECT u.id, u.name, u.email, u.phone, u.is_active,
                           v.plate_number, v.vehicle_type
                    FROM users u
                    LEFT JOIN vehicles v ON (v.driver_user_id = u.id OR v.driver_id = u.id)
                    WHERE u.outsource_company_id = @cid
                    ORDER BY u.name ASC LIMIT 5",
                    new { cid = CompanyId }).ToList();

                RecentTrips = db.Query<dynamic>(@"
                    SELECT tr.request_number, tr.driver_name, tr.vehicle_plate,
                           tr.pickup_location, tr.destination,
                           COALESCE(tr.actual_kilogram, 0) AS actual_kilogram,
                           COALESCE(tr.transport_cost, 0) AS transport_cost,
                           tr.status, tr.created_at
                    FROM transport_requests tr
                    WHERE tr.driver_user_id IN (SELECT id FROM users WHERE outsource_company_id = @cid)
                       OR tr.driver_name IN (SELECT name FROM users WHERE outsource_company_id = @cid)
                    ORDER BY tr.created_at DESC
                    LIMIT 15",
                    new { cid = CompanyId }).ToList();
            }
            catch (Exception ex) { Console.WriteLine($"[OutsourceIndex] {ex.Message}"); }
        }
    }
}
