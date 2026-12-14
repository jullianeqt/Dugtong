using System.Globalization;
using Dugtong.Data;
using Dugtong.Models;
using Dugtong.Models.Enums;
using Dugtong.Services;

namespace Dugtong.Tests.Services;

public class DistanceServiceTests
{
    private readonly DistanceService _sut = new();

    [Test] // U15
    public void Kilometers_ManilaToMakatiCentroids_IsAboutSixPointSixKm()
    {
        var km = _sut.Kilometers(_sut.CityCentroid(MetroManilaCity.Manila), _sut.CityCentroid(MetroManilaCity.Makati));
        Assert.That(km, Is.InRange(6.5, 6.7));
    }

    [Test] // U16
    public void Kilometers_SamePoint_IsZero()
    {
        var p = new GeoPoint(14.5995, 120.9842, false);
        Assert.That(_sut.Kilometers(p, p), Is.EqualTo(0));
    }

    // U17, U18
    [TestCase(14.5995, 120.9842, true)]
    [TestCase(14.20, 121.00, false)]
    [TestCase(14.60, 121.50, false)]
    [TestCase(14.34, 120.90, true)]
    [TestCase(14.79, 121.14, true)]
    public void IsInsideMetroManila_ChecksBounds(double lat, double lng, bool expected) =>
        Assert.That(_sut.IsInsideMetroManila(lat, lng), Is.EqualTo(expected));

    [Test] // U19
    public void ResolveUserLocation_NoSharedLocation_UsesCityCentroidAsApproximate()
    {
        var user = new ApplicationUser { City = MetroManilaCity.Pasig };

        var loc = _sut.ResolveUserLocation(user);

        Assert.That(loc.IsApproximate, Is.True);
        Assert.That(loc.Latitude, Is.EqualTo(14.5764));
        Assert.That(loc.Longitude, Is.EqualTo(121.0851));
    }

    [Test]
    public void ResolveUserLocation_SharedLocation_UsesItAsExact()
    {
        var user = new ApplicationUser { City = MetroManilaCity.Pasig, Latitude = 14.55000m, Longitude = 121.02000m };

        var loc = _sut.ResolveUserLocation(user);

        Assert.That(loc.IsApproximate, Is.False);
        Assert.That(loc.Latitude, Is.EqualTo(14.55).Within(0.5e-5));
        Assert.That(loc.Longitude, Is.EqualTo(121.02).Within(0.5e-5));
    }

    [Test]
    public void ResolveUserLocation_OnlyOneCoordinate_FallsBackToCentroid()
    {
        var user = new ApplicationUser { City = MetroManilaCity.Makati, Latitude = 14.55m };
        Assert.That(_sut.ResolveUserLocation(user).IsApproximate, Is.True);
    }

    // U20
    [TestCase(2.26, 2.5)]
    [TestCase(2.24, 2.0)]
    [TestCase(0.3, 0.5)]
    [TestCase(0.0, 0.0)]
    public void RoundToHalfKm_RoundsToNearestHalf(double km, double expected) =>
        Assert.That(_sut.RoundToHalfKm(km), Is.EqualTo(expected));

    // U20 and doc display strings
    [TestCase(2.4, false, "2.4 km away")]
    [TestCase(2.96, true, "≈ 3 km away (approx.)")]
    [TestCase(0.3, false, "< 0.5 km away")]
    [TestCase(0.3, true, "< 0.5 km away")]
    public void Format_ProducesDocStrings(double km, bool approximate, string expected) =>
        Assert.That(_sut.Format(km, approximate), Is.EqualTo(expected));

    [Test]
    public void Format_IsCultureInvariant()
    {
        var original = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = new CultureInfo("de-DE");
            Assert.That(_sut.Format(2.4, false), Is.EqualTo("2.4 km away"));
        }
        finally
        {
            CultureInfo.CurrentCulture = original;
        }
    }

    [Test]
    public void AllCities_HaveCentroidInsideBounds()
    {
        foreach (var city in Enum.GetValues<MetroManilaCity>())
        {
            Assert.That(MetroManilaCities.Centroids.ContainsKey(city), Is.True, $"Missing centroid for {city}");
            var c = _sut.CityCentroid(city);
            Assert.That(c.IsApproximate, Is.True);
            Assert.That(_sut.IsInsideMetroManila(c.Latitude, c.Longitude), Is.True, $"{city} centroid outside bounds");
        }

        Assert.That(MetroManilaCities.Centroids.Count, Is.EqualTo(17));
    }
}
