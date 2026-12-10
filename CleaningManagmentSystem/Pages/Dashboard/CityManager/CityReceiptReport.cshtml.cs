using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using MySqlConnector;
using Dapper;

namespace CleaningManagmentSystem.Pages.Dashboard.CityManager
{
    public class CityReceiptReportModel : PageModel
    {
        private readonly string _cs;
        public CityReceiptReportModel(IConfiguration cfg)
            => _cs = cfg.GetConnectionString("DefaultConnection") ?? "";

        // ── Filters ─────────────────────────────────────────────────────────
        [BindProperty(SupportsGet = true)] public string? DateFrom  { get; set; }
        [BindProperty(SupportsGet = true)] public string? DateTo    { get; set; }
        [BindProperty(SupportsGet = true)] public int?    SubCityId { get; set; }
        [BindProperty(SupportsGet = true)] public string? Type      { get; set; } // Mahberat|Outsource|Private

        // ── City-level KPIs ──────────────────────────────────────────────────
        public int     TotalReceipts  { get; set; }
        public decimal TotalKg        { get; set; }
        public decimal TotalAmount    { get; set; }
        public int     TotalApproved  { get; set; }
        public int     TotalPaid      { get; set; }
        public int     TotalRejected  { get; set; }

        // ── Type-level KPIs ──────────────────────────────────────────────────
        public int     MahberatCount  { get; set; }
        public decimal MahberatKg     { get; set; }
        public decimal MahberatAmount { get; set; }
        public int     OutsourceCount { get; set; }
        public decimal OutsourceKg    { get; set; }
        public decimal OutsourceAmount{ get; set; }
        public int     PrivateCount   { get; set; }
        public decimal PrivateKg      { get; set; }
        public decimal PrivateAmount  { get; set; }

        // ── Per-sub-city breakdown ───────────────────────────────────────────
        public List<dynamic> SubCityRows   { get; set; } = new();

        // ── Top wereda collectors ────────────────────────────────────────────
        public List<dynamic> TopWeredas    { get; set; } = new();

        // ── Top drivers ──────────────────────────────────────────────────────
        public List<dynamic> TopDrivers    { get; set; } = new();

        // ── Sub-cities for filter dropdown ───────────────────────────────────
        public List<dynamic> SubCities     { get; set; } = new();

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

            // Default: last 30 days
            if (string.IsNullOrEmpty(DateFrom))
                DateFrom = DateTime.Now.AddDays(-30).ToString("yyyy-MM-dd");
            if (string.IsNullOrEmpty(DateTo))
                DateTo = DateTime.Now.ToString("yyyy-MM-dd");

            using var db = new MySqlConnection(_cs);

            try
            {
                SubCities = db.Query<dynamic>(
                    "SELECT id, name, code FROM sub_cities WHERE is_active=1 ORDER BY name"
                ).ToList();
            }
            catch { }

            // Shared filter params
            var p = new DynamicParameters();
            p.Add("From", DateFrom);
            p.Add("To",   DateTo);
            int? scId = (SubCityId.HasValue && SubCityId > 0) ? SubCityId : null;
            if (scId.HasValue) p.Add("ScId", scId.Value);

            bool showAll       = string.IsNullOrEmpty(Type);
            bool showMahberat  = showAll || Type == "Mahberat";
            bool showOutsource = showAll || Type == "Outsource";
            bool showPrivate   = showAll || Type == "Private";

            // Helper: build WHERE fragment for each table
            static string BuildWhere(bool hasScId, string scIdCol = "sub_city_id")
                => "WHERE receipt_date >= @From AND receipt_date <= @To"
                   + (hasScId ? $" AND {scIdCol} = @ScId" : "");

            string mWhere = BuildWhere(scId.HasValue);
            string oWhere = BuildWhere(scId.HasValue, "IFNULL(sub_city_id,0)");
            string prWhere= BuildWhere(scId.HasValue, "IFNULL(sub_city_id,0)");

            // ── City-level aggregates per type ────────────────────────────────
            if (showMahberat)
            {
                try
                {
                    var r = db.QueryFirstOrDefault<dynamic>($@"
                        SELECT COUNT(*) AS cnt,
                               COALESCE(SUM(kilogram),0)         AS kg,
                               COALESCE(SUM(kilogram*price),0)   AS amt,
                               SUM(CASE WHEN status='Approved' THEN 1 ELSE 0 END) AS approved,
                               SUM(CASE WHEN status IN ('Paid','SubCityFinancePaid','Billed','FinalPaid') THEN 1 ELSE 0 END) AS paid,
                               SUM(CASE WHEN status='Rejected' THEN 1 ELSE 0 END) AS rejected
                        FROM staff_receipts {mWhere}", p);
                    if (r != null)
                    {
                        MahberatCount  = (int)r.cnt;
                        MahberatKg     = (decimal)r.kg;
                        MahberatAmount = (decimal)r.amt;
                        TotalApproved += (int)r.approved;
                        TotalPaid     += (int)r.paid;
                        TotalRejected += (int)r.rejected;
                    }
                }
                catch { }
            }

            if (showOutsource)
            {
                try
                {
                    var r = db.QueryFirstOrDefault<dynamic>($@"
                        SELECT COUNT(*) AS cnt,
                               COALESCE(SUM(kilogram),0)         AS kg,
                               COALESCE(SUM(kilogram*price),0)   AS amt,
                               SUM(CASE WHEN status='Approved' THEN 1 ELSE 0 END) AS approved,
                               SUM(CASE WHEN status IN ('Paid','SubCityFinancePaid','Billed','FinalPaid') THEN 1 ELSE 0 END) AS paid,
                               SUM(CASE WHEN status='Rejected' THEN 1 ELSE 0 END) AS rejected
                        FROM outsource_receipts {oWhere}", p);
                    if (r != null)
                    {
                        OutsourceCount  = (int)r.cnt;
                        OutsourceKg     = (decimal)r.kg;
                        OutsourceAmount = (decimal)r.amt;
                        TotalApproved  += (int)r.approved;
                        TotalPaid      += (int)r.paid;
                        TotalRejected  += (int)r.rejected;
                    }
                }
                catch { }
            }

            if (showPrivate)
            {
                try
                {
                    var r = db.QueryFirstOrDefault<dynamic>($@"
                        SELECT COUNT(*) AS cnt,
                               COALESCE(SUM(kilogram),0)         AS kg,
                               COALESCE(SUM(kilogram*price),0)   AS amt,
                               SUM(CASE WHEN status='Approved' THEN 1 ELSE 0 END) AS approved,
                               SUM(CASE WHEN status IN ('Paid','SubCityFinancePaid','Billed','FinalPaid') THEN 1 ELSE 0 END) AS paid,
                               SUM(CASE WHEN status='Rejected' THEN 1 ELSE 0 END) AS rejected
                        FROM private_company_receipts {prWhere}", p);
                    if (r != null)
                    {
                        PrivateCount  = (int)r.cnt;
                        PrivateKg     = (decimal)r.kg;
                        PrivateAmount = (decimal)r.amt;
                        TotalApproved+= (int)r.approved;
                        TotalPaid    += (int)r.paid;
                        TotalRejected+= (int)r.rejected;
                    }
                }
                catch { }
            }

            TotalReceipts = MahberatCount + OutsourceCount + PrivateCount;
            TotalKg       = MahberatKg    + OutsourceKg    + PrivateKg;
            TotalAmount   = MahberatAmount+ OutsourceAmount + PrivateAmount;

            // ── Per-sub-city breakdown (Mahberat only carries sub_city_id reliably) ──
            try
            {
                SubCityRows = db.Query<dynamic>(@"
                    SELECT sc.name AS sub_city_name, sc.code,
                           COUNT(sr.id)                        AS total,
                           COALESCE(SUM(sr.kilogram),0)        AS total_kg,
                           COALESCE(SUM(sr.kilogram*sr.price),0) AS total_amount,
                           SUM(CASE WHEN sr.status IN ('Registered','Pending') THEN 1 ELSE 0 END)  AS registered,
                           SUM(CASE WHEN sr.status='Approved'  THEN 1 ELSE 0 END)                  AS approved,
                           SUM(CASE WHEN sr.status IN ('Paid','SubCityFinancePaid','Billed','FinalPaid') THEN 1 ELSE 0 END) AS paid,
                           SUM(CASE WHEN sr.status='Rejected'  THEN 1 ELSE 0 END)                  AS rejected
                    FROM sub_cities sc
                    LEFT JOIN staff_receipts sr
                        ON sr.sub_city_id = sc.id
                        AND sr.receipt_date >= @From
                        AND sr.receipt_date <= @To
                    WHERE sc.is_active = 1
                    GROUP BY sc.id, sc.name, sc.code
                    ORDER BY total_amount DESC", p).ToList();
            }
            catch { }

            // ── Top 10 weredas by KG (Mahberat) ──────────────────────────────
            try
            {
                TopWeredas = db.Query<dynamic>($@"
                    SELECT sr.wereda_name,
                           COALESCE(sc.name,'—') AS sub_city_name,
                           COUNT(*)              AS receipts,
                           COALESCE(SUM(sr.kilogram),0)          AS total_kg,
                           COALESCE(SUM(sr.kilogram*sr.price),0) AS total_amount
                    FROM staff_receipts sr
                    LEFT JOIN sub_cities sc ON sc.id = sr.sub_city_id
                    {mWhere}
                      AND sr.wereda_name IS NOT NULL AND sr.wereda_name != ''
                    GROUP BY sr.wereda_name, sc.name
                    ORDER BY total_kg DESC
                    LIMIT 10", p).ToList();
            }
            catch { }

            // ── Top 10 drivers by KG (all types, UNION) ───────────────────────
            try
            {
                var unions = new List<string>();
                if (showMahberat)
                    unions.Add($"SELECT driver_name, kilogram, kilogram*price AS amt FROM staff_receipts {mWhere} AND driver_name IS NOT NULL AND driver_name != ''");
                if (showOutsource)
                    unions.Add($"SELECT driver_name, kilogram, kilogram*price AS amt FROM outsource_receipts {oWhere} AND driver_name IS NOT NULL AND driver_name != ''");
                if (showPrivate)
                    unions.Add($"SELECT driver_name, kilogram, kilogram*price AS amt FROM private_company_receipts {prWhere} AND driver_name IS NOT NULL AND driver_name != ''");

                if (unions.Count > 0)
                {
                    TopDrivers = db.Query<dynamic>($@"
                        SELECT driver_name,
                               COUNT(*)           AS receipts,
                               SUM(kilogram)      AS total_kg,
                               SUM(amt)           AS total_amount
                        FROM ({string.Join(" UNION ALL ", unions)}) u
                        GROUP BY driver_name
                        ORDER BY total_kg DESC
                        LIMIT 10", p).ToList();
                }
            }
            catch { }
        }
    }
}
