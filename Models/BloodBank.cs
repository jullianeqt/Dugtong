using System.ComponentModel.DataAnnotations;

namespace Dugtong.Models;

/// <summary>
/// An admin-managed blood bank. The public finder lists Metro Manila facilities.
/// </summary>
public class BloodBank
{
    public int BloodBankId { get; set; }

    [MaxLength(150)]
    public string Name { get; set; } = "";

    [MaxLength(200)]
    public string? AddressLine { get; set; }

    /// <summary>Metro Manila city or municipality display name for public listings.</summary>
    [MaxLength(80)]
    public string City { get; set; } = "";

    public decimal? Latitude { get; set; }

    public decimal? Longitude { get; set; }

    /// <summary>Only a published number; never invented for a real place.</summary>
    [MaxLength(40)]
    public string? Phone { get; set; }

    /// <summary>Opening hours as published, e.g. "Mon–Sat 8:00 AM–5:00 PM". Never invented for a real place.</summary>
    [MaxLength(120)]
    public string? Hours { get; set; }

    public DateTime CreatedAt { get; set; }

    public DateTime UpdatedAt { get; set; }

    public ICollection<BloodRequest> BloodRequests { get; set; } = [];
}
