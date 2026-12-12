using System.ComponentModel.DataAnnotations;
using Dugtong.Models.Enums;

namespace Dugtong.Models;

/// <summary>
/// A request for blood posted by a verified user in Requester mode, with the hospital's location.
/// </summary>
public class BloodRequest
{
    public int BloodRequestId { get; set; }

    public string RequesterId { get; set; } = "";

    public ApplicationUser Requester { get; set; } = null!;

    /// <summary>Initials only, never the patient's full name.</summary>
    [MaxLength(10)]
    public string PatientInitials { get; set; } = "";

    /// <summary>The blood type the patient needs.</summary>
    public BloodType BloodType { get; set; }

    [MaxLength(150)]
    public string Hospital { get; set; } = "";

    /// <summary>The selected directory bank, when the request was created from a bank listing.</summary>
    public int? BloodBankId { get; set; }

    public BloodBank? BloodBank { get; set; }

    public MetroManilaCity City { get; set; }

    public decimal Latitude { get; set; }

    public decimal Longitude { get; set; }

    /// <summary>True when the city centroid was used instead of a pin or GPS location.</summary>
    public bool IsLocationApproximate { get; set; }

    /// <summary>1 to 10.</summary>
    public int UnitsNeeded { get; set; }

    public Urgency Urgency { get; set; }

    public DateTime Deadline { get; set; }

    public RequestStatus Status { get; set; } = RequestStatus.Open;

    public DateTime CreatedAt { get; set; }

    /// <summary>Why an admin removed the request. Null unless removed by an admin (requester cancels store nothing).</summary>
    [MaxLength(500)]
    public string? RemovalReason { get; set; }

    /// <summary>The admin who removed the request. Null unless removed by an admin.</summary>
    public string? RemovedById { get; set; }

    public ApplicationUser? RemovedBy { get; set; }

    /// <summary>When an admin removed the request, in UTC.</summary>
    public DateTime? RemovedAt { get; set; }

    public ICollection<DonationResponse> DonationResponses { get; set; } = [];

    public ICollection<DonationHistory> DonationHistories { get; set; } = [];
}
