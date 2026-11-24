using System.Globalization;
using Dugtong.Data;
using Dugtong.Models;
using Dugtong.Models.Enums;

namespace Dugtong.Services;

public class DistanceService : IDistanceService
{
    private const double EarthRadiusKm = 6371.0;

    public double Kilometers(GeoPoint a, GeoPoint b)
    {
        double dLat = ToRad(b.Latitude - a.Latitude);
        double dLng = ToRad(b.Longitude - a.Longitude);
        double h = Math.Sin(dLat / 2) * Math.Sin(dLat / 2) +
                   Math.Cos(ToRad(a.Latitude)) * Math.Cos(ToRad(b.Latitude)) *
                   Math.Sin(dLng / 2) * Math.Sin(dLng / 2);
        return 2 * EarthRadiusKm * Math.Asin(Math.Min(1.0, Math.Sqrt(h)));
    }

    public GeoPoint ResolveUserLocation(ApplicationUser user)
    {
        ArgumentNullException.ThrowIfNull(user);

        if (user.Latitude.HasValue && user.Longitude.HasValue)
        {
            return new GeoPoint((double)user.Latitude.Value, (double)user.Longitude.Value, false);
        }

        return CityCentroid(user.City);
    }

    public GeoPoint CityCentroid(MetroManilaCity city)
    {
        if (!MetroManilaCities.Centroids.TryGetValue(city, out var c))
        {
            throw new ArgumentOutOfRangeException(nameof(city), city, "No centroid is defined for this city.");
        }

        return new GeoPoint(c.Latitude, c.Longitude, true);
    }

    public bool IsInsideMetroManila(double lat, double lng) =>
        lat >= MetroManilaCities.MinLatitude && lat <= MetroManilaCities.MaxLatitude &&
        lng >= MetroManilaCities.MinLongitude && lng <= MetroManilaCities.MaxLongitude;

    public string Format(double km, bool approximate)
    {
        if (km < 0.5)
        {
            return "< 0.5 km away";
        }

        if (approximate)
        {
            double whole = Math.Round(km, MidpointRounding.AwayFromZero);
            return string.Create(CultureInfo.InvariantCulture, $"≈ {whole:0} km away (approx.)");
        }

        return string.Create(CultureInfo.InvariantCulture, $"{km:0.0} km away");
    }

    public double RoundToHalfKm(double km) =>
        Math.Round(km * 2, MidpointRounding.AwayFromZero) / 2;

    private static double ToRad(double deg) => deg * Math.PI / 180.0;
}
