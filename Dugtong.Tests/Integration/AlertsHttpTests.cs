using System.Net;
using Dugtong.Models.Enums;
using Dugtong.Tests.Infrastructure;

namespace Dugtong.Tests.Integration;

public sealed class AlertsHttpTests
{
    private static DugtongWebFactory factory = null!;

    [OneTimeSetUp]
    public static void StartFactory() => factory = new DugtongWebFactory();

    [OneTimeTearDown]
    public static void StopFactory() => factory.Dispose();

    [Test]
    public async Task Anonymous_IsRedirectedToLogin()
    {
        var response = await factory.NewClient().GetAsync("/Alerts");

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Redirect));
        Assert.That(response.Headers.Location!.OriginalString, Does.Contain("/Identity/Account/Login"));
    }

    [Test]
    public async Task SignedInUser_SeesAlerts_AndBellRendersOnlyANumber()
    {
        var requester = await factory.CreateUserAsync(BloodType.APositive, phone: "09175550101", fullName: "Alerts Requester");
        var donor = await factory.CreateUserAsync(BloodType.ONegative, phone: "09175550102", fullName: "Alerts Donor");
        var requestId = await factory.CreateRequestAsync(requester, BloodType.APositive, "Alerts Hospital", status: RequestStatus.Matched);
        await factory.CreateResponseAsync(donor, requestId, ResponseStatus.Accepted);

        var client = await factory.LoginAsync(requester);
        var html = await client.GetStringAsync("/Alerts");
        var other = await client.GetStringAsync("/Alerts?filter=account");

        Assert.That(html, Does.Contain("A donor accepted your request"));
        Assert.That(other, Does.Not.Contain("A donor accepted your request"));
        Assert.That(html, Does.Contain("nav-count"));
        Assert.That(html, Does.Not.Contain("09175550102"));
        Assert.That(html, Does.Not.Contain("Alerts Donor"));
    }

    [Test]
    public async Task UserWithNoActivity_SeesEmptyState()
    {
        var user = await factory.CreateUserAsync(verification: null);
        var client = await factory.LoginAsync(user);

        var response = await client.GetAsync("/Alerts");

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        Assert.That(await response.Content.ReadAsStringAsync(), Does.Contain("all caught up"));
    }

    [Test]
    public async Task Admin_IsForbiddenFromAlerts()
    {
        var admin = await factory.CreateUserAsync(admin: true);
        var client = await factory.LoginAsync(admin);

        var response = await client.GetAsync("/Alerts");

        Assert.That(response.StatusCode is HttpStatusCode.Forbidden or HttpStatusCode.Redirect, Is.True);
    }
}
