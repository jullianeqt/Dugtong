using System.Globalization;

namespace Dugtong.Helpers;

/// <summary>Consistent date formatting for views. Manila is UTC+8 with no DST.</summary>
public static class DisplayFormat
{
    /// <summary>A UTC timestamp (Deadline, CreatedAt, SubmittedAt, LocationUpdatedAt, ...) shown in Manila time.</summary>
    public static string PhDateTime(this DateTime utc) =>
        ManilaTime.ToManila(utc).ToString("MMM d, yyyy h:mm tt", CultureInfo.InvariantCulture) + " (PH time)";

    public static string ShortDate(this DateTime date) =>
        date.ToString("MMM d, yyyy", CultureInfo.InvariantCulture);

    public static string LongDate(this DateTime date) =>
        date.ToString("MMMM d, yyyy", CultureInfo.InvariantCulture);

    public static string ShortDate(this DateOnly date) =>
        date.ToString("MMM d, yyyy", CultureInfo.InvariantCulture);

    public static string LongDate(this DateOnly date) =>
        date.ToString("MMMM d, yyyy", CultureInfo.InvariantCulture);
}
