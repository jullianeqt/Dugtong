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

    [Fact]
    public async Task Compatibility_ShowsTheMatrixAndTheExplorer()
    {
        var html = await factory.NewClient().GetStringAsync("/Home/Compatibility?type=BPositive");

        Assert.Contains("Not compatible", html);
        Assert.Contains("data-type=\"BPositive\" aria-current=\"true\"", html);
    }
}
