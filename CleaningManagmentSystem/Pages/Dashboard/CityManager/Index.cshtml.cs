using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using MySqlConnector;
using Dapper;

namespace CleaningManagmentSystem.Pages.Dashboard.CityManager
{
    public class IndexModel : PageModel
    {
        private readonly string _cs;
        public IndexModel(IConfiguration cfg)
            => _cs = cfg.GetConnectionString("DefaultConnection") ?? "";

        // ── KPI totals ────────────────────────────────────────────────────────
        public int     TotalSubCities      { get; set; }
        public int     TotalTransport      { get; set; }
        public int     PendingTransport    { get; set; }
        public int     InProgressTransport { get; set; }
        public int     SubCityFinancePaid  { get; set; }
        public int     AgencyPending       { get; set; }
        public int     ClosedTransport     { get; set; }
        public int     TotalReceipts       { get; set; }
        public decimal TotalCost           { get; set; }
        public int     TotalUsers          { get; set; }

        // ── Per-sub-city summary (table + bar chart) ──────────────────────────
        public List<dynamic> SubCitySummary { get; set; } = new();

        // ── Recent 10 city-wide requests ──────────────────────────────────────
        public List<dynamic> RecentRequests { get; set; } = new();

        // ── Status distribution (doughnut chart) ──────────────────────────────
        public List<dynamic> StatusDist    { get; set; } = new();

        // ── 6-month trend (line chart) ─────────────────────────────────────────
        public List<dynamic> MonthlyTrend  { get; set; } = new();

        // ── Today's quick stats ────────────────────────────────────────────────
        public int TodayNew    { get; set; }
        public int TodayClosed { get; set; }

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

            using var db = new MySqlConnection(_cs);

            // Sub-cities
            try { TotalSubCities = db.ExecuteScalar<int>(
                "SELECT COUNT(*) FROM sub_cities WHERE is_active=1"); }
            catch { TotalSubCities = 10; }

            // City-wide user count
            try { TotalUsers = db.ExecuteScalar<int>(
                "SELECT COUNT(*) FROM users WHERE is_active=1"); }
            catch { }

            // Transport KPIs
            try
            {
                var rows = db.Query<dynamic>(
                    "SELECT status, COUNT(*) AS cnt, COALESCE(SUM(transport_cost),0) AS cost FROM transport_requests GROUP BY status").ToList();
                var m = rows.ToDictionary(r => (string)r.status, r => (int)r.cnt);
                var costMap = rows.ToDictionary(r => (string)r.status, r => (decimal)r.cost);
                int Get(params string[] keys) => keys.Sum(k => m.TryGetValue(k, out var v) ? v : 0);

                TotalTransport      = m.Values.Sum();
                TotalCost           = costMap.Values.Sum();
                PendingTransport    = Get("PendingDispatcher");
                InProgressTransport = Get("DriverAssigned","DriverAccepted","PickedUp",
                                          "MahberatApprovedPickup","ReceiptSubmitted",
                                          "MahberatVerified","StaffApproved");
                SubCityFinancePaid  = Get("SubCityFinancePaid","Paid");
                AgencyPending       = Get("SubCityFinancePaid","Paid");
                ClosedTransport     = Get("Closed","AgencyFinalPayment");
            }
            catch { }

            // Today stats
            try
            {
                TodayNew    = db.ExecuteScalar<int>(
                    "SELECT COUNT(*) FROM transport_requests WHERE DATE(created_at)=CURDATE()");
                TodayClosed = db.ExecuteScalar<int>(
                    "SELECT COUNT(*) FROM transport_requests WHERE DATE(closed_at)=CURDATE()");
            }
            catch { }

            // Receipts total
            try { TotalReceipts = db.ExecuteScalar<int>("SELECT COUNT(*) FROM staff_receipts"); }
            catch { }

            // Per-sub-city summary (table + bar chart source)
            try
            {
                SubCitySummary = db.Query<dynamic>(@"
                    SELECT sc.name AS sub_city_name, sc.code AS sub_city_code,
                           COUNT(tr.id)  AS total_requests,
                           SUM(CASE WHEN tr.status='PendingDispatcher' THEN 1 ELSE 0 END) AS pending,
                           SUM(CASE WHEN tr.status IN
                               ('DriverAssigned','DriverAccepted','PickedUp',
                                'MahberatApprovedPickup','ReceiptSubmitted',
                                'MahberatVerified','StaffApproved')
                               THEN 1 ELSE 0 END)                                         AS in_progress,
                           SUM(CASE WHEN tr.status IN ('SubCityFinancePaid','Paid')
                               THEN 1 ELSE 0 END)                                         AS finance_paid,
                           SUM(CASE WHEN tr.status IN ('AgencyFinalPayment','Closed')
                               THEN 1 ELSE 0 END)                                         AS closed,
                           COALESCE(SUM(tr.transport_cost),0)                             AS total_cost
                    FROM sub_cities sc
                    LEFT JOIN transport_requests tr ON tr.sub_city_id = sc.id
                    WHERE sc.is_active = 1
                    GROUP BY sc.id, sc.name, sc.code
                    ORDER BY sc.name").ToList();
            }
            catch { }

            // Status distribution (doughnut)
            try
            {
                StatusDist = db.Query<dynamic>(@"
                    SELECT status, COUNT(*) AS cnt
                    FROM transport_requests
                    GROUP BY status ORDER BY cnt DESC").ToList();
            }
            catch { }

            // 6-month trend (line chart)
            try
            {
                MonthlyTrend = db.Query<dynamic>(@"
                    SELECT DATE_FORMAT(created_at,'%Y-%m')  AS month_key,
                           DATE_FORMAT(created_at,'%b %Y')  AS month_label,
                           COUNT(*)                          AS total,
                           SUM(CASE WHEN status IN ('AgencyFinalPayment','Closed')
                               THEN 1 ELSE 0 END)           AS closed,
                           COALESCE(SUM(transport_cost),0)   AS cost
                    FROM transport_requests
                    WHERE created_at >= DATE_SUB(NOW(), INTERVAL 6 MONTH)
                    GROUP BY month_key, month_label
                    ORDER BY month_key ASC").ToList();
            }
            catch { }

            // Recent 10 requests
            try
            {
                RecentRequests = db.Query<dynamic>(@"
                    SELECT tr.id, tr.request_number, tr.status,
                           tr.mahberat_user_name, tr.pickup_location, tr.destination,
                           tr.driver_name, tr.transport_cost, tr.created_at,
                           COALESCE(sc.name,'—') AS sub_city_name,
                           sc.code AS sub_city_code
                    FROM transport_requests tr
                    LEFT JOIN sub_cities sc ON sc.id = tr.sub_city_id
                    ORDER BY tr.created_at DESC LIMIT 10").ToList();
            }
            catch { }
        }
    }
}
