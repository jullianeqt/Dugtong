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
    public bool CanCancel => Status == RequestStatus.Open;
    public bool CanFulfil => IsActive;
}

public class RequesterDashboardViewModel
{
    public IReadOnlyList<RequesterRequestItem> Active { get; set; } = [];
    public IReadOnlyList<RequesterRequestItem> Closed { get; set; } = [];
    public bool IsVerified { get; set; }
    public VerificationStatus? VerificationStatus { get; set; }

    /// <summary>Most recent completed donations received (up to 5).</summary>
    public IReadOnlyList<DonationHistoryItemViewModel> ReceivedDonations { get; set; } = [];
}
