using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using MySqlConnector;
using Dapper;
using System.ComponentModel.DataAnnotations;
using CleaningManagmentSystem.Models;

namespace CleaningManagmentSystem.Pages.Dashboard.Staff
{
    [IgnoreAntiforgeryToken]
    public class PrivateCompanyReceiptModel : PageModel
    {
        private readonly string _connectionString;

        [BindProperty] public int          CompanyId     { get; set; }
        [BindProperty] public int          WeredaId      { get; set; }
        [BindProperty] public int          VehicleId     { get; set; }
        [BindProperty] public int          DriverId      { get; set; }
        [BindProperty][Required] public DateTime Date    { get; set; }
        [BindProperty][Required] public string TimeString { get; set; } = "";
        [BindProperty][Required][Range(0.01, double.MaxValue)] public decimal Kilogram { get; set; }
        [BindProperty][Required][Range(0.01, double.MaxValue)] public decimal Price    { get; set; }
        [BindProperty] public string       ReceiptNumber { get; set; } = "";
        [BindProperty] public string?      Notes         { get; set; }
        [BindProperty] public IFormFile?   ImageFile     { get; set; }

        // Filters
        [BindProperty(SupportsGet = true)] public int?      FilterCompanyId { get; set; }
        [BindProperty(SupportsGet = true)] public int?      FilterWeredaId  { get; set; }
        [BindProperty(SupportsGet = true)] public DateTime? FilterStartDate { get; set; }
        [BindProperty(SupportsGet = true)] public DateTime? FilterEndDate   { get; set; }
        [BindProperty(SupportsGet = true)] public string?   FilterStatus    { get; set; }

        // From transport approval redirect
        [BindProperty(SupportsGet = true)] public string?  FromApproval      { get; set; }
        [BindProperty(SupportsGet = true)] public int?     ApprovedRequestId { get; set; }
        [BindProperty(SupportsGet = true)] public decimal? ApprovedCost      { get; set; }
        public dynamic? PrefilledRequest { get; set; }

        public decimal       DefaultPricePerKg { get; set; } = 1.4m;
        public List<dynamic> Companies      { get; set; } = new();
        public List<dynamic> Weredas        { get; set; } = new();
        public List<dynamic> SubCities      { get; set; } = new();
        public List<dynamic> Vehicles       { get; set; } = new();
        public List<dynamic> Drivers        { get; set; } = new();
        public List<dynamic> RecentReceipts { get; set; } = new();
        public string        Message        { get; set; } = "";
        public bool          IsSuccess      { get; set; }

        // -- Grouped-by-driver summary ------------------------------------------
        public class DriverReceiptGroup
        {
            public string        DriverName     { get; set; } = "";
            public string        PlateNumber    { get; set; } = "";
            public int           TotalCount     { get; set; }
            public int           ApprovedCount  { get; set; }   // Approved -- ready to bill
            public int           BilledCount    { get; set; }   // Billed   -- ready to pay
            public int           PaidCount      { get; set; }   // Paid     -- done
            public decimal       TotalKg        { get; set; }
            public decimal       TotalAmount    { get; set; }
            public decimal       ApprovedAmount { get; set; }
            public decimal       BilledAmount   { get; set; }
            public decimal       PaidAmount     { get; set; }
            // backwards compat aliases
            public int           UnpaidCount    => ApprovedCount + BilledCount;
            public decimal       UnpaidAmount   => ApprovedAmount + BilledAmount;
            public List<dynamic> Receipts       { get; set; } = new();
        }

        public List<DriverReceiptGroup> GroupedByDriver { get; set; } = new();

        private void BuildDriverGroups()
        {
            GroupedByDriver = RecentReceipts
                .GroupBy(r => (string?)r.driver_name ?? "Unknown")
                .Select(g =>
                {
                    var all      = g.ToList();
                    var approved = all.Where(r => (string?)r.status == "Approved").ToList();
                    var billed   = all.Where(r => (string?)r.status == "Billed").ToList();
                    var paid     = all.Where(r => (string?)r.status == "Paid").ToList();

                    decimal amt(List<dynamic> lst) => lst.Sum(r => (decimal)(r.total_amount ?? 0m));

                    return new DriverReceiptGroup
                    {
                        DriverName     = g.Key,
                        PlateNumber    = (string?)g.First().license_number
                                      ?? (string?)g.First().plate_number ?? "",
                        TotalCount     = all.Count,
                        ApprovedCount  = approved.Count,
                        BilledCount    = billed.Count,
                        PaidCount      = paid.Count,
                        TotalKg        = all.Sum(r => (decimal)(r.kilogram ?? 0m)),
                        TotalAmount    = amt(all),
                        ApprovedAmount = amt(approved),
                        BilledAmount   = amt(billed),
                        PaidAmount     = amt(paid),
                        Receipts       = all
                    };
                })
                .OrderByDescending(g => g.ApprovedCount + g.BilledCount)
                .ThenByDescending(g => g.TotalAmount)
                .ToList();
        }

        public PrivateCompanyReceiptModel(IConfiguration cfg)
            => _connectionString = cfg.GetConnectionString("DefaultConnection") ?? "";

        // -- GET -----------------------------------------------------------------
        public IActionResult OnGet()
        {
            if (!IsAuthorized()) return RedirectToPage("/Login");
            LoadData(); LoadDefaults();

            if (FromApproval == "true" && ApprovedRequestId.HasValue && ApprovedRequestId > 0)
            {
                try
                {
                    using var conn = new MySqlConnection(_connectionString);
                    PrefilledRequest = conn.QueryFirstOrDefault<dynamic>(@"
                        SELECT id, request_number, mahberat_user_name, mahberat_name,
                               driver_name, vehicle_plate, vehicle_category,
                               pickup_location, destination, actual_kilogram,
                               transport_cost, requested_date
                        FROM transport_requests WHERE id = @Id",
                        new { Id = ApprovedRequestId.Value });

                    if (PrefilledRequest != null)
                    {
                        Kilogram   = (decimal)(PrefilledRequest.actual_kilogram ?? 0m);
                        Price      = ApprovedCost.HasValue && Kilogram > 0
                                        ? Math.Round((decimal)ApprovedCost / Kilogram, 4)
                                        : DefaultPricePerKg;
                        Date       = PrefilledRequest.requested_date != null
                                        ? (DateTime)PrefilledRequest.requested_date : DateTime.Today;
                        TimeString = DateTime.Now.ToString("HH:mm");
                        Message    = $"Transport request {PrefilledRequest.request_number} approved — complete the receipt below.";
                        IsSuccess  = true;
                    }
                }
                catch (Exception ex)
                {
                    Console.WriteLine($"[PrivateCompanyReceipt] Prefill error: {ex.Message}");
                }
            }

            return Page();
        }

        // -- POST: Register new receipt ------------------------------------------
        public async Task<IActionResult> OnPostAsync()
        {
            if (!IsAuthorized()) return RedirectToPage("/Login");
            if (!ModelState.IsValid) { LoadData(); LoadDefaults(); return Page(); }

            try
            {
                TimeSpan.TryParse(TimeString, out var receiptTime);
                using var conn = new MySqlConnection(_connectionString);

                string? imageUrl = null;
                if (ImageFile != null && ImageFile.Length > 0)
                {
                    var uploadsFolder = Path.Combine(Directory.GetCurrentDirectory(), "wwwroot", "uploads");
                    Directory.CreateDirectory(uploadsFolder);
                    var fileName = $"{Guid.NewGuid()}{Path.GetExtension(ImageFile.FileName)}";
                    var filePath = Path.Combine(uploadsFolder, fileName);
                    using var stream = new FileStream(filePath, FileMode.Create);
                    await ImageFile.CopyToAsync(stream);
                    imageUrl = $"/uploads/{fileName}";
                }

                var companyName = conn.QueryFirstOrDefault<string>(
                    "SELECT company_name FROM private_cleaning_companies WHERE id=@Id", new { Id = CompanyId }) ?? "";
                var weredaName  = conn.QueryFirstOrDefault<string>(
                    "SELECT name FROM weredas WHERE id=@Id", new { Id = WeredaId }) ?? "";
                var plateNumber = conn.QueryFirstOrDefault<string>(
                    "SELECT plate_number FROM vehicles WHERE id=@Id", new { Id = VehicleId }) ?? "";
                var driverName  = conn.QueryFirstOrDefault<string>(
                    "SELECT name FROM users WHERE id=@Id", new { Id = DriverId }) ?? "";
                if (string.IsNullOrWhiteSpace(driverName))
                {
                    driverName = conn.QueryFirstOrDefault<string>(
                        "SELECT full_name FROM drivers WHERE id=@Id", new { Id = DriverId }) ?? "";
                }

                conn.Execute(@"
                    INSERT INTO private_company_receipts
                      (company_id, company_name, wereda_id, wereda_name,
                       vehicle_id, plate_number, driver_id, driver_name,
                       receipt_time, receipt_date, kilogram, price,
                       total_amount, notes, image_url, registered_by, status, registered_at, receipt_number,
                       approved_by, approved_at)
                    VALUES
                      (@cid, @cn, @wid, @wn, @vid, @pl, @did, @dn,
                       @rt, @dt, @kg, @pr, @tot, @notes, @img, @regBy, 'Approved', NOW(), @rnum,
                       @regBy, NOW())",
                    new {
                        cid = CompanyId, cn  = companyName,
                        wid = WeredaId,  wn  = weredaName,
                        vid = VehicleId, pl  = plateNumber,
                        did = DriverId,  dn  = driverName,
                        rt  = receiptTime, dt = Date,
                        kg  = Kilogram,  pr  = Price,
                        tot = Kilogram * Price,
                        notes = Notes ?? "",
                        img   = imageUrl,
                        regBy = HttpContext.Session.GetString("UserName"),
                        rnum  = string.IsNullOrWhiteSpace(ReceiptNumber)
                                    ? $"PRV-{DateTime.Now:yyyyMMdd}-{Guid.NewGuid().ToString("N")[..4].ToUpper()}"
                                    : ReceiptNumber.Trim()
                    });

                Message = "Receipt registered and approved.";
                IsSuccess = true;

                if (FromApproval == "true" && ApprovedRequestId.HasValue && ApprovedRequestId > 0)
                {
                    try
                    {
                        using var conn2 = new MySqlConnection(_connectionString);
                        var txn       = $"TXN-{DateTime.Now:yyyyMMddHHmmss}";
                        decimal total = Kilogram * Price;
                        conn2.Execute(@"
                            UPDATE transport_requests
                            SET status='Paid', transport_cost=@Cost,
                                staff_action_at=NOW(), paid_at=NOW(),
                                transaction_number=@Txn, staff_name=@StaffName
                            WHERE id=@Id",
                            new { Cost = total, Txn = txn,
                                  StaffName = HttpContext.Session.GetString("UserName"),
                                  Id = ApprovedRequestId.Value });
                        Message = $"Receipt registered and transport request marked as Paid (TXN: {txn}).";
                    }
                    catch (Exception ex2)
                    {
                        Console.WriteLine($"[PrivateCompanyReceipt] Finalize transport error: {ex2.Message}");
                    }
                }

                CompanyId = WeredaId = VehicleId = DriverId = 0;
                TimeString = ""; Kilogram = 0; Price = 0; Notes = "";
            }
            catch (Exception ex) { Message = $"Error: {ex.Message}"; IsSuccess = false; }

            LoadData(); LoadDefaults(); return Page();
        }

        // -- POST: Mark as Billed (Approved → Billed) ----------------------------
        public IActionResult OnPostMarkBilled(int id)
        {
            if (!IsAuthorized()) return RedirectToPage("/Login");
            try
            {
                using var conn = new MySqlConnection(_connectionString);
                var current = conn.QueryFirstOrDefault<string>(
                    "SELECT status FROM private_company_receipts WHERE id=@Id", new { Id = id });
                if (current != "Approved")
                {
                    Message   = $"Receipt cannot be billed — current status is '{current}'. Must be Approved first.";
                    IsSuccess = false;
                    LoadData(); LoadDefaults(); return Page();
                }
                conn.Execute("UPDATE private_company_receipts SET status='Billed' WHERE id=@Id", new { Id = id });
                Message = "Receipt marked as Billed."; IsSuccess = true;
            }
            catch (Exception ex) { Message = $"Error: {ex.Message}"; IsSuccess = false; }
            LoadData(); LoadDefaults(); return Page();
        }

        // -- POST: Mark as Paid (Billed/Approved → Paid) -------------------------
        public IActionResult OnPostMarkPaid(int id)
        {
            if (!IsAuthorized()) return RedirectToPage("/Login");
            try
            {
                using var conn = new MySqlConnection(_connectionString);
                var current = conn.QueryFirstOrDefault<string>(
                    "SELECT status FROM private_company_receipts WHERE id=@Id", new { Id = id });
                if (current != "Billed" && current != "Approved")
                {
                    Message   = current == "Pending"
                        ? "This receipt is pending Staff approval — it cannot be paid yet."
                        : $"Receipt must be Approved or Billed before paying. Current status: '{current}'.";
                    IsSuccess = false;
                    LoadData(); LoadDefaults(); return Page();
                }
                conn.Execute("UPDATE private_company_receipts SET status='Paid' WHERE id=@Id", new { Id = id });
                Message = "Receipt marked as Paid."; IsSuccess = true;
            }
            catch (Exception ex) { Message = $"Error: {ex.Message}"; IsSuccess = false; }
            LoadData(); LoadDefaults(); return Page();
        }

        // -- POST: Bill All Approved (bulk Approved → Billed) --------------------
        public IActionResult OnPostBillAll(string ids)
        {
            if (!IsAuthorized()) return RedirectToPage("/Login");
            try
            {
                var idList = (ids ?? "").Split(',')
                    .Select(s => s.Trim()).Where(s => int.TryParse(s, out _)).Select(int.Parse).ToList();
                if (!idList.Any())
                {
                    Message = "No valid receipt IDs provided."; IsSuccess = false;
                    LoadData(); LoadDefaults(); return Page();
                }
                using var conn = new MySqlConnection(_connectionString);
                int updated = 0;
                foreach (var id in idList)
                    updated += conn.Execute(
                        "UPDATE private_company_receipts SET status='Billed' WHERE id=@Id AND status='Approved'",
                        new { Id = id });
                Message   = updated > 0 ? $"{updated} receipt(s) marked as Billed." : "No Approved receipts to bill.";
                IsSuccess = updated > 0;
            }
            catch (Exception ex) { Message = $"Error: {ex.Message}"; IsSuccess = false; }
            LoadData(); LoadDefaults(); return Page();
        }

        // -- POST: Pay All Billed (bulk Billed/Approved → Paid) ------------------
        public IActionResult OnPostPayAll(string ids)
        {
            if (!IsAuthorized()) return RedirectToPage("/Login");
            try
            {
                var idList = (ids ?? "").Split(',')
                    .Select(s => s.Trim()).Where(s => int.TryParse(s, out _)).Select(int.Parse).ToList();
                if (!idList.Any())
                {
                    Message = "No valid receipt IDs provided."; IsSuccess = false;
                    LoadData(); LoadDefaults(); return Page();
                }
                using var conn = new MySqlConnection(_connectionString);
                int updated = 0;
                foreach (var id in idList)
                    updated += conn.Execute(
                        "UPDATE private_company_receipts SET status='Paid' WHERE id=@Id AND status IN ('Approved','Billed')",
                        new { Id = id });
                Message   = updated > 0 ? $"{updated} receipt(s) marked as Paid." : "No payable receipts found.";
                IsSuccess = updated > 0;
            }
            catch (Exception ex) { Message = $"Error: {ex.Message}"; IsSuccess = false; }
            LoadData(); LoadDefaults(); return Page();
        }

        // -- POST: Delete --------------------------------------------------------
        public IActionResult OnPostDelete(int id)
        {
            if (!IsAuthorized()) return RedirectToPage("/Login");
            try
            {
                using var conn = new MySqlConnection(_connectionString);
                var status = conn.QueryFirstOrDefault<string>(
                    "SELECT status FROM private_company_receipts WHERE id=@Id", new { Id = id });
                if (status?.ToLower() == "paid")
                { Message = "Cannot delete a Paid receipt."; IsSuccess = false; }
                else
                {
                    conn.Execute("DELETE FROM private_company_receipts WHERE id=@Id", new { Id = id });
                    Message = "Receipt deleted."; IsSuccess = true;
                }
            }
            catch (Exception ex) { Message = $"Error: {ex.Message}"; IsSuccess = false; }
            LoadData(); LoadDefaults(); return Page();
        }

        // -- Helpers -------------------------------------------------------------
        private bool IsAuthorized()
        {
            var userName = HttpContext.Session.GetString("UserName");
            var userRole = HttpContext.Session.GetString("UserRole");
            return !string.IsNullOrEmpty(userName) && RoleHelper.IsStaffRole(userRole);
        }

        private void LoadDefaults()
        {
            try
            {
                using var conn = new MySqlConnection(_connectionString);
                var val = conn.QueryFirstOrDefault<string>(
                    "SELECT setting_value FROM system_settings WHERE setting_key='DefaultPricePerKg'");
                if (val != null && decimal.TryParse(val, out var p)) DefaultPricePerKg = p;
                if (Price == 0) Price = DefaultPricePerKg;
            }
            catch { }
        }

        private void LoadData()
        {
            try
            {
                using var conn = new MySqlConnection(_connectionString);
                Companies = conn.Query<dynamic>(
                    "SELECT id, company_name FROM private_cleaning_companies WHERE is_active=1 ORDER BY company_name").ToList();
                Weredas = conn.Query<dynamic>(
                    "SELECT id, name, COALESCE(subcity,'') AS subcity FROM weredas WHERE is_active=1 ORDER BY name").ToList();
                SubCities = conn.Query<dynamic>(
                    "SELECT id, name FROM sub_cities WHERE is_active=1 ORDER BY name").ToList();
                var privateVehicles = conn.Query<dynamic>(
                    "SELECT id, plate_number, model FROM vehicles WHERE LOWER(COALESCE(vehicle_category,'')) = 'private' ORDER BY plate_number").ToList();
                if (!privateVehicles.Any())
                {
                    privateVehicles = conn.Query<dynamic>(
                        "SELECT id, plate_number, model FROM vehicles ORDER BY plate_number").ToList();
                }
                Vehicles = privateVehicles;

                var privateDrivers = conn.Query<dynamic>(
                    @"SELECT id, name FROM users 
                      WHERE (LOWER(role) IN ('private_driver', 'private driver', 'privatecompanyrep', 'private_company_rep') 
                             OR LOWER(role) LIKE '%private%' 
                             OR LOWER(name) LIKE '%private%') 
                        AND is_active=1 
                      ORDER BY name").ToList();

                try
                {
                    var legacyDrivers = conn.Query<dynamic>(
                        @"SELECT id, full_name AS name FROM drivers 
                          WHERE (LOWER(COALESCE(driver_category,'')) = 'private' 
                                 OR LOWER(full_name) LIKE '%private%') 
                            AND is_active=1 
                          ORDER BY full_name").ToList();
                    foreach (var ld in legacyDrivers)
                    {
                        string ldName = (string)ld.name;
                        if (!privateDrivers.Any(d => string.Equals((string)d.name, ldName, StringComparison.OrdinalIgnoreCase)))
                        {
                            privateDrivers.Add(ld);
                        }
                    }
                }
                catch { }

                if (!privateDrivers.Any())
                {
                    privateDrivers = conn.Query<dynamic>(
                        $"SELECT id, name FROM users WHERE (role IN ({RoleHelper.DriverRolesSqlIn}) OR LOWER(role) = 'driver' OR LOWER(role) LIKE '%driver%') AND is_active=1 ORDER BY name").ToList();
                }

                Drivers = privateDrivers.OrderBy(d => (string)d.name).ToList();

                var q = @"SELECT pr.id, pr.receipt_number, pr.company_id, pr.company_name,
                                 pr.wereda_id, pr.wereda_name, pr.vehicle_id, pr.plate_number,
                                 pr.driver_id, pr.driver_name, pr.receipt_time, pr.receipt_date,
                                 pr.kilogram, pr.price,
                                 COALESCE(NULLIF(pr.total_amount, 0), pr.kilogram * pr.price) AS total_amount,
                                 pr.notes, pr.image_url, pr.registered_by, pr.status,
                                 pr.registered_at, pr.approved_by, pr.approved_at,
                                 pc.license_number
                          FROM private_company_receipts pr
                          LEFT JOIN private_cleaning_companies pc ON pc.id = pr.company_id
                          WHERE pr.status NOT IN ('Pending','Registered')";
                var p = new DynamicParameters();
                if (FilterCompanyId > 0)                   { q += " AND pr.company_id=@CId"; p.Add("CId", FilterCompanyId); }
                if (FilterWeredaId  > 0)                   { q += " AND pr.wereda_id=@WId";  p.Add("WId", FilterWeredaId); }
                if (!string.IsNullOrEmpty(FilterStatus))   { q += " AND pr.status=@St";       p.Add("St", FilterStatus); }
                if (FilterStartDate.HasValue)               { q += " AND pr.receipt_date>=@S"; p.Add("S", FilterStartDate.Value); }
                if (FilterEndDate.HasValue)                 { q += " AND pr.receipt_date<=@E"; p.Add("E", FilterEndDate.Value); }
                q += " ORDER BY pr.registered_at DESC";

                RecentReceipts = conn.Query<dynamic>(q, p).ToList();
                BuildDriverGroups();
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[PrivateCompanyReceipt] LoadData error: {ex.Message}");
            }
        }
    }
}
