using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using MySqlConnector;
using Dapper;
using CleaningManagmentSystem.Models;

namespace CleaningManagmentSystem.Pages.Dashboard.Manager
{
    [IgnoreAntiforgeryToken]
    public class MahberatsModel : PageModel
    {
        private readonly string _connectionString;

        [BindProperty]
        public int Id { get; set; }

        [BindProperty]
        public string Name { get; set; } = "";

        [BindProperty]
        public int WeredaId { get; set; }

        [BindProperty]
        public string WeredaName { get; set; } = "";

        [BindProperty]
        public string ContactPerson { get; set; } = "";

        [BindProperty]
        public string Phone { get; set; } = "";

        [BindProperty]
        public string Email { get; set; } = "";

        [BindProperty]
        public string Address { get; set; } = "";

        [BindProperty]
        public bool IsActive { get; set; } = true;

        [BindProperty]
        public int? SubCityId { get; set; }

        [BindProperty]
        public int MemberCount { get; set; } = 0;

        [BindProperty]
        public string SiteName { get; set; } = "";

        [BindProperty]
        public string PortalPassword { get; set; } = "Yeka@1234";

        [BindProperty]
        public bool CreateAccount { get; set; } = true;

        public List<Mahberat> Mahberats { get; set; } = new();
        public List<Wereda> Weredas { get; set; } = new();
        public List<dynamic> SubCities { get; set; } = new();
        public string ErrorMessage { get; set; } = "";
        public string SuccessMessage { get; set; } = "";

        public MahberatsModel(IConfiguration configuration)
        {
            _connectionString = configuration.GetConnectionString("DefaultConnection") ?? "";
        }

        public IActionResult OnGet()
        {
            var userName = HttpContext.Session.GetString("UserName");
            var userRole = (HttpContext.Session.GetString("UserRole") ?? "").ToLower();
            if (string.IsNullOrEmpty(userName) || userRole is not ("manager" or "superadmin" or "hr"))
                return RedirectToPage("/Login");

            LoadWeredas();
            LoadMahberats();
            return Page();
        }

        public IActionResult OnPostAdd()
        {
            var userName = HttpContext.Session.GetString("UserName");
            if (string.IsNullOrEmpty(userName))
                return RedirectToPage("/Login");

            try
            {
                using var connection = new MySqlConnection(_connectionString);
                // Get wereda name if wereda_id provided
                if (WeredaId > 0)
                {
                    var wereda = connection.QueryFirstOrDefault<Wereda>("SELECT name FROM weredas WHERE id = @WeredaId", new { WeredaId });
                    if (wereda != null)
                    {
                        WeredaName = wereda.Name;
                    }
                }

                int newMahberatId = connection.ExecuteScalar<int>(@"
                    INSERT INTO mahberats
                        (name, wereda_id, wereda_name, sub_city_id, contact_person, phone, email, address, member_count, site_name, is_active, created_at, updated_at)
                    VALUES
                        (@Name, @WeredaId, @WeredaName, @SubCityId, @ContactPerson, @Phone, @Email, @Address, @MemberCount, @SiteName, @IsActive, NOW(), NOW());
                    SELECT LAST_INSERT_ID();",
                    new
                    {
                        Name,
                        WeredaId,
                        WeredaName,
                        SubCityId = SubCityId.HasValue && SubCityId.Value > 0 ? SubCityId : null,
                        ContactPerson,
                        Phone,
                        Email,
                        Address,
                        MemberCount,
                        SiteName,
                        IsActive
                    });

                string cleanEmail = (Email ?? "").Trim();
                if (CreateAccount && newMahberatId > 0 && !string.IsNullOrWhiteSpace(cleanEmail))
                {
                    var existingUser = connection.QueryFirstOrDefault<dynamic>(
                        "SELECT id FROM users WHERE LOWER(TRIM(email)) = LOWER(TRIM(@Email)) LIMIT 1",
                        new { Email = cleanEmail });
                    int userIdToLink;
                    if (existingUser == null)
                    {
                        string pwd = string.IsNullOrWhiteSpace(PortalPassword) ? "Yeka@1234" : PortalPassword.Trim();
                        string repName = string.IsNullOrWhiteSpace(ContactPerson) ? Name.Trim() : ContactPerson.Trim();
                        userIdToLink = connection.ExecuteScalar<int>(@"
                            INSERT INTO users
                                (name, email, password, role, phone, address, sub_city_id, mahberat_id, is_active, is_mobile, is_default_password, created_at, updated_at)
                            VALUES
                                (@Name, @Email, @Pwd, 'WeredaMahberat', @Phone, @Address, @SubCityId, @Mid, @Act, 1, 1, NOW(), NOW());
                            SELECT LAST_INSERT_ID();",
                            new
                            {
                                Name = repName,
                                Email = cleanEmail,
                                Pwd = pwd,
                                Phone = string.IsNullOrWhiteSpace(Phone) ? null : Phone.Trim(),
                                Address = Address ?? "",
                                SubCityId = SubCityId.HasValue && SubCityId.Value > 0 ? SubCityId : null,
                                Mid = newMahberatId,
                                Act = IsActive ? 1 : 0
                            });
                    }
                    else
                    {
                        userIdToLink = Convert.ToInt32(existingUser.id);
                        connection.Execute(
                            "UPDATE users SET mahberat_id = @Mid, role = 'WeredaMahberat', is_mobile = 1, updated_at = NOW() WHERE id = @Uid",
                            new { Mid = newMahberatId, Uid = userIdToLink });
                    }
                    connection.Execute(
                        "UPDATE mahberats SET user_id = @Uid, updated_at = NOW() WHERE id = @Mid",
                        new { Uid = userIdToLink, Mid = newMahberatId });
                }

                SuccessMessage = "Mahberat added successfully!";
            }
            catch (Exception ex)
            {
                ErrorMessage = "Error adding mahberat: " + ex.Message;
            }

            LoadMahberats();
            return RedirectToPage();
        }

        public IActionResult OnPostUpdate()
        {
            var userName = HttpContext.Session.GetString("UserName");
            if (string.IsNullOrEmpty(userName))
                return RedirectToPage("/Login");

            try
            {
                using var connection = new MySqlConnection(_connectionString);
                // Get wereda name if wereda_id provided
                if (WeredaId > 0)
                {
                    var wereda = connection.QueryFirstOrDefault<Wereda>("SELECT name FROM weredas WHERE id = @WeredaId", new { WeredaId });
                    if (wereda != null)
                    {
                        WeredaName = wereda.Name;
                    }
                }

                connection.Execute(
                    @"UPDATE mahberats
                      SET name = @Name, wereda_id = @WeredaId, wereda_name = @WeredaName,
                          sub_city_id = COALESCE(@SubCityId, sub_city_id),
                          contact_person = @ContactPerson, phone = @Phone, email = @Email,
                          address = @Address, member_count = @MemberCount, site_name = @SiteName,
                          is_active = @IsActive, updated_at = NOW()
                      WHERE id = @Id",
                    new
                    {
                        Id, Name, WeredaId, WeredaName,
                        SubCityId = SubCityId.HasValue && SubCityId.Value > 0 ? SubCityId : null,
                        ContactPerson, Phone, Email, Address, MemberCount, SiteName, IsActive
                    });
                SuccessMessage = "Mahberat updated successfully!";
            }
            catch (Exception ex)
            {
                ErrorMessage = "Error updating mahberat: " + ex.Message;
            }

            LoadMahberats();
            return RedirectToPage();
        }

        public IActionResult OnPostDelete(int id)
        {
            var userName = HttpContext.Session.GetString("UserName");
            if (string.IsNullOrEmpty(userName))
                return RedirectToPage("/Login");

            try
            {
                using var connection = new MySqlConnection(_connectionString);
                connection.Execute("DELETE FROM mahberats WHERE id = @Id", new { Id = id });
                SuccessMessage = "Mahberat deleted successfully!";
            }
            catch (Exception ex)
            {
                ErrorMessage = "Error deleting mahberat: " + ex.Message;
            }

            LoadMahberats();
            return RedirectToPage();
        }

        private void LoadWeredas()
        {
            try
            {
                using var connection = new MySqlConnection(_connectionString);
                Weredas = connection.Query<Wereda>("SELECT * FROM weredas WHERE is_active = 1 ORDER BY name ASC").ToList();
                SubCities = connection.Query<dynamic>("SELECT id, name FROM sub_cities WHERE is_active = 1 ORDER BY name ASC").ToList();
            }
            catch { }
        }

        // ── AJAX: Get Drivers for Mahberat ────────────────────────────────
        public IActionResult OnGetDrivers(int mahberatId)
        {
            using var db = new MySqlConnection(_connectionString);
            var drivers = db.Query<dynamic>(@"
                SELECT u.id, u.name, u.email, u.phone, u.role, u.is_active,
                       COALESCE(MAX(v.plate_number), '') AS plate_number,
                       COALESCE(MAX(v.vehicle_type), '') AS vehicle_type
                FROM users u
                LEFT JOIN vehicles v ON (v.driver_user_id = u.id OR v.driver_id = u.id)
                WHERE u.mahberat_id = @Mid
                  AND LOWER(TRIM(u.role)) IN ('driver', 'mahberat_driver', 'wereda_driver')
                GROUP BY u.id, u.name, u.email, u.phone, u.role, u.is_active
                ORDER BY u.name ASC", new { Mid = mahberatId }).ToList();

            var availableDrivers = db.Query<dynamic>(@"
                SELECT u.id, u.name, u.email, u.phone, u.role
                FROM users u
                WHERE (u.mahberat_id IS NULL OR u.mahberat_id = 0)
                  AND (u.outsource_company_id IS NULL OR u.outsource_company_id = 0)
                  AND (u.private_company_id IS NULL OR u.private_company_id = 0)
                  AND LOWER(TRIM(u.role)) IN ('driver', 'mahberat_driver', 'wereda_driver')
                  AND u.is_active = 1
                ORDER BY u.name ASC").ToList();

            var vehicles = db.Query<dynamic>(@"
                SELECT id, plate_number, vehicle_type, vehicle_category,
                       COALESCE(driver_user_id, 0) AS driver_user_id,
                       COALESCE(driver_name, '') AS driver_name
                FROM vehicles
                WHERE status != 'Maintenance'
                ORDER BY plate_number ASC").ToList();

            var mahberatName = db.ExecuteScalar<string>("SELECT name FROM mahberats WHERE id = @Id", new { Id = mahberatId }) ?? "Mahberat";
            return new JsonResult(new { success = true, mahberatName, drivers, availableDrivers, vehicles });
        }

        public IActionResult OnPostLinkDriver([FromForm] int mahberatId, [FromForm] int? driverUserId, [FromForm] List<int>? driverUserIds)
        {
            var ids = new HashSet<int>();
            if (driverUserId.HasValue && driverUserId.Value > 0) ids.Add(driverUserId.Value);
            if (driverUserIds != null) foreach (var id in driverUserIds.Where(x => x > 0)) ids.Add(id);

            if (mahberatId <= 0 || ids.Count == 0)
                return new JsonResult(new { success = false, message = "Select one or more drivers to link." });

            using var db = new MySqlConnection(_connectionString);
            db.Execute(@"
                UPDATE users
                SET mahberat_id = @Mid, role = 'driver', is_mobile = 1, updated_at = NOW()
                WHERE id IN @UserIds", new { Mid = mahberatId, UserIds = ids.ToArray() });

            return new JsonResult(new { success = true, message = $"{ids.Count} driver(s) linked to Mahberat." });
        }

        public IActionResult OnPostCreateAndLinkDriver(
            [FromForm] int mahberatId,
            [FromForm] string name,
            [FromForm] string email,
            [FromForm] string? phone,
            [FromForm] string? password,
            [FromForm] int? subCityId,
            [FromForm] int? vehicleId)
        {
            string cleanName = (name ?? "").Trim();
            string cleanEmail = (email ?? "").Trim();
            if (mahberatId <= 0 || string.IsNullOrWhiteSpace(cleanName) || string.IsNullOrWhiteSpace(cleanEmail))
                return new JsonResult(new { success = false, message = "Driver name and login username/email are required." });

            using var db = new MySqlConnection(_connectionString);
            var existing = db.QueryFirstOrDefault<dynamic>(
                "SELECT id FROM users WHERE LOWER(TRIM(email)) = LOWER(TRIM(@Email)) LIMIT 1",
                new { Email = cleanEmail });
            if (existing != null)
                return new JsonResult(new { success = false, message = $"Email '{cleanEmail}' is already registered." });

            string pwd = string.IsNullOrWhiteSpace(password) ? "Yeka@1234" : password.Trim();
            int? scId = subCityId.HasValue && subCityId.Value > 0 ? subCityId.Value : null;

            int newDriverId = db.ExecuteScalar<int>(@"
                INSERT INTO users
                    (name, email, password, role, phone, sub_city_id, mahberat_id, is_active, is_mobile, is_default_password, created_at, updated_at)
                VALUES
                    (@Name, @Email, @Password, 'driver', @Phone, @SubCityId, @Mid, 1, 1, 1, NOW(), NOW());
                SELECT LAST_INSERT_ID();",
                new
                {
                    Name = cleanName,
                    Email = cleanEmail,
                    Password = pwd,
                    Phone = string.IsNullOrWhiteSpace(phone) ? null : phone.Trim(),
                    SubCityId = scId,
                    Mid = mahberatId
                });

            if (vehicleId.HasValue && vehicleId.Value > 0)
            {
                db.Execute(@"
                    UPDATE vehicles
                    SET driver_id = @Uid, driver_name = @Name, driver_user_id = @Uid, mahberat_id = @Mid, status = 'Assigned', updated_at = NOW()
                    WHERE id = @Vid",
                    new { Uid = newDriverId, Name = cleanName, Mid = mahberatId, Vid = vehicleId.Value });
            }

            return new JsonResult(new { success = true, message = $"Registered & linked '{cleanName}' to Mahberat." });
        }

        public IActionResult OnPostUnlinkDriver([FromForm] int mahberatId, [FromForm] int? driverUserId, [FromForm] List<int>? driverUserIds)
        {
            var ids = new HashSet<int>();
            if (driverUserId.HasValue && driverUserId.Value > 0) ids.Add(driverUserId.Value);
            if (driverUserIds != null) foreach (var id in driverUserIds.Where(x => x > 0)) ids.Add(id);

            if (mahberatId <= 0 || ids.Count == 0)
                return new JsonResult(new { success = false, message = "Select one or more drivers to remove." });
            using var db = new MySqlConnection(_connectionString);
            db.Execute("UPDATE users SET mahberat_id = NULL, updated_at = NOW() WHERE id IN @Uids AND mahberat_id = @Mid",
                new { Uids = ids.ToArray(), Mid = mahberatId });
            return new JsonResult(new { success = true, message = $"{ids.Count} driver(s) removed from Mahberat." });
        }

        private void LoadMahberats()
        {
            try
            {
                using var connection = new MySqlConnection(_connectionString);
                Mahberats = connection.Query<Mahberat>(@"
                    SELECT 
                        m.id AS Id, 
                        m.name AS Name, 
                        m.wereda_id AS WeredaId, 
                        m.wereda_name AS WeredaName, 
                        m.contact_person AS ContactPerson, 
                        m.phone AS Phone, 
                        m.email AS Email, 
                        m.address AS Address, 
                        m.sub_city_id AS SubCityId,
                        COALESCE(m.member_count, 0) AS MemberCount,
                        COALESCE(m.site_name, '') AS SiteName,
                        (SELECT COUNT(*) FROM users u WHERE u.mahberat_id = m.id AND u.is_active = 1 AND LOWER(TRIM(u.role)) IN ('driver', 'mahberat_driver', 'wereda_driver')) AS DriverCount,
                        m.is_active AS IsActive, 
                        m.created_at AS CreatedAt, 
                        m.updated_at AS UpdatedAt 
                    FROM mahberats m
                    ORDER BY m.name ASC").ToList();
            }
            catch (Exception ex)
            {
                ErrorMessage = "Error loading mahberats: " + ex.Message;
            }
        }
    }
}