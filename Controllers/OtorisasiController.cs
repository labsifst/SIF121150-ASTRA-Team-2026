using ASTRA.Services;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace Astra.Mvc.Controllers;

public class OtorisasiController : Controller
{
    private const string DemoTokenPrefix = "demo-";

    private readonly AuthService _authService;

    public OtorisasiController(AuthService authService)
    {
        _authService = authService;
    }

    [HttpGet]
    public async Task<IActionResult> Index(string? returnUrl = null)
    {
        var validation = await ValidateCurrentSessionAsync();
        if (!validation.IsAuthorized || validation.User is null)
            return RedirectToAction("Index", "Home");

        return RedirectToAuthorizedDestination(validation.User.RoleKey, returnUrl);
    }

    [HttpGet]
    public async Task<IActionResult> Role(string roleKey, string? returnUrl = null)
    {
        var validation = await ValidateCurrentSessionAsync();
        if (!validation.IsAuthorized || validation.User is null)
            return RedirectToAction("Index", "Home");

        var normalizedRole = NormalizeRoleKey(roleKey);
        if (string.IsNullOrWhiteSpace(normalizedRole))
            return RedirectToAction("Index", validation.User.RoleKey);

        if (!string.Equals(validation.User.RoleKey, normalizedRole, StringComparison.OrdinalIgnoreCase))
            return RedirectToAction("Index", validation.User.RoleKey);

        return RedirectToAuthorizedDestination(validation.User.RoleKey, returnUrl);
    }

    [HttpGet]
    public async Task<IActionResult> Status()
    {
        var validation = await ValidateCurrentSessionAsync();
        if (!validation.IsAuthorized || validation.User is null)
        {
            return Json(new
            {
                isAuthenticated = false,
                roleKey = string.Empty,
                roleDisplayName = string.Empty,
                redirectUrl = Url.Action("Index", "Home")
            });
        }

        return Json(new
        {
            isAuthenticated = true,
            roleKey = validation.User.RoleKey,
            roleDisplayName = validation.User.RoleDisplayName,
            redirectUrl = Url.Action("Index", validation.User.RoleKey)
        });
    }

    private async Task<AuthValidationResult> ValidateCurrentSessionAsync()
    {
        var token = HttpContext.Session.GetString(AuthService.SessionTokenKey);
        var sessionUser = BuildSessionUser();

        if (string.IsNullOrWhiteSpace(token) || sessionUser is null)
        {
            HttpContext.Session.Clear();
            return AuthValidationResult.Fail();
        }

        if (token.StartsWith(DemoTokenPrefix, StringComparison.OrdinalIgnoreCase))
            return AuthValidationResult.Success(sessionUser);

        var authenticatedUser = await _authService.GetAuthenticatedUserAsync(token);
        if (authenticatedUser is null)
        {
            HttpContext.Session.Clear();
            return AuthValidationResult.Fail();
        }

        SaveAuthenticatedSession(token, authenticatedUser);
        return AuthValidationResult.Success(authenticatedUser);
    }

    private IActionResult RedirectToAuthorizedDestination(string roleKey, string? returnUrl)
    {
        var safeReturnUrl = ResolveReturnUrl(roleKey, returnUrl);
        if (!string.IsNullOrWhiteSpace(safeReturnUrl))
            return LocalRedirect(safeReturnUrl);

        return RedirectToAction("Index", roleKey);
    }

    private string? ResolveReturnUrl(string roleKey, string? returnUrl)
    {
        if (string.IsNullOrWhiteSpace(returnUrl) ||
            string.Equals(returnUrl, "/", StringComparison.Ordinal) ||
            !Url.IsLocalUrl(returnUrl))
        {
            return null;
        }

        var targetController = ExtractControllerKey(returnUrl);
        if (!string.IsNullOrWhiteSpace(targetController) &&
            !string.Equals(targetController, roleKey, StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }

        return returnUrl;
    }

    private static string ExtractControllerKey(string returnUrl)
    {
        var path = returnUrl.Split('?', 2)[0].Trim('/');
        if (string.IsNullOrWhiteSpace(path))
            return string.Empty;

        return path
            .Split('/', StringSplitOptions.RemoveEmptyEntries)
            .FirstOrDefault() ?? string.Empty;
    }

    private AuthenticatedUser? BuildSessionUser()
    {
        var roleKey = NormalizeRoleKey(HttpContext.Session.GetString(AuthService.SessionRoleKey));
        if (string.IsNullOrWhiteSpace(roleKey))
            return null;

        return new AuthenticatedUser(
            ParseUserId(HttpContext.Session.GetString(AuthService.SessionUserIdKey)),
            roleKey,
            HttpContext.Session.GetString(AuthService.SessionRoleDisplayKey) ?? roleKey,
            HttpContext.Session.GetString(AuthService.SessionUnitNameKey) ?? "FST UIN Sunan Ampel Surabaya",
            HttpContext.Session.GetString(AuthService.SessionAvatarTextKey) ?? "A",
            HttpContext.Session.GetString(AuthService.SessionFullNameKey) ?? "Pengguna",
            HttpContext.Session.GetString(AuthService.SessionUsernameKey) ?? string.Empty,
            HttpContext.Session.GetString(AuthService.SessionEmailKey) ?? string.Empty,
            HttpContext.Session.GetString(AuthService.SessionPhoneKey),
            true
        );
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

    private static Guid? ParseUserId(string? rawUserId) =>
        Guid.TryParse(rawUserId, out var userId) ? userId : null;

    private static string NormalizeRoleKey(string? roleKey)
    {
        if (string.IsNullOrWhiteSpace(roleKey))
            return string.Empty;

        return roleKey.Trim().ToLowerInvariant() switch
        {
            "mahasiswa" => "Mahasiswa",
            "staffakademik" => "StaffAkademik",
            "staf akademik" => "StaffAkademik",
            "staff akademik" => "StaffAkademik",
            "wadek3" => "Wadek3",
            "wakil dekan 3" => "Wadek3",
            "kabag" => "Kabag",
            "kepala bagian" => "Kabag",
            _ => roleKey.Trim()
        };
    }

    private sealed record AuthValidationResult(bool IsAuthorized, AuthenticatedUser? User)
    {
        public static AuthValidationResult Success(AuthenticatedUser user) => new(true, user);

        public static AuthValidationResult Fail() => new(false, null);
    }
}
