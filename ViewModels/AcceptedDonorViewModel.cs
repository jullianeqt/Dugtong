using Dugtong.Models.Enums;

namespace Dugtong.ViewModels;

/// <summary>
/// An accepted donor as the request owner sees them. This is the ONLY place a donor's phone number and
/// coordinates are projected for another user, and only for Accepted/Completed responses (AGENTS.md §6.5).
/// </summary>
public class AcceptedDonorViewModel
{
    public int ResponseId { get; set; }
    public string FullName { get; set; } = "";
    public string BloodType { get; set; } = "";
    public string City { get; set; } = "";
    public string? PhoneNumber { get; set; }

    /// <summary>The donor's shared location, or null when they never shared one (city only).</summary>
    public decimal? Latitude { get; set; }
    public decimal? Longitude { get; set; }
    public DateTime? LocationUpdatedAt { get; set; }

    public bool HasSharedLocation => Latitude is not null && Longitude is not null;

    public ResponseStatus Status { get; set; }
    public DateTime ResponseDate { get; set; }
}
