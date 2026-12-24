using Microsoft.AspNetCore.Mvc;
using MySqlConnector;
using Dapper;
using System.Data;
using Microsoft.Extensions.Configuration;
using CleaningManagmentSystem.Models;

using CleaningManagmentSystem.Services;

namespace CleaningManagmentSystem.Controllers
{
    [Route("api/mobile")]
    [ApiController]
    public class MobileApiController : ControllerBase
    {
        private readonly string _connectionString;
        private readonly RealtimeNotificationService _realtimeService;
        private readonly IWebHostEnvironment _env;

        public MobileApiController(IConfiguration configuration, RealtimeNotificationService realtimeService, IWebHostEnvironment env)
        {
            _connectionString = configuration.GetConnectionString("DefaultConnection") 
                ?? throw new InvalidOperationException("Connection string 'DefaultConnection' not found.");
            _realtimeService = realtimeService;
            _env = env;
        }

        private IDbConnection CreateConnection() => new MySqlConnection(_connectionString);

        [HttpPost("login")]
        public async Task<IActionResult> Login([FromBody] LoginRequest request)
        {
            using var connection = CreateConnection();
            var user = await connection.QueryFirstOrDefaultAsync<UserResponse>(
                @"SELECT u.id, u.name, u.role, COALESCE(u.phone, '') AS phone,
                         COALESCE(u.outsource_company_id, u.private_company_id, u.mahberat_id) AS CompanyId,
                         COALESCE(oc.company_name, pc.company_name, m.name, '') AS CompanyName
                  FROM users u
                  LEFT JOIN outsource_companies oc ON oc.id = u.outsource_company_id
                  LEFT JOIN private_cleaning_companies pc ON pc.id = u.private_company_id
                  LEFT JOIN mahberats m ON m.id = u.mahberat_id
                  WHERE (LOWER(TRIM(u.email)) = LOWER(TRIM(@Login))
                      OR LOWER(TRIM(u.username)) = LOWER(TRIM(@Login)))
                    AND u.password = @Password
                    AND u.is_active = TRUE
                    AND (u.is_mobile = TRUE OR LOWER(TRIM(u.role)) LIKE '%driver%' OR LOWER(TRIM(u.role)) = 'cleaner')",
                new { Login = request.Username, Password = request.Password });

            if (user == null)
                return Unauthorized(new { message = "Invalid credentials or inactive account" });

            // Normalize role to the exact casing the Flutter app expects
            user.Role = NormalizeRole(user.Role ?? string.Empty);

            // Resolve outsource company fallback via user_id/email if users.outsource_company_id was unset
            if (user.Role.Equals("outsource", StringComparison.OrdinalIgnoreCase) && (!user.CompanyId.HasValue || user.CompanyId <= 0))
            {
                var oc = await connection.QueryFirstOrDefaultAsync<dynamic>(
                    @"SELECT id, company_name FROM outsource_companies
                      WHERE user_id = @Uid OR LOWER(TRIM(email)) = LOWER(TRIM(@Email)) OR LOWER(TRIM(contact_person)) = LOWER(TRIM(@Name))
                      ORDER BY id ASC LIMIT 1",
                    new { Uid = user.Id, Email = request.Username, Name = user.Name });
                if (oc != null)
                {
                    user.CompanyId   = Convert.ToInt32(oc.id);
                    user.CompanyName = Convert.ToString(oc.company_name) ?? "";
                }
            }

            // If the user is any driver role, fetch their assigned vehicle (driver_user_id or legacy driver_id)
            if (RoleHelper.IsDriverRole(user.Role))
            {
                var vehicle = await connection.QueryFirstOrDefaultAsync(
                    "SELECT id, plate_number FROM vehicles WHERE driver_user_id = @Id OR driver_id = @Id LIMIT 1",
                    new { Id = user.Id });
                if (vehicle != null)
                {
                    user.VehicleId   = vehicle.id;
                    user.VehicleName = vehicle.plate_number;
                }
            }

            return Ok(user);
        }

        /// <summary>
        /// Maps any DB role string to the canonical value the Flutter app expects.
        /// Flutter checks role.toLowerCase() for: driver, outsource, privatecompanyrep, manager
        /// </summary>
        private static string NormalizeRole(string raw) => RoleHelper.NormalizeRole(raw);

        private static string? NormalizeImageUrls(string? raw)
        {
            if (string.IsNullOrWhiteSpace(raw)) return null;
            var cleaned = raw.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                .Select(u =>
                {
                    var idx = u.IndexOf("/uploads/", StringComparison.OrdinalIgnoreCase);
                    return idx >= 0 ? u.Substring(idx) : u;
                })
                .Where(u => !string.IsNullOrWhiteSpace(u))
                .ToList();
            return cleaned.Count == 0 ? null : string.Join(",", cleaned);
        }

        [HttpGet("dump-users")]
        public async Task<IActionResult> DumpUsers()
        {
            using var connection = CreateConnection();
            var users = await connection.QueryAsync("SELECT email, role, password, is_active FROM users");
            return Ok(users);
        }

        [HttpGet("weredas")]
        public async Task<IActionResult> GetWeredas()
        {
            using var connection = CreateConnection();
            var weredas = await connection.QueryAsync(
                @"SELECT MIN(id) AS id, MIN(TRIM(name)) AS name
                  FROM weredas
                  WHERE is_active = TRUE AND name IS NOT NULL AND TRIM(name) != ''
                  GROUP BY LOWER(TRIM(name))
                  ORDER BY MIN(TRIM(name)) ASC");
            return Ok(weredas);
        }

        [HttpGet("mahberats")]
        public async Task<IActionResult> GetMahberats()
        {
            using var connection = CreateConnection();
            var mahberats = await connection.QueryAsync(
                @"SELECT MIN(id) AS id,
                         MIN(TRIM(name)) AS name,
                         MAX(NULLIF(user_id, 0)) AS user_id,
                         MAX(NULLIF(wereda_id, 0)) AS wereda_id,
                         MAX(NULLIF(TRIM(wereda_name), '')) AS wereda_name
                  FROM mahberats
                  WHERE is_active = TRUE AND name IS NOT NULL AND TRIM(name) != ''
                  GROUP BY LOWER(TRIM(name))
                  ORDER BY MIN(TRIM(name)) ASC");
            return Ok(mahberats);
        }

        [HttpGet("pricing")]
        public async Task<IActionResult> GetPricing()
        {
            using var connection = CreateConnection();
            try
            {
                var raw = await connection.QueryFirstOrDefaultAsync<string>(
                    @"SELECT setting_value FROM system_settings
                      WHERE setting_key IN ('DefaultPricePerKg', 'price_per_kg')
                      ORDER BY FIELD(setting_key, 'DefaultPricePerKg', 'price_per_kg') LIMIT 1");
                if (decimal.TryParse(raw, System.Globalization.NumberStyles.Any,
                        System.Globalization.CultureInfo.InvariantCulture, out var parsed) && parsed > 0)
                    return Ok(new { pricePerKg = parsed });
                return Ok(new { pricePerKg = 2.018m });
            }
            catch
            {
                return Ok(new { pricePerKg = 2.018m });
            }
        }

        [HttpGet("companies")]
        public async Task<IActionResult> GetCompanies()
        {
            using var connection = CreateConnection();
            var companies = await connection.QueryAsync(
                @"SELECT MIN(id) AS id, MIN(TRIM(company_name)) AS name
                  FROM outsource_companies
                  WHERE COALESCE(status, 'Active') = 'Active' AND company_name IS NOT NULL AND TRIM(company_name) != ''
                  GROUP BY LOWER(TRIM(company_name))
                  ORDER BY MIN(TRIM(company_name)) ASC");
            return Ok(companies);
        }

        /// <summary>Returns active private cleaning companies ÔÇö {id, name}.</summary>
        [HttpGet("private-companies")]
        public async Task<IActionResult> GetPrivateCompanies()
        {
            using var connection = CreateConnection();
            try
            {
                var companies = await connection.QueryAsync(
                    @"SELECT id, company_name AS name
                      FROM private_cleaning_companies
                      WHERE COALESCE(is_active,1) = 1
                        AND COALESCE(status,'Active') = 'Active'
                      ORDER BY company_name ASC");
                return Ok(companies);
            }
            catch
            {
                return Ok(new List<object>());
            }
        }

        [HttpGet("vehicles")]
        public async Task<IActionResult> GetVehicles()
        {
            using var connection = CreateConnection();
            var vehicles = await connection.QueryAsync(
                "SELECT id, CONCAT(COALESCE(model, 'Unknown'), ' - ', plate_number) as name FROM vehicles WHERE status = 'Available' ORDER BY plate_number ASC");
            return Ok(vehicles);
        }

        [HttpPost("submit")]
        public async Task<IActionResult> SubmitReceipt([FromBody] ReceiptSubmission request)
        {
            using var connection = CreateConnection();

            var submitter = await connection.QueryFirstOrDefaultAsync<dynamic>(
                @"SELECT id, name, role, sub_city_id, outsource_company_id, mahberat_id
                  FROM users WHERE id = @Id LIMIT 1",
                new { Id = request.UserId });
            string submitterRole = RoleHelper.NormalizeRole(Convert.ToString(submitter?.role) ?? request.Role ?? "");
            bool isOutsource = string.Equals(request.ReceiptType, "Outsource", StringComparison.OrdinalIgnoreCase)
                               || (string.IsNullOrWhiteSpace(request.ReceiptType) && submitterRole is "outsource_driver" or "outsource");

            // Generate a unique receipt number — use user-provided or auto-generate
            var receiptNumber = !string.IsNullOrWhiteSpace(request.ReceiptNumber)
                ? request.ReceiptNumber.Trim().ToUpper()
                : $"{(isOutsource ? "OS" : "RCP")}-{DateTime.Now:yyyyMMdd}-{Guid.NewGuid().ToString()[..4].ToUpper()}";

            var weredaName = await connection.QueryFirstOrDefaultAsync<string>(
                "SELECT name FROM weredas WHERE id = @Id", new { Id = request.WeredaId }) ?? "";

            decimal effectiveRate = request.Rate > 0 ? request.Rate : 2.018m;
            if (request.Rate <= 0)
            {
                var rateRaw = await connection.QueryFirstOrDefaultAsync<string>(
                    "SELECT setting_value FROM system_settings WHERE setting_key IN ('DefaultPricePerKg','price_per_kg') ORDER BY FIELD(setting_key,'DefaultPricePerKg','price_per_kg') LIMIT 1");
                if (decimal.TryParse(rateRaw, System.Globalization.NumberStyles.Any, System.Globalization.CultureInfo.InvariantCulture, out var pr) && pr > 0)
                    effectiveRate = pr;
            }
            decimal totalAmount = Math.Round(request.Kilogram * effectiveRate, 2);

            string entityName = string.Empty;
            int? resolvedMahberatUserId = null;
            int? resolvedCompanyId = request.MahberatId > 0 ? request.MahberatId : null;

            if (isOutsource)
            {
                if (!resolvedCompanyId.HasValue || resolvedCompanyId.Value <= 0)
                {
                    int? userCoId = submitter?.outsource_company_id != null ? Convert.ToInt32(submitter.outsource_company_id) : (int?)null;
                    if (userCoId.HasValue && userCoId.Value > 0)
                    {
                        resolvedCompanyId = userCoId.Value;
                    }
                    else
                    {
                        resolvedCompanyId = await connection.QueryFirstOrDefaultAsync<int?>(
                            "SELECT id FROM outsource_companies WHERE user_id = @Uid LIMIT 1",
                            new { Uid = request.UserId });
                    }
                }
                if (resolvedCompanyId.HasValue && resolvedCompanyId.Value > 0)
                {
                    entityName = await connection.QueryFirstOrDefaultAsync<string>(
                        "SELECT company_name FROM outsource_companies WHERE id = @Id LIMIT 1",
                        new { Id = resolvedCompanyId.Value }) ?? "";
                }

                // Resolve Wereda Mahberat user for automatic routing & verification
                if (request.WeredaId > 0)
                {
                    resolvedMahberatUserId = await connection.QueryFirstOrDefaultAsync<int?>(
                        @"SELECT u.id FROM users u
                          LEFT JOIN mahberats m ON (m.id = u.mahberat_id OR m.user_id = u.id)
                          WHERE LOWER(TRIM(u.role)) IN ('weredamahberat', 'wereda_mahberat')
                            AND u.is_active = TRUE
                            AND (m.wereda_id = @Wid OR LOWER(TRIM(COALESCE(m.wereda_name, ''))) = LOWER(TRIM(@WName)))
                          ORDER BY u.id ASC LIMIT 1",
                        new { Wid = request.WeredaId, WName = weredaName });
                }
                if (!resolvedMahberatUserId.HasValue && submitter?.mahberat_id != null)
                {
                    int mId = Convert.ToInt32(submitter.mahberat_id);
                    if (mId > 0)
                    {
                        resolvedMahberatUserId = await connection.QueryFirstOrDefaultAsync<int?>(
                            @"SELECT id FROM users
                              WHERE LOWER(TRIM(role)) IN ('weredamahberat', 'wereda_mahberat')
                                AND mahberat_id = @Mid AND is_active = TRUE LIMIT 1",
                            new { Mid = mId });
                    }
                }
                if (!resolvedMahberatUserId.HasValue)
                {
                    int? scId = submitter?.sub_city_id != null ? Convert.ToInt32(submitter.sub_city_id) : (int?)null;
                    resolvedMahberatUserId = await connection.QueryFirstOrDefaultAsync<int?>(
                        @"SELECT id FROM users
                          WHERE LOWER(TRIM(role)) IN ('weredamahberat', 'wereda_mahberat')
                            AND is_active = TRUE
                            AND (@ScId IS NULL OR @ScId = 0 OR sub_city_id IS NULL OR sub_city_id = 0 OR sub_city_id = @ScId)
                          ORDER BY id ASC LIMIT 1",
                        new { ScId = scId });
                }
            }
            else
            {
                entityName = await connection.QueryFirstOrDefaultAsync<string>(
                    "SELECT name FROM mahberats WHERE id = @Id", new { Id = request.MahberatId }) ?? "";
            }

            var vehicleName = request.VehicleId.HasValue && request.VehicleId.Value > 0
                ? await connection.QueryFirstOrDefaultAsync<string>(
                    "SELECT plate_number FROM vehicles WHERE id = @Id", new { Id = request.VehicleId })
                : await connection.QueryFirstOrDefaultAsync<string>(
                    "SELECT plate_number FROM vehicles WHERE driver_user_id = @Uid OR driver_id = @Uid LIMIT 1", new { Uid = request.UserId });
            var driverName = Convert.ToString(submitter?.name)
                ?? await connection.QueryFirstOrDefaultAsync<string>("SELECT name FROM users WHERE id = @Id", new { Id = request.UserId })
                ?? "";

            string? cleanImageUrl = NormalizeImageUrls(request.ImageUrl);
            int newReceiptId = 0;
            if (isOutsource)
            {
                newReceiptId = await connection.ExecuteScalarAsync<int>(
                    @"INSERT INTO outsource_receipts
                      (receipt_number, wereda_id, wereda_name, company_id, company_name, vehicle_id, plate_number,
                       driver_id, driver_name, receipt_time, receipt_date, kilogram, price, total_price,
                       registered_by, status, notes, image_url, mahberat_user_id, registered_at)
                      VALUES
                      (@ReceiptNumber, @WeredaId, @WeredaName, @CompanyId, @CompanyName, @VehicleId, @PlateNumber,
                       @DriverId, @DriverName, @Time, @Date, @Kilogram, @Price, @TotalPrice,
                       'MobileApp', 'Pending', @Notes, @ImageUrl, @MahberatUid, NOW());
                      SELECT LAST_INSERT_ID();",
                    new
                    {
                        ReceiptNumber = receiptNumber,
                        WeredaId = request.WeredaId,
                        WeredaName = weredaName,
                        CompanyId = resolvedCompanyId ?? 0,
                        CompanyName = entityName,
                        VehicleId = request.VehicleId,
                        PlateNumber = vehicleName ?? "",
                        DriverId = request.UserId,
                        DriverName = driverName,
                        Time = request.Time,
                        Date = request.Date,
                        Kilogram = request.Kilogram,
                        Price = effectiveRate,
                        TotalPrice = totalAmount,
                        Notes = request.Notes ?? "",
                        ImageUrl = cleanImageUrl,
                        MahberatUid = resolvedMahberatUserId
                    });

                int? subCityId = submitter?.sub_city_id != null ? Convert.ToInt32(submitter.sub_city_id) : (int?)null;
                await DistributeOutsourceReceiptNotificationsAsync(
                    connection,
                    newReceiptId,
                    receiptNumber,
                    resolvedCompanyId ?? 0,
                    entityName,
                    request.WeredaId,
                    weredaName,
                    request.UserId,
                    driverName,
                    vehicleName ?? "",
                    request.Kilogram,
                    totalAmount,
                    subCityId,
                    resolvedMahberatUserId);
            }
            else
            {
                newReceiptId = await connection.ExecuteScalarAsync<int>(
                    @"INSERT INTO staff_receipts
                      (receipt_number, wereda_id, wereda_name, mahberat_id, mahberat_name, vehicle_id, plate_number,
                       driver_id, driver_name, receipt_time, receipt_date, kilogram, price, total_price,
                       registered_by, status, notes, image_url, latitude, longitude, receipt_type)
                      VALUES
                      (@ReceiptNumber, @WeredaId, @WeredaName, @MahberatId, @MahberatName, @VehicleId, @PlateNumber,
                       @DriverId, @DriverName, @Time, @Date, @Kilogram, @Price, @TotalPrice,
                       'MobileApp', 'Registered', @Notes, @ImageUrl, @Latitude, @Longitude, 'Mahberat');
                      SELECT LAST_INSERT_ID();",
                    new
                    {
                        ReceiptNumber = receiptNumber,
                        WeredaId = request.WeredaId,
                        WeredaName = weredaName,
                        MahberatId = request.MahberatId,
                        MahberatName = entityName,
                        VehicleId = request.VehicleId,
                        PlateNumber = vehicleName,
                        DriverId = request.UserId,
                        DriverName = driverName,
                        Time = request.Time,
                        Date = request.Date,
                        Kilogram = request.Kilogram,
                        Price = effectiveRate,
                        TotalPrice = totalAmount,
                        Notes = request.Notes,
                        ImageUrl = cleanImageUrl,
                        Latitude = request.Latitude,
                        Longitude = request.Longitude
                    });
            }

            return Ok(new
            {
                success = true,
                receiptId = newReceiptId,
                receiptNumber,
                receiptType = isOutsource ? "Outsource" : "Mahberat",
                companyName = entityName,
                weredaName,
                total = totalAmount,
                sharedWith = isOutsource
                    ? new[] { "FinanceDepartment", "WeredaMahberat", "OutsourceCompany" }
                    : new[] { "WeredaMahberat", "FinanceDepartment" }
            });
        }

        /// <summary>
        /// Broadcasts digital receipt copy + confirmation notifications to:
        /// 1. Outsourced Cleaning Company reps (digital copy + confirmation)
        /// 2. Wereda Mahberat office (for verification & approval)
        /// 3. Cleaning Company Finance department (for financial verification)
        /// 4. Driver (submission confirmation)
        /// </summary>
        private async Task DistributeOutsourceReceiptNotificationsAsync(
            IDbConnection db,
            int receiptId,
            string receiptNumber,
            int companyId,
            string companyName,
            int weredaId,
            string weredaName,
            int driverUserId,
            string driverName,
            string plateNumber,
            decimal kilogram,
            decimal totalAmount,
            int? subCityId,
            int? mahberatUserId)
        {
            var notified = new HashSet<int>();
            string kgText = $"{kilogram:N1} kg";
            string amtText = $"ETB {totalAmount:N2}";
            string platePart = string.IsNullOrWhiteSpace(plateNumber) ? "" : $" ({plateNumber})";
            string coLabel = string.IsNullOrWhiteSpace(companyName) ? "Outsource Company" : companyName;
            string werLabel = string.IsNullOrWhiteSpace(weredaName) ? "Wereda" : weredaName;

            // 1. Outsource Company users (matched by outsource_company_id, company user_id, email, or normalized company name)
            var companyRecipients = (await db.QueryAsync<int>(@"
                SELECT DISTINCT u.id
                FROM users u
                LEFT JOIN outsource_companies oc ON oc.id = @Cid OR LOWER(TRIM(oc.company_name)) = LOWER(TRIM(@CName))
                WHERE u.is_active = TRUE
                  AND LOWER(TRIM(u.role)) IN ('outsource', 'outsource_company')
                  AND (
                      u.outsource_company_id = @Cid
                      OR (oc.id IS NOT NULL AND (u.id = oc.user_id OR u.outsource_company_id = oc.id OR LOWER(TRIM(u.email)) = LOWER(TRIM(COALESCE(oc.email, '')))))
                  )", new { Cid = companyId, CName = companyName ?? "" })).ToList();

            foreach (var uid in companyRecipients)
            {
                if (!notified.Add(uid)) continue;
                await _realtimeService.CreateAndSendNotificationAsync(
                    _connectionString, uid, receiptId, receiptNumber,
                    $"Digital Receipt Copy: #{receiptNumber}",
                    $"{driverName}{platePart} delivered {kgText} ({amtText}) in {werLabel}. Shared with Finance & Wereda Mahberat.",
                    "OutsourceReceipt", "outsource_receipt_submitted",
                    new { receiptId, receiptNumber, companyId, companyName = coLabel, weredaName = werLabel, kilogram, totalAmount });
            }

            // 2. Wereda Mahberat office users
            var mahRecipients = new List<int>();
            if (mahberatUserId.HasValue && mahberatUserId.Value > 0)
                mahRecipients.Add(mahberatUserId.Value);

            var weredaMahUsers = (await db.QueryAsync<int>(@"
                SELECT DISTINCT u.id
                FROM users u
                LEFT JOIN mahberats m ON (m.id = u.mahberat_id OR m.user_id = u.id)
                WHERE u.is_active = TRUE
                  AND LOWER(TRIM(u.role)) IN ('weredamahberat', 'wereda_mahberat')
                  AND (
                      (@Wid > 0 AND m.wereda_id = @Wid)
                      OR (@WName != '' AND LOWER(TRIM(COALESCE(m.wereda_name, ''))) = LOWER(TRIM(@WName)))
                  )", new { Wid = weredaId, WName = weredaName ?? "" })).ToList();
            mahRecipients.AddRange(weredaMahUsers);

            if (mahRecipients.Count == 0)
            {
                var subCityMahUsers = (await db.QueryAsync<int>(@"
                    SELECT id FROM users
                    WHERE is_active = TRUE
                      AND LOWER(TRIM(role)) IN ('weredamahberat', 'wereda_mahberat')
                      AND (@ScId IS NULL OR @ScId = 0 OR sub_city_id IS NULL OR sub_city_id = 0 OR sub_city_id = @ScId)
                    ORDER BY id ASC",
                    new { ScId = subCityId })).ToList();
                mahRecipients.AddRange(subCityMahUsers);
            }

            foreach (var uid in mahRecipients.Distinct())
            {
                if (!notified.Add(uid)) continue;
                await _realtimeService.CreateAndSendNotificationAsync(
                    _connectionString, uid, receiptId, receiptNumber,
                    $"Verify Outsource Receipt #{receiptNumber}",
                    $"{coLabel} driver {driverName}{platePart} submitted {kgText} in {werLabel} for Wereda Mahberat verification.",
                    "MahberatVerification", "receipt_verification_needed",
                    new { receiptId, receiptNumber, companyId, companyName = coLabel, weredaName = werLabel, kilogram });
            }

            // 3. Finance / Staff department users
            var financeRecipients = (await db.QueryAsync<int>(@"
                SELECT id FROM users
                WHERE is_active = TRUE
                  AND LOWER(TRIM(role)) IN ('finance', 'staff', 'agency_finance', 'citystaff')
                  AND (@ScId IS NULL OR @ScId = 0 OR sub_city_id IS NULL OR sub_city_id = 0 OR sub_city_id = @ScId)",
                new { ScId = subCityId })).ToList();

            foreach (var uid in financeRecipients)
            {
                if (!notified.Add(uid)) continue;
                await _realtimeService.CreateAndSendNotificationAsync(
                    _connectionString, uid, receiptId, receiptNumber,
                    $"Finance Receipt Shared: #{receiptNumber}",
                    $"{coLabel} — {werLabel}, {kgText} ({amtText}) delivered by {driverName}{platePart}.",
                    "FinanceReceipt", "finance_receipt_shared",
                    new { receiptId, receiptNumber, companyId, companyName = coLabel, weredaName = werLabel, kilogram, totalAmount });
            }

            // 4. Driver confirmation notification
            if (driverUserId > 0 && notified.Add(driverUserId))
            {
                await _realtimeService.CreateAndSendNotificationAsync(
                    _connectionString, driverUserId, receiptId, receiptNumber,
                    $"Receipt Submitted #{receiptNumber}",
                    $"Your {kgText} ({amtText}) delivery receipt for {coLabel} in {werLabel} was shared with Finance, Wereda Mahberat & {coLabel}.",
                    "ReceiptConfirmation", "receipt_submitted",
                    new { receiptId, receiptNumber, companyName = coLabel, weredaName = werLabel, kilogram, totalAmount });
            }
        }

        [HttpGet("history/{userId}")]
        public async Task<IActionResult> GetHistory(int userId)
        {
            using var connection = CreateConnection();
            try
            {
                var history = await connection.QueryAsync(
                    @"SELECT * FROM (
                        SELECT 
                            sr.id, 
                            COALESCE(sr.receipt_number, CONCAT('RCP-', LPAD(sr.id,4,'0'))) as receiptNumber,
                            sr.wereda_name as weredaName, 
                            sr.mahberat_name as mahberatName, 
                            sr.driver_name as driverName,
                            sr.plate_number as vehicleName,
                            sr.kilogram, 
                            sr.price as rate,
                            COALESCE(NULLIF(sr.total_price, 0), ROUND(COALESCE(sr.kilogram, 0) * COALESCE(sr.price, 0), 2)) as total, 
                            DATE_FORMAT(sr.receipt_date, '%Y-%m-%d') as date, 
                            TIME_FORMAT(sr.receipt_time, '%H:%i:%s') as time, 
                            sr.status,
                            sr.notes,
                            sr.image_url as imageUrl,
                            sr.registered_at,
                            COALESCE(NULLIF(sr.receipt_type, ''), 'Mahberat') as receiptType
                        FROM staff_receipts sr
                        LEFT JOIN transport_requests tr ON tr.id = sr.transport_request_id
                        WHERE sr.driver_id = @UserId 
                           OR tr.driver_user_id = @UserId
                           OR tr.driver_id = @UserId
                           OR (sr.driver_name = (SELECT name FROM users WHERE id = @UserId LIMIT 1) AND sr.driver_name != '')
                        
                        UNION ALL
                        
                        SELECT 
                            os.id, 
                            COALESCE(os.receipt_number, CONCAT('RCP-', LPAD(os.id,4,'0'))) as receiptNumber,
                            os.wereda_name as weredaName, 
                            os.company_name as mahberatName, 
                            os.driver_name as driverName,
                            os.plate_number as vehicleName,
                            os.kilogram, 
                            os.price as rate,
                            ROUND(COALESCE(os.kilogram, 0) * COALESCE(os.price, 0), 2) as total, 
                            DATE_FORMAT(os.receipt_date, '%Y-%m-%d') as date, 
                            TIME_FORMAT(os.receipt_time, '%H:%i:%s') as time, 
                            os.status,
                            os.notes,
                            os.image_url as imageUrl,
                            os.registered_at,
                            'Outsource' as receiptType
                        FROM outsource_receipts os
                        WHERE os.driver_id = @UserId 
                           OR (os.driver_name = (SELECT name FROM users WHERE id = @UserId LIMIT 1) AND os.driver_name != '')

                        UNION ALL
                        
                        SELECT 
                            pr.id, 
                            COALESCE(pr.receipt_number, CONCAT('RCP-', LPAD(pr.id,4,'0'))) as receiptNumber,
                            pr.wereda_name as weredaName, 
                            pr.company_name as mahberatName, 
                            pr.driver_name as driverName,
                            pr.plate_number as vehicleName,
                            pr.kilogram, 
                            pr.price as rate,
                            COALESCE(NULLIF(pr.total_amount, 0), ROUND(COALESCE(pr.kilogram, 0) * COALESCE(pr.price, 0), 2)) as total, 
                            DATE_FORMAT(pr.receipt_date, '%Y-%m-%d') as date, 
                            TIME_FORMAT(pr.receipt_time, '%H:%i:%s') as time, 
                            pr.status,
                            pr.notes,
                            pr.image_url as imageUrl,
                            pr.registered_at,
                            'Private' as receiptType
                        FROM private_company_receipts pr
                        WHERE pr.driver_id = @UserId 
                           OR (pr.driver_name = (SELECT name FROM users WHERE id = @UserId LIMIT 1) AND pr.driver_name != '')

                        UNION ALL

                        SELECT 
                            tr2.id,
                            COALESCE(tr2.request_number, CONCAT('TR-', LPAD(tr2.id,4,'0'))) as receiptNumber,
                            COALESCE(tr2.pickup_location, '') as weredaName,
                            COALESCE(tr2.mahberat_user_name, tr2.mahberat_name, '') as mahberatName,
                            COALESCE(tr2.driver_name, '') as driverName,
                            COALESCE(tr2.vehicle_plate, '') as vehicleName,
                            COALESCE(tr2.actual_kilogram, 0) as kilogram,
                            0 as rate,
                            COALESCE(tr2.transport_cost, 0) as total,
                            DATE_FORMAT(COALESCE(tr2.receipt_submitted_at, tr2.requested_date, tr2.created_at), '%Y-%m-%d') as date,
                            TIME_FORMAT(COALESCE(tr2.receipt_submitted_at, tr2.requested_date, tr2.created_at), '%H:%i:%s') as time,
                            tr2.status,
                            COALESCE(tr2.mahberat_verification_notes, '') as notes,
                            COALESCE(tr2.receipt_photo_url, '') as imageUrl,
                            COALESCE(tr2.receipt_submitted_at, tr2.requested_date, tr2.created_at) as registered_at,
                            'Transport' as receiptType
                        FROM transport_requests tr2
                        WHERE (tr2.driver_user_id = @UserId 
                            OR tr2.driver_id = @UserId
                            OR (tr2.driver_name = (SELECT name FROM users WHERE id = @UserId LIMIT 1) AND tr2.driver_name != ''))
                          AND tr2.id NOT IN (SELECT COALESCE(transport_request_id, 0) FROM staff_receipts WHERE transport_request_id IS NOT NULL)
                          AND tr2.id NOT IN (SELECT COALESCE(transport_request_id, 0) FROM outsource_receipts WHERE transport_request_id IS NOT NULL)
                          AND tr2.status IN ('ReceiptSubmitted', 'MahberatVerified', 'ReceiptVerified', 'StaffApproved', 'Approved', 'Billed', 'Paid', 'Closed')
                    ) as combined
                    ORDER BY registered_at DESC",
                    new { UserId = userId });
                return Ok(history);
            }
            catch (Exception)
            {
                // Resilient fallback: return empty list or partial list without throwing 500
                return Ok(new List<object>());
            }
        }

        [HttpGet("history-filtered")]
        public async Task<IActionResult> GetHistoryFiltered(
            [FromQuery] int userId,
            [FromQuery] string? status,
            [FromQuery] string? type,
            [FromQuery] string? startDate,
            [FromQuery] string? endDate,
            [FromQuery] string sortBy = "date_desc")
        {
            var res = await GetHistory(userId);
            if (res is OkObjectResult ok && ok.Value is IEnumerable<dynamic> list)
            {
                var filtered = list.AsEnumerable();
                if (!string.IsNullOrEmpty(status) && !string.Equals(status, "All", StringComparison.OrdinalIgnoreCase))
                {
                    filtered = filtered.Where(x => string.Equals((string)x.status, status, StringComparison.OrdinalIgnoreCase));
                }
                if (!string.IsNullOrEmpty(type) && !string.Equals(type, "All", StringComparison.OrdinalIgnoreCase))
                {
                    filtered = filtered.Where(x => string.Equals((string)x.receiptType, type, StringComparison.OrdinalIgnoreCase));
                }
                if (!string.IsNullOrEmpty(startDate) && DateTime.TryParse(startDate, out var sDate))
                {
                    filtered = filtered.Where(x => DateTime.TryParse((string)x.date, out var d) && d.Date >= sDate.Date);
                }
                if (!string.IsNullOrEmpty(endDate) && DateTime.TryParse(endDate, out var eDate))
                {
                    filtered = filtered.Where(x => DateTime.TryParse((string)x.date, out var d) && d.Date <= eDate.Date);
                }

                switch (sortBy)
                {
                    case "date_asc":
                        filtered = filtered.OrderBy(x => (string)x.date);
                        break;
                    case "kg_desc":
                        filtered = filtered.OrderByDescending(x => (decimal)x.kilogram);
                        break;
                    case "kg_asc":
                        filtered = filtered.OrderBy(x => (decimal)x.kilogram);
                        break;
                    case "money_desc":
                        filtered = filtered.OrderByDescending(x => (decimal)x.total);
                        break;
                    case "money_asc":
                        filtered = filtered.OrderBy(x => (decimal)x.total);
                        break;
                    default:
                        filtered = filtered.OrderByDescending(x => (string)x.date);
                        break;
                }

                return Ok(filtered.ToList());
            }

            return Ok(new List<object>());
        }

        [HttpGet("pending")]
        public async Task<IActionResult> GetPendingSubmissions()
        {
            using var connection = CreateConnection();
            var pending = await connection.QueryAsync(
                @"SELECT * FROM (
                    SELECT 
                        id, 
                        'Mahberat' as receiptType,
                        wereda_name as weredaName, 
                        mahberat_name as mahberatName, 
                        driver_name as driverName,
                        plate_number as vehicleName,
                        kilogram, 
                        price as total, 
                        DATE_FORMAT(receipt_date, '%Y-%m-%d') as date, 
                        TIME_FORMAT(receipt_time, '%H:%i:%s') as time, 
                        status,
                        notes,
                        image_url as imageUrl,
                        registered_at
                    FROM staff_receipts 
                    WHERE status = 'Pending' 
                    
                    UNION ALL
                    
                    SELECT 
                        id, 
                        'Outsource' as receiptType,
                        wereda_name as weredaName, 
                        company_name as mahberatName, 
                        driver_name as driverName,
                        plate_number as vehicleName,
                        kilogram, 
                        price as total, 
                        DATE_FORMAT(receipt_date, '%Y-%m-%d') as date, 
                        TIME_FORMAT(receipt_time, '%H:%i:%s') as time, 
                        status,
                        notes,
                        image_url as imageUrl,
                        registered_at
                    FROM outsource_receipts 
                    WHERE status = 'Pending' 
                ) as combined
                ORDER BY registered_at DESC");
            return Ok(pending);
        }

        [HttpPost("submissions/{id}/status")]
        public async Task<IActionResult> UpdateSubmissionStatus(int id, [FromBody] StatusUpdateRequest request)
        {
            using var connection = CreateConnection();
            var table = request.ReceiptType == "Outsource" ? "outsource_receipts" : "staff_receipts";
            var result = await connection.ExecuteAsync(
                $"UPDATE {table} SET status = @Status WHERE id = @Id",
                new { Status = request.Status, Id = id });

            if (result > 0)
                return Ok(new { success = true });
            return BadRequest(new { message = "Update failed or record not found" });
        }

        [HttpPost("upload-image")]
        [Consumes("multipart/form-data")]
        public async Task<IActionResult> UploadImage([FromForm] IFormFile file)
        {
            if (file == null || file.Length == 0)
                return BadRequest(new { message = "No file provided" });

            var webRoot = string.IsNullOrWhiteSpace(_env.WebRootPath)
                ? Path.Combine(Directory.GetCurrentDirectory(), "wwwroot")
                : _env.WebRootPath;
            var uploadsFolder = Path.Combine(webRoot, "uploads");
            if (!Directory.Exists(uploadsFolder))
                Directory.CreateDirectory(uploadsFolder);

            var ext = Path.GetExtension(file.FileName);
            if (string.IsNullOrWhiteSpace(ext))
            {
                ext = (file.ContentType ?? "").ToLowerInvariant() switch
                {
                    "image/png" => ".png",
                    "image/webp" => ".webp",
                    "image/gif" => ".gif",
                    _ => ".jpg"
                };
            }
            var uniqueFileName = $"{Guid.NewGuid()}{ext.ToLowerInvariant()}";
            var filePath = Path.Combine(uploadsFolder, uniqueFileName);

            using (var stream = new FileStream(filePath, FileMode.Create))
            {
                await file.CopyToAsync(stream);
            }

            var imageUrl = $"/uploads/{uniqueFileName}";
            return Ok(new { url = imageUrl });
        }

        [HttpGet("notifications/{userId}")]
        public async Task<IActionResult> GetNotifications(int userId)
        {
            // Returns transport notifications for the user
            using var connection = CreateConnection();
            try
            {
                await connection.ExecuteAsync(@"
                    UPDATE transport_notifications tn
                    INNER JOIN transport_requests tr
                        ON tr.id = tn.transport_request_id
                        OR (tn.request_number IS NOT NULL AND tn.request_number <> '' AND tr.request_number = tn.request_number)
                    SET tn.is_read = 1
                    WHERE tn.recipient_user_id = @UserId
                      AND tn.is_read = 0
                      AND (tn.notification_type IN ('Action', 'job_assigned', 'PickupApproved') OR tn.title LIKE '%Job Assigned%')
                      AND tr.status IN ('ReceiptSubmitted', 'MahberatVerified', 'ReceiptVerified', 'StaffApproved', 'Approved', 'Billed', 'Paid', 'AgencyFinalPayment', 'Closed', 'Completed', 'DriverRejected', 'DispatcherRejected', 'Cancelled', 'Rejected')",
                    new { UserId = userId });

                var notifs = await connection.QueryAsync(
                    @"SELECT id, transport_request_id, request_number, title, body, notification_type, is_read, created_at
                      FROM transport_notifications WHERE recipient_user_id = @UserId
                      ORDER BY created_at DESC",
                    new { UserId = userId });
                return Ok(notifs);
            }
            catch
            {
                return Ok(new List<object>());
            }
        }

        [HttpPost("notifications/{id}/read")]
        public async Task<IActionResult> MarkNotificationRead(int id)
        {
            using var connection = CreateConnection();
            try
            {
                await connection.ExecuteAsync(
                    "UPDATE transport_notifications SET is_read = 1 WHERE id = @Id", new { Id = id });
            }
            catch { }
            return Ok(new { success = true });
        }

        [HttpPost("notifications/read-all/{userId}")]
        public async Task<IActionResult> MarkAllNotificationsRead(int userId)
        {
            using var connection = CreateConnection();
            try
            {
                var count = await connection.ExecuteAsync(
                    "UPDATE transport_notifications SET is_read = 1 WHERE recipient_user_id = @UserId AND is_read = 0",
                    new { UserId = userId });
                return Ok(new { success = true, updated = count });
            }
            catch (Exception ex)
            {
                return Ok(new { success = false, message = ex.Message });
            }
        }

        // ÔöÇÔöÇÔöÇÔöÇÔöÇÔöÇÔöÇÔöÇÔöÇÔöÇÔöÇÔöÇÔöÇÔöÇÔöÇÔöÇÔöÇÔöÇÔöÇÔöÇÔöÇÔöÇÔöÇÔöÇÔöÇÔöÇÔöÇÔöÇÔöÇÔöÇÔöÇÔöÇÔöÇÔöÇÔöÇÔöÇÔöÇÔöÇÔöÇÔöÇÔöÇÔöÇÔöÇÔöÇÔöÇÔöÇÔöÇÔöÇÔöÇÔöÇÔöÇÔöÇÔöÇÔöÇÔöÇÔöÇÔöÇÔöÇÔöÇÔöÇÔöÇÔöÇÔöÇÔöÇÔöÇÔöÇÔöÇÔöÇÔöÇ
        // GET /api/mobile/notifications/stream/{userId:int}
        // Real-time Server-Sent Events (SSE) stream for mobile driver app
        // ÔöÇÔöÇÔöÇÔöÇÔöÇÔöÇÔöÇÔöÇÔöÇÔöÇÔöÇÔöÇÔöÇÔöÇÔöÇÔöÇÔöÇÔöÇÔöÇÔöÇÔöÇÔöÇÔöÇÔöÇÔöÇÔöÇÔöÇÔöÇÔöÇÔöÇÔöÇÔöÇÔöÇÔöÇÔöÇÔöÇÔöÇÔöÇÔöÇÔöÇÔöÇÔöÇÔöÇÔöÇÔöÇÔöÇÔöÇÔöÇÔöÇÔöÇÔöÇÔöÇÔöÇÔöÇÔöÇÔöÇÔöÇÔöÇÔöÇÔöÇÔöÇÔöÇÔöÇÔöÇÔöÇÔöÇÔöÇÔöÇÔöÇ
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
                        // Heartbeat / ping
                        await Response.WriteAsync($": ping\n\n", cancellationToken);
                        await Response.Body.FlushAsync(cancellationToken);
                    }
                }
            }
            catch (OperationCanceledException) { }
            catch (Exception) { }
        }

        // ÔöÇÔöÇÔöÇÔöÇÔöÇÔöÇÔöÇÔöÇÔöÇÔöÇÔöÇÔöÇÔöÇÔöÇÔöÇÔöÇÔöÇÔöÇÔöÇÔöÇÔöÇÔöÇÔöÇÔöÇÔöÇÔöÇÔöÇÔöÇÔöÇÔöÇÔöÇÔöÇÔöÇÔöÇÔöÇÔöÇÔöÇÔöÇÔöÇÔöÇÔöÇÔöÇÔöÇÔöÇÔöÇÔöÇÔöÇÔöÇÔöÇÔöÇÔöÇÔöÇÔöÇÔöÇÔöÇÔöÇÔöÇÔöÇÔöÇÔöÇÔöÇÔöÇÔöÇÔöÇÔöÇÔöÇÔöÇÔöÇÔöÇ
        // GET /api/mobile/notifications/{userId:int}/recent?afterId=X
        // Fast incremental check
        // ÔöÇÔöÇÔöÇÔöÇÔöÇÔöÇÔöÇÔöÇÔöÇÔöÇÔöÇÔöÇÔöÇÔöÇÔöÇÔöÇÔöÇÔöÇÔöÇÔöÇÔöÇÔöÇÔöÇÔöÇÔöÇÔöÇÔöÇÔöÇÔöÇÔöÇÔöÇÔöÇÔöÇÔöÇÔöÇÔöÇÔöÇÔöÇÔöÇÔöÇÔöÇÔöÇÔöÇÔöÇÔöÇÔöÇÔöÇÔöÇÔöÇÔöÇÔöÇÔöÇÔöÇÔöÇÔöÇÔöÇÔöÇÔöÇÔöÇÔöÇÔöÇÔöÇÔöÇÔöÇÔöÇÔöÇÔöÇÔöÇÔöÇ
        [HttpGet("notifications/{userId:int}/recent")]
        public async Task<IActionResult> GetRecentNotifications(int userId, [FromQuery] int afterId = 0)
        {
            using var connection = CreateConnection();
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

                var notifs = await connection.QueryAsync<dynamic>(query, new { UserId = userId, AfterId = afterId });
                return Ok(notifs);
            }
            catch (Exception ex)
            {
                return Ok(new List<object>());
            }
        }

        [HttpGet("reports/{userId}")]
        public async Task<IActionResult> GetReportData(int userId, [FromQuery] string? startDate, [FromQuery] string? endDate)
        {
            using var connection = CreateConnection();
            var start = startDate ?? DateTime.Now.AddMonths(-6).ToString("yyyy-MM-dd");
            var end   = endDate   ?? DateTime.Now.ToString("yyyy-MM-dd");

            try
            {
                var history = await connection.QueryAsync(
                    @"SELECT * FROM (
                        SELECT 
                            sr.kilogram, 
                            COALESCE(NULLIF(sr.total_price, 0), ROUND(COALESCE(sr.kilogram, 0) * COALESCE(sr.price, 0), 2)) as total, 
                            DATE_FORMAT(sr.receipt_date, '%Y-%m-%d') as date, 
                            sr.status,
                            COALESCE(NULLIF(sr.receipt_type, ''), 'Mahberat') as receiptType
                        FROM staff_receipts sr
                        LEFT JOIN transport_requests tr ON tr.id = sr.transport_request_id
                        WHERE (sr.driver_id = @UserId 
                           OR tr.driver_user_id = @UserId
                           OR tr.driver_id = @UserId
                           OR (sr.driver_name = (SELECT name FROM users WHERE id = @UserId LIMIT 1) AND sr.driver_name != ''))
                          AND sr.receipt_date BETWEEN @Start AND @End
                        
                        UNION ALL
                        
                        SELECT 
                            os.kilogram, 
                            ROUND(COALESCE(os.kilogram, 0) * COALESCE(os.price, 0), 2) as total, 
                            DATE_FORMAT(os.receipt_date, '%Y-%m-%d') as date, 
                            os.status,
                            'Outsource' as receiptType
                        FROM outsource_receipts os
                        WHERE (os.driver_id = @UserId 
                           OR (os.driver_name = (SELECT name FROM users WHERE id = @UserId LIMIT 1) AND os.driver_name != ''))
                          AND os.receipt_date BETWEEN @Start AND @End
                        
                        UNION ALL
                        
                        SELECT 
                            pr.kilogram, 
                            COALESCE(NULLIF(pr.total_amount, 0), ROUND(COALESCE(pr.kilogram, 0) * COALESCE(pr.price, 0), 2)) as total, 
                            DATE_FORMAT(pr.receipt_date, '%Y-%m-%d') as date, 
                            pr.status,
                            'Private' as receiptType
                        FROM private_company_receipts pr
                        WHERE (pr.driver_id = @UserId 
                           OR (pr.driver_name = (SELECT name FROM users WHERE id = @UserId LIMIT 1) AND pr.driver_name != ''))
                          AND pr.receipt_date BETWEEN @Start AND @End

                        UNION ALL

                        SELECT 
                            COALESCE(tr2.actual_kilogram, 0) as kilogram,
                            COALESCE(tr2.transport_cost, 0) as total,
                            DATE_FORMAT(COALESCE(tr2.receipt_submitted_at, tr2.requested_date, tr2.created_at), '%Y-%m-%d') as date,
                            tr2.status,
                            'Transport' as receiptType
                        FROM transport_requests tr2
                        WHERE (tr2.driver_user_id = @UserId 
                            OR tr2.driver_id = @UserId
                            OR (tr2.driver_name = (SELECT name FROM users WHERE id = @UserId LIMIT 1) AND tr2.driver_name != ''))
                          AND tr2.id NOT IN (SELECT COALESCE(transport_request_id, 0) FROM staff_receipts WHERE transport_request_id IS NOT NULL)
                          AND tr2.id NOT IN (SELECT COALESCE(transport_request_id, 0) FROM outsource_receipts WHERE transport_request_id IS NOT NULL)
                          AND tr2.status IN ('ReceiptSubmitted', 'MahberatVerified', 'ReceiptVerified', 'StaffApproved', 'Approved', 'Billed', 'Paid', 'Closed')
                          AND DATE(COALESCE(tr2.receipt_submitted_at, tr2.requested_date, tr2.created_at)) BETWEEN @Start AND @End
                    ) as combined
                    ORDER BY date ASC",
                    new { UserId = userId, Start = start, End = end });

                return Ok(new { data = history, startDate = start, endDate = end });
            }
            catch (Exception)
            {
                return Ok(new { data = new List<object>(), startDate = start, endDate = end });
            }
        }

        // ÔöÇÔöÇ Private Company Rep: get their company info ÔöÇÔöÇÔöÇÔöÇÔöÇÔöÇÔöÇÔöÇÔöÇÔöÇÔöÇÔöÇÔöÇÔöÇ
        [HttpGet("private-company/{userId}")]
        public async Task<IActionResult> GetPrivateCompanyInfo(int userId)
        {
            using var connection = CreateConnection();

            var userInfo = await connection.QueryFirstOrDefaultAsync<dynamic>(
                "SELECT id, name, email, role FROM users WHERE id = @Id",
                new { Id = userId });

            if (userInfo == null)
                return NotFound(new { message = "User not found." });

            dynamic? company = null;

            // 1. Match by rep_user_id
            company = await connection.QueryFirstOrDefaultAsync<dynamic>(
                @"SELECT p.id, p.company_name, p.phone, p.address,
                         COALESCE(p.services_offered, '') AS services_provided
                  FROM private_cleaning_companies p
                  WHERE p.rep_user_id = @Uid AND COALESCE(p.is_active, 1) = 1",
                new { Uid = userId });

            if (company != null)
            {
                return Ok(company);
            }

            // 2. Match by email
            company = await connection.QueryFirstOrDefaultAsync<dynamic>(
                @"SELECT p.id, p.company_name, p.phone, p.address,
                         COALESCE(p.services_offered, '') AS services_provided
                  FROM private_cleaning_companies p
                  WHERE p.email = @Email AND COALESCE(p.is_active, 1) = 1",
                new { Email = (string)userInfo.email });

            if (company != null)
            {
                try { await connection.ExecuteAsync(
                    "UPDATE private_cleaning_companies SET rep_user_id=@Uid WHERE id=@Id",
                    new { Uid = userId, Id = (int)company.id }); }
                catch { }
                return Ok(company);
            }

            // 3. Match by contact_person name
            company = await connection.QueryFirstOrDefaultAsync<dynamic>(
                @"SELECT p.id, p.company_name, p.phone, p.address,
                         COALESCE(p.services_offered, '') AS services_provided
                  FROM private_cleaning_companies p
                  WHERE p.contact_person = @Name AND COALESCE(p.is_active, 1) = 1",
                new { Name = (string)userInfo.name });

            if (company != null)
            {
                try { await connection.ExecuteAsync(
                    "UPDATE private_cleaning_companies SET rep_user_id=@Uid WHERE id=@Id",
                    new { Uid = userId, Id = (int)company.id }); }
                catch { }
                return Ok(company);
            }

            // 4. Auto-create a placeholder company linked to this user
            try
            {
                await connection.ExecuteAsync(
                    @"INSERT INTO private_cleaning_companies
                        (company_name, contact_person, phone, email,
                         license_number, address, services_offered,
                         status, is_active, rep_user_id, created_at, updated_at)
                      VALUES
                        (@cn, @cp, @ph, @em, '', '', '',
                         'Active', 1, @uid, NOW(), NOW())",
                    new {
                        cn  = (string)userInfo.name + "'s Company",
                        cp  = (string)userInfo.name,
                        ph  = "",
                        em  = (string)userInfo.email,
                        uid = userId
                    });

                var newId = await connection.QueryFirstAsync<long>("SELECT LAST_INSERT_ID()");

                company = await connection.QueryFirstOrDefaultAsync<dynamic>(
                    @"SELECT p.id, p.company_name, p.phone, p.address,
                             COALESCE(p.services_offered, '') AS services_provided
                      FROM private_cleaning_companies p WHERE p.id = @Id",
                    new { Id = newId });

                return Ok(company);
            }
            catch (Exception ex)
            {
                return StatusCode(500, new {
                    message = $"Could not auto-create company. Error: {ex.Message}. " +
                              $"Ask admin to link your account (User ID: {userId}) to a company at Private Cleaning Companies page."
                });
            }
        }

        // ÔöÇÔöÇ Private Company Rep: submit receipt ÔöÇÔöÇÔöÇÔöÇÔöÇÔöÇÔöÇÔöÇÔöÇÔöÇÔöÇÔöÇÔöÇÔöÇÔöÇÔöÇÔöÇÔöÇÔöÇÔöÇÔöÇÔöÇ
        [HttpPost("submit-private-receipt")]
        public async Task<IActionResult> SubmitPrivateReceipt([FromBody] PrivateReceiptSubmission req)
        {
            using var connection = CreateConnection();

            // Resolve company info ÔÇö try by rep_user_id first, then by email match
            var company = await connection.QueryFirstOrDefaultAsync<dynamic>(
                @"SELECT p.id, p.company_name 
                  FROM private_cleaning_companies p
                  WHERE p.rep_user_id = @Uid AND COALESCE(p.is_active, 1) = 1",
                new { Uid = req.UserId });

            if (company == null)
            {
                company = await connection.QueryFirstOrDefaultAsync<dynamic>(
                    @"SELECT p.id, p.company_name
                      FROM private_cleaning_companies p
                      JOIN users u ON u.email = p.email
                      WHERE u.id = @Uid AND COALESCE(p.is_active, 1) = 1",
                    new { Uid = req.UserId });

                // Auto-fix rep_user_id so next call is fast
                if (company != null)
                {
                    try
                    {
                        await connection.ExecuteAsync(
                            "UPDATE private_cleaning_companies SET rep_user_id = @Uid WHERE id = @Id",
                            new { Uid = req.UserId, Id = (int)company.id });
                    }
                    catch { }
                }
            }

            var companyId   = (int?)company?.id   ?? 0;
            var companyName = (string?)company?.company_name ?? req.CompanyName ?? "";

            var weredaName = req.WeredaId > 0
                ? await connection.QueryFirstOrDefaultAsync<string>(
                    "SELECT name FROM weredas WHERE id = @Id", new { Id = req.WeredaId })
                : null;

            var vehiclePlate = req.VehicleId.HasValue
                ? await connection.QueryFirstOrDefaultAsync<string>(
                    "SELECT plate_number FROM vehicles WHERE id = @Id", new { Id = req.VehicleId })
                : null;

            var repName = await connection.QueryFirstOrDefaultAsync<string>(
                "SELECT name FROM users WHERE id = @Id", new { Id = req.UserId }) ?? "";

            TimeSpan receiptTime = TimeSpan.TryParse(req.Time, out var t) ? t : TimeSpan.Zero;
            DateTime receiptDate = DateTime.TryParse(req.Date, out var d) ? d : DateTime.Today;
            decimal  total       = req.Kilogram * req.Price;
            var      receiptNum  = !string.IsNullOrWhiteSpace(req.ReceiptNumber)
                ? req.ReceiptNumber.Trim().ToUpper()
                : $"PRV-{DateTime.Now:yyyyMMdd}-{Guid.NewGuid().ToString()[..4].ToUpper()}";

            await connection.ExecuteAsync(
                @"INSERT INTO private_company_receipts
                    (receipt_number, company_id, company_name, wereda_id, wereda_name,
                     vehicle_id, plate_number, driver_id, driver_name,
                     receipt_time, receipt_date, kilogram, price, total_amount,
                     notes, registered_by, status, registered_at)
                  VALUES
                    (@ReceiptNum, @CompanyId, @CompanyName, @WeredaId, @WeredaName,
                     @VehicleId, @PlateNumber, @DriverId, @DriverName,
                     @ReceiptTime, @ReceiptDate, @Kilogram, @Price, @Total,
                     @Notes, @RegisteredBy, 'Pending', NOW())",
                new {
                    ReceiptNum   = receiptNum,
                    CompanyId    = companyId,
                    CompanyName  = companyName,
                    WeredaId     = req.WeredaId,
                    WeredaName   = weredaName ?? "",
                    VehicleId    = req.VehicleId,
                    PlateNumber  = vehiclePlate ?? "",
                    DriverId     = req.UserId,
                    DriverName   = repName,
                    ReceiptTime  = receiptTime,
                    ReceiptDate  = receiptDate,
                    Kilogram     = req.Kilogram,
                    Price        = req.Price,
                    Total        = total,
                    Notes        = req.Notes ?? "",
                    RegisteredBy = repName
                });

            return Ok(new { success = true, message = "Receipt submitted successfully.", total, receiptNumber = receiptNum });
        }

        // ÔöÇÔöÇ Private Company Rep: get their receipt history ÔöÇÔöÇÔöÇÔöÇÔöÇÔöÇÔöÇÔöÇÔöÇÔöÇÔöÇÔöÇ
        [HttpGet("private-receipts/{userId}")]
        public async Task<IActionResult> GetPrivateReceipts(int userId)
        {
            using var connection = CreateConnection();
            var receipts = await connection.QueryAsync<dynamic>(
                @"SELECT id, 
                         COALESCE(receipt_number, CONCAT('PRV-', LPAD(id,4,'0'))) AS receipt_number,
                         company_name, wereda_name, plate_number, driver_name,
                         DATE_FORMAT(receipt_date, '%Y-%m-%d') AS receipt_date,
                         TIME_FORMAT(receipt_time, '%H:%i:%s')    AS receipt_time,
                         kilogram, price, total_amount, status, registered_at
                  FROM private_company_receipts
                  WHERE driver_id = @UserId
                  ORDER BY registered_at DESC",
                new { UserId = userId });
            return Ok(receipts);
        }

        // ── Outsource Company Rep: resolve company helper & endpoints ────────
        private async Task<dynamic?> ResolveOutsourceCompanyAsync(IDbConnection db, int userId)
        {
            var userInfo = await db.QueryFirstOrDefaultAsync<dynamic>(
                "SELECT id, name, email, role, outsource_company_id FROM users WHERE id = @Id LIMIT 1",
                new { Id = userId });
            if (userInfo == null) return null;

            int? uCid = userInfo.outsource_company_id != null ? Convert.ToInt32(userInfo.outsource_company_id) : (int?)null;
            if (uCid.HasValue && uCid.Value > 0)
            {
                var c = await db.QueryFirstOrDefaultAsync<dynamic>(
                    @"SELECT id, company_name, COALESCE(phone,'') AS phone,
                             COALESCE(email,'') AS email, COALESCE(contact_person,'') AS contact_person,
                             COALESCE(services_provided,'') AS services_provided, COALESCE(status,'Active') AS status
                      FROM outsource_companies WHERE id = @Id LIMIT 1",
                    new { Id = uCid.Value });
                if (c != null) return c;
            }

            var byUser = await db.QueryFirstOrDefaultAsync<dynamic>(
                @"SELECT id, company_name, COALESCE(phone,'') AS phone,
                         COALESCE(email,'') AS email, COALESCE(contact_person,'') AS contact_person,
                         COALESCE(services_provided,'') AS services_provided, COALESCE(status,'Active') AS status
                  FROM outsource_companies
                  WHERE user_id = @Uid
                     OR (@Email != '' AND LOWER(TRIM(email)) = LOWER(TRIM(@Email)))
                     OR (@Name != '' AND (LOWER(TRIM(contact_person)) = LOWER(TRIM(@Name)) OR LOWER(TRIM(company_name)) = LOWER(TRIM(@Name))))
                  ORDER BY id ASC LIMIT 1",
                new
                {
                    Uid = userId,
                    Email = Convert.ToString(userInfo.email) ?? "",
                    Name = Convert.ToString(userInfo.name) ?? ""
                });
            if (byUser != null) return byUser;

            // If manager/superadmin is previewing/testing, pick first active company
            string role = RoleHelper.NormalizeRole(Convert.ToString(userInfo.role) ?? "");
            if (role is "manager" or "superadmin" or "devadmin" or "citymanager")
            {
                return await db.QueryFirstOrDefaultAsync<dynamic>(
                    @"SELECT id, company_name, COALESCE(phone,'') AS phone,
                             COALESCE(email,'') AS email, COALESCE(contact_person,'') AS contact_person,
                             COALESCE(services_provided,'') AS services_provided, COALESCE(status,'Active') AS status
                      FROM outsource_companies WHERE COALESCE(status,'Active') = 'Active' ORDER BY id ASC LIMIT 1");
            }
            return null;
        }

        [HttpGet("outsource-company/{userId}")]
        public async Task<IActionResult> GetOutsourceCompanyInfo(int userId)
        {
            using var connection = CreateConnection();
            var company = await ResolveOutsourceCompanyAsync(connection, userId);
            if (company != null) return Ok(company);

            return NotFound(new { message = "Outsource company profile not linked for this user." });
        }

        [HttpGet("outsource-receipts/{userId}")]
        public async Task<IActionResult> GetOutsourceReceipts(int userId)
        {
            using var connection = CreateConnection();
            var company = await ResolveOutsourceCompanyAsync(connection, userId);
            int cid = company != null ? Convert.ToInt32(company.id) : 0;
            string cname = company != null ? (Convert.ToString(company.company_name) ?? "") : "";

            var sysSettings = await Services.SystemSettingsHelper.GetSubmissionAndLandfillSettingsAsync(connection);

            var receipts = await connection.QueryAsync<dynamic>(
                @"SELECT os.id,
                         COALESCE(NULLIF(TRIM(os.receipt_number), ''), CONCAT('OS-', LPAD(os.id,4,'0'))) AS receipt_number,
                         COALESCE(os.company_name, @Cname) AS company_name,
                         COALESCE(os.wereda_name, '') AS wereda_name,
                         COALESCE(os.plate_number, '') AS plate_number,
                         COALESCE(os.driver_name, '') AS driver_name,
                         DATE_FORMAT(os.receipt_date, '%Y-%m-%d') AS receipt_date,
                         TIME_FORMAT(os.receipt_time, '%H:%i:%s') AS receipt_time,
                         COALESCE(os.kilogram, 0) AS kilogram,
                         COALESCE(os.price, 0) AS price,
                         ROUND(COALESCE(os.kilogram, 0) * COALESCE(NULLIF(os.price, 0), 2.018), 2) AS total_amount,
                         ROUND(COALESCE(os.kilogram, 0) * @LandfillRate, 2) AS landfill_fee,
                         COALESCE(NULLIF(os.status, ''), 'Pending') AS status,
                         COALESCE(os.notes, '') AS notes,
                         COALESCE(os.image_url, '') AS image_url,
                         COALESCE(os.mahberat_approved, 0) AS mahberat_approved,
                         COALESCE(os.mahberat_approved_by, '') AS mahberat_approved_by,
                         DATE_FORMAT(os.mahberat_approved_at, '%Y-%m-%d %H:%i') AS mahberat_approved_at,
                         COALESCE(os.mahberat_notes, '') AS mahberat_notes,
                         COALESCE(os.approved_by, '') AS approved_by,
                         DATE_FORMAT(os.approved_at, '%Y-%m-%d %H:%i') AS approved_at,
                         os.registered_at
                  FROM outsource_receipts os
                  WHERE (@Cid > 0 AND (os.company_id = @Cid OR LOWER(TRIM(COALESCE(os.company_name, ''))) = LOWER(TRIM(@Cname))))
                     OR os.driver_id = @UserId
                     OR os.driver_id IN (SELECT id FROM users WHERE outsource_company_id = @Cid AND @Cid > 0)
                  ORDER BY os.receipt_date DESC, os.id DESC",
                new { UserId = userId, Cid = cid, Cname = cname, LandfillRate = sysSettings.LandfillFeePerKg });
            return Ok(receipts);
        }

        [HttpGet("outsource-dashboard/{userId:int}")]
        public async Task<IActionResult> GetOutsourceDashboard(int userId)
        {
            using var db = CreateConnection();
            try
            {
                var company = await ResolveOutsourceCompanyAsync(db, userId);
                int cid = company != null ? Convert.ToInt32(company.id) : 0;
                string cname = company != null ? (Convert.ToString(company.company_name) ?? "") : "";

                decimal rate = 2.018m;
                var rateRaw = await db.QueryFirstOrDefaultAsync<string>(
                    "SELECT setting_value FROM system_settings WHERE setting_key IN ('DefaultPricePerKg','price_per_kg') ORDER BY FIELD(setting_key,'DefaultPricePerKg','price_per_kg') LIMIT 1");
                if (decimal.TryParse(rateRaw, System.Globalization.NumberStyles.Any, System.Globalization.CultureInfo.InvariantCulture, out var pr) && pr > 0)
                    rate = pr;

                var receipts = (await db.QueryAsync<OutsourceDashReceiptRow>(
                    @"SELECT os.id AS Id,
                             COALESCE(NULLIF(TRIM(os.receipt_number), ''), CONCAT('OS-', LPAD(os.id,4,'0'))) AS ReceiptNumber,
                             COALESCE(os.wereda_name, '') AS WeredaName,
                             COALESCE(NULLIF(TRIM(os.company_name), ''), @Cname) AS CompanyName,
                             COALESCE(os.driver_name, '') AS DriverName,
                             COALESCE(os.plate_number, '') AS PlateNumber,
                             COALESCE(os.kilogram, 0) AS Kilogram,
                             CASE WHEN COALESCE(os.price, 0) > 0 THEN os.price ELSE @Rate END AS Price,
                             ROUND(COALESCE(os.kilogram, 0) * CASE WHEN COALESCE(os.price, 0) > 0 THEN os.price ELSE @Rate END, 2) AS Total,
                             COALESCE(DATE_FORMAT(os.receipt_date, '%Y-%m-%d'), '') AS Date,
                             COALESCE(TIME_FORMAT(os.receipt_time, '%H:%i'), '') AS Time,
                             COALESCE(NULLIF(os.status, ''), 'Pending') AS Status,
                             COALESCE(os.notes, '') AS Notes,
                             COALESCE(os.image_url, '') AS ImageUrl,
                             CAST(COALESCE(os.mahberat_approved, 0) AS SIGNED) AS MahberatApproved,
                             COALESCE(os.mahberat_approved_by, '') AS MahberatApprovedBy,
                             COALESCE(DATE_FORMAT(os.mahberat_approved_at, '%Y-%m-%d %H:%i'), '') AS MahberatApprovedAt,
                             COALESCE(os.mahberat_notes, '') AS MahberatNotes,
                             COALESCE(os.approved_by, '') AS ApprovedBy,
                             COALESCE(DATE_FORMAT(os.approved_at, '%Y-%m-%d %H:%i'), '') AS ApprovedAt,
                             COALESCE(os.rejected_by, '') AS RejectedBy,
                             COALESCE(os.reject_notes, '') AS RejectNotes,
                             COALESCE(DATE_FORMAT(os.registered_at, '%Y-%m-%d %H:%i'), '') AS RegisteredAt
                      FROM outsource_receipts os
                      WHERE (@Cid > 0 AND (os.company_id = @Cid OR LOWER(TRIM(COALESCE(os.company_name, ''))) = LOWER(TRIM(@Cname))))
                         OR os.driver_id = @Uid
                         OR os.driver_id IN (SELECT id FROM users WHERE outsource_company_id = @Cid AND @Cid > 0)
                      ORDER BY os.receipt_date DESC, os.id DESC LIMIT 250",
                    new { Uid = userId, Cid = cid, Cname = cname, Rate = rate })).ToList();

                int driverCount = cid > 0
                    ? await db.QueryFirstOrDefaultAsync<int>(
                        @"SELECT COUNT(*) FROM users
                          WHERE (outsource_company_id = @Cid
                                 OR (@Cname != '' AND outsource_company_id IN (SELECT id FROM outsource_companies WHERE LOWER(TRIM(company_name)) = LOWER(TRIM(@Cname)))))
                            AND is_active = TRUE
                            AND LOWER(TRIM(role)) IN ('outsource_driver','outsource driver','outsourcedriver')",
                        new { Cid = cid, Cname = cname })
                    : 0;

                var trips = cid > 0
                    ? (await db.QueryAsync<dynamic>(@"
                        SELECT tr.id,
                               COALESCE(tr.request_number, CONCAT('TR-', tr.id)) AS requestNumber,
                               COALESCE(tr.driver_name, '') AS driverName,
                               COALESCE(tr.vehicle_plate, '') AS vehiclePlate,
                               COALESCE(tr.pickup_location, '') AS pickupLocation,
                               COALESCE(tr.destination, '') AS destination,
                               COALESCE(tr.status, '') AS status,
                               COALESCE(tr.actual_kilogram, 0) AS actualKilogram,
                               COALESCE(tr.transport_cost, 0) AS transportCost,
                               COALESCE(DATE_FORMAT(tr.requested_date, '%Y-%m-%d'), DATE_FORMAT(tr.created_at, '%Y-%m-%d')) AS requestedDate,
                               COALESCE(tr.requested_time, DATE_FORMAT(tr.created_at, '%H:%i')) AS requestedTime,
                               COALESCE(tr.receipt_number, '') AS receiptNumber
                        FROM transport_requests tr
                        WHERE tr.driver_user_id IN (
                            SELECT id FROM users
                            WHERE (outsource_company_id = @Cid
                                   OR (@Cname != '' AND outsource_company_id IN (SELECT id FROM outsource_companies WHERE LOWER(TRIM(company_name)) = LOWER(TRIM(@Cname)))))
                              AND LOWER(TRIM(role)) IN ('outsource_driver','outsource driver','outsourcedriver')
                        )
                           OR tr.driver_name IN (
                            SELECT name FROM users
                            WHERE (outsource_company_id = @Cid
                                   OR (@Cname != '' AND outsource_company_id IN (SELECT id FROM outsource_companies WHERE LOWER(TRIM(company_name)) = LOWER(TRIM(@Cname)))))
                              AND LOWER(TRIM(role)) IN ('outsource_driver','outsource driver','outsourcedriver')
                        )
                        ORDER BY tr.created_at DESC
                        LIMIT 150", new { Cid = cid, Cname = cname })).ToList()
                    : new List<dynamic>();

                int unreadNotifs = await db.QueryFirstOrDefaultAsync<int>(
                    "SELECT COUNT(*) FROM transport_notifications WHERE recipient_user_id = @Uid AND is_read = 0",
                    new { Uid = userId });

                var valid = receipts.Where(r =>
                    !r.Status.Equals("Rejected", StringComparison.OrdinalIgnoreCase) &&
                    !r.Status.Equals("MahberatRejected", StringComparison.OrdinalIgnoreCase)).ToList();

                var sysSettings = await Services.SystemSettingsHelper.GetSubmissionAndLandfillSettingsAsync(db);
                decimal totalKg = valid.Sum(r => r.Kilogram);
                decimal gross = Math.Round(totalKg * rate, 2);
                decimal landfill = Math.Round(totalKg * sysSettings.LandfillFeePerKg, 2);
                decimal landfillPenalty = Services.SystemSettingsHelper.ComputeLandfillPenalty(landfill, sysSettings);
                decimal net = Math.Round(gross - landfill - landfillPenalty, 2);

                int pendingCnt = receipts.Count(r => r.Status is "Pending" or "Registered");
                int mahVerifiedCnt = receipts.Count(r => r.MahberatApproved == 1 && r.Status is "Pending" or "Registered");
                int approvedCnt = receipts.Count(r => r.Status is "Approved" or "Billed" or "Paid" or "StaffApproved");
                int paidCnt = receipts.Count(r => r.Status == "Paid");
                int rejectedCnt = receipts.Count(r => r.Status is "Rejected" or "MahberatRejected");

                return Ok(new
                {
                    company = company ?? new { id = cid, company_name = cname, phone = "", services_provided = "", status = "Active" },
                    ratePerKg = rate,
                    stats = new
                    {
                        totalReceipts = receipts.Count,
                        pending = pendingCnt,
                        mahberatVerified = mahVerifiedCnt,
                        approved = approvedCnt,
                        paid = paidCnt,
                        rejected = rejectedCnt,
                        totalKg,
                        totalTons = Math.Round(totalKg / 1000m, 2),
                        grossEtb = gross,
                        landfillFee = landfill,
                        netPayable = net,
                        driverCount,
                        tripCount = trips.Count,
                        unreadNotifications = unreadNotifs
                    },
                    receipts,
                    trips
                });
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { message = ex.Message });
            }
        }

        [HttpGet("outsource-drivers-roster/{userId:int}")]
        public async Task<IActionResult> GetOutsourceDriversRoster(int userId)
        {
            using var db = CreateConnection();
            try
            {
                var company = await ResolveOutsourceCompanyAsync(db, userId);
                int cid = company != null ? Convert.ToInt32(company.id) : 0;
                string cname = company != null ? (Convert.ToString(company.company_name) ?? "") : "";
                if (cid <= 0) return Ok(new List<object>());

                var rows = await db.QueryAsync<dynamic>(@"
                    SELECT u.id, u.name, COALESCE(u.phone,'') AS phone, COALESCE(u.email,'') AS email,
                           u.role, u.is_active AS isActive,
                           COALESCE(v.id, 0) AS vehicleId,
                           COALESCE(v.plate_number, '') AS plateNumber,
                           COALESCE(v.vehicle_type, '') AS vehicleType,
                           (SELECT COUNT(*) FROM outsource_receipts r
                            WHERE (r.driver_id = u.id OR LOWER(TRIM(COALESCE(r.driver_name,''))) = LOWER(TRIM(u.name)))
                              AND (r.company_id = @Cid OR LOWER(TRIM(COALESCE(r.company_name,''))) = LOWER(TRIM(@Cname)))
                              AND (r.status IS NULL OR r.status NOT IN ('Rejected','MahberatRejected')))
                           + (SELECT COUNT(*) FROM transport_requests tr
                              WHERE tr.driver_user_id = u.id) AS totalTrips,
                           (SELECT COALESCE(SUM(r.kilogram), 0) FROM outsource_receipts r
                            WHERE (r.driver_id = u.id OR LOWER(TRIM(COALESCE(r.driver_name,''))) = LOWER(TRIM(u.name)))
                              AND (r.company_id = @Cid OR LOWER(TRIM(COALESCE(r.company_name,''))) = LOWER(TRIM(@Cname)))
                              AND (r.status IS NULL OR r.status NOT IN ('Rejected','MahberatRejected'))) AS totalKg
                    FROM users u
                    LEFT JOIN vehicles v ON (v.driver_user_id = u.id OR v.driver_id = u.id)
                    WHERE (u.outsource_company_id = @Cid
                           OR (@Cname != '' AND u.outsource_company_id IN (
                               SELECT id FROM outsource_companies WHERE LOWER(TRIM(company_name)) = LOWER(TRIM(@Cname))
                           )))
                      AND LOWER(TRIM(u.role)) IN ('outsource_driver', 'outsource driver', 'outsourcedriver')
                    ORDER BY u.name ASC", new { Cid = cid, Cname = cname });
                return Ok(rows);
            }
            catch
            {
                return Ok(new List<object>());
            }
        }

        // ÔöÇÔöÇ Outsource: list drivers assigned to a company ÔöÇÔöÇÔöÇÔöÇÔöÇÔöÇÔöÇÔöÇÔöÇÔöÇÔöÇÔöÇÔöÇÔöÇÔöÇÔöÇÔöÇÔöÇÔöÇÔöÇ
        /// <summary>
        /// Returns all users whose outsource_company_id matches the given company.
        /// Used by the mobile outsource rep to pick which driver to record the trip under.
        /// </summary>
        [HttpGet("outsource-drivers/{companyId}")]
        public async Task<IActionResult> GetOutsourceDrivers(int companyId)
        {
            using var connection = CreateConnection();
            try
            {
                var drivers = await connection.QueryAsync<dynamic>(
                    @"SELECT u.id, u.name, u.phone,
                             v.id          AS vehicle_id,
                             v.plate_number AS vehicle_name
                      FROM users u
                      LEFT JOIN vehicles v ON v.driver_user_id = u.id AND v.status IN ('Available','Assigned')
                      WHERE u.outsource_company_id = @CompanyId
                        AND u.is_active = TRUE
                        AND LOWER(TRIM(u.role)) NOT IN ('outsource', 'outsource_company', 'outsourcecompanyrep')
                      ORDER BY u.name ASC",
                    new { CompanyId = companyId });
                return Ok(drivers);
            }
            catch
            {
                return Ok(new List<object>());
            }
        }

        // ÔöÇÔöÇ Outsource: assign a driver (user) to a company ÔöÇÔöÇÔöÇÔöÇÔöÇÔöÇÔöÇÔöÇÔöÇÔöÇÔöÇÔöÇÔöÇÔöÇÔöÇÔöÇÔöÇÔöÇÔöÇ
        /// <summary>
        /// Sets users.outsource_company_id for the given user.
        /// Called by the SuperAdmin web page but also exposed to mobile for manager use.
        /// </summary>
        [HttpPost("outsource-assign-driver")]
        public async Task<IActionResult> AssignOutsourceDriver([FromBody] OutsourceDriverAssignRequest req)
        {
            if (req.UserId <= 0 || req.CompanyId <= 0)
                return BadRequest(new { success = false, message = "UserId and CompanyId are required." });

            using var connection = CreateConnection();
            var count = await connection.ExecuteAsync(
                "UPDATE users SET outsource_company_id = @CompanyId WHERE id = @UserId AND is_active = TRUE",
                new { CompanyId = req.CompanyId, UserId = req.UserId });

            if (count == 0)
                return NotFound(new { success = false, message = "User not found or inactive." });

            // Also link the company's user_id if it's the rep account
            try
            {
                await connection.ExecuteAsync(
                    "UPDATE outsource_companies SET user_id = @UserId, updated_at = NOW() WHERE id = @CompanyId AND (user_id IS NULL OR user_id = 0)",
                    new { UserId = req.UserId, CompanyId = req.CompanyId });
            }
            catch { /* column may not exist on older schema ÔÇö ignore */ }

            return Ok(new { success = true, message = "Driver assigned to outsource company." });
        }

        // ÔöÇÔöÇ Wereda Mahberat: get pending receipts to approve ÔöÇÔöÇÔöÇÔöÇÔöÇÔöÇÔöÇÔöÇÔöÇÔöÇÔöÇÔöÇÔöÇÔöÇÔöÇÔöÇÔöÇ
        /// <summary>
        /// Returns outsource_receipts (and staff_receipts) where mahberat_approved IS NULL
        /// and status = 'Pending', scoped to the calling mahberat user.
        /// Pass userId=0 to see all (admin/superadmin use-case).
        /// </summary>
        [HttpGet("mahberat-pending-receipts/{userId}")]
        public async Task<IActionResult> GetMahberatPendingReceipts(int userId)
        {
            using var connection = CreateConnection();
            try
            {
                var rows = await connection.QueryAsync<dynamic>(
                    @"SELECT * FROM (
                        SELECT
                            id,
                            'Outsource' AS receipt_type,
                            COALESCE(receipt_number, CONCAT('RCP-', LPAD(id,4,'0'))) AS receipt_number,
                            wereda_name,
                            company_name AS entity_name,
                            driver_name,
                            plate_number,
                            kilogram,
                            price,
                            (kilogram * price) AS total_amount,
                            DATE_FORMAT(receipt_date, '%Y-%m-%d')  AS receipt_date,
                            TIME_FORMAT(receipt_time, '%H:%i:%s')   AS receipt_time,
                            status,
                            notes,
                            image_url,
                            registered_at,
                            mahberat_approved
                        FROM outsource_receipts
                        WHERE status = 'Pending'
                          AND (mahberat_approved IS NULL OR mahberat_approved = 0)
                          AND (@UserId = 0 OR mahberat_user_id = @UserId OR (mahberat_user_id IS NULL AND wereda_id IN (SELECT m.wereda_id FROM users u JOIN mahberats m ON m.id = u.mahberat_id WHERE u.id = @UserId)))

                        UNION ALL

                        SELECT
                            id,
                            'Mahberat' AS receipt_type,
                            COALESCE(receipt_number, CONCAT('RCP-', LPAD(id,4,'0'))) AS receipt_number,
                            wereda_name,
                            mahberat_name AS entity_name,
                            driver_name,
                            plate_number,
                            kilogram,
                            price,
                            (kilogram * price) AS total_amount,
                            DATE_FORMAT(receipt_date, '%Y-%m-%d')  AS receipt_date,
                            TIME_FORMAT(receipt_time, '%H:%i:%s')   AS receipt_time,
                            status,
                            notes,
                            image_url,
                            registered_at,
                            mahberat_approved
                        FROM staff_receipts
                        WHERE status = 'Pending'
                          AND (mahberat_approved IS NULL OR mahberat_approved = 0)
                          AND (@UserId = 0 OR mahberat_user_id = @UserId OR (mahberat_user_id IS NULL AND wereda_id IN (SELECT m.wereda_id FROM users u JOIN mahberats m ON m.id = u.mahberat_id WHERE u.id = @UserId)))
                    ) AS combined
                    ORDER BY registered_at DESC",
                    new { UserId = userId });
                return Ok(rows);
            }
            catch
            {
                return Ok(new List<object>());
            }
        }

        // ÔöÇÔöÇ Wereda Mahberat: approve or reject a receipt ÔöÇÔöÇÔöÇÔöÇÔöÇÔöÇÔöÇÔöÇÔöÇÔöÇÔöÇÔöÇÔöÇÔöÇÔöÇÔöÇÔöÇÔöÇÔöÇÔöÇÔöÇ
        [HttpPost("mahberat-review-receipt")]
        public async Task<IActionResult> MahberatReviewReceipt([FromBody] MahberatReviewRequest req)
        {
            if (req.ReceiptId <= 0)
                return BadRequest(new { success = false, message = "ReceiptId is required." });

            using var connection = CreateConnection();
            var table = req.ReceiptType == "Outsource" ? "outsource_receipts" : "staff_receipts";

            int rows;
            if (req.Approve)
            {
                rows = await connection.ExecuteAsync(
                    $@"UPDATE {table}
                       SET mahberat_approved    = 1,
                           mahberat_approved_by = @By,
                           mahberat_approved_at = NOW(),
                           mahberat_notes       = @Notes
                       WHERE id = @Id
                         AND (@UserId = 0 OR mahberat_user_id = @UserId OR mahberat_user_id IS NULL)",
                    new { By = req.ReviewerName, Notes = req.Notes ?? "", Id = req.ReceiptId, UserId = req.UserId });
            }
            else
            {
                rows = await connection.ExecuteAsync(
                    $@"UPDATE {table}
                       SET mahberat_approved    = 0,
                           mahberat_approved_by = @By,
                           mahberat_approved_at = NOW(),
                           mahberat_notes       = @Notes,
                           status               = 'MahberatRejected'
                       WHERE id = @Id
                         AND (@UserId = 0 OR mahberat_user_id = @UserId OR mahberat_user_id IS NULL)",
                    new { By = req.ReviewerName, Notes = req.Notes ?? "", Id = req.ReceiptId, UserId = req.UserId });
            }

            if (rows == 0)
                return NotFound(new { success = false, message = "Receipt not found or not in your jurisdiction." });

            // Notify driver & outsource company rep when an Outsource receipt is verified or rejected
            if (req.ReceiptType == "Outsource")
            {
                try
                {
                    var rcp = await connection.QueryFirstOrDefaultAsync<dynamic>(
                        @"SELECT id, COALESCE(receipt_number, CONCAT('OS-', id)) AS rn,
                                 COALESCE(company_id, 0) AS cid, COALESCE(company_name, '') AS cname,
                                 COALESCE(driver_id, 0) AS did, COALESCE(kilogram, 0) AS kg,
                                 COALESCE(wereda_name, '') AS wname
                          FROM outsource_receipts WHERE id = @Id LIMIT 1",
                        new { Id = req.ReceiptId });
                    if (rcp != null)
                    {
                        int did = Convert.ToInt32(rcp.did ?? 0);
                        int cid = Convert.ToInt32(rcp.cid ?? 0);
                        string cname = Convert.ToString(rcp.cname) ?? "";
                        string rn = Convert.ToString(rcp.rn) ?? "";
                        string actionVerb = req.Approve ? "Verified by Wereda Mahberat" : "Rejected by Wereda Mahberat";

                        var targets = (await connection.QueryAsync<int>(@"
                            SELECT DISTINCT u.id FROM users u
                            LEFT JOIN outsource_companies oc ON oc.id = @Cid OR LOWER(TRIM(oc.company_name)) = LOWER(TRIM(@Cname))
                            WHERE u.is_active = TRUE
                              AND (u.id = @Did OR (LOWER(TRIM(u.role)) IN ('outsource','outsource_company') AND (u.outsource_company_id = @Cid OR (oc.id IS NOT NULL AND u.id = oc.user_id))))",
                            new { Cid = cid, Cname = cname, Did = did })).ToList();

                        foreach (var uid in targets)
                        {
                            await _realtimeService.CreateAndSendNotificationAsync(
                                _connectionString, uid, req.ReceiptId, rn,
                                $"{actionVerb}: #{rn}",
                                $"{cname} receipt ({Convert.ToDecimal(rcp.kg ?? 0m):N1} kg in {rcp.wname}) was {(req.Approve ? "approved" : "rejected")} by {req.ReviewerName}.",
                                req.Approve ? "OutsourceVerified" : "OutsourceRejected",
                                req.Approve ? "receipt_verified" : "receipt_rejected");
                        }
                    }
                }
                catch { }
            }

            return Ok(new { success = true, message = req.Approve ? "Receipt approved." : "Receipt rejected." });
        }

        // ── Outsource Company: get all receipts from their drivers ──────────
        [HttpGet("outsource-company-receipts/{userId:int}")]
        public async Task<IActionResult> GetOutsourceCompanyReceipts(int userId)
        {
            using var connection = CreateConnection();
            try
            {
                var company = await connection.QueryFirstOrDefaultAsync<dynamic>(
                    @"SELECT oc.id, oc.company_name FROM outsource_companies oc
                      WHERE oc.user_id=@UserId
                        OR oc.id=(SELECT outsource_company_id FROM users WHERE id=@UserId LIMIT 1)
                      LIMIT 1", new{UserId=userId});

                if(company==null) return Ok(new{receipts=new List<object>(),companyName="",stats=new{}});

                int cid=(int)company.id; string cname=(string)(company.company_name??"");

                var receipts=(await connection.QueryAsync(
                    @"SELECT id, COALESCE(receipt_number,CONCAT('OR-',LPAD(id,4,'0'))) AS receiptNumber,
                             COALESCE(wereda_name,'') AS weredaName, COALESCE(company_name,'') AS companyName,
                             COALESCE(driver_name,'') AS driverName, COALESCE(plate_number,'') AS plateNumber,
                             kilogram, price, COALESCE(total_price,ROUND(kilogram*price,2)) AS total,
                             DATE_FORMAT(receipt_date,'%Y-%m-%d') AS date, TIME_FORMAT(receipt_time,'%H:%i') AS time,
                             status, COALESCE(notes,'') AS notes, COALESCE(image_url,'') AS imageUrl,
                             COALESCE(mahberat_approved,0) AS mahberatApproved,
                             COALESCE(mahberat_approved_by,'') AS mahberatApprovedBy,
                             DATE_FORMAT(registered_at,'%Y-%m-%d %H:%i') AS registeredAt
                      FROM outsource_receipts WHERE company_id=@Cid ORDER BY registered_at DESC LIMIT 200",
                    new{Cid=cid})).ToList();

                var transports=(await connection.QueryAsync(
                    @"SELECT tr.id, COALESCE(tr.request_number,CONCAT('TR-',tr.id)) AS receiptNumber,
                             COALESCE(tr.pickup_location,'') AS weredaName, @Cname AS companyName,
                             COALESCE(tr.driver_name,'') AS driverName, COALESCE(tr.vehicle_plate,'') AS plateNumber,
                             COALESCE(tr.actual_kilogram,0) AS kilogram, 0 AS price,
                             COALESCE(tr.transport_cost,0) AS total,
                             DATE_FORMAT(COALESCE(tr.requested_date,tr.created_at),'%Y-%m-%d') AS date, '' AS time,
                             tr.status, COALESCE(tr.receipt_notes,'') AS notes,
                             COALESCE(tr.receipt_photo_url,'') AS imageUrl, 0 AS mahberatApproved, '' AS mahberatApprovedBy,
                             DATE_FORMAT(tr.created_at,'%Y-%m-%d %H:%i') AS registeredAt
                      FROM transport_requests tr JOIN users u ON u.id=tr.driver_user_id
                      WHERE u.outsource_company_id=@Cid AND tr.status NOT IN('PendingDispatcher')
                      ORDER BY tr.created_at DESC LIMIT 100",
                    new{Cid=cid,Cname=cname})).ToList();

                var all=receipts.Concat(transports.Cast<dynamic>()).OrderByDescending(r=>(string)(r.registeredAt??"")).ToList();
                int pending=receipts.Count(r=>(string)(r.status??"")=="Pending");
                int approved=receipts.Count(r=>new[]{"Approved","Billed","Paid","StaffApproved"}.Contains((string)(r.status??"")));
                decimal totalKg=receipts.Sum(r=>(decimal)(r.kilogram??0m));
                decimal totalAmt=receipts.Sum(r=>(decimal)(r.total??0m));

                return Ok(new{receipts=all,companyName=cname,stats=new{total=all.Count,pending,approved,totalKg,totalAmt}});
            }
            catch{return Ok(new{receipts=new List<object>(),companyName="",stats=new{}});}
        }

        // ── Settings: Change Password ──────────────────────────────────────
        [HttpPost("change-password")]
        public async Task<IActionResult> ChangePassword([FromBody] ChangePasswordRequest req)
        {
            using var connection = CreateConnection();
            var count = await connection.ExecuteAsync(
                "UPDATE users SET password = @NewPassword, is_default_password = 0 WHERE id = @Id AND password = @OldPassword",
                new { NewPassword = req.NewPassword, Id = req.UserId, OldPassword = req.OldPassword });

            if (count == 0) return BadRequest(new { success = false, message = "Incorrect old password." });
            return Ok(new { success = true, message = "Password updated successfully." });
        }

        // ÔöÇÔöÇ Settings: Update Profile ÔöÇÔöÇÔöÇÔöÇÔöÇÔöÇÔöÇÔöÇÔöÇÔöÇÔöÇÔöÇÔöÇÔöÇÔöÇÔöÇÔöÇÔöÇÔöÇÔöÇÔöÇÔöÇÔöÇÔöÇÔöÇÔöÇÔöÇÔöÇ
        [HttpPost("update-profile")]
        public async Task<IActionResult> UpdateProfile([FromBody] UpdateProfileRequest req)
        {
            using var connection = CreateConnection();
            var count = await connection.ExecuteAsync(
                "UPDATE users SET phone = @Phone WHERE id = @Id",
                new { Phone = req.Phone, Id = req.UserId });

            if (count == 0) return BadRequest(new { success = false, message = "User not found." });
            return Ok(new { success = true, message = "Profile updated successfully." });
        }

        // ══════════════════════════════════════════════════════════════════════
        // WEREDA MAHBERAT MOBILE APIs
        // ══════════════════════════════════════════════════════════════════════

        [HttpGet("wereda-mahberat/dashboard/{userId:int}")]
        public async Task<IActionResult> WeredaMahberatDashboard(int userId)
        {
            using var db = CreateConnection();
            try
            {
                var user = await db.QueryFirstOrDefaultAsync<dynamic>("SELECT name FROM users WHERE id=@Id", new { Id = userId });
                string uName = user?.name ?? "";
                var d0 = DateTime.Today.ToString("yyyy-MM-dd");
                var m1 = DateTime.Today.AddDays(-30).ToString("yyyy-MM-dd");
                var rcpStats = await db.QueryFirstOrDefaultAsync<dynamic>(@"
                    SELECT SUM(CASE WHEN mahberat_approved IS NULL AND status='Pending' THEN 1 ELSE 0 END) AS pending_s,
                           SUM(CASE WHEN mahberat_approved=1 THEN 1 ELSE 0 END) AS approved_s,
                           COUNT(*) AS total_s,
                           COALESCE(SUM(CASE WHEN receipt_date BETWEEN @m1 AND @d0 THEN kilogram ELSE 0 END),0) AS kg_month,
                           COALESCE(SUM(kilogram),0) AS kg_all
                    FROM staff_receipts WHERE mahberat_user_id=@uid", new{uid=userId,m1,d0});
                int pendingOutsource=0; int approvedOutsource=0;
                try{var o=await db.QueryFirstOrDefaultAsync<dynamic>(@"SELECT SUM(CASE WHEN mahberat_approved IS NULL AND status='Pending' THEN 1 ELSE 0 END) AS po, SUM(CASE WHEN mahberat_approved=1 THEN 1 ELSE 0 END) AS ao FROM outsource_receipts WHERE mahberat_user_id=@uid",new{uid=userId}); pendingOutsource=(int)(o?.po??0); approvedOutsource=(int)(o?.ao??0);}catch{}
                var trStats=(await db.QueryAsync<dynamic>(@"SELECT status,COUNT(*) AS cnt FROM transport_requests WHERE mahberat_user_id=@uid GROUP BY status",new{uid=userId})).ToList();
                int TrCount(params string[] k)=>trStats.Where(r=>k.Contains((string)(r.status??""))).Sum(r=>(int)r.cnt);
                int total=trStats.Sum(r=>(int)r.cnt), active=TrCount("DriverAssigned","DriverAccepted","PickedUp","MahberatApprovedPickup","ReceiptSubmitted","MahberatVerified","StaffApproved"), paid=TrCount("Paid"), needsReceipt=TrCount("ReceiptSubmitted");
                return Ok(new{
                    pendingApproval=(int)(rcpStats?.pending_s??0)+pendingOutsource+needsReceipt,
                    totalReceipts=(int)(rcpStats?.total_s??0), approvedCount=(int)(rcpStats?.approved_s??0)+approvedOutsource,
                    paidCount=paid, totalKg=(decimal)(rcpStats?.kg_all??0m), totalKgMonth=(decimal)(rcpStats?.kg_month??0m),
                    todayNew=trStats.Sum(r=>(int)(r.cnt??0)), transportTotal=total, transportActive=active, transportCompleted=paid, userName=uName
                });
            }
            catch{ return Ok(new{pendingApproval=0,totalKg=0,totalReceipts=0,approvedCount=0,paidCount=0,transportActive=0,transportTotal=0,transportCompleted=0,userName=""}); }
        }

        [HttpGet("wereda-mahberat/pending/{userId:int}")]
        public async Task<IActionResult> WeredaMahberatPending(int userId)
        {
            using var db = CreateConnection();
            try{
                var u=await db.QueryFirstOrDefaultAsync<dynamic>("SELECT name FROM users WHERE id=@Id",new{Id=userId}); string un=u?.name??"";
                var rows=await db.QueryAsync(@"SELECT * FROM(
                    SELECT tr.id,COALESCE(NULLIF(TRIM(tr.receipt_number),''), tr.request_number, CONCAT('TR-',tr.id)) AS requestNumber,'Transport' AS receiptType,COALESCE(tr.pickup_location,'') AS weredaName,COALESCE(tr.mahberat_name,'') AS mahberatName,COALESCE(tr.driver_name,'') AS driverName,COALESCE(tr.vehicle_plate,'') AS vehicleName,COALESCE(tr.actual_kilogram,0) AS kilogram,COALESCE(tr.transport_cost,0) AS total,DATE_FORMAT(COALESCE(tr.receipt_submitted_at,tr.requested_date,tr.created_at),'%Y-%m-%d') AS date,tr.status,COALESCE(tr.receipt_notes,'') AS notes,COALESCE(tr.receipt_photo_url,'') AS imageUrl,COALESCE(tr.receipt_submitted_at,tr.created_at) AS registered_at FROM transport_requests tr WHERE (tr.mahberat_user_id=@Uid OR tr.mahberat_user_name=@Un) AND tr.status='ReceiptSubmitted' AND tr.id NOT IN (SELECT COALESCE(transport_request_id,0) FROM outsource_receipts WHERE transport_request_id IS NOT NULL)
                    UNION ALL
                    SELECT sr.id,COALESCE(NULLIF(TRIM(sr.receipt_number),''), CONCAT('SR-',sr.id)),'Mahberat',COALESCE(sr.wereda_name,''),COALESCE(sr.mahberat_name,''),COALESCE(sr.driver_name,''),COALESCE(sr.plate_number,''),COALESCE(sr.kilogram,0),COALESCE(sr.price,0),DATE_FORMAT(sr.receipt_date,'%Y-%m-%d'),sr.status,COALESCE(sr.notes,''),COALESCE(sr.image_url,''),sr.registered_at FROM staff_receipts sr WHERE (sr.mahberat_user_id=@Uid OR sr.mahberat_name=@Un) AND sr.status='Pending' AND sr.mahberat_approved IS NULL
                    UNION ALL
                    SELECT os.id,COALESCE(NULLIF(TRIM(os.receipt_number),''), CONCAT('OR-',os.id)),'Outsource',COALESCE(os.wereda_name,''),COALESCE(os.company_name,''),COALESCE(os.driver_name,''),COALESCE(os.plate_number,''),COALESCE(os.kilogram,0),COALESCE(os.total_price,os.price,0),DATE_FORMAT(os.receipt_date,'%Y-%m-%d'),os.status,COALESCE(os.notes,''),COALESCE(os.image_url,''),os.registered_at FROM outsource_receipts os WHERE (os.mahberat_user_id=@Uid OR os.mahberat_user_id IS NULL) AND os.status='Pending' AND os.mahberat_approved IS NULL
                ) t ORDER BY registered_at DESC",new{Uid=userId,Un=un});
                return Ok(rows);
            }catch{return Ok(new List<object>());}
        }

        [HttpGet("wereda-mahberat/approved/{userId:int}")]
        public async Task<IActionResult> WeredaMahberatApproved(int userId)
        {
            using var db = CreateConnection();
            try{
                var u=await db.QueryFirstOrDefaultAsync<dynamic>("SELECT name FROM users WHERE id=@Id",new{Id=userId}); string un=u?.name??"";
                var rows=await db.QueryAsync(@"SELECT * FROM(
                    SELECT tr.id,COALESCE(NULLIF(TRIM(tr.receipt_number),''), tr.request_number, CONCAT('TR-',tr.id)) AS requestNumber,'Transport' AS receiptType,COALESCE(tr.pickup_location,'') AS weredaName,COALESCE(tr.mahberat_name,'') AS mahberatName,COALESCE(tr.driver_name,'') AS driverName,COALESCE(tr.vehicle_plate,'') AS vehicleName,COALESCE(tr.actual_kilogram,0) AS kilogram,COALESCE(tr.transport_cost,0) AS total,DATE_FORMAT(COALESCE(tr.requested_date,tr.created_at),'%Y-%m-%d') AS date,tr.status,COALESCE(tr.receipt_notes,'') AS notes,COALESCE(tr.receipt_photo_url,'') AS imageUrl,COALESCE(tr.receipt_submitted_at,tr.created_at) AS registered_at FROM transport_requests tr WHERE (tr.mahberat_user_id=@Uid OR tr.mahberat_user_name=@Un) AND tr.status IN('MahberatVerified','StaffApproved','Approved','Billed','Paid','Closed') AND tr.id NOT IN (SELECT COALESCE(transport_request_id,0) FROM outsource_receipts WHERE transport_request_id IS NOT NULL)
                    UNION ALL
                    SELECT sr.id,COALESCE(NULLIF(TRIM(sr.receipt_number),''), CONCAT('SR-',sr.id)),'Mahberat',COALESCE(sr.wereda_name,''),COALESCE(sr.mahberat_name,''),COALESCE(sr.driver_name,''),COALESCE(sr.plate_number,''),COALESCE(sr.kilogram,0),COALESCE(sr.total_price,sr.price,0),DATE_FORMAT(sr.receipt_date,'%Y-%m-%d'),sr.status,COALESCE(sr.notes,''),COALESCE(sr.image_url,''),sr.registered_at FROM staff_receipts sr WHERE (sr.mahberat_user_id=@Uid OR sr.mahberat_name=@Un) AND (sr.mahberat_approved=1 OR sr.status IN('Approved','Billed','Paid','StaffApproved'))
                    UNION ALL
                    SELECT os.id,COALESCE(NULLIF(TRIM(os.receipt_number),''), CONCAT('OR-',os.id)),'Outsource',COALESCE(os.wereda_name,''),COALESCE(os.company_name,''),COALESCE(os.driver_name,''),COALESCE(os.plate_number,''),COALESCE(os.kilogram,0),COALESCE(os.total_price,os.price,0),DATE_FORMAT(os.receipt_date,'%Y-%m-%d'),os.status,COALESCE(os.notes,''),COALESCE(os.image_url,''),os.registered_at FROM outsource_receipts os WHERE (os.mahberat_user_id=@Uid OR os.mahberat_user_id IS NULL) AND (os.mahberat_approved=1 OR os.status IN('Approved','Billed','Paid','StaffApproved'))
                ) t ORDER BY registered_at DESC LIMIT 200",new{Uid=userId,Un=un});
                return Ok(rows);
            }catch{return Ok(new List<object>());}
        }

        [HttpPost("wereda-mahberat/approve")]
        public async Task<IActionResult> WeredaMahberatApprove([FromBody] MahberatActionRequest req)
        {
            using var db = CreateConnection();
            try{
                var u=await db.QueryFirstOrDefaultAsync<dynamic>("SELECT name FROM users WHERE id=@Id",new{Id=req.UserId}); string un=u?.name??"";
                if(req.ReceiptType=="Transport")
                    await db.ExecuteAsync(@"UPDATE transport_requests SET status='MahberatVerified',mahberat_verified_at=NOW(),mahberat_verification_notes=@Notes,updated_at=NOW() WHERE id=@Id AND(mahberat_user_id=@Uid OR mahberat_user_name=@Un OR @Uid=0)",new{req.Id,Uid=req.UserId,Un=un,Notes=req.Notes??""});
                else
                {
                    var t=req.ReceiptType=="Outsource"?"outsource_receipts":"staff_receipts";
                    await db.ExecuteAsync($"UPDATE {t} SET mahberat_approved=1,mahberat_approved_by=@By,mahberat_approved_at=NOW(),mahberat_notes=@Notes WHERE id=@Id AND(mahberat_user_id=@Uid OR mahberat_user_id IS NULL OR mahberat_name=@Un OR @Uid=0)",new{req.Id,By=un,Uid=req.UserId,Un=un,Notes=req.Notes??""});
                    if(req.ReceiptType=="Outsource")
                    {
                        var osRow = await db.QueryFirstOrDefaultAsync<dynamic>("SELECT transport_request_id, driver_id, company_id, company_name, receipt_number FROM outsource_receipts WHERE id=@Id", new{req.Id});
                        int trId = osRow?.transport_request_id != null ? Convert.ToInt32(osRow.transport_request_id) : 0;
                        if(trId > 0)
                            await db.ExecuteAsync("UPDATE transport_requests SET mahberat_verified_at=NOW(), mahberat_verification_notes=@Notes, status=CASE WHEN status='ReceiptSubmitted' THEN 'MahberatVerified' ELSE status END, updated_at=NOW() WHERE id=@TrId", new{Notes=req.Notes??"", TrId=trId});
                    }
                }
                return Ok(new{success=true,message="Approved."});
            }catch(Exception ex){return Ok(new{success=false,message=ex.Message});}
        }

        [HttpPost("wereda-mahberat/reject")]
        public async Task<IActionResult> WeredaMahberatReject([FromBody] MahberatActionRequest req)
        {
            using var db = CreateConnection();
            try{
                var u=await db.QueryFirstOrDefaultAsync<dynamic>("SELECT name FROM users WHERE id=@Id",new{Id=req.UserId}); string un=u?.name??"";
                if(req.ReceiptType=="Transport") await db.ExecuteAsync(@"UPDATE transport_requests SET status='Rejected',mahberat_verification_notes=@Notes,updated_at=NOW() WHERE id=@Id AND(mahberat_user_id=@Uid OR mahberat_user_name=@Un OR @Uid=0)",new{req.Id,Uid=req.UserId,Un=un,Notes=req.Notes??""});
                else{ var t=req.ReceiptType=="Outsource"?"outsource_receipts":"staff_receipts"; await db.ExecuteAsync($"UPDATE {t} SET mahberat_approved=0,mahberat_approved_by=@By,mahberat_approved_at=NOW(),mahberat_notes=@Notes,status='MahberatRejected' WHERE id=@Id AND(mahberat_user_id=@Uid OR mahberat_name=@Un OR @Uid=0)",new{req.Id,By=un,Uid=req.UserId,Un=un,Notes=req.Notes??""}); }
                return Ok(new{success=true,message="Rejected."});
            }catch(Exception ex){return Ok(new{success=false,message=ex.Message});}
        }

        [HttpGet("wereda-mahberat/transport/{userId:int}")]
        public async Task<IActionResult> WeredaMahberatTransport(int userId)
        {
            using var db = CreateConnection();
            try{
                var u=await db.QueryFirstOrDefaultAsync<dynamic>("SELECT name FROM users WHERE id=@Id",new{Id=userId}); string un=u?.name??"";
                var rows=await db.QueryAsync(@"SELECT id,COALESCE(request_number,CONCAT('TR-',id)) AS requestNumber,COALESCE(pickup_location,'') AS pickupLocation,COALESCE(destination,'') AS destination,COALESCE(driver_name,'') AS driverName,COALESCE(vehicle_plate,'') AS vehiclePlate,COALESCE(actual_kilogram,0) AS kilogram,COALESCE(transport_cost,0) AS cost,status,DATE_FORMAT(COALESCE(requested_date,created_at),'%Y-%m-%d') AS date,COALESCE(receipt_photo_url,'') AS imageUrl,COALESCE(mahberat_verification_notes,'') AS notes FROM transport_requests WHERE mahberat_user_id=@Uid OR mahberat_user_name=@Un ORDER BY created_at DESC LIMIT 100",new{Uid=userId,Un=un});
                return Ok(rows);
            }catch{return Ok(new List<object>());}
        }

        [HttpPost("wereda-mahberat/transport")]
        public async Task<IActionResult> WeredaMahberatCreateTransport([FromBody] CreateTransportDto dto)
        {
            using var db = CreateConnection();
            try{
                string reqNum=$"TR-{DateTime.Now:yyyyMMdd}-{Guid.NewGuid().ToString()[..6].ToUpper()}";
                int? mahberatId = null;
                string mahberatName = dto.UserName ?? "";
                int? weredaId = null;
                int? subCityId = null;

                var u = await db.QueryFirstOrDefaultAsync<dynamic>(
                    "SELECT name, mahberat_id, sub_city_id FROM users WHERE id=@Uid LIMIT 1",
                    new { Uid = dto.UserId });
                if (u != null)
                {
                    if (u.mahberat_id != null && Convert.ToInt32(u.mahberat_id) > 0)
                        mahberatId = Convert.ToInt32(u.mahberat_id);
                    if (u.sub_city_id != null && Convert.ToInt32(u.sub_city_id) > 0)
                        subCityId = Convert.ToInt32(u.sub_city_id);
                    if (string.IsNullOrWhiteSpace(mahberatName))
                        mahberatName = Convert.ToString(u.name) ?? "";
                }

                var mRow = await db.QueryFirstOrDefaultAsync<dynamic>(
                    @"SELECT id, name, wereda_id, sub_city_id
                      FROM mahberats
                      WHERE user_id = @Uid OR (@Mid IS NOT NULL AND id = @Mid)
                      ORDER BY (user_id = @Uid) DESC, id ASC
                      LIMIT 1",
                    new { Uid = dto.UserId, Mid = mahberatId });
                if (mRow != null)
                {
                    mahberatId = Convert.ToInt32(mRow.id);
                    mahberatName = Convert.ToString(mRow.name) ?? mahberatName;
                    if (mRow.wereda_id != null) weredaId = Convert.ToInt32(mRow.wereda_id);
                    if (!subCityId.HasValue && mRow.sub_city_id != null) subCityId = Convert.ToInt32(mRow.sub_city_id);
                }

                var newId=await db.ExecuteScalarAsync<int>(@"INSERT INTO transport_requests(request_number,mahberat_user_id,mahberat_user_name,mahberat_id,mahberat_name,receipt_wereda_id,sub_city_id,pickup_location,destination,passenger_item_details,requested_date,requested_time,special_instructions,request_category,status,created_at,updated_at) VALUES(@Num,@Uid,@UName,@Mid,@MName,@Wid,@ScId,@Pickup,@Dest,@Details,@Date,@Time,@Instructions,'Mahberat','PendingDispatcher',NOW(),NOW()); SELECT LAST_INSERT_ID();",
                    new{Num=reqNum,Uid=dto.UserId,UName=dto.UserName??"",Mid=mahberatId,MName=mahberatName,Wid=weredaId,ScId=subCityId,Pickup=dto.PickupLocation,Dest=dto.Destination,Details=dto.PassengerItemDetails??"",Date=dto.RequestedDate,Time=dto.RequestedTime??"",Instructions=dto.SpecialInstructions??""});
                return Ok(new{success=true,requestNumber=reqNum,id=newId});
            }catch(Exception ex){return Ok(new{success=false,message=ex.Message});}
        }

        [HttpGet("wereda-mahberat/vehicles/{userId:int}")]
        public async Task<IActionResult> WeredaMahberatVehicles(int userId)
        {
            using var db = CreateConnection();
            try{
                int mid=0; try{var m=await db.QueryFirstOrDefaultAsync<dynamic>("SELECT id FROM mahberats WHERE user_id=@uid LIMIT 1",new{uid=userId}); if(m==null)m=await db.QueryFirstOrDefaultAsync<dynamic>(@"SELECT m.id FROM users u JOIN mahberats m ON m.id=u.mahberat_id WHERE u.id=@uid LIMIT 1",new{uid=userId}); mid=(int)(m?.id??0);}catch{}
                var v=await db.QueryAsync(@"SELECT v.id,v.plate_number AS plateNumber,v.vehicle_type AS vehicleType,v.vehicle_category AS category,v.model,v.color,v.status,COALESCE(u.name,v.driver_name) AS driverName,v.driver_user_id AS driverUserId FROM vehicles v LEFT JOIN users u ON u.id=v.driver_user_id WHERE v.mahberat_id=@Mid OR(v.mahberat_id IS NULL AND(v.vehicle_category LIKE '%mahber%' OR v.vehicle_category LIKE '%woreda%')) ORDER BY v.plate_number ASC",new{Mid=mid>0?mid:-1});
                return Ok(v);
            }catch{return Ok(new List<object>());}
        }

        [HttpGet("wereda-mahberat/capital/{userId:int}")]
        public async Task<IActionResult> WeredaMahberatCapital(int userId)
        {
            using var db = CreateConnection();
            try{
                var rows=(await db.QueryAsync(@"SELECT id,transaction_type AS transactionType,description,amount,balance,category,reference,notes,DATE_FORMAT(transaction_date,'%Y-%m-%d') AS date,DATE_FORMAT(created_at,'%Y-%m-%d') AS createdAt FROM capital_transactions WHERE created_by=@Uid OR @Uid=0 ORDER BY transaction_date DESC,id DESC LIMIT 200",new{Uid=userId})).ToList();
                decimal inc=rows.Where(r=>((string)(r.transactionType??"")).ToLower()=="income").Sum(r=>(decimal)r.amount);
                decimal exp=rows.Where(r=>((string)(r.transactionType??"")).ToLower()=="expense").Sum(r=>(decimal)r.amount);
                return Ok(new{transactions=rows,totalIncome=inc,totalExpense=exp,balance=inc-exp});
            }catch{return Ok(new{transactions=new List<object>(),totalIncome=0,totalExpense=0,balance=0});}
        }

        [HttpPost("wereda-mahberat/capital")]
        public async Task<IActionResult> WeredaMahberatAddCapital([FromBody] CapitalTxRequest req)
        {
            using var db = CreateConnection();
            try{
                var last=await db.QueryFirstOrDefaultAsync<decimal?>("SELECT balance FROM capital_transactions ORDER BY id DESC LIMIT 1")??0m;
                var bal=req.TransactionType.ToLower()=="income"?last+req.Amount:last-req.Amount;
                await db.ExecuteAsync(@"INSERT INTO capital_transactions(transaction_type,description,amount,balance,category,reference,notes,created_by,transaction_date,created_at) VALUES(@Type,@Desc,@Amt,@Bal,@Cat,@Ref,@Notes,@Uid,@Date,NOW())",
                    new{Type=req.TransactionType,Desc=req.Description,Amt=req.Amount,Bal=bal,Cat=req.Category??"",Ref=req.Reference??"",Notes=req.Notes??"",Uid=req.UserId,Date=string.IsNullOrEmpty(req.Date)?DateTime.Today:DateTime.Parse(req.Date)});
                return Ok(new{success=true});
            }catch(Exception ex){return Ok(new{success=false,message=ex.Message});}
        }

        [HttpGet("wereda-mahberat/monthly-receipts/{userId:int}")]
        public async Task<IActionResult> WeredaMahberatMonthlyReceipts(int userId)
        {
            using var db = CreateConnection();
            try{
                var rows=await db.QueryAsync(@"SELECT id,receipt_number AS receiptNumber,month,year,total_amount AS totalAmount,paid_amount AS paidAmount,balance,status,source,DATE_FORMAT(created_at,'%Y-%m-%d') AS createdAt FROM monthly_receipts WHERE mahberat_user_id=@Uid ORDER BY year DESC,created_at DESC LIMIT 200",new{Uid=userId});
                return Ok(rows);
            }catch{return Ok(new List<object>());}
        }

        [HttpPost("wereda-mahberat/monthly-receipts")]
        public async Task<IActionResult> WeredaMahberatAddMonthly([FromBody] MonthlyReceiptRequest req)
        {
            using var db = CreateConnection();
            try{
                var ex=await db.QueryFirstOrDefaultAsync<int>("SELECT COUNT(*) FROM monthly_receipts WHERE receipt_number=@RN",new{RN=req.ReceiptNumber});
                if(ex>0)return Ok(new{success=false,message="Receipt number already exists."});
                var bal=req.TotalAmount-req.PaidAmount;
                await db.ExecuteAsync(@"INSERT INTO monthly_receipts(receipt_number,month,year,total_amount,paid_amount,balance,status,source,mahberat_user_id,created_at,updated_at) VALUES(@RN,@Mo,@Yr,@Tot,@Paid,@Bal,@St,@Src,@Uid,NOW(),NOW())",
                    new{RN=req.ReceiptNumber,Mo=req.Month,Yr=req.Year,Tot=req.TotalAmount,Paid=req.PaidAmount,Bal=bal,St=req.Status??"Pending",Src=req.Source??"",Uid=req.UserId});
                return Ok(new{success=true});
            }catch(Exception ex2){return Ok(new{success=false,message=ex2.Message});}
        }

        [HttpPost("wereda-mahberat/monthly-receipts/{id:int}/approve")]
        public async Task<IActionResult> WeredaMahberatApproveMonthly(int id)
        {
            using var db = CreateConnection();
            try{await db.ExecuteAsync("UPDATE monthly_receipts SET status='Level 1 Approved',updated_at=NOW() WHERE id=@Id AND status='Pending'",new{Id=id}); return Ok(new{success=true});}
            catch(Exception ex){return Ok(new{success=false,message=ex.Message});}
        }

        [HttpGet("wereda-mahberat/payroll/{userId:int}")]
        public async Task<IActionResult> WeredaMahberatPayroll(int userId)
        {
            using var db = CreateConnection();
            try{
                var rows=await db.QueryAsync(@"SELECT p.id,COALESCE(CONCAT(e.first_name,' ',e.last_name),'Staff') AS employeeName,COALESCE(e.employee_code,CONCAT('EMP-',LPAD(p.employee_id,4,'0'))) AS employeeCode,COALESCE(e.department,'Operations') AS department,COALESCE(e.position,'Staff') AS position,COALESCE(p.basic_salary,e.salary,0) AS basicSalary,COALESCE(p.allowances,0) AS allowances,COALESCE(p.overtime_pay,0) AS overtimePay,COALESCE(p.bonuses,0) AS bonuses,COALESCE(p.deductions,0) AS deductions,COALESCE(p.tax,0) AS tax,COALESCE(p.net_salary,0) AS netSalary,p.month,p.year,COALESCE(p.status,'Pending') AS status,DATE_FORMAT(p.paid_at,'%Y-%m-%d') AS paidAt,DATE_FORMAT(p.created_at,'%Y-%m-%d') AS createdAt FROM employee_payroll p LEFT JOIN employees e ON e.id=p.employee_id ORDER BY p.year DESC,p.created_at DESC LIMIT 100");
                return Ok(rows);
            }catch{return Ok(new List<object>());}
        }

        [HttpGet("wereda-mahberat/reports/{userId:int}")]
        public async Task<IActionResult> WeredaMahberatReports(int userId)
        {
            using var db = CreateConnection();
            try{
                var u=await db.QueryFirstOrDefaultAsync<dynamic>("SELECT name FROM users WHERE id=@Id",new{Id=userId}); string un=u?.name??"";
                var kpi=await db.QueryFirstOrDefaultAsync<dynamic>(@"SELECT COALESCE(SUM(kilogram),0) AS totalKg,COUNT(*) AS total,SUM(CASE WHEN status='Pending' THEN 1 ELSE 0 END) AS pending,SUM(CASE WHEN status IN('Approved','Billed','Paid','StaffApproved') THEN 1 ELSE 0 END) AS approved,SUM(CASE WHEN status IN('Billed','Paid') THEN 1 ELSE 0 END) AS paid,COALESCE(SUM(kilogram*price),0) AS totalAmount FROM(SELECT kilogram,price,status,mahberat_user_id,mahberat_name FROM staff_receipts UNION ALL SELECT kilogram,price,status,mahberat_user_id,company_name FROM outsource_receipts) c WHERE mahberat_user_id=@Uid OR mahberat_name=@Un",new{Uid=userId,Un=un});
                var tr=await db.QueryFirstOrDefaultAsync<dynamic>(@"SELECT COUNT(*) AS total,SUM(CASE WHEN status IN('Paid','Closed') THEN 1 ELSE 0 END) AS paid,COALESCE(SUM(transport_cost),0) AS totalCost,COALESCE(SUM(actual_kilogram),0) AS totalKg FROM transport_requests WHERE mahberat_user_id=@Uid OR mahberat_user_name=@Un",new{Uid=userId,Un=un});
                var trend=await db.QueryAsync(@"SELECT DATE_FORMAT(receipt_date,'%b %Y') AS month,ROUND(SUM(kilogram),1) AS kg,ROUND(SUM(kilogram*price),0) AS amt FROM(SELECT receipt_date,kilogram,price,mahberat_user_id,mahberat_name FROM staff_receipts UNION ALL SELECT receipt_date,kilogram,price,mahberat_user_id,company_name FROM outsource_receipts) c WHERE(mahberat_user_id=@Uid OR mahberat_name=@Un) AND receipt_date>=DATE_SUB(CURDATE(),INTERVAL 6 MONTH) GROUP BY YEAR(receipt_date),MONTH(receipt_date) ORDER BY receipt_date ASC",new{Uid=userId,Un=un});
                return Ok(new{receipts=new{total=(int)(kpi?.total??0),pending=(int)(kpi?.pending??0),approved=(int)(kpi?.approved??0),paid=(int)(kpi?.paid??0),totalKg=(decimal)(kpi?.totalKg??0m),totalAmount=(decimal)(kpi?.totalAmount??0m)},transport=new{total=(int)(tr?.total??0),paid=(int)(tr?.paid??0),totalCost=(decimal)(tr?.totalCost??0m),totalKg=(decimal)(tr?.totalKg??0m)},trend=trend});
            }catch{return Ok(new{receipts=new{},transport=new{},trend=new List<object>()});}
        }

        [HttpPost("extract-receipt")]
        public async Task<IActionResult> ExtractReceipt(IFormFile? image)
        {
            if (image == null || image.Length == 0)
                return BadRequest(new { error = "No image provided" });

            string? tempFile = null;
            try
            {
                var ext = Path.GetExtension(image.FileName);
                if (string.IsNullOrWhiteSpace(ext)) ext = ".jpg";
                tempFile = Path.Combine(Path.GetTempPath(), $"ocr_{Guid.NewGuid():N}{ext}");
                await using (var fs = new FileStream(tempFile, FileMode.Create))
                {
                    await image.CopyToAsync(fs);
                }

                string ocrText = await RunOcrAsync(tempFile);

                double? kg = null;
                string? receiptNumber = null;
                string? weredaName = null;
                int? weredaId = null;
                string? mahberatName = null;
                int? mahberatId = null;

                if (!string.IsNullOrWhiteSpace(ocrText))
                {
                    // 1. Extract KG
                    var kgPatterns = new[]
                    {
                        @"(?:net\s*weight|gross\s*weight|weight|wt|kg)\s*[:\-=]?\s*(\d+(?:[.,]\d+)?)",
                        @"(\d+(?:[.,]\d+)?)\s*(?:kg|kilo(?:gram)?s?)\b"
                    };
                    foreach (var pat in kgPatterns)
                    {
                        var m = System.Text.RegularExpressions.Regex.Match(ocrText, pat, System.Text.RegularExpressions.RegexOptions.IgnoreCase);
                        if (m.Success && double.TryParse(m.Groups[1].Value.Replace(',', '.'), System.Globalization.NumberStyles.Any, System.Globalization.CultureInfo.InvariantCulture, out var parsedKg) && parsedKg > 0)
                        {
                            kg = parsedKg;
                            break;
                        }
                    }

                    // 2. Extract Receipt / Site / Ticket Number
                    var rcpPatterns = new[]
                    {
                        @"(?:receipt|ticket|site|scale|waybill|slip|ref|no)\s*(?:no|num|number|#)?\s*[:\.\-=]?\s*([A-Z0-9][A-Z0-9\-\/]{2,24})",
                        @"\b((?:TRP|RCP|TR|ST|SI|TK)[\-\/]?\d{2,14}[A-Z0-9\-]*)\b"
                    };
                    foreach (var pat in rcpPatterns)
                    {
                        var m = System.Text.RegularExpressions.Regex.Match(ocrText, pat, System.Text.RegularExpressions.RegexOptions.IgnoreCase);
                        if (m.Success)
                        {
                            var cand = m.Groups[1].Value.Trim();
                            if (cand.Length >= 3)
                            {
                                receiptNumber = cand.ToUpperInvariant();
                                break;
                            }
                        }
                    }

                    // 3. Match Wereda & Mahberat from DB
                    using var db = CreateConnection();
                    var weredas = await db.QueryAsync<dynamic>("SELECT id, name FROM weredas WHERE is_active = 1");
                    foreach (var w in weredas)
                    {
                        string wn = Convert.ToString(w.name) ?? "";
                        if (!string.IsNullOrWhiteSpace(wn) && ocrText.Contains(wn, StringComparison.OrdinalIgnoreCase))
                        {
                            weredaId = Convert.ToInt32(w.id);
                            weredaName = wn;
                            break;
                        }
                    }

                    var mahberats = await db.QueryAsync<dynamic>("SELECT id, name FROM mahberats WHERE is_active = 1");
                    foreach (var mb in mahberats)
                    {
                        string mn = Convert.ToString(mb.name) ?? "";
                        if (!string.IsNullOrWhiteSpace(mn) && ocrText.Contains(mn, StringComparison.OrdinalIgnoreCase))
                        {
                            mahberatId = Convert.ToInt32(mb.id);
                            mahberatName = mn;
                            break;
                        }
                    }
                }

                return Ok(new
                {
                    kg,
                    receipt_number = receiptNumber,
                    wereda_name = weredaName,
                    wereda_id = weredaId,
                    mahberat_name = mahberatName,
                    mahberat_id = mahberatId,
                    raw_text = ocrText
                });
            }
            catch
            {
                return Ok(new { kg = (double?)null, receipt_number = (string?)null });
            }
            finally
            {
                if (tempFile != null) { try { System.IO.File.Delete(tempFile); } catch { } }
            }
        }

        private static async Task<string> RunOcrAsync(string filePath)
        {
            // Try Tesseract CLI first (cross-platform if installed)
            try
            {
                var psi = new System.Diagnostics.ProcessStartInfo
                {
                    FileName = "tesseract",
                    Arguments = $"\"{filePath}\" stdout -l eng",
                    RedirectStandardOutput = true,
                    RedirectStandardError = true,
                    UseShellExecute = false,
                    CreateNoWindow = true
                };
                using var p = System.Diagnostics.Process.Start(psi);
                if (p != null)
                {
                    var text = await p.StandardOutput.ReadToEndAsync();
                    await p.WaitForExitAsync();
                    if (p.ExitCode == 0 && !string.IsNullOrWhiteSpace(text))
                        return text.Trim();
                }
            }
            catch { }

            // Fallback on Windows: built-in Windows.Media.Ocr via PowerShell
            if (OperatingSystem.IsWindows())
            {
                try
                {
                    var escaped = filePath.Replace("'", "''");
                    var script = $@"
Add-Type -AssemblyName System.Runtime.WindowsRuntime
$null = [Windows.Storage.StorageFile, Windows.Storage, ContentType=WindowsRuntime]
$null = [Windows.Graphics.Imaging.BitmapDecoder, Windows.Graphics, ContentType=WindowsRuntime]
$null = [Windows.Media.Ocr.OcrEngine, Windows.Foundation, ContentType=WindowsRuntime]
function Await($WinRtTask, $ResultType) {{
    $asTask = ([System.WindowsRuntimeSystemExtensions].GetMethods() | Where-Object {{ $_.Name -eq 'AsTask' -and $_.GetParameters().Count -eq 1 -and $_.IsGenericMethod }} | Select-Object -First 1).MakeGenericMethod($ResultType)
    $netTask = $asTask.Invoke($null, @($WinRtTask))
    $netTask.Wait(-1) | Out-Null
    return $netTask.Result
}}
$file = Await ([Windows.Storage.StorageFile]::GetFileFromPathAsync('{escaped}')) ([Windows.Storage.StorageFile])
$stream = Await ($file.OpenAsync([Windows.Storage.FileAccessMode]::Read)) ([Windows.Storage.Streams.IRandomAccessStream])
$decoder = Await ([Windows.Graphics.Imaging.BitmapDecoder]::CreateAsync($stream)) ([Windows.Graphics.Imaging.BitmapDecoder])
$bitmap = Await ($decoder.GetSoftwareBitmapAsync()) ([Windows.Graphics.Imaging.SoftwareBitmap])
$engine = [Windows.Media.Ocr.OcrEngine]::TryCreateFromUserProfileLanguages()
if ($engine -ne $null) {{
    $res = Await ($engine.RecognizeAsync($bitmap)) ([Windows.Media.Ocr.OcrResult])
    Write-Output $res.Text
}}";
                    var psi = new System.Diagnostics.ProcessStartInfo
                    {
                        FileName = "powershell",
                        Arguments = "-NoProfile -NonInteractive -Command \"" + script.Replace("\"", "\\\"") + "\"",
                        RedirectStandardOutput = true,
                        RedirectStandardError = true,
                        UseShellExecute = false,
                        CreateNoWindow = true
                    };
                    using var p = System.Diagnostics.Process.Start(psi);
                    if (p != null)
                    {
                        var text = await p.StandardOutput.ReadToEndAsync();
                        await p.WaitForExitAsync();
                        if (!string.IsNullOrWhiteSpace(text))
                            return text.Trim();
                    }
                }
                catch { }
            }

            return string.Empty;
        }
    }

    public class MahberatActionRequest { public int Id{get;set;} public string ReceiptType{get;set;}="Transport"; public int UserId{get;set;} public string? Notes{get;set;} }
    public class CreateTransportDto { public int UserId{get;set;} public string? UserName{get;set;} public string PickupLocation{get;set;}=""; public string Destination{get;set;}=""; public string? PassengerItemDetails{get;set;} public string RequestedDate{get;set;}=""; public string? RequestedTime{get;set;} public string? SpecialInstructions{get;set;} }
    public class CapitalTxRequest { public int UserId{get;set;} public string TransactionType{get;set;}="Income"; public string Description{get;set;}=""; public decimal Amount{get;set;} public string? Category{get;set;} public string? Reference{get;set;} public string? Notes{get;set;} public string? Date{get;set;} }
    public class MonthlyReceiptRequest { public int UserId{get;set;} public string ReceiptNumber{get;set;}=""; public string Month{get;set;}=""; public int Year{get;set;} public decimal TotalAmount{get;set;} public decimal PaidAmount{get;set;} public string? Status{get;set;} public string? Source{get;set;} }

    public class LoginRequest
    {
        public string Username { get; set; } = string.Empty;
        public string Password { get; set; } = string.Empty;
    }

    public class UserResponse
    {
        public int Id { get; set; }
        public string Name { get; set; } = string.Empty;
        public string Role { get; set; } = string.Empty;
        public string Phone { get; set; } = string.Empty;
        public int? VehicleId { get; set; }
        public string? VehicleName { get; set; }
        public int? CompanyId { get; set; }
        public string? CompanyName { get; set; }
    }

    public class ReceiptSubmission
    {
        public string ReceiptType { get; set; } = "Mahberat";
        public int UserId { get; set; }
        public string Role { get; set; } = string.Empty;
        public int WeredaId { get; set; }
        public int MahberatId { get; set; }
        public int? VehicleId { get; set; }
        public decimal Kilogram { get; set; }
        public decimal Rate { get; set; }
        public decimal Total { get; set; }
        public string Date { get; set; } = string.Empty;
        public string Time { get; set; } = string.Empty;
        public string? ImageUrl { get; set; }
        public string Notes { get; set; } = string.Empty;
        public double? Latitude { get; set; }
        public double? Longitude { get; set; }
        /// <summary>Optional receipt number entered by user. Auto-generated if null/empty.</summary>
        public string? ReceiptNumber { get; set; }
    }

    public class StatusUpdateRequest
    {
        public string Status { get; set; } = string.Empty;
        public string ReceiptType { get; set; } = "Mahberat";
    }

    public class PrivateReceiptSubmission
    {
        public int     UserId        { get; set; }
        public string? CompanyName   { get; set; }
        public int     WeredaId      { get; set; }
        public int?    VehicleId     { get; set; }
        public decimal Kilogram      { get; set; }
        public decimal Price         { get; set; }
        public string  Date          { get; set; } = "";
        public string  Time          { get; set; } = "";
        public string? Notes         { get; set; }
        public string? ImageUrl      { get; set; }
        /// <summary>Optional receipt number from user. Auto-generated if null/empty.</summary>
        public string? ReceiptNumber { get; set; }
    }

    public class ChangePasswordRequest
    {
        public int UserId { get; set; }
        public string OldPassword { get; set; } = string.Empty;
        public string NewPassword { get; set; } = string.Empty;
    }

    public class UpdateProfileRequest
    {
        public int UserId { get; set; }
        public string Phone { get; set; } = string.Empty;
    }
    public class OutsourceDriverAssignRequest
    {
        public int UserId    { get; set; }
        public int CompanyId { get; set; }
    }

    public class MahberatReviewRequest
    {
        public int    ReceiptId    { get; set; }
        public string ReceiptType  { get; set; } = "Outsource"; // "Outsource" | "Mahberat"
        public int    UserId       { get; set; }
        public string ReviewerName { get; set; } = string.Empty;
        public bool   Approve      { get; set; }
        public string? Notes       { get; set; }
    }

    public class OutsourceDashReceiptRow
    {
        public int Id { get; set; }
        public string ReceiptNumber { get; set; } = "";
        public string WeredaName { get; set; } = "";
        public string CompanyName { get; set; } = "";
        public string DriverName { get; set; } = "";
        public string PlateNumber { get; set; } = "";
        public decimal Kilogram { get; set; }
        public decimal Price { get; set; }
        public decimal Total { get; set; }
        public string Date { get; set; } = "";
        public string Time { get; set; } = "";
        public string Status { get; set; } = "Pending";
        public string Notes { get; set; } = "";
        public string ImageUrl { get; set; } = "";
        public int MahberatApproved { get; set; }
        public string MahberatApprovedBy { get; set; } = "";
        public string MahberatApprovedAt { get; set; } = "";
        public string MahberatNotes { get; set; } = "";
        public string ApprovedBy { get; set; } = "";
        public string ApprovedAt { get; set; } = "";
        public string RejectedBy { get; set; } = "";
        public string RejectNotes { get; set; } = "";
        public string RegisteredAt { get; set; } = "";
    }
}
