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

        // Unified Receipt Streams (Mahberat, Private, Outsource)
        public int MahberatBilledCount  { get; set; }
        public decimal MahberatBilledNet{ get; set; }
        public int MahberatPaidCount    { get; set; }
        public decimal MahberatPaidNet  { get; set; }

        public int PrivateBilledCount   { get; set; }
        public decimal PrivateBilledNet { get; set; }
        public int PrivatePaidCount     { get; set; }
        public decimal PrivatePaidNet   { get; set; }

        public int OutsourceBilledCount { get; set; }
        public decimal OutsourceBilledKg{ get; set; }
        public int OutsourcePaidCount   { get; set; }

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

                    if (st == "Paid")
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

            // ── Unified Receipt Streams (Mahberat / Private / Outsource) ──────
            try
            {
                decimal mahRate = 1.7m, landfillRate = 0.02m, servicePct = 1m;
                var sysSettings = Services.SystemSettingsHelper.GetSubmissionAndLandfillSettings(db);
                landfillRate = sysSettings.LandfillFeePerKg;

                var mr = db.QueryFirstOrDefault<string>("SELECT setting_value FROM system_settings WHERE setting_key='DefaultPricePerKg' LIMIT 1");
                if (decimal.TryParse(mr, System.Globalization.NumberStyles.Any, System.Globalization.CultureInfo.InvariantCulture, out var mVal) && mVal > 0) mahRate = mVal;

                var sf = db.QueryFirstOrDefault<string>("SELECT setting_value FROM system_settings WHERE setting_key='Mahberat_ServiceFeePct' LIMIT 1");
                if (decimal.TryParse(sf, System.Globalization.NumberStyles.Any, System.Globalization.CultureInfo.InvariantCulture, out var sVal) && sVal >= 0) servicePct = sVal;

                var mahRows = db.Query<dynamic>(@"
                    SELECT status, COUNT(*) AS cnt,
                           ROUND(SUM((COALESCE(kilogram,0)*@MahRate) - (COALESCE(kilogram,0)*@Landfill) - (COALESCE(kilogram,0)*@MahRate*(@Svc/100))), 2) AS net
                    FROM staff_receipts
                    WHERE status IN ('Billed','Paid','Closed')
                    GROUP BY status", new { MahRate = mahRate, Landfill = landfillRate, Svc = servicePct }).ToList();
                foreach (var r in mahRows)
                {
                    string st = (string)(r.status ?? "");
                    int cnt = (int)(r.cnt ?? 0);
                    decimal net = (decimal)(r.net ?? 0m);
                    if (st == "Billed") { MahberatBilledCount += cnt; MahberatBilledNet += net; }
                    else { MahberatPaidCount += cnt; MahberatPaidNet += net; }
                }

                var priRows = db.Query<dynamic>(@"
                    SELECT status, COUNT(*) AS cnt,
                           ROUND(SUM((COALESCE(kilogram,0)*COALESCE(NULLIF(price,0),@MahRate)) - (COALESCE(kilogram,0)*@Landfill)), 2) AS net
                    FROM private_company_receipts
                    WHERE status IN ('Billed','Paid','Closed')
                    GROUP BY status", new { MahRate = mahRate, Landfill = landfillRate }).ToList();
                foreach (var r in priRows)
                {
                    string st = (string)(r.status ?? "");
                    int cnt = (int)(r.cnt ?? 0);
                    decimal net = (decimal)(r.net ?? 0m);
                    if (st == "Billed") { PrivateBilledCount += cnt; PrivateBilledNet += net; }
                    else { PrivatePaidCount += cnt; PrivatePaidNet += net; }
                }

                var outRows = db.Query<dynamic>(@"
                    SELECT status, COUNT(*) AS cnt, COALESCE(SUM(kilogram),0) AS kg
                    FROM outsource_receipts
                    WHERE status IN ('Billed','Paid','Closed')
                    GROUP BY status").ToList();
                foreach (var r in outRows)
                {
                    string st = (string)(r.status ?? "");
                    int cnt = (int)(r.cnt ?? 0);
                    decimal kg = (decimal)(r.kg ?? 0m);
                    if (st == "Billed") { OutsourceBilledCount += cnt; OutsourceBilledKg += kg; }
                    else { OutsourcePaidCount += cnt; }
                }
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
                    WHERE tr.status IN ('Paid')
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
