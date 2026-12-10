using System.Globalization;
using Dugtong.Data;
using Dugtong.Models;
using Dugtong.Models.Enums;
using Dugtong.Services;

namespace Dugtong.Tests.Services;

public class DistanceServiceTests
{
    private readonly DistanceService _sut = new();

    [Fact] // U15
    public void Kilometers_ManilaToMakatiCentroids_IsAboutSixPointSixKm()
    {
        var km = _sut.Kilometers(_sut.CityCentroid(MetroManilaCity.Manila), _sut.CityCentroid(MetroManilaCity.Makati));
        Assert.InRange(km, 6.5, 6.7);
    }

    [Fact] // U16
    public void Kilometers_SamePoint_IsZero()
    {
        var p = new GeoPoint(14.5995, 120.9842, false);
        Assert.Equal(0, _sut.Kilometers(p, p));
    }

    [Theory] // U17, U18
    [InlineData(14.5995, 120.9842, true)]
    [InlineData(14.20, 121.00, false)]
    [InlineData(14.60, 121.50, false)]
    [InlineData(14.34, 120.90, true)]
    [InlineData(14.79, 121.14, true)]
    public void IsInsideMetroManila_ChecksBounds(double lat, double lng, bool expected) =>
        Assert.Equal(expected, _sut.IsInsideMetroManila(lat, lng));

    [Fact] // U19
    public void ResolveUserLocation_NoSharedLocation_UsesCityCentroidAsApproximate()
    {
        var user = new ApplicationUser { City = MetroManilaCity.Pasig };

        var loc = _sut.ResolveUserLocation(user);

        Assert.True(loc.IsApproximate);
        Assert.Equal(14.5764, loc.Latitude);
        Assert.Equal(121.0851, loc.Longitude);
    }

    [Fact]
    public void ResolveUserLocation_SharedLocation_UsesItAsExact()
    {
        var user = new ApplicationUser { City = MetroManilaCity.Pasig, Latitude = 14.55000m, Longitude = 121.02000m };

        var loc = _sut.ResolveUserLocation(user);

        Assert.False(loc.IsApproximate);
        Assert.Equal(14.55, loc.Latitude, 5);
        Assert.Equal(121.02, loc.Longitude, 5);
    }

    [Fact]
    public void ResolveUserLocation_OnlyOneCoordinate_FallsBackToCentroid()
    {
        var user = new ApplicationUser { City = MetroManilaCity.Makati, Latitude = 14.55m };
        Assert.True(_sut.ResolveUserLocation(user).IsApproximate);
    }

    [Theory] // U20
    [InlineData(2.26, 2.5)]
    [InlineData(2.24, 2.0)]
    [InlineData(0.3, 0.5)]
    [InlineData(0.0, 0.0)]
    public void RoundToHalfKm_RoundsToNearestHalf(double km, double expected) =>
        Assert.Equal(expected, _sut.RoundToHalfKm(km));

    [Theory] // U20 and doc display strings
    [InlineData(2.4, false, "2.4 km away")]
    [InlineData(2.96, true, "≈ 3 km away (approx.)")]
    [InlineData(0.3, false, "< 0.5 km away")]
    [InlineData(0.3, true, "< 0.5 km away")]
    public void Format_ProducesDocStrings(double km, bool approximate, string expected) =>
        Assert.Equal(expected, _sut.Format(km, approximate));

    [Fact]
    public void Format_IsCultureInvariant()
    {
        var original = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = new CultureInfo("de-DE");
            Assert.Equal("2.4 km away", _sut.Format(2.4, false));
        }
        finally
        {
            CultureInfo.CurrentCulture = original;
        }
    }

    [Fact]
    public void AllCities_HaveCentroidInsideBounds()
    {
        foreach (var city in Enum.GetValues<MetroManilaCity>())
        {
            Assert.True(MetroManilaCities.Centroids.ContainsKey(city), $"Missing centroid for {city}");
            var c = _sut.CityCentroid(city);
            Assert.True(c.IsApproximate);
            Assert.True(_sut.IsInsideMetroManila(c.Latitude, c.Longitude), $"{city} centroid outside bounds");
        }

        Assert.Equal(17, MetroManilaCities.Centroids.Count);
    }
}
