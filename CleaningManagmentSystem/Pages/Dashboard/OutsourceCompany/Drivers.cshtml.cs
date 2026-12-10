using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using MySqlConnector;
using Dapper;
using CleaningManagmentSystem.Models;

namespace CleaningManagmentSystem.Pages.Dashboard.OutsourceCompany
{
    [IgnoreAntiforgeryToken]
    public class DriversModel : PageModel
    {
        private readonly string _cs;

        public DriversModel(IConfiguration cfg) => _cs = cfg.GetConnectionString("DefaultConnection") ?? "";

        public int CompanyId { get; set; }
        public string CompanyName { get; set; } = "Outsource Company";
        public List<OutsourceDriverItem> Drivers { get; set; } = new();
        public List<dynamic> AvailableDrivers { get; set; } = new();
        public List<dynamic> AvailableVehicles { get; set; } = new();

        public int TotalDrivers { get; set; }
        public int ActiveDrivers { get; set; }
        public int AssignedVehiclesCount { get; set; }

        public string SuccessMessage { get; set; } = "";
        public string ErrorMessage { get; set; } = "";

        // ── Bound Models ──────────────────────────────────────────────────
        [BindProperty] public int LinkDriverUserId { get; set; }
        [BindProperty] public int UnlinkDriverUserId { get; set; }

        [BindProperty] public string NewDriverName { get; set; } = "";
        [BindProperty] public string NewDriverEmail { get; set; } = "";
        [BindProperty] public string NewDriverPhone { get; set; } = "";
        [BindProperty] public string NewDriverPassword { get; set; } = "123456";
        [BindProperty] public string NewVehiclePlate { get; set; } = "";
        [BindProperty] public string NewVehicleType { get; set; } = "Dump Truck";
        [BindProperty] public string NewLicenseNumber { get; set; } = "";

        [BindProperty] public int VehicleDriverUserId { get; set; }
        [BindProperty] public int? VehicleId { get; set; }

        private bool IsAuthorized()
        {
            var role = (HttpContext.Session.GetString("UserRole") ?? "").ToLower();
            return !string.IsNullOrEmpty(HttpContext.Session.GetString("UserName")) &&
                   role is "outsource" or "manager" or "superadmin" or "devadmin";
        }

        private int GetCurrentCompanyId(MySqlConnection db)
        {
            var userId = HttpContext.Session.GetInt32("UserId") ?? 0;
            var userName = HttpContext.Session.GetString("UserName") ?? "";
            var userEmail = HttpContext.Session.GetString("UserEmail") ?? "";
            var sessionCoId = HttpContext.Session.GetInt32("OutsourceCompanyId") ?? 0;

            // 0. Session or users.outsource_company_id check
            if (sessionCoId > 0)
            {
                var co = db.QueryFirstOrDefault<dynamic>(
                    "SELECT id, company_name FROM outsource_companies WHERE id = @Id AND (status != 'Inactive' OR status IS NULL)",
                    new { Id = sessionCoId });
                if (co != null)
                {
                    CompanyName = (string)(co.company_name ?? "Outsource Company");
                    return (int)co.id;
                }
            }

            if (userId > 0)
            {
                var userCoId = db.ExecuteScalar<int?>(
                    "SELECT outsource_company_id FROM users WHERE id = @Uid",
                    new { Uid = userId });
                if (userCoId.HasValue && userCoId.Value > 0)
                {
                    var co = db.QueryFirstOrDefault<dynamic>(
                        "SELECT id, company_name FROM outsource_companies WHERE id = @Id AND (status != 'Inactive' OR status IS NULL)",
                        new { Id = userCoId.Value });
                    if (co != null)
                    {
                        CompanyName = (string)(co.company_name ?? "Outsource Company");
                        return (int)co.id;
                    }
                }
            }

            // 1. Direct match by user_id
            var match = db.QueryFirstOrDefault<dynamic>(
                "SELECT id, company_name FROM outsource_companies WHERE user_id = @Uid AND (status != 'Inactive' OR status IS NULL) LIMIT 1",
                new { Uid = userId });

            // 2. Match by email
            if (match == null && !string.IsNullOrEmpty(userEmail))
            {
                match = db.QueryFirstOrDefault<dynamic>(
                    "SELECT id, company_name FROM outsource_companies WHERE email = @Email AND (status != 'Inactive' OR status IS NULL) LIMIT 1",
                    new { Email = userEmail });
            }

            // 3. Match by username / company_name
            if (match == null && !string.IsNullOrEmpty(userName))
            {
                match = db.QueryFirstOrDefault<dynamic>(
                    "SELECT id, company_name FROM outsource_companies WHERE company_name LIKE @N AND (status != 'Inactive' OR status IS NULL) LIMIT 1",
                    new { N = $"%{userName}%" });
            }

            // 4. Fallback: first active company
            if (match == null)
            {
                match = db.QueryFirstOrDefault<dynamic>(
                    "SELECT id, company_name FROM outsource_companies WHERE (status != 'Inactive' OR status IS NULL) ORDER BY id ASC LIMIT 1");
            }

            if (match != null)
            {
                CompanyName = (string)(match.company_name ?? "Outsource Company");
                var cId = (int)match.id;
                // Auto-sync user's outsource_company_id
                if (userId > 0)
                {
                    db.Execute("UPDATE users SET outsource_company_id = @Cid WHERE id = @Uid AND (outsource_company_id IS NULL OR outsource_company_id = 0)",
                        new { Cid = cId, Uid = userId });
                    HttpContext.Session.SetInt32("OutsourceCompanyId", cId);
                }
                return cId;
            }
            return 1;
        }

        public IActionResult OnGet()
        {
            if (!IsAuthorized()) return RedirectToPage("/Login");
            SuccessMessage = TempData["Success"]?.ToString() ?? "";
            ErrorMessage = TempData["Error"]?.ToString() ?? "";

            LoadData();
            return Page();
        }

        private void LoadData()
        {
            try
            {
                using var db = new MySqlConnection(_cs);
                CompanyId = GetCurrentCompanyId(db);

                // Fetch all drivers linked to this outsource company
                Drivers = db.Query<OutsourceDriverItem>(@"
                    SELECT 
                        u.id AS DriverUserId,
                        u.name AS DriverName,
                        u.email AS Email,
                        u.phone AS Phone,
                        u.is_active AS IsActive,
                        u.role AS Role,
                        u.created_at AS JoinedDate,
                        v.id AS VehicleId,
                        v.plate_number AS VehiclePlate,
                        v.vehicle_type AS VehicleType,
                        v.status AS VehicleStatus,
                        d.license_number AS LicenseNumber,
                        d.license_type AS LicenseType,
                        d.license_expiry AS LicenseExpiry,
                        (SELECT COUNT(*) FROM outsource_receipts r 
                         WHERE (r.company_id = @CompanyId AND (r.driver_name = u.name OR (v.plate_number IS NOT NULL AND r.plate_number = v.plate_number)))) AS TotalReceipts,
                        (SELECT COALESCE(SUM(r.kilogram), 0) FROM outsource_receipts r 
                         WHERE (r.company_id = @CompanyId AND (r.driver_name = u.name OR (v.plate_number IS NOT NULL AND r.plate_number = v.plate_number)))) AS TotalKg,
                        (SELECT COUNT(*) FROM transport_requests tr 
                         WHERE tr.driver_user_id = u.id AND tr.status IN ('PickedUp', 'MahberatApprovedPickup', 'ReceiptSubmitted', 'StaffApproved', 'Paid')) AS CompletedTrips
                    FROM users u
                    LEFT JOIN vehicles v ON (v.driver_user_id = u.id OR v.driver_id = u.id)
                    LEFT JOIN drivers d ON (LOWER(d.email) = LOWER(u.email) OR d.full_name = u.name)
                    WHERE u.outsource_company_id = @CompanyId
                    ORDER BY u.name ASC",
                    new { CompanyId }).ToList();

                TotalDrivers = Drivers.Count;
                ActiveDrivers = Drivers.Count(d => d.IsActive);
                AssignedVehiclesCount = Drivers.Count(d => !string.IsNullOrEmpty(d.VehiclePlate));

                var currentUserId = HttpContext.Session.GetInt32("UserId") ?? 0;

                // Fetch available unlinked drivers that could be attached
                AvailableDrivers = db.Query<dynamic>(@"
                    SELECT u.id, u.name, u.email, u.phone, u.role
                    FROM users u
                    WHERE (u.outsource_company_id IS NULL OR u.outsource_company_id = 0 OR u.outsource_company_id != @CompanyId)
                      AND (u.role IN ('outsource_driver', 'driver', 'cleaner') OR LOWER(u.role) LIKE '%driver%')
                      AND u.is_active = 1
                      AND u.id != @CurrentUserId
                    ORDER BY u.name ASC",
                    new { CompanyId, CurrentUserId = currentUserId }).ToList();

                // Fetch available vehicles
                AvailableVehicles = db.Query<dynamic>(@"
                    SELECT v.id, v.plate_number, v.vehicle_type
                    FROM vehicles v
                    WHERE (v.driver_user_id IS NULL OR v.driver_user_id = 0)
                    ORDER BY v.plate_number ASC").ToList();
            }
            catch (Exception ex)
            {
                ErrorMessage = "Error loading driver data: " + ex.Message;
            }
        }

        // ── Link Existing Driver ──────────────────────────────────────────
        public IActionResult OnPostLinkDriver()
        {
            if (!IsAuthorized()) return RedirectToPage("/Login");
            try
            {
                using var db = new MySqlConnection(_cs);
                CompanyId = GetCurrentCompanyId(db);

                if (LinkDriverUserId <= 0)
                {
                    TempData["Error"] = "Please select a driver to link.";
                    return RedirectToPage();
                }

                db.Execute(@"
                    UPDATE users 
                    SET outsource_company_id = @CompanyId,
                        role = CASE WHEN role = 'driver' THEN 'outsource_driver' ELSE role END,
                        updated_at = NOW()
                    WHERE id = @UserId",
                    new { CompanyId, UserId = LinkDriverUserId });

                var dName = db.ExecuteScalar<string>("SELECT name FROM users WHERE id = @Id", new { Id = LinkDriverUserId });
                TempData["Success"] = $"Driver '{dName}' successfully linked to {CompanyName}.";
            }
            catch (Exception ex)
            {
                TempData["Error"] = "Failed to link driver: " + ex.Message;
            }
            return RedirectToPage();
        }

        // ── Unlink Driver ─────────────────────────────────────────────────
        public IActionResult OnPostUnlinkDriver()
        {
            if (!IsAuthorized()) return RedirectToPage("/Login");
            try
            {
                using var db = new MySqlConnection(_cs);
                CompanyId = GetCurrentCompanyId(db);

                if (UnlinkDriverUserId <= 0)
                {
                    TempData["Error"] = "Invalid driver selected.";
                    return RedirectToPage();
                }

                db.Execute(@"
                    UPDATE users 
                    SET outsource_company_id = NULL,
                        updated_at = NOW()
                    WHERE id = @UserId AND outsource_company_id = @CompanyId",
                    new { UserId = UnlinkDriverUserId, CompanyId });

                var dName = db.ExecuteScalar<string>("SELECT name FROM users WHERE id = @Id", new { Id = UnlinkDriverUserId });
                TempData["Success"] = $"Driver '{dName}' unlinked from {CompanyName}.";
            }
            catch (Exception ex)
            {
                TempData["Error"] = "Failed to unlink driver: " + ex.Message;
            }
            return RedirectToPage();
        }

        // ── Register New Outsource Driver ─────────────────────────────────
        public IActionResult OnPostRegisterDriver()
        {
            if (!IsAuthorized()) return RedirectToPage("/Login");
            try
            {
                using var db = new MySqlConnection(_cs);
                CompanyId = GetCurrentCompanyId(db);

                if (string.IsNullOrWhiteSpace(NewDriverName) || string.IsNullOrWhiteSpace(NewDriverPhone))
                {
                    TempData["Error"] = "Driver name and phone number are required.";
                    return RedirectToPage();
                }

                string email = string.IsNullOrWhiteSpace(NewDriverEmail)
                    ? $"driver_{DateTime.Now.Ticks % 10000}@outsource.et"
                    : NewDriverEmail.Trim();

                // Check email uniqueness
                var existing = db.ExecuteScalar<int>("SELECT COUNT(*) FROM users WHERE email = @Email", new { Email = email });
                if (existing > 0)
                {
                    email = $"driver_{DateTime.Now.Ticks % 10000}_{email}";
                }

                // Insert into users
                db.Execute(@"
                    INSERT INTO users (name, email, password, role, phone, outsource_company_id, is_active, created_at)
                    VALUES (@Name, @Email, @Password, 'outsource_driver', @Phone, @CompanyId, 1, NOW())",
                    new
                    {
                        Name = NewDriverName.Trim(),
                        Email = email,
                        Password = string.IsNullOrWhiteSpace(NewDriverPassword) ? "123456" : NewDriverPassword.Trim(),
                        Phone = NewDriverPhone.Trim(),
                        CompanyId
                    });

                int newUserId = db.ExecuteScalar<int>("SELECT id FROM users WHERE email = @Email", new { Email = email });

                // Insert into drivers table if not exists
                if (!string.IsNullOrWhiteSpace(NewLicenseNumber))
                {
                    db.Execute(@"
                        INSERT INTO drivers (full_name, phone, email, license_number, license_type, driver_category, is_active, created_at)
                        VALUES (@Name, @Phone, @Email, @LicenseNumber, 'Heavy Truck', 'Outsource', 1, NOW())
                        ON DUPLICATE KEY UPDATE full_name = @Name, phone = @Phone, license_number = @LicenseNumber",
                        new
                        {
                            Name = NewDriverName.Trim(),
                            Phone = NewDriverPhone.Trim(),
                            Email = email,
                            LicenseNumber = NewLicenseNumber.Trim()
                        });
                }

                // Create and assign vehicle if plate provided
                if (!string.IsNullOrWhiteSpace(NewVehiclePlate))
                {
                    string plate = NewVehiclePlate.Trim().ToUpper();
                    var vExists = db.ExecuteScalar<int>("SELECT id FROM vehicles WHERE plate_number = @Plate", new { Plate = plate });
                    if (vExists > 0)
                    {
                        db.Execute(@"
                            UPDATE vehicles 
                            SET driver_user_id = @Uid, driver_name = @Name, vehicle_category = 'Outsource', status = 'Assigned'
                            WHERE id = @Vid",
                            new { Uid = newUserId, Name = NewDriverName.Trim(), Vid = vExists });
                    }
                    else
                    {
                        db.Execute(@"
                            INSERT INTO vehicles (plate_number, vehicle_type, vehicle_category, driver_user_id, driver_name, status, created_at)
                            VALUES (@Plate, @Type, 'Outsource', @Uid, @Name, 'Assigned', NOW())",
                            new
                            {
                                Plate = plate,
                                Type = string.IsNullOrWhiteSpace(NewVehicleType) ? "Dump Truck" : NewVehicleType.Trim(),
                                Uid = newUserId,
                                Name = NewDriverName.Trim()
                            });
                    }
                }

                TempData["Success"] = $"Outsource Driver '{NewDriverName}' registered and linked successfully!";
            }
            catch (Exception ex)
            {
                TempData["Error"] = "Driver registration failed: " + ex.Message;
            }
            return RedirectToPage();
        }

        // ── Assign Vehicle to Driver ──────────────────────────────────────
        public IActionResult OnPostAssignVehicle()
        {
            if (!IsAuthorized()) return RedirectToPage("/Login");
            try
            {
                using var db = new MySqlConnection(_cs);
                CompanyId = GetCurrentCompanyId(db);

                if (VehicleDriverUserId <= 0)
                {
                    TempData["Error"] = "Invalid driver selected.";
                    return RedirectToPage();
                }

                var dName = db.ExecuteScalar<string>("SELECT name FROM users WHERE id = @Id", new { Id = VehicleDriverUserId });

                // Clear previous vehicle assignment for this driver
                db.Execute(@"
                    UPDATE vehicles 
                    SET driver_user_id = NULL, driver_name = NULL, status = 'Available'
                    WHERE driver_user_id = @Uid",
                    new { Uid = VehicleDriverUserId });

                if (VehicleId.HasValue && VehicleId.Value > 0)
                {
                    db.Execute(@"
                        UPDATE vehicles 
                        SET driver_user_id = @Uid, driver_name = @Name, status = 'Assigned', vehicle_category = 'Outsource'
                        WHERE id = @Vid",
                        new { Uid = VehicleDriverUserId, Name = dName, Vid = VehicleId.Value });

                    var plate = db.ExecuteScalar<string>("SELECT plate_number FROM vehicles WHERE id = @Id", new { Id = VehicleId.Value });
                    TempData["Success"] = $"Vehicle '{plate}' assigned to driver '{dName}'.";
                }
                else
                {
                    TempData["Success"] = $"Vehicle unassigned from driver '{dName}'.";
                }
            }
            catch (Exception ex)
            {
                TempData["Error"] = "Vehicle assignment failed: " + ex.Message;
            }
            return RedirectToPage();
        }

        // ── Toggle Driver Active Status ───────────────────────────────────
        public IActionResult OnPostToggleStatus(int driverId)
        {
            if (!IsAuthorized()) return RedirectToPage("/Login");
            try
            {
                using var db = new MySqlConnection(_cs);
                CompanyId = GetCurrentCompanyId(db);

                db.Execute(@"
                    UPDATE users 
                    SET is_active = CASE WHEN is_active = 1 THEN 0 ELSE 1 END,
                        updated_at = NOW()
                    WHERE id = @Id AND outsource_company_id = @CompanyId",
                    new { Id = driverId, CompanyId });

                TempData["Success"] = "Driver status updated successfully.";
            }
            catch (Exception ex)
            {
                TempData["Error"] = "Failed to update status: " + ex.Message;
            }
            return RedirectToPage();
        }
    }

    public class OutsourceDriverItem
    {
        public int DriverUserId { get; set; }
        public string DriverName { get; set; } = "";
        public string Email { get; set; } = "";
        public string Phone { get; set; } = "";
        public bool IsActive { get; set; }
        public string Role { get; set; } = "";
        public DateTime? JoinedDate { get; set; }
        public int? VehicleId { get; set; }
        public string? VehiclePlate { get; set; }
        public string? VehicleType { get; set; }
        public string? VehicleStatus { get; set; }
        public string? LicenseNumber { get; set; }
        public string? LicenseType { get; set; }
        public DateTime? LicenseExpiry { get; set; }
        public int TotalReceipts { get; set; }
        public decimal TotalKg { get; set; }
        public int CompletedTrips { get; set; }
    }
}
