using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using MySqlConnector;
using Dapper;
using CleaningManagmentSystem.Models;
using System.Text.Json;

namespace CleaningManagmentSystem.Pages.Dashboard.Staff
{
    [IgnoreAntiforgeryToken]
    public class MonthlyClosingModel : PageModel
    {
        private readonly string _connectionString;

        [BindProperty(SupportsGet = true)]
        public string ReceiptType { get; set; } = "all";

        [BindProperty(SupportsGet = true)]
        public string FromDate { get; set; }

        [BindProperty(SupportsGet = true)]
        public string ToDate { get; set; }

        [BindProperty]
        public string Message { get; set; } = "";

        [BindProperty]
        public bool IsSuccess { get; set; }

        // Price per KG loaded from system_settings
        public decimal PricePerKg { get; set; } = 1.40m;

        public string SelectedReceiptType => ReceiptType;
        public DateTime FromDateObj => DateTime.TryParse(FromDate, out var d) ? d : new DateTime(DateTime.Now.Year, DateTime.Now.Month, 1);
        public DateTime ToDateObj => DateTime.TryParse(ToDate, out var d) ? d : DateTime.Now;

        public List<ReceiptSummary> Receipts { get; set; } = new();

        public int TotalCount    => Receipts.Count;
        public int UnbilledCount => Receipts.Count(r => r.status == "Registered" || r.status == "Pending");
        public int BilledCount   => Receipts.Count(r => r.status == "Billed");
        public int ApprovedCount => Receipts.Count(r => r.status == "Approved" || r.status == "MahberatApproved");
        public int PaidCount     => Receipts.Count(r => r.status == "Paid" || r.status == "SubCityFinancePaid" || r.status == "Closed");

        public decimal TotalKg        => Receipts.Sum(r => (decimal)r.kilogram);
        public decimal TotalAmount    => Receipts.Sum(r => (decimal)r.total_price);
        public decimal UnbilledAmount => Receipts.Where(r => r.status == "Registered" || r.status == "Pending").Sum(r => (decimal)r.total_price);
        public decimal BilledAmount   => Receipts.Where(r => r.status == "Billed").Sum(r => (decimal)r.total_price);
        public decimal ApprovedAmount => Receipts.Where(r => r.status == "Approved" || r.status == "MahberatApproved").Sum(r => (decimal)r.total_price);
        public decimal PaidAmount     => Receipts.Where(r => r.status == "Paid" || r.status == "SubCityFinancePaid" || r.status == "Closed").Sum(r => (decimal)r.total_price);

        public class ReceiptSummary
        {
            public int       id             { get; set; }
            public string    receipt_number { get; set; } = "";
            public string    receipt_type   { get; set; } = "";
            public DateTime? receipt_date   { get; set; }
            public string    driver_name    { get; set; } = "";
            public string    plate_number   { get; set; } = "";
            public string    wereda_name    { get; set; } = "";
            public string    mahberat_name  { get; set; } = "";
            public decimal   kilogram       { get; set; }
            public decimal   price          { get; set; }   // rate per KG
            public decimal   total_price    { get; set; }
            public string    status         { get; set; } = "";
        }

        public MonthlyClosingModel(IConfiguration configuration)
        {
            _connectionString = configuration.GetConnectionString("DefaultConnection") ??
                "Server=localhost;Port=3306;Database=yeka_cleaning;User=root;Password=;";
        }

        public IActionResult OnGet()
        {
            var userName = HttpContext.Session.GetString("UserName");
            var userRole = HttpContext.Session.GetString("UserRole");

            if (string.IsNullOrEmpty(userName) || !RoleHelper.IsStaffRole(userRole))
                return RedirectToPage("/Login");

            if (string.IsNullOrEmpty(FromDate))
                FromDate = new DateTime(DateTime.Now.Year, DateTime.Now.Month, 1).ToString("yyyy-MM-dd");
            if (string.IsNullOrEmpty(ToDate))
                ToDate = DateTime.Now.ToString("yyyy-MM-dd");

            LoadPricePerKg();
            LoadReceipts();
            return Page();
        }

        // ── Load global price per KG from system_settings ───────────────────
        private void LoadPricePerKg()
        {
            try
            {
                using var conn = new MySqlConnection(_connectionString);
                var val = conn.QueryFirstOrDefault<string>(
                    "SELECT setting_value FROM system_settings WHERE setting_key = 'DefaultPricePerKg' LIMIT 1");
                if (val != null && decimal.TryParse(val, out var p) && p > 0)
                    PricePerKg = p;
            }
            catch { /* use default 1.40 */ }
        }

        private void LoadReceipts()
        {
            using var conn = new MySqlConnection(_connectionString);
            conn.Open();

            var staffSubCityId = HttpContext.Session.GetInt32("SubCityId");
            var dateParams = new {
                FromDate  = FromDateObj.ToString("yyyy-MM-dd"),
                ToDate    = ToDateObj.ToString("yyyy-MM-dd"),
                SubCityId = (staffSubCityId.HasValue && staffSubCityId.Value > 0) ? (int?)staffSubCityId.Value : null
            };

            // ── staff_receipts (mahberat) ─────────────────────────────────────
            if (ReceiptType == "all" || ReceiptType == "mahberat")
            {
                try
                {
                    var sql = @"
                        SELECT
                            id,
                            COALESCE(receipt_number, CONCAT('RCPT-', id)) AS receipt_number,
                            'mahberat'                                     AS receipt_type,
                            COALESCE(receipt_date, created_at)             AS receipt_date,
                            driver_name,
                            plate_number,
                            wereda_name,
                            COALESCE(mahberat_name, wereda_name)           AS mahberat_name,
                            COALESCE(kilogram, 0)                          AS kilogram,
                            COALESCE(price, 0)                             AS price,
                            ROUND(COALESCE(kilogram, 0) * COALESCE(price, 0), 2) AS total_price,
                            COALESCE(status,'Registered')                  AS status
                        FROM staff_receipts
                        WHERE DATE(COALESCE(receipt_date, created_at)) BETWEEN @FromDate AND @ToDate
                        ORDER BY COALESCE(receipt_date, created_at) DESC";
                    Receipts = conn.Query<ReceiptSummary>(sql, dateParams).ToList();
                }
                catch { Receipts = new List<ReceiptSummary>(); }
            }

            // ── outsource_receipts ────────────────────────────────────────────
            if (ReceiptType == "all" || ReceiptType == "outsource")
            {
                try
                {
                    var sql = @"
                        SELECT
                            id,
                            COALESCE(receipt_number, CONCAT('OUT-', id)) AS receipt_number,
                            'outsource'                                   AS receipt_type,
                            COALESCE(receipt_date, created_at)            AS receipt_date,
                            driver_name,
                            plate_number,
                            wereda_name,
                            COALESCE(company_name, wereda_name)           AS mahberat_name,
                            COALESCE(kilogram, 0)                         AS kilogram,
                            COALESCE(price, 0)                            AS price,
                            ROUND(COALESCE(kilogram, 0) * COALESCE(price, 0), 2) AS total_price,
                            COALESCE(status,'Registered')                 AS status
                        FROM outsource_receipts
                        WHERE DATE(COALESCE(receipt_date, created_at)) BETWEEN @FromDate AND @ToDate
                        ORDER BY COALESCE(receipt_date, created_at) DESC";
                    var rows = conn.Query<ReceiptSummary>(sql, dateParams).ToList();
                    Receipts.AddRange(rows);
                }
                catch { }
            }

            // ── private_company_receipts ──────────────────────────────────────
            if (ReceiptType == "all" || ReceiptType == "private")
            {
                try
                {
                    var sql = @"
                        SELECT
                            id,
                            COALESCE(receipt_number, CONCAT('PRV-', id)) AS receipt_number,
                            'private'                                     AS receipt_type,
                            COALESCE(receipt_date, created_at)            AS receipt_date,
                            driver_name,
                            plate_number,
                            wereda_name,
                            COALESCE(company_name, wereda_name)           AS mahberat_name,
                            COALESCE(kilogram, 0)                         AS kilogram,
                            COALESCE(price, 0)                            AS price,
                            ROUND(COALESCE(NULLIF(total_amount,0), kilogram*price), 2) AS total_price,
                            COALESCE(status,'Registered')                 AS status
                        FROM private_company_receipts
                        WHERE DATE(COALESCE(receipt_date, created_at)) BETWEEN @FromDate AND @ToDate
                        ORDER BY COALESCE(receipt_date, created_at) DESC";
                    var rows = conn.Query<ReceiptSummary>(sql, dateParams).ToList();
                    Receipts.AddRange(rows);
                }
                catch { }
            }

            // ── transport_requests (direct) ───────────────────────────────────
            if (ReceiptType == "all" || ReceiptType == "direct")
            {
                try
                {
                    var sql = @"
                        SELECT
                            id,
                            COALESCE(request_number, CONCAT('TR-', id))  AS receipt_number,
                            'direct'                                       AS receipt_type,
                            COALESCE(receipt_submitted_at, requested_date, created_at) AS receipt_date,
                            driver_name,
                            COALESCE(vehicle_plate,'')                    AS plate_number,
                            COALESCE(wereda_name, pickup_location, '')    AS wereda_name,
                            COALESCE(mahberat_name,'')                    AS mahberat_name,
                            COALESCE(actual_kilogram, 0)                  AS kilogram,
                            CASE WHEN COALESCE(actual_kilogram, 0) > 0 AND COALESCE(transport_cost, 0) > 0 
                                 THEN ROUND(transport_cost / actual_kilogram, 4) 
                                 ELSE 0 END                               AS price,
                            COALESCE(transport_cost, 0)                   AS total_price,
                            CASE
                                WHEN status = 'Paid'             THEN 'Paid'
                                WHEN status = 'Closed'           THEN 'Paid'
                                WHEN status = 'StaffApproved'    THEN 'Approved'
                                WHEN status = 'MahberatVerified' THEN 'MahberatApproved'
                                WHEN status = 'ReceiptSubmitted' THEN 'Billed'
                                ELSE 'Registered'
                            END AS status
                        FROM transport_requests
                        WHERE DATE(COALESCE(receipt_submitted_at, requested_date, created_at)) BETWEEN @FromDate AND @ToDate
                        ORDER BY COALESCE(receipt_submitted_at, requested_date, created_at) DESC";
                    var rows = conn.Query<ReceiptSummary>(sql, dateParams).ToList();
                    Receipts.AddRange(rows);
                }
                catch { }
            }

            Receipts = Receipts.OrderByDescending(r => r.receipt_date).ToList();
        }

        // ─────────────────────────────────────────────────────────────────────
        // Helper: resolve the correct table for a single-receipt operation.
        // Falls back to the per-ID type map when present (Tasks #3 / #6).
        // ─────────────────────────────────────────────────────────────────────
        private static string TableFor(string receiptType, string idStr,
                                       Dictionary<string, string>? typeMap)
        {
            // prefer per-ID map (populated by frontend data-type attributes)
            if (typeMap != null && typeMap.TryGetValue(idStr, out var mapped))
                receiptType = mapped;

            return receiptType?.ToLower() switch
            {
                "outsource" => "outsource_receipts",
                "private"   => "private_company_receipts",
                "direct"    => "direct",   // sentinel — caller must handle
                _           => "staff_receipts"
            };
        }

        // ── Bill selected receipts ────────────────────────────────────────────
        // Task #4: direct type now correctly targets transport_requests
        public IActionResult OnPostBill([FromBody] BillRequest request)
        {
            try
            {
                using var conn = new MySqlConnection(_connectionString);
                conn.Open();

                var ids     = request.Ids ?? new List<string>();
                var typeMap = request.ReceiptTypes;

                if (!ids.Any())
                    return new JsonResult(new { success = false, message = "No receipts selected" });

                int updated = 0;
                foreach (var idStr in ids)
                {
                    if (!int.TryParse(idStr, out int id)) continue;

                    var tbl = TableFor(request.ReceiptType ?? "mahberat", idStr, typeMap);

                    if (tbl == "direct")
                    {
                        // Map Registered→ReceiptSubmitted (Billed equivalent) in transport_requests
                        updated += conn.Execute(
                            "UPDATE transport_requests SET status='ReceiptSubmitted', updated_at=NOW() WHERE id=@Id AND status NOT IN ('Paid','Closed','ReceiptSubmitted')",
                            new { Id = id });
                    }
                    else
                    {
                        updated += conn.Execute(
                            $"UPDATE {tbl} SET status='Billed', updated_at=NOW() WHERE id=@Id AND (status IN ('Registered','Pending','Approved','MahberatApproved') OR status IS NULL)",
                            new { Id = id });
                    }
                }

                LoadPricePerKg(); LoadReceipts();
                return new JsonResult(new { success = true, message = $"Billed {updated} receipt(s)" });
            }
            catch (Exception ex) { return new JsonResult(new { success = false, message = ex.Message }); }
        }


        // ── Approve → Paid ────────────────────────────────────────────────────
        // Task #4: direct type now correctly targets transport_requests
        public IActionResult OnPostApprove([FromBody] BillRequest request)
        {
            try
            {
                using var conn = new MySqlConnection(_connectionString);
                conn.Open();

                var ids      = request.Ids ?? new List<string>();
                var typeMap  = request.ReceiptTypes;
                var userName = HttpContext.Session.GetString("UserName") ?? "system";

                if (!ids.Any())
                    return new JsonResult(new { success = false, message = "No receipts selected" });

                int updated = 0;
                foreach (var idStr in ids)
                {
                    if (!int.TryParse(idStr, out int id)) continue;

                    var tbl = TableFor(request.ReceiptType ?? "mahberat", idStr, typeMap);

                    if (tbl == "direct")
                    {
                        updated += conn.Execute(
                            "UPDATE transport_requests SET status='Paid', paid_at=NOW(), updated_at=NOW() WHERE id=@Id AND status IN ('ReceiptSubmitted','StaffApproved','MahberatVerified','Approved','Registered')",
                            new { Id = id });
                    }
                    else
                    {
                        updated += conn.Execute(
                            $"UPDATE {tbl} SET status='Paid', approved_by=@By, approved_at=NOW(), updated_at=NOW() WHERE id=@Id AND status IN ('Billed','Approved','Registered','Pending','MahberatApproved')",
                            new { Id = id, By = userName });
                    }
                }

                LoadPricePerKg(); LoadReceipts();
                return new JsonResult(new { success = true, message = $"Paid {updated} receipt(s)" });
            }
            catch (Exception ex) { return new JsonResult(new { success = false, message = ex.Message }); }
        }


        // ── Bill ALL unbilled + Pay immediately ───────────────────────────────
        // Task #2: transport_requests (direct) now included
        public IActionResult OnPostBillAndPayAll([FromBody] BillRequest request)
        {
            try
            {
                using var conn = new MySqlConnection(_connectionString);
                conn.Open();

                var userName = HttpContext.Session.GetString("UserName") ?? "system";
                var fromDate = FromDateObj.ToString("yyyy-MM-dd");
                var toDate   = ToDateObj.ToString("yyyy-MM-dd");
                var rtype    = (request.ReceiptType ?? "all").ToLower();

                int billed = 0, paid = 0;

                // ── regular receipt tables ────────────────────────────────────
                var tables = new List<string>();
                if (rtype is "all" or "mahberat")  tables.Add("staff_receipts");
                if (rtype is "all" or "outsource") tables.Add("outsource_receipts");
                if (rtype is "all" or "private")   tables.Add("private_company_receipts");

                foreach (var tbl in tables)
                {
                    billed += conn.Execute(
                        $"UPDATE {tbl} SET status='Billed', updated_at=NOW() WHERE (status IN ('Registered','Pending','Approved','MahberatApproved') OR status IS NULL) AND DATE(COALESCE(receipt_date, created_at)) BETWEEN @F AND @T",
                        new { F = fromDate, T = toDate });

                    paid += conn.Execute(
                        $"UPDATE {tbl} SET status='Paid', approved_by=@By, approved_at=NOW(), updated_at=NOW() WHERE status IN ('Billed','Approved','Registered','Pending','MahberatApproved') AND DATE(COALESCE(receipt_date, created_at)) BETWEEN @F AND @T",
                        new { F = fromDate, T = toDate, By = userName });
                }

                // ── transport_requests (direct) ───────────────────────────────
                if (rtype is "all" or "direct")
                {
                    EnsureClosedAtColumn(conn);

                    billed += conn.Execute(
                        @"UPDATE transport_requests
                          SET status='ReceiptSubmitted', updated_at=NOW()
                          WHERE DATE(COALESCE(receipt_submitted_at, requested_date, created_at)) BETWEEN @F AND @T
                            AND status NOT IN ('Paid','Closed','ReceiptSubmitted')",
                        new { F = fromDate, T = toDate });

                    paid += conn.Execute(
                        @"UPDATE transport_requests
                          SET status='Closed', paid_at=COALESCE(paid_at, NOW()), closed_at=NOW(), updated_at=NOW()
                          WHERE DATE(COALESCE(receipt_submitted_at, requested_date, created_at)) BETWEEN @F AND @T
                            AND status IN ('ReceiptSubmitted','StaffApproved','MahberatVerified','Approved','Registered','Paid')",
                        new { F = fromDate, T = toDate });
                }

                LoadPricePerKg(); LoadReceipts();
                return new JsonResult(new {
                    success = true,
                    message = $"Month closed — {billed} billed, {paid} marked as Paid."
                });
            }
            catch (Exception ex) { return new JsonResult(new { success = false, message = ex.Message }); }
        }


        // ── Invoice redirect ──────────────────────────────────────────────────
        public IActionResult OnPostInvoice([FromBody] BillRequest request)
        {
            try
            {
                var ids = request.Ids ?? new List<string>();
                if (!ids.Any())
                    return new JsonResult(new { success = false, message = "No receipts selected" });

                var idsParam = string.Join(",", ids);
                return new JsonResult(new {
                    success  = true,
                    message  = $"Opening invoice for {ids.Count} receipt(s)…",
                    redirect = $"/Dashboard/Staff/Invoice?ids={idsParam}&type={request.ReceiptType ?? "mahberat"}"
                });
            }
            catch (Exception ex) { return new JsonResult(new { success = false, message = ex.Message }); }
        }


        // ── Run Payment (Approved → Paid) ─────────────────────────────────────
        public IActionResult OnPostPayment([FromBody] BillRequest request)
        {
            try
            {
                using var conn = new MySqlConnection(_connectionString);
                conn.Open();

                var ids      = request.Ids ?? new List<string>();
                var typeMap  = request.ReceiptTypes;
                var payBy    = HttpContext.Session.GetString("UserName") ?? "system";

                if (!ids.Any())
                    return new JsonResult(new { success = false, message = "No receipts selected" });

                int updated = 0;
                foreach (var idStr in ids)
                {
                    if (!int.TryParse(idStr, out int id)) continue;

                    var tbl = TableFor(request.ReceiptType ?? "mahberat", idStr, typeMap);

                    if (tbl == "direct")
                    {
                        updated += conn.Execute(
                            "UPDATE transport_requests SET status='Paid', paid_at=NOW(), updated_at=NOW() WHERE id=@Id AND status IN ('ReceiptSubmitted','StaffApproved','MahberatVerified','Approved')",
                            new { Id = id });
                    }
                    else
                    {
                        updated += conn.Execute(
                            $"UPDATE {tbl} SET status='Paid', approved_by=@By, approved_at=NOW(), updated_at=NOW() WHERE id=@Id AND status IN ('Billed','Approved','Registered','Pending','MahberatApproved')",
                            new { Id = id, By = payBy });
                    }
                }

                LoadPricePerKg(); LoadReceipts();
                return new JsonResult(new { success = true, message = $"Payment processed for {updated} receipt(s)" });
            }
            catch (Exception ex) { return new JsonResult(new { success = false, message = ex.Message }); }
        }


        // ── Close Month (selected rows: bill → pay) ───────────────────────────
        // Task #3: each ID routed to its own table via ReceiptTypes map; direct handled
        public IActionResult OnPostCloseMonth([FromBody] BillRequest request)
        {
            try
            {
                using var conn = new MySqlConnection(_connectionString);
                conn.Open();

                var ids      = request.Ids ?? new List<string>();
                var typeMap  = request.ReceiptTypes;   // keyed by id → receipt_type
                var userName = HttpContext.Session.GetString("UserName") ?? "system";

                if (!ids.Any())
                    return new JsonResult(new { success = false, message = "No receipts selected" });

                EnsureClosedAtColumn(conn);
                int billed = 0, paid = 0;

                foreach (var idStr in ids)
                {
                    if (!int.TryParse(idStr, out int id)) continue;

                    var tbl = TableFor(request.ReceiptType ?? "all", idStr, typeMap);

                    if (tbl == "direct")
                    {
                        // Bill equivalent
                        billed += conn.Execute(
                            @"UPDATE transport_requests SET status='ReceiptSubmitted', updated_at=NOW()
                              WHERE id=@Id
                                AND status NOT IN ('Paid','Closed','ReceiptSubmitted')",
                            new { Id = id });

                        // Pay & Close for Monthly Closing
                        paid += conn.Execute(
                            @"UPDATE transport_requests SET status='Closed', paid_at=COALESCE(paid_at, NOW()), closed_at=NOW(), updated_at=NOW()
                              WHERE id=@Id AND status IN ('ReceiptSubmitted','StaffApproved','MahberatVerified','Approved','Registered','Paid')",
                            new { Id = id });
                    }
                    else
                    {
                        // Bill then Pay — only touches the one correct table
                        billed += conn.Execute(
                            $"UPDATE {tbl} SET status='Billed', updated_at=NOW() WHERE id=@Id AND (status IN ('Registered','Pending','Approved','MahberatApproved') OR status IS NULL)",
                            new { Id = id });

                        paid += conn.Execute(
                            $"UPDATE {tbl} SET status='Paid', approved_by=@By, approved_at=NOW(), updated_at=NOW() WHERE id=@Id AND status IN ('Billed','Registered','Pending','Approved','MahberatApproved')",
                            new { Id = id, By = userName });
                    }
                }

                LoadPricePerKg(); LoadReceipts();
                return new JsonResult(new { success = true, message = $"Month closed: {billed} billed, {paid} paid" });
            }
            catch (Exception ex) { return new JsonResult(new { success = false, message = ex.Message }); }
        }


        // ── Driver Letter ─────────────────────────────────────────────────────
        public IActionResult OnPostDriverLetter([FromBody] BillRequest request)
        {
            try
            {
                var ids = request.Ids ?? new List<string>();
                if (!ids.Any())
                    return new JsonResult(new { success = false, message = "No receipts selected" });

                var idsParam = string.Join(",", ids);
                return new JsonResult(new {
                    success  = true,
                    message  = "Generating driver payment letter…",
                    redirect = $"/Dashboard/Staff/Invoice?ids={idsParam}&type={request.ReceiptType}&driverLetter=true"
                });
            }
            catch (Exception ex) { return new JsonResult(new { success = false, message = ex.Message }); }
        }


        // ── Monthly Payment Letter ────────────────────────────────────────────
        public IActionResult OnPostMonthlyPaymentLetter([FromBody] BillRequest request)
        {
            try
            {
                var ids = request.Ids ?? new List<string>();
                if (!ids.Any())
                    return new JsonResult(new { success = false, message = "No receipts selected" });

                var idsParam     = string.Join(",", ids);
                // Serialise per-ID type map so the letter page can route correctly
                var typeMapJson  = System.Text.Json.JsonSerializer.Serialize(request.ReceiptTypes ?? new Dictionary<string, string>());
                var encodedMap   = Uri.EscapeDataString(typeMapJson);

                return new JsonResult(new {
                    success  = true,
                    message  = "Generating monthly payment letter grouped by driver…",
                    redirect = $"/Dashboard/Staff/MonthlyPaymentLetter?ids={idsParam}&type={request.ReceiptType}&fromDate={FromDate}&toDate={ToDate}&typeMap={encodedMap}"
                });
            }
            catch (Exception ex) { return new JsonResult(new { success = false, message = ex.Message }); }
        }

        private static void EnsureClosedAtColumn(MySqlConnection conn)
        {
            try
            {
                conn.Execute("ALTER TABLE transport_requests ADD COLUMN closed_at DATETIME NULL");
            }
            catch { }
        }
    }

    // ── Task #6: BillRequest now carries per-ID type map ─────────────────────
    public class BillRequest
    {
        public List<string>?              Ids          { get; set; }
        public string?                    ReceiptType  { get; set; }
        /// <summary>
        /// Maps each receipt id (string) → receipt_type ("mahberat"|"outsource"|"private"|"direct").
        /// Populated by the frontend from each row's data-type attribute.
        /// Allows CloseMonth / Bill / Approve to route each ID to the correct DB table.
        /// </summary>
        public Dictionary<string, string>? ReceiptTypes { get; set; }
    }
}
