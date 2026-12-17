using CleaningManagmentSystem.Models;
using Dapper;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using MySqlConnector;

namespace CleaningManagmentSystem.Pages.Dashboard.Agency
{
    public class OutsourcePricingModel : PageModel
    {
        private readonly string _cs;
        public OutsourcePricingModel(IConfiguration cfg)
            => _cs = cfg.GetConnectionString("DefaultConnection") ?? "";

        public decimal DefaultRatePerKm { get; set; } = 15m;
        public decimal DefaultRatePerKg { get; set; } = 0m;
        public string  Message          { get; set; } = "";
        public bool    IsSuccess        { get; set; }

        public List<dynamic> Routes         { get; set; } = new();
        public List<dynamic> OutsourceTrips { get; set; } = new();
        public List<dynamic> UnconfiguredRoutes { get; set; } = new();
        public List<string>  PickupLocations      { get; set; } = new();
        public List<string>  DestinationLocations { get; set; } = new();

        public decimal TotalKg            { get; set; }
        public decimal TotalDistanceKm    { get; set; }
        public decimal TotalTransportCost { get; set; }

        private bool IsAuthorized()
        {
            var role = HttpContext.Session.GetString("UserRole");
            return !string.IsNullOrEmpty(role) &&
                   (RoleHelper.IsAgencyRole(role) || RoleHelper.IsDevAdmin(role) ||
                    role.Equals("superadmin", StringComparison.OrdinalIgnoreCase));
        }

        private void EnsureTable(MySqlConnection db)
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
        }

        public IActionResult OnGet()
        {
            if (!IsAuthorized()) return RedirectToPage("/Login");

            if (TempData["OpMsg"] is string m && !string.IsNullOrEmpty(m))
            {
                Message = m;
                IsSuccess = (TempData["OpOk"] as bool?) ?? true;
            }

            LoadData();
            return Page();
        }

        private void LoadData()
        {
            using var db = new MySqlConnection(_cs);
            try { EnsureTable(db); } catch { }

            try
            {
                var inv = System.Globalization.CultureInfo.InvariantCulture;
                var dr = db.QueryFirstOrDefault<string>(
                    "SELECT setting_value FROM system_settings WHERE setting_key = 'AgencyOutsourceDistanceRatePerKm' LIMIT 1");
                if (decimal.TryParse(dr, System.Globalization.NumberStyles.Any, inv, out var dVal) && dVal >= 0)
                    DefaultRatePerKm = dVal;

                var kr = db.QueryFirstOrDefault<string>(
                    "SELECT setting_value FROM system_settings WHERE setting_key = 'AgencyOutsourceLoadRatePerKg' LIMIT 1");
                if (decimal.TryParse(kr, System.Globalization.NumberStyles.Any, inv, out var kVal) && kVal >= 0)
                    DefaultRatePerKg = kVal;
            }
            catch { }

            try
            {
                Routes = db.Query<dynamic>(
                    "SELECT id, pickup_location, destination, distance_km, rate_per_km, rate_per_kg, base_fee, updated_at FROM outsource_route_rates WHERE is_active = 1 ORDER BY pickup_location, destination")
                    .ToList();
            }
            catch { }

            var pickups = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            try
            {
                foreach (var n in db.Query<string>("SELECT name FROM transport_locations WHERE loc_type='pickup' AND name IS NOT NULL AND TRIM(name) <> ''"))
                    pickups.Add(n.Trim());
            }
            catch { }
            try
            {
                foreach (var n in db.Query<string>("SELECT name FROM weredas WHERE name IS NOT NULL AND TRIM(name) <> ''"))
                    pickups.Add(n.Trim());
            }
            catch { }
            try
            {
                foreach (var n in db.Query<string>("SELECT DISTINCT pickup_location FROM transport_requests WHERE pickup_location IS NOT NULL AND TRIM(pickup_location) <> ''"))
                    pickups.Add(n.Trim());
            }
            catch { }
            PickupLocations = pickups.OrderBy(x => x).ToList();

            var dests = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            try
            {
                foreach (var n in db.Query<string>("SELECT name FROM transport_locations WHERE loc_type='destination' AND name IS NOT NULL AND TRIM(name) <> ''"))
                    dests.Add(n.Trim());
            }
            catch { }
            try
            {
                foreach (var n in db.Query<string>("SELECT DISTINCT destination FROM transport_requests WHERE destination IS NOT NULL AND TRIM(destination) <> ''"))
                    dests.Add(n.Trim());
            }
            catch { }
            DestinationLocations = dests.OrderBy(x => x).ToList();

            try
            {
                OutsourceTrips = db.Query<dynamic>(@"
                    SELECT r.id,
                           COALESCE(NULLIF(TRIM(r.receipt_number), ''), CONCAT('OS-', r.id)) AS receipt_number,
                           COALESCE(NULLIF(TRIM(r.company_name), ''), oc.company_name, 'Outsource') AS company_name,
                           COALESCE(NULLIF(TRIM(tr.pickup_location), ''), r.wereda_name, '—') AS pickup_location,
                           COALESCE(NULLIF(TRIM(tr.destination), ''), '—') AS destination,
                           COALESCE(r.driver_name, '') AS driver_name,
                           COALESCE(r.plate_number, '') AS plate_number,
                           COALESCE(DATE_FORMAT(r.receipt_date, '%Y-%m-%d'), '') AS receipt_date,
                           COALESCE(r.status, 'Billed') AS status,
                           COALESCE(r.kilogram, 0) AS kilogram,
                           COALESCE(rr.distance_km, 0) AS distance_km,
                           COALESCE(rr.rate_per_km, @DefKm) AS rate_per_km,
                           COALESCE(rr.rate_per_kg, @DefKg) AS rate_per_kg,
                           COALESCE(rr.base_fee, 0) AS base_fee,
                           COALESCE(tr.transport_cost, 0) AS stored_transport_cost,
                           CASE
                               WHEN rr.id IS NOT NULL THEN
                                   ROUND((rr.distance_km * rr.rate_per_km) + (COALESCE(r.kilogram, 0) * rr.rate_per_kg) + rr.base_fee, 2)
                               WHEN COALESCE(tr.transport_cost, 0) > 0 THEN
                                   ROUND(tr.transport_cost, 2)
                               ELSE
                                   ROUND(COALESCE(r.kilogram, 0) * @DefKg, 2)
                           END AS calculated_cost
                    FROM outsource_receipts r
                    LEFT JOIN outsource_companies oc ON oc.id = r.company_id
                    LEFT JOIN transport_requests tr ON tr.id = r.transport_request_id
                    LEFT JOIN outsource_route_rates rr ON rr.is_active = 1
                        AND LOWER(TRIM(rr.pickup_location)) = LOWER(TRIM(COALESCE(NULLIF(TRIM(tr.pickup_location), ''), r.wereda_name, '')))
                        AND LOWER(TRIM(rr.destination)) = LOWER(TRIM(COALESCE(tr.destination, '')))
                    WHERE r.status IN ('Billed', 'Paid', 'Closed')
                    ORDER BY CASE WHEN r.status = 'Billed' THEN 0 ELSE 1 END, r.receipt_date DESC, r.id DESC
                    LIMIT 300",
                    new { DefKm = DefaultRatePerKm, DefKg = DefaultRatePerKg }).ToList();

                TotalKg            = OutsourceTrips.Sum(x => (decimal)(x.kilogram ?? 0m));
                TotalDistanceKm    = OutsourceTrips.Sum(x => (decimal)(x.distance_km ?? 0m));
                TotalTransportCost = OutsourceTrips.Sum(x => (decimal)(x.calculated_cost ?? 0m));

                var configuredKeys = new HashSet<string>(
                    Routes.Select(r => $"{((string)(r.pickup_location ?? "")).Trim().ToLower()}||{((string)(r.destination ?? "")).Trim().ToLower()}")
                );
                UnconfiguredRoutes = OutsourceTrips
                    .Where(t => (decimal)(t.distance_km ?? 0m) == 0m && (decimal)(t.stored_transport_cost ?? 0m) == 0m)
                    .GroupBy(t => $"{((string)(t.pickup_location ?? "—")).Trim().ToLower()}||{((string)(t.destination ?? "—")).Trim().ToLower()}")
                    .Where(g => !configuredKeys.Contains(g.Key))
                    .Select(g => (dynamic)new
                    {
                        pickup_location = (string)(g.First().pickup_location ?? "—"),
                        destination     = (string)(g.First().destination ?? "—"),
                        trip_count      = g.Count(),
                        total_kg        = g.Sum(x => (decimal)(x.kilogram ?? 0m))
                    })
                    .ToList();

                // Ensure any pickup/destination appearing in outsource_receipts is also in dropdowns
                foreach (var t in OutsourceTrips)
                {
                    var p = ((string)(t.pickup_location ?? "")).Trim();
                    var d = ((string)(t.destination ?? "")).Trim();
                    if (!string.IsNullOrEmpty(p) && p != "—" && !PickupLocations.Contains(p, StringComparer.OrdinalIgnoreCase))
                        PickupLocations.Add(p);
                    if (!string.IsNullOrEmpty(d) && d != "—" && !DestinationLocations.Contains(d, StringComparer.OrdinalIgnoreCase))
                        DestinationLocations.Add(d);
                }
                PickupLocations = PickupLocations.OrderBy(x => x).ToList();
                DestinationLocations = DestinationLocations.OrderBy(x => x).ToList();
            }
            catch { }
        }

        public IActionResult OnPostSaveDefaults([FromForm] decimal defaultRatePerKm, [FromForm] decimal defaultRatePerKg)
        {
            if (!IsAuthorized()) return RedirectToPage("/Login");

            try
            {
                using var db = new MySqlConnection(_cs);
                var inv = System.Globalization.CultureInfo.InvariantCulture;
                db.Execute(@"
                    INSERT INTO system_settings (setting_key, setting_value) VALUES ('AgencyOutsourceDistanceRatePerKm', @Km)
                    ON DUPLICATE KEY UPDATE setting_value = @Km;
                    INSERT INTO system_settings (setting_key, setting_value) VALUES ('AgencyOutsourceLoadRatePerKg', @Kg)
                    ON DUPLICATE KEY UPDATE setting_value = @Kg;",
                    new { Km = Math.Max(0, defaultRatePerKm).ToString(inv), Kg = Math.Max(0, defaultRatePerKg).ToString(inv) });
                TempData["OpMsg"] = "Default Outsource distance & load rates saved.";
                TempData["OpOk"]  = true;
            }
            catch (Exception ex)
            {
                TempData["OpMsg"] = "Error saving rates: " + ex.Message;
                TempData["OpOk"]  = false;
            }
            return RedirectToPage();
        }

        public IActionResult OnPostSaveRoute(
            [FromForm] string pickupLocation,
            [FromForm] string destination,
            [FromForm] decimal distanceKm,
            [FromForm] decimal ratePerKm,
            [FromForm] decimal ratePerKg,
            [FromForm] decimal baseFee)
        {
            if (!IsAuthorized()) return RedirectToPage("/Login");

            if (string.IsNullOrWhiteSpace(pickupLocation) || string.IsNullOrWhiteSpace(destination))
            {
                TempData["OpMsg"] = "Pickup Location and Destination are required.";
                TempData["OpOk"]  = false;
                return RedirectToPage();
            }

            try
            {
                using var db = new MySqlConnection(_cs);
                EnsureTable(db);
                var existingId = db.QueryFirstOrDefault<int?>(
                    "SELECT id FROM outsource_route_rates WHERE is_active = 1 AND LOWER(TRIM(pickup_location)) = LOWER(TRIM(@P)) AND LOWER(TRIM(destination)) = LOWER(TRIM(@D)) LIMIT 1",
                    new { P = pickupLocation, D = destination });

                if (existingId.HasValue && existingId.Value > 0)
                {
                    db.Execute(@"
                        UPDATE outsource_route_rates
                        SET distance_km = @Dist, rate_per_km = @Rkm, rate_per_kg = @Rkg, base_fee = @Base, updated_at = NOW()
                        WHERE id = @Id",
                        new { Id = existingId.Value, Dist = Math.Max(0, distanceKm), Rkm = Math.Max(0, ratePerKm), Rkg = Math.Max(0, ratePerKg), Base = Math.Max(0, baseFee) });
                }
                else
                {
                    db.Execute(@"
                        INSERT INTO outsource_route_rates (pickup_location, destination, distance_km, rate_per_km, rate_per_kg, base_fee)
                        VALUES (@P, @D, @Dist, @Rkm, @Rkg, @Base)",
                        new { P = pickupLocation.Trim(), D = destination.Trim(), Dist = Math.Max(0, distanceKm), Rkm = Math.Max(0, ratePerKm), Rkg = Math.Max(0, ratePerKg), Base = Math.Max(0, baseFee) });
                }
                TempData["OpMsg"] = $"Route '{pickupLocation.Trim()} → {destination.Trim()}' saved.";
                TempData["OpOk"]  = true;
            }
            catch (Exception ex)
            {
                TempData["OpMsg"] = "Error saving route: " + ex.Message;
                TempData["OpOk"]  = false;
            }
            return RedirectToPage();
        }

        public IActionResult OnPostDeleteRoute([FromForm] int id)
        {
            if (!IsAuthorized()) return RedirectToPage("/Login");
            try
            {
                using var db = new MySqlConnection(_cs);
                db.Execute("UPDATE outsource_route_rates SET is_active = 0 WHERE id = @Id", new { Id = id });
                TempData["OpMsg"] = "Route removed.";
                TempData["OpOk"]  = true;
            }
            catch { }
            return RedirectToPage();
        }

        private static void EnsureAgencyPaymentColumns(MySqlConnection db)
        {
            foreach (var ddl in new[] {
                "ALTER TABLE outsource_receipts ADD COLUMN agency_transaction_number VARCHAR(100) NULL",
                "ALTER TABLE outsource_receipts ADD COLUMN agency_payment_method VARCHAR(50) NULL",
                "ALTER TABLE outsource_receipts ADD COLUMN agency_notes TEXT NULL",
                "ALTER TABLE outsource_receipts ADD COLUMN closed_at DATETIME NULL"
            })
            {
                try { db.Execute(ddl); } catch { }
            }
        }

        public IActionResult OnPostMarkPaid([FromForm] int id, [FromForm] string? txnNumber = null, [FromForm] string? paymentMethod = null, [FromForm] string? notes = null, [FromForm] bool closeAfterPay = false)
        {
            if (!IsAuthorized()) return RedirectToPage("/Login");
            var userName = HttpContext.Session.GetString("UserName") ?? "Agency";
            var targetStatus = closeAfterPay ? "Closed" : "Paid";
            var txn = string.IsNullOrWhiteSpace(txnNumber) ? $"AGN-{DateTime.Now:yyyyMMddHHmmss}" : txnNumber.Trim();
            var method = string.IsNullOrWhiteSpace(paymentMethod) ? "Bank Transfer" : paymentMethod.Trim();
            try
            {
                using var db = new MySqlConnection(_cs);
                EnsureAgencyPaymentColumns(db);
                db.Execute($@"
                    UPDATE outsource_receipts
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
                    $"UPDATE transport_requests SET status=@St, paid_at=COALESCE(paid_at, NOW()), {(closeAfterPay ? "closed_at=NOW(), agency_paid_at=NOW(), " : "")}updated_at=NOW() WHERE id IN (SELECT transport_request_id FROM outsource_receipts WHERE id=@Id AND transport_request_id IS NOT NULL AND transport_request_id > 0)",
                    new { Id = id, St = targetStatus });
                TempData["OpMsg"] = $"Outsource receipt #{id} marked as {targetStatus} (TXN: {txn}).";
                TempData["OpOk"]  = true;
            }
            catch (Exception ex) { TempData["OpMsg"] = "Error: " + ex.Message; TempData["OpOk"] = false; }
            return RedirectToPage();
        }

        public IActionResult OnPostMarkGroupPaid([FromForm] string ids, [FromForm] string? txnNumber = null, [FromForm] string? paymentMethod = null, [FromForm] string? notes = null, [FromForm] bool closeAfterPay = false)
        {
            if (!IsAuthorized()) return RedirectToPage("/Login");
            var userName = HttpContext.Session.GetString("UserName") ?? "Agency";
            var idList = (ids ?? "").Split(',', StringSplitOptions.RemoveEmptyEntries)
                .Select(s => int.TryParse(s.Trim(), out var v) ? v : 0)
                .Where(v => v > 0).Distinct().ToList();
            if (!idList.Any()) return RedirectToPage();

            var targetStatus = closeAfterPay ? "Closed" : "Paid";
            var txn = string.IsNullOrWhiteSpace(txnNumber) ? $"AGN-{DateTime.Now:yyyyMMddHHmmss}" : txnNumber.Trim();
            var method = string.IsNullOrWhiteSpace(paymentMethod) ? "Bank Transfer" : paymentMethod.Trim();

            try
            {
                using var db = new MySqlConnection(_cs);
                EnsureAgencyPaymentColumns(db);
                int count = db.Execute($@"
                    UPDATE outsource_receipts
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
                db.Execute(
                    $"UPDATE transport_requests SET status=@St, paid_at=COALESCE(paid_at, NOW()), {(closeAfterPay ? "closed_at=NOW(), agency_paid_at=NOW(), " : "")}updated_at=NOW() WHERE id IN (SELECT transport_request_id FROM outsource_receipts WHERE id IN @Ids AND transport_request_id IS NOT NULL AND transport_request_id > 0)",
                    new { Ids = idList, St = targetStatus });
                TempData["OpMsg"] = $"{count} outsource receipt(s) marked as {targetStatus} (TXN: {txn}, Method: {method}).";
                TempData["OpOk"]  = true;
            }
            catch (Exception ex) { TempData["OpMsg"] = "Error: " + ex.Message; TempData["OpOk"] = false; }
            return RedirectToPage();
        }

        public IActionResult OnPostClosePaidGroup([FromForm] string ids)
        {
            if (!IsAuthorized()) return RedirectToPage("/Login");
            var idList = (ids ?? "").Split(',', StringSplitOptions.RemoveEmptyEntries)
                .Select(s => int.TryParse(s.Trim(), out var v) ? v : 0)
                .Where(v => v > 0).Distinct().ToList();
            if (!idList.Any()) return RedirectToPage();

            try
            {
                using var db = new MySqlConnection(_cs);
                EnsureAgencyPaymentColumns(db);
                int count = db.Execute(
                    "UPDATE outsource_receipts SET status='Closed', closed_at=COALESCE(closed_at, NOW()), updated_at=NOW() WHERE id IN @Ids AND status='Paid'",
                    new { Ids = idList });
                db.Execute(
                    "UPDATE transport_requests SET status='Closed', closed_at=COALESCE(closed_at, NOW()), updated_at=NOW() WHERE id IN (SELECT transport_request_id FROM outsource_receipts WHERE id IN @Ids AND transport_request_id IS NOT NULL AND transport_request_id > 0)",
                    new { Ids = idList });
                TempData["OpMsg"] = $"{count} outsource receipt(s) finalized and Closed.";
                TempData["OpOk"]  = true;
            }
            catch (Exception ex) { TempData["OpMsg"] = "Error: " + ex.Message; TempData["OpOk"] = false; }
            return RedirectToPage();
        }

        public IActionResult OnPostReturnGroup([FromForm] string ids, [FromForm] string reason)
        {
            if (!IsAuthorized()) return RedirectToPage("/Login");
            var userName = HttpContext.Session.GetString("UserName") ?? "Agency";
            var idList = (ids ?? "").Split(',', StringSplitOptions.RemoveEmptyEntries)
                .Select(s => int.TryParse(s.Trim(), out var v) ? v : 0)
                .Where(v => v > 0).Distinct().ToList();
            if (!idList.Any()) return RedirectToPage();

            try
            {
                using var db = new MySqlConnection(_cs);
                EnsureAgencyPaymentColumns(db);
                int count = db.Execute(
                    "UPDATE outsource_receipts SET status='Approved', agency_notes=@Reason, rejected_by=@By, rejected_at=NOW(), reject_notes=@Reason, updated_at=NOW() WHERE id IN @Ids AND status='Billed'",
                    new { Ids = idList, By = userName, Reason = string.IsNullOrWhiteSpace(reason) ? "Returned by Agency Finance" : reason.Trim() });
                TempData["OpMsg"] = $"{count} outsource receipt(s) returned to Sub-City Staff for correction.";
                TempData["OpOk"]  = true;
            }
            catch (Exception ex) { TempData["OpMsg"] = "Error: " + ex.Message; TempData["OpOk"] = false; }
            return RedirectToPage();
        }
    }
}
