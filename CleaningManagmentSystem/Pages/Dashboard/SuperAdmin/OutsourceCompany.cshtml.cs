using Microsoft.AspNetCore.Mvc;
using MySqlConnector;
using Dapper;

namespace CleaningManagmentSystem.Pages.Dashboard.SuperAdmin
{
    public class OutsourceCompanyModel : SuperAdminPageBase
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
        public string ErrorMessage { get; set; } = "";
        public string SuccessMessage { get; set; } = "";

        public OutsourceCompanyModel(IConfiguration configuration)
        {
            _connectionString = configuration.GetConnectionString("DefaultConnection") ?? "";
        }

        public IActionResult OnGet()
        {
            Console.WriteLine("[OutsourceCompany] OnGet called");

            var guard = RequireAdminAccess(); if (guard != null) return guard;

            LoadCompanies();
            return Page();
        }

        public IActionResult OnPost()
        {
            Console.WriteLine($"[OutsourceCompany] OnPost called with action");

            var guard = RequireAdminAccess(); if (guard != null) return guard;

            var action = Request.Form["action"];

            try
            {
                using var connection = new MySqlConnection(_connectionString);
                SubCities = connection.Query<dynamic>(
                    "SELECT id, name FROM sub_cities WHERE is_active = 1 ORDER BY name ASC").ToList();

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
                string query = @"SELECT 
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
                                    oc.created_at AS CreatedAt,
                                    oc.updated_at AS UpdatedAt,
                                    (SELECT COUNT(*) FROM users u WHERE u.outsource_company_id = oc.id AND u.is_active = 1) AS DriverCount
                                FROM outsource_companies oc
                                ORDER BY oc.id DESC";

                if (!string.IsNullOrEmpty(SearchQuery))
                {
                    query = @"SELECT 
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
                                 oc.created_at AS CreatedAt,
                                 oc.updated_at AS UpdatedAt,
                                 (SELECT COUNT(*) FROM users u WHERE u.outsource_company_id = oc.id AND u.is_active = 1) AS DriverCount
                              FROM outsource_companies oc
                              WHERE oc.company_name LIKE @Search
                                 OR oc.contact_person LIKE @Search
                                 OR oc.phone LIKE @Search
                                 OR oc.email LIKE @Search
                              ORDER BY oc.id DESC";
                    Companies = connection.Query<OutsourceCompany>(query, new { Search = $"%{SearchQuery}%" }).ToList();
                }
                else
                {
                    Companies = connection.Query<OutsourceCompany>(query).ToList();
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
            var guard = RequireAdminAccess(); if (guard != null) return guard;
            using var db = new MySqlConnection(_connectionString);
            var drivers = db.Query<dynamic>(@"
                SELECT 
                    u.id, u.name, u.email, u.phone, u.role, u.is_active,
                    v.plate_number, v.vehicle_type
                FROM users u
                LEFT JOIN vehicles v ON (v.driver_user_id = u.id OR v.driver_id = u.id)
                WHERE u.outsource_company_id = @Cid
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

            var companyName = db.ExecuteScalar<string>("SELECT company_name FROM outsource_companies WHERE id = @Id", new { Id = companyId }) ?? "Company";

            return new JsonResult(new { success = true, companyName, drivers, availableDrivers });
        }

        // ── Link Driver to Company ────────────────────────────────────────
        public IActionResult OnPostLinkDriver([FromForm] int companyId, [FromForm] int driverUserId)
        {
            var guard = RequireAdminAccess(); if (guard != null) return guard;
            if (companyId <= 0 || driverUserId <= 0)
                return new JsonResult(new { success = false, message = "Invalid company or driver ID." });

            using var db = new MySqlConnection(_connectionString);
            db.Execute(@"
                UPDATE users 
                SET outsource_company_id = @CompanyId,
                    role = CASE WHEN role = 'driver' THEN 'outsource_driver' ELSE role END,
                    is_mobile = 1,
                    updated_at = NOW()
                WHERE id = @UserId",
                new { CompanyId = companyId, UserId = driverUserId });

            return new JsonResult(new { success = true, message = "Driver linked successfully." });
        }

        // ── Unlink Driver from Company ────────────────────────────────────
        public IActionResult OnPostUnlinkDriver([FromForm] int companyId, [FromForm] int driverUserId)
        {
            var guard = RequireAdminAccess(); if (guard != null) return guard;
            if (companyId <= 0 || driverUserId <= 0)
                return new JsonResult(new { success = false, message = "Invalid company or driver ID." });

            using var db = new MySqlConnection(_connectionString);
            db.Execute(@"
                UPDATE users 
                SET outsource_company_id = NULL,
                    updated_at = NOW()
                WHERE id = @UserId AND outsource_company_id = @CompanyId",
                new { UserId = driverUserId, CompanyId = companyId });

            return new JsonResult(new { success = true, message = "Driver unlinked successfully." });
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

            string cleanEmail = (Email ?? "").Trim();
            if (newCompanyId > 0 && !string.IsNullOrWhiteSpace(cleanEmail))
            {
                var existingUser = connection.QueryFirstOrDefault<dynamic>(
                    "SELECT id, role FROM users WHERE LOWER(TRIM(email)) = LOWER(TRIM(@Email)) LIMIT 1",
                    new { Email = cleanEmail });
                bool active = !string.Equals(Status, "Inactive", StringComparison.OrdinalIgnoreCase);
                int? portalUserId = null;
                if (existingUser == null)
                {
                    string pwd = string.IsNullOrWhiteSpace(PortalPassword) ? "Yeka@1234" : PortalPassword.Trim();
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
                            Cid = newCompanyId,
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
                            new { Cid = newCompanyId, Act = active ? 1 : 0, Uid = portalUserId.Value });
                    }
                }
                if (portalUserId.HasValue && portalUserId.Value > 0)
                {
                    connection.Execute(
                        "UPDATE outsource_companies SET user_id = @Uid, updated_at = NOW() WHERE id = @Cid",
                        new { Uid = portalUserId.Value, Cid = newCompanyId });
                }
            }

            Console.WriteLine($"[OutsourceCompany] Created: {CompanyName} (ID={newCompanyId})");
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
                ServicesProvided
            });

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
        public int DriverCount { get; set; }
        public DateTime? CreatedAt { get; set; }
        public DateTime? UpdatedAt { get; set; }
    }
}
