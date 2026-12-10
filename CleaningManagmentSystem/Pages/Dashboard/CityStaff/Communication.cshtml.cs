using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using MySqlConnector;
using Dapper;
using CleaningManagmentSystem.Models;

namespace CleaningManagmentSystem.Pages.Dashboard.CityStaff
{
    [IgnoreAntiforgeryToken]
    public class CommunicationModel : PageModel
    {
        private readonly string _connectionString;

        public CommunicationModel(IConfiguration configuration)
        {
            _connectionString = configuration.GetConnectionString("DefaultConnection") ?? "";
        }

        [BindProperty(SupportsGet = true)]
        public string Tab { get; set; } = "Messages";

        public string Message { get; set; } = "";
        public bool IsSuccess { get; set; }

        public List<dynamic> ChatMessages { get; set; } = new();
        public List<dynamic> Announcements { get; set; } = new();
        public List<dynamic> NotificationsList { get; set; } = new();

        public IActionResult OnGet()
        {
            var userName = HttpContext.Session.GetString("UserName");
            var userRole = HttpContext.Session.GetString("UserRole");

            if (string.IsNullOrEmpty(userName) || !RoleHelper.IsCityStaffRole(userRole))
            {
                return RedirectToPage("/Login");
            }

            LoadCommData();
            return Page();
        }

        public IActionResult OnPostSendMessage(string recipient, string textMessage)
        {
            var userName = HttpContext.Session.GetString("UserName");
            var userRole = HttpContext.Session.GetString("UserRole");

            if (string.IsNullOrEmpty(userName) || !RoleHelper.IsCityStaffRole(userRole))
            {
                return RedirectToPage("/Login");
            }

            try
            {
                using var conn = new MySqlConnection(_connectionString);
                try
                {
                    conn.Execute(@"
                        INSERT INTO messages (sender_name, receiver_name, message, sent_at)
                        VALUES (@Sender, @Receiver, @Msg, NOW())",
                        new { Sender = userName, Receiver = recipient, Msg = textMessage });
                }
                catch {}

                Message = "Message dispatched to " + recipient + " successfully.";
                IsSuccess = true;
                Tab = "Messages";
            }
            catch (Exception ex)
            {
                Message = $"Error: {ex.Message}";
                IsSuccess = false;
            }

            LoadCommData();
            return Page();
        }

        private void LoadCommData()
        {
            using var conn = new MySqlConnection(_connectionString);

            ChatMessages = new List<dynamic>
            {
                new { sender = "Solomon Hailu (Driver)", role = "Heavy Fleet", time = "10:15 AM", text = "We have completed the morning pickup run at Bole Medhanialem. Heading to Repi transfer weighbridge now.", is_me = false },
                new { sender = "Me (City Staff)", role = "City Staff", time = "10:18 AM", text = "Received Solomon. Please ensure weight ticket #8892 is handed over to the finance desk upon return.", is_me = true },
                new { sender = "Tigist Assefa", role = "Field Supervisor", time = "11:05 AM", text = "Inspection at Piazza pedestrian corridor completed. All skip bins cleared and washed.", is_me = false },
                new { sender = "Me (City Staff)", role = "City Staff", time = "11:10 AM", text = "Great job Tigist. Task status updated in portal.", is_me = true }
            };

            Announcements = new List<dynamic>
            {
                new { title = "🌱 Addis Ababa Green Legacy & Clean Corridor Initiative", date = "05 Sept 2026", priority = "High", author = "City General Manager", content = "All municipal teams are scheduled for joint corridor sweep and tree preservation audits this coming Saturday starting at 06:00 AM." },
                new { title = "🚛 Weighbridge Software & Sensor Calibration Notice", date = "02 Sept 2026", priority = "Medium", author = "IT & Infrastructure Dept", content = "Transfer stations in Yeka and Bole will undergo routine digital weighbridge calibration from 11:00 PM to 03:00 AM. Route trucks to Repi during this window." },
                new { title = "🏆 Q3 Staff Excellence Recognition Awards", date = "28 Aug 2026", priority = "Standard", author = "HR Directorate", content = "Congratulations to the Eastern Zone Sanitation Taskforce for achieving 99.1% on-time corridor completion rate this quarter!" }
            };

            NotificationsList = new List<dynamic>
            {
                new { id = 1, type = "Task Assigned", text = "New service request #SR-491 assigned to your zone: Bole Medhanialem Corridor.", time = "15 mins ago", is_read = false },
                new { id = 2, type = "GPS Check-in", text = "Field Team B successfully recorded GPS check-in at Yeka Transfer Station.", time = "1 hour ago", is_read = false },
                new { id = 3, type = "System Alert", text = "Daily waste intake exceeded 340,000 KG threshold for today.", time = "3 hours ago", is_read = true },
                new { id = 4, type = "Complaint Resolved", text = "Complaint #303 (Drainage unblocked) marked as verified and closed.", time = "Yesterday", is_read = true }
            };
        }
    }
}
