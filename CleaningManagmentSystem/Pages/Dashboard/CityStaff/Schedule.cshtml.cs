using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using MySqlConnector;
using Dapper;
using CleaningManagmentSystem.Models;

namespace CleaningManagmentSystem.Pages.Dashboard.CityStaff
{
    [IgnoreAntiforgeryToken]
    public class ScheduleModel : PageModel
    {
        private readonly string _connectionString;

        public ScheduleModel(IConfiguration configuration)
        {
            _connectionString = configuration.GetConnectionString("DefaultConnection") ?? "";
        }

        public string Message { get; set; } = "";
        public bool IsSuccess { get; set; }

        public List<dynamic> WeeklySchedule { get; set; } = new();
        public List<dynamic> UpcomingShifts { get; set; } = new();

        public IActionResult OnGet()
        {
            var userName = HttpContext.Session.GetString("UserName");
            var userRole = HttpContext.Session.GetString("UserRole");

            if (string.IsNullOrEmpty(userName) || !RoleHelper.IsCityStaffRole(userRole))
            {
                return RedirectToPage("/Login");
            }

            LoadScheduleData();
            return Page();
        }

        public IActionResult OnPostRequestTimeOff(string date, string reason)
        {
            var userName = HttpContext.Session.GetString("UserName");
            var userRole = HttpContext.Session.GetString("UserRole");

            if (string.IsNullOrEmpty(userName) || !RoleHelper.IsCityStaffRole(userRole))
            {
                return RedirectToPage("/Login");
            }

            Message = $"Time-off request for {date} submitted to City Administration.";
            IsSuccess = true;

            LoadScheduleData();
            return Page();
        }

        private void LoadScheduleData()
        {
            WeeklySchedule = new List<dynamic>
            {
                new { day = "Monday", date = "07 Sep", shift = "Morning Shift", time = "06:30 - 14:30", sector = "Bole Medhanialem Corridor", status = "Active Now", icon = "sun-fill", bg = "primary" },
                new { day = "Tuesday", date = "08 Sep", shift = "Morning Shift", time = "06:30 - 14:30", sector = "Kazanchis Commercial Hub", status = "Upcoming", icon = "sun-fill", bg = "secondary" },
                new { day = "Wednesday", date = "09 Sep", shift = "Afternoon Shift", time = "14:00 - 22:00", sector = "Piazza Heritage Corridor", status = "Upcoming", icon = "sunset-fill", bg = "secondary" },
                new { day = "Thursday", date = "10 Sep", shift = "Morning Shift", time = "06:30 - 14:30", sector = "Yeka Transfer Station Supervision", status = "Upcoming", icon = "sun-fill", bg = "secondary" },
                new { day = "Friday", date = "11 Sep", shift = "Morning Shift", time = "06:30 - 14:30", sector = "Meskel Square to Stadium", status = "Upcoming", icon = "sun-fill", bg = "secondary" },
                new { day = "Saturday", date = "12 Sep", shift = "Special Campaign", time = "06:00 - 12:00", sector = "Citywide Green Legacy Sanitation", status = "Special Event", icon = "star-fill", bg = "success" },
                new { day = "Sunday", date = "13 Sep", shift = "Rest Day", time = "Off Duty", sector = "N/A", status = "Off", icon = "moon-stars-fill", bg = "light" }
            };

            UpcomingShifts = new List<dynamic>
            {
                new { role = "Lead Corridor Inspector", duty = "Waste Intake & Vehicle Weighing Verification", location = "Bole Medhanialem", time = "Today 08:30" },
                new { role = "Sanitation Auditor", duty = "Commercial Bin Compliance Check", location = "Kazanchis Total", time = "Tomorrow 09:00" },
                new { role = "Transfer Coordinator", duty = "Sendafa Landfill Compactor Coordination", location = "Yeka Transfer Hub", time = "Thu 10 Sep 07:00" }
            };
        }
    }
}
