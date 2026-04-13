using Astra.Mvc.ViewModels.Common;
using ASTRA.Services;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;

namespace Astra.Mvc.Controllers;

public abstract class BaseDashboardController : Controller
{
    public override void OnActionExecuting(ActionExecutingContext context)
    {
        var roleKey = HttpContext.Session.GetString(AuthService.SessionRoleKey);

        // Jika tidak ada session → redirect ke login
        if (string.IsNullOrWhiteSpace(roleKey))
        {
            context.Result = IsAjaxRequest()
                ? Unauthorized()
                : RedirectToAction("Index", "Home");
            return;
        }

        // Ambil nama controller dari route (ASP.NET sudah strip suffix "Controller")
        var currentController = context.RouteData.Values["controller"]?.ToString() ?? string.Empty;

        // Jika controller tidak cocok dengan role → redirect ke dashboard role yang benar
        // Gunakan RedirectToRoute bukan RedirectToAction untuk hindari infinite loop
        if (!string.IsNullOrWhiteSpace(currentController) &&
            !string.Equals(currentController, roleKey, StringComparison.OrdinalIgnoreCase))
        {
            if (IsAjaxRequest())
            {
                context.Result = Forbid();
            }
            else
            {
                context.Result = new RedirectToRouteResult(new RouteValueDictionary
                {
                    ["controller"] = roleKey,
                    ["action"]     = "Index"
                });
            }
            return;
        }

        ViewData["Layout"]        = "/Views/Shared/_DashboardLayout.cshtml";
        ViewData["RoleName"]      = HttpContext.Session.GetString(AuthService.SessionRoleDisplayKey) ?? "Pengguna";
        ViewData["UnitName"]      = HttpContext.Session.GetString(AuthService.SessionUnitNameKey)    ?? "FST UIN Sunan Ampel Surabaya";
        ViewData["AvatarText"]    = HttpContext.Session.GetString(AuthService.SessionAvatarTextKey)  ?? "A";
        ViewData["CurrentUserName"] = HttpContext.Session.GetString(AuthService.SessionFullNameKey)  ?? "Pengguna";

        base.OnActionExecuting(context);
    }

    protected void ConfigureShell(string areaKey, string currentAction)
    {
        ViewData["Layout"]       = "/Views/Shared/_DashboardLayout.cshtml";
        ViewData["RoleName"]     = HttpContext.Session.GetString(AuthService.SessionRoleDisplayKey) ?? "Pengguna";
        ViewData["UnitName"]     = HttpContext.Session.GetString(AuthService.SessionUnitNameKey)    ?? "FST UIN Sunan Ampel Surabaya";
        ViewData["AvatarText"]   = HttpContext.Session.GetString(AuthService.SessionAvatarTextKey)  ?? "A";
        ViewData["SidebarItems"] = BuildSidebar(areaKey, currentAction);
    }

    protected ProfileViewModel BuildCurrentProfile(ProfileViewModel fallback) => new()
    {
        FullName    = HttpContext.Session.GetString(AuthService.SessionFullNameKey)  ?? fallback.FullName,
        Username    = HttpContext.Session.GetString(AuthService.SessionUsernameKey)  ?? fallback.Username,
        Email       = HttpContext.Session.GetString(AuthService.SessionEmailKey)     ?? fallback.Email,
        PhoneNumber = HttpContext.Session.GetString(AuthService.SessionPhoneKey)     ?? fallback.PhoneNumber
    };

    private bool IsAjaxRequest() =>
        string.Equals(Request.Headers["X-Requested-With"], "XMLHttpRequest", StringComparison.OrdinalIgnoreCase);

    private static List<SidebarItemViewModel> BuildSidebar(string areaKey, string currentAction) =>
        areaKey switch
        {
            "Mahasiswa"     => Build(currentAction, "Mahasiswa", new[]
            {
                Item("D", "Dashboard",     "Index"),
                Item("K", "Kalender",      "Calendar"),
                Item("A", "Ajukan Pinjam", "Submission"),
                Item("R", "Riwayat",       "History"),
                Item("P", "Profil",        "Profile")
            }),
            "StaffAkademik" => Build(currentAction, "StaffAkademik", new[]
            {
                Item("D", "Dashboard",          "Index"),
                Item("V", "Verifikasi Dokumen", "Verification"),
                Item("R", "Data Ruangan",       "Rooms")
            }),
            "Wadek3"        => Build(currentAction, "Wadek3", new[]
            {
                Item("D", "Dashboard",   "Index"),
                Item("P", "Persetujuan", "Approval"),
                Item("L", "Laporan",     "Reports"),
                Item("F", "Profil",      "Profile")
            }),
            "Kabag"         => Build(currentAction, "Kabag", new[]
            {
                Item("D", "Dashboard", "Index"),
                Item("P", "Profil",    "Profile")
            }),
            _ => new List<SidebarItemViewModel>()
        };

    private static SidebarItemViewModel Item(string icon, string label, string action) =>
        new() { Icon = icon, Label = label, Action = action };

    private static List<SidebarItemViewModel> Build(
        string currentAction, string controller, IEnumerable<SidebarItemViewModel> items) =>
        items.Select(item => new SidebarItemViewModel
        {
            Controller = controller,
            Action     = item.Action,
            Icon       = item.Icon,
            Label      = item.Label,
            IsActive   = string.Equals(item.Action, currentAction, StringComparison.OrdinalIgnoreCase)
        }).ToList();
}
