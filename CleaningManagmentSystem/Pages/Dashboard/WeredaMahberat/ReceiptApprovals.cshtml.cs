using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using MySqlConnector;
using Dapper;

namespace CleaningManagmentSystem.Pages.Dashboard.WeredaMahberat
{
    public class ReceiptApprovalsModel : PageModel
    {
        private readonly string _connectionString;

        public ReceiptApprovalsModel(IConfiguration configuration)
        {
            _connectionString = configuration.GetConnectionString("DefaultConnection")
                ?? throw new InvalidOperationException("Connection string not found.");
        }

        // Receipts waiting for Mahberat Level-1 approval
        public List<dynamic> PendingReceipts { get; set; } = new();

        // All Approved Receipts based on date with full details
        public List<dynamic> ApprovedReceipts { get; set; } = new();

        // Receipts already actioned by Mahberat (History)
        public List<dynamic> ActionedReceipts { get; set; } = new();

        // Summary statistics for approved receipts
        public int TotalApprovedCount { get; set; } = 0;
        public decimal TotalApprovedKg { get; set; } = 0m;
        public decimal TotalApprovedAmount { get; set; } = 0m;
        public int TotalPaidCount { get; set; } = 0;
        public int TotalStaffApprovedCount { get; set; } = 0;

        [BindProperty(SupportsGet = true)]
        public string SearchQuery { get; set; } = "";

        [BindProperty(SupportsGet = true)]
        public string StartDate { get; set; } = "";

        [BindProperty(SupportsGet = true)]
        public string EndDate { get; set; } = "";

        [BindProperty(SupportsGet = true)]
        public string Tab { get; set; } = "";

        public static string ResolveImageUrl(string? raw)
        {
            if (string.IsNullOrWhiteSpace(raw)) return "";
            var first = raw.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).FirstOrDefault() ?? "";
            var idx = first.IndexOf("/uploads/", StringComparison.OrdinalIgnoreCase);
            return idx >= 0 ? first.Substring(idx) : first;
        }

        public IActionResult OnGet()
        {
            var userName = HttpContext.Session.GetString("UserName");
            if (string.IsNullOrEmpty(userName))
                return RedirectToPage("/Login");

            LoadData(userName);
            return Page();
        }

        private void LoadData(string userName)
        {
            using var connection = new MySqlConnection(_connectionString);
            var userId = HttpContext.Session.GetInt32("UserId") ?? 0;

            // Search filter
            var searchFilter = string.IsNullOrEmpty(SearchQuery)
                ? ""
                : " AND (requestNumber LIKE @Search OR weredaName LIKE @Search OR driverName LIKE @Search OR vehicleName LIKE @Search OR receiptNumber LIKE @Search)";

            // Date filter
            var dateFilter = "";
            if (!string.IsNullOrEmpty(StartDate))
            {
                dateFilter += " AND date >= @StartDate";
            }
            if (!string.IsNullOrEmpty(EndDate))
            {
                dateFilter += " AND date <= @EndDate";
            }

            var param = new
            {
                Search = "%" + SearchQuery + "%",
                UserId = userId,
                UserName = userName,
                StartDate = StartDate ?? "",
                EndDate = EndDate ?? ""
            };

            // 1. Pending Level-1:
            var pendingQ = $@"
                SELECT * FROM (
                    -- Transport Requests needing receipt verification
                    SELECT id,
                        COALESCE(request_number, CONCAT('TR-', id)) as requestNumber,
                        'Transport' as receiptType,
                        COALESCE(pickup_location, 'Wereda') as weredaName,
                        COALESCE(destination, '') as destination,
                        COALESCE(mahberat_name, 'Wereda Mahberat') as mahberatName,
                        COALESCE(driver_name, 'Driver') as driverName,
                        COALESCE(vehicle_plate, 'Vehicle') as vehicleName,
                        COALESCE(actual_kilogram, 0.0) as kilogram,
                        COALESCE(transport_cost, 0.0) as total,
                        DATE_FORMAT(COALESCE(requested_date, created_at), '%Y-%m-%d') as date,
                        COALESCE(requested_time, DATE_FORMAT(COALESCE(requested_date, created_at), '%H:%i')) as time,
                        status,
                        COALESCE(receipt_notes, pickup_notes, '') as notes,
                        COALESCE(receipt_photo_url, digital_receipt_url, payment_proof_url, '') as imageUrl,
                        COALESCE(receipt_submitted_at, created_at) as registered_at,
                        NULL as mahberat_approved,
                        '' as mahberat_approved_by,
                        '' as mahberat_notes,
                        COALESCE(receipt_number, '') as receiptNumber
                    FROM transport_requests
                    WHERE (mahberat_user_id = @UserId OR mahberat_name = @UserName OR @UserId = 0)
                      AND (status = 'ReceiptSubmitted' OR (level_1_mahberat_status = 'Pending' AND status NOT IN ('Paid', 'StaffApproved', 'Approved', 'Rejected', 'Cancelled')))
                      AND id NOT IN (SELECT COALESCE(transport_request_id, 0) FROM outsource_receipts WHERE transport_request_id IS NOT NULL)

                    UNION ALL

                    -- Staff receipts pending Mahberat review
                    SELECT id,
                        COALESCE(receipt_number, CONCAT('SR-', id)) as requestNumber,
                        'Mahberat' as receiptType,
                        COALESCE(wereda_name, 'Wereda') as weredaName,
                        '' as destination,
                        COALESCE(mahberat_name, 'Wereda Mahberat') as mahberatName,
                        COALESCE(driver_name, 'Driver') as driverName,
                        COALESCE(plate_number, 'Vehicle') as vehicleName,
                        COALESCE(kilogram, 0.0) as kilogram,
                        COALESCE(price, 0.0) as total,
                        DATE_FORMAT(receipt_date, '%Y-%m-%d') as date,
                        TIME_FORMAT(receipt_time, '%H:%i:%s') as time,
                        status,
                        COALESCE(notes, '') as notes,
                        COALESCE(image_url, '') as imageUrl,
                        registered_at,
                        mahberat_approved,
                        mahberat_approved_by,
                        mahberat_notes,
                        COALESCE(receipt_number, '') as receiptNumber
                    FROM staff_receipts
                    WHERE status = 'Pending'
                      AND mahberat_approved IS NULL
                      AND (mahberat_user_id = @UserId OR mahberat_name = @UserName OR @UserId = 0)

                    UNION ALL

                    -- Outsource receipts pending Mahberat review
                    SELECT id,
                        COALESCE(NULLIF(TRIM(receipt_number), ''), CONCAT('OR-', id)) as requestNumber,
                        'Outsource' as receiptType,
                        COALESCE(wereda_name, 'Wereda') as weredaName,
                        '' as destination,
                        COALESCE(company_name, 'Outsource') as mahberatName,
                        COALESCE(driver_name, 'Driver') as driverName,
                        COALESCE(plate_number, 'Vehicle') as vehicleName,
                        COALESCE(kilogram, 0.0) as kilogram,
                        COALESCE(total_price, price, 0.0) as total,
                        DATE_FORMAT(receipt_date, '%Y-%m-%d') as date,
                        TIME_FORMAT(receipt_time, '%H:%i:%s') as time,
                        status,
                        COALESCE(notes, '') as notes,
                        COALESCE(image_url, '') as imageUrl,
                        registered_at,
                        mahberat_approved,
                        mahberat_approved_by,
                        mahberat_notes,
                        COALESCE(NULLIF(TRIM(receipt_number), ''), CONCAT('OR-', id)) as receiptNumber
                    FROM outsource_receipts
                    WHERE status = 'Pending'
                      AND mahberat_approved IS NULL
                      AND (mahberat_user_id = @UserId OR @UserId = 0 OR mahberat_user_id IS NULL)
                ) as combined
                WHERE 1=1 {searchFilter}
                ORDER BY registered_at DESC";

            PendingReceipts = connection.Query(pendingQ, param).ToList();

            // 2. Approved Receipts:
            var approvedQ = $@"
                SELECT * FROM (
                    -- Transport Requests approved/staff-approved/paid
                    SELECT
                        id,
                        COALESCE(request_number, CONCAT('TR-', id)) as requestNumber,
                        'Transport' as receiptType,
                        COALESCE(pickup_location, 'Wereda') as weredaName,
                        COALESCE(destination, '') as destination,
                        COALESCE(mahberat_name, 'Wereda Mahberat') as mahberatName,
                        COALESCE(driver_name, 'Driver') as driverName,
                        COALESCE(vehicle_plate, 'Vehicle') as vehicleName,
                        COALESCE(actual_kilogram, 0.0) as kilogram,
                        COALESCE(transport_cost, 0.0) as total,
                        DATE_FORMAT(COALESCE(requested_date, created_at), '%Y-%m-%d') as date,
                        COALESCE(requested_time, DATE_FORMAT(COALESCE(requested_date, created_at), '%H:%i')) as time,
                        status,
                        COALESCE(receipt_notes, pickup_notes, '') as notes,
                        COALESCE(receipt_photo_url, digital_receipt_url, payment_proof_url, '') as imageUrl,
                        COALESCE(receipt_submitted_at, created_at) as registered_at,
                        COALESCE(receipt_number, '') as receiptNumber,
                        COALESCE(transaction_number, '') as transactionNumber,
                        COALESCE(staff_name, mahberat_user_name, 'Staff') as approvedBy,
                        DATE_FORMAT(COALESCE(staff_action_at, mahberat_verified_at, paid_at, updated_at), '%Y-%m-%d %H:%i') as approvedAt
                    FROM transport_requests
                    WHERE (mahberat_user_id = @UserId OR mahberat_name = @UserName OR @UserId = 0)
                      AND status IN ('Approved', 'StaffApproved', 'Paid', 'Billed', 'SubCityFinancePaid', 'MahberatVerified')
                      AND id NOT IN (SELECT COALESCE(transport_request_id, 0) FROM outsource_receipts WHERE transport_request_id IS NOT NULL)

                    UNION ALL

                    -- Standalone Staff Receipts approved
                    SELECT
                        id,
                        COALESCE(receipt_number, CONCAT('SR-', id)) as requestNumber,
                        'Mahberat' as receiptType,
                        COALESCE(wereda_name, 'Wereda') as weredaName,
                        '' as destination,
                        COALESCE(mahberat_name, 'Wereda Mahberat') as mahberatName,
                        COALESCE(driver_name, 'Driver') as driverName,
                        COALESCE(plate_number, 'Vehicle') as vehicleName,
                        COALESCE(kilogram, 0.0) as kilogram,
                        COALESCE(price, 0.0) as total,
                        DATE_FORMAT(receipt_date, '%Y-%m-%d') as date,
                        TIME_FORMAT(receipt_time, '%H:%i:%s') as time,
                        status,
                        COALESCE(notes, '') as notes,
                        COALESCE(image_url, '') as imageUrl,
                        registered_at as registered_at,
                        COALESCE(receipt_number, '') as receiptNumber,
                        '' as transactionNumber,
                        COALESCE(mahberat_approved_by, approved_by, 'Mahberat') as approvedBy,
                        DATE_FORMAT(COALESCE(mahberat_approved_at, approved_at, registered_at), '%Y-%m-%d %H:%i') as approvedAt
                    FROM staff_receipts
                    WHERE (transport_request_id IS NULL OR transport_request_id = 0)
                      AND (mahberat_user_id = @UserId OR mahberat_name = @UserName OR @UserId = 0)
                      AND (mahberat_approved = 1 OR status IN ('Approved', 'Billed', 'Paid', 'StaffApproved'))

                    UNION ALL

                    -- Outsource Receipts approved
                    SELECT
                        id,
                        CONCAT('OR-', id) as requestNumber,
                        'Outsource' as receiptType,
                        COALESCE(wereda_name, 'Wereda') as weredaName,
                        '' as destination,
                        COALESCE(company_name, 'Outsource') as mahberatName,
                        COALESCE(driver_name, 'Driver') as driverName,
                        COALESCE(plate_number, 'Vehicle') as vehicleName,
                        COALESCE(kilogram, 0.0) as kilogram,
                        COALESCE(price, 0.0) as total,
                        DATE_FORMAT(receipt_date, '%Y-%m-%d') as date,
                        TIME_FORMAT(receipt_time, '%H:%i:%s') as time,
                        status,
                        COALESCE(notes, '') as notes,
                        COALESCE(image_url, '') as imageUrl,
                        registered_at as registered_at,
                        CONCAT('OR-', id) as receiptNumber,
                        '' as transactionNumber,
                        COALESCE(mahberat_approved_by, 'Mahberat') as approvedBy,
                        DATE_FORMAT(COALESCE(mahberat_approved_at, registered_at), '%Y-%m-%d %H:%i') as approvedAt
                    FROM outsource_receipts
                    WHERE (mahberat_user_id = @UserId OR @UserId = 0)
                      AND (mahberat_approved = 1 OR status IN ('Approved', 'Billed', 'Paid', 'StaffApproved'))
                ) as combined
                WHERE 1=1 {searchFilter} {dateFilter}
                ORDER BY date DESC, registered_at DESC";

            ApprovedReceipts = connection.Query(approvedQ, param).ToList();

            // Summary metrics
            TotalApprovedCount = ApprovedReceipts.Count;
            TotalApprovedKg = 0m;
            TotalApprovedAmount = 0m;
            TotalPaidCount = 0;
            TotalStaffApprovedCount = 0;

            foreach (var r in ApprovedReceipts)
            {
                decimal kg = 0m;
                if (r.kilogram != null) decimal.TryParse(r.kilogram.ToString(), out kg);
                TotalApprovedKg += kg;

                decimal amt = 0m;
                if (r.total != null) decimal.TryParse(r.total.ToString(), out amt);
                TotalApprovedAmount += amt;

                string st = (r.status ?? "").ToString();
                if (st == "Paid") TotalPaidCount++;
                else TotalStaffApprovedCount++;
            }

            // 3. Actioned History:
            var actionedQ = $@"
                SELECT * FROM (
                    SELECT
                        id,
                        COALESCE(request_number, CONCAT('TR-', id)) as requestNumber,
                        'Transport' as receiptType,
                        COALESCE(pickup_location, 'Wereda') as weredaName,
                        COALESCE(mahberat_name, 'Wereda Mahberat') as mahberatName,
                        COALESCE(driver_name, 'Driver') as driverName,
                        COALESCE(vehicle_plate, 'Vehicle') as vehicleName,
                        COALESCE(actual_kilogram, 0.0) as kilogram,
                        COALESCE(transport_cost, 0.0) as total,
                        DATE_FORMAT(COALESCE(requested_date, created_at), '%Y-%m-%d') as date,
                        COALESCE(requested_time, DATE_FORMAT(COALESCE(requested_date, created_at), '%H:%i')) as time,
                        status,
                        COALESCE(receipt_notes, '') as notes,
                        COALESCE(receipt_photo_url, '') as imageUrl,
                        COALESCE(receipt_submitted_at, created_at) as registered_at,
                        1 as mahberat_approved,
                        COALESCE(mahberat_user_name, staff_name, 'Mahberat') as mahberat_approved_by,
                        COALESCE(mahberat_verification_notes, '') as mahberat_notes,
                        COALESCE(receipt_number, '') as receiptNumber
                    FROM transport_requests
                    WHERE (mahberat_user_id = @UserId OR mahberat_name = @UserName OR @UserId = 0)
                      AND (status IN ('StaffApproved', 'Paid', 'Billed', 'SubCityFinancePaid', 'MahberatVerified', 'Rejected'))

                    UNION ALL

                    SELECT id,
                        COALESCE(receipt_number, CONCAT('SR-', id)) as requestNumber,
                        'Mahberat' as receiptType,
                        COALESCE(wereda_name, 'Wereda') as weredaName,
                        COALESCE(mahberat_name, 'Wereda Mahberat') as mahberatName,
                        COALESCE(driver_name, 'Driver') as driverName,
                        COALESCE(plate_number, 'Vehicle') as vehicleName,
                        COALESCE(kilogram, 0.0) as kilogram,
                        COALESCE(price, 0.0) as total,
                        DATE_FORMAT(receipt_date, '%Y-%m-%d') as date,
                        TIME_FORMAT(receipt_time, '%H:%i:%s') as time,
                        status,
                        COALESCE(notes, '') as notes,
                        COALESCE(image_url, '') as imageUrl,
                        registered_at,
                        mahberat_approved,
                        mahberat_approved_by,
                        mahberat_notes,
                        COALESCE(receipt_number, '') as receiptNumber
                    FROM staff_receipts
                    WHERE (mahberat_user_id = @UserId OR mahberat_name = @UserName OR @UserId = 0)
                      AND (mahberat_approved IS NOT NULL OR status IN ('Approved', 'Billed', 'Paid', 'MahberatRejected', 'Rejected'))

                    UNION ALL

                    SELECT id,
                        CONCAT('OR-', id) as requestNumber,
                        'Outsource' as receiptType,
                        COALESCE(wereda_name, 'Wereda') as weredaName,
                        COALESCE(company_name, 'Outsource') as mahberatName,
                        COALESCE(driver_name, 'Driver') as driverName,
                        COALESCE(plate_number, 'Vehicle') as vehicleName,
                        COALESCE(kilogram, 0.0) as kilogram,
                        COALESCE(price, 0.0) as total,
                        DATE_FORMAT(receipt_date, '%Y-%m-%d') as date,
                        TIME_FORMAT(receipt_time, '%H:%i:%s') as time,
                        status,
                        COALESCE(notes, '') as notes,
                        COALESCE(image_url, '') as imageUrl,
                        registered_at,
                        mahberat_approved,
                        mahberat_approved_by,
                        mahberat_notes,
                        CONCAT('OR-', id) as receiptNumber
                    FROM outsource_receipts
                    WHERE (mahberat_user_id = @UserId OR @UserId = 0)
                      AND (mahberat_approved IS NOT NULL OR status IN ('Approved', 'Billed', 'Paid', 'MahberatRejected', 'Rejected'))
                ) as combined
                WHERE 1=1 {searchFilter} {dateFilter}
                ORDER BY registered_at DESC";

            ActionedReceipts = connection.Query(actionedQ, param).ToList();

            // Determine default active tab
            if (string.IsNullOrEmpty(Tab))
            {
                Tab = PendingReceipts.Count > 0 ? "pending" : "approved";
            }
        }

        // Mahberat approves — sets mahberat_approved = 1
        public IActionResult OnPostApprove(int id, string receiptType, string notes)
        {
            var userName = HttpContext.Session.GetString("UserName");
            if (string.IsNullOrEmpty(userName)) return RedirectToPage("/Login");
            var userId = HttpContext.Session.GetInt32("UserId") ?? 0;

            using var connection = new MySqlConnection(_connectionString);

            if (receiptType == "Transport")
            {
                connection.Execute(
                    @"UPDATE transport_requests 
                      SET status = 'StaffApproved', 
                          level_1_mahberat_status = 'Approved', 
                          level_1_date = NOW(),
                          mahberat_verified_at = NOW(),
                          mahberat_verification_notes = @Notes,
                          updated_at = NOW()
                      WHERE id = @Id 
                        AND (@UserId = 0 OR mahberat_user_id = @UserId OR mahberat_name = @UserName)",
                    new { Notes = notes ?? "", Id = id, UserId = userId, UserName = userName });
            }
            else
            {
                var table = receiptType == "Outsource" ? "outsource_receipts" : "staff_receipts";
                connection.Execute(
                    $@"UPDATE {table} 
                       SET mahberat_approved    = 1, 
                           mahberat_approved_by = @By, 
                           mahberat_approved_at = NOW(),
                           mahberat_notes       = @Notes
                       WHERE id = @Id
                         AND (@UserId = 0 OR mahberat_user_id = @UserId OR mahberat_user_id IS NULL OR mahberat_name = @UserName)",
                    new { By = userName, Notes = notes ?? "", Id = id, UserId = userId, UserName = userName });
            }

            return RedirectToPage(new { tab = "approved" });
        }

        public IActionResult OnPostReject(int id, string receiptType, string notes)
        {
            var userName = HttpContext.Session.GetString("UserName");
            if (string.IsNullOrEmpty(userName)) return RedirectToPage("/Login");
            var userId = HttpContext.Session.GetInt32("UserId") ?? 0;

            using var connection = new MySqlConnection(_connectionString);

            if (receiptType == "Transport")
            {
                connection.Execute(
                    @"UPDATE transport_requests 
                      SET status = 'Rejected', 
                          level_1_mahberat_status = 'Rejected', 
                          level_1_date = NOW(),
                          mahberat_verification_notes = @Notes,
                          updated_at = NOW()
                      WHERE id = @Id 
                        AND (@UserId = 0 OR mahberat_user_id = @UserId OR mahberat_name = @UserName)",
                    new { Notes = notes ?? "", Id = id, UserId = userId, UserName = userName });
            }
            else
            {
                var table = receiptType == "Outsource" ? "outsource_receipts" : "staff_receipts";
                connection.Execute(
                    $@"UPDATE {table} 
                       SET mahberat_approved    = 0, 
                           mahberat_approved_by = @By, 
                           mahberat_approved_at = NOW(),
                           mahberat_notes       = @Notes,
                           status               = 'MahberatRejected'
                       WHERE id = @Id
                         AND (@UserId = 0 OR mahberat_user_id = @UserId OR mahberat_user_id IS NULL OR mahberat_name = @UserName)",
                    new { By = userName, Notes = notes ?? "", Id = id, UserId = userId, UserName = userName });
            }

            return RedirectToPage(new { tab = "actioned" });
        }
    }
}
