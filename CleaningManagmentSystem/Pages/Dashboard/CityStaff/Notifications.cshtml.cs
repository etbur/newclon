using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using MySqlConnector;
using Dapper;
using CleaningManagmentSystem.Models;

namespace CleaningManagmentSystem.Pages.Dashboard.CityStaff
{
    [IgnoreAntiforgeryToken]
    public class NotificationsModel : PageModel
    {
        private readonly string _connectionString;

        public NotificationsModel(IConfiguration configuration)
        {
            _connectionString = configuration.GetConnectionString("DefaultConnection") ?? "";
        }

        public string Message { get; set; } = "";
        public bool IsSuccess { get; set; }

        public List<dynamic> NotificationItems { get; set; } = new();

        public IActionResult OnGet()
        {
            var userName = HttpContext.Session.GetString("UserName");
            var userRole = HttpContext.Session.GetString("UserRole");

            if (string.IsNullOrEmpty(userName) || !RoleHelper.IsCityStaffRole(userRole))
            {
                return RedirectToPage("/Login");
            }

            LoadNotifications();
            return Page();
        }

        public IActionResult OnPostMarkAllRead()
        {
            var userName = HttpContext.Session.GetString("UserName");
            var userRole = HttpContext.Session.GetString("UserRole");

            if (string.IsNullOrEmpty(userName) || !RoleHelper.IsCityStaffRole(userRole))
            {
                return RedirectToPage("/Login");
            }

            Message = "All notifications marked as read.";
            IsSuccess = true;

            LoadNotifications(allRead: true);
            return Page();
        }

        private void LoadNotifications(bool allRead = false)
        {
            NotificationItems = new List<dynamic>
            {
                new { id = 1, category = "Dispatch", title = "Truck AA-3-49210 Dispatched", desc = "Heavy Compactor unit departed for Bole Medhanialem morning route.", time = "10 mins ago", is_read = allRead ? true : false, icon = "truck", color = "warning" },
                new { id = 2, category = "Task", title = "Task #402 Assigned to You", desc = "Corridor Sanitation Audit assigned for Kazanchis Commercial Corridor.", time = "45 mins ago", is_read = allRead ? true : false, icon = "clipboard-check", color = "primary" },
                new { id = 3, category = "Citizen", title = "New Citizen Complaint Registered", desc = "Skip bin overflow reported near Edna Mall (Priority: High).", time = "2 hours ago", is_read = allRead ? true : false, icon = "exclamation-octagon", color = "danger" },
                new { id = 4, category = "System", title = "Daily Intake Milestones Exceeded", desc = "Over 348,500 KG of municipal waste successfully recorded today.", time = "4 hours ago", is_read = true, icon = "bar-chart-line", color = "success" },
                new { id = 5, category = "GPS", title = "GPS Check-in Logged", desc = "Field Team B checked in at Yeka Transfer Station checkpoint.", time = "5 hours ago", is_read = true, icon = "geo-alt", color = "info" }
            };
        }
    }
}
