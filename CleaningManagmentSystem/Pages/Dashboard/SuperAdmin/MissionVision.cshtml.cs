using Microsoft.AspNetCore.Mvc;
using MySqlConnector;
using Dapper;

namespace CleaningManagmentSystem.Pages.Dashboard.SuperAdmin
{
    public class MissionVisionModel : SuperAdminPageBase
    {
        private readonly string _cs;

        [BindProperty] public int        Id           { get; set; }
        [BindProperty] public string     Type         { get; set; } = "Mission";
        [BindProperty] public string     Title        { get; set; } = "";
        [BindProperty] public string?    Subtitle     { get; set; } = "";
        [BindProperty] public string     Description  { get; set; } = "";
        [BindProperty] public string?    IconClass    { get; set; } = "bi-bullseye";
        [BindProperty] public string?    BadgeColor   { get; set; } = "#2E86AB";
        [BindProperty] public string?    ImageUrl     { get; set; } = "";
        [BindProperty] public int        DisplayOrder { get; set; } = 0;
        [BindProperty] public bool       IsActive     { get; set; } = true;
        [BindProperty] public IFormFile? ImageFile    { get; set; }

        public List<MissionVisionItem> Items        { get; set; } = new();
        public string                  SuccessMessage { get; set; } = "";
        public string                  ErrorMessage   { get; set; } = "";

        public class MissionVisionItem
        {
            public int       Id           { get; set; }
            public string    Type         { get; set; } = "Mission";
            public string    Title        { get; set; } = "";
            public string?   Subtitle     { get; set; } = "";
            public string    Description  { get; set; } = "";
            public string?   IconClass    { get; set; } = "bi-bullseye";
            public string?   BadgeColor   { get; set; } = "#2E86AB";
            public string?   ImageUrl     { get; set; } = "";
            public int       DisplayOrder { get; set; }
            public bool      IsActive     { get; set; }
            public DateTime? CreatedAt    { get; set; }
            public DateTime? UpdatedAt    { get; set; }
        }

        public MissionVisionModel(IConfiguration cfg)
            => _cs = cfg.GetConnectionString("DefaultConnection") ?? "";

        public async Task<IActionResult> OnGetAsync()
        {
            var guard = RequireAdminAccess(); if (guard != null) return guard;
            await EnsureTableAndSeedAsync();
            await LoadItemsAsync();
            return Page();
        }

        public async Task<IActionResult> OnPostAsync()
        {
            var guard = RequireAdminAccess(); if (guard != null) return guard;
            await EnsureTableAndSeedAsync();

            var action = Request.Form["action"].ToString();

            try
            {
                using var db = new MySqlConnection(_cs);
                await db.OpenAsync();

                switch (action)
                {
                    case "create":
                    {
                        if (string.IsNullOrWhiteSpace(Title) || string.IsNullOrWhiteSpace(Description))
                        {
                            ErrorMessage = "Title and Description are required.";
                            break;
                        }

                        var (uploadedUrl, uploadErr) = await ProcessImageUploadAsync();
                        if (!string.IsNullOrEmpty(uploadErr))
                        {
                            ErrorMessage = uploadErr;
                            break;
                        }

                        var finalImg = !string.IsNullOrEmpty(uploadedUrl)
                            ? uploadedUrl
                            : (!string.IsNullOrWhiteSpace(ImageUrl) ? ImageUrl.Trim() : "");

                        await db.ExecuteAsync(@"
                            INSERT INTO mission_vision
                              (type, title, subtitle, description, icon_class, badge_color, image_url, display_order, is_active)
                            VALUES
                              (@Type, @Title, @Subtitle, @Description, @IconClass, @BadgeColor, @ImageUrl, @DisplayOrder, @IsActive)",
                            new {
                                Type         = string.IsNullOrWhiteSpace(Type) ? "Mission" : Type.Trim(),
                                Title        = Title.Trim(),
                                Subtitle     = (Subtitle ?? "").Trim(),
                                Description  = Description.Trim(),
                                IconClass    = string.IsNullOrWhiteSpace(IconClass) ? "bi-bullseye" : IconClass.Trim(),
                                BadgeColor   = string.IsNullOrWhiteSpace(BadgeColor) ? "#2E86AB" : BadgeColor.Trim(),
                                ImageUrl     = finalImg,
                                DisplayOrder,
                                IsActive     = IsActive ? 1 : 0
                            });

                        SuccessMessage = $"New {Type} item posted successfully.";
                        break;
                    }

                    case "update":
                    {
                        if (Id <= 0)
                        {
                            ErrorMessage = "Invalid item ID.";
                            break;
                        }

                        if (string.IsNullOrWhiteSpace(Title) || string.IsNullOrWhiteSpace(Description))
                        {
                            ErrorMessage = "Title and Description are required.";
                            break;
                        }

                        var (uploadedUrl, uploadErr) = await ProcessImageUploadAsync();
                        if (!string.IsNullOrEmpty(uploadErr))
                        {
                            ErrorMessage = uploadErr;
                            break;
                        }

                        var finalImg = !string.IsNullOrEmpty(uploadedUrl)
                            ? uploadedUrl
                            : (!string.IsNullOrWhiteSpace(ImageUrl) ? ImageUrl.Trim() : "");

                        await db.ExecuteAsync(@"
                            UPDATE mission_vision
                            SET type = @Type,
                                title = @Title,
                                subtitle = @Subtitle,
                                description = @Description,
                                icon_class = @IconClass,
                                badge_color = @BadgeColor,
                                image_url = @ImageUrl,
                                display_order = @DisplayOrder,
                                is_active = @IsActive
                            WHERE id = @Id",
                            new {
                                Id,
                                Type         = string.IsNullOrWhiteSpace(Type) ? "Mission" : Type.Trim(),
                                Title        = Title.Trim(),
                                Subtitle     = (Subtitle ?? "").Trim(),
                                Description  = Description.Trim(),
                                IconClass    = string.IsNullOrWhiteSpace(IconClass) ? "bi-bullseye" : IconClass.Trim(),
                                BadgeColor   = string.IsNullOrWhiteSpace(BadgeColor) ? "#2E86AB" : BadgeColor.Trim(),
                                ImageUrl     = finalImg,
                                DisplayOrder,
                                IsActive     = IsActive ? 1 : 0
                            });

                        SuccessMessage = "Mission & Vision item updated successfully.";
                        break;
                    }

                    case "toggle_active":
                    {
                        var cur = await db.QueryFirstOrDefaultAsync<MissionVisionItem>(
                            "SELECT * FROM mission_vision WHERE id = @Id", new { Id });
                        if (cur != null)
                        {
                            int newStatus = cur.IsActive ? 0 : 1;
                            await db.ExecuteAsync("UPDATE mission_vision SET is_active = @S WHERE id = @Id", new { S = newStatus, Id });
                            SuccessMessage = $"Item #{Id} is now {(newStatus == 1 ? "Active" : "Hidden")}.";
                        }
                        break;
                    }

                    case "delete":
                    {
                        await db.ExecuteAsync("DELETE FROM mission_vision WHERE id = @Id", new { Id });
                        SuccessMessage = "Item deleted successfully.";
                        break;
                    }

                    case "order_up":
                    {
                        var cur = await db.QueryFirstOrDefaultAsync<MissionVisionItem>(
                            "SELECT * FROM mission_vision WHERE id = @Id", new { Id });
                        if (cur != null)
                        {
                            var prev = await db.QueryFirstOrDefaultAsync<MissionVisionItem>(
                                "SELECT * FROM mission_vision WHERE display_order < @O ORDER BY display_order DESC LIMIT 1",
                                new { O = cur.DisplayOrder });
                            if (prev != null)
                            {
                                await db.ExecuteAsync("UPDATE mission_vision SET display_order = @O WHERE id = @I", new { O = prev.DisplayOrder, I = cur.Id });
                                await db.ExecuteAsync("UPDATE mission_vision SET display_order = @O WHERE id = @I", new { O = cur.DisplayOrder, I = prev.Id });
                            }
                            else
                            {
                                await db.ExecuteAsync("UPDATE mission_vision SET display_order = display_order - 1 WHERE id = @I", new { I = cur.Id });
                            }
                            SuccessMessage = "Display order updated.";
                        }
                        break;
                    }

                    case "order_down":
                    {
                        var curD = await db.QueryFirstOrDefaultAsync<MissionVisionItem>(
                            "SELECT * FROM mission_vision WHERE id = @Id", new { Id });
                        if (curD != null)
                        {
                            var next = await db.QueryFirstOrDefaultAsync<MissionVisionItem>(
                                "SELECT * FROM mission_vision WHERE display_order > @O ORDER BY display_order ASC LIMIT 1",
                                new { O = curD.DisplayOrder });
                            if (next != null)
                            {
                                await db.ExecuteAsync("UPDATE mission_vision SET display_order = @O WHERE id = @I", new { O = next.DisplayOrder, I = curD.Id });
                                await db.ExecuteAsync("UPDATE mission_vision SET display_order = @O WHERE id = @I", new { O = curD.DisplayOrder, I = next.Id });
                            }
                            else
                            {
                                await db.ExecuteAsync("UPDATE mission_vision SET display_order = display_order + 1 WHERE id = @I", new { I = curD.Id });
                            }
                            SuccessMessage = "Display order updated.";
                        }
                        break;
                    }

                    case "reset_defaults":
                    {
                        await SeedDefaultsAsync(db, force: true);
                        SuccessMessage = "Reset to default Mission, Vision & Core Values successfully.";
                        break;
                    }
                }
            }
            catch (Exception ex)
            {
                ErrorMessage = $"Database error: {ex.Message}";
            }

            await LoadItemsAsync();
            return Page();
        }

        private async Task<(string? Url, string? Error)> ProcessImageUploadAsync()
        {
            if (ImageFile == null || ImageFile.Length == 0)
                return (null, null);

            if (ImageFile.Length > 10 * 1024 * 1024)
                return (null, "Image file exceeds maximum allowed size of 10 MB.");

            var ext = Path.GetExtension(ImageFile.FileName).ToLowerInvariant();
            var allowedExts = new[] { ".jpg", ".jpeg", ".png", ".webp", ".gif", ".svg" };
            if (!allowedExts.Contains(ext))
                return (null, "Invalid image format. Allowed formats: JPG, PNG, WEBP, GIF, SVG.");

            try
            {
                var dir = Path.Combine(Directory.GetCurrentDirectory(), "wwwroot", "uploads", "mission");
                Directory.CreateDirectory(dir);
                var name = $"{Guid.NewGuid()}{ext}";
                var path = Path.Combine(dir, name);
                using (var s = new FileStream(path, FileMode.Create))
                {
                    await ImageFile.CopyToAsync(s);
                }
                return ($"/uploads/mission/{name}", null);
            }
            catch (Exception ex)
            {
                return (null, $"Error saving image file: {ex.Message}");
            }
        }

        private async Task LoadItemsAsync()
        {
            try
            {
                using var db = new MySqlConnection(_cs);
                await db.OpenAsync();
                Items = (await db.QueryAsync<MissionVisionItem>(
                    "SELECT * FROM mission_vision ORDER BY display_order ASC, id ASC")).ToList();
            }
            catch (Exception ex)
            {
                ErrorMessage = $"Error loading items: {ex.Message}";
            }
        }

        private async Task EnsureTableAndSeedAsync()
        {
            try
            {
                using var db = new MySqlConnection(_cs);
                await db.OpenAsync();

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

                var count = await db.ExecuteScalarAsync<int>("SELECT COUNT(*) FROM mission_vision");
                if (count == 0)
                {
                    await SeedDefaultsAsync(db, force: false);
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[EnsureTableAndSeedAsync] {ex.Message}");
            }
        }

        private async Task SeedDefaultsAsync(MySqlConnection db, bool force)
        {
            if (force)
            {
                await db.ExecuteAsync("TRUNCATE TABLE mission_vision");
            }

            var defaultItems = new[]
            {
                new {
                    Type = "Mission",
                    Title = "Our Mission",
                    Subtitle = "Clean, Healthy & Sustainable City",
                    Description = "To deliver reliable, hygienic, environmentally sustainable, and fully digitized waste management and cleaning services across all weredas, promoting community health, green spaces, and urban excellence.",
                    IconClass = "bi-bullseye",
                    BadgeColor = "#2E86AB",
                    DisplayOrder = 1
                },
                new {
                    Type = "Vision",
                    Title = "Our Vision",
                    Subtitle = "Leading Smart City Sanitation by 2030",
                    Description = "To be the leading smart, green, and sustainable municipal cleaning and environmental sanitation system in East Africa by 2030, powered by real-time tracking, empowered staff, and circular economy principles.",
                    IconClass = "bi-eye-fill",
                    BadgeColor = "#198754",
                    DisplayOrder = 2
                },
                new {
                    Type = "Core Values",
                    Title = "Core Values & Pillars",
                    Subtitle = "Integrity, Stewardship & Transparency",
                    Description = "We operate with uncompromising integrity, rapid response logistics, operational transparency, and continuous innovation to protect public health and provide world-class environmental services.",
                    IconClass = "bi-gem",
                    BadgeColor = "#A23B72",
                    DisplayOrder = 3
                },
                new {
                    Type = "Why Choose Us",
                    Title = "Expert & Certified Staff",
                    Subtitle = "Trained Professionals",
                    Description = "Trained, dedicated, and safety-certified cleaning professionals with extensive field experience and modern sanitization equipment.",
                    IconClass = "bi-award",
                    BadgeColor = "#2E86AB",
                    DisplayOrder = 4
                },
                new {
                    Type = "Why Choose Us",
                    Title = "Fully Managed Operations",
                    Subtitle = "End-to-End Coordination",
                    Description = "Complete digital workflow from dispatch officer scheduling and vehicle assignments to receipt verification and payment in one unified portal.",
                    IconClass = "bi-shield-check",
                    BadgeColor = "#198754",
                    DisplayOrder = 5
                },
                new {
                    Type = "Why Choose Us",
                    Title = "Real-Time GPS Tracking",
                    Subtitle = "Live Fleet Visibility",
                    Description = "Live transport route monitoring, real-time waste pickup verification, and instant reporting across all sub-cities of Addis Ababa.",
                    IconClass = "bi-clock-history",
                    BadgeColor = "#fd7e14",
                    DisplayOrder = 6
                }
            };

            foreach (var item in defaultItems)
            {
                await db.ExecuteAsync(@"
                    INSERT INTO mission_vision
                      (type, title, subtitle, description, icon_class, badge_color, image_url, display_order, is_active)
                    VALUES
                      (@Type, @Title, @Subtitle, @Description, @IconClass, @BadgeColor, '', @DisplayOrder, 1)",
                    item);
            }
        }
    }
}
