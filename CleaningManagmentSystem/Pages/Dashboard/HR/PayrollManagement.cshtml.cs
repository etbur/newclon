using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using MySqlConnector;
using Dapper;
using CleaningManagmentSystem.Models;

namespace CleaningManagmentSystem.Pages.Dashboard.HR
{
    public class PayrollRecord
    {
        public int      Id           { get; set; }
        public int      EmployeeId   { get; set; }
        public string   EmployeeName { get; set; } = "";
        public string   Department   { get; set; } = "";
        public string   Subcity      { get; set; } = "";
        public string   Month        { get; set; } = "";
        public int      Year         { get; set; }
        public decimal  BasicSalary  { get; set; }
        public decimal  Allowances   { get; set; }
        public decimal  OvertimePay  { get; set; }
        public decimal  Bonuses      { get; set; }
        public decimal  Deductions   { get; set; }
        public decimal  Tax          { get; set; }
        public decimal  NetSalary    { get; set; }
        public string   Status       { get; set; } = "Pending";
        public DateTime CreatedAt    { get; set; }
    }

    public class PayrollManagementModel : PageModel
    {
        private readonly string _cs;

        public PayrollManagementModel(IConfiguration cfg)
            => _cs = cfg.GetConnectionString("DefaultConnection") ?? "";

        public List<PayrollRecord> Records      { get; set; } = new();
        public List<EmployeeDto>   AllEmployees { get; set; } = new();
        public List<dynamic>       SubCities    { get; set; } = new();
        public string SuccessMessage { get; set; } = "";
        public string ErrorMessage   { get; set; } = "";
        public string MonthFilter    { get; set; } = "";
        public int?   YearFilter     { get; set; }
        public int?   EmpFilter      { get; set; }
        public string SubCityFilter  { get; set; } = "";

        // ── Role & Scope ──────────────────────────────────────────────────────
        public string UserRole           { get; set; } = "";
        public bool   IsCityWide         { get; set; }
        public int    SessionSubCityId   { get; set; }
        public string SessionSubCityName { get; set; } = "";

        private bool IsAuthorized()
        {
            var role = (HttpContext.Session.GetString("UserRole") ?? "").ToLower();
            return RoleHelper.IsHRRole(role) || role is "manager";
        }

        // ── GET ───────────────────────────────────────────────────────────────
        public IActionResult OnGet(string? month, int? year, int? empId, string? subcity)
        {
            if (!IsAuthorized()) return RedirectToPage("/Login");

            UserRole           = (HttpContext.Session.GetString("UserRole") ?? "").ToLower();
            SessionSubCityId   = HttpContext.Session.GetInt32("SubCityId") ?? 0;
            SessionSubCityName = HttpContext.Session.GetString("SubCityName") ?? "";
            IsCityWide         = RoleHelper.IsCityWideScope(UserRole, SessionSubCityId);

            MonthFilter = month ?? DateTime.Now.ToString("MMMM");
            YearFilter  = year  ?? DateTime.Now.Year;
            EmpFilter   = empId;

            if (!IsCityWide)
            {
                SubCityFilter = SessionSubCityName;
            }
            else
            {
                SubCityFilter = subcity ?? "";
            }

            SuccessMessage = TempData["Success"]?.ToString() ?? "";
            ErrorMessage   = TempData["Error"]?.ToString()   ?? "";

            using var db = new MySqlConnection(_cs);
            if (IsCityWide)
            {
                try
                {
                    SubCities = db.Query<dynamic>(
                        "SELECT id, name, code FROM sub_cities WHERE is_active=1 ORDER BY name").ToList();
                }
                catch { }
            }

            LoadData();
            return Page();
        }

        private void LoadData()
        {
            using var db = new MySqlConnection(_cs);

            var empP = new DynamicParameters();
            var empWhere = "employment_status='Active'";

            if (!IsCityWide)
            {
                empWhere += " AND (subcity = @scName OR user_id IN (SELECT u.id FROM users u WHERE u.sub_city_id = @scId))";
                empP.Add("scName", SessionSubCityName);
                empP.Add("scId", SessionSubCityId);
            }
            else if (UserRole == "cityhr")
            {
                empWhere += @" AND (user_id IN (SELECT u.id FROM users u WHERE u.sub_city_id IS NULL OR u.sub_city_id = 0)
                              OR (user_id IS NULL AND (subcity IS NULL OR subcity = '' OR subcity = 'City-Wide')))";
            }
            else if (!string.IsNullOrEmpty(SubCityFilter))
            {
                empWhere += " AND (subcity = @filterSc OR user_id IN (SELECT u.id FROM users u JOIN sub_cities sc ON sc.id = u.sub_city_id WHERE sc.name = @filterSc OR sc.code = @filterSc))";
                empP.Add("filterSc", SubCityFilter);
            }

            AllEmployees = db.Query<EmployeeDto>(
                $"SELECT id, first_name, last_name, department, subcity, salary FROM employees WHERE {empWhere} ORDER BY first_name", empP)
                .ToList();

            var conditions = new List<string> { "1=1" };
            var p = new DynamicParameters();

            if (!string.IsNullOrEmpty(MonthFilter))
            {
                conditions.Add("p.month = @m");
                p.Add("m", MonthFilter);
            }

            if (YearFilter.HasValue && YearFilter.Value > 0)
            {
                conditions.Add("p.year = @y");
                p.Add("y", YearFilter.Value);
            }

            if (EmpFilter.HasValue && EmpFilter.Value > 0)
            {
                conditions.Add("p.employee_id = @eid");
                p.Add("eid", EmpFilter.Value);
            }

            if (!IsCityWide)
            {
                conditions.Add("(e.subcity = @scName OR e.user_id IN (SELECT u.id FROM users u WHERE u.sub_city_id = @scId))");
                p.Add("scName", SessionSubCityName);
                p.Add("scId", SessionSubCityId);
            }
            else if (UserRole == "cityhr")
            {
                conditions.Add(@"(e.user_id IN (SELECT u.id FROM users u WHERE u.sub_city_id IS NULL OR u.sub_city_id = 0)
                                OR (e.user_id IS NULL AND (e.subcity IS NULL OR e.subcity = '' OR e.subcity = 'City-Wide')))");
            }
            else if (!string.IsNullOrEmpty(SubCityFilter))
            {
                conditions.Add("(e.subcity = @filterSc OR e.user_id IN (SELECT u.id FROM users u JOIN sub_cities sc ON sc.id = u.sub_city_id WHERE sc.name = @filterSc OR sc.code = @filterSc))");
                p.Add("filterSc", SubCityFilter);
            }

            var sql = $@"SELECT p.*,
                               CONCAT(e.first_name,' ',e.last_name) AS employee_name,
                               e.department,
                               e.subcity
                        FROM employee_payroll p
                        JOIN employees e ON e.id = p.employee_id
                        WHERE {string.Join(" AND ", conditions)}
                        ORDER BY p.year DESC, FIELD(p.month,
                            'January','February','March','April','May','June',
                            'July','August','September','October','November','December'), e.first_name";

            Records = db.Query<PayrollRecord>(sql, p).ToList();
        }

        // ── ADD ───────────────────────────────────────────────────────────────
        public IActionResult OnPostAdd(
            int EmployeeId, string Month, int Year,
            decimal BasicSalary, decimal Allowances, decimal OvertimePay,
            decimal Bonuses, decimal Deductions, decimal Tax, decimal NetSalary)
        {
            if (!IsAuthorized()) return RedirectToPage("/Login");

            try
            {
                using var db = new MySqlConnection(_cs);

                var exists = db.QueryFirstOrDefault<int>(
                    "SELECT COUNT(*) FROM employee_payroll WHERE employee_id=@Eid AND month=@M AND year=@Y",
                    new { Eid = EmployeeId, M = Month, Y = Year });

                if (exists > 0)
                {
                    TempData["Error"] = $"Payroll for this employee already exists for {Month} {Year}. Delete it first to re-process.";
                    return RedirectToPage();
                }

                var net = BasicSalary + Allowances + OvertimePay + Bonuses - Deductions - Tax;

                db.Execute(@"INSERT INTO employee_payroll
                    (employee_id, month, year, basic_salary, allowances, overtime_pay, bonuses, deductions, tax, net_salary, status, created_at)
                    VALUES (@Eid, @M, @Y, @Bs, @Al, @Ov, @Bn, @De, @Tx, @Net, 'Pending', NOW())",
                    new
                    {
                        Eid = EmployeeId, M = Month, Y = Year,
                        Bs = BasicSalary, Al = Allowances, Ov = OvertimePay,
                        Bn = Bonuses, De = Deductions, Tx = Tax, Net = net
                    });

                var empName = db.QueryFirstOrDefault<string>(
                    "SELECT CONCAT(first_name,' ',last_name) FROM employees WHERE id=@Id", new { Id = EmployeeId });

                TempData["Success"] = $"Payroll for {empName} — {Month} {Year} saved. Net: {net:N0} ETB.";
            }
            catch (Exception ex)
            {
                TempData["Error"] = $"Error: {ex.Message}";
            }
            return RedirectToPage();
        }

        // ── AUTO-GENERATE PAYROLL ─────────────────────────────────────────────
        public IActionResult OnPostAutoGenerate(string Month, int Year, decimal AllowancePct, decimal TaxPct)
        {
            if (!IsAuthorized()) return RedirectToPage("/Login");

            var userRole   = (HttpContext.Session.GetString("UserRole") ?? "").ToLower();
            var scId       = HttpContext.Session.GetInt32("SubCityId") ?? 0;
            var scName     = HttpContext.Session.GetString("SubCityName") ?? "";
            var isCityWide = RoleHelper.IsCityWideScope(userRole, scId);

            try
            {
                using var db = new MySqlConnection(_cs);
                var empWhere = "employment_status='Active'";
                var empP = new DynamicParameters();

                if (!isCityWide)
                {
                    empWhere += " AND (subcity = @scName OR user_id IN (SELECT u.id FROM users u WHERE u.sub_city_id = @scId))";
                    empP.Add("scName", scName);
                    empP.Add("scId", scId);
                }

                var employees = db.Query<EmployeeDto>(
                    $"SELECT id, first_name, last_name, department, salary FROM employees WHERE {empWhere}", empP)
                    .ToList();

                int created = 0, skipped = 0;
                foreach (var e in employees)
                {
                    var exists = db.ExecuteScalar<int>(
                        "SELECT COUNT(*) FROM employee_payroll WHERE employee_id=@Eid AND month=@M AND year=@Y",
                        new { Eid = e.Id, M = Month, Y = Year });
                    if (exists > 0) { skipped++; continue; }

                    decimal basic  = e.salary;
                    decimal allow  = Math.Round(basic * AllowancePct / 100, 2);
                    decimal tax    = Math.Round(basic * TaxPct    / 100, 2);
                    decimal net    = basic + allow - tax;

                    db.Execute(@"INSERT INTO employee_payroll
                        (employee_id, month, year, basic_salary, allowances, overtime_pay, bonuses, deductions, tax, net_salary, status, created_at)
                        VALUES (@Eid, @M, @Y, @Bs, @Al, 0, 0, 0, @Tx, @Net, 'Pending', NOW())",
                        new { Eid = e.Id, M = Month, Y = Year, Bs = basic, Al = allow, Tx = tax, Net = net });
                    created++;
                }

                TempData["Success"] = $"Auto-generated payroll for {Month} {Year}: {created} created, {skipped} already existed.";
            }
            catch (Exception ex) { TempData["Error"] = $"Error: {ex.Message}"; }
            return RedirectToPage(new { month = Month, year = Year });
        }

        // ── MARK AS PAID ──────────────────────────────────────────────────────
        public IActionResult OnPostMarkPaid(int id)
        {
            if (!IsAuthorized()) return RedirectToPage("/Login");

            var userRole   = (HttpContext.Session.GetString("UserRole") ?? "").ToLower();
            var scId       = HttpContext.Session.GetInt32("SubCityId") ?? 0;
            var scName     = HttpContext.Session.GetString("SubCityName") ?? "";
            var isCityWide = RoleHelper.IsCityWideScope(userRole, scId);

            using var db = new MySqlConnection(_cs);

            if (!isCityWide)
            {
                var isOwn = db.QueryFirstOrDefault<int>(@"
                    SELECT COUNT(*) FROM employee_payroll p 
                    JOIN employees e ON e.id = p.employee_id 
                    WHERE p.id=@id AND (e.subcity=@scName OR e.user_id IN (SELECT u.id FROM users u WHERE u.sub_city_id=@scId))",
                    new { id, scName, scId });

                if (isOwn == 0)
                {
                    TempData["Error"] = "Unauthorized: You cannot modify payroll records outside your sub-city.";
                    return RedirectToPage();
                }
            }

            db.Execute("UPDATE employee_payroll SET status='Paid' WHERE id=@Id", new { Id = id });
            TempData["Success"] = "Payroll marked as Paid.";
            return RedirectToPage();
        }

        // ── DELETE ────────────────────────────────────────────────────────────
        public IActionResult OnPostDelete(int id)
        {
            if (!IsAuthorized()) return RedirectToPage("/Login");

            var userRole   = (HttpContext.Session.GetString("UserRole") ?? "").ToLower();
            var scId       = HttpContext.Session.GetInt32("SubCityId") ?? 0;
            var scName     = HttpContext.Session.GetString("SubCityName") ?? "";
            var isCityWide = RoleHelper.IsCityWideScope(userRole, scId);

            using var db = new MySqlConnection(_cs);

            if (!isCityWide)
            {
                var isOwn = db.QueryFirstOrDefault<int>(@"
                    SELECT COUNT(*) FROM employee_payroll p 
                    JOIN employees e ON e.id = p.employee_id 
                    WHERE p.id=@id AND (e.subcity=@scName OR e.user_id IN (SELECT u.id FROM users u WHERE u.sub_city_id=@scId))",
                    new { id, scName, scId });

                if (isOwn == 0)
                {
                    TempData["Error"] = "Unauthorized: You cannot delete payroll records outside your sub-city.";
                    return RedirectToPage();
                }
            }

            db.Execute("DELETE FROM employee_payroll WHERE id=@Id", new { Id = id });
            TempData["Success"] = "Payroll record deleted.";
            return RedirectToPage();
        }
    }
}
