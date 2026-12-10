using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using MySqlConnector;
using Dapper;
using CleaningManagmentSystem.Models;

namespace CleaningManagmentSystem.Pages.Dashboard.SuperAdmin
{
    public class IndexModel : PageModel
    {
        private readonly string _cs;
        public IndexModel(IConfiguration cfg)
            => _cs = cfg.GetConnectionString("DefaultConnection") ?? "";

        // ── Scope context ─────────────────────────────────────────────────
        public int    SubCityId      { get; set; }
        public string SubCityName    { get; set; } = "";
        public bool   IsSubCityAdmin { get; set; }

        // ── User stats ───────────────────────────────────────────────────
        public string UserPhoto       { get; set; } = "";
        public int TotalUsers         { get; set; }
        public int ActiveUsers        { get; set; }

        // ── Employee stats ───────────────────────────────────────────────
        public int TotalEmployees     { get; set; }
        public int ActiveEmployees    { get; set; }

        // ── Company stats ────────────────────────────────────────────────
        public int OutsourceCount     { get; set; }
        public int OutsourceActive    { get; set; }
        public int PrivateCount       { get; set; }
        public int PrivateActive      { get; set; }

        // ── Finance ──────────────────────────────────────────────────────
        public int     ReceiptCount   { get; set; }
        public decimal ReceiptTotal   { get; set; }
        public int     PayrollCount   { get; set; }
        public decimal PayrollTotal   { get; set; }
        public decimal Capital        { get; set; }
        public decimal TotalIncome    { get; set; }
        public decimal TotalExpense   { get; set; }

        // ── Operations ───────────────────────────────────────────────────
        public int TransportCount     { get; set; }
        public int TrainingCount      { get; set; }
        public int RoleCount          { get; set; }
        public int PostCount          { get; set; }

        // ── City-wide stats (new) ─────────────────────────────────────────
        public int TotalSubCities       { get; set; }
        public int PendingAgencyPayment { get; set; }  // SubCityFinancePaid → awaiting Agency
        public int ClosedRequests       { get; set; }  // fully closed by Agency

        // ── Recent lists ─────────────────────────────────────────────────
        public List<DashUser>        RecentUsers        { get; set; } = new();
        public List<DashOutsource>   RecentOutsource    { get; set; } = new();
        public List<DashPrivate>     RecentPrivate      { get; set; } = new();
        public List<DashReceipt>     RecentReceipts     { get; set; } = new();
        public List<DashPayroll>     RecentPayroll      { get; set; } = new();
        public List<DashTransport>   RecentTransport    { get; set; } = new();

        public IActionResult OnGet()
        {
            if (string.IsNullOrEmpty(HttpContext.Session.GetString("UserName")))
                return RedirectToPage("/Login");

            // devadmin goes to their own dashboard
            var role = HttpContext.Session.GetString("UserRole") ?? "";
            if (RoleHelper.IsDevAdmin(role))
                return RedirectToPage("/Dashboard/DevAdmin/Index");

            UserPhoto    = HttpContext.Session.GetString("UserPhoto") ?? "";
            SubCityId    = HttpContext.Session.GetInt32("SubCityId") ?? 0;
            SubCityName  = HttpContext.Session.GetString("SubCityName") ?? "";
            IsSubCityAdmin = HttpContext.Session.GetString("IsSubCityAdmin") == "1";
            Load();
            return Page();
        }

        private void Load()
        {
            bool scoped     = IsSubCityAdmin && SubCityId > 0;
            string scW      = scoped ? " AND sub_city_id=@ScId" : "";
            string scWhere  = scoped ? " WHERE sub_city_id=@ScId" : "";
            var    scP      = new { ScId = SubCityId };

            try
            {
                using var db = new MySqlConnection(_cs);

                // ── Users (scoped: only this sub-city's users) ────────────────
                TotalUsers  = scoped
                    ? db.QuerySingleOrDefault<int>($"SELECT COUNT(*) FROM users WHERE sub_city_id=@ScId", scP)
                    : db.QuerySingleOrDefault<int>("SELECT COUNT(*) FROM users");
                ActiveUsers = scoped
                    ? db.QuerySingleOrDefault<int>($"SELECT COUNT(*) FROM users WHERE is_active=1 AND sub_city_id=@ScId", scP)
                    : db.QuerySingleOrDefault<int>("SELECT COUNT(*) FROM users WHERE is_active=1");
                RecentUsers = db.Query<DashUser>(
                    $@"SELECT id, name, email,
                              COALESCE(role,'') AS role,
                              is_active,
                              COALESCE(created_at, NOW()) AS CreatedAt
                       FROM users{(scoped ? " WHERE sub_city_id=@ScId" : "")}
                       ORDER BY id DESC LIMIT 8", scP).ToList();

                // ── Employees (not sub-city scoped — global HR resource) ───────
                TotalEmployees  = db.QuerySingleOrDefault<int>("SELECT COUNT(*) FROM employees");
                ActiveEmployees = db.QuerySingleOrDefault<int>(
                    "SELECT COUNT(*) FROM employees WHERE LOWER(COALESCE(employment_status,'active'))='active'");

                // ── Companies (always global — not per sub-city) ──────────────
                OutsourceCount  = db.QuerySingleOrDefault<int>("SELECT COUNT(*) FROM outsource_companies");
                OutsourceActive = db.QuerySingleOrDefault<int>(
                    "SELECT COUNT(*) FROM outsource_companies WHERE LOWER(COALESCE(status,'active'))='active'");
                RecentOutsource = db.Query<DashOutsource>(
                    @"SELECT id,
                             COALESCE(company_name,'')    AS CompanyName,
                             COALESCE(contact_person,'')  AS ContactPerson,
                             COALESCE(phone,'')           AS Phone,
                             COALESCE(status,'Active')    AS Status
                      FROM outsource_companies ORDER BY id DESC LIMIT 5").ToList();

                PrivateCount  = db.QuerySingleOrDefault<int>("SELECT COUNT(*) FROM private_cleaning_companies");
                PrivateActive = db.QuerySingleOrDefault<int>(
                    "SELECT COUNT(*) FROM private_cleaning_companies WHERE is_active=1");
                RecentPrivate = db.Query<DashPrivate>(
                    @"SELECT p.id,
                             COALESCE(p.company_name,'')    AS CompanyName,
                             COALESCE(p.contact_person,'')  AS ContactPerson,
                             COALESCE(p.status,'')          AS Status,
                             COALESCE(u.name,'— No Rep —')  AS RepName
                      FROM private_cleaning_companies p
                      LEFT JOIN users u ON u.id = p.rep_user_id
                      ORDER BY p.id DESC LIMIT 5").ToList();

                // ── Receipts (scoped to sub-city when sub-city admin) ─────────
                ReceiptCount = db.QuerySingleOrDefault<int>(
                    $"SELECT COUNT(*) FROM staff_receipts{scWhere}", scP);
                ReceiptTotal = db.QuerySingleOrDefault<decimal?>(
                    $"SELECT COALESCE(SUM(kilogram*price),0) FROM staff_receipts{scWhere}", scP) ?? 0m;
                RecentReceipts = db.Query<DashReceipt>(
                    $@"SELECT id,
                              COALESCE(receipt_number,'')  AS ReceiptNumber,
                              COALESCE(wereda_name,'')     AS ClientName,
                              COALESCE(kilogram*price,0)   AS Amount,
                              COALESCE(status,'')          AS PaymentMethod,
                              COALESCE(receipt_date,NOW()) AS ReceiptDate
                       FROM staff_receipts{scWhere}
                       ORDER BY id DESC LIMIT 5", scP).ToList();

                // ── Payroll (not scoped — centrally managed) ──────────────────
                PayrollCount = db.QuerySingleOrDefault<int>("SELECT COUNT(*) FROM payroll");
                PayrollTotal = db.QuerySingleOrDefault<decimal?>(
                    "SELECT COALESCE(SUM(net_salary),0) FROM payroll WHERE LOWER(status)='paid'") ?? 0m;
                RecentPayroll = db.Query<DashPayroll>(
                    @"SELECT id,
                             COALESCE(employee_name,'')  AS EmployeeName,
                             COALESCE(net_salary,0)      AS NetSalary,
                             COALESCE(month,'')          AS Month,
                             COALESCE(year,0)            AS Year,
                             COALESCE(status,'')         AS Status
                      FROM payroll ORDER BY id DESC LIMIT 5").ToList();

                // ── Capital (not scoped — central finance) ────────────────────
                TotalIncome  = db.QuerySingleOrDefault<decimal?>(
                    "SELECT COALESCE(SUM(amount),0) FROM capital_transactions WHERE transaction_type='Income'") ?? 0m;
                TotalExpense = db.QuerySingleOrDefault<decimal?>(
                    "SELECT COALESCE(SUM(amount),0) FROM capital_transactions WHERE transaction_type='Expense'") ?? 0m;
                Capital = TotalIncome - TotalExpense;

                // ── Operations (scoped where applicable) ──────────────────────
                TransportCount = db.QuerySingleOrDefault<int>(
                    $"SELECT COUNT(*) FROM transport_requests{scWhere}", scP);
                TrainingCount  = db.QuerySingleOrDefault<int>("SELECT COUNT(*) FROM trainings");
                RoleCount      = db.QuerySingleOrDefault<int>("SELECT COUNT(*) FROM role_definitions");
                PostCount      = db.QuerySingleOrDefault<int>("SELECT COUNT(*) FROM posts");

                // ── City-wide stats (only meaningful for global superadmin) ────
                try
                {
                    TotalSubCities = db.QuerySingleOrDefault<int>(
                        "SELECT COUNT(*) FROM sub_cities WHERE is_active=1");
                    PendingAgencyPayment = db.QuerySingleOrDefault<int>(
                        $"SELECT COUNT(*) FROM transport_requests WHERE status IN ('SubCityFinancePaid','Paid'){scW}", scP);
                    ClosedRequests = db.QuerySingleOrDefault<int>(
                        $"SELECT COUNT(*) FROM transport_requests WHERE status IN ('Closed','AgencyFinalPayment'){scW}", scP);
                }
                catch { }

                RecentTransport = db.Query<DashTransport>(
                    $@"SELECT id,
                              COALESCE(mahberat_user_name,'') AS RequesterName,
                              COALESCE(destination,'')        AS Destination,
                              COALESCE(status,'Pending')      AS Status,
                              COALESCE(created_at, NOW())     AS RequestDate
                       FROM transport_requests{scWhere}
                       ORDER BY id DESC LIMIT 5", scP).ToList();
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[SuperAdmin.Load] {ex.Message}");
            }
        }

        // ── DTOs ─────────────────────────────────────────────────────────
        public class DashUser
        {
            public int      Id        { get; set; }
            public string   Name      { get; set; } = "";
            public string   Email     { get; set; } = "";
            public string   Role      { get; set; } = "";
            public bool     IsActive  { get; set; }
            public DateTime CreatedAt { get; set; }
        }
        public class DashOutsource
        {
            public int    Id            { get; set; }
            public string CompanyName   { get; set; } = "";
            public string ContactPerson { get; set; } = "";
            public string Phone         { get; set; } = "";
            public string Status        { get; set; } = "";
        }
        public class DashPrivate
        {
            public int    Id            { get; set; }
            public string CompanyName   { get; set; } = "";
            public string ContactPerson { get; set; } = "";
            public string Status        { get; set; } = "";
            public string RepName       { get; set; } = "";
        }
        public class DashReceipt
        {
            public int       Id            { get; set; }
            public string    ReceiptNumber { get; set; } = "";
            public string    ClientName    { get; set; } = "";
            public decimal   Amount        { get; set; }
            public string    PaymentMethod { get; set; } = "";
            public DateTime  ReceiptDate   { get; set; }
        }
        public class DashPayroll
        {
            public int     Id           { get; set; }
            public string  EmployeeName { get; set; } = "";
            public decimal NetSalary    { get; set; }
            public string  Month        { get; set; } = "";
            public int     Year         { get; set; }
            public string  Status       { get; set; } = "";
        }
        public class DashTransport
        {
            public int      Id            { get; set; }
            public string   RequesterName { get; set; } = "";
            public string   Destination   { get; set; } = "";
            public string   Status        { get; set; } = "";
            public DateTime RequestDate   { get; set; }
        }
    }
}
