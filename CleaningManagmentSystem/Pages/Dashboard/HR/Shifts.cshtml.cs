using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using MySqlConnector;
using Dapper;
using CleaningManagmentSystem.Models;

namespace CleaningManagmentSystem.Pages.Dashboard.HR
{
    public class ShiftDto
    {
        public int    Id            { get; set; }
        public string Name          { get; set; } = "";
        public string ShiftType     { get; set; } = "morning";
        public string StartTime     { get; set; } = "08:00";
        public string EndTime       { get; set; } = "17:00";
        public int    BreakMinutes  { get; set; } = 30;
        public string DaysOfWeek    { get; set; } = "1,2,3,4,5";
        public string Color         { get; set; } = "#f59e0b";
        public string Description   { get; set; } = "";
        public bool   IsActive      { get; set; } = true;
        public bool   IsDefault     { get; set; }
        public bool   ExemptSignIn  { get; set; }
        public int    AssignedCount { get; set; }
    }

    public class ShiftAssignmentDto
    {
        public int    Id           { get; set; }
        public int    EmployeeId   { get; set; }
        public string EmployeeName { get; set; } = "";
        public string Department   { get; set; } = "";
        public string Subcity      { get; set; } = "";
        public int    ShiftId      { get; set; }
        public string ShiftName    { get; set; } = "";
        public string ShiftType    { get; set; } = "";
        public string Date         { get; set; } = "";
        public string Status       { get; set; } = "scheduled";
    }

    public class ShiftsModel : PageModel
    {
        private readonly string _cs;
        public ShiftsModel(IConfiguration cfg) => _cs = cfg.GetConnectionString("DefaultConnection") ?? "";

        public string UserRole           { get; set; } = "";
        public bool   IsCityWide         { get; set; }
        public int    SessionSubCityId   { get; set; }
        public string SessionSubCityName { get; set; } = "";

        public string ActiveTab   { get; set; } = "shifts";
        public string SuccessMsg  { get; set; } = "";
        public string ErrorMsg    { get; set; } = "";

        public List<ShiftDto>           Shifts         { get; set; } = new();
        public List<ShiftAssignmentDto> Assignments    { get; set; } = new();
        public List<ShiftAssignmentDto> AllAssignments { get; set; } = new();
        public List<dynamic>            Employees      { get; set; } = new();

        // Week navigation
        public string WeekStart { get; set; } = "";
        public string WeekEnd   { get; set; } = "";
        public List<string> WeekDates { get; set; } = new();

        private bool IsAuthorized() =>
            RoleHelper.IsHRRole(HttpContext.Session.GetString("UserRole") ?? "") ||
            (HttpContext.Session.GetString("UserRole") ?? "") == "manager";

        private string ScopedEmpWhere(DynamicParameters p)
        {
            if (!IsCityWide)
            {
                p.Add("scName", SessionSubCityName);
                p.Add("scId",   SessionSubCityId);
                return "(subcity=@scName OR user_id IN (SELECT id FROM users WHERE sub_city_id=@scId))";
            }
            if (UserRole == "cityhr")
                return "(user_id IN (SELECT id FROM users WHERE sub_city_id IS NULL OR sub_city_id=0) OR (user_id IS NULL AND (subcity IS NULL OR subcity='' OR subcity='City-Wide')))";
            return "1=1";
        }

        public IActionResult OnGet(string? tab, string? week)
        {
            if (!IsAuthorized()) return RedirectToPage("/Login");

            UserRole           = (HttpContext.Session.GetString("UserRole") ?? "").ToLower();
            SessionSubCityId   = HttpContext.Session.GetInt32("SubCityId") ?? 0;
            SessionSubCityName = HttpContext.Session.GetString("SubCityName") ?? "";
            IsCityWide         = RoleHelper.IsCityWideScope(UserRole, SessionSubCityId);
            ActiveTab          = tab ?? "shifts";
            SuccessMsg         = TempData["Success"]?.ToString() ?? "";
            ErrorMsg           = TempData["Error"]?.ToString()   ?? "";

            // Week dates
            var monday = string.IsNullOrEmpty(week)
                ? DateTime.Today.AddDays(-(((int)DateTime.Today.DayOfWeek + 6) % 7))
                : DateTime.Parse(week);
            WeekStart = monday.ToString("yyyy-MM-dd");
            WeekEnd   = monday.AddDays(6).ToString("yyyy-MM-dd");
            for (int i = 0; i < 7; i++) WeekDates.Add(monday.AddDays(i).ToString("yyyy-MM-dd"));

            using var db = new MySqlConnection(_cs);

            Shifts = db.Query<ShiftDto>(@"
                SELECT s.id, s.name, s.shift_type AS ShiftType,
                       TIME_FORMAT(s.start_time, '%H:%i') AS StartTime,
                       TIME_FORMAT(s.end_time, '%H:%i') AS EndTime,
                       s.break_minutes AS BreakMinutes, s.days_of_week AS DaysOfWeek,
                       s.color AS Color,
                       s.is_active AS IsActive, s.is_default AS IsDefault, s.exempt_sign_in AS ExemptSignIn,
                       (SELECT COUNT(DISTINCT employee_id) FROM shift_assignments
                        WHERE shift_id=s.id AND date >= CURDATE()) AS AssignedCount
                FROM employee_shifts s ORDER BY is_default DESC, name ASC").ToList();

            var ep = new DynamicParameters();
            var ew = ScopedEmpWhere(ep);
            Employees = db.Query<dynamic>(
                $"SELECT id, CONCAT(first_name,' ',last_name) AS full_name, department, subcity FROM employees WHERE {ew} AND employment_status='Active' ORDER BY first_name", ep).ToList();

            var ap = new DynamicParameters();
            ap.Add("ws", WeekStart); ap.Add("we", WeekEnd);
            Assignments = db.Query<ShiftAssignmentDto>(@"
                SELECT sa.id, sa.employee_id, sa.shift_id, sa.date, sa.status,
                       CONCAT(e.first_name,' ',e.last_name) AS EmployeeName,
                       e.department AS Department, e.subcity AS Subcity,
                       s.name AS ShiftName, s.shift_type AS ShiftType
                FROM shift_assignments sa
                JOIN employees e ON e.id = sa.employee_id
                JOIN employee_shifts s ON s.id = sa.shift_id
                WHERE sa.date BETWEEN @ws AND @we
                ORDER BY sa.date, e.first_name", ap).ToList();

            if (ActiveTab == "assignments")
            {
                AllAssignments = db.Query<ShiftAssignmentDto>(@"
                    SELECT sa.id, sa.employee_id, sa.shift_id, sa.date, sa.status,
                           CONCAT(e.first_name,' ',e.last_name) AS EmployeeName,
                           e.department AS Department, e.subcity AS Subcity,
                           s.name AS ShiftName, s.shift_type AS ShiftType
                    FROM shift_assignments sa
                    JOIN employees e ON e.id = sa.employee_id
                    JOIN employee_shifts s ON s.id = sa.shift_id
                    ORDER BY sa.date DESC LIMIT 200").ToList();
            }

            return Page();
        }

        // ── Add / Edit shift ──────────────────────────────────────────────────
        public IActionResult OnPostSaveShift(int? Id, string Name, string ShiftType,
            string StartTime, string EndTime, int BreakMinutes, string DaysOfWeek,
            string Color, string Description, bool IsActive, bool IsDefault, bool ExemptSignIn)
        {
            if (!IsAuthorized()) return RedirectToPage("/Login");
            using var db = new MySqlConnection(_cs);
            if (IsDefault)
                db.Execute("UPDATE employee_shifts SET is_default=0");
            if (Id.HasValue && Id > 0)
                db.Execute(@"UPDATE employee_shifts SET name=@n,shift_type=@st,start_time=@s,end_time=@e,
                    break_minutes=@bm,days_of_week=@dw,color=@c,description=@d,
                    is_active=@a,is_default=@isd,exempt_sign_in=@ex,updated_at=NOW() WHERE id=@id",
                    new { n=Name,st=ShiftType,s=StartTime,e=EndTime,bm=BreakMinutes,
                          dw=DaysOfWeek,c=Color,d=Description,a=IsActive,isd=IsDefault,ex=ExemptSignIn,id=Id });
            else
                db.Execute(@"INSERT INTO employee_shifts(name,shift_type,start_time,end_time,
                    break_minutes,days_of_week,color,description,is_active,is_default,exempt_sign_in)
                    VALUES(@n,@st,@s,@e,@bm,@dw,@c,@d,@a,@isd,@ex)",
                    new { n=Name,st=ShiftType,s=StartTime,e=EndTime,bm=BreakMinutes,
                          dw=DaysOfWeek,c=Color,d=Description,a=IsActive,isd=IsDefault,ex=ExemptSignIn });
            TempData["Success"] = Id > 0 ? "Shift updated." : "Shift created.";
            return RedirectToPage(new { tab="shifts" });
        }

        public IActionResult OnPostDeleteShift(int id)
        {
            if (!IsAuthorized()) return RedirectToPage("/Login");
            using var db = new MySqlConnection(_cs);
            db.Execute("DELETE FROM employee_shifts WHERE id=@id", new { id });
            TempData["Success"] = "Shift deleted.";
            return RedirectToPage(new { tab="shifts" });
        }

        // ── Assign shift to employee ──────────────────────────────────────────
        public IActionResult OnPostAssign(int EmployeeId, int ShiftId, string DateFrom, string DateTo)
        {
            if (!IsAuthorized()) return RedirectToPage("/Login");
            using var db = new MySqlConnection(_cs);
            var from = DateTime.Parse(DateFrom);
            var to   = DateTime.Parse(DateTo);
            int count = 0;
            for (var d = from; d <= to; d = d.AddDays(1))
            {
                db.Execute(@"INSERT INTO shift_assignments(employee_id,shift_id,date,status)
                    VALUES(@eid,@sid,@dt,'scheduled')
                    ON DUPLICATE KEY UPDATE shift_id=@sid, status='scheduled'",
                    new { eid=EmployeeId, sid=ShiftId, dt=d.ToString("yyyy-MM-dd") });
                count++;
            }
            TempData["Success"] = $"Assigned shift for {count} day(s).";
            return RedirectToPage(new { tab="schedule" });
        }

        public IActionResult OnPostRemoveAssignment(int id, string week)
        {
            if (!IsAuthorized()) return RedirectToPage("/Login");
            using var db = new MySqlConnection(_cs);
            db.Execute("DELETE FROM shift_assignments WHERE id=@id", new { id });
            TempData["Success"] = "Assignment removed.";
            return RedirectToPage(new { tab="schedule", week });
        }
    }
}
