using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using MySqlConnector;
using Dapper;
using System.Text.Json;

using CleaningManagmentSystem.Models;
namespace CleaningManagmentSystem.Pages.Dashboard.DispatchOfficer
{
    public class IndexModel : PageModel
    {
        private readonly string _cs;
        public IndexModel(IConfiguration cfg)
            => _cs = cfg.GetConnectionString("DefaultConnection") ?? "";

        // â”€â”€ Transport stats â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€
        public int PendingTransport  { get; set; }
        public int ActiveDispatches  { get; set; }
        public int TotalTransport    { get; set; }
        public int PaidTotal         { get; set; }
        public int RejectedTotal     { get; set; }
        public int TodayNew          { get; set; }
        public int TodayCompleted    { get; set; }

        // â”€â”€ Fleet stats â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€
        public int TotalDrivers      { get; set; }
        public int TotalVehicles     { get; set; }
        public int AvailableVehicles { get; set; }
        public int AssignedVehicles  { get; set; }
        public int MaintVehicles     { get; set; }

        // â”€â”€ Chart data (JSON strings for JS) â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€
        // Bar chart: last 7 days â€” new requests per day
        public string ChartLabels     { get; set; } = "[]";  // ["Mon","Tue",...]
        public string ChartNew        { get; set; } = "[]";  // new per day
        public string ChartCompleted  { get; set; } = "[]";  // paid per day

        // Donut chart: status distribution
        public string DonutLabels { get; set; } = "[]";
        public string DonutData   { get; set; } = "[]";
        public string DonutColors { get; set; } = "[]";

        // â”€â”€ Notifications â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€
        public List<dynamic> Notifications  { get; set; } = new();
        public int            UnreadCount   { get; set; }

        // â”€â”€ Recent data â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€
        public List<dynamic> RecentTransport { get; set; } = new();
        public List<dynamic> RecentActivity  { get; set; } = new();

        public string UserName    { get; set; } = "";
        public string SubCityName { get; set; } = "City-Wide";

        public IActionResult OnGet()
        {
            var uid       = HttpContext.Session.GetInt32("UserId");
            var role      = (HttpContext.Session.GetString("UserRole") ?? "").ToLower();
            var subCityId = HttpContext.Session.GetInt32("SubCityId") ?? 0;
            UserName      = HttpContext.Session.GetString("UserName") ?? "Dispatch Officer";

            if (uid == null) return RedirectToPage("/Login");
            if (role is not ("dispatchofficer" or "dispatch_officer" or "manager" or "superadmin"))
                return RedirectToPage("/Login");

            // subCityId == 0  â†’ city-wide (superadmin/manager without scope) â€” see all
            // subCityId  > 0  â†’ scoped user â€” only see their sub-city
            bool scoped      = subCityId > 0;
            string scWhere   = scoped ? " AND sub_city_id=@ScId"        : "";
            string scWhereW  = scoped ? " WHERE sub_city_id=@ScId"      : "";
            var    scParam   = new { ScId = subCityId };

            SubCityName  = scoped
                ? HttpContext.Session.GetString("SubCityName") ?? ""
                : "City-Wide";

            try
            {
                using var db = new MySqlConnection(_cs);

                // â”€â”€ Core counts â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€
                PendingTransport = db.ExecuteScalar<int>(
                    $"SELECT COUNT(*) FROM transport_requests WHERE status='PendingDispatcher'{scWhere}", scParam);
                TotalTransport   = db.ExecuteScalar<int>(
                    $"SELECT COUNT(*) FROM transport_requests{scWhereW}", scParam);
                ActiveDispatches = db.ExecuteScalar<int>(
                    $@"SELECT COUNT(*) FROM transport_requests
                       WHERE status IN ('DriverAssigned','DriverAccepted','PickedUp',
                                        'MahberatApprovedPickup','ReceiptSubmitted',
                                        'MahberatVerified','ReceiptVerified','StaffApproved'){scWhere}", scParam);
                PaidTotal        = db.ExecuteScalar<int>(
                    $"SELECT COUNT(*) FROM transport_requests WHERE status='Paid'{scWhere}", scParam);
                RejectedTotal    = db.ExecuteScalar<int>(
                    $@"SELECT COUNT(*) FROM transport_requests
                       WHERE status IN ('DispatcherRejected','DriverRejected','StaffRejected'){scWhere}", scParam);
                TodayNew         = db.ExecuteScalar<int>(
                    $"SELECT COUNT(*) FROM transport_requests WHERE DATE(created_at)=CURDATE(){scWhere}", scParam);
                TodayCompleted   = db.ExecuteScalar<int>(
                    $"SELECT COUNT(*) FROM transport_requests WHERE status='Paid' AND DATE(updated_at)=CURDATE(){scWhere}", scParam);

                // â”€â”€ Fleet (drivers scoped to sub-city if applicable) â”€â”€
                TotalDrivers = db.ExecuteScalar<int>(
                    $"SELECT COUNT(*) FROM users WHERE role IN ({RoleHelper.DriverRolesSqlIn}) AND is_active=TRUE{scWhere.Replace("sub_city_id", "sub_city_id")}", scParam);
                try {
                    TotalVehicles     = db.ExecuteScalar<int>("SELECT COUNT(*) FROM vehicles");
                    AvailableVehicles = db.ExecuteScalar<int>("SELECT COUNT(*) FROM vehicles WHERE status='Available'");
                    AssignedVehicles  = db.ExecuteScalar<int>("SELECT COUNT(*) FROM vehicles WHERE status='Assigned'");
                    MaintVehicles     = db.ExecuteScalar<int>("SELECT COUNT(*) FROM vehicles WHERE status='Maintenance'");
                } catch { }

                // â”€â”€ Bar chart: last 7 days â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€
                var days    = new List<string>();
                var newCnts = new List<int>();
                var paidCnts= new List<int>();
                for (int i = 6; i >= 0; i--)
                {
                    var d    = DateTime.Today.AddDays(-i);
                    var ds   = d.ToString("yyyy-MM-dd");
                    days.Add(d.ToString("ddd dd"));
                    newCnts.Add(db.ExecuteScalar<int>(
                        $"SELECT COUNT(*) FROM transport_requests WHERE DATE(created_at)=@D{scWhere}",
                        new { D = ds, ScId = subCityId }));
                    paidCnts.Add(db.ExecuteScalar<int>(
                        $"SELECT COUNT(*) FROM transport_requests WHERE status='Paid' AND DATE(updated_at)=@D{scWhere}",
                        new { D = ds, ScId = subCityId }));
                }
                ChartLabels    = JsonSerializer.Serialize(days);
                ChartNew       = JsonSerializer.Serialize(newCnts);
                ChartCompleted = JsonSerializer.Serialize(paidCnts);

                // â”€â”€ Donut chart: status distribution â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€
                var statusMap = new Dictionary<string,string> {
                    { "PendingDispatcher",      "Pending"    },
                    { "DriverAssigned",         "Assigned"   },
                    { "DriverAccepted",         "Accepted"   },
                    { "PickedUp",               "Picked Up"  },
                    { "MahberatApprovedPickup", "Pickup OK"  },
                    { "ReceiptSubmitted",       "Receipt"    },
                    { "MahberatVerified",       "Verified"   },
                    { "ReceiptVerified",        "Verified"   },
                    { "StaffApproved",          "Approved"   },
                    { "Paid",                   "Paid"       },
                    { "DispatcherRejected",     "Rejected"   },
                    { "DriverRejected",         "Rejected"   },
                    { "StaffRejected",          "Rejected"   },
                };
                var colorMap = new Dictionary<string,string> {
                    { "Pending",   "#f59e0b" },
                    { "Assigned",  "#8b5cf6" },
                    { "Accepted",  "#3b82f6" },
                    { "Picked Up", "#06b6d4" },
                    { "Pickup OK", "#14b8a6" },
                    { "Receipt",   "#a855f7" },
                    { "Verified",  "#10b981" },
                    { "Approved",  "#22c55e" },
                    { "Paid",      "#059669" },
                    { "Rejected",  "#ef4444" },
                };
                var rawStats = db.Query<dynamic>(
                    $"SELECT status, COUNT(*) AS cnt FROM transport_requests{scWhereW} GROUP BY status", scParam).ToList();

                var merged = new Dictionary<string,int>();
                foreach (var row in rawStats)
                {
                    string raw    = (string)(row.status ?? "");
                    string label  = statusMap.TryGetValue(raw, out var l) ? l : raw;
                    int    cnt    = (int)row.cnt;
                    merged[label] = merged.TryGetValue(label, out var prev) ? prev + cnt : cnt;
                }
                var dLabels = merged.Keys.ToList();
                var dData   = merged.Values.ToList();
                var dColors = dLabels.Select(l => colorMap.TryGetValue(l, out var c) ? c : "#94a3b8").ToList();
                DonutLabels = JsonSerializer.Serialize(dLabels);
                DonutData   = JsonSerializer.Serialize(dData);
                DonutColors = JsonSerializer.Serialize(dColors);

                // â”€â”€ Notifications â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€
                var notifs = new List<object>();

                if (PendingTransport > 0)
                    notifs.Add(new {
                        icon  = "hourglass-split",
                        color = "#f59e0b",
                        bg    = "#fffbeb",
                        title = $"{PendingTransport} request{(PendingTransport==1?"":"s")} need driver assignment",
                        sub   = "Action required now",
                        link  = "/Dashboard/DispatchOfficer/TransportRequests?status=PendingDispatcher",
                        isNew = true
                    });

                if (MaintVehicles > 0)
                    notifs.Add(new {
                        icon  = "tools",
                        color = "#ef4444",
                        bg    = "#fff1f2",
                        title = $"{MaintVehicles} vehicle{(MaintVehicles==1?"":"s")} under maintenance",
                        sub   = "Fleet capacity reduced",
                        link  = "/Dashboard/DispatchOfficer/Vehicles",
                        isNew = false
                    });

                if (ActiveDispatches > 0)
                    notifs.Add(new {
                        icon  = "truck",
                        color = "#6366f1",
                        bg    = "#eef2ff",
                        title = $"{ActiveDispatches} trip{(ActiveDispatches==1?"":"s")} currently in progress",
                        sub   = "Monitor real-time status",
                        link  = "/Dashboard/DispatchOfficer/TransportRequests",
                        isNew = false
                    });

                if (TodayNew > 0)
                    notifs.Add(new {
                        icon  = "plus-circle",
                        color = "#3b82f6",
                        bg    = "#eff6ff",
                        title = $"{TodayNew} new request{(TodayNew==1?"":"s")} created today",
                        sub   = DateTime.Now.ToString("dddd, dd MMM"),
                        link  = "/Dashboard/DispatchOfficer/TransportRequests",
                        isNew = TodayNew > 0
                    });

                if (TodayCompleted > 0)
                    notifs.Add(new {
                        icon  = "check2-circle",
                        color = "#10b981",
                        bg    = "#ecfdf5",
                        title = $"{TodayCompleted} trip{(TodayCompleted==1?"":"s")} completed today",
                        sub   = "Well done!",
                        link  = "/Dashboard/DispatchOfficer/TransportRequests?status=Paid",
                        isNew = false
                    });

                Notifications = notifs.Select(n => (dynamic)n).ToList();
                UnreadCount   = notifs.Count(n => (bool)((dynamic)n).isNew);

                // â”€â”€ Recent transport (last 8, scoped) â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€
                RecentTransport = db.Query<dynamic>(
                    $@"SELECT id, request_number, mahberat_user_name,
                              pickup_location, destination, status,
                              driver_name, vehicle_plate, created_at
                       FROM transport_requests{scWhereW}
                       ORDER BY created_at DESC LIMIT 8", scParam).ToList();

                // â”€â”€ Recent activity log (last 8) â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€
                try {
                    RecentActivity = db.Query<dynamic>(
                        $@"SELECT l.actor_name, l.actor_role, l.from_status,
                                  l.to_status, l.notes, l.created_at, t.request_number
                           FROM transport_request_logs l
                           JOIN transport_requests t ON t.id = l.transport_request_id
                           {(scoped ? "WHERE t.sub_city_id=@ScId" : "")}
                           ORDER BY l.created_at DESC LIMIT 8", scParam).ToList();
                } catch { }
            }
            catch { /* show zeros gracefully */ }

            return Page();
        }
    }
}
