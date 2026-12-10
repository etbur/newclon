using Microsoft.AspNetCore.Mvc;
using MySqlConnector;
using Dapper;
using CleaningManagmentSystem.Models;

namespace CleaningManagmentSystem.Controllers
{
    /// <summary>
    /// Handles all user CRUD for the SuperAdmin Users page.
    /// Route: /admin/users/*
    ///
    /// Access tiers:
    ///   devadmin          â†’ unrestricted
    ///   superadmin sc=0   â†’ can manage all non-devadmin users
    ///   superadmin sc>0   â†’ can only manage users in their own sub-city;
    ///                        cannot assign superadmin or devadmin roles
    /// </summary>
    [Route("admin/users")]
    public class AdminUsersController : Controller
    {
        private readonly string _cs;

        public AdminUsersController(IConfiguration cfg)
            => _cs = cfg.GetConnectionString("DefaultConnection") ?? "";

        // â”€â”€ Session helpers â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€
        private string  SessionRole       => HttpContext.Session.GetString("UserRole") ?? "";
        private int     SessionSubCityId  => HttpContext.Session.GetInt32("SubCityId") ?? 0;
        private string  SessionSubCityName=> HttpContext.Session.GetString("SubCityName") ?? "";
        private bool    IsDevAdmin        => RoleHelper.IsDevAdmin(SessionRole);
        private bool    IsSubCityAdmin    => RoleHelper.IsSubCityAdmin(SessionRole, SessionSubCityId);
        private bool    IsGlobalSuperAdmin=> SessionRole.Equals("superadmin", StringComparison.OrdinalIgnoreCase)
                                            && SessionSubCityId == 0;

        private IActionResult? RequireAdmin()
        {
            if (string.IsNullOrEmpty(HttpContext.Session.GetString("UserName")))
            {
                if (Request.Headers["X-Requested-With"] == "XMLHttpRequest" || Request.Path.Value?.Contains("search-employees") == true)
                    return StatusCode(401, new { error = "Unauthorized - please log in" });
                return Redirect("/Login");
            }
            // Must be devadmin, global superadmin, or sub-city superadmin
            if (!IsDevAdmin && !IsGlobalSuperAdmin && !IsSubCityAdmin)
            {
                if (Request.Headers["X-Requested-With"] == "XMLHttpRequest" || Request.Path.Value?.Contains("search-employees") == true)
                    return StatusCode(403, new { error = "Forbidden - admin access required" });
                return Redirect("/Login");
            }
            return null;
        }

        /// <summary>
        /// Guards role assignment based on the actor's tier:
        /// - devadmin: can assign any role
        /// - city admin (superadmin sc=0): cannot assign devadmin, superadmin, or agency_* roles
        /// - sub-city admin: cannot assign devadmin, superadmin, city-wide roles, or agency_* roles; must be own sub-city
        /// </summary>
        private string? CheckAdminRoleAssignmentBounds(string targetRole, int? targetSubCityId)
        {
            if (IsDevAdmin) return null; // unrestricted

            var norm = NormalizeRole(targetRole);

            // Neither City Admin nor Sub-City Admin can assign devadmin or superadmin
            if (norm.Equals("devadmin", StringComparison.OrdinalIgnoreCase))
            {
                return "/Dashboard/SuperAdmin/Users?err=" +
                       Uri.EscapeDataString("Only Developer / System Owner can create or assign Developer accounts.");
            }
            if (norm.Equals("superadmin", StringComparison.OrdinalIgnoreCase))
            {
                return "/Dashboard/SuperAdmin/Users?err=" +
                       Uri.EscapeDataString("Only Developer / System Owner can create or assign City Admin accounts.");
            }
            if (RoleHelper.IsAgencyRole(norm))
            {
                return "/Dashboard/SuperAdmin/Users?err=" +
                       Uri.EscapeDataString("City Admin cannot create or assign Agency level accounts. Only Developer / System Owner can manage Agency accounts.");
            }

            if (IsSubCityAdmin)
            {
                if (RoleHelper.IsCityWideRole(norm))
                {
                    return "/Dashboard/SuperAdmin/Users?err=" +
                           Uri.EscapeDataString("Sub-City Admins cannot create or assign city-level accounts.");
                }

                if (targetSubCityId.HasValue && targetSubCityId.Value > 0
                    && targetSubCityId.Value != SessionSubCityId)
                {
                    return "/Dashboard/SuperAdmin/Users?err=" +
                           Uri.EscapeDataString("You can only create users within your own sub-city.");
                }
            }

            return null;
        }

        /// <summary>
        /// Verifies a target user row belongs to the requesting admin's allowed scope.
        /// </summary>
        private string? CheckUserOwnership(int targetUserId)
        {
            if (IsDevAdmin) return null;

            using var db = new MySqlConnection(_cs);
            var row = db.QueryFirstOrDefault<(string role, int? subCityId)>(
                "SELECT role, sub_city_id FROM users WHERE id=@id", new { id = targetUserId });

            if (row.role == null) return null;

            var normTargetRole = NormalizeRole(row.role);

            // City Admin restrictions:
            if (IsGlobalSuperAdmin)
            {
                if (normTargetRole.Equals("devadmin", StringComparison.OrdinalIgnoreCase) ||
                    normTargetRole.Equals("superadmin", StringComparison.OrdinalIgnoreCase) ||
                    RoleHelper.IsAgencyRole(normTargetRole))
                {
                    return "/Dashboard/SuperAdmin/Users?err=" +
                           Uri.EscapeDataString("City Admin cannot modify Developer, City Admin, or Agency accounts.");
                }
                return null;
            }

            // Sub-city admin restrictions:
            if (normTargetRole.Equals("devadmin", StringComparison.OrdinalIgnoreCase) ||
                normTargetRole.Equals("superadmin", StringComparison.OrdinalIgnoreCase) ||
                RoleHelper.IsAgencyRole(normTargetRole) ||
                RoleHelper.IsCityWideRole(normTargetRole))
            {
                return "/Dashboard/SuperAdmin/Users?err=" +
                       Uri.EscapeDataString("You cannot modify elevated or city-level accounts.");
            }

            if (row.subCityId != SessionSubCityId)
                return "/Dashboard/SuperAdmin/Users?err=" +
                       Uri.EscapeDataString("You can only modify users within your own sub-city.");

            return null;
        }

        // ── POST /admin/users/create ──────────────────────────────────────────
        [HttpPost("create")]
        public IActionResult Create(
            [FromForm] string Name,
            [FromForm] string Email,
            [FromForm] string Password,
            [FromForm] string Role,
            [FromForm] string? Phone,
            [FromForm] string? Address,
            [FromForm] int? EmployeeId,
            [FromForm] int? SubCityId,
            [FromForm] int? MahberatId,
            [FromForm] int? OutsourceCompanyId,
            [FromForm] int? PrivateCompanyId,
            [FromForm] string? OrgMode,
            [FromForm] string? NewOutsourceCompanyName,
            [FromForm] string? NewOutsourceLicense,
            [FromForm] string? NewOutsourceServices,
            [FromForm] DateTime? NewOutsourceContractStart,
            [FromForm] DateTime? NewOutsourceContractEnd,
            [FromForm] int? NewOutsourceMemberCount,
            [FromForm] string? NewOutsourceSiteName,
            [FromForm] string? NewMahberatName,
            [FromForm] int? NewMahberatWeredaId,
            [FromForm] int? NewMahberatMemberCount,
            [FromForm] string? NewMahberatSiteName,
            [FromForm] string? NewPrivateCompanyName,
            [FromForm] string? NewPrivateLicense,
            [FromForm] string? NewPrivateServices,
            [FromForm] bool IsActive = false)
        {
            var check = RequireAdmin(); if (check != null) return check;

            if (string.IsNullOrWhiteSpace(Name))     return Redirect("/Dashboard/SuperAdmin/Users?err=Name+is+required");
            if (string.IsNullOrWhiteSpace(Email))    return Redirect("/Dashboard/SuperAdmin/Users?err=Email+is+required");
            if (string.IsNullOrWhiteSpace(Password)) return Redirect("/Dashboard/SuperAdmin/Users?err=Password+is+required");
            if (string.IsNullOrWhiteSpace(Role))     return Redirect("/Dashboard/SuperAdmin/Users?err=Please+select+a+Role");

            var normalizedRole = NormalizeRole(Role);

            // Force sub-city for sub-city admin
            int? effectiveSubCityId = SubCityId;
            if (IsSubCityAdmin)
            {
                effectiveSubCityId = SessionSubCityId;
            }

            // Verify role assignment bounds
            var blocked = CheckAdminRoleAssignmentBounds(normalizedRole, effectiveSubCityId);
            if (blocked != null) return Redirect(blocked);

            // city-wide roles never get a sub_city_id
            int? resolvedSubCityId = RoleHelper.IsCityWideRole(normalizedRole)
                ? null
                : (effectiveSubCityId > 0 ? effectiveSubCityId : null);

            try
            {
                using var db = new MySqlConnection(_cs);

                var emailExists = db.QueryFirstOrDefault<int>(
                    "SELECT COUNT(*) FROM users WHERE email=@e", new { e = Email });
                if (emailExists > 0)
                    return Redirect($"/Dashboard/SuperAdmin/Users?err={Uri.EscapeDataString($"Email '{Email}' is already registered to another account.")}");

                if (EmployeeId.HasValue && EmployeeId.Value > 0)
                {
                    var existingUserId = db.QueryFirstOrDefault<int?>(
                        "SELECT user_id FROM employees WHERE id=@eid", new { eid = EmployeeId.Value });
                    if (existingUserId.HasValue && existingUserId.Value > 0)
                    {
                        var existingUser = db.QueryFirstOrDefault<dynamic>(
                            "SELECT name, email FROM users WHERE id=@uid", new { uid = existingUserId.Value });
                        var existingName  = (string?)existingUser?.name  ?? "â€”";
                        var existingEmail = (string?)existingUser?.email ?? "â€”";
                        return Redirect($"/Dashboard/SuperAdmin/Users?err={Uri.EscapeDataString($"This employee already has an account: '{existingName}' ({existingEmail}). No new account was created.")}");
                    }
                }

                var adminId = HttpContext.Session.GetInt32("UserId") ?? 0;
                bool isMobile = RoleHelper.IsMobileRole(normalizedRole);
                db.Execute(
                    @"INSERT INTO users (name,email,password,role,phone,address,is_active,is_mobile,created_by,sub_city_id,created_at,updated_at)
                      VALUES (@n,@e,@pw,@r,@ph,@ad,@act,@mob,@cb,@sc,NOW(),NOW())",
                    new { n = Name, e = Email, pw = Password, r = normalizedRole,
                          ph = Phone ?? "", ad = Address ?? "",
                          act = IsActive, mob = isMobile, cb = adminId, sc = resolvedSubCityId });

                var newUserId = (int)db.QueryFirst<long>("SELECT LAST_INSERT_ID()");

                if (EmployeeId.HasValue && EmployeeId.Value > 0)
                {
                    db.Execute("UPDATE employees SET user_id=@uid, sub_city_id=COALESCE(sub_city_id, @sc) WHERE id=@eid",
                        new { uid = newUserId, sc = resolvedSubCityId, eid = EmployeeId.Value });
                }

                // If role is WeredaMahberat or driver, link existing mahberat or create a new one
                if (normalizedRole.Equals("WeredaMahberat", StringComparison.OrdinalIgnoreCase)
                    || normalizedRole.Equals("driver", StringComparison.OrdinalIgnoreCase))
                {
                    int? resolvedMahberatId = MahberatId.HasValue && MahberatId.Value > 0 ? MahberatId.Value : null;
                    if (normalizedRole.Equals("WeredaMahberat", StringComparison.OrdinalIgnoreCase)
                        && string.Equals(OrgMode, "new", StringComparison.OrdinalIgnoreCase)
                        && !string.IsNullOrWhiteSpace(NewMahberatName))
                    {
                        string? weredaName = null;
                        if (NewMahberatWeredaId.HasValue && NewMahberatWeredaId.Value > 0)
                            weredaName = db.QueryFirstOrDefault<string>("SELECT name FROM weredas WHERE id=@wid", new { wid = NewMahberatWeredaId.Value });

                        resolvedMahberatId = db.ExecuteScalar<int>(@"
                            INSERT INTO mahberats
                                (name, wereda_id, wereda_name, sub_city_id, contact_person, phone, email, address, member_count, site_name, user_id, is_active, created_at, updated_at)
                            VALUES
                                (@Name, @Wid, @Wname, @Sc, @Contact, @Phone, @Email, @Addr, @Members, @Site, @Uid, 1, NOW(), NOW());
                            SELECT LAST_INSERT_ID();",
                            new
                            {
                                Name = NewMahberatName.Trim(),
                                Wid = NewMahberatWeredaId ?? 0,
                                Wname = weredaName ?? "",
                                Sc = resolvedSubCityId,
                                Contact = Name.Trim(),
                                Phone = Phone ?? "",
                                Email = Email.Trim(),
                                Addr = Address ?? "",
                                Members = NewMahberatMemberCount ?? 0,
                                Site = NewMahberatSiteName ?? "",
                                Uid = newUserId
                            });
                    }
                    else if (resolvedMahberatId.HasValue && normalizedRole.Equals("WeredaMahberat", StringComparison.OrdinalIgnoreCase))
                    {
                        db.Execute("UPDATE mahberats SET user_id=@uid, updated_at=NOW() WHERE id=@mid",
                            new { uid = newUserId, mid = resolvedMahberatId.Value });
                    }
                    if (resolvedMahberatId.HasValue)
                    {
                        db.Execute("UPDATE users SET mahberat_id=@mid WHERE id=@uid",
                            new { mid = resolvedMahberatId.Value, uid = newUserId });
                    }
                }

                // If role is outsource / outsource_driver / cleaner, link existing or create new outsource company
                if (normalizedRole.Equals("outsource", StringComparison.OrdinalIgnoreCase)
                    || normalizedRole.Equals("outsource_driver", StringComparison.OrdinalIgnoreCase)
                    || normalizedRole.Equals("cleaner", StringComparison.OrdinalIgnoreCase))
                {
                    int? resolvedCompanyId = OutsourceCompanyId.HasValue && OutsourceCompanyId.Value > 0 ? OutsourceCompanyId.Value : null;
                    if (normalizedRole.Equals("outsource", StringComparison.OrdinalIgnoreCase)
                        && string.Equals(OrgMode, "new", StringComparison.OrdinalIgnoreCase)
                        && !string.IsNullOrWhiteSpace(NewOutsourceCompanyName))
                    {
                        resolvedCompanyId = db.ExecuteScalar<int>(@"
                            INSERT INTO outsource_companies
                                (company_name, contact_person, phone, email, license_number, contract_start_date, contract_end_date, status, services_provided, sub_city_id, member_count, site_name, user_id, created_at, updated_at)
                            VALUES
                                (@Name, @Contact, @Phone, @Email, @Lic, @Start, @End, 'Active', @Svc, @Sc, @Members, @Site, @Uid, NOW(), NOW());
                            SELECT LAST_INSERT_ID();",
                            new
                            {
                                Name = NewOutsourceCompanyName.Trim(),
                                Contact = Name.Trim(),
                                Phone = Phone ?? "",
                                Email = Email.Trim(),
                                Lic = NewOutsourceLicense ?? "",
                                Start = NewOutsourceContractStart,
                                End = NewOutsourceContractEnd,
                                Svc = NewOutsourceServices ?? "",
                                Sc = resolvedSubCityId,
                                Members = NewOutsourceMemberCount ?? 0,
                                Site = NewOutsourceSiteName ?? "",
                                Uid = newUserId
                            });
                    }
                    else if (resolvedCompanyId.HasValue && normalizedRole.Equals("outsource", StringComparison.OrdinalIgnoreCase))
                    {
                        db.Execute("UPDATE outsource_companies SET user_id=COALESCE(user_id, @uid), updated_at=NOW() WHERE id=@cid",
                            new { uid = newUserId, cid = resolvedCompanyId.Value });
                    }
                    if (resolvedCompanyId.HasValue)
                    {
                        db.Execute("UPDATE users SET outsource_company_id=@cid WHERE id=@uid",
                            new { cid = resolvedCompanyId.Value, uid = newUserId });
                    }
                }

                // If role is PrivateCompanyRep or private_driver, link existing or create new private cleaning company
                if (normalizedRole.Equals("PrivateCompanyRep", StringComparison.OrdinalIgnoreCase)
                    || normalizedRole.Equals("private_driver", StringComparison.OrdinalIgnoreCase))
                {
                    int? resolvedPrivateId = PrivateCompanyId.HasValue && PrivateCompanyId.Value > 0 ? PrivateCompanyId.Value : null;
                    if (normalizedRole.Equals("PrivateCompanyRep", StringComparison.OrdinalIgnoreCase)
                        && string.Equals(OrgMode, "new", StringComparison.OrdinalIgnoreCase)
                        && !string.IsNullOrWhiteSpace(NewPrivateCompanyName))
                    {
                        resolvedPrivateId = db.ExecuteScalar<int>(@"
                            INSERT INTO private_cleaning_companies
                                (company_name, contact_person, phone, email, license_number, status, services_offered, address, is_active, rep_user_id, created_at, updated_at)
                            VALUES
                                (@Name, @Contact, @Phone, @Email, @Lic, 'Active', @Svc, @Addr, 1, @Uid, NOW(), NOW());
                            SELECT LAST_INSERT_ID();",
                            new
                            {
                                Name = NewPrivateCompanyName.Trim(),
                                Contact = Name.Trim(),
                                Phone = Phone ?? "",
                                Email = Email.Trim(),
                                Lic = NewPrivateLicense ?? "",
                                Svc = NewPrivateServices ?? "",
                                Addr = Address ?? "",
                                Uid = newUserId
                            });
                    }
                    else if (resolvedPrivateId.HasValue && normalizedRole.Equals("PrivateCompanyRep", StringComparison.OrdinalIgnoreCase))
                    {
                        db.Execute("UPDATE private_cleaning_companies SET rep_user_id=@uid, updated_at=NOW() WHERE id=@pid",
                            new { uid = newUserId, pid = resolvedPrivateId.Value });
                    }
                    if (resolvedPrivateId.HasValue)
                    {
                        db.Execute("UPDATE users SET private_company_id=@pid WHERE id=@uid",
                            new { pid = resolvedPrivateId.Value, uid = newUserId });
                    }
                }

                var scLabel = resolvedSubCityId.HasValue
                    ? db.QueryFirstOrDefault<string>("SELECT name FROM sub_cities WHERE id=@id", new { id = resolvedSubCityId.Value }) ?? $"Sub-city #{resolvedSubCityId}"
                    : "City-Wide";
                return Redirect($"/Dashboard/SuperAdmin/Users?ok={Uri.EscapeDataString($"User '{Name}' created with role '{normalizedRole}' ({scLabel})")}");
            }
            catch (Exception ex)
            {
                var msg = ex.Message.Contains("Duplicate") ? $"Email '{Email}' already exists" : ex.Message;
                return Redirect($"/Dashboard/SuperAdmin/Users?err={Uri.EscapeDataString(msg)}");
            }
        }

        // â”€â”€ POST /admin/users/create-private â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€
        [HttpPost("create-private")]
        public IActionResult CreatePrivate(
            [FromForm] string Name,
            [FromForm] string Email,
            [FromForm] string Password,
            [FromForm] string? Phone,
            [FromForm] int CompanyId)
        {
            var check = RequireAdmin(); if (check != null) return check;
            if (IsSubCityAdmin)
                return Redirect("/Dashboard/SuperAdmin/Users?err=" +
                    Uri.EscapeDataString("Sub-city admins cannot register private company reps."));

            if (string.IsNullOrWhiteSpace(Name) || string.IsNullOrWhiteSpace(Email) ||
                string.IsNullOrWhiteSpace(Password) || CompanyId <= 0)
                return Redirect("/Dashboard/SuperAdmin/Users?err=Name+Email+Password+and+Company+are+required");

            try
            {
                using var db = new MySqlConnection(_cs);
                var adminId = HttpContext.Session.GetInt32("UserId") ?? 0;

                db.Execute(
                    @"INSERT INTO users (name,email,password,role,phone,address,is_active,is_mobile,created_by,created_at,updated_at)
                      VALUES (@n,@e,@pw,'PrivateCompanyRep',@ph,'',1,1,@cb,NOW(),NOW())",
                    new { n = Name, e = Email, pw = Password, ph = Phone ?? "", cb = adminId });

                var newId = (int)db.QueryFirst<long>("SELECT LAST_INSERT_ID()");
                db.Execute(
                    @"UPDATE private_cleaning_companies SET rep_user_id=@rid, updated_at=NOW() WHERE id=@cid",
                    new { rid = newId, cid = CompanyId });

                var companyName = db.QueryFirstOrDefault<string>(
                    "SELECT company_name FROM private_cleaning_companies WHERE id=@cid", new { cid = CompanyId }) ?? "Company";
                return Redirect($"/Dashboard/SuperAdmin/Users?ok={Uri.EscapeDataString($"Private rep '{Name}' ({companyName}) registered")}");
            }
            catch (Exception ex)
            {
                var msg = ex.Message.Contains("Duplicate") ? $"Email '{Email}' already exists" : ex.Message;
                return Redirect($"/Dashboard/SuperAdmin/Users?err={Uri.EscapeDataString(msg)}");
            }
        }

        // â”€â”€ POST /admin/users/update â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€
        [HttpPost("update")]
        public IActionResult Update(
            [FromForm] int UserId,
            [FromForm] string Name,
            [FromForm] string Email,
            [FromForm] string Role,
            [FromForm] string? Phone,
            [FromForm] string? Address,
            [FromForm] string? Password,
            [FromForm] int? SubCityId,
            [FromForm] bool IsActive = false)
        {
            var check = RequireAdmin(); if (check != null) return check;

            var ownership = CheckUserOwnership(UserId);
            if (ownership != null) return Redirect(ownership);

            var r = NormalizeRole(Role);

            int? effectiveSubCityId = SubCityId;
            if (IsSubCityAdmin)
            {
                effectiveSubCityId = SessionSubCityId;
            }

            var blocked = CheckAdminRoleAssignmentBounds(r, effectiveSubCityId);
            if (blocked != null) return Redirect(blocked);

            int? resolvedSubCityId = RoleHelper.IsCityWideRole(r)
                ? null
                : (effectiveSubCityId > 0 ? effectiveSubCityId : null);

            try
            {
                using var db = new MySqlConnection(_cs);
                bool enableMobileForRole = RoleHelper.IsMobileRole(r);
                if (string.IsNullOrWhiteSpace(Password))
                {
                    db.Execute(
                        @"UPDATE users SET name=@n,email=@e,role=@r,phone=@ph,
                                 address=@ad,is_active=@act,
                                 is_mobile = CASE WHEN @mob = 1 THEN 1 ELSE COALESCE(is_mobile, 0) END,
                                 sub_city_id=@sc,updated_at=NOW()
                          WHERE id=@id",
                        new { n = Name, e = Email, r, ph = Phone ?? "",
                              ad = Address ?? "", act = IsActive, mob = enableMobileForRole ? 1 : 0, sc = resolvedSubCityId, id = UserId });
                }
                else
                {
                    db.Execute(
                        @"UPDATE users SET name=@n,email=@e,role=@r,phone=@ph,
                                 address=@ad,is_active=@act,password=@pw,
                                 is_mobile = CASE WHEN @mob = 1 THEN 1 ELSE COALESCE(is_mobile, 0) END,
                                 sub_city_id=@sc,updated_at=NOW()
                          WHERE id=@id",
                        new { n = Name, e = Email, r, ph = Phone ?? "",
                              ad = Address ?? "", act = IsActive, pw = Password, mob = enableMobileForRole ? 1 : 0, sc = resolvedSubCityId, id = UserId });
                }
                var scLabel = resolvedSubCityId.HasValue
                    ? db.QueryFirstOrDefault<string>("SELECT name FROM sub_cities WHERE id=@id", new { id = resolvedSubCityId.Value }) ?? $"Sub-city #{resolvedSubCityId}"
                    : "City-Wide";
                return Redirect($"/Dashboard/SuperAdmin/Users?ok={Uri.EscapeDataString($"User updated with role '{r}' ({scLabel})")}");
            }
            catch (Exception ex)
            {
                var msg = ex.Message.Contains("Duplicate") ? $"Email '{Email}' already exists" : ex.Message;
                return Redirect($"/Dashboard/SuperAdmin/Users?err={Uri.EscapeDataString(msg)}");
            }
        }

        // â”€â”€ POST /admin/users/toggle â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€
        [HttpPost("toggle")]
        public IActionResult Toggle([FromForm] int UserId)
        {
            var check = RequireAdmin(); if (check != null) return check;
            var ownership = CheckUserOwnership(UserId);
            if (ownership != null) return Redirect(ownership);

            using var db = new MySqlConnection(_cs);
            db.Execute("UPDATE users SET is_active = 1 - is_active, updated_at=NOW() WHERE id=@id", new { id = UserId });
            return Redirect("/Dashboard/SuperAdmin/Users?ok=Status+updated");
        }

        // â”€â”€ POST /admin/users/delete â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€
        [HttpPost("delete")]
        public IActionResult Delete([FromForm] int UserId)
        {
            var check = RequireAdmin(); if (check != null) return check;
            var ownership = CheckUserOwnership(UserId);
            if (ownership != null) return Redirect(ownership);

            try
            {
                using var db = new MySqlConnection(_cs);
                var name = db.QueryFirstOrDefault<string>(
                    "SELECT name FROM users WHERE id=@id", new { id = UserId }) ?? "User";
                db.Execute("DELETE FROM users WHERE id=@id", new { id = UserId });
                return Redirect($"/Dashboard/SuperAdmin/Users?ok={Uri.EscapeDataString($"'{name}' has been deleted.")}");
            }
            catch (Exception ex)
            {
                return Redirect($"/Dashboard/SuperAdmin/Users?err={Uri.EscapeDataString(ex.Message)}");
            }
        }

        // â”€â”€ POST /admin/users/deactivate â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€
        [HttpPost("deactivate")]
        public IActionResult Deactivate([FromForm] int UserId)
        {
            var check = RequireAdmin(); if (check != null) return check;
            var ownership = CheckUserOwnership(UserId);
            if (ownership != null) return Redirect(ownership);

            using var db = new MySqlConnection(_cs);
            db.Execute("UPDATE users SET is_active=0, updated_at=NOW() WHERE id=@id", new { id = UserId });
            return Redirect("/Dashboard/SuperAdmin/Users?ok=User+deactivated");
        }

        // â”€â”€ POST /admin/users/reset-password â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€
        [HttpPost("reset-password")]
        public IActionResult ResetPassword([FromForm] int UserId, [FromForm] string Password)
        {
            var check = RequireAdmin(); if (check != null) return check;
            var ownership = CheckUserOwnership(UserId);
            if (ownership != null) return Redirect(ownership);

            if (string.IsNullOrWhiteSpace(Password))
                return Redirect("/Dashboard/SuperAdmin/Users?err=Password+cannot+be+empty");
            using var db = new MySqlConnection(_cs);
            db.Execute("UPDATE users SET password=@pw, updated_at=NOW() WHERE id=@id",
                new { pw = Password, id = UserId });
            return Redirect("/Dashboard/SuperAdmin/Users?ok=Password+reset");
        }

        // ── GET /admin/users/search-employees?q=... ────────────────────────────
        [HttpGet("search-employees")]
        public IActionResult SearchEmployees([FromQuery] string? q)
        {
            var check = RequireAdmin(); if (check != null) return check;
            q = (q ?? "").Trim();

            try
            {
                using var db = new MySqlConnection(_cs);

                // Ensure sub_city_id column exists
                try
                {
                    db.Execute("ALTER TABLE employees ADD COLUMN IF NOT EXISTS sub_city_id INT NULL DEFAULT NULL");
                }
                catch { }

                var whereConditions = new List<string>();
                var parameters = new DynamicParameters();

                if (!string.IsNullOrEmpty(q))
                {
                    parameters.Add("s", $"%{q}%");
                    whereConditions.Add(@"(
                        CONCAT(e.first_name, ' ', e.last_name) LIKE @s 
                        OR CONCAT(e.first_name, ' ', COALESCE(e.middle_name, ''), ' ', e.last_name) LIKE @s
                        OR e.first_name LIKE @s 
                        OR e.last_name LIKE @s 
                        OR e.middle_name LIKE @s 
                        OR e.phone_number LIKE @s 
                        OR e.email_address LIKE @s 
                        OR e.employee_code LIKE @s
                    )");
                }

                var scId = SessionSubCityId;
                var scName = SessionSubCityName;
                if (scId > 0 && string.IsNullOrWhiteSpace(scName))
                {
                    try
                    {
                        scName = db.QueryFirstOrDefault<string>(
                            "SELECT name FROM sub_cities WHERE id=@id", new { id = scId }) ?? "";
                    }
                    catch { }
                }

                if (IsSubCityAdmin && scId > 0)
                {
                    whereConditions.Add(@"(
                        e.sub_city_id = @scId 
                        OR (
                            @scName != '' 
                            AND (
                                LOWER(TRIM(e.subcity)) = LOWER(TRIM(@scName))
                                OR LOWER(TRIM(e.subcity)) LIKE CONCAT('%', LOWER(TRIM(@scName)), '%')
                            )
                        )
                        OR (
                            (e.sub_city_id IS NULL OR e.sub_city_id = 0) 
                            AND (e.subcity IS NULL OR e.subcity = '' OR @scName = '' OR LOWER(TRIM(e.subcity)) = LOWER(TRIM(@scName)))
                        )
                    )");
                    parameters.Add("scId", scId);
                    parameters.Add("scName", scName);
                }

                var whereClause = whereConditions.Any() ? "WHERE " + string.Join(" AND ", whereConditions) : "";

                var sql = $@"SELECT e.id,
                                   e.first_name  AS firstName,
                                   e.last_name   AS lastName,
                                   CONCAT(e.first_name, ' ', e.last_name) AS fullName,
                                   COALESCE(e.employee_code, '')  AS employeeCode,
                                   COALESCE(e.department, '')     AS department,
                                   COALESCE(e.phone_number, '')   AS phone,
                                   COALESCE(e.email_address, '')  AS email,
                                   COALESCE(e.sub_city_id, sc.id) AS subCityId,
                                   COALESCE(sc.name, NULLIF(e.subcity, ''), '') AS subCityName,
                                   e.user_id                     AS userId,
                                   u.name                        AS existingUserName,
                                   u.email                       AS existingUserEmail
                            FROM employees e
                            LEFT JOIN users u  ON u.id  = e.user_id
                            LEFT JOIN sub_cities sc ON (sc.id = e.sub_city_id OR LOWER(TRIM(sc.name)) = LOWER(TRIM(e.subcity)))
                            {whereClause}
                            ORDER BY e.first_name
                            LIMIT 20";

                var rows = db.Query(sql, parameters);

                var results = rows.Select(r => new {
                    id                = (int)r.id,
                    firstName         = (string?)r.firstName ?? "",
                    lastName          = (string?)r.lastName  ?? "",
                    fullName          = (string?)r.fullName  ?? "",
                    employeeCode      = (string?)r.employeeCode ?? "",
                    department        = (string?)r.department ?? "",
                    phone             = (string?)r.phone     ?? "",
                    email             = (string?)r.email     ?? "",
                    subCityId         = (int?)r.subCityId,
                    subCityName       = (string?)r.subCityName ?? "",
                    userId            = (int?)r.userId,
                    hasAccount        = r.userId != null && (int?)r.userId > 0,
                    existingUserName  = (string?)r.existingUserName  ?? "",
                    existingUserEmail = (string?)r.existingUserEmail ?? ""
                });

                return Json(results);
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[SearchEmployees] Error: {ex.Message}");
                return Json(new List<object>());
            }
        }

        // ── Role normalizer (delegates to shared RoleHelper) ─────────────────
        public static string NormalizeRole(string raw) => RoleHelper.NormalizeRole(raw);
    }
}

