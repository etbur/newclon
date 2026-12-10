using Microsoft.AspNetCore.Mvc;
using MySqlConnector;
using Dapper;

namespace CleaningManagmentSystem.Pages.Dashboard.SuperAdmin
{
    public class CleanersModel : SuperAdminPageBase
    {
        private readonly string _cs;
        public CleanersModel(IConfiguration cfg)
            => _cs = cfg.GetConnectionString("DefaultConnection") ?? "";

        // ── Summary ───────────────────────────────────────────────────────
        public int TotalCleaners   { get; set; }
        public int ActiveCleaners  { get; set; }
        public int DepartmentCount { get; set; }

        // ── Data ──────────────────────────────────────────────────────────
        public List<CleanerDto> Cleaners     { get; set; } = new();
        public List<string>     Departments  { get; set; } = new();

        // ── Messages ──────────────────────────────────────────────────────
        public string SuccessMsg { get; set; } = "";
        public string ErrorMsg   { get; set; } = "";

        // ── Load ──────────────────────────────────────────────────────────
        public IActionResult OnGet()
        {
            var guard = RequireAdminAccess(); if (guard != null) return guard;
            Load();
            return Page();
        }

        private void Load()
        {
            try
            {
                using var db = new MySqlConnection(_cs);

                // Cleaners = users with role in (staff, dispatchofficer, driver)
                Cleaners = db.Query<CleanerDto>(@"
                    SELECT id, name, email,
                           COALESCE(role,'staff')       AS Role,
                           COALESCE(phone,'')           AS Phone,
                           COALESCE(department,'')      AS Department,
                           COALESCE(employee_id,'')     AS EmployeeId,
                           is_active                    AS IsActive,
                           COALESCE(created_at, NOW())  AS CreatedAt
                    FROM users
                    WHERE LOWER(COALESCE(role,'staff'))
                          IN ('staff','dispatchofficer','driver','cleaner')
                    ORDER BY id DESC").ToList();

                TotalCleaners  = Cleaners.Count;
                ActiveCleaners = Cleaners.Count(c => c.IsActive);
                Departments    = Cleaners
                    .Where(c => !string.IsNullOrEmpty(c.Department))
                    .Select(c => c.Department)
                    .Distinct()
                    .OrderBy(d => d)
                    .ToList();
                DepartmentCount = Departments.Count;
            }
            catch (Exception ex)
            {
                ErrorMsg = "Could not load cleaners: " + ex.Message;
                Console.WriteLine($"[Cleaners] Load error: {ex.Message}");
            }
        }

        // ── Add cleaner ────────────────────────────────────────────────────
        public IActionResult OnPostAdd(string name, string email, string password,
                                        string? phone, string role, string? department,
                                        bool isActive)
        {
            var guard = RequireAdminAccess(); if (guard != null) return guard;
            try
            {
                using var db = new MySqlConnection(_cs);
                // Check for duplicate email
                var exists = db.QuerySingleOrDefault<int>(
                    "SELECT COUNT(*) FROM users WHERE email=@email", new { email });
                if (exists > 0)
                {
                    ErrorMsg = "A user with that email already exists.";
                }
                else
                {
                    db.Execute(@"
                        INSERT INTO users (name, email, password, role, phone, department, is_active, created_at)
                        VALUES (@name, @email, @password, @role, @phone, @department, @isActive, NOW())",
                        new { name, email, password, role = role ?? "staff",
                              phone, department, isActive });
                    SuccessMsg = $"Cleaner '{name}' added successfully.";
                }
            }
            catch (Exception ex)
            {
                ErrorMsg = "Error adding cleaner: " + ex.Message;
            }
            Load();
            return Page();
        }

        // ── Edit cleaner ───────────────────────────────────────────────────
        public IActionResult OnPostEdit(int cleanerId, string name, string? phone,
                                         string? department, bool isActive)
        {
            var guard = RequireAdminAccess(); if (guard != null) return guard;
            try
            {
                using var db = new MySqlConnection(_cs);
                db.Execute(@"
                    UPDATE users SET name=@name, phone=@phone,
                                     department=@department, is_active=@isActive
                    WHERE id=@id",
                    new { name, phone, department, isActive, id = cleanerId });
                SuccessMsg = "Cleaner updated successfully.";
            }
            catch (Exception ex)
            {
                ErrorMsg = "Error updating cleaner: " + ex.Message;
            }
            Load();
            return Page();
        }

        // ── Toggle active ──────────────────────────────────────────────────
        public IActionResult OnPostToggle(int cleanerId)
        {
            var guard = RequireAdminAccess(); if (guard != null) return guard;
            try
            {
                using var db = new MySqlConnection(_cs);
                db.Execute(
                    "UPDATE users SET is_active = NOT is_active WHERE id=@id",
                    new { id = cleanerId });
                SuccessMsg = "Cleaner status updated.";
            }
            catch (Exception ex)
            {
                ErrorMsg = "Toggle error: " + ex.Message;
            }
            Load();
            return Page();
        }

        // ── Delete cleaner ─────────────────────────────────────────────────
        public IActionResult OnPostDelete(int cleanerId)
        {
            var guard = RequireAdminAccess(); if (guard != null) return guard;
            try
            {
                using var db = new MySqlConnection(_cs);
                // Soft-delete: just deactivate rather than destroying records
                db.Execute(
                    "UPDATE users SET is_active=0 WHERE id=@id",
                    new { id = cleanerId });
                SuccessMsg = "Cleaner deactivated (soft-deleted).";
            }
            catch (Exception ex)
            {
                ErrorMsg = "Delete error: " + ex.Message;
            }
            Load();
            return Page();
        }

        // ── DTO ────────────────────────────────────────────────────────────
        public class CleanerDto
        {
            public int      Id         { get; set; }
            public string   Name       { get; set; } = "";
            public string   Email      { get; set; } = "";
            public string   Role       { get; set; } = "";
            public string   Phone      { get; set; } = "";
            public string   Department { get; set; } = "";
            public string   EmployeeId { get; set; } = "";
            public bool     IsActive   { get; set; }
            public DateTime CreatedAt  { get; set; }
        }
    }
}
