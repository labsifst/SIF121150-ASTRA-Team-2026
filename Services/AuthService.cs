using ASTRA.Models;
using Microsoft.EntityFrameworkCore;

namespace ASTRA.Services;

public class AuthService
{
    public const string SessionTokenKey = "Auth.Token";
    public const string SessionUserIdKey = "Auth.UserId";
    public const string SessionRoleKey = "Auth.RoleKey";
    public const string SessionRoleDisplayKey = "Auth.RoleDisplayName";
    public const string SessionUnitNameKey = "Auth.UnitName";
    public const string SessionAvatarTextKey = "Auth.AvatarText";
    public const string SessionFullNameKey = "Auth.FullName";
    public const string SessionUsernameKey = "Auth.Username";
    public const string SessionEmailKey = "Auth.Email";
    public const string SessionPhoneKey = "Auth.PhoneNumber";

    private const string DemoTokenPrefix = "demo-";

    private readonly AstraDbContext _db;

    public AuthService(AstraDbContext db) => _db = db;

    public async Task<AuthLoginResult> LoginAsync(string campusId, string password, string requestedRole)
    {
        campusId = (campusId ?? string.Empty).Trim();
        password = (password ?? string.Empty).Trim();
        var normalizedRole = NormalizeRoleKey(requestedRole);

        if (string.IsNullOrWhiteSpace(campusId) || string.IsNullOrWhiteSpace(password))
            return AuthLoginResult.Fail("NIM / NIP dan password wajib diisi.");

        if (string.IsNullOrWhiteSpace(normalizedRole))
            return AuthLoginResult.Fail("Peran login tidak dikenali.");

        try
        {
            var user = await _db.Users
                .Include(u => u.Role)
                .FirstOrDefaultAsync(u => u.IsActive &&
                    (u.Username == campusId || u.Email == campusId));

            if (user is not null)
            {
                if (!VerifyPassword(user, password))
                    return AuthLoginResult.Fail("Password yang Anda masukkan tidak sesuai.");

                var roleKey = ResolveRoleKey(user);
                if (!string.Equals(roleKey, normalizedRole, StringComparison.OrdinalIgnoreCase))
                    return AuthLoginResult.Fail($"Role salah. Akun ini terdaftar sebagai {GetRoleProfile(roleKey).DisplayName}.");

                var token = Guid.NewGuid().ToString("N");
                _db.Sessions.Add(new Session
                {
                    Id = Guid.NewGuid(),
                    UserId = user.Id,
                    Token = token,
                    ExpiresAt = DateTime.UtcNow.AddHours(8),
                    CreatedAt = DateTime.UtcNow
                });

                await _db.SaveChangesAsync();
                return AuthLoginResult.Success(token, BuildAuthenticatedUser(user, roleKey, isDemo: false));
            }

            if (await IsDemoModeAllowedAsync())
            {
                var demoUser = BuildDemoUser(campusId, normalizedRole);
                return AuthLoginResult.Success(
                    $"{DemoTokenPrefix}{Guid.NewGuid():N}",
                    demoUser,
                    "Berhasil masuk menggunakan mode demo."
                );
            }

            return AuthLoginResult.Fail("Akun tidak ditemukan atau role yang dipilih tidak sesuai.");
        }
        catch
        {
            return AuthLoginResult.Fail("Pastikan data yang Anda masukkan benar. Silakan coba lagi.");
        }
    }


    private async Task<bool> IsDemoModeAllowedAsync()
    {
        try
        {
            return !await _db.Users.AnyAsync();
        }
        catch
        {
            return false;
        }
    }

    public async Task LogoutAsync(string? token)
    {
        if (string.IsNullOrWhiteSpace(token) || token.StartsWith(DemoTokenPrefix, StringComparison.OrdinalIgnoreCase))
            return;

        var session = await _db.Sessions.FirstOrDefaultAsync(s => s.Token == token);
        if (session is null)
            return;

        _db.Sessions.Remove(session);
        await _db.SaveChangesAsync();
    }

    public async Task<AuthenticatedUser?> GetAuthenticatedUserAsync(string? token)
    {
        if (string.IsNullOrWhiteSpace(token) || token.StartsWith(DemoTokenPrefix, StringComparison.OrdinalIgnoreCase))
            return null;

        var session = await _db.Sessions
            .Include(s => s.User)
            .ThenInclude(u => u.Role)
            .FirstOrDefaultAsync(s => s.Token == token && s.ExpiresAt > DateTime.UtcNow);

        if (session is null)
            return null;

        var roleKey = ResolveRoleKey(session.User);
        return BuildAuthenticatedUser(session.User, roleKey, isDemo: false);
    }

    private static bool VerifyPassword(User user, string password) =>
        string.Equals(user.Password, password, StringComparison.Ordinal);

    private static AuthenticatedUser BuildAuthenticatedUser(User user, string roleKey, bool isDemo)
    {
        var roleProfile = GetRoleProfile(roleKey);

        return new AuthenticatedUser(
            user.Id,
            roleKey,
            roleProfile.DisplayName,
            roleProfile.UnitName,
            roleProfile.AvatarText,
            user.FullName,
            user.Username,
            user.Email,
            user.PhoneNumber,
            isDemo
        );
    }

    private static AuthenticatedUser BuildDemoUser(string campusId, string roleKey)
    {
        var roleProfile = GetRoleProfile(roleKey);
        var defaultEmail = campusId.Contains('@', StringComparison.Ordinal)
            ? campusId
            : $"{campusId.ToLowerInvariant()}@astra.demo";

        return new AuthenticatedUser(
            null,
            roleKey,
            roleProfile.DisplayName,
            roleProfile.UnitName,
            roleProfile.AvatarText,
            roleProfile.DefaultFullName,
            campusId,
            defaultEmail,
            roleProfile.DefaultPhoneNumber,
            true
        );
    }

    private static string NormalizeRoleKey(string? roleKey)
    {
        if (string.IsNullOrWhiteSpace(roleKey))
            return string.Empty;

        return roleKey.Trim().ToLowerInvariant() switch
        {
            "mahasiswa" => "Mahasiswa",
            "staffakademik" => "StaffAkademik",
            "staf akademik" => "StaffAkademik",
            "staff akademik" => "StaffAkademik",
            "wadek3" => "Wadek3",
            "wakil dekan 3" => "Wadek3",
            "kabag" => "Kabag",
            "kepala bagian" => "Kabag",
            _ => roleKey.Trim()
        };
    }

    private static string ResolveRoleKey(User user)
    {
        var description = user.Role?.Description?.ToLowerInvariant() ?? string.Empty;

        if (description.Contains("mahasiswa", StringComparison.Ordinal))
            return "Mahasiswa";

        if (description.Contains("staf", StringComparison.Ordinal) || description.Contains("staff", StringComparison.Ordinal))
            return "StaffAkademik";

        if (description.Contains("kepala bagian", StringComparison.Ordinal))
            return "Kabag";

        if (description.Contains("wakil dekan", StringComparison.Ordinal))
            return "Wadek3";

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
        "Mahasiswa" => new RoleProfile(
            DisplayName: "Mahasiswa",
            UnitName: "FST UIN Sunan Ampel Surabaya",
            AvatarText: "M",
            DefaultFullName: "Mahasiswa",
            DefaultPhoneNumber: "000000000000"
        ),
        "StaffAkademik" => new RoleProfile(
            DisplayName: "Staf Akademik",
            UnitName: "FST UIN Sunan Ampel Surabaya",
            AvatarText: "SA",
            DefaultFullName: "Staf Akademik",
            DefaultPhoneNumber: "081200000002"
        ),
        "Wadek3" => new RoleProfile(
            DisplayName: "Wakil Dekan 3",
            UnitName: "FST UIN Sunan Ampel Surabaya",
            AvatarText: "W3",
            DefaultFullName: "Wakil Dekan 3",
            DefaultPhoneNumber: "081200000003"
        ),
        "Kabag" => new RoleProfile(
            DisplayName: "Kepala Bagian",
            UnitName: "FST UIN Sunan Ampel Surabaya",
            AvatarText: "K",
            DefaultFullName: "Kepala Bagian",
            DefaultPhoneNumber: "081200000004"
        ),
        _ => new RoleProfile(
            DisplayName: "Pengguna",
            UnitName: "FST UIN Sunan Ampel Surabaya",
            AvatarText: "A",
            DefaultFullName: "Pengguna ASTRA",
            DefaultPhoneNumber: "-"
        )
    };

    private sealed record RoleProfile(
        string DisplayName,
        string UnitName,
        string AvatarText,
        string DefaultFullName,
        string DefaultPhoneNumber
    );
}

public sealed record AuthenticatedUser(
    Guid? UserId,
    string RoleKey,
    string RoleDisplayName,
    string UnitName,
    string AvatarText,
    string FullName,
    string Username,
    string Email,
    string? PhoneNumber,
    bool IsDemo
);

public sealed record AuthLoginResult(bool IsSuccess, string Message, string Token, AuthenticatedUser? User)
{
    public static AuthLoginResult Success(string token, AuthenticatedUser user, string message = "Login berhasil.") =>
        new(true, message, token, user);

    public static AuthLoginResult Fail(string message) =>
        new(false, message, string.Empty, null);
}
