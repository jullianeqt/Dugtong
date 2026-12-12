using System.ComponentModel.DataAnnotations;

namespace Dugtong.Models;

/// <summary>
/// A blood bank anywhere in the Philippines, managed by admins and listed on the public /BloodBanks page.
/// </summary>
public class BloodBank
{
    public int BloodBankId { get; set; }

    [MaxLength(150)]
    public string Name { get; set; } = "";

    [MaxLength(200)]
    public string? AddressLine { get; set; }

    /// <summary>Free text: blood banks cover the whole country, not only the Metro Manila city list.</summary>
    [MaxLength(80)]
    public string City { get; set; } = "";

    public decimal Latitude { get; set; }

    public decimal Longitude { get; set; }

    /// <summary>Only a published number; never invented for a real place.</summary>
    [MaxLength(40)]
    public string? Phone { get; set; }

    /// <summary>Opening hours as published, e.g. "Mon–Sat 8:00 AM–5:00 PM". Never invented for a real place.</summary>
    [MaxLength(120)]
    public string? Hours { get; set; }

    public DateTime CreatedAt { get; set; }

    public DateTime UpdatedAt { get; set; }
}
