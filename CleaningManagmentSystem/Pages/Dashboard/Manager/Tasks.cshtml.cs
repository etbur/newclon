using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using MySqlConnector;
using Dapper;
using CleaningManagmentSystem.Models;
using CleaningManagmentSystem.Services;

namespace CleaningManagmentSystem.Pages.Dashboard.Manager
{
    [IgnoreAntiforgeryToken]
    public class TasksModel : PageModel
    {
        private readonly string _connectionString;
        private readonly RealtimeNotificationService _realtimeService;

        public TasksModel(IConfiguration configuration, RealtimeNotificationService realtimeService)
        {
            _connectionString = configuration.GetConnectionString("DefaultConnection") ?? "";
            _realtimeService = realtimeService;
        }

        public List<DeliveryTaskItem> TasksList { get; set; } = new();
        public List<DriverOption> DriversList { get; set; } = new();

        public int TotalTasks => TasksList.Count;
        public int PendingTasks => TasksList.Count(t => t.Status.Equals("Pending", StringComparison.OrdinalIgnoreCase));
        public int InProgressTasks => TasksList.Count(t => t.Status.Equals("In Progress", StringComparison.OrdinalIgnoreCase));
        public int CompletedTasks => TasksList.Count(t => t.Status.Equals("Completed", StringComparison.OrdinalIgnoreCase));
        public int CancelledTasks => TasksList.Count(t => t.Status.Equals("Cancelled", StringComparison.OrdinalIgnoreCase));
        public int HighPriorityTasks => TasksList.Count(t => t.Priority.Equals("High", StringComparison.OrdinalIgnoreCase) || t.Priority.Equals("Urgent", StringComparison.OrdinalIgnoreCase));

        [TempData] public string SuccessMessage { get; set; } = "";
        [TempData] public string ErrorMessage { get; set; } = "";

        // Form Bindings
        [BindProperty] public int Id { get; set; }
        [BindProperty] public string TaskNumber { get; set; } = "";
        [BindProperty] public int? DriverId { get; set; }
        [BindProperty] public string DriverName { get; set; } = "";
        [BindProperty] public string PickupLocation { get; set; } = "";
        [BindProperty] public string DropoffLocation { get; set; } = "";
        [BindProperty] public DateTime? TaskDate { get; set; } = DateTime.Today;
        [BindProperty] public string PickupTime { get; set; } = "";
        [BindProperty] public string Status { get; set; } = "Pending";
        [BindProperty] public string Priority { get; set; } = "Normal";
        [BindProperty] public string Description { get; set; } = "";
        [BindProperty] public string Notes { get; set; } = "";

        public IActionResult OnGet()
        {
            var role = (HttpContext.Session.GetString("UserRole") ?? "").ToLower();
            if (HttpContext.Session.GetInt32("UserId") == null ||
                role is not ("manager" or "superadmin" or "hr" or "dispatchofficer" or "citymanager" or "cityadmin"))
            {
                return RedirectToPage("/Login");
            }

            LoadDrivers();
            LoadTasks();
            return Page();
        }

        public async Task<IActionResult> OnPostCreate()
        {
            var role = (HttpContext.Session.GetString("UserRole") ?? "").ToLower();
            if (HttpContext.Session.GetInt32("UserId") == null ||
                role is not ("manager" or "superadmin" or "hr" or "dispatchofficer" or "citymanager" or "cityadmin"))
            {
                return RedirectToPage("/Login");
            }

            if (string.IsNullOrWhiteSpace(TaskNumber))
            {
                TaskNumber = "TSK-" + DateTime.Now.ToString("yyyyMMdd") + "-" + new Random().Next(100, 999);
            }
            TaskNumber = TaskNumber.Trim();

            try
            {
                using var connection = new MySqlConnection(_connectionString);
                await connection.OpenAsync();
                
                // Check if task number exists
                int exists = await connection.ExecuteScalarAsync<int>(
                    "SELECT COUNT(*) FROM delivery_tasks WHERE task_number = @TaskNumber",
                    new { TaskNumber });

                if (exists > 0)
                {
                    ErrorMessage = $"Task number '{TaskNumber}' already exists. Please use a unique number.";
                    return RedirectToPage();
                }

                // Resolve driver name
                string resolvedDriverName = ResolveDriverName(connection, DriverId, DriverName);

                int? currentUserId = HttpContext.Session.GetInt32("UserId");
                string currentUserName = HttpContext.Session.GetString("UserName") ?? "Manager";

                // Parse pickup time if provided
                TimeSpan? parsedTime = null;
                if (!string.IsNullOrWhiteSpace(PickupTime) && TimeSpan.TryParse(PickupTime, out var ts))
                {
                    parsedTime = ts;
                }

                string query = @"
                    INSERT INTO delivery_tasks (
                        task_number, driver_id, driver_name, pickup_location, dropoff_location,
                        task_date, pickup_time, status, priority, description, notes,
                        assigned_by, assigned_by_name, created_at, updated_at
                    ) VALUES (
                        @TaskNumber, @DriverId, @DriverName, @PickupLocation, @DropoffLocation,
                        @TaskDate, @PickupTime, @Status, @Priority, @Description, @Notes,
                        @AssignedBy, @AssignedByName, NOW(), NOW()
                    )";

                await connection.ExecuteAsync(query, new
                {
                    TaskNumber,
                    DriverId = DriverId > 0 ? DriverId : null,
                    DriverName = resolvedDriverName,
                    PickupLocation = PickupLocation ?? "",
                    DropoffLocation = DropoffLocation ?? "",
                    TaskDate = TaskDate ?? DateTime.Today,
                    PickupTime = parsedTime,
                    Status = string.IsNullOrWhiteSpace(Status) ? "Pending" : Status,
                    Priority = string.IsNullOrWhiteSpace(Priority) ? "Normal" : Priority,
                    Description = Description ?? "",
                    Notes = Notes ?? "",
                    AssignedBy = currentUserId,
                    AssignedByName = currentUserName
                });

                // 🔔 Send real-time notification to the assigned driver
                if (DriverId.HasValue && DriverId.Value > 0)
                {
                    await _realtimeService.CreateAndSendNotificationAsync(
                        _connectionString,
                        DriverId.Value,
                        null,
                        TaskNumber,
                        "🚨 New Task Assigned",
                        $"Task #{TaskNumber} ({PickupLocation} → {DropoffLocation}) assigned to you. Priority: {Priority}.",
                        "Action",
                        "job_assigned",
                        new
                        {
                            taskNumber = TaskNumber,
                            pickupLocation = PickupLocation,
                            dropoffLocation = DropoffLocation,
                            priority = Priority,
                            status = Status
                        });
                }

                SuccessMessage = $"Task '{TaskNumber}' created successfully.";
            }
            catch (Exception ex)
            {
                ErrorMessage = "Error creating task: " + ex.Message;
            }

            return RedirectToPage();
        }

        public async Task<IActionResult> OnPostEdit()
        {
            var role = (HttpContext.Session.GetString("UserRole") ?? "").ToLower();
            if (HttpContext.Session.GetInt32("UserId") == null ||
                role is not ("manager" or "superadmin" or "hr" or "dispatchofficer" or "citymanager" or "cityadmin"))
            {
                return RedirectToPage("/Login");
            }

            if (Id <= 0)
            {
                ErrorMessage = "Invalid Task ID.";
                return RedirectToPage();
            }

            if (string.IsNullOrWhiteSpace(TaskNumber))
            {
                ErrorMessage = "Task number cannot be empty.";
                return RedirectToPage();
            }
            TaskNumber = TaskNumber.Trim();

            try
            {
                using var connection = new MySqlConnection(_connectionString);
                await connection.OpenAsync();

                // Check duplicate task number for other tasks
                int dupCount = await connection.ExecuteScalarAsync<int>(
                    "SELECT COUNT(*) FROM delivery_tasks WHERE task_number = @TaskNumber AND id != @Id",
                    new { TaskNumber, Id });

                if (dupCount > 0)
                {
                    ErrorMessage = $"Task number '{TaskNumber}' is already used by another task.";
                    return RedirectToPage();
                }

                string resolvedDriverName = ResolveDriverName(connection, DriverId, DriverName);

                TimeSpan? parsedTime = null;
                if (!string.IsNullOrWhiteSpace(PickupTime) && TimeSpan.TryParse(PickupTime, out var ts))
                {
                    parsedTime = ts;
                }

                string query = @"
                    UPDATE delivery_tasks
                    SET task_number = @TaskNumber,
                        driver_id = @DriverId,
                        driver_name = @DriverName,
                        pickup_location = @PickupLocation,
                        dropoff_location = @DropoffLocation,
                        task_date = @TaskDate,
                        pickup_time = @PickupTime,
                        status = @Status,
                        priority = @Priority,
                        description = @Description,
                        notes = @Notes,
                        updated_at = NOW()
                    WHERE id = @Id";

                await connection.ExecuteAsync(query, new
                {
                    Id,
                    TaskNumber,
                    DriverId = DriverId > 0 ? DriverId : null,
                    DriverName = resolvedDriverName,
                    PickupLocation = PickupLocation ?? "",
                    DropoffLocation = DropoffLocation ?? "",
                    TaskDate = TaskDate ?? DateTime.Today,
                    PickupTime = parsedTime,
                    Status = string.IsNullOrWhiteSpace(Status) ? "Pending" : Status,
                    Priority = string.IsNullOrWhiteSpace(Priority) ? "Normal" : Priority,
                    Description = Description ?? "",
                    Notes = Notes ?? ""
                });

                // 🔔 If a driver is assigned, send real-time notification
                if (DriverId.HasValue && DriverId.Value > 0)
                {
                    await _realtimeService.CreateAndSendNotificationAsync(
                        _connectionString,
                        DriverId.Value,
                        null,
                        TaskNumber,
                        "🚨 Task Updated / Assigned",
                        $"Task #{TaskNumber} ({PickupLocation} → {DropoffLocation}) updated. Priority: {Priority}.",
                        "Action",
                        "job_assigned",
                        new
                        {
                            taskNumber = TaskNumber,
                            pickupLocation = PickupLocation,
                            dropoffLocation = DropoffLocation,
                            priority = Priority,
                            status = Status
                        });
                }

                SuccessMessage = $"Task '{TaskNumber}' updated successfully.";
            }
            catch (Exception ex)
            {
                ErrorMessage = "Error updating task: " + ex.Message;
            }

            return RedirectToPage();
        }

        public IActionResult OnPostDelete(int id)
        {
            var role = (HttpContext.Session.GetString("UserRole") ?? "").ToLower();
            if (HttpContext.Session.GetInt32("UserId") == null ||
                role is not ("manager" or "superadmin" or "hr" or "dispatchofficer" or "citymanager" or "cityadmin"))
            {
                return RedirectToPage("/Login");
            }

            try
            {
                using var connection = new MySqlConnection(_connectionString);
                var taskNum = connection.ExecuteScalar<string>(
                    "SELECT task_number FROM delivery_tasks WHERE id = @id", new { id });

                int rows = connection.Execute("DELETE FROM delivery_tasks WHERE id = @id", new { id });
                if (rows > 0)
                {
                    SuccessMessage = $"Task '{(string.IsNullOrEmpty(taskNum) ? $"#{id}" : taskNum)}' deleted successfully.";
                }
                else
                {
                    ErrorMessage = "Task not found or already deleted.";
                }
            }
            catch (Exception ex)
            {
                ErrorMessage = "Error deleting task: " + ex.Message;
            }

            return RedirectToPage();
        }

        public IActionResult OnPostQuickStatus(int id, string newStatus)
        {
            var role = (HttpContext.Session.GetString("UserRole") ?? "").ToLower();
            if (HttpContext.Session.GetInt32("UserId") == null ||
                role is not ("manager" or "superadmin" or "hr" or "dispatchofficer" or "citymanager" or "cityadmin"))
            {
                return RedirectToPage("/Login");
            }

            try
            {
                using var connection = new MySqlConnection(_connectionString);
                connection.Execute(
                    "UPDATE delivery_tasks SET status = @newStatus, updated_at = NOW() WHERE id = @id",
                    new { id, newStatus });

                SuccessMessage = $"Status updated to '{newStatus}'.";
            }
            catch (Exception ex)
            {
                ErrorMessage = "Error updating status: " + ex.Message;
            }

            return RedirectToPage();
        }

        private void LoadDrivers()
        {
            try
            {
                using var connection = new MySqlConnection(_connectionString);
                
                // Fetch drivers from users table
                var userDrivers = connection.Query<DriverOption>(@"
                    SELECT id AS Id, name AS Name, COALESCE(phone, '') AS Phone, role AS Role
                    FROM users
                    WHERE role IN ('driver', 'outsource_driver', 'agency_driver', 'subcity_driver', 'cleaner') 
                      AND is_active = 1
                    ORDER BY name ASC").ToList();

                // Fetch drivers from drivers table
                var driversTable = connection.Query<DriverOption>(@"
                    SELECT id AS Id, full_name AS Name, COALESCE(phone, '') AS Phone, COALESCE(driver_category, 'Driver') AS Role
                    FROM drivers
                    WHERE is_active = 1
                    ORDER BY full_name ASC").ToList();

                // Combine and deduplicate
                var dict = new Dictionary<string, DriverOption>(StringComparer.OrdinalIgnoreCase);
                foreach (var d in userDrivers)
                {
                    if (!string.IsNullOrWhiteSpace(d.Name))
                        dict[d.Name] = d;
                }
                foreach (var d in driversTable)
                {
                    if (!string.IsNullOrWhiteSpace(d.Name) && !dict.ContainsKey(d.Name))
                        dict[d.Name] = d;
                }

                DriversList = dict.Values.OrderBy(x => x.Name).ToList();
            }
            catch
            {
                DriversList = new();
            }
        }

        private void LoadTasks()
        {
            try
            {
                using var connection = new MySqlConnection(_connectionString);
                TasksList = connection.Query<DeliveryTaskItem>(@"
                    SELECT 
                        t.id AS Id,
                        t.task_number AS TaskNumber,
                        t.driver_id AS DriverId,
                        COALESCE(NULLIF(t.driver_name, ''), u.name, d.full_name, '') AS DriverName,
                        COALESCE(u.phone, d.phone, '') AS DriverPhone,
                        COALESCE(t.pickup_location, '') AS PickupLocation,
                        COALESCE(t.dropoff_location, '') AS DropoffLocation,
                        t.task_date AS TaskDate,
                        t.pickup_time AS PickupTime,
                        COALESCE(t.status, 'Pending') AS Status,
                        COALESCE(t.priority, 'Normal') AS Priority,
                        COALESCE(t.description, '') AS Description,
                        COALESCE(t.notes, '') AS Notes,
                        t.assigned_by AS AssignedBy,
                        COALESCE(t.assigned_by_name, '') AS AssignedByName,
                        t.created_at AS CreatedAt,
                        t.updated_at AS UpdatedAt
                    FROM delivery_tasks t
                    LEFT JOIN users u ON t.driver_id = u.id
                    LEFT JOIN drivers d ON t.driver_id = d.id
                    ORDER BY t.id DESC").ToList();
            }
            catch (Exception ex)
            {
                ErrorMessage = "Error loading tasks: " + ex.Message;
                TasksList = new();
            }
        }

        private string ResolveDriverName(MySqlConnection connection, int? driverId, string fallbackName)
        {
            if (driverId.HasValue && driverId.Value > 0)
            {
                var userName = connection.ExecuteScalar<string>(
                    "SELECT name FROM users WHERE id = @Id", new { Id = driverId.Value });
                if (!string.IsNullOrEmpty(userName)) return userName;

                var drvName = connection.ExecuteScalar<string>(
                    "SELECT full_name FROM drivers WHERE id = @Id", new { Id = driverId.Value });
                if (!string.IsNullOrEmpty(drvName)) return drvName;
            }

            return fallbackName ?? "";
        }

        public class DeliveryTaskItem
        {
            public int Id { get; set; }
            public string TaskNumber { get; set; } = "";
            public int? DriverId { get; set; }
            public string DriverName { get; set; } = "";
            public string DriverPhone { get; set; } = "";
            public string PickupLocation { get; set; } = "";
            public string DropoffLocation { get; set; } = "";
            public DateTime? TaskDate { get; set; }
            public TimeSpan? PickupTime { get; set; }
            public string Status { get; set; } = "Pending";
            public string Priority { get; set; } = "Normal";
            public string Description { get; set; } = "";
            public string Notes { get; set; } = "";
            public int? AssignedBy { get; set; }
            public string AssignedByName { get; set; } = "";
            public DateTime? CreatedAt { get; set; }
            public DateTime? UpdatedAt { get; set; }

            public string FormattedTime => PickupTime.HasValue 
                ? DateTime.Today.Add(PickupTime.Value).ToString("hh:mm tt") 
                : "";

            public string TimeInputValue => PickupTime.HasValue 
                ? PickupTime.Value.ToString(@"hh\:mm") 
                : "";
        }

        public class DriverOption
        {
            public int Id { get; set; }
            public string Name { get; set; } = "";
            public string Phone { get; set; } = "";
            public string Role { get; set; } = "";
        }
    }
}
