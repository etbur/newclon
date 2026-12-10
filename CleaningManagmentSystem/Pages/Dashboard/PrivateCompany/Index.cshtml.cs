using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using MySqlConnector;
using Dapper;

namespace CleaningManagmentSystem.Pages.Dashboard.PrivateCompany
{
    public class PrivateCompanyIndexModel : PageModel
    {
        private readonly string _cs;

        public string  UserName        { get; set; } = "";
        public string? CompanyName     { get; set; }
        public int     CompanyId       { get; set; }
        public int     TotalReceipts   { get; set; }
        public int     ApprovedReceipts{ get; set; }
        public int     BilledReceipts  { get; set; }
        public decimal TotalAmount     { get; set; }
        public int     LinkedDriversCount { get; set; }
        public List<dynamic> RecentReceipts { get; set; } = new();
        public List<dynamic> CompanyDrivers { get; set; } = new();
        public List<dynamic> RecentTrips    { get; set; } = new();

        public PrivateCompanyIndexModel(IConfiguration cfg)
            => _cs = cfg.GetConnectionString("DefaultConnection") ?? "";

        public IActionResult OnGet()
        {
            var userName = HttpContext.Session.GetString("UserName");
            var userRole = (HttpContext.Session.GetString("UserRole") ?? "").ToLower();
            var userId   = HttpContext.Session.GetInt32("UserId") ?? 0;

            if (string.IsNullOrEmpty(userName) || userRole != "privatecompanyrep")
                return RedirectToPage("/Login");

            UserName = userName;
            LoadData(userId);
            return Page();
        }

        private void LoadData(int userId)
        {
            try
            {
                using var db = new MySqlConnection(_cs);

                // Find the company linked to this user
                var company = db.QueryFirstOrDefault<dynamic>(
                    @"SELECT id, company_name FROM private_cleaning_companies
                      WHERE (rep_user_id=@uid OR id = (SELECT private_company_id FROM users WHERE id=@uid LIMIT 1))
                        AND is_active=1
                      LIMIT 1",
                    new { uid = userId });

                if (company == null) return;

                CompanyId   = (int)company.id;
                CompanyName = (string)company.company_name;

                // Stats
                var stats = db.QueryFirstOrDefault<dynamic>(
                    @"SELECT
                        COUNT(*) AS total,
                        SUM(CASE WHEN status='Approved' THEN 1 ELSE 0 END) AS approved,
                        SUM(CASE WHEN status IN ('Billed','Paid') THEN 1 ELSE 0 END) AS billed,
                        SUM(COALESCE(total_amount, kilogram*price, 0)) AS totalAmt
                      FROM private_company_receipts
                      WHERE company_id=@cid",
                    new { cid = CompanyId });

                if (stats != null)
                {
                    TotalReceipts    = (int)(stats.total    ?? 0);
                    ApprovedReceipts = (int)(stats.approved ?? 0);
                    BilledReceipts   = (int)(stats.billed   ?? 0);
                    TotalAmount      = (decimal)(stats.totalAmt ?? 0m);
                }

                // Recent 10 receipts
                RecentReceipts = db.Query<dynamic>(
                    @"SELECT receipt_number, receipt_date, wereda_name, plate_number,
                             kilogram, COALESCE(total_amount, kilogram*price, 0) AS total_amount, status
                      FROM private_company_receipts
                      WHERE company_id=@cid
                      ORDER BY receipt_date DESC, id DESC
                      LIMIT 10",
                    new { cid = CompanyId }).ToList();

                CompanyDrivers = db.Query<dynamic>(@"
                    SELECT u.id, u.name, u.email, u.phone, u.is_active,
                           v.plate_number, v.vehicle_type
                    FROM users u
                    LEFT JOIN vehicles v ON (v.driver_user_id = u.id OR v.driver_id = u.id)
                    WHERE u.private_company_id = @cid
                      AND LOWER(TRIM(u.role)) IN ('private_driver', 'privatedriver', 'private driver', 'driver', 'cleaner')
                    ORDER BY u.name ASC",
                    new { cid = CompanyId }).ToList();
                LinkedDriversCount = CompanyDrivers.Count;

                RecentTrips = db.Query<dynamic>(@"
                    SELECT tr.request_number, tr.driver_name, tr.vehicle_plate,
                           tr.pickup_location, tr.destination,
                           COALESCE(tr.actual_kilogram, 0) AS actual_kilogram,
                           COALESCE(tr.transport_cost, 0) AS transport_cost,
                           tr.status, tr.created_at
                    FROM transport_requests tr
                    WHERE tr.driver_user_id IN (SELECT id FROM users WHERE private_company_id = @cid)
                       OR tr.driver_user_id = @uid
                    ORDER BY tr.created_at DESC
                    LIMIT 15",
                    new { cid = CompanyId, uid = userId }).ToList();
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[PrivateCompany.Index] {ex.Message}");
            }
        }
    }
}
