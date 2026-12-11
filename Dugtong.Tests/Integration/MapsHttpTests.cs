using System.Net;
using System.Text.Json;
using System.Text.RegularExpressions;
using Dugtong.Tests.Infrastructure;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;

namespace Dugtong.Tests.Integration;

/// <summary>
/// Maps (D-25). The hospital finder is public and always uses Leaflet with the bundled OpenStreetMap data file,
/// even when a Google key is configured. The request form uses Google with a key (loader rendered once with the
/// configured key and map ID) and Leaflet without one. No real key is used: the tests configure "test-key".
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
    public async Task Hospitals_IsAnonymous_RendersLeafletFinder_WithoutKey()
    {
        var response = await factory.NewClient().GetAsync("/Hospitals");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var html = await response.Content.ReadAsStringAsync();
        Assert.Contains("Find a hospital", html);
        Assert.Contains("id=\"hospital-finder\"", html);
        Assert.Contains("leaflet.js", html);
        Assert.Contains("\"provider\":\"leaflet\"", html);
        Assert.Contains("hospitals.js", html);
        Assert.Contains("maps.css", html);
        Assert.Contains("data-data-url=\"/data/hospitals-ph.json\"", html);
        Assert.DoesNotContain(BootstrapMarker, html);
        Assert.DoesNotContain("Maps:GoogleApiKey", html);
        Assert.DoesNotContain("data-request-url=\"/BloodRequest/Create\"", html);   // anonymous: no request link
        Assert.DoesNotContain("data-f=\"request\"", html);
        Assert.Equal(1, Count(html, "/js/map.js"));
    }

    [Fact]
    public async Task Hospitals_SignedInMember_GetsRequestBloodLink()
    {
        var client = await factory.LoginAsync(await factory.CreateUserAsync());

        var html = await client.GetStringAsync("/Hospitals");

        Assert.Contains("data-request-url=\"/BloodRequest/Create\"", html);
        Assert.Contains("data-f=\"request\"", html);
        Assert.Contains("QuezonCity", html);   // city names for the request link's city parameter
    }

    [Fact]
    public async Task HospitalData_IsServed_AndCoversOnlyThePhilippines()
    {
        var response = await factory.NewClient().GetAsync("/data/hospitals-ph.json");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("application/json", response.Content.Headers.ContentType?.MediaType);
        using var doc = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var places = doc.RootElement.GetProperty("places");
        Assert.True(places.GetArrayLength() >= 1000, $"only {places.GetArrayLength()} places");
        int bloodBanks = 0, metroManila = 0;
        foreach (var row in places.EnumerateArray())
        {
            Assert.False(string.IsNullOrWhiteSpace(row[0].GetString()));
            var lat = row[1].GetDouble();
            var lng = row[2].GetDouble();
            Assert.InRange(lat, 4.0, 21.5);
            Assert.InRange(lng, 116.0, 127.0);
            var kind = row[3].GetString();
            Assert.True(kind is "h" or "b", $"unexpected kind '{kind}'");
            if (kind == "b") bloodBanks++;
            if (lat is >= 14.34 and <= 14.79 && lng is >= 120.90 and <= 121.14) metroManila++;
        }
        Assert.True(bloodBanks >= 1, "no blood banks");
        Assert.True(metroManila >= 100, $"only {metroManila} places in Metro Manila");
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
    public async Task Hospitals_WithKey_StillUsesLeaflet()
    {
        await using var app = WithMaps("test-key", "test-map-id");

        var html = await Client(app).GetStringAsync("/Hospitals");

        Assert.DoesNotContain(BootstrapMarker, html);
        Assert.DoesNotContain("test-key", html);
        Assert.DoesNotContain("test-map-id", html);
        Assert.Contains("\"provider\":\"leaflet\"", html);
        Assert.Contains("leaflet.js", html);
        Assert.Equal(1, Count(html, "/js/map.js"));
    }

    [Fact]
    public async Task RequestForm_WithKey_RendersLoaderWithKeyAndMapId()
    {
        var user = await factory.CreateUserAsync();
        await using var app = WithMaps("test-key", "test-map-id");
        var client = await LoginAsync(app, user);

        var html = await client.GetStringAsync("/BloodRequest/Create");

        Assert.Equal(1, Count(html, BootstrapMarker));
        Assert.Contains("key: \"test-key\"", html);
        Assert.Contains("\"provider\":\"google\"", html);
        Assert.Contains("\"mapId\":\"test-map-id\"", html);
    }

    [Fact]
    public async Task RequestForm_WithKey_DefaultsToDemoMapId()
    {
        var user = await factory.CreateUserAsync();
        await using var app = WithMaps("test-key");
        var client = await LoginAsync(app, user);

        var html = await client.GetStringAsync("/BloodRequest/Create");

        Assert.Contains("\"mapId\":\"DEMO_MAP_ID\"", html);
    }

    [Fact]
    public async Task RequestForm_WithKey_EncodesTheKeyForScript()
    {
        var user = await factory.CreateUserAsync();
        await using var app = WithMaps("bad\"</script><b>key");
        var client = await LoginAsync(app, user);

        var html = await client.GetStringAsync("/BloodRequest/Create");

        Assert.DoesNotContain("bad\"</script>", html);
        Assert.DoesNotContain("<b>key", html);
        Assert.Contains("key: \"bad\\u0022\\u003C/script\\u003E\\u003Cb\\u003Ekey\"", html);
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
