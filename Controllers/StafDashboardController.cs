using Astra.Mvc.Controllers;
using Astra.Mvc.Data;
using Microsoft.AspNetCore.Mvc;

namespace Astra.Mvc.Areas.StaffAkademik.Controllers;

[Area("StaffAkademik")]
public class DashboardController : BaseDashboardController
{
    public IActionResult Index()
    {
        ConfigureShell("StaffAkademik", "Staf Akademik", "FST UIN Sunan Ampel Surabaya", "SA", nameof(Index));
        return View(AstraDemoData.GetStaffDashboard());
    }

    public IActionResult Verification()
    {
        ConfigureShell("StaffAkademik", "Staf Akademik", "FST UIN Sunan Ampel Surabaya", "SA", nameof(Verification));
        return View(AstraDemoData.GetVerification());
    }

    public IActionResult Rooms()
    {
        ConfigureShell("StaffAkademik", "Staf Akademik", "FST UIN Sunan Ampel Surabaya", "SA", nameof(Rooms));
        return View(AstraDemoData.GetRoomManagement());
    }

    public IActionResult Approvals()
    {
        ConfigureShell("StaffAkademik", "Staf Akademik", "FST UIN Sunan Ampel Surabaya", "SA", nameof(Approvals));
        return View("Verification", AstraDemoData.GetVerification());
    }
}