using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using MySqlConnector;
using Dapper;

namespace CleaningManagmentSystem.Pages.Dashboard.WeredaMahberat
{
    public class ReportsModel : PageModel
    {
        private readonly string _cs;

        public ReportsModel(IConfiguration configuration)
        {
            _cs = configuration.GetConnectionString("DefaultConnection") ?? "";
        }

        // ── Filter params ──────────────────────────────────────────────────
        [BindProperty(SupportsGet = true)]
        public string? FromDate { get; set; }

        [BindProperty(SupportsGet = true)]
        public string? ToDate { get; set; }

        [BindProperty(SupportsGet = true)]
        public string? ReportType { get; set; } = "all";

        // ── Mahberat Info ──────────────────────────────────────────────────
        public string MahberatName { get; set; } = "Wereda Mahberat";
        public int    MahberatId   { get; set; } = 1;

        // ── Receipt KPIs ───────────────────────────────────────────────────
        public int     TotalReceipts    { get; set; }
        public int     PendingReceipts  { get; set; }
        public int     ApprovedReceipts { get; set; }
        public int     PaidReceipts     { get; set; }
        public decimal TotalKg          { get; set; }
        public decimal TotalAmount      { get; set; }
        public decimal AvgKgPerReceipt  { get; set; }

        // ── Transport KPIs ─────────────────────────────────────────────────
        public int     TotalTransport      { get; set; }
        public int     PaidTransport       { get; set; }
        public int     PendingTransport    { get; set; }
        public decimal TotalTransportCost  { get; set; }

        // ── Billing KPIs (monthly_receipts) ───────────────────────────────
        public int     TotalBills          { get; set; }
        public int     PendingBills        { get; set; }
        public int     ApprovedBills       { get; set; }
        public int     PaidBills           { get; set; }
        public decimal TotalBilledAmount   { get; set; }
        public decimal TotalPaidBillAmount { get; set; }
        public decimal TotalBillBalance    { get; set; }
        public List<dynamic> BillingRows   { get; set; } = new();

        // ── Permit / double-entry rows ─────────────────────────────────────
        public List<dynamic> PermitRows    { get; set; } = new();

        // ── Chart data ─────────────────────────────────────────────────────
        public List<string>  ChartMonthLabels  { get; set; } = new();
        public List<decimal> ChartMonthKg      { get; set; } = new();
        public List<decimal> ChartMonthAmt     { get; set; } = new();

        public List<string>  ChartDriverLabels { get; set; } = new();
        public List<decimal> ChartDriverKg     { get; set; } = new();

        public List<string>  ChartWeredaLabels { get; set; } = new();
        public List<decimal> ChartWeredaKg     { get; set; } = new();

        // Monthly billing trend (for report generator chart)
        public List<string>  ChartBillMonthLabels { get; set; } = new();
        public List<decimal> ChartBillMonthAmt    { get; set; } = new();
        public List<decimal> ChartBillMonthPaid   { get; set; } = new();

        // ── Table data ─────────────────────────────────────────────────────
        public List<dynamic> ReceiptRows    { get; set; } = new();
        public List<dynamic> TransportRows  { get; set; } = new();

        // ── Status breakdown for donuts ────────────────────────────────────
        public int RPending  { get; set; }
        public int RApproved { get; set; }
        public int RBilled   { get; set; }

        public int TPending  { get; set; }
        public int TActive   { get; set; }
        public int TInReview { get; set; }
        public int TPaid     { get; set; }
        public int TRejected { get; set; }

        // ── Add-bill form (POST) ───────────────────────────────────────────
        [BindProperty]
        public string? BillReceiptNumber { get; set; }

        [BindProperty]
        public string? BillMonth { get; set; }

        [BindProperty]
        public int BillYear { get; set; }

        [BindProperty]
        public decimal BillTotalAmount { get; set; }

        [BindProperty]
        public decimal BillPaidAmount { get; set; }

        [BindProperty]
        public string? BillSource { get; set; }

        [BindProperty]
        public string? BillStatus { get; set; }

        // ── Messages ───────────────────────────────────────────────────────
        public string? SuccessMessage { get; set; }
        public string? DbError        { get; set; }

        // ── Remembered last-entry values (TempData) ────────────────────────
        [TempData] public string? LastBillMonth  { get; set; }
        [TempData] public int?    LastBillYear   { get; set; }
        [TempData] public string? LastBillSource { get; set; }

        // ══════════════════════════════════════════════════════════════════
        //  GET
        // ══════════════════════════════════════════════════════════════════
        public IActionResult OnGet()
        {
            var userName = HttpContext.Session.GetString("UserName");
            if (string.IsNullOrEmpty(userName))
                return RedirectToPage("/Login");

            SuccessMessage = TempData["SuccessMessage"] as string;

            var userId = HttpContext.Session.GetInt32("UserId") ?? 0;

            // Default range: Start of current year to today for comprehensive reporting
            if (string.IsNullOrEmpty(FromDate))
                FromDate = new DateTime(DateTime.Today.Year, 1, 1).ToString("yyyy-MM-dd");
            if (string.IsNullOrEmpty(ToDate))
                ToDate = DateTime.Today.ToString("yyyy-MM-dd");

            // Pre-populate add-bill form with remembered values
            BillMonth  = LastBillMonth  ?? DateTime.Today.ToString("MMMM");
            BillYear   = LastBillYear   ?? DateTime.Today.Year;
            BillSource = LastBillSource ?? "";

            ResolveMahberat(userId, userName);
            LoadData(userId);
            return Page();
        }

        private void ResolveMahberat(int userId, string userName)
        {
            try
            {
                using var db = new MySqlConnection(_cs);
                var row = db.QueryFirstOrDefault<dynamic>(
                    "SELECT id, name FROM mahberats WHERE user_id=@uid LIMIT 1",
                    new { uid = userId });

                if (row == null)
                {
                    row = db.QueryFirstOrDefault<dynamic>(
                        @"SELECT m.id, m.name 
                          FROM users u 
                          JOIN mahberats m ON m.id = u.mahberat_id 
                          WHERE u.id = @uid LIMIT 1",
                        new { uid = userId });
                }

                if (row == null && !string.IsNullOrWhiteSpace(userName))
                {
                    row = db.QueryFirstOrDefault<dynamic>(
                        "SELECT id, name FROM mahberats WHERE name LIKE CONCAT('%', @name, '%') LIMIT 1",
                        new { name = userName.Trim() });
                }

                if (row == null)
                {
                    row = db.QueryFirstOrDefault<dynamic>(
                        "SELECT id, name FROM mahberats WHERE is_active = 1 OR is_active IS NULL ORDER BY id ASC LIMIT 1");
                }

                MahberatId   = (int)(row?.id   ?? 1);
                MahberatName = (string)(row?.name ?? (string.IsNullOrWhiteSpace(userName) ? "Wereda Mahberat" : userName.Trim()));
            }
            catch
            {
                MahberatId   = 1;
                MahberatName = string.IsNullOrWhiteSpace(userName) ? "Wereda Mahberat" : userName.Trim();
            }
        }

        // ══════════════════════════════════════════════════════════════════
        //  POST: Add Bill
        // ══════════════════════════════════════════════════════════════════
        public IActionResult OnPostAddBill()
        {
            var userName = HttpContext.Session.GetString("UserName");
            if (string.IsNullOrEmpty(userName))
                return RedirectToPage("/Login");

            var userId = HttpContext.Session.GetInt32("UserId") ?? 0;
            ResolveMahberat(userId, userName);

            if (string.IsNullOrWhiteSpace(BillReceiptNumber))
            {
                DbError = "Receipt number is required.";
                LoadData(userId);
                return Page();
            }

            try
            {
                using var db = new MySqlConnection(_cs);

                // Check duplicate
                var exists = db.QueryFirstOrDefault<int>(
                    "SELECT COUNT(*) FROM monthly_receipts WHERE receipt_number=@rn",
                    new { rn = BillReceiptNumber });
                if (exists > 0)
                {
                    DbError = $"Receipt number '{BillReceiptNumber}' already exists.";
                    LoadData(userId);
                    return Page();
                }

                string src = BillSource ?? "";
                if (!src.Contains("Mahberat:"))
                {
                    src = $"Manual | Mahberat: {MahberatName} | " + src;
                }

                var balance = BillTotalAmount - BillPaidAmount;
                db.Execute(@"
                    INSERT INTO monthly_receipts
                        (receipt_number, month, year, total_amount, paid_amount, balance,
                         status, source, mahberat_user_id, created_at, updated_at)
                    VALUES
                        (@rn, @mo, @yr, @tot, @paid, @bal,
                         @st, @src, @uid, NOW(), NOW())",
                    new
                    {
                        rn   = BillReceiptNumber,
                        mo   = BillMonth   ?? DateTime.Today.ToString("MMMM"),
                        yr   = BillYear    > 0 ? BillYear : DateTime.Today.Year,
                        tot  = BillTotalAmount,
                        paid = BillPaidAmount,
                        bal  = balance,
                        st   = string.IsNullOrWhiteSpace(BillStatus) ? "Pending" : BillStatus,
                        src  = src.Trim(),
                        uid  = userId > 0 ? (int?)userId : null
                    });

                // Remember last-used month/year/source for next entry
                LastBillMonth  = BillMonth;
                LastBillYear   = BillYear;
                LastBillSource = BillSource;

                TempData["SuccessMessage"] = $"Bill '{BillReceiptNumber}' added successfully.";
            }
            catch (Exception ex)
            {
                DbError = ex.Message;
                LoadData(userId);
                return Page();
            }

            return RedirectToPage(new { FromDate, ToDate, ReportType });
        }

        // ══════════════════════════════════════════════════════════════════
        //  POST: Level-1 Approve Bill
        // ══════════════════════════════════════════════════════════════════
        public IActionResult OnPostApproveLevel1(int id, string? notes)
        {
            var userName = HttpContext.Session.GetString("UserName");
            if (string.IsNullOrEmpty(userName))
                return RedirectToPage("/Login");

            try
            {
                using var db = new MySqlConnection(_cs);
                db.Execute(@"
                    UPDATE monthly_receipts
                    SET status='Level 1 Approved', updated_at=NOW()
                    WHERE id=@id AND status='Pending'", new { id });
                TempData["SuccessMessage"] = "Level 1 approval recorded. Forwarded to Manager.";
            }
            catch (Exception ex)
            {
                TempData["SuccessMessage"] = "Error: " + ex.Message;
            }

            return RedirectToPage(new { FromDate, ToDate, ReportType });
        }

        // ══════════════════════════════════════════════════════════════════
        //  POST: Level-2 Approve Bill (double-entry final sign-off)
        // ══════════════════════════════════════════════════════════════════
        public IActionResult OnPostApproveLevel2(int id)
        {
            var userName = HttpContext.Session.GetString("UserName");
            if (string.IsNullOrEmpty(userName))
                return RedirectToPage("/Login");

            try
            {
                using var db = new MySqlConnection(_cs);
                db.Execute(@"
                    UPDATE monthly_receipts
                    SET status='Approved', updated_at=NOW()
                    WHERE id=@id AND status='Level 1 Approved'", new { id });
                TempData["SuccessMessage"] = "Level 2 (final) approval completed.";
            }
            catch (Exception ex)
            {
                TempData["SuccessMessage"] = "Error: " + ex.Message;
            }

            return RedirectToPage(new { FromDate, ToDate, ReportType });
        }

        // ══════════════════════════════════════════════════════════════════
        //  POST: Delete Bill
        // ══════════════════════════════════════════════════════════════════
        public IActionResult OnPostDeleteBill(int id)
        {
            var userName = HttpContext.Session.GetString("UserName");
            if (string.IsNullOrEmpty(userName))
                return RedirectToPage("/Login");

            try
            {
                using var db = new MySqlConnection(_cs);
                db.Execute("DELETE FROM monthly_receipts WHERE id=@id", new { id });
                TempData["SuccessMessage"] = "Bill deleted.";
            }
            catch (Exception ex)
            {
                TempData["SuccessMessage"] = "Error: " + ex.Message;
            }

            return RedirectToPage(new { FromDate, ToDate, ReportType });
        }

        // ══════════════════════════════════════════════════════════════════
        //  Private: load all data STRICTLY FOR OWN MAHBERAT
        // ══════════════════════════════════════════════════════════════════
        private void LoadData(int userId)
        {
            try
            {
                using var db = new MySqlConnection(_cs);

                var param = new {
                    uid   = userId,
                    mname = MahberatName,
                    f     = FromDate,
                    t     = ToDate
                };

                // Scoping clause strictly for this Mahberat
                string rcptScope = @"WHERE (mahberat_user_id = @uid OR mahberat_name = @mname OR mahberat_name LIKE CONCAT('%', @mname, '%'))
                                      AND (receipt_date BETWEEN @f AND @t OR @f IS NULL)";
                
                string trScope   = @"WHERE (mahberat_user_id = @uid OR mahberat_name = @mname OR mahberat_name LIKE CONCAT('%', @mname, '%'))
                                      AND (DATE(created_at) BETWEEN @f AND @t OR @f IS NULL)";
                
                string billScope = @"WHERE (mahberat_user_id = @uid 
                                         OR source LIKE CONCAT('%Mahberat: ', @mname, '%') 
                                         OR source LIKE CONCAT('%', @mname, '%'))";

                // ── Receipt KPIs (staff_receipts + outsource_receipts for OWN MAHBERAT) ──────
                var rkpi = db.QueryFirstOrDefault<dynamic>($@"
                    SELECT 
                        COUNT(*) as totalReceipts,
                        COALESCE(SUM(CASE WHEN status = 'Pending' THEN 1 ELSE 0 END), 0) as pendingReceipts,
                        COALESCE(SUM(CASE WHEN status = 'Approved' THEN 1 ELSE 0 END), 0) as approvedReceipts,
                        COALESCE(SUM(CASE WHEN status IN ('Billed','Paid') THEN 1 ELSE 0 END), 0) as paidReceipts,
                        COALESCE(SUM(kilogram), 0) as totalKg,
                        COALESCE(SUM(kilogram * price), 0) as totalAmount
                    FROM (
                        SELECT id, receipt_date, kilogram, price, status, mahberat_user_id, mahberat_name FROM staff_receipts
                        UNION ALL
                        SELECT id, receipt_date, kilogram, price, status, mahberat_user_id, company_name as mahberat_name FROM outsource_receipts
                    ) c
                    {rcptScope}", param);

                TotalReceipts    = (int)(rkpi?.totalReceipts ?? 0);
                PendingReceipts  = (int)(rkpi?.pendingReceipts ?? 0);
                ApprovedReceipts = (int)(rkpi?.approvedReceipts ?? 0);
                PaidReceipts     = (int)(rkpi?.paidReceipts ?? 0);
                TotalKg          = (decimal)(rkpi?.totalKg ?? 0m);
                TotalAmount      = (decimal)(rkpi?.totalAmount ?? 0m);
                AvgKgPerReceipt  = TotalReceipts > 0 ? Math.Round(TotalKg / TotalReceipts, 1) : 0;

                // ── Transport KPIs (OWN MAHBERAT) ───────────────────────────
                var tkpi = db.QueryFirstOrDefault<dynamic>($@"
                    SELECT
                        COUNT(*) as totalTransport,
                        COALESCE(SUM(CASE WHEN status IN ('Paid','Completed','StaffApproved') THEN 1 ELSE 0 END), 0) as paidTransport,
                        COALESCE(SUM(CASE WHEN status NOT IN ('Paid','Completed','StaffApproved','DispatcherRejected','StaffRejected','DriverRejected') THEN 1 ELSE 0 END), 0) as pendingTransport,
                        COALESCE(SUM(transport_cost), 0) as totalTransportCost
                    FROM transport_requests
                    {trScope}", param);

                TotalTransport     = (int)(tkpi?.totalTransport ?? 0);
                PaidTransport      = (int)(tkpi?.paidTransport ?? 0);
                PendingTransport   = (int)(tkpi?.pendingTransport ?? 0);
                TotalTransportCost = (decimal)(tkpi?.totalTransportCost ?? 0m);

                // ── Billing KPIs (monthly_receipts for OWN MAHBERAT) ────────
                var bkpi = db.QueryFirstOrDefault<dynamic>($@"
                    SELECT
                        COUNT(*) as totalBills,
                        COALESCE(SUM(CASE WHEN status = 'Pending' THEN 1 ELSE 0 END), 0) as pendingBills,
                        COALESCE(SUM(CASE WHEN status IN ('Approved','Level 1 Approved') THEN 1 ELSE 0 END), 0) as approvedBills,
                        COALESCE(SUM(CASE WHEN status IN ('Paid','Billed') OR (total_amount > 0 AND balance = 0) THEN 1 ELSE 0 END), 0) as paidBills,
                        COALESCE(SUM(total_amount), 0) as totalBilledAmount,
                        COALESCE(SUM(paid_amount), 0) as totalPaidBillAmount
                    FROM monthly_receipts
                    {billScope}", param);

                TotalBills          = (int)(bkpi?.totalBills ?? 0);
                PendingBills        = (int)(bkpi?.pendingBills ?? 0);
                ApprovedBills       = (int)(bkpi?.approvedBills ?? 0);
                PaidBills           = (int)(bkpi?.paidBills ?? 0);
                TotalBilledAmount   = (decimal)(bkpi?.totalBilledAmount ?? 0m);
                TotalPaidBillAmount = (decimal)(bkpi?.totalPaidBillAmount ?? 0m);
                TotalBillBalance    = TotalBilledAmount - TotalPaidBillAmount;

                // Billing rows for OWN MAHBERAT (most recent 100)
                BillingRows = db.Query<dynamic>($@"
                    SELECT id, receipt_number, month, year,
                           total_amount, paid_amount, balance, status, source,
                           DATE_FORMAT(created_at,'%d %b %Y') AS created,
                           DATE_FORMAT(updated_at,'%d %b %Y') AS updated
                    FROM monthly_receipts
                    {billScope}
                    ORDER BY year DESC, FIELD(month,
                        'January','February','March','April','May','June',
                        'July','August','September','October','November','December') DESC,
                        created_at DESC
                    LIMIT 100", param).ToList();

                // ── Permit / double-entry rows (OWN MAHBERAT) ───────────────
                PermitRows = db.Query<dynamic>($@"
                    SELECT id, request_number,
                           pickup_location, destination,
                           driver_name, vehicle_plate,
                           actual_kilogram, transport_cost,
                           status,
                           DATE_FORMAT(mahberat_verified_at,'%d %b %Y %H:%i') AS verified_at,
                           mahberat_verification_notes AS verified_notes,
                           DATE_FORMAT(staff_action_at,'%d %b %Y %H:%i')       AS staff_at,
                           staff_notes,
                           DATE_FORMAT(paid_at,'%d %b %Y')                     AS paid_at
                    FROM transport_requests
                    {trScope}
                    ORDER BY created_at DESC
                    LIMIT 60", param).ToList();

                // ── Monthly billing trend chart (last 6 months for OWN MAHBERAT) ────
                var bRows = db.Query<dynamic>($@"
                    SELECT CONCAT(month,' ',year) AS lbl,
                           COALESCE(SUM(total_amount),0) AS tot,
                           COALESCE(SUM(paid_amount),0)  AS paid
                    FROM monthly_receipts
                    {billScope}
                    GROUP BY year, FIELD(month,
                        'January','February','March','April','May','June',
                        'July','August','September','October','November','December')
                    ORDER BY year DESC,
                        FIELD(month,'January','February','March','April','May','June',
                        'July','August','September','October','November','December') DESC
                    LIMIT 6", param).ToList();
                bRows.Reverse();
                ChartBillMonthLabels = bRows.Select(r => (string)(r.lbl ?? "")).ToList();
                ChartBillMonthAmt    = bRows.Select(r => (decimal)(r.tot  ?? 0m)).ToList();
                ChartBillMonthPaid   = bRows.Select(r => (decimal)(r.paid ?? 0m)).ToList();

                // ── Monthly receipt trend chart (OWN MAHBERAT) ──────────────
                var mRows = db.Query<dynamic>($@"
                    SELECT DATE_FORMAT(receipt_date,'%b %Y') AS lbl,
                           ROUND(SUM(kilogram),1) AS kg,
                           ROUND(SUM(kilogram*price),0) AS amt
                    FROM (
                        SELECT receipt_date, kilogram, price, mahberat_user_id, mahberat_name FROM staff_receipts
                        UNION ALL
                        SELECT receipt_date, kilogram, price, mahberat_user_id, company_name as mahberat_name FROM outsource_receipts
                    ) c
                    WHERE (mahberat_user_id = @uid OR mahberat_name = @mname OR mahberat_name LIKE CONCAT('%', @mname, '%'))
                      AND receipt_date >= @s
                    GROUP BY YEAR(receipt_date), MONTH(receipt_date)
                    ORDER BY YEAR(receipt_date), MONTH(receipt_date) ASC",
                    new {
                        uid   = userId,
                        mname = MahberatName,
                        s     = DateTime.Today.AddMonths(-11).ToString("yyyy-MM-01")
                    }).ToList();
                
                ChartMonthLabels = mRows.Select(r => (string)(r.lbl ?? "")).ToList();
                ChartMonthKg     = mRows.Select(r => (decimal)(r.kg  ?? 0m)).ToList();
                ChartMonthAmt    = mRows.Select(r => (decimal)(r.amt ?? 0m)).ToList();

                // ── Top drivers for OWN MAHBERAT ────────────────────────────
                var dRows = db.Query<dynamic>($@"
                    SELECT driver_name AS lbl, ROUND(SUM(kilogram),1) AS kg
                    FROM (
                        SELECT driver_name, kilogram, mahberat_user_id, mahberat_name FROM staff_receipts WHERE driver_name IS NOT NULL
                        UNION ALL
                        SELECT driver_name, kilogram, mahberat_user_id, company_name as mahberat_name FROM outsource_receipts WHERE driver_name IS NOT NULL
                    ) c
                    WHERE (mahberat_user_id = @uid OR mahberat_name = @mname OR mahberat_name LIKE CONCAT('%', @mname, '%'))
                    GROUP BY driver_name ORDER BY kg DESC LIMIT 7", param).ToList();
                
                ChartDriverLabels = dRows.Select(r => (string)(r.lbl ?? "")).ToList();
                ChartDriverKg     = dRows.Select(r => (decimal)(r.kg  ?? 0m)).ToList();

                // ── Top weredas / locations for OWN MAHBERAT ────────────────
                var wRows = db.Query<dynamic>($@"
                    SELECT COALESCE(wereda_name,'Unknown') AS lbl, ROUND(SUM(kilogram),1) AS kg
                    FROM (
                        SELECT wereda_name, kilogram, mahberat_user_id, mahberat_name FROM staff_receipts WHERE wereda_name IS NOT NULL
                        UNION ALL
                        SELECT wereda_name, kilogram, mahberat_user_id, company_name as mahberat_name FROM outsource_receipts WHERE wereda_name IS NOT NULL
                    ) c
                    WHERE (mahberat_user_id = @uid OR mahberat_name = @mname OR mahberat_name LIKE CONCAT('%', @mname, '%'))
                    GROUP BY wereda_name ORDER BY kg DESC LIMIT 6", param).ToList();
                
                ChartWeredaLabels = wRows.Select(r => (string)(r.lbl ?? "")).ToList();
                ChartWeredaKg     = wRows.Select(r => (decimal)(r.kg  ?? 0m)).ToList();

                // ── Status donuts (OWN MAHBERAT) ────────────────────────────
                RPending  = PendingReceipts;
                RApproved = ApprovedReceipts;
                RBilled   = PaidReceipts;

                TPending  = db.QueryFirstOrDefault<int>($@"SELECT COUNT(*) FROM transport_requests {trScope} AND status='PendingDispatcher'", param);
                TActive   = db.QueryFirstOrDefault<int>($@"SELECT COUNT(*) FROM transport_requests {trScope} AND status IN ('DriverAssigned','DriverAccepted','PickedUp','MahberatApprovedPickup')", param);
                TInReview = db.QueryFirstOrDefault<int>($@"SELECT COUNT(*) FROM transport_requests {trScope} AND status IN ('ReceiptSubmitted','MahberatVerified','StaffApproved','ReceiptVerified')", param);
                TPaid     = db.QueryFirstOrDefault<int>($@"SELECT COUNT(*) FROM transport_requests {trScope} AND status='Paid'", param);
                TRejected = db.QueryFirstOrDefault<int>($@"SELECT COUNT(*) FROM transport_requests {trScope} AND status IN ('DispatcherRejected','DriverRejected','StaffRejected')", param);

                // ── Receipt detail table (OWN MAHBERAT) ─────────────────────
                ReceiptRows = db.Query<dynamic>($@"
                    SELECT wereda_name, mahberat_name, driver_name, plate_number,
                           kilogram, price, ROUND(kilogram*price,2) AS total,
                           status, receipt_date,
                           DATE_FORMAT(registered_at,'%d %b %Y %H:%i') AS ts,
                           receipt_type
                    FROM (
                        SELECT wereda_name, mahberat_name, driver_name, plate_number,
                               kilogram, price, status, receipt_date, registered_at,
                               'Mahberat Staff' as receipt_type, mahberat_user_id
                        FROM staff_receipts
                        UNION ALL
                        SELECT wereda_name, company_name as mahberat_name, driver_name, plate_number,
                               kilogram, price, status, receipt_date, registered_at,
                               'Outsource' as receipt_type, mahberat_user_id
                        FROM outsource_receipts
                    ) c
                    {rcptScope}
                    ORDER BY receipt_date DESC, registered_at DESC
                    LIMIT 200", param).ToList();

                // ── Transport detail table (OWN MAHBERAT) ───────────────────
                TransportRows = db.Query<dynamic>($@"
                    SELECT request_number, pickup_location, destination,
                           driver_name, vehicle_plate,
                           actual_kilogram, transport_cost, status,
                           DATE_FORMAT(created_at,'%d %b %Y') AS created
                    FROM transport_requests
                    {trScope}
                    ORDER BY created_at DESC
                    LIMIT 200", param).ToList();
            }
            catch (Exception ex)
            {
                DbError = "Data loading error: " + ex.Message;
            }
        }
    }
}
