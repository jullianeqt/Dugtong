using System.ComponentModel.DataAnnotations;
using Dugtong.Models.Enums;
using Microsoft.AspNetCore.Identity;

namespace Dugtong.Models;

public class ApplicationUser : IdentityUser
{
    [MaxLength(100)]
    public string FullName { get; set; } = "";

    [MaxLength(200)]
    public string AddressLine { get; set; } = "";

    public MetroManilaCity City { get; set; }

    public AccountMode ActiveMode { get; set; } = AccountMode.Donor;

    public decimal? Latitude { get; set; }

    public decimal? Longitude { get; set; }

    public DateTime? LocationUpdatedAt { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public DonorProfile? DonorProfile { get; set; }

    /// <summary>Verification submissions made by this user.</summary>
    public ICollection<AccountVerification> VerificationsSubmitted { get; set; } = [];

    /// <summary>Verification submissions reviewed by this user (Admin).</summary>
    public ICollection<AccountVerification> VerificationsReviewed { get; set; } = [];

    /// <summary>Requests this user posted in Requester mode.</summary>
    public ICollection<BloodRequest> BloodRequests { get; set; } = [];
}
