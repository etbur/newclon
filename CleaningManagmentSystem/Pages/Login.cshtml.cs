using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.AspNetCore.Mvc;
using MySqlConnector;
using Dapper;
using CleaningManagmentSystem.Models;

namespace CleaningManagmentSystem.Pages
{
    [IgnoreAntiforgeryToken]
    public class LoginModel : PageModel
    {
        private readonly string _connectionString;

        [BindProperty]
        public string Email { get; set; } = "";

        [BindProperty]
        public string Password { get; set; } = "";

        public string ErrorMessage { get; set; } = "";

        public LoginModel(IConfiguration configuration)
        {
            _connectionString = configuration.GetConnectionString("DefaultConnection") ?? "";
        }

        public IActionResult OnGet()
        {
            if (Request.Query.ContainsKey("logout"))
            {
                HttpContext.Session.Clear();
            }
            return Page();
        }

        public IActionResult OnPost()
        {
            if (string.IsNullOrEmpty(Email) || string.IsNullOrEmpty(Password))
            {
                ErrorMessage = "Please enter email and password";
                return Page();
            }

            User? user = null;

            try
            {
                using var connection = new MySqlConnection(_connectionString);
                connection.Open();
                // Also fetch sub_city_id so scoped roles can filter data to their sub-city.
                // City-wide roles (citymanager, agency, superadmin) will have sub_city_id = NULL.
                user = connection.QueryFirstOrDefault<User>(
                    @"SELECT id, name, email, password, role,
                             COALESCE(is_default_password, 0) AS IsDefaultPassword,
                             COALESCE(sub_city_id, 0)          AS SubCityId
                      FROM users
                      WHERE (email = @Email OR name = @Email) AND is_active = 1",
                    new { Email });
            }
            catch (Exception ex)
            {
                ErrorMessage = $"Database error: {ex.Message}";
                return Page();
            }

            if (user == null || user.Password != Password)
            {
                ErrorMessage = "Invalid username or password";
                return Page();
            }

            // ── Core session keys ─────────────────────────────────────────────
            HttpContext.Session.SetInt32("UserId",   user.Id);
            HttpContext.Session.SetString("UserName", user.Name);

            // Normalize role before storing so routing is always consistent
            var normalizedRole = RoleHelper.NormalizeRole(user.Role);
            HttpContext.Session.SetString("UserRole", normalizedRole);

            // ── Sub-city scope ────────────────────────────────────────────────
            int userSubCityId = user.SubCityId > 0 ? user.SubCityId : 0;
            bool isCityWide   = RoleHelper.IsCityWideScope(normalizedRole, userSubCityId);
            bool isSubCityAdmin = RoleHelper.IsSubCityAdmin(normalizedRole, userSubCityId);
            bool isCityAdmin    = RoleHelper.IsCityAdmin(normalizedRole, userSubCityId);

            string scName = "";
            if (isCityWide)
            {
                scName = "City-Wide";
                HttpContext.Session.SetString("SubCityName", "City-Wide");
            }
            else if (userSubCityId > 0)
            {
                try
                {
                    using var scConn = new MySqlConnection(_connectionString);
                    scName = scConn.QueryFirstOrDefault<string>(
                        "SELECT name FROM sub_cities WHERE id=@id", new { id = userSubCityId }) ?? "";
                    HttpContext.Session.SetString("SubCityName", scName);
                }
                catch { HttpContext.Session.SetString("SubCityName", ""); }
            }
            else
            {
                HttpContext.Session.SetString("SubCityName", "");
            }

            HttpContext.Session.SetInt32("SubCityId", userSubCityId);
            HttpContext.Session.SetString("IsSubCityAdmin", isSubCityAdmin ? "1" : "0");
            HttpContext.Session.SetString("IsCityAdmin", isCityAdmin ? "1" : "0");

            // ── Role-tier flags (stored as "0"/"1" strings for easy Razor access) ──
            HttpContext.Session.SetString("IsDevAdmin",
                RoleHelper.IsDevAdmin(normalizedRole) ? "1" : "0");
            HttpContext.Session.SetString("RoleCategory",
                RoleHelper.GetRoleHierarchyCategory(normalizedRole));
            HttpContext.Session.SetString("RoleDisplayName",
                RoleHelper.GetEffectiveRoleDisplayName(normalizedRole, userSubCityId, scName));
            HttpContext.Session.SetString("IsAgency",
                RoleHelper.IsAgencyRole(normalizedRole) ? "1" : "0");

            // ── Employee photo ────────────────────────────────────────────────
            try
            {
                using var conn2 = new MySqlConnection(_connectionString);
                var photoUrl = conn2.QueryFirstOrDefault<string>(
                    "SELECT COALESCE(photo_url,'') FROM employees WHERE user_id=@uid",
                    new { uid = user.Id });
                HttpContext.Session.SetString("UserPhoto", photoUrl ?? "");
            }
            catch { HttpContext.Session.SetString("UserPhoto", ""); }

            HttpContext.Session.SetString("UserEmail", user.Email ?? "");

            // ── Outsource Company session setup ──────────────────────────────
            try
            {
                using var coConn = new MySqlConnection(_connectionString);
                int coId = user.OutsourceCompanyId ?? 0;
                if (coId == 0)
                {
                    coId = coConn.ExecuteScalar<int>(@"
                        SELECT id FROM outsource_companies 
                        WHERE (user_id = @Uid AND user_id > 0)
                           OR (email = @Email AND email != '')
                           OR (company_name LIKE @N)
                        ORDER BY (user_id = @Uid) DESC, (email = @Email) DESC, id ASC LIMIT 1",
                        new { Uid = user.Id, Email = user.Email ?? "", N = $"%{user.Name}%" });
                }
                if (coId > 0)
                {
                    HttpContext.Session.SetInt32("OutsourceCompanyId", coId);
                    if (user.OutsourceCompanyId == null || user.OutsourceCompanyId <= 0)
                    {
                        coConn.Execute("UPDATE users SET outsource_company_id = @Cid WHERE id = @Uid", new { Cid = coId, Uid = user.Id });
                    }
                }
            }
            catch { }

            // ── Force password change only for explicitly flagged users (except DevAdmin) ──
            if (user.IsDefaultPassword == 1 && !RoleHelper.IsDevAdmin(normalizedRole))
            {
                HttpContext.Session.SetString("MustChangePassword", "1");
                return RedirectToPage("/ChangePassword");
            }

            HttpContext.Session.SetString("MustChangePassword", "0");
            return RedirectToRolePage(normalizedRole);
        }

        private IActionResult RedirectToRolePage(string role)
        {
            var path = RoleHelper.DashboardPath(RoleHelper.NormalizeRole(role));
            return LocalRedirect("~" + path);
        }

        // ── DEV/TESTING ONLY: returns live passwords for the quick-login panel ──
        // Remove or gate this handler before going to production.
        public async Task<IActionResult> OnGetTestCredentialsAsync()
        {
            // Ordered list of known test accounts (email/username → display info)
            var accounts = new[]
            {
                // Developer
                new { email = "devadmin",                      tier = "developer", icon = "⚡", label = "Developer / System Owner" },
                // City
                new { email = "cityadmin@addisababa.et",       tier = "city",      icon = "🏛️", label = "City Admin"             },
                new { email = "admin@yeka",                    tier = "city",      icon = "🔑", label = "Global Super Admin"      },
                new { email = "cityhr@addisababa.et",          tier = "city",      icon = "👥", label = "City HR"                },
                new { email = "citymanager@addisababa.et",     tier = "city",      icon = "🏙️", label = "City Manager"           },
                new { email = "citystaff@addisababa.et",       tier = "city",      icon = "📋", label = "City Staff"             },
                // Sub-City
                new { email = "superadmin@yeka.et",            tier = "subcity",   icon = "🏢", label = "Sub-City Admin (Yeka)"  },
                new { email = "manager@yeka.et",               tier = "subcity",   icon = "👔", label = "Sub-City Manager"       },
                new { email = "staff@yeka.et",                 tier = "subcity",   icon = "🧹", label = "Ordinary Staff"         },
                new { email = "dispatch@yeka.et",              tier = "subcity",   icon = "🚚", label = "Dispatcher"             },
                new { email = "finance@yeka.et",               tier = "subcity",   icon = "💰", label = "Sub-City Finance"       },
                new { email = "driver1@yeka.et",               tier = "subcity",   icon = "🚗", label = "Driver"                 },
                new { email = "hr@yeka.et",                    tier = "subcity",   icon = "👥", label = "Sub-City HR"            },
                new { email = "wereda@yeka.et",                tier = "subcity",   icon = "🏘️", label = "Wereda Mahberat"        },
                new { email = "private@yeka.et",               tier = "subcity",   icon = "🏭", label = "Private Company Rep"    },
                new { email = "outsource@yeka.et",             tier = "subcity",   icon = "🏢", label = "Outsource Company"      },
                new { email = "outsource_driver@yeka.et",      tier = "subcity",   icon = "🚗", label = "Outsource Driver"       },
                new { email = "cleaner@yeka.et",               tier = "subcity",   icon = "🧹", label = "Outsource Staff/Cleaner"},
                // Agency
                new { email = "agency@addisababa.et",          tier = "agency",    icon = "💼", label = "Agency Manager"         },
                new { email = "agency.hr@addisababa.et",       tier = "agency",    icon = "👥", label = "Agency HR"             },
                new { email = "agency.staff@addisababa.et",    tier = "agency",    icon = "📄", label = "Agency Staff"           },
                new { email = "agency.dispatch@addisababa.et", tier = "agency",    icon = "📦", label = "Agency Dispatcher"      },
                new { email = "agency.finance@addisababa.et",  tier = "agency",    icon = "💳", label = "Agency Finance"         },
                new { email = "agency.driver@addisababa.et",   tier = "agency",    icon = "🚚", label = "Agency Driver"          },
            };

            try
            {
                using var conn = new MySqlConnection(_connectionString);
                var rows = new List<object>();
                foreach (var a in accounts)
                {
                    var pw = await conn.ExecuteScalarAsync<string>(
                        "SELECT password FROM users WHERE (email=@e OR name=@e) AND is_active=1 LIMIT 1",
                        new { e = a.email });
                    rows.Add(new {
                        tier     = a.tier,
                        icon     = a.icon,
                        label    = a.label,
                        username = a.email,
                        password = pw ?? "—"
                    });
                }
                return new JsonResult(rows);
            }
            catch
            {
                return new JsonResult(new List<object>());
            }
        }
    }
}
