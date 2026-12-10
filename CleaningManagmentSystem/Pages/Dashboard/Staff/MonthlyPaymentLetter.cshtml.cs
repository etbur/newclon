using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using MySqlConnector;
using System;
using System.Collections.Generic;
using System.Linq;

namespace CleaningManagmentSystem.Pages.Dashboard.Staff
{
    public class MonthlyPaymentLetterModel : PageModel
    {
        private readonly IConfiguration _configuration;

        public string FromDate { get; set; } = "";
        public string ToDate { get; set; } = "";
        public List<DriverPaymentSummary> DriverPayments { get; set; } = new();
        public decimal GrandTotalKg { get; set; }
        public decimal GrandTotalAmount { get; set; }
        public int TotalReceipts { get; set; }
        public decimal AverageRate { get; set; }

        public MonthlyPaymentLetterModel(IConfiguration configuration)
        {
            _configuration = configuration;
        }

        public IActionResult OnGet(string ids, string type, string fromDate, string toDate, string? typeMap)
        {
            FromDate = fromDate ?? DateTime.Now.ToString("yyyy-MM-dd");
            ToDate = toDate ?? DateTime.Now.ToString("yyyy-MM-dd");

            var idList = ids?.Split(',').Where(id => !string.IsNullOrWhiteSpace(id)).ToList() ?? new List<string>();
            if (!idList.Any())
                return RedirectToPage("/Dashboard/Staff/MonthlyClosing");

            // Decode per-ID type map sent by the backend redirect
            Dictionary<string, string>? perIdTypes = null;
            if (!string.IsNullOrWhiteSpace(typeMap))
            {
                try
                {
                    var decoded = Uri.UnescapeDataString(typeMap);
                    perIdTypes = System.Text.Json.JsonSerializer.Deserialize<Dictionary<string, string>>(decoded);
                }
                catch { /* ignore malformed map – fall back to type param */ }
            }

            LoadDriverPayments(idList, type ?? "all", perIdTypes);
            return Page();
        }

        private void LoadDriverPayments(List<string> ids, string receiptType,
                                        Dictionary<string, string>? perIdTypes = null)
        {
            var connectionString = _configuration.GetConnectionString("DefaultConnection");
            var driverData = new Dictionary<string, DriverPaymentSummary>();

            // When a per-ID type map is available, split the IDs by their actual type.
            // Otherwise fall back to the broad receiptType filter.
            List<string> IdsForType(string t) =>
                perIdTypes != null
                    ? ids.Where(id => perIdTypes.TryGetValue(id, out var v) && v == t).ToList()
                    : ids;

            using (var conn = new MySqlConnection(connectionString))
            {
                conn.Open();

                if (receiptType == "all" || receiptType == "mahberat")
                {
                    var subset = IdsForType("mahberat");
                    if (perIdTypes == null) subset = ids;   // no map → pass all, SQL filters by table
                    if (subset.Any()) LoadMahberatReceipts(conn, subset, driverData);
                }

                if (receiptType == "all" || receiptType == "outsource")
                {
                    var subset = IdsForType("outsource");
                    if (perIdTypes == null) subset = ids;
                    if (subset.Any()) LoadOutsourceReceipts(conn, subset, driverData);
                }

                if (receiptType == "all" || receiptType == "private")
                {
                    var subset = IdsForType("private");
                    if (perIdTypes == null) subset = ids;
                    if (subset.Any()) LoadPrivateReceipts(conn, subset, driverData);
                }

                if (receiptType == "all" || receiptType == "direct")
                {
                    var subset = IdsForType("direct");
                    if (perIdTypes == null) subset = ids;
                    if (subset.Any()) LoadDirectReceipts(conn, subset, driverData);
                }
            }

            DriverPayments    = driverData.Values.OrderByDescending(d => d.TotalAmount).ToList();
            GrandTotalKg      = DriverPayments.Sum(d => d.TotalKg);
            GrandTotalAmount  = DriverPayments.Sum(d => d.TotalAmount);
            TotalReceipts     = DriverPayments.Sum(d => d.Receipts.Count);
            AverageRate       = GrandTotalKg > 0 ? GrandTotalAmount / GrandTotalKg : 0;
        }

        private void LoadMahberatReceipts(MySqlConnection conn, List<string> ids, Dictionary<string, DriverPaymentSummary> driverData)
        {
            var idsParam = string.Join(",", ids.Select(id => $"'{id}'"));
            var sql = $@"
                SELECT id, receipt_number, receipt_date, driver_name, plate_number, 
                       wereda_name, mahberat_name, kilogram, price, total_price, status
                FROM staff_receipts 
                WHERE id IN ({idsParam})
                ORDER BY driver_name, receipt_date";

            using (var cmd = new MySqlCommand(sql, conn))
            using (var reader = cmd.ExecuteReader())
            {
                while (reader.Read())
                {
                    var driverName = reader["driver_name"]?.ToString() ?? "Unknown Driver";
                    var receipt = new ReceiptDetail
                    {
                        ReceiptNumber = reader["receipt_number"]?.ToString() ?? "",
                        ReceiptDate = reader["receipt_date"] as DateTime?,
                        PlateNumber = reader["plate_number"]?.ToString() ?? "",
                        Location = $"{reader["wereda_name"]} - {reader["mahberat_name"]}",
                        Kilogram = Convert.ToDecimal(reader["kilogram"] ?? 0),
                        Price = Convert.ToDecimal(reader["price"] ?? 0),
                        TotalPrice = Convert.ToDecimal(reader["total_price"] ?? 0),
                        Type = "Mahberat",
                        Status = reader["status"]?.ToString() ?? ""
                    };

                    AddReceiptToDriver(driverData, driverName, receipt, "Mahberat");
                }
            }
        }

        private void LoadOutsourceReceipts(MySqlConnection conn, List<string> ids, Dictionary<string, DriverPaymentSummary> driverData)
        {
            var idsParam = string.Join(",", ids.Select(id => $"'{id}'"));
            var sql = $@"
                SELECT id, receipt_number, receipt_date, driver_name, plate_number, 
                       wereda_name, company_name, kilogram, price, status
                FROM outsource_receipts 
                WHERE id IN ({idsParam})
                ORDER BY driver_name, receipt_date";

            using (var cmd = new MySqlCommand(sql, conn))
            using (var reader = cmd.ExecuteReader())
            {
                while (reader.Read())
                {
                    var driverName = reader["driver_name"]?.ToString() ?? "Unknown Driver";
                    var kg = Convert.ToDecimal(reader["kilogram"] ?? 0);
                    var price = Convert.ToDecimal(reader["price"] ?? 0);
                    var receipt = new ReceiptDetail
                    {
                        ReceiptNumber = reader["receipt_number"]?.ToString() ?? "",
                        ReceiptDate = reader["receipt_date"] as DateTime?,
                        PlateNumber = reader["plate_number"]?.ToString() ?? "",
                        Location = $"{reader["wereda_name"]} - {reader["company_name"]}",
                        Kilogram = kg,
                        Price = price,
                        TotalPrice = kg * price,
                        Type = "Outsource",
                        Status = reader["status"]?.ToString() ?? ""
                    };

                    AddReceiptToDriver(driverData, driverName, receipt, "Outsource");
                }
            }
        }

        private void LoadPrivateReceipts(MySqlConnection conn, List<string> ids, Dictionary<string, DriverPaymentSummary> driverData)
        {
            var idsParam = string.Join(",", ids.Select(id => $"'{id}'"));
            var sql = $@"
                SELECT id, receipt_number, receipt_date, driver_name, plate_number, 
                       wereda_name, company_name, kilogram, price, total_amount, status
                FROM private_company_receipts 
                WHERE id IN ({idsParam})
                ORDER BY driver_name, receipt_date";

            using (var cmd = new MySqlCommand(sql, conn))
            using (var reader = cmd.ExecuteReader())
            {
                while (reader.Read())
                {
                    var driverName = reader["driver_name"]?.ToString() ?? "Unknown Driver";
                    var receipt = new ReceiptDetail
                    {
                        ReceiptNumber = reader["receipt_number"]?.ToString() ?? "",
                        ReceiptDate = reader["receipt_date"] as DateTime?,
                        PlateNumber = reader["plate_number"]?.ToString() ?? "",
                        Location = $"{reader["wereda_name"]} - {reader["company_name"]}",
                        Kilogram = Convert.ToDecimal(reader["kilogram"] ?? 0),
                        Price = Convert.ToDecimal(reader["price"] ?? 0),
                        TotalPrice = Convert.ToDecimal(reader["total_amount"] ?? 0),
                        Type = "Private",
                        Status = reader["status"]?.ToString() ?? ""
                    };

                    AddReceiptToDriver(driverData, driverName, receipt, "Private");
                }
            }
        }

        private void LoadDirectReceipts(MySqlConnection conn, List<string> ids, Dictionary<string, DriverPaymentSummary> driverData)
        {
            // Direct receipts come from transport_requests, NOT the generic `receipts` table.
            var idsParam = string.Join(",", ids.Select(id => $"'{id}'"));
            var sql = $@"
                SELECT
                    id,
                    COALESCE(request_number, CONCAT('TR-', id))   AS receipt_number,
                    COALESCE(receipt_submitted_at, requested_date, created_at) AS receipt_date,
                    COALESCE(driver_name, 'Unknown Driver')        AS driver_name,
                    COALESCE(vehicle_plate, '')                    AS plate_number,
                    COALESCE(mahberat_name, '')                    AS mahberat_name,
                    COALESCE(actual_kilogram, 0)                   AS kilogram,
                    0                                              AS price,
                    COALESCE(transport_cost, 0)                    AS total_price,
                    CASE
                        WHEN status = 'Paid'             THEN 'Paid'
                        WHEN status = 'Closed'           THEN 'Paid'
                        WHEN status = 'StaffApproved'    THEN 'Approved'
                        WHEN status = 'MahberatVerified' THEN 'MahberatApproved'
                        WHEN status = 'ReceiptSubmitted' THEN 'Billed'
                        ELSE 'Registered'
                    END AS status
                FROM transport_requests
                WHERE id IN ({idsParam})
                ORDER BY driver_name, COALESCE(receipt_submitted_at, requested_date, created_at)";

            using (var cmd = new MySqlCommand(sql, conn))
            using (var reader = cmd.ExecuteReader())
            {
                while (reader.Read())
                {
                    var driverName = reader["driver_name"]?.ToString() ?? "Unknown Driver";
                    var kg         = Convert.ToDecimal(reader["kilogram"] ?? 0);
                    var total      = Convert.ToDecimal(reader["total_price"] ?? 0);

                    var receipt = new ReceiptDetail
                    {
                        ReceiptNumber = reader["receipt_number"]?.ToString() ?? "",
                        ReceiptDate   = reader["receipt_date"] as DateTime?,
                        PlateNumber   = reader["plate_number"]?.ToString() ?? "-",
                        Location      = reader["mahberat_name"]?.ToString() ?? "Direct Service",
                        Kilogram      = kg,
                        Price         = kg > 0 ? Math.Round(total / kg, 2) : 0,
                        TotalPrice    = total,
                        Type          = "Direct",
                        Status        = reader["status"]?.ToString() ?? ""
                    };

                    AddReceiptToDriver(driverData, driverName, receipt, "Direct");
                }
            }
        }

        private void AddReceiptToDriver(Dictionary<string, DriverPaymentSummary> driverData, string driverName, ReceiptDetail receipt, string category)
        {
            if (!driverData.ContainsKey(driverName))
            {
                driverData[driverName] = new DriverPaymentSummary
                {
                    DriverName = driverName,
                    Receipts = new List<ReceiptDetail>(),
                    Categories = new Dictionary<string, CategorySummary>()
                };
            }

            var driver = driverData[driverName];
            driver.Receipts.Add(receipt);
            driver.TotalKg += receipt.Kilogram;
            driver.TotalAmount += receipt.TotalPrice;

            if (!driver.Categories.ContainsKey(category))
            {
                driver.Categories[category] = new CategorySummary { Count = 0, Kg = 0, Amount = 0 };
            }
            driver.Categories[category].Count++;
            driver.Categories[category].Kg += receipt.Kilogram;
            driver.Categories[category].Amount += receipt.TotalPrice;
        }

        public class DriverPaymentSummary
        {
            public string DriverName { get; set; } = "";
            public List<ReceiptDetail> Receipts { get; set; } = new();
            public decimal TotalKg { get; set; }
            public decimal TotalAmount { get; set; }
            public Dictionary<string, CategorySummary> Categories { get; set; } = new();
        }

        public class ReceiptDetail
        {
            public string ReceiptNumber { get; set; } = "";
            public DateTime? ReceiptDate { get; set; }
            public string PlateNumber { get; set; } = "";
            public string Location { get; set; } = "";
            public decimal Kilogram { get; set; }
            public decimal Price { get; set; }
            public decimal TotalPrice { get; set; }
            public string Type { get; set; } = "";
            public string Status { get; set; } = "";
        }

        public class CategorySummary
        {
            public int Count { get; set; }
            public decimal Kg { get; set; }
            public decimal Amount { get; set; }
        }
    }
}
