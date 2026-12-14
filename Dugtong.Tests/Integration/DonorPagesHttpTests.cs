using System.Net;
using Dugtong.Models.Enums;
using Dugtong.Tests.Infrastructure;

namespace Dugtong.Tests.Integration;

/// <summary>The donor-mode pages render their states from real data (dashboard, requests, my donations, profile).</summary>
public sealed class DonorPagesHttpTests
{
    private static DugtongWebFactory factory = null!;

    [OneTimeSetUp]
    public static void StartFactory() => factory = new DugtongWebFactory();

    [OneTimeTearDown]
    public static void StopFactory() => factory.Dispose();

    private Task AddDonationAsync(TestUser donor, DateOnly date, string hospital = "Past Donation Hospital") =>
        factory.WithDbAsync(async db =>
        {
            db.DonationHistories.Add(new Dugtong.Models.DonationHistory
            {
                DonorProfileId = donor.DonorProfileId, DonationDate = date, Hospital = hospital, CreatedAt = factory.LocalNow,
            });
            await db.SaveChangesAsync();
        });

    private DateOnly Today => DateOnly.FromDateTime(factory.LocalNow.AddHours(8));

    [Test]
    public async Task Dashboard_ShowsNearestRequestPreview_AndApproxLocation_WithoutOwnCoordinates()
    {
        var requester = await factory.CreateUserAsync(BloodType.APositive);
        await factory.CreateRequestAsync(requester, BloodType.APositive, "Dashboard Preview Hospital");
        var donor = await factory.CreateUserAsync(BloodType.ONegative, fullName: "Dash Board Donor");

        var html = await (await factory.LoginAsync(donor)).GetStringAsync("/Donor/Dashboard");

        Assert.That(html, Does.Contain("Dashboard Preview Hospital"));
        Assert.That(html, Does.Contain("Approx. from your city"));
        Assert.That(html, Does.Contain("id=\"shareLocationBtn\""));
        Assert.That(html, Does.Contain("aria-checked=\"true\""));         // availability switch is on
        Assert.That(html, Does.Contain("Ready to donate"));
    }

    [Test]
    public async Task Dashboard_AcceptedResponse_ShowsNextSteps_AndSharedLocationTime_NotCoordinates()
    {
        var requester = await factory.CreateUserAsync(BloodType.APositive);
        var id = await factory.CreateRequestAsync(requester, BloodType.APositive, "Accepted Steps Hospital");
        var donor = await factory.CreateUserAsync(BloodType.ONegative, lat: 14.56789m, lng: 121.01234m);
        await factory.CreateResponseAsync(donor, id, ResponseStatus.Accepted);

        var html = await (await factory.LoginAsync(donor)).GetStringAsync("/Donor/Dashboard");

        Assert.That(html, Does.Contain("Waiting for the requester"));
        Assert.That(html, Does.Contain("Accepted Steps Hospital"));
        Assert.That(html, Does.Contain("Location shared"));
        Assert.That(html, Does.Contain("(PH time)"));
        Assert.That(html, Does.Not.Contain("14.56789"));
        Assert.That(html, Does.Not.Contain("121.01234"));
        Assert.That(html, Does.Not.Contain(requester.Phone));
    }

    [Test]
    public async Task Dashboard_InCooldown_ShowsNextEligibleDateAndCalendarLink()
    {
        var donor = await factory.CreateUserAsync(BloodType.ONegative);
        var donated = Today.AddMonths(-1);
        await AddDonationAsync(donor, donated);

        var html = await (await factory.LoginAsync(donor)).GetStringAsync("/Donor/Dashboard");

        Assert.That(html, Does.Contain("You can donate again on"));
        Assert.That(html, Does.Contain(donated.AddMonths(3).ToString("MMMM d, yyyy", System.Globalization.CultureInfo.InvariantCulture)));
        Assert.That(html, Does.Contain("data:text/calendar"));
    }

    [Test]
    public async Task MyDonations_ShowsTimelineTotalsAndDerivedMilestones()
    {
        var donor = await factory.CreateUserAsync(BloodType.ONegative);
        await AddDonationAsync(donor, Today.AddYears(-2), "First Timeline Hospital");
        await AddDonationAsync(donor, Today.AddYears(-1), "Second Timeline Hospital");
        await AddDonationAsync(donor, Today.AddMonths(-6), "Third Timeline Hospital");

        var html = await (await factory.LoginAsync(donor)).GetStringAsync("/DonationHistory/Mine");

        Assert.That(html, Does.Contain("Third Timeline Hospital"));
        Assert.That(html, Does.Contain("3rd donation"));
        Assert.That(html, Does.Contain("class=\"is-milestone\""));
        Assert.That(html, Does.Contain("2 more completed donations to reach your 5th donation milestone"));
        Assert.That(html, Does.Contain("Ready to donate"));
        Assert.That(html.IndexOf("Third Timeline Hospital", StringComparison.Ordinal) < html.IndexOf("First Timeline Hospital", StringComparison.Ordinal), Is.True);
    }

    [Test]
    public async Task MyDonations_Empty_LinksToRequestsNearMe()
    {
        var donor = await factory.CreateUserAsync();

        var html = await (await factory.LoginAsync(donor)).GetStringAsync("/DonationHistory/Mine");

        Assert.That(html, Does.Contain("No completed donations yet"));
        Assert.That(html, Does.Contain("/Donor/Requests"));
    }

    [Test]
    public async Task Requests_Unavailable_OffersToTurnAvailabilityOn()
    {
        var donor = await factory.CreateUserAsync(available: false);

        var html = await (await factory.LoginAsync(donor)).GetStringAsync("/Donor/Requests");

        Assert.That(html, Does.Contain("You are marked as unavailable"));
        Assert.That(html, Does.Contain("Make me available"));
    }

    [Test]
    public async Task Requests_Unverified_ShowsPendingPanel()
    {
        var donor = await factory.CreateUserAsync(verification: VerificationStatus.Pending);

        var html = await (await factory.LoginAsync(donor)).GetStringAsync("/Donor/Requests");

        Assert.That(html, Does.Contain("Pending verification"));
        Assert.That(html, Does.Not.Contain("filter-chip"));
    }

    [Test]
    public async Task Requests_AcceptButton_ExplainsWhatIsShared()
    {
        var requester = await factory.CreateUserAsync(BloodType.APositive);
        await factory.CreateRequestAsync(requester, BloodType.APositive, "Accept Note Hospital");
        var donor = await factory.CreateUserAsync(BloodType.ONegative);

        var html = await (await factory.LoginAsync(donor)).GetStringAsync("/Donor/Requests?maxKm=20");

        Assert.That(html, Does.Contain("Accept Note Hospital"));
        Assert.That(html, Does.Contain("shares your name and mobile number with this requester only"));
        Assert.That(html, Does.Match("aria-current=\"true\"[^>]*>20 km<"));
    }

    [Test]
    public async Task EditProfile_Verified_WarnsThatNameAndBloodTypeNeedReverification()
    {
        var donor = await factory.CreateUserAsync();

        var response = await (await factory.LoginAsync(donor)).GetAsync("/Donor/Profile/Edit");
        var html = await response.Content.ReadAsStringAsync();

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        Assert.That(html, Does.Contain("Changing these needs re-verification"));
        Assert.That(html, Does.Contain("name=\"PhoneNumber\""));
        Assert.That(html, Does.Contain("/Identity/Account/Manage/ChangePassword"));
    }
}
