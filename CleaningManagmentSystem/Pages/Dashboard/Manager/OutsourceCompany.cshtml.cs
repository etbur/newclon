using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using MySqlConnector;
using Dapper;

namespace CleaningManagmentSystem.Pages.Dashboard.Manager
{
    public class OutsourceCompanyModel : PageModel
    {
        private readonly string _connectionString;

        [BindProperty]
        public int Id { get; set; }

        [BindProperty]
        public string CompanyName { get; set; } = "";

        [BindProperty]
        public string ContactPerson { get; set; } = "";

        [BindProperty]
        public string Phone { get; set; } = "";

        [BindProperty]
        public string Email { get; set; } = "";

        [BindProperty]
        public string LicenseNumber { get; set; } = "";

        [BindProperty]
        public DateTime? ContractStartDate { get; set; }

        [BindProperty]
        public DateTime? ContractEndDate { get; set; }

        [BindProperty]
        public string Status { get; set; } = "Active";

        [BindProperty]
        public string ServicesProvided { get; set; } = "";

        [BindProperty]
        public string PortalPassword { get; set; } = "Yeka@1234";

        [BindProperty]
        public int? SubCityId { get; set; }

        [BindProperty]
        public int MemberCount { get; set; } = 0;

        [BindProperty]
        public string SiteName { get; set; } = "";

        [BindProperty]
        public string SearchQuery { get; set; } = "";

        public List<OutsourceCompany> Companies { get; set; } = new();
        public List<dynamic> SubCities { get; set; } = new();
        public List<dynamic> Vehicles { get; set; } = new();
        public string ErrorMessage { get; set; } = "";
        public string SuccessMessage { get; set; } = "";

        public OutsourceCompanyModel(IConfiguration configuration)
        {
            _connectionString = configuration.GetConnectionString("DefaultConnection") ?? "";
        }

        public IActionResult OnGet()
        {
            var role = (HttpContext.Session.GetString("UserRole") ?? "").ToLower();
            if (string.IsNullOrEmpty(HttpContext.Session.GetString("UserName")) ||
                role is not ("manager" or "superadmin" or "hr" or "outsource" or "devadmin"))
                return RedirectToPage("/Login");

            LoadCompanies();
            return Page();
        }

        public IActionResult OnPost()
        {
            var role = (HttpContext.Session.GetString("UserRole") ?? "").ToLower();
            if (string.IsNullOrEmpty(HttpContext.Session.GetString("UserName")) ||
                role is not ("manager" or "superadmin" or "hr" or "outsource" or "devadmin"))
                return RedirectToPage("/Login");

            var action = Request.Form["action"];

            try
            {
                using var connection = new MySqlConnection(_connectionString);

                if (action == "create")
                {
                    CreateCompany(connection);
                    SuccessMessage = "Company created successfully!";
                }
                else if (action == "update")
                {
                    UpdateCompany(connection);
                    SuccessMessage = "Company updated successfully!";
                }
                else if (action == "delete")
                {
                    DeleteCompany(connection);
                    SuccessMessage = "Company deleted successfully!";
                }
                else if (action == "toggle")
                {
                    ToggleStatus(connection);
                    SuccessMessage = "Status updated successfully!";
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[OutsourceCompany] Database error: {ex.Message}");
                ErrorMessage = $"Error: {ex.Message}";
            }

            LoadCompanies();
            return Page();
        }

        private void LoadCompanies()
        {
            try
            {
                using var connection = new MySqlConnection(_connectionString);
                SubCities = connection.Query<dynamic>(
                    "SELECT id, name FROM sub_cities WHERE is_active = 1 ORDER BY name ASC").ToList();
                Vehicles = connection.Query<dynamic>(@"
                    SELECT id, plate_number AS plate, vehicle_type AS vehicleType,
                           vehicle_category AS vehicleCategory,
                           COALESCE(driver_user_id, 0) AS driverUserId,
                           COALESCE(driver_name, '') AS driverName
                    FROM vehicles
                    WHERE status != 'Maintenance'
                    ORDER BY plate_number ASC").ToList();

                string driverFilter = "AND LOWER(TRIM(u.role)) IN ('outsource_driver', 'outsource driver', 'outsourcedriver')";
                string baseQuery = $@"SELECT 
                                    oc.id AS Id,
                                    oc.company_name AS CompanyName,
                                    oc.contact_person AS ContactPerson,
                                    oc.phone AS Phone,
                                    oc.email AS Email,
                                    oc.license_number AS LicenseNumber,
                                    oc.contract_start_date AS ContractStartDate,
                                    oc.contract_end_date AS ContractEndDate,
                                    oc.status AS Status,
                                    oc.services_provided AS ServicesProvided,
                                    oc.sub_city_id AS SubCityId,
                                    COALESCE(oc.member_count, 0) AS MemberCount,
                                    COALESCE(oc.site_name, '') AS SiteName,
                                    oc.user_id AS PortalUserId,
                                    COALESCE((SELECT u2.email FROM users u2
                                              WHERE (u2.id = oc.user_id OR u2.outsource_company_id = oc.id)
                                                AND LOWER(TRIM(u2.role)) IN ('outsource','outsource_company','outsourcecompanyrep')
                                              ORDER BY u2.id ASC LIMIT 1), '') AS PortalEmail,
                                    oc.created_at AS CreatedAt,
                                    oc.updated_at AS UpdatedAt,
                                    (SELECT COUNT(*) FROM users u WHERE u.outsource_company_id = oc.id AND u.is_active = 1 {driverFilter}) AS DriverCount
                                FROM outsource_companies oc
                                INNER JOIN (
                                    SELECT MIN(id) AS canonical_id
                                    FROM outsource_companies
                                    WHERE company_name IS NOT NULL AND TRIM(company_name) != ''
                                    GROUP BY LOWER(TRIM(company_name))
                                ) d ON oc.id = d.canonical_id";

                if (!string.IsNullOrEmpty(SearchQuery))
                {
                    string searchSql = baseQuery + @"
                              WHERE oc.company_name LIKE @Search
                                 OR oc.contact_person LIKE @Search
                                 OR oc.phone LIKE @Search
                                 OR oc.email LIKE @Search
                              ORDER BY oc.id DESC";
                    Companies = connection.Query<OutsourceCompany>(searchSql, new { Search = $"%{SearchQuery}%" }).ToList();
                }
                else
                {
                    Companies = connection.Query<OutsourceCompany>(baseQuery + " ORDER BY oc.id DESC").ToList();
                }

                Console.WriteLine($"[OutsourceCompany] Loaded {Companies.Count} companies");
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[OutsourceCompany] Load error: {ex.Message}");
                ErrorMessage = "Error loading companies.";
            }
        }

        // ── AJAX: Get Drivers for Company ──────────────────────────────────
        public IActionResult OnGetDrivers(int companyId)
        {
            using var db = new MySqlConnection(_connectionString);
            var drivers = db.Query<dynamic>(@"
                SELECT 
                    u.id, u.name, u.email, u.phone, u.role, u.is_active,
                    COALESCE(MAX(v.plate_number), '') AS plate_number,
                    COALESCE(MAX(v.vehicle_type), '') AS vehicle_type
                FROM users u
                LEFT JOIN vehicles v ON (v.driver_user_id = u.id OR v.driver_id = u.id)
                WHERE u.outsource_company_id = @Cid
                  AND LOWER(TRIM(u.role)) IN ('outsource_driver', 'outsource driver', 'outsourcedriver')
                GROUP BY u.id, u.name, u.email, u.phone, u.role, u.is_active
                ORDER BY u.name ASC",
                new { Cid = companyId }).ToList();

            var availableDrivers = db.Query<dynamic>(@"
                SELECT u.id, u.name, u.email, u.phone, u.role
                FROM users u
                WHERE (u.outsource_company_id IS NULL OR u.outsource_company_id = 0)
                  AND (u.private_company_id IS NULL OR u.private_company_id = 0)
                  AND (u.mahberat_id IS NULL OR u.mahberat_id = 0)
                  AND LOWER(TRIM(u.role)) IN ('outsource_driver', 'outsource driver', 'outsourcedriver')
                  AND u.is_active = 1
                ORDER BY u.name ASC").ToList();

            var vehicles = db.Query<dynamic>(@"
                SELECT id, plate_number, vehicle_type, vehicle_category,
                       COALESCE(driver_user_id, 0) AS driver_user_id,
                       COALESCE(driver_name, '') AS driver_name
                FROM vehicles
                WHERE status != 'Maintenance'
                ORDER BY plate_number ASC").ToList();

            var companyName = db.ExecuteScalar<string>("SELECT company_name FROM outsource_companies WHERE id = @Id", new { Id = companyId }) ?? "Company";

            return new JsonResult(new { success = true, companyName, drivers, availableDrivers, vehicles });
        }

        // ── Link One or More Existing Drivers to Company ───────────────────
        public IActionResult OnPostLinkDriver([FromForm] int companyId, [FromForm] int? driverUserId, [FromForm] List<int>? driverUserIds)
        {
            var ids = new HashSet<int>();
            if (driverUserId.HasValue && driverUserId.Value > 0) ids.Add(driverUserId.Value);
            if (driverUserIds != null)
            {
                foreach (var id in driverUserIds.Where(x => x > 0)) ids.Add(id);
            }

            if (companyId <= 0 || ids.Count == 0)
                return new JsonResult(new { success = false, message = "Select one or more drivers to link." });

            using var db = new MySqlConnection(_connectionString);
            db.Execute(@"
                UPDATE users 
                SET outsource_company_id = @CompanyId,
                    role = CASE WHEN LOWER(TRIM(role)) IN ('driver', 'outsource driver', 'outsourcedriver') THEN 'outsource_driver' ELSE role END,
                    is_mobile = 1,
                    updated_at = NOW()
                WHERE id IN @UserIds
                  AND LOWER(TRIM(role)) NOT IN ('outsource', 'outsource_company', 'outsourcecompanyrep')",
                new { CompanyId = companyId, UserIds = ids.ToArray() });

            string msg = ids.Count == 1
                ? "Driver linked to outsource company successfully."
                : $"{ids.Count} drivers linked to outsource company successfully.";
            return new JsonResult(new { success = true, message = msg });
        }

        // ── Register & Link a New Driver Directly to Company ───────────────
        public IActionResult OnPostCreateAndLinkDriver(
            [FromForm] int companyId,
            [FromForm] string name,
            [FromForm] string email,
            [FromForm] string? phone,
            [FromForm] string? password,
            [FromForm] int? subCityId,
            [FromForm] int? vehicleId)
        {
            string cleanName = (name ?? "").Trim();
            string cleanEmail = (email ?? "").Trim();
            if (companyId <= 0 || string.IsNullOrWhiteSpace(cleanName) || string.IsNullOrWhiteSpace(cleanEmail))
                return new JsonResult(new { success = false, message = "Driver name and email are required." });

            using var db = new MySqlConnection(_connectionString);
            var existing = db.QueryFirstOrDefault<dynamic>(
                "SELECT id, role FROM users WHERE LOWER(TRIM(email)) = LOWER(TRIM(@Email)) LIMIT 1",
                new { Email = cleanEmail });
            if (existing != null)
                return new JsonResult(new { success = false, message = $"Email '{cleanEmail}' is already registered." });

            string pwd = string.IsNullOrWhiteSpace(password) ? "123456" : password.Trim();
            int? scId = subCityId.HasValue && subCityId.Value > 0 ? subCityId.Value : null;

            int newDriverId = db.ExecuteScalar<int>(@"
                INSERT INTO users
                    (name, email, password, role, phone, sub_city_id, outsource_company_id, is_active, is_mobile, is_default_password, created_at, updated_at)
                VALUES
                    (@Name, @Email, @Password, 'outsource_driver', @Phone, @SubCityId, @CompanyId, 1, 1, 1, NOW(), NOW());
                SELECT LAST_INSERT_ID();",
                new
                {
                    Name = cleanName,
                    Email = cleanEmail,
                    Password = pwd,
                    Phone = string.IsNullOrWhiteSpace(phone) ? null : phone.Trim(),
                    SubCityId = scId,
                    CompanyId = companyId
                });

            if (vehicleId.HasValue && vehicleId.Value > 0)
            {
                db.Execute(@"
                    UPDATE vehicles
                    SET driver_id = @Uid,
                        driver_name = @Name,
                        driver_user_id = @Uid,
                        status = 'Assigned',
                        updated_at = NOW()
                    WHERE id = @Vid",
                    new { Uid = newDriverId, Name = cleanName, Vid = vehicleId.Value });
            }

            return new JsonResult(new { success = true, message = $"Registered & linked '{cleanName}' to company." });
        }

        // ── Unlink Driver(s) from Company ─────────────────────────────────
        public IActionResult OnPostUnlinkDriver([FromForm] int companyId, [FromForm] int? driverUserId, [FromForm] List<int>? driverUserIds)
        {
            var ids = new HashSet<int>();
            if (driverUserId.HasValue && driverUserId.Value > 0) ids.Add(driverUserId.Value);
            if (driverUserIds != null) foreach (var id in driverUserIds.Where(x => x > 0)) ids.Add(id);

            if (companyId <= 0 || ids.Count == 0)
                return new JsonResult(new { success = false, message = "Select one or more drivers to remove." });

            using var db = new MySqlConnection(_connectionString);
            db.Execute(@"
                UPDATE users 
                SET outsource_company_id = NULL,
                    updated_at = NOW()
                WHERE id IN @UserIds AND outsource_company_id = @CompanyId",
                new { UserIds = ids.ToArray(), CompanyId = companyId });

            return new JsonResult(new { success = true, message = $"{ids.Count} driver(s) unlinked successfully." });
        }

        private void CreateCompany(MySqlConnection connection)
        {
            int newCompanyId = connection.ExecuteScalar<int>(@"
                INSERT INTO outsource_companies
                    (company_name, contact_person, phone, email, license_number, contract_start_date, contract_end_date, status, services_provided, sub_city_id, member_count, site_name, created_at, updated_at)
                VALUES
                    (@CompanyName, @ContactPerson, @Phone, @Email, @LicenseNumber, @ContractStartDate, @ContractEndDate, @Status, @ServicesProvided, @SubCityId, @MemberCount, @SiteName, NOW(), NOW());
                SELECT LAST_INSERT_ID();",
                new
                {
                    CompanyName,
                    ContactPerson,
                    Phone,
                    Email,
                    LicenseNumber,
                    ContractStartDate,
                    ContractEndDate,
                    Status,
                    ServicesProvided,
                    SubCityId = SubCityId.HasValue && SubCityId.Value > 0 ? SubCityId : null,
                    MemberCount,
                    SiteName
                });

            EnsureCompanyPortalAccount(connection, newCompanyId);
            Console.WriteLine($"[OutsourceCompany] Created: {CompanyName} (ID={newCompanyId})");
        }

        private void EnsureCompanyPortalAccount(MySqlConnection connection, int companyId)
        {
            string cleanEmail = (Email ?? "").Trim();
            if (companyId <= 0 || string.IsNullOrWhiteSpace(cleanEmail)) return;

            var existingUser = connection.QueryFirstOrDefault<dynamic>(
                "SELECT id, role FROM users WHERE LOWER(TRIM(email)) = LOWER(TRIM(@Email)) LIMIT 1",
                new { Email = cleanEmail });

            int? portalUserId = null;
            bool active = !string.Equals(Status, "Inactive", StringComparison.OrdinalIgnoreCase);

            if (existingUser == null)
            {
                string pwd = string.IsNullOrWhiteSpace(PortalPassword) ? "123456" : PortalPassword.Trim();
                string repName = string.IsNullOrWhiteSpace(ContactPerson) ? CompanyName.Trim() : ContactPerson.Trim();
                portalUserId = connection.ExecuteScalar<int>(@"
                    INSERT INTO users
                        (name, email, password, role, phone, sub_city_id, outsource_company_id, is_active, is_mobile, is_default_password, created_at, updated_at)
                    VALUES
                        (@Name, @Email, @Pwd, 'outsource', @Phone, @SubCityId, @Cid, @Act, 1, 1, NOW(), NOW());
                    SELECT LAST_INSERT_ID();",
                    new
                    {
                        Name = repName,
                        Email = cleanEmail,
                        Pwd = pwd,
                        Phone = string.IsNullOrWhiteSpace(Phone) ? null : Phone.Trim(),
                        SubCityId = SubCityId.HasValue && SubCityId.Value > 0 ? SubCityId : null,
                        Cid = companyId,
                        Act = active ? 1 : 0
                    });
            }
            else
            {
                string roleLower = (Convert.ToString(existingUser.role) ?? "").Trim().ToLowerInvariant();
                if (roleLower is "outsource" or "outsource_company" or "outsourcecompanyrep")
                {
                    portalUserId = Convert.ToInt32(existingUser.id);
                    connection.Execute(
                        "UPDATE users SET outsource_company_id = @Cid, is_active = @Act, is_mobile = 1, updated_at = NOW() WHERE id = @Uid",
                        new { Cid = companyId, Act = active ? 1 : 0, Uid = portalUserId.Value });
                }
            }

            if (portalUserId.HasValue && portalUserId.Value > 0)
            {
                connection.Execute(
                    "UPDATE outsource_companies SET user_id = @Uid, updated_at = NOW() WHERE id = @Cid",
                    new { Uid = portalUserId.Value, Cid = companyId });
            }
        }

        private void UpdateCompany(MySqlConnection connection)
        {
            string query = @"UPDATE outsource_companies
                            SET company_name = @CompanyName,
                                contact_person = @ContactPerson,
                                phone = @Phone,
                                email = @Email,
                                license_number = @LicenseNumber,
                                contract_start_date = @ContractStartDate,
                                contract_end_date = @ContractEndDate,
                                status = @Status,
                                services_provided = @ServicesProvided,
                                sub_city_id = COALESCE(@SubCityId, sub_city_id),
                                member_count = @MemberCount,
                                site_name = @SiteName,
                                updated_at = NOW()
                            WHERE id = @Id";

            connection.Execute(query, new
            {
                Id,
                CompanyName,
                ContactPerson,
                Phone,
                Email,
                LicenseNumber,
                ContractStartDate,
                ContractEndDate,
                Status,
                ServicesProvided,
                SubCityId = SubCityId.HasValue && SubCityId.Value > 0 ? SubCityId : null,
                MemberCount,
                SiteName
            });

            EnsureCompanyPortalAccount(connection, Id);
            Console.WriteLine($"[OutsourceCompany] Updated ID: {Id}");
        }

        private void DeleteCompany(MySqlConnection connection)
        {
            // Unlink any drivers and receipts before deleting company row
            try { connection.Execute("UPDATE users SET outsource_company_id = NULL WHERE outsource_company_id = @Id", new { Id }); } catch { }
            try { connection.Execute("UPDATE outsource_receipts SET company_id = NULL WHERE company_id = @Id", new { Id }); } catch { }
            connection.Execute("DELETE FROM outsource_companies WHERE id = @Id", new { Id });
            Console.WriteLine($"[OutsourceCompany] Deleted ID: {Id}");
        }

        private void ToggleStatus(MySqlConnection connection)
        {
            // Get current status
            var currentStatus = connection.QueryFirstOrDefault<string>(
                "SELECT status FROM outsource_companies WHERE id = @Id",
                new { Id });

            if (currentStatus == null)
            {
                throw new Exception("Company not found");
            }

            string newStatus = currentStatus == "Active" ? "Inactive" : "Active";
            string query = "UPDATE outsource_companies SET status = @Status, updated_at = NOW() WHERE id = @Id";
            connection.Execute(query, new { Status = newStatus, Id });
            Console.WriteLine($"[OutsourceCompany] Toggled status for ID: {Id} to {newStatus}");
        }
    }

    public class OutsourceCompany
    {
        public int Id { get; set; }
        public string CompanyName { get; set; } = "";
        public string ContactPerson { get; set; } = "";
        public string Phone { get; set; } = "";
        public string Email { get; set; } = "";
        public string LicenseNumber { get; set; } = "";
        public DateTime? ContractStartDate { get; set; }
        public DateTime? ContractEndDate { get; set; }
        public string Status { get; set; } = "Active";
        public string ServicesProvided { get; set; } = "";
        public int? SubCityId { get; set; }
        public int MemberCount { get; set; }
        public string SiteName { get; set; } = "";
        public int? PortalUserId { get; set; }
        public string PortalEmail { get; set; } = "";
        public int DriverCount { get; set; }
        public DateTime? CreatedAt { get; set; }
        public DateTime? UpdatedAt { get; set; }
    }
}
