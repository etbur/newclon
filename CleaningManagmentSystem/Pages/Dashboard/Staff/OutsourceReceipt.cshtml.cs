using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using MySqlConnector;
using Dapper;
using CleaningManagmentSystem.Models;
using System.ComponentModel.DataAnnotations;
using DriverModel = CleaningManagmentSystem.Models.Driver;

namespace CleaningManagmentSystem.Pages.Dashboard.Staff
{
    [IgnoreAntiforgeryToken]
    public class OutsourceReceiptModel : PageModel
    {
        private readonly string _connectionString;

        [BindProperty]
        public int WeredaId { get; set; }

        [BindProperty]
        public int CompanyId { get; set; }

        [BindProperty]
        public int VehicleId { get; set; }

        [BindProperty]
        public int DriverId { get; set; }

        [BindProperty]
        [Required(ErrorMessage = "Time is required")]
        public string TimeString { get; set; } = "";

        [BindProperty]
        [Required(ErrorMessage = "Date is required")]
        public DateTime Date { get; set; }

        [BindProperty]
        [Required(ErrorMessage = "Kilogram is required")]
        [Range(0.01, double.MaxValue, ErrorMessage = "Kilogram must be greater than 0")]
        public decimal Kilogram { get; set; }

        [BindProperty]
        public decimal Price { get; set; } = 0;

        [BindProperty]
        public string ReceiptNumber { get; set; } = "";

        [BindProperty]
        public IFormFile? ImageFile { get; set; }

        [BindProperty]
        public string? ExistingImageUrl { get; set; }

        // Edit properties
        [BindProperty(SupportsGet = true)]
        public int EditId { get; set; }

        [BindProperty(SupportsGet = true)]
        public string? EditMode { get; set; }

        // Filter properties
        [BindProperty(SupportsGet = true)]
        public int? FilterWeredaId { get; set; }

        [BindProperty(SupportsGet = true)]
        public int? FilterCompanyId { get; set; }

        [BindProperty(SupportsGet = true)]
        public string? FilterPlate { get; set; }

        [BindProperty(SupportsGet = true)]
        public int? FilterDriverId { get; set; }

        [BindProperty(SupportsGet = true)]
        public DateTime? FilterStartDate { get; set; }

        [BindProperty(SupportsGet = true)]
        public DateTime? FilterEndDate { get; set; }

        public List<Wereda> Weredas { get; set; } = new();
        public List<dynamic> SubCities { get; set; } = new();
        public List<CleaningManagmentSystem.Models.OutsourceCompany> Companies { get; set; } = new();
        public List<Vehicle> Vehicles { get; set; } = new();
        public List<DriverModel> Drivers { get; set; } = new();
        public List<dynamic> RecentReceipts { get; set; } = new();

        // -- Grouped-by-driver summary ------------------------------------------
        public class DriverReceiptGroup
        {
            public string        DriverName     { get; set; } = "";
            public string        PlateNumber    { get; set; } = "";
            public int           TotalCount     { get; set; }
            public int           ApprovedCount  { get; set; }   // Approved -- ready to bill
            public int           BilledCount    { get; set; }   // Billed   -- ready to pay
            public int           PaidCount      { get; set; }   // Paid/Closed -- done
            public decimal       TotalKg        { get; set; }
            public decimal       TotalAmount    { get; set; }
            public decimal       ApprovedAmount { get; set; }
            public decimal       BilledAmount   { get; set; }
            public decimal       PaidAmount     { get; set; }
            // kept for backwards compat
            public int           UnbilledCount  => ApprovedCount;
            public decimal       UnbilledAmount => ApprovedAmount;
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
                    var paid     = all.Where(r =>
                        (string?)r.status is "Paid" or "Closed").ToList();

                    decimal amt(List<dynamic> lst) => lst.Sum(r => (decimal)(r.total_price ?? 0m));

                    return new DriverReceiptGroup
                    {
                        DriverName     = g.Key,
                        PlateNumber    = (string?)g.First().plate_number ?? "",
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

        public string Message { get; set; } = "";
        public bool IsSuccess { get; set; }

        // -- From transport approval redirect ------------------------------------------
        [BindProperty(SupportsGet = true)] public string?  FromApproval       { get; set; }
        [BindProperty(SupportsGet = true)] public int?     ApprovedRequestId  { get; set; }
        [BindProperty(SupportsGet = true)] public int?     ApprovedReceiptId  { get; set; }
        [BindProperty(SupportsGet = true)] public decimal? ApprovedCost       { get; set; }
        public dynamic?  PrefilledRequest  { get; set; }
        public decimal   DefaultPricePerKg { get; set; } = 1.4m;
        public decimal   SavedPenaltyFeePct { get; set; } = 0m;
        public decimal   SavedServiceFeePct { get; set; } = 2m;
        public decimal   SavedPenaltyEtb    { get; set; } = 0m;

        public OutsourceReceiptModel(IConfiguration configuration)
        {
            _connectionString = configuration.GetConnectionString("DefaultConnection") ?? "";
        }

        // -- GET ------------------------------------------------------------------
        public IActionResult OnGet()
        {
            var userName = HttpContext.Session.GetString("UserName");
            var userRole = HttpContext.Session.GetString("UserRole");

            if (string.IsNullOrEmpty(userName) || !RoleHelper.IsStaffRole(userRole))
                return RedirectToPage("/Login");

            if (EditId > 0) return OnGetEdit();

            LoadData();

            // Pre-fill from transport approval redirect
            if (FromApproval == "true" && ApprovedRequestId.HasValue && ApprovedRequestId > 0)
            {
                try
                {
                    using var conn = new MySqlConnection(_connectionString);
                    PrefilledRequest = conn.QueryFirstOrDefault<dynamic>(@"
                        SELECT tr.id, tr.request_number, tr.mahberat_user_name, tr.mahberat_name,
                               tr.driver_name, tr.vehicle_plate, tr.vehicle_category,
                               tr.pickup_location, tr.destination, tr.actual_kilogram,
                               tr.transport_cost, tr.requested_date, tr.receipt_photo_url,
                               COALESCE(tr.receipt_wereda_id, m.wereda_id, 0) AS wereda_id,
                               COALESCE(v.id, 0)                     AS vehicle_id,
                               COALESCE(u.id, 0)                     AS driver_user_id,
                               COALESCE(oc.id, 0)                    AS company_id,
                               COALESCE(oc.company_name, '')         AS company_name
                        FROM transport_requests tr
                        LEFT JOIN vehicles v ON v.plate_number = tr.vehicle_plate AND v.status = 'Assigned'
                        LEFT JOIN users u ON u.id = tr.driver_user_id
                        LEFT JOIN users mu ON mu.id = tr.mahberat_user_id
                        LEFT JOIN mahberats m ON m.id = mu.mahberat_id
                        LEFT JOIN outsource_companies oc ON oc.id = u.outsource_company_id
                        WHERE tr.id = @Id",
                        new { Id = ApprovedRequestId.Value });

                    if (PrefilledRequest != null)
                    {
                        Kilogram   = (decimal)(PrefilledRequest.actual_kilogram ?? 0m);
                        Price      = (ApprovedCost.HasValue && ApprovedCost.Value > 0)
                                        ? (Kilogram > 0 ? Math.Round(ApprovedCost.Value / Kilogram, 4) : ApprovedCost.Value)
                                        : 1.7m;
                        Date       = PrefilledRequest.requested_date != null
                                        ? (DateTime)PrefilledRequest.requested_date : DateTime.Today;
                        TimeString = DateTime.Now.ToString("HH:mm");

                        int wId = 0, vId = 0, dId = 0, cId = 0;
                        try { wId = Convert.ToInt32(PrefilledRequest.wereda_id);      } catch { }
                        try { vId = Convert.ToInt32(PrefilledRequest.vehicle_id);     } catch { }
                        try { dId = Convert.ToInt32(PrefilledRequest.driver_user_id); } catch { }
                        try { cId = Convert.ToInt32(PrefilledRequest.company_id);     } catch { }
                        if (wId > 0) WeredaId  = wId;
                        if (vId > 0) VehicleId = vId;
                        if (dId > 0) DriverId  = dId;
                        if (cId > 0) CompanyId = cId;

                        var rawTrImg = (Convert.ToString(PrefilledRequest.receipt_photo_url) ?? "").Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).FirstOrDefault() ?? "";
                        var trUpIdx = rawTrImg.IndexOf("/uploads/", StringComparison.OrdinalIgnoreCase);
                        if (trUpIdx >= 0) rawTrImg = rawTrImg.Substring(trUpIdx);
                        if (!string.IsNullOrWhiteSpace(rawTrImg)) ExistingImageUrl = rawTrImg;

                        Message   = $"Transport request {PrefilledRequest.request_number} ready — complete registration to approve.";
                        IsSuccess = true;
                    }
                }
                catch (Exception ex)
                {
                    Console.WriteLine($"[OutsourceReceipt] Prefill error: {ex.Message}");
                }
            }

            // Pre-fill from plain outsource receipt approval (from Approvals page)
            if (FromApproval == "true" && ApprovedReceiptId.HasValue && ApprovedReceiptId > 0)
            {
                try
                {
                    using var conn2 = new MySqlConnection(_connectionString);
                    var rec = conn2.QueryFirstOrDefault<dynamic>(@"
                        SELECT or2.id, or2.wereda_id, or2.wereda_name,
                               or2.company_id, or2.company_name,
                               or2.vehicle_id, or2.plate_number,
                               or2.driver_id, or2.driver_name,
                               or2.kilogram, or2.price,
                               or2.receipt_date, or2.receipt_number,
                               or2.image_url
                        FROM outsource_receipts or2
                        WHERE or2.id = @Id",
                        new { Id = ApprovedReceiptId.Value });

                    if (rec != null)
                    {
                        int wId = 0, vId = 0, dId = 0, cId = 0;
                        try { wId = Convert.ToInt32(rec.wereda_id);  } catch { }
                        try { vId = Convert.ToInt32(rec.vehicle_id); } catch { }
                        try { dId = Convert.ToInt32(rec.driver_id);  } catch { }
                        try { cId = Convert.ToInt32(rec.company_id); } catch { }
                        if (wId > 0) WeredaId  = wId;
                        if (vId > 0) VehicleId = vId;
                        if (dId > 0) DriverId  = dId;
                        if (cId > 0) CompanyId = cId;

                        Kilogram   = (decimal)(rec.kilogram ?? 0m);
                        decimal recPrice = 0m;
                        try { recPrice = (decimal)(rec.price ?? 0m); } catch { }
                        Price      = (ApprovedCost.HasValue && ApprovedCost.Value > 0) ? ApprovedCost.Value : (recPrice > 0 ? recPrice : 1.7m);
                        Date       = rec.receipt_date != null
                                        ? (DateTime)rec.receipt_date : DateTime.Today;
                        TimeString = DateTime.Now.ToString("HH:mm");
                        if (!string.IsNullOrEmpty((string?)rec.receipt_number))
                            ReceiptNumber = (string)rec.receipt_number;

                        var rawOsImg = (Convert.ToString(rec.image_url) ?? "").Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).FirstOrDefault() ?? "";
                        var osUpIdx = rawOsImg.IndexOf("/uploads/", StringComparison.OrdinalIgnoreCase);
                        if (osUpIdx >= 0) rawOsImg = rawOsImg.Substring(osUpIdx);
                        if (!string.IsNullOrWhiteSpace(rawOsImg)) ExistingImageUrl = rawOsImg;

                        PrefilledRequest = rec;
                        Message   = $"Receipt #{ApprovedReceiptId} approved — confirm details and click Register to bill.";
                        IsSuccess = true;
                    }
                }
                catch (Exception ex)
                {
                    Console.WriteLine($"[OutsourceReceipt] Receipt prefill error: {ex.Message}");
                }
            }

            return Page();
        }

        // -- POST: Register new receipt -------------------------------------------
        public async Task<IActionResult> OnPostAsync()
        {
            var userName = HttpContext.Session.GetString("UserName");
            var userRole = HttpContext.Session.GetString("UserRole");

            if (string.IsNullOrEmpty(userName) || !RoleHelper.IsStaffRole(userRole))
                return RedirectToPage("/Login");

            if (!ModelState.IsValid)
            {
                var errs = ModelState.Values.SelectMany(v => v.Errors).Select(e => e.ErrorMessage).Where(m => !string.IsNullOrWhiteSpace(m));
                Message = "Please check required fields: " + string.Join("; ", errs);
                IsSuccess = false;
                LoadData();
                return Page();
            }

            try
            {
                TimeSpan receiptTime = TimeSpan.Zero;
                if (!string.IsNullOrEmpty(TimeString))
                    TimeSpan.TryParse(TimeString, out receiptTime);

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

                var weredaName  = GetWeredaName(WeredaId);
                var companyName = GetCompanyName(CompanyId);
                var plateNumber = GetPlateNumber(VehicleId);
                var driverName  = GetDriverName(DriverId);

                using var connection = new MySqlConnection(_connectionString);

                var pf = connection.QueryFirstOrDefault<string>("SELECT setting_value FROM system_settings WHERE setting_key = 'Outsource_PenaltyFeePct'");
                if (decimal.TryParse(pf, System.Globalization.NumberStyles.Any, System.Globalization.CultureInfo.InvariantCulture, out var pfVal)) SavedPenaltyFeePct = pfVal;
                var sf = connection.QueryFirstOrDefault<string>("SELECT setting_value FROM system_settings WHERE setting_key = 'Outsource_ServiceFeePct'");
                if (decimal.TryParse(sf, System.Globalization.NumberStyles.Any, System.Globalization.CultureInfo.InvariantCulture, out var sfVal)) SavedServiceFeePct = sfVal;
                var pe = connection.QueryFirstOrDefault<string>("SELECT setting_value FROM system_settings WHERE setting_key = 'Outsource_PenaltyEtb'");
                if (decimal.TryParse(pe, System.Globalization.NumberStyles.Any, System.Globalization.CultureInfo.InvariantCulture, out var peVal)) SavedPenaltyEtb = peVal;

                int targetOutsourceId = 0;
                if (FromApproval == "true" && ApprovedReceiptId.HasValue && ApprovedReceiptId > 0)
                    targetOutsourceId = ApprovedReceiptId.Value;
                else if (FromApproval == "true" && ApprovedRequestId.HasValue && ApprovedRequestId > 0)
                    targetOutsourceId = connection.QueryFirstOrDefault<int?>(
                        "SELECT id FROM outsource_receipts WHERE transport_request_id = @TrId LIMIT 1",
                        new { TrId = ApprovedRequestId.Value }) ?? 0;

                string finalRecNum = string.IsNullOrWhiteSpace(ReceiptNumber)
                    ? $"RCP-{DateTime.Now:yyyy}-{DateTime.Now:MMdd}-{new Random().Next(1000,9999)}"
                    : ReceiptNumber.Trim();
                decimal totalAmt = Math.Round(Kilogram * Price, 2);

                if (targetOutsourceId > 0)
                {
                    connection.Execute(
                        @"UPDATE outsource_receipts
                          SET wereda_id = @WeredaId, wereda_name = @WeredaName,
                              company_id = @CompanyId, company_name = @CompanyName,
                              vehicle_id = @VehicleId, plate_number = @PlateNumber,
                              driver_id = @DriverId, driver_name = @DriverName,
                              receipt_time = @ReceiptTime, receipt_date = @Date,
                              kilogram = @Kilogram, price = @Price, total_price = @TotalPrice,
                              registered_by = @RegisteredBy, status = 'Approved',
                              receipt_number = COALESCE(NULLIF(TRIM(receipt_number), ''), @ReceiptNum),
                              approved_by = COALESCE(NULLIF(approved_by, ''), @RegisteredBy),
                              approved_at = COALESCE(approved_at, NOW()),
                              image_url = COALESCE(@ImageUrl, image_url),
                              updated_at = NOW()
                          WHERE id = @Id",
                        new
                        {
                            Id = targetOutsourceId,
                            WeredaId,
                            WeredaName = weredaName,
                            CompanyId,
                            CompanyName = companyName,
                            VehicleId,
                            PlateNumber = plateNumber,
                            DriverId,
                            DriverName = driverName,
                            ReceiptTime = receiptTime,
                            Date,
                            Kilogram,
                            Price,
                            TotalPrice = totalAmt,
                            RegisteredBy = userName,
                            ReceiptNum = finalRecNum,
                            ImageUrl = imageUrl
                        });

                    var linkedTrId = connection.QueryFirstOrDefault<int?>(
                        "SELECT transport_request_id FROM outsource_receipts WHERE id = @Id",
                        new { Id = targetOutsourceId });
                    if (linkedTrId.HasValue && linkedTrId.Value > 0 && (!ApprovedRequestId.HasValue || ApprovedRequestId <= 0))
                        ApprovedRequestId = linkedTrId.Value;

                    Message = $"Outsource receipt #{targetOutsourceId} approved & billed cleanly.";
                    IsSuccess = true;
                }
                else
                {
                    connection.Execute(
                        @"INSERT INTO outsource_receipts
                            (wereda_id, wereda_name, company_id, company_name,
                             vehicle_id, plate_number, driver_id, driver_name,
                             receipt_time, receipt_date, kilogram, price, total_price,
                             registered_by, status, registered_at, receipt_number,
                             mahberat_approved, image_url)
                          VALUES
                            (@WeredaId, @WeredaName, @CompanyId, @CompanyName,
                             @VehicleId, @PlateNumber, @DriverId, @DriverName,
                             @ReceiptTime, @Date, @Kilogram, @Price, @TotalPrice,
                             @RegisteredBy, 'Registered', NOW(), @ReceiptNum, 1, @ImageUrl)",
                        new
                        {
                            WeredaId,
                            WeredaName  = weredaName,
                            CompanyId,
                            CompanyName = companyName,
                            VehicleId,
                            PlateNumber = plateNumber,
                            DriverId,
                            DriverName  = driverName,
                            ReceiptTime = receiptTime,
                            Date,
                            Kilogram,
                            Price,
                            TotalPrice  = totalAmt,
                            RegisteredBy = userName,
                            ReceiptNum   = finalRecNum,
                            ImageUrl = imageUrl
                        });

                    Message   = "Receipt submitted — awaiting Staff approval.";
                    IsSuccess = true;
                }

                // Finalize transport_request if coming from approval
                if (FromApproval == "true" && ApprovedRequestId.HasValue && ApprovedRequestId > 0)
                {
                    try
                    {
                        using var conn2 = new MySqlConnection(_connectionString);
                        var txn       = $"TXN-{DateTime.Now:yyyyMMddHHmmss}";
                        conn2.Execute(@"
                            UPDATE transport_requests
                            SET status='StaffApproved',
                                staff_action_at=NOW(),
                                transaction_number=COALESCE(NULLIF(transaction_number,''), @Txn),
                                staff_name=@StaffName
                            WHERE id=@Id",
                            new { Txn = txn, StaffName = userName, Id = ApprovedRequestId.Value });
                        Message = $"Outsource receipt registered (KG only). Pricing & payment handled at Agency level.";
                    }
                    catch (Exception ex2)
                    {
                        Console.WriteLine($"[OutsourceReceipt] Finalize transport error: {ex2.Message}");
                    }
                }

                WeredaId = CompanyId = VehicleId = DriverId = 0;
                TimeString = ""; Date = default; Kilogram = 0; Price = 0;
                EditId = 0; EditMode = null;

                if (FromApproval == "true")
                {
                    return RedirectToPage("/Dashboard/Staff/Approvals", new { tab = "history" });
                }
            }
            catch (Exception ex)
            {
                Message   = $"Error registering receipt: {ex.Message}";
                IsSuccess = false;
            }

            LoadData();
            return Page();
        }

        // -- POST: Mark as Billed (Approved → Billed) -----------------------------
        public IActionResult OnPostMarkBilled(int id)
        {
            if (!IsAuthorized()) return RedirectToPage("/Login");
            try
            {
                using var conn = new MySqlConnection(_connectionString);
                var current = conn.QueryFirstOrDefault<string>(
                    "SELECT status FROM outsource_receipts WHERE id=@Id", new { Id = id });
                if (current != "Approved")
                {
                    Message   = $"Receipt cannot be billed — current status is '{current}'. Must be Approved first.";
                    IsSuccess = false;
                    LoadData(); return Page();
                }
                conn.Execute("UPDATE outsource_receipts SET status='Billed' WHERE id=@Id", new { Id = id });
                TempData["PaymentMessage"] = $"Outsource receipt #{id} billed and sent to Financial → Outsource Payment.";
                return RedirectToPage("/Dashboard/Staff/OutsourcePayment");
            }
            catch (Exception ex) { Message = $"Error: {ex.Message}"; IsSuccess = false; }
            LoadData(); return Page();
        }

        // -- POST: Mark as Paid (Billed → Paid, also accepts Approved) -----------
        public IActionResult OnPostMarkPaid(int id)
        {
            if (!IsAuthorized()) return RedirectToPage("/Login");
            try
            {
                using var conn = new MySqlConnection(_connectionString);
                var current = conn.QueryFirstOrDefault<string>(
                    "SELECT status FROM outsource_receipts WHERE id=@Id", new { Id = id });
                if (current != "Billed" && current != "Approved")
                {
                    Message   = current == "Pending"
                        ? "This receipt is pending Staff approval — it cannot be paid yet."
                        : $"Receipt must be Approved or Billed before paying. Current status: '{current}'.";
                    IsSuccess = false;
                    LoadData(); return Page();
                }
                conn.Execute("UPDATE outsource_receipts SET status='Paid' WHERE id=@Id", new { Id = id });
                Message = "Receipt marked as Paid."; IsSuccess = true;
            }
            catch (Exception ex) { Message = $"Error: {ex.Message}"; IsSuccess = false; }
            LoadData(); return Page();
        }

        // -- POST: Mark as Closed (Paid → Closed) ---------------------------------
        public IActionResult OnPostMarkClosed(int id)
        {
            if (!IsAuthorized()) return RedirectToPage("/Login");
            try
            {
                using var conn = new MySqlConnection(_connectionString);
                var current = conn.QueryFirstOrDefault<string>(
                    "SELECT status FROM outsource_receipts WHERE id=@Id", new { Id = id });
                if (current != "Paid" && current != "Approved")
                {
                    Message = $"Receipt must be Paid before closing. Current status: '{current}'.";
                    IsSuccess = false;
                    LoadData(); return Page();
                }
                conn.Execute("UPDATE outsource_receipts SET status='Closed', updated_at=NOW() WHERE id=@Id", new { Id = id });
                Message = "Receipt marked as Closed."; IsSuccess = true;
            }
            catch (Exception ex) { Message = $"Error: {ex.Message}"; IsSuccess = false; }
            LoadData(); return Page();
        }

        public IActionResult OnPostCloseSelected(string ids)
        {
            if (!IsAuthorized()) return RedirectToPage("/Login");
            var idList = (ids ?? "").Split(',').Select(s => s.Trim()).Where(s => int.TryParse(s, out _)).Select(int.Parse).ToList();
            if (!idList.Any()) { Message = "No receipts selected."; IsSuccess = false; LoadData(); return Page(); }
            using var conn = new MySqlConnection(_connectionString);
            int updated = conn.Execute(
                "UPDATE outsource_receipts SET status='Closed', updated_at=NOW() WHERE id IN @Ids AND status IN ('Paid')",
                new { Ids = idList });
            Message = updated > 0 ? $"{updated} receipt(s) closed successfully." : "No Paid receipts selected to close.";
            IsSuccess = updated > 0;
            LoadData(); return Page();
        }

        public IActionResult OnPostSaveFees([FromForm] decimal penaltyFeePct, [FromForm] decimal serviceFeePct, [FromForm] decimal penaltyEtb)
        {
            if (!IsAuthorized()) return new JsonResult(new { success = false, message = "Unauthorized" });
            using var conn = new MySqlConnection(_connectionString);
            var inv = System.Globalization.CultureInfo.InvariantCulture;
            conn.Execute(@"
                INSERT INTO system_settings (setting_key, setting_value) VALUES ('Outsource_PenaltyFeePct', @V1) ON DUPLICATE KEY UPDATE setting_value = @V1;
                INSERT INTO system_settings (setting_key, setting_value) VALUES ('Outsource_ServiceFeePct', @V2) ON DUPLICATE KEY UPDATE setting_value = @V2;
                INSERT INTO system_settings (setting_key, setting_value) VALUES ('Outsource_PenaltyEtb', @V3) ON DUPLICATE KEY UPDATE setting_value = @V3;",
                new { V1 = penaltyFeePct.ToString(inv), V2 = serviceFeePct.ToString(inv), V3 = penaltyEtb.ToString(inv) });
            return new JsonResult(new { success = true });
        }

        // -- POST: Bill All Approved for a driver (bulk Approved → Billed) -------
        public IActionResult OnPostBillAll(string ids)
        {
            if (!IsAuthorized()) return RedirectToPage("/Login");
            try
            {
                if (string.IsNullOrWhiteSpace(ids))
                {
                    Message = "No receipts selected."; IsSuccess = false;
                    LoadData(); return Page();
                }
                var idList = ids.Split(',')
                    .Select(s => s.Trim())
                    .Where(s => int.TryParse(s, out _))
                    .Select(int.Parse)
                    .ToList();
                if (!idList.Any())
                {
                    Message = "No valid receipt IDs provided."; IsSuccess = false;
                    LoadData(); return Page();
                }
                using var conn = new MySqlConnection(_connectionString);
                int updated = 0;
                foreach (var id in idList)
                    updated += conn.Execute(
                        "UPDATE outsource_receipts SET status='Billed' WHERE id=@Id AND status='Approved'",
                        new { Id = id });
                if (updated > 0)
                {
                    TempData["PaymentMessage"] = $"{updated} outsource receipt(s) billed and sent to Financial → Outsource Payment.";
                    return RedirectToPage("/Dashboard/Staff/OutsourcePayment");
                }
                Message   = "No Approved receipts found to bill (they may already be billed).";
                IsSuccess = false;
            }
            catch (Exception ex) { Message = $"Error: {ex.Message}"; IsSuccess = false; }
            LoadData(); return Page();
        }

        // -- POST: Pay All Billed for a driver (bulk Billed → Paid) -------------
        public IActionResult OnPostPayAll(string ids)
        {
            if (!IsAuthorized()) return RedirectToPage("/Login");
            try
            {
                if (string.IsNullOrWhiteSpace(ids))
                {
                    Message = "No receipts selected."; IsSuccess = false;
                    LoadData(); return Page();
                }
                var idList = ids.Split(',')
                    .Select(s => s.Trim())
                    .Where(s => int.TryParse(s, out _))
                    .Select(int.Parse)
                    .ToList();
                if (!idList.Any())
                {
                    Message = "No valid receipt IDs provided."; IsSuccess = false;
                    LoadData(); return Page();
                }
                using var conn = new MySqlConnection(_connectionString);
                int updated = 0;
                foreach (var id in idList)
                    updated += conn.Execute(
                        "UPDATE outsource_receipts SET status='Paid' WHERE id=@Id AND status IN ('Approved','Billed')",
                        new { Id = id });
                Message   = updated > 0
                    ? $"{updated} receipt(s) marked as Paid."
                    : "No payable receipts found (they may already be paid).";
                IsSuccess = updated > 0;
            }
            catch (Exception ex) { Message = $"Error: {ex.Message}"; IsSuccess = false; }
            LoadData(); return Page();
        }

        // -- POST: Edit (GET via handler) ----------------------------------------
        public IActionResult OnGetEdit()
        {
            var userName = HttpContext.Session.GetString("UserName");
            var userRole = HttpContext.Session.GetString("UserRole");
            if (string.IsNullOrEmpty(userName) || !RoleHelper.IsStaffRole(userRole))
                return RedirectToPage("/Login");
            if (EditId <= 0) return RedirectToPage("/Dashboard/Staff/OutsourceReceipt");

            try
            {
                using var connection = new MySqlConnection(_connectionString);

                var pf = connection.QueryFirstOrDefault<string>("SELECT setting_value FROM system_settings WHERE setting_key = 'Outsource_PenaltyFeePct'");
                if (decimal.TryParse(pf, System.Globalization.NumberStyles.Any, System.Globalization.CultureInfo.InvariantCulture, out var pfVal)) SavedPenaltyFeePct = pfVal;
                var sf = connection.QueryFirstOrDefault<string>("SELECT setting_value FROM system_settings WHERE setting_key = 'Outsource_ServiceFeePct'");
                if (decimal.TryParse(sf, System.Globalization.NumberStyles.Any, System.Globalization.CultureInfo.InvariantCulture, out var sfVal)) SavedServiceFeePct = sfVal;
                var pe = connection.QueryFirstOrDefault<string>("SELECT setting_value FROM system_settings WHERE setting_key = 'Outsource_PenaltyEtb'");
                if (decimal.TryParse(pe, System.Globalization.NumberStyles.Any, System.Globalization.CultureInfo.InvariantCulture, out var peVal)) SavedPenaltyEtb = peVal;
                var receipt = connection.QueryFirstOrDefault(@"
                    SELECT id, wereda_id, company_id, vehicle_id, driver_id,
                           receipt_time, receipt_date, kilogram, price, receipt_number
                    FROM outsource_receipts WHERE id = @Id",
                    new { Id = EditId });

                if (receipt == null)
                {
                    Message = "Receipt not found!"; IsSuccess = false;
                    LoadData(); return Page();
                }

                EditId     = Convert.ToInt32(receipt.id);
                WeredaId   = receipt.wereda_id  != null ? Convert.ToInt32(receipt.wereda_id)  : 0;
                CompanyId  = receipt.company_id != null ? Convert.ToInt32(receipt.company_id) : 0;
                VehicleId  = receipt.vehicle_id != null ? Convert.ToInt32(receipt.vehicle_id) : 0;
                DriverId   = receipt.driver_id  != null ? Convert.ToInt32(receipt.driver_id)  : 0;
                TimeString = receipt.receipt_time is TimeSpan ots ? ots.ToString(@"hh\:mm") : (Convert.ToString(receipt.receipt_time) ?? DateTime.Now.ToString("HH:mm"));
                if (TimeString.Length > 5) TimeString = TimeString.Substring(0, 5);
                Date       = receipt.receipt_date != null ? Convert.ToDateTime(receipt.receipt_date) : DateTime.Today;
                Kilogram   = receipt.kilogram != null ? Convert.ToDecimal(receipt.kilogram) : 0m;
                Price      = receipt.price    != null ? Convert.ToDecimal(receipt.price)    : 0m;
                ReceiptNumber = Convert.ToString(receipt.receipt_number) ?? "";
                EditMode   = "true";
            }
            catch (Exception ex) { Message = $"Error loading receipt for edit: {ex.Message}"; IsSuccess = false; }

            LoadData(); return Page();
        }

        // -- POST: Update ---------------------------------------------------------
        public IActionResult OnPostUpdate()
        {
            var userName = HttpContext.Session.GetString("UserName");
            var userRole = HttpContext.Session.GetString("UserRole");
            if (string.IsNullOrEmpty(userName) || !RoleHelper.IsStaffRole(userRole))
                return RedirectToPage("/Login");
            if (!ModelState.IsValid) { LoadData(); EditMode = "true"; return Page(); }
            if (EditId <= 0)
            {
                Message = "Invalid receipt ID for update!"; IsSuccess = false;
                LoadData(); return Page();
            }

            try
            {
                TimeSpan receiptTime = TimeSpan.Zero;
                if (!string.IsNullOrEmpty(TimeString))
                    TimeSpan.TryParse(TimeString, out receiptTime);

                using var connection = new MySqlConnection(_connectionString);

                var pf = connection.QueryFirstOrDefault<string>("SELECT setting_value FROM system_settings WHERE setting_key = 'Outsource_PenaltyFeePct'");
                if (decimal.TryParse(pf, System.Globalization.NumberStyles.Any, System.Globalization.CultureInfo.InvariantCulture, out var pfVal)) SavedPenaltyFeePct = pfVal;
                var sf = connection.QueryFirstOrDefault<string>("SELECT setting_value FROM system_settings WHERE setting_key = 'Outsource_ServiceFeePct'");
                if (decimal.TryParse(sf, System.Globalization.NumberStyles.Any, System.Globalization.CultureInfo.InvariantCulture, out var sfVal)) SavedServiceFeePct = sfVal;
                var pe = connection.QueryFirstOrDefault<string>("SELECT setting_value FROM system_settings WHERE setting_key = 'Outsource_PenaltyEtb'");
                if (decimal.TryParse(pe, System.Globalization.NumberStyles.Any, System.Globalization.CultureInfo.InvariantCulture, out var peVal)) SavedPenaltyEtb = peVal;
                var rowsAffected = connection.Execute(
                    @"UPDATE outsource_receipts SET
                          wereda_id   = @WeredaId,   wereda_name  = @WeredaName,
                          company_id  = @CompanyId,  company_name = @CompanyName,
                          vehicle_id  = @VehicleId,  plate_number = @PlateNumber,
                          driver_id   = @DriverId,   driver_name  = @DriverName,
                          receipt_time = @ReceiptTime, receipt_date = @Date,
                          kilogram    = @Kilogram,   price        = @Price,
                          total_price = @TotalPrice,
                          receipt_number = @ReceiptNum,
                          status = CASE WHEN status = 'Billed' THEN 'Approved' ELSE status END,
                          updated_at = NOW()
                      WHERE id = @EditId",
                    new
                    {
                        EditId,
                        WeredaId,   WeredaName  = GetWeredaName(WeredaId),
                        CompanyId,  CompanyName = GetCompanyName(CompanyId),
                        VehicleId,  PlateNumber = GetPlateNumber(VehicleId),
                        DriverId,   DriverName  = GetDriverName(DriverId),
                        ReceiptTime = receiptTime, Date, Kilogram, Price,
                        TotalPrice  = Math.Round(Kilogram * Price, 2),
                        ReceiptNum  = string.IsNullOrWhiteSpace(ReceiptNumber)
                            ? $"RCP-{DateTime.Now:yyyy}-{DateTime.Now:MMdd}-{new Random().Next(1000,9999)}"
                            : ReceiptNumber.Trim()
                    });

                Message   = rowsAffected > 0 ? "Receipt updated successfully!" : "Receipt not found or no changes made.";
                IsSuccess = rowsAffected > 0;
                WeredaId = CompanyId = VehicleId = DriverId = 0;
                TimeString = ""; Date = default; Kilogram = 0; Price = 0;
                EditId = 0; EditMode = null;

                if (FromApproval == "true")
                {
                    return RedirectToPage("/Dashboard/Staff/Approvals", new { tab = "history" });
                }
            }
            catch (Exception ex) { Message = $"Error updating receipt: {ex.Message}"; IsSuccess = false; }

            LoadData(); return Page();
        }

        // -- POST: Delete ---------------------------------------------------------
        public IActionResult OnPostDelete(int id)
        {
            var userName = HttpContext.Session.GetString("UserName");
            var userRole = HttpContext.Session.GetString("UserRole");
            if (string.IsNullOrEmpty(userName) || !RoleHelper.IsStaffRole(userRole))
                return RedirectToPage("/Login");
            if (id <= 0) { Message = "Invalid receipt ID!"; IsSuccess = false; LoadData(); return Page(); }

            try
            {
                using var connection = new MySqlConnection(_connectionString);

                var pf = connection.QueryFirstOrDefault<string>("SELECT setting_value FROM system_settings WHERE setting_key = 'Outsource_PenaltyFeePct'");
                if (decimal.TryParse(pf, System.Globalization.NumberStyles.Any, System.Globalization.CultureInfo.InvariantCulture, out var pfVal)) SavedPenaltyFeePct = pfVal;
                var sf = connection.QueryFirstOrDefault<string>("SELECT setting_value FROM system_settings WHERE setting_key = 'Outsource_ServiceFeePct'");
                if (decimal.TryParse(sf, System.Globalization.NumberStyles.Any, System.Globalization.CultureInfo.InvariantCulture, out var sfVal)) SavedServiceFeePct = sfVal;
                var pe = connection.QueryFirstOrDefault<string>("SELECT setting_value FROM system_settings WHERE setting_key = 'Outsource_PenaltyEtb'");
                if (decimal.TryParse(pe, System.Globalization.NumberStyles.Any, System.Globalization.CultureInfo.InvariantCulture, out var peVal)) SavedPenaltyEtb = peVal;
                var status = connection.QueryFirstOrDefault<string>(
                    "SELECT status FROM outsource_receipts WHERE id=@Id", new { Id = id });
                if (status?.ToLower() == "paid")
                {
                    Message = "Cannot delete a Paid receipt."; IsSuccess = false;
                }
                else
                {
                    var rows = connection.Execute("DELETE FROM outsource_receipts WHERE id = @Id", new { Id = id });
                    Message   = rows > 0 ? "Receipt deleted successfully!" : "Receipt not found.";
                    IsSuccess = rows > 0;
                }
            }
            catch (Exception ex) { Message = $"Error deleting receipt: {ex.Message}"; IsSuccess = false; }

            LoadData(); return Page();
        }

        // -- POST: Generate Bill (redirect to Invoice page) ----------------------
        public async Task<IActionResult> OnPostGenerateBillAsync(int[] selectedReceipts)
        {
            var userName = HttpContext.Session.GetString("UserName");
            var userRole = HttpContext.Session.GetString("UserRole");
            if (string.IsNullOrEmpty(userName) || !RoleHelper.IsStaffRole(userRole))
                return RedirectToPage("/Login");
            if (selectedReceipts == null || selectedReceipts.Length == 0)
            {
                Message = "Please select at least one receipt to generate a bill.";
                IsSuccess = false; LoadData(); return Page();
            }
            var ids = string.Join(",", selectedReceipts);
            return RedirectToPage("/Dashboard/Staff/Invoice", new { ids, type = "Outsource" });
        }

        // -- Helpers --------------------------------------------------------------
        private bool IsAuthorized()
        {
            var userName = HttpContext.Session.GetString("UserName");
            var userRole = HttpContext.Session.GetString("UserRole");
            return !string.IsNullOrEmpty(userName) && RoleHelper.IsStaffRole(userRole);
        }

        private string GetWeredaName(int id)
        {
            if (id <= 0) return "";
            try { using var c = new MySqlConnection(_connectionString); return c.QueryFirstOrDefault<string>("SELECT name FROM weredas WHERE id=@Id", new { Id = id }) ?? ""; }
            catch { return ""; }
        }
        private string GetCompanyName(int id)
        {
            if (id <= 0) return "";
            try { using var c = new MySqlConnection(_connectionString); return c.QueryFirstOrDefault<string>("SELECT company_name FROM outsource_companies WHERE id=@Id", new { Id = id }) ?? ""; }
            catch { return ""; }
        }
        private string GetPlateNumber(int id)
        {
            if (id <= 0) return "";
            try { using var c = new MySqlConnection(_connectionString); return c.QueryFirstOrDefault<string>("SELECT plate_number FROM vehicles WHERE id=@Id", new { Id = id }) ?? ""; }
            catch { return ""; }
        }
        private string GetDriverName(int id)
        {
            if (id <= 0) return "";
            try
            {
                using var c = new MySqlConnection(_connectionString);
                var name = c.QueryFirstOrDefault<string>("SELECT full_name FROM drivers WHERE id=@Id", new { Id = id });
                if (string.IsNullOrWhiteSpace(name))
                {
                    name = c.QueryFirstOrDefault<string>(
                        $@"SELECT name FROM users 
                           WHERE id = @Id 
                             AND (role IN ({RoleHelper.DriverRolesSqlIn}) OR LOWER(role) = 'driver' OR LOWER(role) LIKE '%driver%')",
                        new { Id = id });
                }
                return name ?? "";
            }
            catch { return ""; }
        }

        private void LoadData()
        {
            try
            {
                using var connection = new MySqlConnection(_connectionString);

                var pf = connection.QueryFirstOrDefault<string>("SELECT setting_value FROM system_settings WHERE setting_key = 'Outsource_PenaltyFeePct'");
                if (decimal.TryParse(pf, System.Globalization.NumberStyles.Any, System.Globalization.CultureInfo.InvariantCulture, out var pfVal)) SavedPenaltyFeePct = pfVal;
                var sf = connection.QueryFirstOrDefault<string>("SELECT setting_value FROM system_settings WHERE setting_key = 'Outsource_ServiceFeePct'");
                if (decimal.TryParse(sf, System.Globalization.NumberStyles.Any, System.Globalization.CultureInfo.InvariantCulture, out var sfVal)) SavedServiceFeePct = sfVal;
                var pe = connection.QueryFirstOrDefault<string>("SELECT setting_value FROM system_settings WHERE setting_key = 'Outsource_PenaltyEtb'");
                if (decimal.TryParse(pe, System.Globalization.NumberStyles.Any, System.Globalization.CultureInfo.InvariantCulture, out var peVal)) SavedPenaltyEtb = peVal;

                Weredas = connection.Query<Wereda>(@"
                    SELECT id AS Id, name AS Name, description AS Description,
                           subcity AS Subcity, is_active AS IsActive,
                           created_at AS CreatedAt, updated_at AS UpdatedAt
                    FROM weredas WHERE is_active = 1 ORDER BY name ASC").ToList();

                SubCities = connection.Query<dynamic>(
                    "SELECT id, name FROM sub_cities WHERE is_active=1 ORDER BY name").ToList();

                Companies = connection.Query<CleaningManagmentSystem.Models.OutsourceCompany>(@"
                    SELECT id AS Id, company_name AS CompanyName
                    FROM outsource_companies WHERE status = 'Active' ORDER BY company_name ASC").ToList();

                var outsourceVehicles = connection.Query<Vehicle>(@"
                    SELECT id AS Id, plate_number AS PlateNumber,
                           vehicle_type AS VehicleType, model AS Model,
                           color AS Color, driver_id AS DriverId,
                           driver_name AS DriverName, status AS Status,
                           created_at AS CreatedAt, updated_at AS UpdatedAt
                    FROM vehicles 
                    WHERE LOWER(COALESCE(vehicle_category, '')) = 'outsource' AND status IN ('Available', 'Assigned')
                    ORDER BY plate_number ASC").ToList();
                if (!outsourceVehicles.Any())
                {
                    outsourceVehicles = connection.Query<Vehicle>(@"
                        SELECT id AS Id, plate_number AS PlateNumber,
                               vehicle_type AS VehicleType, model AS Model,
                               color AS Color, driver_id AS DriverId,
                               driver_name AS DriverName, status AS Status,
                               created_at AS CreatedAt, updated_at AS UpdatedAt
                        FROM vehicles WHERE status IN ('Available', 'Assigned')
                        ORDER BY plate_number ASC").ToList();
                }
                Vehicles = outsourceVehicles;

                var driversList = new List<DriverModel>();
                try
                {
                    var legacyDrivers = connection.Query<DriverModel>(@"
                        SELECT id AS Id, full_name AS FullName, COALESCE(phone, '') AS Phone,
                               COALESCE(email, '') AS Email, COALESCE(license_number, '') AS LicenseNumber,
                               COALESCE(license_type, '') AS LicenseType, COALESCE(license_expiry, NOW()) AS LicenseExpiry,
                               COALESCE(address, '') AS Address, is_active AS IsActive,
                               created_at AS CreatedAt, updated_at AS UpdatedAt
                        FROM drivers 
                        WHERE (LOWER(COALESCE(driver_category, '')) = 'outsource' OR LOWER(full_name) LIKE '%outsource%') 
                          AND is_active = 1").ToList();
                    driversList.AddRange(legacyDrivers);
                }
                catch { }

                try
                {
                    var userDrivers = connection.Query<DriverModel>(@"
                        SELECT id AS Id, name AS FullName, COALESCE(phone, '') AS Phone,
                               COALESCE(email, '') AS Email, '' AS LicenseNumber,
                               '' AS LicenseType, NOW() AS LicenseExpiry,
                               COALESCE(address, '') AS Address, is_active AS IsActive,
                               created_at AS CreatedAt, updated_at AS UpdatedAt
                        FROM users 
                        WHERE (LOWER(role) IN ('outsource_driver', 'outsource driver') 
                               OR LOWER(role) LIKE '%outsource%' 
                               OR LOWER(name) LIKE '%outsource%')
                          AND is_active = 1").ToList();

                    foreach (var ud in userDrivers)
                    {
                        if (!driversList.Any(d => d.Id == ud.Id && string.Equals(d.FullName, ud.FullName, StringComparison.OrdinalIgnoreCase))
                            && !driversList.Any(d => string.Equals(d.FullName, ud.FullName, StringComparison.OrdinalIgnoreCase)))
                        {
                            driversList.Add(ud);
                        }
                    }
                }
                catch { }

                if (!driversList.Any())
                {
                    var allUserDrivers = connection.Query<DriverModel>($@"
                        SELECT id AS Id, name AS FullName, COALESCE(phone, '') AS Phone,
                               COALESCE(email, '') AS Email, '' AS LicenseNumber,
                               '' AS LicenseType, NOW() AS LicenseExpiry,
                               COALESCE(address, '') AS Address, is_active AS IsActive,
                               created_at AS CreatedAt, updated_at AS UpdatedAt
                        FROM users 
                        WHERE (role IN ({RoleHelper.DriverRolesSqlIn}) OR LOWER(role) = 'driver' OR LOWER(role) LIKE '%driver%')
                          AND is_active = 1").ToList();
                    driversList.AddRange(allUserDrivers);
                }

                var drivers = driversList.OrderBy(d => d.FullName).ToList();

                Drivers = drivers;
                ViewData["Weredas"]   = Weredas;
                ViewData["Companies"] = Companies;
                ViewData["Vehicles"]  = Vehicles;
                ViewData["Drivers"]   = Drivers;

                var query = @"SELECT id, wereda_name, company_name, plate_number, driver_name,
                                     receipt_date, receipt_time, kilogram, price,
                                     kilogram * price AS total_price,
                                     status, registered_at, receipt_number,
                                     image_url AS imageUrl
                              FROM outsource_receipts
                              WHERE status IN ('Pending','Registered','Approved','Billed','Paid','Closed')";

                var parameters = new DynamicParameters();

                if (FilterWeredaId.HasValue && FilterWeredaId.Value > 0)
                { query += " AND wereda_id = @FilterWeredaId"; parameters.Add("FilterWeredaId", FilterWeredaId.Value); }

                if (FilterCompanyId.HasValue && FilterCompanyId.Value > 0)
                { query += " AND company_id = @FilterCompanyId"; parameters.Add("FilterCompanyId", FilterCompanyId.Value); }

                if (!string.IsNullOrEmpty(FilterPlate))
                { query += " AND plate_number LIKE @FilterPlate"; parameters.Add("FilterPlate", $"%{FilterPlate}%"); }

                if (FilterDriverId.HasValue && FilterDriverId.Value > 0)
                { query += " AND driver_id = @FilterDriverId"; parameters.Add("FilterDriverId", FilterDriverId.Value); }

                if (FilterStartDate.HasValue)
                { query += " AND receipt_date >= @FilterStartDate"; parameters.Add("FilterStartDate", FilterStartDate.Value); }

                if (FilterEndDate.HasValue)
                { query += " AND receipt_date <= @FilterEndDate"; parameters.Add("FilterEndDate", FilterEndDate.Value); }

                query += " ORDER BY registered_at DESC";

                RecentReceipts = connection.Query(query, parameters).ToList();
                BuildDriverGroups();
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[Receipt Load Error] {ex.Message}");
            }
        }
    }
}
