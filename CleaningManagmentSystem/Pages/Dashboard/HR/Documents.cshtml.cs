using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using MySqlConnector;
using Dapper;
using CleaningManagmentSystem.Models;

namespace CleaningManagmentSystem.Pages.Dashboard.HR
{
    public class EmployeeDocumentDto
    {
        public int    Id              { get; set; }
        public int    EmployeeId      { get; set; }
        public string EmployeeName    { get; set; } = "";
        public string Department      { get; set; } = "";
        public string DocumentType    { get; set; } = "";
        public string DocumentName    { get; set; } = "";
        public string FilePath        { get; set; } = "";
        public string UploadedBy      { get; set; } = "";
        public DateTime UploadedAt    { get; set; }
        public string Notes           { get; set; } = "";
        public DateTime? ExpiryDate   { get; set; }
    }

    public class EmployeeSimpleDto
    {
        public int    Id         { get; set; }
        public string FirstName  { get; set; } = "";
        public string LastName   { get; set; } = "";
        public string Department { get; set; } = "";
        public string FullName => $"{FirstName} {LastName}";
    }

    public class DocumentsModel : PageModel
    {
        private readonly string _cs;
        private readonly IWebHostEnvironment _env;
        public DocumentsModel(IConfiguration cfg, IWebHostEnvironment env)
        {
            _cs = cfg.GetConnectionString("DefaultConnection") ?? "";
            _env = env;
        }

        public string UserRole           { get; set; } = "";
        public bool   IsCityWide         { get; set; }
        public int    SessionSubCityId   { get; set; }
        public string SessionSubCityName { get; set; } = "";
        public int    SessionUserId      { get; set; }

        public List<EmployeeDocumentDto> Documents   { get; set; } = new();
        public List<EmployeeSimpleDto>   AllEmployees{ get; set; } = new();
        public List<string>              DocTypes    { get; set; } = new();

        // Filter props
        [BindProperty(SupportsGet = true)]
        public int?    FilterEmployeeId { get; set; }

        [BindProperty(SupportsGet = true)]
        public string? FilterDocType    { get; set; }

        [BindProperty(SupportsGet = true)]
        public string? FilterDepartment { get; set; }

        [BindProperty(SupportsGet = true)]
        public string? SearchQuery      { get; set; }

        // Upload props
        [BindProperty]
        public int     EmployeeId       { get; set; }

        [BindProperty]
        public string  DocumentType     { get; set; } = "";

        [BindProperty]
        public string  DocumentName     { get; set; } = "";

        [BindProperty]
        public IFormFile? DocumentFile  { get; set; }

        [BindProperty]
        public string  Notes            { get; set; } = "";

        [BindProperty]
        public DateTime? ExpiryDate     { get; set; }

        private bool IsAuthorized() =>
            RoleHelper.IsHRRole(HttpContext.Session.GetString("UserRole") ?? "");

        public IActionResult OnGet()
        {
            if (!IsAuthorized()) return RedirectToPage("/Login");
            
            UserRole           = (HttpContext.Session.GetString("UserRole") ?? "").ToLower();
            SessionSubCityId   = HttpContext.Session.GetInt32("SubCityId") ?? 0;
            SessionSubCityName = HttpContext.Session.GetString("SubCityName") ?? "";
            SessionUserId      = HttpContext.Session.GetInt32("UserId") ?? 0;
            IsCityWide         = RoleHelper.IsCityWideScope(UserRole, SessionSubCityId);

            using var db = new MySqlConnection(_cs);
            
            // Load employees for dropdown
            var empP = new DynamicParameters();
            var empWhere = BuildEmpScope(empP);
            AllEmployees = db.Query<EmployeeSimpleDto>(
                $"SELECT id, first_name, last_name, department FROM employees e WHERE {empWhere} ORDER BY first_name", 
                empP).ToList();

            // Load document types
            DocTypes = new List<string>
            {
                "Contract", "ID Card", "Passport", "Education Certificate",
                "Medical Certificate", "Police Clearance", "Tax ID",
                "Bank Details", "Emergency Contact", "Training Certificate",
                "Performance Review", "Warning Letter", "Resignation Letter", "Other"
            };

            // Load documents with filters
            var p = new DynamicParameters();
            var conditions = new List<string> { empWhere };

            if (FilterEmployeeId.HasValue && FilterEmployeeId.Value > 0)
            {
                conditions.Add("d.employee_id = @FilterEmpId");
                p.Add("FilterEmpId", FilterEmployeeId.Value);
            }

            if (!string.IsNullOrEmpty(FilterDocType))
            {
                conditions.Add("d.document_type = @FilterType");
                p.Add("FilterType", FilterDocType);
            }

            if (!string.IsNullOrEmpty(FilterDepartment))
            {
                conditions.Add("e.department = @FilterDept");
                p.Add("FilterDept", FilterDepartment);
            }

            if (!string.IsNullOrEmpty(SearchQuery))
            {
                conditions.Add("(CONCAT(e.first_name, ' ', e.last_name) LIKE @Search OR d.document_name LIKE @Search OR d.document_type LIKE @Search)");
                p.Add("Search", $"%{SearchQuery}%");
            }

            // Merge employee parameters
            foreach (var name in empP.ParameterNames)
                p.Add(name, empP.Get<object>(name));

            Documents = db.Query<EmployeeDocumentDto>($@"
                SELECT d.id, d.employee_id, 
                       CONCAT(e.first_name, ' ', e.last_name) AS employee_name,
                       e.department,
                       COALESCE(NULLIF(d.document_type, ''), NULLIF(d.doc_type, ''), 'Education') AS document_type,
                       COALESCE(NULLIF(d.document_name, ''), NULLIF(d.doc_label, ''), NULLIF(d.file_name, ''), 'Document') AS document_name,
                       COALESCE(NULLIF(d.file_path, ''), NULLIF(d.file_url, ''), '') AS file_path,
                       COALESCE(NULLIF(d.uploaded_by, ''), 'HR') AS uploaded_by,
                       d.uploaded_at, d.notes, d.expiry_date
                FROM employee_documents d
                JOIN employees e ON e.id = d.employee_id
                WHERE {string.Join(" AND ", conditions)}
                ORDER BY d.uploaded_at DESC", p).ToList();

            return Page();
        }

        public async Task<IActionResult> OnPostUploadAsync()
        {
            if (!IsAuthorized()) return RedirectToPage("/Login");
            
            SessionUserId      = HttpContext.Session.GetInt32("UserId") ?? 0;
            SessionSubCityName = HttpContext.Session.GetString("SubCityName") ?? "";
            SessionSubCityId   = HttpContext.Session.GetInt32("SubCityId") ?? 0;
            UserRole           = (HttpContext.Session.GetString("UserRole") ?? "").ToLower();
            IsCityWide         = RoleHelper.IsCityWideScope(UserRole, SessionSubCityId);

            if (EmployeeId <= 0 || DocumentFile == null || string.IsNullOrEmpty(DocumentType))
            {
                TempData["Error"] = "Please select an employee, document type, and file.";
                return RedirectToPage();
            }

            if (DocumentFile.Length > 5 * 1024 * 1024)
            {
                TempData["Error"] = "File size cannot exceed 5 MB.";
                return RedirectToPage();
            }

            using var db = new MySqlConnection(_cs);
            
            // Verify employee access
            var empP = new DynamicParameters();
            var empWhere = BuildEmpScope(empP);
            empP.Add("EmpId", EmployeeId);
            var hasAccess = db.ExecuteScalar<int>(
                $"SELECT COUNT(*) FROM employees e WHERE e.id = @EmpId AND {empWhere}", empP) > 0;

            if (!hasAccess)
            {
                TempData["Error"] = "You don't have access to this employee.";
                return RedirectToPage();
            }

            try
            {
                // Save file
                var uploadsFolder = Path.Combine(_env.WebRootPath ?? Path.Combine(Directory.GetCurrentDirectory(), "wwwroot"), "uploads", "employee_documents");
                if (!Directory.Exists(uploadsFolder))
                    Directory.CreateDirectory(uploadsFolder);

                var ext = Path.GetExtension(DocumentFile.FileName).ToLowerInvariant();
                var uniqueFileName = $"{EmployeeId}_{DateTime.Now:yyyyMMddHHmmss}_{Guid.NewGuid():N}{ext}";
                var filePath = Path.Combine(uploadsFolder, uniqueFileName);

                using (var fileStream = new FileStream(filePath, FileMode.Create))
                {
                    await DocumentFile.CopyToAsync(fileStream);
                }

                var relativeFilePath = $"/uploads/employee_documents/{uniqueFileName}";

                // Save to database
                var docName = string.IsNullOrEmpty(DocumentName) ? Path.GetFileNameWithoutExtension(DocumentFile.FileName) : DocumentName;
                var currentUser = HttpContext.Session.GetString("UserName") ?? "HR";
                
                db.Execute(@"
                    INSERT INTO employee_documents 
                    (employee_id, document_type, document_name, file_path, uploaded_by, uploaded_at, notes, expiry_date,
                     doc_type, doc_label, file_name, file_url, file_size_kb)
                    VALUES (@EmpId, @Type, @Name, @Path, @UploadedBy, NOW(), @Notes, @Expiry,
                            @Type, @Name, @OrigName, @Path, @SizeKb)",
                    new
                    {
                        EmpId      = EmployeeId,
                        Type       = DocumentType,
                        Name       = docName,
                        Path       = relativeFilePath,
                        UploadedBy = currentUser,
                        Notes      = Notes ?? "",
                        Expiry     = ExpiryDate,
                        OrigName   = DocumentFile.FileName,
                        SizeKb     = (int)(DocumentFile.Length / 1024)
                    });

                TempData["Success"] = $"Document '{docName}' uploaded successfully.";
            }
            catch (Exception ex)
            {
                TempData["Error"] = $"Failed to upload document: {ex.Message}";
            }

            return RedirectToPage();
        }

        public IActionResult OnPostDelete(int id)
        {
            if (!IsAuthorized()) return RedirectToPage("/Login");
            
            SessionUserId      = HttpContext.Session.GetInt32("UserId") ?? 0;
            SessionSubCityName = HttpContext.Session.GetString("SubCityName") ?? "";
            SessionSubCityId   = HttpContext.Session.GetInt32("SubCityId") ?? 0;
            UserRole           = (HttpContext.Session.GetString("UserRole") ?? "").ToLower();
            IsCityWide         = RoleHelper.IsCityWideScope(UserRole, SessionSubCityId);

            using var db = new MySqlConnection(_cs);
            
            // Verify access
            var empP = new DynamicParameters();
            var empWhere = BuildEmpScope(empP);
            empP.Add("DocId", id);
            
            var doc = db.QueryFirstOrDefault<dynamic>($@"
                SELECT d.id, d.employee_id, 
                       COALESCE(NULLIF(d.file_path, ''), NULLIF(d.file_url, '')) AS file_path, 
                       COALESCE(NULLIF(d.document_name, ''), NULLIF(d.doc_label, ''), NULLIF(d.file_name, ''), 'Document') AS document_name
                FROM employee_documents d
                JOIN employees e ON e.id = d.employee_id
                WHERE d.id = @DocId AND {empWhere}", empP);

            if (doc == null)
            {
                TempData["Error"] = "Document not found or you don't have access.";
                return RedirectToPage();
            }

            try
            {
                string filePath = (string)doc.file_path;
                string docName = (string)doc.document_name;

                // Delete file from disk
                if (!string.IsNullOrEmpty(filePath))
                {
                    var cleanRelative = filePath.TrimStart('/').Replace('/', Path.DirectorySeparatorChar);
                    if (cleanRelative.StartsWith("wwwroot" + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
                        cleanRelative = cleanRelative.Substring(8);

                    var fullPath = Path.Combine(_env.WebRootPath ?? Path.Combine(Directory.GetCurrentDirectory(), "wwwroot"), cleanRelative);
                    if (System.IO.File.Exists(fullPath))
                        System.IO.File.Delete(fullPath);
                }

                // Delete from database
                db.Execute("DELETE FROM employee_documents WHERE id = @Id", new { Id = id });

                TempData["Success"] = $"Document '{docName}' deleted successfully.";
            }
            catch (Exception ex)
            {
                TempData["Error"] = $"Failed to delete document: {ex.Message}";
            }

            return RedirectToPage();
        }

        public IActionResult OnGetViewFile(int id)
        {
            if (!IsAuthorized()) return Content("Unauthorized");

            SessionSubCityName = HttpContext.Session.GetString("SubCityName") ?? "";
            SessionSubCityId   = HttpContext.Session.GetInt32("SubCityId") ?? 0;
            UserRole           = (HttpContext.Session.GetString("UserRole") ?? "").ToLower();
            IsCityWide         = RoleHelper.IsCityWideScope(UserRole, SessionSubCityId);

            using var db = new MySqlConnection(_cs);
            
            var empP = new DynamicParameters();
            var empWhere = BuildEmpScope(empP);
            empP.Add("DocId", id);
            
            var doc = db.QueryFirstOrDefault<dynamic>($@"
                SELECT d.id, 
                       COALESCE(NULLIF(d.file_path, ''), NULLIF(d.file_url, '')) AS file_path, 
                       COALESCE(NULLIF(d.document_name, ''), NULLIF(d.doc_label, ''), NULLIF(d.file_name, ''), 'Document') AS document_name
                FROM employee_documents d
                JOIN employees e ON e.id = d.employee_id
                WHERE d.id = @DocId AND {empWhere}", empP);

            if (doc == null || string.IsNullOrWhiteSpace((string?)doc.file_path))
                return Content("Document not found");

            string filePath = (string)doc.file_path;
            string docName = (string)doc.document_name;

            // Build full path
            var cleanRelative = filePath.TrimStart('/').Replace('/', Path.DirectorySeparatorChar);
            if (cleanRelative.StartsWith("wwwroot" + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
                cleanRelative = cleanRelative.Substring(8);

            var fullPath = Path.Combine(_env.WebRootPath ?? Path.Combine(Directory.GetCurrentDirectory(), "wwwroot"), cleanRelative);

            if (!System.IO.File.Exists(fullPath))
            {
                var fallback = Path.Combine(Directory.GetCurrentDirectory(), "wwwroot", cleanRelative);
                if (System.IO.File.Exists(fallback))
                    fullPath = fallback;
                else
                    return Content($"File not found on server: {Path.GetFileName(fullPath)}");
            }

            var ext = Path.GetExtension(fullPath).ToLowerInvariant();
            var contentType = ext switch
            {
                ".pdf" => "application/pdf",
                ".jpg" or ".jpeg" => "image/jpeg",
                ".png" => "image/png",
                ".gif" => "image/gif",
                ".webp" => "image/webp",
                ".doc" => "application/msword",
                ".docx" => "application/vnd.openxmlformats-officedocument.wordprocessingml.document",
                ".xls" => "application/vnd.ms-excel",
                ".xlsx" => "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
                _ => "application/octet-stream"
            };

            var downloadFileName = docName;
            if (!string.IsNullOrEmpty(ext) && !downloadFileName.EndsWith(ext, StringComparison.OrdinalIgnoreCase))
                downloadFileName += ext;

            var fileStream = new FileStream(fullPath, FileMode.Open, FileAccess.Read, FileShare.Read);
            if (ext is ".pdf" or ".jpg" or ".jpeg" or ".png" or ".gif" or ".webp")
            {
                Response.Headers["Content-Disposition"] = $"inline; filename=\"{downloadFileName}\"";
                return File(fileStream, contentType);
            }
            return File(fileStream, contentType, downloadFileName);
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
