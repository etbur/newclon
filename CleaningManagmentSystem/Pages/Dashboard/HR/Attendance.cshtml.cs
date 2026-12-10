using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using MySqlConnector;
using Dapper;
using CleaningManagmentSystem.Models;

namespace CleaningManagmentSystem.Pages.Dashboard.HR
{
    public class AttendanceRecord
    {
        public int       Id               { get; set; }
        public int       EmployeeId       { get; set; }
        public string    EmployeeName     { get; set; } = "";
        public string    Department       { get; set; } = "";
        public string    Subcity          { get; set; } = "";
        public DateTime  Date             { get; set; }
        public TimeSpan  CheckInTime      { get; set; }
        public TimeSpan  CheckOutTime     { get; set; }
        public double    WorkingHours     { get; set; }
        public double    OvertimeHours    { get; set; }
        public string    AttendanceStatus { get; set; } = "Present";
        public string    Notes            { get; set; } = "";
    }

    public class AttendanceModel : PageModel
    {
        private readonly string _cs;

        public AttendanceModel(IConfiguration cfg)
            => _cs = cfg.GetConnectionString("DefaultConnection") ?? "";

        public List<AttendanceRecord> Records      { get; set; } = new();
        public List<EmployeeDto>      AllEmployees { get; set; } = new();
        public List<dynamic>          SubCities    { get; set; } = new();
        public string SuccessMessage { get; set; } = "";
        public string ErrorMessage   { get; set; } = "";
        public string DateFilter     { get; set; } = "";
        public int?   EmpFilter      { get; set; }
        public string StatusFilter   { get; set; } = "";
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
        public IActionResult OnGet(string? date, int? empId, string? status, string? subcity)
        {
            if (!IsAuthorized()) return RedirectToPage("/Login");

            UserRole           = (HttpContext.Session.GetString("UserRole") ?? "").ToLower();
            SessionSubCityId   = HttpContext.Session.GetInt32("SubCityId") ?? 0;
            SessionSubCityName = HttpContext.Session.GetString("SubCityName") ?? "";
            IsCityWide         = RoleHelper.IsCityWideScope(UserRole, SessionSubCityId);

            DateFilter   = date   ?? "";
            EmpFilter    = empId;
            StatusFilter = status ?? "";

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

            var conditions = new List<string> { "1=1" };
            var p = new DynamicParameters();

            if (!string.IsNullOrEmpty(DateFilter))
            {
                conditions.Add("a.date = @d");
                p.Add("d", DateFilter);
            }

            if (EmpFilter.HasValue && EmpFilter.Value > 0)
            {
                conditions.Add("a.employee_id = @eid");
                p.Add("eid", EmpFilter.Value);
            }

            if (!string.IsNullOrEmpty(StatusFilter))
            {
                conditions.Add("a.attendance_status = @st");
                p.Add("st", StatusFilter);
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

            var sql = $@"SELECT a.*,
                               CONCAT(e.first_name,' ',e.last_name) AS employee_name,
                               e.department,
                               e.subcity
                        FROM employee_attendance a
                        JOIN employees e ON e.id = a.employee_id
                        WHERE {string.Join(" AND ", conditions)}
                        ORDER BY a.date DESC, e.first_name ASC";

            Records = db.Query<AttendanceRecord>(sql, p).ToList();
        }

        // ── ADD ───────────────────────────────────────────────────────────────
        public IActionResult OnPostAdd(int EmployeeId, string Date,
            string? CheckInTime, string? CheckOutTime, string AttendanceStatus, string? Notes)
        {
            if (!IsAuthorized()) return RedirectToPage("/Login");

            try
            {
                double workHours  = 0;
                double overtimeHours = 0;
                if (TimeSpan.TryParse(CheckInTime, out var cin) && TimeSpan.TryParse(CheckOutTime, out var cout))
                {
                    workHours    = (cout - cin).TotalHours;
                    if (workHours < 0) workHours = 0;
                    overtimeHours = workHours > 8 ? workHours - 8 : 0;
                }

                using var db = new MySqlConnection(_cs);
                db.Execute(@"INSERT INTO employee_attendance
                    (employee_id, date, check_in_time, check_out_time,
                     working_hours, overtime_hours, attendance_status, notes, created_at)
                    VALUES (@Eid, @Dt, @Ci, @Co, @Wh, @Oh, @St, @Nt, NOW())",
                    new
                    {
                        Eid = EmployeeId, Dt = Date,
                        Ci  = CheckInTime  ?? "00:00",
                        Co  = CheckOutTime ?? "00:00",
                        Wh  = Math.Round(workHours, 2),
                        Oh  = Math.Round(overtimeHours, 2),
                        St  = AttendanceStatus,
                        Nt  = Notes ?? ""
                    });

                TempData["Success"] = "Attendance recorded successfully.";
            }
            catch (Exception ex)
            {
                TempData["Error"] = $"Error: {ex.Message}";
            }
            return RedirectToPage();
        }

        // ── BULK MARK ─────────────────────────────────────────────────────────
        public IActionResult OnPostBulkMark(string date, string status)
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

                var employees = db.Query<int>($"SELECT id FROM employees WHERE {empWhere}", empP).ToList();
                int count = 0;
                foreach (var eid in employees)
                {
                    var exists = db.ExecuteScalar<int>(
                        "SELECT COUNT(*) FROM employee_attendance WHERE employee_id=@e AND date=@d",
                        new { e = eid, d = date });
                    if (exists == 0)
                    {
                        db.Execute(@"INSERT INTO employee_attendance (employee_id,date,attendance_status,created_at)
                                     VALUES (@e,@d,@st,NOW())", new { e=eid, d=date, st=status });
                        count++;
                    }
                }
                TempData["Success"] = $"Marked {count} employee(s) as {status} for {date}.";
            }
            catch (Exception ex) { TempData["Error"] = $"Error: {ex.Message}"; }
            return RedirectToPage(new { date });
        }

        public IActionResult OnPostUpdate(int Id, int EmployeeId, string Date,
            string? CheckInTime, string? CheckOutTime, string AttendanceStatus, string? Notes)
        {
            if (!IsAuthorized()) return RedirectToPage("/Login");

            try
            {
                double workHours = 0, overtimeHours = 0;
                if (TimeSpan.TryParse(CheckInTime, out var cin) && TimeSpan.TryParse(CheckOutTime, out var cout))
                {
                    workHours     = Math.Max(0, (cout - cin).TotalHours);
                    overtimeHours = workHours > 8 ? workHours - 8 : 0;
                }

                using var db = new MySqlConnection(_cs);
                db.Execute(@"UPDATE employee_attendance SET
                    employee_id=@Eid, date=@Dt, check_in_time=@Ci, check_out_time=@Co,
                    working_hours=@Wh, overtime_hours=@Oh, attendance_status=@St, notes=@Nt
                    WHERE id=@Id",
                    new
                    {
                        Id, Eid = EmployeeId, Dt = Date,
                        Ci = CheckInTime ?? "00:00", Co = CheckOutTime ?? "00:00",
                        Wh = Math.Round(workHours, 2), Oh = Math.Round(overtimeHours, 2),
                        St = AttendanceStatus, Nt = Notes ?? ""
                    });

                TempData["Success"] = "Attendance record updated.";
            }
            catch (Exception ex)
            {
                TempData["Error"] = $"Update error: {ex.Message}";
            }
            return RedirectToPage();
        }
    }
}
