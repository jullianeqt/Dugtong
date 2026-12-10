using Dugtong.Models.Enums;

namespace Dugtong.ViewModels;

/// <summary>
/// One match, seen from either side. The donor-facing fields (request side) are filled when a donor
/// views requests; the requester-facing fields (donor side) are filled when a requester views donors.
/// The requester-facing version never carries a phone number, e-mail or coordinates (AGENTS.md §6.5).
/// </summary>
public class MatchResultViewModel
{
    // Request side (donor viewing). The hospital pin is fine to show donors.
    public int BloodRequestId { get; set; }
    public string RequestBloodType { get; set; } = "";
    public string Hospital { get; set; } = "";
    public string City { get; set; } = "";
    public decimal? HospitalLatitude { get; set; }
    public decimal? HospitalLongitude { get; set; }
    public Urgency Urgency { get; set; }
    public DateTime Deadline { get; set; }
    public int UnitsNeeded { get; set; }
    public ResponseStatus? MyResponse { get; set; }
    /// <summary>Id of the donor's own response row, when one exists (used by the Cancel button).</summary>
    public int? MyResponseId { get; set; }

    // Donor side (requester viewing). NO contact, NO coordinates.
    public int? DonorProfileId { get; set; }
    public string? DonorDisplayName { get; set; }
    public string DonorBloodType { get; set; } = "";
    public string? DonorCity { get; set; }

    // Both sides.
    /// <summary>Exact km on the donor side; rounded to the nearest 0.5 km on the requester side.</summary>
    public double DistanceKm { get; set; }
    public bool IsDistanceApproximate { get; set; }
    public bool IsExactMatch { get; set; }
    public string Explanation { get; set; } = "";
}
