using Dugtong.Models.Enums;

namespace Dugtong.Data;

/// <summary>
/// Approximate city-center coordinates and bounds for Metro Manila.
/// </summary>
/// <remarks>
/// ⚠️ These centroids are APPROXIMATE. They are used for fallback sorting only
/// (when a user has not shared a location). Check them on a map before relying on them.
/// Source: docs/location-and-distance.md §3.
/// </remarks>
public static class MetroManilaCities
{
    public const double MinLatitude = 14.34;
    public const double MaxLatitude = 14.79;
    public const double MinLongitude = 120.90;
    public const double MaxLongitude = 121.14;

    public static readonly IReadOnlyDictionary<MetroManilaCity, (double Latitude, double Longitude)> Centroids =
        new Dictionary<MetroManilaCity, (double Latitude, double Longitude)>
        {
            [MetroManilaCity.Caloocan] = (14.6507, 120.9668),
            [MetroManilaCity.LasPinas] = (14.4445, 120.9939),
            [MetroManilaCity.Makati] = (14.5547, 121.0244),
            [MetroManilaCity.Malabon] = (14.6681, 120.9658),
            [MetroManilaCity.Mandaluyong] = (14.5794, 121.0359),
            [MetroManilaCity.Manila] = (14.5995, 120.9842),
            [MetroManilaCity.Marikina] = (14.6507, 121.1029),
            [MetroManilaCity.Muntinlupa] = (14.4081, 121.0415),
            [MetroManilaCity.Navotas] = (14.6667, 120.9417),
            [MetroManilaCity.Paranaque] = (14.4793, 121.0198),
            [MetroManilaCity.Pasay] = (14.5378, 121.0014),
            [MetroManilaCity.Pasig] = (14.5764, 121.0851),
            [MetroManilaCity.Pateros] = (14.5456, 121.0687),
            [MetroManilaCity.QuezonCity] = (14.6760, 121.0437),
            [MetroManilaCity.SanJuan] = (14.6019, 121.0355),
            [MetroManilaCity.Taguig] = (14.5176, 121.0509),
            [MetroManilaCity.Valenzuela] = (14.7011, 120.9830),
        };
}
