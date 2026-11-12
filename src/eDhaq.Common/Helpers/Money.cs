using System.Globalization;

namespace eDhaq.Common.Helpers;

/// <summary>
/// Formats amounts in US dollars regardless of the server's culture
/// (the production container runs with the invariant culture, where
/// the "C" format prints the generic currency sign "¤").
/// </summary>
public static class Money
{
    public static string Format(decimal amount) =>
        "$" + amount.ToString("0.00", CultureInfo.InvariantCulture);
}
