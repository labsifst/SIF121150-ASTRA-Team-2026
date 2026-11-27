using Astra.Mvc.ViewModels.Public;
using ASTRA.Services;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Astra.Mvc.ViewModels.Common;

namespace Astra.Mvc.Controllers;

public class HomeController : Controller
{
    private readonly AuthService _authService;

    public HomeController(AuthService authService)
    {
        _authService = authService;
    }

    [HttpGet]
    public IActionResult Index()
    {
        var roleKey = HttpContext.Session.GetString(AuthService.SessionRoleKey);

        // Sudah login → redirect ke dashboard sesuai role
        // Gunakan RedirectToRoute agar tidak bisa loop dengan BaseDashboardController
        if (!string.IsNullOrWhiteSpace(roleKey))
        {
            return RedirectToRoute(new { controller = roleKey, action = "Index" });
        }

        return View(new LandingPageViewModel());
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Login([Bind(Prefix = "Login")] LoginViewModel login)
    {
        if (!ModelState.IsValid)
            return View("Index", new LandingPageViewModel { Login = login });

        var result = await _authService.LoginAsync(login.CampusId, login.Password);
        if (!result.IsSuccess || result.User is null)
        {
            ModelState.AddModelError(string.Empty, result.Message);
            return View("Index", new LandingPageViewModel { Login = login });
        }

        SaveSession(result.Token, result.User);

        // Redirect langsung ke route controller sesuai role
        return RedirectToRoute(new { controller = result.User.RoleKey, action = "Index" });
    }

    [HttpGet]
    public IActionResult Register()
    {
        var roleKey = HttpContext.Session.GetString(AuthService.SessionRoleKey);
        if (!string.IsNullOrWhiteSpace(roleKey))
            return RedirectToRoute(new { controller = roleKey, action = "Index" });

        return View(new RegisterViewModel());
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Register(RegisterViewModel model)
    {
        if (!ModelState.IsValid)
            return View(model);

        var result = await _authService.RegisterAsync(
            model.FullName,
            model.Username,
            model.Email,
            model.PhoneNumber,
            model.Password);

        if (!result.IsSuccess)
        {
            ModelState.AddModelError(string.Empty, result.Message);
            return View(model);
        }

        TempData["SuccessMessage"] = result.Message;
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Logout()
    {
        var token = HttpContext.Session.GetString(AuthService.SessionTokenKey);
        await _authService.LogoutAsync(token);
        HttpContext.Session.Clear();
        return RedirectToAction(nameof(Index));
    }

    private void SaveSession(string token, AuthenticatedUser user)
    {
        HttpContext.Session.SetString(AuthService.SessionTokenKey,       token);
        HttpContext.Session.SetString(AuthService.SessionRoleKey,        user.RoleKey);
        HttpContext.Session.SetString(AuthService.SessionRoleNameKey,    user.RoleName);
        HttpContext.Session.SetString(AuthService.SessionRoleDisplayKey, user.RoleDisplayName);
        HttpContext.Session.SetString(AuthService.SessionUnitNameKey,    user.UnitName);
        HttpContext.Session.SetString(AuthService.SessionAvatarTextKey,  user.AvatarText);
        HttpContext.Session.SetString(AuthService.SessionFullNameKey,    user.FullName);
        HttpContext.Session.SetString(AuthService.SessionUsernameKey,    user.Username);
        HttpContext.Session.SetString(AuthService.SessionEmailKey,       user.Email);
        HttpContext.Session.SetString(AuthService.SessionPhoneKey,       user.PhoneNumber ?? string.Empty);
        HttpContext.Session.SetString(AuthService.SessionNimKey, user.Nim ?? string.Empty);

        if (user.UserId.HasValue)
            HttpContext.Session.SetString(AuthService.SessionUserIdKey, user.UserId.Value.ToString());
        else
            HttpContext.Session.Remove(AuthService.SessionUserIdKey);
    }
}
