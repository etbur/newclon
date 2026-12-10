using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using MySqlConnector;
using Dapper;

namespace CleaningManagmentSystem.Pages.Dashboard.Manager
{
    public class ComplaintItem
    {
        public int Id { get; set; }
        public string TicketNumber { get; set; } = "";
        public string SubmittedBy { get; set; } = "";
        public string ComplainantPhone { get; set; } = "";
        public string ComplainantEmail { get; set; } = "";
        public string Subject { get; set; } = "";
        public string Category { get; set; } = "Missed Collection";
        public string ZoneName { get; set; } = "";
        public int? WeredaId { get; set; }
        public string WeredaName { get; set; } = "";
        public string LocationAddress { get; set; } = "";
        public string Description { get; set; } = "";
        public string Priority { get; set; } = "medium"; // low, medium, high, urgent
        public string Status { get; set; } = "open"; // open, in_progress, resolved, rejected
        public int? AssignedToUserId { get; set; }
        public string AssignedToName { get; set; } = "";
        public string ResolutionNotes { get; set; } = "";
        public DateTime? ResolvedAt { get; set; }
        public string ResolvedBy { get; set; } = "";
        public DateTime CreatedAt { get; set; }
        public DateTime UpdatedAt { get; set; }
    }

    public class StaffOption
    {
        public int Id { get; set; }
        public string Name { get; set; } = "";
        public string Role { get; set; } = "";
    }

    public class WeredaItem
    {
        public int Id { get; set; }
        public string Name { get; set; } = "";
    }

    [IgnoreAntiforgeryToken]
    public class ComplaintsModel : PageModel
    {
        private readonly string _cs;

        public List<ComplaintItem> Complaints { get; set; } = new();
        public List<StaffOption> StaffList { get; set; } = new();
        public List<WeredaItem> WeredaList { get; set; } = new();

        public int TotalComplaints => Complaints.Count;
        public int OpenComplaints => Complaints.Count(c => c.Status.Equals("open", StringComparison.OrdinalIgnoreCase));
        public int InProgressComplaints => Complaints.Count(c => c.Status.Equals("in_progress", StringComparison.OrdinalIgnoreCase));
        public int ResolvedComplaints => Complaints.Count(c => c.Status.Equals("resolved", StringComparison.OrdinalIgnoreCase));
        public int RejectedComplaints => Complaints.Count(c => c.Status.Equals("rejected", StringComparison.OrdinalIgnoreCase));
        public int UrgentComplaints => Complaints.Count(c => c.Priority.Equals("urgent", StringComparison.OrdinalIgnoreCase) || c.Priority.Equals("high", StringComparison.OrdinalIgnoreCase));

        public double ResolutionRate => TotalComplaints > 0 ? Math.Round((double)ResolvedComplaints / TotalComplaints * 100, 1) : 0;

        [TempData] public string SuccessMessage { get; set; } = "";
        [TempData] public string ErrorMessage { get; set; } = "";

        // Form Bindings
        [BindProperty] public int Id { get; set; }
        [BindProperty] public string TicketNumber { get; set; } = "";
        [BindProperty] public string SubmittedBy { get; set; } = "";
        [BindProperty] public string ComplainantPhone { get; set; } = "";
        [BindProperty] public string ComplainantEmail { get; set; } = "";
        [BindProperty] public string Subject { get; set; } = "";
        [BindProperty] public string Category { get; set; } = "Missed Collection";
        [BindProperty] public string ZoneName { get; set; } = "";
        [BindProperty] public int? WeredaId { get; set; }
        [BindProperty] public string LocationAddress { get; set; } = "";
        [BindProperty] public string Description { get; set; } = "";
        [BindProperty] public string Priority { get; set; } = "medium";
        [BindProperty] public string Status { get; set; } = "open";
        [BindProperty] public int? AssignedToUserId { get; set; }
        [BindProperty] public string AssignedToName { get; set; } = "";
        [BindProperty] public string ResolutionNotes { get; set; } = "";

        public ComplaintsModel(IConfiguration cfg)
            => _cs = cfg.GetConnectionString("DefaultConnection") ?? "";

        public IActionResult OnGet()
        {
            var role = (HttpContext.Session.GetString("UserRole") ?? "").ToLower();
            if (HttpContext.Session.GetInt32("UserId") == null ||
                role is not ("manager" or "superadmin" or "hr" or "citymanager" or "cityadmin" or "dispatchofficer"))
            {
                return RedirectToPage("/Login");
            }

            EnsureTableSchema();
            LoadStaffAndWeredas();
            LoadComplaints();
            return Page();
        }

        private void EnsureTableSchema()
        {
            try
            {
                using var db = new MySqlConnection(_cs);
                db.Execute(@"
                    CREATE TABLE IF NOT EXISTS complaints (
                        id                  INT AUTO_INCREMENT PRIMARY KEY,
                        ticket_number       VARCHAR(100) NULL,
                        submitted_by        VARCHAR(200) DEFAULT '',
                        complainant_phone   VARCHAR(50)  DEFAULT '',
                        complainant_email   VARCHAR(200) DEFAULT '',
                        subject             VARCHAR(300) NOT NULL,
                        category            VARCHAR(100) DEFAULT 'Missed Collection',
                        zone_name           VARCHAR(200) DEFAULT '',
                        wereda_id           INT          NULL,
                        location_address    VARCHAR(300) DEFAULT '',
                        description         TEXT         NULL,
                        priority            VARCHAR(20)  DEFAULT 'medium',
                        status              VARCHAR(30)  DEFAULT 'open',
                        assigned_to_user_id INT          NULL,
                        assigned_to_name    VARCHAR(200) DEFAULT '',
                        resolution_notes    TEXT         NULL,
                        resolved_at         DATETIME     NULL,
                        resolved_by         VARCHAR(200) DEFAULT '',
                        sub_city_id         INT          NULL,
                        created_at          DATETIME     DEFAULT NOW(),
                        updated_at          DATETIME     DEFAULT NOW() ON UPDATE NOW()
                    )");
            }
            catch { }
        }

        private void LoadStaffAndWeredas()
        {
            try
            {
                using var db = new MySqlConnection(_cs);
                StaffList = db.Query<StaffOption>(@"
                    SELECT id AS Id, name AS Name, role AS Role
                    FROM users
                    WHERE role IN ('manager', 'staff', 'superadmin', 'dispatchofficer', 'wereda_mahberat')
                      AND is_active = 1
                    ORDER BY name ASC").ToList();

                WeredaList = db.Query<WeredaItem>(@"
                    SELECT id AS Id, name AS Name
                    FROM weredas
                    WHERE is_active = 1
                    ORDER BY name ASC").ToList();
            }
            catch
            {
                StaffList = new();
                WeredaList = new();
            }
        }

        private void LoadComplaints()
        {
            try
            {
                using var db = new MySqlConnection(_cs);
                var scId = HttpContext.Session.GetInt32("SubCityId") ?? 0;

                Complaints = db.Query<ComplaintItem>(@"
                    SELECT 
                        c.id AS Id,
                        COALESCE(c.ticket_number, CONCAT('CMP-', LPAD(c.id, 5, '0'))) AS TicketNumber,
                        COALESCE(c.submitted_by, 'Anonymous Citizen') AS SubmittedBy,
                        COALESCE(c.complainant_phone, '') AS ComplainantPhone,
                        COALESCE(c.complainant_email, '') AS ComplainantEmail,
                        c.subject AS Subject,
                        COALESCE(c.category, 'Missed Collection') AS Category,
                        COALESCE(c.zone_name, '') AS ZoneName,
                        c.wereda_id AS WeredaId,
                        COALESCE(w.name, '') AS WeredaName,
                        COALESCE(c.location_address, '') AS LocationAddress,
                        COALESCE(c.description, '') AS Description,
                        COALESCE(c.priority, 'medium') AS Priority,
                        COALESCE(c.status, 'open') AS Status,
                        c.assigned_to_user_id AS AssignedToUserId,
                        COALESCE(c.assigned_to_name, u.name, '') AS AssignedToName,
                        COALESCE(c.resolution_notes, '') AS ResolutionNotes,
                        c.resolved_at AS ResolvedAt,
                        COALESCE(c.resolved_by, '') AS ResolvedBy,
                        c.created_at AS CreatedAt,
                        c.updated_at AS UpdatedAt
                    FROM complaints c
                    LEFT JOIN weredas w ON c.wereda_id = w.id
                    LEFT JOIN users u ON c.assigned_to_user_id = u.id
                    WHERE (@sc = 0 OR c.sub_city_id = @sc OR c.sub_city_id IS NULL)
                    ORDER BY 
                        CASE WHEN c.status = 'open' THEN 1
                             WHEN c.status = 'in_progress' THEN 2
                             WHEN c.status = 'resolved' THEN 3
                             ELSE 4 END,
                        c.created_at DESC
                    LIMIT 300",
                    new { sc = scId }).ToList();
            }
            catch (Exception ex)
            {
                ErrorMessage = "Error loading complaints: " + ex.Message;
                Complaints = new();
            }
        }

        public IActionResult OnPostCreate()
        {
            var role = (HttpContext.Session.GetString("UserRole") ?? "").ToLower();
            if (HttpContext.Session.GetInt32("UserId") == null ||
                role is not ("manager" or "superadmin" or "hr" or "citymanager" or "cityadmin" or "dispatchofficer"))
            {
                return RedirectToPage("/Login");
            }

            if (string.IsNullOrWhiteSpace(Subject))
            {
                ErrorMessage = "Complaint subject is required.";
                return RedirectToPage();
            }

            if (string.IsNullOrWhiteSpace(TicketNumber))
            {
                TicketNumber = $"CMP-{DateTime.Now:yyyyMMdd}-{new Random().Next(100, 999)}";
            }
            TicketNumber = TicketNumber.Trim();

            try
            {
                using var db = new MySqlConnection(_cs);
                var scId = HttpContext.Session.GetInt32("SubCityId") ?? 0;

                string resolvedAssignee = AssignedToName;
                if (AssignedToUserId.HasValue && AssignedToUserId.Value > 0)
                {
                    var uName = db.ExecuteScalar<string>("SELECT name FROM users WHERE id = @Id", new { Id = AssignedToUserId.Value });
                    if (!string.IsNullOrEmpty(uName)) resolvedAssignee = uName;
                }

                string query = @"
                    INSERT INTO complaints (
                        ticket_number, submitted_by, complainant_phone, complainant_email,
                        subject, category, zone_name, wereda_id, location_address,
                        description, priority, status, assigned_to_user_id, assigned_to_name,
                        sub_city_id, created_at, updated_at
                    ) VALUES (
                        @TicketNumber, @SubmittedBy, @ComplainantPhone, @ComplainantEmail,
                        @Subject, @Category, @ZoneName, @WeredaId, @LocationAddress,
                        @Description, @Priority, @Status, @AssignedToUserId, @AssignedToName,
                        @SubCityId, NOW(), NOW()
                    )";

                db.Execute(query, new
                {
                    TicketNumber,
                    SubmittedBy = string.IsNullOrWhiteSpace(SubmittedBy) ? "Citizen" : SubmittedBy.Trim(),
                    ComplainantPhone = ComplainantPhone ?? "",
                    ComplainantEmail = ComplainantEmail ?? "",
                    Subject = Subject.Trim(),
                    Category = string.IsNullOrWhiteSpace(Category) ? "Missed Collection" : Category,
                    ZoneName = ZoneName ?? "",
                    WeredaId = WeredaId > 0 ? WeredaId : null,
                    LocationAddress = LocationAddress ?? "",
                    Description = Description ?? "",
                    Priority = string.IsNullOrWhiteSpace(Priority) ? "medium" : Priority.ToLower(),
                    Status = string.IsNullOrWhiteSpace(Status) ? "open" : Status.ToLower(),
                    AssignedToUserId = AssignedToUserId > 0 ? AssignedToUserId : null,
                    AssignedToName = resolvedAssignee ?? "",
                    SubCityId = scId > 0 ? (int?)scId : null
                });

                SuccessMessage = $"Complaint ticket '{TicketNumber}' registered successfully.";
            }
            catch (Exception ex)
            {
                ErrorMessage = "Error registering complaint: " + ex.Message;
            }

            return RedirectToPage();
        }

        public IActionResult OnPostEdit()
        {
            var role = (HttpContext.Session.GetString("UserRole") ?? "").ToLower();
            if (HttpContext.Session.GetInt32("UserId") == null ||
                role is not ("manager" or "superadmin" or "hr" or "citymanager" or "cityadmin" or "dispatchofficer"))
            {
                return RedirectToPage("/Login");
            }

            if (Id <= 0 || string.IsNullOrWhiteSpace(Subject))
            {
                ErrorMessage = "Invalid complaint details.";
                return RedirectToPage();
            }

            try
            {
                using var db = new MySqlConnection(_cs);
                string resolvedAssignee = AssignedToName;
                if (AssignedToUserId.HasValue && AssignedToUserId.Value > 0)
                {
                    var uName = db.ExecuteScalar<string>("SELECT name FROM users WHERE id = @Id", new { Id = AssignedToUserId.Value });
                    if (!string.IsNullOrEmpty(uName)) resolvedAssignee = uName;
                }

                string query = @"
                    UPDATE complaints
                    SET ticket_number = @TicketNumber,
                        submitted_by = @SubmittedBy,
                        complainant_phone = @ComplainantPhone,
                        complainant_email = @ComplainantEmail,
                        subject = @Subject,
                        category = @Category,
                        zone_name = @ZoneName,
                        wereda_id = @WeredaId,
                        location_address = @LocationAddress,
                        description = @Description,
                        priority = @Priority,
                        status = @Status,
                        assigned_to_user_id = @AssignedToUserId,
                        assigned_to_name = @AssignedToName,
                        resolution_notes = @ResolutionNotes,
                        updated_at = NOW()
                    WHERE id = @Id";

                db.Execute(query, new
                {
                    Id,
                    TicketNumber = TicketNumber ?? $"CMP-{Id:D5}",
                    SubmittedBy = string.IsNullOrWhiteSpace(SubmittedBy) ? "Citizen" : SubmittedBy.Trim(),
                    ComplainantPhone = ComplainantPhone ?? "",
                    ComplainantEmail = ComplainantEmail ?? "",
                    Subject = Subject.Trim(),
                    Category = string.IsNullOrWhiteSpace(Category) ? "Missed Collection" : Category,
                    ZoneName = ZoneName ?? "",
                    WeredaId = WeredaId > 0 ? WeredaId : null,
                    LocationAddress = LocationAddress ?? "",
                    Description = Description ?? "",
                    Priority = string.IsNullOrWhiteSpace(Priority) ? "medium" : Priority.ToLower(),
                    Status = string.IsNullOrWhiteSpace(Status) ? "open" : Status.ToLower(),
                    AssignedToUserId = AssignedToUserId > 0 ? AssignedToUserId : null,
                    AssignedToName = resolvedAssignee ?? "",
                    ResolutionNotes = ResolutionNotes ?? ""
                });

                SuccessMessage = $"Complaint '{TicketNumber}' updated successfully.";
            }
            catch (Exception ex)
            {
                ErrorMessage = "Error updating complaint: " + ex.Message;
            }

            return RedirectToPage();
        }

        public IActionResult OnPostResolve(int id, string resolutionNotes)
        {
            var role = (HttpContext.Session.GetString("UserRole") ?? "").ToLower();
            if (HttpContext.Session.GetInt32("UserId") == null ||
                role is not ("manager" or "superadmin" or "hr" or "citymanager" or "cityadmin" or "dispatchofficer"))
            {
                return RedirectToPage("/Login");
            }

            try
            {
                using var db = new MySqlConnection(_cs);
                var user = HttpContext.Session.GetString("UserName") ?? "Operations Manager";

                db.Execute(@"
                    UPDATE complaints 
                    SET status = 'resolved',
                        resolution_notes = @resolutionNotes,
                        resolved_at = NOW(),
                        resolved_by = @user,
                        updated_at = NOW()
                    WHERE id = @id",
                    new { id, resolutionNotes = resolutionNotes ?? "Resolved by Operations Manager.", user });

                SuccessMessage = "Complaint marked as Resolved with documentation.";
            }
            catch (Exception ex)
            {
                ErrorMessage = "Error resolving complaint: " + ex.Message;
            }

            return RedirectToPage();
        }

        public IActionResult OnPostDelete(int id)
        {
            var role = (HttpContext.Session.GetString("UserRole") ?? "").ToLower();
            if (HttpContext.Session.GetInt32("UserId") == null ||
                role is not ("manager" or "superadmin" or "hr" or "citymanager" or "cityadmin" or "dispatchofficer"))
            {
                return RedirectToPage("/Login");
            }

            try
            {
                using var db = new MySqlConnection(_cs);
                var ticket = db.ExecuteScalar<string>("SELECT ticket_number FROM complaints WHERE id = @id", new { id });
                int rows = db.Execute("DELETE FROM complaints WHERE id = @id", new { id });

                if (rows > 0)
                {
                    SuccessMessage = $"Complaint '{(string.IsNullOrEmpty(ticket) ? $"#{id}" : ticket)}' removed successfully.";
                }
                else
                {
                    ErrorMessage = "Complaint record not found.";
                }
            }
            catch (Exception ex)
            {
                ErrorMessage = "Error deleting complaint: " + ex.Message;
            }

            return RedirectToPage();
        }

        public IActionResult OnPostQuickStatus(int id, string newStatus)
        {
            var role = (HttpContext.Session.GetString("UserRole") ?? "").ToLower();
            if (HttpContext.Session.GetInt32("UserId") == null ||
                role is not ("manager" or "superadmin" or "hr" or "citymanager" or "cityadmin" or "dispatchofficer"))
            {
                return RedirectToPage("/Login");
            }

            try
            {
                using var db = new MySqlConnection(_cs);
                var user = HttpContext.Session.GetString("UserName") ?? "Operations Manager";
                
                string query = newStatus.ToLower() == "resolved"
                    ? "UPDATE complaints SET status = @newStatus, resolved_at = NOW(), resolved_by = @user, updated_at = NOW() WHERE id = @id"
                    : "UPDATE complaints SET status = @newStatus, updated_at = NOW() WHERE id = @id";

                db.Execute(query, new { id, newStatus = newStatus.ToLower(), user });
                SuccessMessage = $"Complaint status changed to '{newStatus}'.";
            }
            catch (Exception ex)
            {
                ErrorMessage = "Error updating status: " + ex.Message;
            }

            return RedirectToPage();
        }
    }
}
