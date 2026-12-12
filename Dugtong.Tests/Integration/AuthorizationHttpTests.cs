using System.Net;
using Dugtong.Models.Enums;
using Dugtong.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace Dugtong.Tests.Integration;

/// <summary>Anonymous redirects, admin-only pages, antiforgery, document and request ownership (I23, I25, I26).</summary>
public sealed class AuthorizationHttpTests(DugtongWebFactory factory) : IClassFixture<DugtongWebFactory>
{
    [Theory]
    [InlineData("/Dashboard")]
    [InlineData("/Donor/Dashboard")]
    [InlineData("/Donor/Requests")]
    [InlineData("/BloodRequest/Dashboard")]
    [InlineData("/BloodRequest/Create")]
    [InlineData("/BloodRequest/Details/1")]
    [InlineData("/DonationHistory/Mine")]
    [InlineData("/Verification")]
    [InlineData("/Verification/Document/1")]
    [InlineData("/Admin")]
    [InlineData("/Admin/Users")]
    [InlineData("/Admin/Requests")]
    [InlineData("/Admin/Verifications")]
    [InlineData("/Admin/Document/1")]
    [InlineData("/Admin/BloodBanks")]
    [InlineData("/Admin/BloodBanks/New")]
    [InlineData("/Admin/BloodDrives")]
    [InlineData("/Admin/BloodDrives/New")]
    [InlineData("/Admin/Stories")]
    [InlineData("/Admin/Stories/New")]
    public async Task Anonymous_IsRedirectedToLogin(string url)
    {
        var response = await factory.NewClient().GetAsync(url);

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Contains("/Identity/Account/Login", response.Headers.Location!.OriginalString);
    }

    [Fact]
    public async Task Anonymous_CanOpenHomePage()
    {
        var response = await factory.NewClient().GetAsync("/");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Theory]
    [InlineData("/Identity/Account/Register")]
    [InlineData("/Identity/Account/Login")]
    public async Task Anonymous_CanOpenRegisterAndLogin(string url)
    {
        var response = await factory.NewClient().GetAsync(url);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Theory] // I26
    [InlineData("/Admin")]
    [InlineData("/Admin/Users")]
    [InlineData("/Admin/Requests")]
    [InlineData("/Admin/Verifications")]
    [InlineData("/Admin/Document/1")]
    [InlineData("/Admin/BloodBanks")]
    [InlineData("/Admin/BloodBanks/New")]
    [InlineData("/Admin/BloodDrives")]
    [InlineData("/Admin/BloodDrives/New")]
    [InlineData("/Admin/Stories")]
    [InlineData("/Admin/Stories/New")]
    public async Task AdminPages_AreForbiddenForOrdinaryUsers(string url)
    {
        var client = await factory.LoginAsync(await factory.CreateUserAsync());

        var response = await client.GetAsync(url);

        AssertDenied(response);
    }

    [Fact]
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
            Assert.Equal(HttpStatusCode.OK, (await client.GetAsync(url)).StatusCode);
    }

    [Fact]
    public async Task AdminPost_AsOrdinaryUser_IsDeniedAndChangesNothing()
    {
        var owner = await factory.CreateUserAsync();
        var id = await factory.CreateRequestAsync(owner);
        var client = await factory.LoginAsync(await factory.CreateUserAsync());

        var response = await DugtongWebFactory.PostAsync(client, $"/Admin/Requests/{id}/Remove");

        AssertDenied(response);
        Assert.Equal(RequestStatus.Open, await factory.WithDbAsync(db => db.BloodRequests.Where(r => r.BloodRequestId == id).Select(r => r.Status).SingleAsync()));
    }

    [Fact] // I26 (admin document) + I25 (owner/admin only)
    public async Task AdminDocument_IsServedOnlyToAdmins()
    {
        var owner = await factory.CreateUserAsync(verification: VerificationStatus.Pending);
        var docId = await factory.AddDocumentAsync(owner);

        var asOwner = await (await factory.LoginAsync(owner)).GetAsync($"/Admin/Document/{docId}");
        var admin = await factory.CreateUserAsync(admin: true, verification: null);
        var asAdmin = await (await factory.LoginAsync(admin)).GetAsync($"/Admin/Document/{docId}");

        AssertDenied(asOwner);
        Assert.Equal(HttpStatusCode.OK, asAdmin.StatusCode);
        Assert.Equal("image/png", asAdmin.Content.Headers.ContentType?.MediaType);
        Assert.Contains("nosniff", asAdmin.Headers.GetValues("X-Content-Type-Options"));
    }

    [Fact] // I25
    public async Task VerificationDocument_OwnerAndAdminCanOpen_OthersGet404()
    {
        var owner = await factory.CreateUserAsync(verification: VerificationStatus.Pending);
        var docId = await factory.AddDocumentAsync(owner);
        var stranger = await factory.CreateUserAsync();
        var admin = await factory.CreateUserAsync(admin: true, verification: null);

        Assert.Equal(HttpStatusCode.OK, (await (await factory.LoginAsync(owner)).GetAsync($"/Verification/Document/{docId}")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await (await factory.LoginAsync(admin)).GetAsync($"/Verification/Document/{docId}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await (await factory.LoginAsync(stranger)).GetAsync($"/Verification/Document/{docId}")).StatusCode);
    }

    [Fact] // I25: the file is not reachable as a static asset either
    public async Task UploadFolder_IsNotServedAsStaticFiles()
    {
        var owner = await factory.CreateUserAsync(verification: VerificationStatus.Pending);
        await factory.AddDocumentAsync(owner);
        var client = await factory.LoginAsync(owner);

        var response = await client.GetAsync("/App_Data/uploads/2026/11/anything.png");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact] // I23
    public async Task RequestDetails_NonOwnerWithIncompatibleBlood_Gets404()
    {
        var owner = await factory.CreateUserAsync(BloodType.APositive);
        var id = await factory.CreateRequestAsync(owner, BloodType.APositive);
        var stranger = await factory.CreateUserAsync(BloodType.BPositive);

        Assert.Equal(HttpStatusCode.NotFound, (await (await factory.LoginAsync(stranger)).GetAsync($"/BloodRequest/Details/{id}")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await (await factory.LoginAsync(owner)).GetAsync($"/BloodRequest/Details/{id}")).StatusCode);
    }

    [Fact] // I23
    public async Task RequestDetails_AdminCanOpen()
    {
        var owner = await factory.CreateUserAsync(BloodType.APositive);
        var id = await factory.CreateRequestAsync(owner);
        var admin = await factory.CreateUserAsync(admin: true, verification: null);

        Assert.Equal(HttpStatusCode.OK, (await (await factory.LoginAsync(admin)).GetAsync($"/BloodRequest/Details/{id}")).StatusCode);
    }

    [Fact]
    public async Task EditCancelFulfil_ByNonOwner_Get404_AndChangeNothing()
    {
        var owner = await factory.CreateUserAsync(BloodType.APositive);
        var id = await factory.CreateRequestAsync(owner);
        var stranger = await factory.LoginAsync(await factory.CreateUserAsync(BloodType.ONegative));

        Assert.Equal(HttpStatusCode.NotFound, (await stranger.GetAsync($"/BloodRequest/Edit/{id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await DugtongWebFactory.PostAsync(stranger, $"/BloodRequest/Cancel/{id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await DugtongWebFactory.PostAsync(stranger, $"/BloodRequest/Fulfil/{id}")).StatusCode);

        Assert.Equal(RequestStatus.Open, await factory.WithDbAsync(db => db.BloodRequests.Where(r => r.BloodRequestId == id).Select(r => r.Status).SingleAsync()));
    }

    [Fact]
    public async Task Fulfil_ByOwner_AndByAdmin_MarksFulfilled()
    {
        var owner = await factory.CreateUserAsync(BloodType.APositive);
        var byOwner = await factory.CreateRequestAsync(owner);
        var byAdmin = await factory.CreateRequestAsync(owner);
        var admin = await factory.CreateUserAsync(admin: true, verification: null);

        await DugtongWebFactory.PostAsync(await factory.LoginAsync(owner), $"/BloodRequest/Fulfil/{byOwner}");
        await DugtongWebFactory.PostAsync(await factory.LoginAsync(admin), $"/BloodRequest/Fulfil/{byAdmin}", tokenPage: "/Admin");

        var statuses = await factory.WithDbAsync(db => db.BloodRequests.Where(r => r.BloodRequestId == byOwner || r.BloodRequestId == byAdmin).Select(r => r.Status).ToListAsync());
        Assert.All(statuses, s => Assert.Equal(RequestStatus.Fulfilled, s));
    }

    [Fact]
    public async Task Posts_WithoutAntiforgeryToken_AreRejected()
    {
        var owner = await factory.CreateUserAsync(BloodType.APositive);
        var id = await factory.CreateRequestAsync(owner);
        var donor = await factory.CreateUserAsync(BloodType.ONegative);
        var client = await factory.LoginAsync(donor);

        var accept = await DugtongWebFactory.PostAsync(client, $"/DonationResponse/Accept/{id}", withToken: false);
        var mode = await DugtongWebFactory.PostAsync(client, "/AccountMode/Switch", withToken: false);

        Assert.Equal(HttpStatusCode.BadRequest, accept.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, mode.StatusCode);
        Assert.Empty(await factory.WithDbAsync(db => db.DonationResponses.Where(r => r.BloodRequestId == id).ToListAsync()));
    }

    private static void AssertDenied(HttpResponseMessage response)
    {
        var denied = response.StatusCode == HttpStatusCode.Forbidden
            || (response.StatusCode == HttpStatusCode.Redirect
                && response.Headers.Location!.OriginalString.Contains("AccessDenied", StringComparison.OrdinalIgnoreCase));
        Assert.True(denied, $"Expected 403 or AccessDenied redirect, got {(int)response.StatusCode} {response.Headers.Location}");
    }
}
