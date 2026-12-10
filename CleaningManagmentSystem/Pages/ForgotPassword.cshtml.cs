using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using MySqlConnector;
using Dapper;
using CleaningManagmentSystem.Services;

namespace CleaningManagmentSystem.Pages
{
    public class ForgotPasswordModel : PageModel
    {
        private readonly string _cs;
        private readonly EmailService _email;

        [BindProperty] public string Email { get; set; } = "";
        public string ErrorMessage   { get; set; } = "";
        public string SuccessMessage { get; set; } = "";

        public ForgotPasswordModel(IConfiguration cfg, EmailService email)
        {
            _cs    = cfg.GetConnectionString("DefaultConnection") ?? "";
            _email = email;
        }

        public void OnGet() { }

        public async Task<IActionResult> OnPostAsync()
        {
            if (string.IsNullOrWhiteSpace(Email))
            {
                ErrorMessage = "Please enter your email address.";
                return Page();
            }

            try
            {
                using var db = new MySqlConnection(_cs);
                var user = db.QueryFirstOrDefault<dynamic>(
                    "SELECT id, name, email FROM users WHERE email=@e AND is_active=1",
                    new { e = Email.Trim().ToLower() });

                if (user == null)
                {
                    // Don't reveal whether email exists — show success anyway
                    SuccessMessage = "If that email exists in our system, an OTP has been sent.";
                    return Page();
                }

                // Generate 6-digit OTP
                var otp     = new Random().Next(100000, 999999).ToString();
                var expires = DateTime.UtcNow.AddMinutes(10);

                // Store OTP in DB (reuse reset_token / reset_expires columns)
                await db.ExecuteAsync(
                    "UPDATE users SET reset_token=@otp, reset_expires=@exp WHERE id=@id",
                    new { otp, exp = expires, id = (int)user.id });

                // Send OTP email
                var body = $@"
                <html><body style='font-family:Arial,sans-serif;padding:24px;'>
                    <div style='max-width:480px;margin:auto;border:1px solid #e2e8f0;border-radius:12px;padding:32px'>
                        <h2 style='color:#2E86AB;margin-top:0'>🔐 Password Reset OTP</h2>
                        <p>Hello <strong>{(string)user.name}</strong>,</p>
                        <p>Use the OTP below to reset your Cleaning Services password.</p>
                        <div style='text-align:center;margin:28px 0'>
                            <span style='font-size:2.5rem;font-weight:900;letter-spacing:12px;color:#2E86AB;
                                         background:#f0f9ff;padding:16px 24px;border-radius:10px;
                                         border:2px dashed #2E86AB'>{otp}</span>
                        </div>
                        <p style='color:#64748b;font-size:.9rem'>
                            This OTP is valid for <strong>10 minutes</strong>.<br>
                            If you did not request a password reset, please ignore this email.
                        </p>
                        <hr style='border-color:#f1f5f9'>
                        <p style='color:#94a3b8;font-size:.75rem;text-align:center'>
                            Cleaning Management System
                        </p>
                    </div>
                </body></html>";

                var (sent, err) = await _email.SendEmailAsync(
                    (string)user.email,
                    "Your OTP — Cleaning Services Password Reset",
                    body);

                if (!sent)
                {
                    // Show the OTP directly on screen so user can still proceed
                    // even if email delivery fails (useful for local dev / SMTP issues)
                    HttpContext.Session.SetString("OtpEmail",    (string)user.email);
                    HttpContext.Session.SetString("OtpDebug",    otp);   // dev fallback
                    TempData["OtpDebug"] = otp;
                    TempData["EmailError"] = $"Email could not be sent ({err}). Your OTP is shown below for manual use.";
                    return RedirectToPage("/VerifyOtp");
                }

                // Store email in session so VerifyOtp knows which user
                HttpContext.Session.SetString("OtpEmail", (string)user.email);
                return RedirectToPage("/VerifyOtp");
            }
            catch (Exception ex)
            {
                ErrorMessage = $"Error: {ex.Message}";
                return Page();
            }
        }
    }
}
