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

    public async Task<RoomCheckPredictionResponse> PredictRoomCheckAsync(
        RoomCheckPredictionRequest request,
        CancellationToken cancellationToken = default)
    {
        try
        {
            using var response = await _httpClient.PostAsJsonAsync(
                "predict-room-check",
                request,
                cancellationToken);

            if (!response.IsSuccessStatusCode)
            {
                var errorBody = await response.Content.ReadAsStringAsync(cancellationToken);
                _logger.LogWarning(
                    "Model API returned {StatusCode}. Body: {Body}",
                    (int)response.StatusCode,
                    errorBody);

                return RoomCheckPredictionResponse.Failed(
                    "Model collision/SAW belum dapat dihubungi.");
            }

            var payload = await response.Content.ReadFromJsonAsync<RoomCheckPredictionResponse>(
                cancellationToken: cancellationToken);

            return payload ?? RoomCheckPredictionResponse.Failed(
                "Respons model collision/SAW kosong.");
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to call model prediction API.");
            return RoomCheckPredictionResponse.Failed(
                "Model collision/SAW belum berjalan. Sistem memakai fallback rekomendasi lokal.");
        }
    }
}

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
