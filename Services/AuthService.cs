using ASTRA.Models;
using Microsoft.EntityFrameworkCore;

namespace ASTRA.Services;

public class AuthService
{
    public const string SessionTokenKey       = "Auth.Token";
    public const string SessionUserIdKey      = "Auth.UserId";
    public const string SessionRoleKey        = "Auth.RoleKey";
    public const string SessionRoleNameKey    = "Auth.RoleName";      // nilai enum asli: mahasiswa | dosen | kaprodi | dst
    public const string SessionRoleDisplayKey = "Auth.RoleDisplayName";
    public const string SessionUnitNameKey    = "Auth.UnitName";
    public const string SessionAvatarTextKey  = "Auth.AvatarText";
    public const string SessionFullNameKey    = "Auth.FullName";
    public const string SessionUsernameKey    = "Auth.Username";
    public const string SessionEmailKey       = "Auth.Email";
    public const string SessionPhoneKey       = "Auth.PhoneNumber";

    private readonly AstraDbContext _db;

    public AuthService(AstraDbContext db) => _db = db;

    public async Task<AuthLoginResult> LoginAsync(string campusId, string password)
    {
        campusId = (campusId ?? string.Empty).Trim();
        password = (password ?? string.Empty).Trim();

        if (string.IsNullOrWhiteSpace(campusId) || string.IsNullOrWhiteSpace(password))
            return AuthLoginResult.Fail("NIM / NIP dan password wajib diisi.");

        try
        {
            var user = await _db.Users
                .Include(u => u.Role)
                .FirstOrDefaultAsync(u => u.IsActive &&
                    (u.Username == campusId ||
                     u.Email    == campusId ||
                     u.Nim      == campusId ||
                     u.Nip      == campusId));

            if (user is null)
                return AuthLoginResult.Fail("Akun tidak ditemukan. Periksa kembali NIM / NIP Anda.");

            if (!VerifyPassword(user, password))
                return AuthLoginResult.Fail("Password yang Anda masukkan tidak sesuai.");

            var roleKey = ResolveRoleKey(user);
            var token   = Guid.NewGuid().ToString("N");

            _db.Sessions.Add(new Session
            {
                Id        = Guid.NewGuid(),
                UserId    = user.Id,
                Token     = token,
                ExpiresAt = DateTime.UtcNow.AddHours(8),
                CreatedAt = DateTime.UtcNow
            });

            await _db.SaveChangesAsync();
            return AuthLoginResult.Success(token, BuildAuthenticatedUser(user, roleKey));
        }
        catch (Exception ex)
        {
            // Tampilkan pesan error lengkap langsung ke user (SEMENTARA untuk debug)
            var detail = ex.InnerException is not null
                ? $"{ex.GetType().Name}: {ex.Message} | Inner: {ex.InnerException.GetType().Name}: {ex.InnerException.Message}"
                : $"{ex.GetType().Name}: {ex.Message}";
            return AuthLoginResult.Fail($"[DEBUG] {detail}");
        }
    }

    public async Task LogoutAsync(string? token)
    {
        if (string.IsNullOrWhiteSpace(token)) return;

        try
        {
            var session = await _db.Sessions.FirstOrDefaultAsync(s => s.Token == token);
            if (session is null) return;
            _db.Sessions.Remove(session);
            await _db.SaveChangesAsync();
        }
        catch { /* session cleanup gagal — tidak perlu throw */ }
    }

    public async Task<AuthenticatedUser?> GetAuthenticatedUserAsync(string? token)
    {
        if (string.IsNullOrWhiteSpace(token)) return null;

        try
        {
            var session = await _db.Sessions
                .Include(s => s.User).ThenInclude(u => u.Role)
                .FirstOrDefaultAsync(s => s.Token == token && s.ExpiresAt > DateTime.UtcNow);

            if (session?.User is null) return null;

            var roleKey = ResolveRoleKey(session.User);
            return BuildAuthenticatedUser(session.User, roleKey);
        }
        catch { return null; }
    }

    // ── Helpers ───────────────────────────────────────────────────────────────

    private static bool VerifyPassword(User user, string password) =>
        string.Equals(user.Password, password, StringComparison.Ordinal);

    private static AuthenticatedUser BuildAuthenticatedUser(User user, string roleKey)
    {
        var rp = GetRoleProfile(roleKey);
        var roleName = user.Role?.RoleName.ToString() ?? string.Empty;
        return new AuthenticatedUser(
            user.Id, roleKey, roleName, rp.DisplayName, rp.UnitName, rp.AvatarText,
            user.FullName, user.Username, user.Email, user.PhoneNumber);
    }

    /// <summary>
    /// Tentukan roleKey dari role_name enum (primary) → RoleId (secondary) → Description (fallback).
    /// role_name dari DB: mahasiswa, staf_akademik, kepala_bagian, wakil_dekan
    /// </summary>
    private static string ResolveRoleKey(User user)
    {
        // Primary: pakai UserRole enum — langsung match dengan nilai PostgreSQL enum
        if (user.Role is not null)
        {
            return user.Role.RoleName switch
            {
                UserRole.mahasiswa     => "Mahasiswa",
                UserRole.staf_akademik => "StaffAkademik",
                UserRole.kepala_bagian => "Kabag",
                UserRole.wakil_dekan   => "Wadek3",
                UserRole.dosen         => "Mahasiswa",
                UserRole.kaprodi       => "Mahasiswa",
                _                      => string.Empty
            };
        }

        // Fallback: pakai RoleId jika Role tidak ter-include
        return user.RoleId switch
        {
            1 => "Mahasiswa",
            2 => "StaffAkademik",
            3 => "Kabag",
            4 => "Wadek3",
            _ => "Mahasiswa"
        };
    }

    private static RoleProfile GetRoleProfile(string roleKey) => roleKey switch
    {
        "Mahasiswa"     => new("Mahasiswa",     "FST UIN Sunan Ampel Surabaya", "M",  "Mahasiswa"),
        "StaffAkademik" => new("Staf Akademik", "FST UIN Sunan Ampel Surabaya", "SA", "Staf Akademik"),
        "Wadek3"        => new("Wakil Dekan 3", "FST UIN Sunan Ampel Surabaya", "W3", "Wakil Dekan 3"),
        "Kabag"         => new("Kepala Bagian", "FST UIN Sunan Ampel Surabaya", "K",  "Kepala Bagian"),
        _               => new("Pengguna",      "FST UIN Sunan Ampel Surabaya", "A",  "Pengguna")
    };

    private sealed record RoleProfile(
        string DisplayName, string UnitName, string AvatarText, string DefaultFullName);
}

// ── Value objects ─────────────────────────────────────────────────────────────

public sealed record AuthenticatedUser(
    Guid?   UserId,
    string  RoleKey,
    string  RoleName,
    string  RoleDisplayName,
    string  UnitName,
    string  AvatarText,
    string  FullName,
    string  Username,
    string  Email,
    string? PhoneNumber
);

public sealed record AuthLoginResult(bool IsSuccess, string Message, string Token, AuthenticatedUser? User)
{
    public static AuthLoginResult Success(string token, AuthenticatedUser user, string message = "Login berhasil.") =>
        new(true, message, token, user);

    public static AuthLoginResult Fail(string message) =>
        new(false, message, string.Empty, null);
}
