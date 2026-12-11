using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using MySqlConnector;
using Dapper;
using CleaningManagmentSystem.Models;

namespace CleaningManagmentSystem.Pages.Dashboard.Staff
{
    public class ApprovalsModel : PageModel
    {
        private readonly string _connectionString;

        public ApprovalsModel(IConfiguration configuration)
        {
            _connectionString = configuration.GetConnectionString("DefaultConnection")
                ?? throw new InvalidOperationException("Connection string not found.");
        }

        public List<dynamic> PendingSubmissions  { get; set; } = new();
        public List<dynamic> HistorySubmissions  { get; set; } = new();

        [BindProperty(SupportsGet = true)]
        public string SearchQuery { get; set; } = "";

        public decimal DefaultPricePerKg { get; set; } = 1.4m;

        public int     TotalPending  { get; set; }
        public int     TotalApproved { get; set; }
        public int     TotalRejected { get; set; }
        public decimal TotalKgToday  { get; set; }

        // ── GET ───────────────────────────────────────────────────
        public async Task OnGetAsync()
        {
            using var conn = new MySqlConnection(_connectionString);

            try
            {
                var val = await conn.QueryFirstOrDefaultAsync<string>(
                    "SELECT setting_value FROM system_settings WHERE setting_key = 'DefaultPricePerKg'");
                if (val != null && decimal.TryParse(val, out var p)) DefaultPricePerKg = p;
            }
            catch { }

            var searchWhere = string.IsNullOrEmpty(SearchQuery) ? "" :
                " AND (weredaName LIKE @Search OR driverName LIKE @Search " +
                "OR vehicleName LIKE @Search OR mahberatName LIKE @Search " +
                "OR requestNumber LIKE @Search OR receiptNumber LIKE @Search " +
                "OR pickupLocation LIKE @Search OR destination LIKE @Search)";
            var param = new { Search = "%" + SearchQuery + "%", Rate = DefaultPricePerKg };

            var pendingQ = $@"
                SELECT * FROM (
                    SELECT sr.id, COALESCE(NULLIF(sr.receipt_type,''),'Mahberat') AS receiptType,
                        sr.wereda_name AS weredaName, sr.mahberat_name AS mahberatName,
                        sr.driver_name AS driverName, sr.plate_number AS vehicleName,
                        sr.kilogram, sr.price,
                        ROUND(sr.kilogram * sr.price, 2) AS total,
                        DATE_FORMAT(sr.receipt_date, '%Y-%m-%d') AS date,
                        TIME_FORMAT(sr.receipt_time, '%H:%i:%s') AS time,
                        sr.status, sr.notes, sr.image_url AS imageUrl, sr.registered_at,
                        sr.mahberat_approved, sr.mahberat_approved_by,
                        sr.mahberat_approved_at, sr.mahberat_notes,
                        COALESCE(sr.transport_request_id, 0) AS transport_request_id,
                        COALESCE(tr.request_number, '') AS requestNumber,
                        COALESCE(tr.receipt_number, '') AS receiptNumber,
                        COALESCE(NULLIF(TRIM(tr.pickup_location),''), sr.wereda_name, '') AS pickupLocation,
                        COALESCE(NULLIF(TRIM(tr.destination),''), '') AS destination,
                        COALESCE(NULLIF(TRIM(tr.vehicle_category),''), '') AS vehicleCategory,
                        COALESCE(NULLIF(TRIM(tr.passenger_item_details),''), '') AS cargoDetails,
                        COALESCE(NULLIF(TRIM(tr.special_instructions),''), '') AS specialInstructions
                    FROM staff_receipts sr
                    LEFT JOIN transport_requests tr ON tr.id = sr.transport_request_id
                    WHERE sr.status = 'Pending' AND sr.mahberat_approved = 1
                    UNION ALL
                    SELECT o.id, 'Outsource' AS receiptType,
                        o.wereda_name AS weredaName, o.company_name AS mahberatName,
                        o.driver_name AS driverName, o.plate_number AS vehicleName,
                        o.kilogram, 0 AS price,
                        0 AS total,
                        DATE_FORMAT(o.receipt_date, '%Y-%m-%d') AS date,
                        TIME_FORMAT(o.receipt_time, '%H:%i:%s') AS time,
                        o.status, o.notes, o.image_url AS imageUrl, o.registered_at,
                        o.mahberat_approved, o.mahberat_approved_by,
                        o.mahberat_approved_at, o.mahberat_notes,
                        COALESCE(o.transport_request_id, 0) AS transport_request_id,
                        COALESCE(tr.request_number, '') AS requestNumber,
                        COALESCE(tr.receipt_number, '') AS receiptNumber,
                        COALESCE(NULLIF(TRIM(tr.pickup_location),''), o.wereda_name, '') AS pickupLocation,
                        COALESCE(NULLIF(TRIM(tr.destination),''), '') AS destination,
                        COALESCE(NULLIF(TRIM(tr.vehicle_category),''), '') AS vehicleCategory,
                        COALESCE(NULLIF(TRIM(tr.passenger_item_details),''), '') AS cargoDetails,
                        COALESCE(NULLIF(TRIM(tr.special_instructions),''), '') AS specialInstructions
                    FROM outsource_receipts o
                    LEFT JOIN transport_requests tr ON tr.id = o.transport_request_id
                    WHERE o.status IN ('Pending', 'Registered')
                    UNION ALL
                    SELECT tr.id, 'Transport' AS receiptType,
                        COALESCE(NULLIF(TRIM(tr.pickup_location),''), w.name, '') AS weredaName, 
                        COALESCE(NULLIF(TRIM(tr.mahberat_name),''), m.name, dm.name, NULLIF(TRIM(tr.mahberat_user_name),''), 'Wereda Mahberat') AS mahberatName,
                        COALESCE(tr.driver_name, '') AS driverName, 
                        COALESCE(tr.vehicle_plate, '') AS vehicleName,
                        COALESCE(tr.actual_kilogram, 0) AS kilogram, 
                        @Rate AS price,
                        COALESCE(NULLIF(tr.transport_cost, 0), ROUND(COALESCE(tr.actual_kilogram, 0) * @Rate, 2)) AS total,
                        COALESCE(DATE_FORMAT(COALESCE(tr.receipt_submitted_at, tr.mahberat_verified_at, tr.requested_date, tr.created_at), '%Y-%m-%d'), '') AS date,
                        COALESCE(TIME_FORMAT(COALESCE(tr.receipt_submitted_at, tr.mahberat_verified_at, tr.created_at), '%H:%i:%s'), TIME_FORMAT(tr.requested_time, '%H:%i:%s'), '') AS time,
                        tr.status,
                        COALESCE(NULLIF(TRIM(tr.passenger_item_details),''), NULLIF(TRIM(tr.special_instructions),''), '') AS notes,
                        tr.receipt_photo_url AS imageUrl,
                        COALESCE(tr.receipt_submitted_at, tr.mahberat_verified_at, tr.created_at) AS registered_at,
                        1 AS mahberat_approved, '' AS mahberat_approved_by,
                        tr.mahberat_verified_at AS mahberat_approved_at, 
                        tr.mahberat_verification_notes AS mahberat_notes,
                        tr.id AS transport_request_id,
                        COALESCE(tr.request_number, CONCAT('TR-', tr.id)) AS requestNumber,
                        COALESCE(tr.receipt_number, '') AS receiptNumber,
                        COALESCE(NULLIF(TRIM(tr.pickup_location),''), w.name, '') AS pickupLocation,
                        COALESCE(NULLIF(TRIM(tr.destination),''), '') AS destination,
                        COALESCE(NULLIF(TRIM(tr.vehicle_category),''), '') AS vehicleCategory,
                        COALESCE(NULLIF(TRIM(tr.passenger_item_details),''), '') AS cargoDetails,
                        COALESCE(NULLIF(TRIM(tr.special_instructions),''), '') AS specialInstructions
                    FROM transport_requests tr
                    LEFT JOIN mahberats m ON m.id = tr.mahberat_id OR (tr.mahberat_id IS NULL AND tr.mahberat_user_id IS NOT NULL AND m.user_id = tr.mahberat_user_id)
                    LEFT JOIN users u ON u.id = tr.driver_user_id
                    LEFT JOIN mahberats dm ON dm.id = u.mahberat_id
                    LEFT JOIN weredas w ON w.id = COALESCE(tr.receipt_wereda_id, m.wereda_id, dm.wereda_id)
                    WHERE tr.status IN ('MahberatVerified', 'ReceiptSubmitted', 'ReceiptVerified')
                      AND tr.id NOT IN (SELECT COALESCE(transport_request_id, 0) FROM outsource_receipts WHERE transport_request_id IS NOT NULL)
                    UNION ALL
                    SELECT id, 'Private' AS receiptType,
                        wereda_name AS weredaName, company_name AS mahberatName,
                        driver_name AS driverName, plate_number AS vehicleName,
                        kilogram, price,
                        ROUND(COALESCE(NULLIF(total_amount,0), kilogram*price), 2) AS total,
                        DATE_FORMAT(receipt_date, '%Y-%m-%d') AS date,
                        TIME_FORMAT(receipt_time, '%H:%i:%s') AS time,
                        status, notes, image_url AS imageUrl, registered_at,
                        1 AS mahberat_approved, '' AS mahberat_approved_by,
                        registered_at AS mahberat_approved_at, '' AS mahberat_notes,
                        NULL AS transport_request_id,
                        '' AS requestNumber,
                        '' AS receiptNumber,
                        wereda_name AS pickupLocation,
                        '' AS destination,
                        '' AS vehicleCategory,
                        '' AS cargoDetails,
                        '' AS specialInstructions
                    FROM private_company_receipts
                    WHERE status IN ('Pending', 'Registered')
                ) AS combined
                WHERE 1=1 {searchWhere}
                ORDER BY registered_at DESC";

            PendingSubmissions = (await conn.QueryAsync(pendingQ, param)).ToList();

            var histQ = $@"
                SELECT * FROM (
                    SELECT sr.id, COALESCE(NULLIF(sr.receipt_type,''),'Mahberat') AS receiptType,
                        sr.wereda_name AS weredaName, sr.mahberat_name AS mahberatName,
                        sr.driver_name AS driverName, sr.plate_number AS vehicleName,
                        sr.kilogram, sr.price,
                        ROUND(sr.kilogram * sr.price, 2) AS total,
                        DATE_FORMAT(sr.receipt_date, '%Y-%m-%d') AS date,
                        TIME_FORMAT(sr.receipt_time, '%H:%i:%s') AS time,
                        sr.status, sr.notes, sr.image_url AS imageUrl, sr.registered_at,
                        sr.mahberat_approved, sr.mahberat_notes,
                        COALESCE(sr.transport_request_id, 0) AS transport_request_id,
                        COALESCE(tr.request_number, '') AS requestNumber,
                        COALESCE(tr.receipt_number, '') AS receiptNumber,
                        COALESCE(NULLIF(TRIM(tr.pickup_location),''), sr.wereda_name, '') AS pickupLocation,
                        COALESCE(NULLIF(TRIM(tr.destination),''), '') AS destination,
                        COALESCE(NULLIF(TRIM(tr.vehicle_category),''), '') AS vehicleCategory,
                        COALESCE(NULLIF(TRIM(tr.passenger_item_details),''), '') AS cargoDetails,
                        COALESCE(NULLIF(TRIM(tr.special_instructions),''), '') AS specialInstructions
                    FROM staff_receipts sr
                    LEFT JOIN transport_requests tr ON tr.id = sr.transport_request_id
                    WHERE sr.status != 'Pending'
                    UNION ALL
                    SELECT o.id, 'Outsource' AS receiptType,
                        o.wereda_name AS weredaName, o.company_name AS mahberatName,
                        o.driver_name AS driverName, o.plate_number AS vehicleName,
                        o.kilogram, 0 AS price,
                        0 AS total,
                        DATE_FORMAT(o.receipt_date, '%Y-%m-%d') AS date,
                        TIME_FORMAT(o.receipt_time, '%H:%i:%s') AS time,
                        o.status, o.notes, o.image_url AS imageUrl, o.registered_at,
                        o.mahberat_approved, o.mahberat_notes,
                        COALESCE(o.transport_request_id, 0) AS transport_request_id,
                        COALESCE(tr.request_number, '') AS requestNumber,
                        COALESCE(tr.receipt_number, '') AS receiptNumber,
                        COALESCE(NULLIF(TRIM(tr.pickup_location),''), o.wereda_name, '') AS pickupLocation,
                        COALESCE(NULLIF(TRIM(tr.destination),''), '') AS destination,
                        COALESCE(NULLIF(TRIM(tr.vehicle_category),''), '') AS vehicleCategory,
                        COALESCE(NULLIF(TRIM(tr.passenger_item_details),''), '') AS cargoDetails,
                        COALESCE(NULLIF(TRIM(tr.special_instructions),''), '') AS specialInstructions
                    FROM outsource_receipts o
                    LEFT JOIN transport_requests tr ON tr.id = o.transport_request_id
                    WHERE o.status NOT IN ('Pending', 'Registered')
                    UNION ALL
                    SELECT tr.id, 'Transport' AS receiptType,
                        COALESCE(NULLIF(TRIM(tr.pickup_location),''), w.name, '') AS weredaName, 
                        COALESCE(NULLIF(TRIM(tr.mahberat_name),''), m.name, dm.name, NULLIF(TRIM(tr.mahberat_user_name),''), 'Wereda Mahberat') AS mahberatName,
                        COALESCE(tr.driver_name, '') AS driverName, 
                        COALESCE(tr.vehicle_plate, '') AS vehicleName,
                        COALESCE(tr.actual_kilogram, 0) AS kilogram, 
                        tr.transport_cost AS price,
                        COALESCE(tr.transport_cost, 0) AS total,
                        COALESCE(DATE_FORMAT(COALESCE(tr.receipt_submitted_at, tr.mahberat_verified_at, tr.requested_date, tr.created_at), '%Y-%m-%d'), '') AS date,
                        COALESCE(TIME_FORMAT(COALESCE(tr.receipt_submitted_at, tr.mahberat_verified_at, tr.created_at), '%H:%i:%s'), TIME_FORMAT(tr.requested_time, '%H:%i:%s'), '') AS time,
                        tr.status,
                        COALESCE(NULLIF(TRIM(tr.passenger_item_details),''), NULLIF(TRIM(tr.special_instructions),''), '') AS notes,
                        tr.receipt_photo_url AS imageUrl,
                        COALESCE(tr.receipt_submitted_at, tr.mahberat_verified_at, tr.created_at) AS registered_at,
                        1 AS mahberat_approved, tr.mahberat_verification_notes AS mahberat_notes,
                        tr.id AS transport_request_id,
                        COALESCE(tr.request_number, CONCAT('TR-', tr.id)) AS requestNumber,
                        COALESCE(tr.receipt_number, '') AS receiptNumber,
                        COALESCE(NULLIF(TRIM(tr.pickup_location),''), w.name, '') AS pickupLocation,
                        COALESCE(NULLIF(TRIM(tr.destination),''), '') AS destination,
                        COALESCE(NULLIF(TRIM(tr.vehicle_category),''), '') AS vehicleCategory,
                        COALESCE(NULLIF(TRIM(tr.passenger_item_details),''), '') AS cargoDetails,
                        COALESCE(NULLIF(TRIM(tr.special_instructions),''), '') AS specialInstructions
                    FROM transport_requests tr
                    LEFT JOIN mahberats m ON m.id = tr.mahberat_id OR (tr.mahberat_id IS NULL AND tr.mahberat_user_id IS NOT NULL AND m.user_id = tr.mahberat_user_id)
                    LEFT JOIN users u ON u.id = tr.driver_user_id
                    LEFT JOIN mahberats dm ON dm.id = u.mahberat_id
                    LEFT JOIN weredas w ON w.id = COALESCE(tr.receipt_wereda_id, m.wereda_id, dm.wereda_id)
                    WHERE tr.status NOT IN ('MahberatVerified', 'ReceiptSubmitted', 'ReceiptVerified', 'PendingDispatcher', 'DriverAssigned', 'DriverAccepted', 'PickedUp')
                      AND tr.id NOT IN (SELECT COALESCE(transport_request_id, 0) FROM outsource_receipts WHERE transport_request_id IS NOT NULL)
                    UNION ALL
                    SELECT id, 'Private' AS receiptType,
                        wereda_name AS weredaName, company_name AS mahberatName,
                        driver_name AS driverName, plate_number AS vehicleName,
                        kilogram, price,
                        ROUND(COALESCE(NULLIF(total_amount,0), kilogram*price), 2) AS total,
                        DATE_FORMAT(receipt_date, '%Y-%m-%d') AS date,
                        TIME_FORMAT(receipt_time, '%H:%i:%s') AS time,
                        status, notes, image_url AS imageUrl, registered_at,
                        1 AS mahberat_approved, '' AS mahberat_notes,
                        NULL AS transport_request_id,
                        '' AS requestNumber,
                        '' AS receiptNumber,
                        wereda_name AS pickupLocation,
                        '' AS destination,
                        '' AS vehicleCategory,
                        '' AS cargoDetails,
                        '' AS specialInstructions
                    FROM private_company_receipts
                    WHERE status NOT IN ('Pending', 'Registered')
                ) AS combined
                WHERE 1=1 {searchWhere}
                ORDER BY registered_at DESC";

            HistorySubmissions = (await conn.QueryAsync(histQ, param)).ToList();

            TotalPending  = PendingSubmissions.Count;
            TotalApproved = HistorySubmissions.Count(x =>
                (string?)x.status is "Approved" or "Billed" or "Paid" or "SubCityFinancePaid" or "Closed" or "FinalPaid");
            TotalRejected = HistorySubmissions.Count(x =>
                (string?)x.status is "Rejected" or "MahberatRejected");
            var today = DateTime.Today.ToString("yyyy-MM-dd");
            TotalKgToday = HistorySubmissions
                .Where(x => (string?)x.date == today)
                .Sum(x => (decimal)(x.kilogram ?? 0));
        }

        // ── APPROVE → redirect to RegisterReceipt for final billing ──
        public async Task<IActionResult> OnPostApproveAsync(
            int id, string receiptType, decimal pricePerKg, decimal totalPrice)
        {
            var userName = HttpContext.Session.GetString("UserName") ?? "Staff";
            var staffId = HttpContext.Session.GetInt32("UserId") ?? 0;
            using var conn = new MySqlConnection(_connectionString);

            decimal defaultRate = 1.4m;
            try
            {
                var val = await conn.QueryFirstOrDefaultAsync<string>(
                    "SELECT setting_value FROM system_settings WHERE setting_key = 'DefaultPricePerKg'");
                if (val != null && decimal.TryParse(val, out var p)) defaultRate = p;
            }
            catch { }

            decimal effectiveRate = pricePerKg > 0 ? pricePerKg : defaultRate;

            // Handle Transport requests: defer DB approval until the registration popup completes!
            if (receiptType == "Transport")
            {
                var req = await conn.QueryFirstOrDefaultAsync<dynamic>(
                    "SELECT * FROM transport_requests WHERE id=@Id", new { Id = id });

                decimal kg = 0m;
                if (req != null)
                {
                    try { kg = Convert.ToDecimal(req.actual_kilogram ?? 0m); } catch { }
                }
                decimal totalCost = totalPrice > 0 ? totalPrice : Math.Round(kg * effectiveRate, 2);

                // Route to the correct receipt page.
                // Priority: vehicle_category → request_category → driver's role in users table
                string vehicleCategory  = "";
                string requestCategory  = "";
                string driverUserRole   = "";
                try { vehicleCategory = (string?)req?.vehicle_category ?? ""; } catch { }
                try { requestCategory = (string?)req?.request_category ?? ""; } catch { }
                try
                {
                    int driverUserId = 0;
                    try { driverUserId = Convert.ToInt32(req?.driver_user_id); } catch { }
                    if (driverUserId > 0)
                        driverUserRole = await conn.QueryFirstOrDefaultAsync<string>(
                            "SELECT COALESCE(role,'') FROM users WHERE id=@Id",
                            new { Id = driverUserId }) ?? "";
                }
                catch { }

                // Normalize all three sources using RoleHelper
                string normVehicle = RoleHelper.NormalizeRole(vehicleCategory);
                string normRequest = RoleHelper.NormalizeRole(requestCategory);
                string normDriver  = RoleHelper.NormalizeRole(driverUserRole);

                bool isOutsourceTr =
                    normVehicle.Equals("Outsource",         StringComparison.OrdinalIgnoreCase) ||
                    normRequest.Equals("Outsource",         StringComparison.OrdinalIgnoreCase) ||
                    normDriver == "outsource_driver" ||
                    normDriver == "outsource";

                bool isPrivateTr =
                    normVehicle.Equals("Private",           StringComparison.OrdinalIgnoreCase) ||
                    normRequest.Equals("Private",           StringComparison.OrdinalIgnoreCase) ||
                    normDriver == "private_driver" ||
                    normDriver == "PrivateCompanyRep".ToLower() ||
                    normDriver == "privatecompanyrep";

                if (isOutsourceTr)
                    return RedirectToPage("/Dashboard/Staff/OutsourceReceipt",
                        new { fromApproval = "true", approvedRequestId = id, approvedCost = 0 });

                if (isPrivateTr)
                    return RedirectToPage("/Dashboard/Staff/PrivateCompanyReceipt",
                        new { fromApproval = "true", approvedRequestId = id, approvedCost = totalCost });

                // Mahberat / Government → RegisterReceipt (approval completes when registration is submitted)
                return RedirectToPage("/Dashboard/Staff/RegisterReceipt",
                    new { fromApproval = "true", approvedType = "Mahberat", approvedRequestId = id, approvedCost = totalCost });
            }

            // ── Private Company: defer DB approval until PrivateCompanyReceipt registration completes ──
            if (receiptType == "Private")
            {
                return RedirectToPage("/Dashboard/Staff/PrivateCompanyReceipt",
                    new { fromApproval = "true", approvedReceiptId = id });
            }

            // ── Outsource: defer DB approval until OutsourceReceipt registration completes ──
            if (receiptType == "Outsource")
            {
                return RedirectToPage("/Dashboard/Staff/OutsourceReceipt",
                    new { fromApproval = "true", approvedReceiptId = id, approvedCost = 0 });
            }

            // ── Mahberat: defer DB approval until RegisterReceipt registration completes ──
            return RedirectToPage("/Dashboard/Staff/RegisterReceipt",
                new { fromApproval = "true", approvedReceiptId = id, approvedType = receiptType, approvedCost = effectiveRate });
        }

        // ── REJECT ──────────────────────────────────────────────────
        public async Task<IActionResult> OnPostRejectAsync(int id, string receiptType, string? notes)
        {
            var userName = HttpContext.Session.GetString("UserName") ?? "Staff";
            using var conn = new MySqlConnection(_connectionString);

            // ── Private Company reject ──
            if (receiptType == "Private")
            {
                try
                {
                    await conn.ExecuteAsync(
                        "UPDATE private_company_receipts SET status='Rejected', rejected_by=@By, rejected_at=NOW(), notes=CONCAT(COALESCE(notes,''),' [Rejected: ',@Notes,']') WHERE id=@Id",
                        new { By = userName, Notes = notes ?? "", Id = id });
                }
                catch
                {
                    await conn.ExecuteAsync(
                        "UPDATE private_company_receipts SET status='Rejected' WHERE id=@Id",
                        new { Id = id });
                }
                return RedirectToPage();
            }

            var table = receiptType == "Outsource" ? "outsource_receipts" : "staff_receipts";
            try
            {
                await conn.ExecuteAsync(
                    $"UPDATE {table} SET status='Rejected', rejected_by=@By, rejected_at=NOW(), reject_notes=@Notes WHERE id=@Id",
                    new { By = userName, Notes = notes ?? "", Id = id });
            }
            catch
            {
                await conn.ExecuteAsync(
                    $"UPDATE {table} SET status='Rejected' WHERE id=@Id",
                    new { Id = id });
            }

            if (receiptType == "Mahberat")
            {
                try
                {
                    var trId = await conn.QueryFirstOrDefaultAsync<int?>(
                        "SELECT transport_request_id FROM staff_receipts WHERE id=@Id",
                        new { Id = id });

                    if (trId.HasValue && trId.Value > 0)
                    {
                        var driverId = await conn.QueryFirstOrDefaultAsync<int?>(
                            "SELECT driver_id FROM transport_requests WHERE id=@Id",
                            new { Id = trId.Value });

                        await conn.ExecuteAsync(
                            "UPDATE transport_requests SET status='ReceiptSubmitted' WHERE id=@Id AND status='ReceiptSubmitted'",
                            new { Id = trId.Value });

                        if (driverId.HasValue)
                            await conn.ExecuteAsync(
                                @"INSERT INTO transport_notifications
                                  (recipient_user_id, transport_request_id, request_number, title, body, notification_type)
                                  VALUES (@Uid,@TrId,
                                    (SELECT request_number FROM transport_requests WHERE id=@TrId),
                                    'Receipt Rejected by Staff', @Body, 'Warning')",
                                new {
                                    Uid  = driverId.Value,
                                    TrId = trId.Value,
                                    Body = $"Staff rejected your receipt. Reason: {notes ?? "No reason given"}. Please resubmit."
                                });
                    }
                }
                catch { }
            }

            return RedirectToPage();
        }
    }
}

