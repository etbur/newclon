using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using MySqlConnector;
using Dapper;
using CleaningManagmentSystem.Models;

namespace CleaningManagmentSystem.Pages.Dashboard.HR
{
    public class EmployeeProfileModel : PageModel
    {
        private readonly string _cs;

        public EmployeeProfileModel(IConfiguration cfg)
            => _cs = cfg.GetConnectionString("DefaultConnection") ?? "";

        public EmployeeDto              Employee           { get; set; } = new();
        public List<AttendanceRecord>   RecentAttendance   { get; set; } = new();
        public List<LeaveRecord>        Leaves             { get; set; } = new();
        public List<PayrollRecord>      Payrolls           { get; set; } = new();
        public List<PerformanceReviewRecord> PerformanceReviews { get; set; } = new();
        public List<EmployeeDocument>   Documents          { get; set; } = new();

        public string UserRole           { get; set; } = "";
        public bool   IsCityWide         { get; set; } = false;
        public int    SessionSubCityId   { get; set; } = 0;
        public string SessionSubCityName { get; set; } = "";

        private bool IsAuthorized()
        {
            var role = (HttpContext.Session.GetString("UserRole") ?? "").ToLower();
            return role is "hr" or "cityhr" or "agency_hr" or "superadmin" or "manager" or "devadmin";
        }

        public IActionResult OnGet(int id)
        {
            if (!IsAuthorized()) return RedirectToPage("/Login");
            if (id <= 0)         return RedirectToPage("/Dashboard/HR/Employees");

            UserRole           = (HttpContext.Session.GetString("UserRole") ?? "").ToLower();
            SessionSubCityId   = HttpContext.Session.GetInt32("SubCityId") ?? 0;
            SessionSubCityName = HttpContext.Session.GetString("SubCityName") ?? "";
            IsCityWide         = RoleHelper.IsCityWideScope(UserRole, SessionSubCityId);

            using var db = new MySqlConnection(_cs);

            // Load employee
            Employee = db.QueryFirstOrDefault<EmployeeDto>(
                "SELECT * FROM employees WHERE id=@Id", new { Id = id })
                ?? new EmployeeDto();

            if (Employee.Id == 0)
                return RedirectToPage("/Dashboard/HR/Employees");

            // Role boundary validation: Sub-City HR can only view employees in their own sub-city
            if (!IsCityWide && !string.IsNullOrEmpty(SessionSubCityName))
            {
                bool matches = false;
                if (!string.IsNullOrEmpty(Employee.subcity) &&
                    string.Equals(Employee.subcity, SessionSubCityName, StringComparison.OrdinalIgnoreCase))
                {
                    matches = true;
                }
                else if (Employee.user_id.HasValue && Employee.user_id.Value > 0 && SessionSubCityId > 0)
                {
                    var empUserSubCityId = db.ExecuteScalar<int?>(
                        "SELECT sub_city_id FROM users WHERE id = @uid", new { uid = Employee.user_id.Value });
                    if (empUserSubCityId == SessionSubCityId)
                        matches = true;
                }

                if (!matches)
                {
                    TempData["Error"] = $"Access Denied: Employee #{Employee.Id} ({Employee.first_name} {Employee.last_name}) is outside your assigned Sub-City ({SessionSubCityName}).";
                    return RedirectToPage("/Dashboard/HR/Employees");
                }
            }

            // Recent attendance (last 10)
            RecentAttendance = db.Query<AttendanceRecord>(
                @"SELECT * FROM employee_attendance
                  WHERE employee_id=@Id ORDER BY date DESC LIMIT 10",
                new { Id = id }).ToList();

            // All leave records — guard against missing approved_by column
            var hasApprCol = db.ExecuteScalar<int>(
                @"SELECT COUNT(*) FROM INFORMATION_SCHEMA.COLUMNS
                  WHERE TABLE_SCHEMA=DATABASE() AND TABLE_NAME='employee_leaves' AND COLUMN_NAME='approved_by'");

            var leaveSql = hasApprCol > 0
                ? @"SELECT l.*,
                           (SELECT CONCAT(a.first_name,' ',a.last_name)
                            FROM employees a WHERE a.id = l.approved_by) AS approver_name
                    FROM employee_leaves l
                    WHERE l.employee_id=@Id ORDER BY l.created_at DESC"
                : @"SELECT l.*, '' AS approver_name
                    FROM employee_leaves l
                    WHERE l.employee_id=@Id ORDER BY l.created_at DESC";

            Leaves = db.Query<LeaveRecord>(leaveSql, new { Id = id }).ToList();

            // All payroll slips
            Payrolls = db.Query<PayrollRecord>(
                @"SELECT * FROM employee_payroll
                  WHERE employee_id=@Id
                  ORDER BY year DESC,
                    FIELD(month,'January','February','March','April','May','June',
                               'July','August','September','October','November','December')",
                new { Id = id }).ToList();

            // All performance reviews
            PerformanceReviews = db.Query<PerformanceReviewRecord>(
                @"SELECT pr.*, 
                         CONCAT(e.first_name,' ',e.last_name) AS EmployeeName,
                         e.department AS Department,
                         COALESCE(NULLIF(e.subcity,''), '') AS SubCity,
                         CONCAT(rv.first_name,' ',rv.last_name) AS ReviewerName
                  FROM employee_performance_reviews pr
                  JOIN employees e ON e.id = pr.employee_id
                  LEFT JOIN employees rv ON rv.id = pr.reviewed_by
                  WHERE pr.employee_id=@Id ORDER BY pr.created_at DESC",
                new { Id = id }).ToList();

            // All education documents
            Documents = db.Query<EmployeeDocument>(@"
                SELECT id, employee_id,
                       COALESCE(NULLIF(doc_label, ''), NULLIF(document_name, ''), NULLIF(file_name, ''), 'Document') AS DocLabel,
                       COALESCE(NULLIF(doc_type, ''), NULLIF(document_type, ''), 'Education') AS DocType,
                       COALESCE(NULLIF(file_name, ''), NULLIF(document_name, ''), 'file') AS FileName,
                       COALESCE(NULLIF(file_url, ''), NULLIF(file_path, ''), '') AS FileUrl,
                       COALESCE(file_size_kb, 0) AS FileSizeKb,
                       uploaded_at
                FROM employee_documents
                WHERE employee_id=@Id
                ORDER BY uploaded_at DESC", new { Id = id }).ToList();

            return Page();
        }

        public IActionResult OnPostDeleteDocument(int docId, int empId)
        {
            if (!IsAuthorized()) return RedirectToPage("/Login");
            using var db = new MySqlConnection(_cs);
            var doc = db.QueryFirstOrDefault<dynamic>(
                "SELECT COALESCE(NULLIF(file_url, ''), NULLIF(file_path, '')) AS file_url FROM employee_documents WHERE id=@Id", new { Id = docId });
            if (doc != null)
            {
                string fileUrl = (string?)doc.file_url ?? "";
                if (!string.IsNullOrEmpty(fileUrl))
                {
                    var diskPath = Path.Combine(Directory.GetCurrentDirectory(), "wwwroot",
                        fileUrl.TrimStart('/').Replace('/', Path.DirectorySeparatorChar));
                    if (System.IO.File.Exists(diskPath))
                        System.IO.File.Delete(diskPath);
                }
                db.Execute("DELETE FROM employee_documents WHERE id=@Id", new { Id = docId });
                TempData["Success"] = "Document deleted.";
            }
            return RedirectToPage(new { id = empId });
        }
    }
}
