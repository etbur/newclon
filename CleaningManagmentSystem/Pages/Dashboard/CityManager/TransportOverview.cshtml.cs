using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using MySqlConnector;
using Dapper;

namespace CleaningManagmentSystem.Pages.Dashboard.CityManager
{
    public class TransportOverviewModel : PageModel
    {
        private readonly string _cs;
        public TransportOverviewModel(IConfiguration cfg)
            => _cs = cfg.GetConnectionString("DefaultConnection") ?? "";

        [BindProperty(SupportsGet = true)] public int?    SubCityId  { get; set; }
        [BindProperty(SupportsGet = true)] public string? Status     { get; set; }
        [BindProperty(SupportsGet = true)] public string? DateFrom   { get; set; }
        [BindProperty(SupportsGet = true)] public string? DateTo     { get; set; }

        public List<dynamic> SubCities { get; set; } = new();
        public List<dynamic> Requests  { get; set; } = new();
        public int TotalCount          { get; set; }

        public void OnGet()
        {
            var role = HttpContext.Session.GetString("UserRole");
            if (string.IsNullOrEmpty(role) ||
                (!role.Equals("citymanager",     StringComparison.OrdinalIgnoreCase) &&
                 !role.Equals("superadmin",      StringComparison.OrdinalIgnoreCase) &&
                 !role.Equals("devadmin",        StringComparison.OrdinalIgnoreCase) &&
                 !role.Equals("citystaff",       StringComparison.OrdinalIgnoreCase) &&
                 !role.Equals("dispatchofficer", StringComparison.OrdinalIgnoreCase)))
            {
                Response.Redirect("/Login");
                return;
            }

            using var db = new MySqlConnection(_cs);

            try { SubCities = db.Query<dynamic>(
                "SELECT id, name, code FROM sub_cities WHERE is_active=1 ORDER BY name").ToList(); }
            catch { }

            var conditions = new List<string>();
            var param = new DynamicParameters();

            if (SubCityId.HasValue && SubCityId > 0)
            { conditions.Add("tr.sub_city_id=@ScId"); param.Add("ScId", SubCityId.Value); }

            if (!string.IsNullOrEmpty(Status))
            { conditions.Add("tr.status=@St"); param.Add("St", Status); }

            if (!string.IsNullOrEmpty(DateFrom))
            { conditions.Add("tr.created_at>=@Df"); param.Add("Df", DateFrom); }

            if (!string.IsNullOrEmpty(DateTo))
            { conditions.Add("tr.created_at<=@Dt"); param.Add("Dt", DateTo + " 23:59:59"); }

            var where = conditions.Count > 0 ? "WHERE " + string.Join(" AND ", conditions) : "";

            try
            {
                Requests = db.Query<dynamic>($@"
                    SELECT tr.id, tr.request_number, tr.status,
                           tr.mahberat_user_name, tr.pickup_location, tr.destination,
                           tr.driver_name, tr.vehicle_plate, tr.actual_kilogram,
                           tr.transport_cost, tr.paid_at, tr.created_at,
                           COALESCE(sc.name,'—') AS sub_city_name,
                           sc.code AS sub_city_code
                    FROM transport_requests tr
                    LEFT JOIN sub_cities sc ON sc.id = tr.sub_city_id
                    {where}
                    ORDER BY tr.created_at DESC
                    LIMIT 500", param).ToList();

                TotalCount = Requests.Count;
            }
            catch { }
        }
    }
}
