using System.Net;
using System.Text.RegularExpressions;
using Dugtong.Tests.Infrastructure;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;

namespace Dugtong.Tests.Integration;

/// <summary>
/// Google Maps integration (D-25): the hospital finder is public, renders a "not set up" state without a key
/// (no map script, no fake results), and with a key renders the loader once with the configured key and map ID.
/// Maps without a key keep using Leaflet. No real key is used: the tests configure the fake value "test-key".
/// </summary>
public sealed class MapsHttpTests(DugtongWebFactory factory) : IClassFixture<DugtongWebFactory>
{
    private const string BootstrapMarker = "__ib__";   // appears once in Google's dynamic library import bootstrap

    private WebApplicationFactory<Program> WithMaps(string key, string? mapId = null) =>
        factory.WithWebHostBuilder(b => b.ConfigureAppConfiguration(c => c.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Maps:GoogleApiKey"] = key,
            ["Maps:GoogleMapId"] = mapId ?? "",
        })));

    private static HttpClient Client(WebApplicationFactory<Program> app) =>
        app.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false, HandleCookies = true });

    private static async Task<HttpClient> LoginAsync(WebApplicationFactory<Program> app, TestUser user)
    {
        var client = Client(app);
        var token = DugtongWebFactory.ExtractToken(await client.GetStringAsync("/Identity/Account/Login"));
        var response = await client.PostAsync("/Identity/Account/Login", new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["Input.Email"] = user.Email, ["Input.Password"] = user.Password, ["Input.RememberMe"] = "false",
            ["__RequestVerificationToken"] = token,
        }));
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        return client;
    }

    private static int Count(string html, string value) => Regex.Matches(html, Regex.Escape(value)).Count;

    // ----- without a key -----

    [Fact]
    public async Task Hospitals_IsAnonymous_AndShowsNotConfiguredState_WithoutKey()
    {
        var response = await factory.NewClient().GetAsync("/Hospitals");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var html = await response.Content.ReadAsStringAsync();
        Assert.Contains("Find a hospital near you", html);
        Assert.Contains("id=\"hospital-finder-unavailable\"", html);
        Assert.Contains("Maps:GoogleApiKey", html);
        Assert.Contains("/Home/Compatibility", html);
        Assert.DoesNotContain(BootstrapMarker, html);
        Assert.DoesNotContain("hospitals.js", html);
        Assert.DoesNotContain("id=\"hospital-finder\"", html);
        Assert.DoesNotContain("window.dugtongMaps", html);
    }

    [Fact]
    public async Task RequestForm_WithoutKey_UsesLeafletPicker()
    {
        var client = await factory.LoginAsync(await factory.CreateUserAsync());

        var response = await client.GetAsync("/BloodRequest/Create");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var html = await response.Content.ReadAsStringAsync();
        Assert.Contains("id=\"map\"", html);
        Assert.Contains("leaflet.js", html);
        Assert.Contains("\"provider\":\"leaflet\"", html);
        Assert.DoesNotContain(BootstrapMarker, html);
        Assert.DoesNotContain("hospital-search-q", html);   // _HospitalSearch renders nothing without a key
        Assert.Equal(1, Count(html, "/js/map.js"));
    }

    // ----- with a (fake) key -----

    [Fact]
    public async Task Hospitals_WithKey_RendersFinderAndLoaderWithKeyAndMapId()
    {
        await using var app = WithMaps("test-key", "test-map-id");

        var html = await Client(app).GetStringAsync("/Hospitals");

        Assert.Contains("id=\"hospital-finder\"", html);
        Assert.DoesNotContain("id=\"hospital-finder-unavailable\"", html);
        Assert.Equal(1, Count(html, BootstrapMarker));
        Assert.Contains("key: \"test-key\"", html);
        Assert.Contains("\"provider\":\"google\"", html);
        Assert.Contains("\"mapId\":\"test-map-id\"", html);
        Assert.Contains("hospitals.js", html);
        Assert.Contains("maps.css", html);
        Assert.Contains("value=\"QuezonCity\"", html);       // city select is rendered server-side
        Assert.DoesNotContain("data-f=\"request\"", html);   // anonymous: no request link
    }

    [Fact]
    public async Task Hospitals_WithKey_DefaultsToDemoMapId()
    {
        await using var app = WithMaps("test-key");

        var html = await Client(app).GetStringAsync("/Hospitals");

        Assert.Contains("\"mapId\":\"DEMO_MAP_ID\"", html);
    }

    [Fact]
    public async Task Hospitals_WithKey_EncodesTheKeyForScript()
    {
        await using var app = WithMaps("bad\"</script><b>key");

        var html = await Client(app).GetStringAsync("/Hospitals");

        Assert.DoesNotContain("bad\"</script>", html);
        Assert.DoesNotContain("<b>key", html);
        Assert.Contains("key: \"bad\\u0022\\u003C/script\\u003E\\u003Cb\\u003Ekey\"", html);
    }

    [Fact]
    public async Task Hospitals_WithKey_SignedInMember_GetsRequestBloodLink()
    {
        var user = await factory.CreateUserAsync();
        await using var app = WithMaps("test-key");
        var client = await LoginAsync(app, user);

        var html = await client.GetStringAsync("/Hospitals");

        Assert.Contains("data-f=\"request\"", html);
        Assert.Contains("data-request-url=\"/BloodRequest/Create\"", html);
    }

    [Fact]
    public async Task RequestForm_WithKey_StillRenders_WithGoogleLoaderOnceAndNoLeaflet()
    {
        var user = await factory.CreateUserAsync();
        await using var app = WithMaps("test-key");
        var client = await LoginAsync(app, user);

        var response = await client.GetAsync("/BloodRequest/Create");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var html = await response.Content.ReadAsStringAsync();
        Assert.Contains("id=\"map\"", html);
        Assert.Contains("id=\"Latitude\"", html);
        Assert.Contains("id=\"Hospital\"", html);
        Assert.DoesNotContain("leaflet.js", html);
        Assert.Equal(1, Count(html, BootstrapMarker));
        Assert.Equal(1, Count(html, "/js/map.js"));
    }
}
