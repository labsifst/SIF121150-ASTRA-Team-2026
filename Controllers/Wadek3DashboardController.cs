using Astra.Mvc.Controllers;
using Astra.Mvc.Data;
using Microsoft.AspNetCore.Mvc;

namespace Astra.Mvc.Areas.Wadek3.Controllers;

[Area("Wadek3")]
public class DashboardController : BaseDashboardController
{
    public IActionResult Index()
    {
        ConfigureShell("Wadek3", "Wakil Dekan 3", "FST UIN Sunan Ampel Surabaya", "W3", nameof(Index));
        return View(AstraDemoData.GetWadekDashboard());
    }

    public IActionResult Approval()
    {
        ConfigureShell("Wadek3", "Wakil Dekan 3", "FST UIN Sunan Ampel Surabaya", "W3", nameof(Approval));
        return View(AstraDemoData.GetApproval());
    }

    public IActionResult Reports()
    {
        ConfigureShell("Wadek3", "Wakil Dekan 3", "FST UIN Sunan Ampel Surabaya", "W3", nameof(Reports));
        return View(AstraDemoData.GetReports());
    }

    public IActionResult Profile()
    {
        ConfigureShell("Wadek3", "Wakil Dekan 3", "FST UIN Sunan Ampel Surabaya", "W3", nameof(Profile));
        return View(AstraDemoData.GetWadekProfile());
    }
}