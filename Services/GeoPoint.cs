namespace Dugtong.Services;

/// <summary>A WGS84 coordinate. <see cref="IsApproximate"/> is true when it is a city centroid, not a shared pin.</summary>
public readonly record struct GeoPoint(double Latitude, double Longitude, bool IsApproximate);
