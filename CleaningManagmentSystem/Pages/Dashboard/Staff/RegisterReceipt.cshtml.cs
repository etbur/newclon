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
    public class RegisterReceiptModel : PageModel
    {
        private readonly string _connectionString;

        [BindProperty]
        public int WeredaId { get; set; }

        [BindProperty]
        public int MahberatId { get; set; }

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
        [Required(ErrorMessage = "Price per kg is required")]
        [Range(0.01, double.MaxValue, ErrorMessage = "Price must be greater than 0")]
        public decimal Price { get; set; }

        [BindProperty]
        public string ReceiptNumber { get; set; } = "";

        [BindProperty]
        public IFormFile? ImageFile { get; set; }

        // ── Defaults from Manager Settings (pre-fill) ──
        public decimal DefaultPricePerKg { get; set; } = 1.4m;
        public decimal SavedPenaltyFeePct { get; set; } = 0m;
        public decimal SavedServiceFeePct { get; set; } = 2m;
        public decimal SavedPenaltyEtb    { get; set; } = 0m;
        public decimal DefaultKg         { get; set; } = 0m;        // Edit properties
        [BindProperty(SupportsGet = true)]
        public int EditId { get; set; }

        [BindProperty(SupportsGet = true)]
        public string? EditMode { get; set; }

        // Filter properties
        [BindProperty(SupportsGet = true)]
        public int? FilterWeredaId { get; set; }

        [BindProperty(SupportsGet = true)]
        public int? FilterMahberatId { get; set; }

        [BindProperty(SupportsGet = true)]
        public string? FilterPlate { get; set; }

        [BindProperty(SupportsGet = true)]
        public int? FilterDriverId { get; set; }

        [BindProperty(SupportsGet = true)]
        public DateTime? FilterStartDate { get; set; }

        [BindProperty(SupportsGet = true)]
        public DateTime? FilterEndDate { get; set; }

        // ── From Approval redirect ──
        [BindProperty(SupportsGet = true)]
        public string? FromApproval { get; set; }

        [BindProperty(SupportsGet = true)]
        public int? ApprovedReceiptId { get; set; }       // from receipt-based approval (staff_receipts / outsource_receipts)

        [BindProperty(SupportsGet = true)]
        public string? ApprovedType { get; set; }

        [BindProperty(SupportsGet = true)]
        public int? ApprovedRequestId { get; set; }       // from transport-request approval (transport_requests direct)

        [BindProperty(SupportsGet = true)]
        public decimal? ApprovedCost { get; set; }        // pre-calculated cost from approval modal

        // Pre-filled from approval
        public dynamic? PrefilledReceipt { get; set; }
        [BindProperty]
        public string? ExistingImageUrl { get; set; }
        public dynamic? PrefilledRequest { get; set; }    // pre-filled from transport_requests directly

        public List<Wereda> Weredas { get; set; } = new();
        public List<Mahberat> Mahberats { get; set; } = new();
        public List<Vehicle> Vehicles { get; set; } = new();
        public List<DriverModel> Drivers { get; set; } = new();
        public List<dynamic> RecentReceipts { get; set; } = new();

        // ── Grouped-by-driver summary ──────────────────────────────
        public class DriverReceiptGroup
        {
            public string       DriverName   { get; set; } = "";
            public string       PlateNumber  { get; set; } = "";
            public int          TotalCount   { get; set; }
            public int          BilledCount  { get; set; }
            public int          UnbilledCount{ get; set; }
            public decimal      TotalKg      { get; set; }
            public decimal      TotalAmount  { get; set; }
            public decimal      BilledAmount { get; set; }
            public decimal      UnbilledAmount{get; set; }
            public List<dynamic> Receipts    { get; set; } = new();
        }

        public List<DriverReceiptGroup> GroupedByDriver { get; set; } = new();

        private void BuildDriverGroups()
        {
            GroupedByDriver = RecentReceipts
                .Where(r => !string.Equals((string?)r.status, "Closed", StringComparison.OrdinalIgnoreCase))
                .GroupBy(r => (string?)r.driver_name ?? "Unknown")
                .Select(g =>
                {
                    var all     = g.ToList();
                    var billed  = all.Where(r =>
                        (string?)r.status is "Billed" or "Paid" or "Closed").ToList();
                    var unbilled= all.Where(r =>
                        (string?)r.status is "Registered" or "Approved" or "Pending").ToList();

                    decimal totalAmt   = all.Sum(r    => (decimal)(r.total_price ?? 0m));
                    decimal billedAmt  = billed.Sum(r  => (decimal)(r.total_price ?? 0m));
                    decimal unbilledAmt= unbilled.Sum(r => (decimal)(r.total_price ?? 0m));
                    decimal totalKg    = all.Sum(r    => (decimal)(r.kilogram ?? 0m));

                    return new DriverReceiptGroup
                    {
                        DriverName    = g.Key,
                        PlateNumber   = (string?)g.First().plate_number ?? "",
                        TotalCount    = all.Count,
                        BilledCount   = billed.Count,
                        UnbilledCount = unbilled.Count,
                        TotalKg       = totalKg,
                        TotalAmount   = totalAmt,
                        BilledAmount  = billedAmt,
                        UnbilledAmount= unbilledAmt,
                        Receipts      = all
                    };
                })
                .OrderByDescending(g => g.UnbilledCount)
                .ThenByDescending(g => g.TotalAmount)
                .ToList();
        }

        public string Message { get; set; } = "";
        public bool IsSuccess { get; set; }

        public RegisterReceiptModel(IConfiguration configuration)
        {
            _connectionString = configuration.GetConnectionString("DefaultConnection") ?? "";
        }

        public IActionResult OnGet()
        {
            var userName = HttpContext.Session.GetString("UserName");
            var userRole = HttpContext.Session.GetString("UserRole");

            if (string.IsNullOrEmpty(userName) || !RoleHelper.IsStaffRole(userRole))
                return RedirectToPage("/Login");

            if (EditId > 0) return OnGetEdit();

            LoadData();
            LoadDefaults();

            // Pre-fill from Approval redirect
            if (FromApproval == "true" && ApprovedReceiptId.HasValue && ApprovedReceiptId > 0)
            {
                try
                {
                    using var conn = new MySqlConnection(_connectionString);
                    var tbl = ApprovedType == "Outsource" ? "outsource_receipts" : "staff_receipts";
                    PrefilledReceipt = conn.QueryFirstOrDefault<dynamic>(
                        $"SELECT * FROM {tbl} WHERE id = @Id", new { Id = ApprovedReceiptId.Value });

                    if (PrefilledReceipt != null)
                    {
                        // Pre-fill form fields from the approved receipt
                        WeredaId   = (int)(PrefilledReceipt.wereda_id ?? 0);
                        MahberatId = (int)(PrefilledReceipt.mahberat_id ?? 0);
                        VehicleId  = (int)(PrefilledReceipt.vehicle_id ?? 0);
                        DriverId   = (int)(PrefilledReceipt.driver_id  ?? 0);
                        Kilogram   = (decimal)(PrefilledReceipt.kilogram ?? 0m);
                        Price      = (decimal)(PrefilledReceipt.price   ?? DefaultPricePerKg);
                        Date       = (DateTime)(PrefilledReceipt.receipt_date ?? DateTime.Today);
                        TimeString = PrefilledReceipt.receipt_time?.ToString() ?? DateTime.Now.ToString("HH:mm");
                        ReceiptNumber = (string?)PrefilledReceipt.receipt_number ?? ReceiptNumber;

                        var rawImg = (Convert.ToString(PrefilledReceipt.image_url) ?? "").Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).FirstOrDefault() ?? "";
                        var upIdx = rawImg.IndexOf("/uploads/", StringComparison.OrdinalIgnoreCase);
                        if (upIdx >= 0) rawImg = rawImg.Substring(upIdx);
                        if (!string.IsNullOrWhiteSpace(rawImg)) ExistingImageUrl = rawImg;

                        Message   = $"✓ Receipt #{ApprovedReceiptId} ready — review details below and click Register.";
                        IsSuccess = true;
                    }
                }
                catch (Exception ex)
                {
                    Console.WriteLine($"[RegisterReceipt] Prefill error: {ex.Message}");
                }
            }

            // ── Pre-fill directly from transport_request (new transport approval path) ──
            if (FromApproval == "true" && ApprovedRequestId.HasValue && ApprovedRequestId > 0)
            {
                try
                {
                    using var conn = new MySqlConnection(_connectionString);
                    PrefilledRequest = conn.QueryFirstOrDefault<dynamic>(@"
                        SELECT tr.id, tr.request_number, tr.receipt_number,
                               tr.mahberat_user_name, tr.mahberat_name,
                               tr.driver_user_id, tr.driver_id, tr.driver_name,
                               tr.vehicle_id, tr.vehicle_plate, tr.vehicle_category,
                               tr.pickup_location, tr.destination, tr.actual_kilogram,
                               tr.transport_cost, tr.requested_date,
                               tr.receipt_photo_url,
                               COALESCE(tr.receipt_wereda_id, m.wereda_id, dm.wereda_id, 0) AS wereda_id,
                               COALESCE(NULLIF(tr.receipt_mahberat_id, 0), NULLIF(tr.mahberat_id, 0), NULLIF(m.id, 0), NULLIF(u.mahberat_id, 0), NULLIF(du.mahberat_id, 0), 0) AS mahberat_id_resolved,
                               COALESCE(m.name, dm.name, NULLIF(TRIM(tr.mahberat_name), ''), tr.mahberat_user_name, '') AS mahberat_name
                        FROM transport_requests tr
                        LEFT JOIN users u ON u.id = tr.mahberat_user_id
                        LEFT JOIN mahberats m ON m.id = COALESCE(NULLIF(tr.receipt_mahberat_id, 0), NULLIF(tr.mahberat_id, 0), u.mahberat_id)
                                              OR (u.mahberat_id IS NULL AND tr.mahberat_user_id IS NOT NULL AND m.user_id = tr.mahberat_user_id)
                        LEFT JOIN users du ON du.id = tr.driver_user_id
                        LEFT JOIN mahberats dm ON dm.id = du.mahberat_id
                        WHERE tr.id = @Id",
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

                        string recNumStr = Convert.ToString(PrefilledRequest.receipt_number) ?? "";
                        if (!string.IsNullOrWhiteSpace(recNumStr))
                            ReceiptNumber = recNumStr.Trim();

                        // 1. Pre-select Wereda
                        int wId = 0;
                        try { wId = Convert.ToInt32(PrefilledRequest.wereda_id); } catch { }
                        if (wId <= 0)
                        {
                            string pickupLoc = (Convert.ToString(PrefilledRequest.pickup_location) ?? "").Trim();
                            if (!string.IsNullOrEmpty(pickupLoc))
                            {
                                var wMatch = Weredas.FirstOrDefault(w => w.Name.Equals(pickupLoc, StringComparison.OrdinalIgnoreCase));
                                if (wMatch != null) wId = wMatch.Id;
                            }
                        }
                        if (wId > 0) WeredaId = wId;

                        // 2. Pre-select Mahberat (by resolved ID or by name fallback)
                        int mId = 0;
                        try { mId = Convert.ToInt32(PrefilledRequest.mahberat_id_resolved); } catch { }
                        if (mId <= 0)
                        {
                            string mName = (Convert.ToString(PrefilledRequest.mahberat_name) ?? "").Trim();
                            if (!string.IsNullOrEmpty(mName))
                            {
                                var mMatch = Mahberats.FirstOrDefault(x => x.Name.Equals(mName, StringComparison.OrdinalIgnoreCase));
                                if (mMatch != null) mId = mMatch.Id;
                            }
                        }
                        if (mId > 0) MahberatId = mId;

                        // 3. Pre-select Vehicle / Plate Number
                        int vId = 0;
                        try { vId = Convert.ToInt32(PrefilledRequest.vehicle_id ?? 0); } catch { }
                        string plateStr = (Convert.ToString(PrefilledRequest.vehicle_plate) ?? "").Trim();
                        if (vId > 0 && !Vehicles.Any(v => v.Id == vId))
                        {
                            var vRow = conn.QueryFirstOrDefault<Vehicle>(
                                "SELECT id AS Id, plate_number AS PlateNumber, vehicle_type AS VehicleType, model AS Model, color AS Color, driver_id AS DriverId, driver_name AS DriverName, status AS Status FROM vehicles WHERE id = @Id LIMIT 1",
                                new { Id = vId });
                            if (vRow != null) Vehicles.Add(vRow);
                        }
                        if (vId <= 0 && !string.IsNullOrEmpty(plateStr))
                        {
                            var vMatch = Vehicles.FirstOrDefault(v => v.PlateNumber.Equals(plateStr, StringComparison.OrdinalIgnoreCase));
                            if (vMatch != null)
                            {
                                vId = vMatch.Id;
                            }
                            else
                            {
                                var vRow = conn.QueryFirstOrDefault<Vehicle>(
                                    "SELECT id AS Id, plate_number AS PlateNumber, vehicle_type AS VehicleType, model AS Model, color AS Color, driver_id AS DriverId, driver_name AS DriverName, status AS Status FROM vehicles WHERE LOWER(TRIM(plate_number)) = LOWER(TRIM(@Pl)) LIMIT 1",
                                    new { Pl = plateStr });
                                if (vRow != null)
                                {
                                    Vehicles.Add(vRow);
                                    vId = vRow.Id;
                                }
                            }
                        }
                        if (vId > 0) VehicleId = vId;

                        // 4. Pre-select Driver
                        int dId = 0;
                        try { dId = Convert.ToInt32(PrefilledRequest.driver_user_id ?? 0); } catch { }
                        if (dId <= 0)
                        {
                            try { dId = Convert.ToInt32(PrefilledRequest.driver_id ?? 0); } catch { }
                        }
                        string drvName = (Convert.ToString(PrefilledRequest.driver_name) ?? "").Trim();
                        if (dId > 0 && !Drivers.Any(d => d.Id == dId))
                        {
                            if (!string.IsNullOrEmpty(drvName))
                                Drivers.Add(new DriverModel { Id = dId, FullName = drvName, IsActive = true });
                        }
                        if (dId <= 0 && !string.IsNullOrEmpty(drvName))
                        {
                            var dMatch = Drivers.FirstOrDefault(d => d.FullName.Equals(drvName, StringComparison.OrdinalIgnoreCase));
                            if (dMatch != null) dId = dMatch.Id;
                        }
                        if (dId > 0) DriverId = dId;

                        var rawTrImg = (Convert.ToString(PrefilledRequest.receipt_photo_url) ?? "").Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).FirstOrDefault() ?? "";
                        var trUpIdx = rawTrImg.IndexOf("/uploads/", StringComparison.OrdinalIgnoreCase);
                        if (trUpIdx >= 0) rawTrImg = rawTrImg.Substring(trUpIdx);
                        if (!string.IsNullOrWhiteSpace(rawTrImg)) ExistingImageUrl = rawTrImg;

                        Message    = $"✓ Transport request {PrefilledRequest.request_number} ready — complete registration to approve.";
                        IsSuccess  = true;
                    }
                }
                catch (Exception ex)
                {
                    Console.WriteLine($"[RegisterReceipt] Transport prefill error: {ex.Message}");
                }
            }

            return Page();
        }

        public async Task<IActionResult> OnPostAsync()
        {
            var userName = HttpContext.Session.GetString("UserName");
            var userRole = HttpContext.Session.GetString("UserRole");

            if (string.IsNullOrEmpty(userName) || !RoleHelper.IsStaffRole(userRole))
                return RedirectToPage("/Login");

            if (!ModelState.IsValid)
            {
                LoadData();
                LoadDefaults();
                return Page();
            }

            try
            {
                // Parse time string to TimeSpan
                TimeSpan receiptTime = TimeSpan.Zero;
                if (!string.IsNullOrEmpty(TimeString))
                {
                    if (TimeSpan.TryParse(TimeString, out var parsedTime))
                    {
                        receiptTime = parsedTime;
                    }
                }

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

                // Look up names from IDs
                var weredaName = GetWeredaName(WeredaId);
                var mahberatName = GetMahberatName(MahberatId);
                var plateNumber = GetPlateNumber(VehicleId);
                var driverName = GetDriverName(DriverId);

                using var connection = new MySqlConnection(_connectionString);

                // Look up which WeredaMahberat user owns this mahberat (via mahberats.user_id)
                var mahberatUserId = connection.ExecuteScalar<int?>(
                    "SELECT user_id FROM mahberats WHERE id = @Id LIMIT 1",
                    new { Id = MahberatId });

                // Stamp the sub-city this staff member belongs to
                var staffSubCityId = HttpContext.Session.GetInt32("SubCityId");
                int? subCityId = (staffSubCityId.HasValue && staffSubCityId.Value > 0)
                    ? staffSubCityId.Value : null;

                int targetStaffReceiptId = 0;
                if (FromApproval == "true" && ApprovedReceiptId.HasValue && ApprovedReceiptId > 0 && ApprovedType != "Outsource")
                {
                    targetStaffReceiptId = ApprovedReceiptId.Value;
                }
                else if (FromApproval == "true" && ApprovedRequestId.HasValue && ApprovedRequestId > 0)
                {
                    targetStaffReceiptId = connection.QueryFirstOrDefault<int?>(
                        "SELECT id FROM staff_receipts WHERE transport_request_id = @TrId LIMIT 1",
                        new { TrId = ApprovedRequestId.Value }) ?? 0;
                }

                string finalReceiptNum = string.IsNullOrWhiteSpace(ReceiptNumber)
                    ? $"RCP-{DateTime.Now:yyyy}-{DateTime.Now:MMdd}-{new Random().Next(1000,9999)}"
                    : ReceiptNumber.Trim();

                if (targetStaffReceiptId > 0)
                {
                    connection.Execute(
                        @"UPDATE staff_receipts
                          SET wereda_id = @WeredaId, wereda_name = @WeredaName,
                              mahberat_id = @MahberatId, mahberat_name = @MahberatName,
                              vehicle_id = @VehicleId, plate_number = @PlateNumber,
                              driver_id = @DriverId, driver_name = @DriverName,
                              receipt_time = @ReceiptTime, receipt_date = @Date,
                              kilogram = @Kilogram, price = @Price, total_price = @TotalPrice,
                              registered_by = @RegisteredBy, status = 'Approved',
                              receipt_number = @ReceiptNum,
                              mahberat_user_id = COALESCE(@MahberatUserId, mahberat_user_id),
                              sub_city_id = COALESCE(@SubCityId, sub_city_id),
                              approved_by = COALESCE(NULLIF(approved_by, ''), @RegisteredBy),
                              approved_at = COALESCE(approved_at, NOW()),
                              image_url = COALESCE(@ImageUrl, image_url),
                              updated_at = NOW()
                          WHERE id = @Id",
                        new
                        {
                            Id = targetStaffReceiptId,
                            WeredaId,
                            WeredaName = weredaName,
                            MahberatId,
                            MahberatName = mahberatName,
                            VehicleId,
                            PlateNumber = plateNumber,
                            DriverId,
                            DriverName = driverName,
                            ReceiptTime = receiptTime,
                            Date,
                            Kilogram,
                            Price,
                            TotalPrice = Math.Round(Kilogram * Price, 2),
                            RegisteredBy = userName,
                            ReceiptNum = finalReceiptNum,
                            MahberatUserId = mahberatUserId,
                            SubCityId = subCityId,
                            ImageUrl = imageUrl
                        });
                }
                else
                {
                    var newStatus = FromApproval == "true" ? "Approved" : "Registered";
                    connection.Execute(
                        @"INSERT INTO staff_receipts 
                            (wereda_id, wereda_name, mahberat_id, mahberat_name, 
                             vehicle_id, plate_number, driver_id, driver_name,
                             receipt_time, receipt_date, kilogram, price, total_price,
                             registered_by, status, registered_at, receipt_number,
                             mahberat_user_id, sub_city_id, receipt_type, image_url,
                             approved_by, approved_at, transport_request_id)
                          VALUES 
                            (@WeredaId, @WeredaName, @MahberatId, @MahberatName,
                             @VehicleId, @PlateNumber, @DriverId, @DriverName,
                             @ReceiptTime, @Date, @Kilogram, @Price, @TotalPrice,
                             @RegisteredBy, @Status, NOW(), @ReceiptNum,
                             @MahberatUserId, @SubCityId, 'Mahberat', @ImageUrl,
                             CASE WHEN @Status = 'Approved' THEN @RegisteredBy ELSE NULL END,
                             CASE WHEN @Status = 'Approved' THEN NOW() ELSE NULL END,
                             @TrId)",
                        new
                        {
                            WeredaId,
                            WeredaName = weredaName,
                            MahberatId,
                            MahberatName = mahberatName,
                            VehicleId,
                            PlateNumber = plateNumber,
                            DriverId,
                            DriverName = driverName,
                            ReceiptTime = receiptTime,
                            Date,
                            Kilogram,
                            Price,
                            TotalPrice  = Math.Round(Kilogram * Price, 2),
                            RegisteredBy = userName,
                            Status = newStatus,
                            ReceiptNum = finalReceiptNum,
                            MahberatUserId = mahberatUserId,
                            SubCityId = subCityId,
                            ImageUrl = imageUrl,
                            TrId = (FromApproval == "true" && ApprovedRequestId.HasValue && ApprovedRequestId > 0) ? ApprovedRequestId.Value : (int?)null
                        });
                }

                Message = "Receipt registered successfully!";
                IsSuccess = true;

                // ── If coming from an Approval, finalize transport_request as Paid ──
                if (FromApproval == "true" && ApprovedReceiptId.HasValue && ApprovedReceiptId > 0)
                {
                    try
                    {
                        using var conn2 = new MySqlConnection(_connectionString);
                        var tbl = ApprovedType == "Outsource" ? "outsource_receipts" : "staff_receipts";

                        // Get transport_request_id linked to this receipt
                        var trId = conn2.QueryFirstOrDefault<int?>(
                            $"SELECT transport_request_id FROM {tbl} WHERE id = @Id",
                            new { Id = ApprovedReceiptId.Value });

                        if (trId.HasValue && trId.Value > 0)
                        {
                            var tr = conn2.QueryFirstOrDefault<dynamic>(
                                "SELECT * FROM transport_requests WHERE id = @Id",
                                new { Id = trId.Value });

                            if (tr != null)
                            {
                                decimal cost = Kilogram * Price;

                                // Mark as StaffApproved (Sub-City Finance completes final payment).
                                var staffIdVal = HttpContext.Session.GetInt32("UserId") ?? 0;
                                conn2.Execute(
                                    @"UPDATE transport_requests
                                      SET status               = 'StaffApproved',
                                          transport_cost       = @Cost,
                                          staff_id             = @StaffId,
                                          staff_name           = @StaffName,
                                          staff_action_at      = NOW(),
                                          transaction_number   = COALESCE(NULLIF(transaction_number, ''), @TxNum),
                                          updated_at           = NOW()
                                      WHERE id = @Id",
                                    new {
                                        Cost      = cost,
                                        StaffId   = staffIdVal,
                                        StaffName = userName,
                                        TxNum     = $"TXN-{DateTime.Now:yyyyMMddHHmmss}",
                                        Id        = trId.Value
                                    });

                                // Insert into monthly_receipts
                                string rNum = (string)tr.request_number;
                                string mahbName = GetMahberatName(MahberatId);
                                string src = $"Transport | {tr.pickup_location} → {tr.destination} | Mahberat: {mahbName} | Driver: {driverName} | {Kilogram} KG | By {userName}";

                                var existing = conn2.QueryFirstOrDefault<int>(
                                    "SELECT COUNT(*) FROM monthly_receipts WHERE receipt_number = @Num",
                                    new { Num = rNum });

                                if (existing == 0)
                                    conn2.Execute(
                                        @"INSERT INTO monthly_receipts
                                          (receipt_number, month, year, total_amount, paid_amount,
                                           balance, status, source, created_at, updated_at)
                                          VALUES (@Num, @Month, @Year, @Total, @Total, 0, 'Billed', @Source, NOW(), NOW())",
                                        new {
                                            Num    = rNum,
                                            Month  = DateTime.Now.ToString("MMMM"),
                                            Year   = DateTime.Now.Year,
                                            Total  = cost,
                                            Source = src
                                        });
                                else
                                    conn2.Execute(
                                        "UPDATE monthly_receipts SET status='Billed', total_amount=@Total, paid_amount=@Total, updated_at=NOW() WHERE receipt_number=@Num",
                                        new { Total = cost, Num = rNum });

                                Message = $"Receipt registered and transport request {rNum} marked as Closed & Billed!";
                            }
                        }
                    }
                    catch (Exception ex)
                    {
                        Console.WriteLine($"[RegisterReceipt] Finalize transport error: {ex.Message}");
                    }
                }

                // ── Finalize transport_request directly (new transport approval path) ──
                if (FromApproval == "true" && ApprovedRequestId.HasValue && ApprovedRequestId > 0)
                {
                    try
                    {
                        using var conn3 = new MySqlConnection(_connectionString);
                        decimal cost = Kilogram * Price;
                        var txn = $"TXN-{DateTime.Now:yyyyMMddHHmmss}";
                        var staffIdVal2 = HttpContext.Session.GetInt32("UserId") ?? 0;
                        conn3.Execute(@"
                            UPDATE transport_requests
                            SET status='StaffApproved',
                                transport_cost=@Cost,
                                staff_id=@StaffId,
                                staff_name=@StaffName,
                                staff_action_at=NOW(),
                                transaction_number=COALESCE(NULLIF(transaction_number,''), @Txn),
                                updated_at=NOW()
                            WHERE id=@Id",
                            new { Cost = cost, StaffId = staffIdVal2, Txn = txn,
                                  StaffName = userName, Id = ApprovedRequestId.Value });

                        // Insert into monthly_receipts
                        var tr2 = conn3.QueryFirstOrDefault<dynamic>(
                            "SELECT request_number, pickup_location, destination FROM transport_requests WHERE id=@Id",
                            new { Id = ApprovedRequestId.Value });
                        if (tr2 != null)
                        {
                            string rNum2 = (string)tr2.request_number;
                            string src2  = $"Transport | {tr2.pickup_location} → {tr2.destination} | Driver: {driverName} | {Kilogram} KG | By {userName}";
                            var existing2 = conn3.QueryFirstOrDefault<int>(
                                "SELECT COUNT(*) FROM monthly_receipts WHERE receipt_number=@Num",
                                new { Num = rNum2 });
                            if (existing2 == 0)
                                conn3.Execute(@"
                                    INSERT INTO monthly_receipts
                                      (receipt_number, month, year, total_amount, paid_amount,
                                       balance, status, source, created_at, updated_at)
                                    VALUES (@Num, @Month, @Year, @Total, @Total, 0, 'Billed', @Source, NOW(), NOW())",
                                    new { Num = rNum2, Month = DateTime.Now.ToString("MMMM"),
                                          Year = DateTime.Now.Year, Total = cost, Source = src2 });
                            else
                                conn3.Execute(
                                    "UPDATE monthly_receipts SET status='Billed', total_amount=@Total, paid_amount=@Total, updated_at=NOW() WHERE receipt_number=@Num",
                                    new { Total = cost, Num = rNum2 });

                            Message = $"Receipt registered and transport request {rNum2} marked as Closed & Billed (TXN: {txn})!";
                        }
                    }
                    catch (Exception ex)
                    {
                        Console.WriteLine($"[RegisterReceipt] Finalize transport (direct) error: {ex.Message}");
                    }
                }

                var sysSettings = Services.SystemSettingsHelper.GetSubmissionAndLandfillSettings(connection);
                if (Date != default && Services.SystemSettingsHelper.IsLateSubmission(Date, DateTime.Today, sysSettings.ReceiptClosingDayOfMonth))
                {
                    Message += $" Note: Receipt date ({Date:yyyy-MM-dd}) is after the monthly closing day ({sysSettings.ReceiptClosingDayOfMonth}); late submission penalty ({sysSettings.LateSubmissionPenaltyPct:0.##}% / {sysSettings.LateSubmissionPenaltyEtb:0.##} ETB) applies.";
                }

                // Reset form fields
                WeredaId = 0;
                MahberatId = 0;
                VehicleId = 0;
                DriverId = 0;
                TimeString = "";
                Date = default;
                Kilogram = 0;
                Price = 0;
                EditId = 0;

                if (FromApproval == "true")
                {
                    return RedirectToPage("/Dashboard/Staff/Approvals", new { tab = "history" });
                }
                EditMode = null;
            }
            catch (Exception ex)
            {
                Message = $"Error registering receipt: {ex.Message}";
                IsSuccess = false;
            }

            LoadData();
            LoadDefaults();
            return Page();
        }

        public IActionResult OnGetEdit()
        {
            var userName = HttpContext.Session.GetString("UserName");
            var userRole = HttpContext.Session.GetString("UserRole");

            if (string.IsNullOrEmpty(userName) || !RoleHelper.IsStaffRole(userRole))
                return RedirectToPage("/Login");

            if (EditId <= 0)
                return RedirectToPage("/Dashboard/Staff/RegisterReceipt");

            try
            {
                using var connection = new MySqlConnection(_connectionString);

                var receipt = connection.QueryFirstOrDefault(@"
                    SELECT id, wereda_id, mahberat_id, vehicle_id, driver_id,
                           receipt_time, receipt_date, kilogram, price, receipt_number,
                           COALESCE(image_url, '') AS image_url
                    FROM staff_receipts WHERE id = @Id",
                    new { Id = EditId });

                if (receipt == null)
                {
                    Message = "Receipt not found!";
                    IsSuccess = false;
                    LoadData();
                    LoadDefaults();
                    return Page();
                }

                // Pre-populate form fields safely (MySQL FLOAT maps to System.Single/Double)
                EditId = Convert.ToInt32(receipt.id);
                WeredaId = receipt.wereda_id != null ? Convert.ToInt32(receipt.wereda_id) : 0;
                MahberatId = receipt.mahberat_id != null ? Convert.ToInt32(receipt.mahberat_id) : 0;
                VehicleId = receipt.vehicle_id != null ? Convert.ToInt32(receipt.vehicle_id) : 0;
                DriverId = receipt.driver_id != null ? Convert.ToInt32(receipt.driver_id) : 0;
                if (receipt.receipt_time is TimeSpan ts)
                    TimeString = ts.ToString(@"hh\:mm");
                else
                    TimeString = Convert.ToString(receipt.receipt_time) ?? DateTime.Now.ToString("HH:mm");
                if (TimeString.Length > 5) TimeString = TimeString.Substring(0, 5);
                Date = receipt.receipt_date != null ? Convert.ToDateTime(receipt.receipt_date) : DateTime.Today;
                ReceiptNumber = Convert.ToString(receipt.receipt_number) ?? "";
                Kilogram = receipt.kilogram != null ? Convert.ToDecimal(receipt.kilogram) : 0m;
                Price = receipt.price != null ? Convert.ToDecimal(receipt.price) : 0m;
                var rawImg = Convert.ToString(receipt.image_url) ?? "";
                if (!string.IsNullOrWhiteSpace(rawImg))
                {
                    var firstImg = rawImg.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)[0];
                    var uIdx = firstImg.IndexOf("/uploads/", StringComparison.OrdinalIgnoreCase);
                    ExistingImageUrl = uIdx >= 0 ? firstImg.Substring(uIdx) : firstImg;
                }
                EditMode = "true";
            }
            catch (Exception ex)
            {
                Message = $"Error loading receipt for edit: {ex.Message}";
                IsSuccess = false;
            }

            LoadData();
            LoadDefaults();
            return Page();
        }

        public async Task<IActionResult> OnPostUpdateAsync()
        {
            var userName = HttpContext.Session.GetString("UserName");
            var userRole = HttpContext.Session.GetString("UserRole");

            if (string.IsNullOrEmpty(userName) || !RoleHelper.IsStaffRole(userRole))
                return RedirectToPage("/Login");

            if (!ModelState.IsValid)
            {
                LoadData();
                EditMode = "true";
                return Page();
            }

            if (EditId <= 0)
            {
                Message = "Invalid receipt ID for update!";
                IsSuccess = false;
                LoadData();
                return Page();
            }

            try
            {
                // Parse time string to TimeSpan
                TimeSpan receiptTime = TimeSpan.Zero;
                if (!string.IsNullOrEmpty(TimeString))
                {
                    if (TimeSpan.TryParse(TimeString, out var parsedTime))
                    {
                        receiptTime = parsedTime;
                    }
                }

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

                // Look up names from IDs
                var weredaName = GetWeredaName(WeredaId);
                var mahberatName = GetMahberatName(MahberatId);
                var plateNumber = GetPlateNumber(VehicleId);
                var driverName = GetDriverName(DriverId);

                using var connection = new MySqlConnection(_connectionString);

                var sql = imageUrl != null
                    ? @"UPDATE staff_receipts SET 
                          wereda_id = @WeredaId,
                          wereda_name = @WeredaName,
                          mahberat_id = @MahberatId,
                          mahberat_name = @MahberatName,
                          vehicle_id = @VehicleId,
                          plate_number = @PlateNumber,
                          driver_id = @DriverId,
                          driver_name = @DriverName,
                          receipt_time = @ReceiptTime,
                          receipt_date = @Date,
                          kilogram = @Kilogram,
                          price = @Price,
                          total_price = @TotalPrice,
                          receipt_number = @ReceiptNum,
                          image_url = @ImageUrl,
                          status = CASE WHEN status = 'Billed' THEN 'Approved' ELSE status END,
                          updated_at = NOW()
                      WHERE id = @EditId"
                    : @"UPDATE staff_receipts SET 
                          wereda_id = @WeredaId,
                          wereda_name = @WeredaName,
                          mahberat_id = @MahberatId,
                          mahberat_name = @MahberatName,
                          vehicle_id = @VehicleId,
                          plate_number = @PlateNumber,
                          driver_id = @DriverId,
                          driver_name = @DriverName,
                          receipt_time = @ReceiptTime,
                          receipt_date = @Date,
                          kilogram = @Kilogram,
                          price = @Price,
                          total_price = @TotalPrice,
                          receipt_number = @ReceiptNum,
                          status = CASE WHEN status = 'Billed' THEN 'Approved' ELSE status END,
                          updated_at = NOW()
                      WHERE id = @EditId";

                var rowsAffected = connection.Execute(sql,
                    new
                    {
                        EditId,
                        WeredaId,
                        WeredaName = weredaName,
                        MahberatId,
                        MahberatName = mahberatName,
                        VehicleId,
                        PlateNumber = plateNumber,
                        DriverId,
                        DriverName = driverName,
                        ReceiptTime = receiptTime,
                        Date,
                        Kilogram,
                        Price,
                        TotalPrice  = Math.Round(Kilogram * Price, 2),
                        ReceiptNum = string.IsNullOrWhiteSpace(ReceiptNumber)
                            ? $"RCP-{DateTime.Now:yyyy}-{DateTime.Now:MMdd}-{new Random().Next(1000,9999)}"
                            : ReceiptNumber.Trim(),
                        ImageUrl = imageUrl
                    });

                if (rowsAffected > 0)
                {
                    Message = "Receipt updated successfully!";
                    IsSuccess = true;
                }
                else
                {
                    Message = "Receipt not found or no changes made.";
                    IsSuccess = false;
                }

                var sysSettings = Services.SystemSettingsHelper.GetSubmissionAndLandfillSettings(connection);
                if (Date != default && Services.SystemSettingsHelper.IsLateSubmission(Date, DateTime.Today, sysSettings.ReceiptClosingDayOfMonth))
                {
                    Message += $" Note: Receipt date ({Date:yyyy-MM-dd}) is after the monthly closing day ({sysSettings.ReceiptClosingDayOfMonth}); late submission penalty ({sysSettings.LateSubmissionPenaltyPct:0.##}% / {sysSettings.LateSubmissionPenaltyEtb:0.##} ETB) applies.";
                }

                // Reset form fields
                WeredaId = 0;
                MahberatId = 0;
                VehicleId = 0;
                DriverId = 0;
                TimeString = "";
                Date = default;
                Kilogram = 0;
                Price = 0;
                EditId = 0;

                if (FromApproval == "true")
                {
                    return RedirectToPage("/Dashboard/Staff/Approvals", new { tab = "history" });
                }
                EditMode = null;
            }
            catch (Exception ex)
            {
                Message = $"Error updating receipt: {ex.Message}";
                IsSuccess = false;
            }

            LoadData();
            return Page();
        }

        public IActionResult OnPostDelete(int id)
        {
            var userName = HttpContext.Session.GetString("UserName");
            var userRole = HttpContext.Session.GetString("UserRole");

            if (string.IsNullOrEmpty(userName) || !RoleHelper.IsStaffRole(userRole))
                return RedirectToPage("/Login");

            if (id <= 0)
            {
                Message = "Invalid receipt ID!";
                IsSuccess = false;
                LoadData();
                return Page();
            }

            try
            {
                using var connection = new MySqlConnection(_connectionString);

                var rowsAffected = connection.Execute(
                    "DELETE FROM staff_receipts WHERE id = @Id",
                    new { Id = id });

                if (rowsAffected > 0)
                {
                    Message = "Receipt deleted successfully!";
                    IsSuccess = true;
                }
                else
                {
                    Message = "Receipt not found.";
                    IsSuccess = false;
                }
            }
            catch (Exception ex)
            {
                Message = $"Error deleting receipt: {ex.Message}";
                IsSuccess = false;
            }

            LoadData();
            return Page();
        }

        public async Task<IActionResult> OnPostGenerateBillAsync(int[] selectedReceipts)
        {
            var userName = HttpContext.Session.GetString("UserName");
            var userRole = HttpContext.Session.GetString("UserRole");

            if (string.IsNullOrEmpty(userName) || !RoleHelper.IsStaffRole(userRole))
                return RedirectToPage("/Login");

            if (selectedReceipts == null || selectedReceipts.Length == 0)
            {
                Message = "Please select at least one receipt to generate a bill.";
                IsSuccess = false;
                LoadData();
                return Page();
            }

            try
            {
                using var connection = new MySqlConnection(_connectionString);
                var ids = string.Join(",", selectedReceipts);

                // Redirect to the new Invoice page passing the IDs and Type
                // Database update to 'Billed' will happen on the invoice page upon confirmation
                return RedirectToPage("/Dashboard/Staff/Invoice", new { ids = ids, type = "Mahberat" });
            }
            catch (Exception ex)
            {
                Message = $"Error generating bill: {ex.Message}";
                IsSuccess = false;
            }

            LoadData();
            return Page();
        }

        // ── GET: Return unbilled receipts as JSON for the Close/Bill modal ──
        public async Task<IActionResult> OnGetUnbilledReceiptsAsync(
            string closeType, string closeStartDate, string closeEndDate)
        {
            var userRole = HttpContext.Session.GetString("UserRole");
            if (!RoleHelper.IsStaffRole(userRole))
                return new JsonResult(Array.Empty<object>());

            DateTime start = DateTime.TryParse(closeStartDate, out var sd)
                ? sd : DateTime.Now.AddMonths(-1);
            DateTime end   = DateTime.TryParse(closeEndDate, out var ed)
                ? ed : DateTime.Now;

            var results = new List<object>();

            try
            {
                using var conn = new MySqlConnection(_connectionString);

                // Fetch the configured price per KG once — used as fallback when total_price is 0
                var pricePerKg = await conn.QueryFirstOrDefaultAsync<decimal>(
                    "SELECT COALESCE(setting_value, '1.40') FROM system_settings WHERE setting_key = 'price_per_kg' LIMIT 1");
                if (pricePerKg <= 0) pricePerKg = 1.40m;

                // Mahberat (staff_receipts)
                if (closeType == "all" || closeType == "Mahberat")
                {
                    var rows = await conn.QueryAsync<dynamic>(
                        @"SELECT id, receipt_number, mahberat_name AS name, wereda_name AS wereda,
                                 driver_name AS driver, plate_number AS plate,
                                 DATE_FORMAT(receipt_date,'%Y-%m-%d') AS date,
                                 kilogram AS kg,
                                 ROUND(kilogram * @Rate, 2) AS amount
                          FROM staff_receipts
                          WHERE status IN ('Registered','Approved','Pending')
                            AND receipt_date BETWEEN @S AND @E",
                        new { S = start, E = end, Rate = pricePerKg });
                    foreach (var r in rows)
                        results.Add(new {
                            id=(int)r.id, type="Mahberat",
                            name=(string?)r.name??"—", wereda=(string?)r.wereda??"",
                            driver=(string?)r.driver??"", plate=(string?)r.plate??"",
                            date=(string?)r.date??"", kg=(decimal)(r.kg??0m),
                            amount=(decimal)(r.amount??0m)
                        });
                }

                // Outsource
                if (closeType == "all" || closeType == "Outsource")
                {
                    var rows = await conn.QueryAsync<dynamic>(
                        @"SELECT id, receipt_number, company_name AS name,
                                 wereda_name AS wereda, driver_name AS driver,
                                 plate_number AS plate,
                                 DATE_FORMAT(receipt_date,'%Y-%m-%d') AS date,
                                 kilogram AS kg,
                                 (kilogram*price) AS amount
                          FROM outsource_receipts
                          WHERE status IN ('Registered','Approved','Pending')
                            AND receipt_date BETWEEN @S AND @E",
                        new { S = start, E = end });
                    foreach (var r in rows)
                        results.Add(new {
                            id=(int)r.id, type="Outsource",
                            name=(string?)r.name??"—", wereda=(string?)r.wereda??"",
                            driver=(string?)r.driver??"", plate=(string?)r.plate??"",
                            date=(string?)r.date??"", kg=(decimal)(r.kg??0m),
                            amount=(decimal)(r.amount??0m)
                        });
                }

                // Private Company
                if (closeType == "all" || closeType == "Private")
                {
                    var rows = await conn.QueryAsync<dynamic>(
                        @"SELECT id, receipt_number, company_name AS name,
                                 wereda_name AS wereda, driver_name AS driver,
                                 plate_number AS plate,
                                 DATE_FORMAT(receipt_date,'%Y-%m-%d') AS date,
                                 kilogram AS kg,
                                 COALESCE(NULLIF(total_amount,0), kilogram*price) AS amount
                          FROM private_company_receipts
                          WHERE status IN ('Registered','Approved','Pending')
                            AND receipt_date BETWEEN @S AND @E",
                        new { S = start, E = end });
                    foreach (var r in rows)
                        results.Add(new {
                            id=(int)r.id, type="Private",
                            name=(string?)r.name??"—", wereda=(string?)r.wereda??"",
                            driver=(string?)r.driver??"", plate=(string?)r.plate??"",
                            date=(string?)r.date??"", kg=(decimal)(r.kg??0m),
                            amount=(decimal)(r.amount??0m)
                        });
                }

                // Transport
                if (closeType == "all" || closeType == "Transport")
                {
                    var rows = await conn.QueryAsync<dynamic>(
                        @"SELECT id, '' AS receipt_number,
                                 COALESCE(mahberat_user_name, mahberat_name, '') AS name,
                                 '' AS wereda, driver_name AS driver,
                                 vehicle_plate AS plate,
                                 DATE_FORMAT(requested_date,'%Y-%m-%d') AS date,
                                 0 AS kg, transport_cost AS amount
                          FROM transport_requests
                          WHERE status='StaffApproved'
                            AND DATE(requested_date) BETWEEN @S AND @E",
                        new { S = start, E = end });
                    foreach (var r in rows)
                        results.Add(new {
                            id=(int)r.id, type="Transport",
                            name=(string?)r.name??"—", wereda="",
                            driver=(string?)r.driver??"", plate=(string?)r.plate??"",
                            date=(string?)r.date??"", kg=0m,
                            amount=(decimal)(r.amount??0m)
                        });
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[UnbilledReceipts] {ex.Message}");
            }

            return new JsonResult(results);
        }

        // ── POST: Bill individually-selected receipts (from modal) ───────────
        public async Task<IActionResult> OnPostCloseAllAsync(
            string closeType, string closeStartDate, string closeEndDate,
            List<string>? selectedIds)
        {
            var userName = HttpContext.Session.GetString("UserName");
            var userRole = HttpContext.Session.GetString("UserRole");
            if (string.IsNullOrEmpty(userName) || !RoleHelper.IsStaffRole(userRole))
                return RedirectToPage("/Login");

            // If specific IDs were sent, bill only those
            if (selectedIds != null && selectedIds.Count > 0)
            {
                try
                {
                    using var conn = new MySqlConnection(_connectionString);
                    var mahIds = new List<int>(); var outIds = new List<int>();
                    var priIds = new List<int>(); var trpIds = new List<int>();

                    foreach (var entry in selectedIds)
                    {
                        var parts = entry.Split('|');
                        if (parts.Length < 2 || !int.TryParse(parts[0], out var idVal)) continue;
                        switch (parts[1])
                        {
                            case "Mahberat":  mahIds.Add(idVal); break;
                            case "Outsource": outIds.Add(idVal); break;
                            case "Private":   priIds.Add(idVal); break;
                            case "Transport": trpIds.Add(idVal); break;
                        }
                    }

                    int total = 0;
                    if (mahIds.Count > 0) total += conn.Execute(
                        "UPDATE staff_receipts SET status='Billed',approved_by=@By,approved_at=NOW() WHERE id IN @Ids",
                        new { By=userName, Ids=mahIds });
                    if (outIds.Count > 0) total += conn.Execute(
                        "UPDATE outsource_receipts SET status='Billed',approved_by=@By,approved_at=NOW() WHERE id IN @Ids",
                        new { By=userName, Ids=outIds });
                    if (priIds.Count > 0) total += conn.Execute(
                        "UPDATE private_company_receipts SET status='Billed',approved_by=@By,approved_at=NOW() WHERE id IN @Ids",
                        new { By=userName, Ids=priIds });
                    if (trpIds.Count > 0) total += conn.Execute(
                        "UPDATE transport_requests SET status='Closed',paid_at=NOW(),closed_at=NOW(),finance_staff_name=@By,staff_action_at=NOW() WHERE id IN @Ids",
                        new { By=userName, Ids=trpIds });

                    Message = $"✓ {total} receipt(s) billed successfully.";
                    IsSuccess = true;
                }
                catch (Exception ex) { Message = $"Error: {ex.Message}"; IsSuccess = false; }
                LoadData(); return Page();
            }

            // Fallback: bill all by type + date range
            try
            {
                using var conn = new MySqlConnection(_connectionString);
                DateTime startDate = DateTime.TryParse(closeStartDate, out var sd2) ? sd2 : DateTime.Now.AddMonths(-1);
                DateTime endDate   = DateTime.TryParse(closeEndDate,   out var ed2) ? ed2 : DateTime.Now;
                int mah=0, out2=0, pri=0, trp=0;

                if (closeType == "all" || closeType == "Mahberat")
                    mah = conn.Execute("UPDATE staff_receipts SET status='Billed',approved_by=@By,approved_at=NOW() WHERE status IN ('Registered','Approved','Pending') AND receipt_date BETWEEN @S AND @E", new{By=userName,S=startDate,E=endDate});
                if (closeType == "all" || closeType == "Outsource")
                    out2 = conn.Execute("UPDATE outsource_receipts SET status='Billed',approved_by=@By,approved_at=NOW() WHERE status IN ('Registered','Approved','Pending') AND receipt_date BETWEEN @S AND @E", new{By=userName,S=startDate,E=endDate});
                if (closeType == "all" || closeType == "Private")
                    pri = conn.Execute("UPDATE private_company_receipts SET status='Billed',approved_by=@By,approved_at=NOW() WHERE status IN ('Registered','Approved','Pending') AND receipt_date BETWEEN @S AND @E", new{By=userName,S=startDate,E=endDate});
                if (closeType == "all" || closeType == "Transport")
                    trp = conn.Execute("UPDATE transport_requests SET status='Closed',paid_at=NOW(),closed_at=NOW(),finance_staff_name=@By,staff_action_at=NOW() WHERE status='StaffApproved' AND DATE(request_date) BETWEEN @S AND @E", new{By=userName,S=startDate,E=endDate});

                Message = $"✓ {mah+out2+pri+trp} receipts billed: {mah} Mahberat, {out2} Outsource, {pri} Private, {trp} Transport";
                IsSuccess = true;
            }
            catch (Exception ex) { Message = $"Error: {ex.Message}"; IsSuccess = false; }

            LoadData(); return Page();
        }

        public async Task<IActionResult> OnPostMarkPaidAsync(int id)
        {
            var userName = HttpContext.Session.GetString("UserName");
            var userRole = HttpContext.Session.GetString("UserRole");

            if (string.IsNullOrEmpty(userName) || !RoleHelper.IsStaffRole(userRole))
                return RedirectToPage("/Login");

            if (id <= 0)
            {
                Message = "Invalid receipt ID.";
                IsSuccess = false;
                LoadData();
                return Page();
            }

            try
            {
                using var connection = new MySqlConnection(_connectionString);
                var rows = await connection.ExecuteAsync(
                    @"UPDATE staff_receipts
                      SET status = 'Paid',
                          approved_by = COALESCE(NULLIF(approved_by, ''), @By),
                          approved_at = COALESCE(approved_at, NOW()),
                          updated_at = NOW()
                      WHERE id = @Id AND status IN ('Approved', 'Billed')",
                    new { Id = id, By = userName });

                if (rows > 0)
                {
                    Message = $"Receipt #{id} marked as Paid successfully.";
                    IsSuccess = true;
                }
                else
                {
                    Message = "Receipt not found or was not in Approved status.";
                    IsSuccess = false;
                }
            }
            catch (Exception ex)
            {
                Message = $"Error marking as paid: {ex.Message}";
                IsSuccess = false;
            }

            LoadData();
            return Page();
        }

        public async Task<IActionResult> OnPostPayAsync(int id)
        {
            var userName = HttpContext.Session.GetString("UserName");
            var userRole = HttpContext.Session.GetString("UserRole");

            if (string.IsNullOrEmpty(userName) || !RoleHelper.IsStaffRole(userRole))
                return RedirectToPage("/Login");

            if (id <= 0)
            {
                Message = "Invalid receipt ID.";
                IsSuccess = false;
                LoadData();
                return Page();
            }

            try
            {
                using var connection = new MySqlConnection(_connectionString);
                // Sub-city Finance is the final step — mark the request as Closed immediately.
                await connection.ExecuteAsync(
                    "UPDATE staff_receipts SET status = 'Closed', updated_at = NOW() WHERE id = @Id",
                    new { Id = id });
                Message = "Receipt marked as Closed — payment complete.";
                IsSuccess = true;
            }
            catch (Exception ex)
            {
                Message = $"Error marking as closed: {ex.Message}";
                IsSuccess = false;
            }

            LoadData();
            return Page();
        }

        public async Task<IActionResult> OnPostBillReceiptAsync(int id)
        {
            var userName = HttpContext.Session.GetString("UserName");
            var userRole = HttpContext.Session.GetString("UserRole");
            if (string.IsNullOrEmpty(userName) || !RoleHelper.IsStaffRole(userRole))
                return RedirectToPage("/Login");

            using var conn = new MySqlConnection(_connectionString);
            int updated = await conn.ExecuteAsync(
                "UPDATE staff_receipts SET status = 'Billed', updated_at = NOW() WHERE id = @Id AND status = 'Approved'",
                new { Id = id });
            try
            {
                await conn.ExecuteAsync(
                    "UPDATE transport_requests SET status = 'Billed', updated_at = NOW() WHERE id IN (SELECT transport_request_id FROM staff_receipts WHERE id = @Id AND transport_request_id IS NOT NULL AND transport_request_id > 0)",
                    new { Id = id });
            }
            catch { }

            if (updated > 0)
            {
                TempData["PaymentMessage"] = $"Receipt #{id} billed and sent to Financial → Mahberat Payment.";
                return RedirectToPage("/Dashboard/Staff/MahberatPayment");
            }
            Message = "Receipt must be Approved before billing.";
            IsSuccess = false;
            LoadData(); LoadDefaults();
            return Page();
        }

        public async Task<IActionResult> OnPostBillSelectedAsync(string ids)
        {
            var userName = HttpContext.Session.GetString("UserName");
            var userRole = HttpContext.Session.GetString("UserRole");
            if (string.IsNullOrEmpty(userName) || !RoleHelper.IsStaffRole(userRole))
                return RedirectToPage("/Login");

            var idList = (ids ?? "").Split(',').Select(s => s.Trim()).Where(s => int.TryParse(s, out _)).Select(int.Parse).ToList();
            if (!idList.Any()) { Message = "No receipts selected."; IsSuccess = false; LoadData(); LoadDefaults(); return Page(); }

            using var conn = new MySqlConnection(_connectionString);
            int updated = await conn.ExecuteAsync(
                "UPDATE staff_receipts SET status = 'Billed', updated_at = NOW() WHERE id IN @Ids AND status = 'Approved'",
                new { Ids = idList });
            try
            {
                await conn.ExecuteAsync(
                    "UPDATE transport_requests SET status = 'Billed', updated_at = NOW() WHERE id IN (SELECT transport_request_id FROM staff_receipts WHERE id IN @Ids AND transport_request_id IS NOT NULL AND transport_request_id > 0)",
                    new { Ids = idList });
            }
            catch { }

            if (updated > 0)
            {
                TempData["PaymentMessage"] = $"{updated} receipt(s) billed and sent to Financial → Mahberat Payment.";
                return RedirectToPage("/Dashboard/Staff/MahberatPayment");
            }
            Message = "No Approved receipts selected to bill.";
            IsSuccess = false;
            LoadData(); LoadDefaults();
            return Page();
        }

        public async Task<IActionResult> OnPostPaySelectedAsync(string ids)
        {
            var userName = HttpContext.Session.GetString("UserName");
            var userRole = HttpContext.Session.GetString("UserRole");
            if (string.IsNullOrEmpty(userName) || !RoleHelper.IsStaffRole(userRole))
                return RedirectToPage("/Login");

            var idList = (ids ?? "").Split(',').Select(s => s.Trim()).Where(s => int.TryParse(s, out _)).Select(int.Parse).ToList();
            if (!idList.Any()) { Message = "No receipts selected."; IsSuccess = false; LoadData(); LoadDefaults(); return Page(); }

            using var conn = new MySqlConnection(_connectionString);
            int updated = await conn.ExecuteAsync(
                "UPDATE staff_receipts SET status = 'Paid', updated_at = NOW() WHERE id IN @Ids AND status IN ('Approved', 'Billed')",
                new { Ids = idList });
            Message = updated > 0 ? $"{updated} receipt(s) marked as Paid." : "No Approved receipts selected.";
            IsSuccess = updated > 0;
            LoadData(); LoadDefaults();
            return Page();
        }

        public async Task<IActionResult> OnPostCloseSelectedAsync(string ids)
        {
            var userName = HttpContext.Session.GetString("UserName");
            var userRole = HttpContext.Session.GetString("UserRole");
            if (string.IsNullOrEmpty(userName) || !RoleHelper.IsStaffRole(userRole))
                return RedirectToPage("/Login");

            var idList = (ids ?? "").Split(',').Select(s => s.Trim()).Where(s => int.TryParse(s, out _)).Select(int.Parse).ToList();
            if (!idList.Any()) { Message = "No receipts selected."; IsSuccess = false; LoadData(); LoadDefaults(); return Page(); }

            using var conn = new MySqlConnection(_connectionString);
            int updated = await conn.ExecuteAsync(
                "UPDATE staff_receipts SET status = 'Closed', updated_at = NOW() WHERE id IN @Ids AND status IN ('Paid')",
                new { Ids = idList });
            await conn.ExecuteAsync(@"
                UPDATE transport_requests tr
                INNER JOIN staff_receipts sr ON sr.transport_request_id = tr.id
                SET tr.status = 'Closed', tr.paid_at = COALESCE(tr.paid_at, NOW()), tr.closed_at = NOW(), tr.updated_at = NOW()
                WHERE sr.id IN @Ids", new { Ids = idList });

            Message = updated > 0 ? $"{updated} receipt(s) closed successfully." : "No Paid receipts selected to close.";
            IsSuccess = updated > 0;
            LoadData(); LoadDefaults();
            return Page();
        }

        public async Task<IActionResult> OnPostSaveFeesAsync([FromForm] decimal penaltyFeePct, [FromForm] decimal serviceFeePct, [FromForm] decimal penaltyEtb)
        {
            var userRole = HttpContext.Session.GetString("UserRole");
            if (!RoleHelper.IsStaffRole(userRole))
                return new JsonResult(new { success = false, message = "Unauthorized" });

            using var conn = new MySqlConnection(_connectionString);
            var inv = System.Globalization.CultureInfo.InvariantCulture;
            await conn.ExecuteAsync(@"
                INSERT INTO system_settings (setting_key, setting_value) VALUES ('Mahberat_PenaltyFeePct', @V1) ON DUPLICATE KEY UPDATE setting_value = @V1;
                INSERT INTO system_settings (setting_key, setting_value) VALUES ('Mahberat_ServiceFeePct', @V2) ON DUPLICATE KEY UPDATE setting_value = @V2;
                INSERT INTO system_settings (setting_key, setting_value) VALUES ('Mahberat_PenaltyEtb', @V3) ON DUPLICATE KEY UPDATE setting_value = @V3;",
                new { V1 = penaltyFeePct.ToString(inv), V2 = serviceFeePct.ToString(inv), V3 = penaltyEtb.ToString(inv) });

            return new JsonResult(new { success = true });
        }

        private string GetWeredaName(int weredaId)
        {
            if (weredaId <= 0) return "";
            try
            {
                using var connection = new MySqlConnection(_connectionString);
                return connection.QueryFirstOrDefault<string>(
                    "SELECT name FROM weredas WHERE id = @Id",
                    new { Id = weredaId }) ?? "";
            }
            catch
            {
                return "";
            }
        }

        private string GetMahberatName(int mahberatId)
        {
            if (mahberatId <= 0) return "";
            try
            {
                using var connection = new MySqlConnection(_connectionString);
                return connection.QueryFirstOrDefault<string>(
                    "SELECT name FROM mahberats WHERE id = @Id",
                    new { Id = mahberatId }) ?? "";
            }
            catch
            {
                return "";
            }
        }

        private string GetPlateNumber(int vehicleId)
        {
            if (vehicleId <= 0) return "";
            try
            {
                using var connection = new MySqlConnection(_connectionString);
                return connection.QueryFirstOrDefault<string>(
                    "SELECT plate_number FROM vehicles WHERE id = @Id",
                    new { Id = vehicleId }) ?? "";
            }
            catch
            {
                return "";
            }
        }

        private string GetDriverName(int driverId)
        {
            if (driverId <= 0) return "";
            try
            {
                using var connection = new MySqlConnection(_connectionString);
                var name = connection.QueryFirstOrDefault<string>(
                    "SELECT full_name FROM drivers WHERE id = @Id",
                    new { Id = driverId });
                if (string.IsNullOrWhiteSpace(name))
                {
                    name = connection.QueryFirstOrDefault<string>(
                        $@"SELECT name FROM users 
                           WHERE id = @Id 
                             AND (role IN ({RoleHelper.DriverRolesSqlIn}) OR LOWER(role) = 'driver' OR LOWER(role) LIKE '%driver%')",
                        new { Id = driverId });
                }
                return name ?? "";
            }
            catch
            {
                return "";
            }
        }

        private void LoadDefaults()
        {
            try
            {
                using var conn = new MySqlConnection(_connectionString);

                // system_settings table may not exist yet — ignore errors
                try
                {
                    var priceVal = conn.QueryFirstOrDefault<string>(
                        "SELECT setting_value FROM system_settings WHERE setting_key = 'DefaultPricePerKg'");
                    if (priceVal != null && decimal.TryParse(priceVal, out var p))
                        DefaultPricePerKg = p;

                    var kgVal = conn.QueryFirstOrDefault<string>(
                        "SELECT setting_value FROM system_settings WHERE setting_key = 'DefaultKg'");
                    if (kgVal != null && decimal.TryParse(kgVal, out var k))
                        DefaultKg = k;

                    var pf = conn.QueryFirstOrDefault<string>("SELECT setting_value FROM system_settings WHERE setting_key = 'Mahberat_PenaltyFeePct'");
                    if (decimal.TryParse(pf, System.Globalization.NumberStyles.Any, System.Globalization.CultureInfo.InvariantCulture, out var pfVal)) SavedPenaltyFeePct = pfVal;
                    var sf = conn.QueryFirstOrDefault<string>("SELECT setting_value FROM system_settings WHERE setting_key = 'Mahberat_ServiceFeePct'");
                    if (decimal.TryParse(sf, System.Globalization.NumberStyles.Any, System.Globalization.CultureInfo.InvariantCulture, out var sfVal)) SavedServiceFeePct = sfVal;
                    var pe = conn.QueryFirstOrDefault<string>("SELECT setting_value FROM system_settings WHERE setting_key = 'Mahberat_PenaltyEtb'");
                    if (decimal.TryParse(pe, System.Globalization.NumberStyles.Any, System.Globalization.CultureInfo.InvariantCulture, out var peVal)) SavedPenaltyEtb = peVal;
                }
                catch { /* table doesn't exist yet */ }
            }
            catch { /* ignore */ }
        }

        private void LoadData()
        {
            try
            {
                using var connection = new MySqlConnection(_connectionString);

                var weredas = connection.Query<Wereda>(@"
                    SELECT id AS Id, name AS Name, description AS Description,
                           subcity AS Subcity, is_active AS IsActive,
                           created_at AS CreatedAt, updated_at AS UpdatedAt
                    FROM weredas WHERE is_active = 1 ORDER BY name ASC").ToList();

                var mahberats = connection.Query<Mahberat>(@"
                    SELECT id AS Id, name AS Name, wereda_id AS WeredaId,
                           wereda_name AS WeredaName, contact_person AS ContactPerson,
                           phone AS Phone, email AS Email, address AS Address,
                           is_active AS IsActive, created_at AS CreatedAt,
                           updated_at AS UpdatedAt
                    FROM mahberats WHERE is_active = 1 ORDER BY name ASC").ToList();

                var mahberatVehicles = connection.Query<Vehicle>(@"
                    SELECT id AS Id, plate_number AS PlateNumber,
                           vehicle_type AS VehicleType, model AS Model,
                           color AS Color, driver_id AS DriverId,
                           driver_name AS DriverName, status AS Status,
                           created_at AS CreatedAt, updated_at AS UpdatedAt
                    FROM vehicles 
                    WHERE (LOWER(COALESCE(vehicle_category, '')) NOT IN ('outsource', 'private'))
                      AND status IN ('Available', 'Assigned')
                    ORDER BY plate_number ASC").ToList();
                if (!mahberatVehicles.Any())
                {
                    mahberatVehicles = connection.Query<Vehicle>(@"
                        SELECT id AS Id, plate_number AS PlateNumber,
                               vehicle_type AS VehicleType, model AS Model,
                               color AS Color, driver_id AS DriverId,
                               driver_name AS DriverName, status AS Status,
                               created_at AS CreatedAt, updated_at AS UpdatedAt
                        FROM vehicles WHERE status IN ('Available', 'Assigned')
                        ORDER BY plate_number ASC").ToList();
                }
                var vehicles = mahberatVehicles;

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
                        WHERE (LOWER(COALESCE(driver_category, '')) NOT IN ('outsource', 'private')) 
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
                        WHERE (LOWER(role) IN ('driver', 'agency_driver') 
                               OR (LOWER(role) LIKE '%driver%' AND LOWER(role) NOT IN ('outsource_driver', 'outsource driver', 'private_driver', 'private driver', 'privatecompanyrep', 'private_company_rep')))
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

                Weredas = weredas;
                Mahberats = mahberats;
                Vehicles = vehicles;
                Drivers = drivers;

                ViewData["Weredas"] = weredas;
                ViewData["Mahberats"] = mahberats;
                ViewData["Vehicles"] = vehicles;
                ViewData["Drivers"] = drivers;

                Services.SystemSettingsHelper.EnsureEscalationColumnsAsync(connection).GetAwaiter().GetResult();

                // Load recent receipts with optional filters
                var query = @"SELECT sr.id, sr.wereda_name, sr.mahberat_name, sr.plate_number, sr.driver_name,
                                       sr.receipt_date, sr.receipt_time, sr.kilogram, sr.price,
                                       sr.kilogram * sr.price AS total_price, sr.status, sr.registered_at,
                                       sr.receipt_number,
                                       COALESCE(sr.is_late_submission, 0) AS is_late_submission,
                                       sr.mahberat_permission_letter,
                                       sr.approved_by,
                                       COALESCE(NULLIF(TRIM(sr.image_url), ''), NULLIF(TRIM(tr.receipt_photo_url), ''), '') AS image_url
                                FROM staff_receipts sr
                                LEFT JOIN transport_requests tr ON tr.id = sr.transport_request_id
                                WHERE sr.status IN ('Registered', 'Approved', 'Pending', 'Billed', 'Paid', 'Closed')";

                var parameters = new DynamicParameters();

                if (FilterWeredaId.HasValue && FilterWeredaId.Value > 0)
                {
                    query += " AND sr.wereda_id = @FilterWeredaId";
                    parameters.Add("FilterWeredaId", FilterWeredaId.Value);
                }

                if (FilterMahberatId.HasValue && FilterMahberatId.Value > 0)
                {
                    query += " AND sr.mahberat_id = @FilterMahberatId";
                    parameters.Add("FilterMahberatId", FilterMahberatId.Value);
                }

                if (!string.IsNullOrEmpty(FilterPlate))
                {
                    query += " AND sr.plate_number LIKE @FilterPlate";
                    parameters.Add("FilterPlate", $"%{FilterPlate}%");
                }

                if (FilterDriverId.HasValue && FilterDriverId.Value > 0)
                {
                    query += " AND sr.driver_id = @FilterDriverId";
                    parameters.Add("FilterDriverId", FilterDriverId.Value);
                }

                if (FilterStartDate.HasValue)
                {
                    query += " AND sr.receipt_date >= @FilterStartDate";
                    parameters.Add("FilterStartDate", FilterStartDate.Value);
                }

                if (FilterEndDate.HasValue)
                {
                    query += " AND sr.receipt_date <= @FilterEndDate";
                    parameters.Add("FilterEndDate", FilterEndDate.Value);
                }

                query += " ORDER BY sr.registered_at DESC";

                var receipts = connection.Query(query, parameters).ToList();
                RecentReceipts = receipts;
                BuildDriverGroups();
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[Receipt Load Error] {ex.Message}");
            }
        }
    }
}