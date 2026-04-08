using Astra.Mvc.Data;
using Astra.Mvc.ViewModels.Public;
using ASTRA.Services;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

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
        if (!string.IsNullOrWhiteSpace(roleKey))
            return RedirectToAction("Index", roleKey);

        return View(AstraDemoData.GetLandingPage());
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Login([Bind(Prefix = "Login")] LoginViewModel login)
    {
        if (!ModelState.IsValid)
            return BuildLandingPage(login);

        var result = await _authService.LoginAsync(login.CampusId, login.Password, login.Role);
        if (!result.IsSuccess || result.User is null)
        {
            ModelState.AddModelError(string.Empty, result.Message);
            return BuildLandingPage(login);
        }

        SaveAuthenticatedSession(result.Token, result.User);
        return RedirectToAction("Index", result.User.RoleKey);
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

    private IActionResult BuildLandingPage(LoginViewModel login)
    {
        var vm = AstraDemoData.GetLandingPage();
        vm.Login = login;
        return View("Index", vm);
    }

    private void SaveAuthenticatedSession(string token, AuthenticatedUser user)
    {
        HttpContext.Session.SetString(AuthService.SessionTokenKey, token);
        HttpContext.Session.SetString(AuthService.SessionRoleKey, user.RoleKey);
        HttpContext.Session.SetString(AuthService.SessionRoleDisplayKey, user.RoleDisplayName);
        HttpContext.Session.SetString(AuthService.SessionUnitNameKey, user.UnitName);
        HttpContext.Session.SetString(AuthService.SessionAvatarTextKey, user.AvatarText);
        HttpContext.Session.SetString(AuthService.SessionFullNameKey, user.FullName);
        HttpContext.Session.SetString(AuthService.SessionUsernameKey, user.Username);
        HttpContext.Session.SetString(AuthService.SessionEmailKey, user.Email);
        HttpContext.Session.SetString(AuthService.SessionPhoneKey, user.PhoneNumber ?? string.Empty);

        if (user.UserId.HasValue)
            HttpContext.Session.SetString(AuthService.SessionUserIdKey, user.UserId.Value.ToString());
        else
            HttpContext.Session.Remove(AuthService.SessionUserIdKey);
    }
}
