using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using MySqlConnector;
using Dapper;
using CleaningManagmentSystem.Models;

namespace CleaningManagmentSystem.Pages.Dashboard.Manager
{
    [IgnoreAntiforgeryToken]
    public class VehiclesModel : PageModel
    {
        private readonly string _connectionString;

        [BindProperty] public int Id { get; set; }
        [BindProperty] public string PlateNumber { get; set; } = "";
        [BindProperty] public string VehicleType { get; set; } = "";
        [BindProperty] public string VehicleCategory { get; set; } = "";
        [BindProperty] public string Model { get; set; } = "";
        [BindProperty] public string Color { get; set; } = "";

        // Legacy drivers table (kept for backward compat)
        [BindProperty] public int? DriverId { get; set; }

        // App user driver — from users table where role='driver'
        [BindProperty] public int? DriverUserId { get; set; }

        [BindProperty] public string Status { get; set; } = "Available";

        // Registration date
        [BindProperty] public DateTime? RegistrationDate { get; set; }

        public List<Vehicle> Vehicles { get; set; } = new();

        // App users with role=driver (used in dropdown)
        public List<dynamic> AppDrivers { get; set; } = new();

        public string ErrorMessage { get; set; } = "";
        public string SuccessMessage { get; set; } = "";

        public VehiclesModel(IConfiguration configuration)
        {
            _connectionString = configuration.GetConnectionString("DefaultConnection") ?? "";
        }

        public IActionResult OnGet()
        {
            var userName = HttpContext.Session.GetString("UserName");
            var userRole = (HttpContext.Session.GetString("UserRole") ?? "").ToLower();
            if (string.IsNullOrEmpty(userName) || userRole is not ("manager" or "superadmin" or "hr"))
                return RedirectToPage("/Login");

            LoadAppDrivers();
            LoadVehicles();
            return Page();
        }

        public IActionResult OnPostAdd()
        {
            if (string.IsNullOrEmpty(HttpContext.Session.GetString("UserName")))
                return RedirectToPage("/Login");

            try
            {
                using var conn = new MySqlConnection(_connectionString);

                // Resolve driver name + user id from app users table
                string driverName = "";
                int? driverUserId = null;
                if (DriverUserId.HasValue && DriverUserId > 0)
                {
                    var u = conn.QueryFirstOrDefault<dynamic>(
                        $@"SELECT id, name FROM users 
                          WHERE id=@Id AND role IN ({RoleHelper.DriverRolesSqlIn}) AND is_active=1",
                        new { Id = DriverUserId });
                    if (u != null) { driverName = (string)u.name; driverUserId = (int)u.id; }
                }

                conn.Execute(@"
                    INSERT INTO vehicles
                        (plate_number, vehicle_type, vehicle_category, model, color,
                         driver_id, driver_name, driver_user_id,
                         status, registration_date, created_at)
                    VALUES
                        (@PlateNumber, @VehicleType, @VehicleCategory, @Model, @Color,
                         @DriverId, @DriverName, @DriverUserId,
                         @Status, @RegDate, NOW())",
                    new
                    {
                        PlateNumber, VehicleType, VehicleCategory, Model, Color,
                        DriverId    = driverUserId,   // keep driver_id in sync
                        DriverName  = driverName,
                        DriverUserId = driverUserId,
                        Status,
                        RegDate = RegistrationDate.HasValue ? RegistrationDate.Value.Date : (DateTime?)null
                    });

                SuccessMessage = "Vehicle added successfully!";
            }
            catch (Exception ex) { ErrorMessage = "Error adding vehicle: " + ex.Message; }

            LoadAppDrivers();
            LoadVehicles();
            return RedirectToPage();
        }

        public IActionResult OnPostUpdate()
        {
            if (string.IsNullOrEmpty(HttpContext.Session.GetString("UserName")))
                return RedirectToPage("/Login");

            try
            {
                using var conn = new MySqlConnection(_connectionString);

                string driverName = "";
                int? driverUserId = null;
                if (DriverUserId.HasValue && DriverUserId > 0)
                {
                    var u = conn.QueryFirstOrDefault<dynamic>(
                        $@"SELECT id, name FROM users 
                          WHERE id=@Id AND role IN ({RoleHelper.DriverRolesSqlIn}) AND is_active=1",
                        new { Id = DriverUserId });
                    if (u != null) { driverName = (string)u.name; driverUserId = (int)u.id; }
                }

                conn.Execute(@"
                    UPDATE vehicles
                    SET plate_number      = @PlateNumber,
                        vehicle_type      = @VehicleType,
                        vehicle_category  = @VehicleCategory,
                        model             = @Model,
                        color             = @Color,
                        driver_id         = @DriverId,
                        driver_name       = @DriverName,
                        driver_user_id    = @DriverUserId,
                        status            = @Status,
                        registration_date = @RegDate,
                        updated_at        = NOW()
                    WHERE id = @Id",
                    new
                    {
                        Id, PlateNumber, VehicleType, VehicleCategory, Model, Color,
                        DriverId     = driverUserId,
                        DriverName   = driverName,
                        DriverUserId = driverUserId,
                        Status,
                        RegDate = RegistrationDate.HasValue ? RegistrationDate.Value.Date : (DateTime?)null
                    });

                SuccessMessage = "Vehicle updated successfully!";
            }
            catch (Exception ex) { ErrorMessage = "Error updating vehicle: " + ex.Message; }

            LoadAppDrivers();
            LoadVehicles();
            return RedirectToPage();
        }

        public IActionResult OnPostDelete(int id)
        {
            if (string.IsNullOrEmpty(HttpContext.Session.GetString("UserName")))
                return RedirectToPage("/Login");

            try
            {
                using var connection = new MySqlConnection(_connectionString);
                connection.Execute("DELETE FROM vehicles WHERE id = @Id", new { Id = id });
                SuccessMessage = "Vehicle deleted successfully!";
            }
            catch (Exception ex) { ErrorMessage = "Error deleting vehicle: " + ex.Message; }

            LoadAppDrivers();
            LoadVehicles();
            return RedirectToPage();
        }

        private void LoadAppDrivers()
        {
            try
            {
                using var connection = new MySqlConnection(_connectionString);
                AppDrivers = connection.Query<dynamic>(
                    $@"SELECT u.id, u.name, u.phone, u.role,
                             v.plate_number AS assignedPlate
                      FROM users u
                      LEFT JOIN vehicles v ON v.driver_user_id = u.id
                      WHERE u.role IN ({RoleHelper.DriverRolesSqlIn}) AND u.is_active = 1
                      ORDER BY u.name ASC").ToList();
            }
            catch { }
        }

        private void LoadVehicles()
        {
            try
            {
                using var connection = new MySqlConnection(_connectionString);
                Vehicles = connection.Query<Vehicle>(@"
                    SELECT
                        v.id               AS Id,
                        v.plate_number     AS PlateNumber,
                        v.vehicle_type     AS VehicleType,
                        v.vehicle_category AS VehicleCategory,
                        v.model            AS Model,
                        v.color            AS Color,
                        v.driver_id        AS DriverId,
                        v.driver_name      AS DriverName,
                        v.driver_user_id   AS DriverUserId,
                        v.status           AS Status,
                        v.registration_date AS RegistrationDate,
                        v.created_at       AS CreatedAt,
                        v.updated_at       AS UpdatedAt
                    FROM vehicles v
                    ORDER BY v.plate_number ASC").ToList();
            }
            catch (Exception ex) { ErrorMessage = "Error loading vehicles: " + ex.Message; }
        }
    }
}
