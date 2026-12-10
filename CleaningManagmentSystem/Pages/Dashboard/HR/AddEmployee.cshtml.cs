using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using MySqlConnector;
using Dapper;
using CleaningManagmentSystem.Models;
using System.ComponentModel.DataAnnotations;

namespace CleaningManagmentSystem.Pages.Dashboard.HR
{
    public class ExistingEmployeeDocDto
    {
        public int      Id         { get; set; }
        public int      EmployeeId { get; set; }
        public string   DocType    { get; set; } = "Education";
        public string   DocLabel   { get; set; } = "";
        public string   FileName   { get; set; } = "";
        public string   FileUrl    { get; set; } = "";
        public int      FileSizeKb { get; set; }
        public DateTime UploadedAt { get; set; }

        public string Icon => System.IO.Path.GetExtension(FileName).ToLower() switch
        {
            ".pdf"             => "bi-file-earmark-pdf text-danger",
            ".doc" or ".docx"  => "bi-file-earmark-word text-primary",
            ".xls" or ".xlsx"  => "bi-file-earmark-excel text-success",
            ".jpg" or ".jpeg" or ".png" or ".webp" or ".gif" => "bi-file-earmark-image text-info",
            _                  => "bi-file-earmark text-secondary"
        };
    }

    public class AddEmployeeModel : PageModel
    {
        private readonly string _cs;
        private readonly IWebHostEnvironment _env;

        public AddEmployeeModel(IConfiguration cfg, IWebHostEnvironment env)
        {
            _cs = cfg.GetConnectionString("DefaultConnection") ?? "";
            _env = env;
        }

        // ── Scope & Role ──────────────────────────────────────────────────────
        public string UserRole           { get; set; } = "";
        public bool   IsCityWide         { get; set; }
        public int    SessionSubCityId   { get; set; }
        public string SessionSubCityName { get; set; } = "";
        public List<dynamic> SubCities   { get; set; } = new();

        // ── Form Binding Properties ──────────────────────────────────────────
        [BindProperty]
        public Employee Employee { get; set; } = new();
        
        [BindProperty]
        public IFormFile? PhotoFile { get; set; }
        
        [BindProperty]
        public List<IFormFile>? DocumentFiles { get; set; }
        
        [BindProperty]
        public List<string>? DocumentLabels { get; set; }
        
        [BindProperty]
        public List<string>? DocumentTypes { get; set; }

        [BindProperty]
        public bool IsEditMode { get; set; } = false;

        // ── Validation & UI State ────────────────────────────────────────────
        public List<string> ValidationErrors { get; set; } = new();
        public List<ExistingEmployeeDocDto> ExistingDocuments { get; set; } = new();
        public string FormTitle => IsEditMode ? "Edit Employee" : "Register New Employee";
        public string SubmitButtonText => IsEditMode ? "Update Employee" : "Register Employee";

        private bool IsAuthorized()
        {
            var role = (HttpContext.Session.GetString("UserRole") ?? "").ToLower();
            return RoleHelper.IsHRRole(role) || role is "manager" or "superadmin" or "devadmin";
        }

        public async Task<IActionResult> OnGetAsync(int? id = null)
        {
            if (!IsAuthorized()) return RedirectToPage("/Login");

            await LoadUserScopeAsync();
            await LoadSubCitiesAsync();

            if (id.HasValue && id.Value > 0)
            {
                IsEditMode = true;
                await LoadEmployeeForEditAsync(id.Value);
                if (Employee.Id == 0)
                {
                    TempData["Error"] = "Employee not found.";
                    return RedirectToPage("/Dashboard/HR/Employees");
                }
                await LoadExistingDocumentsAsync(id.Value);
            }
            else
            {
                IsEditMode = false;
                // Initialize new employee with defaults
                Employee = new Employee
                {
                    EmploymentStatus = "Active",
                    EmploymentType = "Full-Time",
                    Nationality = "Ethiopian",
                    DisabilityStatus = "None",
                    HireDate = DateTime.Today,
                    CreatedAt = DateTime.Now,
                    UpdatedAt = DateTime.Now
                };

                // Set subcity if user is not city-wide
                if (!IsCityWide && !string.IsNullOrEmpty(SessionSubCityName))
                {
                    Employee.Subcity = SessionSubCityName;
                }
            }

            return Page();
        }

        public async Task<IActionResult> OnPostAsync(int? id = null)
        {
            if (!IsAuthorized()) return RedirectToPage("/Login");

            await LoadUserScopeAsync();

            // Detect edit mode
            if (id.HasValue && id.Value > 0)
            {
                IsEditMode = true;
                if (Employee.Id <= 0) Employee.Id = id.Value;
            }
            else if (Employee.Id > 0)
            {
                IsEditMode = true;
            }

            // Server-side validation
            ValidationErrors = ValidateEmployee();
            if (ValidationErrors.Any())
            {
                await LoadSubCitiesAsync();
                if (IsEditMode && Employee.Id > 0)
                {
                    await LoadExistingDocumentsAsync(Employee.Id);
                }
                return Page();
            }

            try
            {
                if (IsEditMode)
                {
                    await UpdateEmployeeAsync();
                    TempData["Success"] = $"Employee {Employee.FullName} updated successfully.";
                }
                else
                {
                    await CreateEmployeeAsync();
                    TempData["Success"] = $"Employee {Employee.FullName} registered successfully (Code: {Employee.EmployeeCode}).";
                }

                return RedirectToPage("/Dashboard/HR/Employees");
            }
            catch (Exception ex)
            {
                TempData["Error"] = $"Error saving employee: {ex.Message}";
                await LoadSubCitiesAsync();
                if (IsEditMode && Employee.Id > 0)
                {
                    await LoadExistingDocumentsAsync(Employee.Id);
                }
                return Page();
            }
        }

        public async Task<IActionResult> OnPostDeleteDocumentAsync(int docId, int empId)
        {
            if (!IsAuthorized()) return new JsonResult(new { success = false, message = "Unauthorized" });

            try
            {
                using var db = new MySqlConnection(_cs);
                await db.OpenAsync();

                var doc = await db.QueryFirstOrDefaultAsync<dynamic>(@"
                    SELECT id, 
                           COALESCE(NULLIF(file_path, ''), NULLIF(file_url, '')) AS file_path
                    FROM employee_documents
                    WHERE id = @DocId AND employee_id = @EmpId", new { DocId = docId, EmpId = empId });

                if (doc != null)
                {
                    string filePath = (string?)doc.file_path ?? "";
                    if (!string.IsNullOrEmpty(filePath))
                    {
                        var cleanRelative = filePath.TrimStart('/').Replace('/', Path.DirectorySeparatorChar);
                        if (cleanRelative.StartsWith("wwwroot" + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
                            cleanRelative = cleanRelative.Substring(8);

                        var fullPath = Path.Combine(_env.WebRootPath ?? Path.Combine(Directory.GetCurrentDirectory(), "wwwroot"), cleanRelative);
                        if (System.IO.File.Exists(fullPath))
                            System.IO.File.Delete(fullPath);
                    }

                    await db.ExecuteAsync("DELETE FROM employee_documents WHERE id = @Id", new { Id = docId });
                    return new JsonResult(new { success = true, message = "Document deleted successfully." });
                }

                return new JsonResult(new { success = false, message = "Document not found." });
            }
            catch (Exception ex)
            {
                return new JsonResult(new { success = false, message = ex.Message });
            }
        }

        private async Task<string> SaveUploadAsync(IFormFile file, string subFolder)
        {
            var webRoot = _env.WebRootPath ?? Path.Combine(Directory.GetCurrentDirectory(), "wwwroot");
            var uploadsDir = Path.Combine(webRoot, "uploads", subFolder);
            if (!Directory.Exists(uploadsDir))
                Directory.CreateDirectory(uploadsDir);

            var ext      = Path.GetExtension(file.FileName).ToLowerInvariant();
            var fileName = $"{Guid.NewGuid()}{ext}";
            var filePath = Path.Combine(uploadsDir, fileName);

            using (var stream = System.IO.File.Create(filePath))
                await file.CopyToAsync(stream);

            return $"/uploads/{subFolder}/{fileName}";
        }

        private async Task LoadUserScopeAsync()
        {
            UserRole           = (HttpContext.Session.GetString("UserRole") ?? "").ToLower();
            SessionSubCityId   = HttpContext.Session.GetInt32("SubCityId") ?? 0;
            SessionSubCityName = HttpContext.Session.GetString("SubCityName") ?? "";
            IsCityWide         = RoleHelper.IsCityWideScope(UserRole, SessionSubCityId);
        }

        private async Task LoadSubCitiesAsync()
        {
            if (IsCityWide)
            {
                try
                {
                    using var db = new MySqlConnection(_cs);
                    await db.OpenAsync();
                    SubCities = (await db.QueryAsync<dynamic>(
                        "SELECT id, name, code FROM sub_cities WHERE is_active=1 ORDER BY name")).ToList();
                }
                catch { }
            }
        }

        private async Task LoadExistingDocumentsAsync(int empId)
        {
            try
            {
                using var db = new MySqlConnection(_cs);
                await db.OpenAsync();

                var docs = await db.QueryAsync<dynamic>(@"
                    SELECT id, employee_id,
                           COALESCE(NULLIF(document_type, ''), NULLIF(doc_type, ''), 'Education') AS doc_type,
                           COALESCE(NULLIF(document_name, ''), NULLIF(doc_label, ''), NULLIF(file_name, ''), 'Document') AS doc_label,
                           COALESCE(NULLIF(file_name, ''), NULLIF(document_name, ''), 'file') AS file_name,
                           COALESCE(NULLIF(file_path, ''), NULLIF(file_url, ''), '') AS file_url,
                           COALESCE(file_size_kb, 0) AS file_size_kb,
                           uploaded_at
                    FROM employee_documents
                    WHERE employee_id = @EmpId
                    ORDER BY uploaded_at DESC", new { EmpId = empId });

                ExistingDocuments = docs.Select(d => new ExistingEmployeeDocDto
                {
                    Id = d.id,
                    EmployeeId = d.employee_id,
                    DocType = d.doc_type,
                    DocLabel = d.doc_label,
                    FileName = d.file_name,
                    FileUrl = d.file_url,
                    FileSizeKb = (int)d.file_size_kb,
                    UploadedAt = (DateTime)d.uploaded_at
                }).ToList();
            }
            catch { }
        }

        private async Task SaveDocumentsAsync(MySqlConnection db, int empId, MySqlTransaction transaction)
        {
            if (DocumentFiles?.Any() != true) return;

            var currentUser = HttpContext.Session.GetString("UserName") ?? "System";

            for (int i = 0; i < DocumentFiles.Count; i++)
            {
                var file = DocumentFiles[i];
                if (file == null || file.Length == 0) continue;

                var label = (DocumentLabels != null && i < DocumentLabels.Count && !string.IsNullOrWhiteSpace(DocumentLabels[i]))
                    ? DocumentLabels[i]
                    : Path.GetFileNameWithoutExtension(file.FileName);

                var docType = (DocumentTypes != null && i < DocumentTypes.Count && !string.IsNullOrWhiteSpace(DocumentTypes[i]))
                    ? DocumentTypes[i]
                    : "Education";

                var fileUrl = await SaveUploadAsync(file, "employee-docs");

                await db.ExecuteAsync(@"
                    INSERT INTO employee_documents (
                        employee_id, document_type, document_name, file_path, uploaded_by, uploaded_at,
                        doc_type, doc_label, file_name, file_url, file_size_kb
                    ) VALUES (
                        @EmpId, @DocType, @Label, @FileUrl, @UploadedBy, NOW(),
                        @DocType, @Label, @FileName, @FileUrl, @FileSizeKb
                    )", new
                    {
                        EmpId      = empId,
                        DocType    = docType,
                        Label      = label,
                        FileName   = file.FileName,
                        FileUrl    = fileUrl,
                        UploadedBy = currentUser,
                        FileSizeKb = (int)(file.Length / 1024)
                    }, transaction: transaction);
            }
        }

        private async Task LoadEmployeeForEditAsync(int id)
        {
            try
            {
                using var db = new MySqlConnection(_cs);
                await db.OpenAsync();
                var empData = await db.QueryFirstOrDefaultAsync(@"
                    SELECT * FROM employees WHERE id = @Id", new { Id = id });

                if (empData != null)
                {
                    Employee = MapDynamicToEmployee(empData);
                    IsEditMode = true;
                }
            }
            catch (Exception ex)
            {
                TempData["Error"] = $"Error loading employee: {ex.Message}";
            }
        }

        private Employee MapDynamicToEmployee(dynamic data)
        {
            return new Employee
            {
                Id = data.id ?? 0,
                EmployeeCode = data.employee_code ?? "",
                FirstName = data.first_name ?? "",
                LastName = data.last_name ?? "",
                MiddleName = data.middle_name ?? "",
                Gender = data.gender ?? "",
                DateOfBirth = data.date_of_birth,
                Nationality = data.nationality ?? "Ethiopian",
                Religion = data.religion ?? "",
                MaritalStatus = data.marital_status ?? "",
                BloodType = data.blood_type ?? "",
                DisabilityStatus = data.disability_status ?? "None",
                NationalId = data.national_id ?? "",
                PhoneNumber = data.phone_number ?? "",
                EmailAddress = data.email_address ?? "",
                Region = data.region ?? "",
                City = data.city ?? "",
                Subcity = data.subcity ?? "",
                Address = data.address ?? "",
                EmergencyContact = data.emergency_contact ?? "",
                EmergencyContactPhone = data.emergency_contact_phone ?? "",
                EmergencyContactRelation = data.emergency_contact_relation ?? "",
                SecondEmergencyContact = data.second_emergency_contact ?? "",
                SecondEmergencyPhone = data.second_emergency_phone ?? "",
                SecondEmergencyRelation = data.second_emergency_relation ?? "",
                Department = data.department ?? "",
                Position = data.position ?? "",
                Role = data.role ?? "",
                JobGrade = data.job_grade ?? "",
                EmploymentType = data.employment_type ?? "Full-Time",
                HireDate = data.hire_date,
                ContractEndDate = data.contract_end_date,
                EmploymentStatus = data.employment_status ?? "Active",
                WorkLocation = data.work_location ?? "",
                SupervisorId = data.supervisor_id,
                HighestEducation = data.highest_education ?? "",
                FieldOfStudy = data.field_of_study ?? "",
                Institution = data.institution ?? "",
                GraduationYear = data.graduation_year,
                Skills = data.skills ?? "",
                Salary = data.salary ?? 0m,
                BankAccount = data.bank_account ?? "",
                BankName = data.bank_name ?? "",
                TaxId = data.tax_id ?? "",
                PensionId = data.pension_id ?? "",
                PhotoUrl = data.photo_url ?? "",
                EducationCertificateUrl = data.education_certificate_url ?? "",
                UserId = data.user_id,
                Notes = data.notes ?? "",
                CreatedAt = data.created_at ?? DateTime.Now,
                UpdatedAt = data.updated_at ?? DateTime.Now,
                CreatedBy = data.created_by ?? "",
                UpdatedBy = data.updated_by ?? ""
            };
        }

        private List<string> ValidateEmployee()
        {
            var errors = new List<string>();

            // Use the Employee model's built-in validation
            var modelErrors = Employee.Validate();
            errors.AddRange(modelErrors);

            // Additional business logic validation
            if (IsEditMode && Employee.Id <= 0)
            {
                errors.Add("Invalid employee ID for update operation.");
            }

            if (!IsCityWide && string.IsNullOrEmpty(Employee.Subcity))
            {
                Employee.Subcity = SessionSubCityName;
            }

            // Photo file validation
            if (PhotoFile != null)
            {
                var allowedImageTypes = new[] { ".jpg", ".jpeg", ".png", ".gif", ".webp" };
                var fileExt = Path.GetExtension(PhotoFile.FileName).ToLowerInvariant();
                
                if (!allowedImageTypes.Contains(fileExt))
                {
                    errors.Add("Photo must be in JPG, PNG, GIF, or WebP format.");
                }

                if (PhotoFile.Length > 2 * 1024 * 1024) // 2MB
                {
                    errors.Add("Photo file size cannot exceed 2MB.");
                }
            }

            // Document files validation (max 5 MB each, max 50 MB total)
            if (DocumentFiles?.Any() == true)
            {
                var allowedDocTypes = new[] { ".pdf", ".doc", ".docx", ".jpg", ".jpeg", ".png", ".gif", ".webp" };
                long totalBytes = 0;

                for (int i = 0; i < DocumentFiles.Count; i++)
                {
                    var file = DocumentFiles[i];
                    if (file == null || file.Length == 0) continue;

                    totalBytes += file.Length;

                    var fileExt = Path.GetExtension(file.FileName).ToLowerInvariant();
                    
                    if (!allowedDocTypes.Contains(fileExt))
                    {
                        errors.Add($"Document '{file.FileName}' has unsupported file type. Allowed: PDF, Word, or image files (JPG, PNG, WebP).");
                    }

                    if (file.Length > 5 * 1024 * 1024) // 5MB per file
                    {
                        errors.Add($"Document '{file.FileName}' ({file.Length / (1024 * 1024.0):F1} MB) exceeds the 5MB per file limit.");
                    }
                }

                if (totalBytes > 50 * 1024 * 1024) // 50MB total
                {
                    errors.Add($"Total document upload size ({totalBytes / (1024 * 1024.0):F1} MB) exceeds the 50MB total limit.");
                }
            }

            return errors;
        }

        private async Task CreateEmployeeAsync()
        {
            using var db = new MySqlConnection(_cs);
            await db.OpenAsync();
            using var transaction = await db.BeginTransactionAsync();

            try
            {
                // Generate employee code
                var count = await db.QueryFirstOrDefaultAsync<int>(
                    "SELECT COUNT(*) FROM employees", transaction: transaction) + 1;
                Employee.EmployeeCode = $"EMP-{count:D4}";

                // Handle photo upload
                if (PhotoFile != null && PhotoFile.Length > 0)
                {
                    Employee.PhotoUrl = await SaveUploadAsync(PhotoFile, "employees");
                }

                // Set audit fields
                var currentUser = HttpContext.Session.GetString("UserName") ?? "System";
                Employee.CreatedBy = currentUser;
                Employee.UpdatedBy = currentUser;
                Employee.CreatedAt = DateTime.Now;
                Employee.UpdatedAt = DateTime.Now;

                // Insert employee record
                var empId = await db.QueryFirstOrDefaultAsync<int>(@"
                    INSERT INTO employees (
                        employee_code, first_name, last_name, middle_name,
                        gender, date_of_birth, nationality, religion, marital_status, blood_type, disability_status, national_id,
                        phone_number, email_address, region, city, subcity, address,
                        emergency_contact, emergency_contact_phone, emergency_contact_relation,
                        second_emergency_contact, second_emergency_phone, second_emergency_relation,
                        department, position, role, job_grade, employment_type, hire_date, contract_end_date, employment_status, work_location, supervisor_id,
                        highest_education, field_of_study, institution, graduation_year, skills,
                        salary, bank_account, bank_name, tax_id, pension_id,
                        photo_url, education_certificate_url, user_id, notes,
                        sub_city_id,
                        created_at, updated_at, created_by, updated_by
                    ) VALUES (
                        @EmployeeCode, @FirstName, @LastName, @MiddleName,
                        @Gender, @DateOfBirth, @Nationality, @Religion, @MaritalStatus, @BloodType, @DisabilityStatus, @NationalId,
                        @PhoneNumber, @EmailAddress, @Region, @City, @Subcity, @Address,
                        @EmergencyContact, @EmergencyContactPhone, @EmergencyContactRelation,
                        @SecondEmergencyContact, @SecondEmergencyPhone, @SecondEmergencyRelation,
                        @Department, @Position, @Role, @JobGrade, @EmploymentType, @HireDate, @ContractEndDate, @EmploymentStatus, @WorkLocation, @SupervisorId,
                        @HighestEducation, @FieldOfStudy, @Institution, @GraduationYear, @Skills,
                        @Salary, @BankAccount, @BankName, @TaxId, @PensionId,
                        @PhotoUrl, @EducationCertificateUrl, @UserId, @Notes,
                        @SubCityId,
                        @CreatedAt, @UpdatedAt, @CreatedBy, @UpdatedBy
                    ); SELECT LAST_INSERT_ID();",
                    new {
                        Employee.EmployeeCode, Employee.FirstName, Employee.LastName, Employee.MiddleName,
                        Employee.Gender, Employee.DateOfBirth, Employee.Nationality, Employee.Religion, Employee.MaritalStatus, Employee.BloodType, Employee.DisabilityStatus, Employee.NationalId,
                        Employee.PhoneNumber, Employee.EmailAddress, Employee.Region, Employee.City, Employee.Subcity, Employee.Address,
                        Employee.EmergencyContact, Employee.EmergencyContactPhone, Employee.EmergencyContactRelation,
                        Employee.SecondEmergencyContact, Employee.SecondEmergencyPhone, Employee.SecondEmergencyRelation,
                        Employee.Department, Employee.Position, Employee.Role, Employee.JobGrade, Employee.EmploymentType, Employee.HireDate, Employee.ContractEndDate, Employee.EmploymentStatus, Employee.WorkLocation, Employee.SupervisorId,
                        Employee.HighestEducation, Employee.FieldOfStudy, Employee.Institution, Employee.GraduationYear, Employee.Skills,
                        Employee.Salary, Employee.BankAccount, Employee.BankName, Employee.TaxId, Employee.PensionId,
                        Employee.PhotoUrl, Employee.EducationCertificateUrl, Employee.UserId, Employee.Notes,
                        SubCityId = SessionSubCityId > 0 ? (int?)SessionSubCityId : null,
                        Employee.CreatedAt, Employee.UpdatedAt, Employee.CreatedBy, Employee.UpdatedBy
                    }, transaction: transaction);

                Employee.Id = empId;

                // Save documents
                await SaveDocumentsAsync(db, empId, transaction);

                await transaction.CommitAsync();
            }
            catch
            {
                await transaction.RollbackAsync();
                throw;
            }
        }

        private async Task UpdateEmployeeAsync()
        {
            using var db = new MySqlConnection(_cs);
            await db.OpenAsync();
            using var transaction = await db.BeginTransactionAsync();

            try
            {
                // Handle photo upload
                if (PhotoFile != null && PhotoFile.Length > 0)
                {
                    Employee.PhotoUrl = await SaveUploadAsync(PhotoFile, "employees");
                }

                // Set audit fields
                Employee.UpdatedBy = HttpContext.Session.GetString("UserName") ?? "System";
                Employee.UpdatedAt = DateTime.Now;

                // Update existing employee record (prevent creating duplicate)
                await db.ExecuteAsync(@"
                    UPDATE employees SET 
                        first_name = @FirstName, last_name = @LastName, middle_name = @MiddleName,
                        gender = @Gender, date_of_birth = @DateOfBirth, nationality = @Nationality, religion = @Religion, marital_status = @MaritalStatus, 
                        blood_type = @BloodType, disability_status = @DisabilityStatus, national_id = @NationalId,
                        phone_number = @PhoneNumber, email_address = @EmailAddress, region = @Region, city = @City, subcity = @Subcity, address = @Address,
                        emergency_contact = @EmergencyContact, emergency_contact_phone = @EmergencyContactPhone, emergency_contact_relation = @EmergencyContactRelation,
                        second_emergency_contact = @SecondEmergencyContact, second_emergency_phone = @SecondEmergencyPhone, second_emergency_relation = @SecondEmergencyRelation,
                        department = @Department, position = @Position, role = @Role, job_grade = @JobGrade, employment_type = @EmploymentType, 
                        hire_date = @HireDate, contract_end_date = @ContractEndDate, employment_status = @EmploymentStatus, work_location = @WorkLocation, supervisor_id = @SupervisorId,
                        highest_education = @HighestEducation, field_of_study = @FieldOfStudy, institution = @Institution, graduation_year = @GraduationYear, skills = @Skills,
                        salary = @Salary, bank_account = @BankAccount, bank_name = @BankName, tax_id = @TaxId, pension_id = @PensionId,
                        photo_url = CASE WHEN @PhotoUrl != '' THEN @PhotoUrl ELSE photo_url END, 
                        education_certificate_url = @EducationCertificateUrl, user_id = @UserId, notes = @Notes,
                        sub_city_id = COALESCE(sub_city_id, @SubCityId),
                        updated_at = @UpdatedAt, updated_by = @UpdatedBy
                    WHERE id = @Id",
                    new {
                        Employee.FirstName, Employee.LastName, Employee.MiddleName,
                        Employee.Gender, Employee.DateOfBirth, Employee.Nationality, Employee.Religion, Employee.MaritalStatus,
                        Employee.BloodType, Employee.DisabilityStatus, Employee.NationalId,
                        Employee.PhoneNumber, Employee.EmailAddress, Employee.Region, Employee.City, Employee.Subcity, Employee.Address,
                        Employee.EmergencyContact, Employee.EmergencyContactPhone, Employee.EmergencyContactRelation,
                        Employee.SecondEmergencyContact, Employee.SecondEmergencyPhone, Employee.SecondEmergencyRelation,
                        Employee.Department, Employee.Position, Employee.Role, Employee.JobGrade, Employee.EmploymentType,
                        Employee.HireDate, Employee.ContractEndDate, Employee.EmploymentStatus, Employee.WorkLocation, Employee.SupervisorId,
                        Employee.HighestEducation, Employee.FieldOfStudy, Employee.Institution, Employee.GraduationYear, Employee.Skills,
                        Employee.Salary, Employee.BankAccount, Employee.BankName, Employee.TaxId, Employee.PensionId,
                        PhotoUrl = Employee.PhotoUrl ?? "", 
                        Employee.EducationCertificateUrl, Employee.UserId, Employee.Notes,
                        SubCityId = SessionSubCityId > 0 ? (int?)SessionSubCityId : null,
                        Employee.UpdatedAt, Employee.UpdatedBy,
                        Employee.Id
                    }, transaction: transaction);

                // Save any newly selected documents
                await SaveDocumentsAsync(db, Employee.Id, transaction);

                await transaction.CommitAsync();
            }
            catch
            {
                await transaction.RollbackAsync();
                throw;
            }
        }

        // ── API Endpoints for Dynamic Operations ────────────────────────────

        public async Task<IActionResult> OnPostValidateFieldAsync(string fieldName, string fieldValue)
        {
            var isValid = true;
            var message = "";

            switch (fieldName.ToLowerInvariant())
            {
                case "employeecode":
                    if (!string.IsNullOrEmpty(fieldValue) && await IsEmployeeCodeExistsAsync(fieldValue))
                    {
                        isValid = false;
                        message = "Employee code already exists.";
                    }
                    break;

                case "emailaddress":
                    if (!string.IsNullOrEmpty(fieldValue))
                    {
                        if (!IsValidEmail(fieldValue))
                        {
                            isValid = false;
                            message = "Invalid email format.";
                        }
                        else if (await IsEmailExistsAsync(fieldValue))
                        {
                            isValid = false;
                            message = "Email address already registered.";
                        }
                    }
                    break;

                case "phonenumber":
                    if (!string.IsNullOrEmpty(fieldValue) && !IsValidPhoneNumber(fieldValue))
                    {
                        isValid = false;
                        message = "Invalid phone number format.";
                    }
                    break;
            }

            return new JsonResult(new { isValid, message });
        }

        private async Task<bool> IsEmployeeCodeExistsAsync(string code)
        {
            try
            {
                using var db = new MySqlConnection(_cs);
                await db.OpenAsync();
                var exists = await db.QueryFirstOrDefaultAsync<int>(
                    "SELECT COUNT(*) FROM employees WHERE employee_code = @Code AND (@Id IS NULL OR id != @Id)", 
                    new { Code = code, Id = IsEditMode ? Employee.Id : (int?)null });
                return exists > 0;
            }
            catch
            {
                return false;
            }
        }

        private async Task<bool> IsEmailExistsAsync(string email)
        {
            try
            {
                using var db = new MySqlConnection(_cs);
                await db.OpenAsync();
                var exists = await db.QueryFirstOrDefaultAsync<int>(
                    "SELECT COUNT(*) FROM employees WHERE email_address = @Email AND (@Id IS NULL OR id != @Id)", 
                    new { Email = email, Id = IsEditMode ? Employee.Id : (int?)null });
                return exists > 0;
            }
            catch
            {
                return false;
            }
        }

        private bool IsValidEmail(string email)
        {
            try
            {
                var addr = new System.Net.Mail.MailAddress(email);
                return addr.Address == email;
            }
            catch
            {
                return false;
            }
        }

        private bool IsValidPhoneNumber(string phone)
        {
            var cleaned = phone.Replace(" ", "").Replace("-", "").Replace("+", "");
            return System.Text.RegularExpressions.Regex.IsMatch(cleaned, @"^(251|0)?[79]\d{8}$");
        }
    }
}