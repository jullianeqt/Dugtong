using System.Net;
using Dugtong.Models.Enums;
using Dugtong.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace Dugtong.Tests.Integration;

/// <summary>Anonymous redirects, admin-only pages, antiforgery, document and request ownership (I23, I25, I26).</summary>
public sealed class AuthorizationHttpTests
{
    private static DugtongWebFactory factory = null!;

    [OneTimeSetUp]
    public static void StartFactory() => factory = new DugtongWebFactory();

    [OneTimeTearDown]
    public static void StopFactory() => factory.Dispose();

    [TestCase("/Dashboard")]
    [TestCase("/Donor/Dashboard")]
    [TestCase("/Donor/Requests")]
    [TestCase("/BloodRequest/Dashboard")]
    [TestCase("/BloodRequest/Create")]
    [TestCase("/BloodRequest/Details/1")]
    [TestCase("/DonationHistory/Mine")]
    [TestCase("/Verification")]
    [TestCase("/Verification/Document/1")]
    [TestCase("/Admin")]
    [TestCase("/Admin/Users")]
    [TestCase("/Admin/Requests")]
    [TestCase("/Admin/Verifications")]
    [TestCase("/Admin/Document/1")]
    [TestCase("/Admin/BloodBanks")]
    [TestCase("/Admin/BloodBanks/New")]
    [TestCase("/Admin/BloodDrives")]
    [TestCase("/Admin/BloodDrives/New")]
    [TestCase("/Admin/Stories")]
    [TestCase("/Admin/Stories/New")]
    public async Task Anonymous_IsRedirectedToLogin(string url)
    {
        var response = await factory.NewClient().GetAsync(url);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Redirect));
        Assert.That(response.Headers.Location!.OriginalString, Does.Contain("/Identity/Account/Login"));
    }

    [Test]
    public async Task Anonymous_CanOpenHomePage()
    {
        var response = await factory.NewClient().GetAsync("/");
        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK));
    }

    [TestCase("/Identity/Account/Register")]
    [TestCase("/Identity/Account/Login")]
    public async Task Anonymous_CanOpenRegisterAndLogin(string url)
    {
        var response = await factory.NewClient().GetAsync(url);
        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK));
    }

    // I26
    [TestCase("/Admin")]
    [TestCase("/Admin/Users")]
    [TestCase("/Admin/Requests")]
    [TestCase("/Admin/Verifications")]
    [TestCase("/Admin/Document/1")]
    [TestCase("/Admin/BloodBanks")]
    [TestCase("/Admin/BloodBanks/New")]
    [TestCase("/Admin/BloodDrives")]
    [TestCase("/Admin/BloodDrives/New")]
    [TestCase("/Admin/Stories")]
    [TestCase("/Admin/Stories/New")]
    public async Task AdminPages_AreForbiddenForOrdinaryUsers(string url)
    {
        var client = await factory.LoginAsync(await factory.CreateUserAsync());

        var response = await client.GetAsync(url);

        AssertDenied(response);
    }

    [Test]
    public async Task AdminPages_OpenForAdmins()
    {
        var admin = await factory.CreateUserAsync(admin: true, verification: null);
        var client = await factory.LoginAsync(admin);

        foreach (var url in new[]
        {
            "/Admin", "/Admin/Users", "/Admin/Requests", "/Admin/Verifications",
            "/Admin/BloodBanks", "/Admin/BloodBanks/New", "/Admin/BloodDrives", "/Admin/BloodDrives/New",
            "/Admin/Stories", "/Admin/Stories/New",
        })
            Assert.That((await client.GetAsync(url)).StatusCode, Is.EqualTo(HttpStatusCode.OK));
    }

    [Test]
    public async Task AdminPost_AsOrdinaryUser_IsDeniedAndChangesNothing()
    {
        var owner = await factory.CreateUserAsync();
        var id = await factory.CreateRequestAsync(owner);
        var client = await factory.LoginAsync(await factory.CreateUserAsync());

        var response = await DugtongWebFactory.PostAsync(client, $"/Admin/Requests/{id}/Remove");

        AssertDenied(response);
        Assert.That(await factory.WithDbAsync(db => db.BloodRequests.Where(r => r.BloodRequestId == id).Select(r => r.Status).SingleAsync()), Is.EqualTo(RequestStatus.Open));
    }

    [Test] // I26 (admin document) + I25 (owner/admin only)
    public async Task AdminDocument_IsServedOnlyToAdmins()
    {
        var owner = await factory.CreateUserAsync(verification: VerificationStatus.Pending);
        var docId = await factory.AddDocumentAsync(owner);

        var asOwner = await (await factory.LoginAsync(owner)).GetAsync($"/Admin/Document/{docId}");
        var admin = await factory.CreateUserAsync(admin: true, verification: null);
        var asAdmin = await (await factory.LoginAsync(admin)).GetAsync($"/Admin/Document/{docId}");

        AssertDenied(asOwner);
        Assert.That(asAdmin.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        Assert.That(asAdmin.Content.Headers.ContentType?.MediaType, Is.EqualTo("image/png"));
        Assert.That(asAdmin.Headers.GetValues("X-Content-Type-Options"), Does.Contain("nosniff"));
    }

    [Test] // I25
    public async Task VerificationDocument_OwnerAndAdminCanOpen_OthersGet404()
    {
        var owner = await factory.CreateUserAsync(verification: VerificationStatus.Pending);
        var docId = await factory.AddDocumentAsync(owner);
        var stranger = await factory.CreateUserAsync();
        var admin = await factory.CreateUserAsync(admin: true, verification: null);

        Assert.That((await (await factory.LoginAsync(owner)).GetAsync($"/Verification/Document/{docId}")).StatusCode, Is.EqualTo(HttpStatusCode.OK));
        Assert.That((await (await factory.LoginAsync(admin)).GetAsync($"/Verification/Document/{docId}")).StatusCode, Is.EqualTo(HttpStatusCode.OK));
        Assert.That((await (await factory.LoginAsync(stranger)).GetAsync($"/Verification/Document/{docId}")).StatusCode, Is.EqualTo(HttpStatusCode.NotFound));
    }

    [Test] // I25: the file is not reachable as a static asset either
    public async Task UploadFolder_IsNotServedAsStaticFiles()
    {
        var owner = await factory.CreateUserAsync(verification: VerificationStatus.Pending);
        await factory.AddDocumentAsync(owner);
        var client = await factory.LoginAsync(owner);

        var response = await client.GetAsync("/App_Data/uploads/2026/11/anything.png");

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.NotFound));
    }

    [Test] // I23
    public async Task RequestDetails_NonOwnerWithIncompatibleBlood_Gets404()
    {
        var owner = await factory.CreateUserAsync(BloodType.APositive);
        var id = await factory.CreateRequestAsync(owner, BloodType.APositive);
        var stranger = await factory.CreateUserAsync(BloodType.BPositive);

        Assert.That((await (await factory.LoginAsync(stranger)).GetAsync($"/BloodRequest/Details/{id}")).StatusCode, Is.EqualTo(HttpStatusCode.NotFound));
        Assert.That((await (await factory.LoginAsync(owner)).GetAsync($"/BloodRequest/Details/{id}")).StatusCode, Is.EqualTo(HttpStatusCode.OK));
    }

    [Test] // I23
    public async Task RequestDetails_AdminCanOpen()
    {
        var owner = await factory.CreateUserAsync(BloodType.APositive);
        var id = await factory.CreateRequestAsync(owner);
        var admin = await factory.CreateUserAsync(admin: true, verification: null);

        Assert.That((await (await factory.LoginAsync(admin)).GetAsync($"/BloodRequest/Details/{id}")).StatusCode, Is.EqualTo(HttpStatusCode.OK));
    }

    [Test]
    public async Task EditCancelFulfil_ByNonOwner_Get404_AndChangeNothing()
    {
        var owner = await factory.CreateUserAsync(BloodType.APositive);
        var id = await factory.CreateRequestAsync(owner);
        var stranger = await factory.LoginAsync(await factory.CreateUserAsync(BloodType.ONegative));

        Assert.That((await stranger.GetAsync($"/BloodRequest/Edit/{id}")).StatusCode, Is.EqualTo(HttpStatusCode.NotFound));
        Assert.That((await DugtongWebFactory.PostAsync(stranger, $"/BloodRequest/Cancel/{id}")).StatusCode, Is.EqualTo(HttpStatusCode.NotFound));
        Assert.That((await DugtongWebFactory.PostAsync(stranger, $"/BloodRequest/Fulfil/{id}")).StatusCode, Is.EqualTo(HttpStatusCode.NotFound));

        Assert.That(await factory.WithDbAsync(db => db.BloodRequests.Where(r => r.BloodRequestId == id).Select(r => r.Status).SingleAsync()), Is.EqualTo(RequestStatus.Open));
    }

    [Test]
    public async Task Fulfil_ByOwner_AndByAdmin_MarksFulfilled()
    {
        var owner = await factory.CreateUserAsync(BloodType.APositive);
        var byOwner = await factory.CreateRequestAsync(owner);
        var byAdmin = await factory.CreateRequestAsync(owner);
        var admin = await factory.CreateUserAsync(admin: true, verification: null);

        await DugtongWebFactory.PostAsync(await factory.LoginAsync(owner), $"/BloodRequest/Fulfil/{byOwner}");
        await DugtongWebFactory.PostAsync(await factory.LoginAsync(admin), $"/BloodRequest/Fulfil/{byAdmin}", tokenPage: "/Admin");

        var statuses = await factory.WithDbAsync(db => db.BloodRequests.Where(r => r.BloodRequestId == byOwner || r.BloodRequestId == byAdmin).Select(r => r.Status).ToListAsync());
        AssertEx.All(statuses, s => Assert.That(s, Is.EqualTo(RequestStatus.Fulfilled)));
    }

    [Test]
    public async Task Posts_WithoutAntiforgeryToken_AreRejected()
    {
        var owner = await factory.CreateUserAsync(BloodType.APositive);
        var id = await factory.CreateRequestAsync(owner);
        var donor = await factory.CreateUserAsync(BloodType.ONegative);
        var client = await factory.LoginAsync(donor);

        var accept = await DugtongWebFactory.PostAsync(client, $"/DonationResponse/Accept/{id}", withToken: false);
        var mode = await DugtongWebFactory.PostAsync(client, "/AccountMode/Switch", withToken: false);

        Assert.That(accept.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest));
        Assert.That(mode.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest));
        Assert.That(await factory.WithDbAsync(db => db.DonationResponses.Where(r => r.BloodRequestId == id).ToListAsync()), Is.Empty);
    }

    private static void AssertDenied(HttpResponseMessage response)
    {
        var denied = response.StatusCode == HttpStatusCode.Forbidden
            || (response.StatusCode == HttpStatusCode.Redirect
                && response.Headers.Location!.OriginalString.Contains("AccessDenied", StringComparison.OrdinalIgnoreCase));
        Assert.That(denied, Is.True, $"Expected 403 or AccessDenied redirect, got {(int)response.StatusCode} {response.Headers.Location}");
    }
}
