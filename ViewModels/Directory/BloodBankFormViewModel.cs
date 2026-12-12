using System.ComponentModel.DataAnnotations;
using Dugtong.Models;

namespace Dugtong.ViewModels.Directory;

/// <summary>Admin create/edit form for a blood bank.</summary>
public sealed class BloodBankFormViewModel
{
    [Required, StringLength(150)]
    public string Name { get; set; } = "";

    [StringLength(200)]
    [Display(Name = "Address")]
    public string? AddressLine { get; set; }

    [Required, StringLength(80)]
    public string City { get; set; } = "";

    [Required(ErrorMessage = "Set the location on the map.")]
    public decimal? Latitude { get; set; }

    [Required(ErrorMessage = "Set the location on the map.")]
    public decimal? Longitude { get; set; }

    [StringLength(40)]
    [RegularExpression(@"^[0-9+()\-\s]{7,40}$", ErrorMessage = "Use digits, spaces, +, ( ) and - only.")]
    public string? Phone { get; set; }

    [StringLength(120)]
    public string? Hours { get; set; }

    public static BloodBankFormViewModel FromEntity(BloodBank bank) => new()
    {
        Name = bank.Name,
        AddressLine = bank.AddressLine,
        City = bank.City,
        Latitude = bank.Latitude,
        Longitude = bank.Longitude,
        Phone = bank.Phone,
        Hours = bank.Hours,
    };
}
