using Microsoft.AspNetCore.Mvc;
using Newtonsoft.Json;
using System.Text;
using ASTRA.Models;

namespace ASTRA.Controllers
{
    public class CollisionController : Controller
    {
        private readonly HttpClient _client;

        public CollisionController()
        {
            _client = new HttpClient();
        }

        [HttpPost]
        public async Task<IActionResult> Predict(SubmissionViewModel form)
        {
            var client = new HttpClient();

            int startA = (int)form.StartTime.GetValueOrDefault().TotalMinutes;
            int endA = (int)form.EndTime.GetValueOrDefault().TotalMinutes;

            var existingSchedules = new List<dynamic>
    {
        new { StartTime = TimeSpan.Parse("09:00"), EndTime = TimeSpan.Parse("11:00") }
    };

            foreach (var jadwal in existingSchedules)
            {
                int startB = (int)jadwal.StartTime.TotalMinutes;
                int endB = (int)jadwal.EndTime.TotalMinutes;

                var data = new
                {
                    start_diff_min = Math.Abs(startA - startB),
                    b_starts_inside_a = (startB >= startA && startB < endA) ? 1 : 0,
                    a_starts_inside_b = (startA >= startB && startA < endB) ? 1 : 0,
                    time_gap_min = Math.Max(0, Math.Max(startA, startB) - Math.Min(endA, endB)),
                    duration_a = endA - startA,
                    duration_b = endB - startB,
                    total_duration = (endA - startA) + (endB - startB),
                    earlier_start = Math.Min(startA, startB),
                    later_end = Math.Max(endA, endB),
                    span_min = Math.Max(endA, endB) - Math.Min(startA, startB),
                    day_of_week = (int)form.EventDate.GetValueOrDefault().DayOfWeek
                };

                var json = JsonConvert.SerializeObject(data);
                var content = new StringContent(json, Encoding.UTF8, "application/json");

                var response = await client.PostAsync("http://127.0.0.1:8000/predict", content);
                var result = await response.Content.ReadAsStringAsync();

                return Content(result, "application/json");
            }

            return Content("{\"prediction\":0}", "application/json");
        }
    }

}