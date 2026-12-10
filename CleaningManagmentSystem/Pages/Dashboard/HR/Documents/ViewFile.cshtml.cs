using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using MySqlConnector;
using Dapper;
using CleaningManagmentSystem.Models;

namespace CleaningManagmentSystem.Pages.Dashboard.HR.Documents
{
    public class ViewFileModel : PageModel
    {
        private readonly string _cs;
        private readonly IWebHostEnvironment _env;

        public ViewFileModel(IConfiguration cfg, IWebHostEnvironment env)
        {
            _cs = cfg.GetConnectionString("DefaultConnection") ?? "";
            _env = env;
        }

        public string ErrorMessage { get; set; } = "Document not found.";

        private bool IsAuthorized()
        {
            var role = (HttpContext.Session.GetString("UserRole") ?? "").ToLower();
            return RoleHelper.IsHRRole(role) || role is "manager" or "superadmin" or "devadmin";
        }

        public IActionResult OnGet(int? id)
        {
            if (!IsAuthorized())
            {
                ErrorMessage = "Unauthorized: You do not have permission to view this document.";
                Response.StatusCode = 403;
                return Page();
            }

            if (!id.HasValue || id.Value <= 0)
            {
                ErrorMessage = "Invalid document ID requested.";
                Response.StatusCode = 400;
                return Page();
            }

            var sessionSubCityName = HttpContext.Session.GetString("SubCityName") ?? "";
            var sessionSubCityId   = HttpContext.Session.GetInt32("SubCityId") ?? 0;
            var userRole           = (HttpContext.Session.GetString("UserRole") ?? "").ToLower();
            var isCityWide         = RoleHelper.IsCityWideScope(userRole, sessionSubCityId);

            using var db = new MySqlConnection(_cs);
            var empP = new DynamicParameters();
            empP.Add("DocId", id.Value);

            string empWhere;
            if (!isCityWide)
            {
                empP.Add("scName", sessionSubCityName);
                empP.Add("scId", sessionSubCityId);
                empWhere = "(e.subcity=@scName OR e.user_id IN (SELECT id FROM users WHERE sub_city_id=@scId))";
            }
            else if (userRole == "cityhr")
            {
                empWhere = "(e.user_id IN (SELECT id FROM users WHERE sub_city_id IS NULL OR sub_city_id=0) OR (e.user_id IS NULL AND (e.subcity IS NULL OR e.subcity='' OR e.subcity='City-Wide')))";
            }
            else
            {
                empWhere = "1=1";
            }

            var doc = db.QueryFirstOrDefault<dynamic>($@"
                SELECT d.id,
                       COALESCE(NULLIF(d.file_path, ''), NULLIF(d.file_url, '')) AS file_path,
                       COALESCE(NULLIF(d.document_name, ''), NULLIF(d.doc_label, ''), NULLIF(d.file_name, ''), 'Document') AS document_name,
                       COALESCE(NULLIF(d.document_type, ''), NULLIF(d.doc_type, ''), 'Education') AS document_type
                FROM employee_documents d
                JOIN employees e ON e.id = d.employee_id
                WHERE d.id = @DocId AND {empWhere}", empP);

            if (doc == null || string.IsNullOrWhiteSpace((string?)doc.file_path))
            {
                ErrorMessage = $"Document #{id.Value} not found or you don't have permission to access it.";
                Response.StatusCode = 404;
                return Page();
            }

            string filePath = (string)doc.file_path;
            string docName = (string)doc.document_name;

            // Normalize path
            var cleanRelative = filePath.TrimStart('/').Replace('/', Path.DirectorySeparatorChar);
            if (cleanRelative.StartsWith("wwwroot" + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
            {
                cleanRelative = cleanRelative.Substring(8);
            }

            var fullPath = Path.Combine(_env.WebRootPath ?? Path.Combine(Directory.GetCurrentDirectory(), "wwwroot"), cleanRelative);

            if (!System.IO.File.Exists(fullPath))
            {
                // Try fallback paths
                var fallback = Path.Combine(Directory.GetCurrentDirectory(), "wwwroot", cleanRelative);
                if (System.IO.File.Exists(fallback))
                {
                    fullPath = fallback;
                }
                else
                {
                    ErrorMessage = $"File '{Path.GetFileName(fullPath)}' could not be found on the server storage.";
                    Response.StatusCode = 404;
                    return Page();
                }
            }

            var ext = Path.GetExtension(fullPath).ToLowerInvariant();
            var contentType = ext switch
            {
                ".pdf" => "application/pdf",
                ".jpg" or ".jpeg" => "image/jpeg",
                ".png" => "image/png",
                ".gif" => "image/gif",
                ".webp" => "image/webp",
                ".svg" => "image/svg+xml",
                ".doc" => "application/msword",
                ".docx" => "application/vnd.openxmlformats-officedocument.wordprocessingml.document",
                ".xls" => "application/vnd.ms-excel",
                ".xlsx" => "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
                ".ppt" => "application/vnd.ms-powerpoint",
                ".pptx" => "application/vnd.openxmlformats-officedocument.presentationml.presentation",
                ".txt" => "text/plain",
                _ => "application/octet-stream"
            };

            var downloadFileName = docName;
            if (!string.IsNullOrEmpty(ext) && !downloadFileName.EndsWith(ext, StringComparison.OrdinalIgnoreCase))
            {
                downloadFileName += ext;
            }

            // Return file stream
            var fileStream = new FileStream(fullPath, FileMode.Open, FileAccess.Read, FileShare.Read);
            if (ext is ".pdf" or ".jpg" or ".jpeg" or ".png" or ".gif" or ".webp" or ".svg" or ".txt")
            {
                Response.Headers["Content-Disposition"] = $"inline; filename=\"{downloadFileName}\"";
                return File(fileStream, contentType);
            }

            return File(fileStream, contentType, downloadFileName);
        }
    }
}
