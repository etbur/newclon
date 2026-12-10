using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Dapper;
using MySqlConnector;
using System.Collections.Generic;
using System.Threading.Tasks;
using Microsoft.Extensions.Configuration;
using System.Linq;
using System;

namespace CleaningManagmentSystem.Pages.Dashboard.DispatchOfficer
{
    public class RequestsModel : PageModel
    {
        private readonly IConfiguration _configuration;
        public List<RequestViewModel> PendingRequests { get; set; } = new();

        public RequestsModel(IConfiguration configuration)
        {
            _configuration = configuration;
        }

        public async Task<IActionResult> OnGetAsync()
        {
            // Session-based auth — consistent with all other DispatchOfficer pages
            var userName = HttpContext.Session.GetString("UserName");
            if (userName == null) return RedirectToPage("/Login");

            var role = HttpContext.Session.GetString("UserRole") ?? "";
            var allowed = new[] { "dispatchofficer", "dispatch_officer", "manager", "superadmin" };
            if (!allowed.Contains(role.ToLower())) return RedirectToPage("/Login");

            string connectionString = _configuration.GetConnectionString("DefaultConnection") ?? "";
            using var connection = new MySqlConnection(connectionString);

            string query = @"
                SELECT r.id, r.request_type AS RequestType, r.urgency AS Urgency,
                       r.execution_status AS ExecutionStatus,
                       u.name AS RequestorName, r.requestor_role AS RequestorRole,
                       r.created_at AS CreatedAt
                FROM requests r
                LEFT JOIN users u ON r.requestor_id = u.id
                WHERE r.is_closed = FALSE
                ORDER BY r.created_at DESC";

            try
            {
                var requests = await connection.QueryAsync<RequestViewModel>(query);
                PendingRequests = requests.ToList();
            }
            catch
            {
                PendingRequests = new List<RequestViewModel>();
            }

            return Page();
        }

        public class RequestViewModel
        {
            public int Id { get; set; }
            public string RequestType { get; set; } = "";
            public string Urgency { get; set; } = "";
            public string ExecutionStatus { get; set; } = "";
            public string RequestorName { get; set; } = "";
            public string RequestorRole { get; set; } = "";
            public DateTime CreatedAt { get; set; }
        }
    }
}
