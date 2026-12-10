using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using MySqlConnector;
using Dapper;

namespace CleaningManagmentSystem.Pages.Dashboard.CityManager
{
    public class SubCitiesModel : PageModel
    {
        private readonly string _cs;
        public SubCitiesModel(IConfiguration cfg)
            => _cs = cfg.GetConnectionString("DefaultConnection") ?? "";

        // ── Sub-city rows with stats ─────────────────────────────────────────
        public List<dynamic> SubCities { get; set; } = new();

        // ── City totals ──────────────────────────────────────────────────────
        public int     TotalSubCities   { get; set; }
        public int     TotalUsers       { get; set; }
        public int     TotalTransport   { get; set; }
        public int     TotalReceipts    { get; set; }
        public decimal TotalCost        { get; set; }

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

            // ── Per-sub-city aggregated stats ────────────────────────────────
            try
            {
                SubCities = db.Query<dynamic>(@"
                    SELECT
                        sc.id,
                        sc.name             AS sub_city_name,
                        sc.name_am          AS sub_city_name_am,
                        sc.code             AS sub_city_code,
                        sc.is_active,

                        -- Users
                        COUNT(DISTINCT u.id)  AS user_count,

                        -- Transport requests
                        COUNT(DISTINCT tr.id) AS transport_total,
                        SUM(CASE WHEN tr.status = 'PendingDispatcher' THEN 1 ELSE 0 END) AS tr_pending,
                        SUM(CASE WHEN tr.status IN
                            ('DriverAssigned','DriverAccepted','PickedUp',
                             'MahberatApprovedPickup','ReceiptSubmitted',
                             'MahberatVerified','StaffApproved')
                            THEN 1 ELSE 0 END) AS tr_in_progress,
                        SUM(CASE WHEN tr.status IN ('SubCityFinancePaid','Paid')
                            THEN 1 ELSE 0 END) AS tr_finance_paid,
                        SUM(CASE WHEN tr.status IN ('AgencyFinalPayment','Closed')
                            THEN 1 ELSE 0 END) AS tr_closed,
                        COALESCE(SUM(tr.transport_cost), 0) AS tr_total_cost,

                        -- Receipts
                        COUNT(DISTINCT sr.id) AS receipt_count,
                        COALESCE(SUM(sr.kilogram), 0)          AS receipt_kg,
                        COALESCE(SUM(sr.kilogram * sr.price), 0) AS receipt_amount

                    FROM sub_cities sc
                    LEFT JOIN users u
                        ON u.sub_city_id = sc.id AND u.is_active = 1
                    LEFT JOIN transport_requests tr
                        ON tr.sub_city_id = sc.id
                    LEFT JOIN staff_receipts sr
                        ON sr.sub_city_id = sc.id
                    GROUP BY sc.id, sc.name, sc.name_am, sc.code, sc.is_active
                    ORDER BY sc.name").ToList();

                TotalSubCities = SubCities.Count;
                TotalUsers     = SubCities.Sum(s => (int)(s.user_count      ?? 0));
                TotalTransport = SubCities.Sum(s => (int)(s.transport_total ?? 0));
                TotalReceipts  = SubCities.Sum(s => (int)(s.receipt_count   ?? 0));
                TotalCost      = SubCities.Sum(s => (decimal)(s.tr_total_cost ?? 0m));
            }
            catch { }
        }
    }
}
