using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using MySqlConnector;
using Dapper;
using CleaningManagmentSystem.Models;

namespace CleaningManagmentSystem.Pages.Dashboard.HR
{
    public class SubCitySummary
    {
        public string SubCityName    { get; set; } = "";
        public string SubCityCode    { get; set; } = "";
        public int    TotalEmployees { get; set; }
        public int    ActiveEmployees{ get; set; }
        public int    PresentToday   { get; set; }
        public int    PendingLeaves  { get; set; }
    }

    public class IndexModel : PageModel
    {
        private readonly string _cs;

        public IndexModel(IConfiguration cfg)
            => _cs = cfg.GetConnectionString("DefaultConnection") ?? "";

        // ── Role & Scope ──────────────────────────────────────────────────────
        public string UserRole           { get; set; } = "";
        public bool   IsCityWide         { get; set; }
        public int    SessionSubCityId   { get; set; }
        public string SessionSubCityName { get; set; } = "";
        public string SelectedSubCity    { get; set; } = "";
        public List<dynamic> SubCities   { get; set; } = new();

        // ── KPI counts ───────────────────────────────────────────────────────
        public int     TotalEmployees    { get; set; }
        public int     ActiveEmployees   { get; set; }
        public int     PendingLeaves     { get; set; }
        public int     PresentToday      { get; set; }
        public int     AbsentToday       { get; set; }
        public int     HighPerformers    { get; set; }
        public decimal TotalNetPayroll   { get; set; }
        public int     PromoRecommended  { get; set; }

        // ── Recent activity & breakdowns ──────────────────────────────────────
        public List<dynamic>        RecentEmployees   { get; set; } = new();
        public List<dynamic>        PendingLeaveList  { get; set; } = new();
        public List<SubCitySummary> SubCityBreakdowns { get; set; } = new();

        private bool IsAuthorized()
        {
            var role = (HttpContext.Session.GetString("UserRole") ?? "").ToLower();
            return RoleHelper.IsHRRole(role) || role is "manager";
        }

        public IActionResult OnGet([FromQuery] string? subcity = null)
        {
            if (!IsAuthorized()) return RedirectToPage("/Login");

            UserRole           = (HttpContext.Session.GetString("UserRole") ?? "").ToLower();
            SessionSubCityId   = HttpContext.Session.GetInt32("SubCityId") ?? 0;
            SessionSubCityName = HttpContext.Session.GetString("SubCityName") ?? "";
            IsCityWide         = RoleHelper.IsCityWideScope(UserRole, SessionSubCityId);

            if (!IsCityWide)
            {
                SelectedSubCity = SessionSubCityName;
            }
            else
            {
                SelectedSubCity = subcity ?? "";
            }

            using var db = new MySqlConnection(_cs);

            // Load sub-cities list for city-wide filters
            if (IsCityWide)
            {
                try
                {
                    SubCities = db.Query<dynamic>(
                        "SELECT id, name, code FROM sub_cities WHERE is_active=1 ORDER BY name").ToList();
                }
                catch { }
            }

            // Build dynamic employee scoping WHERE clause
            var empWhere = "1=1";
            var p = new DynamicParameters();

            if (!IsCityWide)
            {
                empWhere += " AND (employees.subcity = @scName OR employees.user_id IN (SELECT u.id FROM users u WHERE u.sub_city_id = @scId))";
                p.Add("scName", SessionSubCityName);
                p.Add("scId", SessionSubCityId);
            }
            else if (UserRole == "cityhr")
            {
                // City HR sees only city-level employees (no sub-city assignment)
                empWhere += @" AND (employees.user_id IN (SELECT u.id FROM users u WHERE u.sub_city_id IS NULL OR u.sub_city_id = 0)
                              OR (employees.user_id IS NULL AND (employees.subcity IS NULL OR employees.subcity = '' OR employees.subcity = 'City-Wide')))";
            }
            else if (!string.IsNullOrEmpty(SelectedSubCity))
            {
                empWhere += " AND (employees.subcity = @filterSc OR employees.user_id IN (SELECT u.id FROM users u JOIN sub_cities sc ON sc.id = u.sub_city_id WHERE sc.name = @filterSc OR sc.code = @filterSc))";
                p.Add("filterSc", SelectedSubCity);
            }

            TotalEmployees  = db.QueryFirstOrDefault<int>($"SELECT COUNT(*) FROM employees WHERE {empWhere}", p);
            ActiveEmployees = db.QueryFirstOrDefault<int>($"SELECT COUNT(*) FROM employees WHERE employment_status='Active' AND {empWhere}", p);

            PendingLeaves   = db.QueryFirstOrDefault<int>($@"
                SELECT COUNT(*) 
                FROM employee_leaves l 
                JOIN employees ON employees.id = l.employee_id 
                WHERE l.approval_status = 'Pending' AND {empWhere}", p);

            var today = DateTime.Today.ToString("yyyy-MM-dd");
            p.Add("d", today);

            PresentToday = db.QueryFirstOrDefault<int>($@"
                SELECT COUNT(*) 
                FROM employee_attendance a 
                JOIN employees ON employees.id = a.employee_id 
                WHERE a.date = @d AND a.attendance_status = 'Present' AND {empWhere}", p);

            AbsentToday = db.QueryFirstOrDefault<int>($@"
                SELECT COUNT(*) 
                FROM employee_attendance a 
                JOIN employees ON employees.id = a.employee_id 
                WHERE a.date = @d AND a.attendance_status = 'Absent' AND {empWhere}", p);

            // Current month payroll total
            var m = DateTime.Now.ToString("MMMM");
            var y = DateTime.Now.Year;
            p.Add("m", m);
            p.Add("y", y);

            TotalNetPayroll = db.QueryFirstOrDefault<decimal>($@"
                SELECT COALESCE(SUM(pr.net_salary),0) 
                FROM employee_payroll pr 
                JOIN employees ON employees.id = pr.employee_id 
                WHERE pr.month = @m AND pr.year = @y AND {empWhere}", p);

            HighPerformers = db.QueryFirstOrDefault<int>($@"
                SELECT COUNT(*) 
                FROM employee_performance_reviews r 
                JOIN employees ON employees.id = r.employee_id 
                WHERE r.final_rating >= 4 AND {empWhere}", p);

            PromoRecommended = db.QueryFirstOrDefault<int>($@"
                SELECT COUNT(*) 
                FROM employee_performance_reviews r 
                JOIN employees ON employees.id = r.employee_id 
                WHERE r.promotion_recommendation = 'Yes' AND {empWhere}", p);

            // Recent 5 employees
            RecentEmployees = db.Query<dynamic>($@"
                SELECT employees.id, employees.first_name, employees.last_name, employees.department, 
                       employees.position, employees.employment_status, employees.hire_date, employees.subcity
                FROM employees 
                WHERE {empWhere} 
                ORDER BY employees.created_at DESC LIMIT 5", p).ToList();

            // Top 5 pending leave requests
            PendingLeaveList = db.Query<dynamic>($@"
                SELECT l.id, CONCAT(employees.first_name,' ',employees.last_name) AS employee_name,
                       employees.department, employees.subcity, l.leave_type, l.start_date, l.end_date, l.number_of_days
                FROM employee_leaves l
                JOIN employees ON employees.id = l.employee_id
                WHERE l.approval_status = 'Pending' AND {empWhere}
                ORDER BY l.created_at ASC LIMIT 5", p).ToList();

            // City-wide Sub-City Breakdown
            if (IsCityWide && string.IsNullOrEmpty(SelectedSubCity))
            {
                try
                {
                    SubCityBreakdowns = db.Query<SubCitySummary>(@"
                        SELECT sc.name AS SubCityName, sc.code AS SubCityCode,
                               COUNT(DISTINCT e.id) AS TotalEmployees,
                               SUM(CASE WHEN e.employment_status = 'Active' THEN 1 ELSE 0 END) AS ActiveEmployees,
                               (SELECT COUNT(*) FROM employee_attendance a 
                                JOIN employees ea ON ea.id = a.employee_id 
                                WHERE (ea.subcity = sc.name OR ea.user_id IN (SELECT u.id FROM users u WHERE u.sub_city_id = sc.id))
                                  AND a.date = @d AND a.attendance_status = 'Present') AS PresentToday,
                               (SELECT COUNT(*) FROM employee_leaves el 
                                JOIN employees el_e ON el_e.id = el.employee_id 
                                WHERE (el_e.subcity = sc.name OR el_e.user_id IN (SELECT u.id FROM users u WHERE u.sub_city_id = sc.id))
                                  AND el.approval_status = 'Pending') AS PendingLeaves
                        FROM sub_cities sc
                        LEFT JOIN users u ON u.sub_city_id = sc.id
                        LEFT JOIN employees e ON (e.subcity = sc.name OR e.user_id = u.id)
                        WHERE sc.is_active = 1
                        GROUP BY sc.id, sc.name, sc.code
                        ORDER BY sc.name ASC", new { d = today }).ToList();
                }
                catch { }
            }

            return Page();
        }
    }
}
