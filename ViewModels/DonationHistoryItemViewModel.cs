using Dugtong.Models.Enums;

namespace Dugtong.ViewModels;

/// <summary>One completed donation. Which fields are filled depends on the page (Mine or Received).</summary>
public class DonationHistoryItemViewModel
{
    public int DonationHistoryId { get; set; }
    public DateOnly DonationDate { get; set; }
    public string Hospital { get; set; } = "";
    public string DonationType { get; set; } = "";

    /// <summary>The blood type the request asked for.</summary>
    public string? RequestBloodType { get; set; }

    /// <summary>Mine: status of the request the donation was for.</summary>
    public RequestStatus? RequestStatus { get; set; }

    /// <summary>Received: the donor's full name (the requester is entitled to it after an accepted donation).</summary>
    public string? DonorFullName { get; set; }

    /// <summary>Received: the donor's blood type.</summary>
    public string? DonorBloodType { get; set; }
}

/// <summary>"My donations": what the current user gave, plus their cooldown summary.</summary>
public class MyDonationsViewModel
{
    public IReadOnlyList<DonationHistoryItemViewModel> Items { get; set; } = [];
    public DateOnly? LastDonationDate { get; set; }
    public DateOnly? NextEligibleDate { get; set; }
    public bool InCooldown { get; set; }

    /// <summary>Total completed donations (all of <see cref="Items"/>).</summary>
    public int TotalDonations => Items.Count;

    /// <summary>Whole days until the donor can donate again; 0 when eligible.</summary>
    public int DaysUntilEligible { get; set; }

    /// <summary>How much of the 3-month rest has passed, 0 to 100 (100 when not in cooldown).</summary>
    public int CooldownPercent { get; set; } = 100;

    /// <summary>Milestones derived from the completed donations (never stored).</summary>
    public IReadOnlyList<DonationMilestone> Milestones { get; set; } = [];

    /// <summary>The next milestone count not yet reached, or null when all are reached.</summary>
    public int? NextMilestone { get; set; }

    /// <summary>.ics content for the next eligible date, when the donor is in cooldown.</summary>
    public string? EligibilityCalendar { get; set; }
}

/// <summary>A donation-count milestone (1st, 3rd, 5th, 10th). <see cref="ReachedOn"/> is null until reached.</summary>
public record DonationMilestone(int Count, string Label, DateOnly? ReachedOn)
{
    public bool Reached => ReachedOn is not null;
}

/// <summary>"Received donations": donations completed for the current user's requests.</summary>
public class ReceivedDonationsViewModel
{
    public IReadOnlyList<DonationHistoryItemViewModel> Items { get; set; } = [];
}
