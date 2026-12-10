using Microsoft.AspNetCore.Mvc;
using MySqlConnector;
using Dapper;

namespace CleaningManagmentSystem.Pages.Dashboard.SuperAdmin
{
    public class HeroSlidesModel : SuperAdminPageBase
    {
        private readonly string _cs;

        [BindProperty] public int        Id           { get; set; }
        [BindProperty] public string?    Title        { get; set; } = "";
        [BindProperty] public string?    Subtitle     { get; set; } = "";
        [BindProperty] public string?    Description  { get; set; } = "";
        [BindProperty] public string?    ImageUrl     { get; set; } = "";
        [BindProperty] public string?    ButtonText   { get; set; } = "Learn More";
        [BindProperty] public string?    ButtonUrl    { get; set; } = "#services";
        [BindProperty] public int        DisplayOrder { get; set; } = 0;
        [BindProperty] public bool       IsActive     { get; set; } = true;
        [BindProperty] public IFormFile? ImageFile    { get; set; }
        [BindProperty] public string?    MediaType    { get; set; } = "image"; // "image" or "video"
        public List<SlideItem> Slides       { get; set; } = new();
        public string          SuccessMessage { get; set; } = "";
        public string          ErrorMessage   { get; set; } = "";

        public class SlideItem
        {
            public int       Id           { get; set; }
            public string    Title        { get; set; } = "";
            public string    Subtitle     { get; set; } = "";
            public string    Description  { get; set; } = "";
            public string    ImageUrl     { get; set; } = "";
            public string    MediaType    { get; set; } = "image";
            public string    ButtonText   { get; set; } = "";
            public string    ButtonUrl    { get; set; } = "";
            public int       DisplayOrder { get; set; }
            public bool      IsActive     { get; set; }
            public DateTime? CreatedAt    { get; set; }
            public DateTime? UpdatedAt    { get; set; }

            // Helper
            public bool IsVideo => MediaType?.ToLower() == "video" ||
                (!string.IsNullOrEmpty(ImageUrl) &&
                 (ImageUrl.EndsWith(".mp4", StringComparison.OrdinalIgnoreCase) ||
                  ImageUrl.EndsWith(".webm", StringComparison.OrdinalIgnoreCase) ||
                  ImageUrl.EndsWith(".ogg", StringComparison.OrdinalIgnoreCase) ||
                  ImageUrl.EndsWith(".mov", StringComparison.OrdinalIgnoreCase)));
        }

        public HeroSlidesModel(IConfiguration cfg)
            => _cs = cfg.GetConnectionString("DefaultConnection") ?? "";

        public IActionResult OnGet()
        {
            var guard = RequireAdminAccess(); if (guard != null) return guard;
            LoadSlides();
            return Page();
        }

        public async Task<IActionResult> OnPostAsync()
        {
            var guard = RequireAdminAccess(); if (guard != null) return guard;
            var action = Request.Form["action"].ToString();

            try
            {
                using var db = new MySqlConnection(_cs);
                await db.OpenAsync();

                switch (action)
                {
                    case "seed_demo":
                    {
                        var demoSlides = new[]
                        {
                            new {
                                Title = "Keeping Clean & Healthy",
                                Subtitle = "Cleaning Services",
                                Description = "Urban sanitation and waste collection across all weredas.",
                                ImageUrl = "https://images.unsplash.com/photo-1558618666-fcd25c85cd64?w=900&q=75",
                                MediaType = "image",
                                ButtonText = "Our Services",
                                ButtonUrl = "#services"
                            },
                            new {
                                Title = "Organized Wereda Collection",
                                Subtitle = "Waste Collection",
                                Description = "Scheduled pickups by Mahberat, Outsource, and Private fleets.",
                                ImageUrl = "https://images.unsplash.com/photo-1581578731548-c64695cc6952?w=900&q=75",
                                MediaType = "image",
                                ButtonText = "Learn More",
                                ButtonUrl = "#about"
                            },
                            new {
                                Title = "Real-Time Fleet Dispatch",
                                Subtitle = "Transport & Logistics",
                                Description = "Live trip tracking and verified KG receipts.",
                                ImageUrl = "https://images.unsplash.com/photo-1600585154340-be6161a56a0c?w=900&q=75",
                                MediaType = "image",
                                ButtonText = "Staff Portal",
                                ButtonUrl = "/Login"
                            },
                            new {
                                Title = "Cleaner Streets, Smarter City",
                                Subtitle = "Sanitation Video",
                                Description = "Watch our teams keep communities clean every day.",
                                ImageUrl = "https://commondatastorage.googleapis.com/gtv-videos-bucket/sample/ForBiggerEscapes.mp4",
                                MediaType = "video",
                                ButtonText = "Gallery",
                                ButtonUrl = "#gallery"
                            }
                        };

                        int maxOrder = await db.ExecuteScalarAsync<int?>(
                            "SELECT MAX(display_order) FROM hero_slides") ?? 0;
                        int added = 0;

                        foreach (var ds in demoSlides)
                        {
                            int exists = await db.ExecuteScalarAsync<int>(
                                "SELECT COUNT(*) FROM hero_slides WHERE title = @Title",
                                new { ds.Title });
                            if (exists > 0) continue;

                            maxOrder++;
                            await db.ExecuteAsync(@"
                                INSERT INTO hero_slides
                                    (title, subtitle, description, image_url, media_type, button_text, button_url, display_order, is_active)
                                VALUES
                                    (@Title, @Subtitle, @Description, @ImageUrl, @MediaType, @ButtonText, @ButtonUrl, @Order, 1)",
                                new {
                                    ds.Title, ds.Subtitle, ds.Description,
                                    ds.ImageUrl, ds.MediaType, ds.ButtonText, ds.ButtonUrl,
                                    Order = maxOrder
                                });
                            added++;
                        }

                        SuccessMessage = added > 0
                            ? $"Seeded {added} sample cleaning slide(s) (photos + video)."
                            : "Sample cleaning slides are already present.";
                        break;
                    }

                    case "create":
                    {
                        var (uploadedUrl, uploadErr) = await ProcessImageUploadAsync();
                        if (!string.IsNullOrEmpty(uploadErr))
                        {
                            ErrorMessage = uploadErr;
                            break;
                        }

                        var finalImg = !string.IsNullOrEmpty(uploadedUrl) 
                            ? uploadedUrl 
                            : (!string.IsNullOrWhiteSpace(ImageUrl) ? ImageUrl.Trim() : "");

                        if (string.IsNullOrEmpty(finalImg))
                        {
                            // Default hero background fallback if not specified
                            finalImg = "https://images.unsplash.com/photo-1581578731548-c64695cc6952?w=1400&q=85";
                        }

                        await db.ExecuteAsync(@"
                            INSERT INTO hero_slides
                              (title, subtitle, description, image_url, button_text, button_url, display_order, is_active, media_type)
                            VALUES (@Title, @Subtitle, @Description, @ImageUrl, @ButtonText, @ButtonUrl, @DisplayOrder, @IsActive, @MediaType)",
                            new {
                                Title       = (Title ?? "").Trim(),
                                Subtitle    = (Subtitle ?? "").Trim(),
                                Description = (Description ?? "").Trim(),
                                ImageUrl    = finalImg,
                                ButtonText  = string.IsNullOrWhiteSpace(ButtonText) ? "Learn More" : ButtonText.Trim(),
                                ButtonUrl   = string.IsNullOrWhiteSpace(ButtonUrl)  ? "#services"  : ButtonUrl.Trim(),
                                DisplayOrder,
                                IsActive    = IsActive ? 1 : 0,
                                MediaType   = MediaType ?? "image"
                            });
                        SuccessMessage = "Hero slide created successfully.";
                        break;
                    }

                    case "update":
                    {
                        if (Id <= 0)
                        {
                            ErrorMessage = "Invalid slide ID for update.";
                            break;
                        }

                        var existing = await db.QueryFirstOrDefaultAsync<SlideItem>(
                            "SELECT * FROM hero_slides WHERE id = @Id", new { Id });
                        if (existing == null)
                        {
                            ErrorMessage = $"Slide #{Id} not found.";
                            break;
                        }

                        var (uploadedUrl, uploadErr) = await ProcessImageUploadAsync();
                        if (!string.IsNullOrEmpty(uploadErr))
                        {
                            ErrorMessage = uploadErr;
                            break;
                        }

                        string finalImg;
                        if (!string.IsNullOrEmpty(uploadedUrl))
                        {
                            finalImg = uploadedUrl;
                        }
                        else if (!string.IsNullOrWhiteSpace(ImageUrl))
                        {
                            finalImg = ImageUrl.Trim();
                        }
                        else
                        {
                            finalImg = existing.ImageUrl ?? "";
                        }

                        await db.ExecuteAsync(@"
                            UPDATE hero_slides SET
                              title = @Title,
                              subtitle = @Subtitle,
                              description = @Description,
                              image_url = @ImageUrl,
                              button_text = @ButtonText,
                              button_url = @ButtonUrl,
                              display_order = @DisplayOrder,
                              is_active = @IsActive,
                              media_type = @MediaType,
                              updated_at = NOW()
                            WHERE id = @Id",
                            new {
                                Title       = (Title ?? "").Trim(),
                                Subtitle    = (Subtitle ?? "").Trim(),
                                Description = (Description ?? "").Trim(),
                                ImageUrl    = finalImg,
                                ButtonText  = string.IsNullOrWhiteSpace(ButtonText) ? "Learn More" : ButtonText.Trim(),
                                ButtonUrl   = string.IsNullOrWhiteSpace(ButtonUrl)  ? "#services"  : ButtonUrl.Trim(),
                                DisplayOrder,
                                IsActive    = IsActive ? 1 : 0,
                                MediaType   = MediaType ?? "image",
                                Id
                            });
                        SuccessMessage = $"Hero slide #{Id} updated successfully.";
                        break;
                    }

                    case "duplicate":
                    {
                        var orig = await db.QueryFirstOrDefaultAsync<SlideItem>(
                            "SELECT * FROM hero_slides WHERE id = @Id", new { Id });
                        if (orig != null)
                        {
                            var maxOrder = await db.ExecuteScalarAsync<int?>(
                                "SELECT MAX(display_order) FROM hero_slides") ?? 0;
                            var dupTitle = string.IsNullOrEmpty(orig.Title) ? "New Slide (Copy)" : $"{orig.Title} (Copy)";

                            await db.ExecuteAsync(@"
                                INSERT INTO hero_slides
                                  (title, subtitle, description, image_url, button_text, button_url, display_order, is_active)
                                VALUES (@Title, @Subtitle, @Description, @ImageUrl, @ButtonText, @ButtonUrl, @DisplayOrder, @IsActive)",
                                new {
                                    Title       = dupTitle,
                                    Subtitle    = orig.Subtitle ?? "",
                                    Description = orig.Description ?? "",
                                    ImageUrl    = orig.ImageUrl ?? "",
                                    ButtonText  = string.IsNullOrEmpty(orig.ButtonText) ? "Learn More" : orig.ButtonText,
                                    ButtonUrl   = string.IsNullOrEmpty(orig.ButtonUrl) ? "#services" : orig.ButtonUrl,
                                    DisplayOrder = maxOrder + 1,
                                    IsActive    = 1
                                });
                            SuccessMessage = $"Slide #{Id} duplicated as '{dupTitle}'.";
                        }
                        break;
                    }

                    case "toggle":
                    {
                        await db.ExecuteAsync(
                            "UPDATE hero_slides SET is_active = NOT is_active, updated_at = NOW() WHERE id = @Id",
                            new { Id });
                        SuccessMessage = $"Slide #{Id} visibility status updated.";
                        break;
                    }

                    case "delete":
                    {
                        await db.ExecuteAsync("DELETE FROM hero_slides WHERE id = @Id", new { Id });
                        SuccessMessage = $"Slide #{Id} deleted successfully.";
                        break;
                    }

                    case "order_up":
                    {
                        var cur = await db.QueryFirstOrDefaultAsync<SlideItem>(
                            "SELECT * FROM hero_slides WHERE id = @Id", new { Id });
                        if (cur != null)
                        {
                            var prev = await db.QueryFirstOrDefaultAsync<SlideItem>(
                                "SELECT * FROM hero_slides WHERE display_order < @O ORDER BY display_order DESC LIMIT 1",
                                new { O = cur.DisplayOrder });
                            if (prev != null)
                            {
                                await db.ExecuteAsync("UPDATE hero_slides SET display_order = @O WHERE id = @I", new { O = prev.DisplayOrder, I = cur.Id });
                                await db.ExecuteAsync("UPDATE hero_slides SET display_order = @O WHERE id = @I", new { O = cur.DisplayOrder, I = prev.Id });
                            }
                            else
                            {
                                await db.ExecuteAsync("UPDATE hero_slides SET display_order = display_order - 1 WHERE id = @I", new { I = cur.Id });
                            }
                            SuccessMessage = "Slide order updated.";
                        }
                        break;
                    }

                    case "order_down":
                    {
                        var curD = await db.QueryFirstOrDefaultAsync<SlideItem>(
                            "SELECT * FROM hero_slides WHERE id = @Id", new { Id });
                        if (curD != null)
                        {
                            var next = await db.QueryFirstOrDefaultAsync<SlideItem>(
                                "SELECT * FROM hero_slides WHERE display_order > @O ORDER BY display_order ASC LIMIT 1",
                                new { O = curD.DisplayOrder });
                            if (next != null)
                            {
                                await db.ExecuteAsync("UPDATE hero_slides SET display_order = @O WHERE id = @I", new { O = next.DisplayOrder, I = curD.Id });
                                await db.ExecuteAsync("UPDATE hero_slides SET display_order = @O WHERE id = @I", new { O = curD.DisplayOrder, I = next.Id });
                            }
                            else
                            {
                                await db.ExecuteAsync("UPDATE hero_slides SET display_order = display_order + 1 WHERE id = @I", new { I = curD.Id });
                            }
                            SuccessMessage = "Slide order updated.";
                        }
                        break;
                    }
                }
            }
            catch (Exception ex)
            {
                ErrorMessage = $"Database error: {ex.Message}";
            }

            LoadSlides();
            return Page();
        }

        private async Task<(string? Url, string? Error)> ProcessImageUploadAsync()
        {
            if (ImageFile == null || ImageFile.Length == 0)
                return (null, null);

            // Max 100MB for videos, 10MB for images
            long maxSize = 100 * 1024 * 1024;
            if (ImageFile.Length > maxSize)
                return (null, "File exceeds maximum allowed size of 100 MB.");

            var ext = Path.GetExtension(ImageFile.FileName).ToLowerInvariant();
            var imageExts = new[] { ".jpg", ".jpeg", ".png", ".webp", ".gif", ".svg", ".avif", ".bmp", ".tiff" };
            var videoExts = new[] { ".mp4", ".webm", ".ogg", ".mov", ".avi", ".mkv", ".m4v", ".3gp" };
            bool isImage = imageExts.Contains(ext);
            bool isVideo = videoExts.Contains(ext);

            if (!isImage && !isVideo)
                return (null, $"Unsupported file type '{ext}'. Images: JPG/PNG/WEBP/GIF/SVG. Videos: MP4/WEBM/MOV/OGG.");

            // Set MediaType based on file type
            MediaType = isVideo ? "video" : "image";

            try
            {
                var subFolder = isVideo ? "slide-videos" : "slides";
                var dir = Path.Combine(Directory.GetCurrentDirectory(), "wwwroot", "uploads", subFolder);
                Directory.CreateDirectory(dir);
                var name = $"{Guid.NewGuid()}{ext}";
                var path = Path.Combine(dir, name);
                using var s = new FileStream(path, FileMode.Create);
                await ImageFile.CopyToAsync(s);
                return ($"/uploads/{subFolder}/{name}", null);
            }
            catch (Exception ex)
            {
                return (null, $"Error saving file: {ex.Message}");
            }
        }

        private void LoadSlides()
        {
            try
            {
                using var db = new MySqlConnection(_cs);
                Slides = db.Query<SlideItem>(
                    "SELECT id, title, subtitle, description, image_url, COALESCE(media_type,'image') AS media_type, button_text, button_url, display_order, is_active, created_at, updated_at FROM hero_slides ORDER BY id DESC").ToList();
            }
            catch (Exception ex)
            {
                ErrorMessage = $"Error loading slides: {ex.Message}";
            }
        }
    }
}
