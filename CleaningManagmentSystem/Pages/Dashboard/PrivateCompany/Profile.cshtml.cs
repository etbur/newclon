using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using MySqlConnector;
using Dapper;

namespace CleaningManagmentSystem.Pages.Dashboard.PrivateCompany
{
    public class PrivateCompanyProfileModel : PageModel
    {
        private readonly string _cs;
        public dynamic? Company { get; set; }

        public PrivateCompanyProfileModel(IConfiguration cfg)
            => _cs = cfg.GetConnectionString("DefaultConnection") ?? "";

        public IActionResult OnGet()
        {
            var userName = HttpContext.Session.GetString("UserName");
            var userRole = (HttpContext.Session.GetString("UserRole") ?? "").ToLower();
            var userId   = HttpContext.Session.GetInt32("UserId") ?? 0;

            if (string.IsNullOrEmpty(userName) || userRole != "privatecompanyrep")
                return RedirectToPage("/Login");

            try
            {
                using var db = new MySqlConnection(_cs);
                Company = db.QueryFirstOrDefault<dynamic>(
                    @"SELECT company_name, contact_person, phone, email,
                             license_number, status, services_offered, address
                      FROM private_cleaning_companies
                      WHERE rep_user_id=@uid AND is_active=1",
                    new { uid = userId });
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[PrivateCompany.Profile] {ex.Message}");
            }
            return Page();
        }
    }
}
