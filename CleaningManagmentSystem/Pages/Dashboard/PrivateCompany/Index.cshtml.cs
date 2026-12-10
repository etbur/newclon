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
        public List<dynamic> RecentReceipts { get; set; } = new();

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
                    "SELECT id, company_name FROM private_cleaning_companies WHERE rep_user_id=@uid AND is_active=1",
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
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[PrivateCompany.Index] {ex.Message}");
            }
        }
    }
}
