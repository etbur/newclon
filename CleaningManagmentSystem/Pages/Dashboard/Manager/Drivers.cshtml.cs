using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using MySqlConnector;
using Dapper;
using CleaningManagmentSystem.Models;

namespace CleaningManagmentSystem.Pages.Dashboard.Manager
{
    /// <summary>
    /// Driver roster & management — shows all app users with driver roles,
    /// their category (Government / Outsource / Private / Mahberate / Other),
    /// company/mahberat link, assigned vehicle, sub-city, and HR license info,
    /// with inline table Edit and Active/Inactive status actions.
    /// </summary>
    [IgnoreAntiforgeryToken]
    public class DriversModel : PageModel
    {
        private readonly string _cs;
        public List<DriverRow> Drivers            { get; set; } = new();
        public List<dynamic>   Vehicles           { get; set; } = new();
        public List<dynamic>   OutsourceCompanies { get; set; } = new();
        public List<dynamic>   PrivateCompanies   { get; set; } = new();
        public List<dynamic>   Mahberats          { get; set; } = new();
        public List<dynamic>   SubCities          { get; set; } = new();

        public string ErrorMessage   { get; set; } = "";
        public string SuccessMessage { get; set; } = "";

        // Bound Edit Driver modal fields
        [BindProperty] public int       EditUserId           { get; set; }
        [BindProperty] public int?      EditLegacyDriverId   { get; set; }
        [BindProperty] public string    EditName             { get; set; } = "";
        [BindProperty] public string    EditEmail            { get; set; } = "";
        [BindProperty] public string?   EditPhone            { get; set; }
        [BindProperty] public string    EditRole             { get; set; } = "driver";
        [BindProperty] public int?      EditSubCityId        { get; set; }
        [BindProperty] public int?      EditOutsourceId      { get; set; }
        [BindProperty] public int?      EditPrivateId        { get; set; }
        [BindProperty] public int?      EditMahberatId       { get; set; }
        [BindProperty] public int?      EditVehicleId        { get; set; }
        [BindProperty] public string?   EditLicenseNumber    { get; set; }
        [BindProperty] public string?   EditLicenseType      { get; set; }
        [BindProperty] public DateTime? EditLicenseExpiry    { get; set; }
        [BindProperty] public bool      EditIsActive         { get; set; } = true;
        [BindProperty] public string?   CreatePassword       { get; set; }

        // Summary counts
        public int TotalDrivers     { get; set; }
        public int ActiveDrivers    { get; set; }
        public int GovDrivers       { get; set; }
        public int OutsourceDrivers { get; set; }
        public int PrivateDrivers   { get; set; }
        public int MahberatDrivers  { get; set; }
        public int OtherDrivers     { get; set; }
        public int WithVehicle      { get; set; }

        public DriversModel(IConfiguration cfg)
            => _cs = cfg.GetConnectionString("DefaultConnection") ?? "";

        private bool IsAuthorized()
        {
            var role = (HttpContext.Session.GetString("UserRole") ?? "").ToLower();
            return !string.IsNullOrEmpty(HttpContext.Session.GetString("UserName")) &&
                   role is "manager" or "superadmin" or "hr" or "citymanager" or "devadmin";
        }

        public IActionResult OnGet()
        {
            if (!IsAuthorized()) return RedirectToPage("/Login");

            SuccessMessage = TempData["Success"]?.ToString() ?? "";
            ErrorMessage   = TempData["Error"]?.ToString()   ?? "";
            Load();
            LoadLookups();
            return Page();
        }

        public IActionResult OnPostCreateDriver()
        {
            if (!IsAuthorized()) return RedirectToPage("/Login");
            try
            {
                string cleanName  = (EditName ?? "").Trim();
                string cleanEmail = (EditEmail ?? "").Trim();
                if (string.IsNullOrWhiteSpace(cleanName) || string.IsNullOrWhiteSpace(cleanEmail))
                {
                    TempData["Error"] = "Driver name and email are required.";
                    return RedirectToPage();
                }

                string canonicalRole = RoleHelper.NormalizeRole(EditRole);
                if (!RoleHelper.IsDriverRole(canonicalRole))
                    canonicalRole = "driver";

                using var db = new MySqlConnection(_cs);
                var emailTaken = db.QueryFirstOrDefault<int>(
                    "SELECT COUNT(*) FROM users WHERE LOWER(TRIM(email)) = LOWER(@Email)",
                    new { Email = cleanEmail });
                if (emailTaken > 0)
                {
                    TempData["Error"] = $"Email '{cleanEmail}' is already registered.";
                    return RedirectToPage();
                }

                string roleLower = canonicalRole.ToLowerInvariant();
                int? outId = roleLower == "outsource_driver" && EditOutsourceId > 0 ? EditOutsourceId : null;
                int? priId = roleLower is "private_driver" or "privatecompanyrep" && EditPrivateId > 0 ? EditPrivateId : null;
                int? mahId = roleLower == "driver" && EditMahberatId > 0 ? EditMahberatId : null;
                int? scId  = EditSubCityId.HasValue && EditSubCityId.Value > 0 ? EditSubCityId.Value : null;
                string pwd = string.IsNullOrWhiteSpace(CreatePassword) ? "123456" : CreatePassword.Trim();

                int newUserId = db.ExecuteScalar<int>(@"
                    INSERT INTO users
                        (name, email, password, role, phone, sub_city_id, outsource_company_id, private_company_id, mahberat_id, is_active, is_mobile, is_default_password, created_at, updated_at)
                    VALUES
                        (@Name, @Email, @Password, @Role, @Phone, @SubCityId, @OutId, @PriId, @MahId, @IsActive, 1, 1, NOW(), NOW());
                    SELECT LAST_INSERT_ID();",
                    new
                    {
                        Name      = cleanName,
                        Email     = cleanEmail,
                        Password  = pwd,
                        Role      = canonicalRole,
                        Phone     = string.IsNullOrWhiteSpace(EditPhone) ? null : EditPhone.Trim(),
                        SubCityId = scId,
                        OutId     = outId,
                        PriId     = priId,
                        MahId     = mahId,
                        IsActive  = EditIsActive ? 1 : 0
                    });

                if (EditVehicleId.HasValue && EditVehicleId.Value > 0)
                {
                    db.Execute(@"
                        UPDATE vehicles
                        SET driver_id      = @UserId,
                            driver_name    = @Name,
                            driver_user_id = @UserId,
                            status         = 'Assigned',
                            updated_at     = NOW()
                        WHERE id = @VehicleId",
                        new { UserId = newUserId, Name = cleanName, VehicleId = EditVehicleId.Value });
                }

                string? licNum  = string.IsNullOrWhiteSpace(EditLicenseNumber) ? null : EditLicenseNumber.Trim();
                string? licType = string.IsNullOrWhiteSpace(EditLicenseType)   ? null : EditLicenseType.Trim();
                if (licNum != null || licType != null || EditLicenseExpiry.HasValue)
                {
                    string hrCategory = canonicalRole switch
                    {
                        "outsource_driver"                      => "Outsource",
                        "private_driver" or "PrivateCompanyRep" => "Private",
                        "driver" when mahId.HasValue            => "Mahberate",
                        "driver"                                => "Government",
                        _                                       => "Other"
                    };
                    db.Execute(@"
                        INSERT INTO drivers (full_name, phone, email, license_number, license_type, license_expiry, driver_category, is_active)
                        VALUES (@Name, @Phone, @Email, @LicNum, @LicType, @LicExp, @Cat, @IsActive)",
                        new
                        {
                            Name     = cleanName,
                            Phone    = string.IsNullOrWhiteSpace(EditPhone) ? null : EditPhone.Trim(),
                            Email    = cleanEmail,
                            LicNum   = licNum,
                            LicType  = licType,
                            LicExp   = EditLicenseExpiry,
                            Cat      = hrCategory,
                            IsActive = EditIsActive ? 1 : 0
                        });
                }

                TempData["Success"] = $"Registered driver '{cleanName}' successfully.";
            }
            catch (Exception ex)
            {
                TempData["Error"] = "Could not register driver: " + ex.Message;
            }
            return RedirectToPage();
        }

        public IActionResult OnPostEditDriver()
        {
            if (!IsAuthorized()) return RedirectToPage("/Login");
            try
            {
                string cleanName  = (EditName ?? "").Trim();
                string cleanEmail = (EditEmail ?? "").Trim();
                if (EditUserId <= 0 || string.IsNullOrWhiteSpace(cleanName) || string.IsNullOrWhiteSpace(cleanEmail))
                {
                    TempData["Error"] = "Driver name and email are required.";
                    return RedirectToPage();
                }

                string canonicalRole = RoleHelper.NormalizeRole(EditRole);
                if (!RoleHelper.IsDriverRole(canonicalRole))
                    canonicalRole = "driver";

                using var db = new MySqlConnection(_cs);
                var existing = db.QueryFirstOrDefault<dynamic>(
                    $"SELECT id, name, email FROM users WHERE id = @Id AND role IN ({RoleHelper.DriverRolesSqlIn})",
                    new { Id = EditUserId });
                if (existing == null)
                {
                    TempData["Error"] = "Driver account not found.";
                    return RedirectToPage();
                }

                string oldEmail = (Convert.ToString(existing.email) ?? "").Trim();

                // Check email uniqueness against other users
                var emailTaken = db.QueryFirstOrDefault<int>(
                    "SELECT COUNT(*) FROM users WHERE LOWER(TRIM(email)) = LOWER(@Email) AND id != @Id",
                    new { Email = cleanEmail, Id = EditUserId });
                if (emailTaken > 0)
                {
                    TempData["Error"] = $"Email '{cleanEmail}' is already used by another account.";
                    return RedirectToPage();
                }

                // Resolve exclusive company/mahberat assignment based on canonical role
                string roleLower = canonicalRole.ToLowerInvariant();
                int? outId = roleLower == "outsource_driver" && EditOutsourceId > 0 ? EditOutsourceId : null;
                int? priId = roleLower is "private_driver" or "privatecompanyrep" && EditPrivateId > 0 ? EditPrivateId : null;
                int? mahId = roleLower == "driver" && EditMahberatId > 0 ? EditMahberatId : null;
                int? scId  = EditSubCityId.HasValue && EditSubCityId.Value > 0 ? EditSubCityId.Value : null;

                db.Execute(@"
                    UPDATE users
                    SET name                 = @Name,
                        email                = @Email,
                        phone                = @Phone,
                        role                 = @Role,
                        sub_city_id          = @SubCityId,
                        outsource_company_id = @OutId,
                        private_company_id   = @PriId,
                        mahberat_id          = @MahId,
                        is_active            = @IsActive,
                        updated_at           = NOW()
                    WHERE id = @Id",
                    new
                    {
                        Id        = EditUserId,
                        Name      = cleanName,
                        Email     = cleanEmail,
                        Phone     = string.IsNullOrWhiteSpace(EditPhone) ? null : EditPhone.Trim(),
                        Role      = canonicalRole,
                        SubCityId = scId,
                        OutId     = outId,
                        PriId     = priId,
                        MahId     = mahId,
                        IsActive  = EditIsActive ? 1 : 0
                    });

                // Clear this driver from any currently assigned vehicle first
                db.Execute(@"
                    UPDATE vehicles
                    SET driver_id      = NULL,
                        driver_name    = NULL,
                        driver_user_id = NULL,
                        status         = CASE WHEN status = 'Assigned' THEN 'Available' ELSE status END,
                        updated_at     = NOW()
                    WHERE driver_user_id = @UserId OR driver_id = @UserId",
                    new { UserId = EditUserId });

                // Assign selected vehicle if chosen
                if (EditVehicleId.HasValue && EditVehicleId.Value > 0)
                {
                    db.Execute(@"
                        UPDATE vehicles
                        SET driver_id      = @UserId,
                            driver_name    = @Name,
                            driver_user_id = @UserId,
                            status         = 'Assigned',
                            updated_at     = NOW()
                        WHERE id = @VehicleId",
                        new { UserId = EditUserId, Name = cleanName, VehicleId = EditVehicleId.Value });
                }

                // Sync HR legacy drivers table (license details + name/phone/email/category)
                string hrCategory = canonicalRole switch
                {
                    "outsource_driver"                       => "Outsource",
                    "private_driver" or "PrivateCompanyRep"  => "Private",
                    "driver" when mahId.HasValue             => "Mahberate",
                    "driver"                                 => "Government",
                    _                                        => "Other"
                };

                string? licNum  = string.IsNullOrWhiteSpace(EditLicenseNumber) ? null : EditLicenseNumber.Trim();
                string? licType = string.IsNullOrWhiteSpace(EditLicenseType)   ? null : EditLicenseType.Trim();

                int? legacyId = EditLegacyDriverId > 0 ? EditLegacyDriverId : null;
                if (!legacyId.HasValue && !string.IsNullOrEmpty(oldEmail))
                {
                    legacyId = db.QueryFirstOrDefault<int?>(
                        "SELECT id FROM drivers WHERE LOWER(TRIM(email)) = LOWER(@E) LIMIT 1",
                        new { E = oldEmail });
                }
                if (!legacyId.HasValue)
                {
                    legacyId = db.QueryFirstOrDefault<int?>(
                        "SELECT id FROM drivers WHERE LOWER(TRIM(email)) = LOWER(@E) LIMIT 1",
                        new { E = cleanEmail });
                }

                if (legacyId.HasValue)
                {
                    db.Execute(@"
                        UPDATE drivers
                        SET full_name       = @Name,
                            phone           = @Phone,
                            email           = @Email,
                            license_number  = @LicNum,
                            license_type    = @LicType,
                            license_expiry  = @LicExp,
                            driver_category = @Cat,
                            is_active       = @IsActive,
                            updated_at      = NOW()
                        WHERE id = @Id",
                        new
                        {
                            Id       = legacyId.Value,
                            Name     = cleanName,
                            Phone    = string.IsNullOrWhiteSpace(EditPhone) ? null : EditPhone.Trim(),
                            Email    = cleanEmail,
                            LicNum   = licNum,
                            LicType  = licType,
                            LicExp   = EditLicenseExpiry,
                            Cat      = hrCategory,
                            IsActive = EditIsActive ? 1 : 0
                        });
                }
                else if (licNum != null || licType != null || EditLicenseExpiry.HasValue)
                {
                    db.Execute(@"
                        INSERT INTO drivers (full_name, phone, email, license_number, license_type, license_expiry, driver_category, is_active)
                        VALUES (@Name, @Phone, @Email, @LicNum, @LicType, @LicExp, @Cat, @IsActive)",
                        new
                        {
                            Name     = cleanName,
                            Phone    = string.IsNullOrWhiteSpace(EditPhone) ? null : EditPhone.Trim(),
                            Email    = cleanEmail,
                            LicNum   = licNum,
                            LicType  = licType,
                            LicExp   = EditLicenseExpiry,
                            Cat      = hrCategory,
                            IsActive = EditIsActive ? 1 : 0
                        });
                }

                TempData["Success"] = $"Updated driver '{cleanName}' successfully.";
            }
            catch (Exception ex)
            {
                TempData["Error"] = "Could not update driver: " + ex.Message;
            }
            return RedirectToPage();
        }

        public IActionResult OnPostToggleStatus(int userId)
        {
            if (!IsAuthorized()) return RedirectToPage("/Login");
            try
            {
                using var db = new MySqlConnection(_cs);
                var drv = db.QueryFirstOrDefault<dynamic>(
                    $"SELECT id, name, email, is_active FROM users WHERE id = @Id AND role IN ({RoleHelper.DriverRolesSqlIn})",
                    new { Id = userId });
                if (drv == null)
                {
                    TempData["Error"] = "Driver not found.";
                    return RedirectToPage();
                }

                bool nextActive = !Convert.ToBoolean(drv.is_active ?? true);
                db.Execute("UPDATE users SET is_active = @Act, updated_at = NOW() WHERE id = @Id",
                    new { Act = nextActive ? 1 : 0, Id = userId });

                string email = (Convert.ToString(drv.email) ?? "").Trim();
                if (!string.IsNullOrEmpty(email))
                {
                    db.Execute("UPDATE drivers SET is_active = @Act, updated_at = NOW() WHERE LOWER(TRIM(email)) = LOWER(@E)",
                        new { Act = nextActive ? 1 : 0, E = email });
                }

                TempData["Success"] = $"Driver '{drv.name}' marked as {(nextActive ? "Active" : "Inactive")}.";
            }
            catch (Exception ex)
            {
                TempData["Error"] = "Could not update status: " + ex.Message;
            }
            return RedirectToPage();
        }

        public IActionResult OnPostDeleteDriver(int userId)
        {
            if (!IsAuthorized()) return RedirectToPage("/Login");
            try
            {
                using var db = new MySqlConnection(_cs);
                var drv = db.QueryFirstOrDefault<dynamic>(
                    $"SELECT id, name, email FROM users WHERE id = @Id AND role IN ({RoleHelper.DriverRolesSqlIn})",
                    new { Id = userId });
                if (drv == null)
                {
                    TempData["Error"] = "Driver not found.";
                    return RedirectToPage();
                }

                string email = (Convert.ToString(drv.email) ?? "").Trim();
                int tripCount = 0;
                try
                {
                    tripCount = db.ExecuteScalar<int>(
                        "SELECT COUNT(*) FROM transport_requests WHERE driver_id = @Id",
                        new { Id = userId });
                }
                catch { }

                if (tripCount > 0)
                {
                    db.Execute("UPDATE users SET is_active = 0, updated_at = NOW() WHERE id = @Id", new { Id = userId });
                    if (!string.IsNullOrEmpty(email))
                        db.Execute("UPDATE drivers SET is_active = 0, updated_at = NOW() WHERE LOWER(TRIM(email)) = LOWER(@E)", new { E = email });
                    TempData["Error"] = $"Driver '{drv.name}' has {tripCount} transport record(s) and cannot be permanently deleted; marked as Inactive instead.";
                    return RedirectToPage();
                }

                try { db.Execute("UPDATE vehicles SET driver_id = NULL WHERE driver_id = @Id", new { Id = userId }); } catch { }
                if (!string.IsNullOrEmpty(email))
                    try { db.Execute("DELETE FROM drivers WHERE LOWER(TRIM(email)) = LOWER(@E)", new { E = email }); } catch { }
                db.Execute("DELETE FROM users WHERE id = @Id", new { Id = userId });

                TempData["Success"] = $"Driver '{drv.name}' permanently deleted.";
            }
            catch (Exception ex)
            {
                TempData["Error"] = "Could not delete driver: " + ex.Message;
            }
            return RedirectToPage();
        }

        private void Load()
        {
            try
            {
                using var db = new MySqlConnection(_cs);
                Drivers = db.Query<DriverRow>($@"
                    SELECT
                        u.id                        AS UserId,
                        u.name                      AS Name,
                        u.email                     AS Email,
                        COALESCE(u.phone, '')       AS Phone,
                        u.role                      AS Role,
                        u.is_active                 AS IsActive,
                        COALESCE(u.sub_city_id, 0)  AS SubCityId,
                        COALESCE(sc.name, '')       AS SubCityName,
                        {RoleHelper.DriverCategorySqlCase("u")} AS Category,
                        COALESCE(oc.company_name, pc.company_name, m.name, '') AS LinkedName,
                        COALESCE(u.outsource_company_id, 0) AS OutsourceCompanyId,
                        COALESCE(u.private_company_id,   0) AS PrivateCompanyId,
                        COALESCE(u.mahberat_id,          0) AS MahberatId,
                        v.id                        AS VehicleId,
                        v.plate_number              AS VehiclePlate,
                        v.vehicle_type              AS VehicleType,
                        v.vehicle_category          AS VehicleCategory,
                        v.status                    AS VehicleStatus,
                        d.id                        AS LegacyDriverId,
                        d.license_number            AS LicenseNumber,
                        d.license_type              AS LicenseType,
                        d.license_expiry            AS LicenseExpiry,
                        e.employee_code             AS EmpCode
                    FROM users u
                    LEFT JOIN sub_cities                 sc ON sc.id = u.sub_city_id
                    LEFT JOIN outsource_companies        oc ON oc.id = u.outsource_company_id
                    LEFT JOIN private_cleaning_companies pc ON pc.id = u.private_company_id
                    LEFT JOIN mahberats                  m  ON m.id  = u.mahberat_id
                    LEFT JOIN vehicles                   v  ON v.driver_user_id = u.id
                    LEFT JOIN drivers                    d  ON LOWER(TRIM(d.email)) = LOWER(TRIM(u.email))
                    LEFT JOIN employees                  e  ON e.user_id = u.id
                    WHERE u.role IN ({RoleHelper.DriverRolesSqlIn})
                    ORDER BY u.is_active DESC, Category, u.name ASC").ToList();

                TotalDrivers     = Drivers.Count;
                ActiveDrivers    = Drivers.Count(x => x.IsActive);
                GovDrivers       = Drivers.Count(x => x.Category == "Government");
                OutsourceDrivers = Drivers.Count(x => x.Category == "Outsource");
                PrivateDrivers   = Drivers.Count(x => x.Category == "Private");
                MahberatDrivers  = Drivers.Count(x => x.Category == "Mahberate" || x.Category == "Mahberat");
                OtherDrivers     = Drivers.Count(x => x.Category == "Other");
                WithVehicle      = Drivers.Count(x => !string.IsNullOrEmpty(x.VehiclePlate));
            }
            catch (Exception ex)
            {
                ErrorMessage = "Error loading drivers: " + ex.Message;
            }
        }

        private void LoadLookups()
        {
            try
            {
                using var db = new MySqlConnection(_cs);
                Vehicles = db.Query<dynamic>(@"
                    SELECT id,
                           plate_number     AS plate,
                           vehicle_type     AS vehicleType,
                           vehicle_category AS vehicleCategory,
                           status,
                           COALESCE(driver_user_id, 0) AS driverUserId,
                           COALESCE(driver_name, '')   AS driverName
                    FROM vehicles
                    WHERE status != 'Maintenance' OR driver_user_id IS NOT NULL
                    ORDER BY plate_number ASC").ToList();

                OutsourceCompanies = db.Query<dynamic>(@"
                    SELECT MIN(id) AS id, MIN(TRIM(company_name)) AS name
                    FROM outsource_companies
                    WHERE COALESCE(status, 'Active') = 'Active' AND company_name IS NOT NULL AND TRIM(company_name) != ''
                    GROUP BY LOWER(TRIM(company_name))
                    ORDER BY MIN(TRIM(company_name)) ASC").ToList();

                PrivateCompanies = db.Query<dynamic>(@"
                    SELECT MIN(id) AS id, MIN(TRIM(company_name)) AS name
                    FROM private_cleaning_companies
                    WHERE deleted_at IS NULL AND COALESCE(is_active, 1) = 1 AND COALESCE(status, 'Active') = 'Active'
                      AND company_name IS NOT NULL AND TRIM(company_name) != ''
                    GROUP BY LOWER(TRIM(company_name))
                    ORDER BY MIN(TRIM(company_name)) ASC").ToList();

                Mahberats = db.Query<dynamic>(@"
                    SELECT MIN(id) AS id, MIN(TRIM(name)) AS name
                    FROM mahberats
                    WHERE is_active = 1 AND name IS NOT NULL AND TRIM(name) != ''
                    GROUP BY LOWER(TRIM(name))
                    ORDER BY MIN(TRIM(name)) ASC").ToList();

                SubCities = db.Query<dynamic>(
                    "SELECT id, name FROM sub_cities WHERE is_active = 1 ORDER BY name ASC").ToList();
            }
            catch { }
        }

        public class DriverRow
        {
            public int       UserId             { get; set; }
            public int?      LegacyDriverId     { get; set; }
            public string    Name               { get; set; } = "";
            public string    Email              { get; set; } = "";
            public string    Phone              { get; set; } = "";
            public string    Role               { get; set; } = "";
            public bool      IsActive           { get; set; }
            public int       SubCityId          { get; set; }
            public string    SubCityName        { get; set; } = "";
            public string    Category           { get; set; } = "";  // Government | Outsource | Private | Mahberate | Other
            public string    LinkedName         { get; set; } = "";  // company or mahberat name
            public int       OutsourceCompanyId { get; set; }
            public int       PrivateCompanyId   { get; set; }
            public int       MahberatId         { get; set; }
            public int?      VehicleId          { get; set; }
            public string?   VehiclePlate       { get; set; }
            public string?   VehicleType        { get; set; }
            public string?   VehicleCategory    { get; set; }
            public string?   VehicleStatus      { get; set; }
            public string?   LicenseNumber      { get; set; }
            public string?   LicenseType        { get; set; }
            public DateTime? LicenseExpiry      { get; set; }
            public string?   EmpCode            { get; set; }
        }
    }
}