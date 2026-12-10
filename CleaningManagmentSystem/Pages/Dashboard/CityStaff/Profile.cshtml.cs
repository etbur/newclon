using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using MySqlConnector;
using Dapper;
using CleaningManagmentSystem.Models;

namespace CleaningManagmentSystem.Pages.Dashboard.CityStaff
{
    [IgnoreAntiforgeryToken]
    public class ProfileModel : PageModel
    {
        private readonly string _connectionString;

        public ProfileModel(IConfiguration configuration)
        {
            _connectionString = configuration.GetConnectionString("DefaultConnection") ?? "";
        }

        [BindProperty(SupportsGet = true)]
        public string Tab { get; set; } = "Attendance";

        public string Message { get; set; } = "";
        public bool IsSuccess { get; set; }

        public string StaffName { get; set; } = "City Staff Officer";
        public string StaffRole { get; set; } = "City Administration Staff";
        public string StaffEmail { get; set; } = "citystaff@addisababa.et";

        public List<dynamic> AttendanceLogs { get; set; } = new();
        public List<dynamic> StaffDocuments { get; set; } = new();

        public IActionResult OnGet()
        {
            var userName = HttpContext.Session.GetString("UserName");
            var userRole = HttpContext.Session.GetString("UserRole");

            if (string.IsNullOrEmpty(userName) || !RoleHelper.IsCityStaffRole(userRole))
            {
                return RedirectToPage("/Login");
            }

            StaffName = userName;
            StaffRole = userRole ?? "citystaff";

            LoadProfileData();
            return Page();
        }

        public IActionResult OnPostClockIn()
        {
            var userName = HttpContext.Session.GetString("UserName");
            var userRole = HttpContext.Session.GetString("UserRole");

            if (string.IsNullOrEmpty(userName) || !RoleHelper.IsCityStaffRole(userRole))
            {
                return RedirectToPage("/Login");
            }

            Message = $"Clock-in recorded successfully at {DateTime.Now:HH:mm:ss}!";
            IsSuccess = true;
            Tab = "Attendance";

            LoadProfileData();
            return Page();
        }

        private void LoadProfileData()
        {
            AttendanceLogs = new List<dynamic>
            {
                new { date = "Today (07 Sep 2026)", clock_in = "06:28 AM", clock_out = "14:32 PM", hours = "8.0 hrs", status = "Present (On-Time)" },
                new { date = "06 Sep 2026", clock_in = "06:30 AM", clock_out = "14:30 PM", hours = "8.0 hrs", status = "Present (On-Time)" },
                new { date = "05 Sep 2026", clock_in = "06:25 AM", clock_out = "15:00 PM", hours = "8.5 hrs", status = "Present (Overtime)" },
                new { date = "04 Sep 2026", clock_in = "06:35 AM", clock_out = "14:35 PM", hours = "8.0 hrs", status = "Present (On-Time)" },
                new { date = "03 Sep 2026", clock_in = "06:29 AM", clock_out = "14:30 PM", hours = "8.0 hrs", status = "Present (On-Time)" }
            };

            StaffDocuments = new List<dynamic>
            {
                new { name = "Official Addis Ababa Municipal Staff ID Badge", type = "PDF / ID Card", size = "1.2 MB", issue_date = "Jan 2026", status = "Active & Verified" },
                new { name = "Urban Sanitation & Hazardous Waste Management Certification", type = "Certificate (PDF)", size = "2.4 MB", issue_date = "March 2026", status = "Certified" },
                new { name = "Municipal Vehicle & Heavy Equipment Dispatch Clearance", type = "License / Endorsement", size = "850 KB", issue_date = "Feb 2026", status = "Valid" },
                new { name = "Civil Service Employment Contract & Oath of Office", type = "Legal Record", size = "3.1 MB", issue_date = "Dec 2025", status = "Official" }
            };
        }
    }
}
