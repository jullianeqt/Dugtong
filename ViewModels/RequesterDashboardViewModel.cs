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
}
