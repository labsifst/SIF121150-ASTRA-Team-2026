namespace Astra.Mvc.Helpers;

/// <summary>Kesalahan yang pesannya aman ditampilkan langsung ke pengguna (mis. validasi upload).</summary>
public sealed class UserFacingException : Exception
{
    public UserFacingException(string message) : base(message) { }
}

public static class UserFacingErrors
{
    /// <summary>
    /// Ubah exception menjadi pesan yang ramah. Pesan mentah dari database tidak ditampilkan ke pengguna.
    /// </summary>
    public static string From(Exception ex)
    {
        if (ex is UserFacingException)
            return ex.Message;

        var raw = ex.InnerException?.Message ?? ex.Message;

        if (raw.Contains("chk_operational_hours", StringComparison.OrdinalIgnoreCase))
            return "Jam peminjaman di luar jam operasional (05.00 - 17.00 WIB). Silakan ubah jam kegiatan.";

        if (raw.Contains("violates", StringComparison.OrdinalIgnoreCase) ||
            raw.Contains("constraint", StringComparison.OrdinalIgnoreCase))
            return "Data yang dikirim tidak memenuhi aturan sistem. Periksa kembali isian Anda.";

        return "Terjadi kesalahan saat memproses permintaan. Silakan coba lagi.";
    }
}
