using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using MySqlConnector;
using Dapper;
using CleaningManagmentSystem.Models;

namespace CleaningManagmentSystem.Pages.Dashboard.Staff
{
    public class MahberatPaymentModel : PageModel
    {
        private readonly string _cs;
        public MahberatPaymentModel(IConfiguration cfg)
            => _cs = cfg.GetConnectionString("DefaultConnection") ?? "";

        public class PaymentRow
        {
            public int Id { get; set; }
            public string SourceTable { get; set; } = "";
            public string RefNumber { get; set; } = "";
            public string Date { get; set; } = "";
            public string Time { get; set; } = "";
            public string MahberatName { get; set; } = "";
            public string WeredaName { get; set; } = "";
            public string Route { get; set; } = "";
            public string VehiclePlate { get; set; } = "";
            public string VehicleType { get; set; } = "";
            public string DriverName { get; set; } = "";
            public string DriverRole { get; set; } = "";
            public string TripMode { get; set; } = "";
            public string Status { get; set; } = "";
            public decimal Kilogram { get; set; }
            public decimal PricePerKg { get; set; }
            public decimal TotalAmount { get; set; }
        }

        public List<PaymentRow> Rows { get; set; } = new();
        public List<string> MahberatOptions { get; set; } = new();
        public List<string> DriverOptions { get; set; } = new();
        public List<string> VehicleOptions { get; set; } = new();
        public List<string> StatusOptions { get; set; } = new();

        [BindProperty(SupportsGet = true)] public string? FromDate { get; set; }
        [BindProperty(SupportsGet = true)] public string? ToDate { get; set; }
        public string? Message { get; set; }
        public bool IsSuccess { get; set; }

        public int TotalTrips => Rows.Count;
        public decimal TotalKg => Rows.Sum(r => r.Kilogram);
        public decimal TotalAmount => Rows.Sum(r => r.TotalAmount);
        public int PaidCount => Rows.Count(r => r.Status is "Paid" or "Closed" or "SubCityFinancePaid");
        public int PendingCount => Rows.Count - PaidCount;

        public IActionResult OnGet()
        {
            var userName = HttpContext.Session.GetString("UserName");
            var userRole = HttpContext.Session.GetString("UserRole");
            if (string.IsNullOrEmpty(userName) || !RoleHelper.IsStaffRole(userRole))
                return RedirectToPage("/Login");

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
                using var conn = new MySqlConnection(_cs);
                if (sourceTable == "transport_requests")
                {
                    conn.Execute(
                        "UPDATE transport_requests SET status='Paid', paid_at=COALESCE(paid_at, NOW()), updated_at=NOW() WHERE id=@Id",
                        new { Id = id });
                }
                else if (sourceTable == "staff_receipts")
                {
                    conn.Execute(
                        "UPDATE staff_receipts SET status='Paid', approved_by=@By, approved_at=COALESCE(approved_at, NOW()), updated_at=NOW() WHERE id=@Id",
                        new { Id = id, By = userName });
                }
                Message = $"Record #{id} marked as Paid.";
                IsSuccess = true;
            }
            catch (Exception ex)
            {
                Message = $"Error updating payment: {ex.Message}";
                IsSuccess = false;
            }

            LoadRows();
            return Page();
        }

        private void LoadRows()
        {
            using var conn = new MySqlConnection(_cs);
            var dateWhereTr = "";
            var dateWhereSr = "";
            if (!string.IsNullOrWhiteSpace(FromDate))
            {
                dateWhereTr += " AND DATE(COALESCE(tr.requested_date, tr.created_at)) >= @FromDate";
                dateWhereSr += " AND DATE(COALESCE(sr.receipt_date, sr.registered_at)) >= @FromDate";
            }
            if (!string.IsNullOrWhiteSpace(ToDate))
            {
                dateWhereTr += " AND DATE(COALESCE(tr.requested_date, tr.created_at)) <= @ToDate";
                dateWhereSr += " AND DATE(COALESCE(sr.receipt_date, sr.registered_at)) <= @ToDate";
            }

            // All Mahberat transport requests (including trips picked up by outsource drivers)
            var trSql = $@"
                SELECT tr.id AS Id,
                       'transport_requests' AS SourceTable,
                       COALESCE(NULLIF(TRIM(tr.receipt_number), ''), tr.request_number, CONCAT('TR-', tr.id)) AS RefNumber,
                       DATE_FORMAT(COALESCE(tr.requested_date, tr.created_at), '%Y-%m-%d') AS Date,
                       COALESCE(NULLIF(TRIM(tr.requested_time), ''), DATE_FORMAT(COALESCE(tr.requested_date, tr.created_at), '%H:%i')) AS Time,
                       COALESCE(NULLIF(TRIM(tr.mahberat_name), ''), m.name, tr.mahberat_user_name, 'Mahberat') AS MahberatName,
                       COALESCE(NULLIF(TRIM(tr.pickup_location), ''), 'Wereda') AS WeredaName,
                       CONCAT(COALESCE(tr.pickup_location, '—'), ' → ', COALESCE(tr.destination, '—')) AS Route,
                       COALESCE(NULLIF(TRIM(tr.vehicle_plate), ''), v.plate_number, '—') AS VehiclePlate,
                       COALESCE(NULLIF(TRIM(tr.vehicle_category), ''), v.vehicle_type, 'Vehicle') AS VehicleType,
                       COALESCE(NULLIF(TRIM(tr.driver_name), ''), du.name, 'Unassigned') AS DriverName,
                       COALESCE(du.role, 'driver') AS DriverRole,
                       CASE
                           WHEN LOWER(TRIM(COALESCE(du.role, ''))) = 'outsource_driver' THEN 'Outsource Driver Pickup'
                           ELSE 'Transport Request'
                       END AS TripMode,
                       COALESCE(tr.status, 'Pending') AS Status,
                       CAST(COALESCE(tr.actual_kilogram, 0) AS DECIMAL(18,2)) AS Kilogram,
                       CAST(CASE WHEN COALESCE(tr.actual_kilogram, 0) > 0 AND COALESCE(tr.transport_cost, 0) > 0
                                 THEN tr.transport_cost / tr.actual_kilogram ELSE 0 END AS DECIMAL(18,4)) AS PricePerKg,
                       CAST(COALESCE(tr.transport_cost, 0) AS DECIMAL(18,2)) AS TotalAmount
                FROM transport_requests tr
                LEFT JOIN mahberats m ON m.id = tr.mahberat_id OR m.user_id = tr.mahberat_user_id
                LEFT JOIN users du ON du.id = tr.driver_user_id
                LEFT JOIN vehicles v ON v.id = tr.vehicle_id
                WHERE (tr.mahberat_id IS NOT NULL OR tr.mahberat_user_id IS NOT NULL OR NULLIF(TRIM(tr.mahberat_name), '') IS NOT NULL)
                  {dateWhereTr}";

            // Standalone Mahberat receipts
            var srSql = $@"
                SELECT sr.id AS Id,
                       'staff_receipts' AS SourceTable,
                       COALESCE(NULLIF(TRIM(sr.receipt_number), ''), CONCAT('SR-', sr.id)) AS RefNumber,
                       DATE_FORMAT(COALESCE(sr.receipt_date, sr.registered_at), '%Y-%m-%d') AS Date,
                       COALESCE(TIME_FORMAT(sr.receipt_time, '%H:%i'), '—') AS Time,
                       COALESCE(NULLIF(TRIM(sr.mahberat_name), ''), 'Mahberat') AS MahberatName,
                       COALESCE(NULLIF(TRIM(sr.wereda_name), ''), 'Wereda') AS WeredaName,
                       COALESCE(NULLIF(TRIM(sr.wereda_name), ''), 'Direct Receipt') AS Route,
                       COALESCE(NULLIF(TRIM(sr.plate_number), ''), v.plate_number, '—') AS VehiclePlate,
                       COALESCE(v.vehicle_type, 'Vehicle') AS VehicleType,
                       COALESCE(NULLIF(TRIM(sr.driver_name), ''), 'Driver') AS DriverName,
                       COALESCE(du.role, 'driver') AS DriverRole,
                       'Direct Receipt' AS TripMode,
                       COALESCE(sr.status, 'Pending') AS Status,
                       CAST(COALESCE(sr.kilogram, 0) AS DECIMAL(18,2)) AS Kilogram,
                       CAST(COALESCE(sr.price, 0) AS DECIMAL(18,4)) AS PricePerKg,
                       CAST(COALESCE(sr.total_price, sr.kilogram * sr.price, 0) AS DECIMAL(18,2)) AS TotalAmount
                FROM staff_receipts sr
                LEFT JOIN vehicles v ON v.id = sr.vehicle_id
                LEFT JOIN users du ON du.id = sr.driver_id
                WHERE (sr.transport_request_id IS NULL OR sr.transport_request_id = 0)
                  {dateWhereSr}";

            var param = new { FromDate, ToDate };
            var combined = conn.Query<PaymentRow>(trSql, param).ToList();
            combined.AddRange(conn.Query<PaymentRow>(srSql, param));

            Rows = combined.OrderByDescending(r => r.Date).ThenByDescending(r => r.Id).ToList();
            MahberatOptions = Rows.Select(r => r.MahberatName).Where(s => !string.IsNullOrWhiteSpace(s)).Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(s => s).ToList();
            DriverOptions   = Rows.Select(r => r.DriverName).Where(s => !string.IsNullOrWhiteSpace(s)).Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(s => s).ToList();
            VehicleOptions  = Rows.Select(r => r.VehiclePlate).Where(s => !string.IsNullOrWhiteSpace(s) && s != "—").Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(s => s).ToList();
            StatusOptions   = Rows.Select(r => r.Status).Where(s => !string.IsNullOrWhiteSpace(s)).Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(s => s).ToList();
        }
    }
}
