using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using MySqlConnector;
using Dapper;
using CleaningManagmentSystem.Models;

namespace CleaningManagmentSystem.Pages.Dashboard.Staff
{
    public class InvoiceModel : PageModel
    {
        private readonly string _connectionString;

        public List<dynamic> Receipts { get; set; } = new();
        public string ReceiptType { get; set; } = "";
        public decimal TotalKilogram { get; set; }
        public decimal TotalAmount { get; set; }

        [BindProperty(SupportsGet = true)]
        public decimal TaxRate { get; set; } = 0m;

        [BindProperty(SupportsGet = true)]
        public decimal ServiceFeeRate { get; set; } = 2m;

        [BindProperty(SupportsGet = true)]
        public decimal PenaltyAmount { get; set; } = 0m;

        public decimal TaxAmount { get; set; }
        public decimal ServiceFeeAmount { get; set; }
        public decimal GrandTotal { get; set; }

        public bool IsPreview { get; set; }
        public string Ids { get; set; } = "";

        public InvoiceModel(IConfiguration configuration)
        {
            _connectionString = configuration.GetConnectionString("DefaultConnection") ?? "";
        }

        public async Task<IActionResult> OnGetAsync(string? ids, string? id, string? type)
        {
            var userName = HttpContext.Session.GetString("UserName");
            var userRole = HttpContext.Session.GetString("UserRole");

            if (string.IsNullOrEmpty(userName) || !RoleHelper.IsStaffRole(userRole))
                return RedirectToPage("/Login");

            var targetIds = ids;
            if (string.IsNullOrWhiteSpace(targetIds))
                targetIds = id;

            if (string.IsNullOrWhiteSpace(targetIds))
                return RedirectToPage("/Dashboard/Staff/Index");

            var idArray = targetIds.Split(',')
                .Select(x => int.TryParse(x.Trim(), out var parsed) ? parsed : 0)
                .Where(x => x > 0).Distinct().ToList();

            if (!idArray.Any())
                return RedirectToPage("/Dashboard/Staff/Index");

            type = (type ?? "").Trim();
            using var connection = new MySqlConnection(_connectionString);

            // If type is not provided, auto-detect which table contains the first ID
            if (string.IsNullOrEmpty(type))
            {
                var firstId = idArray.First();
                var inOutsource = connection.QueryFirstOrDefault<int>("SELECT COUNT(*) FROM outsource_receipts WHERE id=@Id", new { Id = firstId });
                if (inOutsource > 0)
                {
                    type = "Outsource";
                }
                else
                {
                    var inPrivate = connection.QueryFirstOrDefault<int>("SELECT COUNT(*) FROM private_company_receipts WHERE id=@Id", new { Id = firstId });
                    if (inPrivate > 0)
                    {
                        type = "Private";
                    }
                    else
                    {
                        var inDirect = connection.QueryFirstOrDefault<int>("SELECT COUNT(*) FROM transport_requests WHERE id=@Id", new { Id = firstId });
                        if (inDirect > 0)
                            type = "Direct";
                        else
                            type = "Mahberat";
                    }
                }
            }

            string query;
            if (string.Equals(type, "Outsource", StringComparison.OrdinalIgnoreCase))
            {
                ReceiptType = "Outsource";
                query = $@"
                    SELECT id, 
                           COALESCE(receipt_number, CONCAT('#', id)) AS receipt_number,
                           COALESCE(wereda_name, '') AS wereda_name, 
                           COALESCE(company_name, '') AS entity_name, 
                           COALESCE(plate_number, '') AS plate_number, 
                           COALESCE(driver_name, '') AS driver_name,
                           receipt_date, receipt_time, 
                           COALESCE(kilogram, 0) AS kilogram, 
                           COALESCE(price, 0) AS price,
                           ROUND(kilogram * price, 2) AS total_price, 
                           COALESCE(status, '') AS status
                    FROM outsource_receipts
                    WHERE id IN ({string.Join(",", idArray)})";
            }
            else if (string.Equals(type, "Private", StringComparison.OrdinalIgnoreCase) ||
                     string.Equals(type, "PrivateCompany", StringComparison.OrdinalIgnoreCase))
            {
                ReceiptType = "Private";
                query = $@"
                    SELECT id, 
                           COALESCE(receipt_number, CONCAT('#', id)) AS receipt_number,
                           COALESCE(wereda_name, '') AS wereda_name, 
                           COALESCE(company_name, '') AS entity_name, 
                           COALESCE(plate_number, '') AS plate_number, 
                           COALESCE(driver_name, '') AS driver_name,
                           receipt_date, receipt_time, 
                           COALESCE(kilogram, 0) AS kilogram, 
                           COALESCE(price, 0) AS price,
                           COALESCE(NULLIF(total_amount,0), ROUND(kilogram * price, 2)) AS total_price, 
                           COALESCE(status, '') AS status
                    FROM private_company_receipts
                    WHERE id IN ({string.Join(",", idArray)})";
            }
            else if (string.Equals(type, "Direct", StringComparison.OrdinalIgnoreCase))
            {
                ReceiptType = "Direct";
                query = $@"
                    SELECT id, 
                           COALESCE(request_number, CONCAT('TR-', id)) AS receipt_number,
                           COALESCE(wereda_name, pickup_location, '') AS wereda_name, 
                           COALESCE(mahberat_name, 'Direct Service') AS entity_name, 
                           COALESCE(vehicle_plate, '') AS plate_number, 
                           COALESCE(driver_name, '') AS driver_name,
                           COALESCE(receipt_submitted_at, requested_date, created_at) AS receipt_date,
                           NULL AS receipt_time, 
                           COALESCE(actual_kilogram, 0) AS kilogram, 
                           CASE WHEN COALESCE(actual_kilogram, 0) > 0 AND COALESCE(transport_cost, 0) > 0 
                                THEN ROUND(transport_cost / actual_kilogram, 4) 
                                ELSE 0 END AS price,
                           COALESCE(transport_cost, 0) AS total_price, 
                           CASE
                               WHEN status = 'Paid'             THEN 'Paid'
                               WHEN status = 'Closed'           THEN 'Paid'
                               WHEN status = 'StaffApproved'    THEN 'Approved'
                               WHEN status = 'MahberatVerified' THEN 'MahberatApproved'
                               WHEN status = 'ReceiptSubmitted' THEN 'Billed'
                               ELSE 'Registered'
                           END AS status
                    FROM transport_requests
                    WHERE id IN ({string.Join(",", idArray)})";
            }
            else
            {
                ReceiptType = "Mahberat";
                query = $@"
                    SELECT id, 
                           COALESCE(receipt_number, CONCAT('#', id)) AS receipt_number,
                           COALESCE(wereda_name, '') AS wereda_name, 
                           COALESCE(mahberat_name, '') AS entity_name, 
                           COALESCE(plate_number, '') AS plate_number, 
                           COALESCE(driver_name, '') AS driver_name,
                           receipt_date, receipt_time, 
                           COALESCE(kilogram, 0) AS kilogram, 
                           COALESCE(price, 0) AS price,
                           ROUND(kilogram * price, 2) AS total_price, 
                           COALESCE(status, '') AS status
                    FROM staff_receipts
                    WHERE id IN ({string.Join(",", idArray)})";
            }

            Receipts = (await connection.QueryAsync(query)).ToList();

            if (Receipts.Any())
            {
                TotalKilogram = Receipts.Sum(r => (decimal)(r.kilogram ?? 0m));
                TotalAmount   = Receipts.Sum(r => (decimal)(r.total_price ?? 0m));

                if (Request.Query.TryGetValue("taxRate", out var trStr) && decimal.TryParse(trStr, out var tr)) TaxRate = tr;
                else if (Request.Query.TryGetValue("tax", out var tStr) && decimal.TryParse(tStr, out var tVal)) TaxRate = tVal;

                if (Request.Query.TryGetValue("serviceFeeRate", out var sfrStr) && decimal.TryParse(sfrStr, out var sfr)) ServiceFeeRate = sfr;
                else if (Request.Query.TryGetValue("feeRate", out var frStr) && decimal.TryParse(frStr, out var fr)) ServiceFeeRate = fr;
                else if (Request.Query.TryGetValue("fee", out var fStr) && decimal.TryParse(fStr, out var fVal)) ServiceFeeRate = fVal;

                if (Request.Query.TryGetValue("penaltyAmount", out var paStr) && decimal.TryParse(paStr, out var pa)) PenaltyAmount = pa;
                else if (Request.Query.TryGetValue("penalty", out var pStr) && decimal.TryParse(pStr, out var pVal)) PenaltyAmount = pVal;

                ServiceFeeAmount = Math.Round(TotalAmount * (ServiceFeeRate / 100m), 2);
                TaxAmount        = Math.Round(TotalAmount * (TaxRate / 100m), 2);
                GrandTotal       = Math.Round(TotalAmount - ServiceFeeAmount - TaxAmount - PenaltyAmount, 2);

                IsPreview     = Receipts.Any(r =>
                    (string?)r.status == "Approved" || (string?)r.status == "Registered" || (string?)r.status == "Pending");
                Ids = string.Join(",", idArray);
            }

            return Page();
        }

        public async Task<IActionResult> OnPostConfirmBillAsync(string ids, string type, decimal taxRate = 0m, decimal serviceFeeRate = 2m, decimal penaltyAmount = 0m)
        {
            var userName = HttpContext.Session.GetString("UserName");
            var userRole = HttpContext.Session.GetString("UserRole");

            if (string.IsNullOrEmpty(userName) || !RoleHelper.IsStaffRole(userRole))
                return RedirectToPage("/Login");

            if (string.IsNullOrEmpty(ids))
                return RedirectToPage("/Dashboard/Staff/Index");

            var table = string.Equals(type, "Outsource", StringComparison.OrdinalIgnoreCase)
                ? "outsource_receipts"
                : (string.Equals(type, "Private", StringComparison.OrdinalIgnoreCase) || string.Equals(type, "PrivateCompany", StringComparison.OrdinalIgnoreCase))
                    ? "private_company_receipts"
                    : "staff_receipts";

            var idArray = ids.Split(',')
                .Select(id => int.TryParse(id.Trim(), out var parsed) ? parsed : 0)
                .Where(id => id > 0).Distinct().ToList();

            if (idArray.Any())
            {
                using var connection = new MySqlConnection(_connectionString);
                var idListStr = string.Join(",", idArray);
                await connection.ExecuteAsync(
                    $"UPDATE {table} SET status = 'Billed' WHERE id IN ({idListStr})");

                // Keep linked transport_requests in sync with Billed status
                if (table == "staff_receipts" || table == "outsource_receipts" || table == "private_company_receipts")
                {
                    try
                    {
                        await connection.ExecuteAsync(
                            $"UPDATE transport_requests SET status = 'Billed', updated_at = NOW() WHERE id IN (SELECT transport_request_id FROM {table} WHERE id IN ({idListStr}) AND transport_request_id IS NOT NULL AND transport_request_id > 0)");
                    }
                    catch { }
                }
            }

            return RedirectToPage("/Dashboard/Staff/Invoice", new { ids = ids, type = type, taxRate = taxRate, serviceFeeRate = serviceFeeRate, penaltyAmount = penaltyAmount });
        }
    }
}
