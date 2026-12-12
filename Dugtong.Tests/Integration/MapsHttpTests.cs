using System.Net;
using System.Text.RegularExpressions;
using Dugtong.Tests.Infrastructure;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;

namespace Dugtong.Tests.Integration;

/// <summary>
/// Maps (D-25). The request form uses Google with a key (loader rendered once with the configured key and map ID)
/// and Leaflet without one. The public directory pages always use Leaflet, even with a key. No real key is used:
/// the tests configure "test-key".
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

    [Fact]
    public async Task RequestForm_WithoutKey_UsesLeafletPicker()
    {
        var client = await factory.LoginAsync(await factory.CreateUserAsync());

        var response = await client.GetAsync("/BloodRequest/Create");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var html = await response.Content.ReadAsStringAsync();
        Assert.Contains("id=\"map\"", html);
        Assert.Contains("data-strict-bounds=\"true\"", html);
        Assert.Contains("data-min-lat=", html);
        Assert.Contains("data-max-lng=", html);
        Assert.Contains("leaflet.js", html);
        Assert.Contains("\"provider\":\"leaflet\"", html);
        Assert.DoesNotContain(BootstrapMarker, html);
        Assert.DoesNotContain("hospital-search-q", html);   // _HospitalSearch renders nothing without a key
        Assert.Equal(1, Count(html, "/js/map.js"));
    }

    // ----- with a (fake) key -----

    [Fact]
    public async Task BloodBanks_WithKey_StillUsesLeaflet()
    {
        await factory.WithDbAsync(db =>
        {
            db.BloodBanks.Add(new Dugtong.Models.BloodBank
            {
                Name = "Maps Test Blood Bank", City = "Manila", Latitude = 14.59950m, Longitude = 120.98420m,
                CreatedAt = factory.LocalNow, UpdatedAt = factory.LocalNow,
            });
            return db.SaveChangesAsync();
        });
        await using var app = WithMaps("test-key", "test-map-id");

        var html = await Client(app).GetStringAsync("/BloodBanks");

        Assert.DoesNotContain(BootstrapMarker, html);
        Assert.DoesNotContain("test-key", html);
        Assert.DoesNotContain("test-map-id", html);
        Assert.Contains("\"provider\":\"leaflet\"", html);
        Assert.Contains("leaflet.js", html);
        Assert.Contains("data-strict-bounds=\"true\"", html);
        Assert.Contains("data-min-lat=", html);
        Assert.Contains("data-max-lng=", html);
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
