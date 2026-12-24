using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using MySqlConnector;
using Dapper;
using CleaningManagmentSystem.Models;
using CleaningManagmentSystem.Services;

namespace CleaningManagmentSystem.Pages.Dashboard.Staff
{
    [IgnoreAntiforgeryToken]
    public class ApprovalsModel : PageModel
    {
        private readonly string _connectionString;
        private readonly RealtimeNotificationService _realtimeService;

        public ApprovalsModel(IConfiguration configuration, RealtimeNotificationService realtimeService)
        {
            _connectionString = configuration.GetConnectionString("DefaultConnection")
                ?? throw new InvalidOperationException("Connection string not found.");
            _realtimeService = realtimeService;
        }

        public List<dynamic> PendingSubmissions  { get; set; } = new();
        public List<dynamic> HistorySubmissions  { get; set; } = new();

        [BindProperty(SupportsGet = true)]
        public string SearchQuery { get; set; } = "";

        public decimal DefaultPricePerKg { get; set; } = 1.4m;
        public int ClosingDayOfMonth { get; set; } = 25;
        public decimal LatePenaltyPct { get; set; } = 0m;
        public decimal LatePenaltyEtb { get; set; } = 0m;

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

            var sysSettings = await SystemSettingsHelper.GetSubmissionAndLandfillSettingsAsync(conn);
            ClosingDayOfMonth = sysSettings.ReceiptClosingDayOfMonth;
            LatePenaltyPct    = sysSettings.LateSubmissionPenaltyPct;
            LatePenaltyEtb    = sysSettings.LateSubmissionPenaltyEtb;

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
                        COALESCE(DATE_FORMAT(COALESCE(tr.requested_date, tr.created_at, sr.receipt_date), '%Y-%m-%d'), DATE_FORMAT(sr.receipt_date, '%Y-%m-%d')) AS requestDate,
                        COALESCE(DATE_FORMAT(COALESCE(tr.receipt_submitted_at, sr.registered_at, sr.receipt_date), '%Y-%m-%d'), DATE_FORMAT(sr.receipt_date, '%Y-%m-%d')) AS submittedDate,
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
                        COALESCE(DATE_FORMAT(COALESCE(tr.requested_date, tr.created_at, o.receipt_date), '%Y-%m-%d'), DATE_FORMAT(o.receipt_date, '%Y-%m-%d')) AS requestDate,
                        COALESCE(DATE_FORMAT(COALESCE(tr.receipt_submitted_at, o.registered_at, o.receipt_date), '%Y-%m-%d'), DATE_FORMAT(o.receipt_date, '%Y-%m-%d')) AS submittedDate,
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
                        COALESCE(DATE_FORMAT(COALESCE(tr.requested_date, tr.created_at), '%Y-%m-%d'), '') AS requestDate,
                        COALESCE(DATE_FORMAT(COALESCE(tr.receipt_submitted_at, tr.mahberat_verified_at, tr.created_at), '%Y-%m-%d'), '') AS submittedDate,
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
                        COALESCE(DATE_FORMAT(receipt_date, '%Y-%m-%d'), '') AS requestDate,
                        COALESCE(DATE_FORMAT(COALESCE(registered_at, receipt_date), '%Y-%m-%d'), '') AS submittedDate,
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
                        COALESCE(DATE_FORMAT(COALESCE(tr.requested_date, tr.created_at, sr.receipt_date), '%Y-%m-%d'), DATE_FORMAT(sr.receipt_date, '%Y-%m-%d')) AS requestDate,
                        COALESCE(DATE_FORMAT(COALESCE(tr.receipt_submitted_at, sr.registered_at, sr.receipt_date), '%Y-%m-%d'), DATE_FORMAT(sr.receipt_date, '%Y-%m-%d')) AS submittedDate,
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
                        COALESCE(DATE_FORMAT(COALESCE(tr.requested_date, tr.created_at, o.receipt_date), '%Y-%m-%d'), DATE_FORMAT(o.receipt_date, '%Y-%m-%d')) AS requestDate,
                        COALESCE(DATE_FORMAT(COALESCE(tr.receipt_submitted_at, o.registered_at, o.receipt_date), '%Y-%m-%d'), DATE_FORMAT(o.receipt_date, '%Y-%m-%d')) AS submittedDate,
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
                        COALESCE(DATE_FORMAT(COALESCE(tr.requested_date, tr.created_at), '%Y-%m-%d'), '') AS requestDate,
                        COALESCE(DATE_FORMAT(COALESCE(tr.receipt_submitted_at, tr.mahberat_verified_at, tr.created_at), '%Y-%m-%d'), '') AS submittedDate,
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
                        COALESCE(DATE_FORMAT(receipt_date, '%Y-%m-%d'), '') AS requestDate,
                        COALESCE(DATE_FORMAT(COALESCE(registered_at, receipt_date), '%Y-%m-%d'), '') AS submittedDate,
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
                (string?)x.status is "Approved" or "Billed" or "Paid" or "Closed" or "FinalPaid");
            TotalRejected = HistorySubmissions.Count(x =>
                (string?)x.status is "Rejected" or "MahberatRejected" or "StaffRejected");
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
                        new { fromApproval = "true", approvedRequestId = id, approvedCost = totalCost });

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
                    new { fromApproval = "true", approvedReceiptId = id, approvedCost = effectiveRate });
            }

            // ── Mahberat: defer DB approval until RegisterReceipt registration completes ──
            return RedirectToPage("/Dashboard/Staff/RegisterReceipt",
                new { fromApproval = "true", approvedReceiptId = id, approvedType = receiptType, approvedCost = effectiveRate });
        }

        // ── ESCALATE LATE RECEIPT TO MANAGER (with Mahberat Permission Letter) ──
        public async Task<IActionResult> OnPostEscalateLateAsync(
            int id, string receiptType, IFormFile? permissionLetter, string? escalationNotes)
        {
            if (permissionLetter == null || permissionLetter.Length == 0)
            {
                TempData["ErrorMessage"] = "Please attach the Mahberat permission letter before sending a late receipt to the Manager.";
                return RedirectToPage();
            }

            var allowedExts = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
                { ".jpg", ".jpeg", ".png", ".webp", ".gif", ".pdf" };
            var ext = Path.GetExtension(permissionLetter.FileName);
            if (string.IsNullOrWhiteSpace(ext) || !allowedExts.Contains(ext))
            {
                TempData["ErrorMessage"] = "Invalid file type for permission letter. Allowed: JPG, PNG, WEBP, GIF, PDF.";
                return RedirectToPage();
            }

            var uploadDir = Path.Combine(Directory.GetCurrentDirectory(), "wwwroot", "uploads", "permission-letters");
            Directory.CreateDirectory(uploadDir);
            var fileName = $"perm_{receiptType}_{id}_{Guid.NewGuid():N}{ext}";
            var fullPath = Path.Combine(uploadDir, fileName);
            using (var stream = new FileStream(fullPath, FileMode.Create))
            {
                await permissionLetter.CopyToAsync(stream);
            }
            var relativePath = $"/uploads/permission-letters/{fileName}";

            var userName = HttpContext.Session.GetString("UserName") ?? "Staff";
            var notesTrimmed = string.IsNullOrWhiteSpace(escalationNotes) ? null : escalationNotes.Trim();

            using var conn = new MySqlConnection(_connectionString);
            await conn.OpenAsync();
            await SystemSettingsHelper.EnsureEscalationColumnsAsync(conn);

            var table = receiptType switch
            {
                "Outsource" => "outsource_receipts",
                "Transport" => "transport_requests",
                "Private"   => "private_company_receipts",
                _           => "staff_receipts"
            };

            await conn.ExecuteAsync(
                $@"UPDATE `{table}`
                   SET status = 'PendingManagerApproval',
                       mahberat_permission_letter = @Letter,
                       staff_escalated_by = @By,
                       staff_escalated_at = NOW(),
                       staff_escalation_notes = @Notes,
                       is_late_submission = 1
                   WHERE id = @Id",
                new { Id = id, Letter = relativePath, By = userName, Notes = notesTrimmed });

            TempData["SuccessMessage"] = $"Late {receiptType} receipt #{id} with Mahberat permission letter sent to Manager Approvals for final approval.";
            return RedirectToPage();
        }

        // ── REJECT ──────────────────────────────────────────────────
        public async Task<IActionResult> OnPostRejectAsync(int id, string receiptType, string? notes)
        {
            var userName = HttpContext.Session.GetString("UserName") ?? "Staff";
            var staffId  = HttpContext.Session.GetInt32("UserId") ?? 0;
            var reason   = string.IsNullOrWhiteSpace(notes) ? "No reason given" : notes.Trim();
            using var conn = new MySqlConnection(_connectionString);
            await conn.OpenAsync();

            var notified = new HashSet<int>();

            async Task NotifyUserAsync(int uid, int? trId, string? reqNum, string title, string body)
            {
                if (uid <= 0 || !notified.Add(uid)) return;
                try
                {
                    await _realtimeService.CreateAndSendNotificationAsync(
                        _connectionString, uid, trId, reqNum, title, body,
                        "Warning", "staff_rejected");
                }
                catch { }
            }

            async Task NotifyTransportPartiesAsync(int trId, string? fallbackTitle = null)
            {
                if (trId <= 0) return;
                try
                {
                    var tr = await conn.QueryFirstOrDefaultAsync<dynamic>(@"
                        SELECT tr.id, tr.request_number, tr.driver_user_id, tr.mahberat_user_id,
                               tr.mahberat_id, tr.dispatcher_id, tr.driver_name, tr.vehicle_plate,
                               u.outsource_company_id, u.private_company_id,
                               COALESCE(tr.mahberat_id, u.mahberat_id) AS eff_mahberat_id,
                               m.user_id AS mahberat_owner_uid
                        FROM transport_requests tr
                        LEFT JOIN users u ON u.id = tr.driver_user_id
                        LEFT JOIN mahberats m ON m.id = COALESCE(tr.mahberat_id, u.mahberat_id)
                        WHERE tr.id = @Id", new { Id = trId });

                    if (tr == null) return;

                    string reqNum = (string?)tr.request_number ?? $"TR-{trId}";
                    string drvName = (string?)tr.driver_name ?? "Driver";
                    string title = fallbackTitle ?? "❌ Receipt Rejected by Staff";

                    int drvUid = 0;
                    try { drvUid = Convert.ToInt32(tr.driver_user_id ?? 0); } catch { }
                    await NotifyUserAsync(drvUid, trId, reqNum, title,
                        $"Staff ({userName}) rejected your receipt for trip #{reqNum}. Reason: {reason}. Please check and resubmit.");

                    int mUid = 0;
                    try { mUid = Convert.ToInt32(tr.mahberat_user_id ?? 0); } catch { }
                    await NotifyUserAsync(mUid, trId, reqNum, title,
                        $"Staff ({userName}) rejected receipt for trip #{reqNum} (Driver: {drvName}). Reason: {reason}");

                    int mOwnerUid = 0;
                    try { mOwnerUid = Convert.ToInt32(tr.mahberat_owner_uid ?? 0); } catch { }
                    await NotifyUserAsync(mOwnerUid, trId, reqNum, title,
                        $"Staff ({userName}) rejected receipt for trip #{reqNum} (Driver: {drvName}). Reason: {reason}");

                    int effMid = 0;
                    try { effMid = Convert.ToInt32(tr.eff_mahberat_id ?? 0); } catch { }
                    if (effMid > 0)
                    {
                        var mahberatUsers = await conn.QueryAsync<int>(
                            "SELECT id FROM users WHERE mahberat_id = @Mid AND role IN ('WeredaMahberat','Mahberat','mahberat')",
                            new { Mid = effMid });
                        foreach (var uid in mahberatUsers)
                            await NotifyUserAsync(uid, trId, reqNum, title,
                                $"Staff ({userName}) rejected receipt for trip #{reqNum} (Driver: {drvName}). Reason: {reason}");
                    }

                    int osCompId = 0;
                    try { osCompId = Convert.ToInt32(tr.outsource_company_id ?? 0); } catch { }
                    if (osCompId > 0)
                    {
                        var osUsers = await conn.QueryAsync<int>(
                            "SELECT id FROM users WHERE outsource_company_id = @Cid",
                            new { Cid = osCompId });
                        foreach (var uid in osUsers)
                            await NotifyUserAsync(uid, trId, reqNum, title,
                                $"Staff ({userName}) rejected Outsource trip #{reqNum} (Driver: {drvName}). Reason: {reason}");
                    }

                    int privCompId = 0;
                    try { privCompId = Convert.ToInt32(tr.private_company_id ?? 0); } catch { }
                    if (privCompId > 0)
                    {
                        var privUsers = await conn.QueryAsync<int>(
                            "SELECT id FROM users WHERE private_company_id = @Cid",
                            new { Cid = privCompId });
                        foreach (var uid in privUsers)
                            await NotifyUserAsync(uid, trId, reqNum, title,
                                $"Staff ({userName}) rejected Private Co. trip #{reqNum} (Driver: {drvName}). Reason: {reason}");
                    }

                    int dispUid = 0;
                    try { dispUid = Convert.ToInt32(tr.dispatcher_id ?? 0); } catch { }
                    await NotifyUserAsync(dispUid, trId, reqNum, title,
                        $"Staff ({userName}) rejected receipt for trip #{reqNum} (Driver: {drvName}). Reason: {reason}");
                }
                catch { }
            }

            // ── Transport Request reject ──
            if (receiptType == "Transport")
            {
                var prevStatus = await conn.QueryFirstOrDefaultAsync<string>(
                    "SELECT status FROM transport_requests WHERE id=@Id", new { Id = id }) ?? "ReceiptSubmitted";

                await conn.ExecuteAsync(@"
                    UPDATE transport_requests
                    SET status = 'StaffRejected',
                        staff_id = @StaffId,
                        staff_name = @By,
                        staff_notes = @Notes,
                        staff_action_at = NOW(),
                        level_2_manager_status = 'Rejected',
                        level_2_date = NOW(),
                        updated_at = NOW()
                    WHERE id = @Id",
                    new { StaffId = staffId, By = userName, Notes = reason, Id = id });

                try
                {
                    await conn.ExecuteAsync(@"
                        INSERT INTO transport_request_logs
                            (transport_request_id, from_status, to_status, changed_by_user_id, changed_by_name, changed_by_role, notes)
                        VALUES (@TrId, @From, 'StaffRejected', @Uid, @By, 'Staff', @Notes)",
                        new { TrId = id, From = prevStatus, Uid = staffId, By = userName, Notes = reason });
                }
                catch { }

                // Also mark any linked staff_receipts / outsource_receipts as Rejected
                try
                {
                    await conn.ExecuteAsync(
                        "UPDATE staff_receipts SET status='Rejected', rejected_by=@By, rejected_at=NOW(), reject_notes=@Notes WHERE transport_request_id=@Id",
                        new { By = userName, Notes = reason, Id = id });
                }
                catch { }
                try
                {
                    await conn.ExecuteAsync(
                        "UPDATE outsource_receipts SET status='Rejected', rejected_by=@By, rejected_at=NOW(), reject_notes=@Notes WHERE transport_request_id=@Id",
                        new { By = userName, Notes = reason, Id = id });
                }
                catch { }

                await NotifyTransportPartiesAsync(id);
                return RedirectToPage();
            }

            // ── Private Company reject ──
            if (receiptType == "Private")
            {
                try
                {
                    await conn.ExecuteAsync(
                        "UPDATE private_company_receipts SET status='Rejected', rejected_by=@By, rejected_at=NOW(), notes=CONCAT(COALESCE(notes,''),' [Rejected: ',@Notes,']') WHERE id=@Id",
                        new { By = userName, Notes = reason, Id = id });
                }
                catch
                {
                    await conn.ExecuteAsync(
                        "UPDATE private_company_receipts SET status='Rejected' WHERE id=@Id",
                        new { Id = id });
                }

                try
                {
                    var pRow = await conn.QueryFirstOrDefaultAsync<dynamic>(
                        "SELECT company_id, driver_id, driver_name, receipt_number FROM private_company_receipts WHERE id=@Id",
                        new { Id = id });
                    if (pRow != null)
                    {
                        string rcpNum = (string?)pRow.receipt_number ?? $"PRV-{id}";
                        int compId = 0;
                        try { compId = Convert.ToInt32(pRow.company_id ?? 0); } catch { }
                        if (compId > 0)
                        {
                            var privUsers = await conn.QueryAsync<int>(
                                "SELECT id FROM users WHERE private_company_id = @Cid", new { Cid = compId });
                            foreach (var uid in privUsers)
                                await NotifyUserAsync(uid, id, rcpNum, "❌ Private Receipt Rejected by Staff",
                                    $"Staff ({userName}) rejected Private receipt #{rcpNum}. Reason: {reason}");
                        }
                        int drvId = 0;
                        try { drvId = Convert.ToInt32(pRow.driver_id ?? 0); } catch { }
                        await NotifyUserAsync(drvId, id, rcpNum, "❌ Private Receipt Rejected by Staff",
                            $"Staff ({userName}) rejected your receipt #{rcpNum}. Reason: {reason}");
                    }
                }
                catch { }

                return RedirectToPage();
            }

            // ── Outsource or Mahberat (staff_receipts) reject ──
            var table = receiptType == "Outsource" ? "outsource_receipts" : "staff_receipts";
            try
            {
                await conn.ExecuteAsync(
                    $"UPDATE {table} SET status='Rejected', rejected_by=@By, rejected_at=NOW(), reject_notes=@Notes WHERE id=@Id",
                    new { By = userName, Notes = reason, Id = id });
            }
            catch
            {
                await conn.ExecuteAsync(
                    $"UPDATE {table} SET status='Rejected' WHERE id=@Id",
                    new { Id = id });
            }

            try
            {
                var row = await conn.QueryFirstOrDefaultAsync<dynamic>(
                    $"SELECT transport_request_id, mahberat_user_id, driver_id, driver_name, receipt_number{(receiptType == "Outsource" ? ", company_id" : "")} FROM {table} WHERE id=@Id",
                    new { Id = id });

                int trId = 0;
                try { trId = Convert.ToInt32(row?.transport_request_id ?? 0); } catch { }

                if (trId > 0)
                {
                    await conn.ExecuteAsync(@"
                        UPDATE transport_requests
                        SET status = 'StaffRejected',
                            staff_id = @StaffId,
                            staff_name = @By,
                            staff_notes = @Notes,
                            staff_action_at = NOW(),
                            level_2_manager_status = 'Rejected',
                            level_2_date = NOW(),
                            updated_at = NOW()
                        WHERE id = @TrId",
                        new { StaffId = staffId, By = userName, Notes = reason, TrId = trId });

                    await NotifyTransportPartiesAsync(trId);
                }

                string rcpNum = (string?)row?.receipt_number ?? $"RCP-{id}";
                int mUid = 0;
                try { mUid = Convert.ToInt32(row?.mahberat_user_id ?? 0); } catch { }
                await NotifyUserAsync(mUid, trId > 0 ? trId : id, rcpNum, "❌ Receipt Rejected by Staff",
                    $"Staff ({userName}) rejected receipt #{rcpNum}. Reason: {reason}");

                if (receiptType == "Outsource")
                {
                    int compId = 0;
                    try { compId = Convert.ToInt32(row?.company_id ?? 0); } catch { }
                    if (compId > 0)
                    {
                        var osUsers = await conn.QueryAsync<int>(
                            "SELECT id FROM users WHERE outsource_company_id = @Cid", new { Cid = compId });
                        foreach (var uid in osUsers)
                            await NotifyUserAsync(uid, trId > 0 ? trId : id, rcpNum, "❌ Outsource Receipt Rejected by Staff",
                                $"Staff ({userName}) rejected Outsource receipt #{rcpNum}. Reason: {reason}");
                    }
                }
            }
            catch { }

            return RedirectToPage();
        }
    }
}

