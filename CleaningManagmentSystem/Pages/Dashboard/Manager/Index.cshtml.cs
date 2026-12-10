using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using MySqlConnector;
using Dapper;

namespace CleaningManagmentSystem.Pages.Dashboard.Manager
{
    public class IndexModel : PageModel
    {
        private readonly string _cs;
        public IndexModel(IConfiguration cfg) => _cs = cfg.GetConnectionString("DefaultConnection") ?? "";

        // ── Identity ──────────────────────────────────────────────────────────
        public string UserName { get; set; } = "Manager";

        // ── KPI cards ─────────────────────────────────────────────────────────
        public int     TotalReceipts    { get; set; }
        public int     PendingApprovals { get; set; }
        public int     TotalEmployees   { get; set; }
        public int     TotalVehicles    { get; set; }
        public int     TotalWeredas     { get; set; }
        public int     TotalMahberats   { get; set; }
        public int     TotalDrivers     { get; set; }
        public int     TotalTasks       { get; set; }
        public int     TotalTransport   { get; set; }
        public decimal TotalKgToday     { get; set; }
        public decimal TotalKgMonth     { get; set; }
        public decimal TotalAmtMonth    { get; set; }
        public decimal TotalAmtAllTime  { get; set; }

        // ── Receipt type breakdown ────────────────────────────────────────────
        public int     MahberatCount    { get; set; }
        public int     OutsourceCount   { get; set; }
        public int     PrivateCount     { get; set; }
        public decimal MahberatKg       { get; set; }
        public decimal OutsourceKg      { get; set; }
        public decimal PrivateKg        { get; set; }

        // ── Receipt status breakdown ──────────────────────────────────────────
        public int StatusPending    { get; set; }
        public int StatusApproved   { get; set; }
        public int StatusBilled     { get; set; }
        public int StatusPaid       { get; set; }
        public int StatusRejected   { get; set; }

        // ── Charts ────────────────────────────────────────────────────────────
        public List<ChartRow> DailyChart     { get; set; } = new(); // last 14 days KG
        public List<ChartRow> MonthlyChart   { get; set; } = new(); // last 6 months KG
        public List<ChartRow> DailyAmtChart  { get; set; } = new(); // last 14 days ETB

        // ── Top lists ────────────────────────────────────────────────────────
        public List<dynamic>  TopWeredas     { get; set; } = new();
        public List<dynamic>  TopDrivers     { get; set; } = new();
        public List<dynamic>  TopMahberats   { get; set; } = new();
        public List<dynamic>  RecentPending  { get; set; } = new();
        public List<dynamic>  RecentTransport{ get; set; } = new();

        // ── Fleet & HR ────────────────────────────────────────────────────────
        public int VehAvailable  { get; set; }
        public int VehAssigned   { get; set; }
        public int VehMaint      { get; set; }
        public int LeavePending  { get; set; }
        public int TaskPending   { get; set; }

        // ── Auth ─────────────────────────────────────────────────────────────
        private bool IsAuth() => (HttpContext.Session.GetString("UserRole")??"").ToLower()
            is "manager" or "superadmin" or "hr";

        public IActionResult OnGet()
        {
            if (HttpContext.Session.GetInt32("UserId") == null || !IsAuth())
                return RedirectToPage("/Login");
            UserName = HttpContext.Session.GetString("UserName") ?? "Manager";
            Load();
            return Page();
        }

        private void Load()
        {
            try {
                using var db = new MySqlConnection(_cs);

                // ── Counts ────────────────────────────────────────────────────
                TotalWeredas   = db.ExecuteScalar<int>("SELECT COUNT(*) FROM weredas   WHERE is_active=1");
                TotalMahberats = db.ExecuteScalar<int>("SELECT COUNT(*) FROM mahberats WHERE is_active=1");
                TotalVehicles  = db.ExecuteScalar<int>("SELECT COUNT(*) FROM vehicles");
                TotalDrivers   = db.ExecuteScalar<int>("SELECT COUNT(*) FROM drivers WHERE is_active=1");
                TotalEmployees = db.ExecuteScalar<int>("SELECT COUNT(*) FROM employees WHERE employment_status='Active'");
                VehAvailable   = db.ExecuteScalar<int>("SELECT COUNT(*) FROM vehicles WHERE status='Available'");
                VehAssigned    = db.ExecuteScalar<int>("SELECT COUNT(*) FROM vehicles WHERE status='Assigned'");
                VehMaint       = db.ExecuteScalar<int>("SELECT COUNT(*) FROM vehicles WHERE status='Maintenance'");
                try { LeavePending = db.ExecuteScalar<int>("SELECT COUNT(*) FROM employee_leaves WHERE approval_status='Pending'"); } catch {}
                try { TotalTransport= db.ExecuteScalar<int>("SELECT COUNT(*) FROM transport_requests"); } catch {}
                try { TotalTasks = db.ExecuteScalar<int>("SELECT COUNT(*) FROM delivery_tasks");
                      TaskPending= db.ExecuteScalar<int>("SELECT COUNT(*) FROM delivery_tasks WHERE status='Pending'"); } catch {}

                // ── Receipt counts & KG ───────────────────────────────────────
                MahberatCount  = db.ExecuteScalar<int>("SELECT COUNT(*) FROM staff_receipts");
                OutsourceCount = db.ExecuteScalar<int>("SELECT COUNT(*) FROM outsource_receipts");
                try { PrivateCount = db.ExecuteScalar<int>("SELECT COUNT(*) FROM private_company_receipts"); } catch {}
                TotalReceipts  = MahberatCount + OutsourceCount + PrivateCount;

                MahberatKg  = db.ExecuteScalar<decimal>("SELECT COALESCE(SUM(kilogram),0) FROM staff_receipts");
                OutsourceKg = db.ExecuteScalar<decimal>("SELECT COALESCE(SUM(kilogram),0) FROM outsource_receipts");
                try { PrivateKg = db.ExecuteScalar<decimal>("SELECT COALESCE(SUM(kilogram),0) FROM private_company_receipts"); } catch {}

                // ── Status breakdown ──────────────────────────────────────────
                var statuses = db.Query<dynamic>(@"
                    SELECT status, COUNT(*) AS cnt FROM (
                        SELECT status FROM staff_receipts
                        UNION ALL SELECT status FROM outsource_receipts
                        UNION ALL SELECT status FROM private_company_receipts
                    ) t GROUP BY status").ToList();
                foreach (dynamic s in statuses) {
                    string st = Convert.ToString(s.status) ?? "";
                    int    c  = (int)(s.cnt ?? 0);
                    switch (st) {
                        case "Pending":    StatusPending  += c; break;
                        case "Registered": StatusPending  += c; break;
                        case "Approved":   StatusApproved += c; break;
                        case "Billed":     StatusBilled   += c; break;
                        case "Paid":       StatusPaid     += c; break;
                        case "Rejected": case "MahberatRejected": StatusRejected += c; break;
                    }
                }
                PendingApprovals = StatusPending;

                // ── KG / ETB today & month — fall back to most recent month if nothing today ──
                TotalKgToday = db.ExecuteScalar<decimal>(@"
                    SELECT COALESCE(SUM(kg),0) FROM (
                        SELECT kilogram kg FROM staff_receipts    WHERE DATE(receipt_date)=CURDATE()
                        UNION ALL SELECT kilogram FROM outsource_receipts WHERE DATE(receipt_date)=CURDATE()
                        UNION ALL SELECT kilogram FROM private_company_receipts WHERE DATE(receipt_date)=CURDATE()
                    ) t");
                TotalKgMonth = db.ExecuteScalar<decimal>(@"
                    SELECT COALESCE(SUM(kg),0) FROM (
                        SELECT kilogram kg FROM staff_receipts    WHERE YEAR(receipt_date)=YEAR(CURDATE()) AND MONTH(receipt_date)=MONTH(CURDATE())
                        UNION ALL SELECT kilogram FROM outsource_receipts WHERE YEAR(receipt_date)=YEAR(CURDATE()) AND MONTH(receipt_date)=MONTH(CURDATE())
                        UNION ALL SELECT kilogram FROM private_company_receipts WHERE YEAR(receipt_date)=YEAR(CURDATE()) AND MONTH(receipt_date)=MONTH(CURDATE())
                    ) t");
                // If this month has no data, use the most recent month that has data
                if (TotalKgMonth == 0) {
                    TotalKgMonth = db.ExecuteScalar<decimal>(@"
                        SELECT COALESCE(SUM(kg),0) FROM (
                            SELECT kilogram kg FROM staff_receipts    WHERE YEAR(receipt_date)=YEAR(DATE_SUB(CURDATE(),INTERVAL 1 MONTH)) AND MONTH(receipt_date)=MONTH(DATE_SUB(CURDATE(),INTERVAL 1 MONTH))
                            UNION ALL SELECT kilogram FROM outsource_receipts WHERE YEAR(receipt_date)=YEAR(DATE_SUB(CURDATE(),INTERVAL 1 MONTH)) AND MONTH(receipt_date)=MONTH(DATE_SUB(CURDATE(),INTERVAL 1 MONTH))
                            UNION ALL SELECT kilogram FROM private_company_receipts WHERE YEAR(receipt_date)=YEAR(DATE_SUB(CURDATE(),INTERVAL 1 MONTH)) AND MONTH(receipt_date)=MONTH(DATE_SUB(CURDATE(),INTERVAL 1 MONTH))
                        ) t");
                }
                TotalAmtMonth = db.ExecuteScalar<decimal>(@"
                    SELECT COALESCE(SUM(amt),0) FROM (
                        SELECT kilogram*price amt FROM staff_receipts    WHERE YEAR(receipt_date)=YEAR(CURDATE()) AND MONTH(receipt_date)=MONTH(CURDATE())
                        UNION ALL SELECT kilogram*price FROM outsource_receipts WHERE YEAR(receipt_date)=YEAR(CURDATE()) AND MONTH(receipt_date)=MONTH(CURDATE())
                        UNION ALL SELECT COALESCE(NULLIF(total_amount,0),kilogram*price) FROM private_company_receipts WHERE YEAR(receipt_date)=YEAR(CURDATE()) AND MONTH(receipt_date)=MONTH(CURDATE())
                    ) t");
                TotalAmtAllTime = db.ExecuteScalar<decimal>(@"
                    SELECT COALESCE(SUM(amt),0) FROM (
                        SELECT kilogram*price amt FROM staff_receipts
                        UNION ALL SELECT kilogram*price FROM outsource_receipts
                        UNION ALL SELECT COALESCE(NULLIF(total_amount,0),kilogram*price) FROM private_company_receipts
                    ) t");

                // ── Daily chart (last 60 days KG) ────────────────────────────
                var daily = db.Query<dynamic>(@"
                    SELECT d, ROUND(SUM(kg),1) AS kg, ROUND(SUM(amt),2) AS amt
                    FROM (
                        SELECT receipt_date d, COALESCE(kilogram,0) kg, kilogram*price amt FROM staff_receipts WHERE receipt_date >= CURDATE()-INTERVAL 59 DAY
                        UNION ALL SELECT receipt_date,COALESCE(kilogram,0),kilogram*price FROM outsource_receipts WHERE receipt_date >= CURDATE()-INTERVAL 59 DAY
                        UNION ALL SELECT receipt_date,COALESCE(kilogram,0),COALESCE(NULLIF(total_amount,0),kilogram*price) FROM private_company_receipts WHERE receipt_date >= CURDATE()-INTERVAL 59 DAY
                    ) t GROUP BY d ORDER BY d ASC").ToList();
                DailyChart    = daily.Select(r => new ChartRow { Label = ((DateTime)r.d).ToString("MM/dd"), Value = (decimal)(r.kg  ?? 0m) }).ToList();
                DailyAmtChart = daily.Select(r => new ChartRow { Label = ((DateTime)r.d).ToString("MM/dd"), Value = (decimal)(r.amt ?? 0m) }).ToList();

                // ── Monthly chart (last 6 months) ─────────────────────────────
                MonthlyChart = db.Query<ChartRow>(@"
                    SELECT DATE_FORMAT(d,'%b %Y') AS Label, ROUND(SUM(kg),1) AS Value
                    FROM (
                        SELECT receipt_date d,COALESCE(kilogram,0) kg FROM staff_receipts WHERE receipt_date >= DATE_SUB(CURDATE(),INTERVAL 6 MONTH)
                        UNION ALL SELECT receipt_date,COALESCE(kilogram,0) FROM outsource_receipts WHERE receipt_date >= DATE_SUB(CURDATE(),INTERVAL 6 MONTH)
                        UNION ALL SELECT receipt_date,COALESCE(kilogram,0) FROM private_company_receipts WHERE receipt_date >= DATE_SUB(CURDATE(),INTERVAL 6 MONTH)
                    ) t GROUP BY DATE_FORMAT(d,'%Y-%m') ORDER BY MIN(d) ASC").ToList();

                // ── Top weredas (by KG, last 90 days) ────────────────────────
                TopWeredas = db.Query<dynamic>(@"
                    SELECT wereda_name, ROUND(SUM(kg),1) AS total_kg, COUNT(*) AS receipts
                    FROM (
                        SELECT wereda_name, kilogram kg FROM staff_receipts    WHERE receipt_date >= DATE_SUB(CURDATE(),INTERVAL 90 DAY) AND wereda_name!=''
                        UNION ALL SELECT wereda_name, kilogram FROM outsource_receipts WHERE receipt_date >= DATE_SUB(CURDATE(),INTERVAL 90 DAY) AND wereda_name!=''
                        UNION ALL SELECT wereda_name, kilogram FROM private_company_receipts WHERE receipt_date >= DATE_SUB(CURDATE(),INTERVAL 90 DAY) AND wereda_name!=''
                    ) t GROUP BY wereda_name ORDER BY total_kg DESC LIMIT 5").ToList();

                // ── Top drivers (by KG, last 90 days) ────────────────────────
                TopDrivers = db.Query<dynamic>(@"
                    SELECT driver_name, ROUND(SUM(kg),1) AS total_kg, COUNT(*) AS trips
                    FROM (
                        SELECT driver_name, kilogram kg FROM staff_receipts    WHERE receipt_date >= DATE_SUB(CURDATE(),INTERVAL 90 DAY) AND driver_name!=''
                        UNION ALL SELECT driver_name, kilogram FROM outsource_receipts WHERE receipt_date >= DATE_SUB(CURDATE(),INTERVAL 90 DAY) AND driver_name!=''
                        UNION ALL SELECT driver_name, kilogram FROM private_company_receipts WHERE receipt_date >= DATE_SUB(CURDATE(),INTERVAL 90 DAY) AND driver_name!=''
                    ) t GROUP BY driver_name ORDER BY total_kg DESC LIMIT 5").ToList();

                // ── Top mahberats ─────────────────────────────────────────────
                TopMahberats = db.Query<dynamic>(@"
                    SELECT mahberat_name, ROUND(SUM(kilogram),1) AS total_kg, COUNT(*) AS receipts
                    FROM staff_receipts WHERE mahberat_name!=''
                    GROUP BY mahberat_name ORDER BY total_kg DESC LIMIT 5").ToList();

                // ── Recent pending ────────────────────────────────────────────
                RecentPending = db.Query<dynamic>(@"
                    SELECT * FROM (
                        SELECT 'Mahberat' AS type, wereda_name, mahberat_name AS entity_name, driver_name, kilogram, registered_at
                        FROM staff_receipts WHERE status='Pending'
                        UNION ALL
                        SELECT 'Outsource', wereda_name, company_name, driver_name, kilogram, registered_at
                        FROM outsource_receipts WHERE status='Pending'
                        UNION ALL
                        SELECT 'Private', wereda_name, company_name, driver_name, kilogram, registered_at
                        FROM private_company_receipts WHERE status='Pending'
                    ) t ORDER BY registered_at DESC LIMIT 6").ToList();

                // ── Recent transport requests ─────────────────────────────────
                try {
                    RecentTransport = db.Query<dynamic>(@"
                        SELECT request_number, mahberat_user_name, driver_name, status, created_at
                        FROM transport_requests ORDER BY created_at DESC LIMIT 5").ToList();
                } catch {}

            } catch (Exception ex) {
                Console.WriteLine($"[Manager.Index] {ex.Message}");
            }
        }

        public class ChartRow { public string Label{get;set;}=""; public decimal Value{get;set;} }
    }
}
