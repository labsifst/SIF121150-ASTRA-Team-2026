using System.Net.Http.Json;

namespace ASTRA.Services;

public class ModelPredictionService
{
    private readonly HttpClient _httpClient;
    private readonly ILogger<ModelPredictionService> _logger;

    public ModelPredictionService(HttpClient httpClient, ILogger<ModelPredictionService> logger)
    {
        _httpClient = httpClient;
        _logger = logger;
    }

    // ── Collision + SAW ───────────────────────────────────────────
    public async Task<RoomCheckPredictionResponse> PredictRoomCheckAsync(
        RoomCheckPredictionRequest request,
        CancellationToken cancellationToken = default)
    {
        try
        {
            _logger.LogInformation("Calling model API: {BaseAddress}predict-room-check", _httpClient.BaseAddress);

            using var response = await _httpClient.PostAsJsonAsync(
                "predict-room-check",
                request,
                cancellationToken);

            var raw = await response.Content.ReadAsStringAsync(cancellationToken);

            _logger.LogInformation("Model API status: {StatusCode}", (int)response.StatusCode);
            _logger.LogInformation("Model API raw response: {Raw}", raw);

            if (!response.IsSuccessStatusCode)
            {
                _logger.LogWarning(
                    "Model API returned {StatusCode}. Body: {Body}",
                    (int)response.StatusCode,
                    raw);

                return RoomCheckPredictionResponse.Failed(
                    $"Model API gagal: HTTP {(int)response.StatusCode}");
            }

            var payload = await response.Content.ReadFromJsonAsync<RoomCheckPredictionResponse>(
                cancellationToken: cancellationToken);

            if (payload is null)
                return RoomCheckPredictionResponse.Failed("Respons model collision/SAW kosong.");

            return payload;
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to call model prediction API.");
            return RoomCheckPredictionResponse.Failed(ex.Message);
        }
    }

    // ── RankNet ───────────────────────────────────────────────────
    /// <summary>
    /// Kirim daftar pengajuan ke RankNet API untuk diurutkan berdasarkan jabatan.
    /// Dipanggil dari StaffAkademikController.Index() dan Verification().
    /// </summary>
    public async Task<RankPengajuanResponse> RankPengajuanAsync(
        List<RankPengajuanItem> pengajuan,
        CancellationToken cancellationToken = default)
    {
        try
        {
            if (pengajuan is null || pengajuan.Count == 0)
                return RankPengajuanResponse.Empty();

            var request = new { pengajuan };

            using var response = await _httpClient.PostAsJsonAsync(
                "rank", request, cancellationToken);

            var raw = await response.Content.ReadAsStringAsync(cancellationToken);

            _logger.LogInformation("RankNet API status: {StatusCode}", (int)response.StatusCode);

            if (!response.IsSuccessStatusCode)
            {
                _logger.LogWarning("RankNet API gagal: {StatusCode} — {Body}",
                    (int)response.StatusCode, raw);
                return RankPengajuanResponse.Empty();
            }

            var payload = await response.Content
                .ReadFromJsonAsync<RankPengajuanResponse>(cancellationToken: cancellationToken);

            return payload ?? RankPengajuanResponse.Empty();
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Gagal memanggil RankNet API.");
            return RankPengajuanResponse.Empty();
        }
    }
}

// ── Collision + SAW models ────────────────────────────────────────

public sealed class RoomCheckPredictionRequest
{
    public string EventDate { get; set; } = string.Empty;
    public string StartTime { get; set; } = string.Empty;
    public string EndTime { get; set; } = string.Empty;
    public int Participants { get; set; }
    public string? SelectedRoomName { get; set; }
    public List<ModelScheduleItem> ExistingSchedules { get; set; } = [];
    public List<ModelCandidateRoom> CandidateRooms { get; set; } = [];
}

public sealed class ModelScheduleItem
{
    public string? RoomName { get; set; }
    public string StartTime { get; set; } = string.Empty;
    public string EndTime { get; set; } = string.Empty;
}

public sealed class ModelCandidateRoom
{
    public string RoomId { get; set; } = string.Empty;
    public string RoomName { get; set; } = string.Empty;
    public int CapacityDefault { get; set; }
    public int CapacityMax { get; set; }
    public bool RequiresLabPermit { get; set; }
    public bool IsAvailable { get; set; }
    public bool IsActive { get; set; }
}

public sealed class RoomCheckPredictionResponse
{
    public bool Success { get; set; } = true;
    public string Message { get; set; } = string.Empty;
    public CollisionPredictionResult Collision { get; set; } = new();
    public SawPredictionResult Saw { get; set; } = new();

    public static RoomCheckPredictionResponse Failed(string message) =>
        new()
        {
            Success = false,
            Message = message,
            Collision = new CollisionPredictionResult { Message = message },
            Saw = new SawPredictionResult { Message = message }
        };
}

public sealed class CollisionPredictionResult
{
    public bool HasCollision { get; set; }
    public double MaxProbability { get; set; }
    public int CheckedScheduleCount { get; set; }
    public string? ConflictRoomName { get; set; }
    public string? ConflictStartTime { get; set; }
    public string? ConflictEndTime { get; set; }
    public string Message { get; set; } = string.Empty;
}

public sealed class SawPredictionResult
{
    public string Message { get; set; } = string.Empty;
    public string? RecommendedRoomName { get; set; }
    public List<SawRecommendationItem> Recommendations { get; set; } = [];
}

public sealed class SawRecommendationItem
{
    public string RoomName { get; set; } = string.Empty;
    public string CanonicalRoomName { get; set; } = string.Empty;
    public double FinalScore { get; set; }
    public double AvailabilityScore { get; set; }
    public double CapacityScore { get; set; }
    public double FeasibilityScore { get; set; }
    public double AcceptanceRate { get; set; }
    public bool IsAvailable { get; set; }
    public bool OperatingHoursValid { get; set; }
    public bool RequiresLabPermit { get; set; }
}

// ── RankNet models ────────────────────────────────────────────────

public sealed class RankPengajuanItem
{
    [System.Text.Json.Serialization.JsonPropertyName("id")]
    public string Id { get; set; } = string.Empty;

    [System.Text.Json.Serialization.JsonPropertyName("nama")]
    public string Nama { get; set; } = string.Empty;

    /// <summary>Nilai: wadek | kaprodi | dosen | sema | dema | hima | ukm | ukk | individu</summary>
    [System.Text.Json.Serialization.JsonPropertyName("jabatan")]
    public string Jabatan { get; set; } = string.Empty;
}

public sealed class RankPengajuanResult
{
    [System.Text.Json.Serialization.JsonPropertyName("id")]
    public string Id { get; set; } = string.Empty;

    [System.Text.Json.Serialization.JsonPropertyName("nama")]
    public string Nama { get; set; } = string.Empty;

    [System.Text.Json.Serialization.JsonPropertyName("jabatan")]
    public string Jabatan { get; set; } = string.Empty;

    [System.Text.Json.Serialization.JsonPropertyName("skor_ranknet")]
    public float SkorRanknet { get; set; }

    /// <summary>Tinggi | Menengah | Rendah</summary>
    [System.Text.Json.Serialization.JsonPropertyName("prioritas")]
    public string Prioritas { get; set; } = string.Empty;

    [System.Text.Json.Serialization.JsonPropertyName("urutan")]
    public int Urutan { get; set; }
}

public sealed class RankPengajuanResponse
{
    [System.Text.Json.Serialization.JsonPropertyName("success")]
    public bool Success { get; set; }

    [System.Text.Json.Serialization.JsonPropertyName("data")]
    public List<RankPengajuanResult> Data { get; set; } = [];

    public static RankPengajuanResponse Empty() => new() { Success = false, Data = [] };
}