using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.Extensions.Caching.Memory;
using MySqlConnector;
using Dapper;
using System.Threading.Tasks;

namespace CleaningManagmentSystem.Pages;

public class IndexModel : PageModel
{
    private readonly string _cs;
    private readonly IMemoryCache _cache;

    // ── Hero slides ──────────────────────────────────────────────────────
    public List<dynamic> HeroSlides     { get; set; } = new();

    // ── Posts by section ────────────────────────────────────────────────
    public List<dynamic> Posts          { get; set; } = new();
    public List<dynamic> ServicesPosts  { get; set; } = new();
    public List<dynamic> GalleryPosts   { get; set; } = new();
    public List<dynamic> AboutPosts     { get; set; } = new();
    public List<dynamic> ContactPosts   { get; set; } = new();

    // ── Main data ───────────────────────────────────────────────────────
    public List<dynamic> Services           { get; set; } = new();
    public List<dynamic> Gallery            { get; set; } = new();
    public List<dynamic> MissionVisionItems { get; set; } = new();

    // ── Optional (no tables = stay empty, view handles gracefully) ───────
    public List<dynamic> Testimonials   { get; set; } = new();
    public List<dynamic> TeamMembers    { get; set; } = new();

    // ── Site settings ────────────────────────────────────────────────────
    public string SiteName         { get; set; } = "Cleaning Services";
    public string SiteTagline      { get; set; } = "Clean City, Better Life";
    public string AdminPhone       { get; set; } = "+251 931503513";
    public string AdminEmail       { get; set; } = "info@yekacleansing.gov.et";
    public string OfficeAddress    { get; set; } = " Clean, Addis Ababa";
    public string HeroTitle        { get; set; } = "Keeping  Clean & Healthy";
    public string HeroSubtitle     { get; set; } = " Cleaning Management System — coordinating waste collection, transport, staff and reports across all sub-cities of Addis Ababa.";
    public string AnnouncementText { get; set; } = "";

    // ── Stats ─────────────────────────────────────────────────────────────
    public int TotalWeredas   { get; set; } = 12;
    public int TotalMahberats { get; set; } = 48;
    public int TotalServices  { get; set; } = 0;
    public int TotalStaff     { get; set; } = 0;

    public IndexModel(IConfiguration cfg, IMemoryCache cache)
    {
        _cs = cfg.GetConnectionString("DefaultConnection") ?? "";
        _cache = cache;
    }

    private sealed class IndexSnapshot
    {
        public List<dynamic> HeroSlides { get; set; } = new();
        public List<dynamic> Posts { get; set; } = new();
        public List<dynamic> ServicesPosts { get; set; } = new();
        public List<dynamic> GalleryPosts { get; set; } = new();
        public List<dynamic> AboutPosts { get; set; } = new();
        public List<dynamic> ContactPosts { get; set; } = new();
        public List<dynamic> Services { get; set; } = new();
        public List<dynamic> Gallery { get; set; } = new();
        public List<dynamic> MissionVisionItems { get; set; } = new();
        public string SiteName { get; set; } = "Cleaning Services";
        public string SiteTagline { get; set; } = "Clean City, Better Life";
        public string AdminPhone { get; set; } = "+251 931503513";
        public string AdminEmail { get; set; } = "info@yekacleansing.gov.et";
        public string OfficeAddress { get; set; } = " Clean, Addis Ababa";
        public string HeroTitle { get; set; } = "Keeping  Clean & Healthy";
        public string HeroSubtitle { get; set; } = " Cleaning Management System — coordinating waste collection, transport, staff and reports across all sub-cities of Addis Ababa.";
        public string AnnouncementText { get; set; } = "";
        public int TotalWeredas { get; set; } = 12;
        public int TotalMahberats { get; set; } = 48;
    }

    public async Task OnGetAsync()
    {
        var snap = await _cache.GetOrCreateAsync("home_index_snapshot_v1", async entry =>
        {
            entry.AbsoluteExpirationRelativeToNow = TimeSpan.FromSeconds(60);
            var s = new IndexSnapshot();
            await LoadIntoSnapshotAsync(s);
            return s;
        });

        if (snap != null)
        {
            HeroSlides = snap.HeroSlides;
            Posts = snap.Posts;
            ServicesPosts = snap.ServicesPosts;
            GalleryPosts = snap.GalleryPosts;
            AboutPosts = snap.AboutPosts;
            ContactPosts = snap.ContactPosts;
            Services = snap.Services;
            Gallery = snap.Gallery;
            MissionVisionItems = snap.MissionVisionItems;
            SiteName = snap.SiteName;
            SiteTagline = snap.SiteTagline;
            AdminPhone = snap.AdminPhone;
            AdminEmail = snap.AdminEmail;
            OfficeAddress = snap.OfficeAddress;
            HeroTitle = snap.HeroTitle;
            HeroSubtitle = snap.HeroSubtitle;
            AnnouncementText = snap.AnnouncementText;
            TotalWeredas = snap.TotalWeredas;
            TotalMahberats = snap.TotalMahberats;
        }
    }

    private async Task LoadIntoSnapshotAsync(IndexSnapshot snap)
    {
        try
        {
            using var db = new MySqlConnection(_cs);
            await db.OpenAsync();

            // ── 1. HERO SLIDES ───────────────────────────────────────────
            try
            {
                snap.HeroSlides = (await db.QueryAsync<dynamic>(@"
                    SELECT id, title, subtitle, description,
                           image_url, button_text, button_url, display_order,
                           COALESCE(media_type,'image') AS media_type
                    FROM hero_slides
                    WHERE is_active = 1
                    ORDER BY id DESC")).ToList();
            }
            catch { /* table may not exist yet — fallback slides used */ }

            // ── 2. ALL PUBLISHED POSTS filtered by section ───────────────
            try
            {
                var allPosts = (await db.QueryAsync<dynamic>(@"
                    SELECT id, title, category, content,
                           COALESCE(is_pinned,0)      AS is_pinned,
                           COALESCE(priority,'Normal') AS priority,
                           COALESCE(section,'News')    AS section,
                           image_url, created_at
                    FROM posts
                    WHERE status = 'Published'
                    ORDER BY is_pinned DESC, created_at DESC")).ToList();

                snap.Posts         = allPosts;
                snap.ServicesPosts = allPosts.Where(p => string.Equals((string)p.category, "Services", StringComparison.OrdinalIgnoreCase) || string.Equals((string)p.section, "Services", StringComparison.OrdinalIgnoreCase)).ToList();
                snap.GalleryPosts  = allPosts.Where(p => string.Equals((string)p.category, "Gallery", StringComparison.OrdinalIgnoreCase)  || string.Equals((string)p.section, "Gallery", StringComparison.OrdinalIgnoreCase)).ToList();
                snap.AboutPosts    = allPosts.Where(p => string.Equals((string)p.category, "About", StringComparison.OrdinalIgnoreCase)    || string.Equals((string)p.section, "About", StringComparison.OrdinalIgnoreCase)).ToList();
                snap.ContactPosts  = allPosts.Where(p => string.Equals((string)p.category, "Contact", StringComparison.OrdinalIgnoreCase)  || string.Equals((string)p.section, "Contact", StringComparison.OrdinalIgnoreCase)).ToList();
            }
            catch { }

            // ── 3. SERVICES ──────────────────────────────────────────────
            try
            {
                snap.Services = (await db.QueryAsync<dynamic>(
                    "SELECT id, name, description FROM services ORDER BY id ASC")).ToList();
            }
            catch { }

            // ── 4. GALLERY ───────────────────────────────────────────────
            try
            {
                snap.Gallery = (await db.QueryAsync<dynamic>(@"
                    SELECT id, title, description, image_url, category
                    FROM gallery
                    WHERE is_active = 1
                    ORDER BY created_at DESC
                    LIMIT 9")).ToList();
            }
            catch { }

            // ── 4.5. MISSION & VISION ────────────────────────────────────
            try
            {
                await db.ExecuteAsync(@"
                    CREATE TABLE IF NOT EXISTS `mission_vision` (
                        `id` INT AUTO_INCREMENT PRIMARY KEY,
                        `type` VARCHAR(50) NOT NULL DEFAULT 'Mission',
                        `title` VARCHAR(255) NOT NULL,
                        `subtitle` VARCHAR(255) NULL,
                        `description` TEXT NOT NULL,
                        `icon_class` VARCHAR(100) NULL DEFAULT 'bi-bullseye',
                        `badge_color` VARCHAR(50) NULL DEFAULT '#2E86AB',
                        `image_url` VARCHAR(500) NULL,
                        `display_order` INT NOT NULL DEFAULT 0,
                        `is_active` TINYINT(1) NOT NULL DEFAULT 1,
                        `created_at` DATETIME DEFAULT CURRENT_TIMESTAMP,
                        `updated_at` DATETIME DEFAULT CURRENT_TIMESTAMP ON UPDATE CURRENT_TIMESTAMP
                    ) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_unicode_ci;");

                var mvCount = await db.ExecuteScalarAsync<int>("SELECT COUNT(*) FROM mission_vision");
                if (mvCount == 0)
                {
                    await db.ExecuteAsync(@"
                        INSERT INTO mission_vision (type, title, subtitle, description, icon_class, badge_color, image_url, display_order, is_active) VALUES
                        ('Mission', 'Our Mission', 'Clean, Healthy & Sustainable City', 'To deliver reliable, hygienic, environmentally sustainable, and fully digitized waste management and cleaning services across all weredas, promoting community health, green spaces, and urban excellence.', 'bi-bullseye', '#2E86AB', '', 1, 1),
                        ('Vision', 'Our Vision', 'Leading Smart City Sanitation by 2030', 'To be the leading smart, green, and sustainable municipal cleaning and environmental sanitation system in East Africa by 2030, powered by real-time tracking, empowered staff, and circular economy principles.', 'bi-eye-fill', '#198754', '', 2, 1),
                        ('Core Values', 'Core Values & Pillars', 'Integrity, Stewardship & Transparency', 'We operate with uncompromising integrity, rapid response logistics, operational transparency, and continuous innovation to protect public health and provide world-class environmental services.', 'bi-gem', '#A23B72', '', 3, 1),
                        ('Why Choose Us', 'Expert & Certified Staff', 'Trained Professionals', 'Trained, dedicated, and safety-certified cleaning professionals with extensive field experience and modern sanitization equipment.', 'bi-award', '#2E86AB', '', 4, 1),
                        ('Why Choose Us', 'Fully Managed Operations', 'End-to-End Coordination', 'Complete digital workflow from dispatch officer scheduling and vehicle assignments to receipt verification and payment in one unified portal.', 'bi-shield-check', '#198754', '', 5, 1),
                        ('Why Choose Us', 'Real-Time GPS Tracking', 'Live Fleet Visibility', 'Live transport route monitoring, real-time waste pickup verification, and instant reporting across all sub-cities of Addis Ababa.', 'bi-clock-history', '#fd7e14', '', 6, 1);");
                }

                snap.MissionVisionItems = (await db.QueryAsync<dynamic>(@"
                    SELECT id, type, title, subtitle, description,
                           COALESCE(icon_class, 'bi-bullseye') AS icon_class,
                           COALESCE(badge_color, '#2E86AB')    AS badge_color,
                           image_url, display_order
                    FROM mission_vision
                    WHERE is_active = 1
                    ORDER BY display_order ASC, id ASC")).ToList();
            }
            catch { }

            // ── 5. SITE SETTINGS (key-value store) ───────────────────────
            try
            {
                var rows = (await db.QueryAsync<dynamic>(
                    "SELECT setting_key, value FROM site_settings")).ToList();

                string Get(string k) =>
                    rows.FirstOrDefault(r => (string)r.setting_key == k)?.value ?? "";

                string v;
                if (!string.IsNullOrEmpty(v = Get("site_name")))          snap.SiteName         = v;
                if (!string.IsNullOrEmpty(v = Get("site_tagline")))        snap.SiteTagline      = v;
                if (!string.IsNullOrEmpty(v = Get("admin_phone")))         snap.AdminPhone       = v;
                if (!string.IsNullOrEmpty(v = Get("admin_email")))         snap.AdminEmail       = v;
                if (!string.IsNullOrEmpty(v = Get("office_address")))      snap.OfficeAddress    = v;
                if (!string.IsNullOrEmpty(v = Get("homepage_hero_title"))) snap.HeroTitle        = v;
                if (!string.IsNullOrEmpty(v = Get("homepage_hero_sub")))   snap.HeroSubtitle     = v;
                snap.AnnouncementText = Get("announcement_text");
            }
            catch { }

            // ── 6. LIVE STATS ────────────────────────────────────────────
            try
            {
                snap.TotalWeredas   = await db.ExecuteScalarAsync<int>("SELECT COUNT(*) FROM weredas WHERE is_active = 1");
                snap.TotalMahberats = await db.ExecuteScalarAsync<int>("SELECT COUNT(*) FROM mahberats WHERE is_active = 1");
            }
            catch { }
        }
        catch (Exception ex)
        {
            Console.WriteLine($"[Index.OnGet] {ex.Message}");
        }
    }

    // ── Fallback services when DB returns none ───────────────────────────
    public List<dynamic> GetFallbackServices() => new List<dynamic>
    {
        new { id = 1, name = "Residential Cleaning",  description = "Regular and deep cleaning for homes and apartments." },
        new { id = 2, name = "Commercial Cleaning",   description = "Office, retail space and commercial premises." },
        new { id = 3, name = "Waste Collection",      description = "Organized waste collection across all weredas." },
        new { id = 4, name = "Transport Services",    description = "Managed transport with driver assignment and tracking." }
    };
}
