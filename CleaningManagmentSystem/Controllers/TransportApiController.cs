using Microsoft.AspNetCore.Mvc;
using MySqlConnector;
using Dapper;
using System.Data;
using CleaningManagmentSystem.Models;
using CleaningManagmentSystem.Services;

namespace CleaningManagmentSystem.Controllers
{
    [ApiController]
    [Route("api/transport")]
    public class TransportApiController : ControllerBase
    {
        private readonly string _cs;
        private readonly RealtimeNotificationService _realtimeService;

        public TransportApiController(IConfiguration cfg, RealtimeNotificationService realtimeService)
        {
            _cs = cfg.GetConnectionString("DefaultConnection") ?? "";
            _realtimeService = realtimeService;
        }

        private static string NormalizeUploadUrl(string? raw)
        {
            if (string.IsNullOrWhiteSpace(raw)) return "";
            var cleaned = raw.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                .Select(u =>
                {
                    var idx = u.IndexOf("/uploads/", StringComparison.OrdinalIgnoreCase);
                    return idx >= 0 ? u.Substring(idx) : u;
                })
                .Where(u => !string.IsNullOrWhiteSpace(u));
            return string.Join(",", cleaned);
        }

        // ─────────────────────────────────────────────────────────────────────
        // GET /api/transport/requests?userId=X&role=WeredaMahberat|Driver|DispatchOfficer
        // ─────────────────────────────────────────────────────────────────────
        [HttpGet("requests")]
        public IActionResult GetRequests([FromQuery] int? userId, [FromQuery] string? role, [FromQuery] string? status, [FromQuery] int? subCityId = null)
        {
            using var db = new MySqlConnection(_cs);
            var conditions = new List<string>();
            var param = new Dapper.DynamicParameters();

            if (role?.ToLower() == "weredamahberat" && userId.HasValue)
            {
                conditions.Add("tr.mahberat_user_id = @UserId");
                param.Add("UserId", userId.Value);
            }
            else if (role?.ToLower() == "driver" && userId.HasValue)
            {
                // Return ONLY requests assigned to this specific driver.
                // Primary: match on driver_user_id (set when dispatcher assigns).
                // Fallback: name-match via users table for older records without driver_user_id.
                conditions.Add(@"(
                    tr.driver_user_id = @UserId
                    OR (tr.driver_user_id IS NULL
                        AND tr.driver_name = (SELECT name FROM users WHERE id = @UserId LIMIT 1))
                )");
                param.Add("UserId", userId.Value);
            }

            if (!string.IsNullOrEmpty(status))
            {
                conditions.Add("tr.status = @Status");
                param.Add("Status", status);
            }

            if (subCityId.HasValue && subCityId.Value > 0)
            {
                conditions.Add("(tr.sub_city_id = @SubCityId OR tr.sub_city_id IS NULL OR tr.sub_city_id = 0)");
                param.Add("SubCityId", subCityId.Value);
            }

            var where = conditions.Count > 0 ? "WHERE " + string.Join(" AND ", conditions) : "";

            var sql = $@"
                SELECT tr.*,
                       COALESCE(tr.driver_name, d.full_name)    AS driver_name,
                       COALESCE(tr.vehicle_plate, v.plate_number) AS vehicle_plate,
                       COALESCE(tr.receipt_wereda_id, m.wereda_id, w.id) AS wereda_id,
                       COALESCE(w.name, m.wereda_name) AS wereda_name,
                       COALESCE(tr.mahberat_id, m.id) AS mahberat_id,
                       COALESCE(NULLIF(TRIM(tr.mahberat_name), ''), m.name) AS mahberat_name,
                       oc.id AS outsource_company_id,
                       oc.company_name AS outsource_company_name,
                       pc.id AS private_company_id,
                       pc.company_name AS private_company_name
                FROM transport_requests tr
                LEFT JOIN drivers  d ON d.id = tr.driver_id
                LEFT JOIN vehicles v ON v.id = tr.vehicle_id
                LEFT JOIN mahberats m ON m.id = tr.mahberat_id
                    OR (tr.mahberat_id IS NULL AND tr.mahberat_user_id IS NOT NULL AND m.user_id = tr.mahberat_user_id)
                    OR (tr.mahberat_id IS NULL AND tr.mahberat_user_id IS NULL AND tr.mahberat_name IS NOT NULL AND LOWER(TRIM(m.name)) = LOWER(TRIM(tr.mahberat_name)))
                LEFT JOIN weredas w ON w.id = COALESCE(tr.receipt_wereda_id, m.wereda_id)
                LEFT JOIN users u ON u.id = tr.driver_user_id
                LEFT JOIN outsource_companies oc ON oc.id = u.outsource_company_id
                LEFT JOIN private_cleaning_companies pc ON pc.id = u.private_company_id
                {where}
                ORDER BY tr.created_at DESC";

            var rows = db.Query<dynamic>(sql, param).ToList();

            // Add computed helper fields for the mobile driver app
            var enriched = rows.Select(r =>
            {
                var dict   = (IDictionary<string, object>)r;
                var status = dict.TryGetValue("status", out var sv) ? sv?.ToString() ?? "" : "";
                var vcat   = dict.TryGetValue("vehicle_category", out var vc) ? vc?.ToString() ?? "" : "";
                var rcat   = dict.TryGetValue("request_category", out var rc) ? rc?.ToString() ?? "" : "";
                bool isSkipMahberat = string.Equals(vcat, "Outsource", StringComparison.OrdinalIgnoreCase)
                                   || string.Equals(vcat, "Private",   StringComparison.OrdinalIgnoreCase)
                                   || string.Equals(rcat, "Outsource", StringComparison.OrdinalIgnoreCase)
                                   || string.Equals(rcat, "Private",   StringComparison.OrdinalIgnoreCase);
                // Can submit receipt at MahberatApprovedPickup; outsource can also resubmit at ReceiptSubmitted
                dict["can_submit_receipt"] = status == "MahberatApprovedPickup"
                                          || status == "StaffRejected"
                                          || (isSkipMahberat && status == "ReceiptSubmitted");
                dict["can_accept"]         = status == "DriverAssigned";
                dict["can_pickup"]         = status == "DriverAccepted";
                dict["skip_mahberat"]      = isSkipMahberat;
                return r;
            }).ToList();

            return Ok(enriched);
        }

        // ─────────────────────────────────────────────────────────────────────
        // GET /api/transport/counts/summary?subCityId=X
        // ─────────────────────────────────────────────────────────────────────
        [HttpGet("counts/summary")]
        public IActionResult GetCountsSummary([FromQuery] int? subCityId)
        {
            using var db = new MySqlConnection(_cs);
            int pendingDispatcher = 0;
            try
            {
                if (subCityId.HasValue && subCityId.Value > 0)
                {
                    pendingDispatcher = db.ExecuteScalar<int>(
                        "SELECT COUNT(*) FROM transport_requests WHERE status = 'PendingDispatcher' AND (sub_city_id = @SubCityId OR sub_city_id IS NULL OR sub_city_id = 0)",
                        new { SubCityId = subCityId.Value });
                }
                else
                {
                    pendingDispatcher = db.ExecuteScalar<int>(
                        "SELECT COUNT(*) FROM transport_requests WHERE status = 'PendingDispatcher'");
                }
            }
            catch { }

            int pendingApprovals = 0;
            try
            {
                pendingApprovals = db.ExecuteScalar<int>(@"
                    SELECT 
                        (SELECT COUNT(*) FROM staff_receipts WHERE status = 'Pending' AND mahberat_approved = 1) +
                        (SELECT COUNT(*) FROM outsource_receipts WHERE status IN ('Pending', 'Registered')) +
                        (SELECT COUNT(*) FROM transport_requests WHERE status IN ('MahberatVerified', 'ReceiptSubmitted', 'ReceiptVerified')) +
                        (SELECT COUNT(*) FROM private_company_receipts WHERE status IN ('Pending', 'Registered'))");
            }
            catch { }

            return Ok(new
            {
                pendingDispatcher,
                pendingApprovals
            });
        }

        // ─────────────────────────────────────────────────────────────────────
        // GET /api/transport/outsource-companies/{id}/drivers
        // ─────────────────────────────────────────────────────────────────────
        [HttpGet("outsource-companies/{id:int}/drivers")]
        public IActionResult GetOutsourceCompanyDrivers(int id)
        {
            using var db = new MySqlConnection(_cs);
            var drivers = db.Query<dynamic>(@"
                SELECT 
                    u.id AS driver_user_id,
                    u.name AS driver_name,
                    u.email,
                    u.phone,
                    u.role,
                    u.is_active,
                    u.outsource_company_id,
                    oc.company_name AS outsource_company_name,
                    v.id AS vehicle_id,
                    v.plate_number,
                    v.vehicle_type,
                    v.status AS vehicle_status,
                    d.license_number,
                    d.license_type,
                    (SELECT COUNT(*) FROM outsource_receipts r 
                     WHERE (r.company_id = @CompanyId AND (r.driver_name = u.name OR (v.plate_number IS NOT NULL AND r.plate_number = v.plate_number)))) AS total_receipts
                FROM users u
                LEFT JOIN outsource_companies oc ON oc.id = u.outsource_company_id
                LEFT JOIN vehicles v ON (v.driver_user_id = u.id OR v.driver_id = u.id)
                LEFT JOIN drivers d ON (LOWER(d.email) = LOWER(u.email) OR d.full_name = u.name)
                WHERE u.outsource_company_id = @CompanyId
                ORDER BY u.name ASC",
                new { CompanyId = id }).ToList();

            var availableDrivers = db.Query<dynamic>(@"
                SELECT u.id, u.name, u.email, u.phone, u.role
                FROM users u
                WHERE (u.outsource_company_id IS NULL OR u.outsource_company_id = 0)
                  AND u.role IN ('outsource_driver', 'driver', 'cleaner')
                  AND u.is_active = 1
                ORDER BY u.name ASC").ToList();

            return Ok(new
            {
                company_id = id,
                drivers,
                available_drivers = availableDrivers
            });
        }

        // ─────────────────────────────────────────────────────────────────────
        // POST /api/transport/outsource-companies/{id}/link-driver
        // ─────────────────────────────────────────────────────────────────────
        [HttpPost("outsource-companies/{id:int}/link-driver")]
        public IActionResult LinkDriverToOutsourceCompany(int id, [FromBody] LinkDriverDto? dto)
        {
            if (dto == null || dto.DriverUserId <= 0)
                return BadRequest(new { success = false, message = "DriverUserId is required." });

            using var db = new MySqlConnection(_cs);
            db.Execute(@"
                UPDATE users 
                SET outsource_company_id = @CompanyId,
                    role = CASE WHEN role = 'driver' THEN 'outsource_driver' ELSE role END,
                    updated_at = NOW()
                WHERE id = @UserId",
                new { CompanyId = id, UserId = dto.DriverUserId });

            var driverName = db.ExecuteScalar<string>("SELECT name FROM users WHERE id = @Id", new { Id = dto.DriverUserId });
            var companyName = db.ExecuteScalar<string>("SELECT company_name FROM outsource_companies WHERE id = @Id", new { Id = id });

            return Ok(new
            {
                success = true,
                message = $"Driver '{driverName}' successfully linked to '{companyName}'."
            });
        }

        // ─────────────────────────────────────────────────────────────────────
        // POST /api/transport/outsource-companies/{id}/unlink-driver
        // ─────────────────────────────────────────────────────────────────────
        [HttpPost("outsource-companies/{id:int}/unlink-driver")]
        public IActionResult UnlinkDriverFromOutsourceCompany(int id, [FromBody] LinkDriverDto? dto)
        {
            if (dto == null || dto.DriverUserId <= 0)
                return BadRequest(new { success = false, message = "DriverUserId is required." });

            using var db = new MySqlConnection(_cs);
            db.Execute(@"
                UPDATE users 
                SET outsource_company_id = NULL,
                    updated_at = NOW()
                WHERE id = @UserId AND outsource_company_id = @CompanyId",
                new { UserId = dto.DriverUserId, CompanyId = id });

            var driverName = db.ExecuteScalar<string>("SELECT name FROM users WHERE id = @Id", new { Id = dto.DriverUserId });

            return Ok(new
            {
                success = true,
                message = $"Driver '{driverName}' unlinked from company."
            });
        }



        // ─────────────────────────────────────────────────────────────────────
        // GET /api/transport/requests/{id}
        // ─────────────────────────────────────────────────────────────────────
        [HttpGet("requests/{id:int}")]
        public IActionResult GetRequest(int id)
        {
            using var db = new MySqlConnection(_cs);

            var req = db.QueryFirstOrDefault<dynamic>(@"
                SELECT tr.*,
                       COALESCE(tr.driver_name, d.full_name)      AS driver_name,
                       COALESCE(tr.vehicle_plate, v.plate_number)  AS vehicle_plate,
                       COALESCE(tr.receipt_wereda_id, m.wereda_id, w.id) AS wereda_id,
                       COALESCE(w.name, m.wereda_name) AS wereda_name,
                       COALESCE(tr.mahberat_id, m.id) AS mahberat_id,
                       COALESCE(NULLIF(TRIM(tr.mahberat_name), ''), m.name) AS mahberat_name,
                       oc.id AS outsource_company_id,
                       oc.company_name AS outsource_company_name,
                       pc.id AS private_company_id,
                       pc.company_name AS private_company_name
                FROM transport_requests tr
                LEFT JOIN drivers  d ON d.id = tr.driver_id
                LEFT JOIN vehicles v ON v.id = tr.vehicle_id
                LEFT JOIN mahberats m ON m.id = tr.mahberat_id
                    OR (tr.mahberat_id IS NULL AND tr.mahberat_user_id IS NOT NULL AND m.user_id = tr.mahberat_user_id)
                    OR (tr.mahberat_id IS NULL AND tr.mahberat_user_id IS NULL AND tr.mahberat_name IS NOT NULL AND LOWER(TRIM(m.name)) = LOWER(TRIM(tr.mahberat_name)))
                LEFT JOIN weredas w ON w.id = COALESCE(tr.receipt_wereda_id, m.wereda_id)
                LEFT JOIN users u ON u.id = tr.driver_user_id
                LEFT JOIN outsource_companies oc ON oc.id = u.outsource_company_id
                LEFT JOIN private_cleaning_companies pc ON pc.id = u.private_company_id
                WHERE tr.id = @Id", new { Id = id });

            if (req == null) return NotFound(new { success = false, message = "Not found" });

            var logs = db.Query<dynamic>(@"
                SELECT * FROM transport_request_logs
                WHERE transport_request_id = @Id
                ORDER BY created_at ASC", new { Id = id }).ToList();

            return Ok(new { request = req, logs });
        }

        // ─────────────────────────────────────────────────────────────────────
        // GET /api/transport/stats?userId=X&role=WeredaMahberat
        // ─────────────────────────────────────────────────────────────────────
        [HttpGet("stats")]
        public IActionResult GetStats([FromQuery] int? userId, [FromQuery] string? role, [FromQuery] int? subCityId = null)
        {
            using var db = new MySqlConnection(_cs);
            string where = "";
            var param = new Dapper.DynamicParameters();
            param.Add("UserId", userId ?? 0);

            if (role?.ToLower() == "weredamahberat" && userId.HasValue)
                where += " AND mahberat_user_id = @UserId";

            if (subCityId.HasValue && subCityId.Value > 0)
            {
                where += " AND (sub_city_id = @SubCityId OR sub_city_id IS NULL OR sub_city_id = 0)";
                param.Add("SubCityId", subCityId.Value);
            }

            var rows = db.Query<dynamic>(
                $"SELECT status, COUNT(*) AS cnt FROM transport_requests WHERE 1=1 {where} GROUP BY status",
                param).ToList();

            var map = rows.ToDictionary(
                r => (string)r.status,
                r => (int)r.cnt);

            int Get(params string[] keys) => keys.Sum(k => map.TryGetValue(k, out var v) ? v : 0);

            return Ok(new
            {
                pending              = Get("PendingDispatcher"),
                assigned             = Get("DriverAssigned"),
                accepted             = Get("DriverAccepted"),
                pickedUp             = Get("PickedUp"),
                mahberatApproved     = Get("MahberatApprovedPickup"),
                receiptSubmitted     = Get("ReceiptSubmitted"),
                outsourceReceiptPending = Get("OutsourceReceiptPending"),
                receiptVerified      = Get("ReceiptVerified", "MahberatVerified"),
                staffApproved        = Get("StaffApproved"),
                subCityFinancePaid   = 0,
                agencyFinalPayment   = Get("AgencyFinalPayment"),
                closed               = Get("Closed"),
                paid                 = Get("Paid"),
                rejected             = Get("DispatcherRejected","DriverRejected","StaffRejected"),
                total                = map.Values.Sum()
            });
        }

        // ─────────────────────────────────────────────────────────────────────
        // GET /api/transport/drivers/for-request/{requestId}
        // Returns ONLY eligible drivers for this request, scoped by category:
        //   Private   → the one private_driver whose private_company_id links to
        //               the private company of the request's requester
        //   Outsource → outsource_driver(s) whose outsource_company_id links to
        //               the outsource company of the request's requester
        //   Mahberat  → regular drivers (role='driver') whose mahberat_id links
        //               to the mahberat of the request, or all drivers if unlinked
        // ─────────────────────────────────────────────────────────────────────
        [HttpGet("drivers/for-request/{requestId:int}")]
        public IActionResult GetDriversForRequest(int requestId, [FromQuery] string? dispatcherCategory = null)
        {
            using var db = new MySqlConnection(_cs);

            // Load the request + requester info to determine category
            var req = db.QueryFirstOrDefault<dynamic>(@"
                SELECT tr.id,
                       tr.request_category,
                       tr.mahberat_user_id,
                       tr.vehicle_category,
                       u.role                 AS requester_role,
                       u.outsource_company_id AS requester_outsource_id,
                       u.private_company_id   AS requester_private_id,
                       u.mahberat_id          AS requester_mahberat_id
                FROM transport_requests tr
                LEFT JOIN users u ON u.id = tr.mahberat_user_id
                WHERE tr.id = @Id", new { Id = requestId });

            if (req == null)
                return NotFound(new { success = false, message = "Request not found." });

            var row    = (IDictionary<string, object>)req;
            string GetS(string k) => row.TryGetValue(k, out var v) && v != null ? v.ToString()! : "";
            int    GetI(string k) => row.TryGetValue(k, out var v) && v != null
                                     && int.TryParse(v.ToString(), out var i) ? i : 0;

            int    mahberatUserId  = GetI("mahberat_user_id");

            // Category priority: dispatcher override > stored > vehicle_category > role
            // 1. Explicit ?dispatcherCategory= from dispatcher UI (most reliable)
            // 2. Stored request_category column
            // 3. vehicle_category (set after first assignment)
            // 4. Requester role hint
            // 5. Default Mahberat / Other
            string resolvedCategory;
            if (!string.IsNullOrWhiteSpace(dispatcherCategory) &&
                (dispatcherCategory.Equals("Government", StringComparison.OrdinalIgnoreCase) ||
                 dispatcherCategory.Equals("Outsource", StringComparison.OrdinalIgnoreCase) ||
                 dispatcherCategory.Equals("Other", StringComparison.OrdinalIgnoreCase) ||
                 dispatcherCategory.Equals("Private", StringComparison.OrdinalIgnoreCase) ||
                 dispatcherCategory.Equals("Mahberat", StringComparison.OrdinalIgnoreCase) ||
                 dispatcherCategory.Equals("Mahberate", StringComparison.OrdinalIgnoreCase)))
            {
                resolvedCategory = dispatcherCategory.Equals("Mahberate", StringComparison.OrdinalIgnoreCase) ? "Mahberat" : dispatcherCategory;
            }
            else
            {
                string storedCat     = GetS("request_category");
                string vehicleCat    = GetS("vehicle_category");
                string requesterRole = GetS("requester_role").ToLower();

                if (!string.IsNullOrEmpty(storedCat) && !storedCat.Equals("Mahberat", StringComparison.OrdinalIgnoreCase))
                    resolvedCategory = storedCat;
                else if (vehicleCat.Contains("gov", StringComparison.OrdinalIgnoreCase) || vehicleCat.Contains("gev", StringComparison.OrdinalIgnoreCase) || requesterRole.Contains("agency"))
                    resolvedCategory = "Government";
                else if (vehicleCat.Contains("private", StringComparison.OrdinalIgnoreCase) || requesterRole.Contains("private"))
                    resolvedCategory = "Private";
                else if (vehicleCat.Contains("outsource", StringComparison.OrdinalIgnoreCase) || requesterRole.Contains("outsource"))
                    resolvedCategory = "Outsource";
                else
                    resolvedCategory = "Other";
            }
            string category = resolvedCategory;

            List<dynamic> drivers = new List<dynamic>();

            if (category.Equals("Other", StringComparison.OrdinalIgnoreCase))
            {
                int scId = HttpContext.Session.GetInt32("SubCityId") ?? 0;
                var where = scId > 0
                    ? "AND (u.sub_city_id = @ScId OR u.sub_city_id IS NULL OR u.sub_city_id = 0)"
                    : "";

                drivers = db.Query<dynamic>($@"
                    SELECT u.id, u.name, u.phone, u.role,
                           CASE
                               WHEN u.role IN ('private_driver','PrivateCompanyRep','privatecompanyrep') 
                                 OR (u.private_company_id IS NOT NULL AND u.private_company_id > 0) 
                                 OR v.vehicle_category LIKE '%private%' 
                               THEN 'Private'
                               ELSE 'Mahberat'
                           END AS driver_category,
                           COALESCE(mh.name, pc.company_name, 'Woreda Mahberat') AS company_name,
                           COALESCE(mh.id, pc.id, 0) AS company_id,
                           v.id AS vehicleId,
                           v.plate_number AS vehiclePlate,
                           v.vehicle_type AS vehicleType,
                           CASE
                               WHEN u.role IN ('private_driver','PrivateCompanyRep','privatecompanyrep') 
                                 OR (u.private_company_id IS NOT NULL AND u.private_company_id > 0) 
                                 OR v.vehicle_category LIKE '%private%' 
                               THEN 'Private'
                               ELSE COALESCE(v.vehicle_category, 'Woreda Mahaber')
                           END AS vehicleCategory
                    FROM users u
                    LEFT JOIN mahberats mh ON mh.id = u.mahberat_id
                    LEFT JOIN private_cleaning_companies pc ON pc.id = u.private_company_id
                    LEFT JOIN vehicles v ON (v.driver_user_id = u.id OR v.driver_id = u.id)
                    WHERE u.role IN ({RoleHelper.DriverRolesSqlIn})
                      AND u.role != 'agency_driver'
                      AND (u.outsource_company_id IS NULL OR u.outsource_company_id = 0)
                      AND (
                           (u.mahberat_id IS NOT NULL AND u.mahberat_id > 0)
                        OR (u.private_company_id IS NOT NULL AND u.private_company_id > 0)
                        OR u.role IN ('private_driver','PrivateCompanyRep','privatecompanyrep')
                      )
                      AND u.is_active = TRUE {where}
                    ORDER BY driver_category DESC, company_name, u.name", new { ScId = scId }).ToList();
            }
            else if (category.Equals("Government", StringComparison.OrdinalIgnoreCase))
            {
                int scId = HttpContext.Session.GetInt32("SubCityId") ?? 0;
                var where = scId > 0
                    ? "AND (u.sub_city_id = @ScId OR u.sub_city_id IS NULL OR u.sub_city_id = 0)"
                    : "";

                drivers = db.Query<dynamic>($@"
                    SELECT u.id, u.name, u.phone, u.role,
                           'Government'                       AS driver_category,
                           'Government Fleet'                 AS company_name,
                           0                                  AS company_id,
                           v.id                               AS vehicleId,
                           v.plate_number                     AS vehiclePlate,
                           v.vehicle_type                     AS vehicleType,
                           'Government'                       AS vehicleCategory
                    FROM users u
                    LEFT JOIN vehicles v ON (v.driver_user_id = u.id OR v.driver_id = u.id)
                    WHERE LOWER(TRIM(u.role)) = 'driver'
                      AND (u.outsource_company_id IS NULL OR u.outsource_company_id = 0)
                      AND (u.private_company_id IS NULL OR u.private_company_id = 0)
                      AND (u.mahberat_id IS NULL OR u.mahberat_id = 0)
                      AND u.is_active = TRUE {where}
                    ORDER BY u.name", new { ScId = scId }).ToList();
            }
            else if (category.Equals("Private", StringComparison.OrdinalIgnoreCase))
            {
                // Find the private company linked to the requester
                int companyId = GetI("requester_private_id");
                if (companyId <= 0 && mahberatUserId > 0)
                {
                    companyId = db.QueryFirstOrDefault<int>(
                        @"SELECT COALESCE(p.id, 0)
                          FROM private_cleaning_companies p
                          WHERE p.rep_user_id = @Uid
                             OR p.id = (SELECT COALESCE(private_company_id,0) FROM users WHERE id=@Uid LIMIT 1)
                          LIMIT 1", new { Uid = mahberatUserId });
                }

                if (companyId > 0)
                {
                    drivers = db.Query<dynamic>(@"
                        SELECT u.id, u.name, u.phone, u.role,
                               'Private'              AS driver_category,
                               pcc.company_name       AS company_name,
                               pcc.id                 AS company_id,
                               v.id                   AS vehicleId,
                               v.plate_number         AS vehiclePlate,
                               v.vehicle_type         AS vehicleType,
                               'Private'              AS vehicleCategory
                        FROM users u
                        JOIN private_cleaning_companies pcc ON pcc.id = @CompanyId
                        LEFT JOIN vehicles v ON (v.driver_user_id = u.id OR v.driver_id = u.id)
                        WHERE (u.role IN ('private_driver','PrivateCompanyRep','privatecompanyrep') OR u.private_company_id = @CompanyId)
                          AND u.private_company_id = @CompanyId
                          AND u.is_active = TRUE
                        ORDER BY u.name", new { CompanyId = companyId }).ToList();
                }

                if (!drivers.Any())
                {
                    // Fallback — show all private drivers
                    drivers = db.Query<dynamic>($@"
                        SELECT u.id, u.name, u.phone, u.role,
                               'Private' AS driver_category,
                               COALESCE(p.company_name, 'Private Company') AS company_name,
                               COALESCE(p.id, 0) AS company_id,
                               v.id AS vehicleId, v.plate_number AS vehiclePlate,
                               v.vehicle_type AS vehicleType, 'Private' AS vehicleCategory
                        FROM users u
                        LEFT JOIN private_cleaning_companies p ON p.id = u.private_company_id
                        LEFT JOIN vehicles v ON (v.driver_user_id = u.id OR v.driver_id = u.id)
                        WHERE (u.role IN ('private_driver','PrivateCompanyRep','privatecompanyrep')
                               OR (u.private_company_id IS NOT NULL AND u.private_company_id > 0)
                               OR v.vehicle_category LIKE '%private%')
                          AND u.is_active = TRUE
                        ORDER BY p.company_name, u.name", new { }).ToList();
                }
            }
            else if (category.Equals("Outsource", StringComparison.OrdinalIgnoreCase))
            {
                int companyId = GetI("requester_outsource_id");
                if (companyId <= 0 && mahberatUserId > 0)
                {
                    companyId = db.QueryFirstOrDefault<int>(
                        "SELECT COALESCE(outsource_company_id,0) FROM users WHERE id=@Id LIMIT 1",
                        new { Id = mahberatUserId });
                }

                if (companyId > 0)
                {
                    drivers = db.Query<dynamic>(@"
                        SELECT u.id, u.name, u.phone, u.role,
                               'Outsource'           AS driver_category,
                               oc.company_name       AS company_name,
                               oc.id                 AS company_id,
                               v.id                  AS vehicleId,
                               v.plate_number        AS vehiclePlate,
                               v.vehicle_type        AS vehicleType,
                               'Outsource'           AS vehicleCategory
                        FROM users u
                        JOIN outsource_companies oc ON oc.id = @CompanyId
                        LEFT JOIN vehicles v ON (v.driver_user_id = u.id OR v.driver_id = u.id)
                        WHERE (u.role IN ('outsource_driver','outsource','cleaner') OR u.outsource_company_id = @CompanyId)
                          AND u.outsource_company_id = @CompanyId
                          AND u.is_active = TRUE
                        ORDER BY u.name", new { CompanyId = companyId }).ToList();
                }

                if (!drivers.Any())
                {
                    // Fallback — show all outsource drivers
                    drivers = db.Query<dynamic>($@"
                        SELECT u.id, u.name, u.phone, u.role,
                               'Outsource' AS driver_category,
                               COALESCE(oc.company_name, 'Outsource Company') AS company_name,
                               COALESCE(oc.id, 0) AS company_id,
                               v.id AS vehicleId, v.plate_number AS vehiclePlate,
                               v.vehicle_type AS vehicleType, 'Outsource' AS vehicleCategory
                        FROM users u
                        LEFT JOIN outsource_companies oc ON oc.id = u.outsource_company_id
                        LEFT JOIN vehicles v ON (v.driver_user_id = u.id OR v.driver_id = u.id)
                        WHERE (u.role IN ('outsource_driver','outsource','cleaner')
                               OR (u.outsource_company_id IS NOT NULL AND u.outsource_company_id > 0)
                               OR v.vehicle_category LIKE '%outsource%')
                          AND u.is_active = TRUE
                        ORDER BY oc.company_name, u.name", new { }).ToList();
                }
            }
            else // Mahberat
            {
                // Find the mahberat linked to the requester or request
                int mahberatId = GetI("requester_mahberat_id");
                if (mahberatId <= 0 && mahberatUserId > 0)
                {
                    mahberatId = db.QueryFirstOrDefault<int>(
                        "SELECT COALESCE(mahberat_id,0) FROM users WHERE id=@Id LIMIT 1",
                        new { Id = mahberatUserId });
                }

                int scId = HttpContext.Session.GetInt32("SubCityId") ?? 0;

                bool loadAllDrivers = mahberatId <= 0;
                if (mahberatId > 0)
                {
                    // Return drivers linked to this specific mahberat
                    drivers = db.Query<dynamic>(@"
                        SELECT u.id, u.name, u.phone, u.role,
                               'Mahberat' AS driver_category,
                               m.name     AS company_name,
                               m.id       AS company_id,
                               v.id       AS vehicleId,
                               v.plate_number AS vehiclePlate,
                               v.vehicle_type AS vehicleType,
                               'Woreda Mahaber' AS vehicleCategory
                        FROM users u
                        JOIN mahberats m ON m.id = @MahberatId
                        LEFT JOIN vehicles v ON (v.driver_user_id = u.id OR v.driver_id = u.id)
                        WHERE (u.role = 'driver' OR u.role LIKE '%driver%')
                          AND u.mahberat_id = @MahberatId
                          AND u.is_active = TRUE
                        ORDER BY u.name", new { MahberatId = mahberatId }).ToList();

                    // If no linked drivers found, fall through to all drivers
                    if (!drivers.Any())
                        loadAllDrivers = true;
                }

                if (loadAllDrivers)
                {
                    var where = scId > 0
                        ? "AND (u.sub_city_id = @ScId OR u.sub_city_id IS NULL OR u.sub_city_id = 0)"
                        : "";
                    drivers = db.Query<dynamic>($@"
                        SELECT u.id, u.name, u.phone, u.role,
                               'Mahberat' AS driver_category,
                               COALESCE(m.name, 'Woreda Mahberat') AS company_name,
                               COALESCE(m.id, 0) AS company_id,
                               v.id AS vehicleId,
                               v.plate_number AS vehiclePlate,
                               v.vehicle_type AS vehicleType,
                               COALESCE(v.vehicle_category, 'Woreda Mahaber') AS vehicleCategory
                        FROM users u
                        LEFT JOIN mahberats m ON m.id = u.mahberat_id
                        LEFT JOIN vehicles v ON (v.driver_user_id = u.id OR v.driver_id = u.id)
                        WHERE (u.role = 'driver' OR (u.mahberat_id IS NOT NULL AND u.mahberat_id > 0) OR v.vehicle_category LIKE '%mahber%' OR v.vehicle_category LIKE '%woreda%')
                          AND (u.outsource_company_id IS NULL OR u.outsource_company_id = 0)
                          AND (u.private_company_id IS NULL OR u.private_company_id = 0)
                          AND u.role != 'agency_driver'
                          AND u.is_active = TRUE {where}
                        ORDER BY m.name, u.name", new { ScId = scId }).ToList();
                }
            }

            return Ok(new { category, requestId, drivers });
        }

        // ─────────────────────────────────────────────────────────────────────
        // GET /api/transport/drivers/available
        // Returns all active driver app-accounts so the dispatcher can assign them.
        // Source: users table (role='driver') — these are the same accounts the
        // mobile app uses to log in. The legacy `drivers` table is NOT used here
        // because mobile drivers are registered as app users, not in that table.
        // ─────────────────────────────────────────────────────────────────────
        [HttpGet("drivers/available")]
        public IActionResult GetAvailableDrivers()
        {
            using var db = new MySqlConnection(_cs);

            // Scope to sub-city if the caller is a scoped dispatcher
            int scId = HttpContext.Session.GetInt32("SubCityId") ?? 0;

            var whereClause = scId > 0
                ? $@"WHERE u.role IN ({RoleHelper.DriverRolesSqlIn})
                      AND u.is_active = TRUE
                      AND (u.sub_city_id = @scId OR u.sub_city_id IS NULL)"
                : $@"WHERE u.role IN ({RoleHelper.DriverRolesSqlIn})
                      AND u.is_active = TRUE";

            var drivers = db.Query<dynamic>($@"
                SELECT u.id,
                       u.name        AS name,
                       u.phone,
                       u.role        AS role,
                       u.id          AS appUserId,
                       v.id          AS vehicleId,
                       v.plate_number AS vehiclePlate,
                       v.vehicle_type AS vehicleType,
                       v.vehicle_category AS vehicleCategory
                FROM users u
                LEFT JOIN vehicles v ON v.driver_user_id = u.id AND v.status = 'Assigned'
                {whereClause}
                ORDER BY u.role, u.name", new { scId }).ToList();

            return Ok(drivers);
        }

        // ─────────────────────────────────────────────────────────────────────
        // POST /api/transport/requests   — Mahberat creates a new request
        // ─────────────────────────────────────────────────────────────────────
        [HttpPost("requests")]
        public IActionResult CreateRequest([FromBody] CreateRequestDto dto)
        {
            if (dto.UserId <= 0 || string.IsNullOrWhiteSpace(dto.PickupLocation) || string.IsNullOrWhiteSpace(dto.Destination))
                return BadRequest(new { success = false, message = "Missing required fields." });

            using var db = new MySqlConnection(_cs);

            string reqNum = $"TR-{DateTime.Now:yyyyMMdd}-{Guid.NewGuid().ToString()[..6].ToUpper()}";

            // Determine request category and linked Mahberat/Wereda/Sub-City from requester
            string reqCategory = "Mahberat";
            int? resolvedMahberatId = dto.MahberatId.HasValue && dto.MahberatId.Value > 0 ? dto.MahberatId.Value : null;
            string resolvedMahberatName = dto.MahberatName ?? "";
            int? resolvedWeredaId = dto.WeredaId.HasValue && dto.WeredaId.Value > 0 ? dto.WeredaId.Value : null;
            int? resolvedSubCityId = null;

            var requesterUser = db.QueryFirstOrDefault<dynamic>(
                "SELECT role, mahberat_id, sub_city_id FROM users WHERE id=@Id LIMIT 1", new { Id = dto.UserId });
            if (requesterUser != null)
            {
                string rRole = ((string?)requesterUser.role ?? "").ToLower();
                if (rRole.Contains("private")) reqCategory = "Private";
                else if (rRole.Contains("outsource")) reqCategory = "Outsource";
                if (!resolvedMahberatId.HasValue && requesterUser.mahberat_id != null)
                {
                    int umid = Convert.ToInt32(requesterUser.mahberat_id);
                    if (umid > 0) resolvedMahberatId = umid;
                }
                if (requesterUser.sub_city_id != null)
                    resolvedSubCityId = Convert.ToInt32(requesterUser.sub_city_id);
            }

            var mahRow = db.QueryFirstOrDefault<dynamic>(
                @"SELECT id, name, wereda_id, sub_city_id
                  FROM mahberats
                  WHERE user_id = @Uid OR (@Mid IS NOT NULL AND id = @Mid)
                  ORDER BY (user_id = @Uid) DESC, id ASC
                  LIMIT 1",
                new { Uid = dto.UserId, Mid = resolvedMahberatId });
            if (mahRow == null && resolvedWeredaId.HasValue)
            {
                mahRow = db.QueryFirstOrDefault<dynamic>(
                    @"SELECT id, name, wereda_id, sub_city_id
                      FROM mahberats
                      WHERE wereda_id = @Wid AND (is_active = 1 OR is_active IS NULL)
                      ORDER BY id ASC LIMIT 1",
                    new { Wid = resolvedWeredaId.Value });
            }
            if (mahRow != null)
            {
                resolvedMahberatId = Convert.ToInt32(mahRow.id);
                if (string.IsNullOrWhiteSpace(resolvedMahberatName))
                    resolvedMahberatName = Convert.ToString(mahRow.name) ?? "";
                if (!resolvedWeredaId.HasValue && mahRow.wereda_id != null)
                    resolvedWeredaId = Convert.ToInt32(mahRow.wereda_id);
                if (!resolvedSubCityId.HasValue && mahRow.sub_city_id != null)
                    resolvedSubCityId = Convert.ToInt32(mahRow.sub_city_id);
            }
            if (string.IsNullOrWhiteSpace(resolvedMahberatName))
                resolvedMahberatName = dto.UserName ?? "";

            var newId = db.ExecuteScalar<int>(@"
                INSERT INTO transport_requests
                    (request_number, mahberat_user_id, mahberat_user_name,
                     mahberat_id, mahberat_name, receipt_wereda_id, sub_city_id,
                     pickup_location, destination, passenger_item_details,
                     requested_date, requested_time, special_instructions,
                     request_category, status, created_at, updated_at)
                VALUES
                    (@Num, @Uid, @UName,
                     @Mid, @MName, @Wid, @SubCityId,
                     @Pickup, @Dest, @Details,
                     @Date, @Time, @Instructions,
                     @Category, 'PendingDispatcher', NOW(), NOW());
                SELECT LAST_INSERT_ID();",
                new
                {
                    Num          = reqNum,
                    Uid          = dto.UserId,
                    UName        = dto.UserName ?? "",
                    Mid          = resolvedMahberatId,
                    MName        = resolvedMahberatName,
                    Wid          = resolvedWeredaId,
                    SubCityId    = resolvedSubCityId,
                    Pickup       = dto.PickupLocation.Trim(),
                    Dest         = dto.Destination.Trim(),
                    Details      = dto.PassengerItemDetails ?? "",
                    Date         = dto.RequestedDate,
                    Time         = dto.RequestedTime ?? "",
                    Instructions = dto.SpecialInstructions ?? "",
                    Category     = reqCategory
                });

            Log(db, newId, "", "PendingDispatcher", dto.UserId, dto.UserName ?? "", "WeredaMahberat", "Request created");

            return Ok(new { success = true, requestNumber = reqNum, id = newId });
        }

        // ─────────────────────────────────────────────────────────────────────
        // ─────────────────────────────────────────────────────────────────────
        // POST /api/transport/requests/{id}/dispatcher-action
        // ─────────────────────────────────────────────────────────────────────
        [HttpPost("requests/{id:int}/dispatcher-action")]
        public async Task<IActionResult> DispatcherAction(int id, [FromBody] ActionDto dto)
        {
            using var db = new MySqlConnection(_cs);
            var req = await db.QueryFirstOrDefaultAsync<dynamic>(
                "SELECT id, request_number, mahberat_user_id, mahberat_user_name, pickup_location, destination, status FROM transport_requests WHERE id=@Id", new { Id = id });
            if (req == null) return NotFound(new { success = false, message = "Not found" });

            string fromStatus = (string)req.status;

            if (fromStatus != "PendingDispatcher" && fromStatus != "DriverAssigned"
                && fromStatus != "DriverRejected"         // driver rejected — reassign
                && fromStatus != "OutsourceReceiptPending" // receipt submitted but needs reassignment
                && fromStatus != "DispatcherRejected")    // previously rejected — allow retry
                return BadRequest(new { success = false, message = "Request cannot be modified at this stage." });

            if (dto.Action == "Approve")
            {
                if (dto.DriverId <= 0)
                    return BadRequest(new { success = false, message = "Driver is required." });

                // dto.DriverId is now the users.id (app user)
                var driver = await db.QueryFirstOrDefaultAsync<dynamic>(
                    $@"SELECT id, name, phone, role, outsource_company_id, private_company_id, mahberat_id FROM users 
                      WHERE id=@Id AND role IN ({RoleHelper.DriverRolesSqlIn}) AND is_active=TRUE",
                    new { Id = dto.DriverId });
                string driverName = driver?.name ?? "";

                // Derive request_category from driver role & links
                string driverRole    = ((string?)driver?.role ?? "").ToLower();
                int drvOutsourceId   = driver?.outsource_company_id != null ? Convert.ToInt32(driver.outsource_company_id) : 0;
                int drvPrivateId     = driver?.private_company_id != null ? Convert.ToInt32(driver.private_company_id) : 0;
                int drvMahberatId    = driver?.mahberat_id != null ? Convert.ToInt32(driver.mahberat_id) : 0;

                string reqCategoryFromDriver = "Other";
                if (driverRole.Contains("private") || drvPrivateId > 0)
                    reqCategoryFromDriver = "Private";
                else if (driverRole.Contains("outsource") || drvOutsourceId > 0)
                    reqCategoryFromDriver = "Outsource";
                else if (driverRole == "driver" && drvMahberatId > 0)
                    reqCategoryFromDriver = "Mahberat";
                else if (driverRole == "driver" || driverRole.Contains("gov"))
                    reqCategoryFromDriver = "Government";
                else if (drvMahberatId > 0)
                    reqCategoryFromDriver = "Mahberat";

                int driverUserId = dto.DriverId;

                string vehiclePlate    = "";
                string vehicleCategory = "";
                if (dto.VehicleId.HasValue && dto.VehicleId > 0)
                {
                    var veh = await db.QueryFirstOrDefaultAsync<dynamic>(
                        "SELECT plate_number, vehicle_category FROM vehicles WHERE id=@Id",
                        new { Id = dto.VehicleId });
                    vehiclePlate    = veh?.plate_number    ?? "";
                    vehicleCategory = veh?.vehicle_category ?? "";

                    if (!string.IsNullOrEmpty(vehicleCategory))
                    {
                        if (vehicleCategory.IndexOf("gov", StringComparison.OrdinalIgnoreCase) >= 0 || vehicleCategory.IndexOf("gev", StringComparison.OrdinalIgnoreCase) >= 0)
                            reqCategoryFromDriver = "Government";
                        else if (vehicleCategory.IndexOf("outsource", StringComparison.OrdinalIgnoreCase) >= 0)
                            reqCategoryFromDriver = "Outsource";
                        else if (vehicleCategory.IndexOf("private", StringComparison.OrdinalIgnoreCase) >= 0)
                            reqCategoryFromDriver = "Private";
                    }
                }
                else
                {
                    vehicleCategory = reqCategoryFromDriver == "Mahberat" ? "Woreda Mahaber" : reqCategoryFromDriver;
                }

                await db.ExecuteAsync(@"
                    UPDATE transport_requests
                    SET status='DriverAssigned', dispatcher_id=@Did, dispatcher_name=@DName,
                        dispatcher_notes=@Notes, dispatcher_action_at=NOW(),
                        driver_id=@DrvId, driver_name=@DrvName, driver_user_id=@DrvUserId,
                        vehicle_id=@VehId, vehicle_plate=@VehPlate, vehicle_category=@VehCat,
                        request_category=@ReqCat,
                        driver_notes=NULL,
                        updated_at=NOW()
                    WHERE id=@Id",
                    new { Did = dto.DispatcherId, DName = dto.DispatcherName, Notes = dto.Notes ?? "",
                          DrvId = dto.DriverId, DrvName = driverName, DrvUserId = driverUserId,
                          VehId = dto.VehicleId, VehPlate = vehiclePlate, VehCat = vehicleCategory,
                          ReqCat = reqCategoryFromDriver,
                          Id = id });

                Log(db, id, fromStatus, "DriverAssigned", dto.DispatcherId, dto.DispatcherName ?? "", "DispatchOfficer", dto.Notes ?? "");

                string reqNum = (string?)req.request_number ?? $"TR-{id}";
                string pickup = (string?)req.pickup_location ?? "Designated Pickup";
                string dest = (string?)req.destination ?? "Designated Landfill";

                // 🔔 Real-time notification to the Driver
                await _realtimeService.CreateAndSendNotificationAsync(
                    _cs,
                    driverUserId,
                    id,
                    reqNum,
                    "🚨 New Job Assigned!",
                    $"Trip #{reqNum} assigned: {pickup} → {dest}. Tap to review and accept.",
                    "Action",
                    "job_assigned",
                    new
                    {
                        requestId = id,
                        requestNumber = reqNum,
                        pickupLocation = pickup,
                        destination = dest,
                        vehiclePlate = vehiclePlate,
                        status = "DriverAssigned"
                    });

                // 🔔 Real-time notification to the Requester (Mahberat)
                if (req.mahberat_user_id != null && (int)req.mahberat_user_id > 0)
                {
                    await _realtimeService.CreateAndSendNotificationAsync(
                        _cs,
                        (int)req.mahberat_user_id,
                        id,
                        reqNum,
                        "Driver Assigned",
                        $"Driver {driverName} ({vehiclePlate}) has been assigned to your request #{reqNum}.",
                        "Info",
                        "driver_assigned");
                }
            }
            else
            {
                await db.ExecuteAsync(@"
                    UPDATE transport_requests
                    SET status='DispatcherRejected', dispatcher_id=@Did, dispatcher_name=@DName,
                        dispatcher_notes=@Notes, dispatcher_action_at=NOW(), updated_at=NOW()
                    WHERE id=@Id",
                    new { Did = dto.DispatcherId, DName = dto.DispatcherName, Notes = dto.Notes ?? "", Id = id });

                Log(db, id, fromStatus, "DispatcherRejected", dto.DispatcherId, dto.DispatcherName ?? "", "DispatchOfficer", dto.Notes ?? "");

                string reqNum = (string?)req.request_number ?? $"TR-{id}";
                if (req.mahberat_user_id != null && (int)req.mahberat_user_id > 0)
                {
                    await _realtimeService.CreateAndSendNotificationAsync(
                        _cs,
                        (int)req.mahberat_user_id,
                        id,
                        reqNum,
                        "Request Rejected by Dispatcher",
                        $"Transport request #{reqNum} was rejected by dispatcher. Note: {dto.Notes ?? "No reason specified"}",
                        "Warning",
                        "dispatcher_rejected");
                }
            }

            return Ok(new { success = true });
        }

        // ─────────────────────────────────────────────────────────────────────
        // POST /api/transport/requests/{id}/driver-action
        // ─────────────────────────────────────────────────────────────────────
        [HttpPost("requests/{id:int}/driver-action")]
        public async Task<IActionResult> DriverAction(int id, [FromBody] ActionDto dto)
        {
            using var db = new MySqlConnection(_cs);
            var req = await db.QueryFirstOrDefaultAsync<dynamic>(
                "SELECT id, request_number, mahberat_user_id, mahberat_user_name, driver_user_id, driver_name, dispatcher_id, status FROM transport_requests WHERE id=@Id", new { Id = id });
            if (req == null) return NotFound(new { success = false, message = "Not found" });

            if (dto.Action == "Reject" && string.IsNullOrWhiteSpace(dto.Notes))
            {
                return BadRequest(new { success = false, message = "Please provide a reason for rejecting this trip." });
            }

            string from = (string)req.status;
            string to   = dto.Action == "Accept" ? "DriverAccepted" : "DriverRejected";

            await db.ExecuteAsync(@"
                UPDATE transport_requests
                SET status=@To, driver_notes=@Notes, driver_action_at=NOW(), updated_at=NOW()
                WHERE id=@Id",
                new { To = to, Notes = dto.Notes ?? "", Id = id });

            int resolvedDriverId = dto.DriverId > 0 ? dto.DriverId : (req.driver_user_id != null ? Convert.ToInt32(req.driver_user_id) : 0);
            string reqNum = (string?)req.request_number ?? $"TR-{id}";
            await MarkDriverTripNotificationsReadAsync(db, id, resolvedDriverId, reqNum);

            Log(db, id, from, to, dto.DriverId > 0 ? dto.DriverId : dto.DispatcherId,
                dto.DriverName ?? dto.DispatcherName ?? "", "Driver", dto.Notes ?? "");

            string driverName = dto.DriverName ?? (string?)req.driver_name ?? "Driver";

            if (dto.Action == "Accept")
            {
                // Notify Requester (Mahberat)
                if (req.mahberat_user_id != null && (int)req.mahberat_user_id > 0)
                {
                    await _realtimeService.CreateAndSendNotificationAsync(
                        _cs,
                        (int)req.mahberat_user_id,
                        id,
                        reqNum,
                        "Driver Accepted Trip",
                        $"Driver {driverName} accepted trip #{reqNum} and is heading to the pickup location.",
                        "Success",
                        "driver_accepted");
                }
            }
            else
            {
                // Notify Requester (Mahberat)
                if (req.mahberat_user_id != null && (int)req.mahberat_user_id > 0)
                {
                    await _realtimeService.CreateAndSendNotificationAsync(
                        _cs,
                        (int)req.mahberat_user_id,
                        id,
                        reqNum,
                        "Driver Reassignment Needed",
                        $"Driver was unable to take trip #{reqNum}. Reason: \"{dto.Notes}\". The dispatch team has been notified to reassign a driver.",
                        "Warning",
                        "driver_rejected");
                }

                // Notify Dispatcher (assigned or all active dispatchers)
                if (req.dispatcher_id != null && (int)req.dispatcher_id > 0)
                {
                    await _realtimeService.CreateAndSendNotificationAsync(
                        _cs,
                        (int)req.dispatcher_id,
                        id,
                        reqNum,
                        "⚠️ Driver Rejected Trip — Reassign Required",
                        $"Driver {driverName} rejected trip #{reqNum}. Reason: \"{dto.Notes}\". Please reassign a driver.",
                        "Warning",
                        "driver_rejected");
                }
                else
                {
                    var dispatchers = await db.QueryAsync<int>(
                        "SELECT id FROM users WHERE role = 'DispatchOfficer' AND is_active = TRUE");
                    foreach (var dispId in dispatchers)
                    {
                        await _realtimeService.CreateAndSendNotificationAsync(
                            _cs,
                            dispId,
                            id,
                            reqNum,
                            "⚠️ Driver Rejected Trip — Reassign Required",
                            $"Driver {driverName} rejected trip #{reqNum}. Reason: \"{dto.Notes}\". Please reassign a driver.",
                            "Warning",
                            "driver_rejected");
                    }
                }
            }

            return Ok(new { success = true });
        }

        // ─────────────────────────────────────────────────────────────────────
        // POST /api/transport/requests/{id}/driver-pickup
        //   Driver marks the item as picked up and submits receipt
        // ─────────────────────────────────────────────────────────────────────
        [HttpPost("requests/{id:int}/driver-pickup")]
        public async Task<IActionResult> DriverPickup(int id, [FromBody] DriverPickupDto dto)
        {
            using var db = new MySqlConnection(_cs);
            var req = await db.QueryFirstOrDefaultAsync<dynamic>(
                "SELECT id, request_number, mahberat_user_id, driver_user_id, driver_name, status, vehicle_category FROM transport_requests WHERE id=@Id",
                new { Id = id });
            if (req == null) return NotFound(new { success = false, message = "Not found" });

            string vehicleCategory = (string?)req.vehicle_category ?? "";
            bool skipMahberat = vehicleCategory == "Private" || vehicleCategory == "Outsource";

            string nextStatus = skipMahberat ? "MahberatApprovedPickup" : "PickedUp";

            await db.ExecuteAsync(@"
                UPDATE transport_requests
                SET status=@NextStatus,
                    pickup_confirmed_at=NOW(),
                    pickup_notes=@Notes,
                    receipt_photo_url=@Photo,
                    receipt_notes=@RNotes,
                    actual_kilogram=@Kg,
                    updated_at=NOW()
                WHERE id=@Id",
                new { NextStatus = nextStatus, Notes = dto.Notes ?? "", Photo = NormalizeUploadUrl(dto.ReceiptPhotoUrl),
                      RNotes = dto.ReceiptNotes ?? "", Kg = dto.ActualKilogram, Id = id });

            int resolvedPickupDriverId = dto.DriverId > 0 ? dto.DriverId : (req.driver_user_id != null ? Convert.ToInt32(req.driver_user_id) : 0);
            string reqNum = (string?)req.request_number ?? $"TR-{id}";
            await MarkDriverTripNotificationsReadAsync(db, id, resolvedPickupDriverId, reqNum);

            Log(db, id, "DriverAccepted", nextStatus, dto.DriverId, dto.DriverName ?? "", "Driver",
                skipMahberat ? $"[Auto-approved pickup — {vehicleCategory} vehicle] {dto.Notes}" : (dto.Notes ?? ""));

            string driverName = dto.DriverName ?? (string?)req.driver_name ?? "Driver";

            if (req.mahberat_user_id != null && (int)req.mahberat_user_id > 0 && !skipMahberat)
            {
                await _realtimeService.CreateAndSendNotificationAsync(
                    _cs,
                    (int)req.mahberat_user_id,
                    id,
                    reqNum,
                    "📦 Waste Pickup Confirmed",
                    $"Driver {driverName} loaded the waste for #{reqNum}. Please confirm pickup in your app.",
                    "Action",
                    "pickup_confirmed");
            }

            return Ok(new { success = true, skippedMahberatPickup = skipMahberat });
        }

        // ─────────────────────────────────────────────────────────────────────
        // POST /api/transport/requests/{id}/mahberat-pickup
        //   Mahberat confirms or rejects the pickup
        // ─────────────────────────────────────────────────────────────────────
        [HttpPost("requests/{id:int}/mahberat-pickup")]
        public async Task<IActionResult> MahberatPickup(int id, [FromBody] ActionDto dto)
        {
            using var db = new MySqlConnection(_cs);
            var req = await db.QueryFirstOrDefaultAsync<dynamic>(
                "SELECT id, request_number, driver_user_id, status FROM transport_requests WHERE id=@Id", new { Id = id });
            if (req == null) return NotFound(new { success = false, message = "Not found" });

            string reqNum = (string?)req.request_number ?? $"TR-{id}";

            if (dto.Action == "Approve")
            {
                await db.ExecuteAsync(@"
                    UPDATE transport_requests
                    SET status='MahberatApprovedPickup',
                        mahberat_pickup_approved_at=NOW(),
                        mahberat_pickup_notes=@Notes,
                        updated_at=NOW()
                    WHERE id=@Id",
                    new { Notes = dto.Notes ?? "", Id = id });

                Log(db, id, "PickedUp", "MahberatApprovedPickup", dto.UserId, dto.UserName ?? "", "WeredaMahberat", dto.Notes ?? "");

                if (req.driver_user_id != null && (int)req.driver_user_id > 0)
                {
                    await _realtimeService.CreateAndSendNotificationAsync(
                        _cs,
                        (int)req.driver_user_id,
                        id,
                        reqNum,
                        "✅ Pickup Approved",
                        $"Mahberat confirmed pickup for #{reqNum}. Proceed to scale station / transfer point.",
                        "Success",
                        "pickup_approved");
                }
            }
            else
            {
                await db.ExecuteAsync(@"
                    UPDATE transport_requests
                    SET status='DriverAccepted',
                        mahberat_pickup_notes=@Notes,
                        updated_at=NOW()
                    WHERE id=@Id",
                    new { Notes = dto.Notes ?? "", Id = id });

                Log(db, id, "PickedUp", "DriverAccepted", dto.UserId, dto.UserName ?? "", "WeredaMahberat", $"Pickup rejected: {dto.Notes}");

                if (req.driver_user_id != null && (int)req.driver_user_id > 0)
                {
                    await _realtimeService.CreateAndSendNotificationAsync(
                        _cs,
                        (int)req.driver_user_id,
                        id,
                        reqNum,
                        "⚠️ Pickup Rejected",
                        $"Mahberat rejected pickup confirmation: {dto.Notes ?? "Please coordinate with mahberat."}",
                        "Warning",
                        "pickup_rejected");
                }
            }

            return Ok(new { success = true });
        }

        // ─────────────────────────────────────────────────────────────────────
        // POST /api/transport/requests/{id}/receipt-submit
        //   Driver submits receipt after delivery.
        //   For Private / Outsource vehicles the Mahberat verification step is
        //   skipped — the receipt goes directly to OutsourceReceiptPending
        //   and is immediately visible to Staff for approval.
        // ─────────────────────────────────────────────────────────────────────
        [HttpPost("requests/{id:int}/receipt-submit")]
        public async Task<IActionResult> ReceiptSubmit(int id, [FromBody] ReceiptSubmitDto dto)
        {
            try
            {
                using var db = new MySqlConnection(_cs);
                var req = await db.QueryFirstOrDefaultAsync<dynamic>(
                    @"SELECT tr.*,
                             tr.request_category,
                             COALESCE(u.outsource_company_id, 0) AS driver_outsource_company_id,
                             COALESCE(u.sub_city_id, 0) AS driver_sub_city_id,
                             COALESCE(u.mahberat_id, 0) AS driver_mahberat_id,
                             oc.id AS company_id,
                             oc.company_name AS company_name
                      FROM transport_requests tr
                      LEFT JOIN users u ON u.id = COALESCE(tr.driver_user_id, tr.driver_id)
                      LEFT JOIN outsource_companies oc ON oc.id = u.outsource_company_id OR oc.user_id = tr.driver_user_id
                      WHERE tr.id = @Id LIMIT 1",
                    new { Id = id });

                if (req == null) return NotFound(new { success = false, message = "Transport request not found" });

                if (string.IsNullOrWhiteSpace(dto.ReceiptPhotoUrl))
                    return BadRequest(new { success = false, message = "Receipt image is required." });

                var row = (IDictionary<string, object>?)req;
                string GetStr(string k) => row != null && row.TryGetValue(k, out var v) && v != null ? v.ToString() ?? "" : "";
                int? GetInt(string k) => row != null && row.TryGetValue(k, out var v) && v != null && int.TryParse(v.ToString(), out var i) ? i : null;

                string fromStatus      = GetStr("status");
                string vehicleCategory = GetStr("vehicle_category");
                string requestNumber   = !string.IsNullOrEmpty(GetStr("request_number")) ? GetStr("request_number") : $"TR-{id}";
                string requestCategory = GetStr("request_category");
                bool isPrivate    = string.Equals(vehicleCategory, "Private",   StringComparison.OrdinalIgnoreCase)
                                 || string.Equals(requestCategory, "Private",   StringComparison.OrdinalIgnoreCase);
                bool isOutsource  = string.Equals(vehicleCategory, "Outsource", StringComparison.OrdinalIgnoreCase)
                                 || string.Equals(requestCategory, "Outsource", StringComparison.OrdinalIgnoreCase);
                bool skipMahberat = isPrivate || isOutsource;

                var receiptNumber = !string.IsNullOrWhiteSpace(dto.ReceiptNumber)
                    ? dto.ReceiptNumber.Trim()
                    : $"TRP-{DateTime.Now:yyyyMMdd}-{Guid.NewGuid().ToString()[..4].ToUpper()}";

                int? driverId = dto.DriverId > 0 ? dto.DriverId : (GetInt("driver_user_id") ?? GetInt("driver_id"));
                string driverName = !string.IsNullOrWhiteSpace(dto.DriverName) ? dto.DriverName : GetStr("driver_name");
                int? vehicleId = GetInt("vehicle_id");
                string vehiclePlate = GetStr("vehicle_plate");
                int? mahberatUserId = GetInt("mahberat_user_id");
                string pickupLocation = !string.IsNullOrWhiteSpace(dto.PickupLocation)
                    ? dto.PickupLocation.Trim()
                    : GetStr("pickup_location");
                string mahberatName = GetStr("mahberat_name");
                if (dto.MahberatId.HasValue && dto.MahberatId > 0)
                {
                    var mRow = await db.QueryFirstOrDefaultAsync<dynamic>(
                        "SELECT name, user_id FROM mahberats WHERE id=@Mid LIMIT 1",
                        new { Mid = dto.MahberatId.Value });
                    if (mRow != null)
                    {
                        if (string.IsNullOrWhiteSpace(mahberatName))
                            mahberatName = Convert.ToString(mRow.name) ?? "";
                        if ((!mahberatUserId.HasValue || mahberatUserId <= 0) && mRow.user_id != null)
                            mahberatUserId = Convert.ToInt32(mRow.user_id);
                    }
                }

                int? weredaId = dto.WeredaId ?? GetInt("receipt_wereda_id") ?? GetInt("wereda_id");
                string weredaName = "";
                if (weredaId.HasValue && weredaId > 0)
                {
                    weredaName = await db.QueryFirstOrDefaultAsync<string>(
                        "SELECT name FROM weredas WHERE id=@Id LIMIT 1", new { Id = weredaId.Value }) ?? "";
                }
                if (string.IsNullOrWhiteSpace(weredaName) && !string.IsNullOrWhiteSpace(pickupLocation))
                {
                    var wMatch = await db.QueryFirstOrDefaultAsync<dynamic>(
                        "SELECT id, name FROM weredas WHERE LOWER(TRIM(name)) = LOWER(TRIM(@P)) LIMIT 1",
                        new { P = pickupLocation });
                    if (wMatch != null)
                    {
                        weredaId = Convert.ToInt32(wMatch.id);
                        weredaName = Convert.ToString(wMatch.name) ?? pickupLocation;
                    }
                    else
                    {
                        weredaName = pickupLocation;
                    }
                }

                decimal rate = 2.018m;
                var rateRaw = await db.QueryFirstOrDefaultAsync<string>(
                    "SELECT setting_value FROM system_settings WHERE setting_key IN ('DefaultPricePerKg','price_per_kg') ORDER BY FIELD(setting_key,'DefaultPricePerKg','price_per_kg') LIMIT 1");
                if (decimal.TryParse(rateRaw, System.Globalization.NumberStyles.Any, System.Globalization.CultureInfo.InvariantCulture, out var pr) && pr > 0)
                    rate = pr;

                decimal kg = dto.ActualKilogram ?? 0m;
                decimal totalAmount = Math.Round(kg * rate, 2);
                string cleanPhoto = NormalizeUploadUrl(dto.ReceiptPhotoUrl);
                string? storedPhoto = string.IsNullOrWhiteSpace(cleanPhoto) ? null : cleanPhoto;
                int? driverSubCityId = GetInt("driver_sub_city_id");
                if (!driverSubCityId.HasValue || driverSubCityId <= 0) driverSubCityId = GetInt("sub_city_id");

                if (skipMahberat)
                {
                    if (fromStatus != "MahberatApprovedPickup" && fromStatus != "OutsourceReceiptPending"
                        && fromStatus != "ReceiptSubmitted" && fromStatus != "PickedUp"
                        && fromStatus != "DriverAccepted" && fromStatus != "StaffRejected")
                        return BadRequest(new { success = false,
                            message = $"Cannot submit receipt at status: {fromStatus}" });

                    await db.ExecuteAsync(@"
                        UPDATE transport_requests
                        SET status='ReceiptSubmitted',
                            receipt_number=@RcptNum,
                            receipt_photo_url=@Photo,
                            receipt_notes=@Notes,
                            actual_kilogram=@Kg,
                            transport_cost=@Cost,
                            receipt_submitted_at=NOW(),
                            mahberat_verified_at=CASE WHEN @IsPrivate=1 THEN NOW() ELSE mahberat_verified_at END,
                            receipt_wereda_id=COALESCE(@WeredaId, receipt_wereda_id),
                            receipt_mahberat_id=COALESCE(@MahberatId, receipt_mahberat_id),
                            mahberat_id=COALESCE(mahberat_id, @MahberatId),
                            mahberat_name=COALESCE(NULLIF(TRIM(mahberat_name), ''), NULLIF(@MahberatName, '')),
                            pickup_location=COALESCE(NULLIF(TRIM(@PickupLoc), ''), pickup_location),
                            updated_at=NOW()
                        WHERE id=@Id",
                        new { RcptNum = receiptNumber, Photo = storedPhoto ?? "",
                              Notes = dto.Notes ?? "", Kg = kg, Cost = totalAmount,
                              IsPrivate = isPrivate ? 1 : 0,
                              WeredaId = dto.WeredaId ?? weredaId, MahberatId = dto.MahberatId,
                              MahberatName = mahberatName, PickupLoc = pickupLocation, Id = id });

                    if (isPrivate)
                    {
                        int? privateCompanyId = null;
                        string privateCompanyName = "";
                        if (driverId.HasValue && driverId > 0)
                        {
                            var pc = await db.QueryFirstOrDefaultAsync<dynamic>(
                                @"SELECT pcc.id, pcc.company_name
                                  FROM private_cleaning_companies pcc
                                  JOIN users u ON u.private_company_id = pcc.id
                                  WHERE u.id = @Did LIMIT 1", new { Did = driverId });
                            if (pc != null)
                            {
                                privateCompanyId = Convert.ToInt32(pc.id);
                                privateCompanyName = Convert.ToString(pc.company_name) ?? "";
                            }
                        }

                        await db.ExecuteAsync(@"
                            INSERT IGNORE INTO private_company_receipts
                                (receipt_number, company_id, company_name,
                                 wereda_id, wereda_name,
                                 plate_number, driver_id, driver_name,
                                 kilogram, price, total_amount, status,
                                 receipt_date, receipt_time,
                                 notes, image_url,
                                 registered_by, registered_at)
                            VALUES
                                (@Rn, @Cid, @Cn,
                                 @Wid, @Wn,
                                 @Plate, @Did, @Dn,
                                 @Kg, @Rate, @TotalAmt, 'Registered',
                                 CURDATE(), CURTIME(),
                                 @Notes, @Photo,
                                 'Transport', NOW())",
                            new {
                                Rn       = receiptNumber,
                                Cid      = privateCompanyId,
                                Cn       = privateCompanyName,
                                Wid      = weredaId ?? 0,
                                Wn       = weredaName,
                                Plate    = vehiclePlate,
                                Did      = driverId,
                                Dn       = driverName,
                                Kg       = kg,
                                Rate     = rate,
                                TotalAmt = totalAmount,
                                Notes    = dto.Notes ?? "",
                                Photo    = storedPhoto
                            });
                    }
                    else
                    {
                        // Outsource driver -> upsert single linked outsource_receipts row
                        int? companyId = GetInt("driver_outsource_company_id");
                        if (!companyId.HasValue || companyId <= 0) companyId = GetInt("company_id");
                        string companyName = GetStr("company_name");

                        if (companyId.HasValue && companyId > 0 && string.IsNullOrWhiteSpace(companyName))
                        {
                            companyName = await db.QueryFirstOrDefaultAsync<string>(
                                "SELECT company_name FROM outsource_companies WHERE id=@Id LIMIT 1", new { Id = companyId.Value }) ?? "";
                        }

                        if ((!companyId.HasValue || companyId <= 0) && driverId.HasValue && driverId > 0)
                        {
                            var co = await db.QueryFirstOrDefaultAsync<dynamic>(
                                @"SELECT oc.id, oc.company_name
                                  FROM outsource_companies oc
                                  JOIN users u ON u.outsource_company_id = oc.id
                                  WHERE u.id = @Did LIMIT 1", new { Did = driverId });
                            if (co != null)
                            {
                                companyId = Convert.ToInt32(co.id);
                                companyName = Convert.ToString(co.company_name) ?? "";
                            }
                        }

                        var existingOutId = await db.QueryFirstOrDefaultAsync<int?>(
                            "SELECT id FROM outsource_receipts WHERE transport_request_id = @TrId LIMIT 1",
                            new { TrId = id });

                        int outReceiptId;
                        if (existingOutId.HasValue && existingOutId.Value > 0)
                        {
                            outReceiptId = existingOutId.Value;
                            await db.ExecuteAsync(@"
                                UPDATE outsource_receipts
                                SET receipt_number = @Rn, company_id = @Cid, company_name = @Cn,
                                    wereda_id = @Wid, wereda_name = @Wn, vehicle_id = @Vid, plate_number = @Plate,
                                    driver_id = @Did, driver_name = @Dn, kilogram = @Kg, price = @Rate, total_price = @TotalAmt,
                                    status = 'Pending', notes = @Notes, image_url = COALESCE(@Photo, image_url),
                                    mahberat_user_id = COALESCE(@MahberatUid, mahberat_user_id),
                                    updated_at = NOW()
                                WHERE id = @Id",
                                new {
                                    Id = outReceiptId, Rn = receiptNumber, Cid = companyId, Cn = companyName,
                                    Wid = weredaId ?? 0, Wn = weredaName, Vid = vehicleId, Plate = vehiclePlate,
                                    Did = driverId, Dn = driverName, Kg = kg, Rate = 0m, TotalAmt = 0m,
                                    Notes = dto.Notes ?? "", Photo = storedPhoto, MahberatUid = mahberatUserId
                                });
                        }
                        else
                        {
                            outReceiptId = await db.ExecuteScalarAsync<int>(@"
                                INSERT INTO outsource_receipts
                                    (receipt_number, company_id, company_name,
                                     wereda_id, wereda_name,
                                     vehicle_id, plate_number, driver_id, driver_name,
                                     kilogram, price, total_price, status,
                                     receipt_date, receipt_time,
                                     notes, image_url, mahberat_user_id, registered_by,
                                     transport_request_id, registered_at, updated_at)
                                VALUES
                                    (@Rn, @Cid, @Cn,
                                     @Wid, @Wn,
                                     @Vid, @Plate, @Did, @Dn,
                                     @Kg, @Rate, @TotalAmt, 'Pending',
                                     CURDATE(), CURTIME(),
                                     @Notes, @Photo, @MahberatUid, 'MobileApp',
                                     @TrId, NOW(), NOW());
                                SELECT LAST_INSERT_ID();",
                                new {
                                    Rn = receiptNumber, Cid = companyId, Cn = companyName,
                                    Wid = weredaId ?? 0, Wn = weredaName, Vid = vehicleId, Plate = vehiclePlate,
                                    Did = driverId, Dn = driverName, Kg = kg, Rate = 0m, TotalAmt = 0m,
                                    Notes = dto.Notes ?? "", Photo = storedPhoto, MahberatUid = mahberatUserId, TrId = id
                                });
                        }

                        await BroadcastReceiptNotificationsAsync(
                            db,
                            isOutsource: true,
                            notifRefId: outReceiptId,
                            receiptNumber: receiptNumber,
                            companyId: companyId ?? 0,
                            companyName: companyName,
                            weredaName: weredaName,
                            driverUserId: driverId ?? 0,
                            driverName: driverName,
                            plateNumber: vehiclePlate,
                            kilogram: kg,
                            totalAmount: totalAmount,
                            mahberatUserId: mahberatUserId,
                            subCityId: driverSubCityId);
                    }

                    Log(db, id, fromStatus, "ReceiptSubmitted", dto.DriverId, driverName, isPrivate ? "PrivateDriver" : "OutsourceDriver", dto.Notes ?? "");
                }
                else
                {
                    await db.ExecuteAsync(@"
                        UPDATE transport_requests
                        SET status='ReceiptSubmitted',
                            receipt_number=@RcptNum,
                            receipt_photo_url=@Photo,
                            receipt_notes=@Notes,
                            actual_kilogram=@Kg,
                            transport_cost=@Cost,
                            receipt_submitted_at=NOW(),
                            receipt_wereda_id=COALESCE(@WeredaId, receipt_wereda_id),
                            receipt_mahberat_id=COALESCE(@MahberatId, receipt_mahberat_id),
                            mahberat_id=COALESCE(mahberat_id, @MahberatId),
                            mahberat_name=COALESCE(NULLIF(TRIM(mahberat_name), ''), NULLIF(@MahberatName, '')),
                            pickup_location=COALESCE(NULLIF(TRIM(@PickupLoc), ''), pickup_location),
                            updated_at=NOW()
                        WHERE id=@Id",
                        new { RcptNum = receiptNumber, Photo = storedPhoto ?? "",
                              Notes = dto.Notes ?? "", Kg = kg, Cost = totalAmount,
                              WeredaId = dto.WeredaId ?? weredaId, MahberatId = dto.MahberatId,
                              MahberatName = mahberatName, PickupLoc = pickupLocation, Id = id });

                    await BroadcastReceiptNotificationsAsync(
                        db,
                        isOutsource: false,
                        notifRefId: id,
                        receiptNumber: receiptNumber,
                        companyId: 0,
                        companyName: GetStr("mahberat_user_name"),
                        weredaName: weredaName,
                        driverUserId: driverId ?? 0,
                        driverName: driverName,
                        plateNumber: vehiclePlate,
                        kilogram: kg,
                        totalAmount: totalAmount,
                        mahberatUserId: mahberatUserId,
                        subCityId: driverSubCityId);

                    Log(db, id, fromStatus, "ReceiptSubmitted", dto.DriverId, driverName, "Driver", dto.Notes ?? "");
                }

                await MarkDriverTripNotificationsReadAsync(db, id, driverId ?? dto.DriverId, requestNumber);

                return Ok(new { success = true, receiptNumber, skippedMahberatVerify = skipMahberat });
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[ReceiptSubmit] Error: {ex}");
                return StatusCode(500, new { success = false, message = ex.Message });
            }
        }

        private async Task BroadcastReceiptNotificationsAsync(
            MySqlConnection db,
            bool isOutsource,
            int notifRefId,
            string receiptNumber,
            int companyId,
            string companyName,
            string weredaName,
            int driverUserId,
            string driverName,
            string plateNumber,
            decimal kilogram,
            decimal totalAmount,
            int? mahberatUserId,
            int? subCityId)
        {
            var notified = new HashSet<int>();
            string kgText = $"{kilogram:N1} kg";
            string amtText = $"ETB {totalAmount:N2}";
            string platePart = string.IsNullOrWhiteSpace(plateNumber) ? "" : $" ({plateNumber})";
            string werLabel = string.IsNullOrWhiteSpace(weredaName) ? "Wereda" : weredaName;
            string entityLabel = string.IsNullOrWhiteSpace(companyName) ? (isOutsource ? "Outsource Company" : "Wereda Fleet") : companyName;

            if (isOutsource)
            {
                var companyUsers = (await db.QueryAsync<int>(@"
                    SELECT DISTINCT u.id
                    FROM users u
                    LEFT JOIN outsource_companies oc ON oc.id = @Cid OR LOWER(TRIM(oc.company_name)) = LOWER(TRIM(@Cn))
                    WHERE u.is_active = TRUE
                      AND LOWER(TRIM(u.role)) IN ('outsource','outsource_company','outsourcecompanyrep')
                      AND (
                          (@Cid > 0 AND u.outsource_company_id = @Cid)
                          OR (oc.id IS NOT NULL AND (u.id = oc.user_id OR u.outsource_company_id = oc.id OR LOWER(TRIM(u.email)) = LOWER(TRIM(COALESCE(oc.email,'')))))
                      )",
                    new { Cid = companyId, Cn = companyName ?? "" })).ToList();

                foreach (var uid in companyUsers)
                {
                    if (!notified.Add(uid)) continue;
                    await _realtimeService.CreateAndSendNotificationAsync(
                        _cs, uid, notifRefId, receiptNumber,
                        $"Digital Receipt Copy: #{receiptNumber}",
                        $"{driverName}{platePart} delivered {kgText} ({amtText}) in {werLabel}. Shared with Finance & Wereda Mahberat.",
                        "OutsourceReceipt", "outsource_receipt_submitted",
                        new { receiptId = notifRefId, receiptNumber, companyId, companyName = entityLabel, weredaName = werLabel, kilogram, totalAmount });
                }
            }

            var mahUsers = new List<int>();
            if (mahberatUserId.HasValue && mahberatUserId.Value > 0)
                mahUsers.Add(mahberatUserId.Value);
            else
            {
                var fallbackMah = await db.QueryAsync<int>(@"
                    SELECT id FROM users
                    WHERE is_active = TRUE
                      AND LOWER(TRIM(role)) IN ('weredamahberat','wereda_mahberat')
                      AND (@ScId IS NULL OR @ScId = 0 OR sub_city_id IS NULL OR sub_city_id = 0 OR sub_city_id = @ScId)
                    ORDER BY id ASC",
                    new { ScId = subCityId });
                mahUsers.AddRange(fallbackMah);
            }

            foreach (var uid in mahUsers.Distinct())
            {
                if (!notified.Add(uid)) continue;
                await _realtimeService.CreateAndSendNotificationAsync(
                    _cs, uid, notifRefId, receiptNumber,
                    isOutsource ? $"Verify Outsource Receipt #{receiptNumber}" : $"Verify Delivery Receipt #{receiptNumber}",
                    $"{entityLabel} driver {driverName}{platePart} submitted {kgText} ({amtText}) in {werLabel}.",
                    "MahberatVerification", "receipt_verification_needed");
            }

            var finUsers = await db.QueryAsync<int>(@"
                SELECT id FROM users
                WHERE is_active = TRUE
                  AND LOWER(TRIM(role)) IN ('finance','staff','agency_finance','citystaff')
                  AND (@ScId IS NULL OR @ScId = 0 OR sub_city_id IS NULL OR sub_city_id = 0 OR sub_city_id = @ScId)",
                new { ScId = subCityId });
            foreach (var uid in finUsers)
            {
                if (!notified.Add(uid)) continue;
                await _realtimeService.CreateAndSendNotificationAsync(
                    _cs, uid, notifRefId, receiptNumber,
                    $"Finance Receipt Shared: #{receiptNumber}",
                    $"{entityLabel} — {werLabel}, {kgText} ({amtText}) delivered by {driverName}{platePart}.",
                    "FinanceReceipt", "finance_receipt_shared");
            }

            if (driverUserId > 0 && notified.Add(driverUserId))
            {
                // Store driver confirmation in history as already read so submitting a receipt does not leave a phantom unread badge
                await db.ExecuteAsync(@"
                    INSERT INTO transport_notifications
                        (recipient_user_id, transport_request_id, request_number, title, body, notification_type, is_read, created_at)
                    VALUES
                        (@Uid, @RefId, @ReqNum, @Title, @Body, 'ReceiptConfirmation', TRUE, NOW())",
                    new
                    {
                        Uid = driverUserId,
                        RefId = notifRefId,
                        ReqNum = receiptNumber,
                        Title = $"Receipt Submitted #{receiptNumber}",
                        Body = isOutsource
                            ? $"Your {kgText} ({amtText}) delivery receipt for {entityLabel} in {werLabel} was shared with Finance, Wereda Mahberat & {entityLabel}."
                            : $"Your {kgText} ({amtText}) delivery receipt in {werLabel} was sent to Finance Staff & Wereda Mahberat."
                    });
            }
        }

        private static Task MarkDriverTripNotificationsReadAsync(MySqlConnection db, int transportRequestId, int driverId, string? reqNum = null)
        {
            if (driverId <= 0) return Task.CompletedTask;
            return db.ExecuteAsync(@"
                UPDATE transport_notifications
                SET is_read = TRUE
                WHERE recipient_user_id = @Uid
                  AND is_read = FALSE
                  AND (
                      transport_request_id = @Tid
                      OR (@ReqNum IS NOT NULL AND @ReqNum <> '' AND request_number = @ReqNum)
                  )",
                new { Uid = driverId, Tid = transportRequestId, ReqNum = reqNum ?? "" });
        }

        private static Task ClearCompletedDriverNotificationsAsync(MySqlConnection db, int userId)
        {
            if (userId <= 0) return Task.CompletedTask;
            return db.ExecuteAsync(@"
                UPDATE transport_notifications tn
                INNER JOIN transport_requests tr
                    ON tr.id = tn.transport_request_id
                    OR (tn.request_number IS NOT NULL AND tn.request_number <> '' AND tr.request_number = tn.request_number)
                SET tn.is_read = TRUE
                WHERE tn.recipient_user_id = @Uid
                  AND tn.is_read = FALSE
                  AND (tn.notification_type IN ('Action', 'job_assigned', 'PickupApproved') OR tn.title LIKE '%Job Assigned%')
                  AND tr.status IN ('ReceiptSubmitted', 'MahberatVerified', 'ReceiptVerified', 'StaffApproved', 'Approved', 'Billed', 'Paid', 'AgencyFinalPayment', 'Closed', 'Completed', 'DriverRejected', 'DispatcherRejected', 'Cancelled', 'Rejected')",
                new { Uid = userId });
        }

        // ─────────────────────────────────────────────────────────────────────
        // POST /api/transport/requests/{id}/mahberat-verify
        //   Mahberat level-1 verifies the receipt and forwards to Staff
        // ─────────────────────────────────────────────────────────────────────
        [HttpPost("requests/{id:int}/mahberat-verify")]
        public IActionResult MahberatVerify(int id, [FromBody] ActionDto dto)
        {
            using var db = new MySqlConnection(_cs);
            var req = db.QueryFirstOrDefault<dynamic>(
                "SELECT status FROM transport_requests WHERE id=@Id", new { Id = id });
            if (req == null) return NotFound(new { success = false, message = "Request not found." });

            string from = (string)req.status;

            // Guard: only allow verification when pickup is approved or receipt has been submitted
            if (dto.Action == "Verify" && from != "ReceiptSubmitted" && from != "MahberatApprovedPickup")
            {
                // If already verified, return success so the UI can update gracefully
                if (from == "MahberatVerified" || from == "StaffApproved" || from == "AgencyFinalPayment"
                    || from == "Closed" || from == "Paid")
                    return Ok(new { success = true, message = "Already verified." });
                return BadRequest(new { success = false, message = $"Cannot verify at this stage: {from}. Receipt must be submitted first." });
            }

            if (dto.Action == "Verify")
            {
                db.Execute(@"
                    UPDATE transport_requests
                    SET status='MahberatVerified',
                        mahberat_verified_at=NOW(),
                        mahberat_verification_notes=@Notes,
                        updated_at=NOW()
                    WHERE id=@Id",
                    new { Notes = dto.Notes ?? "", Id = id });

                Log(db, id, from, "MahberatVerified", dto.UserId, dto.UserName ?? "", "WeredaMahberat", dto.Notes ?? "");
            }
            else // RequestCorrection
            {
                db.Execute(@"
                    UPDATE transport_requests
                    SET status='ReceiptSubmitted',
                        mahberat_verification_notes=@Notes,
                        updated_at=NOW()
                    WHERE id=@Id",
                    new { Notes = dto.Notes ?? "", Id = id });

                Log(db, id, from, "ReceiptSubmitted", dto.UserId, dto.UserName ?? "", "WeredaMahberat", $"Correction requested: {dto.Notes}");
            }

            return Ok(new { success = true });
        }

        // ─────────────────────────────────────────────────────────────────────
        // POST /api/transport/requests/{id}/staff-approve
        //   Staff final approval — sets cost and advances to StaffApproved.
        //   Accepts from MahberatVerified (normal path) or ReceiptSubmitted
        //   (Private/Outsource path where Mahberat step is bypassed).
        // ─────────────────────────────────────────────────────────────────────
        [HttpPost("requests/{id:int}/staff-approve")]
        public async Task<IActionResult> StaffApprove(int id, [FromBody] StaffApproveDto dto)
        {
            using var db = new MySqlConnection(_cs);
            var req = await db.QueryFirstOrDefaultAsync<dynamic>(
                "SELECT id, request_number, driver_user_id, mahberat_user_id, status FROM transport_requests WHERE id=@Id", new { Id = id });
            if (req == null) return NotFound(new { success = false, message = "Not found" });

            string fromStatus = (string?)req.status ?? "MahberatVerified";

            await db.ExecuteAsync(@"
                UPDATE transport_requests
                SET status='StaffApproved',
                    staff_id=@StaffId, staff_name=@StaffName,
                    transport_cost=@Cost,
                    staff_notes=@Notes,
                    staff_action_at=NOW(),
                    level_2_manager_status='Approved',
                    level_2_date=NOW(),
                    updated_at=NOW()
                WHERE id=@Id",
                new { StaffId = dto.StaffId, StaffName = dto.StaffName ?? "",
                      Cost = dto.TransportCost, Notes = dto.Notes ?? "", Id = id });

            Log(db, id, fromStatus, "StaffApproved", dto.StaffId, dto.StaffName ?? "", "Staff", dto.Notes ?? "");

            string reqNum = (string?)req.request_number ?? $"TR-{id}";

            // 🔔 Notify Driver
            if (req.driver_user_id != null && (int)req.driver_user_id > 0)
            {
                await _realtimeService.CreateAndSendNotificationAsync(
                    _cs,
                    (int)req.driver_user_id,
                    id,
                    reqNum,
                    "🎉 Scale Receipt Approved",
                    $"Your scale receipt for trip #{reqNum} was approved by staff. Total Cost: {dto.TransportCost:N2} ETB.",
                    "Success",
                    "receipt_approved");
            }

            // 🔔 Notify Requester (Mahberat)
            if (req.mahberat_user_id != null && (int)req.mahberat_user_id > 0)
            {
                await _realtimeService.CreateAndSendNotificationAsync(
                    _cs,
                    (int)req.mahberat_user_id,
                    id,
                    reqNum,
                    "Scale Receipt Approved",
                    $"Staff approved scale receipt for #{reqNum}. Verified cost: {dto.TransportCost:N2} ETB.",
                    "Success",
                    "receipt_approved");
            }

            return Ok(new { success = true });
        }

        // ─────────────────────────────────────────────────────────────────────
        // POST /api/transport/requests/{id}/mark-paid
        //   Sub-city Finance completes payment — request is now fully Closed.
        //   Status: StaffApproved → Closed  (final step)
        // ─────────────────────────────────────────────────────────────────────
        [HttpPost("requests/{id:int}/mark-paid")]
        public IActionResult MarkPaid(int id, [FromBody] MarkPaidDto dto)
        {
            using var db = new MySqlConnection(_cs);
            var req = db.QueryFirstOrDefault<dynamic>(
                "SELECT status FROM transport_requests WHERE id=@Id", new { Id = id });
            if (req == null) return NotFound(new { success = false, message = "Not found" });

            string fromStatus = (string?)req.status ?? "StaffApproved";

            db.Execute(@"
                UPDATE transport_requests
                SET status='Closed',
                    transport_cost=COALESCE(@Cost, transport_cost),
                    transaction_number=@TxNum,
                    finance_staff_id=@StaffId,
                    finance_staff_name=@StaffName,
                    payment_notes=@Notes,
                    paid_at=NOW(),
                    closed_at=NOW(),
                    updated_at=NOW()
                WHERE id=@Id",
                new {
                    Cost     = dto.TransportCost,
                    TxNum    = dto.TransactionNumber ?? $"TXN-{DateTime.Now:yyyyMMddHHmmss}",
                    StaffId  = dto.StaffId,
                    StaffName= dto.StaffName ?? "",
                    Notes    = dto.Notes ?? "",
                    Id       = id
                });

            Log(db, id, fromStatus, "Closed", dto.StaffId, dto.StaffName ?? "", "Staff", dto.Notes ?? "");
            return Ok(new { success = true });
        }

        // ─────────────────────────────────────────────────────────────────────
        // POST /api/transport/requests/{id}/agency-final-payment
        //   Kept for backwards compatibility — requests are now fully Closed by
        //   mark-paid (Sub-city Finance step).  If a request somehow arrives here
        //   already Closed, return success immediately.
        // ─────────────────────────────────────────────────────────────────────
        [HttpPost("requests/{id:int}/agency-final-payment")]
        public IActionResult AgencyFinalPayment(int id, [FromBody] AgencyPaymentDto dto)
        {
            using var db = new MySqlConnection(_cs);
            var req = db.QueryFirstOrDefault<dynamic>(
                "SELECT status FROM transport_requests WHERE id=@Id", new { Id = id });
            if (req == null) return NotFound(new { success = false, message = "Not found" });

            string fromStatus = (string?)req.status ?? "";

            // Already closed (new flow) — nothing to do.
            if (fromStatus == "Closed")
                return Ok(new { success = true, message = "Already closed." });

            // Legacy guard: allow acting from SubCityFinancePaid or Paid
            if (fromStatus != "Paid"
                && fromStatus != "AgencyFinalPayment")
            {
                return BadRequest(new
                {
                    success = false,
                    message = $"Cannot issue agency payment at this stage: {fromStatus}. Sub-city finance must complete payment first."
                });
            }

            if (dto.Action == "Pay")
            {
                string txn = dto.TransactionNumber ?? $"AGN-{DateTime.Now:yyyyMMddHHmmss}";

                // Move through AgencyFinalPayment → Closed in one atomic step.
                db.Execute(@"
                    UPDATE transport_requests
                    SET status='Closed',
                        agency_staff_id=@AgencyId,
                        agency_staff_name=@AgencyName,
                        agency_transaction_number=@Txn,
                        agency_notes=@Notes,
                        agency_paid_at=NOW(),
                        closed_at=NOW(),
                        updated_at=NOW()
                    WHERE id=@Id",
                    new {
                        AgencyId   = dto.AgencyUserId,
                        AgencyName = dto.AgencyUserName ?? "",
                        Txn        = txn,
                        Notes      = dto.Notes ?? "",
                        Id         = id
                    });

                Log(db, id, fromStatus,       "AgencyFinalPayment", dto.AgencyUserId, dto.AgencyUserName ?? "", "Agency", dto.Notes ?? "");
                Log(db, id, "AgencyFinalPayment", "Closed",          dto.AgencyUserId, dto.AgencyUserName ?? "", "Agency", $"Final payment confirmed. TXN: {txn}");
            }
            else // Reject / SendBack
            {
                db.Execute(@"
                    UPDATE transport_requests
                    SET status='Paid',
                        agency_notes=@Notes,
                        updated_at=NOW()
                    WHERE id=@Id",
                    new { Notes = dto.Notes ?? "", Id = id });

                Log(db, id, fromStatus, "Paid", dto.AgencyUserId, dto.AgencyUserName ?? "", "Agency",
                    $"Agency returned for correction: {dto.Notes}");
            }

            return Ok(new { success = true });
        }

        // ─────────────────────────────────────────────────────────────────────
        // GET /api/transport/city-requests
        //   City Manager / Agency: returns all requests across every sub-city.
        //   Optional filters: ?subCityId=N  ?status=X  ?from=YYYY-MM-DD  ?to=YYYY-MM-DD
        // ─────────────────────────────────────────────────────────────────────
        [HttpGet("city-requests")]
        public IActionResult GetCityRequests(
            [FromQuery] int?    subCityId,
            [FromQuery] string? status,
            [FromQuery] string? from,
            [FromQuery] string? to)
        {
            using var db = new MySqlConnection(_cs);
            var conditions = new List<string>();
            var param      = new DynamicParameters();

            if (subCityId.HasValue && subCityId > 0)
            {
                conditions.Add("tr.sub_city_id = @SubCityId");
                param.Add("SubCityId", subCityId.Value);
            }
            if (!string.IsNullOrEmpty(status))
            {
                conditions.Add("tr.status = @Status");
                param.Add("Status", status);
            }

            if (subCityId.HasValue && subCityId.Value > 0)
            {
                conditions.Add("(tr.sub_city_id = @SubCityId OR tr.sub_city_id IS NULL OR tr.sub_city_id = 0)");
                param.Add("SubCityId", subCityId.Value);
            }
            if (!string.IsNullOrEmpty(from))
            {
                conditions.Add("tr.created_at >= @From");
                param.Add("From", from);
            }
            if (!string.IsNullOrEmpty(to))
            {
                conditions.Add("tr.created_at <= @To");
                param.Add("To", to + " 23:59:59");
            }

            var where = conditions.Count > 0 ? "WHERE " + string.Join(" AND ", conditions) : "";

            var sql = $@"
                SELECT tr.*,
                       sc.name                                      AS sub_city_name,
                       COALESCE(tr.driver_name, d.full_name)        AS driver_name,
                       COALESCE(tr.vehicle_plate, v.plate_number)   AS vehicle_plate
                FROM transport_requests tr
                LEFT JOIN sub_cities sc ON sc.id = tr.sub_city_id
                LEFT JOIN drivers    d  ON d.id  = tr.driver_id
                LEFT JOIN vehicles   v  ON v.id  = tr.vehicle_id
                {where}
                ORDER BY tr.created_at DESC";

            var rows = db.Query<dynamic>(sql, param).ToList();
            return Ok(rows);
        }

        // ─────────────────────────────────────────────────────────────────────
        // GET /api/transport/city-stats
        //   City Manager / Agency: aggregated stats grouped by sub-city.
        // ─────────────────────────────────────────────────────────────────────
        [HttpGet("city-stats")]
        public IActionResult GetCityStats()
        {
            using var db = new MySqlConnection(_cs);

            // Per-sub-city status counts
            var rows = db.Query<dynamic>(@"
                SELECT sc.name AS sub_city_name, sc.code AS sub_city_code,
                       tr.status, COUNT(*) AS cnt
                FROM transport_requests tr
                LEFT JOIN sub_cities sc ON sc.id = tr.sub_city_id
                GROUP BY sc.name, sc.code, tr.status
                ORDER BY sc.name").ToList();

            // Totals across all sub-cities
            var totals = db.Query<dynamic>(@"
                SELECT status, COUNT(*) AS cnt
                FROM transport_requests
                GROUP BY status").ToList();

            var totalMap = totals.ToDictionary(
                r => (string)r.status,
                r => (int)r.cnt);

            int Get(params string[] keys) => keys.Sum(k => totalMap.TryGetValue(k, out var v) ? v : 0);

            return Ok(new
            {
                bySub_city = rows,
                totals = new
                {
                    pending            = Get("PendingDispatcher"),
                    inProgress         = Get("DriverAssigned","DriverAccepted","PickedUp",
                                             "MahberatApprovedPickup","ReceiptSubmitted",
                                             "MahberatVerified","StaffApproved"),
                    subCityFinancePaid = 0,
                    agencyFinalPayment = Get("AgencyFinalPayment"),
                    closed             = Get("Closed"),
                    rejected           = Get("DispatcherRejected","DriverRejected","StaffRejected"),
                    total              = totalMap.Values.Sum()
                }
            });
        }

        // ─────────────────────────────────────────────────────────────────────
        // Notifications APIs
        // ─────────────────────────────────────────────────────────────────────
        [HttpGet("notifications/{userId:int}")]
        public IActionResult GetNotifications(int userId)
        {
            using var db = new MySqlConnection(_cs);
            try
            {
                ClearCompletedDriverNotificationsAsync(db, userId).GetAwaiter().GetResult();
                var notifs = db.Query<dynamic>(
                    @"SELECT id, transport_request_id, request_number, title, body, notification_type, is_read, created_at
                      FROM transport_notifications WHERE recipient_user_id = @UserId
                      ORDER BY created_at DESC",
                    new { UserId = userId }).ToList();
                return Ok(notifs);
            }
            catch
            {
                return Ok(new List<object>());
            }
        }

        [HttpPost("notifications/{id:int}/read")]
        public IActionResult MarkNotificationRead(int id)
        {
            using var db = new MySqlConnection(_cs);
            try
            {
                db.Execute(
                    "UPDATE transport_notifications SET is_read = 1 WHERE id = @Id", new { Id = id });
            }
            catch { }
            return Ok(new { success = true });
        }

        [HttpPost("notifications/read-all/{userId:int}")]
        public IActionResult MarkAllNotificationsRead(int userId)
        {
            using var db = new MySqlConnection(_cs);
            try
            {
                var count = db.Execute(
                    "UPDATE transport_notifications SET is_read = 1 WHERE recipient_user_id = @UserId AND is_read = 0",
                    new { UserId = userId });
                return Ok(new { success = true, updated = count });
            }
            catch (Exception ex)
            {
                return Ok(new { success = false, message = ex.Message });
            }
        }

        // ─────────────────────────────────────────────────────────────────────
        // GET /api/transport/notifications/stream/{userId:int}
        // Real-time Server-Sent Events (SSE) stream for instant mobile driver push
        // ─────────────────────────────────────────────────────────────────────
        [HttpGet("notifications/stream/{userId:int}")]
        public async Task StreamNotifications(int userId, CancellationToken cancellationToken)
        {
            Response.Headers.Append("Content-Type", "text/event-stream");
            Response.Headers.Append("Cache-Control", "no-cache");
            Response.Headers.Append("Connection", "keep-alive");
            Response.Headers["Access-Control-Allow-Origin"] = "*";

            var reader = _realtimeService.RegisterSseClient(userId, cancellationToken);

            try
            {
                await Response.WriteAsync($"data: {{\"event\":\"connected\",\"userId\":{userId}}}\n\n", cancellationToken);
                await Response.Body.FlushAsync(cancellationToken);

                using var timer = new PeriodicTimer(TimeSpan.FromSeconds(15));
                while (!cancellationToken.IsCancellationRequested)
                {
                    var readTask = reader.ReadAsync(cancellationToken).AsTask();
                    var timerTask = timer.WaitForNextTickAsync(cancellationToken).AsTask();

                    var completed = await Task.WhenAny(readTask, timerTask);
                    if (completed == readTask)
                    {
                        string msg = await readTask;
                        await Response.WriteAsync($"data: {msg}\n\n", cancellationToken);
                        await Response.Body.FlushAsync(cancellationToken);
                    }
                    else
                    {
                        // Ping / heartbeat
                        await Response.WriteAsync($": ping\n\n", cancellationToken);
                        await Response.Body.FlushAsync(cancellationToken);
                    }
                }
            }
            catch (OperationCanceledException) { }
            catch (Exception) { }
        }

        // ─────────────────────────────────────────────────────────────────────
        // GET /api/transport/notifications/{userId:int}/recent?afterId=X
        // Fast incremental polling endpoint
        // ─────────────────────────────────────────────────────────────────────
        [HttpGet("notifications/{userId:int}/recent")]
        public async Task<IActionResult> GetRecentNotifications(int userId, [FromQuery] int afterId = 0)
        {
            using var db = new MySqlConnection(_cs);
            try
            {
                var query = afterId > 0
                    ? @"SELECT id, transport_request_id, request_number, title, body, notification_type, is_read, created_at
                        FROM transport_notifications 
                        WHERE recipient_user_id = @UserId AND id > @AfterId
                        ORDER BY id DESC"
                    : @"SELECT id, transport_request_id, request_number, title, body, notification_type, is_read, created_at
                        FROM transport_notifications 
                        WHERE recipient_user_id = @UserId
                        ORDER BY id DESC LIMIT 20";

                var notifs = await db.QueryAsync<dynamic>(query, new { UserId = userId, AfterId = afterId });
                return Ok(notifs);
            }
            catch (Exception ex)
            {
                return Ok(new List<object>());
            }
        }

        // ─────────────────────────────────────────────────────────────────────
        // Fleet & Driver Lookups
        // ─────────────────────────────────────────────────────────────────────
        [HttpGet("drivers")]
        public IActionResult GetDrivers()
        {
            using var db = new MySqlConnection(_cs);
            var drivers = db.Query<dynamic>(
                "SELECT id, name, phone, role FROM users WHERE role = 'driver' AND is_active = 1 ORDER BY name ASC").ToList();
            return Ok(drivers);
        }

        [HttpGet("vehicles")]
        public IActionResult GetVehicles()
        {
            using var db = new MySqlConnection(_cs);
            var vehicles = db.Query<dynamic>(
                "SELECT id, plate_number, model, vehicle_category, status FROM vehicles WHERE status = 'Available' ORDER BY plate_number ASC").ToList();
            return Ok(vehicles);
        }

        [HttpGet("active-trips")]
        public IActionResult GetActiveTrips()
        {
            using var db = new MySqlConnection(_cs);
            var trips = db.Query<dynamic>(
                @"SELECT tr.*, 
                         COALESCE(tr.driver_name, d.full_name) AS driver_name,
                         COALESCE(tr.vehicle_plate, v.plate_number) AS vehicle_plate
                  FROM transport_requests tr
                  LEFT JOIN drivers d ON d.id = tr.driver_id
                  LEFT JOIN vehicles v ON v.id = tr.vehicle_id
                  WHERE tr.status IN ('DriverAssigned', 'DriverAccepted', 'PickedUp', 'MahberatApprovedPickup')
                  ORDER BY tr.updated_at DESC").ToList();
            return Ok(trips);
        }


        // ─────────────────────────────────────────────────────────────────────
        // Helpers
        // ─────────────────────────────────────────────────────────────────────
        private void Log(IDbConnection db, int requestId, string from, string to,
                         int actorId, string actorName, string actorRole, string notes)
        {
            try
            {
                db.Execute(@"
                    INSERT INTO transport_request_logs
                        (transport_request_id, from_status, to_status,
                         actor_user_id, actor_name, actor_role, notes, created_at)
                    VALUES
                        (@Rid, @From, @To, @Aid, @AName, @ARole, @Notes, NOW())",
                    new { Rid = requestId, From = from, To = to,
                          Aid = actorId, AName = actorName, ARole = actorRole, Notes = notes });
            }
            catch { /* non-critical */ }
        }
    }

    // ── DTOs ─────────────────────────────────────────────────────────────────
    public class CreateRequestDto
    {
        public int     UserId               { get; set; }
        public string? UserName             { get; set; }
        public int?    MahberatId           { get; set; }
        public string? MahberatName         { get; set; }
        public int?    WeredaId             { get; set; }
        public string  PickupLocation       { get; set; } = "";
        public string  Destination          { get; set; } = "";
        public string? PassengerItemDetails { get; set; }
        public string? RequestedDate        { get; set; }
        public string? RequestedTime        { get; set; }
        public string? SpecialInstructions  { get; set; }
    }

    public class ActionDto
    {
        public string  Action         { get; set; } = "";
        public int     UserId         { get; set; }
        public string? UserName       { get; set; }
        public int     DispatcherId   { get; set; }
        public string? DispatcherName { get; set; }
        public int     DriverId       { get; set; }
        public string? DriverName     { get; set; }
        public int?    VehicleId      { get; set; }
        public string? Notes          { get; set; }
    }

    public class DriverPickupDto
    {
        public int     DriverId        { get; set; }
        public string? DriverName      { get; set; }
        public string? Notes           { get; set; }
        public string? ReceiptPhotoUrl { get; set; }
        public string? ReceiptNotes    { get; set; }
        public decimal? ActualKilogram { get; set; }
    }

    public class ReceiptSubmitDto
    {
        public int      DriverId        { get; set; }
        public string?  DriverName      { get; set; }
        public string?  ReceiptPhotoUrl { get; set; }
        public string?  Notes           { get; set; }
        public decimal? ActualKilogram  { get; set; }
        public int?     WeredaId        { get; set; }
        public int?     MahberatId      { get; set; }
        public string?  PickupLocation  { get; set; }
        public string?  ReceiptNumber   { get; set; }
    }

    public class StaffApproveDto
    {
        public int     StaffId        { get; set; }
        public string? StaffName      { get; set; }
        public decimal TransportCost  { get; set; }
        public string? Notes          { get; set; }
    }

    public class MarkPaidDto
    {
        public int     StaffId            { get; set; }
        public string? StaffName          { get; set; }
        public decimal? TransportCost     { get; set; }
        public string? TransactionNumber  { get; set; }
        public string? Notes              { get; set; }
    }

    public class AgencyPaymentDto
    {
        /// <summary>"Pay" or "Reject"</summary>
        public string  Action            { get; set; } = "Pay";
        public int     AgencyUserId      { get; set; }
        public string? AgencyUserName    { get; set; }
        public string? TransactionNumber { get; set; }
        public string? Notes             { get; set; }
    }

    public class LinkDriverDto
    {
        public int DriverUserId { get; set; }
    }
}
