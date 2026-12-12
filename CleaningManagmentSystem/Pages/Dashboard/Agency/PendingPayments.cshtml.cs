using CleaningManagmentSystem.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using MySqlConnector;
using Dapper;

namespace CleaningManagmentSystem.Pages.Dashboard.Agency
{
    public class PendingPaymentsModel : PageModel
    {
        private readonly string _cs;
        public PendingPaymentsModel(IConfiguration cfg)
            => _cs = cfg.GetConnectionString("DefaultConnection") ?? "";

        [BindProperty(SupportsGet = true)] public int?    SubCityId { get; set; }
        [BindProperty(SupportsGet = true)] public string? DateFrom  { get; set; }
        [BindProperty(SupportsGet = true)] public string? DateTo    { get; set; }

        public List<dynamic> SubCities    { get; set; } = new();
        public List<dynamic> PendingItems { get; set; } = new();
        public List<dynamic> OutsourceItems { get; set; } = new();
        public decimal       TotalPending { get; set; }
        public decimal       AgencyOutsourceRate { get; set; } = 1.7m;
        public decimal       OutsourceTotalKg    { get; set; }
        public decimal       OutsourceTotalGross { get; set; }
        public decimal       OutsourceTotalNet   { get; set; }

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

            var conditions = new List<string> { "tr.status IN ('Billed','SubCityFinancePaid','Paid')" };
            var param = new DynamicParameters();

            if (SubCityId.HasValue && SubCityId > 0)
            { conditions.Add("tr.sub_city_id=@ScId"); param.Add("ScId", SubCityId.Value); }

            if (!string.IsNullOrEmpty(DateFrom))
            { conditions.Add("tr.paid_at>=@Df"); param.Add("Df", DateFrom); }

            if (!string.IsNullOrEmpty(DateTo))
            { conditions.Add("tr.paid_at<=@Dt"); param.Add("Dt", DateTo + " 23:59:59"); }

            var where = "WHERE " + string.Join(" AND ", conditions);

            try
            {
                PendingItems = db.Query<dynamic>($@"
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
                    {where}
                    ORDER BY tr.updated_at DESC", param).ToList();

                TotalPending = PendingItems.Sum(r => (decimal)(r.transport_cost ?? 0m));

                var rateRaw = db.QueryFirstOrDefault<string>(
                    "SELECT setting_value FROM system_settings WHERE setting_key = 'AgencyOutsourceRatePerKg' LIMIT 1");
                if (decimal.TryParse(rateRaw, System.Globalization.NumberStyles.Any, System.Globalization.CultureInfo.InvariantCulture, out var agRate) && agRate > 0)
                    AgencyOutsourceRate = agRate;

                OutsourceItems = db.Query<dynamic>(@"
                    SELECT r.id,
                           COALESCE(NULLIF(TRIM(r.receipt_number), ''), CONCAT('OS-', r.id)) AS receipt_number,
                           COALESCE(NULLIF(TRIM(r.company_name), ''), oc.company_name, 'Outsource') AS company_name,
                           COALESCE(r.wereda_name, '') AS wereda_name,
                           COALESCE(r.driver_name, '') AS driver_name,
                           COALESCE(r.plate_number, '') AS plate_number,
                           COALESCE(r.kilogram, 0) AS kilogram,
                           ROUND(COALESCE(r.kilogram, 0) * @Rate, 2) AS gross_amount,
                           ROUND(COALESCE(r.kilogram, 0) * 0.02, 2) AS landfill_fee,
                           ROUND(COALESCE(r.kilogram, 0) * (@Rate - 0.02), 2) AS net_amount,
                           COALESCE(DATE_FORMAT(r.receipt_date, '%Y-%m-%d'), '') AS receipt_date,
                           COALESCE(r.status, 'Pending') AS status
                    FROM outsource_receipts r
                    LEFT JOIN outsource_companies oc ON oc.id = r.company_id
                    WHERE (r.status IS NULL OR r.status NOT IN ('Rejected', 'MahberatRejected'))
                    ORDER BY r.receipt_date DESC, r.id DESC
                    LIMIT 200", new { Rate = AgencyOutsourceRate }).ToList();

                OutsourceTotalKg    = OutsourceItems.Sum(r => (decimal)(r.kilogram ?? 0m));
                OutsourceTotalGross = OutsourceItems.Sum(r => (decimal)(r.gross_amount ?? 0m));
                OutsourceTotalNet   = OutsourceItems.Sum(r => (decimal)(r.net_amount ?? 0m));
            }
            catch { }
        }

        public IActionResult OnPostSaveOutsourceRate([FromForm] decimal ratePerKg)
        {
            var role = HttpContext.Session.GetString("UserRole");
            if (string.IsNullOrEmpty(role) ||
                (!RoleHelper.IsAgencyRole(role) && !RoleHelper.IsDevAdmin(role) && !role.Equals("superadmin", StringComparison.OrdinalIgnoreCase)))
                return RedirectToPage("/Login");

            if (ratePerKg > 0)
            {
                using var db = new MySqlConnection(_cs);
                db.Execute(@"
                    INSERT INTO system_settings (setting_key, setting_value)
                    VALUES ('AgencyOutsourceRatePerKg', @Val)
                    ON DUPLICATE KEY UPDATE setting_value = @Val",
                    new { Val = ratePerKg.ToString(System.Globalization.CultureInfo.InvariantCulture) });
            }
            return RedirectToPage();
        }

        public IActionResult OnPostMarkOutsourcePaid(int id)
        {
            var role = HttpContext.Session.GetString("UserRole");
            var userName = HttpContext.Session.GetString("UserName") ?? "Agency";
            if (string.IsNullOrEmpty(role) ||
                (!RoleHelper.IsAgencyRole(role) && !RoleHelper.IsDevAdmin(role) && !role.Equals("superadmin", StringComparison.OrdinalIgnoreCase)))
                return RedirectToPage("/Login");

            try
            {
                using var db = new MySqlConnection(_cs);
                db.Execute(
                    "UPDATE outsource_receipts SET status='Paid', approved_by=COALESCE(NULLIF(approved_by,''),@By), approved_at=COALESCE(approved_at, NOW()), updated_at=NOW() WHERE id=@Id",
                    new { Id = id, By = userName });
                db.Execute(
                    "UPDATE transport_requests SET status='Paid', paid_at=COALESCE(paid_at, NOW()), updated_at=NOW() WHERE id IN (SELECT transport_request_id FROM outsource_receipts WHERE id=@Id AND transport_request_id IS NOT NULL AND transport_request_id > 0)",
                    new { Id = id });
            }
            catch { }

            return RedirectToPage();
        }
    }
}
