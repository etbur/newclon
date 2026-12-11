using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using MySqlConnector;
using Dapper;
using CleaningManagmentSystem.Models;
using System.ComponentModel.DataAnnotations;
using DriverModel = CleaningManagmentSystem.Models.Driver;

namespace CleaningManagmentSystem.Pages.Dashboard.Staff
{
    [IgnoreAntiforgeryToken]
    public class RegisterReceiptStandaloneModel : PageModel
    {
        private readonly string _connectionString;

        [BindProperty]
        public int WeredaId { get; set; }

        [BindProperty]
        public int MahberatId { get; set; }

        [BindProperty]
        public int VehicleId { get; set; }

        [BindProperty]
        public int DriverId { get; set; }

        [BindProperty]
        [Required(ErrorMessage = "Time is required")]
        public string TimeString { get; set; } = "";

        [BindProperty]
        [Required(ErrorMessage = "Date is required")]
        public DateTime Date { get; set; }

        [BindProperty]
        [Required(ErrorMessage = "Kilogram is required")]
        [Range(0.01, double.MaxValue, ErrorMessage = "Kilogram must be greater than 0")]
        public decimal Kilogram { get; set; }

        [BindProperty]
        [Required(ErrorMessage = "Price per kg is required")]
        [Range(0.01, double.MaxValue, ErrorMessage = "Price must be greater than 0")]
        public decimal Price { get; set; }

        // Edit properties
        [BindProperty(SupportsGet = true)]
        public int EditId { get; set; }

        [BindProperty(SupportsGet = true)]
        public string? EditMode { get; set; }

        public List<Wereda> Weredas { get; set; } = new();
        public List<Mahberat> Mahberats { get; set; } = new();
        public List<Vehicle> Vehicles { get; set; } = new();
        public List<DriverModel> Drivers { get; set; } = new();
        public List<dynamic> RecentReceipts { get; set; } = new();

        public string Message { get; set; } = "";
        public bool IsSuccess { get; set; }

        public RegisterReceiptStandaloneModel(IConfiguration configuration)
        {
            _connectionString = configuration.GetConnectionString("DefaultConnection") ?? "";
        }

        public IActionResult OnGet()
        {
            var userName = HttpContext.Session.GetString("UserName");
            var userRole = HttpContext.Session.GetString("UserRole");

            if (string.IsNullOrEmpty(userName) || !RoleHelper.IsStaffRole(userRole))
                return RedirectToPage("/Login");

            LoadData();
            return Page();
        }

        public IActionResult OnPost()
        {
            var userName = HttpContext.Session.GetString("UserName");
            var userRole = HttpContext.Session.GetString("UserRole");

            if (string.IsNullOrEmpty(userName) || !RoleHelper.IsStaffRole(userRole))
                return RedirectToPage("/Login");

            if (!ModelState.IsValid)
            {
                LoadData();
                return Page();
            }

            try
            {
                // Parse time string to TimeSpan
                TimeSpan receiptTime = TimeSpan.Zero;
                if (!string.IsNullOrEmpty(TimeString))
                {
                    if (TimeSpan.TryParse(TimeString, out var parsedTime))
                    {
                        receiptTime = parsedTime;
                    }
                }

                // Look up names from IDs
                var weredaName = GetWeredaName(WeredaId);
                var mahberatName = GetMahberatName(MahberatId);
                var plateNumber = GetPlateNumber(VehicleId);
                var driverName = GetDriverName(DriverId);

                using var connection = new MySqlConnection(_connectionString);

                var mahberatUserId = connection.ExecuteScalar<int?>(
                    "SELECT user_id FROM mahberats WHERE id = @Id LIMIT 1",
                    new { Id = MahberatId });

                connection.Execute(
                    @"INSERT INTO staff_receipts 
                        (wereda_id, wereda_name, mahberat_id, mahberat_name, 
                         vehicle_id, plate_number, driver_id, driver_name,
                         receipt_time, receipt_date, kilogram, price, 
                         registered_by, status, registered_at,
                         mahberat_user_id, receipt_type)
                      VALUES 
                        (@WeredaId, @WeredaName, @MahberatId, @MahberatName,
                         @VehicleId, @PlateNumber, @DriverId, @DriverName,
                         @ReceiptTime, @Date, @Kilogram, @Price,
                         @RegisteredBy, 'Registered', NOW(),
                         @MahberatUserId, 'Mahberat')",
                    new
                    {
                        WeredaId,
                        WeredaName = weredaName,
                        MahberatId,
                        MahberatName = mahberatName,
                        VehicleId,
                        PlateNumber = plateNumber,
                        DriverId,
                        DriverName = driverName,
                        ReceiptTime = receiptTime,
                        Date,
                        Kilogram,
                        Price,
                        RegisteredBy = userName,
                        MahberatUserId = mahberatUserId
                    });

                Message = "Receipt registered successfully!";
                IsSuccess = true;

                // Reset form fields
                WeredaId = 0;
                MahberatId = 0;
                VehicleId = 0;
                DriverId = 0;
                TimeString = "";
                Date = default;
                Kilogram = 0;
                Price = 0;
                EditId = 0;
                EditMode = null;
            }
            catch (Exception ex)
            {
                Message = $"Error registering receipt: {ex.Message}";
                IsSuccess = false;
            }

            LoadData();
            return Page();
        }

        public IActionResult OnGetEdit()
        {
            var userName = HttpContext.Session.GetString("UserName");
            var userRole = HttpContext.Session.GetString("UserRole");

            if (string.IsNullOrEmpty(userName) || !RoleHelper.IsStaffRole(userRole))
                return RedirectToPage("/Login");

            if (EditId <= 0)
                return RedirectToPage("/Dashboard/Staff/RegisterReceiptStandalone");

            try
            {
                using var connection = new MySqlConnection(_connectionString);

                var receipt = connection.QueryFirstOrDefault(@"
                    SELECT id, wereda_id, mahberat_id, vehicle_id, driver_id,
                           receipt_time, receipt_date, kilogram, price
                    FROM staff_receipts WHERE id = @Id",
                    new { Id = EditId });

                if (receipt == null)
                {
                    Message = "Receipt not found!";
                    IsSuccess = false;
                    LoadData();
                    return Page();
                }

                // Pre-populate form fields
                EditId = Convert.ToInt32(receipt.id);
                WeredaId = receipt.wereda_id != null ? Convert.ToInt32(receipt.wereda_id) : 0;
                MahberatId = receipt.mahberat_id != null ? Convert.ToInt32(receipt.mahberat_id) : 0;
                VehicleId = receipt.vehicle_id != null ? Convert.ToInt32(receipt.vehicle_id) : 0;
                DriverId = receipt.driver_id != null ? Convert.ToInt32(receipt.driver_id) : 0;
                TimeString = receipt.receipt_time is TimeSpan rts ? rts.ToString(@"hh\:mm") : (Convert.ToString(receipt.receipt_time) ?? DateTime.Now.ToString("HH:mm"));
                if (TimeString.Length > 5) TimeString = TimeString.Substring(0, 5);
                Date = receipt.receipt_date != null ? Convert.ToDateTime(receipt.receipt_date) : DateTime.Today;
                Kilogram = receipt.kilogram != null ? Convert.ToDecimal(receipt.kilogram) : 0m;
                Price = receipt.price != null ? Convert.ToDecimal(receipt.price) : 0m;
                EditMode = "true";
            }
            catch (Exception ex)
            {
                Message = $"Error loading receipt for edit: {ex.Message}";
                IsSuccess = false;
            }

            LoadData();
            return Page();
        }

        public IActionResult OnPostUpdate()
        {
            var userName = HttpContext.Session.GetString("UserName");
            var userRole = HttpContext.Session.GetString("UserRole");

            if (string.IsNullOrEmpty(userName) || !RoleHelper.IsStaffRole(userRole))
                return RedirectToPage("/Login");

            if (!ModelState.IsValid)
            {
                LoadData();
                EditMode = "true";
                return Page();
            }

            if (EditId <= 0)
            {
                Message = "Invalid receipt ID for update!";
                IsSuccess = false;
                LoadData();
                return Page();
            }

            try
            {
                // Parse time string to TimeSpan
                TimeSpan receiptTime = TimeSpan.Zero;
                if (!string.IsNullOrEmpty(TimeString))
                {
                    if (TimeSpan.TryParse(TimeString, out var parsedTime))
                    {
                        receiptTime = parsedTime;
                    }
                }

                // Look up names from IDs
                var weredaName = GetWeredaName(WeredaId);
                var mahberatName = GetMahberatName(MahberatId);
                var plateNumber = GetPlateNumber(VehicleId);
                var driverName = GetDriverName(DriverId);

                using var connection = new MySqlConnection(_connectionString);

                var rowsAffected = connection.Execute(
                    @"UPDATE staff_receipts SET 
                          wereda_id = @WeredaId,
                          wereda_name = @WeredaName,
                          mahberat_id = @MahberatId,
                          mahberat_name = @MahberatName,
                          vehicle_id = @VehicleId,
                          plate_number = @PlateNumber,
                          driver_id = @DriverId,
                          driver_name = @DriverName,
                          receipt_time = @ReceiptTime,
                          receipt_date = @Date,
                          kilogram = @Kilogram,
                          price = @Price,
                          updated_at = NOW()
                      WHERE id = @EditId",
                    new
                    {
                        EditId,
                        WeredaId,
                        WeredaName = weredaName,
                        MahberatId,
                        MahberatName = mahberatName,
                        VehicleId,
                        PlateNumber = plateNumber,
                        DriverId,
                        DriverName = driverName,
                        ReceiptTime = receiptTime,
                        Date,
                        Kilogram,
                        Price
                    });

                if (rowsAffected > 0)
                {
                    Message = "Receipt updated successfully!";
                    IsSuccess = true;
                }
                else
                {
                    Message = "Receipt not found or no changes made.";
                    IsSuccess = false;
                }

                // Reset form fields
                WeredaId = 0;
                MahberatId = 0;
                VehicleId = 0;
                DriverId = 0;
                TimeString = "";
                Date = default;
                Kilogram = 0;
                Price = 0;
                EditId = 0;
                EditMode = null;
            }
            catch (Exception ex)
            {
                Message = $"Error updating receipt: {ex.Message}";
                IsSuccess = false;
            }

            LoadData();
            return Page();
        }

        public IActionResult OnPostDelete(int id)
        {
            var userName = HttpContext.Session.GetString("UserName");
            var userRole = HttpContext.Session.GetString("UserRole");

            if (string.IsNullOrEmpty(userName) || !RoleHelper.IsStaffRole(userRole))
                return RedirectToPage("/Login");

            if (id <= 0)
            {
                Message = "Invalid receipt ID!";
                IsSuccess = false;
                LoadData();
                return Page();
            }

            try
            {
                using var connection = new MySqlConnection(_connectionString);

                var rowsAffected = connection.Execute(
                    "DELETE FROM staff_receipts WHERE id = @Id",
                    new { Id = id });

                if (rowsAffected > 0)
                {
                    Message = "Receipt deleted successfully!";
                    IsSuccess = true;
                }
                else
                {
                    Message = "Receipt not found.";
                    IsSuccess = false;
                }
            }
            catch (Exception ex)
            {
                Message = $"Error deleting receipt: {ex.Message}";
                IsSuccess = false;
            }

            LoadData();
            return Page();
        }

        private string GetWeredaName(int weredaId)
        {
            if (weredaId <= 0) return "";
            try
            {
                using var connection = new MySqlConnection(_connectionString);
                return connection.QueryFirstOrDefault<string>(
                    "SELECT name FROM weredas WHERE id = @Id",
                    new { Id = weredaId }) ?? "";
            }
            catch
            {
                return "";
            }
        }

        private string GetMahberatName(int mahberatId)
        {
            if (mahberatId <= 0) return "";
            try
            {
                using var connection = new MySqlConnection(_connectionString);
                return connection.QueryFirstOrDefault<string>(
                    "SELECT name FROM mahberats WHERE id = @Id",
                    new { Id = mahberatId }) ?? "";
            }
            catch
            {
                return "";
            }
        }

        private string GetPlateNumber(int vehicleId)
        {
            if (vehicleId <= 0) return "";
            try
            {
                using var connection = new MySqlConnection(_connectionString);
                return connection.QueryFirstOrDefault<string>(
                    "SELECT plate_number FROM vehicles WHERE id = @Id",
                    new { Id = vehicleId }) ?? "";
            }
            catch
            {
                return "";
            }
        }

        private string GetDriverName(int driverId)
        {
            if (driverId <= 0) return "";
            try
            {
                using var connection = new MySqlConnection(_connectionString);
                var name = connection.QueryFirstOrDefault<string>(
                    "SELECT full_name FROM drivers WHERE id = @Id",
                    new { Id = driverId });
                if (string.IsNullOrWhiteSpace(name))
                {
                    name = connection.QueryFirstOrDefault<string>(
                        $@"SELECT name FROM users 
                           WHERE id = @Id 
                             AND (role IN ({RoleHelper.DriverRolesSqlIn}) OR LOWER(role) = 'driver' OR LOWER(role) LIKE '%driver%')",
                        new { Id = driverId });
                }
                return name ?? "";
            }
            catch
            {
                return "";
            }
        }

        private void LoadData()
        {
            try
            {
                using var connection = new MySqlConnection(_connectionString);

                var weredas = connection.Query<Wereda>(@"
                    SELECT id AS Id, name AS Name, description AS Description,
                           subcity AS Subcity, is_active AS IsActive,
                           created_at AS CreatedAt, updated_at AS UpdatedAt
                    FROM weredas WHERE is_active = 1 ORDER BY name ASC").ToList();

                var mahberats = connection.Query<Mahberat>(@"
                    SELECT id AS Id, name AS Name, wereda_id AS WeredaId,
                           wereda_name AS WeredaName, contact_person AS ContactPerson,
                           phone AS Phone, email AS Email, address AS Address,
                           is_active AS IsActive, created_at AS CreatedAt,
                           updated_at AS UpdatedAt
                    FROM mahberats WHERE is_active = 1 ORDER BY name ASC").ToList();

                var vehicles = connection.Query<Vehicle>(@"
                    SELECT id AS Id, plate_number AS PlateNumber,
                           vehicle_type AS VehicleType, model AS Model,
                           color AS Color, driver_id AS DriverId,
                           driver_name AS DriverName, status AS Status,
                           created_at AS CreatedAt, updated_at AS UpdatedAt
                    FROM vehicles WHERE status IN ('Available', 'Assigned')
                    ORDER BY plate_number ASC").ToList();

                var driversList = new List<DriverModel>();
                try
                {
                    var legacyDrivers = connection.Query<DriverModel>(@"
                        SELECT id AS Id, full_name AS FullName, COALESCE(phone, '') AS Phone,
                               COALESCE(email, '') AS Email, COALESCE(license_number, '') AS LicenseNumber,
                               COALESCE(license_type, '') AS LicenseType, COALESCE(license_expiry, NOW()) AS LicenseExpiry,
                               COALESCE(address, '') AS Address, is_active AS IsActive,
                               created_at AS CreatedAt, updated_at AS UpdatedAt
                        FROM drivers WHERE is_active = 1").ToList();
                    driversList.AddRange(legacyDrivers);
                }
                catch { }

                try
                {
                    var userDrivers = connection.Query<DriverModel>($@"
                        SELECT id AS Id, name AS FullName, COALESCE(phone, '') AS Phone,
                               COALESCE(email, '') AS Email, '' AS LicenseNumber,
                               '' AS LicenseType, NOW() AS LicenseExpiry,
                               COALESCE(address, '') AS Address, is_active AS IsActive,
                               created_at AS CreatedAt, updated_at AS UpdatedAt
                        FROM users 
                        WHERE (role IN ({RoleHelper.DriverRolesSqlIn}) OR LOWER(role) = 'driver' OR LOWER(role) LIKE '%driver%')
                          AND is_active = 1").ToList();

                    foreach (var ud in userDrivers)
                    {
                        if (!driversList.Any(d => d.Id == ud.Id && string.Equals(d.FullName, ud.FullName, StringComparison.OrdinalIgnoreCase))
                            && !driversList.Any(d => string.Equals(d.FullName, ud.FullName, StringComparison.OrdinalIgnoreCase)))
                        {
                            driversList.Add(ud);
                        }
                    }
                }
                catch { }

                var drivers = driversList.OrderBy(d => d.FullName).ToList();

                Weredas = weredas;
                Mahberats = mahberats;
                Vehicles = vehicles;
                Drivers = drivers;

                ViewData["Weredas"] = weredas;
                ViewData["Mahberats"] = mahberats;
                ViewData["Vehicles"] = vehicles;
                ViewData["Drivers"] = drivers;

                // Load recent receipts (last 10)
                var query = @"SELECT id, wereda_name, mahberat_name, plate_number, driver_name,
                                      receipt_date, receipt_time, kilogram, price,
                                      kilogram * price AS total_price, status, registered_at
                               FROM staff_receipts
                               ORDER BY registered_at DESC";

                var receipts = connection.Query(query).ToList();
                RecentReceipts = receipts;
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[Load Error] {ex.Message}");
            }
        }
    }
}