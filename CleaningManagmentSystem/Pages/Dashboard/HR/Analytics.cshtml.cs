using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using MySqlConnector;
using Dapper;
using CleaningManagmentSystem.Models;

namespace CleaningManagmentSystem.Pages.Dashboard.HR
{
    public class HrAnalyticsDept
    {
        public string Dept       { get; set; } = "";
        public int    Total      { get; set; }
        public int    Active     { get; set; }
        public int    Inactive   { get; set; }
        public decimal AvgSalary { get; set; }
    }

    public class HrMonthlyPayroll
    {
        public string  Month     { get; set; } = "";
        public int     Year      { get; set; }
        public decimal TotalNet  { get; set; }
        public int     Count     { get; set; }
    }

    public class AnalyticsModel : PageModel
    {
        private readonly string _cs;
        public AnalyticsModel(IConfiguration cfg) => _cs = cfg.GetConnectionString("DefaultConnection") ?? "";

        public string UserRole           { get; set; } = "";
        public bool   IsCityWide         { get; set; }
        public int    SessionSubCityId   { get; set; }
        public string SessionSubCityName { get; set; } = "";

        // Workforce
        public int     TotalEmployees   { get; set; }
        public int     ActiveEmployees  { get; set; }
        public int     InactiveEmployees{ get; set; }
        public int     MaleCount        { get; set; }
        public int     FemaleCount      { get; set; }
        public decimal TotalPayroll     { get; set; }
        public decimal AvgSalary        { get; set; }

        // HR activity
        public int PendingLeaves    { get; set; }
        public int ApprovedLeaves   { get; set; }
        public int PresentToday     { get; set; }
        public int AbsentToday      { get; set; }
        public int TotalWarnings    { get; set; }
        public int ActiveTrainings  { get; set; }

        // Breakdowns
        public List<HrAnalyticsDept>  DeptBreakdown    { get; set; } = new();
        public List<HrMonthlyPayroll> MonthlyPayroll   { get; set; } = new();
        public List<dynamic>          SubCityBreakdown { get; set; } = new();
        public List<dynamic>          LeaveTypeSummary { get; set; } = new();
        public List<dynamic>          TopEarners       { get; set; } = new();

        private bool IsAuthorized() =>
            RoleHelper.IsHRRole(HttpContext.Session.GetString("UserRole") ?? "");

        public IActionResult OnGet()
        {
            if (!IsAuthorized()) return RedirectToPage("/Login");
            UserRole           = (HttpContext.Session.GetString("UserRole") ?? "").ToLower();
            SessionSubCityId   = HttpContext.Session.GetInt32("SubCityId") ?? 0;
            SessionSubCityName = HttpContext.Session.GetString("SubCityName") ?? "";
            IsCityWide         = RoleHelper.IsCityWideScope(UserRole, SessionSubCityId);

            using var db = new MySqlConnection(_cs);
            var p = new DynamicParameters();
            var empWhere = BuildEmpScope(p);
            var today = DateTime.Today.ToString("yyyy-MM-dd");

            TotalEmployees    = db.ExecuteScalar<int>($"SELECT COUNT(*) FROM employees e WHERE {empWhere}", p);
            ActiveEmployees   = db.ExecuteScalar<int>($"SELECT COUNT(*) FROM employees e WHERE e.employment_status='Active' AND {empWhere}", p);
            InactiveEmployees = TotalEmployees - ActiveEmployees;
            MaleCount         = db.ExecuteScalar<int>($"SELECT COUNT(*) FROM employees e WHERE e.gender='Male' AND {empWhere}", p);
            FemaleCount       = db.ExecuteScalar<int>($"SELECT COUNT(*) FROM employees e WHERE e.gender='Female' AND {empWhere}", p);
            TotalPayroll      = db.ExecuteScalar<decimal>($"SELECT COALESCE(SUM(e.salary),0) FROM employees e WHERE e.employment_status='Active' AND {empWhere}", p);
            AvgSalary         = ActiveEmployees > 0 ? TotalPayroll / ActiveEmployees : 0;

            p.Add("td", today);
            PresentToday   = db.ExecuteScalar<int>($@"SELECT COUNT(*) FROM employee_attendance a JOIN employees e ON e.id=a.employee_id WHERE a.date=@td AND a.attendance_status='Present' AND {empWhere}", p);
            AbsentToday    = db.ExecuteScalar<int>($@"SELECT COUNT(*) FROM employee_attendance a JOIN employees e ON e.id=a.employee_id WHERE a.date=@td AND a.attendance_status='Absent' AND {empWhere}", p);
            PendingLeaves  = db.ExecuteScalar<int>($@"SELECT COUNT(*) FROM employee_leaves l JOIN employees e ON e.id=l.employee_id WHERE l.approval_status='Pending' AND {empWhere}", p);
            ApprovedLeaves = db.ExecuteScalar<int>($@"SELECT COUNT(*) FROM employee_leaves l JOIN employees e ON e.id=l.employee_id WHERE l.approval_status='Approved' AND {empWhere}", p);
            TotalWarnings  = db.ExecuteScalar<int>($@"SELECT COUNT(*) FROM employee_disciplinary d JOIN employees e ON e.id=d.employee_id WHERE d.incident_type='warning' AND {empWhere}", p);
            ActiveTrainings= db.ExecuteScalar<int>($@"SELECT COUNT(*) FROM employee_trainings t JOIN employees e ON e.id=t.employee_id WHERE t.status IN ('pending','in_progress') AND {empWhere}", p);

            DeptBreakdown = db.Query<HrAnalyticsDept>($@"
                SELECT e.department AS Dept,
                       COUNT(*) AS Total,
                       SUM(CASE WHEN e.employment_status='Active' THEN 1 ELSE 0 END) AS Active,
                       SUM(CASE WHEN e.employment_status!='Active' THEN 1 ELSE 0 END) AS Inactive,
                       ROUND(AVG(e.salary),0) AS AvgSalary
                FROM employees e WHERE {empWhere}
                GROUP BY e.department ORDER BY Total DESC LIMIT 10", p).ToList();

            if (IsCityWide)
            {
                SubCityBreakdown = db.Query<dynamic>(@"
                    SELECT sc.name AS SubCityName,
                           COUNT(DISTINCT u.id) AS TotalUsers,
                           COUNT(DISTINCT e.id) AS TotalEmployees
                    FROM sub_cities sc
                    LEFT JOIN users u ON u.sub_city_id = sc.id
                    LEFT JOIN employees e ON e.user_id = u.id
                    WHERE sc.is_active=1
                    GROUP BY sc.id, sc.name ORDER BY sc.name").ToList();
            }

            LeaveTypeSummary = db.Query<dynamic>($@"
                SELECT leave_type AS LeaveType,
                       COUNT(*) AS Total,
                       SUM(number_of_days) AS TotalDays
                FROM employee_leaves l
                JOIN employees e ON e.id=l.employee_id
                WHERE {empWhere}
                GROUP BY leave_type ORDER BY Total DESC", p).ToList();

            MonthlyPayroll = db.Query<HrMonthlyPayroll>(@"
                SELECT month AS Month, year AS Year,
                       ROUND(SUM(net_salary),0) AS TotalNet, COUNT(*) AS Count
                FROM employee_payroll
                WHERE year = YEAR(NOW())
                GROUP BY month, year ORDER BY year, FIELD(month,
                    'January','February','March','April','May','June',
                    'July','August','September','October','November','December')").ToList();

            TopEarners = db.Query<dynamic>($@"
                SELECT CONCAT(e.first_name,' ',e.last_name) AS Name, e.department AS Dept,
                       e.salary AS Salary, e.employment_status AS Status
                FROM employees e WHERE {empWhere}
                ORDER BY e.salary DESC LIMIT 10", p).ToList();

            return Page();
        }

        private string BuildEmpScope(DynamicParameters p)
        {
            if (!IsCityWide)
            {
                p.Add("scName", SessionSubCityName);
                p.Add("scId",   SessionSubCityId);
                return "(e.subcity=@scName OR e.user_id IN (SELECT id FROM users WHERE sub_city_id=@scId))";
            }
            if (UserRole == "cityhr")
                return "(e.user_id IN (SELECT id FROM users WHERE sub_city_id IS NULL OR sub_city_id=0) OR (e.user_id IS NULL AND (e.subcity IS NULL OR e.subcity='' OR e.subcity='City-Wide')))";
            return "1=1";
        }
    }
}
