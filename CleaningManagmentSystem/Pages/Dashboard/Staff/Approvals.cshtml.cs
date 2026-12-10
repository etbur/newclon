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
                "OR vehicleName LIKE @Search OR mahberatName LIKE @Search)";
            var param = new { Search = "%" + SearchQuery + "%", Rate = DefaultPricePerKg };

            var pendingQ = $@"
                SELECT * FROM (
                    SELECT id, COALESCE(NULLIF(receipt_type,''),'Mahberat') AS receiptType,
                        wereda_name AS weredaName, mahberat_name AS mahberatName,
                        driver_name AS driverName, plate_number  AS vehicleName,
                        kilogram, price,
                        ROUND(kilogram * price, 2) AS total,
                        DATE_FORMAT(receipt_date, '%Y-%m-%d') AS date,
                        TIME_FORMAT(receipt_time, '%H:%i:%s')    AS time,
                        status, notes, image_url AS imageUrl, registered_at,
                        mahberat_approved, mahberat_approved_by,
                        mahberat_approved_at, mahberat_notes,
                        COALESCE(transport_request_id, 0) AS transport_request_id
                    FROM staff_receipts
                    WHERE status = 'Pending' AND mahberat_approved = 1
                    UNION ALL
                    SELECT id, 'Outsource' AS receiptType,
                        wereda_name AS weredaName, company_name AS mahberatName,
                        driver_name AS driverName, plate_number AS vehicleName,
                        kilogram, 0 AS price,
                        0 AS total,
                        DATE_FORMAT(receipt_date, '%Y-%m-%d') AS date,
                        TIME_FORMAT(receipt_time, '%H:%i:%s')    AS time,
                        status, notes, image_url AS imageUrl, registered_at,
                        mahberat_approved, mahberat_approved_by,
                        mahberat_approved_at, mahberat_notes,
                        NULL AS transport_request_id
                    FROM outsource_receipts
                    WHERE status IN ('Pending', 'Registered')
                    UNION ALL
                    SELECT tr.id, 'Transport' AS receiptType,
                        COALESCE(NULLIF(TRIM(tr.pickup_location),''), w.name, '') AS weredaName, 
                        COALESCE(NULLIF(TRIM(tr.mahberat_name),''), m.name, dm.name, NULLIF(TRIM(tr.mahberat_user_name),''), 'Wereda Mahberat') AS mahberatName,
                        COALESCE(tr.driver_name, '') AS driverName, 
                        COALESCE(tr.vehicle_plate, '') AS vehicleName,
                        COALESCE(tr.actual_kilogram, 0) AS kilogram, 
                        @Rate AS price,
                        COALESCE(NULLIF(tr.transport_cost, 0), ROUND(COALESCE(tr.actual_kilogram, 0) * @Rate, 2)) AS total,
                        DATE_FORMAT(tr.receipt_submitted_at, '%Y-%m-%d') AS date,
                        '' AS time,
                        tr.status, '' AS notes, tr.receipt_photo_url AS imageUrl, tr.receipt_submitted_at AS registered_at,
                        1 AS mahberat_approved, '' AS mahberat_approved_by,
                        tr.mahberat_verified_at AS mahberat_approved_at, 
                        tr.mahberat_verification_notes AS mahberat_notes,
                        tr.id AS transport_request_id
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
                        NULL AS transport_request_id
                    FROM private_company_receipts
                    WHERE status IN ('Pending', 'Registered')
                ) AS combined
                WHERE 1=1 {searchWhere}
                ORDER BY registered_at DESC";

            PendingSubmissions = (await conn.QueryAsync(pendingQ, param)).ToList();

            var histQ = $@"
                SELECT * FROM (
                    SELECT id, COALESCE(NULLIF(receipt_type,''),'Mahberat') AS receiptType,
                        wereda_name AS weredaName, mahberat_name AS mahberatName,
                        driver_name AS driverName, plate_number  AS vehicleName,
                        kilogram, price,
                        ROUND(kilogram * price, 2) AS total,
                        DATE_FORMAT(receipt_date, '%Y-%m-%d') AS date,
                        TIME_FORMAT(receipt_time, '%H:%i:%s')    AS time,
                        status, notes, image_url AS imageUrl, registered_at,
                        mahberat_approved, mahberat_notes,
                        COALESCE(transport_request_id, 0) AS transport_request_id
                    FROM staff_receipts
                    WHERE status != 'Pending'
                    UNION ALL
                    SELECT id, 'Outsource' AS receiptType,
                        wereda_name AS weredaName, company_name AS mahberatName,
                        driver_name AS driverName, plate_number AS vehicleName,
                        kilogram, 0 AS price,
                        0 AS total,
                        DATE_FORMAT(receipt_date, '%Y-%m-%d') AS date,
                        TIME_FORMAT(receipt_time, '%H:%i:%s')    AS time,
                        status, notes, image_url AS imageUrl, registered_at,
                        mahberat_approved, mahberat_notes,
                        NULL AS transport_request_id
                    FROM outsource_receipts
                    WHERE status NOT IN ('Pending', 'Registered')
                    UNION ALL
                    SELECT id, 'Transport' AS receiptType,
                        COALESCE(pickup_location, '') AS weredaName, 
                        COALESCE(mahberat_user_name, '') AS mahberatName,
                        COALESCE(driver_name, '') AS driverName, 
                        COALESCE(vehicle_plate, '') AS vehicleName,
                        COALESCE(actual_kilogram, 0) AS kilogram, 
                        transport_cost AS price,
                        COALESCE(transport_cost, 0) AS total,
                        DATE_FORMAT(receipt_submitted_at, '%Y-%m-%d') AS date,
                        '' AS time,
                        status, '' AS notes, receipt_photo_url AS imageUrl, receipt_submitted_at AS registered_at,
                        1 AS mahberat_approved, '' AS mahberat_notes,
                        id AS transport_request_id
                    FROM transport_requests
                    WHERE status NOT IN ('MahberatVerified', 'ReceiptSubmitted', 'ReceiptVerified', 'PendingDispatcher', 'DriverAssigned', 'DriverAccepted', 'PickedUp')
                      AND id NOT IN (SELECT COALESCE(transport_request_id, 0) FROM outsource_receipts WHERE transport_request_id IS NOT NULL)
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
                        NULL AS transport_request_id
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

            // Handle Transport requests differently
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

                await conn.ExecuteAsync(@"
                    UPDATE transport_requests
                    SET status='StaffApproved',
                        staff_id=@StaffId,
                        staff_name=@StaffName,
                        transport_cost=@Cost,
                        staff_action_at=NOW(),
                        updated_at=NOW()
                    WHERE id=@Id",
                    new { StaffId = staffId, StaffName = userName, Cost = totalCost, Id = id });

                // Upsert linked staff_receipts row cleanly (preserve wereda/mahberat/vehicle/receipt_number)
                int linkedStaffReceiptId = 0;
                if (req != null)
                {
                    int driverUserId = 0;
                    try { driverUserId = Convert.ToInt32(req.driver_user_id ?? req.driver_id ?? 0); } catch { }
                    int wid = 0;
                    try { wid = Convert.ToInt32(req.receipt_wereda_id ?? req.wereda_id ?? 0); } catch { }
                    int mid = 0;
                    try { mid = Convert.ToInt32(req.receipt_mahberat_id ?? 0); } catch { }
                    if (mid == 0 && Convert.ToInt32(req.mahberat_user_id ?? 0) > 0)
                    {
                        try
                        {
                            mid = await conn.QueryFirstOrDefaultAsync<int?>(
                                "SELECT COALESCE(mahberat_id, 0) FROM users WHERE id=@Uid LIMIT 1",
                                new { Uid = Convert.ToInt32(req.mahberat_user_id) }) ?? 0;
                        }
                        catch { }
                    }
                    int? vid = null;
                    try
                    {
                        var vRaw = req.vehicle_id != null ? Convert.ToInt32(req.vehicle_id) : 0;
                        if (vRaw > 0) vid = vRaw;
                    }
                    catch { }
                    string weredaName = "";
                    if (wid > 0)
                    {
                        weredaName = await conn.QueryFirstOrDefaultAsync<string>("SELECT name FROM weredas WHERE id=@Id LIMIT 1", new { Id = wid }) ?? "";
                    }
                    if (string.IsNullOrWhiteSpace(weredaName))
                        weredaName = Convert.ToString(req.pickup_location) ?? "";

                    string mahberatName = "";
                    if (mid > 0)
                    {
                        mahberatName = await conn.QueryFirstOrDefaultAsync<string>("SELECT name FROM mahberats WHERE id=@Id LIMIT 1", new { Id = mid }) ?? "";
                    }
                    if (string.IsNullOrWhiteSpace(mahberatName))
                        mahberatName = Convert.ToString(req.mahberat_name ?? req.mahberat_user_name) ?? "";

                    string recNum = Convert.ToString(req.receipt_number) ?? "";
                    if (string.IsNullOrWhiteSpace(recNum))
                        recNum = Convert.ToString(req.request_number) ?? $"TR-{id}";

                    string rawImg = Convert.ToString(req.receipt_photo_url) ?? "";
                    string cleanImg = string.Join(",", rawImg.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                        .Select(u => { var idx = u.IndexOf("/uploads/", StringComparison.OrdinalIgnoreCase); return idx >= 0 ? u.Substring(idx) : u; }));

                    var existingSrId = await conn.QueryFirstOrDefaultAsync<int?>(
                        "SELECT id FROM staff_receipts WHERE transport_request_id = @TrId LIMIT 1",
                        new { TrId = id });

                    if (existingSrId.HasValue && existingSrId.Value > 0)
                    {
                        linkedStaffReceiptId = existingSrId.Value;
                        await conn.ExecuteAsync(@"
                            UPDATE staff_receipts
                            SET wereda_id = @WeredaId, wereda_name = @Wereda,
                                mahberat_id = @MahberatId, mahberat_name = @Mahberat,
                                vehicle_id = @VehId, plate_number = @Plate,
                                driver_id = @DriverId, driver_name = @Driver,
                                kilogram = @Kg, price = @Price, total_price = @TotalPrice,
                                status = 'Approved', approved_by = @By, approved_at = NOW(),
                                receipt_number = COALESCE(NULLIF(TRIM(receipt_number), ''), @RNum),
                                image_url = CASE WHEN COALESCE(@Img, '') != '' THEN @Img ELSE image_url END
                            WHERE id = @SrId",
                            new {
                                SrId = linkedStaffReceiptId,
                                WeredaId = wid, Wereda = weredaName,
                                MahberatId = mid, Mahberat = mahberatName,
                                VehId = vid, Plate = req.vehicle_plate ?? "",
                                DriverId = driverUserId, Driver = req.driver_name ?? "",
                                Kg = kg, Price = effectiveRate, TotalPrice = totalCost,
                                By = userName, RNum = recNum, Img = cleanImg
                            });
                    }
                    else
                    {
                        linkedStaffReceiptId = await conn.ExecuteScalarAsync<int>(@"
                            INSERT INTO staff_receipts
                                (wereda_id, wereda_name, mahberat_id, mahberat_name, vehicle_id, plate_number,
                                 driver_id, driver_name, kilogram, price, total_price, status,
                                 receipt_date, receipt_time, image_url, notes, receipt_number,
                                 registered_by, approved_by, approved_at, mahberat_user_id,
                                 receipt_type, transport_request_id, registered_at)
                            VALUES (@WeredaId, @Wereda, @MahberatId, @Mahberat, @VehId, @Plate,
                                    @DriverId, @Driver, @Kg, @Price, @TotalPrice, 'Approved',
                                    @Date, NOW(), @Img, 'From Transport Request', @RNum,
                                    @By, @By, NOW(), @MahUid, 'Mahberat', @TrId, NOW());
                            SELECT LAST_INSERT_ID();",
                            new {
                                WeredaId = wid, Wereda = weredaName,
                                MahberatId = mid, Mahberat = mahberatName,
                                VehId = vid, Plate = req.vehicle_plate ?? "",
                                DriverId = driverUserId, Driver = req.driver_name ?? "",
                                Kg = kg, Price = effectiveRate, TotalPrice = totalCost,
                                Date = DateTime.Today.ToString("yyyy-MM-dd"),
                                Img = cleanImg, RNum = recNum, By = userName,
                                MahUid = req.mahberat_user_id != null ? Convert.ToInt32(req.mahberat_user_id) : (int?)null,
                                TrId = id
                            });
                    }
                }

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
                        new { fromApproval = "true", approvedRequestId = id, approvedCost = totalCost });

                if (isPrivateTr)
                    return RedirectToPage("/Dashboard/Staff/PrivateCompanyReceipt",
                        new { fromApproval = "true", approvedRequestId = id, approvedCost = totalCost });

                // Mahberat / Government → RegisterReceipt (pass created/updated staff_receipts id so billing updates instead of duplicating)
                return RedirectToPage("/Dashboard/Staff/RegisterReceipt",
                    new { fromApproval = "true", approvedReceiptId = linkedStaffReceiptId > 0 ? linkedStaffReceiptId : id, approvedType = "Mahberat", approvedRequestId = id, approvedCost = totalCost });
            }

            // ── Private Company: approve directly, redirect to PrivateCompanyReceipt ──
            if (receiptType == "Private")
            {
                try
                {
                    await conn.ExecuteAsync(
                        "UPDATE private_company_receipts SET status='Approved', approved_by=@By, approved_at=NOW() WHERE id=@Id",
                        new { By = userName, Id = id });
                }
                catch
                {
                    await conn.ExecuteAsync(
                        "UPDATE private_company_receipts SET status='Approved' WHERE id=@Id",
                        new { Id = id });
                }
                return RedirectToPage("/Dashboard/Staff/PrivateCompanyReceipt");
            }

            var table = receiptType == "Outsource" ? "outsource_receipts" : "staff_receipts";

            try
            {
                await conn.ExecuteAsync(
                    $"UPDATE {table} SET status='Approved', price=@Rate, approved_by=@By, approved_at=NOW() WHERE id=@Id",
                    new { Rate = effectiveRate, By = userName, Id = id });
            }
            catch
            {
                await conn.ExecuteAsync(
                    $"UPDATE {table} SET status='Approved', price=@Rate WHERE id=@Id",
                    new { Rate = effectiveRate, Id = id });
            }

            if (receiptType == "Outsource")
            {
                try
                {
                    var osInfo = await conn.QueryFirstOrDefaultAsync<dynamic>(
                        "SELECT kilogram, transport_request_id FROM outsource_receipts WHERE id=@Id", new { Id = id });
                    if (osInfo != null)
                    {
                        decimal osKg = Convert.ToDecimal(osInfo.kilogram ?? 0m);
                        decimal osTot = totalPrice > 0 ? totalPrice : Math.Round(osKg * effectiveRate, 2);
                        await conn.ExecuteAsync(
                            "UPDATE outsource_receipts SET total_price=@Tot WHERE id=@Id",
                            new { Tot = osTot, Id = id });
                        int trId = osInfo.transport_request_id != null ? Convert.ToInt32(osInfo.transport_request_id) : 0;
                        if (trId > 0)
                        {
                            await conn.ExecuteAsync(
                                "UPDATE transport_requests SET status='StaffApproved', staff_id=@Sid, staff_name=@By, transport_cost=@Cost, staff_action_at=NOW(), updated_at=NOW() WHERE id=@TrId",
                                new { Sid = staffId, By = userName, Cost = osTot, TrId = trId });
                        }
                    }
                }
                catch { }
                return RedirectToPage("/Dashboard/Staff/OutsourceReceipt",
                    new { fromApproval = "true", approvedReceiptId = id, approvedCost = totalPrice });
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
                        var sessionStaffId = HttpContext.Session.GetInt32("UserId") ?? 0;
                        await conn.ExecuteAsync(
                            @"UPDATE transport_requests
                              SET status='ReceiptVerified',
                                  mahberat_verified_at=COALESCE(mahberat_verified_at,NOW()),
                                  staff_id=@StaffId, staff_name=@StaffName, staff_action_at=NOW()
                              WHERE id=@Id
                                AND status IN ('ReceiptSubmitted','MahberatVerified','ReceiptVerified')",
                            new { StaffId = sessionStaffId, StaffName = userName, Id = trId.Value });
                    }
                }
                catch { }
            }

            return RedirectToPage("/Dashboard/Staff/RegisterReceipt",
                new { fromApproval = "true", approvedReceiptId = id, approvedType = receiptType });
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

