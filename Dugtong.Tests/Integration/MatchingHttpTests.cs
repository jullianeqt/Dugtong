using Dugtong.Models.Enums;
using Dugtong.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace Dugtong.Tests.Integration;

/// <summary>Compatibility matching, distance sorting, cooldown and expiry as rendered to a donor (I10-I15).</summary>
public sealed class MatchingHttpTests
{
    private static DugtongWebFactory factory = null!;

    [OneTimeSetUp]
    public static void StartFactory() => factory = new DugtongWebFactory();

    [OneTimeTearDown]
    public static void StopFactory() => factory.Dispose();

    // Donor sits at the Makati centroid area; "near" is ~1 km away, "far" ~5 km.
    private const decimal DonorLat = 14.5547m, DonorLng = 121.0244m;

    private async Task<(TestUser donor, HttpClient client)> DonorAsync(BloodType type = BloodType.ONegative, bool available = true)
    {
        var donor = await factory.CreateUserAsync(type, available: available, lat: DonorLat, lng: DonorLng);
        return (donor, await factory.LoginAsync(donor));
    }

    [Test] // I10 + I11
    public async Task OnlyCompatibleRequests_AreShown_WithExplanationAndDistance()
    {
        var requester = await factory.CreateUserAsync(BloodType.APositive);
        await factory.CreateRequestAsync(requester, BloodType.APositive, "I10 Compatible Hospital", 14.5637m, 121.0244m);
        await factory.CreateRequestAsync(requester, BloodType.OPositive, "I11 Incompatible Hospital", 14.5637m, 121.0244m); // O- can give to O+ too
        var (_, client) = await DonorAsync(BloodType.BPositive);
        var (_, oneg) = await DonorAsync(BloodType.ONegative);

        var bpos = await client.GetStringAsync("/Donor/Requests");
        var onegHtml = await oneg.GetStringAsync("/Donor/Requests");

        Assert.That(bpos, Does.Not.Contain("I10 Compatible Hospital"));         // B+ cannot give to A+
        Assert.That(bpos, Does.Not.Contain("I11 Incompatible Hospital"));       // B+ cannot give to O+
        Assert.That(onegHtml, Does.Contain("I10 Compatible Hospital"));
        Assert.That(onegHtml, Does.Contain("I11 Incompatible Hospital"));
        Assert.That(onegHtml, Does.Contain("compatible").IgnoreCase);
        Assert.That(onegHtml, Does.Contain(" km"));
    }

    [Test] // I14
    public async Task NearerCompatibleRequest_SortsBeforeFartherExactMatch()
    {
        var requester = await factory.CreateUserAsync(BloodType.APositive);
        await factory.CreateRequestAsync(requester, BloodType.OPositive, "I14 Far Exact Hospital", 14.6000m, 121.0244m);   // ~5 km, exact for O+
        await factory.CreateRequestAsync(requester, BloodType.APositive, "I14 Near Compatible Hospital", 14.5637m, 121.0244m); // ~1 km
        var (_, client) = await DonorAsync(BloodType.OPositive);

        var html = await client.GetStringAsync("/Donor/Requests");

        var near = html.IndexOf("I14 Near Compatible Hospital", StringComparison.Ordinal);
        var far = html.IndexOf("I14 Far Exact Hospital", StringComparison.Ordinal);
        Assert.That(near >= 0 && far >= 0, Is.True);
        Assert.That(near < far, Is.True, "Nearest request must be listed first.");
    }

    [Test] // I15
    public async Task EqualDistance_ExactTypeFirst_ThenUrgency()
    {
        var requester = await factory.CreateUserAsync(BloodType.APositive);
        await factory.CreateRequestAsync(requester, BloodType.APositive, "I15 Compatible Critical", 14.5637m, 121.0244m, urgency: Urgency.Critical);
        await factory.CreateRequestAsync(requester, BloodType.ONegative, "I15 Exact Normal", 14.5637m, 121.0244m, urgency: Urgency.Normal);
        var (_, client) = await DonorAsync(BloodType.ONegative);

        var html = await client.GetStringAsync("/Donor/Requests");

        Assert.That(html.IndexOf("I15 Exact Normal", StringComparison.Ordinal) < html.IndexOf("I15 Compatible Critical", StringComparison.Ordinal), Is.True);
    }

    [Test] // I12: unavailable donor
    public async Task UnavailableDonor_SeesNoRequests()
    {
        var requester = await factory.CreateUserAsync(BloodType.APositive);
        await factory.CreateRequestAsync(requester, BloodType.APositive, "I12 Unavailable Hospital");
        var (_, client) = await DonorAsync(available: false);

        Assert.That(await client.GetStringAsync("/Donor/Requests"), Does.Not.Contain("I12 Unavailable Hospital"));
    }

    // I12 + "expired requests never show as open"
    [TestCase(RequestStatus.Fulfilled)]
    [TestCase(RequestStatus.Removed)]
    [TestCase(RequestStatus.Expired)]
    public async Task ClosedRequests_AreNotShown(RequestStatus status)
    {
        var requester = await factory.CreateUserAsync(BloodType.APositive);
        var name = $"I12 Closed {status} Hospital";
        await factory.CreateRequestAsync(requester, BloodType.APositive, name, status: status);
        var (_, client) = await DonorAsync();

        Assert.That(await client.GetStringAsync("/Donor/Requests"), Does.Not.Contain(name));
    }

    [Test]
    public async Task PastDeadlineRequest_StillMarkedOpen_IsHiddenAndCannotBeAccepted()
    {
        var requester = await factory.CreateUserAsync(BloodType.APositive);
        var id = await factory.CreateRequestAsync(requester, BloodType.APositive, "Past Deadline Hospital", deadline: factory.LocalNow.AddHours(-1));
        var (donor, client) = await DonorAsync();

        var list = await client.GetStringAsync("/Donor/Requests");
        await DugtongWebFactory.PostAsync(client, $"/DonationResponse/Accept/{id}");

        Assert.That(list, Does.Not.Contain("Past Deadline Hospital"));
        Assert.That(await factory.WithDbAsync(db => db.DonationResponses.Where(r => r.BloodRequestId == id).ToListAsync()), Is.Empty);

        // The owner's dashboard applies expiry on read: it must never show the request as Open.
        var owner = await factory.LoginAsync(requester);
        var dashboard = await owner.GetStringAsync("/BloodRequest/Dashboard");
        Assert.That(await factory.WithDbAsync(db => db.BloodRequests.Where(r => r.BloodRequestId == id).Select(r => r.Status).SingleAsync()), Is.EqualTo(RequestStatus.Expired));
        Assert.That(dashboard, Does.Contain("Expired"));
    }

    [Test] // I12: cooldown
    public async Task DonorInCooldown_SeesNoRequests_ButCanStillPostOne()
    {
        var requester = await factory.CreateUserAsync(BloodType.APositive);
        await factory.CreateRequestAsync(requester, BloodType.APositive, "Cooldown Hospital");
        var (donor, client) = await DonorAsync();
        await factory.WithDbAsync(async db =>
        {
            db.DonationHistories.Add(new Dugtong.Models.DonationHistory
            {
                DonorProfileId = donor.DonorProfileId, DonationDate = DateOnly.FromDateTime(factory.LocalNow).AddMonths(-1),
                Hospital = "Sample", CreatedAt = factory.LocalNow,
            });
            await db.SaveChangesAsync();
        });

        Assert.That(await client.GetStringAsync("/Donor/Requests"), Does.Not.Contain("Cooldown Hospital"));
        Assert.That((await client.GetAsync("/BloodRequest/Create")).StatusCode, Is.EqualTo(System.Net.HttpStatusCode.OK)); // no requester cooldown
    }

    [Test] // I16: the requester's donor list carries no phone and no coordinates
    public async Task RequesterDonorList_HasNoPhoneNameOrCoordinates()
    {
        var requester = await factory.CreateUserAsync(BloodType.APositive);
        var id = await factory.CreateRequestAsync(requester, BloodType.APositive);
        var donor = await factory.CreateUserAsync(BloodType.ONegative, lat: 14.55555m, lng: 121.04444m,
            phone: "09175550123", fullName: "Secretive Donorperson", city: MetroManilaCity.Taguig);

        var html = await (await factory.LoginAsync(requester)).GetStringAsync($"/BloodRequest/Details/{id}");

        Assert.That(html, Does.Contain("Taguig"));
        Assert.That(html, Does.Not.Contain("09175550123"));
        Assert.That(html, Does.Not.Contain("Secretive Donorperson"));
        Assert.That(html, Does.Not.Contain("14.55555"));
        Assert.That(html, Does.Not.Contain("121.04444"));
    }

    // I17
    [TestCase("14.20", "121.00")]
    [TestCase("0", "0")]
    public async Task LocationOutsideMetroManila_IsRejected(string lat, string lng)
    {
        var donor = await factory.CreateUserAsync();
        var client = await factory.LoginAsync(donor);

        await DugtongWebFactory.PostAsync(client, "/Donor/Location", new Dictionary<string, string> { ["Latitude"] = lat, ["Longitude"] = lng }, "/Donor/Dashboard");

        var saved = await factory.WithDbAsync(db => db.Users.Where(u => u.Id == donor.Id).Select(u => u.Latitude).SingleAsync());
        Assert.That(saved, Is.Null);
    }
}
