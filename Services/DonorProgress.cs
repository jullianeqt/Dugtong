using System.Globalization;
using System.Text;
using Dugtong.ViewModels;

namespace Dugtong.Services;

/// <summary>
/// Pure helpers for the donor's progress screens: milestones derived from the number of completed
/// donations, and how far along the 3-month cooldown is. Nothing here is stored.
/// </summary>
public static class DonorProgress
{
    /// <summary>Donation counts that earn a milestone (1st, 3rd, 5th, 10th).</summary>
    public static readonly IReadOnlyList<int> MilestoneCounts = [1, 3, 5, 10];

    /// <summary>
    /// Milestones for a donor whose completed donation dates are <paramref name="donationDates"/> (any order).
    /// A milestone is reached on the date of the Nth donation.
    /// </summary>
    public static IReadOnlyList<DonationMilestone> Milestones(IEnumerable<DateOnly> donationDates)
    {
        var ordered = donationDates.Order().ToList();
        return MilestoneCounts
            .Select(n => new DonationMilestone(n, Label(n), n <= ordered.Count ? ordered[n - 1] : null))
            .ToList();
    }

    /// <summary>The next milestone not yet reached, or null when every milestone is reached.</summary>
    public static int? NextMilestone(int donationCount) =>
        MilestoneCounts.Cast<int?>().FirstOrDefault(n => n > donationCount);

    /// <summary>"First donation", "3rd donation", ...</summary>
    public static string Label(int n) => n == 1 ? "First donation" : $"{Ordinal(n)} donation";

    public static string Ordinal(int n)
    {
        var suffix = (n % 100) is 11 or 12 or 13 ? "th" : (n % 10) switch { 1 => "st", 2 => "nd", 3 => "rd", _ => "th" };
        return n.ToString(CultureInfo.InvariantCulture) + suffix;
    }

    /// <summary>Whole days from <paramref name="today"/> until <paramref name="nextEligible"/>; 0 when eligible.</summary>
    public static int DaysUntilEligible(DateOnly? nextEligible, DateOnly today) =>
        nextEligible is { } next && next > today ? next.DayNumber - today.DayNumber : 0;

    /// <summary>
    /// How much of the rest period has passed, 0 to 100. 100 when there is no cooldown
    /// (never donated, or the next eligible date has been reached).
    /// </summary>
    public static int CooldownPercent(DateOnly? lastDonation, DateOnly? nextEligible, DateOnly today)
    {
        if (lastDonation is not { } last || nextEligible is not { } next || today >= next) return 100;
        var total = next.DayNumber - last.DayNumber;
        if (total <= 0) return 100;
        var passed = Math.Clamp(today.DayNumber - last.DayNumber, 0, total);
        return (int)Math.Floor(passed * 100.0 / total);
    }

    /// <summary>
    /// An iCalendar (.ics) file with one all-day event on the next eligible date, so the donor can
    /// add a reminder to their own calendar. Generated on the fly; nothing is sent anywhere.
    /// </summary>
    public static string EligibilityCalendar(DateOnly nextEligible, DateTime nowUtc)
    {
        var inv = CultureInfo.InvariantCulture;
        var day = nextEligible.ToString("yyyyMMdd", inv);
        var sb = new StringBuilder();
        sb.Append("BEGIN:VCALENDAR\r\n");
        sb.Append("VERSION:2.0\r\n");
        sb.Append("PRODID:-//DUG+ONG//Donor reminder//EN\r\n");
        sb.Append("BEGIN:VEVENT\r\n");
        sb.Append($"UID:dugtong-eligible-{day}@dugtong\r\n");
        sb.Append($"DTSTAMP:{nowUtc.ToString("yyyyMMdd'T'HHmmss'Z'", inv)}\r\n");
        sb.Append($"DTSTART;VALUE=DATE:{day}\r\n");
        sb.Append($"DTEND;VALUE=DATE:{nextEligible.AddDays(1).ToString("yyyyMMdd", inv)}\r\n");
        sb.Append("SUMMARY:You can donate blood again (DUG+ONG)\r\n");
        sb.Append("DESCRIPTION:Your 3-month rest period has ended. Check DUG+ONG for requests near you. Always confirm with the hospital or blood bank.\r\n");
        sb.Append("END:VEVENT\r\n");
        sb.Append("END:VCALENDAR\r\n");
        return sb.ToString();
    }
}
