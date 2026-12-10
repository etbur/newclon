using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using MySqlConnector;
using Dapper;

namespace CleaningManagmentSystem.Pages
{
    public class ResetPasswordModel : PageModel
    {
        private readonly string _cs;

        [BindProperty] public string NewPassword     { get; set; } = "";
        [BindProperty] public string ConfirmPassword { get; set; } = "";
        public string ErrorMessage   { get; set; } = "";
        public string SuccessMessage { get; set; } = "";

        public ResetPasswordModel(IConfiguration cfg)
            => _cs = cfg.GetConnectionString("DefaultConnection") ?? "";

        public IActionResult OnGet()
        {
            if (HttpContext.Session.GetString("OtpVerified") != "1")
                return RedirectToPage("/ForgotPassword");
            return Page();
        }

        public async Task<IActionResult> OnPostAsync()
        {
            if (HttpContext.Session.GetString("OtpVerified") != "1")
                return RedirectToPage("/ForgotPassword");

            var userIdStr = HttpContext.Session.GetString("OtpUserId");
            if (!int.TryParse(userIdStr, out int userId))
                return RedirectToPage("/ForgotPassword");

            if (string.IsNullOrWhiteSpace(NewPassword) || NewPassword.Length < 6)
            {
                ErrorMessage = "Password must be at least 6 characters.";
                return Page();
            }
            if (NewPassword != ConfirmPassword)
            {
                ErrorMessage = "Passwords do not match.";
                return Page();
            }

            try
            {
                using var db = new MySqlConnection(_cs);
                await db.ExecuteAsync(
                    "UPDATE users SET password=@pw, is_default_password=0, reset_token=NULL, reset_expires=NULL, updated_at=NOW() WHERE id=@id",
                    new { pw = NewPassword, id = userId });

                // Clear OTP session keys
                HttpContext.Session.Remove("OtpVerified");
                HttpContext.Session.Remove("OtpUserId");
                HttpContext.Session.Remove("OtpEmail");

                SuccessMessage = "Password reset successfully! You can now log in.";
                return Page();
            }
            catch (Exception ex)
            {
                ErrorMessage = $"Error: {ex.Message}";
                return Page();
            }
        }
    }
}
