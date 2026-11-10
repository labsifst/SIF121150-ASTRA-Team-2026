using System.Text.RegularExpressions;
using Astra.Mvc.ViewModels.Mahasiswa;
using ASTRA.Models;

namespace Astra.Mvc.Helpers;

/// <summary>
/// Mengubah teks fasilitas ruangan (Room.Description) menjadi daftar fasilitas yang rapi,
/// lengkap dengan ikon.
/// Format Description yang dikenali (sama dengan yang disimpan Staf Akademik):
///   "Fasilitas: AC, Proyektor, Papan tulis\nDeskripsi: Ruang kelas lantai 2"
/// atau teks biasa "AC, Proyektor, Papan tulis".
/// </summary>
public static class RoomFacilityHelper
{
    private static readonly (string[] Keys, string Tag, string Icon)[] KnownFacilities =
    [
        (new[] { "ac", "air conditioner", "pendingin" },                     "AC",              "bi-snow"),
        (new[] { "proyektor", "projector", "lcd", "infokus", "in focus" },   "Proyektor",       "bi-projector"),
        (new[] { "papan tulis", "whiteboard", "white board", "blackboard" }, "Papan tulis",     "bi-easel"),
        (new[] { "sound", "speaker", "mic", "microphone", "audio" },         "Sound system",    "bi-volume-up"),
        (new[] { "wifi", "wi-fi", "internet" },                              "WiFi",            "bi-wifi"),
        (new[] { "colokan", "stop kontak", "stopkontak", "listrik" },        "Colokan listrik", "bi-plug"),
        (new[] { "podium", "mimbar" },                                       "Podium",          "bi-mic"),
        (new[] { "komputer", "pc", "laptop" },                               "Komputer",        "bi-pc-display"),
        (new[] { "kursi", "bangku" },                                        "Kursi",           "bi-person-workspace"),
        (new[] { "meja" },                                                   "Meja",            "bi-table"),
        (new[] { "layar", "screen", "tv", "televisi" },                      "Layar / TV",      "bi-tv"),
        (new[] { "karpet", "lesehan" },                                      "Lesehan",         "bi-grid-3x3-gap"),
        (new[] { "lab" },                                                    "Laboratorium",    "bi-eyedropper"),
    ];

    public static List<FacilityItemViewModel> GetFacilities(Room room, bool includeLabPermit = true)
    {
        var result = new List<FacilityItemViewModel>();

        foreach (var raw in SplitFacilityText(room.Description))
        {
            var (tag, icon) = Match(raw);
            result.Add(new FacilityItemViewModel { Name = raw, Icon = icon, Tag = tag ?? string.Empty });
        }

        if (includeLabPermit && room.RequiresLabPermit)
        {
            result.Add(new FacilityItemViewModel
            {
                Name = "Butuh izin Kepala Lab",
                Icon = "bi-shield-check",
                Tag = string.Empty
            });
        }

        return result;
    }

    public static string GetFacilitiesText(Room room)
    {
        var items = GetFacilities(room).Select(f => f.Name).ToList();
        return items.Count == 0 ? "Fasilitas belum diisi" : string.Join(", ", items);
    }

    public static string GetShortDescription(Room room)
    {
        if (string.IsNullOrWhiteSpace(room.Description)) return string.Empty;

        var line = room.Description
            .Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .FirstOrDefault(l => l.StartsWith("Deskripsi:", StringComparison.OrdinalIgnoreCase));

        return line is null
            ? string.Empty
            : line.Substring("Deskripsi:".Length).Trim();
    }

    private static List<string> SplitFacilityText(string? description)
    {
        if (string.IsNullOrWhiteSpace(description)) return new List<string>();

        var lines = description.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

        string? facilityText = null;
        var facilityLine = lines.FirstOrDefault(l => l.StartsWith("Fasilitas:", StringComparison.OrdinalIgnoreCase));

        if (facilityLine is not null)
            facilityText = facilityLine.Substring("Fasilitas:".Length);
        else if (!lines.Any(l => l.StartsWith("Deskripsi:", StringComparison.OrdinalIgnoreCase)))
            facilityText = description;

        if (string.IsNullOrWhiteSpace(facilityText)) return new List<string>();

        return facilityText
            .Split(new[] { ',', ';', '|', '\n', '•' }, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Where(x => x.Length > 0 && x != "-")
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    private static (string? Tag, string Icon) Match(string text)
    {
        var lower = text.ToLowerInvariant();

        foreach (var (keys, tag, icon) in KnownFacilities)
        {
            foreach (var key in keys)
            {
                var hit = key.Length <= 3
                    ? Regex.IsMatch(lower, $@"\b{Regex.Escape(key)}\b")
                    : lower.Contains(key);

                if (hit) return (tag, icon);
            }
        }

        return (null, "bi-check2-circle");
    }
}