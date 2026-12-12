using Dugtong.Services;

namespace Dugtong.Tests.Services;

public sealed class DonorProgressTests
{
    private static readonly DateOnly Today = new(2026, 11, 25);

    [Fact]
    public void Milestones_NoDonations_NoneReached()
    {
        var m = DonorProgress.Milestones([]);

        Assert.Equal([1, 3, 5, 10], m.Select(x => x.Count));
        Assert.All(m, x => Assert.False(x.Reached));
    }

    [Fact]
    public void Milestones_ReachedOnTheDateOfTheNthDonation_InAnyOrder()
    {
        DateOnly[] dates = [new(2026, 6, 1), new(2025, 1, 10), new(2025, 9, 5)];

        var m = DonorProgress.Milestones(dates);

        Assert.Equal(new DateOnly(2025, 1, 10), m[0].ReachedOn);   // 1st
        Assert.Equal(new DateOnly(2026, 6, 1), m[1].ReachedOn);    // 3rd
        Assert.False(m[2].Reached);                                // 5th
        Assert.False(m[3].Reached);                                // 10th
        Assert.Equal("First donation", m[0].Label);
        Assert.Equal("3rd donation", m[1].Label);
    }

    [Theory]
    [InlineData(0, 1)]
    [InlineData(1, 3)]
    [InlineData(4, 5)]
    [InlineData(9, 10)]
    public void NextMilestone_IsTheFirstCountAboveTheTotal(int count, int expected) =>
        Assert.Equal(expected, DonorProgress.NextMilestone(count));

    [Fact]
    public void NextMilestone_AllReached_IsNull() => Assert.Null(DonorProgress.NextMilestone(10));

    [Theory]
    [InlineData(1, "1st")]
    [InlineData(2, "2nd")]
    [InlineData(3, "3rd")]
    [InlineData(10, "10th")]
    [InlineData(11, "11th")]
    [InlineData(22, "22nd")]
    public void Ordinal_UsesEnglishSuffixes(int n, string expected) => Assert.Equal(expected, DonorProgress.Ordinal(n));

    [Fact]
    public void Cooldown_NeverDonated_IsComplete()
    {
        Assert.Equal(100, DonorProgress.CooldownPercent(null, null, Today));
        Assert.Equal(0, DonorProgress.DaysUntilEligible(null, Today));
    }

    [Fact]
    public void Cooldown_HalfWay()
    {
        var last = Today.AddDays(-46);
        var next = Today.AddDays(46);

        Assert.Equal(50, DonorProgress.CooldownPercent(last, next, Today));
        Assert.Equal(46, DonorProgress.DaysUntilEligible(next, Today));
    }

    [Fact]
    public void Cooldown_DonatedToday_IsZero() =>
        Assert.Equal(0, DonorProgress.CooldownPercent(Today, Today.AddMonths(3), Today));

    [Fact]
    public void Cooldown_OnTheEligibleDate_IsComplete()
    {
        Assert.Equal(100, DonorProgress.CooldownPercent(Today.AddMonths(-3), Today, Today));
        Assert.Equal(0, DonorProgress.DaysUntilEligible(Today, Today));
    }

    [Fact]
    public void EligibilityCalendar_IsAnAllDayEventOnTheNextEligibleDate()
    {
        var ics = DonorProgress.EligibilityCalendar(new DateOnly(2027, 1, 20), new DateTime(2026, 11, 25, 4, 0, 0, DateTimeKind.Utc));

        Assert.StartsWith("BEGIN:VCALENDAR\r\n", ics);
        Assert.Contains("DTSTART;VALUE=DATE:20270120\r\n", ics);
        Assert.Contains("DTEND;VALUE=DATE:20270121\r\n", ics);
        Assert.Contains("DTSTAMP:20261125T040000Z\r\n", ics);
        Assert.EndsWith("END:VCALENDAR\r\n", ics);
    }
}
