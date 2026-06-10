using System.Runtime.InteropServices;

namespace Astra.Mvc.Helpers;

public static class WibDateTimeHelper
{
    private static readonly TimeZoneInfo WibTimeZone = ResolveWibTimeZone();

    public static DateTime ToWib(DateTime dateTime)
    {
        if (dateTime == default)
        {
            return dateTime;
        }

        var utcDateTime = dateTime.Kind == DateTimeKind.Utc
            ? dateTime
            : DateTime.SpecifyKind(dateTime, DateTimeKind.Utc);

        return TimeZoneInfo.ConvertTimeFromUtc(utcDateTime, WibTimeZone);
    }

    public static string Format(DateTime dateTime, string format = "dd/MM/yyyy HH:mm")
    {
        if (dateTime == default)
        {
            return "-";
        }

        return ToWib(dateTime).ToString(format);
    }

    private static TimeZoneInfo ResolveWibTimeZone()
    {
        var timezoneIds = RuntimeInformation.IsOSPlatform(OSPlatform.Windows)
            ? new[] { "SE Asia Standard Time", "Asia/Jakarta" }
            : new[] { "Asia/Jakarta", "SE Asia Standard Time" };

        foreach (var timezoneId in timezoneIds)
        {
            try
            {
                return TimeZoneInfo.FindSystemTimeZoneById(timezoneId);
            }
            catch (TimeZoneNotFoundException)
            {
                // Lanjut cek ID timezone berikutnya.
            }
            catch (InvalidTimeZoneException)
            {
                // Lanjut cek ID timezone berikutnya.
            }
        }

        return TimeZoneInfo.CreateCustomTimeZone(
            "WIB",
            TimeSpan.FromHours(7),
            "Western Indonesia Time",
            "WIB");
    }
}
