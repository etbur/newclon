using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using MySqlConnector;
using Dapper;

namespace CleaningManagmentSystem.Pages.Dashboard.Manager
{
    public class ApprovalsModel : PageModel
    {
        private readonly IConfiguration _configuration;
        private readonly string _connectionString;

        public ApprovalsModel(IConfiguration configuration)
        {
            _configuration = configuration;
            _connectionString = configuration.GetConnectionString("DefaultConnection")
                ?? throw new InvalidOperationException("Connection string not found.");
        }

        public List<dynamic> PendingSubmissions { get; set; } = new();
        public List<dynamic> HistorySubmissions { get; set; } = new();
        public List<dynamic> MonthlyReceipts { get; set; } = new();

        [BindProperty(SupportsGet = true)]
        public string SearchQuery { get; set; } = "";

        [BindProperty(SupportsGet = true)]
        public string HistorySearch { get; set; } = "";

        public decimal DefaultPricePerKg { get; set; } = 1.4m;

        public async Task OnGetAsync()
        {
            var role = (HttpContext.Session.GetString("UserRole") ?? "").ToLower();
            if (HttpContext.Session.GetInt32("UserId") == null ||
                role is not ("manager" or "superadmin" or "hr"))
            {
                Response.Redirect("/Login");
                return;
            }

            using var connection = new MySqlConnection(_connectionString);
            await connection.OpenAsync();
            await Services.SystemSettingsHelper.EnsureEscalationColumnsAsync(connection);

            // Load default price
            try
            {
                var value = await connection.QueryFirstOrDefaultAsync<string>(
                    "SELECT setting_value FROM system_settings WHERE setting_key = 'DefaultPricePerKg'");
                if (value != null && decimal.TryParse(value, out var price))
                    DefaultPricePerKg = price;
            }
            catch { }

            // ── Pending (includes escalated late receipts awaiting Manager final approval) ──
            var pendingQuery = @"
                SELECT * FROM (
                    SELECT id, 'Mahberat' as receiptType,
                        wereda_name as weredaName, mahberat_name as mahberatName,
                        driver_name as driverName, plate_number as vehicleName,
                        kilogram, price as total,
                        DATE_FORMAT(receipt_date, '%Y-%m-%d') as date,
                        TIME_FORMAT(receipt_time, '%H:%i:%s') as time,
                        status, notes, image_url as imageUrl, registered_at,
                        mahberat_permission_letter as permissionLetter,
                        staff_escalated_by as escalatedBy,
                        DATE_FORMAT(staff_escalated_at, '%Y-%m-%d %H:%i') as escalatedAt,
                        staff_escalation_notes as escalationNotes,
                        COALESCE(is_late_submission, 0) as isLate
                    FROM staff_receipts
                    WHERE status = 'PendingManagerApproval'

                    UNION ALL

                    SELECT id, 'Outsource' as receiptType,
                        wereda_name as weredaName, company_name as mahberatName,
                        driver_name as driverName, plate_number as vehicleName,
                        kilogram, price as total,
                        DATE_FORMAT(receipt_date, '%Y-%m-%d') as date,
                        TIME_FORMAT(receipt_time, '%H:%i:%s') as time,
                        status, notes, image_url as imageUrl, registered_at,
                        mahberat_permission_letter as permissionLetter,
                        staff_escalated_by as escalatedBy,
                        DATE_FORMAT(staff_escalated_at, '%Y-%m-%d %H:%i') as escalatedAt,
                        staff_escalation_notes as escalationNotes,
                        COALESCE(is_late_submission, 0) as isLate
                    FROM outsource_receipts
                    WHERE status = 'PendingManagerApproval'

                    UNION ALL

                    SELECT tr.id, 'Transport' as receiptType,
                        COALESCE(NULLIF(TRIM(tr.pickup_location),''), '') as weredaName,
                        COALESCE(NULLIF(TRIM(tr.mahberat_name),''), NULLIF(TRIM(tr.mahberat_user_name),''), 'Wereda Mahberat') as mahberatName,
                        COALESCE(tr.driver_name, '') as driverName,
                        COALESCE(tr.vehicle_plate, '') as vehicleName,
                        COALESCE(tr.actual_kilogram, 0) as kilogram,
                        COALESCE(tr.transport_cost, 0) as total,
                        COALESCE(DATE_FORMAT(COALESCE(tr.receipt_submitted_at, tr.requested_date, tr.created_at), '%Y-%m-%d'), '') as date,
                        COALESCE(TIME_FORMAT(COALESCE(tr.receipt_submitted_at, tr.created_at), '%H:%i:%s'), '') as time,
                        tr.status,
                        COALESCE(tr.passenger_item_details, '') as notes,
                        tr.receipt_photo_url as imageUrl,
                        COALESCE(tr.receipt_submitted_at, tr.created_at) as registered_at,
                        tr.mahberat_permission_letter as permissionLetter,
                        tr.staff_escalated_by as escalatedBy,
                        DATE_FORMAT(tr.staff_escalated_at, '%Y-%m-%d %H:%i') as escalatedAt,
                        tr.staff_escalation_notes as escalationNotes,
                        COALESCE(tr.is_late_submission, 0) as isLate
                    FROM transport_requests tr
                    WHERE tr.status = 'PendingManagerApproval'

                    UNION ALL

                    SELECT pr.id, 'Private' as receiptType,
                        COALESCE(pr.wereda_name, '') as weredaName,
                        COALESCE(pr.company_name, 'Private') as mahberatName,
                        COALESCE(pr.driver_name, '') as driverName,
                        COALESCE(pr.plate_number, '') as vehicleName,
                        COALESCE(pr.kilogram, 0) as kilogram,
                        ROUND(COALESCE(NULLIF(pr.total_amount, 0), COALESCE(pr.kilogram, 0) * COALESCE(pr.price, 0)), 2) as total,
                        DATE_FORMAT(pr.receipt_date, '%Y-%m-%d') as date,
                        TIME_FORMAT(pr.receipt_time, '%H:%i:%s') as time,
                        pr.status, pr.notes, pr.image_url as imageUrl, pr.registered_at,
                        pr.mahberat_permission_letter as permissionLetter,
                        pr.staff_escalated_by as escalatedBy,
                        DATE_FORMAT(pr.staff_escalated_at, '%Y-%m-%d %H:%i') as escalatedAt,
                        pr.staff_escalation_notes as escalationNotes,
                        COALESCE(pr.is_late_submission, 0) as isLate
                    FROM private_company_receipts pr
                    WHERE pr.status = 'PendingManagerApproval'
                ) as combined
                WHERE status = 'PendingManagerApproval'";

            if (!string.IsNullOrEmpty(SearchQuery))
                pendingQuery += " AND (weredaName LIKE @Search OR driverName LIKE @Search OR vehicleName LIKE @Search OR mahberatName LIKE @Search)";
            pendingQuery += " ORDER BY registered_at DESC";

            PendingSubmissions = (await connection.QueryAsync(pendingQuery,
                new { Search = "%" + SearchQuery + "%" })).ToList();

            // ── History (Finalized Late Receipts: Approved / Rejected) ──
            var historyQuery = @"
                SELECT * FROM (
                    SELECT id, 'Mahberat' as receiptType,
                        wereda_name as weredaName, mahberat_name as mahberatName,
                        driver_name as driverName, plate_number as vehicleName,
                        kilogram, price as total,
                        DATE_FORMAT(receipt_date, '%Y-%m-%d') as date,
                        TIME_FORMAT(receipt_time, '%H:%i:%s') as time,
                        status, notes, image_url as imageUrl, registered_at
                    FROM staff_receipts
                    WHERE COALESCE(is_late_submission, 0) = 1

                    UNION ALL

                    SELECT id, 'Outsource' as receiptType,
                        wereda_name as weredaName, company_name as mahberatName,
                        driver_name as driverName, plate_number as vehicleName,
                        kilogram, price as total,
                        DATE_FORMAT(receipt_date, '%Y-%m-%d') as date,
                        TIME_FORMAT(receipt_time, '%H:%i:%s') as time,
                        status, notes, image_url as imageUrl, registered_at
                    FROM outsource_receipts
                    WHERE COALESCE(is_late_submission, 0) = 1

                    UNION ALL

                    SELECT tr.id, 'Transport' as receiptType,
                        COALESCE(NULLIF(TRIM(tr.pickup_location),''), '') as weredaName,
                        COALESCE(NULLIF(TRIM(tr.mahberat_name),''), NULLIF(TRIM(tr.mahberat_user_name),''), 'Wereda Mahberat') as mahberatName,
                        COALESCE(tr.driver_name, '') as driverName,
                        COALESCE(tr.vehicle_plate, '') as vehicleName,
                        COALESCE(tr.actual_kilogram, 0) as kilogram,
                        COALESCE(tr.transport_cost, 0) as total,
                        COALESCE(DATE_FORMAT(COALESCE(tr.receipt_submitted_at, tr.requested_date, tr.created_at), '%Y-%m-%d'), '') as date,
                        COALESCE(TIME_FORMAT(COALESCE(tr.receipt_submitted_at, tr.created_at), '%H:%i:%s'), '') as time,
                        tr.status,
                        COALESCE(tr.passenger_item_details, '') as notes,
                        tr.receipt_photo_url as imageUrl,
                        COALESCE(tr.receipt_submitted_at, tr.created_at) as registered_at
                    FROM transport_requests tr
                    WHERE COALESCE(tr.is_late_submission, 0) = 1

                    UNION ALL

                    SELECT pr.id, 'Private' as receiptType,
                        COALESCE(pr.wereda_name, '') as weredaName,
                        COALESCE(pr.company_name, 'Private') as mahberatName,
                        COALESCE(pr.driver_name, '') as driverName,
                        COALESCE(pr.plate_number, '') as vehicleName,
                        COALESCE(pr.kilogram, 0) as kilogram,
                        ROUND(COALESCE(NULLIF(pr.total_amount, 0), COALESCE(pr.kilogram, 0) * COALESCE(pr.price, 0)), 2) as total,
                        DATE_FORMAT(pr.receipt_date, '%Y-%m-%d') as date,
                        TIME_FORMAT(pr.receipt_time, '%H:%i:%s') as time,
                        pr.status, pr.notes, pr.image_url as imageUrl, pr.registered_at
                    FROM private_company_receipts pr
                    WHERE COALESCE(pr.is_late_submission, 0) = 1
                ) as combined
                WHERE status NOT IN ('Pending', 'PendingManagerApproval')";

            if (!string.IsNullOrEmpty(HistorySearch))
                historyQuery += " AND (weredaName LIKE @HSearch OR driverName LIKE @HSearch OR vehicleName LIKE @HSearch OR mahberatName LIKE @HSearch)";
            historyQuery += " ORDER BY registered_at DESC";

            HistorySubmissions = (await connection.QueryAsync(historyQuery,
                new { HSearch = "%" + HistorySearch + "%" })).ToList();

            // ── Monthly Receipts ──
            var monthlyQuery = @"
                SELECT id, receipt_number as receiptNumber, month, year, total_amount as totalAmount,
                       paid_amount as paidAmount, balance, status, source, created_at as createdAt
                FROM monthly_receipts
                WHERE status IN ('Level 1 Approved', 'Paid')
                ORDER BY created_at DESC";
            MonthlyReceipts = (await connection.QueryAsync(monthlyQuery)).ToList();
        }

        public async Task<IActionResult> OnPostApproveAsync(int id, string receiptType, decimal pricePerKg, decimal totalPrice)
        {
            var managerName = HttpContext.Session.GetString("UserName") ?? "Manager";
            using var connection = new MySqlConnection(_connectionString);
            await connection.OpenAsync();
            await Services.SystemSettingsHelper.EnsureEscalationColumnsAsync(connection);

            decimal defaultRate = 1.4m;
            try
            {
                var val = await connection.QueryFirstOrDefaultAsync<string>(
                    "SELECT setting_value FROM system_settings WHERE setting_key = 'DefaultPricePerKg'");
                if (val != null && decimal.TryParse(val, out var p)) defaultRate = p;
            }
            catch { }

            decimal effectiveRate = pricePerKg > 0 ? pricePerKg : defaultRate;

            if (receiptType == "Transport")
            {
                await connection.ExecuteAsync(
                    "UPDATE transport_requests SET status = 'Approved', transport_cost = COALESCE(NULLIF(transport_cost, 0), ROUND(COALESCE(actual_kilogram, 0) * @Rate, 2)) WHERE id = @Id",
                    new { Id = id, Rate = effectiveRate });

                var tr = await connection.QueryFirstOrDefaultAsync<dynamic>(
                    @"SELECT tr.*,
                             COALESCE(NULLIF(TRIM(tr.pickup_location),''), w.name, '') AS resolved_wereda,
                             COALESCE(tr.receipt_wereda_id, m.wereda_id, dm.wereda_id, 0) AS resolved_wereda_id,
                             COALESCE(NULLIF(TRIM(tr.mahberat_name),''), m.name, dm.name, NULLIF(TRIM(tr.mahberat_user_name),''), 'Wereda Mahberat') AS resolved_mahberat,
                             COALESCE(tr.mahberat_id, m.id, dm.id, 0) AS resolved_mahberat_id
                      FROM transport_requests tr
                      LEFT JOIN mahberats m ON m.id = tr.mahberat_id OR (tr.mahberat_id IS NULL AND tr.mahberat_user_id IS NOT NULL AND m.user_id = tr.mahberat_user_id)
                      LEFT JOIN users u ON u.id = tr.driver_user_id
                      LEFT JOIN mahberats dm ON dm.id = u.mahberat_id
                      LEFT JOIN weredas w ON w.id = COALESCE(tr.receipt_wereda_id, m.wereda_id, dm.wereda_id)
                      WHERE tr.id = @Id", new { Id = id });

                if (tr != null)
                {
                    decimal kg = 0m;
                    try { kg = Convert.ToDecimal(tr.actual_kilogram ?? 0m); } catch { }
                    decimal tot = Math.Round(kg * effectiveRate, 2);
                    string rcpNum = string.IsNullOrWhiteSpace((string?)tr.receipt_number)
                        ? $"RCP-{DateTime.Now:yyyyMMdd}-{id:D4}"
                        : (string)tr.receipt_number;
                    DateTime rDate = DateTime.Today;
                    try
                    {
                        if (tr.receipt_submitted_at != null) rDate = Convert.ToDateTime(tr.receipt_submitted_at);
                        else if (tr.requested_date != null) rDate = Convert.ToDateTime(tr.requested_date);
                    }
                    catch { }

                    var existingSrId = await connection.QueryFirstOrDefaultAsync<int?>(
                        "SELECT id FROM staff_receipts WHERE transport_request_id = @TrId LIMIT 1", new { TrId = id });

                    if (existingSrId.HasValue && existingSrId.Value > 0)
                    {
                        await connection.ExecuteAsync(
                            @"UPDATE staff_receipts
                              SET status = 'Approved', price = @Rate, total_price = @Total,
                                  receipt_number = COALESCE(NULLIF(receipt_number, ''), @RcpNum),
                                  registered_by = COALESCE(NULLIF(registered_by, ''), @By),
                                  registered_at = COALESCE(registered_at, NOW()),
                                  approved_by = @By, approved_at = NOW(),
                                  is_late_submission = 1,
                                  mahberat_permission_letter = COALESCE(@Letter, mahberat_permission_letter),
                                  staff_escalated_by = COALESCE(@EscBy, staff_escalated_by),
                                  staff_escalated_at = COALESCE(@EscAt, staff_escalated_at),
                                  staff_escalation_notes = COALESCE(@EscNotes, staff_escalation_notes),
                                  updated_at = NOW()
                              WHERE id = @SrId",
                            new
                            {
                                SrId = existingSrId.Value,
                                Rate = effectiveRate,
                                Total = tot,
                                RcpNum = rcpNum,
                                By = managerName,
                                Letter = (string?)tr.mahberat_permission_letter,
                                EscBy = (string?)tr.staff_escalated_by,
                                EscAt = (DateTime?)tr.staff_escalated_at,
                                EscNotes = (string?)tr.staff_escalation_notes
                            });
                    }
                    else
                    {
                        await connection.ExecuteAsync(
                            @"INSERT INTO staff_receipts
                                (wereda_id, wereda_name, mahberat_id, mahberat_name,
                                 plate_number, driver_id, driver_name,
                                 receipt_time, receipt_date, kilogram, price, total_price,
                                 registered_by, status, registered_at, receipt_number,
                                 receipt_type, image_url, approved_by, approved_at,
                                 transport_request_id, is_late_submission,
                                 mahberat_permission_letter, staff_escalated_by, staff_escalated_at, staff_escalation_notes)
                              VALUES
                                (@WId, @WName, @MId, @MName,
                                 @Plate, @DId, @DName,
                                 @RTime, @RDate, @Kg, @Rate, @Total,
                                 @By, 'Approved', NOW(), @RcpNum,
                                 'Mahberat', @Img, @By, NOW(),
                                 @TrId, 1,
                                 @Letter, @EscBy, @EscAt, @EscNotes)",
                            new
                            {
                                WId = Convert.ToInt32(tr.resolved_wereda_id ?? 0),
                                WName = (string?)tr.resolved_wereda ?? "",
                                MId = Convert.ToInt32(tr.resolved_mahberat_id ?? 0),
                                MName = (string?)tr.resolved_mahberat ?? "Wereda Mahberat",
                                Plate = (string?)tr.vehicle_plate ?? "",
                                DId = tr.driver_user_id != null ? Convert.ToInt32(tr.driver_user_id) : 0,
                                DName = (string?)tr.driver_name ?? "",
                                RTime = rDate.ToString("HH:mm:ss"),
                                RDate = rDate.Date,
                                Kg = kg,
                                Rate = effectiveRate,
                                Total = tot,
                                By = managerName,
                                RcpNum = rcpNum,
                                Img = (string?)tr.receipt_photo_url,
                                TrId = id,
                                Letter = (string?)tr.mahberat_permission_letter,
                                EscBy = (string?)tr.staff_escalated_by,
                                EscAt = (DateTime?)tr.staff_escalated_at,
                                EscNotes = (string?)tr.staff_escalation_notes
                            });
                    }
                }
            }
            else if (receiptType == "Private")
            {
                await connection.ExecuteAsync(
                    @"UPDATE private_company_receipts
                      SET status = 'Approved',
                          receipt_number = COALESCE(NULLIF(receipt_number, ''), CONCAT('PRV-', DATE_FORMAT(NOW(), '%Y%m%d-'), LPAD(id, 4, '0'))),
                          approved_by = @By, approved_at = NOW(), updated_at = NOW()
                      WHERE id = @Id",
                    new { Id = id, By = managerName });
            }
            else if (receiptType == "Outsource")
            {
                await connection.ExecuteAsync(
                    @"UPDATE outsource_receipts
                      SET status = 'Approved', price = @Rate,
                          receipt_number = COALESCE(NULLIF(receipt_number, ''), CONCAT('OS-', DATE_FORMAT(NOW(), '%Y%m%d-'), LPAD(id, 4, '0'))),
                          approved_by = @By, approved_at = NOW(), updated_at = NOW()
                      WHERE id = @Id",
                    new { Id = id, Rate = effectiveRate, By = managerName });
            }
            else
            {
                await connection.ExecuteAsync(
                    @"UPDATE staff_receipts
                      SET status = 'Approved', price = @Rate,
                          total_price = ROUND(COALESCE(kilogram, 0) * @Rate, 2),
                          receipt_number = COALESCE(NULLIF(receipt_number, ''), CONCAT('RCP-', DATE_FORMAT(NOW(), '%Y%m%d-'), LPAD(id, 4, '0'))),
                          registered_by = COALESCE(NULLIF(registered_by, ''), @By),
                          registered_at = COALESCE(registered_at, NOW()),
                          approved_by = @By, approved_at = NOW(), updated_at = NOW()
                      WHERE id = @Id",
                    new { Id = id, Rate = effectiveRate, By = managerName });
            }

            TempData["SuccessMessage"] = $"Late {receiptType} receipt #{id} has been finally approved and auto-registered!";
            return RedirectToPage();
        }

        public async Task<IActionResult> OnPostRejectAsync(int id, string receiptType)
        {
            using var connection = new MySqlConnection(_connectionString);
            var table = receiptType switch
            {
                "Outsource" => "outsource_receipts",
                "Transport" => "transport_requests",
                "Private"   => "private_company_receipts",
                _           => "staff_receipts"
            };
            await connection.ExecuteAsync($"UPDATE `{table}` SET status = 'Rejected' WHERE id = @Id", new { Id = id });
            TempData["SuccessMessage"] = $"{receiptType} receipt #{id} rejected.";
            return RedirectToPage();
        }

        public async Task<IActionResult> OnPostApproveMonthlyAsync(int id)
        {
            using var connection = new MySqlConnection(_connectionString);
            await connection.ExecuteAsync("UPDATE monthly_receipts SET status = 'Paid', updated_at = NOW() WHERE id = @Id", new { Id = id });
            return RedirectToPage(new { tab = "monthly" });
        }
    }
}
