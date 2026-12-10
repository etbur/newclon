using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using MySqlConnector;
using Dapper;
using CleaningManagmentSystem.Models;

namespace CleaningManagmentSystem.Pages.Dashboard.HR
{
    public class DisciplinaryDto
    {
        public int      Id             { get; set; }
        public int      EmployeeId     { get; set; }
        public string   EmployeeName   { get; set; } = "";
        public string   Department     { get; set; } = "";
        public string   IncidentDate   { get; set; } = "";
        public string   IncidentType   { get; set; } = "warning";
        public string   Severity       { get; set; } = "minor";
        public string   Description    { get; set; } = "";
        public string   ActionTaken    { get; set; } = "";
        public string   IssuedByName   { get; set; } = "";
        public string   AppealStatus   { get; set; } = "none";
        public string   AppealNotes    { get; set; } = "";
        public string?  ResolvedAt     { get; set; }
    }

    public class DisciplinaryModel : PageModel
    {
        private readonly string _cs;
        public DisciplinaryModel(IConfiguration cfg) => _cs = cfg.GetConnectionString("DefaultConnection") ?? "";

        public string UserRole           { get; set; } = "";
        public bool   IsCityWide         { get; set; }
        public int    SessionSubCityId   { get; set; }
        public string SessionSubCityName { get; set; } = "";
        public string SuccessMsg         { get; set; } = "";
        public string ErrorMsg           { get; set; } = "";
        public string FilterType         { get; set; } = "";
        public string FilterSeverity     { get; set; } = "";
        public string SearchQ            { get; set; } = "";

        public List<DisciplinaryDto> Records   { get; set; } = new();
        public List<dynamic>         Employees { get; set; } = new();

        // Summary counts
        public int TotalWarnings     { get; set; }
        public int TotalSuspensions  { get; set; }
        public int TotalTerminations { get; set; }
        public int PendingAppeals    { get; set; }

        private bool IsAuthorized() =>
            RoleHelper.IsHRRole(HttpContext.Session.GetString("UserRole") ?? "") ||
            (HttpContext.Session.GetString("UserRole") ?? "") == "manager";

        public IActionResult OnGet(string? type, string? severity, string? search)
        {
            if (!IsAuthorized()) return RedirectToPage("/Login");
            UserRole           = (HttpContext.Session.GetString("UserRole") ?? "").ToLower();
            SessionSubCityId   = HttpContext.Session.GetInt32("SubCityId") ?? 0;
            SessionSubCityName = HttpContext.Session.GetString("SubCityName") ?? "";
            IsCityWide         = RoleHelper.IsCityWideScope(UserRole, SessionSubCityId);
            FilterType         = type     ?? "";
            FilterSeverity     = severity ?? "";
            SearchQ            = search   ?? "";
            SuccessMsg         = TempData["Success"]?.ToString() ?? "";
            ErrorMsg           = TempData["Error"]?.ToString()   ?? "";

            using var db = new MySqlConnection(_cs);

            var empCond = BuildEmpScope();
            Employees = db.Query<dynamic>(
                $"SELECT id, CONCAT(first_name,' ',last_name) AS full_name, department, subcity FROM employees WHERE employment_status='Active' AND {empCond} ORDER BY first_name").ToList();

            var where = new List<string>();
            var p = new DynamicParameters();
            if (!string.IsNullOrEmpty(FilterType))     { where.Add("d.incident_type=@t");  p.Add("t", FilterType); }
            if (!string.IsNullOrEmpty(FilterSeverity)) { where.Add("d.severity=@sev");      p.Add("sev", FilterSeverity); }
            if (!string.IsNullOrEmpty(SearchQ))
            {
                where.Add("(CONCAT(e.first_name,' ',e.last_name) LIKE @q OR d.description LIKE @q)");
                p.Add("q", $"%{SearchQ}%");
            }
            var whereStr = where.Any() ? "WHERE " + string.Join(" AND ", where) : "";

            Records = db.Query<DisciplinaryDto>($@"
                SELECT d.*, CONCAT(e.first_name,' ',e.last_name) AS EmployeeName,
                       e.department AS Department
                FROM employee_disciplinary d
                JOIN employees e ON e.id = d.employee_id
                {whereStr}
                ORDER BY d.incident_date DESC LIMIT 200", p).ToList();

            TotalWarnings     = db.ExecuteScalar<int>("SELECT COUNT(*) FROM employee_disciplinary WHERE incident_type='warning'");
            TotalSuspensions  = db.ExecuteScalar<int>("SELECT COUNT(*) FROM employee_disciplinary WHERE incident_type='suspension'");
            TotalTerminations = db.ExecuteScalar<int>("SELECT COUNT(*) FROM employee_disciplinary WHERE incident_type='termination'");
            PendingAppeals    = db.ExecuteScalar<int>("SELECT COUNT(*) FROM employee_disciplinary WHERE appeal_status='pending'");

            return Page();
        }

        private string BuildEmpScope()
        {
            if (!IsCityWide)
                return $"(subcity='{SessionSubCityName.Replace("'", "''")}' OR user_id IN (SELECT id FROM users WHERE sub_city_id={SessionSubCityId}))";
            if (UserRole == "cityhr")
                return "(user_id IN (SELECT id FROM users WHERE sub_city_id IS NULL OR sub_city_id=0) OR (user_id IS NULL AND (subcity IS NULL OR subcity='' OR subcity='City-Wide')))";
            return "1=1";
        }

        public IActionResult OnPostSave(int? Id, int EmployeeId, string IncidentDate,
            string IncidentType, string Severity, string Description, string ActionTaken,
            string? AppealStatus, string? AppealNotes)
        {
            if (!IsAuthorized()) return RedirectToPage("/Login");
            var issuerId   = HttpContext.Session.GetInt32("UserId") ?? 0;
            var issuerName = HttpContext.Session.GetString("UserName") ?? "";
            using var db = new MySqlConnection(_cs);
            if (Id > 0)
                db.Execute(@"UPDATE employee_disciplinary SET incident_date=@dt,incident_type=@it,
                    severity=@sev,description=@desc,action_taken=@act,
                    appeal_status=@ap,appeal_notes=@an,updated_at=NOW() WHERE id=@id",
                    new { dt=IncidentDate,it=IncidentType,sev=Severity,desc=Description,
                          act=ActionTaken,ap=AppealStatus??"none",an=AppealNotes??"",id=Id });
            else
                db.Execute(@"INSERT INTO employee_disciplinary(employee_id,incident_date,incident_type,severity,
                    description,action_taken,issued_by,issued_by_name,appeal_status,appeal_notes)
                    VALUES(@eid,@dt,@it,@sev,@desc,@act,@ib,@ibn,'none','')",
                    new { eid=EmployeeId,dt=IncidentDate,it=IncidentType,sev=Severity,
                          desc=Description,act=ActionTaken,ib=issuerId,ibn=issuerName });
            TempData["Success"] = Id > 0 ? "Record updated." : "Record created.";
            return RedirectToPage();
        }

        public IActionResult OnPostResolve(int id)
        {
            if (!IsAuthorized()) return RedirectToPage("/Login");
            using var db = new MySqlConnection(_cs);
            db.Execute("UPDATE employee_disciplinary SET resolved_at=NOW(),appeal_status='resolved' WHERE id=@id", new { id });
            TempData["Success"] = "Record marked resolved.";
            return RedirectToPage();
        }

        public IActionResult OnPostDelete(int id)
        {
            if (!IsAuthorized()) return RedirectToPage("/Login");
            using var db = new MySqlConnection(_cs);
            db.Execute("DELETE FROM employee_disciplinary WHERE id=@id", new { id });
            TempData["Success"] = "Record deleted.";
            return RedirectToPage();
        }
    }
}
