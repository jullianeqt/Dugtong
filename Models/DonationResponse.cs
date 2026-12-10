using Dugtong.Models.Enums;

namespace Dugtong.Models;

/// <summary>
/// A donor's response to a blood request. One response per donor per request.
/// </summary>
public class DonationResponse
{
    public int DonationResponseId { get; set; }

    public int DonorProfileId { get; set; }

    public DonorProfile DonorProfile { get; set; } = null!;

    public int BloodRequestId { get; set; }

    public BloodRequest BloodRequest { get; set; } = null!;

    public ResponseStatus ResponseStatus { get; set; }

    public DateTime ResponseDate { get; set; }
}
