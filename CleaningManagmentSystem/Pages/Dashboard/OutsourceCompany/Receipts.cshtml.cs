using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using MySqlConnector;
using Dapper;

namespace CleaningManagmentSystem.Pages.Dashboard.OutsourceDashboard
{
    public class OutsourceReceiptsModel : PageModel
    {
        private readonly string _cs;
        public string? CompanyName  { get; set; }
        public int     CompanyId    { get; set; }
        public string  FilterStatus { get; set; } = "";
        public string  FilterFrom   { get; set; } = "";
        public string  FilterTo     { get; set; } = "";
        public List<dynamic> Receipts { get; set; } = new();

        public OutsourceReceiptsModel(IConfiguration cfg) => _cs = cfg.GetConnectionString("DefaultConnection") ?? "";

        public IActionResult OnGet([FromQuery] string? status, [FromQuery] string? from, [FromQuery] string? to)
        {
            var userName = HttpContext.Session.GetString("UserName");
            var userRole = (HttpContext.Session.GetString("UserRole") ?? "").ToLower();
            var userId   = HttpContext.Session.GetInt32("UserId") ?? 0;
            if (string.IsNullOrEmpty(userName) || (userRole != "outsource" && userRole != "manager" && userRole != "superadmin" && userRole != "devadmin"))
                return RedirectToPage("/Login");

            FilterStatus = status ?? "";
            FilterFrom   = from   ?? "";
            FilterTo     = to     ?? "";
            Load(userId);
            return Page();
        }

        private void Load(int userId)
        {
            try
            {
                using var db = new MySqlConnection(_cs);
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

                if (co == null)
                {
                    var userEmail = HttpContext.Session.GetString("UserEmail") ?? "";
                    if (!string.IsNullOrEmpty(userEmail))
                    {
                        co = db.QueryFirstOrDefault<dynamic>(
                            "SELECT id, company_name FROM outsource_companies WHERE email=@Email AND (status != 'Inactive' OR status IS NULL)",
                            new { Email = userEmail });
                    }
                }

                if (co == null)
                {
                    var uName = HttpContext.Session.GetString("UserName") ?? "";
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

                var conds = new List<string> {
                    @"(r.company_id = @cid 
                       OR r.driver_id IN (SELECT u.id FROM users u WHERE u.outsource_company_id = @cid)
                       OR r.driver_name IN (SELECT u.name FROM users u WHERE u.outsource_company_id = @cid)
                       OR r.plate_number IN (SELECT v.plate_number FROM vehicles v JOIN users u ON (v.driver_user_id = u.id OR v.driver_id = u.id) WHERE u.outsource_company_id = @cid))"
                };
                var p = new DynamicParameters();
                p.Add("cid", CompanyId);
                if (!string.IsNullOrEmpty(FilterStatus)) { conds.Add("r.status=@st"); p.Add("st", FilterStatus); }
                if (!string.IsNullOrEmpty(FilterFrom))   { conds.Add("r.receipt_date>=@fd"); p.Add("fd", FilterFrom); }
                if (!string.IsNullOrEmpty(FilterTo))     { conds.Add("r.receipt_date<=@td"); p.Add("td", FilterTo); }

                Receipts = db.Query<dynamic>($@"
                    SELECT r.id,
                           COALESCE(r.receipt_number, CONCAT('RCP-', LPAD(r.id, 5, '0'))) AS receipt_number,
                           r.receipt_date, r.receipt_time,
                           r.wereda_name, r.driver_name, r.plate_number,
                           r.kilogram, r.price,
                           ROUND(COALESCE(r.kilogram * r.price, 0), 2) AS total_amount,
                           r.status
                    FROM outsource_receipts r
                    WHERE {string.Join(" AND ", conds)}
                    ORDER BY r.receipt_date DESC, r.id DESC", p).ToList();
            }
            catch (Exception ex) { Console.WriteLine($"[OutsourceReceipts] {ex.Message}"); }
        }
    }
}
