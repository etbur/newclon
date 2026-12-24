using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using MySqlConnector;
using Dapper;

namespace CleaningManagmentSystem.Pages.Dashboard.Staff
{
    public class AgencyReportModel : PageModel
    {
        private readonly string _cs;

        // ── Filters ──────────────────────────────────────────────────────────
        [BindProperty(SupportsGet = true)] public string FilterType      { get; set; } = "All";
        [BindProperty(SupportsGet = true)] public string FilterStatus    { get; set; } = "";
        [BindProperty(SupportsGet = true)] public int?   FilterWeredaId  { get; set; }
        [BindProperty(SupportsGet = true)] public int?   FilterMahberatId{ get; set; }
        [BindProperty(SupportsGet = true)] public string FilterStartDate { get; set; } = "";
        [BindProperty(SupportsGet = true)] public string FilterEndDate   { get; set; } = "";

        // ── Dropdowns ─────────────────────────────────────────────────────────
        public List<dynamic> Weredas   { get; set; } = new();
        public List<dynamic> Mahberats { get; set; } = new();

        // ── Real receipt data ─────────────────────────────────────────────────
        public List<ReceiptReportRow> Receipts { get; set; } = new();

        // ── Financial Payment summaries (Mahberat & Outsource) ────────────────
        public List<FinancialPaymentSummaryRow> MahberatPayments  { get; set; } = new();
        public List<FinancialPaymentSummaryRow> OutsourcePayments { get; set; } = new();
        public int     MahberatPaymentTrips    => MahberatPayments.Sum(x => x.Trips);
        public decimal MahberatPaymentKg       => MahberatPayments.Sum(x => x.TotalKg);
        public decimal MahberatPaymentGross    => MahberatPayments.Sum(x => x.GrossAmount);
        public decimal MahberatPaymentBilled   => MahberatPayments.Sum(x => x.BilledAmount);
        public decimal MahberatPaymentPaid     => MahberatPayments.Sum(x => x.PaidAmount);
        public decimal MahberatPaymentUnbilled => MahberatPayments.Sum(x => x.UnbilledAmount);
        public int     OutsourcePaymentTrips    => OutsourcePayments.Sum(x => x.Trips);
        public decimal OutsourcePaymentKg       => OutsourcePayments.Sum(x => x.TotalKg);
        public decimal OutsourcePaymentGross    => OutsourcePayments.Sum(x => x.GrossAmount);
        public decimal OutsourcePaymentBilled   => OutsourcePayments.Sum(x => x.BilledAmount);
        public decimal OutsourcePaymentPaid     => OutsourcePayments.Sum(x => x.PaidAmount);
        public decimal OutsourcePaymentUnbilled => OutsourcePayments.Sum(x => x.UnbilledAmount);

        // ── Summary stats ─────────────────────────────────────────────────────
        public int     TotalCount    { get; set; }
        public decimal TotalKg       { get; set; }
        public decimal TotalAmount   { get; set; }
        public decimal TotalBilled   { get; set; }  // Approved, Billed, Paid, Closed
        public decimal TotalUnbilled { get; set; }  // Registered, Pending
        public int     TotalApproved { get; set; }
        public int     TotalPending  { get; set; }
        public int     TotalRejected { get; set; }
        public int     TotalPaid     { get; set; }

        // ── Chart data ────────────────────────────────────────────────────────
        public List<string>  ChartLabels { get; set; } = new();
        public List<decimal> ChartKg     { get; set; } = new();
        public List<decimal> ChartAmount { get; set; } = new();

        // ── Group view ────────────────────────────────────────────────────────
        [BindProperty(SupportsGet = true)] public string GroupBy { get; set; } = "wereda";

        public string ErrorMessage { get; set; } = "";

        public AgencyReportModel(IConfiguration cfg)
            => _cs = cfg.GetConnectionString("DefaultConnection") ?? "";

        public IActionResult OnGet()
        {
            if (string.IsNullOrEmpty(HttpContext.Session.GetString("UserName")))
                return RedirectToPage("/Login");

            // Default date range: last 30 days
            if (string.IsNullOrEmpty(FilterStartDate))
                FilterStartDate = DateTime.Today.AddMonths(-1).ToString("yyyy-MM-dd");
            if (string.IsNullOrEmpty(FilterEndDate))
                FilterEndDate = DateTime.Today.ToString("yyyy-MM-dd");

            LoadDropdowns();
            LoadData();
            return Page();
        }

        // ── Export CSV handler ────────────────────────────────────────────────
        public IActionResult OnPostExportCsv()
        {
            if (string.IsNullOrEmpty(HttpContext.Session.GetString("UserName")))
                return RedirectToPage("/Login");

            FilterType       = Request.Form["FilterType"];
            FilterStatus     = Request.Form["FilterStatus"];
            FilterStartDate  = Request.Form["FilterStartDate"];
            FilterEndDate    = Request.Form["FilterEndDate"];
            int.TryParse(Request.Form["FilterWeredaId"],   out int w); FilterWeredaId   = w > 0 ? w : null;
            int.TryParse(Request.Form["FilterMahberatId"], out int m); FilterMahberatId = m > 0 ? m : null;
            GroupBy = Request.Form["GroupBy"];

            LoadData();

            var sb = new System.Text.StringBuilder();
            sb.AppendLine("Type,Wereda,Mahberat/Company,Driver,Plate,Date,Time,Kilogram,Rate,Total,Status");
            foreach (var r in Receipts)
                sb.AppendLine($"\"{r.ReceiptType}\",\"{r.WeredaName}\",\"{r.EntityName}\"," +
                              $"\"{r.DriverName}\",\"{r.PlateName}\",\"{r.ReceiptDate}\"," +
                              $"\"{r.ReceiptTime}\",{r.Kilogram},{r.Price},{r.Total},\"{r.Status}\"");

            return File(System.Text.Encoding.UTF8.GetBytes(sb.ToString()),
                        "text/csv",
                        $"receipts_report_{DateTime.Now:yyyyMMdd_HHmm}.csv");
        }

        private void LoadDropdowns()
        {
            try
            {
                using var db = new MySqlConnection(_cs);
                Weredas   = db.Query<dynamic>("SELECT id, name FROM weredas WHERE is_active=1 ORDER BY name").ToList();
                Mahberats = db.Query<dynamic>("SELECT id, name FROM mahberats WHERE is_active=1 ORDER BY name").ToList();
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[AgencyReport.LoadDropdowns] {ex.Message}");
            }
        }

        private void LoadData()
        {
            try
            {
                using var db = new MySqlConnection(_cs);

                var start = string.IsNullOrEmpty(FilterStartDate)
                    ? DateTime.Today.AddMonths(-1).ToString("yyyy-MM-dd") : FilterStartDate;
                var end = string.IsNullOrEmpty(FilterEndDate)
                    ? DateTime.Today.ToString("yyyy-MM-dd") : FilterEndDate;

                var p = new DynamicParameters();
                p.Add("Start", start);
                p.Add("End",   end);

                bool doMahberat  = FilterType == "All" || FilterType == "Mahberat";
                bool doOutsource = FilterType == "All" || FilterType == "Outsource";
                bool doPrivate   = FilterType == "All" || FilterType == "Private";

                var parts = new List<string>();

                // ── staff_receipts (Mahberat) ─────────────────────────────────
                if (doMahberat)
                {
                    string wf = FilterWeredaId.HasValue   ? " AND sr.wereda_id=@WId"   : "";
                    string mf = FilterMahberatId.HasValue ? " AND sr.mahberat_id=@MId" : "";
                    string sf = !string.IsNullOrEmpty(FilterStatus) ? " AND sr.status=@St" : "";
                    if (FilterWeredaId.HasValue)   p.Add("WId", FilterWeredaId.Value);
                    if (FilterMahberatId.HasValue) p.Add("MId", FilterMahberatId.Value);
                    if (!string.IsNullOrEmpty(FilterStatus)) p.Add("St", FilterStatus);

                    parts.Add($@"SELECT 'Mahberat' AS ReceiptType,
                        COALESCE(sr.wereda_name,'')   AS WeredaName,
                        COALESCE(sr.mahberat_name,'') AS EntityName,
                        COALESCE(sr.driver_name,'')   AS DriverName,
                        COALESCE(sr.plate_number,'')  AS PlateName,
                        DATE_FORMAT(sr.receipt_date, '%Y-%m-%d') AS ReceiptDate,
                        COALESCE(TIME_FORMAT(sr.receipt_time, '%H:%i:%s'),'') AS ReceiptTime,
                        COALESCE(sr.kilogram,0)        AS Kilogram,
                        COALESCE(sr.price,0)           AS Price,
                        ROUND(COALESCE(sr.kilogram,0)*COALESCE(sr.price,0),2) AS Total,
                        sr.status AS Status,
                        sr.registered_at AS RegisteredAt
                    FROM staff_receipts sr
                    WHERE sr.receipt_date BETWEEN @Start AND @End {wf}{mf}{sf}");
                }

                // ── outsource_receipts ────────────────────────────────────────
                if (doOutsource)
                {
                    string wf2 = FilterWeredaId.HasValue ? " AND sr.wereda_id=@WId" : "";
                    string sf2 = !string.IsNullOrEmpty(FilterStatus) ? " AND sr.status=@St" : "";

                    parts.Add($@"SELECT 'Outsource' AS ReceiptType,
                        COALESCE(sr.wereda_name,'')  AS WeredaName,
                        COALESCE(sr.company_name,'') AS EntityName,
                        COALESCE(sr.driver_name,'')  AS DriverName,
                        COALESCE(sr.plate_number,'') AS PlateName,
                        DATE_FORMAT(sr.receipt_date, '%Y-%m-%d') AS ReceiptDate,
                        COALESCE(TIME_FORMAT(sr.receipt_time, '%H:%i:%s'),'') AS ReceiptTime,
                        COALESCE(sr.kilogram,0)       AS Kilogram,
                        COALESCE(sr.price,0)          AS Price,
                        ROUND(COALESCE(sr.kilogram,0)*COALESCE(sr.price,0),2) AS Total,
                        sr.status AS Status,
                        sr.registered_at AS RegisteredAt
                    FROM outsource_receipts sr
                    WHERE sr.receipt_date BETWEEN @Start AND @End {wf2}{sf2}");
                }

                // ── private_company_receipts ──────────────────────────────────
                if (doPrivate)
                {
                    string wf3 = FilterWeredaId.HasValue ? " AND sr.wereda_id=@WId" : "";
                    string sf3 = !string.IsNullOrEmpty(FilterStatus) ? " AND sr.status=@St" : "";

                    parts.Add($@"SELECT 'Private' AS ReceiptType,
                        COALESCE(sr.wereda_name,'')  AS WeredaName,
                        COALESCE(sr.company_name,'') AS EntityName,
                        COALESCE(sr.driver_name,'')  AS DriverName,
                        COALESCE(sr.plate_number,'') AS PlateName,
                        DATE_FORMAT(sr.receipt_date, '%Y-%m-%d') AS ReceiptDate,
                        COALESCE(TIME_FORMAT(sr.receipt_time, '%H:%i:%s'),'') AS ReceiptTime,
                        COALESCE(sr.kilogram,0)       AS Kilogram,
                        COALESCE(sr.price,0)          AS Price,
                        ROUND(COALESCE(sr.total_amount, sr.kilogram * sr.price), 2) AS Total,
                        sr.status AS Status,
                        sr.registered_at AS RegisteredAt
                    FROM private_company_receipts sr
                    WHERE sr.receipt_date BETWEEN @Start AND @End {wf3}{sf3}");
                }

                if (parts.Count == 0) { Receipts = new(); return; }

                var sql = string.Join("\nUNION ALL\n", parts) + "\nORDER BY RegisteredAt DESC";
                Receipts = db.Query<ReceiptReportRow>(sql, p).ToList();

                // ── Summaries ──────────────────────────────────────────────────
                TotalCount    = Receipts.Count;
                TotalKg       = Receipts.Sum(r => r.Kilogram);
                TotalAmount   = Receipts.Sum(r => r.Total);
                TotalApproved = Receipts.Count(r => r.Status == "Approved" || r.Status == "Billed");
                TotalPaid     = Receipts.Count(r => r.Status == "Paid");
                TotalPending  = Receipts.Count(r => r.Status == "Pending" || r.Status == "Registered");
                TotalRejected = Receipts.Count(r => r.Status == "Rejected");

                // Billed amounts: Approved, Billed, Paid, SubCityFinancePaid, Closed
                var billedStatuses = new[] { "Approved", "Billed", "Paid", "Closed" };
                TotalBilled   = Receipts.Where(r => billedStatuses.Contains(r.Status)).Sum(r => r.Total);
                TotalUnbilled = Receipts.Where(r => !billedStatuses.Contains(r.Status)).Sum(r => r.Total);

                // ── Chart: daily for last 30 days ──────────────────────────────
                var chartParts = new List<string>();
                if (doMahberat)
                    chartParts.Add($"SELECT receipt_date AS d, kilogram AS kg, kilogram*price AS amt FROM staff_receipts WHERE receipt_date BETWEEN @Start AND @End");
                if (doOutsource)
                    chartParts.Add($"SELECT receipt_date AS d, kilogram AS kg, kilogram*price AS amt FROM outsource_receipts WHERE receipt_date BETWEEN @Start AND @End");
                if (doPrivate)
                    chartParts.Add($"SELECT receipt_date AS d, kilogram AS kg, COALESCE(total_amount, kilogram * price) AS amt FROM private_company_receipts WHERE receipt_date BETWEEN @Start AND @End");

                var chartSql = $@"SELECT FORMAT(d,'MM-dd') AS lbl,
                    ROUND(SUM(kg),2) AS kg, ROUND(SUM(amt),2) AS amt
                    FROM ({string.Join(" UNION ALL ", chartParts)}) t
                    GROUP BY d ORDER BY d ASC";

                var chartRows = db.Query<dynamic>(chartSql, new { Start = start, End = end }).ToList();
                ChartLabels = chartRows.Select(r => (string)(r.lbl ?? "")).ToList();
                ChartKg     = chartRows.Select(r => (decimal)(r.kg  ?? 0m)).ToList();
                ChartAmount = chartRows.Select(r => (decimal)(r.amt ?? 0m)).ToList();

                // ── Financial Payment section (Mahberat & Outsource) ──────────
                LoadFinancialPayments(db, start, end);
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[AgencyReport.LoadData] {ex.Message}");
                ErrorMessage = $"Database error: {ex.Message}";
            }
        }

        private void LoadFinancialPayments(MySqlConnection db, string start, string end)
        {
            var fp = new DynamicParameters();
            fp.Add("Start", start);
            fp.Add("End", end);
            if (FilterWeredaId.HasValue) fp.Add("WId", FilterWeredaId.Value);
            if (FilterMahberatId.HasValue) fp.Add("MId", FilterMahberatId.Value);
            if (!string.IsNullOrEmpty(FilterStatus)) fp.Add("St", FilterStatus);

            string wSr = FilterWeredaId.HasValue ? " AND sr.wereda_id=@WId" : "";
            string mSr = FilterMahberatId.HasValue ? " AND sr.mahberat_id=@MId" : "";
            string sSr = !string.IsNullOrEmpty(FilterStatus) ? " AND sr.status=@St" : "";

            string wOr = FilterWeredaId.HasValue ? " AND o.wereda_id=@WId" : "";
            string sOr = !string.IsNullOrEmpty(FilterStatus) ? " AND o.status=@St" : "";

            string sTr = !string.IsNullOrEmpty(FilterStatus) ? " AND tr.status=@St" : "";
            string mTr = FilterMahberatId.HasValue ? " AND (tr.mahberat_id=@MId OR m.id=@MId)" : "";

            // 1. Mahberat Payment (staff_receipts + unlinked mahberat transport_requests)
            var mahSql = $@"
                SELECT EntityName,
                       COUNT(*) AS Trips,
                       ROUND(SUM(Kg), 2) AS TotalKg,
                       ROUND(SUM(Amt), 2) AS GrossAmount,
                       ROUND(SUM(CASE WHEN Status IN ('Approved','Billed') THEN Amt ELSE 0 END), 2) AS BilledAmount,
                       ROUND(SUM(CASE WHEN Status IN ('Paid','Closed') THEN Amt ELSE 0 END), 2) AS PaidAmount,
                       ROUND(SUM(CASE WHEN Status NOT IN ('Approved','Billed','Paid','Closed','Rejected') THEN Amt ELSE 0 END), 2) AS UnbilledAmount
                FROM (
                    SELECT COALESCE(NULLIF(TRIM(sr.mahberat_name), ''), m.name, 'Mahberat') AS EntityName,
                           COALESCE(sr.kilogram, 0) AS Kg,
                           ROUND(COALESCE(sr.total_price, sr.kilogram * sr.price, 0), 2) AS Amt,
                           COALESCE(sr.status, 'Pending') AS Status
                    FROM staff_receipts sr
                    LEFT JOIN mahberats m ON m.id = sr.mahberat_id
                    WHERE DATE(COALESCE(sr.receipt_date, sr.registered_at)) BETWEEN @Start AND @End
                      AND (sr.mahberat_id IS NOT NULL OR NULLIF(TRIM(sr.mahberat_name), '') IS NOT NULL)
                      {wSr}{mSr}{sSr}
                    UNION ALL
                    SELECT COALESCE(NULLIF(TRIM(tr.mahberat_name), ''), m.name, tr.mahberat_user_name, 'Mahberat') AS EntityName,
                           COALESCE(tr.actual_kilogram, 0) AS Kg,
                           ROUND(COALESCE(tr.transport_cost, 0), 2) AS Amt,
                           COALESCE(tr.status, 'Pending') AS Status
                    FROM transport_requests tr
                    LEFT JOIN mahberats m ON m.id = tr.mahberat_id OR m.user_id = tr.mahberat_user_id
                    WHERE DATE(COALESCE(tr.requested_date, tr.created_at)) BETWEEN @Start AND @End
                      AND (tr.mahberat_id IS NOT NULL OR tr.mahberat_user_id IS NOT NULL OR NULLIF(TRIM(tr.mahberat_name), '') IS NOT NULL)
                      AND NOT EXISTS (SELECT 1 FROM staff_receipts sr2 WHERE sr2.transport_request_id = tr.id)
                      AND NOT EXISTS (SELECT 1 FROM outsource_receipts o2 WHERE o2.transport_request_id = tr.id)
                      {mTr}{sTr}
                ) t
                GROUP BY EntityName
                ORDER BY GrossAmount DESC, EntityName ASC";

            MahberatPayments = db.Query<FinancialPaymentSummaryRow>(mahSql, fp).ToList();

            // 2. Outsource Payment (outsource_receipts + unlinked outsource_driver transport_requests)
            var outSql = $@"
                SELECT EntityName,
                       COUNT(*) AS Trips,
                       ROUND(SUM(Kg), 2) AS TotalKg,
                       ROUND(SUM(Amt), 2) AS GrossAmount,
                       ROUND(SUM(CASE WHEN Status IN ('Approved','Billed') THEN Amt ELSE 0 END), 2) AS BilledAmount,
                       ROUND(SUM(CASE WHEN Status IN ('Paid','Closed') THEN Amt ELSE 0 END), 2) AS PaidAmount,
                       ROUND(SUM(CASE WHEN Status NOT IN ('Approved','Billed','Paid','Closed','Rejected') THEN Amt ELSE 0 END), 2) AS UnbilledAmount
                FROM (
                    SELECT COALESCE(NULLIF(TRIM(o.company_name), ''), oc.company_name, 'Outsource Company') AS EntityName,
                           COALESCE(o.kilogram, 0) AS Kg,
                           ROUND(COALESCE(o.kilogram, 0) * COALESCE(o.price, 0), 2) AS Amt,
                           COALESCE(o.status, 'Pending') AS Status
                    FROM outsource_receipts o
                    LEFT JOIN outsource_companies oc ON oc.id = o.company_id
                    WHERE DATE(COALESCE(o.receipt_date, o.registered_at)) BETWEEN @Start AND @End
                      {wOr}{sOr}
                    UNION ALL
                    SELECT COALESCE(oc.company_name, 'Outsource Company') AS EntityName,
                           COALESCE(tr.actual_kilogram, 0) AS Kg,
                           ROUND(COALESCE(tr.transport_cost, 0), 2) AS Amt,
                           COALESCE(tr.status, 'Pending') AS Status
                    FROM transport_requests tr
                    JOIN users du ON du.id = tr.driver_user_id
                    LEFT JOIN outsource_companies oc ON oc.id = du.outsource_company_id
                    WHERE DATE(COALESCE(tr.requested_date, tr.created_at)) BETWEEN @Start AND @End
                      AND (LOWER(TRIM(COALESCE(du.role, ''))) = 'outsource_driver' OR du.outsource_company_id IS NOT NULL)
                      AND NOT EXISTS (SELECT 1 FROM outsource_receipts o2 WHERE o2.transport_request_id = tr.id)
                      {sTr}
                ) t
                GROUP BY EntityName
                ORDER BY GrossAmount DESC, EntityName ASC";

            OutsourcePayments = db.Query<FinancialPaymentSummaryRow>(outSql, fp).ToList();
        }
    }

    public class FinancialPaymentSummaryRow
    {
        public string  EntityName     { get; set; } = "";
        public int     Trips          { get; set; }
        public decimal TotalKg        { get; set; }
        public decimal GrossAmount    { get; set; }
        public decimal BilledAmount   { get; set; }
        public decimal PaidAmount     { get; set; }
        public decimal UnbilledAmount { get; set; }
    }

    // ── View model ────────────────────────────────────────────────────────────
    public class ReceiptReportRow
    {
        public string  ReceiptType  { get; set; } = "";
        public string  WeredaName   { get; set; } = "";
        public string  EntityName   { get; set; } = "";
        public string  DriverName   { get; set; } = "";
        public string  PlateName    { get; set; } = "";
        public string  ReceiptDate  { get; set; } = "";
        public string  ReceiptTime  { get; set; } = "";
        public decimal Kilogram     { get; set; }
        public decimal Price        { get; set; }
        public decimal Total        { get; set; }
        public string  Status       { get; set; } = "";
        public DateTime RegisteredAt { get; set; }
    }
}
