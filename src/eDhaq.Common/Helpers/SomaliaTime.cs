namespace eDhaq.Common.Helpers;

/// <summary>
/// East Africa Time (UTC+3, no daylight saving). Timestamps are stored in UTC and
/// converted here for display, daily totals, date filters and order numbers.
/// </summary>
public static class SomaliaTime
{
    public static readonly TimeSpan Offset = TimeSpan.FromHours(3);

    /// <summary>Current date and time in Somalia.</summary>
    public static DateTime Now => DateTime.UtcNow.ToSomaliaTime();

    /// <summary>Today's date in Somalia.</summary>
    public static DateTime Today => Now.Date;

    /// <summary>The UTC moment when today started in Somalia.</summary>
    public static DateTime TodayStartUtc => DayStartUtc(Today);

    /// <summary>Converts a stored UTC timestamp to Somalia time.</summary>
    public static DateTime ToSomaliaTime(this DateTime utc)
        => DateTime.SpecifyKind(utc + Offset, DateTimeKind.Unspecified);

    /// <summary>The UTC moment when the given Somalia calendar day starts.</summary>
    public static DateTime DayStartUtc(DateTime localDay)
        => DateTime.SpecifyKind(localDay.Date - Offset, DateTimeKind.Utc);

    /// <summary>The UTC moment when the given Somalia calendar day ends (exclusive).</summary>
    public static DateTime DayEndUtc(DateTime localDay) => DayStartUtc(localDay).AddDays(1);

    /// <summary>Converts a received time to UTC; a time without a zone is Somalia time.</summary>
    public static DateTime ToUtc(DateTime value) => value.Kind switch
    {
        DateTimeKind.Utc => value,
        DateTimeKind.Local => value.ToUniversalTime(),
        _ => DateTime.SpecifyKind(value - Offset, DateTimeKind.Utc)
    };
}
