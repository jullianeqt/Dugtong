using System.Net;
using Dugtong.Models.Enums;
using Dugtong.Tests.Infrastructure;

namespace Dugtong.Tests.Integration;

/// <summary>The donor-mode pages render their states from real data (dashboard, requests, my donations, profile).</summary>
public sealed class DonorPagesHttpTests(DugtongWebFactory factory) : IClassFixture<DugtongWebFactory>
{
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

    [Fact]
    public async Task Dashboard_ShowsNearestRequestPreview_AndApproxLocation_WithoutOwnCoordinates()
    {
        var requester = await factory.CreateUserAsync(BloodType.APositive);
        await factory.CreateRequestAsync(requester, BloodType.APositive, "Dashboard Preview Hospital");
        var donor = await factory.CreateUserAsync(BloodType.ONegative, fullName: "Dash Board Donor");

        var html = await (await factory.LoginAsync(donor)).GetStringAsync("/Donor/Dashboard");

        Assert.Contains("Dashboard Preview Hospital", html);
        Assert.Contains("Approx. from your city", html);
        Assert.Contains("id=\"shareLocationBtn\"", html);
        Assert.Contains("aria-checked=\"true\"", html);         // availability switch is on
        Assert.Contains("Ready to donate", html);
    }

    [Fact]
    public async Task Dashboard_AcceptedResponse_ShowsNextSteps_AndSharedLocationTime_NotCoordinates()
    {
        var requester = await factory.CreateUserAsync(BloodType.APositive);
        var id = await factory.CreateRequestAsync(requester, BloodType.APositive, "Accepted Steps Hospital");
        var donor = await factory.CreateUserAsync(BloodType.ONegative, lat: 14.56789m, lng: 121.01234m);
        await factory.CreateResponseAsync(donor, id, ResponseStatus.Accepted);

        var html = await (await factory.LoginAsync(donor)).GetStringAsync("/Donor/Dashboard");

        Assert.Contains("Waiting for the requester", html);
        Assert.Contains("Accepted Steps Hospital", html);
        Assert.Contains("Location shared", html);
        Assert.Contains("(PH time)", html);
        Assert.DoesNotContain("14.56789", html);
        Assert.DoesNotContain("121.01234", html);
        Assert.DoesNotContain(requester.Phone, html);
    }

    [Fact]
    public async Task Dashboard_InCooldown_ShowsNextEligibleDateAndCalendarLink()
    {
        var donor = await factory.CreateUserAsync(BloodType.ONegative);
        var donated = Today.AddMonths(-1);
        await AddDonationAsync(donor, donated);

        var html = await (await factory.LoginAsync(donor)).GetStringAsync("/Donor/Dashboard");

        Assert.Contains("You can donate again on", html);
        Assert.Contains(donated.AddMonths(3).ToString("MMMM d, yyyy", System.Globalization.CultureInfo.InvariantCulture), html);
        Assert.Contains("data:text/calendar", html);
    }

    [Fact]
    public async Task MyDonations_ShowsTimelineTotalsAndDerivedMilestones()
    {
        var donor = await factory.CreateUserAsync(BloodType.ONegative);
        await AddDonationAsync(donor, Today.AddYears(-2), "First Timeline Hospital");
        await AddDonationAsync(donor, Today.AddYears(-1), "Second Timeline Hospital");
        await AddDonationAsync(donor, Today.AddMonths(-6), "Third Timeline Hospital");

        var html = await (await factory.LoginAsync(donor)).GetStringAsync("/DonationHistory/Mine");

        Assert.Contains("Third Timeline Hospital", html);
        Assert.Contains("3rd donation", html);
        Assert.Contains("class=\"is-milestone\"", html);
        Assert.Contains("2 more completed donations to reach your 5th donation milestone", html);
        Assert.Contains("Ready to donate", html);
        Assert.True(html.IndexOf("Third Timeline Hospital", StringComparison.Ordinal) < html.IndexOf("First Timeline Hospital", StringComparison.Ordinal));
    }

    [Fact]
    public async Task MyDonations_Empty_LinksToRequestsNearMe()
    {
        var donor = await factory.CreateUserAsync();

        var html = await (await factory.LoginAsync(donor)).GetStringAsync("/DonationHistory/Mine");

        Assert.Contains("No completed donations yet", html);
        Assert.Contains("/Donor/Requests", html);
    }

    [Fact]
    public async Task Requests_Unavailable_OffersToTurnAvailabilityOn()
    {
        var donor = await factory.CreateUserAsync(available: false);

        var html = await (await factory.LoginAsync(donor)).GetStringAsync("/Donor/Requests");

        Assert.Contains("You are marked as unavailable", html);
        Assert.Contains("Make me available", html);
    }

    [Fact]
    public async Task Requests_Unverified_ShowsPendingPanel()
    {
        var donor = await factory.CreateUserAsync(verification: VerificationStatus.Pending);

        var html = await (await factory.LoginAsync(donor)).GetStringAsync("/Donor/Requests");

        Assert.Contains("Pending verification", html);
        Assert.DoesNotContain("filter-chip", html);
    }

    [Fact]
    public async Task Requests_AcceptButton_ExplainsWhatIsShared()
    {
        var requester = await factory.CreateUserAsync(BloodType.APositive);
        await factory.CreateRequestAsync(requester, BloodType.APositive, "Accept Note Hospital");
        var donor = await factory.CreateUserAsync(BloodType.ONegative);

        var html = await (await factory.LoginAsync(donor)).GetStringAsync("/Donor/Requests?maxKm=20");

        Assert.Contains("Accept Note Hospital", html);
        Assert.Contains("shares your name and mobile number with this requester only", html);
        Assert.Matches("aria-current=\"true\"[^>]*>20 km<", html);
    }

    [Fact]
    public async Task EditProfile_Verified_WarnsThatNameAndBloodTypeNeedReverification()
    {
        var donor = await factory.CreateUserAsync();

        var response = await (await factory.LoginAsync(donor)).GetAsync("/Donor/Profile/Edit");
        var html = await response.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("Changing these needs re-verification", html);
        Assert.Contains("name=\"PhoneNumber\"", html);
        Assert.Contains("/Identity/Account/Manage/ChangePassword", html);
    }
}
