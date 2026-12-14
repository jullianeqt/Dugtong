using Dugtong.Services;

namespace Dugtong.Tests.Services;

public sealed class DonorProgressTests
{
    private static readonly DateOnly Today = new(2026, 11, 25);

    [Test]
    public void Milestones_NoDonations_NoneReached()
    {
        var m = DonorProgress.Milestones([]);

        Assert.That(m.Select(x => x.Count), Is.EqualTo([1, 3, 5, 10]));
        AssertEx.All(m, x => Assert.That(x.Reached, Is.False));
    }

    [Test]
    public void Milestones_ReachedOnTheDateOfTheNthDonation_InAnyOrder()
    {
        DateOnly[] dates = [new(2026, 6, 1), new(2025, 1, 10), new(2025, 9, 5)];

        var m = DonorProgress.Milestones(dates);

        Assert.That(m[0].ReachedOn, Is.EqualTo(new DateOnly(2025, 1, 10)));   // 1st
        Assert.That(m[1].ReachedOn, Is.EqualTo(new DateOnly(2026, 6, 1)));    // 3rd
        Assert.That(m[2].Reached, Is.False);                                // 5th
        Assert.That(m[3].Reached, Is.False);                                // 10th
        Assert.That(m[0].Label, Is.EqualTo("First donation"));
        Assert.That(m[1].Label, Is.EqualTo("3rd donation"));
    }

    [TestCase(0, 1)]
    [TestCase(1, 3)]
    [TestCase(4, 5)]
    [TestCase(9, 10)]
    public void NextMilestone_IsTheFirstCountAboveTheTotal(int count, int expected) =>
        Assert.That(DonorProgress.NextMilestone(count), Is.EqualTo(expected));

    [Test]
    public void NextMilestone_AllReached_IsNull() => Assert.That(DonorProgress.NextMilestone(10), Is.Null);

    [TestCase(1, "1st")]
    [TestCase(2, "2nd")]
    [TestCase(3, "3rd")]
    [TestCase(10, "10th")]
    [TestCase(11, "11th")]
    [TestCase(22, "22nd")]
    public void Ordinal_UsesEnglishSuffixes(int n, string expected) => Assert.That(DonorProgress.Ordinal(n), Is.EqualTo(expected));

    [Test]
    public void Cooldown_NeverDonated_IsComplete()
    {
        Assert.That(DonorProgress.CooldownPercent(null, null, Today), Is.EqualTo(100));
        Assert.That(DonorProgress.DaysUntilEligible(null, Today), Is.EqualTo(0));
    }

    [Test]
    public void Cooldown_HalfWay()
    {
        var last = Today.AddDays(-46);
        var next = Today.AddDays(46);

        Assert.That(DonorProgress.CooldownPercent(last, next, Today), Is.EqualTo(50));
        Assert.That(DonorProgress.DaysUntilEligible(next, Today), Is.EqualTo(46));
    }

    [Test]
    public void Cooldown_DonatedToday_IsZero() =>
        Assert.That(DonorProgress.CooldownPercent(Today, Today.AddMonths(3), Today), Is.EqualTo(0));

    [Test]
    public void Cooldown_OnTheEligibleDate_IsComplete()
    {
        Assert.That(DonorProgress.CooldownPercent(Today.AddMonths(-3), Today, Today), Is.EqualTo(100));
        Assert.That(DonorProgress.DaysUntilEligible(Today, Today), Is.EqualTo(0));
    }

    [Test]
    public void EligibilityCalendar_IsAnAllDayEventOnTheNextEligibleDate()
    {
        var ics = DonorProgress.EligibilityCalendar(new DateOnly(2027, 1, 20), new DateTime(2026, 11, 25, 4, 0, 0, DateTimeKind.Utc));

        Assert.That(ics, Does.StartWith("BEGIN:VCALENDAR\r\n"));
        Assert.That(ics, Does.Contain("DTSTART;VALUE=DATE:20270120\r\n"));
        Assert.That(ics, Does.Contain("DTEND;VALUE=DATE:20270121\r\n"));
        Assert.That(ics, Does.Contain("DTSTAMP:20261125T040000Z\r\n"));
        Assert.That(ics, Does.EndWith("END:VCALENDAR\r\n"));
    }
}
