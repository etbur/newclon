using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using MySqlConnector;
using Dapper;

namespace CleaningManagmentSystem.Pages.Dashboard.CityManager
{
    public class CityReportModel : PageModel
    {
        private readonly string _cs;
        public CityReportModel(IConfiguration cfg)
            => _cs = cfg.GetConnectionString("DefaultConnection") ?? "";

        // ── Filters ─────────────────────────────────────────────────────────
        [BindProperty(SupportsGet = true)] public string? Month  { get; set; }
        [BindProperty(SupportsGet = true)] public string? Year   { get; set; }

        // ── Transport summary ────────────────────────────────────────────────
        public int     TrTotal            { get; set; }
        public int     TrPending          { get; set; }
        public int     TrInProgress       { get; set; }
        public int     TrFinancePaid      { get; set; }
        public int     TrClosed           { get; set; }
        public int     TrRejected         { get; set; }
        public decimal TrTotalCost        { get; set; }

        // ── Receipt summary ──────────────────────────────────────────────────
        public int     RcTotal            { get; set; }
        public decimal RcTotalKg          { get; set; }
        public decimal RcTotalAmount      { get; set; }
        public int     RcApproved         { get; set; }
        public int     RcPaid             { get; set; }
        public int     RcRejected         { get; set; }

        // ── Per-sub-city transport rows (for bar chart + table) ──────────────
        public List<dynamic> SubCityTransport { get; set; } = new();

        // ── Status distribution (for doughnut chart) ─────────────────────────
        public List<dynamic> StatusDist   { get; set; } = new();

        // ── Monthly trend (last 6 months) ─────────────────────────────────────
        public List<dynamic> MonthlyTrend { get; set; } = new();

        // ── Top drivers (most completed trips) ───────────────────────────────
        public List<dynamic> TopDrivers   { get; set; } = new();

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

            // Default: current month/year
            if (string.IsNullOrEmpty(Year))
                Year  = DateTime.Now.Year.ToString();
            if (string.IsNullOrEmpty(Month))
                Month = DateTime.Now.Month.ToString("D2");

            using var db = new MySqlConnection(_cs);

            // Date range for filter
            var from = $"{Year}-{Month}-01";
            var to   = DateTime.Parse(from).AddMonths(1).AddDays(-1).ToString("yyyy-MM-dd");

            // ── Transport totals ──────────────────────────────────────────────
            try
            {
                var stats = db.Query<dynamic>(@"
                    SELECT status, COUNT(*) AS cnt,
                           COALESCE(SUM(transport_cost),0) AS total_cost
                    FROM transport_requests
                    WHERE created_at BETWEEN @f AND @t
                    GROUP BY status",
                    new { f = from, t = to + " 23:59:59" }).ToList();

                foreach (var s in stats)
                {
                    string st = (string)s.status;
                    int cnt   = (int)s.cnt;
                    decimal c = (decimal)s.total_cost;
                    TrTotal += cnt;
                    TrTotalCost += c;
                    if (st == "PendingDispatcher") TrPending += cnt;
                    else if (st is "DriverAssigned" or "DriverAccepted" or "PickedUp"
                             or "MahberatApprovedPickup" or "ReceiptSubmitted"
                             or "MahberatVerified" or "StaffApproved") TrInProgress += cnt;
                    else if (st is "SubCityFinancePaid" or "Paid") TrFinancePaid += cnt;
                    else if (st is "AgencyFinalPayment" or "Closed") TrClosed += cnt;
                    else if (st is "DispatcherRejected" or "DriverRejected" or "StaffRejected") TrRejected += cnt;
                }
            }
            catch { }

            // ── Receipt totals ────────────────────────────────────────────────
            try
            {
                var rcStats = db.QueryFirstOrDefault<dynamic>(@"
                    SELECT COUNT(*) AS total,
                           COALESCE(SUM(kilogram),0) AS kg,
                           COALESCE(SUM(kilogram*price),0) AS amount,
                           SUM(CASE WHEN status='Approved' THEN 1 ELSE 0 END) AS approved,
                           SUM(CASE WHEN status IN ('Paid','SubCityFinancePaid','Billed') THEN 1 ELSE 0 END) AS paid,
                           SUM(CASE WHEN status='Rejected' THEN 1 ELSE 0 END) AS rejected
                    FROM staff_receipts
                    WHERE receipt_date BETWEEN @f AND @t",
                    new { f = from, t = to });
                if (rcStats != null)
                {
                    RcTotal       = (int)rcStats.total;
                    RcTotalKg     = (decimal)rcStats.kg;
                    RcTotalAmount = (decimal)rcStats.amount;
                    RcApproved    = (int)rcStats.approved;
                    RcPaid        = (int)rcStats.paid;
                    RcRejected    = (int)rcStats.rejected;
                }
            }
            catch { }

            // ── Per-sub-city transport (bar chart data) ───────────────────────
            try
            {
                SubCityTransport = db.Query<dynamic>(@"
                    SELECT sc.name AS sub_city_name, sc.code,
                           COUNT(tr.id) AS total,
                           SUM(CASE WHEN tr.status='PendingDispatcher' THEN 1 ELSE 0 END) AS pending,
                           SUM(CASE WHEN tr.status IN ('DriverAssigned','DriverAccepted','PickedUp',
                               'MahberatApprovedPickup','ReceiptSubmitted','MahberatVerified','StaffApproved')
                               THEN 1 ELSE 0 END) AS in_progress,
                           SUM(CASE WHEN tr.status IN ('SubCityFinancePaid','Paid') THEN 1 ELSE 0 END) AS finance_paid,
                           SUM(CASE WHEN tr.status IN ('AgencyFinalPayment','Closed') THEN 1 ELSE 0 END) AS closed,
                           COALESCE(SUM(tr.transport_cost),0) AS total_cost
                    FROM sub_cities sc
                    LEFT JOIN transport_requests tr
                        ON tr.sub_city_id = sc.id
                        AND tr.created_at BETWEEN @f AND @t
                    WHERE sc.is_active = 1
                    GROUP BY sc.id, sc.name, sc.code
                    ORDER BY total DESC",
                    new { f = from, t = to + " 23:59:59" }).ToList();
            }
            catch { }

            // ── Status distribution (doughnut) ────────────────────────────────
            try
            {
                StatusDist = db.Query<dynamic>(@"
                    SELECT status, COUNT(*) AS cnt
                    FROM transport_requests
                    WHERE created_at BETWEEN @f AND @t
                    GROUP BY status
                    ORDER BY cnt DESC",
                    new { f = from, t = to + " 23:59:59" }).ToList();
            }
            catch { }

            // ── Monthly trend — last 6 months regardless of filter ────────────
            try
            {
                MonthlyTrend = db.Query<dynamic>(@"
                    SELECT DATE_FORMAT(created_at,'%Y-%m') AS month_key,
                           DATE_FORMAT(created_at,'%b %Y') AS month_label,
                           COUNT(*) AS total,
                           SUM(CASE WHEN status IN ('AgencyFinalPayment','Closed') THEN 1 ELSE 0 END) AS closed,
                           COALESCE(SUM(transport_cost),0) AS total_cost
                    FROM transport_requests
                    WHERE created_at >= DATE_SUB(NOW(), INTERVAL 6 MONTH)
                    GROUP BY month_key, month_label
                    ORDER BY month_key ASC").ToList();
            }
            catch { }

            // ── Top 5 drivers by closed trips ─────────────────────────────────
            try
            {
                TopDrivers = db.Query<dynamic>(@"
                    SELECT driver_name,
                           COUNT(*) AS total_trips,
                           SUM(CASE WHEN status IN ('AgencyFinalPayment','Closed') THEN 1 ELSE 0 END) AS closed_trips,
                           COALESCE(SUM(actual_kilogram),0) AS total_kg,
                           COALESCE(SUM(transport_cost),0)  AS total_cost,
                           COALESCE(sc.name,'—')            AS sub_city_name
                    FROM transport_requests tr
                    LEFT JOIN sub_cities sc ON sc.id = tr.sub_city_id
                    WHERE tr.created_at BETWEEN @f AND @t
                      AND tr.driver_name IS NOT NULL AND tr.driver_name != ''
                    GROUP BY tr.driver_name, sc.name
                    ORDER BY closed_trips DESC, total_trips DESC
                    LIMIT 5",
                    new { f = from, t = to + " 23:59:59" }).ToList();
            }
            catch { }
        }
    }
}
