using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using MySqlConnector;
using Dapper;
using CleaningManagmentSystem.Models;

namespace CleaningManagmentSystem.Pages.Dashboard.Staff
{
    public class PrivateReceiptReportModel : PageModel
    {
        private readonly string _cs;

        // ── Filters ───────────────────────────────────────────────────────────
        [BindProperty(SupportsGet = true)] public int?   FilterCompanyId { get; set; }
        [BindProperty(SupportsGet = true)] public int?   FilterWeredaId  { get; set; }
        [BindProperty(SupportsGet = true)] public string FilterStatus    { get; set; } = "";
        [BindProperty(SupportsGet = true)] public string FilterStartDate { get; set; } = "";
        [BindProperty(SupportsGet = true)] public string FilterEndDate   { get; set; } = "";
        [BindProperty(SupportsGet = true)] public string FilterDriver    { get; set; } = "";

        // ── Dropdowns ─────────────────────────────────────────────────────────
        public List<dynamic> Companies { get; set; } = new();
        public List<dynamic> Weredas   { get; set; } = new();

        // ── Data ──────────────────────────────────────────────────────────────
        public List<dynamic> Receipts { get; set; } = new();

        // ── Summary ───────────────────────────────────────────────────────────
        public int     TotalCount    { get; set; }
        public decimal TotalKg       { get; set; }
        public decimal TotalAmount   { get; set; }
        public int     BilledCount   { get; set; }
        public decimal BilledAmount  { get; set; }
        public int     UnbilledCount { get; set; }
        public decimal UnbilledAmount{ get; set; }
        public int     PaidCount     { get; set; }
        public decimal PaidAmount    { get; set; }

        public string  Message   { get; set; } = "";
        public bool    IsSuccess { get; set; }

        public PrivateReceiptReportModel(IConfiguration cfg)
            => _cs = cfg.GetConnectionString("DefaultConnection") ?? "";

        // ── GET ───────────────────────────────────────────────────────────────
        public IActionResult OnGet()
        {
            var role = HttpContext.Session.GetString("UserRole");
            if (!RoleHelper.IsStaffRole(role)) return RedirectToPage("/Login");

            // Default last 30 days
            if (string.IsNullOrEmpty(FilterStartDate))
                FilterStartDate = DateTime.Now.AddDays(-30).ToString("yyyy-MM-dd");
            if (string.IsNullOrEmpty(FilterEndDate))
                FilterEndDate = DateTime.Now.ToString("yyyy-MM-dd");

            LoadDropdowns();
            LoadReceipts();
            return Page();
        }

        // ── POST: Bill selected receipts ──────────────────────────────────────
        public IActionResult OnPostBillSelected(List<int> selectedIds)
        {
            var userName = HttpContext.Session.GetString("UserName");
            var role     = HttpContext.Session.GetString("UserRole");
            if (!RoleHelper.IsStaffRole(role)) return RedirectToPage("/Login");

            if (selectedIds == null || selectedIds.Count == 0)
            {
                Message = "No receipts selected."; IsSuccess = false;
            }
            else
            {
                try
                {
                    using var conn = new MySqlConnection(_cs);
                    var affected = conn.Execute(
                        "UPDATE private_company_receipts SET status='Billed', approved_by=@By, approved_at=NOW() WHERE id IN @Ids AND status NOT IN ('Billed','Paid')",
                        new { By = userName, Ids = selectedIds });
                    Message = $"✓ {affected} receipt(s) billed successfully."; IsSuccess = true;
                }
                catch (Exception ex) { Message = $"Error: {ex.Message}"; IsSuccess = false; }
            }

            LoadDropdowns(); LoadReceipts();
            return Page();
        }

        // ── POST: Bill ALL filtered receipts ──────────────────────────────────
        public IActionResult OnPostBillAll(string startDate, string endDate, int? companyId)
        {
            var userName = HttpContext.Session.GetString("UserName");
            var role     = HttpContext.Session.GetString("UserRole");
            if (!RoleHelper.IsStaffRole(role)) return RedirectToPage("/Login");

            try
            {
                using var conn = new MySqlConnection(_cs);
                var sql = "UPDATE private_company_receipts SET status='Billed', approved_by=@By, approved_at=NOW() WHERE status NOT IN ('Billed','Paid')";
                var p   = new DynamicParameters();
                p.Add("By", userName);
                if (!string.IsNullOrEmpty(startDate) && DateTime.TryParse(startDate, out var sd))
                { sql += " AND receipt_date >= @Sd"; p.Add("Sd", sd); }
                if (!string.IsNullOrEmpty(endDate) && DateTime.TryParse(endDate, out var ed))
                { sql += " AND receipt_date <= @Ed"; p.Add("Ed", ed); }
                if (companyId.HasValue && companyId > 0)
                { sql += " AND company_id = @Cid"; p.Add("Cid", companyId); }

                var affected = conn.Execute(sql, p);
                Message = $"✓ {affected} receipt(s) billed."; IsSuccess = true;
            }
            catch (Exception ex) { Message = $"Error: {ex.Message}"; IsSuccess = false; }

            LoadDropdowns(); LoadReceipts();
            return Page();
        }

        // ── Helpers ───────────────────────────────────────────────────────────
        private void LoadDropdowns()
        {
            try
            {
                using var conn = new MySqlConnection(_cs);
                Companies = conn.Query<dynamic>(
                    "SELECT id, company_name FROM private_cleaning_companies WHERE is_active=1 ORDER BY company_name").ToList();
                Weredas = conn.Query<dynamic>(
                    "SELECT id, name FROM weredas WHERE is_active=1 ORDER BY name").ToList();
            }
            catch { }
        }

        private void LoadReceipts()
        {
            try
            {
                using var conn = new MySqlConnection(_cs);
                var sql = @"SELECT id, receipt_number, company_name, wereda_name, plate_number,
                                   driver_name, receipt_date, receipt_time, kilogram,
                                   COALESCE(NULLIF(total_amount,0), kilogram*price) AS total_amount,
                                   price, status, registered_by, registered_at, notes
                            FROM private_company_receipts WHERE 1=1";
                var p = new DynamicParameters();

                if (FilterCompanyId.HasValue && FilterCompanyId > 0)
                { sql += " AND company_id=@Cid"; p.Add("Cid", FilterCompanyId); }
                if (FilterWeredaId.HasValue && FilterWeredaId > 0)
                { sql += " AND wereda_id=@Wid"; p.Add("Wid", FilterWeredaId); }
                if (!string.IsNullOrEmpty(FilterStatus))
                { sql += " AND status=@St"; p.Add("St", FilterStatus); }
                if (!string.IsNullOrEmpty(FilterDriver))
                { sql += " AND driver_name LIKE @Dr"; p.Add("Dr", $"%{FilterDriver}%"); }
                if (!string.IsNullOrEmpty(FilterStartDate) && DateTime.TryParse(FilterStartDate, out var sd))
                { sql += " AND receipt_date>=@Sd"; p.Add("Sd", sd); }
                if (!string.IsNullOrEmpty(FilterEndDate) && DateTime.TryParse(FilterEndDate, out var ed))
                { sql += " AND receipt_date<=@Ed"; p.Add("Ed", ed); }

                sql += " ORDER BY receipt_date DESC, registered_at DESC";
                Receipts = conn.Query<dynamic>(sql, p).ToList();

                // Summary
                TotalCount    = Receipts.Count;
                TotalKg       = Receipts.Sum(r => (decimal)(r.kilogram ?? 0));
                TotalAmount   = Receipts.Sum(r => (decimal)(r.total_amount ?? 0));
                BilledCount   = Receipts.Count(r => (string?)r.status == "Billed");
                BilledAmount  = Receipts.Where(r => (string?)r.status == "Billed").Sum(r => (decimal)(r.total_amount ?? 0));
                PaidCount     = Receipts.Count(r => (string?)r.status == "Paid");
                PaidAmount    = Receipts.Where(r => (string?)r.status == "Paid").Sum(r => (decimal)(r.total_amount ?? 0));
                UnbilledCount = Receipts.Count(r => (string?)r.status != "Billed" && (string?)r.status != "Paid");
                UnbilledAmount= Receipts.Where(r => (string?)r.status != "Billed" && (string?)r.status != "Paid").Sum(r => (decimal)(r.total_amount ?? 0));
            }
            catch (Exception ex)
            {
                Message = $"Load error: {ex.Message}"; IsSuccess = false;
            }
        }
    }
}
