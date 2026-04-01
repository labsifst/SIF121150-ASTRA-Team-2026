using Astra.Mvc.Helpers;
using Astra.Mvc.ViewModels.Common;
using Microsoft.AspNetCore.Mvc;

namespace Astra.Mvc.Controllers;

public abstract class BaseDashboardController : Controller
{
    protected void ConfigureShell(string areaKey, string roleName, string unitName, string avatarText, string currentAction)
    {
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
}