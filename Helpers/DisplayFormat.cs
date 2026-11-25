using System.Globalization;

namespace Dugtong.Helpers;

/// <summary>Consistent date formatting for views. Manila is UTC+8 with no DST.</summary>
public static class DisplayFormat
{
    private static readonly TimeSpan ManilaOffset = TimeSpan.FromHours(8);

    /// <summary>A UTC timestamp (CreatedAt, SubmittedAt, LocationUpdatedAt) shown in Manila time.</summary>
    public static string PhDateTime(this DateTime utc) =>
        utc.Add(ManilaOffset).ToString("MMM d, yyyy h:mm tt", CultureInfo.InvariantCulture) + " (PH time)";

    /// <summary>A naive Manila local time (request deadlines) shown as stored.</summary>
    public static string LocalDateTime(this DateTime local) =>
        local.ToString("MMM d, yyyy h:mm tt", CultureInfo.InvariantCulture) + " (PH time)";

    public static string ShortDate(this DateTime date) =>
        date.ToString("MMM d, yyyy", CultureInfo.InvariantCulture);

    public static string LongDate(this DateTime date) =>
        date.ToString("MMMM d, yyyy", CultureInfo.InvariantCulture);

    public static string ShortDate(this DateOnly date) =>
        date.ToString("MMM d, yyyy", CultureInfo.InvariantCulture);

    public static string LongDate(this DateOnly date) =>
        date.ToString("MMMM d, yyyy", CultureInfo.InvariantCulture);
}
