namespace CleaningManagmentSystem.Models
{
    /// <summary>
    /// Single source of truth for role string normalization, hierarchy classification,
    /// scope resolution, badge styling, and dashboard routing across the system.
    ///
    /// Hierarchy Tree:
    ///   DEVELOPER / SYSTEM OWNER (devadmin)
    ///     ├── CITY ADMIN (superadmin sc=0 / cityadmin)
    ///     │     ├── CITY HR (cityhr)
    ///     │     ├── CITY MANAGER (citymanager)
    ///     │     ├── CITY STAFF (citystaff)
    ///     │     └── SUB-CITY ADMIN (superadmin sc>0 / subcityadmin)
    ///     │           ├── SUB-CITY MANAGER (manager)
    ///     │           ├── ORDINARY STAFF (staff)
    ///     │           ├── DISPATCHER (dispatchofficer)
    ///     │           ├── FINANCE (finance)
    ///     │           ├── DRIVER (driver)
    ///     │           ├── HR (hr)
    ///     │           ├── WEREDA MAHBERAT (WeredaMahberat)
    ///     │           ├── PRIVATE COMPANY (PrivateCompanyRep)
    ///     │           └── OUTSOURCE (outsource)
    ///     │                 └── own DRIVER (outsource_driver) / STAFF (cleaner)
    ///     │
    ///     └── AGENCY (agency / agency_manager)
    ///           ├── AGENCY MANAGER (agency_manager)
    ///           ├── AGENCY HR (agency_hr)
    ///           ├── AGENCY STAFF (agency_staff)
    ///           ├── AGENCY DISPATCHER (agency_dispatcher)
    ///           ├── AGENCY FINANCE (agency_finance)
    ///           └── AGENCY DRIVER (agency_driver)
    /// </summary>
    public static class RoleHelper
    {
        // ── Hierarchy Category Constants ──────────────────────────────────────
        public const string CategorySystem     = "Developer / System Owner";
        public const string CategoryCityAdmin  = "City Admin Branch";
        public const string CategorySubCity    = "Sub-City Admin Branch";
        public const string CategoryAgency     = "Agency Branch";

        /// <summary>
        /// Maps any raw DB role string to the canonical casing used across
        /// the web dashboard and mobile app.
        /// </summary>
        public static string NormalizeRole(string? raw) =>
            (raw ?? "").Trim().ToLower() switch
            {
                // ── Top Level: Developer / System Owner ───────────────────
                "devadmin"             => "devadmin",
                "dev admin"            => "devadmin",
                "dev_admin"            => "devadmin",
                "developer"            => "devadmin",
                "system owner"         => "devadmin",
                "system_owner"         => "devadmin",

                // ── City Admin Branch (City Level) ────────────────────────
                "cityadmin"            => "superadmin",
                "city admin"           => "superadmin",
                "city_admin"           => "superadmin",
                "superadmin"           => "superadmin",
                "super admin"          => "superadmin",
                "super_admin"          => "superadmin",

                "cityhr"               => "cityhr",
                "city hr"              => "cityhr",
                "city_hr"              => "cityhr",

                "citymanager"          => "citymanager",
                "city manager"         => "citymanager",
                "city_manager"         => "citymanager",

                "citystaff"            => "citystaff",
                "city staff"           => "citystaff",
                "city_staff"           => "citystaff",

                // ── Sub-City Admin Branch ─────────────────────────────────
                "subcityadmin"         => "subcityadmin",
                "subcity admin"        => "subcityadmin",
                "sub-city admin"       => "subcityadmin",
                "sub_city_admin"       => "subcityadmin",

                "manager"              => "manager",
                "subcitymanager"       => "manager",
                "subcity manager"      => "manager",
                "sub_city_manager"     => "manager",

                "staff"                => "staff",
                "ordinary staff"       => "staff",
                "ordinary_staff"       => "staff",

                "dispatchofficer"      => "DispatchOfficer",
                "dispatch_officer"     => "DispatchOfficer",
                "dispatch officer"     => "DispatchOfficer",
                "dispatcher"           => "DispatchOfficer",

                "finance"              => "finance",
                "subcity finance"      => "finance",
                "subcity_finance"      => "finance",

                "driver"               => "driver",
                "subcity driver"       => "driver",
                "subcity_driver"       => "driver",

                "hr"                   => "hr",
                "subcity hr"           => "hr",
                "subcity_hr"           => "hr",

                "wereda_mahberat"      => "WeredaMahberat",
                "weredamahberat"       => "WeredaMahberat",
                "wereda mahberat"      => "WeredaMahberat",

                "privatecompanyrep"    => "PrivateCompanyRep",
                "private_company_rep"  => "PrivateCompanyRep",
                "private company rep"  => "PrivateCompanyRep",
                "private_company"      => "PrivateCompanyRep",
                "private company"      => "PrivateCompanyRep",
                "private_driver"       => "private_driver",
                "private driver"       => "private_driver",
                "privatedriver"        => "private_driver",

                "outsource"            => "outsource",
                "outsource_company"    => "outsource",
                "outsource company"    => "outsource",

                "outsource_driver"     => "outsource_driver",
                "outsource driver"     => "outsource_driver",

                "outsource_staff"      => "cleaner",
                "outsource staff"      => "cleaner",
                "cleaner"              => "cleaner",
                "user"                 => "user",

                // ── Agency Branch (City-Wide Agency) ──────────────────────
                "agency"               => "agency",
                "agency_manager"       => "agency_manager",
                "agency manager"       => "agency_manager",

                "agency_hr"            => "agency_hr",
                "agency hr"            => "agency_hr",
                "agencyhr"             => "agency_hr",

                "agency_staff"         => "agency_staff",
                "agency staff"         => "agency_staff",
                "agencystaff"          => "agency_staff",

                "agency_dispatcher"    => "agency_dispatcher",
                "agency dispatcher"    => "agency_dispatcher",
                "agencydispatcher"     => "agency_dispatcher",

                "agency_finance"       => "agency_finance",
                "agency finance"       => "agency_finance",
                "agencyfinance"        => "agency_finance",

                "agency_driver"        => "agency_driver",
                "agency driver"        => "agency_driver",
                "agencydriver"         => "agency_driver",

                _                      => (raw ?? "").Trim()
            };

        /// <summary>
        /// Maps a role string to its Razor Pages dashboard path.
        /// </summary>
        public static string DashboardPath(string? role) =>
            (role ?? "").ToLower() switch
            {
                // Top Level
                "devadmin"          => "/Dashboard/DevAdmin/Index",

                // City Admin Branch
                "superadmin"        => "/Dashboard/SuperAdmin",
                "subcityadmin"      => "/Dashboard/SuperAdmin",
                "cityhr"            => "/Dashboard/HR/Index",
                "citymanager"       => "/Dashboard/CityManager/Index",
                "citystaff"         => "/Dashboard/CityStaff/Index",

                // Sub-City Branch
                "manager"           => "/Dashboard/Manager/Index",
                "staff"             => "/Dashboard/Manager/Reports",
                "cleaner"           => "/Dashboard/Cleaner",
                "user"              => "/Dashboard/User",
                "weredamahberat"    => "/Dashboard/WeredaMahberat",
                "wereda mahberat"   => "/Dashboard/WeredaMahberat",
                "wereda_mahberat"   => "/Dashboard/WeredaMahberat",
                "dispatchofficer"   => "/Dashboard/DispatchOfficer/Index",
                "finance"           => "/Dashboard/Staff/Index",
                "driver"            => "/Dashboard/Driver",
                "outsource_driver"  => "/Dashboard/Driver",
                "private_driver"    => "/Dashboard/Driver",
                "hr"                => "/Dashboard/HR/Index",
                "outsource"         => "/Dashboard/OutsourceCompany/Index",
                "privatecompanyrep" => "/Dashboard/PrivateCompany/Index",

                // Agency Branch
                "agency"            => "/Dashboard/Agency/Index",
                "agency_manager"    => "/Dashboard/Agency/Index",
                "agency_hr"         => "/Dashboard/HR/Index",
                "agency_staff"      => "/Dashboard/Agency/WorkReports",
                "agency_dispatcher" => "/Dashboard/DispatchOfficer/Index",
                "agency_finance"    => "/Dashboard/Agency/PendingPayments",
                "agency_driver"     => "/Dashboard/Driver",

                _                   => "/Index"
            };

        /// <summary>
        /// Returns the branch category of the role in the organizational hierarchy.
        /// </summary>
        public static string GetRoleHierarchyCategory(string? role) =>
            (role ?? "").ToLower() switch
            {
                "devadmin" => CategorySystem,

                "superadmin" or "cityhr" or "citymanager" or "citystaff" => CategoryCityAdmin,

                "subcityadmin" or "manager" or "staff" or "dispatchofficer" or "finance" or
                "driver" or "hr" or "weredamahberat" or "privatecompanyrep" or
                "outsource" or "outsource_driver" or "private_driver" or "cleaner" or "user" => CategorySubCity,

                "agency" or "agency_manager" or "agency_hr" or "agency_staff" or
                "agency_dispatcher" or "agency_finance" or "agency_driver" => CategoryAgency,

                _ => "Other"
            };

        /// <summary>
        /// User-friendly label with icon for UI displays.
        /// </summary>
        public static string GetRoleDisplayName(string? role) =>
            (role ?? "").ToLower() switch
            {
                "devadmin"          => "⚡ Developer / System Owner",
                "superadmin"        => "🏛️ City Admin",
                "cityhr"            => "👥 City HR",
                "citymanager"       => "🏙️ City Manager",
                "citystaff"         => "📋 City Staff",

                "subcityadmin"      => "🏢 Sub-City Admin",
                "manager"           => "👔 Sub-City Manager",
                "staff"             => "🧹 Ordinary Staff",
                "dispatchofficer"   => "🚚 Dispatcher",
                "finance"           => "💰 Sub-City Finance",
                "driver"            => "🚗 Driver",
                "hr"                => "👥 Sub-City HR",
                "weredamahberat"    => "🏘️ Wereda Mahberat",
                "wereda_mahberat"   => "🏘️ Wereda Mahberat",
                "privatecompanyrep" => "🏭 Private Company Rep",
                "private_driver"    => "🚗 Private Driver",
                "outsource"         => "🏢 Outsource Company",
                "outsource_driver"  => "🚗 Outsource Driver",
                "cleaner"           => "🧹 Outsource Staff / Cleaner",
                "user"              => "👤 Customer / User",

                "agency"            => "🏢 Agency",
                "agency_manager"    => "💼 Agency Manager",
                "agency_hr"         => "👥 Agency HR",
                "agency_staff"      => "📄 Agency Staff",
                "agency_dispatcher" => "📦 Agency Dispatcher",
                "agency_finance"    => "💳 Agency Finance",
                "agency_driver"     => "🚚 Agency Driver",

                _                   => string.IsNullOrWhiteSpace(role) ? "—" : role
            };

        /// <summary>
        /// Context-aware role display name that takes subCityId and subCityName into account.
        /// e.g. superadmin with subCityId > 0 is displayed as "🏢 Sub-City Admin (Yeka)".
        /// </summary>
        public static string GetEffectiveRoleDisplayName(string? role, int subCityId = 0, string? subCityName = null)
        {
            var r = (role ?? "").Trim().ToLower();
            if (r == "devadmin") return "⚡ Developer / System Owner";
            if (r == "superadmin" || r == "cityadmin")
            {
                if (subCityId > 0)
                {
                    return string.IsNullOrEmpty(subCityName) || subCityName == "City-Wide"
                        ? "🏢 Sub-City Admin"
                        : $"🏢 Sub-City Admin ({subCityName})";
                }
                return "🏛️ City Admin";
            }
            if (r == "subcityadmin")
            {
                return string.IsNullOrEmpty(subCityName) || subCityName == "City-Wide"
                    ? "🏢 Sub-City Admin"
                    : $"🏢 Sub-City Admin ({subCityName})";
            }
            if (r == "cityhr")
            {
                return "👥 City HR (Addis Ababa)";
            }
            if (r == "hr")
            {
                return !string.IsNullOrEmpty(subCityName) && subCityName != "City-Wide"
                    ? $"👥 Sub-City HR ({subCityName})"
                    : "👥 Sub-City HR";
            }
            if (r == "citymanager")
            {
                return "🏙️ City Operations Manager";
            }
            if (r == "manager")
            {
                return !string.IsNullOrEmpty(subCityName) && subCityName != "City-Wide"
                    ? $"👔 Sub-City Manager ({subCityName})"
                    : "👔 Sub-City Manager";
            }
            return GetRoleDisplayName(role);
        }

        /// <summary>
        /// Badge CSS classes for each role.
        /// </summary>
        public static string GetRoleBadgeClass(string? role) =>
            (role ?? "").ToLower() switch
            {
                "devadmin"          => "bg-dark text-white border border-secondary",
                "superadmin"        => "bg-danger text-white",
                "citymanager"       => "bg-primary text-white",
                "cityhr"            => "bg-info text-dark",
                "citystaff"         => "bg-secondary text-white",

                "subcityadmin"      => "bg-warning text-dark fw-bold",
                "manager"           => "bg-primary text-white",
                "staff"             => "bg-secondary text-white",
                "dispatchofficer"   => "bg-info text-dark",
                "finance"           => "bg-success text-white",
                "driver"            => "bg-success text-white",
                "hr"                => "bg-info text-dark",
                "weredamahberat" or "wereda_mahberat" => "bg-warning text-dark",
                "privatecompanyrep" => "bg-info text-dark",
                "private_driver"    => "bg-success text-white",
                "outsource"         => "bg-warning text-dark",
                "outsource_driver"  => "bg-success text-white",
                "cleaner"           => "bg-secondary text-white",

                "agency" or "agency_manager" => "bg-warning text-dark fw-bold",
                "agency_hr"         => "bg-info text-dark",
                "agency_staff"      => "bg-secondary text-white",
                "agency_dispatcher" => "bg-primary text-white",
                "agency_finance"    => "bg-success text-white",
                "agency_driver"     => "bg-success text-white",

                _                   => "bg-secondary text-white"
            };

        /// <summary>
        /// Returns true for roles that operate city-wide without sub-city lock.
        /// </summary>
        public static bool IsCityWideRole(string? role) =>
            (role ?? "").ToLower() switch
            {
                "devadmin"        => true,
                "citymanager"     => true,
                "cityhr"          => true,
                "citystaff"       => true,
                "agency"          => true,
                "agency_manager"  => true,
                "agency_hr"       => true,
                "agency_staff"    => true,
                "agency_dispatcher" => true,
                "agency_finance"  => true,
                "agency_driver"   => true,
                _                 => false
            };

        /// <summary>
        /// Full scope check — returns true when the user should see ALL sub-cities.
        /// </summary>
        public static bool IsCityWideScope(string? role, int subCityId) =>
            (role ?? "").ToLower() switch
            {
                "devadmin"        => true,
                "citymanager"     => true,
                "cityhr"          => true,
                "citystaff"       => true,
                "agency"          => true,
                "agency_manager"  => true,
                "agency_hr"       => true,
                "agency_staff"    => true,
                "agency_dispatcher" => true,
                "agency_finance"  => true,
                "agency_driver"   => true,
                "superadmin"      => subCityId == 0,
                _                 => false
            };

        /// <summary>
        /// Returns true only for devadmin (Developer / System Owner).
        /// </summary>
        public static bool IsDevAdmin(string? role) =>
            (role ?? "").Trim().ToLower() == "devadmin";

        /// <summary>
        /// Returns true for City Admin (superadmin with subCityId == 0).
        /// </summary>
        public static bool IsCityAdmin(string? role, int subCityId) =>
            ((role ?? "").Trim().ToLower() == "superadmin" || (role ?? "").Trim().ToLower() == "cityadmin") && subCityId == 0;

        /// <summary>
        /// Returns true for Sub-City Admin (superadmin with subCityId > 0, or subcityadmin).
        /// </summary>
        public static bool IsSubCityAdmin(string? role, int subCityId) =>
            ((role ?? "").Trim().ToLower() == "superadmin" && subCityId > 0) ||
            (role ?? "").Trim().ToLower() == "subcityadmin";

        /// <summary>
        /// Returns true for any Agency branch role.
        /// </summary>
        public static bool IsAgencyRole(string? role) =>
            (role ?? "").Trim().ToLower().StartsWith("agency");

        /// <summary>
        /// Returns true for any HR role (cityhr, agency_hr, hr, superadmin, devadmin).
        /// </summary>
        public static bool IsHRRole(string? role) =>
            (role ?? "").Trim().ToLower() is "hr" or "cityhr" or "agency_hr" or "superadmin" or "devadmin";

        /// <summary>
        /// Returns true for any Staff role (staff, citystaff, agency_staff, cleaner, superadmin, manager, devadmin, finance, agency_finance).
        /// </summary>
        public static bool IsStaffRole(string? role) =>
            (role ?? "").Trim().ToLower() is "staff" or "citystaff" or "agency_staff" or "cleaner" or "superadmin" or "manager" or "devadmin" or "finance" or "agency_finance";

        /// <summary>
        /// Returns true for any Dispatch role (dispatchofficer, agency_dispatcher, superadmin, manager, devadmin).
        /// </summary>
        public static bool IsDispatchRole(string? role) =>
            (role ?? "").Trim().ToLower() is "dispatchofficer" or "agency_dispatcher" or "superadmin" or "manager" or "devadmin";

        /// <summary>
        /// Returns true for City Staff role and administrative overseers.
        /// </summary>
        public static bool IsCityStaffRole(string? role) =>
            (role ?? "").Trim().ToLower() is "citystaff" or "superadmin" or "cityadmin" or "citymanager" or "devadmin";

        /// <summary>
        /// Standard SQL IN clause list of all driver roles: regular driver, outsource driver, private driver/rep, agency driver.
        /// </summary>
        public const string DriverRolesSqlIn = "'driver','outsource_driver','private_driver','PrivateCompanyRep','privatecompanyrep','agency_driver'";

        /// <summary>
        /// SQL CASE expression that derives a driver's category from their role (and company/mahberat link for regular drivers).
        /// Agency drivers and any other non-standard driver roles map to 'Other' instead of 'Government'.
        /// </summary>
        public static string DriverCategorySqlCase(string userAlias = "u") => $@"
            CASE
                WHEN LOWER(TRIM({userAlias}.role)) IN ('outsource_driver','outsource','cleaner') THEN 'Outsource'
                WHEN LOWER(TRIM({userAlias}.role)) IN ('private_driver','privatecompanyrep','private_company_rep','private_company') THEN 'Private'
                WHEN LOWER(TRIM({userAlias}.role)) = 'driver' AND {userAlias}.mahberat_id IS NOT NULL AND {userAlias}.mahberat_id > 0 THEN 'Mahberate'
                WHEN LOWER(TRIM({userAlias}.role)) = 'driver' AND {userAlias}.outsource_company_id IS NOT NULL AND {userAlias}.outsource_company_id > 0 THEN 'Outsource'
                WHEN LOWER(TRIM({userAlias}.role)) = 'driver' AND {userAlias}.private_company_id IS NOT NULL AND {userAlias}.private_company_id > 0 THEN 'Private'
                WHEN LOWER(TRIM({userAlias}.role)) = 'driver' THEN 'Government'
                ELSE 'Other'
            END";

        /// <summary>
        /// Normalizes a driver category string to its canonical lowercase tab/filter key.
        /// </summary>
        public static string NormalizeDriverCategory(string? raw)
        {
            var s = (raw ?? "").Trim().ToLowerInvariant();
            if (s.Contains("gov") || s.Contains("gev")) return "government";
            if (s.Contains("outsource")) return "outsource";
            if (s.Contains("private")) return "private";
            if (s.Contains("mahber") || s.Contains("mahberat") || s.Contains("woreda")) return "mahberate";
            return "other";
        }

        /// <summary>
        /// Returns the display label for a driver category string.
        /// </summary>
        public static string GetDriverCategoryDisplay(string? raw) =>
            NormalizeDriverCategory(raw) switch
            {
                "government" => "Government",
                "outsource"  => "Outsource",
                "private"    => "Private",
                "mahberate"  => "Mahberate",
                "other"      => "Other",
                _            => string.IsNullOrWhiteSpace(raw) ? "Other" : raw
            };

        /// <summary>
        /// Returns true if the specified role is any driver role (regular driver, outsource driver, private driver/rep, agency driver).
        /// </summary>
        public static bool IsDriverRole(string? role) =>
            (role ?? "").Trim().ToLower() is "driver" or "outsource_driver" or "private_driver" or "privatecompanyrep" or "agency_driver" or "outsource driver" or "private driver";

        /// <summary>
        /// Returns true if the specified role uses a mobile app (CleanApp, MahberatApp, OutsourceCompanyApp).
        /// </summary>
        public static bool IsMobileRole(string? role)
        {
            var norm = NormalizeRole(role).Trim().ToLowerInvariant();
            return norm is "driver"
                or "outsource"
                or "outsource_driver"
                or "privatecompanyrep"
                or "private_driver"
                or "weredamahberat"
                or "manager"
                or "agency_driver"
                or "agency_manager";
        }
    }
}
