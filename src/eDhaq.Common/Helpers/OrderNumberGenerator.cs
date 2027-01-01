using System.Globalization;

namespace eDhaq.Common.Helpers;

/// <summary>Order numbers are EDQ-{year}{month}-{serial}, e.g. EDQ-202701-0001. The serial restarts each month.</summary>
public static class OrderNumberGenerator
{
    /// <summary>The part shared by every order in a month, by default the current month in Somalia.</summary>
    public static string MonthPrefix(DateTime? somaliaDate = null)
        => $"EDQ-{(somaliaDate ?? SomaliaTime.Now).ToString("yyyyMM", CultureInfo.InvariantCulture)}-";

    /// <summary>The number after <paramref name="lastOrderNumber"/>, or the month's first when there is none.</summary>
    public static string Next(string monthPrefix, string? lastOrderNumber)
    {
        var last = lastOrderNumber is null
            ? 0
            : int.Parse(lastOrderNumber[monthPrefix.Length..], CultureInfo.InvariantCulture);
        return monthPrefix + (last + 1).ToString("D4", CultureInfo.InvariantCulture);
    }
}
