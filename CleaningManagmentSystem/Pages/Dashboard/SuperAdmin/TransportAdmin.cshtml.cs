using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using CleaningManagmentSystem.Models;

namespace CleaningManagmentSystem.Pages.Dashboard.SuperAdmin
{
    public class TransportAdminModel : SuperAdminPageBase
    {
        public IActionResult OnGet()
        {
            var role = (HttpContext.Session.GetString("UserRole") ?? "").ToLower();
            if (string.IsNullOrEmpty(SessionUser))
                return RedirectToPage("/Login");

            if (IsDevAdmin || IsGlobalSuperAdmin || IsSubCityAdmin ||
                role == "citymanager" || role == "citystaff" || role == "dispatchofficer" || role == "manager")
            {
                return Page();
            }

            return RedirectToPage("/Login");
        }
    }
}
