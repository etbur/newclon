using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using MySqlConnector;
using Dapper;

using CleaningManagmentSystem.Models;
namespace CleaningManagmentSystem.Pages.Dashboard.Staff
{
    public class StaffReportModel : PageModel
    {
        private readonly string _cs;

        // â”€â”€ Filters â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€
        [BindProperty(SupportsGet = true)] public string FilterStatus    { get; set; } = "";
        [BindProperty(SupportsGet = true)] public int?   FilterWeredaId  { get; set; }
        [BindProperty(SupportsGet = true)] public int?   FilterDriverId  { get; set; }
        [BindProperty(SupportsGet = true)] public string FilterStartDate { get; set; } = "";
        [BindProperty(SupportsGet = true)] public string FilterEndDate   { get; set; } = "";
        [BindProperty(SupportsGet = true)] public string GroupBy         { get; set; } = "driver";

        // â”€â”€ Dropdown data â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€
        public List<dynamic> Weredas { get; set; } = new();
        public List<dynamic> Drivers { get; set; } = new();

        // â”€â”€ Stats â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€
        public int     TotalReceipts { get; set; }
        public decimal TotalKg       { get; set; }
        public decimal TotalAmount   { get; set; }
        public int     TotalApproved { get; set; }
        public int     TotalPending  { get; set; }

        // â”€â”€ Per-staff summary rows â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€
        public List<StaffSummaryRow> StaffSummary { get; set; } = new();

        // â”€â”€ Detailed receipt rows â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€
        public List<StaffReceiptRow> Receipts { get; set; } = new();

        // â”€â”€ Chart data â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€
        public List<string>  ChartLabels { get; set; } = new();
        public List<decimal> ChartKg     { get; set; } = new();

        // â”€â”€ Top drivers chart â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€
        public List<string>  TopDriverNames  { get; set; } = new();
        public List<decimal> TopDriverKg     { get; set; } = new();

        public string ErrorMessage { get; set; } = "";

        public StaffReportModel(IConfiguration cfg)
            => _cs = cfg.GetConnectionString("DefaultConnection") ?? "";

        // â”€â”€ GET â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€
        public IActionResult OnGet()
        {
            if (string.IsNullOrEmpty(HttpContext.Session.GetString("UserName")))
                return RedirectToPage("/Login");

            if (string.IsNullOrEmpty(FilterStartDate))
                FilterStartDate = DateTime.Today.AddMonths(-1).ToString("yyyy-MM-dd");
            if (string.IsNullOrEmpty(FilterEndDate))
                FilterEndDate = DateTime.Today.ToString("yyyy-MM-dd");

            LoadDropdowns();
            LoadData();
            return Page();
        }

        // â”€â”€ POST: Export CSV â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€
        public IActionResult OnPostExportCsv()
        {
            if (string.IsNullOrEmpty(HttpContext.Session.GetString("UserName")))
                return RedirectToPage("/Login");

            FilterStatus     = Request.Form["FilterStatus"];
            FilterStartDate  = Request.Form["FilterStartDate"];
            FilterEndDate    = Request.Form["FilterEndDate"];
            GroupBy          = Request.Form["GroupBy"];
            int.TryParse(Request.Form["FilterWeredaId"], out int w); FilterWeredaId = w > 0 ? w : null;
            int.TryParse(Request.Form["FilterDriverId"], out int d); FilterDriverId = d > 0 ? d : null;

            LoadData();

            var sb = new System.Text.StringBuilder();
            sb.AppendLine("Driver,Wereda,Mahberat,Plate,Date,Time,Kilogram,Rate,Total,Status");
            foreach (var r in Receipts)
                sb.AppendLine($"\"{r.DriverName}\",\"{r.WeredaName}\",\"{r.EntityName}\"," +
                              $"\"{r.PlateName}\",\"{r.ReceiptDate}\",\"{r.ReceiptTime}\"," +
                              $"{r.Kilogram},{r.Price},{r.Total},\"{r.Status}\"");

            return File(System.Text.Encoding.UTF8.GetBytes(sb.ToString()),
                        "text/csv", $"staff_report_{DateTime.Now:yyyyMMdd_HHmm}.csv");
        }

        private void LoadDropdowns()
        {
            try
            {
                using var db = new MySqlConnection(_cs);
                Weredas = db.Query<dynamic>(
                    "SELECT id, name FROM weredas WHERE is_active=1 ORDER BY name").ToList();
                Drivers = db.Query<dynamic>(
                    $"SELECT id, name FROM users WHERE role IN ({RoleHelper.DriverRolesSqlIn}) AND is_active=1 ORDER BY name").ToList();
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[StaffReport.LoadDropdowns] {ex.Message}");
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

                // Build optional filters
                string wf = FilterWeredaId.HasValue   ? " AND sr.wereda_id = @WId" : "";
                string df = FilterDriverId.HasValue   ? " AND sr.driver_id = @DId" : "";
                string sf = !string.IsNullOrEmpty(FilterStatus) ? " AND sr.status = @St" : "";
                if (FilterWeredaId.HasValue) p.Add("WId", FilterWeredaId.Value);
                if (FilterDriverId.HasValue) p.Add("DId", FilterDriverId.Value);
                if (!string.IsNullOrEmpty(FilterStatus)) p.Add("St", FilterStatus);

                // â”€â”€ All Mahberat receipts for this staff report â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€
                var sql = $@"
                    SELECT
                        COALESCE(sr.driver_name,  'Unknown')  AS DriverName,
                        COALESCE(sr.wereda_name,  '')         AS WeredaName,
                        COALESCE(sr.mahberat_name,'')         AS EntityName,
                        COALESCE(sr.plate_number, '')         AS PlateName,
                        DATE_FORMAT(sr.receipt_date, '%Y-%m-%d')          AS ReceiptDate,
                        COALESCE(TIME_FORMAT(sr.receipt_time, '%H:%i:%s'),'') AS ReceiptTime,
                        COALESCE(sr.kilogram,0)               AS Kilogram,
                        COALESCE(sr.price,0)                  AS Price,
                        ROUND(COALESCE(sr.kilogram,0)*COALESCE(sr.price,0),2) AS Total,
                        sr.status                             AS Status,
                        sr.registered_at                      AS RegisteredAt
                    FROM staff_receipts sr
                    WHERE sr.receipt_date BETWEEN @Start AND @End
                      {wf}{df}{sf}
                    ORDER BY sr.registered_at DESC";

                Receipts = db.Query<StaffReceiptRow>(sql, p).ToList();

                // â”€â”€ Stats â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€
                TotalReceipts = Receipts.Count;
                TotalKg       = Receipts.Sum(r => r.Kilogram);
                TotalAmount   = Receipts.Sum(r => r.Total);
                TotalApproved = Receipts.Count(r => r.Status == "Approved" || r.Status == "Billed" || r.Status == "Paid");
                TotalPending  = Receipts.Count(r => r.Status == "Pending"  || r.Status == "Registered");

                // â”€â”€ Per-staff summary â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€
                StaffSummary = Receipts
                    .GroupBy(r => r.DriverName)
                    .Select(g => new StaffSummaryRow {
                        DriverName    = g.Key,
                        TotalReceipts = g.Count(),
                        TotalKg       = g.Sum(r => r.Kilogram),
                        TotalAmount   = g.Sum(r => r.Total),
                        Approved      = g.Count(r => r.Status == "Approved" || r.Status == "Billed" || r.Status == "Paid"),
                        Pending       = g.Count(r => r.Status == "Pending"  || r.Status == "Registered"),
                        Rejected      = g.Count(r => r.Status == "Rejected"),
                        LastDate      = g.Max(r => r.ReceiptDate),
                        Weredas       = string.Join(", ", g.Select(r => r.WeredaName)
                                            .Where(x => !string.IsNullOrEmpty(x))
                                            .Distinct().Take(3))
                    })
                    .OrderByDescending(g => g.TotalKg)
                    .ToList();

                // â”€â”€ Daily KG chart â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€
                var chartSql = @"
                    SELECT FORMAT(receipt_date,'MM-dd') AS lbl,
                           ROUND(SUM(kilogram),2)            AS kg
                    FROM staff_receipts
                    WHERE receipt_date BETWEEN @Start AND @End
                    GROUP BY receipt_date ORDER BY receipt_date ASC";
                var chartRows = db.Query<dynamic>(chartSql, new { Start = start, End = end }).ToList();
                ChartLabels = chartRows.Select(r => (string)(r.lbl ?? "")).ToList();
                ChartKg     = chartRows.Select(r => (decimal)(r.kg  ?? 0m)).ToList();

                // â”€â”€ Top 8 drivers by KG â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€
                var top8 = StaffSummary.Take(8).ToList();
                TopDriverNames = top8.Select(s => s.DriverName.Length > 14 ? s.DriverName[..14] + "â€¦" : s.DriverName).ToList();
                TopDriverKg    = top8.Select(s => s.TotalKg).ToList();
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[StaffReport.LoadData] {ex.Message}");
                ErrorMessage = $"Database error: {ex.Message}";
            }
        }
    }

    // â”€â”€ View models â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€
    public class StaffSummaryRow
    {
        public string  DriverName    { get; set; } = "";
        public int     TotalReceipts { get; set; }
        public decimal TotalKg       { get; set; }
        public decimal TotalAmount   { get; set; }
        public int     Approved      { get; set; }
        public int     Pending       { get; set; }
        public int     Rejected      { get; set; }
        public string  LastDate      { get; set; } = "";
        public string  Weredas       { get; set; } = "";
    }

    public class StaffReceiptRow
    {
        public string  DriverName   { get; set; } = "";
        public string  WeredaName   { get; set; } = "";
        public string  EntityName   { get; set; } = "";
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
