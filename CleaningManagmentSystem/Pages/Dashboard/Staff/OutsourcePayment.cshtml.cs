using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using MySqlConnector;
using Dapper;
using CleaningManagmentSystem.Models;

namespace CleaningManagmentSystem.Pages.Dashboard.Staff
{
    [IgnoreAntiforgeryToken]
    public class OutsourcePaymentModel : PageModel
    {
        private readonly string _cs;
        public OutsourcePaymentModel(IConfiguration cfg)
            => _cs = cfg.GetConnectionString("DefaultConnection") ?? "";

        public class OutsourceRow
        {
            public int Id { get; set; }
            public string SourceTable { get; set; } = "";
            public string RefNumber { get; set; } = "";
            public string Date { get; set; } = "";
            public string Time { get; set; } = "";
            public string CompanyName { get; set; } = "";
            public string WeredaName { get; set; } = "";
            public int MemberCount { get; set; }
            public string SiteName { get; set; } = "";
            public string Route { get; set; } = "";
            public string VehiclePlate { get; set; } = "";
            public string VehicleType { get; set; } = "";
            public string DriverName { get; set; } = "";
            public string TripMode { get; set; } = "";
            public string Status { get; set; } = "";
            public decimal Kilogram { get; set; }
        }

        public List<OutsourceRow> Rows { get; set; } = new();
        public List<string> CompanyOptions { get; set; } = new();
        public List<string> DriverOptions { get; set; } = new();
        public List<string> VehicleOptions { get; set; } = new();
        public List<string> StatusOptions { get; set; } = new();

        [BindProperty(SupportsGet = true)] public string? FromDate { get; set; }
        [BindProperty(SupportsGet = true)] public string? ToDate { get; set; }
        public string? Message { get; set; }
        public bool IsSuccess { get; set; }

        public int TotalTrips => Rows.Count;
        public decimal TotalKg => Rows.Sum(r => r.Kilogram);
        public int PaidCount => Rows.Count(r => r.Status is "Paid" or "Closed");
        public int OpenCount => Rows.Count - PaidCount;

        public IActionResult OnGet()
        {
            var userName = HttpContext.Session.GetString("UserName");
            var userRole = HttpContext.Session.GetString("UserRole");
            if (string.IsNullOrEmpty(userName) || !RoleHelper.IsStaffRole(userRole))
                return RedirectToPage("/Login");

            if (TempData["PaymentMessage"] is string pm && !string.IsNullOrEmpty(pm))
            {
                Message = pm;
                IsSuccess = true;
            }
            LoadRows();
            return Page();
        }

        public IActionResult OnPostMarkPaid(string sourceTable, int id)
        {
            var userName = HttpContext.Session.GetString("UserName");
            var userRole = HttpContext.Session.GetString("UserRole");
            if (string.IsNullOrEmpty(userName) || !RoleHelper.IsStaffRole(userRole))
                return RedirectToPage("/Login");

            try
            {
                ApplyStatusUpdate(sourceTable, id, "Paid", userName);
                Message = $"Outsource record #{id} marked as Paid.";
                IsSuccess = true;
            }
            catch (Exception ex)
            {
                Message = $"Error updating outsource payment: {ex.Message}";
                IsSuccess = false;
            }

            if (TempData["PaymentMessage"] is string pm && !string.IsNullOrEmpty(pm))
            {
                Message = pm;
                IsSuccess = true;
            }
            LoadRows();
            return Page();
        }

        public IActionResult OnPostMarkClosed(string sourceTable, int id)
        {
            var userName = HttpContext.Session.GetString("UserName");
            var userRole = HttpContext.Session.GetString("UserRole");
            if (string.IsNullOrEmpty(userName) || !RoleHelper.IsStaffRole(userRole))
                return RedirectToPage("/Login");

            try
            {
                ApplyStatusUpdate(sourceTable, id, "Closed", userName);
                Message = $"Outsource record #{id} marked as Closed.";
                IsSuccess = true;
            }
            catch (Exception ex)
            {
                Message = $"Error closing outsource record: {ex.Message}";
                IsSuccess = false;
            }

            if (TempData["PaymentMessage"] is string pm && !string.IsNullOrEmpty(pm))
            {
                Message = pm;
                IsSuccess = true;
            }
            LoadRows();
            return Page();
        }

        public IActionResult OnPostUpdateStatus([FromForm] string sourceTable, [FromForm] int id, [FromForm] string targetStatus)
        {
            var userName = HttpContext.Session.GetString("UserName");
            var userRole = HttpContext.Session.GetString("UserRole");
            if (string.IsNullOrEmpty(userName) || !RoleHelper.IsStaffRole(userRole))
                return new JsonResult(new { success = false, message = "Unauthorized" });

            if (targetStatus != "Closed")
                return new JsonResult(new { success = false, message = "Only Agency can mark receipts as Paid." });

            try
            {
                ApplyStatusUpdate(sourceTable, id, targetStatus, userName);
                return new JsonResult(new { success = true, status = targetStatus });
            }
            catch (Exception ex)
            {
                return new JsonResult(new { success = false, message = ex.Message });
            }
        }

        private void ApplyStatusUpdate(string sourceTable, int id, string targetStatus, string userName)
        {
            using var conn = new MySqlConnection(_cs);
            if (sourceTable == "transport_requests")
            {
                if (targetStatus == "Paid")
                {
                    conn.Execute(
                        "UPDATE transport_requests SET status='Paid', paid_at=COALESCE(paid_at, NOW()), updated_at=NOW() WHERE id=@Id",
                        new { Id = id });
                    conn.Execute(
                        "UPDATE outsource_receipts SET status='Paid', approved_by=COALESCE(NULLIF(approved_by,''),@By), approved_at=COALESCE(approved_at, NOW()), updated_at=NOW() WHERE transport_request_id=@Id",
                        new { Id = id, By = userName });
                }
                else if (targetStatus == "Closed")
                {
                    conn.Execute(
                        "UPDATE transport_requests SET status='Closed', closed_at=COALESCE(closed_at, NOW()), updated_at=NOW() WHERE id=@Id",
                        new { Id = id });
                    conn.Execute(
                        "UPDATE outsource_receipts SET status='Closed', updated_at=NOW() WHERE transport_request_id=@Id",
                        new { Id = id });
                }
            }
            else if (sourceTable == "outsource_receipts")
            {
                if (targetStatus == "Paid")
                {
                    conn.Execute(
                        "UPDATE outsource_receipts SET status='Paid', approved_by=COALESCE(NULLIF(approved_by,''),@By), approved_at=COALESCE(approved_at, NOW()), updated_at=NOW() WHERE id=@Id",
                        new { Id = id, By = userName });
                    conn.Execute(
                        "UPDATE transport_requests SET status='Paid', paid_at=COALESCE(paid_at, NOW()), updated_at=NOW() WHERE id IN (SELECT transport_request_id FROM outsource_receipts WHERE id=@Id AND transport_request_id IS NOT NULL AND transport_request_id > 0)",
                        new { Id = id });
                }
                else if (targetStatus == "Closed")
                {
                    conn.Execute(
                        "UPDATE outsource_receipts SET status='Closed', updated_at=NOW() WHERE id=@Id",
                        new { Id = id });
                    conn.Execute(
                        "UPDATE transport_requests SET status='Closed', closed_at=COALESCE(closed_at, NOW()), updated_at=NOW() WHERE id IN (SELECT transport_request_id FROM outsource_receipts WHERE id=@Id AND transport_request_id IS NOT NULL AND transport_request_id > 0)",
                        new { Id = id });
                }
            }
        }

        private void LoadRows()
        {
            using var conn = new MySqlConnection(_cs);
            var dateWhereOr = "";
            var dateWhereTr = "";
            if (!string.IsNullOrWhiteSpace(FromDate))
            {
                dateWhereOr += " AND DATE(COALESCE(orx.receipt_date, orx.registered_at)) >= @FromDate";
                dateWhereTr += " AND DATE(COALESCE(tr.requested_date, tr.created_at)) >= @FromDate";
            }
            if (!string.IsNullOrWhiteSpace(ToDate))
            {
                dateWhereOr += " AND DATE(COALESCE(orx.receipt_date, orx.registered_at)) <= @ToDate";
                dateWhereTr += " AND DATE(COALESCE(tr.requested_date, tr.created_at)) <= @ToDate";
            }

            // 1. Outsource receipts
            var orSql = $@"
                SELECT orx.id AS Id,
                       'outsource_receipts' AS SourceTable,
                       COALESCE(NULLIF(TRIM(orx.receipt_number), ''), CONCAT('OR-', orx.id)) AS RefNumber,
                       DATE_FORMAT(COALESCE(orx.receipt_date, orx.registered_at), '%Y-%m-%d') AS Date,
                       COALESCE(TIME_FORMAT(orx.receipt_time, '%H:%i'), '—') AS Time,
                       COALESCE(NULLIF(TRIM(orx.company_name), ''), oc.company_name, 'Outsource Company') AS CompanyName,
                       COALESCE(NULLIF(TRIM(w.name), ''), NULLIF(TRIM(rw.name), ''), NULLIF(TRIM(orx.wereda_name), ''), NULLIF(TRIM(m.wereda_name), ''), NULLIF(TRIM(tr.pickup_location), ''), 'Wereda') AS WeredaName,
                       COALESCE(oc.member_count, 0) AS MemberCount,
                       COALESCE(NULLIF(TRIM(oc.site_name), ''), '') AS SiteName,
                       CASE
                           WHEN NULLIF(TRIM(tr.pickup_location), '') IS NOT NULL AND NULLIF(TRIM(tr.destination), '') IS NOT NULL
                           THEN CONCAT(tr.pickup_location, ' → ', tr.destination)
                           ELSE COALESCE(NULLIF(TRIM(orx.wereda_name), ''), 'Outsource Receipt')
                       END AS Route,
                       COALESCE(NULLIF(TRIM(orx.plate_number), ''), v.plate_number, '—') AS VehiclePlate,
                       COALESCE(v.vehicle_type, 'Vehicle') AS VehicleType,
                       COALESCE(NULLIF(TRIM(orx.driver_name), ''), du.name, 'Driver') AS DriverName,
                       'Outsource Receipt' AS TripMode,
                       COALESCE(orx.status, 'Pending') AS Status,
                       CAST(COALESCE(orx.kilogram, 0) AS DECIMAL(18,2)) AS Kilogram
                FROM outsource_receipts orx
                LEFT JOIN outsource_companies oc ON oc.id = orx.company_id OR ((orx.company_id IS NULL OR orx.company_id = 0) AND LOWER(TRIM(oc.company_name)) = LOWER(TRIM(orx.company_name)))
                LEFT JOIN weredas w ON w.id = orx.wereda_id
                LEFT JOIN transport_requests tr ON tr.id = orx.transport_request_id
                LEFT JOIN weredas rw ON rw.id = tr.receipt_wereda_id
                LEFT JOIN mahberats m ON m.id = tr.mahberat_id OR m.user_id = tr.mahberat_user_id
                LEFT JOIN vehicles v ON v.id = orx.vehicle_id
                LEFT JOIN users du ON du.id = orx.driver_id
                WHERE orx.status = 'Billed' {dateWhereOr}";

            // 2. Only transport_requests picked by Outsource's own drivers (not general Mahberat drivers)
            var trSql = $@"
                SELECT tr.id AS Id,
                       'transport_requests' AS SourceTable,
                       COALESCE(NULLIF(TRIM(tr.receipt_number), ''), tr.request_number, CONCAT('TR-', tr.id)) AS RefNumber,
                       DATE_FORMAT(COALESCE(tr.requested_date, tr.created_at), '%Y-%m-%d') AS Date,
                       COALESCE(NULLIF(TRIM(tr.requested_time), ''), DATE_FORMAT(COALESCE(tr.requested_date, tr.created_at), '%H:%i')) AS Time,
                       COALESCE(oc.company_name, 'Outsource Company') AS CompanyName,
                       COALESCE(NULLIF(TRIM(rw.name), ''), NULLIF(TRIM(m.wereda_name), ''), NULLIF(TRIM(tr.pickup_location), ''), 'Wereda') AS WeredaName,
                       COALESCE(oc.member_count, 0) AS MemberCount,
                       COALESCE(NULLIF(TRIM(oc.site_name), ''), '') AS SiteName,
                       CONCAT(COALESCE(tr.pickup_location, '—'), ' → ', COALESCE(tr.destination, '—')) AS Route,
                       COALESCE(NULLIF(TRIM(tr.vehicle_plate), ''), v.plate_number, '—') AS VehiclePlate,
                       COALESCE(NULLIF(TRIM(tr.vehicle_category), ''), v.vehicle_type, 'Vehicle') AS VehicleType,
                       COALESCE(NULLIF(TRIM(tr.driver_name), ''), du.name, 'Driver') AS DriverName,
                       'Outsource Driver Trip' AS TripMode,
                       COALESCE(tr.status, 'Pending') AS Status,
                       CAST(COALESCE(tr.actual_kilogram, 0) AS DECIMAL(18,2)) AS Kilogram
                FROM transport_requests tr
                JOIN users du ON du.id = tr.driver_user_id
                LEFT JOIN outsource_companies oc ON oc.id = du.outsource_company_id
                LEFT JOIN weredas rw ON rw.id = tr.receipt_wereda_id
                LEFT JOIN mahberats m ON m.id = tr.mahberat_id OR m.user_id = tr.mahberat_user_id
                LEFT JOIN vehicles v ON v.id = tr.vehicle_id
                WHERE (LOWER(TRIM(COALESCE(du.role, ''))) = 'outsource_driver' OR du.outsource_company_id IS NOT NULL)
                  AND tr.status = 'Billed'
                  AND tr.id NOT IN (SELECT COALESCE(transport_request_id, 0) FROM outsource_receipts WHERE transport_request_id IS NOT NULL)
                  {dateWhereTr}";

            var param = new { FromDate, ToDate };
            var combined = conn.Query<OutsourceRow>(orSql, param).ToList();
            combined.AddRange(conn.Query<OutsourceRow>(trSql, param));

            Rows = combined.OrderByDescending(r => r.Date).ThenByDescending(r => r.Id).ToList();
            CompanyOptions = Rows.Select(r => r.CompanyName).Where(s => !string.IsNullOrWhiteSpace(s)).Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(s => s).ToList();
            DriverOptions  = Rows.Select(r => r.DriverName).Where(s => !string.IsNullOrWhiteSpace(s)).Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(s => s).ToList();
            VehicleOptions = Rows.Select(r => r.VehiclePlate).Where(s => !string.IsNullOrWhiteSpace(s) && s != "—").Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(s => s).ToList();
            StatusOptions  = Rows.Select(r => r.Status).Where(s => !string.IsNullOrWhiteSpace(s)).Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(s => s).ToList();
        }
    }
}
