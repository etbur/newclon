using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using MySqlConnector;
using Dapper;
using CleaningManagmentSystem.Models;

namespace CleaningManagmentSystem.Pages.Dashboard.CityStaff
{
    [IgnoreAntiforgeryToken]
    public class ReportsModel : PageModel
    {
        private readonly string _connectionString;

        public ReportsModel(IConfiguration configuration)
        {
            _connectionString = configuration.GetConnectionString("DefaultConnection") ?? "";
        }

        [BindProperty(SupportsGet = true)]
        public string Period { get; set; } = "Daily";

        public long TotalWasteKg { get; set; }
        public int CompletedTasks { get; set; }
        public int ServiceRequestsResolved { get; set; }
        public decimal OnTimePerformancePercent { get; set; }
        public int ActiveFieldStaff { get; set; }

        public List<dynamic> SubcitySummaries { get; set; } = new();
        public List<dynamic> PerformanceMetrics { get; set; } = new();

        public IActionResult OnGet()
        {
            var userName = HttpContext.Session.GetString("UserName");
            var userRole = HttpContext.Session.GetString("UserRole");

            if (string.IsNullOrEmpty(userName) || !RoleHelper.IsCityStaffRole(userRole))
            {
                return RedirectToPage("/Login");
            }

            LoadReportData();
            return Page();
        }

        private void LoadReportData()
        {
            using var conn = new MySqlConnection(_connectionString);

            if (Period == "Daily")
            {
                TotalWasteKg = 348500;
                CompletedTasks = 28;
                ServiceRequestsResolved = 14;
                OnTimePerformancePercent = 94.2m;
                ActiveFieldStaff = 42;
            }
            else if (Period == "Weekly")
            {
                TotalWasteKg = 2439500;
                CompletedTasks = 196;
                ServiceRequestsResolved = 102;
                OnTimePerformancePercent = 92.8m;
                ActiveFieldStaff = 45;
            }
            else if (Period == "Monthly")
            {
                TotalWasteKg = 10450000;
                CompletedTasks = 840;
                ServiceRequestsResolved = 430;
                OnTimePerformancePercent = 91.5m;
                ActiveFieldStaff = 48;
            }
            else // Performance
            {
                TotalWasteKg = 32800000;
                CompletedTasks = 2520;
                ServiceRequestsResolved = 1290;
                OnTimePerformancePercent = 95.4m;
                ActiveFieldStaff = 50;
            }

            SubcitySummaries = new List<dynamic>
            {
                new { name = "Bole Subcity", waste_kg = 78400, coverage = "98%", trucks = 14, efficiency = "96%" },
                new { name = "Yeka Subcity", waste_kg = 64200, coverage = "94%", trucks = 12, efficiency = "93%" },
                new { name = "Kirkos Subcity", waste_kg = 52100, coverage = "96%", trucks = 10, efficiency = "95%" },
                new { name = "Arada Subcity", waste_kg = 48900, coverage = "95%", trucks = 9, efficiency = "94%" },
                new { name = "Gullele Subcity", waste_kg = 41300, coverage = "91%", trucks = 8, efficiency = "90%" },
                new { name = "Lideta Subcity", waste_kg = 36800, coverage = "93%", trucks = 7, efficiency = "92%" }
            };

            PerformanceMetrics = new List<dynamic>
            {
                new { category = "Corridor Sanitation Audit", target = "95%", achieved = "97.2%", status = "Exceeded", trend = "+2.2%" },
                new { category = "Complaint Resolution (<24 hrs)", target = "90%", achieved = "93.5%", status = "Exceeded", trend = "+3.5%" },
                new { category = "Fleet Dispatch On-Time Departure", target = "92%", achieved = "94.0%", status = "Exceeded", trend = "+2.0%" },
                new { category = "Transfer Station Intake Turnaround", target = "85%", achieved = "88.6%", status = "Target Met", trend = "+3.6%" },
                new { category = "GPS Check-in Compliance", target = "98%", achieved = "99.1%", status = "Exceeded", trend = "+1.1%" }
            };
        }
    }
}
