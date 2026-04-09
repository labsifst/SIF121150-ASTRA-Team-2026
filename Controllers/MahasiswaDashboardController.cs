using Astra.Mvc.Controllers;
using Astra.Mvc.Data;
using ASTRA.Services; // Tambahkan ini
using Microsoft.AspNetCore.Mvc;

namespace Astra.Mvc.Mahasiswa.Controllers;

public class MahasiswaController : BaseDashboardController
{
    private readonly ReservationService _reservationSvc;
    private readonly RoomService _roomSvc;

    public MahasiswaController(ReservationService reservationSvc, RoomService roomSvc)
    {
        _reservationSvc = reservationSvc;
        _roomSvc = roomSvc;
    }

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

    public async Task<IActionResult> Submission()
    {
        ConfigureShell("Mahasiswa", "Mahasiswa", "FST UIN Sunan Ampel Surabaya", "M", nameof(Submission));
        
        ViewData["Rooms"] = await _roomSvc.GetAllAsync();
        return View();
    }

    public async Task<IActionResult> History()
    {
        ConfigureShell("Mahasiswa", "Mahasiswa", "FST UIN Sunan Ampel Surabaya", "M", nameof(History));

        var userIdString = HttpContext.Session.GetString(AuthService.SessionUserIdKey);
        if (Guid.TryParse(userIdString, out Guid userId))
        {
            var userHistory = await _reservationSvc.GetByUserAsync(userId);
            return View(userHistory);
        }

        return RedirectToAction("Index", "Home");
    }

    public IActionResult Profile()
    {
        ConfigureShell("Mahasiswa", "Mahasiswa", "FST UIN Sunan Ampel Surabaya", "M", nameof(Profile));
        
        return View(BuildCurrentProfile(AstraDemoData.GetStudentProfile()));
    }
}