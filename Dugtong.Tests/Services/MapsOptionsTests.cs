using Dugtong.Services;

namespace Dugtong.Tests.Services;

public sealed class MapsOptionsTests
{
    [Test]
    public void Defaults_UseLeaflet_WithOsmTiles_AndDemoMapId()
    {
        var o = new MapsOptions();

        Assert.That(o.UseGoogle, Is.False);
        Assert.That(o.Provider, Is.EqualTo("leaflet"));
        Assert.That(o.EffectiveTileUrl, Is.EqualTo(MapsOptions.DefaultTileUrl));
        Assert.That(o.EffectiveMapId, Is.EqualTo(MapsOptions.DemoMapId));
    }

    [TestCase(null)]
    [TestCase("")]
    [TestCase("   ")]
    public void BlankKey_KeepsGoogleOff(string? key)
    {
        Assert.That(new MapsOptions { GoogleApiKey = key }.UseGoogle, Is.False);
    }

    [Test]
    public void Key_TurnsGoogleOn()
    {
        var o = new MapsOptions { GoogleApiKey = "test-key" };

        Assert.That(o.UseGoogle, Is.True);
        Assert.That(o.Provider, Is.EqualTo("google"));
    }

    [TestCase("", MapsOptions.DemoMapId)]
    [TestCase(null, MapsOptions.DemoMapId)]
    [TestCase(" my-map ", "my-map")]
    public void EffectiveMapId_FallsBackToDemo(string? configured, string expected)
    {
        Assert.That(new MapsOptions { GoogleMapId = configured }.EffectiveMapId, Is.EqualTo(expected));
    }

    [Test]
    public void BlankTileUrl_FallsBackToOsm()
    {
        Assert.That(new MapsOptions { TileUrl = "" }.EffectiveTileUrl, Is.EqualTo(MapsOptions.DefaultTileUrl));
    }
}
