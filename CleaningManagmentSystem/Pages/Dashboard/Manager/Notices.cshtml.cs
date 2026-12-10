using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using MySqlConnector;
using Dapper;

namespace CleaningManagmentSystem.Pages.Dashboard.Manager
{
    public class NoticeItem
    {
        public int      Id        { get; set; }
        public string   Title     { get; set; } = "";
        public string   Content   { get; set; } = "";
        public string   Type      { get; set; } = "general";
        public string   PostedBy  { get; set; } = "";
        public DateTime CreatedAt { get; set; }
    }

    public class NoticesModel : PageModel
    {
        private readonly string _cs;
        public List<NoticeItem> Notices { get; set; } = new();

        public NoticesModel(IConfiguration cfg)
            => _cs = cfg.GetConnectionString("DefaultConnection") ?? "";

        public void OnGet()
        {
            if (string.IsNullOrEmpty(HttpContext.Session.GetString("UserName")))
            { Response.Redirect("/Login"); return; }
            Load();
        }

        private void Load()
        {
            try
            {
                using var db = new MySqlConnection(_cs);
                db.Execute(@"
                    CREATE TABLE IF NOT EXISTS manager_notices (
                        id          INT AUTO_INCREMENT PRIMARY KEY,
                        title       VARCHAR(300) NOT NULL,
                        content     TEXT         DEFAULT '',
                        type        VARCHAR(20)  DEFAULT 'general',
                        posted_by   VARCHAR(200) DEFAULT '',
                        sub_city_id INT          NULL,
                        created_at  DATETIME     DEFAULT NOW()
                    )");

                var scId = HttpContext.Session.GetInt32("SubCityId") ?? 0;
                Notices = db.Query<NoticeItem>(
                    @"SELECT id, title, content, type, posted_by AS PostedBy, created_at AS CreatedAt
                      FROM manager_notices
                      WHERE (sub_city_id = @sc OR sub_city_id IS NULL OR @sc = 0)
                      ORDER BY created_at DESC LIMIT 50",
                    new { sc = scId }).ToList();
            }
            catch { }
        }

        public IActionResult OnPostAdd(string Title, string Content, string Type)
        {
            if (string.IsNullOrEmpty(HttpContext.Session.GetString("UserName")))
                return RedirectToPage("/Login");
            try
            {
                using var db = new MySqlConnection(_cs);
                var user = HttpContext.Session.GetString("UserName") ?? "";
                var scId = HttpContext.Session.GetInt32("SubCityId") ?? 0;
                db.Execute(@"
                    INSERT INTO manager_notices (title, content, type, posted_by, sub_city_id)
                    VALUES (@t, @c, @ty, @u, @sc)",
                    new { t = Title, c = Content, ty = Type, u = user,
                          sc = scId > 0 ? (int?)scId : null });
                TempData["Success"] = "Notice posted successfully.";
            }
            catch (Exception ex) { TempData["Error"] = ex.Message; }
            return RedirectToPage();
        }

        public IActionResult OnPostDelete(int id)
        {
            if (string.IsNullOrEmpty(HttpContext.Session.GetString("UserName")))
                return RedirectToPage("/Login");
            try
            {
                using var db = new MySqlConnection(_cs);
                db.Execute("DELETE FROM manager_notices WHERE id=@id", new { id });
                TempData["Success"] = "Notice deleted.";
            }
            catch { }
            return RedirectToPage();
        }
    }
}
