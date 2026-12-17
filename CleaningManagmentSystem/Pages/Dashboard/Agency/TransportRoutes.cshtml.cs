using CleaningManagmentSystem.Models;
using Dapper;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.Extensions.Caching.Memory;
using MySqlConnector;

namespace CleaningManagmentSystem.Pages.Dashboard.Agency
{
    public class TransportRoutesModel : PageModel
    {
        private readonly string _cs;
        private readonly IMemoryCache _cache;
        public TransportRoutesModel(IConfiguration cfg, IMemoryCache cache)
        {
            _cs = cfg.GetConnectionString("DefaultConnection") ?? "";
            _cache = cache;
        }

        [BindProperty(SupportsGet = true)] public int?    SubCityId { get; set; }
        [BindProperty(SupportsGet = true)] public string? Status    { get; set; }
        [BindProperty(SupportsGet = true)] public string? DateFrom  { get; set; }
        [BindProperty(SupportsGet = true)] public string? DateTo    { get; set; }

        public List<dynamic> SubCities       { get; set; } = new();
        public List<dynamic> Requests        { get; set; } = new();
        public List<dynamic> ConfiguredRoutes{ get; set; } = new();
        public List<dynamic> LiveRoutePaths  { get; set; } = new();

        public int     TotalCount    { get; set; }
        public int     ActiveCount   { get; set; }
        public int     ClosedCount   { get; set; }
        public int     ActiveRoutes  { get; set; }
        public decimal TotalKg       { get; set; }
        public decimal TotalCost     { get; set; }

        [TempData] public string? Message   { get; set; }
        [TempData] public bool    IsSuccess { get; set; }

        private static readonly HashSet<string> ActiveStatuses = new(StringComparer.OrdinalIgnoreCase)
        {
            "PendingDispatcher", "DriverAssigned", "DriverAccepted", "PickedUp",
            "MahberatApprovedPickup", "ReceiptSubmitted", "MahberatVerified", "StaffApproved"
        };

        private bool IsAuthorized()
        {
            var role = HttpContext.Session.GetString("UserRole");
            return !string.IsNullOrEmpty(role) &&
                   (RoleHelper.IsAgencyRole(role) || RoleHelper.IsDevAdmin(role) ||
                    role.Equals("superadmin", StringComparison.OrdinalIgnoreCase));
        }

        public IActionResult OnGet()
        {
            if (!IsAuthorized()) return RedirectToPage("/Login");

            using var db = new MySqlConnection(_cs);

            try
            {
                SubCities = _cache.GetOrCreate("active_subcities_list", entry =>
                {
                    entry.AbsoluteExpirationRelativeToNow = TimeSpan.FromMinutes(5);
                    return db.Query<dynamic>(
                        "SELECT id, name, code FROM sub_cities WHERE is_active=1 ORDER BY name").ToList();
                }) ?? new();
            }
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
                           tr.transport_cost, tr.paid_at, tr.closed_at, tr.created_at,
                           tr.agency_transaction_number,
                           COALESCE(sc.name,'—') AS sub_city_name,
                           COALESCE(sc.code,'—') AS sub_city_code
                    FROM transport_requests tr
                    LEFT JOIN sub_cities sc ON sc.id = tr.sub_city_id
                    {where}
                    ORDER BY tr.created_at DESC
                    LIMIT 500", param).ToList();

                TotalCount  = Requests.Count;
                ActiveCount = Requests.Count(r => ActiveStatuses.Contains((string)(r.status ?? "")));
                ClosedCount = Requests.Count(r => (string)(r.status ?? "") is "Paid" or "AgencyFinalPayment" or "Closed");
                TotalKg     = Requests.Sum(r => (decimal)(r.actual_kilogram ?? 0m));
                TotalCost   = Requests.Sum(r => (decimal)(r.transport_cost ?? 0m));
            }
            catch { }

            try
            {
                ConfiguredRoutes = db.Query<dynamic>(@"
                    SELECT id, pickup_location, destination, distance_km, rate_per_km, rate_per_kg, base_fee, is_active, updated_at
                    FROM outsource_route_rates
                    ORDER BY is_active DESC, pickup_location, destination").ToList();
                ActiveRoutes = ConfiguredRoutes.Count(r => Convert.ToInt32(r.is_active ?? 0) == 1);
            }
            catch { }

            try
            {
                var configuredKeys = new HashSet<string>(
                    ConfiguredRoutes
                        .Where(r => Convert.ToInt32(r.is_active ?? 0) == 1)
                        .Select(r => $"{((string)(r.pickup_location ?? "")).Trim().ToLower()}||{((string)(r.destination ?? "")).Trim().ToLower()}")
                );

                LiveRoutePaths = Requests
                    .GroupBy(r => $"{((string)(r.pickup_location ?? "—")).Trim()}||{((string)(r.destination ?? "—")).Trim()}", StringComparer.OrdinalIgnoreCase)
                    .Select(g =>
                    {
                        var first = g.First();
                        var p = ((string)(first.pickup_location ?? "—")).Trim();
                        var d = ((string)(first.destination ?? "—")).Trim();
                        var key = $"{p.ToLower()}||{d.ToLower()}";
                        return (dynamic)new
                        {
                            pickup_location = p,
                            destination     = d,
                            total_trips     = g.Count(),
                            active_trips    = g.Count(x => ActiveStatuses.Contains((string)(x.status ?? ""))),
                            done_trips      = g.Count(x => (string)(x.status ?? "") is "Paid" or "AgencyFinalPayment" or "Closed"),
                            total_kg        = g.Sum(x => (decimal)(x.actual_kilogram ?? 0m)),
                            total_cost      = g.Sum(x => (decimal)(x.transport_cost ?? 0m)),
                            is_configured   = configuredKeys.Contains(key)
                        };
                    })
                    .OrderByDescending(x => (int)x.active_trips)
                    .ThenByDescending(x => (int)x.total_trips)
                    .ToList();
            }
            catch { }

            return Page();
        }

        public IActionResult OnPostToggleRoute([FromForm] int id, [FromForm] int active)
        {
            if (!IsAuthorized()) return RedirectToPage("/Login");
            try
            {
                using var db = new MySqlConnection(_cs);
                db.Execute("UPDATE outsource_route_rates SET is_active=@A, updated_at=NOW() WHERE id=@Id", new { Id = id, A = active });
                IsSuccess = true;
                Message = active == 1 ? "Route activated." : "Route deactivated.";
            }
            catch (Exception ex)
            {
                IsSuccess = false;
                Message = "Error updating route: " + ex.Message;
            }
            return RedirectToPage();
        }
    }
}
