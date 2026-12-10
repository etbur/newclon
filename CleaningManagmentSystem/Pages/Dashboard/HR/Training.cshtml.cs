using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using MySqlConnector;
using Dapper;
using CleaningManagmentSystem.Models;

namespace CleaningManagmentSystem.Pages.Dashboard.HR
{
    public class TrainingProgramDto
    {
        public int     Id                  { get; set; }
        public string  Title               { get; set; } = "";
        public string  Description         { get; set; } = "";
        public string  Provider            { get; set; } = "";
        public int     DurationHours       { get; set; } = 8;
        public bool    CertificateRequired { get; set; }
        public decimal Cost                { get; set; }
        public string  Status             { get; set; } = "active";
        public int     EnrolledCount       { get; set; }
        public int     CompletedCount      { get; set; }
    }

    public class EmployeeTrainingDto
    {
        public int     Id            { get; set; }
        public int     EmployeeId    { get; set; }
        public string  EmployeeName  { get; set; } = "";
        public string  Department    { get; set; } = "";
        public int     ProgramId     { get; set; }
        public string  ProgramTitle  { get; set; } = "";
        public string  StartDate     { get; set; } = "";
        public string  EndDate       { get; set; } = "";
        public string  Status        { get; set; } = "pending";
        public decimal Score         { get; set; }
        public string  CertificateUrl{ get; set; } = "";
        public string  Notes         { get; set; } = "";
    }

    public class TrainingModel : PageModel
    {
        private readonly string _cs;
        public TrainingModel(IConfiguration cfg) => _cs = cfg.GetConnectionString("DefaultConnection") ?? "";

        public string UserRole           { get; set; } = "";
        public bool   IsCityWide         { get; set; }
        public int    SessionSubCityId   { get; set; }
        public string SessionSubCityName { get; set; } = "";
        public string ActiveTab          { get; set; } = "programs";
        public string SuccessMsg         { get; set; } = "";
        public string ErrorMsg           { get; set; } = "";

        public List<TrainingProgramDto>  Programs   { get; set; } = new();
        public List<EmployeeTrainingDto> Trainings  { get; set; } = new();
        public List<dynamic>             Employees  { get; set; } = new();
        public string SearchQ  { get; set; } = "";
        public string StatusFilter { get; set; } = "";

        private bool IsAuthorized() =>
            RoleHelper.IsHRRole(HttpContext.Session.GetString("UserRole") ?? "") ||
            (HttpContext.Session.GetString("UserRole") ?? "") == "manager";

        public IActionResult OnGet(string? tab, string? search, string? status)
        {
            if (!IsAuthorized()) return RedirectToPage("/Login");
            UserRole           = (HttpContext.Session.GetString("UserRole") ?? "").ToLower();
            SessionSubCityId   = HttpContext.Session.GetInt32("SubCityId") ?? 0;
            SessionSubCityName = HttpContext.Session.GetString("SubCityName") ?? "";
            IsCityWide         = RoleHelper.IsCityWideScope(UserRole, SessionSubCityId);
            ActiveTab          = tab ?? "programs";
            SearchQ            = search ?? "";
            StatusFilter       = status ?? "";
            SuccessMsg         = TempData["Success"]?.ToString() ?? "";
            ErrorMsg           = TempData["Error"]?.ToString()   ?? "";

            using var db = new MySqlConnection(_cs);

            Programs = db.Query<TrainingProgramDto>(@"
                SELECT p.*,
                    (SELECT COUNT(*) FROM employee_trainings t WHERE t.program_id=p.id) AS EnrolledCount,
                    (SELECT COUNT(*) FROM employee_trainings t WHERE t.program_id=p.id AND t.status='completed') AS CompletedCount
                FROM employee_training_programs p ORDER BY p.created_at DESC").ToList();

            if (!string.IsNullOrEmpty(SearchQ))
                Programs = Programs.Where(p => p.Title.Contains(SearchQ, StringComparison.OrdinalIgnoreCase)
                    || p.Provider.Contains(SearchQ, StringComparison.OrdinalIgnoreCase)).ToList();
            if (!string.IsNullOrEmpty(StatusFilter))
                Programs = Programs.Where(p => p.Status == StatusFilter).ToList();

            // Build scope filter for employees
            var empCond = IsCityWide && UserRole != "cityhr" ? "1=1"
                : !IsCityWide
                    ? "(subcity=@scName OR user_id IN (SELECT id FROM users WHERE sub_city_id=@scId))"
                    : "(user_id IN (SELECT id FROM users WHERE sub_city_id IS NULL OR sub_city_id=0) OR (user_id IS NULL AND (subcity IS NULL OR subcity='' OR subcity='City-Wide')))";

            var ep = new DynamicParameters();
            ep.Add("scName", SessionSubCityName);
            ep.Add("scId",   SessionSubCityId);
            Employees = db.Query<dynamic>(
                $"SELECT id, CONCAT(first_name,' ',last_name) AS full_name, department FROM employees WHERE employment_status='Active' AND {empCond} ORDER BY first_name", ep).ToList();

            Trainings = db.Query<EmployeeTrainingDto>(@"
                SELECT t.*, CONCAT(e.first_name,' ',e.last_name) AS EmployeeName,
                       e.department AS Department, p.title AS ProgramTitle
                FROM employee_trainings t
                JOIN employees e ON e.id = t.employee_id
                JOIN employee_training_programs p ON p.id = t.program_id
                ORDER BY t.created_at DESC LIMIT 200").ToList();

            return Page();
        }

        public IActionResult OnPostSaveProgram(int? Id, string Title, string Description,
            string Provider, int DurationHours, bool CertificateRequired, decimal Cost, string Status)
        {
            if (!IsAuthorized()) return RedirectToPage("/Login");
            using var db = new MySqlConnection(_cs);
            if (Id > 0)
                db.Execute(@"UPDATE employee_training_programs SET title=@t,description=@d,provider=@pr,
                    duration_hours=@dh,certificate_required=@cr,cost=@c,status=@s,updated_at=NOW() WHERE id=@id",
                    new { t=Title,d=Description,pr=Provider,dh=DurationHours,cr=CertificateRequired,c=Cost,s=Status,id=Id });
            else
                db.Execute(@"INSERT INTO employee_training_programs(title,description,provider,duration_hours,certificate_required,cost,status)
                    VALUES(@t,@d,@pr,@dh,@cr,@c,@s)",
                    new { t=Title,d=Description,pr=Provider,dh=DurationHours,cr=CertificateRequired,c=Cost,s=Status });
            TempData["Success"] = Id > 0 ? "Program updated." : "Program created.";
            return RedirectToPage(new { tab="programs" });
        }

        public IActionResult OnPostDeleteProgram(int id)
        {
            if (!IsAuthorized()) return RedirectToPage("/Login");
            using var db = new MySqlConnection(_cs);
            db.Execute("DELETE FROM employee_training_programs WHERE id=@id", new { id });
            TempData["Success"] = "Program deleted.";
            return RedirectToPage(new { tab="programs" });
        }

        public IActionResult OnPostEnroll(int EmployeeId, int ProgramId, string StartDate, string? EndDate)
        {
            if (!IsAuthorized()) return RedirectToPage("/Login");
            using var db = new MySqlConnection(_cs);
            db.Execute(@"INSERT INTO employee_trainings(employee_id,program_id,start_date,end_date,status)
                VALUES(@eid,@pid,@sd,@ed,'pending')
                ON DUPLICATE KEY UPDATE start_date=@sd, end_date=@ed",
                new { eid=EmployeeId, pid=ProgramId, sd=StartDate,
                      ed=string.IsNullOrEmpty(EndDate) ? (object)DBNull.Value : EndDate });
            TempData["Success"] = "Employee enrolled.";
            return RedirectToPage(new { tab="trainings" });
        }

        public IActionResult OnPostUpdateTraining(int Id, string Status, decimal? Score, string? Notes)
        {
            if (!IsAuthorized()) return RedirectToPage("/Login");
            using var db = new MySqlConnection(_cs);
            db.Execute("UPDATE employee_trainings SET status=@s,score=@sc,notes=@n,updated_at=NOW() WHERE id=@id",
                new { s=Status, sc=Score.HasValue?(object)Score.Value:DBNull.Value, n=Notes??""  , id=Id });
            TempData["Success"] = "Training updated.";
            return RedirectToPage(new { tab="trainings" });
        }

        public IActionResult OnPostDeleteTraining(int id)
        {
            if (!IsAuthorized()) return RedirectToPage("/Login");
            using var db = new MySqlConnection(_cs);
            db.Execute("DELETE FROM employee_trainings WHERE id=@id", new { id });
            TempData["Success"] = "Training record removed.";
            return RedirectToPage(new { tab="trainings" });
        }
    }
}
