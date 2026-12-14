using System.Net;
using Dugtong.Models.Enums;
using Dugtong.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace Dugtong.Tests.Integration;

/// <summary>Contact/location disclosure in rendered HTML (I24) and the accept-to-complete flow (I18-I22).</summary>
public sealed class DisclosureHttpTests
{
    private static DugtongWebFactory factory = null!;

    [OneTimeSetUp]
    public static void StartFactory() => factory = new DugtongWebFactory();

    [OneTimeTearDown]
    public static void StopFactory() => factory.Dispose();

    private const string Phone = "09175550199";
    private const string Name = "Disclosure Donorperson";
    private const string Lat = "14.55555", Lng = "121.04444";

    private sealed record Scenario(TestUser Owner, TestUser Donor, TestUser Stranger, TestUser Admin, int RequestId);

    private async Task<Scenario> ArrangeAsync(BloodType request = BloodType.APositive, int units = 2)
    {
        var owner = await factory.CreateUserAsync(request);
        var donor = await factory.CreateUserAsync(BloodType.ONegative, lat: 14.55555m, lng: 121.04444m, phone: Phone, fullName: Name);
        var stranger = await factory.CreateUserAsync(BloodType.ONegative, phone: "09175550777", fullName: "Other Bystander");
        var admin = await factory.CreateUserAsync(admin: true, verification: null);
        var id = await factory.CreateRequestAsync(owner, request, units: units);
        return new Scenario(owner, donor, stranger, admin, id);
    }

    private static void AssertNoDonorDetails(string html)
    {
        Assert.That(html, Does.Not.Contain(Phone));
        Assert.That(html, Does.Not.Contain(Name));
        Assert.That(html, Does.Not.Contain(Lat));
        Assert.That(html, Does.Not.Contain(Lng));
    }

    [Test] // I24
    public async Task BeforeAccept_NobodyAtAllSeesContactOrLocation()
    {
        var s = await ArrangeAsync();

        foreach (var user in new[] { s.Owner, s.Donor, s.Stranger })
            AssertNoDonorDetails(await (await factory.LoginAsync(user)).GetStringAsync($"/BloodRequest/Details/{s.RequestId}"));
        AssertNoDonorDetails(await (await factory.LoginAsync(s.Admin)).GetStringAsync($"/BloodRequest/Details/{s.RequestId}"));
    }

    [Test] // I24
    public async Task AfterAccept_OnlyOwnerAndAdminSeeContactAndPin_NotDonorOrStrangers()
    {
        var s = await ArrangeAsync();
        await factory.CreateResponseAsync(s.Donor, s.RequestId, ResponseStatus.Accepted);
        var other = await factory.CreateUserAsync(BloodType.APositive, phone: "09175550888", fullName: "Third Bystander");

        var ownerHtml = await (await factory.LoginAsync(s.Owner)).GetStringAsync($"/BloodRequest/Details/{s.RequestId}");
        var adminHtml = await (await factory.LoginAsync(s.Admin)).GetStringAsync($"/BloodRequest/Details/{s.RequestId}");

        foreach (var html in new[] { ownerHtml, adminHtml })
        {
            Assert.That(html, Does.Contain(Phone));
            Assert.That(html, Does.Contain(Name));
            Assert.That(html, Does.Contain(Lat));
        }

        // A second compatible donor, and a non-compatible user, never see the first donor's details.
        AssertNoDonorDetails(await (await factory.LoginAsync(s.Stranger)).GetStringAsync($"/BloodRequest/Details/{s.RequestId}"));
        Assert.That((await (await factory.LoginAsync(other)).GetAsync($"/BloodRequest/Details/{s.RequestId}")).StatusCode, Is.EqualTo(HttpStatusCode.OK));
        AssertNoDonorDetails(await (await factory.LoginAsync(other)).GetStringAsync($"/BloodRequest/Details/{s.RequestId}"));
    }

    [Test] // I24 (another requester's accepted donor)
    public async Task AnotherRequester_CannotSeeDonorOfSomeoneElsesRequest()
    {
        var s = await ArrangeAsync();
        await factory.CreateResponseAsync(s.Donor, s.RequestId, ResponseStatus.Accepted);
        var rival = await factory.CreateUserAsync(BloodType.BPositive);

        var response = await (await factory.LoginAsync(rival)).GetAsync($"/BloodRequest/Details/{s.RequestId}");

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.NotFound));
    }

    [Test] // I24: hidden again after cancel
    public async Task AfterCancel_ContactAndPinAreHiddenAgain()
    {
        var s = await ArrangeAsync();
        var responseId = await factory.CreateResponseAsync(s.Donor, s.RequestId, ResponseStatus.Accepted);
        var owner = await factory.LoginAsync(s.Owner);
        Assert.That(await owner.GetStringAsync($"/BloodRequest/Details/{s.RequestId}"), Does.Contain(Phone));

        var cancel = await DugtongWebFactory.PostAsync(owner, $"/DonationResponse/Cancel/{responseId}");

        Assert.That(cancel.StatusCode, Is.EqualTo(HttpStatusCode.Redirect));
        AssertNoDonorDetails(await owner.GetStringAsync($"/BloodRequest/Details/{s.RequestId}"));
    }

    [Test] // I24: declined shares nothing
    public async Task Decline_SharesNothing()
    {
        var s = await ArrangeAsync();
        await DugtongWebFactory.PostAsync(await factory.LoginAsync(s.Donor), $"/DonationResponse/Decline/{s.RequestId}");

        AssertNoDonorDetails(await (await factory.LoginAsync(s.Owner)).GetStringAsync($"/BloodRequest/Details/{s.RequestId}"));
    }

    [Test] // I18 + I19 + I20 + I21, end to end over HTTP, plus the cooldown consequence
    public async Task AcceptToComplete_Flow_HistoryOnlyWhenCompleted_AndCooldownFollows()
    {
        var s = await ArrangeAsync(units: 2);
        var donor = await factory.LoginAsync(s.Donor);
        var owner = await factory.LoginAsync(s.Owner);

        // I18: accept -> Matched
        await DugtongWebFactory.PostAsync(donor, $"/DonationResponse/Accept/{s.RequestId}", tokenPage: "/Donor/Requests");
        // I19: accept twice -> still one row
        await DugtongWebFactory.PostAsync(donor, $"/DonationResponse/Accept/{s.RequestId}", tokenPage: "/Donor/Requests");
        var responses = await factory.WithDbAsync(db => db.DonationResponses.Where(r => r.BloodRequestId == s.RequestId).ToListAsync());
        Assert.That(AssertEx.Single(responses).ResponseStatus, Is.EqualTo(ResponseStatus.Accepted));
        Assert.That(await RequestStatusAsync(s.RequestId), Is.EqualTo(RequestStatus.Matched));

        // I20: accepting creates no history
        Assert.That(await factory.WithDbAsync(db => db.DonationHistories.ToListAsync().ContinueWith(t => t.Result.Where(h => h.DonorProfileId == s.Donor.DonorProfileId).ToList())), Is.Empty);

        // I21: complete by the owner -> exactly one history row, Completed, "1 of 2"
        var date = DateOnly.FromDateTime(factory.LocalNow).ToString("yyyy-MM-dd");
        var complete = await DugtongWebFactory.PostAsync(owner, $"/DonationResponse/Complete/{responses[0].DonationResponseId}",
            new Dictionary<string, string> { ["DonationDate"] = date }, $"/BloodRequest/Details/{s.RequestId}");
        Assert.That(complete.StatusCode, Is.EqualTo(HttpStatusCode.Redirect));

        var history = await factory.WithDbAsync(db => db.DonationHistories.Where(h => h.DonorProfileId == s.Donor.DonorProfileId).ToListAsync());
        Assert.That(AssertEx.Single(history).BloodRequestId, Is.EqualTo(s.RequestId));
        Assert.That(await factory.WithDbAsync(db => db.DonationResponses.Where(r => r.BloodRequestId == s.RequestId).Select(r => r.ResponseStatus).SingleAsync()), Is.EqualTo(ResponseStatus.Completed));
        Assert.That(await owner.GetStringAsync($"/BloodRequest/Details/{s.RequestId}"), Does.Contain("1 of 2"));
        Assert.That(await RequestStatusAsync(s.RequestId), Is.Not.EqualTo(RequestStatus.Fulfilled)); // fulfil is manual

        // Cooldown now starts: the donor no longer sees open compatible requests.
        var other = await factory.CreateUserAsync(BloodType.APositive);
        await factory.CreateRequestAsync(other, BloodType.APositive, "After Donation Hospital");
        Assert.That(await donor.GetStringAsync("/Donor/Requests"), Does.Not.Contain("After Donation Hospital"));

        // Completing again does not add a second row.
        await DugtongWebFactory.PostAsync(owner, $"/DonationResponse/Complete/{responses[0].DonationResponseId}",
            new Dictionary<string, string> { ["DonationDate"] = date }, $"/BloodRequest/Details/{s.RequestId}");
        Assert.That(await factory.WithDbAsync(db => db.DonationHistories.Where(h => h.DonorProfileId == s.Donor.DonorProfileId).ToListAsync()), Has.Exactly(1).Items);
    }

    [Test] // I22
    public async Task Complete_ByNonOwner_Gets404_AndCreatesNoHistory_AdminMay()
    {
        var s = await ArrangeAsync();
        var responseId = await factory.CreateResponseAsync(s.Donor, s.RequestId, ResponseStatus.Accepted);
        var date = new Dictionary<string, string> { ["DonationDate"] = DateOnly.FromDateTime(factory.LocalNow).ToString("yyyy-MM-dd") };

        foreach (var intruder in new[] { s.Stranger, s.Donor })
        {
            var r = await DugtongWebFactory.PostAsync(await factory.LoginAsync(intruder), $"/DonationResponse/Complete/{responseId}", date);
            Assert.That(r.StatusCode, Is.EqualTo(HttpStatusCode.NotFound));
        }
        Assert.That(await factory.WithDbAsync(db => db.DonationHistories.Where(h => h.DonorProfileId == s.Donor.DonorProfileId).ToListAsync()), Is.Empty);

        var byAdmin = await DugtongWebFactory.PostAsync(await factory.LoginAsync(s.Admin), $"/DonationResponse/Complete/{responseId}", date, "/Admin");
        Assert.That(byAdmin.StatusCode, Is.EqualTo(HttpStatusCode.Redirect));
        Assert.That(await factory.WithDbAsync(db => db.DonationHistories.Where(h => h.DonorProfileId == s.Donor.DonorProfileId).ToListAsync()), Has.Exactly(1).Items);
    }

    [Test] // Positive control for the location tests: a valid Metro Manila location is saved.
    public async Task ValidLocation_IsSaved()
    {
        var donor = await factory.CreateUserAsync();
        var client = await factory.LoginAsync(donor);

        await DugtongWebFactory.PostAsync(client, "/Donor/Location",
            new Dictionary<string, string> { ["Latitude"] = "14.5547", ["Longitude"] = "121.0244" }, "/Donor/Dashboard");

        Assert.That(await factory.WithDbAsync(db => db.Users.Where(u => u.Id == donor.Id).Select(u => u.Latitude).SingleAsync()), Is.Not.Null);
    }

    private Task<RequestStatus> RequestStatusAsync(int id) =>
        factory.WithDbAsync(db => db.BloodRequests.Where(r => r.BloodRequestId == id).Select(r => r.Status).SingleAsync());
}
