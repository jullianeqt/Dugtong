using System.Net;
using Dugtong.Models.Enums;
using Dugtong.Tests.Infrastructure;

namespace Dugtong.Tests.Integration;

/// <summary>Public pages: open to anonymous visitors, real aggregate data only, no personal data.</summary>
public sealed class PublicPagesHttpTests(DugtongWebFactory factory) : IClassFixture<DugtongWebFactory>
{
    [Fact]
    public async Task Landing_ShowsAggregateStats_ButNoPersonalData()
    {
        var donor = await factory.CreateUserAsync(BloodType.ABNegative, fullName: "Landing Privatename", phone: "09170001111");
        await factory.CreateRequestAsync(donor, hospital: "Landing Secret Hospital");

        var html = await factory.NewClient().GetStringAsync("/");

        Assert.Contains("id=\"how-it-works\"", html);
        Assert.Contains("Verified donors", html);
        Assert.Contains("Open requests", html);
        Assert.Contains("Donations completed", html);
        Assert.DoesNotContain("Landing Privatename", html);
        Assert.DoesNotContain("09170001111", html);
        Assert.DoesNotContain(donor.Email, html);
        Assert.DoesNotContain("Landing Secret Hospital", html);
        Assert.DoesNotContain("nationwide", html, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Landing_ExplorerSelectionWorksWithoutJavaScript()
    {
        var html = await factory.NewClient().GetStringAsync("/?type=ONegative");

        Assert.Contains("data-type=\"ONegative\" aria-current=\"true\"", html);
        Assert.Contains("data-compat=", html);
    }

    [Fact]
    public async Task Landing_SignedInUser_IsSentToTheDashboard()
    {
        var client = await factory.LoginAsync(await factory.CreateUserAsync());

        var response = await client.GetAsync("/");

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Contains("/Dashboard", response.Headers.Location!.OriginalString);
    }

    [Theory]
    [InlineData("/Home/Help")]
    [InlineData("/Home/Eligibility")]
    [InlineData("/Home/Privacy")]
    [InlineData("/Home/Safety")]
    [InlineData("/Home/Terms")]
    [InlineData("/Home/Credits")]
    public async Task InfoPages_AreOpenToAnonymousVisitors(string url)
    {
        var response = await factory.NewClient().GetAsync(url);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var html = await response.Content.ReadAsStringAsync();
        Assert.DoesNotContain("nationwide", html, StringComparison.OrdinalIgnoreCase);
    }

    [Theory]
    [InlineData("/Home/Privacy")]
    [InlineData("/Home/Safety")]
    [InlineData("/Home/Terms")]
    [InlineData("/Home/Credits")]
    public async Task LegalPages_ShareTheTabNav(string url)
    {
        var html = await factory.NewClient().GetStringAsync(url);

        Assert.Contains("aria-label=\"Legal pages\"", html);
        Assert.Contains("aria-current=\"page\"", html);
        Assert.Contains("href=\"/Home/Terms\"", html);
    }

    [Fact]
    public async Task Credits_ListsEveryPhoto_AndEachPhotoIsServed()
    {
        var client = factory.NewClient();
        var html = await client.GetStringAsync("/Home/Credits");

        foreach (var photo in Dugtong.Helpers.Photos.All)
        {
            Assert.Contains($"id=\"photo-{photo.Key}\"", html);
            Assert.Contains(System.Net.WebUtility.HtmlEncode(photo.Artist), html);
            Assert.Contains(photo.License, html);
            var image = await client.GetAsync($"/img/photos/{photo.File}");
            Assert.Equal(HttpStatusCode.OK, image.StatusCode);
        }
    }

    [Fact]
    public async Task Landing_ShowsTheAnimatedHeroIllustration()
    {
        var client = factory.NewClient();
        var html = await client.GetStringAsync("/");

        Assert.Contains("/img/illustrations/landing-bayanihan.svg", html);
        var svg = await client.GetAsync("/img/illustrations/landing-bayanihan.svg");
        Assert.Equal(HttpStatusCode.OK, svg.StatusCode);
        Assert.Equal("image/svg+xml", svg.Content.Headers.ContentType?.MediaType);
    }

    [Theory]
    [InlineData("/")]
    [InlineData("/Home/Help")]
    [InlineData("/Identity/Account/Login")]
    public async Task EveryPage_HasTheThemeToggle_AndSetsTheThemeBeforeStyles(string url)
    {
        var html = await factory.NewClient().GetStringAsync(url);

        Assert.Contains("data-theme-toggle", html);
        var themeScript = html.IndexOf("localStorage.getItem(\"dug-theme\")", StringComparison.Ordinal);
        var firstStylesheet = html.IndexOf("rel=\"stylesheet\"", StringComparison.Ordinal);
        Assert.True(themeScript > 0 && themeScript < firstStylesheet, "The theme must be set before the stylesheets load.");
    }

    [Fact]
    public async Task Help_WithoutSupportEmail_PointsToTheAdministrator()
    {
        var html = await factory.NewClient().GetStringAsync("/Home/Help");

        Assert.Contains("id=\"myths\"", html);
        Assert.Contains("id=\"contact\"", html);
        Assert.Contains("Contact your DUG+ONG administrator", html);
        Assert.DoesNotContain("mailto:", html);
    }

    [Fact]
    public async Task Help_WithSupportEmail_ShowsIt()
    {
        using var configured = factory.WithWebHostBuilder(b => b.UseSetting("Support:Email", "help-desk@example.test"));
        var client = configured.CreateClient(new Microsoft.AspNetCore.Mvc.Testing.WebApplicationFactoryClientOptions { AllowAutoRedirect = false });

        var html = await client.GetStringAsync("/Home/Help");

        Assert.Contains("mailto:help-desk@example.test", html);
        Assert.DoesNotContain("Contact your DUG+ONG administrator", html);
    }

    [Fact]
    public async Task Compatibility_ShowsTheMatrixAndTheExplorer()
    {
        var html = await factory.NewClient().GetStringAsync("/Home/Compatibility?type=BPositive");

        Assert.Contains("B+ cannot give to A+", System.Net.WebUtility.HtmlDecode(html));
        Assert.Contains("<tr data-row=\"BPositive\" class=\"is-selected\">", html);
        Assert.Contains("data-type=\"BPositive\" aria-current=\"true\"", html);
    }
}
