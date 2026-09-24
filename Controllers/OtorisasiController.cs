using ASTRA.Services;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace Astra.Mvc.Controllers;

/// <summary>
/// Controller untuk validasi status sesi yang sedang aktif.
/// </summary>
public class OtorisasiController : Controller
{
    private readonly AuthService _authService;

    public OtorisasiController(AuthService authService)
    {
        _authService = authService;
    }

    /// <summary>
    /// Cek status login dan redirect ke dashboard yang sesuai.
    /// </summary>
    [HttpGet]
    public async Task<IActionResult> Index(string? returnUrl = null)
    {
        var roleKey = await GetValidatedRoleKeyAsync();
        if (string.IsNullOrWhiteSpace(roleKey))
            return RedirectToAction("Index", "Home");

        return RedirectToAuthorizedDestination(roleKey, returnUrl);
    }

    /// <summary>
    /// Endpoint JSON untuk cek status sesi (dipakai AJAX).
    /// </summary>
    [HttpGet]
    public async Task<IActionResult> Status()
    {
        var roleKey = await GetValidatedRoleKeyAsync();
        if (string.IsNullOrWhiteSpace(roleKey))
        {
            return Json(new
            {
                isAuthenticated = false,
                roleKey         = string.Empty,
                redirectUrl     = Url.Action("Index", "Home")
            });
        }

        return Json(new
        {
            isAuthenticated = true,
            roleKey,
            redirectUrl = Url.Action("Index", roleKey)
        });
    }


    // ── Privates ───────────────────────────────────────────────────────────────

    /// <summary>
    /// Validasi session dari cookie + database. Return roleKey jika valid, null jika tidak.
    /// </summary>
    private async Task<string?> GetValidatedRoleKeyAsync()
    {
        var token   = HttpContext.Session.GetString(AuthService.SessionTokenKey);
        var roleKey = HttpContext.Session.GetString(AuthService.SessionRoleKey)?.Trim();

        if (string.IsNullOrWhiteSpace(token) || string.IsNullOrWhiteSpace(roleKey))
        {
            HttpContext.Session.Clear();
            return null;
        }

        // Validasi token ke database
        var user = await _authService.GetAuthenticatedUserAsync(token);
        if (user is null)
        {
            HttpContext.Session.Clear();
            return null;
        }

        return user.RoleKey;
    }

    private IActionResult RedirectToAuthorizedDestination(string roleKey, string? returnUrl)
    {
        if (!string.IsNullOrWhiteSpace(returnUrl) &&
            Url.IsLocalUrl(returnUrl) &&
            !string.Equals(returnUrl, "/", StringComparison.Ordinal))
        {
            var targetController = returnUrl.Split('?', 2)[0].Trim('/')
                .Split('/', StringSplitOptions.RemoveEmptyEntries)
                .FirstOrDefault() ?? string.Empty;

            if (string.Equals(targetController, roleKey, StringComparison.OrdinalIgnoreCase))
                return LocalRedirect(returnUrl);
        }

        return RedirectToRoute(new { controller = roleKey, action = "Index" });
    }
}
