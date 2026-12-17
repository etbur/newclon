using CleaningManagmentSystem.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using MySqlConnector;
using Dapper;

namespace CleaningManagmentSystem.Pages.Dashboard.Agency
{
    public class PaymentHistoryModel : PageModel
    {
        private readonly string _cs;
        public PaymentHistoryModel(IConfiguration cfg)
            => _cs = cfg.GetConnectionString("DefaultConnection") ?? "";

        [BindProperty(SupportsGet = true)] public int?    SubCityId { get; set; }
        [BindProperty(SupportsGet = true)] public string? DateFrom  { get; set; }
        [BindProperty(SupportsGet = true)] public string? DateTo    { get; set; }

        public List<dynamic> SubCities    { get; set; } = new();
        public List<dynamic> ClosedItems  { get; set; } = new();
        public List<dynamic> MahberatPaid { get; set; } = new();
        public List<dynamic> PrivatePaid  { get; set; } = new();
        public List<dynamic> OutsourcePaid{ get; set; } = new();
        public int    TotalCount          { get; set; }
        public decimal TotalAmount        { get; set; }
        public decimal MahberatPaidTotal  { get; set; }
        public decimal PrivatePaidTotal   { get; set; }
        public decimal OutsourcePaidTotal { get; set; }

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

            var conditions = new List<string> { "tr.status IN ('Closed','AgencyFinalPayment')" };
            var param = new DynamicParameters();

            if (SubCityId.HasValue && SubCityId > 0)
            { conditions.Add("tr.sub_city_id=@ScId"); param.Add("ScId", SubCityId.Value); }

            if (!string.IsNullOrEmpty(DateFrom))
            { conditions.Add("tr.closed_at>=@Df"); param.Add("Df", DateFrom); }

            if (!string.IsNullOrEmpty(DateTo))
            { conditions.Add("tr.closed_at<=@Dt"); param.Add("Dt", DateTo + " 23:59:59"); }

            var where = "WHERE " + string.Join(" AND ", conditions);

            try
            {
                ClosedItems = db.Query<dynamic>($@"
                    SELECT tr.id, tr.request_number,
                           tr.mahberat_user_name, tr.pickup_location, tr.destination,
                           tr.driver_name, tr.actual_kilogram, tr.transport_cost,
                           tr.transaction_number, tr.paid_at,
                           tr.agency_staff_name, tr.agency_transaction_number,
                           tr.agency_paid_at, tr.agency_notes, tr.closed_at,
                           COALESCE(sc.name,'—') AS sub_city_name, sc.code AS sub_city_code
                    FROM transport_requests tr
                    LEFT JOIN sub_cities sc ON sc.id = tr.sub_city_id
                    {where}
                    ORDER BY tr.closed_at DESC
                    LIMIT 1000", param).ToList();

                TotalCount  = ClosedItems.Count;
                TotalAmount = ClosedItems.Sum(r => (decimal)(r.transport_cost ?? 0m));
            }
            catch { }

            try
            {
                decimal mahRate = 1.7m, landfillRate = 0.02m, servicePct = 1m, agOsRate = 0m;
                var sysSettings = Services.SystemSettingsHelper.GetSubmissionAndLandfillSettings(db);
                landfillRate = sysSettings.LandfillFeePerKg;

                var mr = db.QueryFirstOrDefault<string>("SELECT setting_value FROM system_settings WHERE setting_key='DefaultPricePerKg' LIMIT 1");
                if (decimal.TryParse(mr, System.Globalization.NumberStyles.Any, System.Globalization.CultureInfo.InvariantCulture, out var mVal) && mVal > 0) mahRate = mVal;

                var sf = db.QueryFirstOrDefault<string>("SELECT setting_value FROM system_settings WHERE setting_key='Mahberat_ServiceFeePct' LIMIT 1");
                if (decimal.TryParse(sf, System.Globalization.NumberStyles.Any, System.Globalization.CultureInfo.InvariantCulture, out var sVal) && sVal >= 0) servicePct = sVal;

                var osr = db.QueryFirstOrDefault<string>("SELECT setting_value FROM system_settings WHERE setting_key='AgencyOutsourceLoadRatePerKg' LIMIT 1");
                if (decimal.TryParse(osr, System.Globalization.NumberStyles.Any, System.Globalization.CultureInfo.InvariantCulture, out var oVal) && oVal >= 0) agOsRate = oVal;

                var rParam = new DynamicParameters();
                var rConds = new List<string> { "status IN ('Paid','Closed')" };
                if (!string.IsNullOrEmpty(DateFrom)) { rConds.Add("COALESCE(approved_at, receipt_date) >= @Df"); rParam.Add("Df", DateFrom); }
                if (!string.IsNullOrEmpty(DateTo))   { rConds.Add("COALESCE(approved_at, receipt_date) <= @Dt"); rParam.Add("Dt", DateTo + " 23:59:59"); }
                var rWhere = "WHERE " + string.Join(" AND ", rConds);

                rParam.Add("MahRate", mahRate);
                rParam.Add("Landfill", landfillRate);
                rParam.Add("Svc", servicePct);
                rParam.Add("OsRate", agOsRate);

                foreach (var tbl in new[] { "staff_receipts", "private_company_receipts", "outsource_receipts" })
                {
                    foreach (var ddl in new[] {
                        $"ALTER TABLE {tbl} ADD COLUMN agency_transaction_number VARCHAR(100) NULL",
                        $"ALTER TABLE {tbl} ADD COLUMN agency_payment_method VARCHAR(50) NULL"
                    }) { try { db.Execute(ddl); } catch { } }
                }

                MahberatPaid = db.Query<dynamic>($@"
                    SELECT sr.id, COALESCE(NULLIF(TRIM(sr.receipt_number),''), CONCAT('SR-',sr.id)) AS receipt_number,
                           COALESCE(NULLIF(TRIM(sr.mahberat_name),''), m.name, 'Mahberat') AS entity_name,
                           COALESCE(sr.wereda_name,'—') AS wereda_name,
                           COALESCE(sr.driver_name,'—') AS driver_name,
                           COALESCE(sr.kilogram,0) AS kilogram,
                           ROUND((COALESCE(sr.kilogram,0)*@MahRate) - (COALESCE(sr.kilogram,0)*@Landfill) - (COALESCE(sr.kilogram,0)*@MahRate*(@Svc/100)), 2) AS net_amount,
                           COALESCE(NULLIF(sr.agency_transaction_number,''), '—') AS txn_number,
                           COALESCE(NULLIF(sr.agency_payment_method,''), '—') AS payment_method,
                           COALESCE(sr.approved_by,'—') AS approved_by,
                           COALESCE(sr.approved_at, sr.receipt_date) AS paid_date,
                           sr.status
                    FROM staff_receipts sr
                    LEFT JOIN mahberats m ON m.id = sr.mahberat_id
                    {rWhere.Replace("status", "sr.status").Replace("approved_at", "sr.approved_at").Replace("receipt_date", "sr.receipt_date")}
                    ORDER BY COALESCE(sr.approved_at, sr.receipt_date) DESC LIMIT 500", rParam).ToList();
                MahberatPaidTotal = MahberatPaid.Sum(x => (decimal)(x.net_amount ?? 0m));

                PrivatePaid = db.Query<dynamic>($@"
                    SELECT pr.id, COALESCE(NULLIF(TRIM(pr.receipt_number),''), CONCAT('PR-',pr.id)) AS receipt_number,
                           COALESCE(NULLIF(TRIM(pr.company_name),''), pc.company_name, 'Private Company') AS entity_name,
                           COALESCE(pr.wereda_name,'—') AS wereda_name,
                           COALESCE(pr.driver_name,'—') AS driver_name,
                           COALESCE(pr.kilogram,0) AS kilogram,
                           ROUND((COALESCE(pr.kilogram,0)*COALESCE(NULLIF(pr.price,0),@MahRate)) - (COALESCE(pr.kilogram,0)*@Landfill), 2) AS net_amount,
                           COALESCE(NULLIF(pr.agency_transaction_number,''), '—') AS txn_number,
                           COALESCE(NULLIF(pr.agency_payment_method,''), '—') AS payment_method,
                           COALESCE(pr.approved_by,'—') AS approved_by,
                           COALESCE(pr.approved_at, pr.receipt_date) AS paid_date,
                           pr.status
                    FROM private_company_receipts pr
                    LEFT JOIN private_cleaning_companies pc ON pc.id = pr.company_id
                    {rWhere.Replace("status", "pr.status").Replace("approved_at", "pr.approved_at").Replace("receipt_date", "pr.receipt_date")}
                    ORDER BY COALESCE(pr.approved_at, pr.receipt_date) DESC LIMIT 500", rParam).ToList();
                PrivatePaidTotal = PrivatePaid.Sum(x => (decimal)(x.net_amount ?? 0m));

                OutsourcePaid = db.Query<dynamic>($@"
                    SELECT r.id, COALESCE(NULLIF(TRIM(r.receipt_number),''), CONCAT('OS-',r.id)) AS receipt_number,
                           COALESCE(NULLIF(TRIM(r.company_name),''), oc.company_name, 'Outsource') AS entity_name,
                           COALESCE(NULLIF(TRIM(tr.pickup_location),''), r.wereda_name, '—') AS wereda_name,
                           COALESCE(r.driver_name,'—') AS driver_name,
                           COALESCE(r.kilogram,0) AS kilogram,
                           CASE
                               WHEN rr.id IS NOT NULL THEN ROUND((rr.distance_km*rr.rate_per_km) + (COALESCE(r.kilogram,0)*rr.rate_per_kg) + rr.base_fee, 2)
                               WHEN COALESCE(tr.transport_cost,0) > 0 THEN ROUND(tr.transport_cost, 2)
                               ELSE ROUND(COALESCE(r.kilogram,0)*@OsRate, 2)
                           END AS net_amount,
                           COALESCE(NULLIF(r.agency_transaction_number,''), '—') AS txn_number,
                           COALESCE(NULLIF(r.agency_payment_method,''), '—') AS payment_method,
                           COALESCE(r.approved_by,'—') AS approved_by,
                           COALESCE(r.approved_at, r.receipt_date) AS paid_date,
                           r.status
                    FROM outsource_receipts r
                    LEFT JOIN outsource_companies oc ON oc.id = r.company_id
                    LEFT JOIN transport_requests tr ON tr.id = r.transport_request_id
                    LEFT JOIN outsource_route_rates rr ON rr.is_active = 1
                        AND LOWER(TRIM(rr.pickup_location)) = LOWER(TRIM(COALESCE(NULLIF(TRIM(tr.pickup_location),''), r.wereda_name, '')))
                        AND LOWER(TRIM(rr.destination)) = LOWER(TRIM(COALESCE(tr.destination, '')))
                    {rWhere.Replace("status", "r.status").Replace("approved_at", "r.approved_at").Replace("receipt_date", "r.receipt_date")}
                    ORDER BY COALESCE(r.approved_at, r.receipt_date) DESC LIMIT 500", rParam).ToList();
                OutsourcePaidTotal = OutsourcePaid.Sum(x => (decimal)(x.net_amount ?? 0m));
            }
            catch { }
        }
    }
}
