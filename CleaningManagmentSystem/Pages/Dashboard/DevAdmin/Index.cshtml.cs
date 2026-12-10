using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using MySqlConnector;
using Dapper;
using CleaningManagmentSystem.Models;

namespace CleaningManagmentSystem.Pages.Dashboard.DevAdmin
{
    /// <summary>
    /// Developer Admin overview dashboard — system-wide, fully unscoped.
    /// Only accessible to users with role = "devadmin".
    /// </summary>
    public class IndexModel : PageModel
    {
        private readonly string _cs;
        public IndexModel(IConfiguration cfg)
            => _cs = cfg.GetConnectionString("DefaultConnection") ?? "";

        // ── Session identity ─────────────────────────────────────────────
        public string NavUser  { get; set; } = "";
        public string NavPhoto { get; set; } = "";

        // ── Role breakdown per sub-city ──────────────────────────────────
        public List<dynamic> SubCityAdminSummary { get; set; } = new();

        // ── System-wide user counts ──────────────────────────────────────
        public int TotalUsers       { get; set; }
        public int ActiveUsers      { get; set; }
        public int TotalDevAdmins   { get; set; }
        public int TotalSuperAdmins { get; set; }   // global (sub_city_id IS NULL)
        public int TotalSubAdmins   { get; set; }   // scoped (sub_city_id > 0)
        public int TotalStaff       { get; set; }
        public int TotalDrivers     { get; set; }
        public int TotalDispatch    { get; set; }
        public int TotalOther       { get; set; }

        // ── Sub-city stats ───────────────────────────────────────────────
        public int TotalSubCities   { get; set; }
        public int ActiveSubCities  { get; set; }
        public List<dynamic> SubCities { get; set; } = new();

        // ── Transport & receipts (city-wide totals) ──────────────────────
        public int     TotalTransport    { get; set; }
        public int     PendingTransport  { get; set; }
        public int     ClosedTransport   { get; set; }
        public int     TotalReceipts     { get; set; }
        public decimal TotalReceiptValue { get; set; }

        // ── Recent admin accounts ────────────────────────────────────────
        public List<dynamic> RecentAdmins { get; set; } = new();

        // ── Role distribution for chart (JSON) ──────────────────────────
        public string RoleLabelsJson  { get; set; } = "[]";
        public string RoleCountsJson  { get; set; } = "[]";

        public IActionResult OnGet()
        {
            var role = HttpContext.Session.GetString("UserRole") ?? "";
            if (!RoleHelper.IsDevAdmin(role))
                return RedirectToPage("/Login");

            NavUser  = HttpContext.Session.GetString("UserName")  ?? "";
            NavPhoto = HttpContext.Session.GetString("UserPhoto") ?? "";

            Load();
            return Page();
        }

        private void Load()
        {
            try
            {
                using var db = new MySqlConnection(_cs);

                // ── User counts ───────────────────────────────────────────
                TotalUsers       = db.ExecuteScalar<int>("SELECT COUNT(*) FROM users");
                ActiveUsers      = db.ExecuteScalar<int>("SELECT COUNT(*) FROM users WHERE is_active=1");
                TotalDevAdmins   = db.ExecuteScalar<int>("SELECT COUNT(*) FROM users WHERE role='devadmin'");
                TotalSuperAdmins = db.ExecuteScalar<int>("SELECT COUNT(*) FROM users WHERE role='superadmin' AND (sub_city_id IS NULL OR sub_city_id=0)");
                TotalSubAdmins   = db.ExecuteScalar<int>("SELECT COUNT(*) FROM users WHERE role='superadmin' AND sub_city_id > 0");
                TotalStaff       = db.ExecuteScalar<int>("SELECT COUNT(*) FROM users WHERE role='staff'");
                TotalDrivers     = db.ExecuteScalar<int>("SELECT COUNT(*) FROM users WHERE role='driver'");
                TotalDispatch    = db.ExecuteScalar<int>("SELECT COUNT(*) FROM users WHERE role='DispatchOfficer'");
                TotalOther       = TotalUsers - TotalDevAdmins - TotalSuperAdmins - TotalSubAdmins
                                             - TotalStaff - TotalDrivers - TotalDispatch;

                // ── Sub-cities ────────────────────────────────────────────
                TotalSubCities  = db.ExecuteScalar<int>("SELECT COUNT(*) FROM sub_cities");
                ActiveSubCities = db.ExecuteScalar<int>("SELECT COUNT(*) FROM sub_cities WHERE is_active=1");

                SubCities = db.Query<dynamic>(@"
                    SELECT sc.id, sc.name, sc.code, sc.is_active,
                           COUNT(DISTINCT u.id)                          AS total_users,
                           SUM(CASE WHEN u.role='superadmin' THEN 1 ELSE 0 END) AS admin_count,
                           SUM(CASE WHEN u.role='staff'      THEN 1 ELSE 0 END) AS staff_count,
                           SUM(CASE WHEN u.role='driver'     THEN 1 ELSE 0 END) AS driver_count,
                           (SELECT COUNT(*) FROM transport_requests tr WHERE tr.sub_city_id=sc.id) AS transport_total,
                           (SELECT COUNT(*) FROM transport_requests tr WHERE tr.sub_city_id=sc.id AND tr.status='PendingDispatcher') AS transport_pending,
                           (SELECT COUNT(*) FROM staff_receipts sr WHERE sr.sub_city_id=sc.id)     AS receipt_total
                    FROM sub_cities sc
                    LEFT JOIN users u ON u.sub_city_id = sc.id AND u.is_active = 1
                    GROUP BY sc.id, sc.name, sc.code, sc.is_active
                    ORDER BY sc.name").ToList();

                // ── Per-sub-city admin accounts summary ───────────────────
                SubCityAdminSummary = db.Query<dynamic>(@"
                    SELECT sc.name AS sub_city_name, sc.code,
                           u.id, u.name AS user_name, u.email, u.role, u.is_active,
                           u.created_at
                    FROM users u
                    INNER JOIN sub_cities sc ON sc.id = u.sub_city_id
                    WHERE u.role = 'superadmin'
                    ORDER BY sc.name, u.name").ToList();

                // ── Transport totals ──────────────────────────────────────
                TotalTransport   = db.ExecuteScalar<int>("SELECT COUNT(*) FROM transport_requests");
                PendingTransport = db.ExecuteScalar<int>("SELECT COUNT(*) FROM transport_requests WHERE status='PendingDispatcher'");
                ClosedTransport  = db.ExecuteScalar<int>("SELECT COUNT(*) FROM transport_requests WHERE status IN ('Closed','AgencyFinalPayment')");

                // ── Receipts ──────────────────────────────────────────────
                TotalReceipts     = db.ExecuteScalar<int>("SELECT COUNT(*) FROM staff_receipts");
                TotalReceiptValue = db.ExecuteScalar<decimal>("SELECT COALESCE(SUM(kilogram*price),0) FROM staff_receipts");

                // ── Recent admin accounts (last 10) ───────────────────────
                RecentAdmins = db.Query<dynamic>(@"
                    SELECT u.id, u.name, u.email, u.role, u.is_active,
                           u.created_at,
                           COALESCE(sc.name,'City-Wide') AS sub_city_name,
                           sc.code AS sub_city_code
                    FROM users u
                    LEFT JOIN sub_cities sc ON sc.id = u.sub_city_id
                    WHERE u.role IN ('superadmin','devadmin')
                    ORDER BY u.created_at DESC
                    LIMIT 10").ToList();

                // ── Role distribution JSON for chart ──────────────────────
                var roleRows = db.Query<dynamic>(
                    "SELECT role, COUNT(*) AS cnt FROM users WHERE role != '' GROUP BY role ORDER BY cnt DESC LIMIT 10").ToList();
                var labels = roleRows.Select(r => (string)(r.role ?? "")).ToList();
                var counts = roleRows.Select(r => Convert.ToInt32(r.cnt)).ToList();
                RoleLabelsJson = System.Text.Json.JsonSerializer.Serialize(labels);
                RoleCountsJson = System.Text.Json.JsonSerializer.Serialize(counts);
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[DevAdmin.Load] {ex.Message}");
            }
        }
    }
}
