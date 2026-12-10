using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using MySqlConnector;
using Dapper;
using CleaningManagmentSystem.Models;

namespace CleaningManagmentSystem.Pages.Dashboard.CityStaff
{
    [IgnoreAntiforgeryToken]
    public class ServiceRequestsModel : PageModel
    {
        private readonly string _connectionString;

        public ServiceRequestsModel(IConfiguration configuration)
        {
            _connectionString = configuration.GetConnectionString("DefaultConnection") ?? "";
        }

        [BindProperty(SupportsGet = true)]
        public string Status { get; set; } = "All";

        public List<dynamic> RequestList { get; set; } = new();

        public int CountNew { get; set; }
        public int CountAssigned { get; set; }
        public int CountInProgress { get; set; }
        public int CountCompleted { get; set; }

        public string Message { get; set; } = "";
        public bool IsSuccess { get; set; }

        public IActionResult OnGet()
        {
            var userName = HttpContext.Session.GetString("UserName");
            var userRole = HttpContext.Session.GetString("UserRole");

            if (string.IsNullOrEmpty(userName) || !RoleHelper.IsCityStaffRole(userRole))
            {
                return RedirectToPage("/Login");
            }

            LoadRequests();
            return Page();
        }

        public IActionResult OnPostUpdateStatus(int reqId, string newStatus)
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
                conn.Execute("UPDATE service_requests SET status = @Status, updated_at = NOW() WHERE id = @Id", new { Status = newStatus, Id = reqId });
                Message = $"Service Request #{reqId} updated to {newStatus}!";
                IsSuccess = true;
            }
            catch (Exception ex)
            {
                Message = $"Error: {ex.Message}";
                IsSuccess = false;
            }

            LoadRequests();
            return Page();
        }

        private void LoadRequests()
        {
            try
            {
                using var conn = new MySqlConnection(_connectionString);
                var all = conn.Query(@"
                    SELECT id, citizen_name, phone, wereda_name, request_type, description, status, created_at, urgency 
                    FROM service_requests 
                    ORDER BY id DESC").ToList();

                CountNew = all.Count(r => (string)r.status == "New" || (string)r.status == "Pending");
                CountAssigned = all.Count(r => (string)r.status == "Assigned");
                CountInProgress = all.Count(r => (string)r.status == "In Progress" || (string)r.status == "InProgress");
                CountCompleted = all.Count(r => (string)r.status == "Completed" || (string)r.status == "Resolved");

                var q = all.AsEnumerable();
                if (!string.IsNullOrEmpty(Status) && !Status.Equals("All", StringComparison.OrdinalIgnoreCase))
                {
                    if (Status.Equals("InProgress", StringComparison.OrdinalIgnoreCase))
                        q = q.Where(r => (string)r.status == "In Progress" || (string)r.status == "InProgress");
                    else if (Status.Equals("New", StringComparison.OrdinalIgnoreCase))
                        q = q.Where(r => (string)r.status == "New" || (string)r.status == "Pending");
                    else if (Status.Equals("Completed", StringComparison.OrdinalIgnoreCase))
                        q = q.Where(r => (string)r.status == "Completed" || (string)r.status == "Resolved");
                    else
                        q = q.Where(r => string.Equals((string)r.status, Status, StringComparison.OrdinalIgnoreCase));
                }

                RequestList = q.ToList();
            }
            catch
            {
                var mock = new List<dynamic>
                {
                    new { id = 301, citizen_name = "Dawit Haile", phone = "0911223344", wereda_name = "Wereda 02 - Kirkos", request_type = "Commercial Bulk Waste Pickup", description = "Hotel commercial waste bin overflow requiring heavy truck removal.", status = "New", urgency = "High", created_at = DateTime.Today },
                    new { id = 302, citizen_name = "Bethlehem Tadesse", phone = "0922334455", wereda_name = "Wereda 05 - Bole", request_type = "Corridor Sanitation", description = "Street debris cleanup along Ring Road crossing.", status = "Assigned", urgency = "Medium", created_at = DateTime.Today.AddDays(-1) },
                    new { id = 303, citizen_name = "Solomon Kebede", phone = "0933445566", wereda_name = "Wereda 01 - Yeka", request_type = "Recycling Bin Replacement", description = "Damaged public sorting container in community square.", status = "In Progress", urgency = "Normal", created_at = DateTime.Today.AddDays(-2) },
                    new { id = 304, citizen_name = "Marta Alemu", phone = "0944556677", wereda_name = "Wereda 07 - Arada", request_type = "Drainage Channel Clearance", description = "Post-rain silt accumulation cleared successfully.", status = "Completed", urgency = "Medium", created_at = DateTime.Today.AddDays(-3) }
                };

                CountNew = mock.Count(r => (string)r.status == "New");
                CountAssigned = mock.Count(r => (string)r.status == "Assigned");
                CountInProgress = mock.Count(r => (string)r.status == "In Progress");
                CountCompleted = mock.Count(r => (string)r.status == "Completed");

                var q = mock.AsEnumerable();
                if (!string.IsNullOrEmpty(Status) && !Status.Equals("All", StringComparison.OrdinalIgnoreCase))
                {
                    if (Status.Equals("InProgress", StringComparison.OrdinalIgnoreCase))
                        q = q.Where(r => (string)r.status == "In Progress");
                    else
                        q = q.Where(r => string.Equals((string)r.status, Status, StringComparison.OrdinalIgnoreCase));
                }
                RequestList = q.ToList();
            }
        }
    }
}
