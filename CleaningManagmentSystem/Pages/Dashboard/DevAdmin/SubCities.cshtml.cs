using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using MySqlConnector;
using Dapper;
using CleaningManagmentSystem.Models;

namespace CleaningManagmentSystem.Pages.Dashboard.DevAdmin
{
    public class SubCitiesModel : PageModel
    {
        private readonly string _cs;
        public SubCitiesModel(IConfiguration cfg)
            => _cs = cfg.GetConnectionString("DefaultConnection") ?? "";

        public List<dynamic> SubCities   { get; set; } = new();
        public List<dynamic> UserCounts  { get; set; } = new();

        [BindProperty] public string NewName   { get; set; } = "";
        [BindProperty] public string NewNameAm { get; set; } = "";
        [BindProperty] public string NewCode   { get; set; } = "";

        public string Message    { get; set; } = "";
        public bool   IsSuccess  { get; set; }
        public string NavUser    { get; set; } = "";

        // Results from the "seed all sub-city admins" action
        public List<SeedResult> SeedResults { get; set; } = new();

        public record SeedResult(
            string SubCityName,
            string Code,
            string Username,
            string Password,
            bool   Created,   // true = new account, false = already existed
            string Note
        );

        private bool IsAuthorized()
        {
            var role = HttpContext.Session.GetString("UserRole") ?? "";
            return RoleHelper.IsDevAdmin(role) || role.Equals("superadmin", StringComparison.OrdinalIgnoreCase);
        }

        public IActionResult OnGet()
        {
            if (!IsAuthorized()) return RedirectToPage("/Login");
            NavUser = HttpContext.Session.GetString("UserName") ?? "Developer Admin";
            Load();
            return Page();
        }

        public IActionResult OnPost()
        {
            if (!IsAuthorized()) return RedirectToPage("/Login");
            NavUser = HttpContext.Session.GetString("UserName") ?? "Developer Admin";

            if (string.IsNullOrWhiteSpace(NewName) || string.IsNullOrWhiteSpace(NewCode))
            {
                Message   = "Name and Code are required.";
                IsSuccess = false;
                Load();
                return Page();
            }

            try
            {
                using var db = new MySqlConnection(_cs);
                db.Execute(@"
                    INSERT INTO sub_cities (name, name_am, code, is_active, created_at, updated_at)
                    VALUES (@name, @nameAm, @code, 1, NOW(), NOW())",
                    new { name = NewName.Trim(), nameAm = NewNameAm?.Trim() ?? "", code = NewCode.Trim().ToUpper() });
                Message   = $"Sub-city '{NewName}' added successfully.";
                IsSuccess = true;
                NewName = NewNameAm = NewCode = "";
            }
            catch (Exception ex)
            {
                Message   = $"Error: {ex.Message}";
                IsSuccess = false;
            }

            Load();
            return Page();
        }

        public IActionResult OnPostToggle(int id, int isActive)
        {
            if (!IsAuthorized()) return RedirectToPage("/Login");

            try
            {
                using var db = new MySqlConnection(_cs);
                db.Execute("UPDATE sub_cities SET is_active=@a, updated_at=NOW() WHERE id=@id",
                    new { a = isActive == 1 ? 0 : 1, id });
            }
            catch { }

            return RedirectToPage();
        }

        public IActionResult OnPostSeedSubCityAdmins()
        {
            if (!IsAuthorized()) return RedirectToPage("/Login");
            NavUser = HttpContext.Session.GetString("UserName") ?? "Developer Admin";

            var creatorId = HttpContext.Session.GetInt32("UserId") ?? 0;

            try
            {
                using var db = new MySqlConnection(_cs);

                var subCities = db.Query<dynamic>(
                    "SELECT id, name, code FROM sub_cities WHERE is_active = 1 ORDER BY name").ToList();

                foreach (var sc in subCities)
                {
                    int    scId   = (int)sc.id;
                    string scName = (string)sc.name;
                    string code   = ((string)sc.code).ToUpper();

                    string username = $"admin_{code}";
                    string password = "123456";

                    var existing = db.QueryFirstOrDefault<dynamic>(
                        "SELECT id, name, email FROM users WHERE email = @u OR name = @u",
                        new { u = username });

                    if (existing != null)
                    {
                        SeedResults.Add(new SeedResult(
                            scName, code, username, "— (unchanged)",
                            Created: false,
                            Note: $"Account already exists (ID {existing.id})"));
                        continue;
                    }

                    db.Execute(@"
                        INSERT INTO users
                            (name, email, password, role, phone, address,
                             is_active, is_default_password, sub_city_id,
                             created_by, created_at, updated_at)
                        VALUES
                            (@name, @email, @pw, 'superadmin', '', '',
                             1, 1, @scId,
                             @createdBy, NOW(), NOW())",
                        new {
                            name      = $"{scName} Admin",
                            email     = username,
                            pw        = password,
                            scId,
                            createdBy = creatorId
                        });

                    SeedResults.Add(new SeedResult(
                        scName, code, username, password,
                        Created: true,
                        Note: "Created — default password 123456"));
                }

                IsSuccess = true;
                Message   = SeedResults.Count > 0
                    ? $"Done — {SeedResults.Count(r => r.Created)} new account(s) created, " +
                      $"{SeedResults.Count(r => !r.Created)} already existed."
                    : "No active sub-cities found.";
            }
            catch (Exception ex)
            {
                IsSuccess = false;
                Message   = $"Error: {ex.Message}";
            }

            Load();
            return Page();
        }

        private void Load()
        {
            using var db = new MySqlConnection(_cs);
            try
            {
                SubCities = db.Query<dynamic>(
                    "SELECT * FROM sub_cities ORDER BY name").ToList();

                UserCounts = db.Query<dynamic>(@"
                    SELECT sc.id AS sub_city_id, COUNT(u.id) AS user_count
                    FROM sub_cities sc
                    LEFT JOIN users u ON u.sub_city_id = sc.id AND u.is_active = 1
                    GROUP BY sc.id").ToList();
            }
            catch { }
        }
    }
}
