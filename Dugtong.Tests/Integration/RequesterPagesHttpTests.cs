using System.Net;
using Dugtong.Models.Enums;
using Dugtong.Tests.Infrastructure;

namespace Dugtong.Tests.Integration;

/// <summary>Requester pages over HTTP: dashboard status tabs, details redirects.</summary>
public sealed class RequesterPagesHttpTests
{
    private static DugtongWebFactory factory = null!;

    [OneTimeSetUp]
    public static void StartFactory() => factory = new DugtongWebFactory();

    [OneTimeTearDown]
    public static void StopFactory() => factory.Dispose();

    [Test]
    public async Task Dashboard_Tabs_FilterByStatus()
    {
        var owner = await factory.CreateUserAsync(BloodType.APositive);
        await factory.CreateRequestAsync(owner, hospital: "Tab Open Sample Hospital");
        await factory.CreateRequestAsync(owner, hospital: "Tab Fulfilled Sample Hospital", status: RequestStatus.Fulfilled);
        await factory.CreateRequestAsync(owner, hospital: "Tab Removed Sample Hospital", status: RequestStatus.Removed);
        var client = await factory.LoginAsync(owner);

        var all = await client.GetStringAsync("/BloodRequest/Dashboard");
        var active = await client.GetStringAsync("/BloodRequest/Dashboard?tab=active");
        var fulfilled = await client.GetStringAsync("/BloodRequest/Dashboard?tab=Fulfilled");
        var closed = await client.GetStringAsync("/BloodRequest/Dashboard?tab=closed");
        var junk = await client.GetStringAsync("/BloodRequest/Dashboard?tab=%3Cscript%3E");

        foreach (var html in new[] { all, junk })
        {
            Assert.That(html, Does.Contain("Tab Open Sample Hospital"));
            Assert.That(html, Does.Contain("Tab Fulfilled Sample Hospital"));
            Assert.That(html, Does.Contain("Tab Removed Sample Hospital"));
        }

        Assert.That(active, Does.Contain("Tab Open Sample Hospital"));
        Assert.That(active, Does.Not.Contain("Tab Fulfilled Sample Hospital"));

        Assert.That(fulfilled, Does.Contain("Tab Fulfilled Sample Hospital"));
        Assert.That(fulfilled, Does.Not.Contain("Tab Open Sample Hospital"));
        Assert.That(fulfilled, Does.Not.Contain("Tab Removed Sample Hospital"));

        Assert.That(closed, Does.Contain("Tab Removed Sample Hospital"));
        Assert.That(closed, Does.Not.Contain("Tab Open Sample Hospital"));
        Assert.That(junk.Split("<main")[1].Split("</main>")[0], Does.Not.Contain("<script>"));
    }

    [Test]
    public async Task Fulfil_FromDetails_ReturnsToDetails_AndAdminFallsBackToDetails()
    {
        var owner = await factory.CreateUserAsync(BloodType.APositive);
        var mine = await factory.CreateRequestAsync(owner);
        var byAdmin = await factory.CreateRequestAsync(owner);
        var admin = await factory.LoginAsync(await factory.CreateUserAsync(verification: null, admin: true));

        var ownerPost = await DugtongWebFactory.PostAsync(await factory.LoginAsync(owner), $"/BloodRequest/Fulfil/{mine}",
            new Dictionary<string, string> { ["returnUrl"] = $"/BloodRequest/Details/{mine}" }, tokenPage: "/BloodRequest/Dashboard");
        var adminPost = await DugtongWebFactory.PostAsync(admin, $"/BloodRequest/Fulfil/{byAdmin}", tokenPage: "/Admin");
        var offsite = await DugtongWebFactory.PostAsync(await factory.LoginAsync(owner), $"/BloodRequest/Cancel/{mine}",
            new Dictionary<string, string> { ["returnUrl"] = "https://example.com/" }, tokenPage: "/BloodRequest/Dashboard");

        Assert.That(ownerPost.Headers.Location!.OriginalString, Is.EqualTo($"/BloodRequest/Details/{mine}"));
        Assert.That(adminPost.Headers.Location!.OriginalString, Is.EqualTo($"/BloodRequest/Details/{byAdmin}"));
        Assert.That(offsite.StatusCode, Is.EqualTo(HttpStatusCode.Redirect));
        Assert.That(offsite.Headers.Location!.OriginalString, Is.EqualTo("/BloodRequest/Dashboard"));
    }

    [Test]
    public async Task Details_Owner_SeesBloodBankTipAndPrivacyNote()
    {
        var owner = await factory.CreateUserAsync(BloodType.APositive);
        var id = await factory.CreateRequestAsync(owner, hospital: "Tip Sample Hospital");

        var html = await (await factory.LoginAsync(owner)).GetStringAsync($"/BloodRequest/Details/{id}");

        Assert.That(html, Does.Contain("Tip Sample Hospital"));
        Assert.That(html, Does.Contain("Call the hospital blood bank first"));
        Assert.That(html, Does.Contain("Contact details are shared only after a donor accepts"));
        Assert.That(html, Does.Contain("0 of 2 units completed"));
    }
}
