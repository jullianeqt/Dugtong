using Dugtong.Models;
using Dugtong.Models.Enums;

namespace Dugtong.Services;

public interface IDistanceService
{
    /// <summary>Straight-line (Haversine) distance in km, R = 6371.</summary>
    double Kilometers(GeoPoint a, GeoPoint b);

    /// <summary>The user's shared lat/lng, else their city centroid (IsApproximate = true).</summary>
    GeoPoint ResolveUserLocation(ApplicationUser user);

    GeoPoint CityCentroid(MetroManilaCity city);

    /// <summary>True when the coordinate is inside the Metro Manila bounding box.</summary>
    bool IsInsideMetroManila(double lat, double lng);

    /// <summary>"2.4 km away", "≈ 3 km away (approx.)" or "&lt; 0.5 km away".</summary>
    string Format(double km, bool approximate);

    /// <summary>Rounds to the nearest 0.5 km (requester-side rounding), e.g. 2.26 becomes 2.5.</summary>
    double RoundToHalfKm(double km);
}
