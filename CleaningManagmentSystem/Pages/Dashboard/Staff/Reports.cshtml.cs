using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using MySqlConnector;
using Dapper;
using CleaningManagmentSystem.Models;

namespace CleaningManagmentSystem.Pages.Dashboard.Staff
{
    public class ReportsModel : PageModel
    {
        private readonly string _cs;

        // ── Filters ──────────────────────────────────────────────────────────
        [BindProperty(SupportsGet=true)] public string? FilterType       { get; set; }
        [BindProperty(SupportsGet=true)] public string? FilterStatus     { get; set; }
        [BindProperty(SupportsGet=true)] public int?    FilterWeredaId   { get; set; }
        [BindProperty(SupportsGet=true)] public int?    FilterMahberatId { get; set; }
        [BindProperty(SupportsGet=true)] public string? FilterStartDate  { get; set; }
        [BindProperty(SupportsGet=true)] public string? FilterEndDate    { get; set; }
        [BindProperty(SupportsGet=true)] public string? ActiveTab            { get; set; }
        [BindProperty(SupportsGet=true)] public bool    UseDateFilter        { get; set; }
        [BindProperty(SupportsGet=true)] public bool    OnlyWithReceipts     { get; set; }
        [BindProperty(SupportsGet=true)] public int?    FilterSubCityId      { get; set; }
        [BindProperty(SupportsGet=true)] public string? FilterDriverCategory  { get; set; }
        [BindProperty(SupportsGet=true)] public string? FilterVehicleCategory  { get; set; }
        [BindProperty(SupportsGet=true)] public string? FilterOutsourceCompany { get; set; }
        [BindProperty(SupportsGet=true)] public string? OutsourceView          { get; set; }
        [BindProperty(SupportsGet=true)] public string? SearchQuery            { get; set; }

        // ── Dropdown data ─────────────────────────────────────────────────────
        public List<dynamic> WeredasDrop   { get; set; } = new();
        public List<dynamic> MahberatsDrop { get; set; } = new();
        public List<dynamic> SubCitiesDrop { get; set; } = new();

        // ── Overview ──────────────────────────────────────────────────────────
        public List<ChartPoint>              MonthlyKgChart    { get; set; } = new();
        public List<ChartPoint>              MonthlyAmtChart   { get; set; } = new();
        public List<dynamic>                 TopDrivers        { get; set; } = new();
        public List<dynamic>                 TopWeredas        { get; set; } = new();
        public List<OverviewSourceBreakdown> OvSourceBreakdown { get; set; } = new();
        public List<OverviewStatusRow>       OvReceiptStatuses { get; set; } = new();
        public List<dynamic>                 OvRecentReceipts  { get; set; } = new();
        public List<dynamic>                 OvDriverCats      { get; set; } = new();
        public decimal OvRatePerKg       { get; set; } = 2.018m;
        public decimal OvLandfillRate    { get; set; } = 0.02m;
        public int     OvReceiptTotal    { get; set; }
        public decimal OvTotalKg         { get; set; }
        public decimal OvTotalTons       => Math.Round(OvTotalKg / 1000m, 2);
        public decimal OvTotalEtb        { get; set; }
        public decimal OvGrossPayment    { get; set; }
        public decimal OvLandfillFee     { get; set; }
        public decimal OvNetPayment      { get; set; }
        public int     OvWerCount        { get; set; }
        public int     OvMahCount        { get; set; }
        public int     OvOutCount        { get; set; }
        public int     OvPriCount        { get; set; }
        public int     OvDrvTotal        { get; set; }
        public int     OvDrvActive       { get; set; }
        public int     OvVehTotal        { get; set; }
        public int     OvVehAvail        { get; set; }
        public int     OvVehAssigned     { get; set; }
        public int     OvVehMaint        { get; set; }
        public int     OvTransTotal      { get; set; }
        public int     OvTransPending    { get; set; }
        public int     OvTransApproved   { get; set; }
        public int     OvTransPaid       { get; set; }
        public decimal OvTransCost       { get; set; }
        public int     OvEmpTotal        { get; set; }
        public int     OvEmpLeavePending { get; set; }
        public int     OvTaskTotal       { get; set; }
        public int     OvTaskPending     { get; set; }
        public int     OvTaskDone        { get; set; }

        // ── Receipts ──────────────────────────────────────────────────────────
        public List<dynamic> Receipts     { get; set; } = new();
        public int     TotalCount         { get; set; }
        public decimal TotalKg            { get; set; }
        public decimal TotalTons          => Math.Round(TotalKg / 1000m, 2);
        public decimal TotalAmount        { get; set; }
        public decimal TotalLandfillFee   => Math.Round(TotalKg * OvLandfillRate, 2);
        public decimal TotalNetAmount     => Math.Round(TotalAmount - TotalLandfillFee, 2);
        public int     TotalApproved      { get; set; }
        public int     TotalPending       { get; set; }
        public int     TotalRejected      { get; set; }
        public int     TotalPaid          { get; set; }
        public List<ChartPoint> DailyKgChart     { get; set; } = new();
        public List<ChartPoint> DailyAmountChart { get; set; } = new();

        // ── Transport ─────────────────────────────────────────────────────────
        public List<dynamic> TransportRequests { get; set; } = new();
        public int     TrTotal    { get; set; }
        public int     TrPending  { get; set; }
        public int     TrComplete { get; set; }
        public decimal TrTotalCost{ get; set; }

        // ── Weredas ───────────────────────────────────────────────────────────
        public List<PaymentSummaryRow> WeredasList { get; set; } = new();
        public List<OutsourceTripRow>  WeredaTrips { get; set; } = new();
        public int     WerTotal         { get; set; }
        public int     WerActive        { get; set; }
        public decimal WerRatePerKg     { get; set; } = 2.018m;
        public decimal WerLandfillRate  { get; set; } = 0.02m;
        public decimal WerTotalKg       { get; set; }
        public int     WerTotalTrips    { get; set; }
        public decimal WerTotalGross    { get; set; }
        public decimal WerTotalPenalty  { get; set; }
        public decimal WerTotalLandfill { get; set; }
        public decimal WerTotalNet      { get; set; }
        public int     WerTotalMembers  { get; set; }

        // ── Mahberats ─────────────────────────────────────────────────────────
        public List<PaymentSummaryRow> MahberatsList { get; set; } = new();
        public List<OutsourceTripRow>  MahberatTrips { get; set; } = new();
        public int     MahTotal           { get; set; }
        public int     MahActive          { get; set; }
        public decimal MahRatePerKg       { get; set; } = 2.018m;
        public decimal MahLandfillRate    { get; set; } = 0.02m;
        public decimal MahTotalKg         { get; set; }
        public int     MahTotalTrips      { get; set; }
        public decimal MahTotalGross      { get; set; }
        public decimal MahTotalPenalty    { get; set; }
        public decimal MahTotalLandfill   { get; set; }
        public decimal MahTotalNet        { get; set; }
        public int     MahTotalMembers    { get; set; }
        public decimal SavedPenaltyFeePct { get; set; } = 0m;
        public decimal SavedServiceFeePct { get; set; } = 2m;
        public decimal SavedPenaltyEtb    { get; set; } = 0m;
        public decimal LandfillPenaltyPct { get; set; } = 0m;
        public decimal LandfillPenaltyEtb { get; set; } = 0m;
        public Dictionary<string, MahberatPaymentModel.FeeSetting> MahberatFeeOverrides { get; set; } = new(StringComparer.OrdinalIgnoreCase);

        // ── Vehicles ──────────────────────────────────────────────────────────
        public List<VehicleReportRow> VehicleList { get; set; } = new();
        public int     VehTotal      { get; set; }
        public int     VehAvail      { get; set; }
        public int     VehAssigned   { get; set; }
        public int     VehMaint      { get; set; }
        public int     VehGovCount   { get; set; }
        public int     VehMahCount   { get; set; }
        public int     VehOutCount   { get; set; }
        public int     VehPriCount   { get; set; }
        public int     VehOtherCount { get; set; }
        public int     VehTotalTrips { get; set; }
        public decimal VehTotalKg    { get; set; }
        public decimal VehTotalTons  => Math.Round(VehTotalKg / 1000m, 2);
        public decimal VehTotalAmt   { get; set; }
        public decimal VehRatePerKg  { get; set; } = 2.018m;

        // ── Drivers ───────────────────────────────────────────────────────────
        public List<DriverReportRow> DriverList { get; set; } = new();
        public int     DrvTotal      { get; set; }
        public int     DrvActive     { get; set; }
        public int     DrvGovCount   { get; set; }
        public int     DrvMahCount   { get; set; }
        public int     DrvOutCount   { get; set; }
        public int     DrvPriCount   { get; set; }
        public int     DrvOtherCount { get; set; }
        public int     DrvTotalTrips { get; set; }
        public decimal DrvTotalKg    { get; set; }
        public decimal DrvTotalAmt   { get; set; }

        // ── Outsource Companies ───────────────────────────────────────────────
        public List<PaymentSummaryRow> OutsourceList         { get; set; } = new();
        public List<OutsourceTripRow>  OutsourceTrips        { get; set; } = new();
        public List<string>            OutsourceCompanyNames { get; set; } = new();
        public Dictionary<string, dynamic> OutsourceCompanyMeta { get; set; } = new(StringComparer.OrdinalIgnoreCase);
        public string SessionSubCityName { get; set; } = "Yeka Sub-City";
        public int SessionSubCityId => HttpContext.Session.GetInt32("SubCityId") ?? 0;
        public bool IsScopedToSubCity
        {
            get
            {
                var role = (HttpContext.Session.GetString("UserRole") ?? "").Trim().ToLowerInvariant();
                int scId = SessionSubCityId;
                return scId > 0 && !RoleHelper.IsCityWideScope(role, scId);
            }
        }
        public int     OutTotal           { get; set; }
        public int     OutActive          { get; set; }
        public decimal OutRatePerKg       { get; set; } = 2.018m;
        public decimal OutLandfillRate    { get; set; } = 0.02m;
        public decimal OutTotalKg         { get; set; }
        public int     OutTotalTrips      { get; set; }
        public decimal OutTotalGross      { get; set; }
        public decimal OutTotalPenalty    { get; set; }
        public decimal OutTotalLandfill   { get; set; }
        public decimal OutTotalNet        { get; set; }
        public int     OutTotalMembers    { get; set; }

        // ── Private Companies ─────────────────────────────────────────────────
        public List<PaymentSummaryRow> PrivateList { get; set; } = new();
        public int     PriTotal         { get; set; }
        public int     PriActive        { get; set; }
        public decimal PriRatePerKg     { get; set; } = 2.018m;
        public decimal PriLandfillRate  { get; set; } = 0.02m;
        public decimal PriTotalKg       { get; set; }
        public int     PriTotalTrips    { get; set; }
        public decimal PriTotalGross    { get; set; }
        public decimal PriTotalPenalty  { get; set; }
        public decimal PriTotalLandfill { get; set; }
        public decimal PriTotalNet      { get; set; }
        public int     PriTotalMembers  { get; set; }

        // ── Employees ─────────────────────────────────────────────────────────
        public List<dynamic> EmployeeList  { get; set; } = new();
        public List<dynamic> LeaveRequests { get; set; } = new();
        public int EmpTotal   { get; set; }
        public int EmpActive  { get; set; }
        public int LeaveTotal { get; set; }
        public int LeavePend  { get; set; }

        // ── Tasks ─────────────────────────────────────────────────────────────
        public List<dynamic> TasksList    { get; set; } = new();
        public int TaskTotal   { get; set; }
        public int TaskPending { get; set; }
        public int TaskDone    { get; set; }

        // ── Wereda Summary (receipts) ─────────────────────────────────────────
        public List<dynamic> WeredaSummary { get; set; } = new();

        // ── Staff Activity ────────────────────────────────────────────────────
        public List<dynamic> StaffActivity { get; set; } = new();

        public string ErrorMessage   { get; set; } = "";
        public string SuccessMessage { get; set; } = "";

        public ReportsModel(IConfiguration cfg)
            => _cs = cfg.GetConnectionString("DefaultConnection") ?? "";

        private string StartDate => string.IsNullOrWhiteSpace(FilterStartDate)
            ? DateTime.Today.AddMonths(-1).ToString("yyyy-MM-dd") : FilterStartDate!;
        private string EndDate => string.IsNullOrWhiteSpace(FilterEndDate)
            ? DateTime.Today.ToString("yyyy-MM-dd") : FilterEndDate!;

        // ─────────────────────────────────────────────────────────────────────
        public IActionResult OnGet()
        {
            var role = (HttpContext.Session.GetString("UserRole") ?? "").ToLower();
            if (string.IsNullOrEmpty(HttpContext.Session.GetString("UserName")) ||
                !RoleHelper.IsStaffRole(role) && role is not ("manager" or "superadmin" or "hr" or "finance" or "devadmin"))
                return RedirectToPage("/Login");

            var sessSc = HttpContext.Session.GetString("SubCityName");
            if (!string.IsNullOrWhiteSpace(sessSc)) SessionSubCityName = sessSc;

            SuccessMessage = TempData["Success"]?.ToString() ?? "";
            if (TempData["Error"] != null) ErrorMessage = TempData["Error"]!.ToString() ?? "";
            ActiveTab ??= "overview";
            LoadSystemLandfillRate();
            LoadDropdowns();

            switch (ActiveTab)
            {
                case "overview":   LoadOverview(); break;
                case "receipts":   LoadReceipts();    break;
                case "transport":  LoadTransport();   break;
                case "weredas":    LoadWeredasTab();  break;
                case "mahberats":  LoadMahberatsTab();break;
                case "vehicles":   LoadVehiclesTab(); break;
                case "drivers":    LoadDriversTab();  break;
                case "outsource":  LoadOutsourceTab();break;
                case "private":    LoadPrivateTab();  break;
                case "employees":  LoadEmployeesTab();break;
                case "tasks":      LoadTasksTab();    break;
                case "weredasum":  LoadWeredaSummary();LoadWeredaSummaryKpi(); break;
                case "staffact":   LoadStaffActivity();break;
            }
            return Page();
        }

        private void LoadSystemLandfillRate()
        {
            using var db = new MySqlConnection(_cs);
            var lf = Services.SystemSettingsHelper.GetSubmissionAndLandfillSettings(db).LandfillFeePerKg;
            OvLandfillRate  = lf;
            WerLandfillRate = lf;
            MahLandfillRate = lf;
            OutLandfillRate = lf;
            PriLandfillRate = lf;
        }

        // ── CSV exports ───────────────────────────────────────────────────────
        public IActionResult OnPostExportCsv()
        {
            if (!IsAuth()) return RedirectToPage("/Login");
            FilterType      = Request.Form["FilterType"];
            FilterStatus    = Request.Form["FilterStatus"];
            FilterStartDate = Request.Form["FilterStartDate"];
            FilterEndDate   = Request.Form["FilterEndDate"];
            SearchQuery     = Request.Form["SearchQuery"];
            UseDateFilter   = string.Equals(Request.Form["UseDateFilter"], "true", StringComparison.OrdinalIgnoreCase);
            int.TryParse(Request.Form["FilterWeredaId"], out int w); FilterWeredaId = w > 0 ? w : null;
            int.TryParse(Request.Form["FilterMahberatId"], out int m); FilterMahberatId = m > 0 ? m : null;
            LoadSystemLandfillRate();
            LoadReceipts();
            var sb = new System.Text.StringBuilder();
            sb.AppendLine($"#,Type,Receipt#,Wereda,Entity,Driver,Plate,Date,Time,KG,Rate,Gross Total (ETB),Landfill ({OvLandfillRate:0.###}),Net (ETB),Registered By,Status");
            int idx = 0;
            foreach (dynamic r in Receipts)
            {
                idx++;
                decimal kg = (decimal)(r.kilogram ?? 0m), pr = (decimal)(r.price ?? 0m), tot = (decimal)(r.total ?? 0m);
                decimal lf = Math.Round(kg * OvLandfillRate, 2), net = Math.Round(tot - lf, 2);
                sb.AppendLine($"{idx},\"{r.receiptType}\",\"{r.receiptNumber}\",\"{r.weredaName}\",\"{r.entityName}\",\"{r.driverName}\",\"{r.plateName}\",\"{r.receiptDate}\",\"{r.receiptTime}\",{kg:0.##},{pr:0.###},{tot:0.##},{lf:0.##},{net:0.##},\"{r.registeredBy}\",\"{r.status}\"");
            }
            sb.AppendLine($",Grand Total ({TotalCount}),,,,,,,,{TotalKg:0.##},,{TotalAmount:0.##},{TotalLandfillFee:0.##},{TotalNetAmount:0.##},,");
            var bytes = new byte[] { 0xEF, 0xBB, 0xBF }
                .Concat(System.Text.Encoding.UTF8.GetBytes(sb.ToString()))
                .ToArray();
            return File(bytes, "text/csv", $"receipts_{(UseDateFilter ? $"{StartDate}_to_{EndDate}" : "all_dates")}.csv");
        }

        public IActionResult OnPostExportTransportCsv()
        {
            if (!IsAuth()) return RedirectToPage("/Login");
            FilterStartDate=Request.Form["FilterStartDate"]; FilterEndDate=Request.Form["FilterEndDate"];
            LoadTransport();
            var sb=new System.Text.StringBuilder();
            sb.AppendLine("Request#,Requester,Driver,Vehicle,From,To,Date,Status,Cost");
            foreach(dynamic r in TransportRequests){
                decimal c=(decimal)(r.transport_cost??0m);
                sb.AppendLine($"\"{r.request_number}\",\"{r.mahberat_user_name}\",\"{r.driver_name}\",\"{r.vehicle_plate}\",\"{r.pickup_location}\",\"{r.destination}\",\"{r.requested_date}\",\"{r.status}\",{c}");
            }
            return File(System.Text.Encoding.UTF8.GetBytes(sb.ToString()),"text/csv",$"transport_{DateTime.Now:yyyyMMdd_HHmm}.csv");
        }

        public IActionResult OnPostExportWeredasCsv()
        {
            if (!IsAuth()) return RedirectToPage("/Login");
            ReadSummaryExportFilters();
            LoadWeredasTab();
            return ExportSummaryCsv(WeredasList, "Sub-City / Mahberats", "weredas_payment_summary", WerRatePerKg,
                WerTotalMembers, WerTotalKg, WerTotalTrips, WerTotalGross, WerTotalPenalty, WerTotalLandfill, WerTotalNet);
        }

        public IActionResult OnPostExportWeredaTripsCsv()
        {
            if (!IsAuth()) return RedirectToPage("/Login");
            ReadSummaryExportFilters();
            LoadWeredasTab();
            var sb = new System.Text.StringBuilder();
            sb.AppendLine("Wereda,Mahberat / Entity,Plate No,Driver Name,Time,Date,Kilogram,Total (ETB),Receipt No,Status");
            foreach (var r in WeredaTrips)
            {
                sb.AppendLine($"\"{r.WeredaName}\",\"{r.MahberatName}\",\"{r.PlateNo}\",\"{r.DriverName}\",\"{r.TimeText}\",\"{r.DateText}\",{r.Kilogram:0.##},{r.TotalAmount:0.##},\"{r.ReceiptNo}\",\"{r.Status}\"");
            }
            sb.AppendLine($",Total ({WeredaTrips.Count} trips),,,,,{WeredaTrips.Sum(x => x.Kilogram):0.##},{WeredaTrips.Sum(x => x.TotalAmount):0.##},,,");
            var bytes = new byte[] { 0xEF, 0xBB, 0xBF }
                .Concat(System.Text.Encoding.UTF8.GetBytes(sb.ToString()))
                .ToArray();
            return File(bytes, "text/csv", $"wereda_trips_{(UseDateFilter ? $"{StartDate}_to_{EndDate}" : "all_dates")}.csv");
        }

        public IActionResult OnPostExportOverviewCsv()
        {
            if (!IsAuth()) return RedirectToPage("/Login");
            FilterStartDate = Request.Form["FilterStartDate"];
            FilterEndDate   = Request.Form["FilterEndDate"];
            UseDateFilter   = string.Equals(Request.Form["UseDateFilter"], "true", StringComparison.OrdinalIgnoreCase);
            LoadOverview();

            var sb = new System.Text.StringBuilder();
            sb.AppendLine($"Yeka Cleaning Executive Overview,Period: {(UseDateFilter ? $"{StartDate} to {EndDate}" : "All Dates")}");
            sb.AppendLine($"Rate (ETB/kg),{OvRatePerKg:0.###},Landfill Fee (ETB/kg),{OvLandfillRate:0.###}");
            sb.AppendLine();
            sb.AppendLine("Source,Receipts / Trips,Total KG,Tons,Gross ETB,Landfill Fee ETB,Net Payable ETB,Recorded Receipt ETB");
            foreach (var s in OvSourceBreakdown)
            {
                sb.AppendLine($"\"{s.SourceLabel}\",{s.Trips},{s.TotalKg:0.##},{s.TotalTons:0.##},{s.GrossPayment:0.##},{s.LandfillFee:0.##},{s.NetPayment:0.##},{s.RecordedAmount:0.##}");
            }
            sb.AppendLine($"Total,{OvReceiptTotal},{OvTotalKg:0.##},{OvTotalTons:0.##},{OvGrossPayment:0.##},{OvLandfillFee:0.##},{OvNetPayment:0.##},{OvTotalEtb:0.##}");
            sb.AppendLine();
            sb.AppendLine("Top Weredas,Receipts,Total KG");
            foreach (var w in TopWeredas)
            {
                sb.AppendLine($"\"{w.wereda_name}\",{w.receipts},{Convert.ToDecimal(w.totalKg ?? 0m):0.##}");
            }
            sb.AppendLine();
            sb.AppendLine("Top Drivers,Trips,Total KG");
            foreach (var d in TopDrivers)
            {
                sb.AppendLine($"\"{d.driver_name}\",{d.trips},{Convert.ToDecimal(d.totalKg ?? 0m):0.##}");
            }

            var bytes = new byte[] { 0xEF, 0xBB, 0xBF }
                .Concat(System.Text.Encoding.UTF8.GetBytes(sb.ToString()))
                .ToArray();
            return File(bytes, "text/csv", $"executive_overview_{(UseDateFilter ? $"{StartDate}_to_{EndDate}" : "all_dates")}.csv");
        }

        public IActionResult OnPostExportVehiclesCsv()
        {
            if (!IsAuth()) return RedirectToPage("/Login");
            ReadSummaryExportFilters();
            FilterVehicleCategory = Request.Form["FilterVehicleCategory"];
            FilterStatus          = Request.Form["FilterStatus"];
            SearchQuery           = Request.Form["SearchQuery"];
            if (int.TryParse(Request.Form["FilterSubCityId"], out int sc) && sc != 0) FilterSubCityId = sc;
            LoadVehiclesTab();

            var sb = new System.Text.StringBuilder();
            sb.AppendLine("#,Plate,Type,Category,Model,Color,Driver,Driver Role,Sub-City,Mah Trips,Mah KG,Out Trips,Out KG,Pri Trips,Pri KG,Total Trips,Total KG,Tons,Est. Gross (ETB),Status");
            int idx = 0;
            foreach (var v in VehicleList)
            {
                idx++;
                sb.AppendLine($"{idx},\"{v.PlateNumber}\",\"{v.VehicleType}\",\"{v.Category}\",\"{v.Model}\",\"{v.Color}\",\"{v.DriverName}\",\"{v.DriverRole}\",\"{v.SubCityName}\",{v.MahTrips},{v.MahKg:0.##},{v.OutTrips},{v.OutKg:0.##},{v.PriTrips},{v.PriKg:0.##},{v.TotalTrips},{v.TotalKg:0.##},{v.TotalTons:0.##},{v.TotalAmt:0.##},\"{v.Status}\"");
            }
            sb.AppendLine($",Grand Total ({VehTotal}),,,,,,,,{VehicleList.Sum(x => x.MahTrips)},{VehicleList.Sum(x => x.MahKg):0.##},{VehicleList.Sum(x => x.OutTrips)},{VehicleList.Sum(x => x.OutKg):0.##},{VehicleList.Sum(x => x.PriTrips)},{VehicleList.Sum(x => x.PriKg):0.##},{VehTotalTrips},{VehTotalKg:0.##},{VehTotalTons:0.##},{VehTotalAmt:0.##},");

            var bytes = new byte[] { 0xEF, 0xBB, 0xBF }
                .Concat(System.Text.Encoding.UTF8.GetBytes(sb.ToString()))
                .ToArray();
            return File(bytes, "text/csv", $"vehicles_report_{(UseDateFilter ? $"{StartDate}_to_{EndDate}" : "all_dates")}.csv");
        }

        public IActionResult OnPostExportDriversCsv()
        {
            if (!IsAuth()) return RedirectToPage("/Login");
            ReadSummaryExportFilters();
            FilterDriverCategory = Request.Form["FilterDriverCategory"];
            if (int.TryParse(Request.Form["FilterSubCityId"], out int sc) && sc != 0) FilterSubCityId = sc;
            LoadDriversTab();

            var sb = new System.Text.StringBuilder();
            sb.AppendLine("#,Driver,Role,Category,Linked Entity,Sub-City,Plate,Phone,License,Mah Trips,Mah KG,Mah ETB,Out Trips,Out KG,Out ETB,Pri Trips,Pri KG,Pri ETB,Total Trips,Total KG,Total Price (ETB),Status");
            int idx = 0;
            foreach (var d in DriverList)
            {
                idx++;
                sb.AppendLine($"{idx},\"{d.Name}\",\"{d.RoleDisplay}\",\"{d.CategoryDisplay}\",\"{d.LinkedName}\",\"{d.SubCityName}\",\"{d.AssignedPlate}\",\"{d.Phone}\",\"{d.LicenseNumber}\",{d.MahTrips},{d.MahKg:0.##},{d.MahAmt:0.##},{d.OutTrips},{d.OutKg:0.##},{d.OutAmt:0.##},{d.PriTrips},{d.PriKg:0.##},{d.PriAmt:0.##},{d.TotalTrips},{d.TotalKg:0.##},{d.TotalAmt:0.##},\"{(d.IsActive ? "Active" : "Inactive")}\"");
            }
            sb.AppendLine($",Grand Total,,,,,,,,{DriverList.Sum(x => x.MahTrips)},{DriverList.Sum(x => x.MahKg):0.##},{DriverList.Sum(x => x.MahAmt):0.##},{DriverList.Sum(x => x.OutTrips)},{DriverList.Sum(x => x.OutKg):0.##},{DriverList.Sum(x => x.OutAmt):0.##},{DriverList.Sum(x => x.PriTrips)},{DriverList.Sum(x => x.PriKg):0.##},{DriverList.Sum(x => x.PriAmt):0.##},{DrvTotalTrips},{DrvTotalKg:0.##},{DrvTotalAmt:0.##},");

            var bytes = new byte[] { 0xEF, 0xBB, 0xBF }
                .Concat(System.Text.Encoding.UTF8.GetBytes(sb.ToString()))
                .ToArray();
            return File(bytes, "text/csv", $"drivers_report_{StartDate}_to_{EndDate}.csv");
        }

        public IActionResult OnPostExportMahberatsCsv()
        {
            if (!IsAuth()) return RedirectToPage("/Login");
            ReadSummaryExportFilters();
            LoadMahberatsTab();
            return ExportSummaryCsv(MahberatsList, "Mahberat Name", "mahberats_payment_summary", MahRatePerKg,
                MahTotalMembers, MahTotalKg, MahTotalTrips, MahTotalGross, MahTotalPenalty, MahTotalLandfill, MahTotalNet);
        }

        public IActionResult OnPostExportOutsourceCsv()
        {
            if (!IsAuth()) return RedirectToPage("/Login");
            ReadSummaryExportFilters();
            FilterOutsourceCompany = Request.Form["FilterOutsourceCompany"];
            SearchQuery            = Request.Form["SearchQuery"];
            LoadOutsourceTab();

            var sb = new System.Text.StringBuilder();
            sb.AppendLine("\"የየካ ክ/ከተማ የአውትሶርስ ድርጅቶች ክፍያ/መጠን ማጠቃለያ - Outsource KG Summary (Pricing handled by Agency)\"");
            sb.AppendLine($"\"Period: {(UseDateFilter ? $"{StartDate} to {EndDate}" : "All Dates")}\"");
            sb.AppendLine();
            sb.AppendLine("ተ.ቁ / #,ወረዳ / Wereda,Outsource Company,የአባላት ብዛት / Members,ሳይት ስም / Site Name,የተሰበሰበ ደረቅ ቆሻሻ መጠን በኪ.ግ / KG,Tons (t),ምልልስ / Trips,ምርመራ / Remarks");
            int idx = 0;
            foreach (var r in OutsourceList)
            {
                idx++;
                sb.AppendLine($"{idx},\"{r.WeredaName}\",\"{r.Name}\",{r.MemberCount},\"{r.SiteName}\",{r.TotalKg:0.##},{(r.TotalKg / 1000m):0.##},{r.Trips},\"{r.Remarks}\"");
            }
            sb.AppendLine($",,አጠቃላይ ድምር / Grand Total,{OutTotalMembers},,{OutTotalKg:0.##},{(OutTotalKg / 1000m):0.##},{OutTotalTrips},");

            var bytes = new byte[] { 0xEF, 0xBB, 0xBF }
                .Concat(System.Text.Encoding.UTF8.GetBytes(sb.ToString()))
                .ToArray();
            return File(bytes, "text/csv", $"outsource_kg_summary_{(UseDateFilter ? $"{StartDate}_to_{EndDate}" : "all_dates")}.csv");
        }

        public IActionResult OnPostExportOutsourceTripsCsv()
        {
            if (!IsAuth()) return RedirectToPage("/Login");
            ReadSummaryExportFilters();
            FilterOutsourceCompany = Request.Form["FilterOutsourceCompany"];
            SearchQuery            = Request.Form["SearchQuery"];
            LoadOutsourceTab();

            var sb = new System.Text.StringBuilder();
            sb.AppendLine("Wereda,Mahabar / Company Name,Plate No,Driver Name,Time,Date,Kilogram (KG),Receipt No,Status");
            foreach (var r in OutsourceTrips)
            {
                sb.AppendLine($"\"{r.WeredaShort}\",\"{r.CompanyName}\",\"{r.PlateNo}\",\"{r.DriverName}\",\"{r.TimeText}\",\"{r.DateText}\",{r.Kilogram:0.##},\"{r.ReceiptNo}\",\"{r.Status}\"");
            }
            sb.AppendLine($",Total ({OutsourceTrips.Count} trips),,,,,{OutsourceTrips.Sum(x => x.Kilogram):0.##},,");

            var bytes = new byte[] { 0xEF, 0xBB, 0xBF }
                .Concat(System.Text.Encoding.UTF8.GetBytes(sb.ToString()))
                .ToArray();
            return File(bytes, "text/csv", $"outsource_trip_sheet_{(UseDateFilter ? $"{StartDate}_to_{EndDate}" : "all_dates")}.csv");
        }

        public IActionResult OnPostExportMahberatTripsCsv()
        {
            if (!IsAuth()) return RedirectToPage("/Login");
            ReadSummaryExportFilters();
            SearchQuery = Request.Form["SearchQuery"];
            LoadMahberatsTab();

            var sb = new System.Text.StringBuilder();
            sb.AppendLine("Wereda,Mahberat Name,Plate No,Driver Name,Time,Date,Kilogram,Total (ETB),Receipt No,Status");
            foreach (var r in MahberatTrips)
            {
                sb.AppendLine($"\"{r.WeredaShort}\",\"{r.CompanyName}\",\"{r.PlateNo}\",\"{r.DriverName}\",\"{r.TimeText}\",\"{r.DateText}\",{r.Kilogram:0.##},{r.TotalAmount:0.00},\"{r.ReceiptNo}\",\"{r.Status}\"");
            }
            sb.AppendLine($",Total ({MahberatTrips.Count} trips),,,,,{MahberatTrips.Sum(x => x.Kilogram):0.##},{MahberatTrips.Sum(x => x.TotalAmount):0.00},,");

            var bytes = new byte[] { 0xEF, 0xBB, 0xBF }
                .Concat(System.Text.Encoding.UTF8.GetBytes(sb.ToString()))
                .ToArray();
            return File(bytes, "text/csv", $"mahberat_trip_sheet_{(UseDateFilter ? $"{StartDate}_to_{EndDate}" : "all_dates")}.csv");
        }

        public IActionResult OnPostExportPrivateCsv()
        {
            if (!IsAuth()) return RedirectToPage("/Login");
            ReadSummaryExportFilters();
            LoadPrivateTab();
            return ExportSummaryCsv(PrivateList, "Private Company", "private_payment_summary", PriRatePerKg,
                PriTotalMembers, PriTotalKg, PriTotalTrips, PriTotalGross, PriTotalPenalty, PriTotalLandfill, PriTotalNet);
        }

        private void ReadSummaryExportFilters()
        {
            FilterStartDate  = Request.Form["FilterStartDate"];
            FilterEndDate    = Request.Form["FilterEndDate"];
            UseDateFilter    = string.Equals(Request.Form["UseDateFilter"], "true", StringComparison.OrdinalIgnoreCase);
            OnlyWithReceipts = string.Equals(Request.Form["OnlyWithReceipts"], "true", StringComparison.OrdinalIgnoreCase);
            if (int.TryParse(Request.Form["FilterWeredaId"], out int w) && w > 0) FilterWeredaId = w;
        }

        private IActionResult ExportSummaryCsv(
            List<PaymentSummaryRow> rows, string nameCol, string filePrefix, decimal ratePerKg,
            int totMembers, decimal totKg, int totTrips, decimal totGross, decimal totPenalty, decimal totLandfill, decimal totNet)
        {
            var sb = new System.Text.StringBuilder();
            sb.AppendLine($"\"የየካ ክ/ከተማ ክፍያ ማጠቃለያ ፎርማት - Yeka Sub-City Payment Summary ({nameCol})\"");
            LoadSystemLandfillRate();
            sb.AppendLine($"\"Period: {(UseDateFilter ? $"{StartDate} to {EndDate}" : "All Dates")} | Rate: {ratePerKg:0.###} ETB/kg | Landfill Fee: {OvLandfillRate:0.###} ETB/kg\"");
            sb.AppendLine();
            sb.AppendLine($"ተ.ቁ / #,ወረዳ / Wereda,{nameCol},የአባላት ብዛት / Members,ሳይት ስም / Site Name,የተሰበሰበ ደረቅ ቆሻሻ መጠን በኪ.ግ / KG,ምልልስ / Trips,ያልተጣራ ክፍያ (* {ratePerKg:0.###} ብር) / Gross,15% የተቀረጠ ገንዘብ / Penalty,የላንድፊል አገልግሎት ክፍያ (* {OvLandfillRate:0.###}) / Landfill,የተጣራ ክፍያ / Net Payment,ምርመራ / Remarks");
            int idx = 0;
            foreach (var r in rows)
            {
                idx++;
                sb.AppendLine($"{idx},\"{r.WeredaName}\",\"{r.Name}\",{r.MemberCount},\"{r.SiteName}\",{r.TotalKg:0.##},{r.Trips},{r.GrossPayment:0.##},{r.PenaltyAmount:0.##},{r.LandfillFee:0.##},{r.NetPayment:0.##},\"{r.Remarks}\"");
            }
            sb.AppendLine($",,አጠቃላይ ድምር / Grand Total,{totMembers},,{totKg:0.##},{totTrips},{totGross:0.##},{totPenalty:0.##},{totLandfill:0.##},{totNet:0.##},");

            var bytes = new byte[] { 0xEF, 0xBB, 0xBF }
                .Concat(System.Text.Encoding.UTF8.GetBytes(sb.ToString()))
                .ToArray();
            return File(bytes, "text/csv", $"{filePrefix}_{StartDate}_to_{EndDate}.csv");
        }

        public IActionResult OnPostSaveSummaryMeta(
            string entityType,
            int entityId,
            int memberCount,
            string? siteName,
            decimal cleaningPenaltyPct,
            string? remarks,
            string? filterStartDate,
            string? filterEndDate,
            bool useDateFilter = false,
            bool onlyWithReceipts = false)
        {
            if (!IsAuth()) return RedirectToPage("/Login");
            string key = (entityType ?? "").Trim().ToLowerInvariant();
            string table = key switch
            {
                "outsource" => "outsource_companies",
                "weredas"   => "weredas",
                "private"   => "private_cleaning_companies",
                _           => "mahberats"
            };
            string tabName = key switch
            {
                "outsource" => "outsource",
                "weredas"   => "weredas",
                "private"   => "private",
                _           => "mahberats"
            };

            try
            {
                using var db = new MySqlConnection(_cs);
                EnsureSummaryColumns(db, table);
                db.Execute($@"
                    UPDATE {table}
                    SET member_count = @Members,
                        site_name = @Site,
                        cleaning_penalty_pct = @Penalty,
                        remarks = @Remarks,
                        updated_at = NOW()
                    WHERE id = @Id",
                    new
                    {
                        Id = entityId,
                        Members = Math.Max(0, memberCount),
                        Site = (siteName ?? "").Trim(),
                        Penalty = Math.Clamp(cleaningPenaltyPct, 0m, 100m),
                        Remarks = (remarks ?? "").Trim()
                    });

                // Keep duplicate seeded company/wereda rows in sync when editing consolidated entries
                if (table == "weredas")
                {
                    var wname = db.QueryFirstOrDefault<string>(
                        "SELECT name FROM weredas WHERE id = @Id LIMIT 1", new { Id = entityId });
                    if (!string.IsNullOrWhiteSpace(wname))
                    {
                        db.Execute(@"
                            UPDATE weredas
                            SET member_count = @Members,
                                site_name = @Site,
                                cleaning_penalty_pct = @Penalty,
                                remarks = @Remarks,
                                updated_at = NOW()
                            WHERE LOWER(TRIM(name)) = LOWER(TRIM(@WName))",
                            new
                            {
                                WName = wname,
                                Members = Math.Max(0, memberCount),
                                Site = (siteName ?? "").Trim(),
                                Penalty = Math.Clamp(cleaningPenaltyPct, 0m, 100m),
                                Remarks = (remarks ?? "").Trim()
                            });
                    }
                }
                else if (table is "outsource_companies" or "private_cleaning_companies")
                {
                    var cname = db.QueryFirstOrDefault<string>(
                        $"SELECT company_name FROM {table} WHERE id = @Id LIMIT 1", new { Id = entityId });
                    if (!string.IsNullOrWhiteSpace(cname))
                    {
                        db.Execute($@"
                            UPDATE {table}
                            SET member_count = @Members,
                                site_name = @Site,
                                cleaning_penalty_pct = @Penalty,
                                remarks = @Remarks,
                                updated_at = NOW()
                            WHERE LOWER(TRIM(company_name)) = LOWER(TRIM(@CName))",
                            new
                            {
                                CName = cname,
                                Members = Math.Max(0, memberCount),
                                Site = (siteName ?? "").Trim(),
                                Penalty = Math.Clamp(cleaningPenaltyPct, 0m, 100m),
                                Remarks = (remarks ?? "").Trim()
                            });
                    }
                }
                TempData["Success"] = "Payment summary details updated.";
            }
            catch (Exception ex)
            {
                TempData["Error"] = "Could not save details: " + ex.Message;
            }
            return RedirectToPage(new
            {
                ActiveTab = tabName,
                FilterStartDate = string.IsNullOrWhiteSpace(filterStartDate) ? StartDate : filterStartDate,
                FilterEndDate = string.IsNullOrWhiteSpace(filterEndDate) ? EndDate : filterEndDate,
                UseDateFilter = useDateFilter,
                OnlyWithReceipts = onlyWithReceipts
            });
        }

        // ── Auth helper ───────────────────────────────────────────────────────
        private bool IsAuth()
        {
            var role=(HttpContext.Session.GetString("UserRole")??"").ToLower();
            return !string.IsNullOrEmpty(HttpContext.Session.GetString("UserName")) &&
                   (RoleHelper.IsStaffRole(role) || role is "manager" or "superadmin" or "hr" or "finance" or "devadmin");
        }

        // ── Dropdowns ─────────────────────────────────────────────────────────
        private void LoadDropdowns()
        {
            try {
                using var db=new MySqlConnection(_cs);
                string werScope = IsScopedToSubCity
                    ? "AND LOWER(TRIM(COALESCE(NULLIF(subcity, ''), 'Yeka'))) = @ScName"
                    : "";
                WeredasDrop   = db.Query<dynamic>($@"
                    SELECT MIN(id) AS id, MIN(TRIM(name)) AS name
                    FROM weredas
                    WHERE is_active = 1 AND name IS NOT NULL AND TRIM(name) != '' {werScope}
                    GROUP BY LOWER(TRIM(name))
                    ORDER BY MIN(TRIM(name))",
                    new { ScName = SessionSubCityName.Trim().ToLowerInvariant() }).ToList();
                MahberatsDrop = db.Query<dynamic>("SELECT id,name FROM mahberats WHERE is_active=1 ORDER BY name").ToList();
                SubCitiesDrop = db.Query<dynamic>("SELECT id,name FROM sub_cities WHERE is_active=1 ORDER BY name").ToList();
            } catch(Exception ex){Console.WriteLine($"[Rpt.Drop] {ex.Message}");}
        }

        // ── Overview ──────────────────────────────────────────────────────────
        private void LoadOverview()
        {
            try
            {
                using var db = new MySqlConnection(_cs);
                OvRatePerKg = GetDefaultRatePerKg(db);

                var p = new DynamicParameters();
                string dateCond = "";
                string transDateCond = "";
                string trDateCond = "";
                if (UseDateFilter)
                {
                    p.Add("S", StartDate);
                    p.Add("E", EndDate);
                    dateCond = "AND receipt_date BETWEEN @S AND @E";
                    transDateCond = "WHERE COALESCE(DATE(requested_date), DATE(created_at)) BETWEEN @S AND @E";
                    trDateCond = "AND COALESCE(DATE(tr.requested_date), DATE(tr.created_at)) BETWEEN @S AND @E";
                }
                else
                {
                    p.Add("S", DateTime.Today.AddMonths(-12).ToString("yyyy-MM-dd"));
                    p.Add("E", DateTime.Today.ToString("yyyy-MM-dd"));
                }

                string validCond = "(status IS NULL OR status NOT IN ('Rejected', 'MahberatRejected'))";
                string unlinkedTrSql = $@"
                    SELECT CASE
                               WHEN LOWER(TRIM(COALESCE(du.role, ''))) = 'outsource_driver' OR du.outsource_company_id IS NOT NULL THEN 'Outsource'
                               ELSE 'Mahberat'
                           END AS src,
                           COALESCE(tr.actual_kilogram, 0) AS kg,
                           COALESCE(tr.transport_cost, 0) AS amt,
                           COALESCE(NULLIF(TRIM(rw.name), ''), NULLIF(TRIM(m.wereda_name), ''), NULLIF(TRIM(tr.pickup_location), ''), '') AS wereda_name,
                           COALESCE(NULLIF(TRIM(tr.driver_name), ''), NULLIF(TRIM(du.name), ''), '') AS driver_name,
                           COALESCE(DATE(tr.requested_date), DATE(tr.created_at)) AS receipt_date,
                           tr.status,
                           tr.created_at AS registered_at,
                           COALESCE(NULLIF(TRIM(tr.receipt_number), ''), tr.request_number, CONCAT('TR-', tr.id)) AS receipt_number,
                           COALESCE(NULLIF(TRIM(oc.company_name), ''), NULLIF(TRIM(tr.mahberat_name), ''), NULLIF(TRIM(m.name), ''), 'Mahberat') AS entity_name
                    FROM transport_requests tr
                    LEFT JOIN users du ON du.id = tr.driver_user_id
                    LEFT JOIN outsource_companies oc ON oc.id = du.outsource_company_id
                    LEFT JOIN weredas rw ON rw.id = tr.receipt_wereda_id
                    LEFT JOIN mahberats m ON m.id = tr.mahberat_id OR m.user_id = tr.mahberat_user_id
                    WHERE tr.status IN ('Approved', 'StaffApproved', 'Billed', 'Paid', 'Closed')
                      AND COALESCE(tr.actual_kilogram, 0) > 0
                      AND NOT EXISTS (SELECT 1 FROM staff_receipts sr2 WHERE sr2.transport_request_id = tr.id)
                      AND NOT EXISTS (SELECT 1 FROM outsource_receipts o2 WHERE o2.transport_request_id = tr.id)
                      {trDateCond}";

                // 1. Source breakdown (Mahberat vs Outsource vs Private + unlinked approved/billed/paid transport_requests)
                var srcAgg = db.Query<dynamic>($@"
                    SELECT src,
                           COUNT(*) AS trips,
                           COALESCE(SUM(kg), 0) AS total_kg,
                           COALESCE(SUM(amt), 0) AS recorded_amt
                    FROM (
                        SELECT 'Mahberat' AS src, kilogram AS kg,
                               COALESCE(NULLIF(total_price, 0), kilogram * price) AS amt
                        FROM staff_receipts
                        WHERE {validCond} {dateCond}
                        UNION ALL
                        SELECT 'Outsource' AS src, kilogram AS kg,
                               COALESCE(NULLIF(total_price, 0), kilogram * price) AS amt
                        FROM outsource_receipts
                        WHERE {validCond} {dateCond}
                        UNION ALL
                        SELECT 'Private' AS src, kilogram AS kg,
                               COALESCE(NULLIF(total_amount, 0), kilogram * price) AS amt
                        FROM private_company_receipts
                        WHERE {validCond} {dateCond}
                        UNION ALL
                        SELECT src, kg, amt FROM ({unlinkedTrSql}) utr
                    ) t
                    GROUP BY src", p).ToDictionary(
                        r => (string)(r.src ?? ""),
                        r => (
                            trips: Convert.ToInt32(r.trips ?? 0),
                            kg: Convert.ToDecimal(r.total_kg ?? 0m),
                            amt: Convert.ToDecimal(r.recorded_amt ?? 0m)
                        ));

                var srcDefs = new[]
                {
                    (Key: "Mahberat",  Label: "Wereda Mahberats",  Am: "የሽርክና ማህበራት", Tab: "mahberats"),
                    (Key: "Outsource", Label: "Outsource Companies", Am: "አውትሶርስ ድርጅቶች", Tab: "outsource"),
                    (Key: "Private",   Label: "Private Companies",   Am: "የግል ጽዳት ድርጅቶች", Tab: "private")
                };

                OvSourceBreakdown = srcDefs.Select(sd =>
                {
                    srcAgg.TryGetValue(sd.Key, out var agg);
                    decimal gross = Math.Round(agg.kg * OvRatePerKg, 2);
                    decimal landfill = Math.Round(agg.kg * OvLandfillRate, 2);
                    return new OverviewSourceBreakdown
                    {
                        SourceKey      = sd.Key,
                        SourceLabel    = sd.Label,
                        SourceLabelAm  = sd.Am,
                        TabTarget      = sd.Tab,
                        Trips          = agg.trips,
                        TotalKg        = agg.kg,
                        GrossPayment   = gross,
                        LandfillFee    = landfill,
                        NetPayment     = Math.Round(gross - landfill, 2),
                        RecordedAmount = Math.Round(agg.amt, 2)
                    };
                }).ToList();

                OvReceiptTotal = OvSourceBreakdown.Sum(s => s.Trips);
                OvTotalKg      = OvSourceBreakdown.Sum(s => s.TotalKg);
                OvGrossPayment = OvSourceBreakdown.Sum(s => s.GrossPayment);
                OvLandfillFee  = OvSourceBreakdown.Sum(s => s.LandfillFee);
                OvNetPayment   = OvSourceBreakdown.Sum(s => s.NetPayment);
                OvTotalEtb     = OvSourceBreakdown.Sum(s => s.RecordedAmount);

                // 2. Receipt workflow status distribution (includes Rejected)
                OvReceiptStatuses = db.Query<dynamic>($@"
                    SELECT COALESCE(NULLIF(TRIM(status), ''), 'Unknown') AS st,
                           COUNT(*) AS cnt,
                           COALESCE(SUM(kg), 0) AS total_kg
                    FROM (
                        SELECT status, kilogram AS kg FROM staff_receipts WHERE 1=1 {dateCond}
                        UNION ALL
                        SELECT status, kilogram FROM outsource_receipts WHERE 1=1 {dateCond}
                        UNION ALL
                        SELECT status, kilogram FROM private_company_receipts WHERE 1=1 {dateCond}
                    ) s
                    GROUP BY st
                    ORDER BY cnt DESC", p)
                    .Select(r => new OverviewStatusRow
                    {
                        Status  = Convert.ToString(r.st) ?? "Unknown",
                        Count   = Convert.ToInt32(r.cnt ?? 0),
                        TotalKg = Convert.ToDecimal(r.total_kg ?? 0m)
                    }).ToList();

                // 3. Monthly trend chart (12 months by default, or filtered date range when UseDateFilter is enabled)
                var chartRows = db.Query<dynamic>($@"
                    SELECT DATE_FORMAT(d, '%Y-%m') AS label,
                           ROUND(SUM(kg), 1) AS kg,
                           ROUND(SUM(kg * @Rate), 2) AS amt
                    FROM (
                        SELECT receipt_date d, kilogram kg FROM staff_receipts WHERE {validCond} AND receipt_date BETWEEN @S AND @E
                        UNION ALL
                        SELECT receipt_date, kilogram FROM outsource_receipts WHERE {validCond} AND receipt_date BETWEEN @S AND @E
                        UNION ALL
                        SELECT receipt_date, kilogram FROM private_company_receipts WHERE {validCond} AND receipt_date BETWEEN @S AND @E
                    ) t
                    GROUP BY DATE_FORMAT(d, '%Y-%m')
                    ORDER BY label",
                    new { S = p.Get<string>("S"), E = p.Get<string>("E"), Rate = OvRatePerKg }).ToList();
                MonthlyKgChart  = chartRows.Select(r => new ChartPoint { Label = Convert.ToString(r.label) ?? "", Value = (decimal)(r.kg ?? 0m) }).ToList();
                MonthlyAmtChart = chartRows.Select(r => new ChartPoint { Label = Convert.ToString(r.label) ?? "", Value = (decimal)(r.amt ?? 0m) }).ToList();

                // 4. Top Drivers & Top Weredas (respecting UseDateFilter; all dates when off)
                TopDrivers = db.Query<dynamic>($@"
                    SELECT MAX(TRIM(driver_name)) AS driver_name, ROUND(SUM(kg), 1) AS totalKg, COUNT(*) AS trips
                    FROM (
                        SELECT driver_name, kilogram kg FROM staff_receipts WHERE {validCond} {dateCond} AND TRIM(COALESCE(driver_name,'')) != ''
                        UNION ALL
                        SELECT driver_name, kilogram FROM outsource_receipts WHERE {validCond} {dateCond} AND TRIM(COALESCE(driver_name,'')) != ''
                        UNION ALL
                        SELECT driver_name, kilogram FROM private_company_receipts WHERE {validCond} {dateCond} AND TRIM(COALESCE(driver_name,'')) != ''
                        UNION ALL
                        SELECT driver_name, kg FROM ({unlinkedTrSql}) utr WHERE TRIM(COALESCE(driver_name,'')) != ''
                    ) t
                    GROUP BY LOWER(TRIM(driver_name))
                    ORDER BY totalKg DESC
                    LIMIT 6", p).ToList();

                TopWeredas = db.Query<dynamic>($@"
                    SELECT MAX(TRIM(wereda_name)) AS wereda_name, ROUND(SUM(kg), 1) AS totalKg, COUNT(*) AS receipts
                    FROM (
                        SELECT wereda_name, kilogram kg FROM staff_receipts WHERE {validCond} {dateCond} AND TRIM(COALESCE(wereda_name,'')) != ''
                        UNION ALL
                        SELECT wereda_name, kilogram FROM outsource_receipts WHERE {validCond} {dateCond} AND TRIM(COALESCE(wereda_name,'')) != ''
                        UNION ALL
                        SELECT wereda_name, kilogram FROM private_company_receipts WHERE {validCond} {dateCond} AND TRIM(COALESCE(wereda_name,'')) != ''
                        UNION ALL
                        SELECT wereda_name, kg FROM ({unlinkedTrSql}) utr WHERE TRIM(COALESCE(wereda_name,'')) != ''
                    ) t
                    GROUP BY LOWER(TRIM(wereda_name))
                    ORDER BY totalKg DESC
                    LIMIT 6", p).ToList();

                // 5. Recent Receipts across all 3 sources
                OvRecentReceipts = db.Query<dynamic>($@"
                    SELECT receiptType, receiptNumber, weredaName, entityName, driverName,
                           DATE_FORMAT(receiptDate, '%Y-%m-%d') AS receiptDate,
                           kilogram, amt, COALESCE(NULLIF(status,''), 'Pending') AS status
                    FROM (
                        SELECT 'Mahberat' AS receiptType, COALESCE(receipt_number,'') AS receiptNumber,
                               COALESCE(wereda_name,'') AS weredaName, COALESCE(mahberat_name,'') AS entityName,
                               COALESCE(driver_name,'') AS driverName, receipt_date AS receiptDate,
                               kilogram, COALESCE(NULLIF(total_price,0), ROUND(kilogram * @Rate, 2)) AS amt,
                               status, registered_at
                        FROM staff_receipts WHERE 1=1 {dateCond}
                        UNION ALL
                        SELECT 'Outsource', COALESCE(receipt_number,''), COALESCE(wereda_name,''),
                               COALESCE(company_name,''), COALESCE(driver_name,''), receipt_date,
                               kilogram, COALESCE(NULLIF(total_price,0), ROUND(kilogram * @Rate, 2)),
                               status, registered_at
                        FROM outsource_receipts WHERE 1=1 {dateCond}
                        UNION ALL
                        SELECT 'Private', COALESCE(receipt_number,''), COALESCE(wereda_name,''),
                               COALESCE(company_name,''), COALESCE(driver_name,''), receipt_date,
                               kilogram, COALESCE(NULLIF(total_amount,0), ROUND(kilogram * @Rate, 2)),
                               status, registered_at
                        FROM private_company_receipts WHERE 1=1 {dateCond}
                    ) r
                    ORDER BY receiptDate DESC, registered_at DESC
                    LIMIT 8",
                    new { S = p.Get<string>("S"), E = p.Get<string>("E"), Rate = OvRatePerKg }).ToList();

                // 6. Deduplicated entity & fleet & workforce health counts
                OvWerCount = db.QueryFirstOrDefault<int>("SELECT COUNT(DISTINCT LOWER(TRIM(name))) FROM weredas WHERE name IS NOT NULL AND TRIM(name) != ''");
                OvMahCount = db.QueryFirstOrDefault<int>("SELECT COUNT(DISTINCT LOWER(TRIM(name))) FROM mahberats WHERE name IS NOT NULL AND TRIM(name) != ''");
                OvOutCount = db.QueryFirstOrDefault<int>("SELECT COUNT(DISTINCT LOWER(TRIM(company_name))) FROM outsource_companies WHERE company_name IS NOT NULL AND TRIM(company_name) != ''");
                OvPriCount = db.QueryFirstOrDefault<int>("SELECT COUNT(DISTINCT LOWER(TRIM(company_name))) FROM private_cleaning_companies WHERE deleted_at IS NULL AND company_name IS NOT NULL AND TRIM(company_name) != ''");

                OvDriverCats = db.Query<dynamic>($@"
                    SELECT {RoleHelper.DriverCategorySqlCase("u")} AS cat,
                           COUNT(*) AS cnt,
                           SUM(CASE WHEN COALESCE(u.is_active, 1) = 1 THEN 1 ELSE 0 END) AS active_cnt
                    FROM users u
                    WHERE u.role IN ({RoleHelper.DriverRolesSqlIn})
                    GROUP BY cat
                    ORDER BY cnt DESC").ToList();
                OvDrvTotal  = OvDriverCats.Sum(x => Convert.ToInt32(x.cnt ?? 0));
                OvDrvActive = OvDriverCats.Sum(x => Convert.ToInt32(x.active_cnt ?? 0));

                var vehRow = db.QueryFirstOrDefault<dynamic>(@"
                    SELECT COUNT(*) AS tot,
                           SUM(CASE WHEN status='Available' THEN 1 ELSE 0 END) AS avail,
                           SUM(CASE WHEN status='Assigned' THEN 1 ELSE 0 END) AS assigned,
                           SUM(CASE WHEN status='Maintenance' THEN 1 ELSE 0 END) AS maint
                    FROM vehicles");
                if (vehRow != null)
                {
                    OvVehTotal    = Convert.ToInt32(vehRow.tot ?? 0);
                    OvVehAvail    = Convert.ToInt32(vehRow.avail ?? 0);
                    OvVehAssigned = Convert.ToInt32(vehRow.assigned ?? 0);
                    OvVehMaint    = Convert.ToInt32(vehRow.maint ?? 0);
                }

                var trRow = db.QueryFirstOrDefault<dynamic>($@"
                    SELECT COUNT(*) AS tot,
                           SUM(CASE WHEN status IN ('Pending','PendingDispatcher','AssignedDriver','DriverAssigned','Accepted','PickedUp','ReceiptSubmitted') THEN 1 ELSE 0 END) AS pend,
                           SUM(CASE WHEN status IN ('Approved','StaffApproved','Billed') THEN 1 ELSE 0 END) AS app,
                           SUM(CASE WHEN status IN ('Paid','Closed') THEN 1 ELSE 0 END) AS paid,
                           COALESCE(SUM(COALESCE(transport_cost,0)), 0) AS cost
                    FROM transport_requests {transDateCond}", p);
                if (trRow != null)
                {
                    OvTransTotal    = Convert.ToInt32(trRow.tot ?? 0);
                    OvTransPending  = Convert.ToInt32(trRow.pend ?? 0);
                    OvTransApproved = Convert.ToInt32(trRow.app ?? 0);
                    OvTransPaid     = Convert.ToInt32(trRow.paid ?? 0);
                    OvTransCost     = Convert.ToDecimal(trRow.cost ?? 0m);
                }

                OvEmpTotal = db.QueryFirstOrDefault<int>("SELECT COUNT(*) FROM employees WHERE employment_status='Active'");
                try { OvEmpLeavePending = db.QueryFirstOrDefault<int>("SELECT COUNT(*) FROM employee_leaves WHERE approval_status='Pending'"); } catch { }
                try
                {
                    OvTaskTotal   = db.QueryFirstOrDefault<int>("SELECT COUNT(*) FROM delivery_tasks");
                    OvTaskPending = db.QueryFirstOrDefault<int>("SELECT COUNT(*) FROM delivery_tasks WHERE status='Pending'");
                    OvTaskDone    = db.QueryFirstOrDefault<int>("SELECT COUNT(*) FROM delivery_tasks WHERE status IN ('Completed','Done')");
                }
                catch { }
            }
            catch (Exception ex)
            {
                ErrorMessage = $"Overview: {ex.Message}";
                Console.WriteLine($"[Rpt.Overview] {ex.Message}");
            }
        }

        // ── Receipts ──────────────────────────────────────────────────────────
        private void LoadReceipts()
        {
            try
            {
                using var db = new MySqlConnection(_cs);
                decimal defRate = GetDefaultRatePerKg(db);
                var p = new DynamicParameters();
                p.Add("DefRate", defRate);

                string dateCond = "";
                if (UseDateFilter)
                {
                    p.Add("Start", StartDate);
                    p.Add("End", EndDate);
                    dateCond = "AND sr.receipt_date BETWEEN @Start AND @End";
                }

                string werCond = "";
                if (FilterWeredaId.HasValue && FilterWeredaId.Value > 0)
                {
                    p.Add("WId", FilterWeredaId.Value);
                    var wn = db.QueryFirstOrDefault<string>("SELECT name FROM weredas WHERE id=@Id LIMIT 1", new { Id = FilterWeredaId.Value });
                    var wkey = (wn ?? "").Trim().ToLowerInvariant();
                    p.Add("WKey", wkey);
                    werCond = string.IsNullOrEmpty(wkey)
                        ? "AND sr.wereda_id = @WId"
                        : "AND (sr.wereda_id = @WId OR LOWER(TRIM(COALESCE(sr.wereda_name, ''))) = @WKey)";
                }

                string stCond = "";
                if (!string.IsNullOrEmpty(FilterStatus))
                {
                    p.Add("St", FilterStatus);
                    stCond = "AND sr.status = @St";
                }

                string searchCondMah = "";
                string searchCondCo = "";
                if (!string.IsNullOrWhiteSpace(SearchQuery))
                {
                    p.Add("Q", $"%{SearchQuery.Trim().ToLowerInvariant()}%");
                    searchCondMah = "AND (LOWER(COALESCE(sr.receipt_number,'')) LIKE @Q OR LOWER(COALESCE(sr.mahberat_name,'')) LIKE @Q OR LOWER(COALESCE(sr.driver_name,'')) LIKE @Q OR LOWER(COALESCE(sr.plate_number,'')) LIKE @Q OR LOWER(COALESCE(sr.wereda_name,'')) LIKE @Q OR LOWER(COALESCE(sr.registered_by,'')) LIKE @Q)";
                    searchCondCo  = "AND (LOWER(COALESCE(sr.receipt_number,'')) LIKE @Q OR LOWER(COALESCE(sr.company_name,'')) LIKE @Q OR LOWER(COALESCE(sr.driver_name,'')) LIKE @Q OR LOWER(COALESCE(sr.plate_number,'')) LIKE @Q OR LOWER(COALESCE(sr.wereda_name,'')) LIKE @Q OR LOWER(COALESCE(sr.registered_by,'')) LIKE @Q)";
                }

                bool doM = string.IsNullOrEmpty(FilterType) || FilterType is "All" or "Mahberat";
                bool doO = (string.IsNullOrEmpty(FilterType) || FilterType is "All" or "Outsource") && !FilterMahberatId.HasValue;
                bool doP = (string.IsNullOrEmpty(FilterType) || FilterType is "All" or "Private") && !FilterMahberatId.HasValue;

                var parts = new List<string>();
                if (doM)
                {
                    string mahCond = "";
                    if (FilterMahberatId.HasValue && FilterMahberatId.Value > 0)
                    {
                        p.Add("MId", FilterMahberatId.Value);
                        mahCond = "AND sr.mahberat_id = @MId";
                    }
                    parts.Add($@"SELECT sr.id, 'Mahberat' AS receiptType, COALESCE(sr.receipt_number,'') AS receiptNumber,
                        COALESCE(sr.wereda_name,'') AS weredaName, COALESCE(sr.mahberat_name,'') AS entityName,
                        COALESCE(sr.driver_name,'') AS driverName, COALESCE(sr.plate_number,'') AS plateName,
                        COALESCE(sr.kilogram,0) AS kilogram, COALESCE(NULLIF(sr.price,0), @DefRate) AS price,
                        ROUND(COALESCE(NULLIF(sr.total_price,0), COALESCE(sr.kilogram,0) * COALESCE(NULLIF(sr.price,0), @DefRate)), 2) AS total,
                        DATE_FORMAT(sr.receipt_date,'%Y-%m-%d') AS receiptDate, COALESCE(TIME_FORMAT(sr.receipt_time,'%H:%i'),'') AS receiptTime,
                        COALESCE(NULLIF(sr.status,''), 'Registered') AS status, COALESCE(sr.image_url,'') AS imageUrl,
                        COALESCE(sr.registered_by,'') AS registeredBy, sr.registered_at AS registeredAt
                        FROM staff_receipts sr WHERE 1=1 {dateCond} {werCond} {mahCond} {stCond} {searchCondMah}");
                }
                if (doO)
                {
                    parts.Add($@"SELECT sr.id, 'Outsource' AS receiptType, COALESCE(sr.receipt_number,'') AS receiptNumber,
                        COALESCE(sr.wereda_name,'') AS weredaName, COALESCE(sr.company_name,'') AS entityName,
                        COALESCE(sr.driver_name,'') AS driverName, COALESCE(sr.plate_number,'') AS plateName,
                        COALESCE(sr.kilogram,0) AS kilogram, COALESCE(NULLIF(sr.price,0), @DefRate) AS price,
                        ROUND(COALESCE(sr.kilogram,0) * COALESCE(NULLIF(sr.price,0), @DefRate), 2) AS total,
                        DATE_FORMAT(sr.receipt_date,'%Y-%m-%d') AS receiptDate, COALESCE(TIME_FORMAT(sr.receipt_time,'%H:%i'),'') AS receiptTime,
                        COALESCE(NULLIF(sr.status,''), 'Registered') AS status, COALESCE(sr.image_url,'') AS imageUrl,
                        COALESCE(sr.registered_by,'') AS registeredBy, sr.registered_at AS registeredAt
                        FROM outsource_receipts sr WHERE 1=1 {dateCond} {werCond} {stCond} {searchCondCo}");
                }
                if (doP)
                {
                    parts.Add($@"SELECT sr.id, 'Private' AS receiptType, COALESCE(sr.receipt_number,'') AS receiptNumber,
                        COALESCE(sr.wereda_name,'') AS weredaName, COALESCE(sr.company_name,'') AS entityName,
                        COALESCE(sr.driver_name,'') AS driverName, COALESCE(sr.plate_number,'') AS plateName,
                        COALESCE(sr.kilogram,0) AS kilogram, COALESCE(NULLIF(sr.price,0), @DefRate) AS price,
                        ROUND(COALESCE(NULLIF(sr.total_amount,0), COALESCE(sr.kilogram,0) * COALESCE(NULLIF(sr.price,0), @DefRate)), 2) AS total,
                        DATE_FORMAT(sr.receipt_date,'%Y-%m-%d') AS receiptDate, COALESCE(TIME_FORMAT(sr.receipt_time,'%H:%i'),'') AS receiptTime,
                        COALESCE(NULLIF(sr.status,''), 'Registered') AS status, COALESCE(sr.image_url,'') AS imageUrl,
                        COALESCE(sr.registered_by,'') AS registeredBy, sr.registered_at AS registeredAt
                        FROM private_company_receipts sr WHERE 1=1 {dateCond} {werCond} {stCond} {searchCondCo}");
                }

                if (parts.Count == 0) return;

                Receipts = db.Query<dynamic>(string.Join("\nUNION ALL\n", parts) + "\nORDER BY receiptDate DESC, registeredAt DESC", p).ToList();
                TotalCount    = Receipts.Count;
                TotalKg       = Receipts.Sum(r => (decimal)(r.kilogram ?? 0m));
                TotalAmount   = Receipts.Sum(r => (decimal)(r.total ?? 0m));
                TotalPending  = Receipts.Count(r => { var s = Convert.ToString(r.status) ?? ""; return s is "Pending" or "Registered"; });
                TotalApproved = Receipts.Count(r => { var s = Convert.ToString(r.status) ?? ""; return s is "Approved" or "Billed"; });
                TotalPaid     = Receipts.Count(r => Convert.ToString(r.status) == "Paid");
                TotalRejected = Receipts.Count(r => { var s = Convert.ToString(r.status) ?? ""; return s is "Rejected" or "MahberatRejected"; });

                var dailyGrouped = Receipts
                    .Where(r => !string.IsNullOrWhiteSpace(Convert.ToString(r.receiptDate)))
                    .GroupBy(r => Convert.ToString(r.receiptDate)!)
                    .OrderBy(g => g.Key)
                    .ToList();
                DailyKgChart     = dailyGrouped.Select(g => new ChartPoint { Label = g.Key.Length >= 10 ? g.Key.Substring(5) : g.Key, Value = Math.Round(g.Sum(x => (decimal)(x.kilogram ?? 0m)), 2) }).ToList();
                DailyAmountChart = dailyGrouped.Select(g => new ChartPoint { Label = g.Key.Length >= 10 ? g.Key.Substring(5) : g.Key, Value = Math.Round(g.Sum(x => (decimal)(x.total ?? 0m)), 2) }).ToList();
            }
            catch (Exception ex)
            {
                ErrorMessage = $"Receipts: {ex.Message}";
                Console.WriteLine($"[Rpt.Receipts] {ex.Message}");
            }
        }

        // ── Transport ─────────────────────────────────────────────────────────
        private void LoadTransport()
        {
            try {
                using var db=new MySqlConnection(_cs);
                var p=new DynamicParameters(); p.Add("S",StartDate); p.Add("E",EndDate);
                string sf=!string.IsNullOrEmpty(FilterStatus)?" AND status=@St":"";
                if(!string.IsNullOrEmpty(FilterStatus))p.Add("St",FilterStatus);
                TransportRequests=db.Query<dynamic>($@"SELECT id,request_number,mahberat_user_name,driver_name,
                    vehicle_plate,pickup_location,destination,requested_date,requested_time,status,
                    COALESCE(transport_cost,0) AS transport_cost,dispatcher_name,created_at
                    FROM transport_requests WHERE DATE(created_at) BETWEEN @S AND @E {sf} ORDER BY created_at DESC",p).ToList();
                TrTotal=TransportRequests.Count;
                TrPending=TransportRequests.Count(r=>(Convert.ToString(r.status)??"").Contains("Pending"));
                TrComplete=TransportRequests.Count(r=>{var s=Convert.ToString(r.status)??"";return s is "Paid" or "Completed" or "StaffApproved";});
                TrTotalCost=TransportRequests.Sum(r=>(decimal)(r.transport_cost??0m));
            } catch(Exception ex){Console.WriteLine($"[Rpt.Transport] {ex.Message}");}
        }

        // ── Weredas tab ───────────────────────────────────────────────────────
        private void LoadWeredasTab()
        {
            try
            {
                using var db = new MySqlConnection(_cs);
                EnsureSummaryColumns(db, "weredas");
                EnsureSummaryColumns(db, "mahberats");
                WerRatePerKg = GetDefaultRatePerKg(db);

                var p = new DynamicParameters();
                string dateCond = "";
                if (UseDateFilter)
                {
                    p.Add("S", StartDate);
                    p.Add("E", EndDate);
                    dateCond = "AND receipt_date BETWEEN @S AND @E";
                }

                bool scopedSc = IsScopedToSubCity;
                if (scopedSc)
                {
                    p.Add("ScName", SessionSubCityName.Trim().ToLowerInvariant());
                    p.Add("ScId", SessionSubCityId);
                }

                string filterKey = "";
                if (FilterWeredaId.HasValue && FilterWeredaId.Value > 0)
                {
                    var fn = db.QueryFirstOrDefault<string>("SELECT name FROM weredas WHERE id=@Id LIMIT 1", new { Id = FilterWeredaId.Value });
                    filterKey = (fn ?? "").Trim().ToLowerInvariant();
                }

                var weredaDefs = db.Query<dynamic>($@"
                    SELECT MIN(w.id) AS id,
                           MIN(TRIM(w.name)) AS wereda_name,
                           COALESCE(MAX(NULLIF(TRIM(w.subcity), '')), 'Yeka') AS subcity,
                           MAX(COALESCE(w.member_count, 0)) AS member_count,
                           COALESCE(MAX(NULLIF(w.site_name, '')), MAX(NULLIF(w.description, '')), '') AS site_name,
                           MAX(COALESCE(w.cleaning_penalty_pct, 0)) AS cleaning_penalty_pct,
                           COALESCE(MAX(NULLIF(w.remarks, '')), '') AS remarks,
                           MAX(COALESCE(w.is_active, 1)) AS is_active
                    FROM weredas w
                    WHERE 1=1
                      {(scopedSc ? "AND LOWER(TRIM(COALESCE(NULLIF(w.subcity, ''), 'Yeka'))) = @ScName" : "")}
                    GROUP BY LOWER(TRIM(w.name))", p).ToList();

                var mahStats = db.Query<dynamic>($@"
                    SELECT LOWER(TRIM(COALESCE(NULLIF(w.name, ''), NULLIF(m.wereda_name, ''), ''))) AS wkey,
                           COUNT(*) AS mah_cnt,
                           COALESCE(SUM(COALESCE(m.member_count, 0)), 0) AS mem_sum
                    FROM mahberats m
                    LEFT JOIN weredas w ON w.id = m.wereda_id
                    WHERE COALESCE(m.is_active, 1) = 1
                      {(scopedSc ? "AND (m.sub_city_id IS NULL OR m.sub_city_id = 0 OR m.sub_city_id = @ScId)" : "")}
                    GROUP BY wkey", p).ToDictionary(
                        r => (string)(r.wkey ?? ""),
                        r => (cnt: Convert.ToInt32(r.mah_cnt ?? 0), mem: Convert.ToInt32(r.mem_sum ?? 0)));

                string srScCond = scopedSc ? "AND (sub_city_id IS NULL OR sub_city_id = 0 OR sub_city_id = @ScId)" : "";
                string werScCond = scopedSc ? "AND (w.id IS NULL OR LOWER(TRIM(COALESCE(NULLIF(w.subcity, ''), 'Yeka'))) = @ScName)" : "";

                var recStats = db.Query<dynamic>($@"
                    SELECT LOWER(TRIM(COALESCE(NULLIF(w.name, ''), NULLIF(t.wname, ''), 'Unknown'))) AS wkey,
                           MAX(COALESCE(NULLIF(TRIM(w.name), ''), NULLIF(TRIM(t.wname), ''), 'Unknown')) AS display_wname,
                           COUNT(*) AS trips,
                           COALESCE(SUM(t.kg), 0) AS total_kg
                    FROM (
                        SELECT wereda_id, wereda_name AS wname, kilogram AS kg
                        FROM staff_receipts
                        WHERE (status IS NULL OR status NOT IN ('Rejected', 'MahberatRejected')) {dateCond} {srScCond}
                        UNION ALL
                        SELECT wereda_id, wereda_name, kilogram
                        FROM outsource_receipts
                        WHERE (status IS NULL OR status NOT IN ('Rejected', 'MahberatRejected')) {dateCond}
                        UNION ALL
                        SELECT wereda_id, wereda_name, kilogram
                        FROM private_company_receipts
                        WHERE (status IS NULL OR status NOT IN ('Rejected', 'MahberatRejected')) {dateCond}
                    ) t
                    LEFT JOIN weredas w ON w.id = t.wereda_id
                    WHERE 1=1 {werScCond}
                    GROUP BY wkey", p).ToDictionary(
                        r => (string)(r.wkey ?? ""),
                        r => (wname: (string)(r.display_wname ?? "Unknown"), trips: Convert.ToInt32(r.trips ?? 0), kg: Convert.ToDecimal(r.total_kg ?? 0m)));

                var seenKeys = new HashSet<string>();
                var rawRows = new List<dynamic>();

                foreach (var wd in weredaDefs)
                {
                    string wname = Convert.ToString(wd.wereda_name) ?? "";
                    string wkey = wname.Trim().ToLowerInvariant();
                    seenKeys.Add(wkey);
                    if (!string.IsNullOrEmpty(filterKey) && wkey != filterKey) continue;

                    recStats.TryGetValue(wkey, out var rec);
                    mahStats.TryGetValue(wkey, out var mah);
                    int memCount = Convert.ToInt32(wd.member_count ?? 0);
                    if (memCount <= 0 && mah.mem > 0) memCount = mah.mem;
                    string sub = Convert.ToString(wd.subcity) ?? "Yeka";
                    string nameLabel = mah.cnt > 0 ? $"{sub} ({mah.cnt} Mahberats)" : sub;

                    rawRows.Add(new
                    {
                        id = Convert.ToInt32(wd.id),
                        name = nameLabel,
                        wereda_name = wname,
                        member_count = memCount,
                        site_name = Convert.ToString(wd.site_name) ?? "",
                        cleaning_penalty_pct = Convert.ToDecimal(wd.cleaning_penalty_pct ?? 0m),
                        remarks = Convert.ToString(wd.remarks) ?? "",
                        is_active = Convert.ToBoolean(wd.is_active ?? true),
                        trips = rec.trips,
                        total_kg = rec.kg
                    });
                }

                foreach (var kv in recStats)
                {
                    if (seenKeys.Contains(kv.Key)) continue;
                    if (!string.IsNullOrEmpty(filterKey) && kv.Key != filterKey) continue;

                    rawRows.Add(new
                    {
                        id = 0,
                        name = "Unlinked Wereda",
                        wereda_name = kv.Value.wname,
                        member_count = 0,
                        site_name = "",
                        cleaning_penalty_pct = 0m,
                        remarks = "Unlinked receipts",
                        is_active = true,
                        trips = kv.Value.trips,
                        total_kg = kv.Value.kg
                    });
                }

                var list = BuildSummaryRows(rawRows, WerRatePerKg, WerLandfillRate)
                    .OrderBy(x => ExtractWeredaSortKey(x.WeredaName))
                    .ThenBy(x => x.WeredaName)
                    .ToList();

                if (OnlyWithReceipts) list = list.Where(r => r.Trips > 0).ToList();
                if (!string.IsNullOrWhiteSpace(SearchQuery))
                {
                    var sq = SearchQuery.Trim().ToLowerInvariant();
                    list = list.Where(r => (r.WeredaName + " " + r.Name + " " + r.SiteName + " " + r.Remarks).ToLowerInvariant().Contains(sq)).ToList();
                }

                WeredasList      = list;
                WerTotal         = WeredasList.Count;
                WerActive        = WeredasList.Count(r => r.IsActive);
                WerTotalMembers  = WeredasList.Sum(r => r.MemberCount);
                WerTotalKg       = WeredasList.Sum(r => r.TotalKg);
                WerTotalTrips    = WeredasList.Sum(r => r.Trips);
                WerTotalGross    = WeredasList.Sum(r => r.GrossPayment);
                WerTotalPenalty  = WeredasList.Sum(r => r.PenaltyAmount);
                WerTotalLandfill = WeredasList.Sum(r => r.LandfillFee);
                WerTotalNet      = WeredasList.Sum(r => r.NetPayment);

                if (!string.IsNullOrEmpty(filterKey)) p.Add("FKey", filterKey);
                if (!string.IsNullOrWhiteSpace(SearchQuery)) p.Add("WQ", $"%{SearchQuery.Trim().ToLowerInvariant()}%");

                string srDateCond = UseDateFilter ? "AND sr.receipt_date BETWEEN @S AND @E" : "";
                string orDateCond = UseDateFilter ? "AND or2.receipt_date BETWEEN @S AND @E" : "";
                string prDateCond = UseDateFilter ? "AND pr.receipt_date BETWEEN @S AND @E" : "";
                string srSubCond  = scopedSc ? "AND (sr.sub_city_id IS NULL OR sr.sub_city_id = 0 OR sr.sub_city_id = @ScId)" : "";

                var werTripRaw = db.Query<dynamic>($@"
                    SELECT t.id,
                           t.wereda_name,
                           t.entity_name,
                           t.plate_no,
                           t.driver_name,
                           t.time_text,
                           t.date_text,
                           t.kilogram,
                           t.receipt_no,
                           t.status,
                           t.image_url,
                           t.notes
                    FROM (
                        SELECT sr.id,
                               COALESCE(NULLIF(TRIM(w.name), ''), NULLIF(TRIM(sr.wereda_name), ''), 'Unknown') AS wereda_name,
                               COALESCE(NULLIF(TRIM(sr.mahberat_name), ''), m.name, 'Mahberat') AS entity_name,
                               COALESCE(TRIM(sr.plate_number), '') AS plate_no,
                               COALESCE(TRIM(sr.driver_name), '') AS driver_name,
                               COALESCE(TIME_FORMAT(sr.receipt_time, '%H:%i'), '') AS time_text,
                               COALESCE(DATE_FORMAT(COALESCE(sr.receipt_date, sr.registered_at), '%d/%m/%Y'), '') AS date_text,
                               DATE(COALESCE(sr.receipt_date, sr.registered_at)) AS sort_date,
                               COALESCE(TIME_FORMAT(sr.receipt_time, '%H:%i:%s'), TIME_FORMAT(sr.registered_at, '%H:%i:%s'), '00:00:00') AS sort_time,
                               COALESCE(sr.kilogram, 0) AS kilogram,
                               COALESCE(NULLIF(TRIM(sr.receipt_number), ''), CONCAT('SR-', sr.id)) AS receipt_no,
                               COALESCE(NULLIF(TRIM(sr.status), ''), 'Registered') AS status,
                               COALESCE(sr.image_url, '') AS image_url,
                               COALESCE(sr.notes, '') AS notes,
                               w.id AS wid,
                               w.subcity AS wsub
                        FROM staff_receipts sr
                        LEFT JOIN weredas w ON w.id = sr.wereda_id
                        LEFT JOIN mahberats m ON m.id = sr.mahberat_id
                        WHERE (sr.status IS NULL OR sr.status NOT IN ('Rejected', 'MahberatRejected'))
                          {srDateCond} {srSubCond}

                        UNION ALL

                        SELECT or2.id,
                               COALESCE(NULLIF(TRIM(w.name), ''), NULLIF(TRIM(or2.wereda_name), ''), 'Unknown') AS wereda_name,
                               COALESCE(
                                   NULLIF(TRIM(trq.mahberat_name), ''),
                                   NULLIF(TRIM(mb.name), ''),
                                   (SELECT NULLIF(TRIM(m2.name), '') FROM mahberats m2 WHERE m2.user_id = COALESCE(or2.mahberat_user_id, trq.mahberat_user_id) LIMIT 1),
                                   NULLIF(TRIM(or2.company_name), ''),
                                   'Outsource'
                               ) AS entity_name,
                               COALESCE(TRIM(or2.plate_number), '') AS plate_no,
                               COALESCE(TRIM(or2.driver_name), '') AS driver_name,
                               COALESCE(TIME_FORMAT(or2.receipt_time, '%H:%i'), '') AS time_text,
                               COALESCE(DATE_FORMAT(COALESCE(or2.receipt_date, or2.registered_at), '%d/%m/%Y'), '') AS date_text,
                               DATE(COALESCE(or2.receipt_date, or2.registered_at)) AS sort_date,
                               COALESCE(TIME_FORMAT(or2.receipt_time, '%H:%i:%s'), TIME_FORMAT(or2.registered_at, '%H:%i:%s'), '00:00:00') AS sort_time,
                               COALESCE(or2.kilogram, 0) AS kilogram,
                               COALESCE(NULLIF(TRIM(or2.receipt_number), ''), CONCAT('OS-', or2.id)) AS receipt_no,
                               COALESCE(NULLIF(TRIM(or2.status), ''), 'Registered') AS status,
                               COALESCE(or2.image_url, '') AS image_url,
                               COALESCE(or2.notes, '') AS notes,
                               w.id AS wid,
                               w.subcity AS wsub
                        FROM outsource_receipts or2
                        LEFT JOIN weredas w ON w.id = or2.wereda_id
                        LEFT JOIN transport_requests trq ON trq.id = or2.transport_request_id
                        LEFT JOIN users mu ON mu.id = or2.mahberat_user_id
                        LEFT JOIN mahberats mb ON mb.id = COALESCE(trq.mahberat_id, mu.mahberat_id)
                        WHERE (or2.status IS NULL OR or2.status NOT IN ('Rejected', 'MahberatRejected'))
                          {orDateCond}

                        UNION ALL

                        SELECT pr.id,
                               COALESCE(NULLIF(TRIM(w.name), ''), NULLIF(TRIM(pr.wereda_name), ''), 'Unknown') AS wereda_name,
                               COALESCE(NULLIF(TRIM(pr.company_name), ''), NULLIF(TRIM(pc.company_name), ''), 'Private') AS entity_name,
                               COALESCE(TRIM(pr.plate_number), '') AS plate_no,
                               COALESCE(TRIM(pr.driver_name), '') AS driver_name,
                               COALESCE(TIME_FORMAT(pr.receipt_time, '%H:%i'), '') AS time_text,
                               COALESCE(DATE_FORMAT(COALESCE(pr.receipt_date, pr.registered_at), '%d/%m/%Y'), '') AS date_text,
                               DATE(COALESCE(pr.receipt_date, pr.registered_at)) AS sort_date,
                               COALESCE(TIME_FORMAT(pr.receipt_time, '%H:%i:%s'), TIME_FORMAT(pr.registered_at, '%H:%i:%s'), '00:00:00') AS sort_time,
                               COALESCE(pr.kilogram, 0) AS kilogram,
                               COALESCE(NULLIF(TRIM(pr.receipt_number), ''), CONCAT('PR-', pr.id)) AS receipt_no,
                               COALESCE(NULLIF(TRIM(pr.status), ''), 'Registered') AS status,
                               COALESCE(pr.image_url, '') AS image_url,
                               COALESCE(pr.notes, '') AS notes,
                               w.id AS wid,
                               w.subcity AS wsub
                        FROM private_company_receipts pr
                        LEFT JOIN weredas w ON w.id = pr.wereda_id
                        LEFT JOIN private_cleaning_companies pc ON pc.id = pr.company_id
                        WHERE (pr.status IS NULL OR pr.status NOT IN ('Rejected', 'MahberatRejected'))
                          {prDateCond}
                    ) t
                    WHERE 1=1
                      {(scopedSc ? "AND (t.wid IS NULL OR LOWER(TRIM(COALESCE(NULLIF(t.wsub, ''), 'Yeka'))) = @ScName)" : "")}
                      {(!string.IsNullOrEmpty(filterKey) ? "AND LOWER(TRIM(t.wereda_name)) = @FKey" : "")}
                      {(!string.IsNullOrWhiteSpace(SearchQuery) ? "AND (LOWER(t.wereda_name) LIKE @WQ OR LOWER(t.entity_name) LIKE @WQ OR LOWER(t.driver_name) LIKE @WQ OR LOWER(t.plate_no) LIKE @WQ OR LOWER(t.receipt_no) LIKE @WQ)" : "")}
                    ORDER BY t.sort_date DESC, t.sort_time DESC, t.id DESC", p).ToList();

                WeredaTrips = werTripRaw.Select(r =>
                {
                    string wfull = Convert.ToString(r.wereda_name) ?? "";
                    decimal kg = Convert.ToDecimal(r.kilogram ?? 0m);
                    return new OutsourceTripRow
                    {
                        Id           = Convert.ToInt32(r.id),
                        WeredaName   = wfull,
                        WeredaShort  = FormatShortWereda(wfull),
                        CompanyName  = wfull,
                        MahberatName = Convert.ToString(r.entity_name) ?? "",
                        PlateNo      = Convert.ToString(r.plate_no) ?? "",
                        DriverName   = Convert.ToString(r.driver_name) ?? "",
                        TimeText     = Convert.ToString(r.time_text) ?? "",
                        DateText     = Convert.ToString(r.date_text) ?? "",
                        Kilogram     = kg,
                        TotalAmount  = Math.Round(kg * WerRatePerKg, 2),
                        ReceiptNo    = Convert.ToString(r.receipt_no) ?? "",
                        Status       = Convert.ToString(r.status) ?? "",
                        ImageUrl     = Convert.ToString(r.image_url) ?? "",
                        Notes        = Convert.ToString(r.notes) ?? ""
                    };
                }).ToList();
            }
            catch (Exception ex)
            {
                ErrorMessage = $"Weredas report: {ex.Message}";
                Console.WriteLine($"[Rpt.Weredas] {ex.Message}");
            }
        }

        // ── Shared Payment Summary helpers (Mahberats & Outsource) ───────────
        private static void EnsureSummaryColumns(MySqlConnection db, string tableName)
        {
            try { db.Execute($"ALTER TABLE {tableName} ADD COLUMN IF NOT EXISTS member_count INT NOT NULL DEFAULT 0"); } catch { }
            try { db.Execute($"ALTER TABLE {tableName} ADD COLUMN IF NOT EXISTS site_name VARCHAR(255) NULL DEFAULT NULL"); } catch { }
            try { db.Execute($"ALTER TABLE {tableName} ADD COLUMN IF NOT EXISTS cleaning_penalty_pct DECIMAL(5,2) NOT NULL DEFAULT 0"); } catch { }
            try { db.Execute($"ALTER TABLE {tableName} ADD COLUMN IF NOT EXISTS remarks VARCHAR(500) NULL DEFAULT NULL"); } catch { }
        }

        private static decimal GetDefaultRatePerKg(MySqlConnection db)
        {
            var rateStr = db.QueryFirstOrDefault<string>(
                "SELECT setting_value FROM system_settings WHERE setting_key='DefaultPricePerKg' LIMIT 1");
            return decimal.TryParse(rateStr, System.Globalization.NumberStyles.Any,
                System.Globalization.CultureInfo.InvariantCulture, out var parsedRate) && parsedRate > 0
                ? parsedRate
                : 2.018m;
        }

        private static List<PaymentSummaryRow> BuildSummaryRows(IEnumerable<dynamic> rows, decimal ratePerKg, decimal landfillRate)
        {
            return rows.Select(r =>
            {
                decimal kg = Convert.ToDecimal(r.total_kg ?? 0m);
                decimal penaltyPct = Convert.ToDecimal(r.cleaning_penalty_pct ?? 0m);
                decimal gross = Math.Round(kg * ratePerKg, 2);
                decimal penaltyAmt = penaltyPct > 0 ? Math.Round(gross * (penaltyPct / 100m), 2) : 0m;
                decimal landfill = Math.Round(kg * landfillRate, 2);
                decimal net = Math.Round(gross - (landfill + penaltyAmt), 2);

                return new PaymentSummaryRow
                {
                    Id = Convert.ToInt32(r.id),
                    Name = Convert.ToString(r.name) ?? "",
                    WeredaName = Convert.ToString(r.wereda_name) ?? "",
                    MemberCount = Convert.ToInt32(r.member_count ?? 0),
                    SiteName = Convert.ToString(r.site_name) ?? "",
                    TotalKg = kg,
                    Trips = Convert.ToInt32(r.trips ?? 0),
                    GrossPayment = gross,
                    PenaltyPct = penaltyPct,
                    PenaltyAmount = penaltyAmt,
                    LandfillFee = landfill,
                    NetPayment = net,
                    Remarks = Convert.ToString(r.remarks) ?? "",
                    IsActive = Convert.ToBoolean(r.is_active ?? true)
                };
            }).ToList();
        }

        private void LoadMahberatFeeSettings(MySqlConnection db)
        {
            try
            {
                var inv = System.Globalization.CultureInfo.InvariantCulture;
                var pf = db.QueryFirstOrDefault<string>("SELECT setting_value FROM system_settings WHERE setting_key = 'Mahberat_PenaltyFeePct' LIMIT 1");
                if (decimal.TryParse(pf, System.Globalization.NumberStyles.Any, inv, out var pfVal)) SavedPenaltyFeePct = pfVal;
                var sf = db.QueryFirstOrDefault<string>("SELECT setting_value FROM system_settings WHERE setting_key = 'Mahberat_ServiceFeePct' LIMIT 1");
                if (decimal.TryParse(sf, System.Globalization.NumberStyles.Any, inv, out var sfVal)) SavedServiceFeePct = sfVal;
                var pe = db.QueryFirstOrDefault<string>("SELECT setting_value FROM system_settings WHERE setting_key = 'Mahberat_PenaltyEtb' LIMIT 1");
                if (decimal.TryParse(pe, System.Globalization.NumberStyles.Any, inv, out var peVal)) SavedPenaltyEtb = peVal;

                var sysSettings = Services.SystemSettingsHelper.GetSubmissionAndLandfillSettings(db);
                LandfillPenaltyPct = sysSettings.LandfillPenaltyPct;
                LandfillPenaltyEtb = sysSettings.LandfillPenaltyEtb;

                var ovJson = db.QueryFirstOrDefault<string>("SELECT setting_value FROM system_settings WHERE setting_key = 'Mahberat_FeeOverrides' LIMIT 1");
                if (!string.IsNullOrWhiteSpace(ovJson))
                {
                    var parsed = System.Text.Json.JsonSerializer.Deserialize<Dictionary<string, MahberatPaymentModel.FeeSetting>>(ovJson);
                    if (parsed != null)
                        MahberatFeeOverrides = new Dictionary<string, MahberatPaymentModel.FeeSetting>(parsed, StringComparer.OrdinalIgnoreCase);
                }

                var overrides = db.Query<(string setting_key, string setting_value)>(
                    "SELECT setting_key, setting_value FROM system_settings WHERE setting_key LIKE 'MahberatFee_%'");
                foreach (var ov in overrides)
                {
                    var name = ov.setting_key.Substring("MahberatFee_".Length);
                    if (string.IsNullOrWhiteSpace(name) || string.IsNullOrWhiteSpace(ov.setting_value)) continue;
                    try
                    {
                        var parsed = System.Text.Json.JsonSerializer.Deserialize<MahberatPaymentModel.FeeSetting>(ov.setting_value);
                        if (parsed != null) MahberatFeeOverrides[name] = parsed;
                    }
                    catch { }
                }
            }
            catch { /* system_settings may not exist yet */ }
        }

        public async Task<IActionResult> OnPostSaveMahberatFeesAsync([FromForm] decimal penaltyFeePct, [FromForm] decimal serviceFeePct, [FromForm] decimal penaltyEtb)
        {
            if (!IsAuth())
                return new JsonResult(new { success = false, message = "Unauthorized" });

            using var db = new MySqlConnection(_cs);
            var inv = System.Globalization.CultureInfo.InvariantCulture;
            await db.ExecuteAsync(@"
                INSERT INTO system_settings (setting_key, setting_value) VALUES ('Mahberat_PenaltyFeePct', @V1) ON DUPLICATE KEY UPDATE setting_value = @V1;
                INSERT INTO system_settings (setting_key, setting_value) VALUES ('Mahberat_ServiceFeePct', @V2) ON DUPLICATE KEY UPDATE setting_value = @V2;
                INSERT INTO system_settings (setting_key, setting_value) VALUES ('Mahberat_PenaltyEtb', @V3) ON DUPLICATE KEY UPDATE setting_value = @V3;",
                new
                {
                    V1 = Math.Clamp(penaltyFeePct, 0m, 100m).ToString(inv),
                    V2 = Math.Clamp(serviceFeePct, 0m, 100m).ToString(inv),
                    V3 = Math.Max(0m, penaltyEtb).ToString(inv)
                });

            return new JsonResult(new { success = true });
        }

        // ── Mahberats tab ─────────────────────────────────────────────────────
        private void LoadMahberatsTab()
        {
            try
            {
                using var db = new MySqlConnection(_cs);
                EnsureSummaryColumns(db, "mahberats");
                MahRatePerKg = GetDefaultRatePerKg(db);
                LoadMahberatFeeSettings(db);

                var p = new DynamicParameters();
                string dateCondTr = "";
                string dateCondSr = "";
                string dateCondOr = "";
                if (UseDateFilter)
                {
                    p.Add("S", StartDate);
                    p.Add("E", EndDate);
                    dateCondTr = "AND DATE(COALESCE(tr.requested_date, tr.created_at)) BETWEEN @S AND @E";
                    dateCondSr = "AND DATE(COALESCE(sr.receipt_date, sr.registered_at)) BETWEEN @S AND @E";
                    dateCondOr = "AND DATE(COALESCE(o.receipt_date, o.registered_at)) BETWEEN @S AND @E";
                }

                string wfTr = "";
                string wfSr = "";
                string wfOr = "";
                if (FilterWeredaId.HasValue && FilterWeredaId.Value > 0)
                {
                    p.Add("WId", FilterWeredaId.Value);
                    wfSr = "AND (sr.wereda_id = @WId OR m.wereda_id = @WId)";
                    wfOr = "AND (o.wereda_id = @WId OR m.wereda_id = @WId OR dm.wereda_id = @WId)";
                    wfTr = "AND (m.wereda_id = @WId)";
                }

                // Match Financial -> Mahberat Payment exactly: all Billed Mahberat receipts & trips
                var combinedRows = db.Query<dynamic>($@"
                    SELECT COALESCE(NULLIF(TRIM(tr.mahberat_name), ''), m.name, tr.mahberat_user_name, 'Mahberat') AS mahberat_name,
                           COALESCE(NULLIF(TRIM(tr.pickup_location), ''), m.wereda_name, 'Wereda') AS wereda_name,
                           CAST(COALESCE(tr.actual_kilogram, 0) AS DECIMAL(18,2)) AS kg,
                           0 AS is_outsource
                    FROM transport_requests tr
                    LEFT JOIN mahberats m ON m.id = tr.mahberat_id OR m.user_id = tr.mahberat_user_id
                    WHERE (tr.mahberat_id IS NOT NULL OR tr.mahberat_user_id IS NOT NULL OR NULLIF(TRIM(tr.mahberat_name), '') IS NOT NULL)
                      AND tr.status = 'Billed'
                      AND NOT EXISTS (SELECT 1 FROM staff_receipts sr2 WHERE sr2.transport_request_id = tr.id)
                      AND NOT EXISTS (SELECT 1 FROM outsource_receipts o2 WHERE o2.transport_request_id = tr.id)
                      {dateCondTr} {wfTr}

                    UNION ALL

                    SELECT COALESCE(NULLIF(TRIM(sr.mahberat_name), ''), m.name, 'Mahberat') AS mahberat_name,
                           COALESCE(NULLIF(TRIM(sr.wereda_name), ''), m.wereda_name, 'Wereda') AS wereda_name,
                           CAST(COALESCE(sr.kilogram, 0) AS DECIMAL(18,2)) AS kg,
                           CASE WHEN LOWER(TRIM(COALESCE(du.role, ''))) = 'outsource_driver' THEN 1 ELSE 0 END AS is_outsource
                    FROM staff_receipts sr
                    LEFT JOIN mahberats m ON m.id = sr.mahberat_id OR ((sr.mahberat_id IS NULL OR sr.mahberat_id = 0) AND LOWER(TRIM(sr.mahberat_name)) = LOWER(TRIM(m.name)))
                    LEFT JOIN users du ON du.id = sr.driver_id
                    WHERE (sr.mahberat_id IS NOT NULL OR NULLIF(TRIM(sr.mahberat_name), '') IS NOT NULL)
                      AND sr.status = 'Billed'
                      {dateCondSr} {wfSr}

                    UNION ALL

                    SELECT COALESCE(NULLIF(TRIM(tr.mahberat_name), ''), m.name, dm.name, NULLIF(TRIM(o.wereda_name), ''), NULLIF(TRIM(o.company_name), ''), 'Mahberat') AS mahberat_name,
                           COALESCE(NULLIF(TRIM(o.wereda_name), ''), NULLIF(TRIM(tr.pickup_location), ''), m.wereda_name, dm.wereda_name, 'Wereda') AS wereda_name,
                           CAST(COALESCE(o.kilogram, 0) AS DECIMAL(18,2)) AS kg,
                           1 AS is_outsource
                    FROM outsource_receipts o
                    LEFT JOIN transport_requests tr ON tr.id = o.transport_request_id
                    LEFT JOIN mahberats m ON m.id = tr.mahberat_id OR m.user_id = tr.mahberat_user_id
                    LEFT JOIN users du ON du.id = COALESCE(o.driver_id, tr.driver_user_id)
                    LEFT JOIN mahberats dm ON dm.id = du.mahberat_id
                    WHERE o.status = 'Billed'
                      {dateCondOr} {wfOr}", p).ToList();

                var mahMeta = db.Query<dynamic>(@"
                    SELECT id, name, wereda_name, COALESCE(member_count, 0) AS member_count,
                           COALESCE(NULLIF(site_name, ''), NULLIF(address, ''), '') AS site_name,
                           COALESCE(cleaning_penalty_pct, 0) AS cleaning_penalty_pct,
                           COALESCE(remarks, '') AS remarks,
                           COALESCE(is_active, 1) AS is_active
                    FROM mahberats")
                    .GroupBy(x => ((string)(Convert.ToString(x.name) ?? "")).Trim(), StringComparer.OrdinalIgnoreCase)
                    .ToDictionary(g => g.Key, g => g.First(), StringComparer.OrdinalIgnoreCase);

                var mergedRows = combinedRows
                    .GroupBy(r => ((string)(Convert.ToString(r.mahberat_name) ?? "Mahberat")).Trim(), StringComparer.OrdinalIgnoreCase)
                    .Select(g =>
                    {
                        mahMeta.TryGetValue(g.Key, out var meta);
                        string metaWereda = meta != null ? (string)(Convert.ToString(meta.wereda_name) ?? "") : "";
                        string tripWereda = g.Select(x => (string)(Convert.ToString(x.wereda_name) ?? "")).FirstOrDefault(w => !string.IsNullOrWhiteSpace(w) && !string.Equals(w.Trim(), "Wereda", StringComparison.OrdinalIgnoreCase)) ?? "";
                        string wereda = !string.IsNullOrWhiteSpace(metaWereda) ? metaWereda.Trim()
                                        : !string.IsNullOrWhiteSpace(tripWereda) ? tripWereda.Trim()
                                        : "—";
                        bool hasOut = g.Any(x => Convert.ToInt32(x.is_outsource ?? 0) == 1);
                        string baseRem = meta != null ? (string)(Convert.ToString(meta.remarks) ?? "") : "";
                        string rem = hasOut
                            ? (string.IsNullOrWhiteSpace(baseRem) ? "Includes Outsource pickup" : (baseRem.Contains("Outsource", StringComparison.OrdinalIgnoreCase) ? baseRem : baseRem + " + Outsource pickup"))
                            : baseRem;
                        return (dynamic)new
                        {
                            id = meta != null ? (int)Convert.ToInt32(meta.id) : 0,
                            name = g.Key,
                            wereda_name = wereda,
                            member_count = meta != null ? (int)Convert.ToInt32(meta.member_count ?? 0) : 0,
                            site_name = meta != null && !string.IsNullOrWhiteSpace((string)(Convert.ToString(meta.site_name) ?? ""))
                                ? (string)Convert.ToString(meta.site_name)
                                : wereda,
                            cleaning_penalty_pct = meta != null ? (decimal)Convert.ToDecimal(meta.cleaning_penalty_pct ?? 0m) : 0m,
                            remarks = rem,
                            is_active = meta == null || Convert.ToBoolean(meta.is_active ?? true),
                            trips = g.Count(),
                            total_kg = g.Sum(x => (decimal)Convert.ToDecimal(x.kg ?? 0m))
                        };
                    })
                    .ToList();

                var list = BuildSummaryRows(mergedRows, MahRatePerKg, MahLandfillRate)
                    .OrderBy(x => x.WeredaName)
                    .ThenBy(x => x.Name)
                    .ToList();

                if (!string.IsNullOrWhiteSpace(SearchQuery))
                {
                    var sq = SearchQuery.Trim().ToLowerInvariant();
                    list = list.Where(r => (r.Name + " " + r.WeredaName + " " + r.SiteName).ToLowerInvariant().Contains(sq)).ToList();
                }

                MahberatsList    = list;
                MahTotal         = MahberatsList.Count;
                MahActive        = MahberatsList.Count(r => r.IsActive);
                MahTotalMembers  = MahberatsList.Sum(r => r.MemberCount);
                MahTotalKg       = MahberatsList.Sum(r => r.TotalKg);
                MahTotalTrips    = MahberatsList.Sum(r => r.Trips);
                MahTotalGross    = MahberatsList.Sum(r => r.GrossPayment);
                MahTotalPenalty  = MahberatsList.Sum(r => r.PenaltyAmount);
                MahTotalLandfill = MahberatsList.Sum(r => r.LandfillFee);
                MahTotalNet      = MahberatsList.Sum(r => r.NetPayment);

                string mahSearchCond = "";
                if (!string.IsNullOrWhiteSpace(SearchQuery))
                {
                    p.Add("MQ", $"%{SearchQuery.Trim().ToLowerInvariant()}%");
                    mahSearchCond = "AND (LOWER(COALESCE(t.mahberat_name,'')) LIKE @MQ OR LOWER(COALESCE(t.driver_name,'')) LIKE @MQ OR LOWER(COALESCE(t.plate_no,'')) LIKE @MQ OR LOWER(COALESCE(t.receipt_no,'')) LIKE @MQ OR LOWER(COALESCE(t.wereda_name,'')) LIKE @MQ)";
                }

                var mahTripRaw = db.Query<dynamic>($@"
                    SELECT t.id,
                           t.wereda_name,
                           t.mahberat_name,
                           t.plate_no,
                           t.driver_name,
                           t.time_text,
                           t.date_text,
                           t.kilogram,
                           t.receipt_no,
                           t.status,
                           t.image_url,
                           t.notes
                    FROM (
                        SELECT tr.id,
                               COALESCE(NULLIF(TRIM(tr.pickup_location), ''), w.name, m.wereda_name, '') AS wereda_name,
                               COALESCE(NULLIF(TRIM(tr.mahberat_name), ''), m.name, tr.mahberat_user_name, 'Mahberat') AS mahberat_name,
                               COALESCE(NULLIF(TRIM(tr.vehicle_plate), ''), v.plate_number, '') AS plate_no,
                               COALESCE(NULLIF(TRIM(tr.driver_name), ''), du.name, '') AS driver_name,
                               COALESCE(NULLIF(TRIM(tr.requested_time), ''), DATE_FORMAT(COALESCE(tr.requested_date, tr.created_at), '%H:%i'), '') AS time_text,
                               COALESCE(DATE_FORMAT(COALESCE(tr.requested_date, tr.created_at), '%d/%m/%Y'), '') AS date_text,
                               DATE(COALESCE(tr.requested_date, tr.created_at)) AS sort_date,
                               COALESCE(NULLIF(TRIM(tr.requested_time), ''), DATE_FORMAT(COALESCE(tr.requested_date, tr.created_at), '%H:%i:%s'), '00:00:00') AS sort_time,
                               COALESCE(tr.actual_kilogram, 0) AS kilogram,
                               COALESCE(NULLIF(TRIM(tr.receipt_number), ''), NULLIF(TRIM(tr.request_number), ''), CONCAT('TR-', tr.id)) AS receipt_no,
                               COALESCE(NULLIF(TRIM(tr.status), ''), 'Billed') AS status,
                               COALESCE(tr.receipt_photo_url, '') AS image_url,
                               COALESCE(tr.receipt_notes, '') AS notes
                        FROM transport_requests tr
                        LEFT JOIN mahberats m ON m.id = tr.mahberat_id OR m.user_id = tr.mahberat_user_id
                        LEFT JOIN weredas w ON w.id = tr.receipt_wereda_id
                        LEFT JOIN users du ON du.id = tr.driver_user_id
                        LEFT JOIN vehicles v ON v.id = tr.vehicle_id
                        WHERE (tr.mahberat_id IS NOT NULL OR tr.mahberat_user_id IS NOT NULL OR NULLIF(TRIM(tr.mahberat_name), '') IS NOT NULL)
                          AND tr.status = 'Billed'
                          AND NOT EXISTS (SELECT 1 FROM staff_receipts sr2 WHERE sr2.transport_request_id = tr.id)
                          AND NOT EXISTS (SELECT 1 FROM outsource_receipts o2 WHERE o2.transport_request_id = tr.id)
                          {dateCondTr} {wfTr}

                        UNION ALL

                        SELECT sr.id,
                               COALESCE(NULLIF(TRIM(sr.wereda_name), ''), w.name, m.wereda_name, '') AS wereda_name,
                               COALESCE(NULLIF(TRIM(sr.mahberat_name), ''), m.name, 'Mahberat') AS mahberat_name,
                               COALESCE(TRIM(sr.plate_number), '') AS plate_no,
                               COALESCE(TRIM(sr.driver_name), '') AS driver_name,
                               COALESCE(TIME_FORMAT(sr.receipt_time, '%H:%i'), '') AS time_text,
                               COALESCE(DATE_FORMAT(COALESCE(sr.receipt_date, sr.registered_at), '%d/%m/%Y'), '') AS date_text,
                               DATE(COALESCE(sr.receipt_date, sr.registered_at)) AS sort_date,
                               COALESCE(TIME_FORMAT(sr.receipt_time, '%H:%i:%s'), TIME_FORMAT(sr.registered_at, '%H:%i:%s'), '00:00:00') AS sort_time,
                               COALESCE(sr.kilogram, 0) AS kilogram,
                               COALESCE(NULLIF(TRIM(sr.receipt_number), ''), CONCAT('SR-', sr.id)) AS receipt_no,
                               COALESCE(NULLIF(TRIM(sr.status), ''), 'Billed') AS status,
                               COALESCE(sr.image_url, '') AS image_url,
                               COALESCE(sr.notes, '') AS notes
                        FROM staff_receipts sr
                        LEFT JOIN mahberats m ON (sr.mahberat_id = m.id OR ((sr.mahberat_id IS NULL OR sr.mahberat_id = 0) AND LOWER(TRIM(sr.mahberat_name)) = LOWER(TRIM(m.name))))
                        LEFT JOIN weredas w ON w.id = sr.wereda_id
                        WHERE (sr.mahberat_id IS NOT NULL OR NULLIF(TRIM(sr.mahberat_name), '') IS NOT NULL)
                          AND sr.status = 'Billed'
                          {dateCondSr} {wfSr}

                        UNION ALL

                        SELECT o.id,
                               COALESCE(NULLIF(TRIM(o.wereda_name), ''), w.name, NULLIF(TRIM(tr.pickup_location), ''), m.wereda_name, dm.wereda_name, '') AS wereda_name,
                               COALESCE(NULLIF(TRIM(tr.mahberat_name), ''), m.name, dm.name, NULLIF(TRIM(o.wereda_name), ''), NULLIF(TRIM(o.company_name), ''), 'Mahberat') AS mahberat_name,
                               COALESCE(NULLIF(TRIM(o.plate_number), ''), tr.vehicle_plate, '') AS plate_no,
                               COALESCE(NULLIF(TRIM(o.driver_name), ''), du.name, '') AS driver_name,
                               COALESCE(TIME_FORMAT(o.receipt_time, '%H:%i'), '') AS time_text,
                               COALESCE(DATE_FORMAT(COALESCE(o.receipt_date, o.registered_at), '%d/%m/%Y'), '') AS date_text,
                               DATE(COALESCE(o.receipt_date, o.registered_at)) AS sort_date,
                               COALESCE(TIME_FORMAT(o.receipt_time, '%H:%i:%s'), TIME_FORMAT(o.registered_at, '%H:%i:%s'), '00:00:00') AS sort_time,
                               COALESCE(o.kilogram, 0) AS kilogram,
                               COALESCE(NULLIF(TRIM(o.receipt_number), ''), tr.request_number, CONCAT('OS-', o.id)) AS receipt_no,
                               COALESCE(NULLIF(TRIM(o.status), ''), 'Billed') AS status,
                               COALESCE(o.image_url, '') AS image_url,
                               COALESCE(o.notes, '') AS notes
                        FROM outsource_receipts o
                        LEFT JOIN transport_requests tr ON tr.id = o.transport_request_id
                        LEFT JOIN mahberats m ON m.id = tr.mahberat_id OR m.user_id = tr.mahberat_user_id
                        LEFT JOIN users du ON du.id = COALESCE(o.driver_id, tr.driver_user_id)
                        LEFT JOIN mahberats dm ON dm.id = du.mahberat_id
                        LEFT JOIN weredas w ON w.id = o.wereda_id
                        WHERE o.status = 'Billed'
                          {dateCondOr} {wfOr}
                    ) t
                    WHERE 1=1
                      {mahSearchCond}
                    ORDER BY t.sort_date DESC, t.sort_time DESC, t.id DESC", p).ToList();

                MahberatTrips = mahTripRaw.Select(r =>
                {
                    string wfull = Convert.ToString(r.wereda_name) ?? "";
                    decimal kg = Convert.ToDecimal(r.kilogram ?? 0m);
                    return new OutsourceTripRow
                    {
                        Id          = Convert.ToInt32(r.id),
                        WeredaName  = wfull,
                        WeredaShort = FormatShortWereda(wfull),
                        CompanyName = Convert.ToString(r.mahberat_name) ?? "",
                        PlateNo     = Convert.ToString(r.plate_no) ?? "",
                        DriverName  = Convert.ToString(r.driver_name) ?? "",
                        TimeText    = Convert.ToString(r.time_text) ?? "",
                        DateText    = Convert.ToString(r.date_text) ?? "",
                        Kilogram    = kg,
                        TotalAmount = Math.Round(kg * MahRatePerKg, 2),
                        ReceiptNo   = Convert.ToString(r.receipt_no) ?? "",
                        Status      = Convert.ToString(r.status) ?? "",
                        ImageUrl    = Convert.ToString(r.image_url) ?? "",
                        Notes       = Convert.ToString(r.notes) ?? ""
                    };
                }).ToList();
            }
            catch (Exception ex)
            {
                ErrorMessage = $"Mahberats report: {ex.Message}";
                Console.WriteLine($"[Rpt.Mahberats] {ex.Message}");
            }
        }

        private static int ExtractWeredaSortKey(string wereda)
        {
            var digits = new string((wereda ?? "").Where(char.IsDigit).ToArray());
            return int.TryParse(digits, out int n) ? n : int.MaxValue;
        }

        // ── Vehicles tab ──────────────────────────────────────────────────────
        private void LoadVehiclesTab()
        {
            try
            {
                using var db = new MySqlConnection(_cs);
                VehRatePerKg = GetDefaultRatePerKg(db);

                var vehRows = db.Query<dynamic>(@"
                    SELECT v.id,
                           COALESCE(v.plate_number, '') AS plate_number,
                           COALESCE(v.vehicle_type, '') AS vehicle_type,
                           COALESCE(v.vehicle_category, '') AS vehicle_category,
                           COALESCE(v.model, '') AS model,
                           COALESCE(v.color, '') AS color,
                           COALESCE(v.status, 'Available') AS status,
                           COALESCE(NULLIF(TRIM(v.driver_name), ''), u.name, '') AS driver_name,
                           COALESCE(u.role, '') AS driver_role,
                           COALESCE(NULLIF(u.sub_city_id, 0), NULLIF(mh.sub_city_id, 0), 0) AS sub_city_id,
                           COALESCE(sc.name, '') AS sub_city_name,
                           COALESCE(mh.name, '') AS mahberat_name
                    FROM vehicles v
                    LEFT JOIN users u ON u.id = COALESCE(NULLIF(v.driver_user_id, 0), v.driver_id)
                    LEFT JOIN mahberats mh ON mh.id = v.mahberat_id
                    LEFT JOIN sub_cities sc ON sc.id = COALESCE(NULLIF(u.sub_city_id, 0), mh.sub_city_id)").ToList();

                var p = new DynamicParameters();
                string dateCond = "";
                if (UseDateFilter)
                {
                    p.Add("S", StartDate);
                    p.Add("E", EndDate);
                    dateCond = "AND receipt_date BETWEEN @S AND @E";
                }

                static string NormCat(string? raw)
                {
                    var s = (raw ?? "").Trim().ToLowerInvariant();
                    if (s.Contains("gov") || s.Contains("gev")) return "Government";
                    if (s.Contains("mah")) return "Wereda Mahaber";
                    if (s.Contains("out")) return "Outsource";
                    if (s.Contains("pri")) return "Private";
                    return string.IsNullOrWhiteSpace(raw) ? "Other" : raw.Trim();
                }

                var allRows = vehRows.Select(v =>
                {
                    int scId = Convert.ToInt32(v.sub_city_id ?? 0);
                    string scName = Convert.ToString(v.sub_city_name) ?? "";
                    if (string.IsNullOrWhiteSpace(scName)) scName = scId > 0 ? $"Sub-City #{scId}" : "City-Wide / Unassigned";
                    string rawCat = Convert.ToString(v.vehicle_category) ?? "";
                    string dRole = Convert.ToString(v.driver_role) ?? "";

                    return new VehicleReportRow
                    {
                        Id           = Convert.ToInt32(v.id),
                        PlateNumber  = (Convert.ToString(v.plate_number) ?? "").Trim(),
                        VehicleType  = Convert.ToString(v.vehicle_type) ?? "",
                        RawCategory  = rawCat,
                        Category     = NormCat(rawCat),
                        Model        = Convert.ToString(v.model) ?? "",
                        Color        = Convert.ToString(v.color) ?? "",
                        Status       = Convert.ToString(v.status) ?? "Available",
                        DriverName   = Convert.ToString(v.driver_name) ?? "",
                        DriverRole   = string.IsNullOrWhiteSpace(dRole) ? "" : FormatDriverRoleDisplay(dRole),
                        SubCityId    = scId,
                        SubCityName  = scName,
                        MahberatName = Convert.ToString(v.mahberat_name) ?? ""
                    };
                }).ToList();

                // Aggregate receipts per vehicle matching by vehicle_id OR plate_number (handles NULL vehicle_id receipts)
                var mahRecs = db.Query<dynamic>($@"
                    SELECT COALESCE(vehicle_id, 0) AS vid,
                           LOWER(TRIM(COALESCE(plate_number, ''))) AS plate,
                           COUNT(*) AS trips,
                           COALESCE(SUM(kilogram), 0) AS kg
                    FROM staff_receipts
                    WHERE (status IS NULL OR status NOT IN ('Rejected', 'MahberatRejected')) {dateCond}
                    GROUP BY COALESCE(vehicle_id, 0), LOWER(TRIM(COALESCE(plate_number, '')))", p).ToList();

                var outRecs = db.Query<dynamic>($@"
                    SELECT COALESCE(vehicle_id, 0) AS vid,
                           LOWER(TRIM(COALESCE(plate_number, ''))) AS plate,
                           COUNT(*) AS trips,
                           COALESCE(SUM(kilogram), 0) AS kg
                    FROM outsource_receipts
                    WHERE (status IS NULL OR status NOT IN ('Rejected', 'MahberatRejected')) {dateCond}
                    GROUP BY COALESCE(vehicle_id, 0), LOWER(TRIM(COALESCE(plate_number, '')))", p).ToList();

                var priRecs = db.Query<dynamic>($@"
                    SELECT COALESCE(vehicle_id, 0) AS vid,
                           LOWER(TRIM(COALESCE(plate_number, ''))) AS plate,
                           COUNT(*) AS trips,
                           COALESCE(SUM(kilogram), 0) AS kg
                    FROM private_company_receipts
                    WHERE (status IS NULL OR status NOT IN ('Rejected', 'MahberatRejected')) {dateCond}
                    GROUP BY COALESCE(vehicle_id, 0), LOWER(TRIM(COALESCE(plate_number, '')))", p).ToList();

                VehicleReportRow? MatchVehicle(int vid, string plate)
                {
                    if (vid > 0)
                    {
                        var byId = allRows.FirstOrDefault(x => x.Id == vid);
                        if (byId != null) return byId;
                    }
                    if (!string.IsNullOrWhiteSpace(plate))
                    {
                        var byPlate = allRows.FirstOrDefault(x => x.PlateNumber.Equals(plate, StringComparison.OrdinalIgnoreCase));
                        if (byPlate != null) return byPlate;
                    }
                    return null;
                }

                foreach (var r in mahRecs)
                {
                    var v = MatchVehicle(Convert.ToInt32(r.vid), Convert.ToString(r.plate) ?? "");
                    if (v == null) continue;
                    v.MahTrips += Convert.ToInt32(r.trips ?? 0);
                    v.MahKg    += Convert.ToDecimal(r.kg ?? 0m);
                }
                foreach (var r in outRecs)
                {
                    var v = MatchVehicle(Convert.ToInt32(r.vid), Convert.ToString(r.plate) ?? "");
                    if (v == null) continue;
                    v.OutTrips += Convert.ToInt32(r.trips ?? 0);
                    v.OutKg    += Convert.ToDecimal(r.kg ?? 0m);
                }
                foreach (var r in priRecs)
                {
                    var v = MatchVehicle(Convert.ToInt32(r.vid), Convert.ToString(r.plate) ?? "");
                    if (v == null) continue;
                    v.PriTrips += Convert.ToInt32(r.trips ?? 0);
                    v.PriKg    += Convert.ToDecimal(r.kg ?? 0m);
                }

                foreach (var v in allRows)
                {
                    v.TotalAmt = Math.Round(v.TotalKg * VehRatePerKg, 2);
                }

                int? effectiveSubCityId = IsScopedToSubCity ? SessionSubCityId : FilterSubCityId;
                if (IsScopedToSubCity) FilterSubCityId = SessionSubCityId;

                IEnumerable<VehicleReportRow> scoped = allRows;
                if (effectiveSubCityId.HasValue)
                {
                    scoped = effectiveSubCityId.Value == -1
                        ? scoped.Where(v => v.SubCityId == 0)
                        : (effectiveSubCityId.Value > 0 ? scoped.Where(v => v.SubCityId == effectiveSubCityId.Value) : scoped);
                }

                var scopedList = scoped.ToList();
                VehGovCount   = scopedList.Count(v => v.Category == "Government");
                VehMahCount   = scopedList.Count(v => v.Category == "Wereda Mahaber");
                VehOutCount   = scopedList.Count(v => v.Category == "Outsource");
                VehPriCount   = scopedList.Count(v => v.Category == "Private");
                VehOtherCount = scopedList.Count(v => v.Category != "Government" && v.Category != "Wereda Mahaber" && v.Category != "Outsource" && v.Category != "Private");

                if (!string.IsNullOrWhiteSpace(FilterVehicleCategory) && !FilterVehicleCategory.Equals("All", StringComparison.OrdinalIgnoreCase))
                {
                    scoped = FilterVehicleCategory.Equals("Other", StringComparison.OrdinalIgnoreCase)
                        ? scoped.Where(v => v.Category != "Government" && v.Category != "Wereda Mahaber" && v.Category != "Outsource" && v.Category != "Private")
                        : scoped.Where(v => v.Category.Equals(FilterVehicleCategory, StringComparison.OrdinalIgnoreCase));
                }
                if (!string.IsNullOrWhiteSpace(FilterStatus))
                {
                    scoped = scoped.Where(v => v.Status.Equals(FilterStatus, StringComparison.OrdinalIgnoreCase));
                }
                if (OnlyWithReceipts)
                {
                    scoped = scoped.Where(v => v.TotalTrips > 0);
                }
                if (!string.IsNullOrWhiteSpace(SearchQuery))
                {
                    var q = SearchQuery.Trim();
                    scoped = scoped.Where(v =>
                        v.PlateNumber.Contains(q, StringComparison.OrdinalIgnoreCase) ||
                        v.DriverName.Contains(q, StringComparison.OrdinalIgnoreCase) ||
                        v.VehicleType.Contains(q, StringComparison.OrdinalIgnoreCase) ||
                        v.Model.Contains(q, StringComparison.OrdinalIgnoreCase) ||
                        v.SubCityName.Contains(q, StringComparison.OrdinalIgnoreCase));
                }

                VehicleList = scoped
                    .OrderByDescending(v => v.TotalKg)
                    .ThenByDescending(v => v.TotalTrips)
                    .ThenBy(v => v.PlateNumber)
                    .ToList();

                VehTotal      = VehicleList.Count;
                VehAvail      = VehicleList.Count(v => v.Status.Equals("Available", StringComparison.OrdinalIgnoreCase));
                VehAssigned   = VehicleList.Count(v => v.Status.Equals("Assigned", StringComparison.OrdinalIgnoreCase));
                VehMaint      = VehicleList.Count(v => v.Status.Equals("Maintenance", StringComparison.OrdinalIgnoreCase));
                VehTotalTrips = VehicleList.Sum(v => v.TotalTrips);
                VehTotalKg    = VehicleList.Sum(v => v.TotalKg);
                VehTotalAmt   = VehicleList.Sum(v => v.TotalAmt);
            }
            catch (Exception ex)
            {
                ErrorMessage = $"Vehicles report: {ex.Message}";
                Console.WriteLine($"[Rpt.Vehicles] {ex.Message}");
            }
        }

        // ── Drivers tab ───────────────────────────────────────────────────────
        private void LoadDriversTab()
        {
            try
            {
                using var db = new MySqlConnection(_cs);

                // 1. Load all app driver accounts from users + linked HR/vehicle info
                var userDrivers = db.Query<dynamic>($@"
                    SELECT u.id AS user_id,
                           u.name,
                           COALESCE(u.email, '') AS email,
                           COALESCE(u.phone, '') AS phone,
                           COALESCE(u.role, '') AS role,
                           COALESCE(u.is_active, 1) AS is_active,
                           COALESCE(u.sub_city_id, 0) AS sub_city_id,
                           COALESCE(sc.name, '') AS sub_city_name,
                           {RoleHelper.DriverCategorySqlCase("u")} AS category,
                           COALESCE(oc.company_name, pc.company_name, mh.name, '') AS linked_name,
                           d.id AS legacy_driver_id,
                           COALESCE(d.license_number, '') AS license_number,
                           COALESCE(d.license_type, '') AS license_type,
                           COALESCE(DATE_FORMAT(d.license_expiry, '%Y-%m-%d'), '') AS license_expiry,
                           COALESCE(v.plate_number, '') AS assigned_plate
                    FROM users u
                    LEFT JOIN sub_cities sc ON sc.id = u.sub_city_id
                    LEFT JOIN outsource_companies oc ON oc.id = u.outsource_company_id
                    LEFT JOIN private_cleaning_companies pc ON pc.id = u.private_company_id
                    LEFT JOIN mahberats mh ON mh.id = u.mahberat_id
                    LEFT JOIN drivers d ON LOWER(TRIM(d.email)) = LOWER(TRIM(u.email)) AND u.email IS NOT NULL AND u.email != ''
                    LEFT JOIN vehicles v ON v.driver_user_id = u.id
                    WHERE u.role IN ({RoleHelper.DriverRolesSqlIn})").ToList();

                var allRows = new List<DriverReportRow>();
                var matchedLegacyIds = new HashSet<int>();
                var matchedUserEmails = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

                foreach (var u in userDrivers)
                {
                    int uid = Convert.ToInt32(u.user_id);
                    int? legId = u.legacy_driver_id != null ? Convert.ToInt32(u.legacy_driver_id) : (int?)null;
                    if (legId.HasValue) matchedLegacyIds.Add(legId.Value);

                    string email = Convert.ToString(u.email) ?? "";
                    if (!string.IsNullOrWhiteSpace(email)) matchedUserEmails.Add(email.Trim());

                    string roleRaw = Convert.ToString(u.role) ?? "";
                    string cat = Convert.ToString(u.category) ?? "Other";
                    string linked = Convert.ToString(u.linked_name) ?? "";
                    if (string.IsNullOrWhiteSpace(linked))
                    {
                        linked = cat switch
                        {
                            "Government" => "Government Fleet",
                            "Mahberate"  => "Wereda Mahberat",
                            "Other" when roleRaw.Equals("agency_driver", StringComparison.OrdinalIgnoreCase) => "Agency Fleet",
                            _ => ""
                        };
                    }

                    int scId = Convert.ToInt32(u.sub_city_id ?? 0);
                    string scName = Convert.ToString(u.sub_city_name) ?? "";
                    if (string.IsNullOrWhiteSpace(scName)) scName = scId > 0 ? $"Sub-City #{scId}" : "City-Wide / Unassigned";

                    allRows.Add(new DriverReportRow
                    {
                        UserId          = uid,
                        LegacyDriverId  = legId,
                        Name            = Convert.ToString(u.name) ?? "",
                        Email           = email,
                        Phone           = Convert.ToString(u.phone) ?? "",
                        RoleRaw         = roleRaw,
                        RoleDisplay     = FormatDriverRoleDisplay(roleRaw),
                        Category        = cat,
                        CategoryDisplay = cat == "Mahberate" ? "Wereda Mahberat" : cat,
                        LinkedName      = linked,
                        SubCityId       = scId,
                        SubCityName     = scName,
                        AssignedPlate   = Convert.ToString(u.assigned_plate) ?? "",
                        LicenseNumber   = Convert.ToString(u.license_number) ?? "",
                        LicenseType     = Convert.ToString(u.license_type) ?? "",
                        LicenseExpiry   = Convert.ToString(u.license_expiry) ?? "",
                        IsActive        = Convert.ToBoolean(u.is_active ?? true)
                    });
                }

                // 2. Include unlinked legacy drivers (from `drivers` table not in `users`)
                var legacyDrivers = db.Query<dynamic>(@"
                    SELECT d.id, d.full_name, COALESCE(d.phone,'') AS phone, COALESCE(d.email,'') AS email,
                           COALESCE(d.license_number,'') AS license_number, COALESCE(d.license_type,'') AS license_type,
                           COALESCE(DATE_FORMAT(d.license_expiry,'%Y-%m-%d'),'') AS license_expiry,
                           COALESCE(d.is_active,1) AS is_active, COALESCE(d.driver_category,'') AS driver_category
                    FROM drivers d").ToList();

                foreach (var ld in legacyDrivers)
                {
                    int lid = Convert.ToInt32(ld.id);
                    string lemail = (Convert.ToString(ld.email) ?? "").Trim();
                    if (matchedLegacyIds.Contains(lid)) continue;
                    if (!string.IsNullOrWhiteSpace(lemail) && matchedUserEmails.Contains(lemail)) continue;

                    string dcat = RoleHelper.NormalizeDriverCategory(Convert.ToString(ld.driver_category));
                    string cat = dcat switch
                    {
                        "government" => "Government",
                        "mahberate"  => "Mahberate",
                        "outsource"  => "Outsource",
                        "private"    => "Private",
                        _            => "Other"
                    };

                    allRows.Add(new DriverReportRow
                    {
                        UserId          = 0,
                        LegacyDriverId  = lid,
                        Name            = Convert.ToString(ld.full_name) ?? "",
                        Email           = lemail,
                        Phone           = Convert.ToString(ld.phone) ?? "",
                        RoleRaw         = "legacy_driver",
                        RoleDisplay     = "Legacy Driver",
                        Category        = cat,
                        CategoryDisplay = cat == "Mahberate" ? "Wereda Mahberat" : cat,
                        LinkedName      = "Legacy HR Record",
                        SubCityId       = 0,
                        SubCityName     = "Unassigned",
                        LicenseNumber   = Convert.ToString(ld.license_number) ?? "",
                        LicenseType     = Convert.ToString(ld.license_type) ?? "",
                        LicenseExpiry   = Convert.ToString(ld.license_expiry) ?? "",
                        IsActive        = Convert.ToBoolean(ld.is_active ?? true)
                    });
                }

                // 3. Aggregate receipt counts, KG, and ETB across Mahberat, Outsource, and Private
                var p = new DynamicParameters();
                string dateCond = "";
                if (UseDateFilter)
                {
                    p.Add("S", StartDate);
                    p.Add("E", EndDate);
                    dateCond = "AND receipt_date BETWEEN @S AND @E";
                }

                var mahRecs = db.Query<dynamic>($@"
                    SELECT COALESCE(driver_id, 0) AS driver_id,
                           LOWER(TRIM(COALESCE(driver_name, ''))) AS dname,
                           COUNT(*) AS trips,
                           COALESCE(SUM(kilogram), 0) AS kg,
                           COALESCE(SUM(COALESCE(NULLIF(total_price, 0), ROUND(kilogram * price, 2))), 0) AS amt
                    FROM staff_receipts
                    WHERE (status IS NULL OR status NOT IN ('Rejected', 'MahberatRejected')) {dateCond}
                    GROUP BY COALESCE(driver_id, 0), LOWER(TRIM(COALESCE(driver_name, '')))", p).ToList();

                var outRecs = db.Query<dynamic>($@"
                    SELECT COALESCE(driver_id, 0) AS driver_id,
                           LOWER(TRIM(COALESCE(driver_name, ''))) AS dname,
                           COUNT(*) AS trips,
                           COALESCE(SUM(kilogram), 0) AS kg,
                           COALESCE(SUM(COALESCE(NULLIF(total_price, 0), ROUND(kilogram * price, 2))), 0) AS amt
                    FROM outsource_receipts
                    WHERE (status IS NULL OR status NOT IN ('Rejected', 'MahberatRejected')) {dateCond}
                    GROUP BY COALESCE(driver_id, 0), LOWER(TRIM(COALESCE(driver_name, '')))", p).ToList();

                var priRecs = db.Query<dynamic>($@"
                    SELECT COALESCE(driver_id, 0) AS driver_id,
                           LOWER(TRIM(COALESCE(driver_name, ''))) AS dname,
                           COUNT(*) AS trips,
                           COALESCE(SUM(kilogram), 0) AS kg,
                           COALESCE(SUM(COALESCE(NULLIF(total_amount, 0), ROUND(kilogram * price, 2))), 0) AS amt
                    FROM private_company_receipts
                    WHERE (status IS NULL OR status NOT IN ('Rejected', 'MahberatRejected')) {dateCond}
                    GROUP BY COALESCE(driver_id, 0), LOWER(TRIM(COALESCE(driver_name, '')))", p).ToList();

                DriverReportRow? MatchDriver(int did, string dname)
                {
                    if (did > 0)
                    {
                        var byUser = allRows.FirstOrDefault(r => r.UserId == did);
                        if (byUser != null) return byUser;
                        var byLegacy = allRows.FirstOrDefault(r => r.LegacyDriverId == did);
                        if (byLegacy != null) return byLegacy;
                    }
                    if (!string.IsNullOrWhiteSpace(dname))
                        return allRows.FirstOrDefault(r => r.Name.Trim().Equals(dname, StringComparison.OrdinalIgnoreCase));
                    return null;
                }

                foreach (var r in mahRecs)
                {
                    var drv = MatchDriver(Convert.ToInt32(r.driver_id), Convert.ToString(r.dname) ?? "");
                    if (drv == null) continue;
                    drv.MahTrips += Convert.ToInt32(r.trips ?? 0);
                    drv.MahKg    += Convert.ToDecimal(r.kg ?? 0m);
                    drv.MahAmt   += Convert.ToDecimal(r.amt ?? 0m);
                }
                foreach (var r in outRecs)
                {
                    var drv = MatchDriver(Convert.ToInt32(r.driver_id), Convert.ToString(r.dname) ?? "");
                    if (drv == null) continue;
                    drv.OutTrips += Convert.ToInt32(r.trips ?? 0);
                    drv.OutKg    += Convert.ToDecimal(r.kg ?? 0m);
                    drv.OutAmt   += Convert.ToDecimal(r.amt ?? 0m);
                }
                foreach (var r in priRecs)
                {
                    var drv = MatchDriver(Convert.ToInt32(r.driver_id), Convert.ToString(r.dname) ?? "");
                    if (drv == null) continue;
                    drv.PriTrips += Convert.ToInt32(r.trips ?? 0);
                    drv.PriKg    += Convert.ToDecimal(r.kg ?? 0m);
                    drv.PriAmt   += Convert.ToDecimal(r.amt ?? 0m);
                }

                // Compute category counts before category filter, after sub-city filter (always scoped for sub-city users)
                int? effectiveSubCityId = IsScopedToSubCity ? SessionSubCityId : FilterSubCityId;
                if (IsScopedToSubCity) FilterSubCityId = SessionSubCityId;

                IEnumerable<DriverReportRow> scoped = allRows;
                if (effectiveSubCityId.HasValue)
                {
                    scoped = effectiveSubCityId.Value == -1
                        ? scoped.Where(r => r.SubCityId == 0)
                        : (effectiveSubCityId.Value > 0 ? scoped.Where(r => r.SubCityId == effectiveSubCityId.Value) : scoped);
                }

                var scopedList = scoped.ToList();
                DrvGovCount   = scopedList.Count(r => r.Category == "Government");
                DrvMahCount   = scopedList.Count(r => r.Category == "Mahberate");
                DrvOutCount   = scopedList.Count(r => r.Category == "Outsource");
                DrvPriCount   = scopedList.Count(r => r.Category == "Private");
                DrvOtherCount = scopedList.Count(r => r.Category == "Other");

                if (!string.IsNullOrWhiteSpace(FilterDriverCategory) && !FilterDriverCategory.Equals("All", StringComparison.OrdinalIgnoreCase))
                {
                    scoped = scoped.Where(r => r.Category.Equals(FilterDriverCategory, StringComparison.OrdinalIgnoreCase));
                }
                if (OnlyWithReceipts)
                {
                    scoped = scoped.Where(r => r.TotalTrips > 0);
                }

                DriverList = scoped
                    .OrderByDescending(r => r.TotalTrips)
                    .ThenByDescending(r => r.TotalAmt)
                    .ThenBy(r => r.Category)
                    .ThenBy(r => r.Name)
                    .ToList();

                DrvTotal      = DriverList.Count;
                DrvActive     = DriverList.Count(r => r.IsActive);
                DrvTotalTrips = DriverList.Sum(r => r.TotalTrips);
                DrvTotalKg    = DriverList.Sum(r => r.TotalKg);
                DrvTotalAmt   = DriverList.Sum(r => r.TotalAmt);
            }
            catch (Exception ex)
            {
                ErrorMessage = $"Drivers report: {ex.Message}";
                Console.WriteLine($"[Rpt.Drivers] {ex.Message}");
            }
        }

        private static string FormatDriverRoleDisplay(string raw) =>
            (raw ?? "").Trim().ToLowerInvariant() switch
            {
                "driver"            => "Driver",
                "outsource_driver"  => "Outsource Driver",
                "private_driver"    => "Private Driver",
                "privatecompanyrep" => "Private Company Rep",
                "agency_driver"     => "Agency Driver",
                _                   => string.IsNullOrWhiteSpace(raw) ? "Driver" : raw
            };

        // ── Outsource & Private Co. consolidated tabs ─────────────────────────
        private static string FormatShortWereda(string? wname)
        {
            var s = (wname ?? "").Trim();
            if (string.IsNullOrEmpty(s)) return "—";
            var low = s.ToLowerInvariant();
            if (low.StartsWith("wereda ")) return s.Substring(7).Trim();
            if (low.StartsWith("woreda ")) return s.Substring(7).Trim();
            return s;
        }

        private void LoadOutsourceTab()
        {
            try
            {
                using var db = new MySqlConnection(_cs);
                var sessSc = HttpContext.Session.GetString("SubCityName");
                if (!string.IsNullOrWhiteSpace(sessSc)) SessionSubCityName = sessSc;
                // Outsource pricing is handled at Agency level only (City/Sub-City shows KG only).
                OutRatePerKg = 0m;
                OutLandfillRate = 0m;

                try
                {
                    var metaRows = db.Query<dynamic>(@"
                        SELECT LOWER(TRIM(oc.company_name)) AS ckey,
                               MAX(oc.company_name) AS companyName,
                               COALESCE(MAX(NULLIF(TRIM(oc.contact_person), '')), '') AS contactPerson,
                               COALESCE(MAX(NULLIF(TRIM(oc.phone), '')), '') AS phone,
                               COALESCE(MAX(NULLIF(TRIM(oc.email), '')), '') AS email,
                               COALESCE(MAX(NULLIF(TRIM(sc.name), '')), @ScName) AS subCityName
                        FROM outsource_companies oc
                        LEFT JOIN sub_cities sc ON sc.id = oc.sub_city_id
                        WHERE oc.company_name IS NOT NULL AND TRIM(oc.company_name) != ''
                        GROUP BY LOWER(TRIM(oc.company_name))", new { ScName = SessionSubCityName }).ToList();
                    foreach (var mr in metaRows)
                    {
                        string k = Convert.ToString(mr.ckey) ?? "";
                        if (!string.IsNullOrEmpty(k))
                            OutsourceCompanyMeta[k] = new
                            {
                                companyName = Convert.ToString(mr.companyName) ?? "",
                                contactPerson = Convert.ToString(mr.contactPerson) ?? "",
                                phone = Convert.ToString(mr.phone) ?? "",
                                email = Convert.ToString(mr.email) ?? "",
                                subCityName = Convert.ToString(mr.subCityName) ?? SessionSubCityName
                            };
                    }
                }
                catch { }

                OutsourceCompanyNames = db.Query<string>(@"
                    SELECT DISTINCT cname FROM (
                        SELECT TRIM(company_name) AS cname FROM outsource_companies WHERE company_name IS NOT NULL AND TRIM(company_name) != ''
                        UNION
                        SELECT TRIM(company_name) AS cname FROM outsource_receipts WHERE company_name IS NOT NULL AND TRIM(company_name) != ''
                    ) t ORDER BY cname").ToList();

                var p = new DynamicParameters();
                string dateCond = "";
                if (UseDateFilter)
                {
                    p.Add("S", StartDate);
                    p.Add("E", EndDate);
                    dateCond = "AND or2.receipt_date BETWEEN @S AND @E";
                }

                string werCond = "";
                if (FilterWeredaId.HasValue && FilterWeredaId.Value > 0)
                {
                    p.Add("WId", FilterWeredaId.Value);
                    var fn = db.QueryFirstOrDefault<string>("SELECT name FROM weredas WHERE id=@Id LIMIT 1", new { Id = FilterWeredaId.Value });
                    var wkey = (fn ?? "").Trim().ToLowerInvariant();
                    p.Add("WKey", wkey);
                    werCond = string.IsNullOrEmpty(wkey)
                        ? "AND or2.wereda_id = @WId"
                        : "AND (or2.wereda_id = @WId OR LOWER(TRIM(COALESCE(NULLIF(or2.wereda_name, ''), w.name, ''))) = @WKey)";
                }

                string compCond = "";
                if (!string.IsNullOrWhiteSpace(FilterOutsourceCompany) && !FilterOutsourceCompany.Equals("All", StringComparison.OrdinalIgnoreCase))
                {
                    p.Add("CKey", FilterOutsourceCompany.Trim().ToLowerInvariant());
                    compCond = "AND LOWER(TRIM(COALESCE(NULLIF(TRIM(or2.company_name), ''), oc.company_name, ''))) = @CKey";
                }

                string searchCond = "";
                if (!string.IsNullOrWhiteSpace(SearchQuery))
                {
                    p.Add("Q", $"%{SearchQuery.Trim().ToLowerInvariant()}%");
                    searchCond = "AND (LOWER(COALESCE(or2.company_name,'')) LIKE @Q OR LOWER(COALESCE(oc.company_name,'')) LIKE @Q OR LOWER(COALESCE(or2.plate_number,'')) LIKE @Q OR LOWER(COALESCE(or2.driver_name,'')) LIKE @Q OR LOWER(COALESCE(or2.receipt_number,'')) LIKE @Q OR LOWER(COALESCE(or2.wereda_name,'')) LIKE @Q)";
                }

                var tripRaw = db.Query<dynamic>($@"
                    SELECT or2.id,
                           COALESCE(NULLIF(TRIM(or2.wereda_name), ''), w.name, '') AS wereda_name,
                           COALESCE(NULLIF(TRIM(or2.company_name), ''), NULLIF(TRIM(oc.company_name), ''), 'Outsource') AS company_name,
                           COALESCE(
                               NULLIF(TRIM(trq.mahberat_name), ''),
                               NULLIF(TRIM(mb.name), ''),
                               (SELECT NULLIF(TRIM(m2.name), '') FROM mahberats m2 WHERE m2.user_id = COALESCE(or2.mahberat_user_id, trq.mahberat_user_id) LIMIT 1),
                               NULLIF(TRIM(dm.name), ''),
                               NULLIF(TRIM(trq.mahberat_user_name), ''),
                               NULLIF(TRIM(mu.name), ''),
                               ''
                           ) AS mahberat_name,
                           COALESCE(TRIM(or2.plate_number), '') AS plate_no,
                           COALESCE(TRIM(or2.driver_name), '') AS driver_name,
                           COALESCE(TIME_FORMAT(or2.receipt_time, '%H:%i'), '') AS time_text,
                           COALESCE(DATE_FORMAT(or2.receipt_date, '%d/%m/%Y'), '') AS date_text,
                           COALESCE(or2.kilogram, 0) AS kilogram,
                           COALESCE(NULLIF(TRIM(or2.receipt_number), ''), CONCAT('OS-', or2.id)) AS receipt_no,
                           COALESCE(NULLIF(TRIM(or2.status), ''), 'Registered') AS status,
                           COALESCE(or2.image_url, '') AS image_url,
                           COALESCE(or2.notes, '') AS notes
                    FROM outsource_receipts or2
                    LEFT JOIN outsource_companies oc ON oc.id = or2.company_id
                    LEFT JOIN weredas w ON w.id = or2.wereda_id
                    LEFT JOIN transport_requests trq ON trq.id = or2.transport_request_id
                    LEFT JOIN users mu ON mu.id = or2.mahberat_user_id
                    LEFT JOIN mahberats mb ON mb.id = COALESCE(trq.mahberat_id, mu.mahberat_id)
                    LEFT JOIN users du ON du.id = COALESCE(trq.driver_user_id, CASE WHEN or2.registered_by = 'MobileApp' THEN or2.driver_id ELSE NULL END)
                    LEFT JOIN mahberats dm ON dm.id = du.mahberat_id
                    WHERE (or2.status IS NULL OR or2.status NOT IN ('Rejected', 'MahberatRejected'))
                      {dateCond}
                      {werCond}
                      {compCond}
                      {searchCond}
                    ORDER BY or2.receipt_date ASC, or2.receipt_time ASC, or2.id ASC", p).ToList();

                OutsourceTrips = tripRaw.Select(r =>
                {
                    string wfull = Convert.ToString(r.wereda_name) ?? "";
                    decimal kg = Convert.ToDecimal(r.kilogram ?? 0m);
                    return new OutsourceTripRow
                    {
                        Id          = Convert.ToInt32(r.id),
                        WeredaName  = wfull,
                        WeredaShort = FormatShortWereda(wfull),
                        CompanyName = Convert.ToString(r.company_name) ?? "",
                        MahberatName = Convert.ToString(r.mahberat_name) ?? "",
                        PlateNo     = Convert.ToString(r.plate_no) ?? "",
                        DriverName  = Convert.ToString(r.driver_name) ?? "",
                        TimeText    = Convert.ToString(r.time_text) ?? "",
                        DateText    = Convert.ToString(r.date_text) ?? "",
                        Kilogram    = kg,
                        TotalAmount = Math.Round(kg * OutRatePerKg, 2),
                        ReceiptNo   = Convert.ToString(r.receipt_no) ?? "",
                        Status      = Convert.ToString(r.status) ?? "",
                        ImageUrl    = Convert.ToString(r.image_url) ?? "",
                        Notes       = Convert.ToString(r.notes) ?? ""
                    };
                }).ToList();

                var list = QueryConsolidatedCompanySummary(
                    db,
                    companyTable: "outsource_companies",
                    receiptTable: "outsource_receipts",
                    activeSqlExpr: "CASE WHEN LOWER(COALESCE(c.status, 'active')) = 'active' THEN 1 ELSE 0 END",
                    fallbackSiteExpr: "MAX(NULLIF(TRIM(c.services_provided), ''))",
                    companyWhereSql: "",
                    hasCompanyWeredaId: false,
                    ratePerKg: OutRatePerKg,
                    landfillRate: OutLandfillRate,
                    unlinkedLabel: "Unlinked Outsource");

                if (!string.IsNullOrWhiteSpace(FilterOutsourceCompany) && !FilterOutsourceCompany.Equals("All", StringComparison.OrdinalIgnoreCase))
                {
                    list = list.Where(r => r.Name.Trim().Equals(FilterOutsourceCompany.Trim(), StringComparison.OrdinalIgnoreCase)).ToList();
                }
                if (!string.IsNullOrWhiteSpace(SearchQuery))
                {
                    var q = SearchQuery.Trim();
                    list = list.Where(r => r.Name.Contains(q, StringComparison.OrdinalIgnoreCase) || r.WeredaName.Contains(q, StringComparison.OrdinalIgnoreCase)).ToList();
                }

                OutsourceList    = list;
                OutTotal         = OutsourceList.Count;
                OutActive        = OutsourceList.Count(r => r.IsActive);
                OutTotalMembers  = OutsourceList.Sum(r => r.MemberCount);
                OutTotalKg       = OutsourceList.Sum(r => r.TotalKg);
                OutTotalTrips    = OutsourceList.Sum(r => r.Trips);
                OutTotalGross    = OutsourceList.Sum(r => r.GrossPayment);
                OutTotalPenalty  = OutsourceList.Sum(r => r.PenaltyAmount);
                OutTotalLandfill = OutsourceList.Sum(r => r.LandfillFee);
                OutTotalNet      = OutsourceList.Sum(r => r.NetPayment);
            }
            catch (Exception ex)
            {
                ErrorMessage = $"Outsource report: {ex.Message}";
                Console.WriteLine($"[Rpt.Outsource] {ex.Message}");
            }
        }

        private void LoadPrivateTab()
        {
            try
            {
                using var db = new MySqlConnection(_cs);
                PriRatePerKg = GetDefaultRatePerKg(db);
                var list = QueryConsolidatedCompanySummary(
                    db,
                    companyTable: "private_cleaning_companies",
                    receiptTable: "private_company_receipts",
                    activeSqlExpr: "CASE WHEN LOWER(COALESCE(c.status, 'active')) = 'active' AND COALESCE(c.is_active, 1) = 1 THEN 1 ELSE 0 END",
                    fallbackSiteExpr: "MAX(NULLIF(TRIM(c.address), '')), MAX(NULLIF(TRIM(c.services_offered), ''))",
                    companyWhereSql: "WHERE c.deleted_at IS NULL",
                    hasCompanyWeredaId: false,
                    ratePerKg: PriRatePerKg,
                    landfillRate: PriLandfillRate,
                    unlinkedLabel: "Unlinked Private");

                PrivateList      = list;
                PriTotal         = PrivateList.Count;
                PriActive        = PrivateList.Count(r => r.IsActive);
                PriTotalMembers  = PrivateList.Sum(r => r.MemberCount);
                PriTotalKg       = PrivateList.Sum(r => r.TotalKg);
                PriTotalTrips    = PrivateList.Sum(r => r.Trips);
                PriTotalGross    = PrivateList.Sum(r => r.GrossPayment);
                PriTotalPenalty  = PrivateList.Sum(r => r.PenaltyAmount);
                PriTotalLandfill = PrivateList.Sum(r => r.LandfillFee);
                PriTotalNet      = PrivateList.Sum(r => r.NetPayment);
            }
            catch (Exception ex)
            {
                ErrorMessage = $"Private companies report: {ex.Message}";
                Console.WriteLine($"[Rpt.Private] {ex.Message}");
            }
        }

        private List<PaymentSummaryRow> QueryConsolidatedCompanySummary(
            MySqlConnection db,
            string companyTable,
            string receiptTable,
            string activeSqlExpr,
            string fallbackSiteExpr,
            string companyWhereSql,
            bool hasCompanyWeredaId,
            decimal ratePerKg,
            decimal landfillRate,
            string unlinkedLabel)
        {
            EnsureSummaryColumns(db, companyTable);

            var p = new DynamicParameters();
            p.Add("Unlinked", unlinkedLabel);

            string dateCond = "";
            if (UseDateFilter)
            {
                p.Add("S", StartDate);
                p.Add("E", EndDate);
                dateCond = "AND r.receipt_date BETWEEN @S AND @E";
            }

            string filterWeredaKey = "";
            string weredaCond = "";
            if (FilterWeredaId.HasValue && FilterWeredaId.Value > 0)
            {
                p.Add("WId", FilterWeredaId.Value);
                var fn = db.QueryFirstOrDefault<string>("SELECT name FROM weredas WHERE id=@Id LIMIT 1", new { Id = FilterWeredaId.Value });
                filterWeredaKey = (fn ?? "").Trim().ToLowerInvariant();
                p.Add("WKey", filterWeredaKey);
                weredaCond = string.IsNullOrEmpty(filterWeredaKey)
                    ? "AND r.wereda_id = @WId"
                    : "AND (r.wereda_id = @WId OR LOWER(TRIM(COALESCE(NULLIF(r.wereda_name, ''), w.name, ''))) = @WKey)";
            }

            var companyDefs = db.Query<dynamic>($@"
                SELECT MIN(c.id) AS id,
                       MIN(TRIM(c.company_name)) AS company_name,
                       {(hasCompanyWeredaId ? "COALESCE(MAX(NULLIF(TRIM(w.name), '')), '') AS def_wereda_name," : "'' AS def_wereda_name,")}
                       MAX(COALESCE(c.member_count, 0)) AS member_count,
                       COALESCE(MAX(NULLIF(TRIM(c.site_name), '')), {fallbackSiteExpr}, '') AS site_name,
                       MAX(COALESCE(c.cleaning_penalty_pct, 0)) AS cleaning_penalty_pct,
                       COALESCE(MAX(NULLIF(TRIM(c.remarks), '')), '') AS remarks,
                       MAX({activeSqlExpr}) AS is_active
                FROM {companyTable} c
                {(hasCompanyWeredaId ? "LEFT JOIN weredas w ON w.id = c.wereda_id" : "")}
                {companyWhereSql}
                GROUP BY LOWER(TRIM(c.company_name))").ToList();

            var recStats = db.Query<dynamic>($@"
                SELECT LOWER(TRIM(COALESCE(NULLIF(TRIM(r.company_name), ''), NULLIF(TRIM(c.company_name), ''), @Unlinked))) AS ckey,
                       MAX(COALESCE(NULLIF(TRIM(r.company_name), ''), NULLIF(TRIM(c.company_name), ''), @Unlinked)) AS display_name,
                       MAX(COALESCE(NULLIF(TRIM(r.wereda_name), ''), NULLIF(TRIM(w.name), ''), '')) AS wereda_name,
                       COUNT(*) AS trips,
                       COALESCE(SUM(r.kilogram), 0) AS total_kg
                FROM {receiptTable} r
                LEFT JOIN {companyTable} c ON c.id = r.company_id
                LEFT JOIN weredas w ON w.id = r.wereda_id
                WHERE (r.status IS NULL OR r.status NOT IN ('Rejected', 'MahberatRejected'))
                  {dateCond}
                  {weredaCond}
                GROUP BY ckey", p).ToDictionary(
                    r => (string)(r.ckey ?? ""),
                    r => (
                        name: (string)(r.display_name ?? unlinkedLabel),
                        wname: (string)(r.wereda_name ?? ""),
                        trips: Convert.ToInt32(r.trips ?? 0),
                        kg: Convert.ToDecimal(r.total_kg ?? 0m)
                    ));

            var seenKeys = new HashSet<string>();
            var rawRows = new List<dynamic>();

            foreach (var cd in companyDefs)
            {
                string cname = Convert.ToString(cd.company_name) ?? "";
                string ckey = cname.Trim().ToLowerInvariant();
                if (string.IsNullOrEmpty(ckey)) continue;
                seenKeys.Add(ckey);

                bool hasRec = recStats.TryGetValue(ckey, out var rec);
                string defWereda = Convert.ToString(cd.def_wereda_name) ?? "";

                if (!string.IsNullOrEmpty(filterWeredaKey) && !hasRec &&
                    !defWereda.Trim().Equals(filterWeredaKey, StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                rawRows.Add(new
                {
                    id = Convert.ToInt32(cd.id),
                    name = cname,
                    wereda_name = !string.IsNullOrWhiteSpace(rec.wname) ? rec.wname : defWereda,
                    member_count = Convert.ToInt32(cd.member_count ?? 0),
                    site_name = Convert.ToString(cd.site_name) ?? "",
                    cleaning_penalty_pct = Convert.ToDecimal(cd.cleaning_penalty_pct ?? 0m),
                    remarks = Convert.ToString(cd.remarks) ?? "",
                    is_active = Convert.ToBoolean(cd.is_active ?? true),
                    trips = hasRec ? rec.trips : 0,
                    total_kg = hasRec ? rec.kg : 0m
                });
            }

            foreach (var kv in recStats)
            {
                if (seenKeys.Contains(kv.Key)) continue;
                rawRows.Add(new
                {
                    id = 0,
                    name = kv.Value.name,
                    wereda_name = string.IsNullOrWhiteSpace(kv.Value.wname) ? "-" : kv.Value.wname,
                    member_count = 0,
                    site_name = "",
                    cleaning_penalty_pct = 0m,
                    remarks = "Unlinked receipts",
                    is_active = true,
                    trips = kv.Value.trips,
                    total_kg = kv.Value.kg
                });
            }

            var list = BuildSummaryRows(rawRows, ratePerKg, landfillRate)
                .OrderByDescending(x => x.Trips)
                .ThenByDescending(x => x.TotalKg)
                .ThenBy(x => ExtractWeredaSortKey(x.WeredaName))
                .ThenBy(x => x.Name)
                .ToList();

            if (OnlyWithReceipts) list = list.Where(r => r.Trips > 0).ToList();
            return list;
        }

        // ── Employees tab ─────────────────────────────────────────────────────
        private void LoadEmployeesTab()
        {
            try {
                using var db=new MySqlConnection(_cs);
                EmployeeList=db.Query<dynamic>(@"
                    SELECT e.id,CONCAT(e.first_name,' ',e.last_name) AS full_name,
                           e.employee_code,e.department,e.position,e.employment_type,
                           e.employment_status,e.hire_date,e.salary,e.phone_number,e.email_address,
                           u.role AS user_role
                    FROM employees e
                    LEFT JOIN users u ON u.id=e.user_id
                    ORDER BY e.department,e.first_name").ToList();
                LeaveRequests=db.Query<dynamic>($@"
                    SELECT el.id,CONCAT(e.first_name,' ',e.last_name) AS employee_name,
                           e.department,el.leave_type,el.start_date,el.end_date,
                           el.number_of_days,el.reason,el.approval_status,el.created_at
                    FROM employee_leaves el
                    JOIN employees e ON e.id=el.employee_id
                    WHERE el.created_at BETWEEN @S AND @E ORDER BY el.created_at DESC",
                    new{S=StartDate+" 00:00:00",E=EndDate+" 23:59:59"}).ToList();
                EmpTotal=EmployeeList.Count;
                EmpActive=EmployeeList.Count(r=>Convert.ToString(r.employment_status)=="Active");
                LeaveTotal=LeaveRequests.Count;
                LeavePend=LeaveRequests.Count(r=>Convert.ToString(r.approval_status)=="Pending");
            } catch(Exception ex){Console.WriteLine($"[Rpt.Employees] {ex.Message}");}
        }

        // ── Tasks tab ─────────────────────────────────────────────────────────
        private void LoadTasksTab()
        {
            try {
                using var db=new MySqlConnection(_cs);
                TasksList=db.Query<dynamic>($@"
                    SELECT id,task_number,description,priority,
                           DATE_FORMAT(task_date,'%Y-%m-%d') AS task_date,status,created_at
                    FROM delivery_tasks
                    WHERE DATE(created_at) BETWEEN @S AND @E
                    {(!string.IsNullOrEmpty(FilterStatus)?" AND status=@St":"")}
                    ORDER BY created_at DESC",
                    new{S=StartDate,E=EndDate,St=FilterStatus??""}).ToList();
                TaskTotal=TasksList.Count;
                TaskPending=TasksList.Count(r=>Convert.ToString(r.status)=="Pending");
                TaskDone=TasksList.Count(r=>Convert.ToString(r.status) is "Completed" or "Done");
            } catch(Exception ex){Console.WriteLine($"[Rpt.Tasks] {ex.Message}");}
        }

        // ── Wereda summary (receipts) ─────────────────────────────────────────
        private void LoadWeredaSummary()
        {
            try {
                using var db=new MySqlConnection(_cs);
                WeredaSummary=db.Query<dynamic>($@"
                    SELECT wereda_name,COUNT(*) AS total_receipts,ROUND(SUM(kg),1) AS total_kg,ROUND(SUM(amt),2) AS total_amt,
                           SUM(CASE WHEN rt='M' THEN 1 ELSE 0 END) AS mah,
                           SUM(CASE WHEN rt='O' THEN 1 ELSE 0 END) AS out_c,
                           SUM(CASE WHEN rt='P' THEN 1 ELSE 0 END) AS pri
                    FROM(
                        SELECT wereda_name,'M' rt,kilogram kg,kilogram*price amt FROM staff_receipts WHERE receipt_date BETWEEN @S AND @E AND wereda_name!=''
                        UNION ALL SELECT wereda_name,'O',kilogram,kilogram*price FROM outsource_receipts WHERE receipt_date BETWEEN @S AND @E AND wereda_name!=''
                        UNION ALL SELECT wereda_name,'P',kilogram,COALESCE(NULLIF(total_amount,0),kilogram*price) FROM private_company_receipts WHERE receipt_date BETWEEN @S AND @E AND wereda_name!='')t
                    GROUP BY wereda_name ORDER BY total_kg DESC",new{S=StartDate,E=EndDate}).ToList();
            } catch(Exception ex){Console.WriteLine($"[Rpt.WeredaSum] {ex.Message}");}
        }
        private void LoadWeredaSummaryKpi(){}

        // ── Staff activity ────────────────────────────────────────────────────
        private void LoadStaffActivity()
        {
            try {
                using var db=new MySqlConnection(_cs);
                StaffActivity=db.Query<dynamic>($@"
                    SELECT registered_by,COUNT(*) AS total,
                           SUM(CASE WHEN rt='M' THEN 1 ELSE 0 END) AS mah,
                           SUM(CASE WHEN rt='O' THEN 1 ELSE 0 END) AS out_c,
                           SUM(CASE WHEN rt='P' THEN 1 ELSE 0 END) AS pri,
                           ROUND(SUM(kg),1) AS total_kg,ROUND(SUM(amt),2) AS total_amt
                    FROM(
                        SELECT registered_by,'M' rt,kilogram kg,kilogram*price amt FROM staff_receipts WHERE registered_at BETWEEN @S AND @E
                        UNION ALL SELECT registered_by,'O',kilogram,kilogram*price FROM outsource_receipts WHERE registered_at BETWEEN @S AND @E
                        UNION ALL SELECT registered_by,'P',kilogram,COALESCE(NULLIF(total_amount,0),kilogram*price) FROM private_company_receipts WHERE registered_at BETWEEN @S AND @E)t
                    GROUP BY registered_by ORDER BY total DESC",
                    new{S=StartDate+" 00:00:00",E=EndDate+" 23:59:59"}).ToList();
            } catch(Exception ex){Console.WriteLine($"[Rpt.StaffAct] {ex.Message}");}
        }
    }

    public class ChartPoint { public string Label{get;set;}=""; public decimal Value{get;set;} }

    public class OverviewSourceBreakdown
    {
        public string  SourceKey      { get; set; } = "";
        public string  SourceLabel    { get; set; } = "";
        public string  SourceLabelAm  { get; set; } = "";
        public string  TabTarget      { get; set; } = "";
        public int     Trips          { get; set; }
        public decimal TotalKg        { get; set; }
        public decimal TotalTons      => Math.Round(TotalKg / 1000m, 2);
        public decimal GrossPayment   { get; set; }
        public decimal LandfillFee    { get; set; }
        public decimal NetPayment     { get; set; }
        public decimal RecordedAmount { get; set; }
    }

    public class OverviewStatusRow
    {
        public string  Status  { get; set; } = "";
        public int     Count   { get; set; }
        public decimal TotalKg { get; set; }
    }

    public class PaymentSummaryRow
    {
        public int     Id            { get; set; }
        public string  Name          { get; set; } = "";
        public string  WeredaName    { get; set; } = "";
        public int     MemberCount   { get; set; }
        public string  SiteName      { get; set; } = "";
        public decimal TotalKg       { get; set; }
        public int     Trips         { get; set; }
        public decimal GrossPayment  { get; set; }
        public decimal PenaltyPct    { get; set; }
        public decimal PenaltyAmount { get; set; }
        public decimal LandfillFee   { get; set; }
        public decimal NetPayment    { get; set; }
        public string  Remarks       { get; set; } = "";
        public bool    IsActive      { get; set; }
    }

    public class DriverReportRow
    {
        public int     UserId          { get; set; }
        public int?    LegacyDriverId  { get; set; }
        public string  Name            { get; set; } = "";
        public string  Email           { get; set; } = "";
        public string  Phone           { get; set; } = "";
        public string  RoleRaw         { get; set; } = "";
        public string  RoleDisplay     { get; set; } = "";
        public string  Category        { get; set; } = "";
        public string  CategoryDisplay { get; set; } = "";
        public string  LinkedName      { get; set; } = "";
        public int     SubCityId       { get; set; }
        public string  SubCityName     { get; set; } = "";
        public string  AssignedPlate   { get; set; } = "";
        public string  LicenseNumber   { get; set; } = "";
        public string  LicenseType     { get; set; } = "";
        public string  LicenseExpiry   { get; set; } = "";
        public bool    IsActive        { get; set; }
        public int     MahTrips        { get; set; }
        public decimal MahKg           { get; set; }
        public decimal MahAmt          { get; set; }
        public int     OutTrips        { get; set; }
        public decimal OutKg           { get; set; }
        public decimal OutAmt          { get; set; }
        public int     PriTrips        { get; set; }
        public decimal PriKg           { get; set; }
        public decimal PriAmt          { get; set; }
        public int     TotalTrips      => MahTrips + OutTrips + PriTrips;
        public decimal TotalKg         => MahKg + OutKg + PriKg;
        public decimal TotalAmt        => MahAmt + OutAmt + PriAmt;
    }

    public class VehicleReportRow
    {
        public int     Id           { get; set; }
        public string  PlateNumber  { get; set; } = "";
        public string  VehicleType  { get; set; } = "";
        public string  RawCategory  { get; set; } = "";
        public string  Category     { get; set; } = "";
        public string  Model        { get; set; } = "";
        public string  Color        { get; set; } = "";
        public string  Status       { get; set; } = "";
        public string  DriverName   { get; set; } = "";
        public string  DriverRole   { get; set; } = "";
        public int     SubCityId    { get; set; }
        public string  SubCityName  { get; set; } = "";
        public string  MahberatName { get; set; } = "";
        public int     MahTrips     { get; set; }
        public decimal MahKg        { get; set; }
        public int     OutTrips     { get; set; }
        public decimal OutKg        { get; set; }
        public int     PriTrips     { get; set; }
        public decimal PriKg        { get; set; }
        public int     TotalTrips   => MahTrips + OutTrips + PriTrips;
        public decimal TotalKg      => MahKg + OutKg + PriKg;
        public decimal TotalTons    => Math.Round(TotalKg / 1000m, 2);
        public decimal TotalAmt     { get; set; }
    }

    public class OutsourceTripRow
    {
        public int     Id          { get; set; }
        public string  WeredaName  { get; set; } = "";
        public string  WeredaShort { get; set; } = "";
        public string  CompanyName { get; set; } = "";
        public string  MahberatName { get; set; } = "";
        public string  PlateNo     { get; set; } = "";
        public string  DriverName  { get; set; } = "";
        public string  TimeText    { get; set; } = "";
        public string  DateText    { get; set; } = "";
        public decimal Kilogram    { get; set; }
        public decimal TotalAmount { get; set; }
        public string  ReceiptNo   { get; set; } = "";
        public string  Status      { get; set; } = "";
        public string  ImageUrl    { get; set; } = "";
        public string  Notes       { get; set; } = "";
    }
}
