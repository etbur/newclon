using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using MySqlConnector;
using Dapper;

namespace CleaningManagmentSystem.Pages
{
    public class PublicSubCityOption
    {
        public int Id { get; set; }
        public string Name { get; set; } = "";
    }

    public class PublicWeredaOption
    {
        public int Id { get; set; }
        public string Name { get; set; } = "";
        public string SubCityName { get; set; } = "";
    }

    public class PublicZoneOption
    {
        public int Id { get; set; }
        public string Name { get; set; } = "";
    }

    public class PublicComplaintTrackResult
    {
        public string TicketNumber { get; set; } = "";
        public string SubmittedBy { get; set; } = "";
        public string Subject { get; set; } = "";
        public string Category { get; set; } = "";
        public string Priority { get; set; } = "";
        public string Status { get; set; } = "";
        public string SubCityName { get; set; } = "";
        public string WeredaName { get; set; } = "";
        public string ZoneName { get; set; } = "";
        public string LocationAddress { get; set; } = "";
        public string AssignedToName { get; set; } = "";
        public string ResolutionNotes { get; set; } = "";
        public DateTime CreatedAt { get; set; }
        public DateTime? ResolvedAt { get; set; }
    }

    [IgnoreAntiforgeryToken]
    public class ComplaintModel : PageModel
    {
        private readonly string _cs;
        public ComplaintModel(IConfiguration cfg)
            => _cs = cfg.GetConnectionString("DefaultConnection") ?? "";

        public List<PublicSubCityOption> SubCities { get; set; } = new();
        public List<PublicWeredaOption> Weredas { get; set; } = new();
        public List<PublicZoneOption> Zones { get; set; } = new();

        [BindProperty(SupportsGet = true)] public string? TrackTicket { get; set; }
        public PublicComplaintTrackResult? TrackedComplaint { get; set; }
        public bool TrackSearched { get; set; }

        [TempData] public string? CreatedTicket { get; set; }
        [TempData] public string? CreatedPriority { get; set; }
        [TempData] public string? ErrorMessage { get; set; }

        [BindProperty] public string SubmittedBy { get; set; } = "";
        [BindProperty] public string ComplainantPhone { get; set; } = "";
        [BindProperty] public string ComplainantEmail { get; set; } = "";
        [BindProperty] public int? SubCityId { get; set; }
        [BindProperty] public int? WeredaId { get; set; }
        [BindProperty] public string ZoneName { get; set; } = "";
        [BindProperty] public string LocationAddress { get; set; } = "";
        [BindProperty] public string Category { get; set; } = "Missed Collection";
        [BindProperty] public string Priority { get; set; } = "medium";
        [BindProperty] public string Subject { get; set; } = "";
        [BindProperty] public string Description { get; set; } = "";

        public void OnGet()
        {
            EnsureComplaintsTable();
            LoadLocations();

            if (!string.IsNullOrWhiteSpace(TrackTicket))
            {
                TrackSearched = true;
                LookupTicket(TrackTicket.Trim());
            }
        }

        public IActionResult OnPost()
        {
            EnsureComplaintsTable();
            LoadLocations();

            if (string.IsNullOrWhiteSpace(Subject))
            {
                ErrorMessage = "Please enter a brief subject for your complaint.";
                return Page();
            }

            if (string.IsNullOrWhiteSpace(ComplainantPhone) && string.IsNullOrWhiteSpace(ComplainantEmail))
            {
                ErrorMessage = "Please provide a phone number or email address so our team can follow up.";
                return Page();
            }

            var validPriorities = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "low", "medium", "high", "urgent" };
            var normPriority = validPriorities.Contains(Priority ?? "") ? Priority!.ToLower() : "medium";
            var ticket = $"CMP-{DateTime.Now:yyyyMMdd}-{Random.Shared.Next(100, 999)}";

            try
            {
                using var db = new MySqlConnection(_cs);

                // Resolve sub_city_id from selected wereda's subcity name if user left Sub-City blank
                int? resolvedSubCityId = (SubCityId.HasValue && SubCityId.Value > 0) ? SubCityId.Value : null;
                if (!resolvedSubCityId.HasValue && WeredaId.HasValue && WeredaId.Value > 0)
                {
                    resolvedSubCityId = db.ExecuteScalar<int?>(@"
                        SELECT sc.id
                        FROM weredas w
                        JOIN sub_cities sc ON LOWER(TRIM(sc.name)) = LOWER(TRIM(w.subcity))
                        WHERE w.id = @Wid
                        LIMIT 1",
                        new { Wid = WeredaId.Value });
                }

                db.Execute(@"
                    INSERT INTO complaints (
                        ticket_number, submitted_by, complainant_phone, complainant_email,
                        subject, category, zone_name, wereda_id, location_address,
                        description, priority, status, sub_city_id, created_at, updated_at
                    ) VALUES (
                        @TicketNumber, @SubmittedBy, @ComplainantPhone, @ComplainantEmail,
                        @Subject, @Category, @ZoneName, @WeredaId, @LocationAddress,
                        @Description, @Priority, 'open', @SubCityId, NOW(), NOW()
                    )",
                    new
                    {
                        TicketNumber = ticket,
                        SubmittedBy = string.IsNullOrWhiteSpace(SubmittedBy) ? "Anonymous Citizen" : SubmittedBy.Trim(),
                        ComplainantPhone = (ComplainantPhone ?? "").Trim(),
                        ComplainantEmail = (ComplainantEmail ?? "").Trim(),
                        Subject = Subject.Trim(),
                        Category = string.IsNullOrWhiteSpace(Category) ? "Missed Collection" : Category.Trim(),
                        ZoneName = (ZoneName ?? "").Trim(),
                        WeredaId = (WeredaId.HasValue && WeredaId.Value > 0) ? WeredaId.Value : (int?)null,
                        LocationAddress = (LocationAddress ?? "").Trim(),
                        Description = (Description ?? "").Trim(),
                        Priority = normPriority,
                        SubCityId = resolvedSubCityId
                    });

                // Notify managers / superadmins (best-effort)
                try
                {
                    var isUrgent = normPriority is "urgent" or "high";
                    var notifTitle = isUrgent
                        ? $"🚨 Urgent Public Complaint: {ticket}"
                        : $"New Public Complaint: {ticket}";
                    var notifBody = $"{Subject.Trim()} ({Category}) — Priority: {normPriority.ToUpper()}";

                    var managerIds = db.Query<int>(@"
                        SELECT id FROM users
                        WHERE is_active = 1
                          AND LOWER(role) IN ('manager','superadmin','citymanager','cityadmin','dispatchofficer')
                          AND (@ScId IS NULL OR sub_city_id = @ScId OR sub_city_id = 0 OR sub_city_id IS NULL)
                        LIMIT 20",
                        new { ScId = resolvedSubCityId }).ToList();

                    foreach (var uid in managerIds)
                    {
                        db.Execute(@"
                            INSERT INTO transport_notifications
                            (recipient_user_id, transport_request_id, request_number, title, body, notification_type, is_read, created_at)
                            VALUES (@Uid, NULL, @ReqNum, @Title, @Body, @Type, 0, NOW())",
                            new
                            {
                                Uid = uid,
                                ReqNum = ticket,
                                Title = notifTitle,
                                Body = notifBody,
                                Type = isUrgent ? "Urgent" : "Info"
                            });
                    }
                }
                catch { }

                CreatedTicket = ticket;
                CreatedPriority = normPriority;
                return RedirectToPage("/Complaint", new { TrackTicket = ticket });
            }
            catch (Exception ex)
            {
                ErrorMessage = "Unable to submit complaint right now: " + ex.Message;
                return Page();
            }
        }

        private void EnsureComplaintsTable()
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

        private void LoadLocations()
        {
            using var db = new MySqlConnection(_cs);
            try
            {
                SubCities = db.Query<PublicSubCityOption>(
                    "SELECT id AS Id, name AS Name FROM sub_cities WHERE is_active = 1 ORDER BY name ASC").ToList();
            }
            catch { SubCities = new(); }

            try
            {
                Weredas = db.Query<PublicWeredaOption>(
                    "SELECT id AS Id, name AS Name, COALESCE(subcity, '') AS SubCityName FROM weredas WHERE is_active = 1 ORDER BY name ASC").ToList();
            }
            catch { Weredas = new(); }

            try
            {
                Zones = db.Query<PublicZoneOption>(
                    "SELECT id AS Id, name AS Name FROM zones WHERE is_active = 1 ORDER BY name ASC").ToList();
            }
            catch { Zones = new(); }
        }

        private void LookupTicket(string ticket)
        {
            try
            {
                using var db = new MySqlConnection(_cs);
                TrackedComplaint = db.QueryFirstOrDefault<PublicComplaintTrackResult>(@"
                    SELECT
                        COALESCE(c.ticket_number, CONCAT('CMP-', LPAD(c.id, 5, '0'))) AS TicketNumber,
                        COALESCE(c.submitted_by, 'Anonymous Citizen') AS SubmittedBy,
                        c.subject AS Subject,
                        COALESCE(c.category, 'Missed Collection') AS Category,
                        COALESCE(c.priority, 'medium') AS Priority,
                        COALESCE(c.status, 'open') AS Status,
                        COALESCE(sc.name, '') AS SubCityName,
                        COALESCE(w.name, '') AS WeredaName,
                        COALESCE(c.zone_name, '') AS ZoneName,
                        COALESCE(c.location_address, '') AS LocationAddress,
                        COALESCE(c.assigned_to_name, u.name, '') AS AssignedToName,
                        COALESCE(c.resolution_notes, '') AS ResolutionNotes,
                        c.created_at AS CreatedAt,
                        c.resolved_at AS ResolvedAt
                    FROM complaints c
                    LEFT JOIN sub_cities sc ON c.sub_city_id = sc.id
                    LEFT JOIN weredas w ON c.wereda_id = w.id
                    LEFT JOIN users u ON c.assigned_to_user_id = u.id
                    WHERE LOWER(TRIM(COALESCE(c.ticket_number, ''))) = LOWER(@T)
                       OR CONCAT('CMP-', LPAD(c.id, 5, '0')) = UPPER(@T)
                    LIMIT 1",
                    new { T = ticket });
            }
            catch
            {
                TrackedComplaint = null;
            }
        }
    }
}
