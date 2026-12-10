using Microsoft.AspNetCore.Mvc;
using MySqlConnector;
using Dapper;

namespace CleaningManagmentSystem.Pages.Dashboard.SuperAdmin
{
    /// <summary>
    /// Sub-City Overview — shows all Mahberats, Outsource companies and Private companies
    /// that belong to each sub-city. Admins can create login accounts for any entity
    /// that does not yet have one.
    /// </summary>
    [IgnoreAntiforgeryToken]
    public class SubCityOverviewModel : SuperAdminPageBase
    {
        private readonly string _cs;

        public SubCityOverviewModel(IConfiguration cfg)
            => _cs = cfg.GetConnectionString("DefaultConnection") ?? "";

        // ── Page data ─────────────────────────────────────────────────────
        // Each sub-city card
        public List<SubCityCard> SubCities { get; set; } = new();

        public string SuccessMessage { get; set; } = "";
        public string ErrorMessage   { get; set; } = "";

        // ── GET ───────────────────────────────────────────────────────────
        public IActionResult OnGet()
        {
            var guard = RequireAdminAccess(); if (guard != null) return guard;
            SuccessMessage = TempData["Success"]?.ToString() ?? "";
            ErrorMessage   = TempData["Error"]?.ToString()   ?? "";
            Load();
            return Page();
        }

        // ── CREATE ACCOUNT FOR MAHBERAT ───────────────────────────────────
        public IActionResult OnPostCreateMahberatAccount(
            int mahberatId, string fullName, string email, string password)
        {
            var guard = RequireAdminAccess(); if (guard != null) return guard;
            if (string.IsNullOrWhiteSpace(fullName) || string.IsNullOrWhiteSpace(email) ||
                string.IsNullOrWhiteSpace(password))
            { TempData["Error"] = "Name, email and password are required."; return RedirectToPage(); }

            try
            {
                using var db = new MySqlConnection(_cs);
                if (db.ExecuteScalar<int>("SELECT COUNT(*) FROM users WHERE email=@e", new { e = email.Trim() }) > 0)
                { TempData["Error"] = $"Email '{email}' is already registered."; return RedirectToPage(); }

                // Get sub_city_id for this mahberat
                var scId = db.ExecuteScalar<int?>(
                    "SELECT sub_city_id FROM mahberats WHERE id=@id", new { id = mahberatId });

                db.Execute(@"
                    INSERT INTO users (name,email,password,role,is_active,is_default_password,
                                       sub_city_id,created_at,updated_at)
                    VALUES (@n,@e,@pw,'WeredaMahberat',1,1,@sc,NOW(),NOW())",
                    new { n = fullName.Trim(), e = email.Trim(), pw = password, sc = scId });

                var newUserId = (int)db.ExecuteScalar<long>("SELECT LAST_INSERT_ID()");
                db.Execute("UPDATE mahberats SET user_id=@uid WHERE id=@id",
                    new { uid = newUserId, id = mahberatId });

                TempData["Success"] = $"Account created for mahberat '{fullName}'. Login: {email}";
            }
            catch (Exception ex) { TempData["Error"] = "Failed: " + ex.Message; }
            return RedirectToPage();
        }

        // ── CREATE ACCOUNT FOR OUTSOURCE COMPANY ─────────────────────────
        public IActionResult OnPostCreateOutsourceAccount(
            int companyId, string fullName, string email, string password)
        {
            var guard = RequireAdminAccess(); if (guard != null) return guard;
            if (string.IsNullOrWhiteSpace(fullName) || string.IsNullOrWhiteSpace(email) ||
                string.IsNullOrWhiteSpace(password))
            { TempData["Error"] = "Name, email and password are required."; return RedirectToPage(); }

            try
            {
                using var db = new MySqlConnection(_cs);
                if (db.ExecuteScalar<int>("SELECT COUNT(*) FROM users WHERE email=@e", new { e = email.Trim() }) > 0)
                { TempData["Error"] = $"Email '{email}' is already registered."; return RedirectToPage(); }

                var scId = db.ExecuteScalar<int?>(
                    "SELECT sub_city_id FROM outsource_companies WHERE id=@id", new { id = companyId });

                db.Execute(@"
                    INSERT INTO users (name,email,password,role,is_active,is_default_password,
                                       sub_city_id,created_at,updated_at)
                    VALUES (@n,@e,@pw,'OutsourceCompanyRep',1,1,@sc,NOW(),NOW())",
                    new { n = fullName.Trim(), e = email.Trim(), pw = password, sc = scId });

                var newUserId = (int)db.ExecuteScalar<long>("SELECT LAST_INSERT_ID()");
                db.Execute("UPDATE outsource_companies SET user_id=@uid WHERE id=@id",
                    new { uid = newUserId, id = companyId });

                TempData["Success"] = $"Account created for outsource '{fullName}'. Login: {email}";
            }
            catch (Exception ex) { TempData["Error"] = "Failed: " + ex.Message; }
            return RedirectToPage();
        }

        // ── CREATE ACCOUNT FOR PRIVATE COMPANY ───────────────────────────
        public IActionResult OnPostCreatePrivateAccount(
            int companyId, string fullName, string email, string password)
        {
            var guard = RequireAdminAccess(); if (guard != null) return guard;
            if (string.IsNullOrWhiteSpace(fullName) || string.IsNullOrWhiteSpace(email) ||
                string.IsNullOrWhiteSpace(password))
            { TempData["Error"] = "Name, email and password are required."; return RedirectToPage(); }

            try
            {
                using var db = new MySqlConnection(_cs);
                if (db.ExecuteScalar<int>("SELECT COUNT(*) FROM users WHERE email=@e", new { e = email.Trim() }) > 0)
                { TempData["Error"] = $"Email '{email}' is already registered."; return RedirectToPage(); }

                var scId = db.ExecuteScalar<int?>(
                    "SELECT sub_city_id FROM private_cleaning_companies WHERE id=@id", new { id = companyId });

                db.Execute(@"
                    INSERT INTO users (name,email,password,role,is_active,is_default_password,
                                       sub_city_id,created_at,updated_at)
                    VALUES (@n,@e,@pw,'PrivateCompanyRep',1,1,@sc,NOW(),NOW())",
                    new { n = fullName.Trim(), e = email.Trim(), pw = password, sc = scId });

                var newUserId = (int)db.ExecuteScalar<long>("SELECT LAST_INSERT_ID()");
                db.Execute("UPDATE private_cleaning_companies SET rep_user_id=@uid WHERE id=@id",
                    new { uid = newUserId, id = companyId });

                TempData["Success"] = $"Account created for private company '{fullName}'. Login: {email}";
            }
            catch (Exception ex) { TempData["Error"] = "Failed: " + ex.Message; }
            return RedirectToPage();
        }

        // ── ASSIGN ENTITY TO SUB-CITY ─────────────────────────────────────
        public IActionResult OnPostAssignSubCity(
            string entityType, int entityId, int subCityId)
        {
            var guard = RequireAdminAccess(); if (guard != null) return guard;
            try
            {
                using var db = new MySqlConnection(_cs);
                string table = entityType switch {
                    "mahberat"  => "mahberats",
                    "outsource" => "outsource_companies",
                    "private"   => "private_cleaning_companies",
                    _           => throw new Exception("Unknown entity type.")
                };
                db.Execute(
                    $"UPDATE {table} SET sub_city_id=@sc WHERE id=@id",
                    new { sc = subCityId > 0 ? (int?)subCityId : null, id = entityId });
                TempData["Success"] = "Sub-city assignment updated.";
            }
            catch (Exception ex) { TempData["Error"] = ex.Message; }
            return RedirectToPage();
        }

        // ── LOAD ──────────────────────────────────────────────────────────
        private void Load()
        {
            try
            {
                using var db = new MySqlConnection(_cs);

                // Load all active sub-cities
                var subCities = db.Query<dynamic>(
                    "SELECT id, name, code FROM sub_cities WHERE is_active=1 ORDER BY name ASC").ToList();

                // Load all mahberats with their linked user info
                var mahberats = db.Query<dynamic>(@"
                    SELECT m.id, m.name, m.sub_city_id,
                           m.contact_person AS contactPerson, m.phone, m.email,
                           m.is_active      AS isActive,
                           u.id             AS userId,
                           u.email          AS userEmail,
                           u.is_active      AS userActive
                    FROM mahberats m
                    LEFT JOIN users u ON u.id = m.user_id
                    ORDER BY m.name ASC").ToList();

                // Load all outsource companies with their linked user info
                var outsource = db.Query<dynamic>(@"
                    SELECT o.id, o.company_name AS name, o.sub_city_id,
                           o.contact_person AS contactPerson, o.phone, o.email,
                           COALESCE(o.status,'Active') AS status,
                           u.id             AS userId,
                           u.email          AS userEmail,
                           u.is_active      AS userActive
                    FROM outsource_companies o
                    LEFT JOIN users u ON u.id = o.user_id
                    ORDER BY o.company_name ASC").ToList();

                // Load all private companies with their linked user info
                var privatecos = db.Query<dynamic>(@"
                    SELECT p.id, p.company_name AS name, p.sub_city_id,
                           p.contact_person AS contactPerson, p.phone, p.email,
                           p.is_active      AS isActive,
                           u.id             AS userId,
                           u.email          AS userEmail,
                           u.is_active      AS userActive
                    FROM private_cleaning_companies p
                    LEFT JOIN users u ON u.id = p.rep_user_id
                    ORDER BY p.company_name ASC").ToList();

                // Build one card per sub-city
                SubCities = subCities.Select(sc => new SubCityCard
                {
                    Id   = (int)sc.id,
                    Name = (string)sc.name,
                    Code = (string)sc.code,

                    Mahberats  = mahberats
                        .Where(m => m.sub_city_id != null && (int)m.sub_city_id == (int)sc.id)
                        .Select(m => new EntityRow {
                            Id            = (int)m.id,
                            Name          = (string)(m.name ?? ""),
                            ContactPerson = (string)(m.contactPerson ?? ""),
                            Phone         = (string)(m.phone ?? ""),
                            Email         = (string)(m.email ?? ""),
                            IsActive      = m.isActive != null && (bool)m.isActive,
                            HasAccount    = m.userId != null,
                            AccountEmail  = (string)(m.userEmail ?? ""),
                            AccountActive = m.userActive != null && (bool)m.userActive
                        }).ToList(),

                    OutsourceCompanies = outsource
                        .Where(o => o.sub_city_id != null && (int)o.sub_city_id == (int)sc.id)
                        .Select(o => new EntityRow {
                            Id            = (int)o.id,
                            Name          = (string)(o.name ?? ""),
                            ContactPerson = (string)(o.contactPerson ?? ""),
                            Phone         = (string)(o.phone ?? ""),
                            Email         = (string)(o.email ?? ""),
                            IsActive      = (string)(o.status ?? "Active") == "Active",
                            HasAccount    = o.userId != null,
                            AccountEmail  = (string)(o.userEmail ?? ""),
                            AccountActive = o.userActive != null && (bool)o.userActive
                        }).ToList(),

                    PrivateCompanies = privatecos
                        .Where(p => p.sub_city_id != null && (int)p.sub_city_id == (int)sc.id)
                        .Select(p => new EntityRow {
                            Id            = (int)p.id,
                            Name          = (string)(p.name ?? ""),
                            ContactPerson = (string)(p.contactPerson ?? ""),
                            Phone         = (string)(p.phone ?? ""),
                            Email         = (string)(p.email ?? ""),
                            IsActive      = p.isActive != null && (bool)p.isActive,
                            HasAccount    = p.userId != null,
                            AccountEmail  = (string)(p.userEmail ?? ""),
                            AccountActive = p.userActive != null && (bool)p.userActive
                        }).ToList()
                }).ToList();

                // Also expose unassigned entities so admin can assign them
                UnassignedMahberats  = mahberats
                    .Where(m => m.sub_city_id == null || (int)m.sub_city_id == 0)
                    .Select(m => new EntityRow {
                        Id = (int)m.id, Name = (string)(m.name ?? ""),
                        HasAccount = m.userId != null
                    }).ToList();

                UnassignedOutsource  = outsource
                    .Where(o => o.sub_city_id == null || (int)o.sub_city_id == 0)
                    .Select(o => new EntityRow {
                        Id = (int)o.id, Name = (string)(o.name ?? ""),
                        HasAccount = o.userId != null
                    }).ToList();

                UnassignedPrivate    = privatecos
                    .Where(p => p.sub_city_id == null || (int)p.sub_city_id == 0)
                    .Select(p => new EntityRow {
                        Id = (int)p.id, Name = (string)(p.name ?? ""),
                        HasAccount = p.userId != null
                    }).ToList();
            }
            catch (Exception ex) { ErrorMessage = "Could not load data: " + ex.Message; }
        }

        // ── Unassigned (no sub-city yet) ──────────────────────────────────
        public List<EntityRow> UnassignedMahberats  { get; set; } = new();
        public List<EntityRow> UnassignedOutsource  { get; set; } = new();
        public List<EntityRow> UnassignedPrivate    { get; set; } = new();

        // ── DTOs ──────────────────────────────────────────────────────────
        public class SubCityCard
        {
            public int    Id   { get; set; }
            public string Name { get; set; } = "";
            public string Code { get; set; } = "";
            public List<EntityRow> Mahberats          { get; set; } = new();
            public List<EntityRow> OutsourceCompanies { get; set; } = new();
            public List<EntityRow> PrivateCompanies   { get; set; } = new();

            public int TotalEntities =>
                Mahberats.Count + OutsourceCompanies.Count + PrivateCompanies.Count;
            public int WithAccount =>
                Mahberats.Count(e => e.HasAccount) +
                OutsourceCompanies.Count(e => e.HasAccount) +
                PrivateCompanies.Count(e => e.HasAccount);
        }

        public class EntityRow
        {
            public int    Id            { get; set; }
            public string Name          { get; set; } = "";
            public string ContactPerson { get; set; } = "";
            public string Phone         { get; set; } = "";
            public string Email         { get; set; } = "";
            public bool   IsActive      { get; set; } = true;
            public bool   HasAccount    { get; set; }
            public string AccountEmail  { get; set; } = "";
            public bool   AccountActive { get; set; }
        }
    }
}
