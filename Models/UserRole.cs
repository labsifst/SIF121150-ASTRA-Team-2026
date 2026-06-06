namespace ASTRA.Models;

/// <summary>
/// C# enum yang dipetakan ke PostgreSQL enum type "user_role".
/// Nilai harus PERSIS sama dengan nilai di database (case-sensitive, snake_case).
/// DB values: mahasiswa | staf_akademik | kepala_bagian | wakil_dekan
/// </summary>
public enum UserRole
{
    mahasiswa,
    staf_akademik,
    kepala_bagian,
    wakil_dekan,
    dosen,
    kaprodi
}
