using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using MySqlConnector;
using Dapper;

namespace CleaningManagmentSystem.Pages.Dashboard.CityManager
{
    public class CityTransportReportModel : PageModel
    {
        private readonly string _cs;
        public CityTransportReportModel(IConfiguration cfg)
            => _cs = cfg.GetConnectionString("DefaultConnection") ?? "";

        // ── Filters ─────────────────────────────────────────────────────────
        [BindProperty(SupportsGet = true)] public string? DateFrom { get; set; }
        [BindProperty(SupportsGet = true)] public string? DateTo   { get; set; }
        [BindProperty(SupportsGet = true)] public int?    SubCityId { get; set; }

        // ── KPI totals ───────────────────────────────────────────────────────
        public int     TotalRequests  { get; set; }
        public int     TotalPending   { get; set; }
        public int     TotalInProgress{ get; set; }
        public int     TotalPaid      { get; set; }
        public int     TotalClosed    { get; set; }
        public int     TotalRejected  { get; set; }
        public decimal TotalCost      { get; set; }
        public decimal TotalKg        { get; set; }

        // ── Per-sub-city breakdown ───────────────────────────────────────────
        public List<dynamic> SubCityRows  { get; set; } = new();

        // ── Status distribution ──────────────────────────────────────────────
        public List<dynamic> StatusRows   { get; set; } = new();

        // ── Top drivers ──────────────────────────────────────────────────────
        public List<dynamic> TopDrivers   { get; set; } = new();

        // ── Sub-cities for filter dropdown ───────────────────────────────────
        public List<dynamic> SubCities    { get; set; } = new();

        public void OnGet()
        {
            var role = HttpContext.Session.GetString("UserRole");
            if (string.IsNullOrEmpty(role) ||
                (!role.Equals("citymanager", StringComparison.OrdinalIgnoreCase) &&
                 !role.Equals("superadmin",  StringComparison.OrdinalIgnoreCase) &&
                 !role.Equals("devadmin",    StringComparison.OrdinalIgnoreCase) &&
                 !role.Equals("citystaff",   StringComparison.OrdinalIgnoreCase)))
            {
                Response.Redirect("/Login");
                return;
            }

            // Default: last 30 days
            if (string.IsNullOrEmpty(DateFrom))
                DateFrom = DateTime.Now.AddDays(-30).ToString("yyyy-MM-dd");
            if (string.IsNullOrEmpty(DateTo))
                DateTo = DateTime.Now.ToString("yyyy-MM-dd");

            using var db = new MySqlConnection(_cs);

            try
            {
                SubCities = db.Query<dynamic>(
                    "SELECT id, name, code FROM sub_cities WHERE is_active=1 ORDER BY name"
                ).ToList();
            }
            catch { }

            var conditions = new List<string> { "tr.created_at >= @From", "tr.created_at <= @To" };
            var p = new DynamicParameters();
            p.Add("From", DateFrom);
            p.Add("To",   DateTo + " 23:59:59");

            if (SubCityId.HasValue && SubCityId > 0)
            {
                conditions.Add("tr.sub_city_id = @ScId");
                p.Add("ScId", SubCityId.Value);
            }

            var where = "WHERE " + string.Join(" AND ", conditions);

            // ── KPI totals ────────────────────────────────────────────────────
            try
            {
                var rows = db.Query<dynamic>($@"
                    SELECT tr.status,
                           COUNT(*) AS cnt,
                           COALESCE(SUM(tr.transport_cost), 0)    AS cost,
                           COALESCE(SUM(tr.actual_kilogram), 0)   AS kg
                    FROM transport_requests tr
                    {where}
                    GROUP BY tr.status", p).ToList();

                foreach (var r in rows)
                {
                    string st = (string)(r.status ?? "");
                    int    cnt = (int)r.cnt;
                    TotalRequests += cnt;
                    TotalCost     += (decimal)r.cost;
                    TotalKg       += (decimal)r.kg;

                    if (st == "PendingDispatcher")
                        TotalPending += cnt;
                    else if (st is "DriverAssigned" or "DriverAccepted" or "PickedUp"
                             or "MahberatApprovedPickup" or "ReceiptSubmitted"
                             or "MahberatVerified" or "StaffApproved")
                        TotalInProgress += cnt;
                    else if (st is "SubCityFinancePaid" or "Paid")
                        TotalPaid += cnt;
                    else if (st is "AgencyFinalPayment" or "Closed")
                        TotalClosed += cnt;
                    else if (st is "DispatcherRejected" or "DriverRejected" or "StaffRejected")
                        TotalRejected += cnt;
                }
            }
            catch { }

            // ── Per-sub-city breakdown ────────────────────────────────────────
            try
            {
                SubCityRows = db.Query<dynamic>($@"
                    SELECT sc.name AS sub_city_name, sc.code,
                           COUNT(tr.id) AS total,
                           SUM(CASE WHEN tr.status = 'PendingDispatcher' THEN 1 ELSE 0 END)  AS pending,
                           SUM(CASE WHEN tr.status IN ('DriverAssigned','DriverAccepted','PickedUp',
                               'MahberatApprovedPickup','ReceiptSubmitted','MahberatVerified',
                               'StaffApproved') THEN 1 ELSE 0 END)                           AS in_progress,
                           SUM(CASE WHEN tr.status IN ('SubCityFinancePaid','Paid') THEN 1 ELSE 0 END) AS paid,
                           SUM(CASE WHEN tr.status IN ('AgencyFinalPayment','Closed') THEN 1 ELSE 0 END) AS closed,
                           SUM(CASE WHEN tr.status IN ('DispatcherRejected','DriverRejected',
                               'StaffRejected') THEN 1 ELSE 0 END)                           AS rejected,
                           COALESCE(SUM(tr.transport_cost), 0)  AS total_cost,
                           COALESCE(SUM(tr.actual_kilogram), 0) AS total_kg
                    FROM sub_cities sc
                    LEFT JOIN transport_requests tr
                        ON tr.sub_city_id = sc.id
                        AND tr.created_at >= @From
                        AND tr.created_at <= @To
                        {(SubCityId.HasValue && SubCityId > 0 ? "AND tr.sub_city_id = @ScId" : "")}
                    WHERE sc.is_active = 1
                    GROUP BY sc.id, sc.name, sc.code
                    ORDER BY total DESC", p).ToList();
            }
            catch { }

            // ── Status distribution ───────────────────────────────────────────
            try
            {
                StatusRows = db.Query<dynamic>($@"
                    SELECT tr.status, COUNT(*) AS cnt
                    FROM transport_requests tr
                    {where}
                    GROUP BY tr.status
                    ORDER BY cnt DESC", p).ToList();
            }
            catch { }

            // ── Top 10 drivers by completed trips ─────────────────────────────
            try
            {
                TopDrivers = db.Query<dynamic>($@"
                    SELECT tr.driver_name,
                           COALESCE(sc.name, '—') AS sub_city_name,
                           COUNT(*) AS total_trips,
                           SUM(CASE WHEN tr.status IN ('SubCityFinancePaid','Paid',
                               'AgencyFinalPayment','Closed') THEN 1 ELSE 0 END) AS done_trips,
                           COALESCE(SUM(tr.actual_kilogram), 0) AS total_kg,
                           COALESCE(SUM(tr.transport_cost),  0) AS total_cost
                    FROM transport_requests tr
                    LEFT JOIN sub_cities sc ON sc.id = tr.sub_city_id
                    {where}
                      AND tr.driver_name IS NOT NULL AND tr.driver_name != ''
                    GROUP BY tr.driver_name, sc.name
                    ORDER BY done_trips DESC, total_trips DESC
                    LIMIT 10", p).ToList();
            }
            catch { }
        }
    }
}
