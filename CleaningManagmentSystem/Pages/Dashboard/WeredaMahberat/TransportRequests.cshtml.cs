using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using MySqlConnector;
using Dapper;

namespace CleaningManagmentSystem.Pages.Dashboard.WeredaMahberat
{
    public class TransportRequestsModel : PageModel
    {
        private readonly string _cs;

        public TransportRequestsModel(IConfiguration cfg)
            => _cs = cfg.GetConnectionString("DefaultConnection") ?? "";

        // Stats
        public int TotalRequests      { get; set; }
        public int PendingRequests    { get; set; }
        public int InProgressRequests { get; set; }
        public int CompletedRequests  { get; set; }
        public int RejectedRequests   { get; set; }

        public string MahberatName { get; set; } = "Wereda Mahberat";
        public int    MahberatId   { get; set; } = 0;
        public int?   WeredaId     { get; set; }
        public string WeredaName   { get; set; } = "";

        // Request list
        public List<dynamic> Requests { get; set; } = new();
        public List<string> PickupLocations { get; set; } = new();
        public List<string> DestinationLocations { get; set; } = new();

        [BindProperty(SupportsGet = true)]
        public string? StatusFilter { get; set; }

        [BindProperty(SupportsGet = true)]
        public string? Search { get; set; }

        public IActionResult OnGet()
        {
            var userId    = HttpContext.Session.GetInt32("UserId") ?? 0;
            var userName  = HttpContext.Session.GetString("UserName");
            var subCityId = HttpContext.Session.GetInt32("SubCityId") ?? 0;

            if (userId <= 0 || string.IsNullOrEmpty(userName))
                return RedirectToPage("/Login");

            ResolveMahberat(userId, userName);

            using var db = new MySqlConnection(_cs);

            var param = new
            {
                uid    = userId,
                mid    = MahberatId,
                uname  = userName,
                mname  = MahberatName,
                status = StatusFilter ?? "",
                search = "%" + (Search ?? "") + "%"
            };

            string scope = @"WHERE (mahberat_user_id = @uid 
                                OR mahberat_id = @mid
                                OR mahberat_user_name = @uname 
                                OR mahberat_name = @mname 
                                OR mahberat_name LIKE CONCAT('%', @mname, '%')
                                OR driver_user_id IN (SELECT id FROM users WHERE mahberat_id = @mid))";

            // Stats
            TotalRequests = db.ExecuteScalar<int>(
                $"SELECT COUNT(*) FROM transport_requests {scope}", param);
            PendingRequests = db.ExecuteScalar<int>(
                $"SELECT COUNT(*) FROM transport_requests {scope} AND status='PendingDispatcher'", param);
            InProgressRequests = db.ExecuteScalar<int>(
                $"SELECT COUNT(*) FROM transport_requests {scope} AND status NOT IN ('PendingDispatcher','Paid','Completed','DispatcherRejected','StaffRejected')", param);
            CompletedRequests = db.ExecuteScalar<int>(
                $"SELECT COUNT(*) FROM transport_requests {scope} AND status IN ('Paid','Completed','StaffApproved')", param);
            RejectedRequests = db.ExecuteScalar<int>(
                $"SELECT COUNT(*) FROM transport_requests {scope} AND status IN ('DispatcherRejected','StaffRejected')", param);

            // Build query with optional filters
            var where = scope;
            if (!string.IsNullOrWhiteSpace(StatusFilter) && StatusFilter != "All")
                where += " AND status=@status";
            if (!string.IsNullOrWhiteSpace(Search))
                where += " AND (request_number LIKE @search OR pickup_location LIKE @search OR destination LIKE @search OR driver_name LIKE @search)";

            Requests = db.Query<dynamic>($@"
                SELECT request_number, pickup_location, destination,
                       driver_name, vehicle_plate,
                       requested_date, requested_time,
                       status, transport_cost, actual_kilogram,
                       mahberat_verified_at, mahberat_verification_notes,
                       staff_action_at, staff_notes, paid_at,
                       created_at, updated_at
                FROM transport_requests
                {where}
                ORDER BY created_at DESC
                LIMIT 200", param).ToList();

            LoadLocationOptions(db, scope, param);

            return Page();
        }

        public class SaveLocationInput
        {
            public string Type { get; set; } = "pickup";
            public string Name { get; set; } = "";
        }

        public IActionResult OnPostSaveLocation([FromBody] SaveLocationInput input)
        {
            var userId = HttpContext.Session.GetInt32("UserId") ?? 0;
            if (userId <= 0) return new JsonResult(new { success = false, message = "Unauthorized" });

            var locType = string.Equals(input?.Type, "destination", StringComparison.OrdinalIgnoreCase) ? "destination" : "pickup";
            var locName = (input?.Name ?? "").Trim();
            if (string.IsNullOrWhiteSpace(locName))
                return new JsonResult(new { success = false, message = "Location name is required" });

            using var db = new MySqlConnection(_cs);
            EnsureLocationTable(db);

            var exists = db.ExecuteScalar<int>(
                "SELECT COUNT(*) FROM transport_locations WHERE loc_type=@t AND LOWER(name)=LOWER(@n)",
                new { t = locType, n = locName });

            if (exists == 0)
            {
                db.Execute(
                    "INSERT INTO transport_locations (loc_type, name, created_by_user_id) VALUES (@t, @n, @uid)",
                    new { t = locType, n = locName, uid = userId });
            }

            return new JsonResult(new { success = true, name = locName, type = locType });
        }

        private void EnsureLocationTable(MySqlConnection db)
        {
            try
            {
                db.Execute(@"CREATE TABLE IF NOT EXISTS transport_locations (
                    id INT AUTO_INCREMENT PRIMARY KEY,
                    loc_type VARCHAR(30) NOT NULL,
                    name VARCHAR(200) NOT NULL,
                    created_by_user_id INT NULL,
                    created_at DATETIME DEFAULT CURRENT_TIMESTAMP
                )");
            }
            catch { }
        }

        private void LoadLocationOptions(MySqlConnection db, string scope, object param)
        {
            EnsureLocationTable(db);

            var pickups = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            if (!string.IsNullOrWhiteSpace(WeredaName))
                pickups.Add(WeredaName.Trim());

            try
            {
                foreach (var n in db.Query<string>("SELECT name FROM transport_locations WHERE loc_type='pickup' AND name IS NOT NULL AND TRIM(name) <> ''"))
                    pickups.Add(n.Trim());
            }
            catch { }

            try
            {
                foreach (var n in db.Query<string>($"SELECT DISTINCT pickup_location FROM transport_requests {scope} AND pickup_location IS NOT NULL AND TRIM(pickup_location) <> ''", param))
                    pickups.Add(n.Trim());
            }
            catch { }

            try
            {
                foreach (var n in db.Query<string>("SELECT name FROM weredas WHERE name IS NOT NULL AND TRIM(name) <> ''"))
                    pickups.Add(n.Trim());
            }
            catch { }

            PickupLocations = pickups.OrderBy(x => x).ToList();

            var dests = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            try
            {
                foreach (var n in db.Query<string>("SELECT name FROM transport_locations WHERE loc_type='destination' AND name IS NOT NULL AND TRIM(name) <> ''"))
                    dests.Add(n.Trim());
            }
            catch { }

            try
            {
                foreach (var n in db.Query<string>($"SELECT DISTINCT destination FROM transport_requests {scope} AND destination IS NOT NULL AND TRIM(destination) <> ''", param))
                    dests.Add(n.Trim());
            }
            catch { }

            DestinationLocations = dests.OrderBy(x => x).ToList();
        }

        private void ResolveMahberat(int userId, string userName)
        {
            try
            {
                using var db = new MySqlConnection(_cs);
                var row = db.QueryFirstOrDefault<dynamic>(
                    "SELECT id, name, wereda_id, wereda_name FROM mahberats WHERE user_id=@uid LIMIT 1",
                    new { uid = userId });

                if (row == null)
                {
                    row = db.QueryFirstOrDefault<dynamic>(
                        @"SELECT m.id, m.name, m.wereda_id, m.wereda_name 
                          FROM users u 
                          JOIN mahberats m ON m.id = u.mahberat_id 
                          WHERE u.id = @uid LIMIT 1",
                        new { uid = userId });
                }

                if (row == null && !string.IsNullOrWhiteSpace(userName))
                {
                    row = db.QueryFirstOrDefault<dynamic>(
                        "SELECT id, name, wereda_id, wereda_name FROM mahberats WHERE name LIKE CONCAT('%', @name, '%') LIMIT 1",
                        new { name = userName.Trim() });
                }

                if (row == null)
                {
                    row = db.QueryFirstOrDefault<dynamic>(
                        @"SELECT m.id, m.name, m.wereda_id, m.wereda_name
                          FROM users u
                          JOIN mahberats m ON (m.sub_city_id = u.sub_city_id AND LOWER(TRIM(m.name)) = LOWER(TRIM(u.name)))
                          WHERE u.id = @uid AND (m.is_active = 1 OR m.is_active IS NULL)
                          LIMIT 1",
                        new { uid = userId });
                }

                MahberatId   = row?.id != null ? Convert.ToInt32(row.id) : 0;
                MahberatName = (string)(row?.name ?? (string.IsNullOrWhiteSpace(userName) ? "Wereda Mahberat" : userName.Trim()));
                WeredaId     = row?.wereda_id != null ? (int?)Convert.ToInt32(row.wereda_id) : null;
                WeredaName   = (string)(row?.wereda_name ?? "");
            }
            catch
            {
                MahberatId   = 0;
                MahberatName = string.IsNullOrWhiteSpace(userName) ? "Wereda Mahberat" : userName.Trim();
            }
        }
    }
}
