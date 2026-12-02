using System.Globalization;
using ASTRA.Models;
using Astra.Mvc.Helpers;
using Spire.Doc; 

namespace ASTRA.Services;

public class PdfService
{
    private readonly IWebHostEnvironment _env;

    public PdfService(IWebHostEnvironment env)
    {
        _env = env;
    }

    public string GenerateNodinPdf(Reservation reservation, string nodinNumber)
    {
        var templatePath = Path.Combine(_env.WebRootPath, "templates", "NodinTemplate.docx");

        if (!File.Exists(templatePath))
            throw new FileNotFoundException(
                "Template Nota Dinas tidak ditemukan. Pastikan file wwwroot/templates/NodinTemplate.docx ikut ter-deploy.",
                templatePath);

        Document document = new Document();
        document.LoadFromFile(templatePath);

        var culture = new CultureInfo("id-ID");
        var tanggalNodin = WibDateTimeHelper.ToWib(DateTime.UtcNow).ToString("dd MMMM yyyy", culture);
        var tanggalSurat = reservation.CreatedAt.ToString("dd MMMM yyyy", culture);
        var jadwal = reservation.ReservationDate.ToString("dddd, dd MMMM yyyy", culture);
        var waktu = $"{reservation.StartTime:HH\\.mm} - {reservation.EndTime:HH\\.mm}";

        document.Replace("{{NomorNodin}}", nodinNumber, false, true);
        document.Replace("{{NamaHimpunan}}", !string.IsNullOrWhiteSpace(reservation.Organization) ? reservation.Organization : (reservation.Prodi ?? "Organisasi Mahasiswa"), false, true);
        document.Replace("{{TanggalNodin}}", tanggalNodin, false, true);
        document.Replace("{{SuratNomor}}", reservation.NoSurat ?? "-", false, true);
        document.Replace("{{TanggalSurat}}", tanggalSurat, false, true);
        document.Replace("{{NamaAcara}}", reservation.ActivityName, false, true);
        document.Replace("{{Jadwal}}", jadwal, false, true);
        document.Replace("{{Waktu}}", waktu, false, true);
        document.Replace("{{Tempat}}", reservation.Room?.RoomName ?? "-", false, true);

        var folderPath = Path.Combine(_env.WebRootPath, "uploads", "nodin");
        Directory.CreateDirectory(folderPath);

        var fileName = $"Nodin_{reservation.Id}.pdf";
        var fullPath = Path.Combine(folderPath, fileName);

        document.SaveToFile(fullPath, FileFormat.PDF);
        document.Close();

        return $"/uploads/nodin/{fileName}";
    }

    /// <summary>Ubah path web (mis. /uploads/nodin/x.pdf) menjadi path fisik di wwwroot.</summary>
    public string ToPhysicalPath(string webPath) =>
        Path.Combine(_env.WebRootPath, webPath.TrimStart('/', '\\').Replace('/', Path.DirectorySeparatorChar));
}