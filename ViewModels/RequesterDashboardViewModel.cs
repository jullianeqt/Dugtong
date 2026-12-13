using Dugtong.Models.Enums;

namespace Dugtong.ViewModels;

/// <summary>One row of the requester's request list.</summary>
public class RequesterRequestItem
{
    public int BloodRequestId { get; set; }
    public string PatientInitials { get; set; } = "";
    public BloodType BloodType { get; set; }
    public string Hospital { get; set; } = "";
    public MetroManilaCity City { get; set; }
    public Urgency Urgency { get; set; }
    public DateTime Deadline { get; set; }
    public RequestStatus Status { get; set; }
    public int UnitsNeeded { get; set; }
    public int CompletedUnits { get; set; }

    /// <summary>Donors with an Accepted response. A count only; contact details live on the details page.</summary>
    public int AcceptedCount { get; set; }

    /// <summary>Distance to the nearest compatible donor (rounded to 0.5 km), or null when there is none.</summary>
    public double? NearestDonorKm { get; set; }
    public bool NearestDonorIsApproximate { get; set; }

    public bool IsActive => Status is RequestStatus.Open or RequestStatus.Matched;
    public bool CanEdit => Status == RequestStatus.Open;
    public bool CanCancel => IsActive;
    public bool CanFulfil => IsActive || Status == RequestStatus.Expired;
}

/// <summary>Status filter on the requester dashboard (<c>?tab=</c>).</summary>
public enum RequesterTab
{
    All,
    Active,
    Fulfilled,
    /// <summary>Expired and Removed (cancelled by the requester or removed by an admin).</summary>
    Closed,
}

public class RequesterDashboardViewModel
{
    public IReadOnlyList<RequesterRequestItem> Active { get; set; } = [];
    public IReadOnlyList<RequesterRequestItem> Closed { get; set; } = [];

    /// <summary>The selected filter. Filtering only selects from <see cref="Active"/> and <see cref="Closed"/>.</summary>
    public RequesterTab Tab { get; set; } = RequesterTab.All;

    public IReadOnlyList<RequesterRequestItem> Fulfilled => Closed.Where(r => r.Status == RequestStatus.Fulfilled).ToList();

    public IReadOnlyList<RequesterRequestItem> ExpiredOrRemoved => Closed.Where(r => r.Status != RequestStatus.Fulfilled).ToList();

    public int CountFor(RequesterTab tab) => tab switch
    {
        RequesterTab.Active => Active.Count,
        RequesterTab.Fulfilled => Closed.Count(r => r.Status == RequestStatus.Fulfilled),
        RequesterTab.Closed => Closed.Count(r => r.Status != RequestStatus.Fulfilled),
        _ => Active.Count + Closed.Count,
    };

    /// <summary>Requests shown for <see cref="Tab"/>: active first, then closed (each newest first).</summary>
    public IReadOnlyList<RequesterRequestItem> Visible => Tab switch
    {
        RequesterTab.Active => Active,
        RequesterTab.Fulfilled => Fulfilled,
        RequesterTab.Closed => ExpiredOrRemoved,
        _ => [.. Active, .. Closed],
    };

    /// <summary>Parses <c>?tab=</c> leniently (case-insensitive name); anything else is <see cref="RequesterTab.All"/>.</summary>
    public static RequesterTab ParseTab(string? value) =>
        Enum.TryParse<RequesterTab>(value?.Trim(), ignoreCase: true, out var tab)
        && Enum.IsDefined(tab) && !int.TryParse(value, out _)
            ? tab
            : RequesterTab.All;
    public bool IsVerified { get; set; }
    public VerificationStatus? VerificationStatus { get; set; }

    /// <summary>Most recent completed donations received (up to 5).</summary>
    public IReadOnlyList<DonationHistoryItemViewModel> ReceivedDonations { get; set; } = [];
}
