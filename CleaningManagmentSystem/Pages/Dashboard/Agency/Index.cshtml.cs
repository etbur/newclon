using CleaningManagmentSystem.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using MySqlConnector;
using Dapper;

namespace CleaningManagmentSystem.Pages.Dashboard.Agency
{
    public class IndexModel : PageModel
    {
        private readonly string _cs;
        public IndexModel(IConfiguration cfg)
            => _cs = cfg.GetConnectionString("DefaultConnection") ?? "";

        public int PendingFinalPayment  { get; set; }  // SubCityFinancePaid awaiting Agency
        public int IssuedToday          { get; set; }  // Closed today
        public int TotalClosed          { get; set; }
        public int TotalSubCities       { get; set; }
        public decimal TotalAmountPaid  { get; set; }  // sum of transport_cost on Closed

        public List<dynamic> PendingItems { get; set; } = new();
        public List<dynamic> RecentClosed { get; set; } = new();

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

            // ── KPIs ─────────────────────────────────────────────────────────
            try
            {
                var stats = db.Query<dynamic>(@"
                    SELECT status, COUNT(*) AS cnt,
                           COALESCE(SUM(transport_cost),0) AS total_cost
                    FROM transport_requests
                    GROUP BY status").ToList();

                foreach (var s in stats)
                {
                    string st = (string)s.status;
                    int    cnt = (int)s.cnt;
                    decimal cost = (decimal)s.total_cost;

                    if (st == "SubCityFinancePaid" || st == "Paid")
                        PendingFinalPayment += cnt;

                    if (st == "Closed" || st == "AgencyFinalPayment")
                    {
                        TotalClosed     += cnt;
                        TotalAmountPaid += cost;
                    }
                }

                TotalSubCities = db.ExecuteScalar<int>(
                    "SELECT COUNT(*) FROM sub_cities WHERE is_active=1");

                IssuedToday = db.ExecuteScalar<int>(
                    "SELECT COUNT(*) FROM transport_requests WHERE DATE(closed_at)=CURDATE()");
            }
            catch { }

            // ── Pending items (SubCityFinancePaid) ────────────────────────────
            try
            {
                PendingItems = db.Query<dynamic>(@"
                    SELECT tr.id, tr.request_number, tr.status,
                           tr.mahberat_user_name, tr.pickup_location, tr.destination,
                           tr.driver_name, tr.vehicle_plate, tr.actual_kilogram,
                           tr.transport_cost, tr.paid_at,
                           tr.finance_staff_name, tr.transaction_number,
                           tr.created_at, tr.updated_at,
                           COALESCE(sc.name,'—') AS sub_city_name,
                           sc.code AS sub_city_code
                    FROM transport_requests tr
                    LEFT JOIN sub_cities sc ON sc.id = tr.sub_city_id
                    WHERE tr.status IN ('SubCityFinancePaid','Paid')
                    ORDER BY tr.updated_at DESC
                    LIMIT 200").ToList();
            }
            catch { }

            // ── Recent closed ─────────────────────────────────────────────────
            try
            {
                RecentClosed = db.Query<dynamic>(@"
                    SELECT tr.id, tr.request_number, tr.status,
                           tr.mahberat_user_name, tr.pickup_location, tr.destination,
                           tr.driver_name, tr.transport_cost,
                           tr.agency_transaction_number, tr.agency_staff_name,
                           tr.agency_paid_at, tr.closed_at,
                           COALESCE(sc.name,'—') AS sub_city_name
                    FROM transport_requests tr
                    LEFT JOIN sub_cities sc ON sc.id = tr.sub_city_id
                    WHERE tr.status IN ('Closed','AgencyFinalPayment')
                    ORDER BY tr.closed_at DESC
                    LIMIT 50").ToList();
            }
            catch { }
        }
    }
}
