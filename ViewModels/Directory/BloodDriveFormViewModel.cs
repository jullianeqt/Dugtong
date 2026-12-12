using System.ComponentModel.DataAnnotations;
using Dugtong.Helpers;
using Dugtong.Models;

namespace Dugtong.ViewModels.Directory;

/// <summary>Admin create/edit form for a blood drive. Start and end are Manila wall-clock times.</summary>
public sealed class BloodDriveFormViewModel
{
    [Required, StringLength(150)]
    public string Title { get; set; } = "";

    [StringLength(150)]
    public string? Organizer { get; set; }

    [Required, StringLength(200)]
    public string Venue { get; set; } = "";

    [Required, StringLength(80)]
    public string City { get; set; } = "";

    [Required(ErrorMessage = "Set the location on the map.")]
    public decimal? Latitude { get; set; }

    [Required(ErrorMessage = "Set the location on the map.")]
    public decimal? Longitude { get; set; }

    /// <summary>Manila wall-clock time, as entered in a datetime-local field.</summary>
    [Required, DataType(DataType.DateTime)]
    [Display(Name = "Starts (PH time)")]
    public DateTime? StartsAt { get; set; }

    /// <summary>Manila wall-clock time, as entered in a datetime-local field.</summary>
    [Required, DataType(DataType.DateTime)]
    [Display(Name = "Ends (PH time)")]
    public DateTime? EndsAt { get; set; }

    [StringLength(1000)]
    public string? Details { get; set; }

    public static BloodDriveFormViewModel FromEntity(BloodDrive drive) => new()
    {
        Title = drive.Title,
        Organizer = drive.Organizer,
        Venue = drive.Venue,
        City = drive.City,
        Latitude = drive.Latitude,
        Longitude = drive.Longitude,
        StartsAt = ManilaTime.ToManila(drive.StartsAt),
        EndsAt = ManilaTime.ToManila(drive.EndsAt),
        Details = drive.Details,
    };
}
