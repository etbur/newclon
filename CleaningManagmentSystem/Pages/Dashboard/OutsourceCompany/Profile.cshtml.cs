using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using MySqlConnector;
using Dapper;

namespace CleaningManagmentSystem.Pages.Dashboard.OutsourceDashboard
{
    public class OutsourceProfileModel : PageModel
    {
        private readonly string _cs;
        public dynamic? Company { get; set; }

        public OutsourceProfileModel(IConfiguration cfg)
            => _cs = cfg.GetConnectionString("DefaultConnection") ?? "";

        public IActionResult OnGet()
        {
            var userName = HttpContext.Session.GetString("UserName");
            var userRole = (HttpContext.Session.GetString("UserRole") ?? "").ToLower();
            var userId   = HttpContext.Session.GetInt32("UserId") ?? 0;
            if (string.IsNullOrEmpty(userName) || (userRole != "outsource" && userRole != "manager" && userRole != "superadmin" && userRole != "devadmin"))
                return RedirectToPage("/Login");
            try
            {
                using var db = new MySqlConnection(_cs);
                var userEmail = HttpContext.Session.GetString("UserEmail") ?? "";
                var sessionCoId = HttpContext.Session.GetInt32("OutsourceCompanyId") ?? 0;
                
                if (sessionCoId > 0)
                {
                    Company = db.QueryFirstOrDefault<dynamic>(
                        @"SELECT company_name, contact_person, phone, email,
                                 license_number, status, services_provided AS services_offered, '' AS address
                          FROM outsource_companies WHERE id=@Id AND (status != 'Inactive' OR status IS NULL)",
                        new { Id = sessionCoId });
                }

                if (Company == null && userId > 0)
                {
                    var userCoId = db.ExecuteScalar<int?>("SELECT outsource_company_id FROM users WHERE id=@uid", new { uid = userId });
                    if (userCoId.HasValue && userCoId.Value > 0)
                    {
                        Company = db.QueryFirstOrDefault<dynamic>(
                            @"SELECT company_name, contact_person, phone, email,
                                     license_number, status, services_provided AS services_offered, '' AS address
                              FROM outsource_companies WHERE id=@Id AND (status != 'Inactive' OR status IS NULL)",
                            new { Id = userCoId.Value });
                    }
                }

                if (Company == null && userId > 0)
                {
                    Company = db.QueryFirstOrDefault<dynamic>(
                        @"SELECT company_name, contact_person, phone, email,
                                 license_number, status, services_provided AS services_offered, '' AS address
                          FROM outsource_companies WHERE user_id=@uid AND (status != 'Inactive' OR status IS NULL)",
                        new { uid = userId });
                }

                if (Company == null && !string.IsNullOrEmpty(userEmail))
                {
                    Company = db.QueryFirstOrDefault<dynamic>(
                        @"SELECT company_name, contact_person, phone, email,
                                 license_number, status, services_provided AS services_offered, '' AS address
                          FROM outsource_companies WHERE email=@Email AND (status != 'Inactive' OR status IS NULL)",
                        new { Email = userEmail });
                }

                if (Company == null)
                {
                    var uName = userName;
                    Company = db.QueryFirstOrDefault<dynamic>(
                        @"SELECT company_name, contact_person, phone, email,
                                 license_number, status, services_provided AS services_offered, '' AS address
                          FROM outsource_companies WHERE company_name LIKE @n AND (status != 'Inactive' OR status IS NULL) LIMIT 1",
                        new { n = $"%{uName}%" });
                }

                if (Company == null)
                {
                    Company = db.QueryFirstOrDefault<dynamic>(
                        @"SELECT company_name, contact_person, phone, email,
                                 license_number, status, services_provided AS services_offered, '' AS address
                          FROM outsource_companies WHERE (status != 'Inactive' OR status IS NULL) ORDER BY id ASC LIMIT 1");
                }
            }
            catch (Exception ex) { Console.WriteLine($"[OutsourceProfile] {ex.Message}"); }
            return Page();
        }
    }
}
