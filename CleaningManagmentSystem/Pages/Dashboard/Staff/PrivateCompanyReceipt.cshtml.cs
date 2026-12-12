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
        [BindProperty] public string?      ExistingImageUrl { get; set; }

        // Filters
        [BindProperty(SupportsGet = true)] public int?      FilterCompanyId { get; set; }
        [BindProperty(SupportsGet = true)] public int?      FilterWeredaId  { get; set; }
        [BindProperty(SupportsGet = true)] public DateTime? FilterStartDate { get; set; }
        [BindProperty(SupportsGet = true)] public DateTime? FilterEndDate   { get; set; }
        [BindProperty(SupportsGet = true)] public string?   FilterStatus    { get; set; }

        // From transport approval redirect
        [BindProperty(SupportsGet = true)] public string?  FromApproval      { get; set; }
        [BindProperty(SupportsGet = true)] public int?     ApprovedRequestId { get; set; }
        [BindProperty(SupportsGet = true)] public int?     ApprovedReceiptId { get; set; }
        [BindProperty(SupportsGet = true)] public decimal? ApprovedCost      { get; set; }
        [BindProperty(SupportsGet = true)] public int      EditId            { get; set; }
        [BindProperty(SupportsGet = true)] public string?  EditMode          { get; set; }
        public dynamic? PrefilledRequest { get; set; }

        public decimal       DefaultPricePerKg { get; set; } = 1.4m;
        public decimal       SavedPenaltyFeePct { get; set; } = 0m;
        public decimal       SavedServiceFeePct { get; set; } = 2m;
        public decimal       SavedPenaltyEtb    { get; set; } = 0m;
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
                    var approved = all.Where(r => (string?)r.status is "Approved" or "Billed").ToList();
                    var billed   = new List<dynamic>();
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
            if (EditId > 0) return OnGetEdit();
            LoadData(); LoadDefaults();

            if (FromApproval == "true" && ApprovedReceiptId.HasValue && ApprovedReceiptId > 0)
            {
                try
                {
                    using var conn = new MySqlConnection(_connectionString);
                    var rec = conn.QueryFirstOrDefault<dynamic>(@"
                        SELECT id, company_id, company_name, wereda_id, wereda_name,
                               vehicle_id, plate_number, driver_id, driver_name,
                               kilogram, price, receipt_date, receipt_number, notes
                        FROM private_company_receipts WHERE id = @Id",
                        new { Id = ApprovedReceiptId.Value });

                    if (rec != null)
                    {
                        try { CompanyId = Convert.ToInt32(rec.company_id ?? 0); } catch { }
                        try { WeredaId  = Convert.ToInt32(rec.wereda_id  ?? 0); } catch { }
                        try { VehicleId = Convert.ToInt32(rec.vehicle_id ?? 0); } catch { }
                        try { DriverId  = Convert.ToInt32(rec.driver_id  ?? 0); } catch { }
                        Kilogram      = (decimal)(rec.kilogram ?? 0m);
                        Price         = (decimal)(rec.price ?? DefaultPricePerKg);
                        if (Price <= 0) Price = DefaultPricePerKg;
                        Date          = rec.receipt_date != null ? (DateTime)rec.receipt_date : DateTime.Today;
                        TimeString    = DateTime.Now.ToString("HH:mm");
                        ReceiptNumber = (string?)(rec.receipt_number) ?? "";
                        Notes         = (string?)(rec.notes) ?? "";
                        var rawPcImg = (Convert.ToString(rec.image_url) ?? "").Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).FirstOrDefault() ?? "";
                        var pcUpIdx = rawPcImg.IndexOf("/uploads/", StringComparison.OrdinalIgnoreCase);
                        if (pcUpIdx >= 0) rawPcImg = rawPcImg.Substring(pcUpIdx);
                        if (!string.IsNullOrWhiteSpace(rawPcImg)) ExistingImageUrl = rawPcImg;
                        PrefilledRequest = rec;
                        Message       = $"Private receipt #{ApprovedReceiptId} ready — complete registration to approve.";
                        IsSuccess     = true;
                    }
                }
                catch (Exception ex)
                {
                    Console.WriteLine($"[PrivateCompanyReceipt] Receipt prefill error: {ex.Message}");
                }
            }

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
                        var rawTrImg = (Convert.ToString(PrefilledRequest.receipt_photo_url) ?? "").Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).FirstOrDefault() ?? "";
                        var trUpIdx = rawTrImg.IndexOf("/uploads/", StringComparison.OrdinalIgnoreCase);
                        if (trUpIdx >= 0) rawTrImg = rawTrImg.Substring(trUpIdx);
                        if (!string.IsNullOrWhiteSpace(rawTrImg)) ExistingImageUrl = rawTrImg;
                        Message    = $"Transport request {PrefilledRequest.request_number} ready — complete registration to approve.";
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
                else if (!string.IsNullOrWhiteSpace(ExistingImageUrl))
                {
                    imageUrl = ExistingImageUrl.Trim();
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

                var rnum = string.IsNullOrWhiteSpace(ReceiptNumber)
                    ? $"PRV-{DateTime.Now:yyyyMMdd}-{Guid.NewGuid().ToString("N")[..4].ToUpper()}"
                    : ReceiptNumber.Trim();
                var regBy = HttpContext.Session.GetString("UserName") ?? "Staff";

                if (FromApproval == "true" && ApprovedReceiptId.HasValue && ApprovedReceiptId > 0)
                {
                    conn.Execute(@"
                        UPDATE private_company_receipts
                        SET company_id = @cid, company_name = @cn,
                            wereda_id = @wid, wereda_name = @wn,
                            vehicle_id = @vid, plate_number = @pl,
                            driver_id = @did, driver_name = @dn,
                            receipt_time = @rt, receipt_date = @dt,
                            kilogram = @kg, price = @pr, total_amount = @tot,
                            notes = @notes,
                            image_url = COALESCE(@img, image_url),
                            registered_by = @regBy,
                            status = 'Approved',
                            receipt_number = COALESCE(NULLIF(TRIM(receipt_number), ''), @rnum),
                            approved_by = @regBy,
                            approved_at = NOW()
                        WHERE id = @Id",
                        new {
                            Id = ApprovedReceiptId.Value,
                            cid = CompanyId, cn  = companyName,
                            wid = WeredaId,  wn  = weredaName,
                            vid = VehicleId, pl  = plateNumber,
                            did = DriverId,  dn  = driverName,
                            rt  = receiptTime, dt = Date,
                            kg  = Kilogram,  pr  = Price,
                            tot = Kilogram * Price,
                            notes = Notes ?? "",
                            img   = imageUrl,
                            regBy,
                            rnum
                        });
                }
                else
                {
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
                            regBy,
                            rnum
                        });
                }

                Message = "Receipt registered and approved.";
                IsSuccess = true;

                if (FromApproval == "true" && ApprovedRequestId.HasValue && ApprovedRequestId > 0)
                {
                    try
                    {
                        using var conn2 = new MySqlConnection(_connectionString);
                        var txn       = $"TXN-{DateTime.Now:yyyyMMddHHmmss}";
                        decimal total = Kilogram * Price;
                        var staffId   = HttpContext.Session.GetInt32("UserId") ?? 0;
                        conn2.Execute(@"
                            UPDATE transport_requests
                            SET status='StaffApproved', transport_cost=@Cost,
                                staff_id=@StaffId, staff_action_at=NOW(),
                                transaction_number=COALESCE(NULLIF(transaction_number,''), @Txn),
                                staff_name=@StaffName, updated_at=NOW()
                            WHERE id=@Id",
                            new { Cost = total, StaffId = staffId, Txn = txn,
                                  StaffName = regBy,
                                  Id = ApprovedRequestId.Value });
                        Message = $"Receipt registered and approved (TXN: {txn}).";
                    }
                    catch (Exception ex2)
                    {
                        Console.WriteLine($"[PrivateCompanyReceipt] Finalize transport error: {ex2.Message}");
                    }
                }

                CompanyId = WeredaId = VehicleId = DriverId = 0;
                TimeString = ""; Kilogram = 0; Price = 0; Notes = "";

                if (FromApproval == "true")
                {
                    return RedirectToPage("/Dashboard/Staff/Approvals", new { tab = "history" });
                }
            }
            catch (Exception ex) { Message = $"Error: {ex.Message}"; IsSuccess = false; }

            LoadData(); LoadDefaults(); return Page();
        }

        // -- GET: Edit -----------------------------------------------------------
        public IActionResult OnGetEdit()
        {
            if (!IsAuthorized()) return RedirectToPage("/Login");
            if (EditId <= 0) return RedirectToPage("/Dashboard/Staff/PrivateCompanyReceipt");

            LoadData(); LoadDefaults();
            try
            {
                using var conn = new MySqlConnection(_connectionString);
                var rec = conn.QueryFirstOrDefault<dynamic>(@"
                    SELECT id, company_id, wereda_id, vehicle_id, driver_id,
                           receipt_date, receipt_time, kilogram, price,
                           receipt_number, notes
                    FROM private_company_receipts WHERE id = @Id", new { Id = EditId });
                if (rec == null)
                {
                    Message = "Receipt not found."; IsSuccess = false;
                    return Page();
                }
                EditId        = Convert.ToInt32(rec.id);
                try { CompanyId = Convert.ToInt32(rec.company_id ?? 0); } catch { }
                try { WeredaId  = Convert.ToInt32(rec.wereda_id  ?? 0); } catch { }
                try { VehicleId = Convert.ToInt32(rec.vehicle_id ?? 0); } catch { }
                try { DriverId  = Convert.ToInt32(rec.driver_id  ?? 0); } catch { }
                Kilogram      = (decimal)(rec.kilogram ?? 0m);
                Price         = (decimal)(rec.price ?? DefaultPricePerKg);
                Date          = rec.receipt_date != null ? (DateTime)rec.receipt_date : DateTime.Today;
                TimeString    = rec.receipt_time != null ? ((TimeSpan)rec.receipt_time).ToString(@"hh\:mm") : DateTime.Now.ToString("HH:mm");
                ReceiptNumber = (string?)(rec.receipt_number) ?? "";
                Notes         = (string?)(rec.notes) ?? "";
                EditMode      = "true";
            }
            catch (Exception ex) { Message = $"Error loading receipt: {ex.Message}"; IsSuccess = false; }
            return Page();
        }

        // -- POST: Update --------------------------------------------------------
        public IActionResult OnPostUpdate()
        {
            if (!IsAuthorized()) return RedirectToPage("/Login");
            if (!ModelState.IsValid) { LoadData(); LoadDefaults(); EditMode = "true"; return Page(); }
            if (EditId <= 0) { Message = "Invalid receipt ID."; IsSuccess = false; LoadData(); LoadDefaults(); return Page(); }

            try
            {
                TimeSpan.TryParse(TimeString, out var receiptTime);
                using var conn = new MySqlConnection(_connectionString);
                var companyName = conn.QueryFirstOrDefault<string>("SELECT company_name FROM private_cleaning_companies WHERE id=@Id", new { Id = CompanyId }) ?? "";
                var weredaName  = conn.QueryFirstOrDefault<string>("SELECT name FROM weredas WHERE id=@Id", new { Id = WeredaId }) ?? "";
                var plateNumber = conn.QueryFirstOrDefault<string>("SELECT plate_number FROM vehicles WHERE id=@Id", new { Id = VehicleId }) ?? "";
                var driverName  = conn.QueryFirstOrDefault<string>("SELECT name FROM users WHERE id=@Id", new { Id = DriverId }) ?? "";
                if (string.IsNullOrWhiteSpace(driverName))
                    driverName = conn.QueryFirstOrDefault<string>("SELECT full_name FROM drivers WHERE id=@Id", new { Id = DriverId }) ?? "";

                var rows = conn.Execute(@"
                    UPDATE private_company_receipts
                    SET company_id = @cid, company_name = @cn,
                        wereda_id = @wid, wereda_name = @wn,
                        vehicle_id = @vid, plate_number = @pl,
                        driver_id = @did, driver_name = @dn,
                        receipt_time = @rt, receipt_date = @dt,
                        kilogram = @kg, price = @pr, total_amount = @tot,
                        notes = @notes, receipt_number = COALESCE(NULLIF(TRIM(@rnum), ''), receipt_number),
                        status = CASE WHEN status = 'Billed' THEN 'Approved' ELSE status END
                    WHERE id = @Id",
                    new {
                        Id = EditId,
                        cid = CompanyId, cn = companyName,
                        wid = WeredaId, wn = weredaName,
                        vid = VehicleId, pl = plateNumber,
                        did = DriverId, dn = driverName,
                        rt = receiptTime, dt = Date,
                        kg = Kilogram, pr = Price, tot = Kilogram * Price,
                        notes = Notes ?? "", rnum = ReceiptNumber ?? ""
                    });

                Message = rows > 0 ? "Receipt updated successfully!" : "Receipt not found.";
                IsSuccess = rows > 0;
                EditId = 0; EditMode = null;
                CompanyId = WeredaId = VehicleId = DriverId = 0;
                TimeString = ""; Kilogram = 0; Price = 0; Notes = "";
            }
            catch (Exception ex) { Message = $"Error updating receipt: {ex.Message}"; IsSuccess = false; }
            LoadData(); LoadDefaults(); return Page();
        }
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
                TempData["PaymentMessage"] = $"Private company receipt #{id} billed and sent to Financial → Mahberat Payment.";
                return RedirectToPage("/Dashboard/Staff/MahberatPayment");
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

        // -- POST: Mark as Closed (Paid → Closed) ---------------------------------
        public IActionResult OnPostMarkClosed(int id)
        {
            if (!IsAuthorized()) return RedirectToPage("/Login");
            try
            {
                using var conn = new MySqlConnection(_connectionString);
                var current = conn.QueryFirstOrDefault<string>(
                    "SELECT status FROM private_company_receipts WHERE id=@Id", new { Id = id });
                if (current != "Paid" && current != "Approved")
                {
                    Message = $"Receipt must be Paid before closing. Current status: '{current}'.";
                    IsSuccess = false;
                    LoadData(); LoadDefaults(); return Page();
                }
                conn.Execute("UPDATE private_company_receipts SET status='Closed' WHERE id=@Id", new { Id = id });
                Message = "Receipt marked as Closed."; IsSuccess = true;
            }
            catch (Exception ex) { Message = $"Error: {ex.Message}"; IsSuccess = false; }
            LoadData(); LoadDefaults(); return Page();
        }

        public IActionResult OnPostCloseSelected(string ids)
        {
            if (!IsAuthorized()) return RedirectToPage("/Login");
            var idList = (ids ?? "").Split(',').Select(s => s.Trim()).Where(s => int.TryParse(s, out _)).Select(int.Parse).ToList();
            if (!idList.Any()) { Message = "No receipts selected."; IsSuccess = false; LoadData(); LoadDefaults(); return Page(); }
            using var conn = new MySqlConnection(_connectionString);
            int updated = conn.Execute(
                "UPDATE private_company_receipts SET status='Closed' WHERE id IN @Ids AND status IN ('Paid')",
                new { Ids = idList });
            Message = updated > 0 ? $"{updated} receipt(s) closed successfully." : "No Paid receipts selected to close.";
            IsSuccess = updated > 0;
            LoadData(); LoadDefaults(); return Page();
        }

        public IActionResult OnPostSaveFees([FromForm] decimal penaltyFeePct, [FromForm] decimal serviceFeePct, [FromForm] decimal penaltyEtb)
        {
            if (!IsAuthorized()) return new JsonResult(new { success = false, message = "Unauthorized" });
            using var conn = new MySqlConnection(_connectionString);
            var inv = System.Globalization.CultureInfo.InvariantCulture;
            conn.Execute(@"
                INSERT INTO system_settings (setting_key, setting_value) VALUES ('Private_PenaltyFeePct', @V1) ON DUPLICATE KEY UPDATE setting_value = @V1;
                INSERT INTO system_settings (setting_key, setting_value) VALUES ('Private_ServiceFeePct', @V2) ON DUPLICATE KEY UPDATE setting_value = @V2;
                INSERT INTO system_settings (setting_key, setting_value) VALUES ('Private_PenaltyEtb', @V3) ON DUPLICATE KEY UPDATE setting_value = @V3;",
                new { V1 = penaltyFeePct.ToString(inv), V2 = serviceFeePct.ToString(inv), V3 = penaltyEtb.ToString(inv) });
            return new JsonResult(new { success = true });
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
                if (updated > 0)
                {
                    TempData["PaymentMessage"] = $"{updated} private company receipt(s) billed and sent to Financial → Mahberat Payment.";
                    return RedirectToPage("/Dashboard/Staff/MahberatPayment");
                }
                Message   = "No Approved receipts to bill.";
                IsSuccess = false;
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

                var pf = conn.QueryFirstOrDefault<string>("SELECT setting_value FROM system_settings WHERE setting_key = 'Private_PenaltyFeePct'");
                if (decimal.TryParse(pf, System.Globalization.NumberStyles.Any, System.Globalization.CultureInfo.InvariantCulture, out var pfVal)) SavedPenaltyFeePct = pfVal;
                var sf = conn.QueryFirstOrDefault<string>("SELECT setting_value FROM system_settings WHERE setting_key = 'Private_ServiceFeePct'");
                if (decimal.TryParse(sf, System.Globalization.NumberStyles.Any, System.Globalization.CultureInfo.InvariantCulture, out var sfVal)) SavedServiceFeePct = sfVal;
                var pe = conn.QueryFirstOrDefault<string>("SELECT setting_value FROM system_settings WHERE setting_key = 'Private_PenaltyEtb'");
                if (decimal.TryParse(pe, System.Globalization.NumberStyles.Any, System.Globalization.CultureInfo.InvariantCulture, out var peVal)) SavedPenaltyEtb = peVal;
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
