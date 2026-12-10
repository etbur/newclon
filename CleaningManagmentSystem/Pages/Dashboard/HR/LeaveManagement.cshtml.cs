using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using MySqlConnector;
using Dapper;
using CleaningManagmentSystem.Models;

namespace CleaningManagmentSystem.Pages.Dashboard.HR
{
    public class LeaveRecord
    {
        public int      Id               { get; set; }
        public int      EmployeeId       { get; set; }
        public string   EmployeeName     { get; set; } = "";
        public string   Department       { get; set; } = "";
        public string   Subcity          { get; set; } = "";
        public string   LeaveType        { get; set; } = "";
        public DateTime StartDate        { get; set; }
        public DateTime EndDate          { get; set; }
        public int      NumberOfDays     { get; set; }
        public string   Reason           { get; set; } = "";
        public string   ApprovalStatus   { get; set; } = "Pending";
        public string   ApproverName     { get; set; } = "";
        public DateTime CreatedAt        { get; set; }
    }

    public class LeaveManagementModel : PageModel
    {
        private readonly string _cs;

        public LeaveManagementModel(IConfiguration cfg)
            => _cs = cfg.GetConnectionString("DefaultConnection") ?? "";

        public List<LeaveRecord>  Leaves       { get; set; } = new();
        public List<EmployeeDto>  AllEmployees { get; set; } = new();
        public List<dynamic>      SubCities    { get; set; } = new();
        public string SuccessMessage { get; set; } = "";
        public string ErrorMessage   { get; set; } = "";
        public string StatusFilter   { get; set; } = "";
        public string TypeFilter     { get; set; } = "";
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
        public IActionResult OnGet(string? status, string? leaveType, string? subcity)
        {
            if (!IsAuthorized()) return RedirectToPage("/Login");

            UserRole           = (HttpContext.Session.GetString("UserRole") ?? "").ToLower();
            SessionSubCityId   = HttpContext.Session.GetInt32("SubCityId") ?? 0;
            SessionSubCityName = HttpContext.Session.GetString("SubCityName") ?? "";
            IsCityWide         = RoleHelper.IsCityWideScope(UserRole, SessionSubCityId);

            StatusFilter = status    ?? "";
            TypeFilter   = leaveType ?? "";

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
                $"SELECT id, first_name, last_name, department, subcity FROM employees WHERE {empWhere} ORDER BY first_name", empP)
                .ToList();

            // Check whether approved_by column exists (may be missing on older DBs)
            var hasApprovedBy = db.ExecuteScalar<int>(
                @"SELECT COUNT(*) FROM INFORMATION_SCHEMA.COLUMNS
                  WHERE TABLE_SCHEMA = DATABASE()
                    AND TABLE_NAME   = 'employee_leaves'
                    AND COLUMN_NAME  = 'approved_by'");

            string approverExpr = hasApprovedBy > 0
                ? @"COALESCE(
                       (SELECT CONCAT(a.first_name,' ',a.last_name)
                        FROM employees a
                        WHERE a.id = l.approved_by
                        LIMIT 1),
                   '') AS approver_name"
                : "'' AS approver_name";

            var conditions = new List<string> { "1=1" };
            var p = new DynamicParameters();

            if (!string.IsNullOrEmpty(StatusFilter))
            {
                conditions.Add("l.approval_status = @st");
                p.Add("st", StatusFilter);
            }

            if (!string.IsNullOrEmpty(TypeFilter))
            {
                conditions.Add("l.leave_type = @lt");
                p.Add("lt", TypeFilter);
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

            var sql = $@"SELECT l.id, l.employee_id, l.leave_type,
                               l.start_date, l.end_date, l.number_of_days,
                               l.reason, l.approval_status, l.created_at,
                               CONCAT(e.first_name,' ',e.last_name) AS employee_name,
                               e.department,
                               e.subcity,
                               {approverExpr}
                        FROM employee_leaves l
                        JOIN employees e ON e.id = l.employee_id
                        WHERE {string.Join(" AND ", conditions)}
                        ORDER BY l.created_at DESC";

            Leaves = db.Query<LeaveRecord>(sql, p).ToList();
        }

        // ── ADD ───────────────────────────────────────────────────────────────
        public IActionResult OnPostAdd(int EmployeeId, string LeaveType,
            string StartDate, string EndDate, int NumberOfDays, string? Reason)
        {
            if (!IsAuthorized()) return RedirectToPage("/Login");

            try
            {
                using var db = new MySqlConnection(_cs);
                db.Execute(@"INSERT INTO employee_leaves
                    (employee_id, leave_type, start_date, end_date, number_of_days, reason, approval_status, created_at)
                    VALUES (@Eid, @Lt, @Sd, @Ed, @Nd, @Rs, 'Pending', NOW())",
                    new { Eid = EmployeeId, Lt = LeaveType, Sd = StartDate, Ed = EndDate, Nd = NumberOfDays, Rs = Reason ?? "" });

                TempData["Success"] = "Leave request submitted successfully.";
            }
            catch (Exception ex)
            {
                TempData["Error"] = $"Error: {ex.Message}";
            }
            return RedirectToPage();
        }

        // ── APPROVE ───────────────────────────────────────────────────────────
        public IActionResult OnPostApprove(int id)
        {
            if (!IsAuthorized()) return RedirectToPage("/Login");

            var userRole   = (HttpContext.Session.GetString("UserRole") ?? "").ToLower();
            var scId       = HttpContext.Session.GetInt32("SubCityId") ?? 0;
            var scName     = HttpContext.Session.GetString("SubCityName") ?? "";
            var isCityWide = RoleHelper.IsCityWideScope(userRole, scId);
            var approver   = HttpContext.Session.GetInt32("UserId") ?? 0;

            using var db = new MySqlConnection(_cs);

            if (!isCityWide)
            {
                var isOwn = db.QueryFirstOrDefault<int>(@"
                    SELECT COUNT(*) FROM employee_leaves l 
                    JOIN employees e ON e.id = l.employee_id 
                    WHERE l.id=@id AND (e.subcity=@scName OR e.user_id IN (SELECT u.id FROM users u WHERE u.sub_city_id=@scId))",
                    new { id, scName, scId });

                if (isOwn == 0)
                {
                    TempData["Error"] = "Unauthorized: You cannot approve leave requests for employees outside your sub-city.";
                    return RedirectToPage();
                }
            }

            var hasCol = db.ExecuteScalar<int>(
                @"SELECT COUNT(*) FROM INFORMATION_SCHEMA.COLUMNS
                  WHERE TABLE_SCHEMA=DATABASE() AND TABLE_NAME='employee_leaves' AND COLUMN_NAME='approved_by'");

            if (hasCol > 0)
                db.Execute(@"UPDATE employee_leaves
                             SET approval_status='Approved', approved_by=@ApprId, approved_at=NOW()
                             WHERE id=@Id", new { ApprId = approver, Id = id });
            else
                db.Execute("UPDATE employee_leaves SET approval_status='Approved' WHERE id=@Id", new { Id = id });

            TempData["Success"] = "Leave request approved.";
            return RedirectToPage();
        }

        // ── REJECT ────────────────────────────────────────────────────────────
        public IActionResult OnPostReject(int id)
        {
            if (!IsAuthorized()) return RedirectToPage("/Login");

            var userRole   = (HttpContext.Session.GetString("UserRole") ?? "").ToLower();
            var scId       = HttpContext.Session.GetInt32("SubCityId") ?? 0;
            var scName     = HttpContext.Session.GetString("SubCityName") ?? "";
            var isCityWide = RoleHelper.IsCityWideScope(userRole, scId);
            var approver   = HttpContext.Session.GetInt32("UserId") ?? 0;

            using var db = new MySqlConnection(_cs);

            if (!isCityWide)
            {
                var isOwn = db.QueryFirstOrDefault<int>(@"
                    SELECT COUNT(*) FROM employee_leaves l 
                    JOIN employees e ON e.id = l.employee_id 
                    WHERE l.id=@id AND (e.subcity=@scName OR e.user_id IN (SELECT u.id FROM users u WHERE u.sub_city_id=@scId))",
                    new { id, scName, scId });

                if (isOwn == 0)
                {
                    TempData["Error"] = "Unauthorized: You cannot reject leave requests for employees outside your sub-city.";
                    return RedirectToPage();
                }
            }

            var hasCol = db.ExecuteScalar<int>(
                @"SELECT COUNT(*) FROM INFORMATION_SCHEMA.COLUMNS
                  WHERE TABLE_SCHEMA=DATABASE() AND TABLE_NAME='employee_leaves' AND COLUMN_NAME='approved_by'");

            if (hasCol > 0)
                db.Execute(@"UPDATE employee_leaves
                             SET approval_status='Rejected', approved_by=@ApprId, approved_at=NOW()
                             WHERE id=@Id", new { ApprId = approver, Id = id });
            else
                db.Execute("UPDATE employee_leaves SET approval_status='Rejected' WHERE id=@Id", new { Id = id });

            TempData["Success"] = "Leave request rejected.";
            return RedirectToPage();
        }
    }
}
