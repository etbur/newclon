using System.IO;
using System.IO.Compression;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.ResponseCompression;
using Microsoft.AspNetCore.HttpOverrides;
using CleaningManagmentSystem.Services;
using Dapper;
using Microsoft.AspNetCore.DataProtection;

Dapper.DefaultTypeMap.MatchNamesWithUnderscores = true;
SqlMapper.AddTypeHandler(new MySqlDateTimeHandler());

var currentDir = Directory.GetCurrentDirectory();
var baseDir = AppContext.BaseDirectory.TrimEnd('\\', '/');

var contentRoot = Directory.Exists(Path.Combine(currentDir, "Pages"))
    ? currentDir
    : (Directory.Exists(Path.Combine(baseDir, "Pages")) || Directory.Exists(Path.Combine(baseDir, "wwwroot"))
        ? baseDir
        : currentDir);

var webRoot = Directory.Exists(Path.Combine(contentRoot, "wwwroot"))
    ? Path.Combine(contentRoot, "wwwroot")
    : Path.Combine(baseDir, "wwwroot");

var builder = WebApplication.CreateBuilder(new WebApplicationOptions
{
    Args            = args,
    ContentRootPath = contentRoot,
    WebRootPath     = webRoot,
});

builder.Configuration
    .SetBasePath(contentRoot)
    .AddJsonFile("appsettings.json", optional: true, reloadOnChange: true)
    .AddJsonFile($"appsettings.{builder.Environment.EnvironmentName}.json", optional: true, reloadOnChange: true)
    .AddEnvironmentVariables();

var port = Environment.GetEnvironmentVariable("PORT") ?? "5000";
// When hosted by IIS (out-of-process), UseUrls is ignored — IIS manages the port.
// When running standalone, this binds Kestrel to the specified port.
if (string.IsNullOrEmpty(Environment.GetEnvironmentVariable("ASPNETCORE_PORT")))
{
    builder.WebHost.UseUrls($"http://0.0.0.0:{port}");
}

builder.Services.AddRazorPages(options =>
{
    // Disable antiforgery validation globally — the app uses session-based auth
    // (no cookie auth), so cross-site POST is not a risk here. Individual POST
    // handlers that need CSRF protection can add [ValidateAntiForgeryToken] explicitly.
    options.Conventions.ConfigureFilter(new Microsoft.AspNetCore.Mvc.IgnoreAntiforgeryTokenAttribute());
});
builder.Services.AddControllers();
builder.Services.AddMemoryCache();
builder.Services.AddResponseCompression(options =>
{
    options.EnableForHttps = true;
    options.Providers.Add<BrotliCompressionProvider>();
    options.Providers.Add<GzipCompressionProvider>();
});
builder.Services.Configure<BrotliCompressionProviderOptions>(options =>
    options.Level = CompressionLevel.Fastest);
builder.Services.Configure<GzipCompressionProviderOptions>(options =>
    options.Level = CompressionLevel.Fastest);
builder.Services.AddSignalR();
builder.Services.AddSingleton<RealtimeNotificationService>();
builder.Services.AddSingleton<EmailService>();

// ── Data Protection — persist keys to a guaranteed-writable folder ──────────
var keysDir = Path.Combine(
    Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData),
    "YekaCleaningSystem", "keys");
Directory.CreateDirectory(keysDir);

// Ensure logs folder exists for IIS stdout logging
try { Directory.CreateDirectory(Path.Combine(AppContext.BaseDirectory, "logs")); } catch { }

builder.Services.AddDataProtection()
    .PersistKeysToFileSystem(new DirectoryInfo(keysDir))
    .SetApplicationName("YekaCleaningSystem")
    .SetDefaultKeyLifetime(TimeSpan.FromDays(365));
builder.Services.AddHttpContextAccessor();

builder.Services.AddCors(options =>
{
    options.AddPolicy("AllowAll", policy =>
    {
        policy.AllowAnyOrigin()
              .AllowAnyMethod()
              .AllowAnyHeader();
    });
});

// ── Forward headers from IIS reverse proxy ───────────────────────────────
// Required so the app knows it is behind HTTPS even though Kestrel sees HTTP internally.
builder.Services.Configure<ForwardedHeadersOptions>(options =>
{
    options.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
    options.KnownNetworks.Clear();
    options.KnownProxies.Clear();
});

// ── Distributed Session Cache — stored in MySQL so sessions survive IIS recycles ──
// Falls back to in-memory if the DB table can't be created (e.g. local dev without DB).
var sessionCs = builder.Configuration.GetConnectionString("DefaultConnection") ?? "";
var useDbSessions = !string.IsNullOrEmpty(sessionCs);

if (useDbSessions)
{
    // Ensure the session table exists
    try
    {
        using var _sc = new MySqlConnector.MySqlConnection(sessionCs);
        _sc.Open();
        _sc.Execute(@"
            CREATE TABLE IF NOT EXISTS distributed_cache (
                Id           VARCHAR(449)  NOT NULL PRIMARY KEY,
                Value        LONGBLOB      NOT NULL,
                ExpiresAtTime              DATETIME NOT NULL,
                SlidingExpirationInSeconds BIGINT   NULL,
                AbsoluteExpiration         DATETIME NULL,
                INDEX idx_expires (ExpiresAtTime)
            ) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4");
    }
    catch { useDbSessions = false; }
}

if (useDbSessions)
{
    // Use a simple custom MySQL distributed cache
    builder.Services.AddSingleton<Microsoft.Extensions.Caching.Distributed.IDistributedCache>(sp =>
        new YekaCleaningMySqlCache(sessionCs));
}
else
{
    builder.Services.AddDistributedMemoryCache();
}

builder.Services.AddSession(options =>
{
    options.IdleTimeout        = TimeSpan.FromHours(8);  // survives a full work day
    options.Cookie.HttpOnly    = true;
    options.Cookie.IsEssential = true;
    options.Cookie.Name        = ".Yeka.Session";
    // Always send the cookie over HTTPS on production; allow HTTP locally
    options.Cookie.SecurePolicy = builder.Environment.IsDevelopment()
        ? CookieSecurePolicy.None
        : CookieSecurePolicy.Always;
    options.Cookie.SameSite    = SameSiteMode.Lax;
});

var app = builder.Build();

var connectionString = builder.Configuration.GetConnectionString("DefaultConnection");

// ── Must be first — lets the app see the real scheme/IP from IIS proxy ──
app.UseForwardedHeaders();

// DatabaseSeeder removed — no auto-seeding of users or employees on startup.
// All user and employee management is done through the admin dashboard.

// ── Critical column migrations — run unconditionally on every startup ────────
// Each statement is individually try-catched so one failure never crashes the app.
static async Task SafeExec(MySqlConnector.MySqlConnection db, string sql)
{
    try { await db.ExecuteAsync(sql); }
    catch (Exception ex) { Console.Error.WriteLine($"[MIGRATION SKIP] {ex.Message.Split('\n')[0]}"); }
}
if (!string.IsNullOrEmpty(connectionString))
{
    try
    {
        using var _db = new MySqlConnector.MySqlConnection(connectionString);
        await _db.OpenAsync();

        // driver_user_id: links transport_requests to the app users table
        // so the mobile driver API filter works correctly.
        await SafeExec(_db, 
            "ALTER TABLE transport_requests ADD COLUMN IF NOT EXISTS driver_user_id INT NULL DEFAULT NULL");

        // receipt_number: unique identifier for each staff receipt
        await SafeExec(_db, 
            "ALTER TABLE staff_receipts ADD COLUMN IF NOT EXISTS receipt_number VARCHAR(50) NULL DEFAULT NULL");

        await SafeExec(_db, 
            "ALTER TABLE staff_receipts ADD COLUMN IF NOT EXISTS updated_at DATETIME NULL DEFAULT NULL");

        // mahberat_user_id: links each receipt to the WeredaMahberat user who owns
        // the mahberat — required for the WeredaMahberat dashboard receipt queries.
        await SafeExec(_db, 
            "ALTER TABLE staff_receipts ADD COLUMN IF NOT EXISTS mahberat_user_id INT NULL DEFAULT NULL");

        // Add user_id to mahberats so a WeredaMahberat account can own their group.
        await SafeExec(_db, 
            "ALTER TABLE mahberats ADD COLUMN IF NOT EXISTS user_id INT NULL DEFAULT NULL");

        // sub_city_id: link mahberats, outsource companies, private companies to a sub-city
        await SafeExec(_db, 
            "ALTER TABLE mahberats ADD COLUMN IF NOT EXISTS sub_city_id INT NULL DEFAULT NULL");
        await SafeExec(_db, 
            "ALTER TABLE mahberats ADD COLUMN IF NOT EXISTS member_count INT NOT NULL DEFAULT 0");
        await SafeExec(_db, 
            "ALTER TABLE mahberats ADD COLUMN IF NOT EXISTS site_name VARCHAR(255) NULL DEFAULT NULL");
        await SafeExec(_db, 
            "ALTER TABLE mahberats ADD COLUMN IF NOT EXISTS cleaning_penalty_pct DECIMAL(5,2) NOT NULL DEFAULT 0");
        await SafeExec(_db, 
            "ALTER TABLE mahberats ADD COLUMN IF NOT EXISTS remarks VARCHAR(500) NULL DEFAULT NULL");
        await SafeExec(_db, 
            "ALTER TABLE outsource_companies ADD COLUMN IF NOT EXISTS sub_city_id INT NULL DEFAULT NULL");
        await SafeExec(_db, 
            "ALTER TABLE outsource_companies ADD COLUMN IF NOT EXISTS member_count INT NOT NULL DEFAULT 0");
        await SafeExec(_db, 
            "ALTER TABLE outsource_companies ADD COLUMN IF NOT EXISTS site_name VARCHAR(255) NULL DEFAULT NULL");
        await SafeExec(_db, 
            "ALTER TABLE outsource_companies ADD COLUMN IF NOT EXISTS cleaning_penalty_pct DECIMAL(5,2) NOT NULL DEFAULT 0");
        await SafeExec(_db, 
            "ALTER TABLE outsource_companies ADD COLUMN IF NOT EXISTS remarks VARCHAR(500) NULL DEFAULT NULL");
        await SafeExec(_db, 
            "ALTER TABLE weredas ADD COLUMN IF NOT EXISTS member_count INT NOT NULL DEFAULT 0");
        await SafeExec(_db, 
            "ALTER TABLE weredas ADD COLUMN IF NOT EXISTS site_name VARCHAR(255) NULL DEFAULT NULL");
        await SafeExec(_db, 
            "ALTER TABLE weredas ADD COLUMN IF NOT EXISTS cleaning_penalty_pct DECIMAL(5,2) NOT NULL DEFAULT 0");
        await SafeExec(_db, 
            "ALTER TABLE weredas ADD COLUMN IF NOT EXISTS remarks VARCHAR(500) NULL DEFAULT NULL");
        await SafeExec(_db, 
            "ALTER TABLE private_cleaning_companies ADD COLUMN IF NOT EXISTS member_count INT NOT NULL DEFAULT 0");
        await SafeExec(_db, 
            "ALTER TABLE private_cleaning_companies ADD COLUMN IF NOT EXISTS site_name VARCHAR(255) NULL DEFAULT NULL");
        await SafeExec(_db, 
            "ALTER TABLE private_cleaning_companies ADD COLUMN IF NOT EXISTS cleaning_penalty_pct DECIMAL(5,2) NOT NULL DEFAULT 0");
        await SafeExec(_db, 
            "ALTER TABLE private_cleaning_companies ADD COLUMN IF NOT EXISTS remarks VARCHAR(500) NULL DEFAULT NULL");
        await SafeExec(_db, 
            "ALTER TABLE private_cleaning_companies ADD COLUMN IF NOT EXISTS sub_city_id INT NULL DEFAULT NULL");
        // user_id: link outsource company to its login account
        await SafeExec(_db, 
            "ALTER TABLE outsource_companies ADD COLUMN IF NOT EXISTS user_id INT NULL DEFAULT NULL");

        // vehicles: driver_user_id links to app users table (role=driver)
        // vehicles: registration_date for official vehicle registration date
        await SafeExec(_db, 
            "ALTER TABLE vehicles ADD COLUMN IF NOT EXISTS driver_user_id INT NULL DEFAULT NULL");
        await SafeExec(_db, 
            "ALTER TABLE vehicles ADD COLUMN IF NOT EXISTS registration_date DATE NULL DEFAULT NULL");
        // vehicles: mahberat_id links a vehicle to its owning mahberat
        await SafeExec(_db, 
            "ALTER TABLE vehicles ADD COLUMN IF NOT EXISTS mahberat_id INT NULL DEFAULT NULL");

        // receipt_number for outsource and private company receipts
        await SafeExec(_db, 
            "ALTER TABLE outsource_receipts ADD COLUMN IF NOT EXISTS receipt_number VARCHAR(50) NULL DEFAULT NULL");

        // mahberat_user_id: links outsource receipts to the WeredaMahberat user
        await SafeExec(_db, 
            "ALTER TABLE outsource_receipts ADD COLUMN IF NOT EXISTS mahberat_user_id INT NULL DEFAULT NULL");
        await SafeExec(_db, 
            "ALTER TABLE outsource_receipts ADD COLUMN IF NOT EXISTS image_url VARCHAR(500) NULL DEFAULT NULL");
        await SafeExec(_db, 
            "ALTER TABLE outsource_receipts ADD COLUMN IF NOT EXISTS status VARCHAR(50) DEFAULT 'Registered'");
        await SafeExec(_db, 
            "ALTER TABLE outsource_receipts ADD COLUMN IF NOT EXISTS wereda_id INT NULL DEFAULT NULL");
        await SafeExec(_db, 
            "ALTER TABLE outsource_receipts ADD COLUMN IF NOT EXISTS wereda_name VARCHAR(255) NULL DEFAULT NULL");
        await SafeExec(_db, 
            "ALTER TABLE outsource_receipts ADD COLUMN IF NOT EXISTS plate_number VARCHAR(100) NULL DEFAULT NULL");
        await SafeExec(_db, 
            "ALTER TABLE outsource_receipts ADD COLUMN IF NOT EXISTS driver_id INT NULL DEFAULT NULL");
        await SafeExec(_db, 
            "ALTER TABLE outsource_receipts ADD COLUMN IF NOT EXISTS driver_name VARCHAR(255) NULL DEFAULT NULL");
        await SafeExec(_db, 
            "ALTER TABLE outsource_receipts ADD COLUMN IF NOT EXISTS vehicle_id INT NULL DEFAULT NULL");
        await SafeExec(_db, 
            "ALTER TABLE outsource_receipts ADD COLUMN IF NOT EXISTS kilogram DECIMAL(10,2) DEFAULT 0");
        await SafeExec(_db, 
            "ALTER TABLE outsource_receipts ADD COLUMN IF NOT EXISTS price DECIMAL(10,2) DEFAULT 0");
        await SafeExec(_db, 
            "ALTER TABLE outsource_receipts ADD COLUMN IF NOT EXISTS receipt_date DATE NULL DEFAULT NULL");
        await SafeExec(_db, 
            "ALTER TABLE outsource_receipts ADD COLUMN IF NOT EXISTS receipt_time TIME NULL DEFAULT NULL");
        await SafeExec(_db, 
            "ALTER TABLE outsource_receipts ADD COLUMN IF NOT EXISTS company_id INT NULL DEFAULT NULL");
        await SafeExec(_db, 
            "ALTER TABLE outsource_receipts ADD COLUMN IF NOT EXISTS company_name VARCHAR(255) NULL DEFAULT NULL");
        await SafeExec(_db, 
            "ALTER TABLE outsource_receipts ADD COLUMN IF NOT EXISTS notes TEXT DEFAULT NULL");
        await SafeExec(_db,
            "ALTER TABLE outsource_receipts ADD COLUMN transport_request_id INT NULL DEFAULT NULL");
        await SafeExec(_db,
            "ALTER TABLE outsource_receipts ADD COLUMN total_price DECIMAL(10,2) NULL DEFAULT NULL");
        await SafeExec(_db,
            "ALTER TABLE outsource_receipts ADD COLUMN mahberat_approved TINYINT(1) NULL DEFAULT NULL");
        await SafeExec(_db,
            "ALTER TABLE outsource_receipts ADD COLUMN mahberat_approved_by VARCHAR(200) NULL DEFAULT NULL");
        await SafeExec(_db,
            "ALTER TABLE outsource_receipts ADD COLUMN mahberat_approved_at DATETIME NULL DEFAULT NULL");
        await SafeExec(_db,
            "ALTER TABLE outsource_receipts ADD COLUMN mahberat_notes TEXT NULL DEFAULT NULL");
        await SafeExec(_db,
            "ALTER TABLE outsource_receipts ADD COLUMN registered_at DATETIME NULL DEFAULT CURRENT_TIMESTAMP");
        await SafeExec(_db,
            "ALTER TABLE staff_receipts ADD COLUMN transport_request_id INT NULL DEFAULT NULL");

        // transport_requests fields for driver receipt submission
        await SafeExec(_db, 
            "ALTER TABLE transport_requests ADD COLUMN IF NOT EXISTS receipt_number VARCHAR(50) NULL DEFAULT NULL");
        await SafeExec(_db, 
            "ALTER TABLE transport_requests ADD COLUMN IF NOT EXISTS receipt_photo_url VARCHAR(500) NULL DEFAULT NULL");
        await SafeExec(_db, 
            "ALTER TABLE transport_requests ADD COLUMN IF NOT EXISTS receipt_notes TEXT DEFAULT NULL");
        await SafeExec(_db, 
            "ALTER TABLE transport_requests ADD COLUMN IF NOT EXISTS actual_kilogram DECIMAL(10,2) NULL DEFAULT NULL");
        await SafeExec(_db, 
            "ALTER TABLE transport_requests ADD COLUMN IF NOT EXISTS receipt_submitted_at DATETIME NULL DEFAULT NULL");
        await SafeExec(_db, 
            "ALTER TABLE transport_requests ADD COLUMN IF NOT EXISTS pickup_confirmed_at DATETIME NULL DEFAULT NULL");
        await SafeExec(_db, 
            "ALTER TABLE transport_requests ADD COLUMN IF NOT EXISTS pickup_notes TEXT DEFAULT NULL");
        await SafeExec(_db, 
            "ALTER TABLE transport_requests ADD COLUMN IF NOT EXISTS mahberat_pickup_approved_at DATETIME NULL DEFAULT NULL");
        await SafeExec(_db, 
            "ALTER TABLE transport_requests ADD COLUMN IF NOT EXISTS mahberat_pickup_notes TEXT DEFAULT NULL");
        await SafeExec(_db, 
            "ALTER TABLE transport_requests ADD COLUMN IF NOT EXISTS mahberat_verified_at DATETIME NULL DEFAULT NULL");
        await SafeExec(_db, 
            "ALTER TABLE transport_requests ADD COLUMN IF NOT EXISTS mahberat_verification_notes TEXT DEFAULT NULL");
        await SafeExec(_db, 
            "ALTER TABLE transport_requests ADD COLUMN IF NOT EXISTS vehicle_category VARCHAR(50) NULL DEFAULT NULL");

        // mahberat_user_id: links monthly_receipts rows to the WeredaMahberat user who owns them
        await SafeExec(_db, 
            "ALTER TABLE monthly_receipts ADD COLUMN IF NOT EXISTS mahberat_user_id INT NULL DEFAULT NULL");

        // Backfill monthly_receipts.mahberat_user_id from transport_requests where receipt_number matches
        await SafeExec(_db, @"
            UPDATE monthly_receipts mr
            INNER JOIN transport_requests tr ON tr.request_number = mr.receipt_number
            SET mr.mahberat_user_id = tr.mahberat_user_id
            WHERE mr.mahberat_user_id IS NULL
              AND tr.mahberat_user_id IS NOT NULL");

        // Backfill from staff_receipts where receipt_number matches
        await SafeExec(_db, @"
            UPDATE monthly_receipts mr
            INNER JOIN staff_receipts sr ON sr.receipt_number = mr.receipt_number
            SET mr.mahberat_user_id = sr.mahberat_user_id
            WHERE mr.mahberat_user_id IS NULL
              AND sr.mahberat_user_id IS NOT NULL");

        await SafeExec(_db, 
            "ALTER TABLE staff_receipts ADD COLUMN IF NOT EXISTS approved_by VARCHAR(200) NULL DEFAULT NULL");
        await SafeExec(_db, 
            "ALTER TABLE staff_receipts ADD COLUMN IF NOT EXISTS approved_at DATETIME NULL DEFAULT NULL");

        await SafeExec(_db, 
            "ALTER TABLE outsource_receipts ADD COLUMN IF NOT EXISTS approved_by VARCHAR(200) NULL DEFAULT NULL");
        await SafeExec(_db, 
            "ALTER TABLE outsource_receipts ADD COLUMN IF NOT EXISTS approved_at DATETIME NULL DEFAULT NULL");
        await SafeExec(_db, 
            "ALTER TABLE outsource_receipts ADD COLUMN IF NOT EXISTS updated_at DATETIME NULL DEFAULT NULL");

        await SafeExec(_db, 
            "ALTER TABLE private_company_receipts ADD COLUMN IF NOT EXISTS receipt_number VARCHAR(50) NULL DEFAULT NULL");

        await SafeExec(_db, 
            "ALTER TABLE private_company_receipts ADD COLUMN IF NOT EXISTS image_url VARCHAR(500) NULL DEFAULT NULL");

        await SafeExec(_db, 
            "ALTER TABLE private_company_receipts ADD COLUMN IF NOT EXISTS approved_by VARCHAR(200) NULL DEFAULT NULL");

        await SafeExec(_db, 
            "ALTER TABLE private_company_receipts ADD COLUMN IF NOT EXISTS approved_at DATETIME NULL DEFAULT NULL");

        await SafeExec(_db, 
            "ALTER TABLE private_company_receipts ADD COLUMN IF NOT EXISTS updated_at DATETIME NULL DEFAULT NULL");

        await SafeExec(_db, 
            "ALTER TABLE private_company_receipts ADD COLUMN IF NOT EXISTS rejected_by VARCHAR(200) NULL DEFAULT NULL");

        await SafeExec(_db, 
            "ALTER TABLE private_company_receipts ADD COLUMN IF NOT EXISTS rejected_at DATETIME NULL DEFAULT NULL");

        await SafeExec(_db, 
            "ALTER TABLE transport_requests ADD COLUMN IF NOT EXISTS paid_at DATETIME NULL DEFAULT NULL");
        await SafeExec(_db, 
            "ALTER TABLE transport_requests ADD COLUMN IF NOT EXISTS updated_at DATETIME NULL DEFAULT NULL");

        // Backfill any existing assigned rows where driver_user_id is still NULL
        await SafeExec(_db, @"
            UPDATE transport_requests tr
            INNER JOIN users u ON u.name = tr.driver_name
                               AND u.role = 'driver'
                               AND u.is_active = TRUE
            SET tr.driver_user_id = u.id
            WHERE tr.driver_name IS NOT NULL
              AND tr.driver_name != ''
              AND tr.driver_user_id IS NULL");

        // ── posts: section column for homepage targeting ────────────────────
        await SafeExec(_db, 
            "ALTER TABLE posts ADD COLUMN IF NOT EXISTS section VARCHAR(50) NOT NULL DEFAULT 'News'");

        // ── hero_slides: homepage image slider ───────────────────────────────
        await SafeExec(_db, @"
            CREATE TABLE IF NOT EXISTS hero_slides (
                id            INT AUTO_INCREMENT PRIMARY KEY,
                title         VARCHAR(200) DEFAULT '',
                subtitle      VARCHAR(200) DEFAULT '',
                description   TEXT         DEFAULT '',
                image_url     VARCHAR(500) NOT NULL DEFAULT '',
                button_text   VARCHAR(100) NOT NULL DEFAULT 'Learn More',
                button_url    VARCHAR(500) NOT NULL DEFAULT '#services',
                display_order INT          NOT NULL DEFAULT 0,
                is_active     TINYINT      NOT NULL DEFAULT 1,
                created_at    DATETIME     DEFAULT NOW(),
                updated_at    DATETIME     DEFAULT NOW() ON UPDATE NOW()
            ) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4");

        // ── hero_slides: allow NULL/empty title + add media_type column ─────────
        await SafeExec(_db, 
            "ALTER TABLE hero_slides MODIFY COLUMN title VARCHAR(200) DEFAULT ''");
        await SafeExec(_db, 
            "ALTER TABLE hero_slides MODIFY COLUMN subtitle VARCHAR(200) DEFAULT ''");
        await SafeExec(_db, 
            "ALTER TABLE hero_slides ADD COLUMN IF NOT EXISTS media_type VARCHAR(20) NOT NULL DEFAULT 'image'");

        // Seed sample cleaning hero slides (photos + video) if hero_slides is empty
        try
        {
            var slideCount = await _db.ExecuteScalarAsync<int>("SELECT COUNT(*) FROM hero_slides");
            if (slideCount == 0)
            {
                await _db.ExecuteAsync(@"
                    INSERT INTO hero_slides
                        (title, subtitle, description, image_url, media_type, button_text, button_url, display_order, is_active)
                    VALUES
                        ('Keeping Clean & Healthy', 'Cleaning Services', 'Urban sanitation and waste collection across all weredas.', 'https://images.unsplash.com/photo-1558618666-fcd25c85cd64?w=900&q=75', 'image', 'Our Services', '#services', 1, 1),
                        ('Organized Wereda Collection', 'Waste Collection', 'Scheduled pickups by Mahberat, Outsource, and Private fleets.', 'https://images.unsplash.com/photo-1581578731548-c64695cc6952?w=900&q=75', 'image', 'Learn More', '#about', 2, 1),
                        ('Real-Time Fleet Dispatch', 'Transport & Logistics', 'Live trip tracking and verified KG receipts.', 'https://images.unsplash.com/photo-1600585154340-be6161a56a0c?w=900&q=75', 'image', 'Staff Portal', '/Login', 3, 1),
                        ('Cleaner Streets, Smarter City', 'Sanitation Video', 'Watch our teams keep communities clean every day.', 'https://commondatastorage.googleapis.com/gtv-videos-bucket/sample/ForBiggerEscapes.mp4', 'video', 'Gallery', '#gallery', 4, 1)");
            }
        }
        catch { }

        // ── Fix corrupted mobile-submitted receipts where total was stored as price ──
        // When price > 100 and registered_by = 'MobileApp', the total was mis-stored as price.
        // Correct: price = total / kilogram  (recalculate from system price_per_kg as fallback)
        await SafeExec(_db, @"
            UPDATE staff_receipts sr
            CROSS JOIN (
                SELECT COALESCE(
                    CAST((SELECT setting_value FROM system_settings
                          WHERE setting_key = 'price_per_kg' LIMIT 1) AS DECIMAL(10,4)),
                    1.40) AS ppkg
            ) cfg
            SET sr.price = cfg.ppkg
            WHERE sr.registered_by = 'MobileApp'
              AND sr.price > 100
              AND sr.kilogram > 0");

        await SafeExec(_db, @"
            UPDATE outsource_receipts sr
            CROSS JOIN (
                SELECT COALESCE(
                    CAST((SELECT setting_value FROM system_settings
                          WHERE setting_key = 'price_per_kg' LIMIT 1) AS DECIMAL(10,4)),
                    1.40) AS ppkg
            ) cfg
            SET sr.price = cfg.ppkg
            WHERE sr.registered_by = 'MobileApp'
              AND sr.price > 100
              AND sr.kilogram > 0");
        // Old values: Blog, Notice, Announcement, Training, Policy → News
        // Keep: News, Services, Gallery, About, Contact as-is
        await SafeExec(_db, @"
            UPDATE posts
            SET category = 'News',
                section  = 'News'
            WHERE category NOT IN ('News','Services','Gallery','About','Contact')
              AND category IS NOT NULL");

        // Sync section = category for all posts with new-style categories
        await SafeExec(_db, @"
            UPDATE posts
            SET section = category
            WHERE category IN ('News','Services','Gallery','About','Contact')
              AND section != category");

        // ── is_default_password: forces new users to change their password ──        // 0 = no change needed,  1 = must change on next login
        await SafeExec(_db, 
            "ALTER TABLE users ADD COLUMN IF NOT EXISTS is_default_password TINYINT NOT NULL DEFAULT 0");

        // Mark any account whose current password is one of the known defaults
        await SafeExec(_db, @"
            UPDATE users
            SET is_default_password = 1
            WHERE password IN ('123456',
                               'Yeka@1234','Yeka@123','admin123','hr123',
                               'manager123','staff123','driver123',
                               'dispatch123','outsource123','private123',
                               'citymanager123','agency123')
              AND is_default_password = 0");

        // ── City-wide scaling: sub_cities table ──────────────────────────────
        // Holds all 10 Addis Ababa sub-cities. City Manager and Agency roles
        // are scoped city-wide (sub_city_id = NULL). All other roles belong to
        // a single sub-city identified by sub_city_id.
        await SafeExec(_db, @"
            CREATE TABLE IF NOT EXISTS sub_cities (
                id          INT AUTO_INCREMENT PRIMARY KEY,
                name        VARCHAR(150) NOT NULL UNIQUE,
                name_am     VARCHAR(150) DEFAULT '',
                code        VARCHAR(20)  NOT NULL UNIQUE,
                is_active   TINYINT      NOT NULL DEFAULT 1,
                created_at  DATETIME     DEFAULT NOW(),
                updated_at  DATETIME     DEFAULT NOW() ON UPDATE NOW()
            )");

        // Sub-city seeding removed — managed via admin dashboard.

        // ── Add sub_city_id to users (NULL = city-wide role) ────────────────
        await SafeExec(_db, 
            "ALTER TABLE users ADD COLUMN IF NOT EXISTS sub_city_id INT NULL DEFAULT NULL");

        // Backfill: existing Yeka-scoped accounts → Yeka sub_city_id
        await SafeExec(_db, @"
            UPDATE users u
            INNER JOIN sub_cities sc ON sc.code = 'YE'
            SET u.sub_city_id = sc.id
            WHERE (u.sub_city_id IS NULL OR u.sub_city_id = 0)
              AND (u.email LIKE '%@yeka.et' OR u.email LIKE '%@yeka' OR u.name LIKE '%Yeka%'
                   OR u.role NOT IN ('citymanager','agency','agency_manager','agency_hr','agency_staff',
                                     'agency_dispatcher','agency_finance','agency_driver',
                                     'devadmin','cityhr','citystaff'))
              AND u.email NOT IN ('cityadmin@addisababa.et','admin@yeka','devadmin');");

        // ── Driver → company / mahberat linking columns ──────────────────────
        // outsource_company_id links outsource_driver to their outsource company
        await SafeExec(_db, 
            "ALTER TABLE users ADD COLUMN IF NOT EXISTS outsource_company_id INT NULL DEFAULT NULL");
        // private_company_id links private_driver to their private cleaning company
        await SafeExec(_db, 
            "ALTER TABLE users ADD COLUMN IF NOT EXISTS private_company_id INT NULL DEFAULT NULL");
        // mahberat_id links a regular driver to their mahberat
        await SafeExec(_db, 
            "ALTER TABLE users ADD COLUMN IF NOT EXISTS mahberat_id INT NULL DEFAULT NULL");

        // username: separate login username field (login accepts email OR username)
        await SafeExec(_db,
            "ALTER TABLE users ADD COLUMN IF NOT EXISTS username VARCHAR(100) NULL DEFAULT NULL");
        // Backfill: copy email into username for existing users
        await SafeExec(_db,
            "UPDATE users SET username = email WHERE username IS NULL OR username = ''");

        // ── is_mobile: manually grant/revoke mobile app access per user ──────
        await SafeExec(_db, 
            "ALTER TABLE users ADD COLUMN IF NOT EXISTS is_mobile BOOLEAN NOT NULL DEFAULT FALSE");
        // Auto-enable mobile for roles that naturally use the app
        await SafeExec(_db, 
            @"UPDATE users SET is_mobile = TRUE
              WHERE (is_mobile = FALSE OR is_mobile IS NULL)
                AND LOWER(TRIM(role)) IN (
                    'driver','outsource','outsource_company','outsource company','outsourcecompanyrep',
                    'outsource_driver','outsource driver','outsourcedriver',
                    'privatecompanyrep','private_company_rep','private company rep','private_company','private company',
                    'private_driver','private driver','privatedriver',
                    'manager','mahberat_driver','weredamahberat','wereda_mahberat','wereda mahberat',
                    'agency_driver','agency driver','agencydriver','agency_manager','agency manager'
                )");

        // ── request_category on transport_requests ───────────────────────────
        // Values: 'Mahberat' | 'Outsource' | 'Private' — set on request creation
        await SafeExec(_db, 
            "ALTER TABLE transport_requests ADD COLUMN IF NOT EXISTS request_category VARCHAR(20) NOT NULL DEFAULT 'Mahberat'");

        // ── Add sub_city_id to transport_requests ────────────────────────────
        await SafeExec(_db, 
            "ALTER TABLE transport_requests ADD COLUMN IF NOT EXISTS sub_city_id INT NULL DEFAULT NULL");

        // Backfill existing transport requests to Yeka
        await SafeExec(_db, @"
            UPDATE transport_requests tr
            INNER JOIN sub_cities sc ON sc.code = 'YE'
            SET tr.sub_city_id = sc.id
            WHERE tr.sub_city_id IS NULL");

        // ── employees: sub_city_id column & sync from subcity text ──────────
        await SafeExec(_db, 
            "ALTER TABLE employees ADD COLUMN IF NOT EXISTS sub_city_id INT NULL DEFAULT NULL");

        await SafeExec(_db, @"
            UPDATE employees e 
            JOIN sub_cities sc ON LOWER(TRIM(e.subcity)) = LOWER(TRIM(sc.name))
            SET e.sub_city_id = sc.id
            WHERE e.sub_city_id IS NULL OR e.sub_city_id = 0");

        // ── Add sub_city_id + agency payment columns to transport_requests ───
        // agency_paid_at / agency_transaction_number track the new step 10
        await SafeExec(_db, 
            "ALTER TABLE transport_requests ADD COLUMN IF NOT EXISTS agency_paid_at DATETIME NULL DEFAULT NULL");
        await SafeExec(_db, 
            "ALTER TABLE transport_requests ADD COLUMN IF NOT EXISTS agency_transaction_number VARCHAR(100) DEFAULT ''");
        await SafeExec(_db, 
            "ALTER TABLE transport_requests ADD COLUMN IF NOT EXISTS agency_staff_id INT NULL DEFAULT NULL");
        await SafeExec(_db, 
            "ALTER TABLE transport_requests ADD COLUMN IF NOT EXISTS agency_staff_name VARCHAR(255) DEFAULT ''");
        await SafeExec(_db, 
            "ALTER TABLE transport_requests ADD COLUMN IF NOT EXISTS agency_notes TEXT DEFAULT ''");
        await SafeExec(_db, 
            "ALTER TABLE transport_requests ADD COLUMN IF NOT EXISTS closed_at DATETIME NULL DEFAULT NULL");

        // ── Add sub_city_id + final-payment column to staff_receipts ─────────
        await SafeExec(_db, 
            "ALTER TABLE staff_receipts ADD COLUMN IF NOT EXISTS sub_city_id INT NULL DEFAULT NULL");
        await SafeExec(_db, 
            "ALTER TABLE staff_receipts ADD COLUMN IF NOT EXISTS agency_paid_at DATETIME NULL DEFAULT NULL");
        await SafeExec(_db, 
            "ALTER TABLE staff_receipts ADD COLUMN IF NOT EXISTS agency_notes TEXT DEFAULT ''");

        await SafeExec(_db, 
            "ALTER TABLE staff_receipts ADD COLUMN IF NOT EXISTS receipt_type VARCHAR(20) NOT NULL DEFAULT 'Mahberat'");

        // Backfill existing staff receipts to Yeka
        await SafeExec(_db, @"
            UPDATE staff_receipts sr
            INNER JOIN sub_cities sc ON sc.code = 'YE'
            SET sr.sub_city_id = sc.id
            WHERE sr.sub_city_id IS NULL");

        // ── employee_shifts: add columns that may be missing from older DBs ───
        // exempt_sign_in: when true, the shift does not require sign-in tracking
        await SafeExec(_db, 
            "ALTER TABLE employee_shifts ADD COLUMN IF NOT EXISTS exempt_sign_in TINYINT NOT NULL DEFAULT 0");
        // is_default: marks the system default shift
        await SafeExec(_db, 
            "ALTER TABLE employee_shifts ADD COLUMN IF NOT EXISTS is_default TINYINT NOT NULL DEFAULT 0");
        // description: optional free-text notes for the shift
        await SafeExec(_db, 
            "ALTER TABLE employee_shifts ADD COLUMN IF NOT EXISTS description TEXT DEFAULT ''");
        // color: UI chip colour class
        await SafeExec(_db, 
            "ALTER TABLE employee_shifts ADD COLUMN IF NOT EXISTS color VARCHAR(50) DEFAULT 'bg-amber-400'");

        // Devadmin auto-seeding removed — user accounts managed via admin dashboard.

        // ── site_settings: key-value store for website & system configuration ─
        await SafeExec(_db, @"
            CREATE TABLE IF NOT EXISTS site_settings (
                id          INT AUTO_INCREMENT PRIMARY KEY,
                setting_key VARCHAR(100) NOT NULL UNIQUE,
                value       TEXT         NOT NULL DEFAULT '',
                label       VARCHAR(200) NOT NULL DEFAULT '',
                description TEXT         DEFAULT '',
                category    VARCHAR(50)  NOT NULL DEFAULT 'general',
                updated_by  VARCHAR(100) DEFAULT '',
                updated_at  DATETIME     DEFAULT NOW() ON UPDATE NOW()
            )");

        // Site settings seeding removed — managed via admin dashboard.

        // Weredas, Mahberats, Outsource Companies, Private Companies, Vehicles seeding removed — managed via admin dashboard.

        // -- Seed: price_per_kg removed — managed via admin dashboard.

        // ── Performance indexes for high-traffic queries ──────────────────────
        await SafeExec(_db, "CREATE INDEX idx_tn_user_read_created ON transport_notifications (recipient_user_id, is_read, created_at)");
        await SafeExec(_db, "CREATE INDEX idx_tr_status_created ON transport_requests (status, created_at)");
        await SafeExec(_db, "CREATE INDEX idx_tr_subcity_created ON transport_requests (sub_city_id, created_at)");
        await SafeExec(_db, "CREATE INDEX idx_tr_driver_status ON transport_requests (driver_user_id, status)");
        await SafeExec(_db, "CREATE INDEX idx_sr_status_mahberat ON staff_receipts (status, mahberat_approved)");
        await SafeExec(_db, "CREATE INDEX idx_or_status ON outsource_receipts (status)");
        await SafeExec(_db, "CREATE INDEX idx_pcr_status ON private_company_receipts (status)");
        await SafeExec(_db, "CREATE INDEX idx_posts_pub_sort ON posts (status, is_pinned, created_at)");
    }
    catch (Exception ex)
    {
        // Log to stdout so IIS can capture it in stdoutLogFile
        Console.Error.WriteLine($"[STARTUP MIGRATION WARNING] {ex.GetType().Name}: {ex.Message}");
        try
        {
            var migLogger = app.Services.GetRequiredService<ILogger<Program>>();
            migLogger.LogWarning(ex, "Startup migration warning (non-fatal)");
        }
        catch { }
        // NON-FATAL — app continues even if migrations fail
    }
}

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Error");
    app.UseHsts();
}

app.UseResponseCompression();

var staticFileOptions = new StaticFileOptions
{
    OnPrepareResponse = ctx =>
    {
        ctx.Context.Response.Headers["Access-Control-Allow-Origin"] = "*";
        ctx.Context.Response.Headers["Access-Control-Allow-Methods"] = "GET, HEAD, OPTIONS";
        ctx.Context.Response.Headers["Access-Control-Allow-Headers"] = "*";
        ctx.Context.Response.Headers["Cross-Origin-Resource-Policy"] = "cross-origin";

        var reqPath = ctx.Context.Request.Path.Value ?? "";
        if (reqPath.StartsWith("/lib/", StringComparison.OrdinalIgnoreCase) ||
            reqPath.StartsWith("/images/", StringComparison.OrdinalIgnoreCase) ||
            reqPath.StartsWith("/uploads/", StringComparison.OrdinalIgnoreCase))
        {
            ctx.Context.Response.Headers["Cache-Control"] = "public, max-age=604800";
        }
        else if (reqPath.EndsWith(".css", StringComparison.OrdinalIgnoreCase) ||
                 reqPath.EndsWith(".js", StringComparison.OrdinalIgnoreCase))
        {
            ctx.Context.Response.Headers["Cache-Control"] = "public, max-age=86400";
        }
    }
};
app.UseStaticFiles(staticFileOptions);
var fallbackUploadsDir = Path.Combine(currentDir, "wwwroot", "uploads");
var activeUploadsDir = Path.Combine(webRoot, "uploads");
if (!string.Equals(Path.GetFullPath(fallbackUploadsDir), Path.GetFullPath(activeUploadsDir), StringComparison.OrdinalIgnoreCase)
    && Directory.Exists(fallbackUploadsDir))
{
    app.UseStaticFiles(new StaticFileOptions
    {
        FileProvider = new Microsoft.Extensions.FileProviders.PhysicalFileProvider(fallbackUploadsDir),
        RequestPath = "/uploads",
        OnPrepareResponse = staticFileOptions.OnPrepareResponse
    });
}
app.UseRouting();
app.UseCors("AllowAll");
app.UseSession();

app.MapGet("/Dashboard/Staff", (HttpContext context) =>
{
    context.Response.Redirect("/Dashboard/Staff/Index");
    return Results.Empty;
});

// City-wide role shortcuts
app.MapGet("/Dashboard/CityManager", (HttpContext context) =>
{
    context.Response.Redirect("/Dashboard/CityManager/Index");
    return Results.Empty;
});
app.MapGet("/Dashboard/Agency", (HttpContext context) =>
{
    context.Response.Redirect("/Dashboard/Agency/Index");
    return Results.Empty;
});
app.MapGet("/Dashboard/DevAdmin", (HttpContext context) =>
{
    context.Response.Redirect("/Dashboard/DevAdmin/Index");
    return Results.Empty;
});

app.MapGet("/Dashboard/PrivateCompany", (HttpContext context) =>
{
    context.Response.Redirect("/Dashboard/PrivateCompany/Index");
    return Results.Empty;
});

app.MapGet("/Dashboard/OutsourceCompany", (HttpContext context) =>
{
    context.Response.Redirect("/Dashboard/OutsourceCompany/Index");
    return Results.Empty;
});

app.MapRazorPages();
app.MapControllers();
app.MapHub<NotificationHub>("/hubs/notifications");

app.MapGet("/fix-prices", async (IConfiguration config) =>
{
    var cs = config.GetConnectionString("DefaultConnection") ?? "";
    using var db = new MySqlConnector.MySqlConnection(cs);
    await db.OpenAsync();
    var results = new System.Text.StringBuilder();
    results.AppendLine("Fixing corrupted mobile receipt prices...\n");
    try
    {
        // Get price per kg first
        var ppkg = await db.ExecuteScalarAsync<decimal?>(
            "SELECT CAST(setting_value AS DECIMAL(10,4)) FROM system_settings WHERE setting_key IN ('DefaultPricePerKg', 'price_per_kg') LIMIT 1") ?? 1.40m;
        results.AppendLine($"System default price per kg: {ppkg}");

        // Show corrupted rows
        var bad = await db.QueryAsync<dynamic>(
            "SELECT id, registered_by, kilogram, price FROM staff_receipts WHERE price > 100 LIMIT 20");
        var badList = bad.ToList();
        results.AppendLine($"Corrupted staff_receipts rows: {badList.Count}");
        foreach (var r in badList)
            results.AppendLine($"  id={r.id} registered_by={r.registered_by} kg={r.kilogram} price={r.price} -> new_price={(r.kilogram > 0 ? Math.Round((decimal)r.price / (decimal)r.kilogram, 4) : ppkg)}");

        // Fix: price was storing total amount, so price / kilogram restores the actual unit price per kg
        var fixedStaff = await db.ExecuteAsync(
            "UPDATE staff_receipts SET total_price=price, price=ROUND(price / kilogram, 4) WHERE price>100 AND kilogram>0");
        results.AppendLine($"staff_receipts fixed: {fixedStaff} row(s)");

        var fixedOut = await db.ExecuteAsync(
            "UPDATE outsource_receipts SET price=ROUND(price / kilogram, 4) WHERE price>100 AND kilogram>0");
        results.AppendLine($"outsource_receipts fixed: {fixedOut} row(s)");

        results.AppendLine("\nDone.");
    }
    catch (Exception ex)
    {
        results.AppendLine($"ERROR: {ex.Message}");
    }
    return Results.Text(results.ToString());
});

// ── One-shot migration endpoint ──────────────────────────────────────────────
// Visit http://localhost:5000/run-migrations once to fix any missing columns.
// Safe to call multiple times — all statements are guarded.
app.MapGet("/run-migrations", async (IConfiguration config) =>
{
    var cs = config.GetConnectionString("DefaultConnection") ?? "";
    using var db = new MySqlConnector.MySqlConnection(cs);
    await db.OpenAsync();

    var results = new System.Text.StringBuilder();
    results.AppendLine("Running migrations...\n");

    var migrations = new[]
    {
        ("employee_leaves", "approved_by",
         "ALTER TABLE employee_leaves ADD COLUMN approved_by INT NULL"),
        ("employee_leaves", "approved_at",
         "ALTER TABLE employee_leaves ADD COLUMN approved_at DATETIME NULL"),
        ("transport_requests", "driver_user_id",
         "ALTER TABLE transport_requests ADD COLUMN driver_user_id INT NULL DEFAULT NULL COMMENT 'App user id (users.id) of the assigned driver — used by the mobile API to filter per-driver requests'"),
    };

    foreach (var (tbl, col, sql) in migrations)
    {
        var exists  = await db.ExecuteScalarAsync<int>(
            @"SELECT COUNT(*) FROM INFORMATION_SCHEMA.COLUMNS
              WHERE TABLE_SCHEMA = DATABASE() AND TABLE_NAME=@t AND COLUMN_NAME=@c",
            new { t = tbl, c = col });

        if (exists > 0)
        {
            results.AppendLine($"✓  {tbl}.{col} — already exists, skipped.");
            continue;
        }

        try
        {
            await db.ExecuteAsync(sql);
            results.AppendLine($"✓  {tbl}.{col} — added successfully.");
        }
        catch (Exception ex)
        {
            results.AppendLine($"✗  {tbl}.{col} — ERROR: {ex.Message}");
        }
    }

    results.AppendLine("\nBackfilling driver_user_id for existing assigned requests...");
    try
    {
        // For any transport_requests that already have a driver_name but no driver_user_id,
        // look up the matching app user and fill it in.
        var backfilled = await db.ExecuteAsync(@"
            UPDATE transport_requests tr
            INNER JOIN users u ON u.name = tr.driver_name
                               AND u.role = 'driver'
                               AND u.is_active = TRUE
            SET tr.driver_user_id = u.id
            WHERE tr.driver_name IS NOT NULL
              AND tr.driver_name != ''
              AND tr.driver_user_id IS NULL");
        results.AppendLine($"✓  Backfilled driver_user_id for {backfilled} existing request(s).");
    }
    catch (Exception ex)
    {
        results.AppendLine($"✗  Backfill skipped — column may not exist yet: {ex.Message}");
    }

    results.AppendLine("\nDone. You can now use the Leave Management pages.");
    return Results.Text(results.ToString());
});

app.Run();

public class MySqlDateTimeHandler : SqlMapper.TypeHandler<DateTime>
{
    public override void SetValue(System.Data.IDbDataParameter parameter, DateTime value)
    {
        parameter.Value = value;
    }

    public override DateTime Parse(object value)
    {
        if (value is DateTime dt) return dt;
        if (value is MySqlConnector.MySqlDateTime mdt) return mdt.IsValidDateTime ? mdt.GetDateTime() : DateTime.MinValue;
        if (value != null && DateTime.TryParse(value.ToString(), out var parsed)) return parsed;
        return DateTime.MinValue;
    }
}

