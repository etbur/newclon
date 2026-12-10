using CleaningManagmentSystem.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using MySqlConnector;
using Dapper;

namespace CleaningManagmentSystem.Pages.Dashboard.Agency
{
    public class WorkReportsModel : PageModel
    {
        private readonly string _cs;
        public WorkReportsModel(IConfiguration cfg)
            => _cs = cfg.GetConnectionString("DefaultConnection") ?? "";

        [BindProperty(SupportsGet = true)] public int?    SubCityId { get; set; }
        [BindProperty(SupportsGet = true)] public string? Status    { get; set; }
        [BindProperty(SupportsGet = true)] public string? DateFrom  { get; set; }
        [BindProperty(SupportsGet = true)] public string? DateTo    { get; set; }

        public List<dynamic> SubCities { get; set; } = new();
        public List<dynamic> Requests  { get; set; } = new();
        public int    TotalCount       { get; set; }
        public decimal TotalCost       { get; set; }

        // Statuses relevant to Agency (active + completed)
        private static readonly string[] AgencyStatuses = {
            "SubCityFinancePaid", "Paid",
            "AgencyFinalPayment", "Closed"
        };

        public void OnGet()
        {
            var role = HttpContext.Session.GetString("UserRole");
            if (string.IsNullOrEmpty(role) ||
                (!RoleHelper.IsAgencyRole(role) && !RoleHelper.IsDevAdmin(role) && !role.Equals("superadmin", StringComparison.OrdinalIgnoreCase)))
            {
                Response.Redirect("/Login");
                return;
            }

            using var db = new MySqlConnection(_cs);

            try { SubCities = db.Query<dynamic>(
                "SELECT id, name, code FROM sub_cities WHERE is_active=1 ORDER BY name").ToList(); }
            catch { }

            // Default: show all statuses relevant to agency
            var statusList = string.IsNullOrEmpty(Status)
                ? AgencyStatuses
                : new[] { Status };

            var inClause = string.Join(",", statusList.Select((_, i) => $"@s{i}"));
            var conditions = new List<string> { $"tr.status IN ({inClause})" };
            var param = new DynamicParameters();
            for (int i = 0; i < statusList.Length; i++)
                param.Add($"s{i}", statusList[i]);

            if (SubCityId.HasValue && SubCityId > 0)
            { conditions.Add("tr.sub_city_id=@ScId"); param.Add("ScId", SubCityId.Value); }

            if (!string.IsNullOrEmpty(DateFrom))
            { conditions.Add("tr.created_at>=@Df"); param.Add("Df", DateFrom); }

            if (!string.IsNullOrEmpty(DateTo))
            { conditions.Add("tr.created_at<=@Dt"); param.Add("Dt", DateTo + " 23:59:59"); }

            var where = "WHERE " + string.Join(" AND ", conditions);

            try
            {
                Requests = db.Query<dynamic>($@"
                    SELECT tr.id, tr.request_number, tr.status,
                           tr.mahberat_user_name, tr.pickup_location, tr.destination,
                           tr.driver_name, tr.vehicle_plate, tr.actual_kilogram,
                           tr.transport_cost, tr.paid_at,
                           tr.finance_staff_name, tr.transaction_number,
                           tr.agency_staff_name, tr.agency_transaction_number,
                           tr.agency_paid_at, tr.closed_at, tr.created_at,
                           COALESCE(sc.name,'—') AS sub_city_name,
                           sc.code AS sub_city_code
                    FROM transport_requests tr
                    LEFT JOIN sub_cities sc ON sc.id = tr.sub_city_id
                    {where}
                    ORDER BY tr.updated_at DESC
                    LIMIT 1000", param).ToList();

                TotalCount = Requests.Count;
                TotalCost  = Requests.Sum(r => (decimal)(r.transport_cost ?? 0m));
            }
            catch { }
        }
    }
}
