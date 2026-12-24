using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using MySqlConnector;
using Dapper;

namespace CleaningManagmentSystem.Pages.Dashboard.Manager
{
    public class FinanceEntry
    {
        public int Id { get; set; }
        public string Description { get; set; } = "";
        public string EntryType { get; set; } = "expense"; // income, expense
        public string Category { get; set; } = "Other";
        public decimal Amount { get; set; }
        public DateTime EntryDate { get; set; }
        public string Reference { get; set; } = "";
        public string PaymentMethod { get; set; } = "Bank Transfer";
        public string PayeePayer { get; set; } = "";
        public string Status { get; set; } = "Approved"; // Approved, Pending, Paid, Reconciled
        public int? SubCityId { get; set; }
        public int? WeredaId { get; set; }
        public string WeredaName { get; set; } = "";
        public string Notes { get; set; } = "";
        public string CreatedBy { get; set; } = "";
        public DateTime? CreatedAt { get; set; }
        public DateTime? UpdatedAt { get; set; }
    }

    public class WeredaOption
    {
        public int Id { get; set; }
        public string Name { get; set; } = "";
    }

    public class CategoryBreakdown
    {
        public string Category { get; set; } = "";
        public decimal Total { get; set; }
        public int Count { get; set; }
    }

    public class PaidReceiptItem
    {
        public int Id { get; set; }
        public string SourceCategory { get; set; } = "";
        public string ReceiptNumber { get; set; } = "";
        public string EntityName { get; set; } = "";
        public string WeredaName { get; set; } = "";
        public string DriverName { get; set; } = "";
        public string PlateNumber { get; set; } = "";
        public string ReceiptDate { get; set; } = "";
        public decimal Kilogram { get; set; }
        public decimal Price { get; set; }
        public decimal TotalAmount { get; set; }
        public string Status { get; set; } = "";
    }

    [IgnoreAntiforgeryToken]
    public class FinanceModel : PageModel
    {
        private readonly string _cs;

        public List<FinanceEntry> Entries { get; set; } = new();
        public List<WeredaOption> Weredas { get; set; } = new();
        public List<CategoryBreakdown> ExpenseCategories { get; set; } = new();

        // ── Paid Receipts categorized by Mahberat & Outsource ─────────────────
        public List<PaidReceiptItem> PaidReceipts { get; set; } = new();
        public int MahberatPaidCount { get; set; }
        public decimal MahberatPaidKg { get; set; }
        public decimal MahberatPaidTotal { get; set; }
        public int OutsourcePaidCount { get; set; }
        public decimal OutsourcePaidKg { get; set; }
        public decimal OutsourcePaidTotal { get; set; }
        public int PrivatePaidCount { get; set; }
        public decimal PrivatePaidKg { get; set; }
        public decimal PrivatePaidTotal { get; set; }
        public int TotalPaidReceiptsCount => PaidReceipts.Count;
        public decimal TotalPaidReceiptsKg => PaidReceipts.Sum(r => r.Kilogram);
        public decimal TotalPaidReceiptsAmount => PaidReceipts.Sum(r => r.TotalAmount);

        public decimal TotalIncome { get; set; }
        public decimal TotalExpense { get; set; }
        public decimal NetBalance => TotalIncome - TotalExpense;

        public decimal MonthIncome { get; set; }
        public decimal MonthExpense { get; set; }
        public decimal MonthNet => MonthIncome - MonthExpense;

        public decimal PendingTotal { get; set; }
        public int PendingCount { get; set; }

        [TempData] public string SuccessMessage { get; set; } = "";
        [TempData] public string ErrorMessage { get; set; } = "";

        // Form Bindings
        [BindProperty] public int Id { get; set; }
        [BindProperty] public string Description { get; set; } = "";
        [BindProperty] public string EntryType { get; set; } = "expense";
        [BindProperty] public string Category { get; set; } = "Other";
        [BindProperty] public decimal Amount { get; set; }
        [BindProperty] public DateTime EntryDate { get; set; } = DateTime.Today;
        [BindProperty] public string Reference { get; set; } = "";
        [BindProperty] public string PaymentMethod { get; set; } = "Bank Transfer";
        [BindProperty] public string PayeePayer { get; set; } = "";
        [BindProperty] public string Status { get; set; } = "Approved";
        [BindProperty] public int? WeredaId { get; set; }
        [BindProperty] public string Notes { get; set; } = "";

        public FinanceModel(IConfiguration cfg)
            => _cs = cfg.GetConnectionString("DefaultConnection") ?? "";

        public IActionResult OnGet()
        {
            var role = (HttpContext.Session.GetString("UserRole") ?? "").ToLower();
            if (HttpContext.Session.GetInt32("UserId") == null ||
                role is not ("manager" or "superadmin" or "hr" or "finance" or "citymanager" or "cityadmin"))
            {
                return RedirectToPage("/Login");
            }

            EnsureTableSchema();
            LoadWeredas();
            LoadEntries();
            LoadPaidReceipts();
            return Page();
        }

        private void LoadPaidReceipts()
        {
            try
            {
                using var db = new MySqlConnection(_cs);
                var defRateRaw = db.QueryFirstOrDefault<string>(
                    "SELECT setting_value FROM system_settings WHERE setting_key IN ('DefaultPricePerKg','price_per_kg') ORDER BY FIELD(setting_key,'DefaultPricePerKg','price_per_kg') LIMIT 1");
                decimal defRate = 1.7m;
                if (decimal.TryParse(defRateRaw, System.Globalization.NumberStyles.Any, System.Globalization.CultureInfo.InvariantCulture, out var dr) && dr > 0m)
                    defRate = dr;

                var sql = @"
                    SELECT id AS Id,
                           'Mahberat' AS SourceCategory,
                           COALESCE(NULLIF(TRIM(receipt_number), ''), CONCAT('SR-', id)) AS ReceiptNumber,
                           COALESCE(NULLIF(TRIM(mahberat_name), ''), 'Mahberat') AS EntityName,
                           COALESCE(wereda_name, '') AS WeredaName,
                           COALESCE(driver_name, '') AS DriverName,
                           COALESCE(plate_number, '') AS PlateNumber,
                           DATE_FORMAT(receipt_date, '%Y-%m-%d') AS ReceiptDate,
                           COALESCE(kilogram, 0) AS Kilogram,
                           COALESCE(NULLIF(price, 0), @DefRate) AS Price,
                           ROUND(COALESCE(NULLIF(total_price, 0), COALESCE(kilogram, 0) * COALESCE(NULLIF(price, 0), @DefRate)), 2) AS TotalAmount,
                           COALESCE(status, 'Paid') AS Status
                    FROM staff_receipts
                    WHERE status IN ('Paid', 'Closed')

                    UNION ALL

                    SELECT id AS Id,
                           'Outsource' AS SourceCategory,
                           COALESCE(NULLIF(TRIM(receipt_number), ''), CONCAT('OR-', id)) AS ReceiptNumber,
                           COALESCE(NULLIF(TRIM(company_name), ''), 'Outsource Company') AS EntityName,
                           COALESCE(wereda_name, '') AS WeredaName,
                           COALESCE(driver_name, '') AS DriverName,
                           COALESCE(plate_number, '') AS PlateNumber,
                           DATE_FORMAT(receipt_date, '%Y-%m-%d') AS ReceiptDate,
                           COALESCE(kilogram, 0) AS Kilogram,
                           COALESCE(NULLIF(price, 0), @DefRate) AS Price,
                           ROUND(COALESCE(kilogram, 0) * COALESCE(NULLIF(price, 0), @DefRate), 2) AS TotalAmount,
                           COALESCE(status, 'Paid') AS Status
                    FROM outsource_receipts
                    WHERE status IN ('Paid', 'Closed')

                    UNION ALL

                    SELECT id AS Id,
                           'Private' AS SourceCategory,
                           COALESCE(NULLIF(TRIM(receipt_number), ''), CONCAT('PR-', id)) AS ReceiptNumber,
                           COALESCE(NULLIF(TRIM(company_name), ''), 'Private Company') AS EntityName,
                           COALESCE(wereda_name, '') AS WeredaName,
                           COALESCE(driver_name, '') AS DriverName,
                           COALESCE(plate_number, '') AS PlateNumber,
                           DATE_FORMAT(receipt_date, '%Y-%m-%d') AS ReceiptDate,
                           COALESCE(kilogram, 0) AS Kilogram,
                           COALESCE(NULLIF(price, 0), @DefRate) AS Price,
                           ROUND(COALESCE(NULLIF(total_amount, 0), COALESCE(kilogram, 0) * COALESCE(NULLIF(price, 0), @DefRate)), 2) AS TotalAmount,
                           COALESCE(status, 'Paid') AS Status
                    FROM private_company_receipts
                    WHERE status IN ('Paid', 'Closed')

                    ORDER BY ReceiptDate DESC, SourceCategory ASC, Id DESC";

                PaidReceipts = db.Query<PaidReceiptItem>(sql, new { DefRate = defRate }).ToList();

                var mah = PaidReceipts.Where(r => r.SourceCategory == "Mahberat").ToList();
                MahberatPaidCount = mah.Count;
                MahberatPaidKg    = mah.Sum(r => r.Kilogram);
                MahberatPaidTotal = mah.Sum(r => r.TotalAmount);

                var outs = PaidReceipts.Where(r => r.SourceCategory == "Outsource").ToList();
                OutsourcePaidCount = outs.Count;
                OutsourcePaidKg    = outs.Sum(r => r.Kilogram);
                OutsourcePaidTotal = outs.Sum(r => r.TotalAmount);

                var priv = PaidReceipts.Where(r => r.SourceCategory == "Private").ToList();
                PrivatePaidCount = priv.Count;
                PrivatePaidKg    = priv.Sum(r => r.Kilogram);
                PrivatePaidTotal = priv.Sum(r => r.TotalAmount);
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[Manager.Finance.LoadPaidReceipts] {ex.Message}");
                PaidReceipts = new();
            }
        }

        private static volatile bool _financeTableEnsured;

        private void EnsureTableSchema()
        {
            if (_financeTableEnsured) return;
            try
            {
                using var db = new MySqlConnection(_cs);
                db.Execute(@"
                    CREATE TABLE IF NOT EXISTS manager_finance (
                        id             INT AUTO_INCREMENT PRIMARY KEY,
                        description    VARCHAR(300) NOT NULL,
                        entry_type     VARCHAR(20)  DEFAULT 'expense',
                        category       VARCHAR(100) DEFAULT 'Other',
                        amount         DECIMAL(15,2) NOT NULL DEFAULT 0,
                        entry_date     DATE         NOT NULL,
                        reference      VARCHAR(200) DEFAULT '',
                        payment_method VARCHAR(100) DEFAULT 'Bank Transfer',
                        payee_payer    VARCHAR(200) DEFAULT '',
                        status         VARCHAR(50)  DEFAULT 'Approved',
                        notes          TEXT         NULL,
                        sub_city_id    INT          NULL,
                        wereda_id      INT          NULL,
                        created_by     VARCHAR(200) DEFAULT '',
                        created_at     DATETIME     DEFAULT NOW(),
                        updated_at     DATETIME     DEFAULT NOW() ON UPDATE NOW()
                    )");
                _financeTableEnsured = true;
            }
            catch { }
        }

        private void LoadWeredas()
        {
            try
            {
                using var db = new MySqlConnection(_cs);
                Weredas = db.Query<WeredaOption>("SELECT id AS Id, name AS Name FROM weredas WHERE is_active = 1 ORDER BY name ASC").ToList();
            }
            catch
            {
                Weredas = new();
            }
        }

        private void LoadEntries()
        {
            try
            {
                using var db = new MySqlConnection(_cs);
                var scId = HttpContext.Session.GetInt32("SubCityId") ?? 0;

                Entries = db.Query<FinanceEntry>(@"
                    SELECT 
                        f.id AS Id,
                        f.description AS Description,
                        COALESCE(f.entry_type, 'expense') AS EntryType,
                        COALESCE(f.category, 'Other') AS Category,
                        f.amount AS Amount,
                        f.entry_date AS EntryDate,
                        COALESCE(f.reference, '') AS Reference,
                        COALESCE(f.payment_method, 'Bank Transfer') AS PaymentMethod,
                        COALESCE(f.payee_payer, '') AS PayeePayer,
                        COALESCE(f.status, 'Approved') AS Status,
                        f.sub_city_id AS SubCityId,
                        f.wereda_id AS WeredaId,
                        COALESCE(w.name, '') AS WeredaName,
                        COALESCE(f.notes, '') AS Notes,
                        COALESCE(f.created_by, '') AS CreatedBy,
                        f.created_at AS CreatedAt,
                        f.updated_at AS UpdatedAt
                    FROM manager_finance f
                    LEFT JOIN weredas w ON f.wereda_id = w.id
                    WHERE (@sc = 0 OR f.sub_city_id = @sc OR f.sub_city_id IS NULL)
                    ORDER BY f.entry_date DESC, f.id DESC
                    LIMIT 500",
                    new { sc = scId }).ToList();

                // Compute KPI metrics
                TotalIncome = Entries.Where(e => e.EntryType.Equals("income", StringComparison.OrdinalIgnoreCase)).Sum(e => e.Amount);
                TotalExpense = Entries.Where(e => e.EntryType.Equals("expense", StringComparison.OrdinalIgnoreCase)).Sum(e => e.Amount);

                var now = DateTime.Today;
                MonthIncome = Entries.Where(e => e.EntryType.Equals("income", StringComparison.OrdinalIgnoreCase) && e.EntryDate.Year == now.Year && e.EntryDate.Month == now.Month).Sum(e => e.Amount);
                MonthExpense = Entries.Where(e => e.EntryType.Equals("expense", StringComparison.OrdinalIgnoreCase) && e.EntryDate.Year == now.Year && e.EntryDate.Month == now.Month).Sum(e => e.Amount);

                var pendingList = Entries.Where(e => e.Status.Equals("Pending", StringComparison.OrdinalIgnoreCase)).ToList();
                PendingTotal = pendingList.Sum(e => e.Amount);
                PendingCount = pendingList.Count;

                // Category breakdown for expenses
                ExpenseCategories = Entries
                    .Where(e => e.EntryType.Equals("expense", StringComparison.OrdinalIgnoreCase))
                    .GroupBy(e => e.Category)
                    .Select(g => new CategoryBreakdown
                    {
                        Category = g.Key,
                        Total = g.Sum(x => x.Amount),
                        Count = g.Count()
                    })
                    .OrderByDescending(x => x.Total)
                    .Take(6)
                    .ToList();
            }
            catch (Exception ex)
            {
                ErrorMessage = "Error loading finance data: " + ex.Message;
                Entries = new();
            }
        }

        public IActionResult OnPostAdd()
        {
            var role = (HttpContext.Session.GetString("UserRole") ?? "").ToLower();
            if (HttpContext.Session.GetInt32("UserId") == null ||
                role is not ("manager" or "superadmin" or "hr" or "finance" or "citymanager" or "cityadmin"))
            {
                return RedirectToPage("/Login");
            }

            if (string.IsNullOrWhiteSpace(Description))
            {
                ErrorMessage = "Description is required.";
                return RedirectToPage();
            }

            if (Amount <= 0)
            {
                ErrorMessage = "Amount must be greater than zero.";
                return RedirectToPage();
            }

            if (string.IsNullOrWhiteSpace(Reference))
            {
                Reference = $"REC-{DateTime.Now:yyyyMMdd}-{new Random().Next(100, 999)}";
            }
            Reference = Reference.Trim();

            try
            {
                using var db = new MySqlConnection(_cs);
                var user = HttpContext.Session.GetString("UserName") ?? "Manager";
                var scId = HttpContext.Session.GetInt32("SubCityId") ?? 0;

                string query = @"
                    INSERT INTO manager_finance (
                        description, entry_type, category, amount, entry_date, reference,
                        payment_method, payee_payer, status, notes, sub_city_id, wereda_id,
                        created_by, created_at, updated_at
                    ) VALUES (
                        @Description, @EntryType, @Category, @Amount, @EntryDate, @Reference,
                        @PaymentMethod, @PayeePayer, @Status, @Notes, @SubCityId, @WeredaId,
                        @CreatedBy, NOW(), NOW()
                    )";

                db.Execute(query, new
                {
                    Description = Description.Trim(),
                    EntryType = string.IsNullOrWhiteSpace(EntryType) ? "expense" : EntryType.ToLower(),
                    Category = string.IsNullOrWhiteSpace(Category) ? "Other" : Category,
                    Amount,
                    EntryDate,
                    Reference,
                    PaymentMethod = string.IsNullOrWhiteSpace(PaymentMethod) ? "Bank Transfer" : PaymentMethod,
                    PayeePayer = PayeePayer ?? "",
                    Status = string.IsNullOrWhiteSpace(Status) ? "Approved" : Status,
                    Notes = Notes ?? "",
                    SubCityId = scId > 0 ? (int?)scId : null,
                    WeredaId = WeredaId > 0 ? WeredaId : null,
                    CreatedBy = user
                });

                SuccessMessage = $"Finance record '{Reference}' ({Amount:N2} ETB) added successfully.";
            }
            catch (Exception ex)
            {
                ErrorMessage = "Error adding record: " + ex.Message;
            }

            return RedirectToPage();
        }

        public IActionResult OnPostEdit()
        {
            var role = (HttpContext.Session.GetString("UserRole") ?? "").ToLower();
            if (HttpContext.Session.GetInt32("UserId") == null ||
                role is not ("manager" or "superadmin" or "hr" or "finance" or "citymanager" or "cityadmin"))
            {
                return RedirectToPage("/Login");
            }

            if (Id <= 0)
            {
                ErrorMessage = "Invalid record ID.";
                return RedirectToPage();
            }

            if (string.IsNullOrWhiteSpace(Description))
            {
                ErrorMessage = "Description is required.";
                return RedirectToPage();
            }

            if (Amount <= 0)
            {
                ErrorMessage = "Amount must be greater than zero.";
                return RedirectToPage();
            }

            try
            {
                using var db = new MySqlConnection(_cs);
                string query = @"
                    UPDATE manager_finance
                    SET description = @Description,
                        entry_type = @EntryType,
                        category = @Category,
                        amount = @Amount,
                        entry_date = @EntryDate,
                        reference = @Reference,
                        payment_method = @PaymentMethod,
                        payee_payer = @PayeePayer,
                        status = @Status,
                        wereda_id = @WeredaId,
                        notes = @Notes,
                        updated_at = NOW()
                    WHERE id = @Id";

                db.Execute(query, new
                {
                    Id,
                    Description = Description.Trim(),
                    EntryType = string.IsNullOrWhiteSpace(EntryType) ? "expense" : EntryType.ToLower(),
                    Category = string.IsNullOrWhiteSpace(Category) ? "Other" : Category,
                    Amount,
                    EntryDate,
                    Reference = Reference ?? "",
                    PaymentMethod = string.IsNullOrWhiteSpace(PaymentMethod) ? "Bank Transfer" : PaymentMethod,
                    PayeePayer = PayeePayer ?? "",
                    Status = string.IsNullOrWhiteSpace(Status) ? "Approved" : Status,
                    WeredaId = WeredaId > 0 ? WeredaId : null,
                    Notes = Notes ?? ""
                });

                SuccessMessage = $"Finance record '{Reference}' updated successfully.";
            }
            catch (Exception ex)
            {
                ErrorMessage = "Error updating record: " + ex.Message;
            }

            return RedirectToPage();
        }

        public IActionResult OnPostDelete(int id)
        {
            var role = (HttpContext.Session.GetString("UserRole") ?? "").ToLower();
            if (HttpContext.Session.GetInt32("UserId") == null ||
                role is not ("manager" or "superadmin" or "hr" or "finance" or "citymanager" or "cityadmin"))
            {
                return RedirectToPage("/Login");
            }

            try
            {
                using var db = new MySqlConnection(_cs);
                var refCode = db.ExecuteScalar<string>("SELECT reference FROM manager_finance WHERE id = @id", new { id });
                int rows = db.Execute("DELETE FROM manager_finance WHERE id = @id", new { id });

                if (rows > 0)
                {
                    SuccessMessage = $"Record '{(string.IsNullOrEmpty(refCode) ? $"#{id}" : refCode)}' deleted successfully.";
                }
                else
                {
                    ErrorMessage = "Record not found.";
                }
            }
            catch (Exception ex)
            {
                ErrorMessage = "Error deleting record: " + ex.Message;
            }

            return RedirectToPage();
        }

        public IActionResult OnPostQuickStatus(int id, string newStatus)
        {
            var role = (HttpContext.Session.GetString("UserRole") ?? "").ToLower();
            if (HttpContext.Session.GetInt32("UserId") == null ||
                role is not ("manager" or "superadmin" or "hr" or "finance" or "citymanager" or "cityadmin"))
            {
                return RedirectToPage("/Login");
            }

            try
            {
                using var db = new MySqlConnection(_cs);
                db.Execute("UPDATE manager_finance SET status = @newStatus, updated_at = NOW() WHERE id = @id",
                    new { id, newStatus });
                SuccessMessage = $"Status updated to '{newStatus}'.";
            }
            catch (Exception ex)
            {
                ErrorMessage = "Error updating status: " + ex.Message;
            }

            return RedirectToPage();
        }
    }
}
