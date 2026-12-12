using System.ComponentModel.DataAnnotations;

namespace Dugtong.Models;

/// <summary>
/// A blood drive anywhere in the Philippines, posted by admins. Visitors can download it as an .ics file;
/// nothing about them is stored.
/// </summary>
public class BloodDrive
{
    public int BloodDriveId { get; set; }

    [MaxLength(150)]
    public string Title { get; set; } = "";

    [MaxLength(150)]
    public string? Organizer { get; set; }

    [MaxLength(200)]
    public string Venue { get; set; } = "";

    [MaxLength(80)]
    public string City { get; set; } = "";

    public decimal Latitude { get; set; }

    public decimal Longitude { get; set; }

    /// <summary>UTC.</summary>
    public DateTime StartsAt { get; set; }

    /// <summary>UTC. Always after <see cref="StartsAt"/>; the drive is listed until it ends.</summary>
    public DateTime EndsAt { get; set; }

    [MaxLength(1000)]
    public string? Details { get; set; }

    public DateTime CreatedAt { get; set; }

    public DateTime UpdatedAt { get; set; }
}
