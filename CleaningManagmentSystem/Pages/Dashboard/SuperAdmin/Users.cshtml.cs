using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using MySqlConnector;
using Dapper;
using CleaningManagmentSystem.Models;
using UserModel = CleaningManagmentSystem.Models.User;

namespace CleaningManagmentSystem.Pages.Dashboard.SuperAdmin
{
    public class UsersModel : SuperAdminPageBase
    {
        private readonly string _cs;

        public List<UserModel> UsersList  { get; set; } = new();
        public List<dynamic>   SubCities  { get; set; } = new();   // for dropdowns
        public string SuccessMessage { get; set; } = "";
        public string ErrorMessage   { get; set; } = "";
        public string SearchQuery    { get; set; } = "";
        public string RoleFilter     { get; set; } = "";
        public string SubCityFilter  { get; set; } = "";
        public List<dynamic> UnlinkedCompanies { get; set; } = new();
        public List<dynamic> OutsourceCompaniesList { get; set; } = new();
        public List<dynamic> MahberatsList { get; set; } = new();
        public List<dynamic> WeredasList { get; set; } = new();
        public List<dynamic> PrivateCompaniesList { get; set; } = new();

        // sub_city_id → name map for fast lookup in the Razor view
        public Dictionary<int,string> SubCityNames { get; set; } = new();

        // Scope flags — set from session on each request
        public new bool IsDevAdmin       { get; set; }
        public bool     IsCityAdmin      { get; set; }
        public new bool IsSubCityAdmin   { get; set; }
        public new int  SessionSubCityId { get; set; }
        public string   SessionSubCityName { get; set; } = "";

        public static readonly HashSet<string> MobileRoles = new(StringComparer.OrdinalIgnoreCase)
            { "driver", "outsource", "outsource_driver", "PrivateCompanyRep", "private_driver", "WeredaMahberat", "wereda_mahberat", "manager", "agency_driver", "agency_manager" };

        public UsersModel(IConfiguration cfg)
            => _cs = cfg.GetConnectionString("DefaultConnection") ?? "";

        // GET only — all mutations go through /admin/users/* controller actions
        public IActionResult OnGet(
            [FromQuery] string? searchQuery = null,
            [FromQuery] string? roleFilter  = null,
            [FromQuery] string? subCityFilter = null,
            [FromQuery] string? ok = null,
            [FromQuery] string? err = null)
        {
            if (string.IsNullOrEmpty(HttpContext.Session.GetString("UserName")))
                return RedirectToPage("/Login");

            SearchQuery    = searchQuery    ?? "";
            RoleFilter     = roleFilter     ?? "";
            SuccessMessage = ok  ?? "";
            ErrorMessage   = err ?? "";

            string sessionRole    = HttpContext.Session.GetString("UserRole") ?? "";
            int    sessionScId    = HttpContext.Session.GetInt32("SubCityId") ?? 0;
            bool   isDevAdmin     = RoleHelper.IsDevAdmin(sessionRole);
            bool   isSubCityAdmin = RoleHelper.IsSubCityAdmin(sessionRole, sessionScId);
            bool   isCityAdmin    = RoleHelper.IsCityAdmin(sessionRole, sessionScId);

            IsDevAdmin            = isDevAdmin;
            IsCityAdmin           = isCityAdmin;
            IsSubCityAdmin        = isSubCityAdmin;
            SessionSubCityId      = sessionScId;

            if (isSubCityAdmin && sessionScId > 0)
            {
                // Override any URL param — sub-city admins cannot look at other sub-cities
                SubCityFilter = sessionScId.ToString();
            }
            else
            {
                SubCityFilter = subCityFilter ?? "";
            }

            LoadUsers();
            return Page();
        }

        private void LoadUsers()
        {
            try
            {
                using var db = new MySqlConnection(_cs);

                // Load sub-cities for dropdowns / filter
                try
                {
                    SubCities = db.Query<dynamic>(
                        "SELECT id, name, code FROM sub_cities WHERE is_active=1 ORDER BY name").ToList();
                    SubCityNames = SubCities.ToDictionary(
                        (dynamic sc) => (int)sc.id,
                        (dynamic sc) => (string)sc.name);

                    if (SessionSubCityId > 0 && SubCityNames.TryGetValue(SessionSubCityId, out var sName))
                    {
                        SessionSubCityName = sName;
                    }
                    else
                    {
                        SessionSubCityName = HttpContext.Session.GetString("SubCityName") ?? "";
                    }
                }
                catch { }

                var conditions = new List<string>();
                var parameters = new DynamicParameters();

                if (!string.IsNullOrEmpty(SearchQuery))
                {
                    conditions.Add("(u.name LIKE @s OR u.email LIKE @s OR u.phone LIKE @s)");
                    parameters.Add("s", $"%{SearchQuery}%");
                }
                if (!string.IsNullOrEmpty(RoleFilter))
                {
                    conditions.Add("u.role = @r");
                    parameters.Add("r", RoleFilter);
                }
                if (!string.IsNullOrEmpty(SubCityFilter) && int.TryParse(SubCityFilter, out var scId) && scId > 0)
                {
                    conditions.Add("u.sub_city_id = @sc");
                    parameters.Add("sc", scId);
                }
                // Non-devadmins never see devadmin accounts in user management
                if (!IsDevAdmin)
                {
                    conditions.Add("u.role != 'devadmin'");
                }
                // Sub-city admins only see accounts in their own sub-city
                if (IsSubCityAdmin)
                {
                    conditions.Add("(u.role != 'superadmin' OR u.sub_city_id = @ownSc)");
                    parameters.Add("ownSc", SessionSubCityId);
                }

                var where = conditions.Any() ? "WHERE " + string.Join(" AND ", conditions) : "";
                UsersList = db.Query<UserModel>(
                    $"SELECT u.* FROM users u {where} ORDER BY u.id DESC", parameters).ToList();

                UnlinkedCompanies = IsSubCityAdmin
                    ? new List<dynamic>()   // sub-city admins don't manage companies
                    : db.Query("SELECT id, company_name, email, contact_person, phone FROM private_cleaning_companies WHERE rep_user_id IS NULL OR rep_user_id = 0 ORDER BY company_name").ToList();

                try { OutsourceCompaniesList = db.Query("SELECT id, company_name FROM outsource_companies ORDER BY company_name").ToList(); } catch { }
                try { MahberatsList = db.Query("SELECT id, name, wereda_name, user_id FROM mahberats WHERE is_active = 1 ORDER BY name").ToList(); } catch { }
                try { WeredasList = db.Query("SELECT id, name FROM weredas WHERE is_active = 1 ORDER BY name").ToList(); } catch { }
                try { PrivateCompaniesList = db.Query("SELECT id, company_name, rep_user_id FROM private_cleaning_companies ORDER BY company_name").ToList(); } catch { }
            }
            catch
            {
                ErrorMessage = "Error loading users.";
            }
        }

        // POST /Dashboard/SuperAdmin/Users?handler=ToggleMobile
        public IActionResult OnPostToggleMobile([FromForm] int userId)
        {
            if (string.IsNullOrEmpty(HttpContext.Session.GetString("UserName")))
                return new JsonResult(new { ok = false, message = "Unauthorized" }) { StatusCode = 401 };

            try
            {
                using var db = new MySqlConnection(_cs);
                var current = db.QueryFirstOrDefault<int?>(
                    "SELECT COALESCE(is_mobile, 0) FROM users WHERE id = @Id", new { Id = userId });
                if (current == null)
                    return new JsonResult(new { ok = false, message = "User not found" });

                bool newVal = current.Value == 0;
                db.Execute("UPDATE users SET is_mobile = @v, updated_at = NOW() WHERE id = @Id",
                    new { v = newVal, Id = userId });

                return new JsonResult(new { ok = true, isMobile = newVal });
            }
            catch (Exception ex)
            {
                return new JsonResult(new { ok = false, message = ex.Message });
            }
        }
    }
}
