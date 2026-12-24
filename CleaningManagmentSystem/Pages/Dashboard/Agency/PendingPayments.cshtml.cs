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

        [TempData] public string? Message   { get; set; }
        [TempData] public bool    IsSuccess { get; set; }

        public List<dynamic> SubCities    { get; set; } = new();
        public List<dynamic> PendingItems { get; set; } = new();
        public List<dynamic> OutsourceItems { get; set; } = new();
        public List<dynamic> MahberatItems { get; set; } = new();
        public List<dynamic> PrivateItems  { get; set; } = new();
        public decimal       TotalPending { get; set; }
        public decimal       AgencyOutsourceRate         { get; set; } = 0m;
        public decimal       AgencyOutsourceDistanceRate   { get; set; } = 15m;
        public decimal       MahberatRate                { get; set; } = 1.7m;
        public decimal       LandfillRate        { get; set; } = 0.02m;
        public decimal       ServiceFeePct       { get; set; } = 1m;
        public decimal       OutsourceTotalKg    { get; set; }
        public decimal       OutsourceTotalGross { get; set; }
        public decimal       OutsourceTotalNet   { get; set; }
        public decimal       MahberatTotalKg     { get; set; }
        public decimal       MahberatTotalGross  { get; set; }
        public decimal       MahberatTotalAmount { get; set; }
        public decimal       PrivateTotalKg      { get; set; }
        public decimal       PrivateTotalGross   { get; set; }
        public decimal       PrivateTotalAmount  { get; set; }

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

            var conditions = new List<string> {
                "tr.status IN ('Billed','Paid')",
                "NOT EXISTS (SELECT 1 FROM staff_receipts sr WHERE sr.transport_request_id = tr.id)",
                "NOT EXISTS (SELECT 1 FROM outsource_receipts os WHERE os.transport_request_id = tr.id)"
            };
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
            }
            catch { }

            try
            {
                var rateRaw = db.QueryFirstOrDefault<string>(
                    "SELECT setting_value FROM system_settings WHERE setting_key = 'AgencyOutsourceLoadRatePerKg' LIMIT 1");
                if (decimal.TryParse(rateRaw, System.Globalization.NumberStyles.Any, System.Globalization.CultureInfo.InvariantCulture, out var agRate) && agRate >= 0)
                    AgencyOutsourceRate = agRate;

                var distRaw = db.QueryFirstOrDefault<string>(
                    "SELECT setting_value FROM system_settings WHERE setting_key = 'AgencyOutsourceDistanceRatePerKm' LIMIT 1");
                if (decimal.TryParse(distRaw, System.Globalization.NumberStyles.Any, System.Globalization.CultureInfo.InvariantCulture, out var distRate) && distRate >= 0)
                    AgencyOutsourceDistanceRate = distRate;

                var sysSettings = Services.SystemSettingsHelper.GetSubmissionAndLandfillSettings(db);
                LandfillRate = sysSettings.LandfillFeePerKg;

                var mahRateRaw = db.QueryFirstOrDefault<string>(
                    "SELECT setting_value FROM system_settings WHERE setting_key = 'DefaultPricePerKg' LIMIT 1");
                if (decimal.TryParse(mahRateRaw, System.Globalization.NumberStyles.Any, System.Globalization.CultureInfo.InvariantCulture, out var mRate) && mRate > 0)
                    MahberatRate = mRate;

                var sfRaw = db.QueryFirstOrDefault<string>(
                    "SELECT setting_value FROM system_settings WHERE setting_key = 'Mahberat_ServiceFeePct' LIMIT 1");
                if (decimal.TryParse(sfRaw, System.Globalization.NumberStyles.Any, System.Globalization.CultureInfo.InvariantCulture, out var sfVal) && sfVal >= 0)
                    ServiceFeePct = sfVal;
            }
            catch { }

            try
            {
                db.Execute(@"
                    CREATE TABLE IF NOT EXISTS outsource_route_rates (
                        id              INT AUTO_INCREMENT PRIMARY KEY,
                        pickup_location VARCHAR(255)   NOT NULL,
                        destination     VARCHAR(255)   NOT NULL,
                        distance_km     DECIMAL(10,2)  NOT NULL DEFAULT 0,
                        rate_per_km     DECIMAL(10,2)  NOT NULL DEFAULT 0,
                        rate_per_kg     DECIMAL(10,4)  NOT NULL DEFAULT 0,
                        base_fee        DECIMAL(12,2)  NOT NULL DEFAULT 0,
                        is_active       TINYINT(1)     NOT NULL DEFAULT 1,
                        updated_at      DATETIME       NOT NULL DEFAULT CURRENT_TIMESTAMP ON UPDATE CURRENT_TIMESTAMP
                    ) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;");

                OutsourceItems = db.Query<dynamic>(@"
                    SELECT r.id,
                           COALESCE(NULLIF(TRIM(r.receipt_number), ''), CONCAT('OS-', r.id)) AS receipt_number,
                           COALESCE(NULLIF(TRIM(r.company_name), ''), oc.company_name, 'Outsource') AS company_name,
                           COALESCE(r.wereda_name, '') AS wereda_name,
                           COALESCE(NULLIF(TRIM(tr.pickup_location), ''), r.wereda_name, '—') AS pickup_location,
                           COALESCE(NULLIF(TRIM(tr.destination), ''), '—') AS destination,
                           COALESCE(rr.distance_km, 0) AS distance_km,
                           COALESCE(tr.transport_cost, 0) AS transport_fee,
                           COALESCE(r.driver_name, '') AS driver_name,
                           COALESCE(r.plate_number, '') AS plate_number,
                           COALESCE(r.kilogram, 0) AS kilogram,
                           CASE
                               WHEN rr.id IS NOT NULL THEN
                                   ROUND((rr.distance_km * rr.rate_per_km) + (COALESCE(r.kilogram, 0) * rr.rate_per_kg) + rr.base_fee, 2)
                               WHEN COALESCE(tr.transport_cost, 0) > 0 THEN
                                   ROUND(tr.transport_cost, 2)
                               ELSE
                                   ROUND(COALESCE(r.kilogram, 0) * @Rate, 2)
                           END AS gross_amount,
                           0.00 AS landfill_fee,
                           CASE
                               WHEN rr.id IS NOT NULL THEN
                                   ROUND((rr.distance_km * rr.rate_per_km) + (COALESCE(r.kilogram, 0) * rr.rate_per_kg) + rr.base_fee, 2)
                               WHEN COALESCE(tr.transport_cost, 0) > 0 THEN
                                   ROUND(tr.transport_cost, 2)
                               ELSE
                                   ROUND(COALESCE(r.kilogram, 0) * @Rate, 2)
                           END AS net_amount,
                           COALESCE(DATE_FORMAT(r.receipt_date, '%Y-%m-%d'), '') AS receipt_date,
                           COALESCE(r.status, 'Billed') AS status
                    FROM outsource_receipts r
                    LEFT JOIN outsource_companies oc ON oc.id = r.company_id
                    LEFT JOIN transport_requests tr ON tr.id = r.transport_request_id
                    LEFT JOIN outsource_route_rates rr ON rr.is_active = 1
                        AND LOWER(TRIM(rr.pickup_location)) = LOWER(TRIM(COALESCE(NULLIF(TRIM(tr.pickup_location), ''), r.wereda_name, '')))
                        AND LOWER(TRIM(rr.destination)) = LOWER(TRIM(COALESCE(tr.destination, '')))
                    WHERE r.status IN ('Billed', 'Paid', 'Closed')
                    ORDER BY CASE WHEN r.status = 'Billed' THEN 0 ELSE 1 END, r.receipt_date DESC, r.id DESC
                    LIMIT 300", new { Rate = AgencyOutsourceRate }).ToList();

                OutsourceTotalKg    = OutsourceItems.Sum(r => (decimal)(r.kilogram ?? 0m));
                OutsourceTotalGross = OutsourceItems.Sum(r => (decimal)(r.gross_amount ?? 0m));
                OutsourceTotalNet   = OutsourceItems.Sum(r => (decimal)(r.net_amount ?? 0m));
            }
            catch { }

            try
            {
                MahberatItems = db.Query<dynamic>(@"
                    SELECT sr.id,
                           COALESCE(NULLIF(TRIM(sr.receipt_number), ''), CONCAT('SR-', sr.id)) AS receipt_number,
                           COALESCE(NULLIF(TRIM(sr.mahberat_name), ''), m.name, 'Mahberat') AS mahberat_name,
                           COALESCE(sr.wereda_name, '') AS wereda_name,
                           COALESCE(sr.driver_name, '') AS driver_name,
                           COALESCE(sr.plate_number, '') AS plate_number,
                           COALESCE(sr.kilogram, 0) AS kilogram,
                           @MahRate AS price,
                           ROUND(COALESCE(sr.kilogram, 0) * @MahRate, 2) AS gross_amount,
                           ROUND(COALESCE(sr.kilogram, 0) * @LandfillRate, 2) AS landfill_fee,
                           ROUND(COALESCE(sr.kilogram, 0) * @MahRate * (@ServicePct / 100), 2) AS service_fee,
                           ROUND(
                               (COALESCE(sr.kilogram, 0) * @MahRate)
                               - (COALESCE(sr.kilogram, 0) * @LandfillRate)
                               - (COALESCE(sr.kilogram, 0) * @MahRate * (@ServicePct / 100)),
                           2) AS total_amount,
                           COALESCE(DATE_FORMAT(sr.receipt_date, '%Y-%m-%d'), '') AS receipt_date,
                           COALESCE(sr.status, 'Billed') AS status,
                           CASE WHEN sr.transport_request_id IS NOT NULL AND sr.transport_request_id > 0 THEN 'Transport Request' ELSE 'Direct Receipt' END AS source_mode
                    FROM staff_receipts sr
                    LEFT JOIN mahberats m ON m.id = sr.mahberat_id
                    WHERE sr.status IN ('Billed', 'Paid', 'Closed')
                    ORDER BY CASE WHEN sr.status = 'Billed' THEN 0 ELSE 1 END, sr.receipt_date DESC, sr.id DESC
                    LIMIT 300", new { MahRate = MahberatRate, LandfillRate, ServicePct = ServiceFeePct }).ToList();
                MahberatTotalKg     = MahberatItems.Sum(r => (decimal)(r.kilogram ?? 0m));
                MahberatTotalGross  = MahberatItems.Sum(r => (decimal)(r.gross_amount ?? 0m));
                MahberatTotalAmount = MahberatItems.Sum(r => (decimal)(r.total_amount ?? 0m));
            }
            catch { }

            try
            {
                PrivateItems = db.Query<dynamic>(@"
                    SELECT pr.id,
                           COALESCE(NULLIF(TRIM(pr.receipt_number), ''), CONCAT('PR-', pr.id)) AS receipt_number,
                           COALESCE(NULLIF(TRIM(pr.company_name), ''), pc.company_name, 'Private Company') AS company_name,
                           COALESCE(pr.wereda_name, '') AS wereda_name,
                           COALESCE(pr.driver_name, '') AS driver_name,
                           COALESCE(pr.plate_number, '') AS plate_number,
                           COALESCE(pr.kilogram, 0) AS kilogram,
                           COALESCE(NULLIF(pr.price, 0), @MahRate) AS price,
                           ROUND(COALESCE(pr.kilogram, 0) * COALESCE(NULLIF(pr.price, 0), @MahRate), 2) AS gross_amount,
                           ROUND(COALESCE(pr.kilogram, 0) * @LandfillRate, 2) AS landfill_fee,
                           ROUND(
                               (COALESCE(pr.kilogram, 0) * COALESCE(NULLIF(pr.price, 0), @MahRate))
                               - (COALESCE(pr.kilogram, 0) * @LandfillRate),
                           2) AS total_amount,
                           COALESCE(DATE_FORMAT(pr.receipt_date, '%Y-%m-%d'), '') AS receipt_date,
                           COALESCE(pr.status, 'Billed') AS status
                    FROM private_company_receipts pr
                    LEFT JOIN private_cleaning_companies pc ON pc.id = pr.company_id
                    WHERE pr.status IN ('Billed', 'Paid', 'Closed')
                    ORDER BY CASE WHEN pr.status = 'Billed' THEN 0 ELSE 1 END, pr.receipt_date DESC, pr.id DESC
                    LIMIT 300", new { MahRate = MahberatRate, LandfillRate }).ToList();
                PrivateTotalKg     = PrivateItems.Sum(r => (decimal)(r.kilogram ?? 0m));
                PrivateTotalGross  = PrivateItems.Sum(r => (decimal)(r.gross_amount ?? 0m));
                PrivateTotalAmount = PrivateItems.Sum(r => (decimal)(r.total_amount ?? 0m));
            }
            catch { }
        }

        public IActionResult OnPostSaveOutsourceRate([FromForm] decimal ratePerKg, [FromForm] decimal distanceRatePerKm = 0)
        {
            var role = HttpContext.Session.GetString("UserRole");
            if (string.IsNullOrEmpty(role) ||
                (!RoleHelper.IsAgencyRole(role) && !RoleHelper.IsDevAdmin(role) && !role.Equals("superadmin", StringComparison.OrdinalIgnoreCase)))
                return RedirectToPage("/Login");

            using var db = new MySqlConnection(_cs);
            var inv = System.Globalization.CultureInfo.InvariantCulture;
            if (ratePerKg >= 0)
            {
                db.Execute(@"
                    INSERT INTO system_settings (setting_key, setting_value)
                    VALUES ('AgencyOutsourceLoadRatePerKg', @Val)
                    ON DUPLICATE KEY UPDATE setting_value = @Val",
                    new { Val = ratePerKg.ToString(inv) });
            }
            if (distanceRatePerKm >= 0)
            {
                db.Execute(@"
                    INSERT INTO system_settings (setting_key, setting_value)
                    VALUES ('AgencyOutsourceDistanceRatePerKm', @Val)
                    ON DUPLICATE KEY UPDATE setting_value = @Val",
                    new { Val = distanceRatePerKm.ToString(inv) });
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

        private static void EnsureAgencyPaymentColumns(MySqlConnection db)
        {
            foreach (var tbl in new[] { "staff_receipts", "private_company_receipts", "outsource_receipts" })
            {
                foreach (var ddl in new[] {
                    $"ALTER TABLE {tbl} ADD COLUMN agency_transaction_number VARCHAR(100) NULL",
                    $"ALTER TABLE {tbl} ADD COLUMN agency_payment_method VARCHAR(50) NULL",
                    $"ALTER TABLE {tbl} ADD COLUMN agency_notes TEXT NULL",
                    $"ALTER TABLE {tbl} ADD COLUMN closed_at DATETIME NULL"
                })
                {
                    try { db.Execute(ddl); } catch { }
                }
            }
        }

        public IActionResult OnPostMarkMahberatPaid(int id, string? txnNumber = null, string? paymentMethod = null, string? notes = null, bool closeAfterPay = false)
        {
            var role = HttpContext.Session.GetString("UserRole");
            var userName = HttpContext.Session.GetString("UserName") ?? "Agency";
            if (string.IsNullOrEmpty(role) ||
                (!RoleHelper.IsAgencyRole(role) && !RoleHelper.IsDevAdmin(role) && !role.Equals("superadmin", StringComparison.OrdinalIgnoreCase)))
                return RedirectToPage("/Login");

            var targetStatus = closeAfterPay ? "Closed" : "Paid";
            var txn = string.IsNullOrWhiteSpace(txnNumber) ? $"AGN-{DateTime.Now:yyyyMMddHHmmss}" : txnNumber.Trim();
            var method = string.IsNullOrWhiteSpace(paymentMethod) ? "Bank Transfer" : paymentMethod.Trim();

            try
            {
                using var db = new MySqlConnection(_cs);
                EnsureAgencyPaymentColumns(db);
                db.Execute($@"
                    UPDATE staff_receipts
                    SET status=@St,
                        approved_by=COALESCE(NULLIF(approved_by,''),@By),
                        approved_at=COALESCE(approved_at, NOW()),
                        agency_transaction_number=@Txn,
                        agency_payment_method=@Method,
                        agency_notes=@Notes,
                        closed_at={(closeAfterPay ? "NOW()" : "closed_at")},
                        updated_at=NOW()
                    WHERE id=@Id",
                    new { Id = id, By = userName, St = targetStatus, Txn = txn, Method = method, Notes = notes ?? "" });
                db.Execute(
                    $"UPDATE transport_requests SET status=@St, paid_at=COALESCE(paid_at, NOW()), {(closeAfterPay ? "closed_at=NOW(), agency_paid_at=NOW(), " : "")}updated_at=NOW() WHERE id IN (SELECT transport_request_id FROM staff_receipts WHERE id=@Id AND transport_request_id IS NOT NULL AND transport_request_id > 0)",
                    new { Id = id, St = targetStatus });
                IsSuccess = true;
                Message = $"Receipt marked as {targetStatus} (TXN: {txn}).";
            }
            catch (Exception ex) { IsSuccess = false; Message = "Error: " + ex.Message; }

            return RedirectToPage();
        }

        public IActionResult OnPostMarkPrivatePaid(int id, string? txnNumber = null, string? paymentMethod = null, string? notes = null, bool closeAfterPay = false)
        {
            var role = HttpContext.Session.GetString("UserRole");
            var userName = HttpContext.Session.GetString("UserName") ?? "Agency";
            if (string.IsNullOrEmpty(role) ||
                (!RoleHelper.IsAgencyRole(role) && !RoleHelper.IsDevAdmin(role) && !role.Equals("superadmin", StringComparison.OrdinalIgnoreCase)))
                return RedirectToPage("/Login");

            var targetStatus = closeAfterPay ? "Closed" : "Paid";
            var txn = string.IsNullOrWhiteSpace(txnNumber) ? $"AGN-{DateTime.Now:yyyyMMddHHmmss}" : txnNumber.Trim();
            var method = string.IsNullOrWhiteSpace(paymentMethod) ? "Bank Transfer" : paymentMethod.Trim();

            try
            {
                using var db = new MySqlConnection(_cs);
                EnsureAgencyPaymentColumns(db);
                db.Execute($@"
                    UPDATE private_company_receipts
                    SET status=@St,
                        approved_by=COALESCE(NULLIF(approved_by,''),@By),
                        approved_at=COALESCE(approved_at, NOW()),
                        agency_transaction_number=@Txn,
                        agency_payment_method=@Method,
                        agency_notes=@Notes,
                        closed_at={(closeAfterPay ? "NOW()" : "closed_at")},
                        updated_at=NOW()
                    WHERE id=@Id",
                    new { Id = id, By = userName, St = targetStatus, Txn = txn, Method = method, Notes = notes ?? "" });
                IsSuccess = true;
                Message = $"Private receipt marked as {targetStatus} (TXN: {txn}).";
            }
            catch (Exception ex) { IsSuccess = false; Message = "Error: " + ex.Message; }

            return RedirectToPage();
        }

        public IActionResult OnPostMarkGroupPaid(string groupType, string ids, string? txnNumber = null, string? paymentMethod = null, string? notes = null, bool closeAfterPay = false)
        {
            var role = HttpContext.Session.GetString("UserRole");
            var userName = HttpContext.Session.GetString("UserName") ?? "Agency";
            if (string.IsNullOrEmpty(role) ||
                (!RoleHelper.IsAgencyRole(role) && !RoleHelper.IsDevAdmin(role) && !role.Equals("superadmin", StringComparison.OrdinalIgnoreCase)))
                return RedirectToPage("/Login");

            var idList = (ids ?? "").Split(',', StringSplitOptions.RemoveEmptyEntries)
                .Select(s => int.TryParse(s.Trim(), out var v) ? v : 0)
                .Where(v => v > 0).Distinct().ToList();
            if (!idList.Any()) return RedirectToPage();

            var table = groupType switch
            {
                "Outsource" => "outsource_receipts",
                "Private"   => "private_company_receipts",
                _           => "staff_receipts"
            };
            var targetStatus = closeAfterPay ? "Closed" : "Paid";
            var txn = string.IsNullOrWhiteSpace(txnNumber) ? $"AGN-{DateTime.Now:yyyyMMddHHmmss}" : txnNumber.Trim();
            var method = string.IsNullOrWhiteSpace(paymentMethod) ? "Bank Transfer" : paymentMethod.Trim();

            try
            {
                using var db = new MySqlConnection(_cs);
                EnsureAgencyPaymentColumns(db);
                int affected = db.Execute($@"
                    UPDATE {table}
                    SET status=@St,
                        approved_by=COALESCE(NULLIF(approved_by,''),@By),
                        approved_at=COALESCE(approved_at, NOW()),
                        agency_transaction_number=@Txn,
                        agency_payment_method=@Method,
                        agency_notes=@Notes,
                        closed_at={(closeAfterPay ? "NOW()" : "closed_at")},
                        updated_at=NOW()
                    WHERE id IN @Ids AND status='Billed'",
                    new { Ids = idList, By = userName, St = targetStatus, Txn = txn, Method = method, Notes = notes ?? "" });
                if (table != "private_company_receipts")
                {
                    db.Execute(
                        $"UPDATE transport_requests SET status=@St, paid_at=COALESCE(paid_at, NOW()), {(closeAfterPay ? "closed_at=NOW(), agency_paid_at=NOW(), " : "")}updated_at=NOW() WHERE id IN (SELECT transport_request_id FROM {table} WHERE id IN @Ids AND transport_request_id IS NOT NULL AND transport_request_id > 0)",
                        new { Ids = idList, St = targetStatus });
                }
                IsSuccess = true;
                Message = $"{affected} {groupType} receipt(s) marked as {targetStatus} (TXN: {txn}, Method: {method}).";
            }
            catch (Exception ex) { IsSuccess = false; Message = "Error: " + ex.Message; }

            return RedirectToPage();
        }

        public IActionResult OnPostClosePaidGroup(string groupType, string ids)
        {
            var role = HttpContext.Session.GetString("UserRole");
            if (string.IsNullOrEmpty(role) ||
                (!RoleHelper.IsAgencyRole(role) && !RoleHelper.IsDevAdmin(role) && !role.Equals("superadmin", StringComparison.OrdinalIgnoreCase)))
                return RedirectToPage("/Login");

            var idList = (ids ?? "").Split(',', StringSplitOptions.RemoveEmptyEntries)
                .Select(s => int.TryParse(s.Trim(), out var v) ? v : 0)
                .Where(v => v > 0).Distinct().ToList();
            if (!idList.Any()) return RedirectToPage();

            var table = groupType switch
            {
                "Outsource" => "outsource_receipts",
                "Private"   => "private_company_receipts",
                _           => "staff_receipts"
            };

            try
            {
                using var db = new MySqlConnection(_cs);
                EnsureAgencyPaymentColumns(db);
                int affected = db.Execute(
                    $"UPDATE {table} SET status='Closed', closed_at=COALESCE(closed_at, NOW()), updated_at=NOW() WHERE id IN @Ids AND status='Paid'",
                    new { Ids = idList });
                if (table != "private_company_receipts")
                {
                    db.Execute(
                        $"UPDATE transport_requests SET status='Closed', closed_at=COALESCE(closed_at, NOW()), updated_at=NOW() WHERE id IN (SELECT transport_request_id FROM {table} WHERE id IN @Ids AND transport_request_id IS NOT NULL AND transport_request_id > 0)",
                        new { Ids = idList });
                }
                IsSuccess = true;
                Message = $"{affected} {groupType} receipt(s) finalized and Closed.";
            }
            catch (Exception ex) { IsSuccess = false; Message = "Error: " + ex.Message; }

            return RedirectToPage();
        }

        public IActionResult OnPostReturnGroup(string groupType, string ids, string reason)
        {
            var role = HttpContext.Session.GetString("UserRole");
            var userName = HttpContext.Session.GetString("UserName") ?? "Agency";
            if (string.IsNullOrEmpty(role) ||
                (!RoleHelper.IsAgencyRole(role) && !RoleHelper.IsDevAdmin(role) && !role.Equals("superadmin", StringComparison.OrdinalIgnoreCase)))
                return RedirectToPage("/Login");

            var idList = (ids ?? "").Split(',', StringSplitOptions.RemoveEmptyEntries)
                .Select(s => int.TryParse(s.Trim(), out var v) ? v : 0)
                .Where(v => v > 0).Distinct().ToList();
            if (!idList.Any()) return RedirectToPage();

            var table = groupType switch
            {
                "Outsource" => "outsource_receipts",
                "Private"   => "private_company_receipts",
                _           => "staff_receipts"
            };

            try
            {
                using var db = new MySqlConnection(_cs);
                EnsureAgencyPaymentColumns(db);
                int affected = db.Execute(
                    $"UPDATE {table} SET status='Approved', agency_notes=@Reason, rejected_by=@By, rejected_at=NOW(), reject_notes=@Reason, updated_at=NOW() WHERE id IN @Ids AND status='Billed'",
                    new { Ids = idList, By = userName, Reason = string.IsNullOrWhiteSpace(reason) ? "Returned by Agency Finance for correction" : reason.Trim() });
                IsSuccess = true;
                Message = $"{affected} {groupType} receipt(s) returned to Sub-City Staff for correction.";
            }
            catch (Exception ex) { IsSuccess = false; Message = "Error: " + ex.Message; }

            return RedirectToPage();
        }
    }
}
