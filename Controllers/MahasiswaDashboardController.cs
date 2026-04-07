using Astra.Mvc.Controllers;
using Astra.Mvc.Data;
using Microsoft.AspNetCore.Mvc;

namespace Astra.Mvc.Mahasiswa.Controllers;

public class MahasiswaController : BaseDashboardController
{
    public IActionResult Index()
    {
        ConfigureShell("Mahasiswa", "Mahasiswa", "FST UIN Sunan Ampel Surabaya", "M", nameof(Index));
        return View(AstraDemoData.GetStudentDashboard());
    }

    public IActionResult Calendar()
    {
        ConfigureShell("Mahasiswa", "Mahasiswa", "FST UIN Sunan Ampel Surabaya", "M", nameof(Calendar));
        return View(AstraDemoData.GetCalendar());
    }

    public IActionResult Submission()
    {
        ConfigureShell("Mahasiswa", "Mahasiswa", "FST UIN Sunan Ampel Surabaya", "M", nameof(Submission));
        return View(AstraDemoData.GetSubmission());
    }

    public IActionResult History()
    {
        ConfigureShell("Mahasiswa", "Mahasiswa", "FST UIN Sunan Ampel Surabaya", "M", nameof(History));
        return View(AstraDemoData.GetHistory());
    }

    public IActionResult Profile()
    {
        ConfigureShell("Mahasiswa", "Mahasiswa", "FST UIN Sunan Ampel Surabaya", "M", nameof(Profile));
        return View(AstraDemoData.GetStudentProfile());
    }
}