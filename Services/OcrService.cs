using System.Text.RegularExpressions;
using System.Drawing;
using System.Drawing.Imaging;
using Tesseract;
using Docnet.Core;
using Docnet.Core.Models;
using Docnet.Core.Readers;

namespace ASTRA.Services;
public sealed class OcrExtractionResult
{
    public bool Success { get; set; }
    public string Message { get; set; } = string.Empty;
    public string Source { get; set; } = string.Empty;
    public string? ActivityName { get; set; }
    public string? Organization { get; set; }
    public string? LetterNumber { get; set; }
    public string? Date { get; set; }
    public string? StartTime { get; set; }
    public string? EndTime { get; set; }
    public string? ParticipantCount { get; set; }
}
public class OcrService
{
    private readonly IConfiguration _config;
    private readonly ILogger<OcrService> _logger;

    public OcrService(
    IConfiguration config,
    ILogger<OcrService> logger)
    {
        _config = config;
        _logger = logger;
    }

    public async Task<OcrExtractionResult> ExtractAsync(
    byte[] fileBytes,
    string fileName)
    {
        try
        {
            var imageBytes =
                await ConvertToPngBytesAsync(
                    fileBytes,
                    fileName);

            if (imageBytes == null)
            {
                return Fail(
                    "Dokumen tidak dapat diproses."
                );
            }

            var text = RunTesseract(imageBytes);

            if (string.IsNullOrWhiteSpace(text))
            {
                return Fail(
                    "OCR gagal membaca isi surat."
                );
            }

            var result =
                ParseStructuredFields(text);

            result.Source = "tesseract";

            result.Message =
                "Surat berhasil diproses.";

            return result;
        }
        catch (Exception ex)
        {
            _logger.LogError(
                ex,
                "Gagal convert PDF ke image");

            Console.WriteLine(ex.ToString());

            return Fail(
                "Terjadi kesalahan saat memproses surat."
            );
        }
    }
    private string? RunTesseract(byte[] imageBytes)
    {
        try
        {
            var tessDataPath =
                Path.Combine(
                    Directory.GetCurrentDirectory(),
                    "tessdata");

            if (!Directory.Exists(tessDataPath))
            {
                _logger.LogWarning(
                    "Direktori tessdata tidak ditemukan: {Path}",
                    tessDataPath);

                return null;
            }

            _logger.LogInformation(
                "Tessdata path = {Path}",
                tessDataPath);

            using var engine =
                new TesseractEngine(
                    tessDataPath,
                    "ind+eng",
                    EngineMode.Default);

            _logger.LogInformation(
                "Tesseract engine berhasil dibuat");

            using var img =
                Pix.LoadFromMemory(imageBytes);

            _logger.LogInformation(
                "Image berhasil diload");

            using var page =
                engine.Process(img);

            _logger.LogInformation(
                "OCR process selesai");

            var text = page.GetText();

            _logger.LogInformation(
                "Jumlah karakter OCR = {Count}",
                text?.Length ?? 0);

            _logger.LogInformation(
                "HASIL OCR:\n{Text}",
                text);

            return text;
        }
        catch (Exception ex)
        {
            _logger.LogWarning(
                ex,
                "Tesseract gagal memproses gambar.");

            return null;
        }
    }

    private async Task<byte[]?> ConvertToPngBytesAsync(byte[] fileBytes, string fileName)
    {
        var ext = Path.GetExtension(fileName).ToLowerInvariant();

        if (ext is ".jpg" or ".jpeg" or ".png")
            return fileBytes;

        if (ext == ".pdf")
        {
            try
            {
                var tempPdf = Path.Combine(
                    Path.GetTempPath(),
                    $"{Guid.NewGuid()}.pdf");

                await File.WriteAllBytesAsync(
                    tempPdf,
                    fileBytes);

                _logger.LogInformation(
                    "PDF berhasil dibuka");

                using var docReader =
                    DocLib.Instance.GetDocReader(
                        tempPdf,
                        new PageDimensions(2000, 2000));

                using var pageReader =
                    docReader.GetPageReader(0);

                var rawBytes =
                    pageReader.GetImage();

                var width =
                    pageReader.GetPageWidth();

                var height =
                    pageReader.GetPageHeight();

                _logger.LogInformation(
                    "PDF berhasil dibaca. Width={Width}, Height={Height}, Bytes={Bytes}",
                     width,
                    height,
                    rawBytes.Length);

                using var bitmap =
                    new System.Drawing.Bitmap(
                        width,
                        height,
                        System.Drawing.Imaging.PixelFormat.Format32bppArgb);

                var bitmapData =
                    bitmap.LockBits(
                        new Rectangle(0, 0, width, height),
                        System.Drawing.Imaging.ImageLockMode.WriteOnly,
                        bitmap.PixelFormat);

                System.Runtime.InteropServices.Marshal.Copy(
                    rawBytes,
                    0,
                    bitmapData.Scan0,
                    rawBytes.Length);

                bitmap.UnlockBits(bitmapData);

                using var ms =
                    new MemoryStream();

                bitmap.Save(
                    ms,
                    System.Drawing.Imaging.ImageFormat.Png);

                _logger.LogInformation(
                    "PDF berhasil dikonversi ke PNG. Size={Size}",
                    ms.Length);

                return ms.ToArray();
            }
            catch (Exception ex)
            {
                _logger.LogError(
                    ex,
                    "Gagal convert PDF");

                Console.WriteLine(ex.ToString());

                return null;
            }
        }

        _logger.LogWarning("Format file {Ext} tidak didukung untuk OCR.", ext);
        return fileBytes;
    }

    private static OcrExtractionResult ParseStructuredFields(string text)
    {
        var result = new OcrExtractionResult();

        var lines = text
            .Split(new[] { "\r\n", "\n" }, StringSplitOptions.RemoveEmptyEntries)
            .Select(x => x.Trim())
            .ToList();

        foreach (var line in lines)
        {
            Console.WriteLine($"LINE => {line}");
        }

        result.LetterNumber = ExtractLetterNumber(lines);
        result.ActivityName = ExtractActivityName(lines, text);
        result.Organization = ExtractOrganization(lines, text);
        result.Date = ExtractActivityDate(lines);
        (result.StartTime, result.EndTime) = ExtractTimeRange(lines);
        result.ParticipantCount = ExtractParticipantCount(lines);

        Console.WriteLine($"LETTER NUMBER = {result.LetterNumber}");
        Console.WriteLine($"ORGANIZATION  = {result.Organization}");
        Console.WriteLine($"START         = {result.StartTime}");
        Console.WriteLine($"END           = {result.EndTime}");
        Console.WriteLine($"PARTICIPANTS  = {result.ParticipantCount}");

        result.Success =
            !string.IsNullOrWhiteSpace(result.ActivityName) ||
            !string.IsNullOrWhiteSpace(result.Date) ||
            !string.IsNullOrWhiteSpace(result.LetterNumber) ||
            !string.IsNullOrWhiteSpace(result.Organization);

        return result;
    }

    private static string? ExtractLetterNumber(List<string> lines)
    {
        for (int i = 0; i < lines.Count; i++)
        {
            // Mendukung "Nomor", "No. Surat", dan "No Surat"
            if (Regex.IsMatch(lines[i], @"\b(?:Nomor|No\.?\s*Surat)\b", RegexOptions.IgnoreCase))
            {
                var sameLine = Regex.Match(
                    lines[i],
                    @"(?:Nomor|No\.?\s*Surat)\s*:?\s*([A-Za-z0-9\/\-\.]+)",
                    RegexOptions.IgnoreCase);

                if (sameLine.Success)
                    return sameLine.Groups[1].Value.Trim();

                if (i + 1 < lines.Count)
                {
                    var nextLine = lines[i + 1].Trim();
                    if (Regex.IsMatch(nextLine, @"[A-Za-z0-9]+\/[A-Za-z0-9\/\-\.]+"))
                        return nextLine;
                }
            }
        }
        return null;
    }

    private static string? ExtractActivityName(List<string> lines, string text)
    {
        // 1. Prioritas: baris eksplisit seperti "Acara : ..." atau "Nama Kegiatan : ..."
        foreach (var line in lines)
        {
            var lineMatch = Regex.Match(
                line,
                @"^(?:Nama\s+Kegiatan|Nama\s+Acara|Acara|Kegiatan)\s*:\s*(.+)$",
                RegexOptions.IgnoreCase);

            if (lineMatch.Success)
            {
                var activity = Regex.Replace(lineMatch.Groups[1].Value, @"\s+", " ")
                    .Trim(' ', '"', '“', '”', '\'', '.', ',', ':', ';');

                if (!string.IsNullOrWhiteSpace(activity))
                {
                    Console.WriteLine($"ACTIVITY FOUND (LINE) => {activity}");
                    return activity;
                }
            }
        }

        // 2. Fallback: ambil dari paragraf isi surat
        text = Regex.Replace(text, @"\r\n?|\n", " ");

        var patterns = new[]
        {
            @"(?:acara|kegiatan)\s+[“""']([^""“”]+?)[”""']",
            @"(?:acara|kegiatan|mengadakan|menyelenggarakan)\s+(?!izin\b)(.{1,100}?)\s+(?:oleh|guna|untuk|sebagai|yang\s+akan|maka|akan\s+dilaksanakan)"
        };

        foreach (var pattern in patterns)
        {
            var match = Regex.Match(text, pattern, RegexOptions.IgnoreCase);
            if (match.Success)
            {
                var activity = Regex.Replace(match.Groups[1].Value, @"\s+", " ")
                    .Trim(' ', '"', '“', '”', '\'', '.', ',', ':', ';');

                Console.WriteLine($"ACTIVITY FOUND => {activity}");
                return activity;
            }
        }

        Console.WriteLine("ACTIVITY NOT FOUND");
        return null;
    }

    private static string ExtractOrganization(List<string> lines, string text)
    {
        // 1. Prioritas: baca per baris (sangat rapi untuk Kop Surat prodi/himpunan)
        foreach (var line in lines)
        {
            var lineMatch = Regex.Match(
                line,
                @"^((?:HIMPUNAN\s+MAHASISWA|PROGRAM\s+STUDI|PRODI|DEWAN\s+EKSEKUTIF\s+MAHASISWA|SENAT\s+MAHASISWA|UNIT\s+KEGIATAN\s+MAHASISWA|UKM|LABORATORIUM)\b.+)$",
                RegexOptions.IgnoreCase);

            if (lineMatch.Success)
            {
                var cleanLine = Regex.Split(
                    lineMatch.Groups[1].Value,
                    @"\s+(?:FAKULTAS|UNIVERSITAS|UIN|DARI|YANG|NOMOR|MENGADAKAN|AKAN|JL\.?|JALAN)",
                    RegexOptions.IgnoreCase)[0];

                cleanLine = Regex.Replace(cleanLine, @"\s+", " ").Trim().ToUpper();
                if (!string.IsNullOrWhiteSpace(cleanLine))
                    return cleanLine;
            }
        }

        // 2. Fallback: cari di dalam paragraf surat
        text = Regex.Replace(text, @"\r\n?|\n", " ");

        var match = Regex.Match(
            text,
            @"(?:HIMPUNAN\s+MAHASISWA\s+(?:PROGRAM\s+STUDI\s+)?|PROGRAM\s+STUDI\s+|PRODI\s+|DEWAN\s+EKSEKUTIF\s+MAHASISWA\s+|SENAT\s+MAHASISWA\s+|UKM\s+|LABORATORIUM\s+)[A-Za-z\s\(\)]+",
            RegexOptions.IgnoreCase);

        if (!match.Success)
            return "";

        var result = Regex.Split(
            match.Value,
            @"\s+(?:FAKULTAS|UNIVERSITAS|UIN|DARI|YANG|NOMOR|MENGADAKAN|AKAN|BERMAKSUD|JL\.?|JALAN)",
            RegexOptions.IgnoreCase)[0];

        result = Regex.Replace(result, @"\s+", " ").Trim().ToUpper();
        result = Regex.Replace(result, @"\s+[A-Z]$", "").Trim();

        return result;
    }

    private static string? ExtractActivityDate(List<string> lines)
    {
        var line = lines.FirstOrDefault(
            x => x.Contains("Tanggal", StringComparison.OrdinalIgnoreCase));

        if (line == null)
            return null;

        var match = Regex.Match(
            line,
            @"(\d{1,2})\s+(Januari|Februari|Maret|April|Mei|Juni|Juli|Agustus|September|Oktober|November|Desember)\s+(\d{4})",
            RegexOptions.IgnoreCase);

        if (!match.Success)
            return null;

        // OrdinalIgnoreCase agar tidak crash jika Tesseract membaca "JANUARI" atau "januari"
        var monthMap = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase)
        {
            ["Januari"] = 1, ["Februari"] = 2, ["Maret"] = 3, ["April"] = 4,
            ["Mei"] = 5, ["Juni"] = 6, ["Juli"] = 7, ["Agustus"] = 8,
            ["September"] = 9, ["Oktober"] = 10, ["November"] = 11, ["Desember"] = 12
        };

        var day = int.Parse(match.Groups[1].Value);
        var month = monthMap[match.Groups[2].Value];
        var year = int.Parse(match.Groups[3].Value);

        return new DateOnly(year, month, day).ToString("yyyy-MM-dd");
    }

    private static (string? Start, string? End) ExtractTimeRange(List<string> lines)
    {
        // 1. Format lengkap: "09.00 - 11.00" atau "09:00 s.d. 11:00"
        foreach (var line in lines)
        {
            var match = Regex.Match(
                line,
                @"(\d{1,2})[\.:](\d{2})\s*(?:[-–—]+|s\.?\/?d\.?|sampai|hingga)\s*(\d{1,2})[\.:](\d{2})",
                RegexOptions.IgnoreCase);

            if (match.Success)
            {
                var start = $"{match.Groups[1].Value.PadLeft(2, '0')}:{match.Groups[2].Value}";
                var end = $"{match.Groups[3].Value.PadLeft(2, '0')}:{match.Groups[4].Value}";
                Console.WriteLine($"TIME FOUND => {start} - {end}");
                return (start, end);
            }
        }

        // 2. Format "09.00 - selesai" atau hanya jam mulai pada baris Pukul/Waktu/Jam
        foreach (var line in lines)
        {
            var matchSelesai = Regex.Match(
                line,
                @"(\d{1,2})[\.:](\d{2})\s*(?:[-–—]+|s\.?\/?d\.?|sampai|hingga)\s*selesai",
                RegexOptions.IgnoreCase);

            if (matchSelesai.Success)
            {
                var start = $"{matchSelesai.Groups[1].Value.PadLeft(2, '0')}:{matchSelesai.Groups[2].Value}";
                Console.WriteLine($"START TIME ONLY (SELESAI) => {start}");
                return (start, null);
            }

            if (Regex.IsMatch(line, @"\b(?:Pukul|Waktu|Jam)\b", RegexOptions.IgnoreCase))
            {
                var matchSingle = Regex.Match(line, @"(\d{1,2})[\.:](\d{2})");
                if (matchSingle.Success)
                {
                    var start = $"{matchSingle.Groups[1].Value.PadLeft(2, '0')}:{matchSingle.Groups[2].Value}";
                    Console.WriteLine($"START TIME ONLY => {start}");
                    return (start, null);
                }
            }
        }

        return (null, null);
    }

    private static string? ExtractParticipantCount(List<string> lines)
    {
        foreach (var line in lines)
        {
            // Hanya tangkap jika langsung berupa angka setelah titik dua (hindari salah baca tahun angkatan)
            var matchLabel = Regex.Match(
                line,
                @"(?:Jumlah\s+Peserta|Estimasi\s+Peserta|Peserta)\s*:\s*(\d+)\b",
                RegexOptions.IgnoreCase);
            if (matchLabel.Success)
                return matchLabel.Groups[1].Value;

            var matchUnit = Regex.Match(
                line,
                @"\b(\d+)\s*(?:orang|peserta|mahasiswa|dosen)\b",
                RegexOptions.IgnoreCase);
            if (matchUnit.Success)
                return matchUnit.Groups[1].Value;
        }

        return null;
    }

    private static string? ExtractActivityName(string text)
    {
        text = Regex.Replace(text, @"\r\n?|\n", " ");

        var patterns = new[]
        {
            @"(?:acara|kegiatan)\s+[“""']([^""“”]+?)[”""']",

            @"(?:acara|kegiatan)\s+(?!izin\b)(.{1,100}?)\s+(?:oleh|guna|untuk|yang\s+akan|maka|akan\s+dilaksanakan)"
        };

        foreach (var pattern in patterns)
        {
            var match = Regex.Match(text, pattern, RegexOptions.IgnoreCase); 

            if (match.Success)
            {
                var activity = match.Groups[1].Value;

                activity = Regex.Replace(activity, @"\s+", " ").Trim();
                
                activity = activity.Trim('"', '“', '”', '\'', '.', ',', ':', ';');

                Console.WriteLine($"ACTIVITY FOUND => {activity}");
                return activity;
            }
        }

        Console.WriteLine("ACTIVITY NOT FOUND");
        return null;
    }

    private static string ExtractOrganization(string text)
    {
        text = Regex.Replace(text, @"\r\n?|\n", " ");

        var match = Regex.Match(
            text,
            @"HIMPUNAN\s+MAHASISWA\s+(?:PROGRAM\s+STUDI\s+)?[A-Za-z\s\(\)]+",
            RegexOptions.IgnoreCase);

        if (!match.Success)
            return "";

        var result = match.Value;

        result = Regex.Split(result, @"\s+(?:FAKULTAS|UNIVERSITAS|UIN|DARI|YANG|NOMOR)", RegexOptions.IgnoreCase)[0];
        
        result = Regex.Replace(result, @"\s+", " ").Trim();

        result = result.ToUpper();

        result = Regex.Replace(result, @"\s+[A-Z]$", "").Trim();

        return result;
    }

    private static OcrExtractionResult Fail(string message) =>
        new() { Success = false, Message = message, Source = "none" };
}
