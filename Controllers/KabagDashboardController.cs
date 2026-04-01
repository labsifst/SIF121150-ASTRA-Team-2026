using Astra.Mvc.Controllers;
using Astra.Mvc.Data;
using Microsoft.AspNetCore.Mvc;

namespace Astra.Mvc.Areas.Kabag.Controllers;

[Area("Kabag")]
public class DashboardController : BaseDashboardController
{
    public IActionResult Index()
    {
        ConfigureShell("Kabag", "Kepala Bagian", "FST UIN Sunan Ampel Surabaya", "K", nameof(Index));
        return View(AstraDemoData.GetReports());
    }

    public IActionResult Profile()
    {
        ConfigureShell("Kabag", "Kepala Bagian", "FST UIN Sunan Ampel Surabaya", "K", nameof(Profile));
        return View(AstraDemoData.GetKabagProfile());
    }
}