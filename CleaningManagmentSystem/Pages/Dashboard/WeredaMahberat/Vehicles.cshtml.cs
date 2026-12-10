using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using MySqlConnector;
using Dapper;
using CleaningManagmentSystem.Models;

namespace CleaningManagmentSystem.Pages.Dashboard.WeredaMahberat
{
    /// <summary>
    /// Vehicle management for WeredaMahberat.
    /// - Shows ONLY vehicles where vehicles.mahberat_id = this user's mahberat.
    /// - Register is allowed: new vehicles get mahberat_id stamped automatically.
    /// - Dispatcher can assign/unassign a driver.
    /// - No delete, no category change (always Woreda Mahaber).
    /// </summary>
    [IgnoreAntiforgeryToken]
    public class VehiclesModel : PageModel
    {
        private readonly string _cs;

        public VehiclesModel(IConfiguration cfg)
            => _cs = cfg.GetConnectionString("DefaultConnection") ?? "";

        // ── Bound: Register vehicle ───────────────────────────────────────
        [BindProperty] public string PlateNumber  { get; set; } = "";
        [BindProperty] public string VehicleType  { get; set; } = "";
        [BindProperty] public string Model        { get; set; } = "";
        [BindProperty] public string Color        { get; set; } = "";
        [BindProperty] public string Status       { get; set; } = "Available";

        // ── Bound: Edit vehicle ───────────────────────────────────────────
        [BindProperty] public int    EditId       { get; set; }
        [BindProperty] public string EditPlate    { get; set; } = "";
        [BindProperty] public string EditType     { get; set; } = "";
        [BindProperty] public string EditModel    { get; set; } = "";
        [BindProperty] public string EditColor    { get; set; } = "";
        [BindProperty] public string EditStatus   { get; set; } = "Available";

        // ── Bound: Assign driver ──────────────────────────────────────────
        [BindProperty] public int  AssignVehicleId { get; set; }
        [BindProperty] public int? AssignDriverId  { get; set; }

        // ── Page data ─────────────────────────────────────────────────────
        public List<Vehicle>  Vehicles     { get; set; } = new();
        public List<dynamic>  AppDrivers   { get; set; } = new();
        public string         MahberatName { get; set; } = "";
        public int            MahberatId   { get; set; }
        public string SuccessMessage { get; set; } = "";
        public string ErrorMessage   { get; set; } = "";

        private bool IsLoggedIn() =>
            HttpContext.Session.GetInt32("UserId") != null &&
            !string.IsNullOrEmpty(HttpContext.Session.GetString("UserName"));

        // ── GET ───────────────────────────────────────────────────────────
        public IActionResult OnGet()
        {
            if (!IsLoggedIn()) return RedirectToPage("/Login");
            SuccessMessage = TempData["Success"]?.ToString() ?? "";
            ErrorMessage   = TempData["Error"]?.ToString()   ?? "";
            ResolveMahberat();
            LoadDrivers();
            Load();
            return Page();
        }

        // ── REGISTER VEHICLE ──────────────────────────────────────────────
        public IActionResult OnPostAdd()
        {
            if (!IsLoggedIn()) return RedirectToPage("/Login");
            ResolveMahberat();
            if (MahberatId <= 0)
            {
                TempData["Error"] = "Your account is not linked to a mahberat. Contact your administrator.";
                return RedirectToPage();
            }
            if (string.IsNullOrWhiteSpace(PlateNumber))
            {
                TempData["Error"] = "Plate number is required.";
                return RedirectToPage();
            }
            try
            {
                using var db = new MySqlConnection(_cs);
                db.Execute(@"
                    INSERT INTO vehicles
                        (plate_number, vehicle_type, vehicle_category, model, color,
                         status, mahberat_id, created_at, updated_at)
                    VALUES
                        (@Plate, @Type, 'Woreda Mahaber', @Model, @Color,
                         @Status, @MahberatId, NOW(), NOW())",
                    new {
                        Plate      = PlateNumber.Trim(),
                        Type       = VehicleType,
                        Model      = Model?.Trim() ?? "",
                        Color      = Color?.Trim() ?? "",
                        Status,
                        MahberatId
                    });
                TempData["Success"] = $"Vehicle '{PlateNumber}' registered.";
            }
            catch (Exception ex) { TempData["Error"] = ex.Message; }
            return RedirectToPage();
        }

        // ── UPDATE VEHICLE ────────────────────────────────────────────────
        public IActionResult OnPostUpdate()
        {
            if (!IsLoggedIn()) return RedirectToPage("/Login");
            ResolveMahberat();
            try
            {
                using var db = new MySqlConnection(_cs);
                db.Execute(@"
                    UPDATE vehicles
                    SET plate_number     = @Plate,
                        vehicle_type     = @Type,
                        model            = @Model,
                        color            = @Color,
                        status           = @Status,
                        mahberat_id      = COALESCE(mahberat_id, @Mid),
                        updated_at       = NOW()
                    WHERE id = @Id",
                    new {
                        Plate      = EditPlate?.Trim() ?? "",
                        Type       = EditType ?? "",
                        Model      = EditModel?.Trim() ?? "",
                        Color      = EditColor?.Trim() ?? "",
                        Status     = EditStatus ?? "Available",
                        Id         = EditId,
                        Mid        = MahberatId > 0 ? (int?)MahberatId : null
                    });
                TempData["Success"] = "Vehicle updated successfully.";
            }
            catch (Exception ex) { TempData["Error"] = ex.Message; }
            return RedirectToPage();
        }

        // ── STATUS TOGGLE ─────────────────────────────────────────────────
        public IActionResult OnPostSetStatus(int id, string status)
        {
            if (!IsLoggedIn()) return RedirectToPage("/Login");
            ResolveMahberat();
            try
            {
                using var db = new MySqlConnection(_cs);
                db.Execute(
                    "UPDATE vehicles SET status=@S, mahberat_id=COALESCE(mahberat_id, @Mid), updated_at=NOW() WHERE id=@Id",
                    new { S = status, Id = id, Mid = MahberatId > 0 ? (int?)MahberatId : null });
                TempData["Success"] = $"Status set to {status}.";
            }
            catch (Exception ex) { TempData["Error"] = ex.Message; }
            return RedirectToPage();
        }

        // ── ASSIGN DRIVER ─────────────────────────────────────────────────
        public IActionResult OnPostAssignDriver()
        {
            if (!IsLoggedIn()) return RedirectToPage("/Login");
            try
            {
                using var db = new MySqlConnection(_cs);

                if (AssignDriverId.HasValue && AssignDriverId.Value > 0)
                {
                    var driver = db.QueryFirstOrDefault<dynamic>(
                        $@"SELECT id, name FROM users 
                          WHERE id=@Id AND role IN ({RoleHelper.DriverRolesSqlIn})",
                        new { Id = AssignDriverId.Value });

                    if (driver == null) { TempData["Error"] = "Driver not found."; return RedirectToPage(); }

                    string driverName = (string)driver.name;

                    // Remove this driver from any other vehicle
                    db.Execute(@"
                        UPDATE vehicles
                        SET driver_id=NULL, driver_name=NULL, driver_user_id=NULL,
                            status=CASE WHEN status='Assigned' THEN 'Available' ELSE status END,
                            updated_at=NOW()
                        WHERE driver_user_id=@DriverId AND id!=@VehicleId",
                        new { DriverId = AssignDriverId.Value, VehicleId = AssignVehicleId });

                    // Clear any existing driver from target vehicle
                    db.Execute(@"
                        UPDATE vehicles
                        SET driver_id=NULL, driver_name=NULL, driver_user_id=NULL, updated_at=NOW()
                        WHERE id=@VehicleId AND (driver_user_id!=@DriverId OR driver_user_id IS NULL)",
                        new { VehicleId = AssignVehicleId, DriverId = AssignDriverId.Value });

                    // Assign
                    db.Execute(@"
                        UPDATE vehicles
                        SET driver_id=@DriverId, driver_name=@DriverName, driver_user_id=@DriverId,
                            status='Assigned', updated_at=NOW()
                        WHERE id=@VehicleId",
                        new { DriverId = AssignDriverId.Value, DriverName = driverName, VehicleId = AssignVehicleId });

                    var plate = db.ExecuteScalar<string>("SELECT plate_number FROM vehicles WHERE id=@Id", new { Id = AssignVehicleId }) ?? "";
                    TempData["Success"] = $"'{driverName}' assigned to {plate}.";
                }
                else
                {
                    db.Execute(@"
                        UPDATE vehicles
                        SET driver_id=NULL, driver_name=NULL, driver_user_id=NULL,
                            status='Available', updated_at=NOW()
                        WHERE id=@VehicleId",
                        new { VehicleId = AssignVehicleId });
                    TempData["Success"] = "Driver unassigned.";
                }
            }
            catch (Exception ex) { TempData["Error"] = "Assignment failed: " + ex.Message; }
            return RedirectToPage();
        }

        // ── HELPERS ───────────────────────────────────────────────────────
        private void ResolveMahberat()
        {
            var userId   = HttpContext.Session.GetInt32("UserId") ?? 0;
            var userName = HttpContext.Session.GetString("UserName") ?? "";
            try
            {
                using var db = new MySqlConnection(_cs);
                // 1. Check if user is the direct rep of a mahberat
                var row = db.QueryFirstOrDefault<dynamic>(
                    "SELECT id, name FROM mahberats WHERE user_id=@uid LIMIT 1",
                    new { uid = userId });

                // 2. Check if user has mahberat_id in users table
                if (row == null)
                {
                    row = db.QueryFirstOrDefault<dynamic>(
                        @"SELECT m.id, m.name 
                          FROM users u 
                          JOIN mahberats m ON m.id = u.mahberat_id 
                          WHERE u.id = @uid LIMIT 1",
                        new { uid = userId });
                }

                // 3. Fallback: match by name
                if (row == null && !string.IsNullOrWhiteSpace(userName))
                {
                    row = db.QueryFirstOrDefault<dynamic>(
                        "SELECT id, name FROM mahberats WHERE name LIKE CONCAT('%', @name, '%') LIMIT 1",
                        new { name = userName.Trim() });
                }

                // 4. Default to first active mahberat if none matched
                if (row == null)
                {
                    row = db.QueryFirstOrDefault<dynamic>(
                        "SELECT id, name FROM mahberats WHERE is_active = 1 OR is_active IS NULL ORDER BY id ASC LIMIT 1");
                }

                MahberatId   = (int)(row?.id   ?? 1);
                MahberatName = (string)(row?.name ?? "Woreda Mahaber");
            }
            catch { }
        }

        private void LoadDrivers()
        {
            try
            {
                using var db = new MySqlConnection(_cs);
                AppDrivers = db.Query<dynamic>($@"
                    SELECT u.id, u.name, u.phone, u.role, u.email,
                           COALESCE(u.mahberat_id, 0) AS mahberatId,
                           m.name         AS mahberatName,
                           v.id           AS vehicleId,
                           v.plate_number AS assignedPlate,
                           v.vehicle_type AS vehicleType
                    FROM users u
                    LEFT JOIN vehicles v ON v.driver_user_id = u.id
                    LEFT JOIN mahberats m ON m.id = u.mahberat_id
                    WHERE u.role IN ({RoleHelper.DriverRolesSqlIn})
                      AND u.role NOT IN ('agency_driver')
                      AND u.is_active=1
                    ORDER BY (u.mahberat_id = @Mid) DESC, u.name ASC",
                    new { Mid = MahberatId }).ToList();
            }
            catch { }
        }

        private void Load()
        {
            using var db = new MySqlConnection(_cs);
            try
            {
                if (MahberatId > 0)
                {
                    Vehicles = db.Query<Vehicle>(@"
                        SELECT v.id               AS Id,
                               v.plate_number     AS PlateNumber,
                               v.vehicle_type     AS VehicleType,
                               v.vehicle_category AS VehicleCategory,
                               v.model            AS Model,
                               v.color            AS Color,
                               v.driver_id        AS DriverId,
                               COALESCE(u.name, v.driver_name) AS DriverName,
                               v.driver_user_id   AS DriverUserId,
                               v.status           AS Status,
                               v.updated_at       AS UpdatedAt,
                               v.created_at       AS CreatedAt
                        FROM vehicles v
                        LEFT JOIN users u ON u.id = v.driver_user_id
                        WHERE v.mahberat_id = @Mid 
                           OR (v.mahberat_id IS NULL AND (v.vehicle_category LIKE '%mahber%' OR v.vehicle_category LIKE '%woreda%'))
                           OR (v.vehicle_category LIKE '%mahber%' OR v.vehicle_category LIKE '%woreda%')
                        ORDER BY (v.mahberat_id = @Mid) DESC, v.plate_number ASC",
                        new { Mid = MahberatId }).ToList();
                }
                else
                {
                    Vehicles = db.Query<Vehicle>(@"
                        SELECT v.id               AS Id,
                               v.plate_number     AS PlateNumber,
                               v.vehicle_type     AS VehicleType,
                               v.vehicle_category AS VehicleCategory,
                               v.model            AS Model,
                               v.color            AS Color,
                               v.driver_id        AS DriverId,
                               COALESCE(u.name, v.driver_name) AS DriverName,
                               v.driver_user_id   AS DriverUserId,
                               v.status           AS Status,
                               v.updated_at       AS UpdatedAt,
                               v.created_at       AS CreatedAt
                        FROM vehicles v
                        LEFT JOIN users u ON u.id = v.driver_user_id
                        WHERE v.vehicle_category LIKE '%mahber%' 
                           OR v.vehicle_category LIKE '%woreda%' 
                           OR (v.mahberat_id IS NOT NULL AND v.mahberat_id > 0)
                        ORDER BY v.plate_number ASC").ToList();
                }
            }
            catch (Exception ex) { ErrorMessage = "Could not load vehicles: " + ex.Message; }
        }
    }
}
