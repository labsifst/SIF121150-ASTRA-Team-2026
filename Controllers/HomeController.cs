using Astra.Mvc.Data;
using Astra.Mvc.ViewModels.Public;
using Microsoft.AspNetCore.Mvc;

namespace Astra.Mvc.Controllers;

public class HomeController : Controller
{
    [HttpGet]
    public IActionResult Index()
    {
        return View(AstraDemoData.GetLandingPage());
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public IActionResult Login([Bind(Prefix = "Login")] LoginViewModel login)
    {
        if (!ModelState.IsValid)
        {
            var invalidVm = AstraDemoData.GetLandingPage();
            invalidVm.Login = login;
            return View("Index", invalidVm);
        }

        return login.Role switch
        {
            "Mahasiswa" => RedirectToAction("Index", "Dashboard", new { area = "Mahasiswa" }),
            "StaffAkademik" => RedirectToAction("Index", "Dashboard", new { area = "StaffAkademik" }),
            "Wadek3" => RedirectToAction("Index", "Dashboard", new { area = "Wadek3" }),
            "Kabag" => RedirectToAction("Index", "Dashboard", new { area = "Kabag" }),
            _ => RedirectToAction(nameof(Index))
        };
    }
}