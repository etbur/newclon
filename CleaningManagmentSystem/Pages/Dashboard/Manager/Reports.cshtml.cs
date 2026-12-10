using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using MySqlConnector;
using Dapper;

namespace CleaningManagmentSystem.Pages.Dashboard.Manager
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
        [BindProperty(SupportsGet=true)] public string? ActiveTab        { get; set; }

        // ── Dropdown data ─────────────────────────────────────────────────────
        public List<dynamic> WeredasDrop  { get; set; } = new();
        public List<dynamic> MahberatsDrop{ get; set; } = new();

        // ── Overview ──────────────────────────────────────────────────────────
        public List<ChartPoint> MonthlyKgChart  { get; set; } = new();
        public List<ChartPoint> MonthlyAmtChart { get; set; } = new();
        public List<dynamic>    TopDrivers      { get; set; } = new();
        public List<dynamic>    TopWeredas      { get; set; } = new();
        public int  OvReceiptTotal  { get; set; }
        public decimal OvTotalKg   { get; set; }
        public decimal OvTotalEtb  { get; set; }
        public int  OvTransTotal   { get; set; }
        public int  OvVehTotal     { get; set; }
        public int  OvEmpTotal     { get; set; }
        public int  OvTaskTotal    { get; set; }
        public int  OvTaskPending  { get; set; }

        // ── Receipts ──────────────────────────────────────────────────────────
        public List<dynamic> Receipts     { get; set; } = new();
        public int     TotalCount    { get; set; }
        public decimal TotalKg       { get; set; }
        public decimal TotalAmount   { get; set; }
        public int     TotalApproved { get; set; }
        public int     TotalPending  { get; set; }
        public int     TotalRejected { get; set; }
        public int     TotalPaid     { get; set; }
        public List<ChartPoint> DailyKgChart     { get; set; } = new();
        public List<ChartPoint> DailyAmountChart { get; set; } = new();

        // ── Transport ─────────────────────────────────────────────────────────
        public List<dynamic> TransportRequests { get; set; } = new();
        public int     TrTotal    { get; set; }
        public int     TrPending  { get; set; }
        public int     TrComplete { get; set; }
        public decimal TrTotalCost{ get; set; }

        // ── Weredas ───────────────────────────────────────────────────────────
        public List<dynamic> WeredasList   { get; set; } = new();
        public int WerTotal { get; set; }
        public int WerActive{ get; set; }

        // ── Mahberats ─────────────────────────────────────────────────────────
        public List<dynamic> MahberatsList { get; set; } = new();
        public int MahTotal { get; set; }
        public int MahActive{ get; set; }

        // ── Vehicles ──────────────────────────────────────────────────────────
        public List<dynamic> VehicleList  { get; set; } = new();
        public int VehTotal   { get; set; }
        public int VehAvail   { get; set; }
        public int VehAssigned{ get; set; }
        public int VehMaint   { get; set; }

        // ── Drivers ───────────────────────────────────────────────────────────
        public List<dynamic> DriverList   { get; set; } = new();
        public int DrvTotal  { get; set; }
        public int DrvActive { get; set; }

        // ── Outsource Companies ───────────────────────────────────────────────
        public List<dynamic> OutsourceList { get; set; } = new();
        public int OutTotal  { get; set; }
        public int OutActive { get; set; }

        // ── Private Companies ─────────────────────────────────────────────────
        public List<dynamic> PrivateList   { get; set; } = new();
        public int PriTotal  { get; set; }
        public int PriActive { get; set; }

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

        public string ErrorMessage { get; set; } = "";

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
                role is not ("manager" or "superadmin" or "hr" or "finance" or "devadmin" or "staff"))
                return RedirectToPage("/Login");

            ActiveTab ??= "overview";
            LoadDropdowns();

            switch (ActiveTab)
            {
                case "overview":   LoadOverview(); LoadReceipts(); LoadTransport(); break;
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

        // ── CSV exports ───────────────────────────────────────────────────────
        public IActionResult OnPostExportCsv()
        {
            if (!IsAuth()) return RedirectToPage("/Login");
            FilterType=Request.Form["FilterType"]; FilterStatus=Request.Form["FilterStatus"];
            FilterStartDate=Request.Form["FilterStartDate"]; FilterEndDate=Request.Form["FilterEndDate"];
            int.TryParse(Request.Form["FilterWeredaId"],out int w); FilterWeredaId=w>0?w:null;
            int.TryParse(Request.Form["FilterMahberatId"],out int m); FilterMahberatId=m>0?m:null;
            LoadReceipts();
            var sb=new System.Text.StringBuilder();
            sb.AppendLine("Type,Receipt#,Wereda,Entity,Driver,Plate,Date,Time,KG,Rate,Total,Status");
            foreach(dynamic r in Receipts){
                decimal kg=(decimal)(r.kilogram??0m),pr=(decimal)(r.price??0m),tot=(decimal)(r.total??0m);
                sb.AppendLine($"\"{r.receiptType}\",\"{r.receiptNumber}\",\"{r.weredaName}\",\"{r.entityName}\",\"{r.driverName}\",\"{r.plateName}\",\"{r.receiptDate}\",\"{r.receiptTime}\",{kg},{pr},{tot},\"{r.status}\"");
            }
            return File(System.Text.Encoding.UTF8.GetBytes(sb.ToString()),"text/csv",$"receipts_{DateTime.Now:yyyyMMdd_HHmm}.csv");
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

        // ── Auth helper ───────────────────────────────────────────────────────
        private bool IsAuth()
        {
            var role=(HttpContext.Session.GetString("UserRole")??"").ToLower();
            return !string.IsNullOrEmpty(HttpContext.Session.GetString("UserName")) &&
                   role is "manager" or "superadmin" or "hr";
        }

        // ── Dropdowns ─────────────────────────────────────────────────────────
        private void LoadDropdowns()
        {
            try {
                using var db=new MySqlConnection(_cs);
                WeredasDrop  =db.Query<dynamic>("SELECT id,name FROM weredas   WHERE is_active=1 ORDER BY name").ToList();
                MahberatsDrop=db.Query<dynamic>("SELECT id,name FROM mahberats WHERE is_active=1 ORDER BY name").ToList();
            } catch(Exception ex){Console.WriteLine($"[Rpt.Drop] {ex.Message}");}
        }

        // ── Overview ──────────────────────────────────────────────────────────
        private void LoadOverview()
        {
            try {
                using var db=new MySqlConnection(_cs);
                var p=new DynamicParameters();
                p.Add("S",DateTime.Today.AddMonths(-12).ToString("yyyy-MM-dd"));
                p.Add("E",DateTime.Today.ToString("yyyy-MM-dd"));

                var rows=db.Query<dynamic>(@"SELECT DATE_FORMAT(d,'%Y-%m') AS label,ROUND(SUM(kg),1) AS kg,ROUND(SUM(amt),2) AS amt
                    FROM(SELECT receipt_date d,kilogram kg,kilogram*price amt FROM staff_receipts WHERE receipt_date BETWEEN @S AND @E
                    UNION ALL SELECT receipt_date,kilogram,kilogram*price FROM outsource_receipts WHERE receipt_date BETWEEN @S AND @E
                    UNION ALL SELECT receipt_date,kilogram,COALESCE(NULLIF(total_amount,0),kilogram*price) FROM private_company_receipts WHERE receipt_date BETWEEN @S AND @E
                    )t GROUP BY DATE_FORMAT(d,'%Y-%m') ORDER BY label",p).ToList();
                MonthlyKgChart =rows.Select(r=>new ChartPoint{Label=r.label,Value=(decimal)(r.kg??0m)}).ToList();
                MonthlyAmtChart=rows.Select(r=>new ChartPoint{Label=r.label,Value=(decimal)(r.amt??0m)}).ToList();

                TopDrivers=db.Query<dynamic>(@"SELECT driver_name,ROUND(SUM(kg),1) AS totalKg,COUNT(*) AS trips FROM(
                    SELECT driver_name,kilogram kg FROM staff_receipts     WHERE receipt_date>=DATE_SUB(CURDATE(),INTERVAL 30 DAY) AND driver_name!=''
                    UNION ALL SELECT driver_name,kilogram FROM outsource_receipts WHERE receipt_date>=DATE_SUB(CURDATE(),INTERVAL 30 DAY) AND driver_name!=''
                    UNION ALL SELECT driver_name,kilogram FROM private_company_receipts WHERE receipt_date>=DATE_SUB(CURDATE(),INTERVAL 30 DAY) AND driver_name!='')t
                    GROUP BY driver_name ORDER BY totalKg DESC LIMIT 5").ToList();

                TopWeredas=db.Query<dynamic>(@"SELECT wereda_name,ROUND(SUM(kg),1) AS totalKg,COUNT(*) AS receipts FROM(
                    SELECT wereda_name,kilogram kg FROM staff_receipts     WHERE receipt_date>=DATE_SUB(CURDATE(),INTERVAL 30 DAY) AND wereda_name!=''
                    UNION ALL SELECT wereda_name,kilogram FROM outsource_receipts WHERE receipt_date>=DATE_SUB(CURDATE(),INTERVAL 30 DAY) AND wereda_name!=''
                    UNION ALL SELECT wereda_name,kilogram FROM private_company_receipts WHERE receipt_date>=DATE_SUB(CURDATE(),INTERVAL 30 DAY) AND wereda_name!='')t
                    GROUP BY wereda_name ORDER BY totalKg DESC LIMIT 6").ToList();

                OvReceiptTotal=db.QueryFirstOrDefault<int>("SELECT COUNT(*) FROM(SELECT id FROM staff_receipts UNION ALL SELECT id FROM outsource_receipts UNION ALL SELECT id FROM private_company_receipts)t");
                OvTotalKg=db.QueryFirstOrDefault<decimal>("SELECT ROUND(SUM(kg),1) FROM(SELECT kilogram kg FROM staff_receipts UNION ALL SELECT kilogram FROM outsource_receipts UNION ALL SELECT kilogram FROM private_company_receipts)t");
                OvTotalEtb=db.QueryFirstOrDefault<decimal>("SELECT ROUND(SUM(amt),2) FROM(SELECT kilogram*price amt FROM staff_receipts UNION ALL SELECT kilogram*price FROM outsource_receipts UNION ALL SELECT COALESCE(NULLIF(total_amount,0),kilogram*price) FROM private_company_receipts)t");
                OvTransTotal=db.QueryFirstOrDefault<int>("SELECT COUNT(*) FROM transport_requests");
                OvVehTotal  =db.QueryFirstOrDefault<int>("SELECT COUNT(*) FROM vehicles");
                OvEmpTotal  =db.QueryFirstOrDefault<int>("SELECT COUNT(*) FROM employees WHERE employment_status='Active'");
                try{OvTaskTotal=db.QueryFirstOrDefault<int>("SELECT COUNT(*) FROM delivery_tasks");
                    OvTaskPending=db.QueryFirstOrDefault<int>("SELECT COUNT(*) FROM delivery_tasks WHERE status='Pending'");}catch{}
            } catch(Exception ex){Console.WriteLine($"[Rpt.Overview] {ex.Message}");}
        }

        // ── Receipts ──────────────────────────────────────────────────────────
        private void LoadReceipts()
        {
            try {
                using var db=new MySqlConnection(_cs);
                var p=new DynamicParameters(); p.Add("Start",StartDate); p.Add("End",EndDate);
                bool doM=string.IsNullOrEmpty(FilterType)||FilterType is "All" or "Mahberat";
                bool doO=string.IsNullOrEmpty(FilterType)||FilterType is "All" or "Outsource";
                bool doP=string.IsNullOrEmpty(FilterType)||FilterType is "All" or "Private";
                var parts=new List<string>();
                if(doM){
                    if(FilterWeredaId.HasValue)  p.Add("WId",FilterWeredaId.Value);
                    if(FilterMahberatId.HasValue)p.Add("MId",FilterMahberatId.Value);
                    if(!string.IsNullOrEmpty(FilterStatus))p.Add("St",FilterStatus);
                    parts.Add($@"SELECT sr.id,'Mahberat' AS receiptType,COALESCE(sr.receipt_number,'') AS receiptNumber,
                        COALESCE(sr.wereda_name,'') AS weredaName,COALESCE(sr.mahberat_name,'') AS entityName,
                        COALESCE(sr.driver_name,'') AS driverName,COALESCE(sr.plate_number,'') AS plateName,
                        COALESCE(sr.kilogram,0) AS kilogram,COALESCE(sr.price,0) AS price,
                        ROUND(COALESCE(sr.kilogram,0)*COALESCE(sr.price,0),2) AS total,
                        DATE_FORMAT(sr.receipt_date,'%Y-%m-%d') AS receiptDate,COALESCE(TIME_FORMAT(sr.receipt_time,'%H:%i'),'') AS receiptTime,
                        sr.status,'' AS imageUrl,COALESCE(sr.registered_by,'') AS registeredBy,sr.registered_at AS registeredAt
                        FROM staff_receipts sr WHERE sr.receipt_date BETWEEN @Start AND @End
                        {(FilterWeredaId.HasValue?" AND sr.wereda_id=@WId":"")}{(FilterMahberatId.HasValue?" AND sr.mahberat_id=@MId":"")}{(!string.IsNullOrEmpty(FilterStatus)?" AND sr.status=@St":"")}");
                }
                if(doO){
                    parts.Add($@"SELECT sr.id,'Outsource' AS receiptType,COALESCE(sr.receipt_number,'') AS receiptNumber,
                        COALESCE(sr.wereda_name,'') AS weredaName,COALESCE(sr.company_name,'') AS entityName,
                        COALESCE(sr.driver_name,'') AS driverName,COALESCE(sr.plate_number,'') AS plateName,
                        COALESCE(sr.kilogram,0) AS kilogram,COALESCE(sr.price,0) AS price,
                        ROUND(COALESCE(sr.kilogram,0)*COALESCE(sr.price,0),2) AS total,
                        DATE_FORMAT(sr.receipt_date,'%Y-%m-%d') AS receiptDate,COALESCE(TIME_FORMAT(sr.receipt_time,'%H:%i'),'') AS receiptTime,
                        sr.status,'' AS imageUrl,COALESCE(sr.registered_by,'') AS registeredBy,sr.registered_at AS registeredAt
                        FROM outsource_receipts sr WHERE sr.receipt_date BETWEEN @Start AND @End
                        {(FilterWeredaId.HasValue?" AND sr.wereda_id=@WId":"")}{(!string.IsNullOrEmpty(FilterStatus)?" AND sr.status=@St":"")}");
                }
                if(doP){
                    parts.Add($@"SELECT sr.id,'Private' AS receiptType,COALESCE(sr.receipt_number,'') AS receiptNumber,
                        COALESCE(sr.wereda_name,'') AS weredaName,COALESCE(sr.company_name,'') AS entityName,
                        COALESCE(sr.driver_name,'') AS driverName,COALESCE(sr.plate_number,'') AS plateName,
                        COALESCE(sr.kilogram,0) AS kilogram,COALESCE(sr.price,0) AS price,
                        ROUND(COALESCE(NULLIF(sr.total_amount,0),sr.kilogram*sr.price),2) AS total,
                        DATE_FORMAT(sr.receipt_date,'%Y-%m-%d') AS receiptDate,COALESCE(TIME_FORMAT(sr.receipt_time,'%H:%i'),'') AS receiptTime,
                        sr.status,'' AS imageUrl,COALESCE(sr.registered_by,'') AS registeredBy,sr.registered_at AS registeredAt
                        FROM private_company_receipts sr WHERE sr.receipt_date BETWEEN @Start AND @End
                        {(FilterWeredaId.HasValue?" AND sr.wereda_id=@WId":"")}{(!string.IsNullOrEmpty(FilterStatus)?" AND sr.status=@St":"")}");
                }
                if(parts.Count==0)return;
                Receipts=db.Query<dynamic>(string.Join("\nUNION ALL\n",parts)+"\nORDER BY registeredAt DESC",p).ToList();
                TotalCount=Receipts.Count;
                TotalKg=Receipts.Sum(r=>(decimal)(r.kilogram??0m));
                TotalAmount=Receipts.Sum(r=>(decimal)(r.total??0m));
                TotalPending=Receipts.Count(r=>{var s=Convert.ToString(r.status)??"";return s is "Pending" or "Registered";});
                TotalApproved=Receipts.Count(r=>{var s=Convert.ToString(r.status)??"";return s is "Approved" or "Billed";});
                TotalPaid=Receipts.Count(r=>Convert.ToString(r.status)=="Paid");
                TotalRejected=Receipts.Count(r=>{var s=Convert.ToString(r.status)??"";return s is "Rejected" or "MahberatRejected";});
                var cp=new DynamicParameters(); cp.Add("CS",DateTime.Today.AddDays(-29).ToString("yyyy-MM-dd")); cp.Add("CE",DateTime.Today.ToString("yyyy-MM-dd"));
                var cParts=new List<string>();
                if(doM) cParts.Add("SELECT receipt_date d,kilogram kg,kilogram*price amt FROM staff_receipts WHERE receipt_date BETWEEN @CS AND @CE");
                if(doO) cParts.Add("SELECT receipt_date,kilogram,kilogram*price FROM outsource_receipts WHERE receipt_date BETWEEN @CS AND @CE");
                if(doP) cParts.Add("SELECT receipt_date,kilogram,COALESCE(NULLIF(total_amount,0),kilogram*price) FROM private_company_receipts WHERE receipt_date BETWEEN @CS AND @CE");
                var cr=db.Query<dynamic>($"SELECT DATE_FORMAT(d,'%m-%d') AS label,ROUND(SUM(kg),2) AS kg,ROUND(SUM(amt),2) AS amt FROM({string.Join(" UNION ALL ",cParts)})t GROUP BY d ORDER BY d",cp).ToList();
                DailyKgChart=cr.Select(r=>new ChartPoint{Label=r.label,Value=(decimal)(r.kg??0m)}).ToList();
                DailyAmountChart=cr.Select(r=>new ChartPoint{Label=r.label,Value=(decimal)(r.amt??0m)}).ToList();
            } catch(Exception ex){ErrorMessage=$"Receipts: {ex.Message}";Console.WriteLine($"[Rpt.Receipts] {ex.Message}");}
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
            try {
                using var db=new MySqlConnection(_cs);
                WeredasList=db.Query<dynamic>(@"
                    SELECT w.id,w.name,w.subcity,w.description,w.is_active,w.created_at,
                           COUNT(DISTINCT m.id) AS mahberat_count,
                           COUNT(DISTINCT sr.id) AS receipt_count,
                           ROUND(COALESCE(SUM(sr.kilogram),0),1) AS total_kg
                    FROM weredas w
                    LEFT JOIN mahberats m ON m.wereda_id=w.id AND m.is_active=1
                    LEFT JOIN staff_receipts sr ON sr.wereda_id=w.id
                    GROUP BY w.id ORDER BY w.name").ToList();
                WerTotal=WeredasList.Count;
                WerActive=WeredasList.Count(r=>(bool)(r.is_active??false));
            } catch(Exception ex){Console.WriteLine($"[Rpt.Weredas] {ex.Message}");}
        }

        // ── Mahberats tab ─────────────────────────────────────────────────────
        private void LoadMahberatsTab()
        {
            try {
                using var db=new MySqlConnection(_cs);
                MahberatsList=db.Query<dynamic>(@"
                    SELECT m.id,m.name,m.wereda_name,m.contact_person,m.phone,m.email,m.address,m.is_active,m.created_at,
                           COUNT(DISTINCT sr.id) AS receipt_count,
                           ROUND(COALESCE(SUM(sr.kilogram),0),1) AS total_kg,
                           ROUND(COALESCE(SUM(sr.kilogram*sr.price),0),2) AS total_amt
                    FROM mahberats m
                    LEFT JOIN staff_receipts sr ON sr.mahberat_id=m.id
                    GROUP BY m.id ORDER BY m.name").ToList();
                MahTotal=MahberatsList.Count;
                MahActive=MahberatsList.Count(r=>(bool)(r.is_active??false));
            } catch(Exception ex){Console.WriteLine($"[Rpt.Mahberats] {ex.Message}");}
        }

        // ── Vehicles tab ──────────────────────────────────────────────────────
        private void LoadVehiclesTab()
        {
            try {
                using var db=new MySqlConnection(_cs);
                VehicleList=db.Query<dynamic>(@"
                    SELECT v.id, v.plate_number, v.vehicle_type, v.vehicle_category, v.model, v.color, v.status, v.driver_name,
                           COALESCE((SELECT COUNT(*) FROM staff_receipts            WHERE vehicle_id=v.id),0) AS mah_trips,
                           COALESCE((SELECT COUNT(*) FROM outsource_receipts         WHERE vehicle_id=v.id),0) AS out_trips,
                           COALESCE((SELECT COUNT(*) FROM private_company_receipts   WHERE vehicle_id=v.id),0) AS pri_trips,
                           ROUND(
                               COALESCE((SELECT SUM(kilogram) FROM staff_receipts          WHERE vehicle_id=v.id),0)+
                               COALESCE((SELECT SUM(kilogram) FROM outsource_receipts       WHERE vehicle_id=v.id),0)+
                               COALESCE((SELECT SUM(kilogram) FROM private_company_receipts WHERE vehicle_id=v.id),0)
                           ,1) AS total_kg
                    FROM vehicles v
                    ORDER BY total_kg DESC").ToList();
                VehTotal   =VehicleList.Count;
                VehAvail   =VehicleList.Count(r=>Convert.ToString(r.status)=="Available");
                VehAssigned=VehicleList.Count(r=>Convert.ToString(r.status)=="Assigned");
                VehMaint   =VehicleList.Count(r=>Convert.ToString(r.status)=="Maintenance");
            } catch(Exception ex){Console.WriteLine($"[Rpt.Vehicles] {ex.Message}");}
        }

        // ── Drivers tab ───────────────────────────────────────────────────────
        private void LoadDriversTab()
        {
            try {
                using var db=new MySqlConnection(_cs);
                // Use correlated subqueries to avoid wrong aggregates from multi-table JOINs
                DriverList=db.Query<dynamic>($@"
                    SELECT d.id, d.full_name, d.phone, d.email, d.license_number, d.license_type,
                           DATE_FORMAT(d.license_expiry,'%Y-%m-%d') AS license_expiry, d.is_active,
                           COALESCE((SELECT COUNT(*) FROM staff_receipts            WHERE driver_id=d.id AND receipt_date BETWEEN @S AND @E),0) AS mah_trips,
                           COALESCE((SELECT COUNT(*) FROM outsource_receipts         WHERE driver_id=d.id AND receipt_date BETWEEN @S AND @E),0) AS out_trips,
                           COALESCE((SELECT COUNT(*) FROM private_company_receipts   WHERE driver_id=d.id AND receipt_date BETWEEN @S AND @E),0) AS pri_trips,
                           ROUND(COALESCE((SELECT SUM(kilogram) FROM staff_receipts          WHERE driver_id=d.id AND receipt_date BETWEEN @S AND @E),0),1) AS mah_kg,
                           ROUND(COALESCE((SELECT SUM(kilogram) FROM outsource_receipts       WHERE driver_id=d.id AND receipt_date BETWEEN @S AND @E),0),1) AS out_kg,
                           ROUND(COALESCE((SELECT SUM(kilogram) FROM private_company_receipts WHERE driver_id=d.id AND receipt_date BETWEEN @S AND @E),0),1) AS pri_kg
                    FROM drivers d
                    ORDER BY (mah_trips+out_trips+pri_trips) DESC, d.full_name",
                    new{S=StartDate,E=EndDate}).ToList();
                DrvTotal =DriverList.Count;
                DrvActive=DriverList.Count(r=>(bool)(r.is_active??false));
            } catch(Exception ex){Console.WriteLine($"[Rpt.Drivers] {ex.Message}");}
        }

        // ── Outsource tab ─────────────────────────────────────────────────────
        private void LoadOutsourceTab()
        {
            try {
                using var db=new MySqlConnection(_cs);
                OutsourceList=db.Query<dynamic>(@"
                    SELECT oc.id,oc.company_name,oc.contact_person,oc.phone,oc.email,
                           oc.license_number,oc.status,oc.created_at,
                           COUNT(DISTINCT or2.id) AS receipt_count,
                           ROUND(COALESCE(SUM(or2.kilogram),0),1) AS total_kg,
                           ROUND(COALESCE(SUM(or2.kilogram*or2.price),0),2) AS total_amt
                    FROM outsource_companies oc
                    LEFT JOIN outsource_receipts or2 ON or2.company_id=oc.id
                    GROUP BY oc.id ORDER BY oc.company_name").ToList();
                OutTotal=OutsourceList.Count;
                OutActive=OutsourceList.Count(r=>Convert.ToString(r.status)?.ToLower()=="active");
            } catch(Exception ex){Console.WriteLine($"[Rpt.Outsource] {ex.Message}");}
        }

        // ── Private Co. tab ───────────────────────────────────────────────────
        private void LoadPrivateTab()
        {
            try {
                using var db=new MySqlConnection(_cs);
                PrivateList=db.Query<dynamic>(@"
                    SELECT pc.id,pc.company_name,pc.contact_person,pc.phone,pc.email,
                           pc.license_number,pc.status,pc.is_active,pc.created_at,
                           u.name AS rep_name, u.email AS rep_email,
                           COUNT(DISTINCT pr.id) AS receipt_count,
                           ROUND(COALESCE(SUM(pr.kilogram),0),1) AS total_kg,
                           ROUND(COALESCE(SUM(COALESCE(NULLIF(pr.total_amount,0),pr.kilogram*pr.price)),0),2) AS total_amt
                    FROM private_cleaning_companies pc
                    LEFT JOIN users u ON u.id=pc.rep_user_id
                    LEFT JOIN private_company_receipts pr ON pr.company_id=pc.id
                    GROUP BY pc.id ORDER BY pc.company_name").ToList();
                PriTotal=PrivateList.Count;
                PriActive=PrivateList.Count(r=>Convert.ToString(r.status)?.ToLower()=="active");
            } catch(Exception ex){Console.WriteLine($"[Rpt.Private] {ex.Message}");}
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
        private void LoadWeredaSummaryKpi(){} // KPIs computed in view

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
}
