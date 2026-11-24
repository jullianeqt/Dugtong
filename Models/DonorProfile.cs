using Dugtong.Models.Enums;

namespace Dugtong.Models;

/// <summary>
/// Donor side of an account. 1:1 with <see cref="ApplicationUser"/>, created at registration.
/// </summary>
public class DonorProfile
{
    public int DonorProfileId { get; set; }

    public string UserId { get; set; } = "";

    public ApplicationUser User { get; set; } = null!;

    /// <summary>Changed only through re-verification.</summary>
    public BloodType BloodType { get; set; }

    public bool IsAvailable { get; set; } = true;

    public DateTime CreatedAt { get; set; }

    public DateTime UpdatedAt { get; set; }

    public ICollection<DonationResponse> DonationResponses { get; set; } = [];

    public ICollection<DonationHistory> DonationHistories { get; set; } = [];
}
