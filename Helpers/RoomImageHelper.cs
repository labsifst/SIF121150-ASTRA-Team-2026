using System.Text;
using System.Text.RegularExpressions;
using ASTRA.Models;

namespace Astra.Mvc.Helpers;

/// <summary>
/// Foto ruangan yang ikut di dalam PROJECT (folder wwwroot/images/rooms), bukan di database.
/// Foto dicocokkan lewat NAMA ruangan, jadi semua anggota tim yang menarik (git pull) project
/// langsung melihat foto yang sama.
///
/// Aturan nama file: nama ruangan huruf kecil, simbol diganti "-".
///   R. 6.1          ->  r-6-1.jpg   (foto tambahan: r-6-1_2.jpg, r-6-1_3.jpg)
///   Ruang Sidang 2  ->  ruang-sidang-2.png
/// Format yang didukung: .jpg .jpeg .png .webp
/// </summary>
public static class RoomImageHelper
{
    private static readonly string[] Extensions = { ".jpg", ".jpeg", ".png", ".webp" };

    private static string ImagesFolder =>
        Path.Combine(Directory.GetCurrentDirectory(), "wwwroot", "images", "rooms");

    /// <summary>Nama ruangan -> nama dasar file foto. "R. 6.1" menjadi "r-6-1".</summary>
    public static string Slugify(string? name)
    {
        var sb = new StringBuilder();
        var lastDash = false;

        foreach (var ch in (name ?? string.Empty).Trim().ToLowerInvariant())
        {
            if (char.IsLetterOrDigit(ch))
            {
                sb.Append(ch);
                lastDash = false;
            }
            else if (!lastDash && sb.Length > 0)
            {
                sb.Append('-');
                lastDash = true;
            }
        }

        return sb.ToString().Trim('-');
    }

    /// <summary>
    /// Daftar URL foto ruangan. Prioritas:
    /// pertama file di wwwroot/images/rooms yang namanya cocok dengan nama ruangan (ikut project/Git),
    /// kedua foto upload lama di database, hanya jika file-nya ada di laptop ini.
    /// Kosong berarti belum ada foto (tampilan memakai default-room.svg).
    /// </summary>
    public static List<string> GetImageUrls(Room room)
    {
        var urls = new List<string>();
        var slug = Slugify(room.RoomName);

        if (slug.Length > 0 && Directory.Exists(ImagesFolder))
        {
            var pattern = new Regex($@"^{Regex.Escape(slug)}(_\d+)?$", RegexOptions.IgnoreCase);

            urls.AddRange(
                Directory.EnumerateFiles(ImagesFolder)
                    .Where(f => Extensions.Contains(Path.GetExtension(f).ToLowerInvariant())
                             && pattern.IsMatch(Path.GetFileNameWithoutExtension(f)))
                    .OrderBy(f => Path.GetFileNameWithoutExtension(f), StringComparer.OrdinalIgnoreCase)
                    .Select(f => "/images/rooms/" + Path.GetFileName(f)));
        }

        if (urls.Count == 0 && room.ImageUrls is not null)
        {
            urls.AddRange(room.ImageUrls.Where(u => !string.IsNullOrWhiteSpace(u) && FileExists(u)));
        }

        return urls;
    }

    private static bool FileExists(string url)
    {
        if (url.StartsWith("http", StringComparison.OrdinalIgnoreCase)) return true;

        var relative = url.TrimStart('/').Replace('/', Path.DirectorySeparatorChar);
        return File.Exists(Path.Combine(Directory.GetCurrentDirectory(), "wwwroot", relative));
    }
}