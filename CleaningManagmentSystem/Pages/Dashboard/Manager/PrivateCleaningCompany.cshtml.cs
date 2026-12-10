using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using MySqlConnector;
using Dapper;

namespace CleaningManagmentSystem.Pages.Dashboard.Manager
{
    public class PrivateCleaningCompanyModel : PageModel
    {
        private readonly string _cs;

        public List<ManagerPrivateCompanyRow> Companies     { get; set; } = new();
        public List<ManagerAvailableUser>     AvailableUsers { get; set; } = new();
        public List<dynamic>                  SubCities      { get; set; } = new();
        public string SuccessMessage { get; set; } = "";
        public string ErrorMessage   { get; set; } = "";

        public PrivateCleaningCompanyModel(IConfiguration cfg)
            => _cs = cfg.GetConnectionString("DefaultConnection") ?? "";

        // ── GET ──────────────────────────────────────────────────────────────
        public IActionResult OnGet()
        {
            var role = (HttpContext.Session.GetString("UserRole") ?? "").ToLower();
            if (string.IsNullOrEmpty(HttpContext.Session.GetString("UserName")) ||
                role is not ("manager" or "superadmin" or "hr" or "privatecompanyrep" or "devadmin"))
                return RedirectToPage("/Login");

            LoadData();
            return Page();
        }

        // ── POST ─────────────────────────────────────────────────────────────
        public IActionResult OnPost()
        {
            var role = (HttpContext.Session.GetString("UserRole") ?? "").ToLower();
            if (string.IsNullOrEmpty(HttpContext.Session.GetString("UserName")) ||
                role is not ("manager" or "superadmin" or "hr" or "privatecompanyrep" or "devadmin"))
                return RedirectToPage("/Login");

            string F(string k) => Request.Form[k].ToString().Trim();

            var action = F("action");
            int.TryParse(F("Id"), out int id);

            try
            {
                using var db = new MySqlConnection(_cs);

                switch (action)
                {
                    // ── Create company ────────────────────────────────────
                    case "create":
                        var cn = F("CompanyName");
                        if (string.IsNullOrWhiteSpace(cn))
                            throw new Exception("Company Name is required.");

                        int? repUserId = null;
                        if (int.TryParse(F("RepUserId"), out int uidVal) && uidVal > 0)
                            repUserId = uidVal;

                        int newCompanyId = db.ExecuteScalar<int>(
                            @"INSERT INTO private_cleaning_companies
                                (company_name, contact_person, phone, email,
                                 license_number, status, services_offered, address,
                                 is_active, rep_user_id, created_at, updated_at)
                              VALUES
                                (@cn, @cp, @ph, @em, @ln, @st, @sv, @ad, 1, @repUserId, NOW(), NOW());
                              SELECT LAST_INSERT_ID();",
                            new {
                                cn,
                                cp = string.IsNullOrWhiteSpace(F("ContactPerson")) ? F("NewRepName") : F("ContactPerson"),
                                ph = string.IsNullOrWhiteSpace(F("Phone")) ? F("NewRepPhone") : F("Phone"),
                                em = string.IsNullOrWhiteSpace(F("Email")) ? F("NewRepEmail") : F("Email"),
                                ln = F("LicenseNumber"),
                                st = string.IsNullOrEmpty(F("Status")) ? "Active" : F("Status"),
                                sv = F("ServicesOffered"),
                                ad = string.IsNullOrWhiteSpace(F("Address")) ? F("NewRepAddress") : F("Address"),
                                repUserId
                            });

                        if (string.Equals(F("RepAccountMode"), "new", StringComparison.OrdinalIgnoreCase)
                            && !string.IsNullOrWhiteSpace(F("NewRepEmail")))
                        {
                            var repEmail = F("NewRepEmail");
                            var existingU = db.QueryFirstOrDefault<dynamic>(
                                "SELECT id FROM users WHERE LOWER(TRIM(email)) = LOWER(TRIM(@e)) LIMIT 1",
                                new { e = repEmail });
                            int newRepUid;
                            if (existingU == null)
                            {
                                var repPwd = string.IsNullOrWhiteSpace(F("NewRepPassword")) ? "Yeka@1234" : F("NewRepPassword");
                                var repName = string.IsNullOrWhiteSpace(F("NewRepName")) ? cn : F("NewRepName");
                                bool repActive = Request.Form["NewRepActive"].ToString().Contains("true", StringComparison.OrdinalIgnoreCase);
                                newRepUid = db.ExecuteScalar<int>(
                                    @"INSERT INTO users
                                        (name, email, password, role, phone, address, private_company_id, is_active, is_mobile, is_default_password, created_at, updated_at)
                                      VALUES
                                        (@n, @e, @pw, 'PrivateCompanyRep', @ph, @ad, @cid, @act, 1, 1, NOW(), NOW());
                                      SELECT LAST_INSERT_ID();",
                                    new { n = repName, e = repEmail, pw = repPwd, ph = F("NewRepPhone"), ad = F("NewRepAddress"), cid = newCompanyId, act = repActive ? 1 : 0 });
                            }
                            else
                            {
                                newRepUid = Convert.ToInt32(existingU.id);
                                db.Execute("UPDATE users SET role='PrivateCompanyRep', private_company_id=@cid, is_mobile=1, updated_at=NOW() WHERE id=@uid",
                                    new { cid = newCompanyId, uid = newRepUid });
                            }
                            db.Execute("UPDATE private_cleaning_companies SET rep_user_id=@uid, updated_at=NOW() WHERE id=@cid",
                                new { uid = newRepUid, cid = newCompanyId });
                        }
                        else if (repUserId.HasValue)
                        {
                            db.Execute(
                                "UPDATE users SET role='PrivateCompanyRep', private_company_id=@cid, is_mobile=1, updated_at=NOW() WHERE id=@uid",
                                new { cid = newCompanyId, uid = repUserId.Value });
                        }

                        SuccessMessage = $"Company '{cn}' created successfully!";
                        break;

                    // ── Update company ────────────────────────────────────
                    case "update":
                        if (id <= 0)
                            throw new Exception("Invalid company ID — please try again.");

                        var cnUpdate = F("CompanyName");
                        if (string.IsNullOrWhiteSpace(cnUpdate))
                            throw new Exception("Company Name is required.");

                        int? updateRepUserId = null;
                        if (int.TryParse(F("RepUserId"), out int uidValUpdate) && uidValUpdate > 0)
                            updateRepUserId = uidValUpdate;

                        var existingRepUserId = db.QueryFirstOrDefault<int?>(
                            "SELECT rep_user_id FROM private_cleaning_companies WHERE id=@id",
                            new { id });

                        var finalRepUserId = updateRepUserId ?? existingRepUserId;

                        if (finalRepUserId.HasValue && finalRepUserId != existingRepUserId)
                            db.Execute(
                                "UPDATE users SET role='PrivateCompanyRep', updated_at=NOW() WHERE id=@uid",
                                new { uid = finalRepUserId.Value });

                        var rowsUpdated = db.Execute(
                            @"UPDATE private_cleaning_companies SET
                                company_name=@cn, contact_person=@cp, phone=@ph,
                                email=@em, license_number=@ln, status=@st,
                                services_offered=@sv, address=@ad,
                                rep_user_id=@repUserId, updated_at=NOW()
                              WHERE id=@id",
                            new {
                                cn = cnUpdate, cp = F("ContactPerson"),
                                ph = F("Phone"), em = F("Email"),
                                ln = F("LicenseNumber"),
                                st = string.IsNullOrEmpty(F("Status")) ? "Active" : F("Status"),
                                sv = F("ServicesOffered"), ad = F("Address"),
                                repUserId = finalRepUserId, id
                            });

                        SuccessMessage = rowsUpdated > 0
                            ? $"Company '{cnUpdate}' updated successfully."
                            : "No changes were saved — company not found.";
                        break;

                    // ── Delete company ─────────────────────────────────────
                    case "delete":
                        try { db.Execute("UPDATE users SET private_company_id=NULL, updated_at=NOW() WHERE private_company_id=@id", new { id }); } catch { }
                        try { db.Execute("UPDATE private_company_receipts SET company_id=NULL WHERE company_id=@id", new { id }); } catch { }
                        db.Execute("DELETE FROM private_cleaning_companies WHERE id=@id", new { id });
                        SuccessMessage = "Company deleted successfully.";
                        break;

                    // ── Toggle status ─────────────────────────────────────
                    case "toggle":
                        db.Execute(
                            @"UPDATE private_cleaning_companies
                              SET status    = CASE WHEN status='Active' THEN 'Inactive' ELSE 'Active' END,
                                  is_active = CASE WHEN status='Active' THEN 0 ELSE 1 END,
                                  updated_at = NOW()
                              WHERE id=@id", new { id });
                        SuccessMessage = "Status toggled.";
                        break;

                    // ── Link existing user ────────────────────────────────
                    case "link_user":
                        int.TryParse(F("UserId"), out int userId);
                        if (userId == 0) throw new Exception("Please select a user.");

                        var userInfo = db.QueryFirstOrDefault<dynamic>(
                            "SELECT id, name, email FROM users WHERE id=@uid AND is_active=1",
                            new { uid = userId });
                        if (userInfo == null) throw new Exception("User not found or inactive.");

                        // Unlink from previous company if needed
                        var prevCompanyId = db.QueryFirstOrDefault<int?>(
                            "SELECT id FROM private_cleaning_companies WHERE rep_user_id=@uid AND id != @id",
                            new { uid = userId, id });
                        if (prevCompanyId.HasValue)
                            db.Execute(
                                "UPDATE private_cleaning_companies SET rep_user_id=NULL, updated_at=NOW() WHERE id=@old",
                                new { old = prevCompanyId.Value });

                        db.Execute("UPDATE users SET role='PrivateCompanyRep', private_company_id=@id, updated_at=NOW() WHERE id=@uid", new { uid = userId, id });
                        db.Execute("UPDATE private_cleaning_companies SET rep_user_id=@uid, updated_at=NOW() WHERE id=@id", new { uid = userId, id });

                        SuccessMessage = $"User '{(string)userInfo.name}' linked as PrivateCompanyRep (web & mobile).";
                        break;

                    // ── Unlink user ───────────────────────────────────────
                    case "unlink_user":
                        var curRepId = db.QueryFirstOrDefault<int?>(
                            "SELECT rep_user_id FROM private_cleaning_companies WHERE id=@id", new { id });
                        db.Execute(
                            "UPDATE private_cleaning_companies SET rep_user_id=NULL, updated_at=NOW() WHERE id=@id",
                            new { id });
                        if (curRepId.HasValue)
                            db.Execute("UPDATE users SET private_company_id=NULL, updated_at=NOW() WHERE id=@uid", new { uid = curRepId.Value });
                        SuccessMessage = "User unlinked from company.";
                        break;

                    // ── Register & link new user ──────────────────────────
                    case "register_and_link_user":
                        var newName  = F("NewUserName");
                        var newEmail = F("NewUserEmail");
                        var newPass  = F("NewUserPassword");

                        if (string.IsNullOrWhiteSpace(newName))  throw new Exception("Representative name is required.");
                        if (string.IsNullOrWhiteSpace(newEmail)) throw new Exception("Representative email is required.");
                        if (string.IsNullOrWhiteSpace(newPass))  throw new Exception("Password is required.");

                        var emailExists = db.QueryFirstOrDefault<int>(
                            "SELECT COUNT(*) FROM users WHERE email=@e", new { e = newEmail });
                        if (emailExists > 0) throw new Exception($"Email '{newEmail}' is already registered.");

                        var adminId = HttpContext.Session.GetInt32("UserId") ?? 0;
                        db.Execute(
                            @"INSERT INTO users (name, email, password, role, phone, address, is_active, created_by, created_at, updated_at)
                              VALUES (@n, @e, @pw, 'PrivateCompanyRep', @ph, @ad, 1, @cb, NOW(), NOW())",
                            new { n = newName, e = newEmail, pw = newPass,
                                  ph = F("NewUserPhone"), ad = F("NewUserAddress"), cb = adminId });

                        var newUserId = db.QueryFirst<int>("SELECT LAST_INSERT_ID()");
                        db.Execute(
                            "UPDATE private_cleaning_companies SET rep_user_id=@uid, updated_at=NOW() WHERE id=@id",
                            new { uid = newUserId, id });

                        SuccessMessage = $"Representative '{newName}' registered and linked successfully.";
                        break;

                    default:
                        ErrorMessage = $"Unknown action: '{action}'";
                        break;
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[Manager.PrivateCompany] ERROR: {ex.Message}");
                ErrorMessage = ex.Message.Contains("Duplicate entry")
                    ? "That email is already registered."
                    : ex.Message;
            }

            LoadData();
            return Page();
        }

        // ── Helpers ───────────────────────────────────────────────────────────
        private void LoadData()
        {
            try
            {
                using var db = new MySqlConnection(_cs);

                Companies = db.Query<ManagerPrivateCompanyRow>(
                    @"SELECT p.id,
                             p.company_name  AS CompanyName,
                             p.license_number AS LicenseNumber,
                             p.contact_person AS ContactPerson,
                             p.phone, p.email, p.address,
                             p.services_offered AS ServicesOffered,
                             p.status,
                             (SELECT COUNT(*) FROM users ud WHERE ud.private_company_id = p.id AND ud.is_active = 1 AND LOWER(TRIM(ud.role)) IN ('private_driver', 'privatedriver', 'private driver')) AS DriverCount,
                             u.id     AS RepUserId,
                             u.name   AS RepUserName,
                             u.email  AS RepUserEmail,
                             u.phone  AS RepUserPhone,
                             u.is_active AS RepUserActive
                      FROM private_cleaning_companies p
                      LEFT JOIN users u ON u.id = p.rep_user_id
                      ORDER BY p.id DESC").ToList();

                AvailableUsers = db.Query<ManagerAvailableUser>(
                    @"SELECT u.id, u.name, u.email, u.role, u.phone,
                             COALESCE(p.company_name,'') AS LinkedCompany
                      FROM users u
                      LEFT JOIN private_cleaning_companies p ON p.rep_user_id = u.id
                      WHERE u.is_active = 1
                      ORDER BY u.name ASC").ToList();

                SubCities = db.Query<dynamic>("SELECT id, name FROM sub_cities WHERE is_active = 1 ORDER BY name ASC").ToList();
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[Manager.PrivateCompany.LoadData] {ex.Message}");
                ErrorMessage = "Error loading data.";
            }
        }

        // ── AJAX: Manage Drivers inside Private Company ───────────────────
        public IActionResult OnGetDrivers(int companyId)
        {
            using var db = new MySqlConnection(_cs);
            var drivers = db.Query<dynamic>(@"
                SELECT u.id, u.name, u.email, u.phone, u.role, u.is_active,
                       COALESCE(MAX(v.plate_number), '') AS plate_number,
                       COALESCE(MAX(v.vehicle_type), '') AS vehicle_type
                FROM users u
                LEFT JOIN vehicles v ON (v.driver_user_id = u.id OR v.driver_id = u.id)
                WHERE u.private_company_id = @Cid
                  AND LOWER(TRIM(u.role)) IN ('private_driver', 'privatedriver', 'private driver')
                GROUP BY u.id, u.name, u.email, u.phone, u.role, u.is_active
                ORDER BY u.name ASC", new { Cid = companyId }).ToList();

            var availableDrivers = db.Query<dynamic>(@"
                SELECT u.id, u.name, u.email, u.phone, u.role
                FROM users u
                WHERE (u.private_company_id IS NULL OR u.private_company_id = 0)
                  AND (u.outsource_company_id IS NULL OR u.outsource_company_id = 0)
                  AND (u.mahberat_id IS NULL OR u.mahberat_id = 0)
                  AND LOWER(TRIM(u.role)) IN ('private_driver', 'privatedriver', 'private driver')
                  AND u.is_active = 1
                ORDER BY u.name ASC").ToList();

            var vehicles = db.Query<dynamic>(@"
                SELECT id, plate_number, vehicle_type, vehicle_category,
                       COALESCE(driver_user_id, 0) AS driver_user_id,
                       COALESCE(driver_name, '') AS driver_name
                FROM vehicles
                WHERE status != 'Maintenance'
                ORDER BY plate_number ASC").ToList();

            return new JsonResult(new { success = true, drivers, availableDrivers, vehicles });
        }

        public IActionResult OnPostLinkDriver([FromForm] int companyId, [FromForm] List<int>? driverUserIds)
        {
            var ids = (driverUserIds ?? new List<int>()).Where(x => x > 0).Distinct().ToArray();
            if (companyId <= 0 || ids.Length == 0)
                return new JsonResult(new { success = false, message = "Select one or more drivers to link." });

            using var db = new MySqlConnection(_cs);
            db.Execute(@"
                UPDATE users
                SET private_company_id = @Cid,
                    role = CASE WHEN LOWER(TRIM(role)) IN ('driver', 'private driver', 'privatedriver', 'private_driver') THEN 'private_driver' ELSE role END,
                    is_mobile = 1,
                    updated_at = NOW()
                WHERE id IN @Ids", new { Cid = companyId, Ids = ids });

            return new JsonResult(new { success = true, message = $"{ids.Length} driver(s) linked to company." });
        }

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
                return new JsonResult(new { success = false, message = "Driver name and login username/email are required." });

            using var db = new MySqlConnection(_cs);
            var existing = db.QueryFirstOrDefault<dynamic>(
                "SELECT id FROM users WHERE LOWER(TRIM(email)) = LOWER(TRIM(@Email)) LIMIT 1",
                new { Email = cleanEmail });
            if (existing != null)
                return new JsonResult(new { success = false, message = $"Email '{cleanEmail}' is already registered." });

            string pwd = string.IsNullOrWhiteSpace(password) ? "Yeka@1234" : password.Trim();
            int? scId = subCityId.HasValue && subCityId.Value > 0 ? subCityId.Value : null;

            int newDriverId = db.ExecuteScalar<int>(@"
                INSERT INTO users
                    (name, email, password, role, phone, sub_city_id, private_company_id, is_active, is_mobile, is_default_password, created_at, updated_at)
                VALUES
                    (@Name, @Email, @Password, 'private_driver', @Phone, @SubCityId, @Cid, 1, 1, 1, NOW(), NOW());
                SELECT LAST_INSERT_ID();",
                new
                {
                    Name = cleanName,
                    Email = cleanEmail,
                    Password = pwd,
                    Phone = string.IsNullOrWhiteSpace(phone) ? null : phone.Trim(),
                    SubCityId = scId,
                    Cid = companyId
                });

            if (vehicleId.HasValue && vehicleId.Value > 0)
            {
                db.Execute(@"
                    UPDATE vehicles
                    SET driver_id = @Uid, driver_name = @Name, driver_user_id = @Uid, status = 'Assigned', updated_at = NOW()
                    WHERE id = @Vid",
                    new { Uid = newDriverId, Name = cleanName, Vid = vehicleId.Value });
            }

            return new JsonResult(new { success = true, message = $"Registered & linked '{cleanName}' to company." });
        }

        public IActionResult OnPostUnlinkDriver([FromForm] int companyId, [FromForm] int? driverUserId, [FromForm] List<int>? driverUserIds)
        {
            var ids = new HashSet<int>();
            if (driverUserId.HasValue && driverUserId.Value > 0) ids.Add(driverUserId.Value);
            if (driverUserIds != null) foreach (var id in driverUserIds.Where(x => x > 0)) ids.Add(id);

            if (companyId <= 0 || ids.Count == 0)
                return new JsonResult(new { success = false, message = "Select one or more drivers to remove." });
            using var db = new MySqlConnection(_cs);
            db.Execute("UPDATE users SET private_company_id = NULL, updated_at = NOW() WHERE id IN @Uids AND private_company_id = @Cid",
                new { Uids = ids.ToArray(), Cid = companyId });
            return new JsonResult(new { success = true, message = $"{ids.Count} driver(s) removed from company." });
        }
    }

    // ── View Models ────────────────────────────────────────────────────────────
    public class ManagerPrivateCompanyRow
    {
        public int     Id              { get; set; }
        public string  CompanyName     { get; set; } = "";
        public string  ContactPerson   { get; set; } = "";
        public string  Phone           { get; set; } = "";
        public string  Email           { get; set; } = "";
        public string  LicenseNumber   { get; set; } = "";
        public string  Status          { get; set; } = "Active";
        public string  ServicesOffered { get; set; } = "";
        public string  Address         { get; set; } = "";
        public int     DriverCount     { get; set; }
        public int?    RepUserId       { get; set; }
        public string? RepUserName     { get; set; }
        public string? RepUserEmail    { get; set; }
        public string? RepUserPhone    { get; set; }
        public bool?   RepUserActive   { get; set; }
    }

    public class ManagerAvailableUser
    {
        public int    Id            { get; set; }
        public string Name          { get; set; } = "";
        public string Email         { get; set; } = "";
        public string Role          { get; set; } = "";
        public string Phone         { get; set; } = "";
        public string LinkedCompany { get; set; } = "";
    }
}
