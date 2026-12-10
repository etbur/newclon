using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.AspNetCore.Mvc;
using MySqlConnector;
using Dapper;

namespace CleaningManagmentSystem.Pages.Dashboard.Manager
{
    public class ZonesModel : PageModel
    {
        private readonly string _cs;
        public ZonesModel(IConfiguration cfg) => _cs = cfg.GetConnectionString("DefaultConnection") ?? "";

        public List<ZoneItem>   Zones    { get; set; } = new();
        public List<dynamic>    Weredas  { get; set; } = new();
        public string SuccessMessage { get; set; } = "";
        public string ErrorMessage   { get; set; } = "";
        public int SessionSubCityId  { get; set; }

        [BindProperty] public string ZoneName       { get; set; } = "";
        [BindProperty] public string ZoneCode       { get; set; } = "";
        [BindProperty] public string Description    { get; set; } = "";
        [BindProperty] public int?   WeredaId       { get; set; }
        [BindProperty] public string Color          { get; set; } = "#2563eb";
        [BindProperty] public int    EditId         { get; set; }
        [BindProperty] public string EditZoneName   { get; set; } = "";
        [BindProperty] public string EditZoneCode   { get; set; } = "";
        [BindProperty] public string EditDescription{ get; set; } = "";
        [BindProperty] public int?   EditWeredaId   { get; set; }
        [BindProperty] public string EditColor      { get; set; } = "#2563eb";
        [BindProperty] public bool   EditIsActive   { get; set; } = true;

        private bool Authorized()
        {
            var role = (HttpContext.Session.GetString("UserRole") ?? "").ToLower();
            return HttpContext.Session.GetInt32("UserId") != null &&
                   role is "manager" or "superadmin" or "hr" or "devadmin";
        }

        public void OnGet([FromQuery] string? ok = null, [FromQuery] string? err = null)
        {
            if (!Authorized()) { Response.Redirect("/Login"); return; }
            SessionSubCityId = HttpContext.Session.GetInt32("SubCityId") ?? 0;
            SuccessMessage = ok  ?? "";
            ErrorMessage   = err ?? "";
            Load();
        }

        public IActionResult OnPostCreate()
        {
            if (!Authorized()) return RedirectToPage("/Login");
            SessionSubCityId = HttpContext.Session.GetInt32("SubCityId") ?? 0;
            try
            {
                using var db = new MySqlConnection(_cs);
                // Ensure zones table exists
                db.Execute(@"CREATE TABLE IF NOT EXISTS zones (
                    id          INT AUTO_INCREMENT PRIMARY KEY,
                    name        VARCHAR(150) NOT NULL,
                    code        VARCHAR(30)  DEFAULT '',
                    description TEXT         DEFAULT '',
                    wereda_id   INT          NULL,
                    sub_city_id INT          NULL,
                    color       VARCHAR(20)  DEFAULT '#2563eb',
                    is_active   TINYINT      NOT NULL DEFAULT 1,
                    created_at  DATETIME     DEFAULT NOW(),
                    updated_at  DATETIME     DEFAULT NOW() ON UPDATE NOW()
                )");
                db.Execute(@"INSERT INTO zones (name, code, description, wereda_id, sub_city_id, color, is_active, created_at, updated_at)
                             VALUES (@n, @c, @d, @w, @sc, @col, 1, NOW(), NOW())",
                    new { n = ZoneName, c = ZoneCode, d = Description, w = WeredaId, sc = SessionSubCityId > 0 ? (int?)SessionSubCityId : null, col = Color });
                return RedirectToPage(new { ok = "Zone created successfully." });
            }
            catch (Exception ex)
            {
                return RedirectToPage(new { err = "Error: " + ex.Message });
            }
        }

        public IActionResult OnPostUpdate()
        {
            if (!Authorized()) return RedirectToPage("/Login");
            try
            {
                using var db = new MySqlConnection(_cs);
                db.Execute(@"UPDATE zones SET name=@n, code=@c, description=@d, wereda_id=@w, color=@col, is_active=@ia, updated_at=NOW()
                             WHERE id=@id",
                    new { n = EditZoneName, c = EditZoneCode, d = EditDescription, w = EditWeredaId, col = EditColor, ia = EditIsActive ? 1 : 0, id = EditId });
                return RedirectToPage(new { ok = "Zone updated." });
            }
            catch (Exception ex)
            {
                return RedirectToPage(new { err = "Error: " + ex.Message });
            }
        }

        public IActionResult OnPostDelete(int id)
        {
            if (!Authorized()) return RedirectToPage("/Login");
            try
            {
                using var db = new MySqlConnection(_cs);
                db.Execute("DELETE FROM zones WHERE id=@id", new { id });
                return RedirectToPage(new { ok = "Zone deleted." });
            }
            catch (Exception ex)
            {
                return RedirectToPage(new { err = "Error: " + ex.Message });
            }
        }

        private void Load()
        {
            try
            {
                using var db = new MySqlConnection(_cs);
                // Ensure table exists
                db.Execute(@"CREATE TABLE IF NOT EXISTS zones (
                    id INT AUTO_INCREMENT PRIMARY KEY, name VARCHAR(150) NOT NULL,
                    code VARCHAR(30) DEFAULT '', description TEXT DEFAULT '',
                    wereda_id INT NULL, sub_city_id INT NULL,
                    color VARCHAR(20) DEFAULT '#2563eb',
                    is_active TINYINT NOT NULL DEFAULT 1,
                    created_at DATETIME DEFAULT NOW(), updated_at DATETIME DEFAULT NOW() ON UPDATE NOW()
                )");

                var scFilter = SessionSubCityId > 0
                    ? "WHERE (z.sub_city_id = @sc OR z.sub_city_id IS NULL)"
                    : "";
                Zones = db.Query<ZoneItem>($@"
                    SELECT z.id, z.name, z.code, z.description, z.color,
                           z.is_active, z.wereda_id,
                           COALESCE(w.name,'—') AS wereda_name,
                           z.created_at
                    FROM zones z
                    LEFT JOIN weredas w ON w.id = z.wereda_id
                    {scFilter}
                    ORDER BY z.name", new { sc = SessionSubCityId }).ToList();

                Weredas = db.Query<dynamic>(
                    SessionSubCityId > 0
                        ? "SELECT id, name FROM weredas WHERE is_active=1 AND (sub_city_id=@sc OR sub_city_id IS NULL) ORDER BY name"
                        : "SELECT id, name FROM weredas WHERE is_active=1 ORDER BY name",
                    new { sc = SessionSubCityId }).ToList();
            }
            catch { }
        }

        public class ZoneItem
        {
            public int      Id           { get; set; }
            public string   Name         { get; set; } = "";
            public string   Code         { get; set; } = "";
            public string   Description  { get; set; } = "";
            public string   Color        { get; set; } = "#2563eb";
            public bool     IsActive     { get; set; }
            public int?     WeredaId     { get; set; }
            public string   WeredaName   { get; set; } = "";
            public DateTime CreatedAt    { get; set; }
        }
    }
}
