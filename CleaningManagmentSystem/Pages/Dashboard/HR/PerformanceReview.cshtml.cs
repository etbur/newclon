using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using MySqlConnector;
using Dapper;
using CleaningManagmentSystem.Models;

namespace CleaningManagmentSystem.Pages.Dashboard.HR
{
    public class PerformanceReviewRecord
    {
        public int      Id                     { get; set; }
        public int      EmployeeId             { get; set; }
        public string   EmployeeName           { get; set; } = "";
        public string   Department             { get; set; } = "";
        public string   SubCity                { get; set; } = "";
        public string   ReviewPeriod           { get; set; } = "";
        public decimal  KpiScore               { get; set; }
        public int      FinalRating            { get; set; }
        public decimal  GoalsAchieved          { get; set; }
        public string   PromotionRecommendation{ get; set; } = "No";
        public string   ManagerComments        { get; set; } = "";
        public string   ReviewerName           { get; set; } = "";
        public DateTime CreatedAt              { get; set; }
    }

    public class PerformanceReviewModel : PageModel
    {
        private readonly string _cs;

        public PerformanceReviewModel(IConfiguration cfg)
            => _cs = cfg.GetConnectionString("DefaultConnection") ?? "";

        public List<PerformanceReviewRecord> Reviews     { get; set; } = new();
        public List<EmployeeDto>             AllEmployees{ get; set; } = new();
        public string SuccessMessage { get; set; } = "";
        public string ErrorMessage   { get; set; } = "";
        public string PeriodFilter   { get; set; } = "";
        public int?   EmpFilter      { get; set; }

        public string UserRole           { get; set; } = "";
        public bool   IsCityWide         { get; set; } = false;
        public int    SessionSubCityId   { get; set; } = 0;
        public string SessionSubCityName { get; set; } = "";
        public string SubCityFilter      { get; set; } = "";
        public List<string> SubCities    { get; set; } = new();

        private bool IsAuthorized()
        {
            var role = (HttpContext.Session.GetString("UserRole") ?? "").ToLower();
            return role is "hr" or "cityhr" or "agency_hr" or "superadmin" or "manager" or "devadmin";
        }

        // ── GET ───────────────────────────────────────────────────────────────
        public IActionResult OnGet(string? period, int? empId, string? subCity)
        {
            if (!IsAuthorized()) return RedirectToPage("/Login");

            UserRole           = (HttpContext.Session.GetString("UserRole") ?? "").ToLower();
            SessionSubCityId   = HttpContext.Session.GetInt32("SubCityId") ?? 0;
            SessionSubCityName = HttpContext.Session.GetString("SubCityName") ?? "";
            IsCityWide         = RoleHelper.IsCityWideScope(UserRole, SessionSubCityId);

            PeriodFilter  = period ?? "";
            EmpFilter     = empId;
            SubCityFilter = IsCityWide ? (subCity ?? "") : SessionSubCityName;

            SuccessMessage = TempData["Success"]?.ToString() ?? "";
            ErrorMessage   = TempData["Error"]?.ToString()   ?? "";

            LoadData();
            return Page();
        }

        private void LoadData()
        {
            using var db = new MySqlConnection(_cs);

            SubCities = db.Query<string>("SELECT name FROM sub_cities ORDER BY name").ToList();

            // Load eligible active employees
            if (!IsCityWide && !string.IsNullOrEmpty(SessionSubCityName))
            {
                AllEmployees = db.Query<EmployeeDto>(
                    @"SELECT id, first_name, last_name, department, subcity 
                      FROM employees 
                      WHERE employment_status='Active' 
                        AND (subcity = @scName OR user_id IN (SELECT u.id FROM users u WHERE u.sub_city_id = @scId))
                      ORDER BY first_name",
                    new { scName = SessionSubCityName, scId = SessionSubCityId })
                    .ToList();
            }
            else if (!string.IsNullOrEmpty(SubCityFilter))
            {
                AllEmployees = db.Query<EmployeeDto>(
                    @"SELECT id, first_name, last_name, department, subcity 
                      FROM employees 
                      WHERE employment_status='Active' 
                        AND (subcity = @filterSc OR user_id IN (SELECT u.id FROM users u JOIN sub_cities sc ON sc.id = u.sub_city_id WHERE sc.name = @filterSc OR sc.code = @filterSc))
                      ORDER BY first_name",
                    new { filterSc = SubCityFilter })
                    .ToList();
            }
            else
            {
                AllEmployees = db.Query<EmployeeDto>(
                    "SELECT id, first_name, last_name, department, subcity FROM employees WHERE employment_status='Active' ORDER BY first_name")
                    .ToList();
            }

            var sql = @"SELECT pr.id,
                               pr.employee_id       AS EmployeeId,
                               pr.review_period     AS ReviewPeriod,
                               pr.kpi_score         AS KpiScore,
                               pr.final_rating      AS FinalRating,
                               pr.goals_achieved    AS GoalsAchieved,
                               pr.promotion_recommendation AS PromotionRecommendation,
                               pr.manager_comments  AS ManagerComments,
                               pr.created_at        AS CreatedAt,
                               CONCAT(e.first_name,' ',e.last_name)   AS EmployeeName,
                               e.department                           AS Department,
                               COALESCE(NULLIF(e.subcity,''), (SELECT sc.name FROM users u JOIN sub_cities sc ON sc.id = u.sub_city_id WHERE u.id = e.user_id), '') AS SubCity,
                               COALESCE(CONCAT(rv.first_name,' ',rv.last_name),'') AS ReviewerName
                        FROM employee_performance_reviews pr
                        JOIN employees e  ON e.id  = pr.employee_id
                        LEFT JOIN employees rv ON rv.id = pr.reviewed_by
                        WHERE (@p='' OR pr.review_period LIKE @plike)
                          AND (@eid IS NULL OR pr.employee_id=@eid)";

            if (!IsCityWide && !string.IsNullOrEmpty(SessionSubCityName))
            {
                sql += " AND (e.subcity = @scName OR e.user_id IN (SELECT u.id FROM users u WHERE u.sub_city_id = @scId))";
            }
            else if (!string.IsNullOrEmpty(SubCityFilter))
            {
                sql += " AND (e.subcity = @filterSc OR e.user_id IN (SELECT u.id FROM users u JOIN sub_cities sc ON sc.id = u.sub_city_id WHERE sc.name = @filterSc OR sc.code = @filterSc))";
            }

            sql += " ORDER BY pr.created_at DESC";

            Reviews = db.Query<PerformanceReviewRecord>(sql,
                new { 
                    p = PeriodFilter, 
                    plike = $"%{PeriodFilter}%", 
                    eid = EmpFilter,
                    scName = SessionSubCityName,
                    scId = SessionSubCityId,
                    filterSc = SubCityFilter
                })
                .ToList();
        }

        // ── ADD ───────────────────────────────────────────────────────────────
        public IActionResult OnPostAdd(int EmployeeId, string ReviewPeriod,
            decimal KpiScore, int FinalRating, decimal GoalsAchieved,
            string PromotionRecommendation, string ManagerComments)
        {
            if (!IsAuthorized()) return RedirectToPage("/Login");

            var role = (HttpContext.Session.GetString("UserRole") ?? "").ToLower();
            var subCityId = HttpContext.Session.GetInt32("SubCityId") ?? 0;
            var subCityName = HttpContext.Session.GetString("SubCityName") ?? "";
            var isCityWide = RoleHelper.IsCityWideScope(role, subCityId);

            try
            {
                var reviewerId = HttpContext.Session.GetInt32("UserId") ?? 0;
                using var db   = new MySqlConnection(_cs);

                // Scope validation
                if (!isCityWide && !string.IsNullOrEmpty(subCityName))
                {
                    var empSubCity = db.QueryFirstOrDefault<string>(
                        @"SELECT COALESCE(NULLIF(e.subcity,''), (SELECT sc.name FROM users u JOIN sub_cities sc ON sc.id = u.sub_city_id WHERE u.id = e.user_id), '')
                          FROM employees e WHERE e.id = @Id", new { Id = EmployeeId }) ?? "";

                    if (!string.Equals(empSubCity, subCityName, StringComparison.OrdinalIgnoreCase))
                    {
                        TempData["Error"] = $"Cannot add review: Selected employee does not belong to your Sub-City ({subCityName}).";
                        return RedirectToPage();
                    }
                }

                db.Execute(@"INSERT INTO employee_performance_reviews
                    (employee_id, review_period, kpi_score, final_rating, goals_achieved,
                     promotion_recommendation, manager_comments, reviewed_by, created_at)
                    VALUES (@Eid, @Rp, @Kpi, @Fr, @Ga, @Pr, @Mc, @Rv, NOW())",
                    new
                    {
                        Eid = EmployeeId, Rp = ReviewPeriod, Kpi = KpiScore,
                        Fr  = FinalRating, Ga = GoalsAchieved,
                        Pr  = PromotionRecommendation, Mc = ManagerComments,
                        Rv  = reviewerId
                    });

                var empName = db.QueryFirstOrDefault<string>(
                    "SELECT CONCAT(first_name,' ',last_name) FROM employees WHERE id=@Id", new { Id = EmployeeId });

                TempData["Success"] = $"Performance review for {empName} ({ReviewPeriod}) saved. Rating: {FinalRating}/5.";
            }
            catch (Exception ex)
            {
                TempData["Error"] = $"Error: {ex.Message}";
            }
            return RedirectToPage();
        }
    }
}
