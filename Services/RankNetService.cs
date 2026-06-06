// ─────────────────────────────────────────────────────────────────
// RankNetService.cs
// Service untuk memanggil RankNet API dari ASP.NET Core
// Daftarkan di Program.cs:
//   builder.Services.AddHttpClient<RankNetService>();
// ─────────────────────────────────────────────────────────────────

using System.Net.Http.Json;
using System.Text.Json.Serialization;

namespace ASTRA.Services
{
    // ── Request Models ────────────────────────────────────────────

    public class PengajuanItem
    {
        [JsonPropertyName("id")]
        public string Id { get; set; } = string.Empty;

        [JsonPropertyName("nama")]
        public string Nama { get; set; } = string.Empty;

        [JsonPropertyName("jabatan")]
        public string Jabatan { get; set; } = string.Empty;
    }

    public class RankRequest
    {
        [JsonPropertyName("pengajuan")]
        public List<PengajuanItem> Pengajuan { get; set; } = new();
    }

    public class PasanganTraining
    {
        [JsonPropertyName("jabatan_i")]
        public string JabatanI { get; set; } = string.Empty;

        [JsonPropertyName("jabatan_j")]
        public string JabatanJ { get; set; } = string.Empty;

        /// <summary>1.0 = i lebih prioritas | 0.5 = setara | 0.0 = j lebih prioritas</summary>
        [JsonPropertyName("label")]
        public float Label { get; set; }
    }

    public class TrainRequest
    {
        [JsonPropertyName("data")]
        public List<PasanganTraining> Data { get; set; } = new();

        [JsonPropertyName("epochs")]
        public int Epochs { get; set; } = 300;
    }

    // ── Response Models ───────────────────────────────────────────

    public class RankResult
    {
        [JsonPropertyName("id")]
        public string Id { get; set; } = string.Empty;

        [JsonPropertyName("nama")]
        public string Nama { get; set; } = string.Empty;

        [JsonPropertyName("jabatan")]
        public string Jabatan { get; set; } = string.Empty;

        [JsonPropertyName("skor_ranknet")]
        public float SkorRanknet { get; set; }

        [JsonPropertyName("prioritas")]
        public string Prioritas { get; set; } = string.Empty;

        [JsonPropertyName("urutan")]
        public int Urutan { get; set; }
    }

    public class RankResponse
    {
        [JsonPropertyName("success")]
        public bool Success { get; set; }

        [JsonPropertyName("data")]
        public List<RankResult> Data { get; set; } = new();
    }

    public class TrainResponse
    {
        [JsonPropertyName("success")]
        public bool Success { get; set; }

        [JsonPropertyName("message")]
        public string Message { get; set; } = string.Empty;
    }

    // ── Service ───────────────────────────────────────────────────

    public class RankNetService
    {
        private readonly HttpClient _http;

        // Base URL Python API — sesuaikan di appsettings.json
        // "RankNetApi": { "BaseUrl": "http://localhost:8000" }
        public RankNetService(HttpClient http, IConfiguration config)
        {
            _http = http;
            _http.BaseAddress = new Uri(
                config["RankNetApi:BaseUrl"] ?? "http://localhost:8000"
            );
            _http.Timeout = TimeSpan.FromSeconds(10);
        }

        // ── Cek status Python API ─────────────────────────────────
        public async Task<bool> IsHealthyAsync()
        {
            try
            {
                var res = await _http.GetAsync("/health");
                return res.IsSuccessStatusCode;
            }
            catch
            {
                return false;
            }
        }

        // ── Urutkan daftar pengajuan berdasarkan jabatan ──────────
        /// <summary>
        /// Kirim daftar pengajuan ke RankNet API.
        /// Kembalikan list yang sudah diurutkan dari prioritas tertinggi.
        /// </summary>
        public async Task<List<RankResult>> RankAsync(List<PengajuanItem> pengajuan)
        {
            if (pengajuan == null || pengajuan.Count == 0)
                return new List<RankResult>();

            var request  = new RankRequest { Pengajuan = pengajuan };
            var response = await _http.PostAsJsonAsync("/rank", request);

            response.EnsureSuccessStatusCode();

            var result = await response.Content.ReadFromJsonAsync<RankResponse>();

            if (result == null || !result.Success)
                throw new Exception("RankNet API mengembalikan respons tidak valid.");

            return result.Data;
        }

        // ── Training ulang model (dipanggil oleh staf akademik) ───
        /// <summary>
        /// Kirim pasangan label baru dari staf akademik untuk training ulang model.
        /// </summary>
        public async Task<string> TrainAsync(List<PasanganTraining> pasangan,
                                             int epochs = 300)
        {
            if (pasangan == null || pasangan.Count == 0)
                throw new ArgumentException("Data training tidak boleh kosong.");

            var request  = new TrainRequest { Data = pasangan, Epochs = epochs };
            var response = await _http.PostAsJsonAsync("/train", request);

            response.EnsureSuccessStatusCode();

            var result = await response.Content.ReadFromJsonAsync<TrainResponse>();

            return result?.Message ?? "Training selesai.";
        }
    }
}
