using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using MySqlConnector;
using Dapper;
using CleaningManagmentSystem.Models;

namespace CleaningManagmentSystem.Pages.Dashboard.DispatchOfficer
{
    [IgnoreAntiforgeryToken]
    public class VehiclesModel : PageModel
    {
        private readonly string _cs;

        public VehiclesModel(IConfiguration cfg)
            => _cs = cfg.GetConnectionString("DefaultConnection") ?? "";

        // ── Bound: Add / Edit ─────────────────────────────────────────────
        [BindProperty] public int    EditId          { get; set; }
        [BindProperty] public string PlateNumber    { get; set; } = "";
        [BindProperty] public string VehicleType    { get; set; } = "";
        [BindProperty] public string VehicleCategory { get; set; } = "";
        [BindProperty] public string Model          { get; set; } = "";
        [BindProperty] public string Color          { get; set; } = "";
        [BindProperty] public string Status         { get; set; } = "Available";

        // ── Bound: Assign driver ──────────────────────────────────────────
        [BindProperty] public int  AssignVehicleId { get; set; }
        [BindProperty] public int? AssignDriverId  { get; set; }  // null / 0 = unassign

        // ── Page data ─────────────────────────────────────────────────────
        public List<Vehicle>  Vehicles   { get; set; } = new();
        public List<dynamic>  AppDrivers { get; set; } = new();
        public string SuccessMessage { get; set; } = "";
        public string ErrorMessage   { get; set; } = "";

        private bool IsAuthorized() =>
            (HttpContext.Session.GetString("UserRole") ?? "").ToLower()
                is "dispatchofficer" or "dispatch_officer" or "manager" or "superadmin";

        // ── GET ───────────────────────────────────────────────────────────
        public IActionResult OnGet()
        {
            if (HttpContext.Session.GetInt32("UserId") == null) return RedirectToPage("/Login");
            if (!IsAuthorized()) return RedirectToPage("/Login");
            SuccessMessage = TempData["Success"]?.ToString() ?? "";
            ErrorMessage   = TempData["Error"]?.ToString()   ?? "";
            LoadDrivers();
            Load();
            return Page();
        }

        // ── ADD ───────────────────────────────────────────────────────────
        public IActionResult OnPostAdd()
        {
            if (!IsAuthorized()) return RedirectToPage("/Login");
            try
            {
                using var db = new MySqlConnection(_cs);
                db.Execute(@"
                    INSERT INTO vehicles
                        (plate_number, vehicle_type, vehicle_category, model, color,
                         status, created_at, updated_at)
                    VALUES
                        (@Plate, @Type, @Category, @Model, @Color, @Status, NOW(), NOW())",
                    new {
                        Plate    = PlateNumber.Trim(),
                        Type     = VehicleType,
                        Category = VehicleCategory,
                        Model    = Model?.Trim() ?? "",
                        Color    = Color?.Trim() ?? "",
                        Status
                    });
                TempData["Success"] = $"Vehicle {PlateNumber} registered.";
            }
            catch (Exception ex) { TempData["Error"] = ex.Message; }
            return RedirectToPage();
        }

        // ── UPDATE ────────────────────────────────────────────────────────
        public IActionResult OnPostUpdate()
        {
            if (!IsAuthorized()) return RedirectToPage("/Login");
            try
            {
                using var db = new MySqlConnection(_cs);
                db.Execute(@"
                    UPDATE vehicles
                    SET plate_number     = @Plate,
                        vehicle_type     = @Type,
                        vehicle_category = @Category,
                        model            = @Model,
                        color            = @Color,
                        status           = @Status,
                        updated_at       = NOW()
                    WHERE id = @Id",
                    new {
                        Plate    = PlateNumber.Trim(),
                        Type     = VehicleType,
                        Category = VehicleCategory,
                        Model    = Model?.Trim() ?? "",
                        Color    = Color?.Trim() ?? "",
                        Status,
                        Id       = EditId
                    });
                TempData["Success"] = "Vehicle updated.";
            }
            catch (Exception ex) { TempData["Error"] = ex.Message; }
            return RedirectToPage();
        }

        // ── DELETE ────────────────────────────────────────────────────────
        public IActionResult OnPostDelete(int id)
        {
            if (!IsAuthorized()) return RedirectToPage("/Login");
            try
            {
                using var db = new MySqlConnection(_cs);
                db.Execute("DELETE FROM vehicles WHERE id = @Id", new { Id = id });
                TempData["Success"] = "Vehicle deleted.";
            }
            catch (Exception ex) { TempData["Error"] = ex.Message; }
            return RedirectToPage();
        }

        // ── STATUS TOGGLE ─────────────────────────────────────────────────
        public IActionResult OnPostSetStatus(int id, string status)
        {
            if (!IsAuthorized()) return RedirectToPage("/Login");
            try
            {
                using var db = new MySqlConnection(_cs);
                db.Execute("UPDATE vehicles SET status=@S, updated_at=NOW() WHERE id=@Id",
                    new { S = status, Id = id });
                TempData["Success"] = $"Status set to {status}.";
            }
            catch (Exception ex) { TempData["Error"] = ex.Message; }
            return RedirectToPage();
        }

        // ── ASSIGN DRIVER ─────────────────────────────────────────────────
        // Rules enforced:
        //  • One driver per vehicle — any existing driver on the target vehicle
        //    is first cleared.
        //  • One vehicle per driver — the selected driver is removed from any
        //    other vehicle they were previously assigned to.
        //  • Assigning sets vehicle status → Assigned; unassigning → Available.
        //  • updated_at records when the assignment was last changed.
        public IActionResult OnPostAssignDriver()
        {
            if (!IsAuthorized()) return RedirectToPage("/Login");
            try
            {
                using var db = new MySqlConnection(_cs);

                if (AssignDriverId.HasValue && AssignDriverId.Value > 0)
                {
                    // Accept driver, outsource_driver, private_driver, and PrivateCompanyRep roles
                    var driver = db.QueryFirstOrDefault<dynamic>(
                        $@"SELECT id, name FROM users
                          WHERE id = @Id
                            AND role IN ({RoleHelper.DriverRolesSqlIn})",
                        new { Id = AssignDriverId.Value });

                    if (driver == null)
                    {
                        TempData["Error"] = "Driver not found.";
                        return RedirectToPage();
                    }

                    string driverName = (string)driver.name;

                    // 1. Remove this driver from any OTHER vehicle they're currently on
                    db.Execute(@"
                        UPDATE vehicles
                        SET driver_id      = NULL,
                            driver_name    = NULL,
                            driver_user_id = NULL,
                            status         = CASE WHEN status = 'Assigned' THEN 'Available' ELSE status END,
                            updated_at     = NOW()
                        WHERE driver_user_id = @DriverId AND id != @VehicleId",
                        new { DriverId = AssignDriverId.Value, VehicleId = AssignVehicleId });

                    // 2. Clear any EXISTING driver from the target vehicle
                    db.Execute(@"
                        UPDATE vehicles
                        SET driver_id      = NULL,
                            driver_name    = NULL,
                            driver_user_id = NULL,
                            updated_at     = NOW()
                        WHERE id = @VehicleId AND (driver_user_id != @DriverId OR driver_user_id IS NULL)",
                        new { VehicleId = AssignVehicleId, DriverId = AssignDriverId.Value });

                    // 3. Assign driver → vehicle, stamp updated_at as the assignment date
                    db.Execute(@"
                        UPDATE vehicles
                        SET driver_id      = @DriverId,
                            driver_name    = @DriverName,
                            driver_user_id = @DriverId,
                            status         = 'Assigned',
                            updated_at     = NOW()
                        WHERE id = @VehicleId",
                        new {
                            DriverId   = AssignDriverId.Value,
                            DriverName = driverName,
                            VehicleId  = AssignVehicleId
                        });

                    var plate = db.ExecuteScalar<string>(
                        "SELECT plate_number FROM vehicles WHERE id = @Id",
                        new { Id = AssignVehicleId }) ?? "";

                    TempData["Success"] = $"Driver '{driverName}' assigned to vehicle {plate}.";
                }
                else
                {
                    // Unassign — clear driver fields, revert to Available
                    db.Execute(@"
                        UPDATE vehicles
                        SET driver_id      = NULL,
                            driver_name    = NULL,
                            driver_user_id = NULL,
                            status         = 'Available',
                            updated_at     = NOW()
                        WHERE id = @VehicleId",
                        new { VehicleId = AssignVehicleId });

                    TempData["Success"] = "Driver unassigned. Vehicle is now Available.";
                }
            }
            catch (Exception ex) { TempData["Error"] = "Assignment failed: " + ex.Message; }
            return RedirectToPage();
        }

        // ── LOAD DRIVERS ──────────────────────────────────────────────────
        // Includes driver, outsource_driver, and PrivateCompanyRep roles.
        // LEFT JOINs employees table to show HR registration status.
        private void LoadDrivers()
        {
            try
            {
                using var db = new MySqlConnection(_cs);
                // Load all drivers with their role — the assign modal JS will filter by vehicle category
                AppDrivers = db.Query<dynamic>($@"
                    SELECT u.id,
                           u.name,
                           u.phone,
                           u.role,
                           v.id           AS vehicleId,
                           v.plate_number AS assignedPlate,
                           v.vehicle_type AS vehicleType,
                           e.id           AS empId,
                           e.employee_code AS empCode,
                           e.department   AS empDept,
                           e.position     AS empPosition
                    FROM users u
                    LEFT JOIN vehicles v ON v.driver_user_id = u.id
                    LEFT JOIN employees e ON e.user_id = u.id
                    WHERE u.role IN ({RoleHelper.DriverRolesSqlIn})
                      AND u.is_active = 1
                      AND u.role NOT IN ('agency_driver')
                    ORDER BY u.name ASC").ToList();
            }
            catch { }
        }

        // ── LOAD VEHICLES ─────────────────────────────────────────────────
        private void Load()
        {
            using var db = new MySqlConnection(_cs);
            try
            {
                Vehicles = db.Query<Vehicle>(@"
                    SELECT id               AS Id,
                           plate_number     AS PlateNumber,
                           vehicle_type     AS VehicleType,
                           vehicle_category AS VehicleCategory,
                           model            AS Model,
                           color            AS Color,
                           driver_id        AS DriverId,
                           driver_name      AS DriverName,
                           driver_user_id   AS DriverUserId,
                           status           AS Status,
                           updated_at       AS UpdatedAt,
                           created_at       AS CreatedAt
                    FROM vehicles
                    ORDER BY plate_number ASC").ToList();
            }
            catch { }
        }
    }
}
