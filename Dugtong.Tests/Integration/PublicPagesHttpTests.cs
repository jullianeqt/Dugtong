using System.Net;
using Dugtong.Models.Enums;
using Dugtong.Tests.Infrastructure;

namespace Dugtong.Tests.Integration;

/// <summary>Public pages: open to anonymous visitors, real aggregate data only, no personal data.</summary>
public sealed class PublicPagesHttpTests
{
    private static DugtongWebFactory factory = null!;

    [OneTimeSetUp]
    public static void StartFactory() => factory = new DugtongWebFactory();

    [OneTimeTearDown]
    public static void StopFactory() => factory.Dispose();

    [Test]
    public async Task Landing_ShowsAggregateStats_ButNoPersonalData()
    {
        var donor = await factory.CreateUserAsync(BloodType.ABNegative, fullName: "Landing Privatename", phone: "09170001111");
        await factory.CreateRequestAsync(donor, hospital: "Landing Secret Hospital");

        var html = await factory.NewClient().GetStringAsync("/");

        Assert.That(html, Does.Contain("id=\"how-it-works\""));
        Assert.That(html, Does.Contain("Verified donors"));
        Assert.That(html, Does.Contain("Open requests"));
        Assert.That(html, Does.Contain("Donations completed"));
        Assert.That(html, Does.Not.Contain("Landing Privatename"));
        Assert.That(html, Does.Not.Contain("09170001111"));
        Assert.That(html, Does.Not.Contain(donor.Email));
        Assert.That(html, Does.Not.Contain("Landing Secret Hospital"));
        Assert.That(html, Does.Not.Contain("nationwide").IgnoreCase);
    }

    [Test]
    public async Task Landing_ExplorerSelectionWorksWithoutJavaScript()
    {
        var html = await factory.NewClient().GetStringAsync("/?type=ONegative");

        Assert.That(html, Does.Contain("data-type=\"ONegative\" aria-current=\"true\""));
        Assert.That(html, Does.Contain("data-compat="));
    }

    [Test]
    public async Task Landing_SignedInUser_IsSentToTheDashboard()
    {
        var client = await factory.LoginAsync(await factory.CreateUserAsync());

        var response = await client.GetAsync("/");

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Redirect));
        Assert.That(response.Headers.Location!.OriginalString, Does.Contain("/Dashboard"));
    }

    [TestCase("/Home/Help")]
    [TestCase("/Home/Eligibility")]
    [TestCase("/Home/Privacy")]
    [TestCase("/Home/Safety")]
    [TestCase("/Home/Terms")]
    [TestCase("/Home/Credits")]
    public async Task InfoPages_AreOpenToAnonymousVisitors(string url)
    {
        var response = await factory.NewClient().GetAsync(url);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        var html = await response.Content.ReadAsStringAsync();
        Assert.That(html, Does.Not.Contain("nationwide").IgnoreCase);
    }

    [TestCase("/Home/Privacy")]
    [TestCase("/Home/Safety")]
    [TestCase("/Home/Terms")]
    [TestCase("/Home/Credits")]
    public async Task LegalPages_ShareTheTabNav(string url)
    {
        var html = await factory.NewClient().GetStringAsync(url);

        Assert.That(html, Does.Contain("aria-label=\"Legal pages\""));
        Assert.That(html, Does.Contain("aria-current=\"page\""));
        Assert.That(html, Does.Contain("href=\"/Home/Terms\""));
    }

    [Test]
    public async Task Credits_ListsEveryPhoto_AndEachPhotoIsServed()
    {
        var client = factory.NewClient();
        var html = await client.GetStringAsync("/Home/Credits");

        foreach (var photo in Dugtong.Helpers.Photos.All)
        {
            Assert.That(html, Does.Contain($"id=\"photo-{photo.Key}\""));
            Assert.That(html, Does.Contain(System.Net.WebUtility.HtmlEncode(photo.Artist)));
            Assert.That(html, Does.Contain(photo.License));
            var image = await client.GetAsync($"/img/photos/{photo.File}");
            Assert.That(image.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        }
    }

    [Test]
    public async Task Landing_RendersTheAmbulanceSceneAndServesItsModules()
    {
        var client = factory.NewClient();
        var html = await client.GetStringAsync("/");

        Assert.That(html, Does.Contain("data-ambulance-showcase"));
        Assert.That(html, Does.Contain("src=\"/js/ambulance-hero.js"));

        foreach (var module in new[]
        {
            "/js/ambulance-hero.js",
            "/js/ambulance/viewer.js",
            "/js/ambulance/model.js",
            "/js/ambulance/scenery.js",
            "/lib/three/0.187.0/three.module.min.js",
            "/lib/three/0.187.0/three.core.js"
        })
        {
            using var response = await client.GetAsync(module);
            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK));
            Assert.That(response.Content.Headers.ContentType?.MediaType, Is.EqualTo("text/javascript"));
        }
    }

    [TestCase("/")]
    [TestCase("/Home/Help")]
    [TestCase("/Identity/Account/Login")]
    public async Task EveryPage_HasHotlinesAndThemeToggle_AndSetsTheThemeBeforeStyles(string url)
    {
        var html = await factory.NewClient().GetStringAsync(url);

        Assert.That(html, Does.Contain("data-theme-toggle"));
        Assert.That(html, Does.Contain("href=\"tel:911\""));
        Assert.That(html, Does.Contain("href=\"tel:143\""));
        var themeScript = html.IndexOf("localStorage.getItem(\"dug-theme\")", StringComparison.Ordinal);
        var firstStylesheet = html.IndexOf("rel=\"stylesheet\"", StringComparison.Ordinal);
        Assert.That(themeScript > 0 && themeScript < firstStylesheet, Is.True, "The theme must be set before the stylesheets load.");
    }

    [Test]
    public async Task Help_WithoutSupportEmail_LinksToTheDefaultTeamInbox()
    {
        var html = await factory.NewClient().GetStringAsync("/Home/Help");

        Assert.That(html, Does.Contain("id=\"myths\""));
        Assert.That(html, Does.Contain("id=\"contact\""));
        Assert.That(html, Does.Contain("https://mail.google.com/mail/?view=cm&amp;fs=1&amp;to=dugtongph%40gmail.com"));
        Assert.That(html, Does.Not.Contain("mailto:"));
    }

    [Test]
    public async Task Help_WithSupportEmail_ShowsIt()
    {
        using var configured = factory.WithWebHostBuilder(b => b.UseSetting("Support:Email", "help-desk@example.test"));
        var client = configured.CreateClient(new Microsoft.AspNetCore.Mvc.Testing.WebApplicationFactoryClientOptions { AllowAutoRedirect = false });

        var html = await client.GetStringAsync("/Home/Help");

        Assert.That(html, Does.Contain("mailto:help-desk@example.test"));
        Assert.That(html, Does.Not.Contain("Contact your DUG+ONG administrator"));
    }

    [Test]
    public async Task Compatibility_ShowsTheMatrixAndTheExplorer()
    {
        var html = await factory.NewClient().GetStringAsync("/Home/Compatibility?type=BPositive");

        Assert.That(System.Net.WebUtility.HtmlDecode(html), Does.Contain("B+ cannot give to A+"));
        Assert.That(html, Does.Contain("<tr data-row=\"BPositive\" class=\"is-selected\">"));
        Assert.That(html, Does.Contain("data-type=\"BPositive\" aria-current=\"true\""));
    }
}
