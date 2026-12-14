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
public sealed class MapsHttpTests
{
    private static DugtongWebFactory factory = null!;

    [OneTimeSetUp]
    public static void StartFactory() => factory = new DugtongWebFactory();

    [OneTimeTearDown]
    public static void StopFactory() => factory.Dispose();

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
        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Redirect));
        return client;
    }

    private static int Count(string html, string value) => Regex.Matches(html, Regex.Escape(value)).Count;

    [Test]
    public async Task RequestForm_WithoutKey_UsesLeafletPicker()
    {
        var client = await factory.LoginAsync(await factory.CreateUserAsync());

        var response = await client.GetAsync("/BloodRequest/Create");

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        var html = await response.Content.ReadAsStringAsync();
        Assert.That(html, Does.Contain("id=\"map\""));
        Assert.That(html, Does.Contain("data-strict-bounds=\"true\""));
        Assert.That(html, Does.Contain("data-min-lat="));
        Assert.That(html, Does.Contain("data-max-lng="));
        Assert.That(html, Does.Contain("leaflet.js"));
        Assert.That(html, Does.Contain("\"provider\":\"leaflet\""));
        Assert.That(html, Does.Not.Contain(BootstrapMarker));
        Assert.That(html, Does.Not.Contain("hospital-search-q"));   // _HospitalSearch renders nothing without a key
        Assert.That(Count(html, "/js/map.js"), Is.EqualTo(1));
    }

    // ----- with a (fake) key -----

    [Test]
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

        Assert.That(html, Does.Not.Contain(BootstrapMarker));
        Assert.That(html, Does.Not.Contain("test-key"));
        Assert.That(html, Does.Not.Contain("test-map-id"));
        Assert.That(html, Does.Contain("\"provider\":\"leaflet\""));
        Assert.That(html, Does.Contain("leaflet.js"));
        Assert.That(html, Does.Contain("data-strict-bounds=\"true\""));
        Assert.That(html, Does.Contain("data-min-lat="));
        Assert.That(html, Does.Contain("data-max-lng="));
        Assert.That(Count(html, "/js/map.js"), Is.EqualTo(1));
    }

    [Test]
    public async Task RequestForm_WithKey_RendersLoaderWithKeyAndMapId()
    {
        var user = await factory.CreateUserAsync();
        await using var app = WithMaps("test-key", "test-map-id");
        var client = await LoginAsync(app, user);

        var html = await client.GetStringAsync("/BloodRequest/Create");

        Assert.That(Count(html, BootstrapMarker), Is.EqualTo(1));
        Assert.That(html, Does.Contain("key: \"test-key\""));
        Assert.That(html, Does.Contain("\"provider\":\"google\""));
        Assert.That(html, Does.Contain("\"mapId\":\"test-map-id\""));
    }

    [Test]
    public async Task RequestForm_WithKey_DefaultsToDemoMapId()
    {
        var user = await factory.CreateUserAsync();
        await using var app = WithMaps("test-key");
        var client = await LoginAsync(app, user);

        var html = await client.GetStringAsync("/BloodRequest/Create");

        Assert.That(html, Does.Contain("\"mapId\":\"DEMO_MAP_ID\""));
    }

    [Test]
    public async Task RequestForm_WithKey_EncodesTheKeyForScript()
    {
        var user = await factory.CreateUserAsync();
        await using var app = WithMaps("bad\"</script><b>key");
        var client = await LoginAsync(app, user);

        var html = await client.GetStringAsync("/BloodRequest/Create");

        Assert.That(html, Does.Not.Contain("bad\"</script>"));
        Assert.That(html, Does.Not.Contain("<b>key"));
        Assert.That(html, Does.Contain("key: \"bad\\u0022\\u003C/script\\u003E\\u003Cb\\u003Ekey\""));
    }

    [Test]
    public async Task RequestForm_WithKey_StillRenders_WithGoogleLoaderOnceAndNoLeaflet()
    {
        var user = await factory.CreateUserAsync();
        await using var app = WithMaps("test-key");
        var client = await LoginAsync(app, user);

        var response = await client.GetAsync("/BloodRequest/Create");

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        var html = await response.Content.ReadAsStringAsync();
        Assert.That(html, Does.Contain("id=\"map\""));
        Assert.That(html, Does.Contain("id=\"Latitude\""));
        Assert.That(html, Does.Contain("id=\"Hospital\""));
        Assert.That(html, Does.Not.Contain("leaflet.js"));
        Assert.That(Count(html, BootstrapMarker), Is.EqualTo(1));
        Assert.That(Count(html, "/js/map.js"), Is.EqualTo(1));
    }
}
