using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace CleaningManagmentSystem.Pages.Dashboard.DispatchOfficer
{
    public class TransportRequestsModel : PageModel
    {
        // The actual transport request list is rendered client-side via the
        // TransportApiController (/api/transport/requests) which already accepts
        // a ?subCityId= filter. We pass the session SubCityId to the page so
        // the Razor view can wire it into the initial JS fetch call.
        public int  SubCityId   { get; set; }
        public bool IsScoped    { get; set; }
        public string SubCityName { get; set; } = "";

        public IActionResult OnGet()
        {
            var uid  = HttpContext.Session.GetInt32("UserId");
            var role = (HttpContext.Session.GetString("UserRole") ?? "").ToLower();

            if (uid == null)
                return RedirectToPage("/Login");

            if (role is not ("dispatchofficer" or "dispatch_officer" or "manager" or "superadmin"))
                return RedirectToPage("/Login");

            SubCityId   = HttpContext.Session.GetInt32("SubCityId") ?? 0;
            IsScoped    = SubCityId > 0;
            SubCityName = HttpContext.Session.GetString("SubCityName") ?? (IsScoped ? "" : "City-Wide");

            return Page();
        }
    }
}
