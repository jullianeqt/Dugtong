using Dugtong.Models.Enums;

namespace Dugtong.ViewModels;

/// <summary>An open response (Pending or Accepted) the donor has on a request that is still open.</summary>
public class DonorResponseItem
{
    public int DonationResponseId { get; set; }
    public int BloodRequestId { get; set; }
    public ResponseStatus ResponseStatus { get; set; }
    public DateTime ResponseDate { get; set; }
    public string Hospital { get; set; } = "";
    public MetroManilaCity City { get; set; }
    public BloodType RequestBloodType { get; set; }
    public DateTime Deadline { get; set; }
}

public class DonorDashboardViewModel
{
    public string FullName { get; init; } = "";
    public BloodType BloodType { get; init; }
    public MetroManilaCity City { get; init; }
    public bool IsAvailable { get; init; }
    public VerificationStatus? VerificationStatus { get; init; }
    public string? VerificationRemarks { get; init; }
    public bool IsVerified => VerificationStatus == Models.Enums.VerificationStatus.Approved;
    public DateOnly? LastDonationDate { get; init; }
    public DateOnly? NextEligibleDate { get; init; }
    public bool InCooldown { get; init; }
    public int DaysUntilEligible { get; init; }
    /// <summary>How much of the 3-month rest has passed, 0 to 100 (100 when not in cooldown).</summary>
    public int CooldownPercent { get; init; } = 100;
    /// <summary>.ics content for the next eligible date, when the donor is in cooldown.</summary>
    public string? EligibilityCalendar { get; init; }
    public int TotalDonations { get; init; }

    /// <summary>UTC time the donor last shared a location, or null when using the city centroid.</summary>
    public DateTime? LocationUpdatedAtUtc { get; init; }
    public bool HasSharedLocation => LocationUpdatedAtUtc is not null;

    /// <summary>Up to 5 nearest compatible open requests. Empty with a reason when none can be shown.</summary>
    public IReadOnlyList<MatchResultViewModel> NearestRequests { get; init; } = [];
    public DonorRequestsEmptyReason NearestRequestsEmptyReason { get; init; }

    public IReadOnlyList<DonorResponseItem> ActiveResponses { get; init; } = [];

    /// <summary>Most recent completed donations (up to 5).</summary>
    public IReadOnlyList<DonationHistoryItemViewModel> History { get; init; } = [];
}
