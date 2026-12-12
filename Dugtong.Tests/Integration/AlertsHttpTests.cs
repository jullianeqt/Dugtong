using System.Net;
using Dugtong.Models.Enums;
using Dugtong.Tests.Infrastructure;

namespace Dugtong.Tests.Integration;

public sealed class AlertsHttpTests(DugtongWebFactory factory) : IClassFixture<DugtongWebFactory>
{
    [Fact]
    public async Task Anonymous_IsRedirectedToLogin()
    {
        var response = await factory.NewClient().GetAsync("/Alerts");

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Contains("/Identity/Account/Login", response.Headers.Location!.OriginalString);
    }

    [Fact]
    public async Task SignedInUser_SeesAlerts_AndBellRendersOnlyANumber()
    {
        var requester = await factory.CreateUserAsync(BloodType.APositive, phone: "09175550101", fullName: "Alerts Requester");
        var donor = await factory.CreateUserAsync(BloodType.ONegative, phone: "09175550102", fullName: "Alerts Donor");
        var requestId = await factory.CreateRequestAsync(requester, BloodType.APositive, "Alerts Hospital", status: RequestStatus.Matched);
        await factory.CreateResponseAsync(donor, requestId, ResponseStatus.Accepted);

        var client = await factory.LoginAsync(requester);
        var html = await client.GetStringAsync("/Alerts");
        var other = await client.GetStringAsync("/Alerts?filter=account");

        Assert.Contains("A donor accepted your request", html);
        Assert.DoesNotContain("A donor accepted your request", other);
        Assert.Contains("nav-count", html);
        Assert.DoesNotContain("09175550102", html);
        Assert.DoesNotContain("Alerts Donor", html);
    }

    [Fact]
    public async Task UserWithNoActivity_SeesEmptyState()
    {
        var user = await factory.CreateUserAsync(verification: null);
        var client = await factory.LoginAsync(user);

        var response = await client.GetAsync("/Alerts");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("all caught up", await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Admin_IsForbiddenFromAlerts()
    {
        var admin = await factory.CreateUserAsync(admin: true);
        var client = await factory.LoginAsync(admin);

        var response = await client.GetAsync("/Alerts");

        Assert.True(response.StatusCode is HttpStatusCode.Forbidden or HttpStatusCode.Redirect);
    }
}
