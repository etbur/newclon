using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using MySqlConnector;
using Dapper;
using CleaningManagmentSystem.Models;

namespace CleaningManagmentSystem.Pages.Dashboard.Staff
{
    [IgnoreAntiforgeryToken]
    public class MahberatPaymentModel : PageModel
    {
        private readonly string _cs;
        public MahberatPaymentModel(IConfiguration cfg)
            => _cs = cfg.GetConnectionString("DefaultConnection") ?? "";

        public class PaymentRow
        {
            public int Id { get; set; }
            public string SourceTable { get; set; } = "";
            public string RefNumber { get; set; } = "";
            public string Date { get; set; } = "";
            public string Time { get; set; } = "";
            public string MahberatName { get; set; } = "";
            public string WeredaName { get; set; } = "";
            public string Route { get; set; } = "";
            public string VehiclePlate { get; set; } = "";
            public string VehicleType { get; set; } = "";
            public string DriverName { get; set; } = "";
            public string DriverRole { get; set; } = "";
            public string TripMode { get; set; } = "";
            public string Status { get; set; } = "";
            public decimal Kilogram { get; set; }
            public decimal PricePerKg { get; set; }
            public decimal TotalAmount { get; set; }
            public bool IsLateSubmission { get; set; }
        }

        public List<PaymentRow> Rows { get; set; } = new();
        public List<string> MahberatOptions { get; set; } = new();
        public List<string> DriverOptions { get; set; } = new();
        public List<string> VehicleOptions { get; set; } = new();
        public List<string> StatusOptions { get; set; } = new();

        [BindProperty(SupportsGet = true)] public string? FromDate { get; set; }
        [BindProperty(SupportsGet = true)] public string? ToDate { get; set; }
        public string? Message { get; set; }
        public bool IsSuccess { get; set; }
        public decimal SavedPenaltyFeePct { get; set; } = 0m;
        public decimal SavedServiceFeePct { get; set; } = 2m;
        public decimal SavedPenaltyEtb    { get; set; } = 0m;
        public decimal RatePerKg          { get; set; } = 0m;
        public decimal LandfillRate       { get; set; } = 0.02m;
        public decimal LandfillPenaltyPct { get; set; } = 0m;
        public decimal LandfillPenaltyEtb { get; set; } = 0m;
        public decimal LateSubmissionPenaltyPct { get; set; } = 0m;
        public decimal LateSubmissionPenaltyEtb { get; set; } = 0m;

        public class FeeSetting
        {
            public decimal PenaltyFeePct   { get; set; }
            public decimal ServiceFeePct   { get; set; }
            public decimal PenaltyEtb      { get; set; }
            public decimal OtherPenaltyEtb { get; set; }
            public string? AppliedAt       { get; set; }
            public string? AppliedBy       { get; set; }
        }
        public Dictionary<string, FeeSetting> MahberatFeeOverrides { get; set; } = new(StringComparer.OrdinalIgnoreCase);

        public int TotalTrips => Rows.Count;
        public decimal TotalKg => Rows.Sum(r => r.Kilogram);
        public decimal TotalAmount => Rows.Sum(r => r.TotalAmount);
        public int PaidCount => Rows.Count(r => r.Status is "Paid" or "Closed");
        public int PendingCount => Rows.Count - PaidCount;

        public IActionResult OnGet()
        {
            var userName = HttpContext.Session.GetString("UserName");
            var userRole = HttpContext.Session.GetString("UserRole");
            if (string.IsNullOrEmpty(userName) || !RoleHelper.IsStaffRole(userRole))
                return RedirectToPage("/Login");

            if (TempData["PaymentMessage"] is string pm && !string.IsNullOrEmpty(pm))
            {
                Message = pm;
                IsSuccess = true;
            }
            LoadFeeSettings();
            LoadRows();
            return Page();
        }

        private void LoadFeeSettings()
        {
            try
            {
                using var conn = new MySqlConnection(_cs);
                var priceRaw = conn.QueryFirstOrDefault<string>(
                    "SELECT setting_value FROM system_settings WHERE setting_key IN ('DefaultPricePerKg','price_per_kg') ORDER BY FIELD(setting_key,'DefaultPricePerKg','price_per_kg') LIMIT 1");
                if (decimal.TryParse(priceRaw, System.Globalization.NumberStyles.Any, System.Globalization.CultureInfo.InvariantCulture, out var prVal) && prVal > 0m)
                    RatePerKg = prVal;

                var sysSettings = Services.SystemSettingsHelper.GetSubmissionAndLandfillSettings(conn);
                LandfillRate = sysSettings.LandfillFeePerKg;
                LandfillPenaltyPct = sysSettings.LandfillPenaltyPct;
                LandfillPenaltyEtb = sysSettings.LandfillPenaltyEtb;
                LateSubmissionPenaltyPct = sysSettings.LateSubmissionPenaltyPct;
                LateSubmissionPenaltyEtb = sysSettings.LateSubmissionPenaltyEtb;
                var inv = System.Globalization.CultureInfo.InvariantCulture;
                var pf = conn.QueryFirstOrDefault<string>("SELECT setting_value FROM system_settings WHERE setting_key = 'Mahberat_PenaltyFeePct' LIMIT 1");
                if (decimal.TryParse(pf, System.Globalization.NumberStyles.Any, inv, out var pfVal)) SavedPenaltyFeePct = pfVal;
                var sf = conn.QueryFirstOrDefault<string>("SELECT setting_value FROM system_settings WHERE setting_key = 'Mahberat_ServiceFeePct' LIMIT 1");
                if (decimal.TryParse(sf, System.Globalization.NumberStyles.Any, inv, out var sfVal)) SavedServiceFeePct = sfVal;
                var pe = conn.QueryFirstOrDefault<string>("SELECT setting_value FROM system_settings WHERE setting_key = 'Mahberat_PenaltyEtb' LIMIT 1");
                if (decimal.TryParse(pe, System.Globalization.NumberStyles.Any, inv, out var peVal)) SavedPenaltyEtb = peVal;

                var overrides = conn.Query<(string setting_key, string setting_value)>(
                    "SELECT setting_key, setting_value FROM system_settings WHERE setting_key LIKE 'MahberatFee_%'");
                foreach (var ov in overrides)
                {
                    var name = ov.setting_key.Substring("MahberatFee_".Length);
                    if (string.IsNullOrWhiteSpace(name) || string.IsNullOrWhiteSpace(ov.setting_value)) continue;
                    try
                    {
                        var parsed = System.Text.Json.JsonSerializer.Deserialize<FeeSetting>(ov.setting_value);
                        if (parsed != null) MahberatFeeOverrides[name] = parsed;
                    }
                    catch { }
                }
            }
            catch { /* system_settings may not exist yet */ }
        }

        public async Task<IActionResult> OnPostSaveFeesAsync([FromForm] string? targetMahberat, [FromForm] decimal penaltyFeePct, [FromForm] decimal serviceFeePct, [FromForm] decimal penaltyEtb, [FromForm] decimal otherPenaltyEtb = 0m)
        {
            var userRole = HttpContext.Session.GetString("UserRole");
            if (!RoleHelper.IsStaffRole(userRole))
                return new JsonResult(new { success = false, message = "Unauthorized" });

            using var conn = new MySqlConnection(_cs);
            var inv = System.Globalization.CultureInfo.InvariantCulture;
            var pf = Math.Clamp(penaltyFeePct, 0m, 100m);
            var sf = Math.Clamp(serviceFeePct, 0m, 100m);
            var pe = Math.Max(0m, penaltyEtb);
            var ope = Math.Max(0m, otherPenaltyEtb);
            var isApplied = pf > 0m || pe > 0m;
            var appliedAt = isApplied ? DateTime.Now.ToString("yyyy-MM-dd HH:mm") : null;
            var appliedBy = isApplied ? (HttpContext.Session.GetString("UserName") ?? "") : null;

            if (!string.IsNullOrWhiteSpace(targetMahberat) && targetMahberat != "__ALL__")
            {
                var key = "MahberatFee_" + targetMahberat.Trim();
                var json = System.Text.Json.JsonSerializer.Serialize(new FeeSetting
                {
                    PenaltyFeePct = pf,
                    ServiceFeePct = sf,
                    PenaltyEtb = pe,
                    OtherPenaltyEtb = ope,
                    AppliedAt = appliedAt,
                    AppliedBy = appliedBy
                });
                await conn.ExecuteAsync(
                    "INSERT INTO system_settings (setting_key, setting_value) VALUES (@K, @V) ON DUPLICATE KEY UPDATE setting_value = @V;",
                    new { K = key, V = json });
            }
            else
            {
                await conn.ExecuteAsync(@"
                    INSERT INTO system_settings (setting_key, setting_value) VALUES ('Mahberat_PenaltyFeePct', @V1) ON DUPLICATE KEY UPDATE setting_value = @V1;
                    INSERT INTO system_settings (setting_key, setting_value) VALUES ('Mahberat_ServiceFeePct', @V2) ON DUPLICATE KEY UPDATE setting_value = @V2;
                    INSERT INTO system_settings (setting_key, setting_value) VALUES ('Mahberat_PenaltyEtb', @V3) ON DUPLICATE KEY UPDATE setting_value = @V3;",
                    new
                    {
                        V1 = pf.ToString(inv),
                        V2 = sf.ToString(inv),
                        V3 = pe.ToString(inv)
                    });
            }

            return new JsonResult(new { success = true, appliedAt, appliedBy });
        }

        public IActionResult OnPostMarkPaid(string sourceTable, int id)
        {
            var userName = HttpContext.Session.GetString("UserName");
            var userRole = HttpContext.Session.GetString("UserRole");
            if (string.IsNullOrEmpty(userName) || !RoleHelper.IsStaffRole(userRole))
                return RedirectToPage("/Login");

            try
            {
                ApplyStatusUpdate(sourceTable, id, "Paid", userName);
                Message = $"Record #{id} marked as Paid.";
                IsSuccess = true;
            }
            catch (Exception ex)
            {
                Message = $"Error updating payment: {ex.Message}";
                IsSuccess = false;
            }

            if (TempData["PaymentMessage"] is string pm && !string.IsNullOrEmpty(pm))
            {
                Message = pm;
                IsSuccess = true;
            }
            LoadFeeSettings();
            LoadRows();
            return Page();
        }

        public IActionResult OnPostMarkClosed(string sourceTable, int id)
        {
            var userName = HttpContext.Session.GetString("UserName");
            var userRole = HttpContext.Session.GetString("UserRole");
            if (string.IsNullOrEmpty(userName) || !RoleHelper.IsStaffRole(userRole))
                return RedirectToPage("/Login");

            try
            {
                ApplyStatusUpdate(sourceTable, id, "Closed", userName);
                Message = $"Record #{id} marked as Closed.";
                IsSuccess = true;
            }
            catch (Exception ex)
            {
                Message = $"Error closing record: {ex.Message}";
                IsSuccess = false;
            }

            if (TempData["PaymentMessage"] is string pm && !string.IsNullOrEmpty(pm))
            {
                Message = pm;
                IsSuccess = true;
            }
            LoadFeeSettings();
            LoadRows();
            return Page();
        }

        public IActionResult OnPostUpdateStatus([FromForm] string sourceTable, [FromForm] int id, [FromForm] string targetStatus)
        {
            var userName = HttpContext.Session.GetString("UserName");
            var userRole = HttpContext.Session.GetString("UserRole");
            if (string.IsNullOrEmpty(userName) || !RoleHelper.IsStaffRole(userRole))
                return new JsonResult(new { success = false, message = "Unauthorized" });

            if (targetStatus != "Closed")
                return new JsonResult(new { success = false, message = "Only Agency can mark receipts as Paid." });

            try
            {
                ApplyStatusUpdate(sourceTable, id, targetStatus, userName);
                return new JsonResult(new { success = true, status = targetStatus });
            }
            catch (Exception ex)
            {
                return new JsonResult(new { success = false, message = ex.Message });
            }
        }

        private void ApplyStatusUpdate(string sourceTable, int id, string targetStatus, string userName)
        {
            using var conn = new MySqlConnection(_cs);
            if (sourceTable == "transport_requests")
            {
                if (targetStatus == "Paid")
                {
                    conn.Execute(
                        "UPDATE transport_requests SET status='Paid', paid_at=COALESCE(paid_at, NOW()), updated_at=NOW() WHERE id=@Id",
                        new { Id = id });
                    conn.Execute(
                        "UPDATE staff_receipts SET status='Paid', approved_by=COALESCE(NULLIF(approved_by,''),@By), approved_at=COALESCE(approved_at, NOW()), updated_at=NOW() WHERE transport_request_id=@Id",
                        new { Id = id, By = userName });
                }
                else if (targetStatus == "Closed")
                {
                    conn.Execute(
                        "UPDATE transport_requests SET status='Closed', closed_at=COALESCE(closed_at, NOW()), updated_at=NOW() WHERE id=@Id",
                        new { Id = id });
                    conn.Execute(
                        "UPDATE staff_receipts SET status='Closed', updated_at=NOW() WHERE transport_request_id=@Id",
                        new { Id = id });
                }
            }
            else if (sourceTable == "staff_receipts")
            {
                if (targetStatus == "Paid")
                {
                    conn.Execute(
                        "UPDATE staff_receipts SET status='Paid', approved_by=COALESCE(NULLIF(approved_by,''),@By), approved_at=COALESCE(approved_at, NOW()), updated_at=NOW() WHERE id=@Id",
                        new { Id = id, By = userName });
                    conn.Execute(
                        "UPDATE transport_requests SET status='Paid', paid_at=COALESCE(paid_at, NOW()), updated_at=NOW() WHERE id IN (SELECT transport_request_id FROM staff_receipts WHERE id=@Id AND transport_request_id IS NOT NULL AND transport_request_id > 0)",
                        new { Id = id });
                }
                else if (targetStatus == "Closed")
                {
                    conn.Execute(
                        "UPDATE staff_receipts SET status='Closed', updated_at=NOW() WHERE id=@Id",
                        new { Id = id });
                    conn.Execute(
                        "UPDATE transport_requests SET status='Closed', closed_at=COALESCE(closed_at, NOW()), updated_at=NOW() WHERE id IN (SELECT transport_request_id FROM staff_receipts WHERE id=@Id AND transport_request_id IS NOT NULL AND transport_request_id > 0)",
                        new { Id = id });
                }
            }
            else if (sourceTable == "outsource_receipts")
            {
                if (targetStatus == "Closed")
                {
                    conn.Execute(
                        "UPDATE outsource_receipts SET status='Closed', updated_at=NOW() WHERE id=@Id",
                        new { Id = id });
                }
            }
        }

        private void LoadRows()
        {
            using var conn = new MySqlConnection(_cs);
            Services.SystemSettingsHelper.EnsureEscalationColumnsAsync(conn).GetAwaiter().GetResult();
            var dateWhereTr = "";
            var dateWhereSr = "";
            var dateWhereOr = "";
            if (!string.IsNullOrWhiteSpace(FromDate))
            {
                dateWhereTr += " AND DATE(COALESCE(tr.requested_date, tr.created_at)) >= @FromDate";
                dateWhereSr += " AND DATE(COALESCE(sr.receipt_date, sr.registered_at)) >= @FromDate";
                dateWhereOr += " AND DATE(COALESCE(o.receipt_date, o.registered_at)) >= @FromDate";
            }
            if (!string.IsNullOrWhiteSpace(ToDate))
            {
                dateWhereTr += " AND DATE(COALESCE(tr.requested_date, tr.created_at)) <= @ToDate";
                dateWhereSr += " AND DATE(COALESCE(sr.receipt_date, sr.registered_at)) <= @ToDate";
                dateWhereOr += " AND DATE(COALESCE(o.receipt_date, o.registered_at)) <= @ToDate";
            }

            // All Mahberat transport requests (including trips picked up by outsource drivers)
            var trSql = $@"
                SELECT tr.id AS Id,
                       'transport_requests' AS SourceTable,
                       COALESCE(NULLIF(TRIM(tr.receipt_number), ''), tr.request_number, CONCAT('TR-', tr.id)) AS RefNumber,
                       DATE_FORMAT(COALESCE(tr.requested_date, tr.created_at), '%Y-%m-%d') AS Date,
                       COALESCE(NULLIF(TRIM(tr.requested_time), ''), DATE_FORMAT(COALESCE(tr.requested_date, tr.created_at), '%H:%i')) AS Time,
                       COALESCE(NULLIF(TRIM(tr.mahberat_name), ''), m.name, tr.mahberat_user_name, 'Mahberat') AS MahberatName,
                       COALESCE(NULLIF(TRIM(m.wereda_name), ''), NULLIF(TRIM(tr.pickup_location), ''), 'Wereda') AS WeredaName,
                       CONCAT(COALESCE(tr.pickup_location, '—'), ' → ', COALESCE(tr.destination, '—')) AS Route,
                       COALESCE(NULLIF(TRIM(tr.vehicle_plate), ''), v.plate_number, '—') AS VehiclePlate,
                       COALESCE(NULLIF(TRIM(tr.vehicle_category), ''), v.vehicle_type, 'Vehicle') AS VehicleType,
                       COALESCE(NULLIF(TRIM(tr.driver_name), ''), du.name, 'Unassigned') AS DriverName,
                       COALESCE(du.role, 'driver') AS DriverRole,
                       CASE
                           WHEN LOWER(TRIM(COALESCE(du.role, ''))) = 'outsource_driver' THEN 'Outsource Driver Pickup'
                           ELSE 'Transport Request'
                       END AS TripMode,
                       COALESCE(tr.status, 'Pending') AS Status,
                       CAST(COALESCE(tr.actual_kilogram, 0) AS DECIMAL(18,2)) AS Kilogram,
                       CAST(CASE WHEN COALESCE(tr.actual_kilogram, 0) > 0 AND COALESCE(tr.transport_cost, 0) > 0
                                 THEN tr.transport_cost / tr.actual_kilogram ELSE 0 END AS DECIMAL(18,4)) AS PricePerKg,
                       CAST(COALESCE(tr.transport_cost, 0) AS DECIMAL(18,2)) AS TotalAmount,
                       (COALESCE(tr.is_late_submission, 0) = 1) AS IsLateSubmission
                FROM transport_requests tr
                LEFT JOIN mahberats m ON m.id = tr.mahberat_id OR m.user_id = tr.mahberat_user_id OR ((tr.mahberat_id IS NULL OR tr.mahberat_id = 0) AND LOWER(TRIM(m.name)) = LOWER(TRIM(tr.mahberat_name)))
                LEFT JOIN users du ON du.id = tr.driver_user_id
                LEFT JOIN vehicles v ON v.id = tr.vehicle_id
                WHERE (tr.mahberat_id IS NOT NULL OR tr.mahberat_user_id IS NOT NULL OR NULLIF(TRIM(tr.mahberat_name), '') IS NOT NULL)
                  AND tr.status = 'Billed'
                  AND NOT EXISTS (SELECT 1 FROM staff_receipts sr2 WHERE sr2.transport_request_id = tr.id)
                  AND NOT EXISTS (SELECT 1 FROM outsource_receipts o2 WHERE o2.transport_request_id = tr.id)
                  {dateWhereTr}";

            // All Billed / Paid / Closed Mahberat receipts (both direct and transport-request linked, Mahberat & Outsource drivers)
            var srSql = $@"
                SELECT sr.id AS Id,
                       'staff_receipts' AS SourceTable,
                       COALESCE(NULLIF(TRIM(sr.receipt_number), ''), CONCAT('SR-', sr.id)) AS RefNumber,
                       DATE_FORMAT(COALESCE(sr.receipt_date, sr.registered_at), '%Y-%m-%d') AS Date,
                       COALESCE(TIME_FORMAT(sr.receipt_time, '%H:%i'), '—') AS Time,
                       COALESCE(NULLIF(TRIM(sr.mahberat_name), ''), m.name, 'Mahberat') AS MahberatName,
                       COALESCE(NULLIF(TRIM(m.wereda_name), ''), NULLIF(TRIM(sr.wereda_name), ''), 'Wereda') AS WeredaName,
                       COALESCE(NULLIF(TRIM(sr.wereda_name), ''), 'Direct Receipt') AS Route,
                       COALESCE(NULLIF(TRIM(sr.plate_number), ''), v.plate_number, '—') AS VehiclePlate,
                       COALESCE(v.vehicle_type, 'Vehicle') AS VehicleType,
                       COALESCE(NULLIF(TRIM(sr.driver_name), ''), d.full_name, du.name, 'Driver') AS DriverName,
                       COALESCE(du.role, 'driver') AS DriverRole,
                       CASE
                           WHEN LOWER(TRIM(COALESCE(du.role, ''))) = 'outsource_driver' THEN 'Outsource Driver Pickup'
                           WHEN sr.transport_request_id IS NOT NULL AND sr.transport_request_id > 0 THEN 'Transport Request'
                           ELSE 'Direct Receipt'
                       END AS TripMode,
                       COALESCE(sr.status, 'Pending') AS Status,
                       CAST(COALESCE(sr.kilogram, 0) AS DECIMAL(18,2)) AS Kilogram,
                       CAST(COALESCE(sr.price, 0) AS DECIMAL(18,4)) AS PricePerKg,
                       CAST(COALESCE(sr.total_price, sr.kilogram * sr.price, 0) AS DECIMAL(18,2)) AS TotalAmount,
                       (COALESCE(sr.is_late_submission, 0) = 1) AS IsLateSubmission
                FROM staff_receipts sr
                LEFT JOIN mahberats m ON m.id = sr.mahberat_id OR ((sr.mahberat_id IS NULL OR sr.mahberat_id = 0) AND LOWER(TRIM(m.name)) = LOWER(TRIM(sr.mahberat_name)))
                LEFT JOIN vehicles v ON v.id = sr.vehicle_id
                LEFT JOIN drivers d ON d.id = sr.driver_id
                LEFT JOIN users du ON du.id = sr.driver_id
                WHERE (sr.mahberat_id IS NOT NULL OR NULLIF(TRIM(sr.mahberat_name), '') IS NOT NULL)
                  AND sr.status = 'Billed'
                  {dateWhereSr}";

            // Billed outsource receipts (Mahberat pickup fulfilled by outsource driver)
            var orSql = $@"
                SELECT o.id AS Id,
                       'outsource_receipts' AS SourceTable,
                       COALESCE(NULLIF(TRIM(o.receipt_number), ''), tr.request_number, CONCAT('OS-', o.id)) AS RefNumber,
                       DATE_FORMAT(COALESCE(o.receipt_date, o.registered_at), '%Y-%m-%d') AS Date,
                       COALESCE(TIME_FORMAT(o.receipt_time, '%H:%i'), '—') AS Time,
                       COALESCE(NULLIF(TRIM(tr.mahberat_name), ''), m.name, dm.name, NULLIF(TRIM(o.wereda_name), ''), NULLIF(TRIM(o.company_name), ''), 'Mahberat') AS MahberatName,
                       COALESCE(NULLIF(TRIM(m.wereda_name), ''), NULLIF(TRIM(dm.wereda_name), ''), NULLIF(TRIM(o.wereda_name), ''), NULLIF(TRIM(tr.pickup_location), ''), 'Wereda') AS WeredaName,
                       COALESCE(NULLIF(TRIM(tr.pickup_location), ''), NULLIF(TRIM(o.wereda_name), ''), 'Outsource Pickup') AS Route,
                       COALESCE(NULLIF(TRIM(o.plate_number), ''), tr.vehicle_plate, '—') AS VehiclePlate,
                       COALESCE(NULLIF(TRIM(tr.vehicle_category), ''), 'Outsource') AS VehicleType,
                       COALESCE(NULLIF(TRIM(o.driver_name), ''), du.name, 'Driver') AS DriverName,
                       'outsource_driver' AS DriverRole,
                       'Outsource Driver Pickup' AS TripMode,
                       COALESCE(o.status, 'Billed') AS Status,
                       CAST(COALESCE(o.kilogram, 0) AS DECIMAL(18,2)) AS Kilogram,
                       CAST(COALESCE(o.price, 0) AS DECIMAL(18,4)) AS PricePerKg,
                       CAST(ROUND(COALESCE(o.kilogram, 0) * COALESCE(o.price, 0), 2) AS DECIMAL(18,2)) AS TotalAmount,
                       (COALESCE(o.is_late_submission, 0) = 1) AS IsLateSubmission
                FROM outsource_receipts o
                LEFT JOIN transport_requests tr ON tr.id = o.transport_request_id
                LEFT JOIN mahberats m ON m.id = tr.mahberat_id OR m.user_id = tr.mahberat_user_id OR ((tr.mahberat_id IS NULL OR tr.mahberat_id = 0) AND LOWER(TRIM(m.name)) = LOWER(TRIM(tr.mahberat_name)))
                LEFT JOIN users du ON du.id = COALESCE(o.driver_id, tr.driver_user_id)
                LEFT JOIN mahberats dm ON dm.id = du.mahberat_id
                WHERE o.status = 'Billed'
                  {dateWhereOr}";

            var param = new { FromDate, ToDate };
            var combined = conn.Query<PaymentRow>(trSql, param).ToList();
            combined.AddRange(conn.Query<PaymentRow>(srSql, param));
            combined.AddRange(conn.Query<PaymentRow>(orSql, param));

            Rows = combined.OrderByDescending(r => r.Date).ThenByDescending(r => r.Id).ToList();
            MahberatOptions = Rows.Select(r => r.MahberatName).Where(s => !string.IsNullOrWhiteSpace(s)).Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(s => s).ToList();
            DriverOptions   = Rows.Select(r => r.DriverName).Where(s => !string.IsNullOrWhiteSpace(s)).Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(s => s).ToList();
            VehicleOptions  = Rows.Select(r => r.VehiclePlate).Where(s => !string.IsNullOrWhiteSpace(s) && s != "—").Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(s => s).ToList();
            StatusOptions   = Rows.Select(r => r.Status).Where(s => !string.IsNullOrWhiteSpace(s)).Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(s => s).ToList();
        }
    }
}
