namespace Dugtong.Helpers;

/// <summary>
/// Conversions between UTC (how every timestamp is stored) and Manila wall-clock time (what users type and read).
/// Manila is UTC+8 with no daylight saving.
/// </summary>
public static class ManilaTime
{
    public static readonly TimeSpan Offset = TimeSpan.FromHours(8);

    /// <summary>A UTC instant as a Manila wall-clock time (Kind Unspecified).</summary>
    public static DateTime ToManila(DateTime utc) =>
        DateTime.SpecifyKind(utc, DateTimeKind.Unspecified).Add(Offset);

    /// <summary>
    /// A Manila wall-clock time (as entered in a datetime-local field) as a UTC instant (Kind Utc).
    /// The Kind must be Utc: Npgsql refuses to write any other Kind to a <c>timestamp with time zone</c> column.
    /// </summary>
    public static DateTime ToUtc(DateTime manilaLocal) =>
        DateTime.SpecifyKind(manilaLocal.Subtract(Offset), DateTimeKind.Utc);

    /// <summary>The Manila calendar date of a UTC instant.</summary>
    public static DateOnly DateOf(DateTime utc) => DateOnly.FromDateTime(ToManila(utc));
}
