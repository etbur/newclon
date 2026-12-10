using Microsoft.Extensions.Configuration;

namespace CleaningManagmentSystem.Pages.Dashboard.SuperAdmin
{
    /// <summary>
    /// SuperAdmin Drivers &amp; Representatives page — reuses Manager.DriversModel
    /// so Admin has full driver registration, editing, vehicle assignment,
    /// company/mahberat linking, and status management across all categories.
    /// </summary>
    public class DriversModel : CleaningManagmentSystem.Pages.Dashboard.Manager.DriversModel
    {
        public DriversModel(IConfiguration cfg) : base(cfg) { }
    }
}
