using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using MySqlConnector;
using Dapper;

using CleaningManagmentSystem.Models;
namespace CleaningManagmentSystem.Pages.Dashboard.DispatchOfficer
{
    /// <summary>
    /// Driver roster page for Dispatch Officer.
    /// Accounts are created by Admin (role='driver') – no registration here.
    /// This page only:
    ///   1. Lists all driver accounts
    ///   2. Assigns / unassigns a vehicle to a driver
    ///   3. Links a driver to a company / mahberat
    /// </summary>
    [IgnoreAntiforgeryToken]
    public class DriversModel : PageModel
    {
        private readonly string _cs;

        public DriversModel(IConfiguration cfg)
            => _cs = cfg.GetConnectionString("DefaultConnection") ?? "";

        // ── Bound: Assign vehicle ─────────────────────────────────────────────────
        [BindProperty] public int  AssignDriverId  { get; set; }
        [BindProperty] public int? AssignVehicleId { get; set; }  // null = unassign

        // Link driver to company / mahberat
        [BindProperty] public int    LinkDriverId  { get; set; }
        [BindProperty] public int?   LinkCompanyId { get; set; }  // outsource_company_id, private_company_id, or mahberat_id
        [BindProperty] public string LinkCategory  { get; set; } = ""; // "Outsource" | "Private" | "Mahberat"

        // ── Page data ─────────────────────────────────────────────────────────────
        public List<dynamic> Drivers            { get; set; } = new();
        public List<dynamic> Vehicles           { get; set; } = new();   // available + already-assigned
        public List<dynamic> OutsourceCompanies { get; set; } = new();
        public List<dynamic> PrivateCompanies   { get; set; } = new();
        public List<dynamic> Mahberats          { get; set; } = new();

        public string SuccessMessage { get; set; } = "";
        public string ErrorMessage   { get; set; } = "";

        private bool IsAuthorized() =>
            (HttpContext.Session.GetString("UserRole") ?? "").ToLower()
                is "dispatchofficer" or "dispatch_officer" or "manager" or "superadmin";

        // ── GET ────────────────────────────────────────────────────────────────────
        public IActionResult OnGet()
        {
            if (HttpContext.Session.GetInt32("UserId") == null) return RedirectToPage("/Login");
            if (!IsAuthorized()) return RedirectToPage("/Login");
            SuccessMessage = TempData["Success"]?.ToString() ?? "";
            ErrorMessage   = TempData["Error"]?.ToString()   ?? "";
            LoadDrivers();
            LoadVehicles();
            LoadCompanies();
            return Page();
        }

        // ── ASSIGN VEHICLE ────────────────────────────────────────────────────────
        // Links (or unlinks) a vehicle to the selected driver.
        public IActionResult OnPostAssignVehicle()
        {
            if (!IsAuthorized()) return RedirectToPage("/Login");
            try
            {
                using var db = new MySqlConnection(_cs);

                // Accept driver, outsource_driver, private_driver, and PrivateCompanyRep roles
                var driver = db.QueryFirstOrDefault<dynamic>(
                    $@"SELECT id, name FROM users
                      WHERE id = @Id
                        AND role IN ({RoleHelper.DriverRolesSqlIn})",
                    new { Id = AssignDriverId });

                if (driver == null)
                {
                    TempData["Error"] = "Driver not found.";
                    return RedirectToPage();
                }

                string driverName = (string)driver.name;

                // Always clear this driver from any vehicle they may already be on
                db.Execute(@"
                    UPDATE vehicles
                    SET driver_id      = NULL,
                        driver_name    = NULL,
                        driver_user_id = NULL,
                        status         = CASE WHEN status = 'Assigned' THEN 'Available' ELSE status END,
                        updated_at     = NOW()
                    WHERE driver_user_id = @DriverId",
                    new { DriverId = AssignDriverId });

                if (AssignVehicleId.HasValue && AssignVehicleId.Value > 0)
                {
                    // Clear any other driver that may already be on this vehicle
                    db.Execute(@"
                        UPDATE vehicles
                        SET driver_id      = NULL,
                        driver_name    = NULL,
                        driver_user_id = NULL,
                        updated_at     = NOW()
                    WHERE id = @VehicleId AND driver_user_id != @DriverId",
                    new { VehicleId = AssignVehicleId.Value, DriverId = AssignDriverId });

                    // Assign driver → vehicle
                    db.Execute(@"
                        UPDATE vehicles
                        SET driver_id      = @DriverId,
                            driver_name    = @DriverName,
                            driver_user_id = @DriverId,
                            status         = 'Assigned',
                            updated_at     = NOW()
                        WHERE id = @VehicleId",
                        new {
                            DriverId   = AssignDriverId,
                            DriverName = driverName,
                            VehicleId  = AssignVehicleId.Value
                        });

                    // Look up plate for success message
                    var plate = db.ExecuteScalar<string>(
                        "SELECT plate_number FROM vehicles WHERE id = @Id",
                        new { Id = AssignVehicleId.Value }) ?? "";

                    TempData["Success"] = $"'{driverName}' assigned to vehicle {plate}.";
                }
                else
                {
                    // Unassign only
                    TempData["Success"] = $"'{driverName}' unassigned from vehicle.";
                }
            }
            catch (Exception ex) { TempData["Error"] = "Assignment failed: " + ex.Message; }
            return RedirectToPage();
        }

        // ── LINK DRIVER TO COMPANY / MAHBERAT ─────────────────────────────────────
        public IActionResult OnPostLinkCompany()
        {
            if (!IsAuthorized()) return RedirectToPage("/Login");
            try
            {
                using var db = new MySqlConnection(_cs);

                var driver = db.QueryFirstOrDefault<dynamic>(
                    $"SELECT id, name, role FROM users WHERE id = @Id AND role IN ({RoleHelper.DriverRolesSqlIn})",
                    new { Id = LinkDriverId });

                if (driver == null) { TempData["Error"] = "Driver not found."; return RedirectToPage(); }

                string role = ((string?)driver.role ?? "").ToLower();
                string driverName = (string)driver.name;

                if (role == "outsource_driver" || role == "outsource" || role == "cleaner")
                {
                    db.Execute(@"
                        UPDATE users
                        SET outsource_company_id = @Cid,
                            role = CASE WHEN LOWER(TRIM(role)) = 'driver' THEN 'outsource_driver' ELSE role END,
                            updated_at = NOW()
                        WHERE id = @Id",
                        new { Cid = LinkCompanyId, Id = LinkDriverId });
                    var name = db.QueryFirstOrDefault<string>("SELECT company_name FROM outsource_companies WHERE id = @Id", new { Id = LinkCompanyId }) ?? "—";
                    TempData["Success"] = $"'{driverName}' linked to outsource company '{name}'.";
                }
                else if (role == "private_driver" || role == "privatecompanyrep" || role == "privatecompany")
                {
                    db.Execute("UPDATE users SET private_company_id = @Cid WHERE id = @Id",
                        new { Cid = LinkCompanyId, Id = LinkDriverId });
                    if (LinkCompanyId.HasValue && LinkCompanyId > 0)
                        db.Execute("UPDATE private_cleaning_companies SET rep_user_id = @Uid, updated_at = NOW() WHERE id = @Cid AND (rep_user_id IS NULL OR rep_user_id = 0)",
                            new { Uid = LinkDriverId, Cid = LinkCompanyId.Value });
                    var name = db.QueryFirstOrDefault<string>("SELECT company_name FROM private_cleaning_companies WHERE id = @Id", new { Id = LinkCompanyId }) ?? "—";
                    TempData["Success"] = $"'{driverName}' linked to private company '{name}'.";
                }
                else // regular driver → mahberat
                {
                    db.Execute("UPDATE users SET mahberat_id = @Cid WHERE id = @Id",
                        new { Cid = LinkCompanyId, Id = LinkDriverId });
                    var name = db.QueryFirstOrDefault<string>("SELECT name FROM mahberats WHERE id = @Id", new { Id = LinkCompanyId }) ?? "—";
                    TempData["Success"] = $"'{driverName}' linked to mahberat '{name}'.";
                }
            }
            catch (Exception ex) { TempData["Error"] = "Link failed: " + ex.Message; }
            return RedirectToPage();
        }

        // ── LOAD ───────────────────────────────────────────────────────────────────
        private void LoadDrivers()
        {
            try
            {
                using var db = new MySqlConnection(_cs);
                Drivers = db.Query<dynamic>($@"
                    SELECT u.id,
                           u.name,
                           u.email,
                           u.phone,
                           u.role,
                           u.is_active      AS isActive,
                           u.created_at     AS createdAt,
                           {RoleHelper.DriverCategorySqlCase("u")} AS category,
                           v.id             AS vehicleId,
                           v.plate_number   AS assignedPlate,
                           v.vehicle_type   AS vehicleType,
                           v.vehicle_category AS vehicleCategory,
                           d.license_number AS licenseNumber,
                           d.license_type   AS licenseType,
                           d.license_expiry AS licenseExpiry,
                           e.id             AS empId,
                           e.employee_code  AS empCode,
                           e.department     AS empDept,
                           e.position       AS empPosition,
                           e.employment_status AS empStatus,
                           COALESCE(u.outsource_company_id, 0) AS outsourceCompanyId,
                           COALESCE(u.private_company_id,   0) AS privateCompanyId,
                           COALESCE(u.mahberat_id,          0) AS mahberatId,
                           oc.company_name AS outsourceCompanyName,
                           pc.company_name AS privateCompanyName,
                           mh.name         AS mahberatName
                    FROM users u
                    LEFT JOIN vehicles v ON v.driver_user_id = u.id
                    LEFT JOIN drivers  d ON d.email = u.email
                    LEFT JOIN employees e ON e.user_id = u.id
                    LEFT JOIN outsource_companies        oc ON oc.id = u.outsource_company_id
                    LEFT JOIN private_cleaning_companies pc ON pc.id = u.private_company_id
                    LEFT JOIN mahberats                  mh ON mh.id = u.mahberat_id
                    WHERE u.role IN ({RoleHelper.DriverRolesSqlIn})
                    ORDER BY u.name ASC").ToList();
            }
            catch (Exception ex) { ErrorMessage = "Could not load drivers: " + ex.Message; }
        }

        private void LoadVehicles()
        {
            try
            {
                using var db = new MySqlConnection(_cs);
                // Return all non-maintenance vehicles so dispatch can assign any of them
                Vehicles = db.Query<dynamic>(@"
                    SELECT id,
                           plate_number     AS plate,
                           vehicle_type     AS vehicleType,
                           vehicle_category AS vehicleCategory,
                           model,
                           color,
                           status,
                           driver_user_id   AS driverUserId,
                           driver_name      AS driverName
                    FROM vehicles
                    WHERE status != 'Maintenance'
                    ORDER BY plate_number ASC").ToList();
            }
            catch { }
        }

        private void LoadCompanies()
        {
            try
            {
                using var db = new MySqlConnection(_cs);
                OutsourceCompanies = db.Query<dynamic>(@"
                    SELECT MIN(id) AS id, MIN(TRIM(company_name)) AS name
                    FROM outsource_companies
                    WHERE COALESCE(status, 'Active') = 'Active' AND company_name IS NOT NULL AND TRIM(company_name) != ''
                    GROUP BY LOWER(TRIM(company_name))
                    ORDER BY MIN(TRIM(company_name)) ASC").ToList();
                PrivateCompanies = db.Query<dynamic>(
                    "SELECT id, company_name AS name FROM private_cleaning_companies WHERE COALESCE(is_active,1)=1 AND COALESCE(status,'Active')='Active' ORDER BY company_name ASC").ToList();
                Mahberats = db.Query<dynamic>(
                    "SELECT id, name FROM mahberats WHERE is_active = TRUE ORDER BY name ASC").ToList();
            }
            catch { }
        }
    }
}
