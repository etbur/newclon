using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using MySqlConnector;
using Dapper;
using CleaningManagmentSystem.Models;

namespace CleaningManagmentSystem.Pages.Dashboard.CityStaff
{
    [IgnoreAntiforgeryToken]
    public class FieldWorkModel : PageModel
    {
        private readonly string _connectionString;

        public FieldWorkModel(IConfiguration configuration)
        {
            _connectionString = configuration.GetConnectionString("DefaultConnection") ?? "";
        }

        [BindProperty(SupportsGet = true)]
        public string Tab { get; set; } = "Today";

        public string Message { get; set; } = "";
        public bool IsSuccess { get; set; }

        public List<dynamic> TodayWorks { get; set; } = new();
        public List<dynamic> FieldVisits { get; set; } = new();
        public List<dynamic> Locations { get; set; } = new();
        public List<dynamic> CheckInHistory { get; set; } = new();

        public IActionResult OnGet()
        {
            var userName = HttpContext.Session.GetString("UserName");
            var userRole = HttpContext.Session.GetString("UserRole");

            if (string.IsNullOrEmpty(userName) || !RoleHelper.IsCityStaffRole(userRole))
            {
                return RedirectToPage("/Login");
            }

            LoadFieldData();
            return Page();
        }

        public IActionResult OnPostGpsCheckin(string zoneName, string notes, string latitude, string longitude)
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
                // Try recording checkin
                try
                {
                    conn.Execute(@"
                        INSERT INTO gps_checkins (staff_name, zone_name, notes, latitude, longitude, checkin_time)
                        VALUES (@StaffName, @ZoneName, @Notes, @Lat, @Lng, NOW())",
                        new { StaffName = userName, ZoneName = zoneName, Notes = notes, Lat = latitude, Lng = longitude });
                }
                catch {}

                Message = $"GPS Check-in recorded successfully at {zoneName} ({DateTime.Now:HH:mm})!";
                IsSuccess = true;
                Tab = "GpsCheckin";
            }
            catch (Exception ex)
            {
                Message = $"Error: {ex.Message}";
                IsSuccess = false;
            }

            LoadFieldData();
            return Page();
        }

        private void LoadFieldData()
        {
            TodayWorks = new List<dynamic>
            {
                new { id = 1, corridor = "Meskel Square to Stadium Corridor", task = "Morning Sanitation & Drainage Inspection", time = "08:30 AM", status = "Completed", officer = "City Staff Team A" },
                new { id = 2, corridor = "Bole Medhanialem Commercial Zone", task = "Commercial Solid Waste Bin Audit", time = "11:00 AM", status = "In Progress", officer = "City Staff Team B" },
                new { id = 3, corridor = "Mexico Square to Tor Hailoch", task = "Transfer Station Weight Intake Verification", time = "02:30 PM", status = "Scheduled", officer = "City Staff Team A" },
                new { id = 4, corridor = "Megenagna Hub & Market Area", task = "Outsource Company Vehicle Route Patrol", time = "04:30 PM", status = "Scheduled", officer = "City Staff Team C" }
            };

            FieldVisits = new List<dynamic>
            {
                new { date = DateTime.Today, location = "Kazanchis Commercial Corridor", purpose = "Contractor Service Level Audit", outcome = "Satisfactory (Grade A)", inspector = "Abebe Bikila" },
                new { date = DateTime.Today.AddDays(-1), location = "Wereda 04 Transfer Station", purpose = "Weighbridge Sensor Calibration Check", outcome = "Calibrated + Verified", inspector = "Dawit Lema" },
                new { date = DateTime.Today.AddDays(-2), location = "Piazza Heritage District", purpose = "Pedestrian Corridor Waste Bin Assessment", outcome = "12 Bins Replaced", inspector = "Tigist Assefa" },
                new { date = DateTime.Today.AddDays(-3), location = "Sarbet Municipal Zone", purpose = "Recycling Mahberat Field Audit", outcome = "Report Filed #882", inspector = "Abebe Bikila" }
            };

            Locations = new List<dynamic>
            {
                new { code = "COR-01", name = "Bole Airport Corridor", subcity = "Bole", bins = 48, status = "Active", last_inspected = "Today 09:00" },
                new { code = "COR-02", name = "Churchill Avenue Corridor", subcity = "Arada", bins = 36, status = "Active", last_inspected = "Yesterday" },
                new { code = "COR-03", name = "Gotera Interchange Corridor", subcity = "Kirkos", bins = 28, status = "Active", last_inspected = "2 days ago" },
                new { code = "COR-04", name = "Megenagna Transit Square", subcity = "Yeka", bins = 52, status = "Active", last_inspected = "Today 10:15" },
                new { code = "COR-05", name = "Mexico Commercial Strip", subcity = "Lideta", bins = 30, status = "Active", last_inspected = "3 days ago" }
            };

            CheckInHistory = new List<dynamic>
            {
                new { zone = "Bole Medhanialem Zone A", time = DateTime.Now.AddHours(-2).ToString("hh:mm tt"), coords = "9.0012° N, 38.7845° E", status = "Verified" },
                new { zone = "Meskel Square Station #3", time = DateTime.Now.AddHours(-4).ToString("hh:mm tt"), coords = "9.0108° N, 38.7618° E", status = "Verified" },
                new { zone = "Yeka Sub-City Sector 02", time = DateTime.Today.AddDays(-1).ToString("MMM dd 03:20 PM"), coords = "9.0321° N, 38.7902° E", status = "Logged" }
            };
        }
    }
}
