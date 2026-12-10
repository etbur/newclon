using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using MySqlConnector;
using Dapper;

namespace CleaningManagmentSystem.Pages
{
    public class ChangePasswordModel : PageModel
    {
        private readonly string _cs;
        public ChangePasswordModel(IConfiguration cfg) => _cs = cfg.GetConnectionString("DefaultConnection") ?? "";

        [BindProperty]
        public string NewPassword { get; set; } = "";

        [BindProperty]
        public string ConfirmPassword { get; set; } = "";

        public string ErrorMessage { get; set; } = "";
        
        public IActionResult OnGet()
        {
            var userId = HttpContext.Session.GetInt32("UserId");
            if (userId == null || userId <= 0) return RedirectToPage("/Login");
            return Page();
        }

        // ── DEV / TESTING: skip the forced password change ───────────────────
        // Clears the MustChangePassword flag and redirects straight to dashboard.
        // Remove or gate behind an env-check before going to production.
        public IActionResult OnGetSkip()
        {
            var userId = HttpContext.Session.GetInt32("UserId");
            var role   = HttpContext.Session.GetString("UserRole") ?? "";
            if (userId == null || userId <= 0) return RedirectToPage("/Login");

            HttpContext.Session.SetString("MustChangePassword", "0");
            var path = CleaningManagmentSystem.Models.RoleHelper.DashboardPath(
                           CleaningManagmentSystem.Models.RoleHelper.NormalizeRole(role));
            return LocalRedirect("~" + path);
        }

        public IActionResult OnPost()
        {
            var userId = HttpContext.Session.GetInt32("UserId");
            var role = HttpContext.Session.GetString("UserRole");

            if (userId == null || userId <= 0) return RedirectToPage("/Login");

            if (string.IsNullOrEmpty(NewPassword) || string.IsNullOrEmpty(ConfirmPassword))
            {
                ErrorMessage = "Please fill in all fields.";
                return Page();
            }

            if (NewPassword != ConfirmPassword)
            {
                ErrorMessage = "Passwords do not match.";
                return Page();
            }

            // Block all known default/seed passwords — same list as Login.cshtml.cs
            var defaultPasswords = new HashSet<string>(StringComparer.Ordinal)
            {
                "Yeka@1234", "Yeka@123",
                "admin123", "hr123", "manager123", "staff123",
                "driver123", "dispatch123", "outsource123", "private123"
            };

            if (defaultPasswords.Contains(NewPassword))
            {
                ErrorMessage = "You cannot reuse a default password. Please choose a unique password.";
                return Page();
            }

            if (NewPassword.Length < 6)
            {
                ErrorMessage = "Password must be at least 6 characters.";
                return Page();
            }

            try
            {
                using var db = new MySqlConnection(_cs);
                db.Execute(
                    "UPDATE users SET password=@pw, is_default_password=0, updated_at=NOW() WHERE id=@uid",
                    new { pw = NewPassword, uid = userId });

                // Clear the forced-change flag from the session
                HttpContext.Session.SetString("MustChangePassword", "0");

                // Redirect to their dashboard
                var path = CleaningManagmentSystem.Models.RoleHelper.DashboardPath(CleaningManagmentSystem.Models.RoleHelper.NormalizeRole(role ?? ""));
                return LocalRedirect("~" + path);
            }
            catch (Exception ex)
            {
                ErrorMessage = $"Database error: {ex.Message}";
                return Page();
            }

        }
    }
}
