using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using MySqlConnector;
using Dapper;

namespace CleaningManagmentSystem.Pages
{
    public class VerifyOtpModel : PageModel
    {
        private readonly string _cs;

        [BindProperty] public string Otp { get; set; } = "";
        public string ErrorMessage   { get; set; } = "";
        public string MaskedEmail    { get; set; } = "";
        public string DebugOtp       { get; set; } = "";
        public string EmailError     { get; set; } = "";

        public VerifyOtpModel(IConfiguration cfg)
            => _cs = cfg.GetConnectionString("DefaultConnection") ?? "";

        public IActionResult OnGet()
        {
            var email = HttpContext.Session.GetString("OtpEmail");
            if (string.IsNullOrEmpty(email))
                return RedirectToPage("/ForgotPassword");

            // Mask email: e.g. et****@gmail.com
            var parts = email.Split('@');
            MaskedEmail = parts[0].Length > 2
                ? parts[0][..2] + new string('*', parts[0].Length - 2) + "@" + parts[1]
                : email;

            // Show debug OTP if email failed to send
            DebugOtp   = TempData["OtpDebug"]   as string ?? "";
            EmailError = TempData["EmailError"] as string ?? "";
            return Page();
        }

        public IActionResult OnPost()
        {
            var email = HttpContext.Session.GetString("OtpEmail");
            if (string.IsNullOrEmpty(email))
                return RedirectToPage("/ForgotPassword");

            var parts = email.Split('@');
            MaskedEmail = parts[0].Length > 2
                ? parts[0][..2] + new string('*', parts[0].Length - 2) + "@" + parts[1]
                : email;

            if (string.IsNullOrWhiteSpace(Otp) || Otp.Length != 6)
            {
                ErrorMessage = "Please enter the 6-digit OTP.";
                return Page();
            }

            try
            {
                using var db = new MySqlConnection(_cs);
                var user = db.QueryFirstOrDefault<dynamic>(
                    "SELECT id, reset_token, reset_expires FROM users WHERE email=@e AND is_active=1",
                    new { e = email });

                if (user == null)
                {
                    ErrorMessage = "Session expired. Please start again.";
                    return Page();
                }

                string dbOtp    = Convert.ToString(user.reset_token)  ?? "";
                DateTime? exp   = user.reset_expires;

                if (dbOtp != Otp.Trim())
                {
                    // Also check session debug OTP as fallback (when email failed)
                    var sessionOtp = HttpContext.Session.GetString("OtpDebug") ?? "";
                    if (sessionOtp != Otp.Trim())
                    {
                        ErrorMessage = "Incorrect OTP. Please try again.";
                        return Page();
                    }
                }

                if (exp == null || DateTime.UtcNow > exp.Value)
                {
                    ErrorMessage = "OTP has expired. Please request a new one.";
                    return Page();
                }

                // OTP valid — mark session so ResetPassword knows it's verified
                HttpContext.Session.SetString("OtpVerified", "1");
                HttpContext.Session.SetString("OtpUserId", ((int)user.id).ToString());

                // Clear the OTP from DB so it can't be reused
                db.Execute("UPDATE users SET reset_token=NULL, reset_expires=NULL WHERE id=@id",
                    new { id = (int)user.id });

                return RedirectToPage("/ResetPassword");
            }
            catch (Exception ex)
            {
                ErrorMessage = $"Error: {ex.Message}";
                return Page();
            }
        }
    }
}
