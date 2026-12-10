using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using CleaningManagmentSystem.Models;

namespace CleaningManagmentSystem.Pages.Dashboard.SuperAdmin
{
    /// <summary>
    /// Base class for every SuperAdmin sub-page.
    ///
    /// Access tiers allowed:
    ///   devadmin      → full access to everything, no sub-city scope
    ///   superadmin sc=0 → global superadmin, full access
    ///   superadmin sc>0 → sub-city admin, scoped access
    ///
    /// Any other role is redirected to /Login.
    /// </summary>
    public abstract class SuperAdminPageBase : PageModel
    {
        // ── Session shortcuts ─────────────────────────────────────────────
        protected string SessionRole
            => HttpContext.Session.GetString("UserRole") ?? "";

        protected string SessionUser
            => HttpContext.Session.GetString("UserName") ?? "";

        protected int SessionSubCityId
            => HttpContext.Session.GetInt32("SubCityId") ?? 0;

        protected bool IsDevAdmin
            => RoleHelper.IsDevAdmin(SessionRole);

        protected bool IsGlobalSuperAdmin
            => SessionRole.Equals("superadmin", StringComparison.OrdinalIgnoreCase)
               && SessionSubCityId == 0;

        protected bool IsSubCityAdmin
            => RoleHelper.IsSubCityAdmin(SessionRole, SessionSubCityId);

        // ── Main guard ────────────────────────────────────────────────────
        /// <summary>
        /// Returns a redirect to /Login if the user is not an admin of any tier.
        /// Returns null if access is allowed — proceed normally.
        /// </summary>
        protected IActionResult? RequireAdminAccess()
        {
            if (string.IsNullOrEmpty(SessionUser))
                return RedirectToPage("/Login");

            if (IsDevAdmin || IsGlobalSuperAdmin || IsSubCityAdmin)
                return null;   // ✓ access granted

            return RedirectToPage("/Login");
        }

        /// <summary>
        /// Returns true when the current admin should see data for all sub-cities.
        /// devadmin and global superadmin → true.
        /// sub-city admin → false (scoped to their sub-city only).
        /// </summary>
        protected bool IsCityWide => IsDevAdmin || IsGlobalSuperAdmin;
    }
}
