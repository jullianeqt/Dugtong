using System.ComponentModel.DataAnnotations;

namespace Dugtong.Models;

/// <summary>
/// A completed donation. A row is ONLY created when a donation is actually completed,
/// never just because a donor accepted a request.
/// </summary>
public class DonationHistory
{
    public int DonationHistoryId { get; set; }

    public int DonorProfileId { get; set; }

    public DonorProfile DonorProfile { get; set; } = null!;

    public int? BloodRequestId { get; set; }

    public BloodRequest? BloodRequest { get; set; }

    /// <summary>Starts the donor's 3-month cooldown.</summary>
    public DateOnly DonationDate { get; set; }

    [MaxLength(50)]
    public string DonationType { get; set; } = "Whole Blood";

    [MaxLength(150)]
    public string Hospital { get; set; } = "";

    public DateTime CreatedAt { get; set; }
}
