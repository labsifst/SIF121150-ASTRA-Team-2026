using Astra.Mvc.ViewModels.Common;

namespace Astra.Mvc.Helpers;

public static class SidebarFactory
{
    public static List<SidebarItemViewModel> Mahasiswa(string currentAction) => Build(currentAction, "Mahasiswa", new[]
    {
        Item("D", "Dashboard", "Index"),
        Item("K", "Kalender", "Calendar"),
        Item("A", "Ajukan Pinjam", "Submission"),
        Item("R", "Riwayat", "History"),
        Item("P", "Profil", "Profile")
    });

    public static List<SidebarItemViewModel> StaffAkademik(string currentAction) => Build(currentAction, "StaffAkademik", new[]
    {
        Item("D", "Dashboard", "Index"),
        Item("V", "Verifikasi Dokumen", "Verification"),
        Item("R", "Data Ruangan", "Rooms"),
        Item("P", "Detail Persetujuan", "Approvals")
    });

    public static List<SidebarItemViewModel> Wadek3(string currentAction) => Build(currentAction, "Wadek3", new[]
    {
        Item("D", "Dashboard", "Index"),
        Item("P", "Persetujuan", "Approval"),
        Item("L", "Laporan", "Reports"),
        Item("P", "Profil", "Profile")
    });

    public static List<SidebarItemViewModel> Kabag(string currentAction) => Build(currentAction, "Kabag", new[]
    {
        Item("D", "Dashboard", "Index"),
        Item("P", "Profil", "Profile")
    });

    private static SidebarItemViewModel Item(string icon, string label, string action) => new()
    {
        Icon = icon,
        Label = label,
        Action = action,
        Controller = "Dashboard"
    };

    private static List<SidebarItemViewModel> Build(string currentAction, string area, IEnumerable<SidebarItemViewModel> items)
    {
        return items.Select(item => new SidebarItemViewModel
        {
            Area = area,
            Controller = item.Controller,
            Action = item.Action,
            Icon = item.Icon,
            Label = item.Label,
            IsActive = string.Equals(item.Action, currentAction, StringComparison.OrdinalIgnoreCase)
        }).ToList();
    }
}