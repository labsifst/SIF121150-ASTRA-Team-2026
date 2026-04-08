using Astra.Mvc.Helpers;
using Astra.Mvc.ViewModels.Common;
using Astra.Mvc.ViewModels.Mahasiswa;
using ASTRA.Services;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;

namespace Astra.Mvc.Controllers;

public abstract class BaseDashboardController : Controller
{
    public override void OnActionExecuting(ActionExecutingContext context)
    {
        ViewData["Layout"] = "/Views/Shared/_DashboardLayout.cshtml";

        var roleKey = HttpContext.Session.GetString(AuthService.SessionRoleKey);
        if (string.IsNullOrWhiteSpace(roleKey))
        {
            context.Result = IsAjaxRequest()
                ? Unauthorized()
                : RedirectToAction("Index", "Home");
            return;
        }

        var currentController = context.RouteData.Values["controller"]?.ToString();
        if (!string.IsNullOrWhiteSpace(currentController) &&
            !string.Equals(currentController, roleKey, StringComparison.OrdinalIgnoreCase))
        {
            context.Result = IsAjaxRequest()
                ? Forbid()
                : RedirectToAction("Index", roleKey);
            return;
        }

        ViewData["RoleName"] = HttpContext.Session.GetString(AuthService.SessionRoleDisplayKey) ?? "Pengguna";
        ViewData["UnitName"] = HttpContext.Session.GetString(AuthService.SessionUnitNameKey) ?? "FST UIN Sunan Ampel Surabaya";
        ViewData["AvatarText"] = HttpContext.Session.GetString(AuthService.SessionAvatarTextKey) ?? "A";
        ViewData["CurrentUserName"] = HttpContext.Session.GetString(AuthService.SessionFullNameKey) ?? "Pengguna";

        base.OnActionExecuting(context);
    }

    protected void ConfigureShell(string areaKey, string roleName, string unitName, string avatarText, string currentAction)
    {
        ViewData["Layout"] = "/Views/Shared/_DashboardLayout.cshtml";
        ViewData["RoleName"] = roleName;
        ViewData["UnitName"] = unitName;
        ViewData["AvatarText"] = avatarText;
        ViewData["SidebarItems"] = areaKey switch
        {
            "Mahasiswa" => SidebarFactory.Mahasiswa(currentAction),
            "StaffAkademik" => SidebarFactory.StaffAkademik(currentAction),
            "Wadek3" => SidebarFactory.Wadek3(currentAction),
            "Kabag" => SidebarFactory.Kabag(currentAction),
            _ => new List<SidebarItemViewModel>()
        };
    }

    protected void ConfigureShell(string areaKey, string currentAction)
    {
        var roleName = HttpContext.Session.GetString(AuthService.SessionRoleDisplayKey) ?? "Pengguna";
        var unitName = HttpContext.Session.GetString(AuthService.SessionUnitNameKey) ?? "FST UIN Sunan Ampel Surabaya";
        var avatarText = HttpContext.Session.GetString(AuthService.SessionAvatarTextKey) ?? "A";

        ConfigureShell(areaKey, roleName, unitName, avatarText, currentAction);
    }

    protected ProfileViewModel BuildCurrentProfile(ProfileViewModel fallback)
    {
        return new ProfileViewModel
        {
            FullName = HttpContext.Session.GetString(AuthService.SessionFullNameKey) ?? fallback.FullName,
            Username = HttpContext.Session.GetString(AuthService.SessionUsernameKey) ?? fallback.Username,
            Email = HttpContext.Session.GetString(AuthService.SessionEmailKey) ?? fallback.Email,
            PhoneNumber = HttpContext.Session.GetString(AuthService.SessionPhoneKey) ?? fallback.PhoneNumber
        };
    }

    private bool IsAjaxRequest() =>
        string.Equals(Request.Headers["X-Requested-With"], "XMLHttpRequest", StringComparison.OrdinalIgnoreCase);
}
