using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using MySqlConnector;
using Dapper;

namespace CleaningManagmentSystem.Pages.Dashboard.Manager
{
    public class ScheduleEntry
    {
        public int    Id            { get; set; }
        public string ZoneName      { get; set; } = "";
        public string AssignedTeam  { get; set; } = "";
        public DateTime ScheduledDate { get; set; }
        public string ShiftName     { get; set; } = "Morning";
        public string Status        { get; set; } = "pending";
        public Dictionary<string, string> Days { get; set; } = new();
    }

    public class ScheduleModel : PageModel
    {
        private readonly string _cs;
        public List<ScheduleEntry> Schedules   { get; set; } = new();
        public List<ScheduleEntry> Assignments { get; set; } = new();

        public ScheduleModel(IConfiguration cfg)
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

                // Ensure table exists
                db.Execute(@"
                    CREATE TABLE IF NOT EXISTS cleaning_schedules (
                        id             INT AUTO_INCREMENT PRIMARY KEY,
                        zone_name      VARCHAR(200) NOT NULL,
                        assigned_team  VARCHAR(200) DEFAULT '',
                        scheduled_date DATE         NOT NULL,
                        shift_name     VARCHAR(50)  DEFAULT 'Morning',
                        status         VARCHAR(30)  DEFAULT 'pending',
                        sub_city_id    INT          NULL,
                        created_at     DATETIME     DEFAULT NOW(),
                        updated_at     DATETIME     DEFAULT NOW() ON UPDATE NOW()
                    )");

                var scId = HttpContext.Session.GetInt32("SubCityId") ?? 0;
                var rows = db.Query<dynamic>(
                    @"SELECT id, zone_name, assigned_team, scheduled_date, shift_name, status
                      FROM cleaning_schedules
                      WHERE (sub_city_id = @sc OR sub_city_id IS NULL OR @sc = 0)
                      ORDER BY scheduled_date DESC
                      LIMIT 100",
                    new { sc = scId }).ToList();

                Assignments = rows.Select(r => new ScheduleEntry
                {
                    Id            = (int)r.id,
                    ZoneName      = (string)(r.zone_name ?? ""),
                    AssignedTeam  = (string)(r.assigned_team ?? ""),
                    ScheduledDate = (DateTime)r.scheduled_date,
                    ShiftName     = (string)(r.shift_name ?? "Morning"),
                    Status        = (string)(r.status ?? "pending"),
                }).ToList();

                // Build weekly grid — group by zone, fill day columns
                var dayNames = new[] { "Mon","Tue","Wed","Thu","Fri","Sat","Sun" };
                var grouped  = Assignments
                    .GroupBy(a => a.ZoneName)
                    .Select(g => new ScheduleEntry
                    {
                        ZoneName     = g.Key,
                        AssignedTeam = g.First().AssignedTeam,
                        Days = g.ToDictionary(
                            a => a.ScheduledDate.DayOfWeek switch {
                                DayOfWeek.Monday    => "Mon",
                                DayOfWeek.Tuesday   => "Tue",
                                DayOfWeek.Wednesday => "Wed",
                                DayOfWeek.Thursday  => "Thu",
                                DayOfWeek.Friday    => "Fri",
                                DayOfWeek.Saturday  => "Sat",
                                _                   => "Sun"
                            },
                            a => a.Status == "completed" ? "done"
                               : a.Status == "missed"    ? "missed"
                               : "scheduled",
                            StringComparer.OrdinalIgnoreCase)
                    }).ToList();

                Schedules = grouped;
            }
            catch { }
        }

        public IActionResult OnPostAdd(string ZoneName, string AssignedTeam,
                                       DateTime ScheduledDate, string ShiftName)
        {
            if (string.IsNullOrEmpty(HttpContext.Session.GetString("UserName")))
                return RedirectToPage("/Login");
            try
            {
                using var db = new MySqlConnection(_cs);
                var scId = HttpContext.Session.GetInt32("SubCityId") ?? 0;
                db.Execute(@"
                    INSERT INTO cleaning_schedules (zone_name, assigned_team, scheduled_date, shift_name, sub_city_id)
                    VALUES (@z, @t, @d, @s, @sc)",
                    new { z = ZoneName, t = AssignedTeam, d = ScheduledDate, s = ShiftName,
                          sc = scId > 0 ? (int?)scId : null });
                TempData["Success"] = "Schedule added successfully.";
            }
            catch (Exception ex) { TempData["Error"] = ex.Message; }
            return RedirectToPage();
        }

        public IActionResult OnPostUpdateStatus(int id, string status)
        {
            if (string.IsNullOrEmpty(HttpContext.Session.GetString("UserName")))
                return RedirectToPage("/Login");
            try
            {
                using var db = new MySqlConnection(_cs);
                db.Execute("UPDATE cleaning_schedules SET status=@s WHERE id=@id",
                    new { s = status, id });
            }
            catch { }
            return RedirectToPage();
        }
    }
}
