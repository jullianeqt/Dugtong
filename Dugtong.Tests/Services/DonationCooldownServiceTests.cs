using Dugtong.Data;
using Dugtong.Models;
using Dugtong.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Time.Testing;

namespace Dugtong.Tests.Services;

public class DonationCooldownServiceTests
{
    private static readonly TimeZoneInfo Manila =
        TimeZoneInfo.CreateCustomTimeZone("PHT", TimeSpan.FromHours(8), "PHT", "PHT");

    private static ApplicationDbContext NewDb()
    {
        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;
        return new ApplicationDbContext(options);
    }

    private static FakeTimeProvider ClockAt(DateOnly today)
    {
        var clock = new FakeTimeProvider();
        clock.SetLocalTimeZone(Manila);
        // Noon Manila time on the given day.
        clock.SetUtcNow(new DateTimeOffset(today.ToDateTime(new TimeOnly(12, 0)), Manila.BaseUtcOffset));
        return clock;
    }

    private static DonorProfile AddDonor(ApplicationDbContext db, params DateOnly[] donations)
    {
        var profile = new DonorProfile { UserId = Guid.NewGuid().ToString() };
        foreach (var d in donations)
            profile.DonationHistories.Add(new DonationHistory { DonationDate = d });
        db.DonorProfiles.Add(profile);
        db.SaveChanges();
        return profile;
    }

    private static DonationCooldownService Sut(ApplicationDbContext db, DateOnly today) => new(db, ClockAt(today));

    [Test] // U8
    public async Task NoDonations_NotInCooldown_AndNoDates()
    {
        using var db = NewDb();
        var donor = AddDonor(db);
        var sut = Sut(db, new DateOnly(2026, 11, 24));

        Assert.That(await sut.GetLastDonationDateAsync(donor.DonorProfileId), Is.Null);
        Assert.That(await sut.GetNextEligibleDateAsync(donor.DonorProfileId), Is.Null);
        Assert.That(await sut.IsInCooldownAsync(donor.DonorProfileId), Is.False);
    }

    [Test] // U9
    public async Task DonatedThreeMonthsMinusOneDayAgo_IsInCooldown()
    {
        using var db = NewDb();
        var donor = AddDonor(db, new DateOnly(2026, 8, 25));
        var sut = Sut(db, new DateOnly(2026, 11, 24));

        Assert.That(await sut.IsInCooldownAsync(donor.DonorProfileId), Is.True);
        Assert.That(await sut.GetNextEligibleDateAsync(donor.DonorProfileId), Is.EqualTo(new DateOnly(2026, 11, 25)));
    }

    [Test] // U10
    public async Task ExactBoundaryDay_IsEligible()
    {
        using var db = NewDb();
        var donor = AddDonor(db, new DateOnly(2026, 8, 25));
        var sut = Sut(db, new DateOnly(2026, 11, 25));

        Assert.That(await sut.IsInCooldownAsync(donor.DonorProfileId), Is.False);
    }

    [Test] // U11
    public async Task SeveralDonations_LatestWins()
    {
        using var db = NewDb();
        var donor = AddDonor(db, new DateOnly(2025, 1, 10), new DateOnly(2026, 10, 1), new DateOnly(2026, 3, 5));
        var sut = Sut(db, new DateOnly(2026, 11, 24));

        Assert.That(await sut.GetLastDonationDateAsync(donor.DonorProfileId), Is.EqualTo(new DateOnly(2026, 10, 1)));
        Assert.That(await sut.GetNextEligibleDateAsync(donor.DonorProfileId), Is.EqualTo(new DateOnly(2027, 1, 1)));
        Assert.That(await sut.IsInCooldownAsync(donor.DonorProfileId), Is.True);
    }

    // U12: month-end and leap-year handling
    [TestCase(2026, 11, 30, 2027, 2, 28)]
    [TestCase(2027, 11, 30, 2028, 2, 29)] // leap year
    [TestCase(2026, 5, 31, 2026, 8, 31)]
    [TestCase(2026, 12, 31, 2027, 3, 31)]
    [TestCase(2025, 11, 29, 2026, 2, 28)]
    public async Task NextEligibleDate_HandlesMonthEndsAndLeapYears(int ly, int lm, int ld, int ey, int em, int ed)
    {
        using var db = NewDb();
        var donor = AddDonor(db, new DateOnly(ly, lm, ld));
        var sut = Sut(db, new DateOnly(ly, lm, ld));

        Assert.That(await sut.GetNextEligibleDateAsync(donor.DonorProfileId), Is.EqualTo(new DateOnly(ey, em, ed)));
    }

    [Test] // U12 (boundary on a clamped month-end)
    public async Task Nov30Donation_EligibleOnFeb28_NotDayBefore()
    {
        using var db = NewDb();
        var donor = AddDonor(db, new DateOnly(2026, 11, 30));

        Assert.That(await Sut(db, new DateOnly(2027, 2, 27)).IsInCooldownAsync(donor.DonorProfileId), Is.True);
        Assert.That(await Sut(db, new DateOnly(2027, 2, 28)).IsInCooldownAsync(donor.DonorProfileId), Is.False);
    }

    [Test] // U13: accepting a request does not start cooldown
    public async Task AcceptedResponse_WithoutHistory_DoesNotStartCooldown()
    {
        using var db = NewDb();
        var donor = AddDonor(db);
        db.DonationResponses.Add(new DonationResponse
        {
            DonorProfileId = donor.DonorProfileId,
            BloodRequestId = 1,
            ResponseStatus = Dugtong.Models.Enums.ResponseStatus.Accepted,
            ResponseDate = DateTime.UtcNow,
        });
        db.SaveChanges();

        Assert.That(await Sut(db, new DateOnly(2026, 11, 24)).IsInCooldownAsync(donor.DonorProfileId), Is.False);
    }

    [Test] // U14: "today" is Philippine local time, not UTC
    public async Task Today_UsesLocalTimeZone()
    {
        using var db = NewDb();
        var donor = AddDonor(db, new DateOnly(2026, 8, 25));
        // 2026-11-24 17:00 UTC is already 2026-11-25 01:00 in Manila: boundary day, eligible.
        var clock = new FakeTimeProvider();
        clock.SetLocalTimeZone(Manila);
        clock.SetUtcNow(new DateTimeOffset(2026, 11, 24, 17, 0, 0, TimeSpan.Zero));
        var sut = new DonationCooldownService(db, clock);

        Assert.That(await sut.IsInCooldownAsync(donor.DonorProfileId), Is.False);
    }

    [Test]
    public void NotInCooldown_Expression_FiltersDonors()
    {
        using var db = NewDb();
        var never = AddDonor(db);
        var recent = AddDonor(db, new DateOnly(2026, 10, 1));
        var boundary = AddDonor(db, new DateOnly(2026, 8, 25));
        var old = AddDonor(db, new DateOnly(2026, 1, 1), new DateOnly(2025, 6, 1));
        var sut = Sut(db, new DateOnly(2026, 11, 25));

        var eligible = db.DonorProfiles.Where(sut.NotInCooldown(new DateOnly(2026, 11, 25)))
            .Select(p => p.DonorProfileId).ToList();

        Assert.That(eligible, Does.Contain(never.DonorProfileId));
        Assert.That(eligible, Does.Contain(boundary.DonorProfileId));
        Assert.That(eligible, Does.Contain(old.DonorProfileId));
        Assert.That(eligible, Does.Not.Contain(recent.DonorProfileId));
    }

    [Test]
    public async Task CooldownBoundary_UsesTheManilaDate_NotTheUtcDate()
    {
        using var db = NewDb();
        var donor = AddDonor(db, new DateOnly(2026, 8, 26));   // eligible again on 2026-11-26
        var clock = new FakeTimeProvider();
        clock.SetLocalTimeZone(Manila);
        var sut = new DonationCooldownService(db, clock);

        // 2026-11-25 15:59 UTC is still 2026-11-25 in Manila: one day to go.
        clock.SetUtcNow(new DateTimeOffset(2026, 11, 25, 15, 59, 0, TimeSpan.Zero));
        Assert.That(await sut.IsInCooldownAsync(donor.DonorProfileId), Is.True);

        // 2026-11-25 20:00 UTC is already 2026-11-26 in Manila: cooldown is over.
        clock.SetUtcNow(new DateTimeOffset(2026, 11, 25, 20, 0, 0, TimeSpan.Zero));
        Assert.That(await sut.IsInCooldownAsync(donor.DonorProfileId), Is.False);
    }
}
