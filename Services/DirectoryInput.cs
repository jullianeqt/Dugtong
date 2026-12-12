using Dugtong.Data;

namespace Dugtong.Services;

/// <summary>Input cleanup and checks shared by the blood bank, blood drive and story services.</summary>
internal static class DirectoryInput
{
    /// <summary>Trimmed text, or null when empty.</summary>
    public static string? Optional(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    /// <summary>Trimmed text; adds an error and returns "" when empty.</summary>
    public static string Required(string? value, string field, string label, List<(string, string)> errors)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            errors.Add((field, $"{label} is required."));
            return "";
        }
        return value.Trim();
    }

    /// <summary>
    /// The pin rounded to the stored precision (8,5), or null with an error when it is missing or outside the Philippines.
    /// Errors go on <paramref name="latField"/>.
    /// </summary>
    public static (decimal Latitude, decimal Longitude)? Location(
        decimal? lat, decimal? lng, string latField, List<(string, string)> errors)
    {
        if (lat is not { } la || lng is not { } ln)
        {
            errors.Add((latField, "Set the location on the map."));
            return null;
        }
        if (!PhilippinesBounds.Contains(la, ln))
        {
            errors.Add((latField, "The location must be inside the Philippines."));
            return null;
        }
        return (Math.Round(la, 5), Math.Round(ln, 5));
    }
}
