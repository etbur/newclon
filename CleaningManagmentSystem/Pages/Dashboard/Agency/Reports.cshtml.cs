using CleaningManagmentSystem.Models;
using Dapper;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using MySqlConnector;

namespace CleaningManagmentSystem.Pages.Dashboard.Agency
{
    public class ReportsModel : PageModel
    {
        private readonly string _cs;
        public ReportsModel(IConfiguration cfg)
            => _cs = cfg.GetConnectionString("DefaultConnection") ?? "";

        [BindProperty(SupportsGet = true)] public string? DateFrom { get; set; }
        [BindProperty(SupportsGet = true)] public string? DateTo   { get; set; }
        [BindProperty(SupportsGet = true)] public int?    SubCityId { get; set; }

        public List<dynamic> SubCities { get; set; } = new();

        // Overall KPIs
        public int     TotalTransactions { get; set; }
        public decimal TotalKg           { get; set; }
        public decimal TotalGross        { get; set; }
        public decimal TotalLandfill     { get; set; }
        public decimal TotalServiceFee   { get; set; }
        public decimal TotalNetPayable   { get; set; }
        public decimal TotalPaidAmount   { get; set; }
        public decimal TotalBilledAmount { get; set; }

        // Stream Summaries
        public List<StreamSummary> StreamSummaries { get; set; } = new();

        // Sub-City Breakdown (from transport_requests + linked/sub-city data)
        public List<dynamic> SubCityBreakdown { get; set; } = new();

        // Top Payees (Mahberat + Private + Outsource)
        public List<EntitySummary> TopEntities { get; set; } = new();

        // Monthly Trend (last 6 months)
        public List<MonthlyPoint> MonthlyTrend { get; set; } = new();

        public class StreamSummary
        {
            public string  Stream      { get; set; } = "";
            public int     BilledCount { get; set; }
            public int     PaidCount   { get; set; }
            public decimal TotalKg     { get; set; }
            public decimal Gross       { get; set; }
            public decimal Deductions  { get; set; }
            public decimal NetPayable  { get; set; }
            public decimal PaidAmount  { get; set; }
        }

        public class EntitySummary
        {
            public string  Name        { get; set; } = "";
            public string  Category    { get; set; } = "";
            public string  Wereda      { get; set; } = "—";
            public int     Count       { get; set; }
            public int     BilledCount { get; set; }
            public int     PaidCount   { get; set; }
            public decimal TotalKg     { get; set; }
            public decimal NetAmount   { get; set; }
        }

        public class MonthlyPoint
        {
            public string  MonthLabel { get; set; } = "";
            public decimal Kg         { get; set; }
            public decimal NetAmount  { get; set; }
        }

        public void OnGet()
        {
            var role = HttpContext.Session.GetString("UserRole");
            if (string.IsNullOrEmpty(role) ||
                (!RoleHelper.IsAgencyRole(role) && !RoleHelper.IsDevAdmin(role) && !role.Equals("superadmin", StringComparison.OrdinalIgnoreCase)))
            {
                Response.Redirect("/Login");
                return;
            }

            if (string.IsNullOrEmpty(DateFrom))
                DateFrom = new DateTime(DateTime.Now.Year, DateTime.Now.Month, 1).ToString("yyyy-MM-dd");
            if (string.IsNullOrEmpty(DateTo))
                DateTo = DateTime.Now.ToString("yyyy-MM-dd");

            using var db = new MySqlConnection(_cs);

            try
            {
                SubCities = db.Query<dynamic>(
                    "SELECT id, name, code FROM sub_cities WHERE is_active=1 ORDER BY name").ToList();
            }
            catch { }

            decimal mahRate = 1.7m, landfillRate = 0.02m, servicePct = 1m, agOsRate = 0m;
            try
            {
                var sysSettings = Services.SystemSettingsHelper.GetSubmissionAndLandfillSettings(db);
                landfillRate = sysSettings.LandfillFeePerKg;

                var mr = db.QueryFirstOrDefault<string>("SELECT setting_value FROM system_settings WHERE setting_key='DefaultPricePerKg' LIMIT 1");
                if (decimal.TryParse(mr, System.Globalization.NumberStyles.Any, System.Globalization.CultureInfo.InvariantCulture, out var mVal) && mVal > 0) mahRate = mVal;

                var sf = db.QueryFirstOrDefault<string>("SELECT setting_value FROM system_settings WHERE setting_key='Mahberat_ServiceFeePct' LIMIT 1");
                if (decimal.TryParse(sf, System.Globalization.NumberStyles.Any, System.Globalization.CultureInfo.InvariantCulture, out var sVal) && sVal >= 0) servicePct = sVal;

                var osr = db.QueryFirstOrDefault<string>("SELECT setting_value FROM system_settings WHERE setting_key='AgencyOutsourceLoadRatePerKg' LIMIT 1");
                if (decimal.TryParse(osr, System.Globalization.NumberStyles.Any, System.Globalization.CultureInfo.InvariantCulture, out var oVal) && oVal >= 0) agOsRate = oVal;
            }
            catch { }

            var df = DateFrom;
            var dt = DateTo + " 23:59:59";
            var entities = new List<EntitySummary>();

            // 1. Mahberat (staff_receipts)
            var mahStream = new StreamSummary { Stream = "Mahberat" };
            try
            {
                var mahRows = db.Query<dynamic>(@"
                    SELECT COALESCE(NULLIF(TRIM(sr.mahberat_name),''), m.name, 'Mahberat') AS entity_name,
                           COALESCE(sr.wereda_name,'—') AS wereda_name,
                           sr.status,
                           COALESCE(sr.kilogram,0) AS kg,
                           ROUND(COALESCE(sr.kilogram,0) * @MahRate, 2) AS gross,
                           ROUND(COALESCE(sr.kilogram,0) * @Landfill, 2) AS landfill,
                           ROUND(COALESCE(sr.kilogram,0) * @MahRate * (@Svc / 100), 2) AS service_fee,
                           ROUND((COALESCE(sr.kilogram,0) * @MahRate) - (COALESCE(sr.kilogram,0) * @Landfill) - (COALESCE(sr.kilogram,0) * @MahRate * (@Svc / 100)), 2) AS net
                    FROM staff_receipts sr
                    LEFT JOIN mahberats m ON m.id = sr.mahberat_id
                    WHERE sr.status IN ('Billed','Paid','Closed')
                      AND COALESCE(sr.receipt_date, sr.created_at) BETWEEN @Df AND @Dt",
                    new { MahRate = mahRate, Landfill = landfillRate, Svc = servicePct, Df = df, Dt = dt }).ToList();

                foreach (var r in mahRows)
                {
                    bool isBilled = (string)(r.status ?? "") == "Billed";
                    decimal kg = (decimal)(r.kg ?? 0m);
                    decimal gross = (decimal)(r.gross ?? 0m);
                    decimal lf = (decimal)(r.landfill ?? 0m);
                    decimal sf = (decimal)(r.service_fee ?? 0m);
                    decimal net = (decimal)(r.net ?? 0m);

                    if (isBilled) mahStream.BilledCount++; else { mahStream.PaidCount++; mahStream.PaidAmount += net; }
                    mahStream.TotalKg += kg;
                    mahStream.Gross += gross;
                    mahStream.Deductions += (lf + sf);
                    mahStream.NetPayable += net;

                    TotalLandfill += lf;
                    TotalServiceFee += sf;
                }

                entities.AddRange(mahRows
                    .GroupBy(r => (string)(r.entity_name ?? "Mahberat"), StringComparer.OrdinalIgnoreCase)
                    .Select(g => new EntitySummary
                    {
                        Name = g.Key,
                        Category = "Mahberat",
                        Wereda = g.Select(x => (string)(x.wereda_name ?? "—")).FirstOrDefault(w => !string.IsNullOrWhiteSpace(w)) ?? "—",
                        Count = g.Count(),
                        BilledCount = g.Count(x => (string)(x.status ?? "") == "Billed"),
                        PaidCount = g.Count(x => (string)(x.status ?? "") != "Billed"),
                        TotalKg = g.Sum(x => (decimal)(x.kg ?? 0m)),
                        NetAmount = g.Sum(x => (decimal)(x.net ?? 0m))
                    }));
            }
            catch { }
            StreamSummaries.Add(mahStream);

            // 2. Private Company (private_company_receipts)
            var priStream = new StreamSummary { Stream = "Private Company" };
            try
            {
                var priRows = db.Query<dynamic>(@"
                    SELECT COALESCE(NULLIF(TRIM(pr.company_name),''), pc.company_name, 'Private Company') AS entity_name,
                           COALESCE(pr.wereda_name,'—') AS wereda_name,
                           pr.status,
                           COALESCE(pr.kilogram,0) AS kg,
                           ROUND(COALESCE(pr.kilogram,0) * COALESCE(NULLIF(pr.price,0), @MahRate), 2) AS gross,
                           ROUND(COALESCE(pr.kilogram,0) * @Landfill, 2) AS landfill,
                           ROUND((COALESCE(pr.kilogram,0) * COALESCE(NULLIF(pr.price,0), @MahRate)) - (COALESCE(pr.kilogram,0) * @Landfill), 2) AS net
                    FROM private_company_receipts pr
                    LEFT JOIN private_cleaning_companies pc ON pc.id = pr.company_id
                    WHERE pr.status IN ('Billed','Paid','Closed')
                      AND COALESCE(pr.receipt_date, pr.created_at) BETWEEN @Df AND @Dt",
                    new { MahRate = mahRate, Landfill = landfillRate, Df = df, Dt = dt }).ToList();

                foreach (var r in priRows)
                {
                    bool isBilled = (string)(r.status ?? "") == "Billed";
                    decimal kg = (decimal)(r.kg ?? 0m);
                    decimal gross = (decimal)(r.gross ?? 0m);
                    decimal lf = (decimal)(r.landfill ?? 0m);
                    decimal net = (decimal)(r.net ?? 0m);

                    if (isBilled) priStream.BilledCount++; else { priStream.PaidCount++; priStream.PaidAmount += net; }
                    priStream.TotalKg += kg;
                    priStream.Gross += gross;
                    priStream.Deductions += lf;
                    priStream.NetPayable += net;

                    TotalLandfill += lf;
                }

                entities.AddRange(priRows
                    .GroupBy(r => (string)(r.entity_name ?? "Private Company"), StringComparer.OrdinalIgnoreCase)
                    .Select(g => new EntitySummary
                    {
                        Name = g.Key,
                        Category = "Private Company",
                        Wereda = g.Select(x => (string)(x.wereda_name ?? "—")).FirstOrDefault(w => !string.IsNullOrWhiteSpace(w)) ?? "—",
                        Count = g.Count(),
                        BilledCount = g.Count(x => (string)(x.status ?? "") == "Billed"),
                        PaidCount = g.Count(x => (string)(x.status ?? "") != "Billed"),
                        TotalKg = g.Sum(x => (decimal)(x.kg ?? 0m)),
                        NetAmount = g.Sum(x => (decimal)(x.net ?? 0m))
                    }));
            }
            catch { }
            StreamSummaries.Add(priStream);

            // 3. Outsource (outsource_receipts)
            var outStream = new StreamSummary { Stream = "Outsource" };
            try
            {
                var outRows = db.Query<dynamic>(@"
                    SELECT COALESCE(NULLIF(TRIM(r.company_name),''), oc.company_name, 'Outsource') AS entity_name,
                           COALESCE(NULLIF(TRIM(tr.pickup_location),''), r.wereda_name, '—') AS wereda_name,
                           r.status,
                           COALESCE(r.kilogram,0) AS kg,
                           CASE
                               WHEN rr.id IS NOT NULL THEN ROUND((rr.distance_km * rr.rate_per_km) + (COALESCE(r.kilogram,0) * rr.rate_per_kg) + rr.base_fee, 2)
                               WHEN COALESCE(tr.transport_cost,0) > 0 THEN ROUND(tr.transport_cost, 2)
                               ELSE ROUND(COALESCE(r.kilogram,0) * @OsRate, 2)
                           END AS net
                    FROM outsource_receipts r
                    LEFT JOIN outsource_companies oc ON oc.id = r.company_id
                    LEFT JOIN transport_requests tr ON tr.id = r.transport_request_id
                    LEFT JOIN outsource_route_rates rr ON rr.is_active = 1
                        AND LOWER(TRIM(rr.pickup_location)) = LOWER(TRIM(COALESCE(NULLIF(TRIM(tr.pickup_location),''), r.wereda_name, '')))
                        AND LOWER(TRIM(rr.destination)) = LOWER(TRIM(COALESCE(tr.destination, '')))
                    WHERE r.status IN ('Billed','Paid','Closed')
                      AND COALESCE(r.receipt_date, r.created_at) BETWEEN @Df AND @Dt",
                    new { OsRate = agOsRate, Df = df, Dt = dt }).ToList();

                foreach (var r in outRows)
                {
                    bool isBilled = (string)(r.status ?? "") == "Billed";
                    decimal kg = (decimal)(r.kg ?? 0m);
                    decimal net = (decimal)(r.net ?? 0m);

                    if (isBilled) outStream.BilledCount++; else { outStream.PaidCount++; outStream.PaidAmount += net; }
                    outStream.TotalKg += kg;
                    outStream.Gross += net;
                    outStream.NetPayable += net;
                }

                entities.AddRange(outRows
                    .GroupBy(r => (string)(r.entity_name ?? "Outsource"), StringComparer.OrdinalIgnoreCase)
                    .Select(g => new EntitySummary
                    {
                        Name = g.Key,
                        Category = "Outsource",
                        Wereda = g.Select(x => (string)(x.wereda_name ?? "—")).FirstOrDefault(w => !string.IsNullOrWhiteSpace(w)) ?? "—",
                        Count = g.Count(),
                        BilledCount = g.Count(x => (string)(x.status ?? "") == "Billed"),
                        PaidCount = g.Count(x => (string)(x.status ?? "") != "Billed"),
                        TotalKg = g.Sum(x => (decimal)(x.kg ?? 0m)),
                        NetAmount = g.Sum(x => (decimal)(x.net ?? 0m))
                    }));
            }
            catch { }
            StreamSummaries.Add(outStream);

            // 4. Direct Transport (transport_requests not linked to staff/outsource receipts)
            var trStream = new StreamSummary { Stream = "Direct Transport" };
            try
            {
                var trCond = new List<string> {
                    "tr.status IN ('Paid','AgencyFinalPayment','Closed')",
                    "NOT EXISTS (SELECT 1 FROM staff_receipts sr WHERE sr.transport_request_id = tr.id)",
                    "NOT EXISTS (SELECT 1 FROM outsource_receipts os WHERE os.transport_request_id = tr.id)",
                    "tr.created_at BETWEEN @Df AND @Dt"
                };
                var trParam = new DynamicParameters();
                trParam.Add("Df", df);
                trParam.Add("Dt", dt);
                if (SubCityId.HasValue && SubCityId > 0)
                {
                    trCond.Add("tr.sub_city_id = @ScId");
                    trParam.Add("ScId", SubCityId.Value);
                }

                var trRows = db.Query<dynamic>($@"
                    SELECT tr.status,
                           COALESCE(tr.actual_kilogram, 0) AS kg,
                           COALESCE(tr.transport_cost, 0) AS net
                    FROM transport_requests tr
                    WHERE {string.Join(" AND ", trCond)}", trParam).ToList();

                foreach (var r in trRows)
                {
                    bool isPending = (string)(r.status ?? "") == "Paid";
                    decimal kg = (decimal)(r.kg ?? 0m);
                    decimal net = (decimal)(r.net ?? 0m);

                    if (isPending) trStream.BilledCount++; else { trStream.PaidCount++; trStream.PaidAmount += net; }
                    trStream.TotalKg += kg;
                    trStream.Gross += net;
                    trStream.NetPayable += net;
                }

                // Sub-city breakdown across all transport_requests in period
                SubCityBreakdown = db.Query<dynamic>($@"
                    SELECT COALESCE(sc.name, 'Unassigned') AS sub_city_name,
                           COALESCE(sc.code, '—') AS sub_city_code,
                           COUNT(*) AS total_trips,
                           SUM(CASE WHEN tr.status = 'Paid' THEN 1 ELSE 0 END) AS pending_count,
                           SUM(CASE WHEN tr.status IN ('AgencyFinalPayment','Closed') THEN 1 ELSE 0 END) AS closed_count,
                           COALESCE(SUM(tr.actual_kilogram), 0) AS total_kg,
                           COALESCE(SUM(tr.transport_cost), 0) AS total_cost
                    FROM transport_requests tr
                    LEFT JOIN sub_cities sc ON sc.id = tr.sub_city_id
                    WHERE tr.status IN ('Paid','AgencyFinalPayment','Closed')
                      AND tr.created_at BETWEEN @Df AND @Dt
                      {(SubCityId.HasValue && SubCityId > 0 ? "AND tr.sub_city_id = @ScId" : "")}
                    GROUP BY sc.id, sc.name, sc.code
                    ORDER BY total_cost DESC", trParam).ToList();
            }
            catch { }
            StreamSummaries.Add(trStream);

            // Totals
            TotalTransactions = StreamSummaries.Sum(s => s.BilledCount + s.PaidCount);
            TotalKg           = StreamSummaries.Sum(s => s.TotalKg);
            TotalGross        = StreamSummaries.Sum(s => s.Gross);
            TotalNetPayable   = StreamSummaries.Sum(s => s.NetPayable);
            TotalPaidAmount   = StreamSummaries.Sum(s => s.PaidAmount);
            TotalBilledAmount = TotalNetPayable - TotalPaidAmount;

            TopEntities = entities
                .OrderByDescending(e => e.NetAmount)
                .Take(25)
                .ToList();

            // 5. Monthly Trend (last 6 months across Mahberat, Private & Outsource)
            try
            {
                var trendRows = db.Query<dynamic>(@"
                    SELECT ym, MIN(lbl) AS lbl, SUM(kg) AS kg, SUM(net) AS net
                    FROM (
                        SELECT DATE_FORMAT(COALESCE(receipt_date, created_at), '%Y-%m') AS ym,
                               DATE_FORMAT(COALESCE(receipt_date, created_at), '%b %Y') AS lbl,
                               COALESCE(kilogram, 0) AS kg,
                               ROUND((COALESCE(kilogram,0)*@MahRate) - (COALESCE(kilogram,0)*@Landfill) - (COALESCE(kilogram,0)*@MahRate*(@Svc/100)), 2) AS net
                        FROM staff_receipts
                        WHERE status IN ('Billed','Paid','Closed')
                          AND COALESCE(receipt_date, created_at) >= DATE_SUB(CURDATE(), INTERVAL 6 MONTH)

                        UNION ALL

                        SELECT DATE_FORMAT(COALESCE(receipt_date, created_at), '%Y-%m') AS ym,
                               DATE_FORMAT(COALESCE(receipt_date, created_at), '%b %Y') AS lbl,
                               COALESCE(kilogram, 0) AS kg,
                               ROUND((COALESCE(kilogram,0)*COALESCE(NULLIF(price,0), @MahRate)) - (COALESCE(kilogram,0)*@Landfill), 2) AS net
                        FROM private_company_receipts
                        WHERE status IN ('Billed','Paid','Closed')
                          AND COALESCE(receipt_date, created_at) >= DATE_SUB(CURDATE(), INTERVAL 6 MONTH)

                        UNION ALL

                        SELECT DATE_FORMAT(COALESCE(r.receipt_date, r.created_at), '%Y-%m') AS ym,
                               DATE_FORMAT(COALESCE(r.receipt_date, r.created_at), '%b %Y') AS lbl,
                               COALESCE(r.kilogram, 0) AS kg,
                               CASE
                                   WHEN rr.id IS NOT NULL THEN ROUND((rr.distance_km*rr.rate_per_km) + (COALESCE(r.kilogram,0)*rr.rate_per_kg) + rr.base_fee, 2)
                                   WHEN COALESCE(tr.transport_cost,0) > 0 THEN ROUND(tr.transport_cost, 2)
                                   ELSE ROUND(COALESCE(r.kilogram,0)*@OsRate, 2)
                               END AS net
                        FROM outsource_receipts r
                        LEFT JOIN transport_requests tr ON tr.id = r.transport_request_id
                        LEFT JOIN outsource_route_rates rr ON rr.is_active = 1
                            AND LOWER(TRIM(rr.pickup_location)) = LOWER(TRIM(COALESCE(NULLIF(TRIM(tr.pickup_location),''), r.wereda_name, '')))
                            AND LOWER(TRIM(rr.destination)) = LOWER(TRIM(COALESCE(tr.destination, '')))
                        WHERE r.status IN ('Billed','Paid','Closed')
                          AND COALESCE(r.receipt_date, r.created_at) >= DATE_SUB(CURDATE(), INTERVAL 6 MONTH)
                    ) t
                    GROUP BY ym
                    ORDER BY ym ASC",
                    new { MahRate = mahRate, Landfill = landfillRate, Svc = servicePct, OsRate = agOsRate }).ToList();

                foreach (var t in trendRows)
                {
                    MonthlyTrend.Add(new MonthlyPoint
                    {
                        MonthLabel = (string)(t.lbl ?? t.ym ?? ""),
                        Kg = (decimal)(t.kg ?? 0m),
                        NetAmount = (decimal)(t.net ?? 0m)
                    });
                }
            }
            catch { }
        }
    }
}
