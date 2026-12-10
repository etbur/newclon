using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using MySqlConnector;
using Dapper;

namespace CleaningManagmentSystem.Pages.Dashboard.CityManager
{
    public class ReceiptOverviewModel : PageModel
    {
        private readonly string _cs;
        public ReceiptOverviewModel(IConfiguration cfg)
            => _cs = cfg.GetConnectionString("DefaultConnection") ?? "";

        // ── Filters ─────────────────────────────────────────────────────────
        [BindProperty(SupportsGet = true)] public int?    SubCityId { get; set; }
        [BindProperty(SupportsGet = true)] public string? Status    { get; set; }
        [BindProperty(SupportsGet = true)] public string? Type      { get; set; }  // Mahberat | Outsource | Private | (all)
        [BindProperty(SupportsGet = true)] public string? DateFrom  { get; set; }
        [BindProperty(SupportsGet = true)] public string? DateTo    { get; set; }

        // ── Data ─────────────────────────────────────────────────────────────
        public List<dynamic> SubCities    { get; set; } = new();
        public List<dynamic> Receipts     { get; set; } = new();
        public int     TotalCount         { get; set; }
        public decimal TotalKg            { get; set; }
        public decimal TotalAmount        { get; set; }

        // ── Per-sub-city summary ─────────────────────────────────────────────
        public List<dynamic> SubCitySummary { get; set; } = new();

        public void OnGet()
        {
            var role = HttpContext.Session.GetString("UserRole");
            if (string.IsNullOrEmpty(role) ||
                (!role.Equals("citymanager", StringComparison.OrdinalIgnoreCase) &&
                 !role.Equals("superadmin",  StringComparison.OrdinalIgnoreCase) &&
                 !role.Equals("devadmin",    StringComparison.OrdinalIgnoreCase) &&
                 !role.Equals("citystaff",   StringComparison.OrdinalIgnoreCase) &&
                 !role.Equals("finance",     StringComparison.OrdinalIgnoreCase)))
            {
                Response.Redirect("/Login");
                return;
            }

            using var db = new MySqlConnection(_cs);

            try { SubCities = db.Query<dynamic>(
                "SELECT id, name, code FROM sub_cities WHERE is_active=1 ORDER BY name").ToList(); }
            catch { }

            // ── Per-sub-city summary (Mahberat receipts only — they carry sub_city_id) ──
            try
            {
                SubCitySummary = db.Query<dynamic>(@"
                    SELECT sc.name AS sub_city_name, sc.code AS sub_city_code,
                           COUNT(sr.id)              AS total_receipts,
                           COALESCE(SUM(sr.kilogram),0) AS total_kg,
                           COALESCE(SUM(sr.kilogram * sr.price),0) AS total_amount,
                           SUM(CASE WHEN sr.status='Registered' THEN 1 ELSE 0 END) AS registered,
                           SUM(CASE WHEN sr.status='Pending'    THEN 1 ELSE 0 END) AS pending,
                           SUM(CASE WHEN sr.status='Approved'   THEN 1 ELSE 0 END) AS approved,
                           SUM(CASE WHEN sr.status IN ('Paid','SubCityFinancePaid') THEN 1 ELSE 0 END) AS paid,
                           SUM(CASE WHEN sr.status='FinalPaid'  THEN 1 ELSE 0 END) AS final_paid,
                           SUM(CASE WHEN sr.status='Rejected'   THEN 1 ELSE 0 END) AS rejected
                    FROM sub_cities sc
                    LEFT JOIN staff_receipts sr ON sr.sub_city_id = sc.id
                    WHERE sc.is_active = 1
                    GROUP BY sc.id, sc.name, sc.code
                    ORDER BY sc.name").ToList();
            }
            catch { }

            // ── Detailed receipt list ────────────────────────────────────────
            LoadReceipts(db);
        }

        private void LoadReceipts(MySqlConnection db)
        {
            // Build a UNION of staff_receipts + outsource_receipts
            // filtered by whatever the user selected
            var conditions = new List<string>();
            var param = new DynamicParameters();

            if (SubCityId.HasValue && SubCityId > 0)
            { conditions.Add("sub_city_id = @ScId"); param.Add("ScId", SubCityId.Value); }

            if (!string.IsNullOrEmpty(Status))
            { conditions.Add("status = @St"); param.Add("St", Status); }

            if (!string.IsNullOrEmpty(DateFrom))
            { conditions.Add("receipt_date >= @Df"); param.Add("Df", DateFrom); }

            if (!string.IsNullOrEmpty(DateTo))
            { conditions.Add("receipt_date <= @Dt"); param.Add("Dt", DateTo); }

            var where = conditions.Count > 0
                ? "WHERE " + string.Join(" AND ", conditions)
                : "";

            // Decide which tables to query
            bool showMahberat  = string.IsNullOrEmpty(Type) || Type == "Mahberat";
            bool showOutsource = string.IsNullOrEmpty(Type) || Type == "Outsource";
            bool showPrivate   = string.IsNullOrEmpty(Type) || Type == "Private";

            var unions = new List<string>();

            if (showMahberat)
                unions.Add($@"
                    SELECT id, 'Mahberat' AS receipt_type,
                           wereda_name, mahberat_name AS entity_name,
                           driver_name, plate_number,
                           kilogram, price,
                           ROUND(kilogram * price, 2) AS amount,
                           receipt_date, status,
                           COALESCE(sub_city_id, 0) AS sub_city_id,
                           registered_at AS created_at
                    FROM staff_receipts {where}");

            if (showOutsource)
            {
                // outsource_receipts may not have sub_city_id — handle gracefully
                var orWhere = where.Replace("sub_city_id", "IFNULL(sub_city_id,0)");
                unions.Add($@"
                    SELECT id, 'Outsource' AS receipt_type,
                           wereda_name,
                           COALESCE(company_name, driver_name) AS entity_name,
                           driver_name, plate_number,
                           kilogram, price,
                           ROUND(kilogram * price, 2) AS amount,
                           receipt_date, status,
                           COALESCE(sub_city_id, 0) AS sub_city_id,
                           registered_at AS created_at
                    FROM outsource_receipts {orWhere}");
            }

            if (showPrivate)
            {
                var prWhere = where.Replace("sub_city_id", "IFNULL(sub_city_id,0)");
                unions.Add($@"
                    SELECT id, 'Private' AS receipt_type,
                           wereda_name,
                           COALESCE(company_name, driver_name) AS entity_name,
                           driver_name, plate_number,
                           kilogram, price,
                           ROUND(kilogram * price, 2) AS amount,
                           receipt_date, status,
                           COALESCE(sub_city_id, 0) AS sub_city_id,
                           registered_at AS created_at
                    FROM private_company_receipts {prWhere}");
            }

            if (unions.Count == 0) return;

            var sql = $@"
                SELECT u.*, sc.name AS sub_city_name, sc.code AS sub_city_code
                FROM ({string.Join(" UNION ALL ", unions)}) u
                LEFT JOIN sub_cities sc ON sc.id = u.sub_city_id
                ORDER BY u.created_at DESC
                LIMIT 500";

            try
            {
                Receipts     = db.Query<dynamic>(sql, param).ToList();
                TotalCount   = Receipts.Count;
                TotalKg      = Receipts.Sum(r => (decimal)(r.kilogram  ?? 0m));
                TotalAmount  = Receipts.Sum(r => (decimal)(r.amount    ?? 0m));
            }
            catch { }
        }
    }
}
