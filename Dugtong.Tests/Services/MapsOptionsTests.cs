using Dugtong.Services;

namespace Dugtong.Tests.Services;

public sealed class MapsOptionsTests
{
    [Fact]
    public void Defaults_UseLeaflet_WithOsmTiles_AndDemoMapId()
    {
        var o = new MapsOptions();

        Assert.False(o.UseGoogle);
        Assert.Equal("leaflet", o.Provider);
        Assert.Equal(MapsOptions.DefaultTileUrl, o.EffectiveTileUrl);
        Assert.Equal(MapsOptions.DemoMapId, o.EffectiveMapId);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void BlankKey_KeepsGoogleOff(string? key)
    {
        Assert.False(new MapsOptions { GoogleApiKey = key }.UseGoogle);
    }

    [Fact]
    public void Key_TurnsGoogleOn()
    {
        var o = new MapsOptions { GoogleApiKey = "test-key" };

        Assert.True(o.UseGoogle);
        Assert.Equal("google", o.Provider);
    }

    [Theory]
    [InlineData("", MapsOptions.DemoMapId)]
    [InlineData(null, MapsOptions.DemoMapId)]
    [InlineData(" my-map ", "my-map")]
    public void EffectiveMapId_FallsBackToDemo(string? configured, string expected)
    {
        Assert.Equal(expected, new MapsOptions { GoogleMapId = configured }.EffectiveMapId);
    }

    [Fact]
    public void BlankTileUrl_FallsBackToOsm()
    {
        Assert.Equal(MapsOptions.DefaultTileUrl, new MapsOptions { TileUrl = "" }.EffectiveTileUrl);
    }
}
