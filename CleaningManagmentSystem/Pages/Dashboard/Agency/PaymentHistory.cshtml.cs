using CleaningManagmentSystem.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using MySqlConnector;
using Dapper;

namespace CleaningManagmentSystem.Pages.Dashboard.Agency
{
    public class PaymentHistoryModel : PageModel
    {
        private readonly string _cs;
        public PaymentHistoryModel(IConfiguration cfg)
            => _cs = cfg.GetConnectionString("DefaultConnection") ?? "";

        [BindProperty(SupportsGet = true)] public int?    SubCityId { get; set; }
        [BindProperty(SupportsGet = true)] public string? DateFrom  { get; set; }
        [BindProperty(SupportsGet = true)] public string? DateTo    { get; set; }

        public List<dynamic> SubCities    { get; set; } = new();
        public List<dynamic> ClosedItems  { get; set; } = new();
        public int    TotalCount          { get; set; }
        public decimal TotalAmount        { get; set; }

        public void OnGet()
        {
            var role = HttpContext.Session.GetString("UserRole");
            if (string.IsNullOrEmpty(role) ||
                (!RoleHelper.IsAgencyRole(role) && !RoleHelper.IsDevAdmin(role) && !role.Equals("superadmin", StringComparison.OrdinalIgnoreCase)))
            {
                Response.Redirect("/Login");
                return;
            }

            using var db = new MySqlConnection(_cs);

            try { SubCities = db.Query<dynamic>(
                "SELECT id, name, code FROM sub_cities WHERE is_active=1 ORDER BY name").ToList(); }
            catch { }

            var conditions = new List<string> { "tr.status IN ('Closed','AgencyFinalPayment')" };
            var param = new DynamicParameters();

            if (SubCityId.HasValue && SubCityId > 0)
            { conditions.Add("tr.sub_city_id=@ScId"); param.Add("ScId", SubCityId.Value); }

            if (!string.IsNullOrEmpty(DateFrom))
            { conditions.Add("tr.closed_at>=@Df"); param.Add("Df", DateFrom); }

            if (!string.IsNullOrEmpty(DateTo))
            { conditions.Add("tr.closed_at<=@Dt"); param.Add("Dt", DateTo + " 23:59:59"); }

            var where = "WHERE " + string.Join(" AND ", conditions);

            try
            {
                ClosedItems = db.Query<dynamic>($@"
                    SELECT tr.id, tr.request_number,
                           tr.mahberat_user_name, tr.pickup_location, tr.destination,
                           tr.driver_name, tr.actual_kilogram, tr.transport_cost,
                           tr.transaction_number, tr.paid_at,
                           tr.agency_staff_name, tr.agency_transaction_number,
                           tr.agency_paid_at, tr.agency_notes, tr.closed_at,
                           COALESCE(sc.name,'—') AS sub_city_name, sc.code AS sub_city_code
                    FROM transport_requests tr
                    LEFT JOIN sub_cities sc ON sc.id = tr.sub_city_id
                    {where}
                    ORDER BY tr.closed_at DESC
                    LIMIT 1000", param).ToList();

                TotalCount  = ClosedItems.Count;
                TotalAmount = ClosedItems.Sum(r => (decimal)(r.transport_cost ?? 0m));
            }
            catch { }
        }
    }
}
