using Dugtong.Models.Enums;

namespace Dugtong.ViewModels;

/// <summary>
/// A blood request's details page. Owners and admins get <see cref="CompatibleDonors"/> (privacy-safe: no contact,
/// no coordinates). A donor gets only <see cref="MyMatch"/>, their own compatibility and distance.
/// </summary>
public class RequestDetailsViewModel
{
    public int BloodRequestId { get; set; }
    public string PatientInitials { get; set; } = "";
    public BloodType BloodType { get; set; }
    public string Hospital { get; set; } = "";
    public MetroManilaCity City { get; set; }
    /// <summary>The hospital's pin. Safe to show to compatible donors (AGENTS.md §6.5).</summary>
    public decimal Latitude { get; set; }
    public decimal Longitude { get; set; }
    public bool IsLocationApproximate { get; set; }
    public int UnitsNeeded { get; set; }
    public int CompletedUnits { get; set; }
    public Urgency Urgency { get; set; }
    public DateTime Deadline { get; set; }
    public RequestStatus Status { get; set; }

    /// <summary>Why an admin removed the request. Shown to the owner and admins, never the admin's identity.</summary>
    public string? RemovalReason { get; set; }

    /// <summary>The viewer owns the request.</summary>
    public bool IsOwner { get; set; }
    /// <summary>The viewer is an admin (who is not the owner).</summary>
    public bool IsAdminViewer { get; set; }

    /// <summary>Owner/admin only. Empty for donors.</summary>
    public IReadOnlyList<MatchResultViewModel> CompatibleDonors { get; set; } = [];

    /// <summary>Owner/admin only: Accepted/Completed donors with phone and shared location. Empty for everyone else.</summary>
    public IReadOnlyList<AcceptedDonorViewModel> AcceptedDonors { get; set; } = [];

    /// <summary>Donor viewer only: their own compatibility explanation and distance.</summary>
    public MatchResultViewModel? MyMatch { get; set; }

    public bool CanSeeDonors => IsOwner || IsAdminViewer;
    public bool IsActive => Status is RequestStatus.Open or RequestStatus.Matched;
    public bool CanEdit => IsOwner && Status == RequestStatus.Open;
    public bool CanCancel => IsOwner && IsActive;
    public bool CanFulfil => (IsOwner || IsAdminViewer) && (IsActive || Status == RequestStatus.Expired);
}
