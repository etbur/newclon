using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.AspNetCore.Mvc;
using MySqlConnector;
using Dapper;
using CleaningManagmentSystem.Models;

namespace CleaningManagmentSystem.Pages.Dashboard.WeredaMahberat
{
    [IgnoreAntiforgeryToken]
    public class PayrollReportModel : PageModel
    {
        private readonly string _connectionString;

        public PayrollReportModel(IConfiguration configuration)
        {
            _connectionString = configuration.GetConnectionString("DefaultConnection") ?? "";
        }

        [BindProperty(SupportsGet = true)]
        public string? FilterMonth { get; set; }

        [BindProperty(SupportsGet = true)]
        public int? FilterYear { get; set; }

        [BindProperty(SupportsGet = true)]
        public string? FilterStatus { get; set; }

        [BindProperty(SupportsGet = true)]
        public string? SearchQuery { get; set; }

        public List<dynamic> PayrollRecords { get; set; } = new();
        public List<dynamic> EmployeesList  { get; set; } = new();

        public decimal TotalPayroll     { get; set; }
        public decimal TotalBasicSalary { get; set; }
        public decimal TotalDeductions  { get; set; }
        public int     TotalEmployees   { get; set; }
        public int     PaidCount        { get; set; }
        public int     PendingCount     { get; set; }
        public string  MahberatName     { get; set; } = "";
        public int     MahberatId       { get; set; }

        public string SuccessMessage { get; set; } = "";
        public string ErrorMessage   { get; set; } = "";

        private bool IsLoggedIn() =>
            HttpContext.Session.GetInt32("UserId") != null &&
            !string.IsNullOrEmpty(HttpContext.Session.GetString("UserName"));

        public IActionResult OnGet()
        {
            if (!IsLoggedIn()) return RedirectToPage("/Login");

            SuccessMessage = TempData["Success"]?.ToString() ?? "";
            ErrorMessage   = TempData["Error"]?.ToString()   ?? "";

            ResolveMahberat();
            // EnsureInitialPayrollData removed — no auto-seeding of payroll data.
            LoadEmployeesList();
            LoadPayrollRecords();
            return Page();
        }

        // ── GENERATE / ADD PAYROLL RECORD ────────────────────────────────────
        public IActionResult OnPostAdd(
            int employeeId,
            string month,
            int year,
            decimal basicSalary,
            decimal allowances,
            decimal overtimePay,
            decimal bonuses,
            decimal deductions,
            decimal tax,
            string status)
        {
            if (!IsLoggedIn()) return RedirectToPage("/Login");
            try
            {
                using var db = new MySqlConnection(_connectionString);

                // Get employee info
                var emp = db.QueryFirstOrDefault<dynamic>(
                    "SELECT first_name, last_name, department, position, salary FROM employees WHERE id = @Id",
                    new { Id = employeeId });

                if (emp == null)
                {
                    TempData["Error"] = "Selected employee was not found.";
                    return RedirectToPage();
                }

                string empName = $"{emp.first_name} {emp.last_name}".Trim();
                string empRole = $"{emp.department} - {emp.position}".Trim();

                if (basicSalary <= 0 && emp.salary != null)
                {
                    basicSalary = (decimal)emp.salary;
                }

                decimal netSalary = basicSalary + allowances + overtimePay + bonuses - deductions - tax;
                if (netSalary < 0) netSalary = 0;

                string st = string.Equals(status, "Paid", StringComparison.OrdinalIgnoreCase) ? "Paid" : "Pending";
                DateTime? paidAt = st == "Paid" ? DateTime.Now : null;

                // Insert into employee_payroll
                db.Execute(@"
                    INSERT INTO employee_payroll
                        (employee_id, basic_salary, allowances, overtime_pay, bonuses, deductions, tax, net_salary, month, year, status, paid_at, created_at)
                    VALUES
                        (@Eid, @Basic, @Allowances, @Overtime, @Bonuses, @Deductions, @Tax, @Net, @Month, @Year, @Status, @PaidAt, NOW())",
                    new {
                        Eid = employeeId,
                        Basic = basicSalary,
                        Allowances = allowances,
                        Overtime = overtimePay,
                        Bonuses = bonuses,
                        Deductions = deductions,
                        Tax = tax,
                        Net = netSalary,
                        Month = month,
                        Year = year,
                        Status = st,
                        PaidAt = paidAt
                    });

                // Also insert into payroll table for compatibility
                try
                {
                    db.Execute(@"
                        INSERT INTO payroll
                            (employee_id, employee_name, employee_role, base_salary, bonus, deductions, net_salary, month, year, status, payment_date, created_at)
                        VALUES
                            (@Eid, @Name, @Role, @Basic, @Bonus, @Deductions, @Net, @Month, @Year, @Status, @PayDate, NOW())",
                        new {
                            Eid = employeeId,
                            Name = empName,
                            Role = empRole,
                            Basic = basicSalary,
                            Bonus = allowances + bonuses + overtimePay,
                            Deductions = deductions + tax,
                            Net = netSalary,
                            Month = month,
                            Year = year,
                            Status = st,
                            PayDate = paidAt
                        });
                }
                catch { }

                TempData["Success"] = $"Payroll generated successfully for '{empName}' ({month} {year}).";
            }
            catch (Exception ex)
            {
                TempData["Error"] = "Error generating payroll: " + ex.Message;
            }

            return RedirectToPage();
        }

        // ── UPDATE STATUS (Paid / Pending) ───────────────────────────────────
        public IActionResult OnPostUpdateStatus(int id, string status)
        {
            if (!IsLoggedIn()) return RedirectToPage("/Login");
            try
            {
                using var db = new MySqlConnection(_connectionString);
                string st = string.Equals(status, "Paid", StringComparison.OrdinalIgnoreCase) ? "Paid" : "Pending";
                DateTime? paidAt = st == "Paid" ? DateTime.Now : null;

                db.Execute(
                    "UPDATE employee_payroll SET status = @St, paid_at = @PaidAt WHERE id = @Id",
                    new { St = st, PaidAt = paidAt, Id = id });

                // Also update payroll table if exists
                try
                {
                    db.Execute(
                        "UPDATE payroll SET status = @St, payment_date = @PaidAt WHERE id = @Id",
                        new { St = st, PaidAt = paidAt, Id = id });
                }
                catch { }

                TempData["Success"] = $"Payroll status updated to '{st}'.";
            }
            catch (Exception ex)
            {
                TempData["Error"] = "Error updating status: " + ex.Message;
            }

            return RedirectToPage();
        }

        // ── DELETE RECORD ────────────────────────────────────────────────────
        public IActionResult OnPostDeleteRecord(int id)
        {
            if (!IsLoggedIn()) return RedirectToPage("/Login");
            try
            {
                using var db = new MySqlConnection(_connectionString);
                db.Execute("DELETE FROM employee_payroll WHERE id = @Id", new { Id = id });
                try { db.Execute("DELETE FROM payroll WHERE id = @Id", new { Id = id }); } catch { }

                TempData["Success"] = "Payroll record deleted successfully.";
            }
            catch (Exception ex)
            {
                TempData["Error"] = "Error deleting record: " + ex.Message;
            }

            return RedirectToPage();
        }

        // ── HELPERS ──────────────────────────────────────────────────────────
        private void ResolveMahberat()
        {
            var userId   = HttpContext.Session.GetInt32("UserId") ?? 0;
            var userName = HttpContext.Session.GetString("UserName") ?? "";
            try
            {
                using var db = new MySqlConnection(_connectionString);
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
                MahberatName = (string)(row?.name ?? "Woreda Mahaber");
            }
            catch { }
        }

        private void LoadEmployeesList()
        {
            try
            {
                using var db = new MySqlConnection(_connectionString);
                EmployeesList = db.Query<dynamic>(@"
                    SELECT id,
                           employee_code AS code,
                           CONCAT(first_name, ' ', last_name) AS name,
                           department,
                           position,
                           COALESCE(salary, 0) AS salary,
                           employment_status AS status
                    FROM employees
                    ORDER BY first_name ASC").ToList();
            }
            catch
            {
                EmployeesList = new List<dynamic>();
            }
        }

        private void LoadPayrollRecords()
        {
            try
            {
                using var db = new MySqlConnection(_connectionString);
                var records = db.Query<dynamic>(@"
                    SELECT p.id,
                           p.employee_id      AS employeeId,
                           COALESCE(CONCAT(e.first_name, ' ', e.last_name), 'Staff Member') AS employeeName,
                           COALESCE(e.employee_code, CONCAT('EMP-', LPAD(p.employee_id, 4, '0'))) AS employeeCode,
                           COALESCE(e.department, 'Operations') AS department,
                           COALESCE(e.position, 'Staff') AS position,
                           COALESCE(p.basic_salary, e.salary, 0) AS basicSalary,
                           COALESCE(p.allowances, 0) AS allowances,
                           COALESCE(p.overtime_pay, 0) AS overtimePay,
                           COALESCE(p.bonuses, 0) AS bonuses,
                           COALESCE(p.deductions, 0) AS deductions,
                           COALESCE(p.tax, 0) AS tax,
                           COALESCE(p.net_salary, (COALESCE(p.basic_salary, e.salary, 0) + COALESCE(p.allowances, 0) - COALESCE(p.deductions, 0) - COALESCE(p.tax, 0))) AS netSalary,
                           p.month,
                           p.year,
                           COALESCE(p.status, 'Pending') AS status,
                           p.paid_at          AS paidAt,
                           p.created_at       AS createdAt,
                           e.bank_account     AS bankAccount,
                           e.bank_name        AS bankName,
                           e.phone_number     AS phone
                    FROM employee_payroll p
                    LEFT JOIN employees e ON e.id = p.employee_id
                    ORDER BY p.year DESC, p.created_at DESC").ToList();

                // Apply in-memory filtering if specified
                var query = records.AsEnumerable();

                if (!string.IsNullOrEmpty(FilterMonth) && FilterMonth != "All")
                {
                    query = query.Where(r => string.Equals((string?)r.month, FilterMonth, StringComparison.OrdinalIgnoreCase));
                }
                if (FilterYear.HasValue && FilterYear > 0)
                {
                    query = query.Where(r => (int)r.year == FilterYear.Value);
                }
                if (!string.IsNullOrEmpty(FilterStatus) && FilterStatus != "All")
                {
                    query = query.Where(r => string.Equals((string?)r.status, FilterStatus, StringComparison.OrdinalIgnoreCase));
                }

                PayrollRecords = query.ToList();

                // KPI calculations
                TotalEmployees   = records.Select(r => (int)r.employeeId).Distinct().Count();
                TotalPayroll     = records.Sum(r => (decimal)r.netSalary);
                TotalBasicSalary = records.Sum(r => (decimal)r.basicSalary);
                TotalDeductions  = records.Sum(r => (decimal)r.deductions + (decimal)r.tax);
                PaidCount        = records.Count(r => string.Equals((string?)r.status, "Paid", StringComparison.OrdinalIgnoreCase));
                PendingCount     = records.Count(r => !string.Equals((string?)r.status, "Paid", StringComparison.OrdinalIgnoreCase));
            }
            catch (Exception ex)
            {
                ErrorMessage = "Could not load payroll records: " + ex.Message;
                PayrollRecords = new List<dynamic>();
            }
        }
    }
}
