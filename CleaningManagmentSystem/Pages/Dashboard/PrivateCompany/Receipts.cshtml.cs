using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using MySqlConnector;
using Dapper;

namespace CleaningManagmentSystem.Pages.Dashboard.PrivateCompany
{
    public class PrivateCompanyReceiptsModel : PageModel
    {
        private readonly string _cs;

        public string? CompanyName  { get; set; }
        public int     CompanyId    { get; set; }
        public string  FilterStatus { get; set; } = "";
        public string  FilterFrom   { get; set; } = "";
        public string  FilterTo     { get; set; } = "";
        public List<dynamic> Receipts { get; set; } = new();

        public PrivateCompanyReceiptsModel(IConfiguration cfg)
            => _cs = cfg.GetConnectionString("DefaultConnection") ?? "";

        public IActionResult OnGet([FromQuery] string? status, [FromQuery] string? from, [FromQuery] string? to)
        {
            var userName = HttpContext.Session.GetString("UserName");
            var userRole = (HttpContext.Session.GetString("UserRole") ?? "").ToLower();
            var userId   = HttpContext.Session.GetInt32("UserId") ?? 0;

            if (string.IsNullOrEmpty(userName) || userRole != "privatecompanyrep")
                return RedirectToPage("/Login");

            FilterStatus = status ?? "";
            FilterFrom   = from   ?? "";
            FilterTo     = to     ?? "";

            LoadData(userId);
            return Page();
        }

        private void LoadData(int userId)
        {
            try
            {
                using var db = new MySqlConnection(_cs);

                var company = db.QueryFirstOrDefault<dynamic>(
                    "SELECT id, company_name FROM private_cleaning_companies WHERE rep_user_id=@uid AND is_active=1",
                    new { uid = userId });

                if (company == null) return;

                CompanyId   = (int)company.id;
                CompanyName = (string)company.company_name;

                var conditions = new List<string> { "company_id=@cid" };
                var p = new DynamicParameters();
                p.Add("cid", CompanyId);

                if (!string.IsNullOrEmpty(FilterStatus))
                { conditions.Add("status=@st"); p.Add("st", FilterStatus); }

                if (!string.IsNullOrEmpty(FilterFrom))
                { conditions.Add("receipt_date >= @fd"); p.Add("fd", FilterFrom); }

                if (!string.IsNullOrEmpty(FilterTo))
                { conditions.Add("receipt_date <= @td"); p.Add("td", FilterTo); }

                var where = "WHERE " + string.Join(" AND ", conditions);

                Receipts = db.Query<dynamic>($@"
                    SELECT receipt_number, receipt_date, receipt_time,
                           wereda_name, driver_name, plate_number,
                           kilogram, price,
                           COALESCE(total_amount, kilogram*price, 0) AS total_amount,
                           status
                    FROM private_company_receipts
                    {where}
                    ORDER BY receipt_date DESC, id DESC", p).ToList();
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[PrivateCompany.Receipts] {ex.Message}");
            }
        }
    }
}
