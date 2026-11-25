using Dugtong.Models.Enums;

namespace Dugtong.ViewModels;

public class DonorDashboardViewModel
{
    public string FullName { get; init; } = "";
    public BloodType BloodType { get; init; }
    public MetroManilaCity City { get; init; }
    public bool IsAvailable { get; init; }
    public VerificationStatus? VerificationStatus { get; init; }
    public bool IsVerified => VerificationStatus == Models.Enums.VerificationStatus.Approved;
    public DateOnly? NextEligibleDate { get; init; }
    public bool InCooldown { get; init; }

    /// <summary>UTC time the donor last shared a location, or null when using the city centroid.</summary>
    public DateTime? LocationUpdatedAtUtc { get; init; }
    public bool HasSharedLocation => LocationUpdatedAtUtc is not null;
}
