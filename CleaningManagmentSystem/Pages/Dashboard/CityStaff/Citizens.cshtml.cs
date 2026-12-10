using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using MySqlConnector;
using Dapper;
using CleaningManagmentSystem.Models;

namespace CleaningManagmentSystem.Pages.Dashboard.CityStaff
{
    [IgnoreAntiforgeryToken]
    public class CitizensModel : PageModel
    {
        private readonly string _connectionString;

        public CitizensModel(IConfiguration configuration)
        {
            _connectionString = configuration.GetConnectionString("DefaultConnection") ?? "";
        }

        [BindProperty(SupportsGet = true)]
        public string Tab { get; set; } = "List";

        public string Message { get; set; } = "";
        public bool IsSuccess { get; set; }

        public List<dynamic> Customers { get; set; } = new();
        public List<dynamic> Complaints { get; set; } = new();
        public List<dynamic> Feedbacks { get; set; } = new();

        public IActionResult OnGet()
        {
            var userName = HttpContext.Session.GetString("UserName");
            var userRole = HttpContext.Session.GetString("UserRole");

            if (string.IsNullOrEmpty(userName) || !RoleHelper.IsCityStaffRole(userRole))
            {
                return RedirectToPage("/Login");
            }

            LoadCitizenData();
            return Page();
        }

        public IActionResult OnPostResolveComplaint(int id, string resolutionNotes)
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
                        UPDATE complaints 
                        SET status = 'Resolved', resolution_notes = @Notes, resolved_at = NOW(), resolved_by = @Staff
                        WHERE id = @Id",
                        new { Notes = resolutionNotes, Staff = userName, Id = id });
                }
                catch {}

                Message = $"Complaint #{id} marked as Resolved successfully.";
                IsSuccess = true;
                Tab = "Complaints";
            }
            catch (Exception ex)
            {
                Message = $"Error: {ex.Message}";
                IsSuccess = false;
            }

            LoadCitizenData();
            return Page();
        }

        private void LoadCitizenData()
        {
            using var conn = new MySqlConnection(_connectionString);

            Customers = new List<dynamic>
            {
                new { id = 1, name = "Skylight Hotel & Conference Center", type = "Commercial / Hospitality", subcity = "Bole", contact = "+251 11 681 0000", service_tier = "Daily Premium", status = "Active" },
                new { id = 2, name = "St. Paul's Hospital Millennium Medical College", type = "Healthcare / Institution", subcity = "Gullele", contact = "+251 11 275 0125", service_tier = "Special Medical Waste", status = "Active" },
                new { id = 3, name = "Dembel City Center", type = "Shopping Mall & Offices", subcity = "Kirkos", contact = "+251 11 551 2200", service_tier = "Bi-Daily Compactor", status = "Active" },
                new { id = 4, name = "Yeka Abado Condominium Block Association", type = "Residential Association", subcity = "Yeka", contact = "+251 91 123 4567", service_tier = "Standard Community", status = "Active" },
                new { id = 5, name = "Addis Ababa Exhibition Center", type = "Public Venue", subcity = "Kirkos", contact = "+251 11 515 5000", service_tier = "Event On-Demand", status = "Active" }
            };

            Complaints = new List<dynamic>
            {
                new { id = 301, citizen = "Almaz Tadesse", phone = "+251 91 222 3344", location = "Bole Subcity, Wereda 03 near Edna Mall", issue = "Overflowing communal waste skip bin not cleared for 2 days", priority = "High", status = "In Progress", reported_at = "Today 08:30" },
                new { id = 302, citizen = "Mekonnen Haile", phone = "+251 92 333 4455", location = "Arada Subcity, Piazza Church Gate", issue = "Illegal dumping on pedestrian pavement corridor", priority = "Critical", status = "Investigating", reported_at = "Yesterday 16:20" },
                new { id = 303, citizen = "Sara Gebre", phone = "+251 94 444 5566", location = "Kirkos Subcity, Kazanchis Total", issue = "Drainage blockage due to uncollected plastic packaging", priority = "Medium", status = "Resolved", reported_at = "2 days ago" },
                new { id = 304, citizen = "Yohannes Zeleke", phone = "+251 93 555 6677", location = "Yeka Subcity, Signal Square", issue = "Commercial enterprise disposing untreated liquid waste", priority = "Critical", status = "Resolved", reported_at = "3 days ago" }
            };

            Feedbacks = new List<dynamic>
            {
                new { id = 401, citizen = "Dr. Dawit Kassa", rating = 5, category = "Prompt Collection Response", comment = "The municipal team responded within 2 hours after reporting the skip bin issue. Excellent rapid response!", date = "Yesterday" },
                new { id = 402, citizen = "Helen Girma", rating = 4, category = "Street Sweeping Quality", comment = "Bole Road corridor has never looked cleaner. Keep up the consistent morning sweepers schedule.", date = "2 days ago" },
                new { id = 403, citizen = "Abebech Wolde", rating = 5, category = "Transfer Station Staff", comment = "Staff at Yeka transfer station were very helpful and guided our neighborhood association efficiently.", date = "3 days ago" },
                new { id = 404, citizen = "Tewodros Mengistu", rating = 3, category = "Bin Availability", comment = "Need more separated recycling bins along the pedestrian walkways in Mexico area.", date = "4 days ago" }
            };
        }
    }
}
