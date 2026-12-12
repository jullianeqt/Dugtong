using System.ComponentModel.DataAnnotations;
using Dugtong.Models.Enums;

namespace Dugtong.ViewModels;

/// <summary>Create/Edit form for a blood request.</summary>
public class BloodRequestViewModel
{
    public const int HospitalMaxLength = 150;

    public int? BloodRequestId { get; set; }

    [Required, StringLength(10)]
    [RegularExpression(@"^[A-Za-z]\.?([A-Za-z]\.?){0,4}$", ErrorMessage = "Initials only, e.g. J.D.C.")]
    [Display(Name = "Patient initials")]
    public string PatientInitials { get; set; } = "";

    [Required(ErrorMessage = "Choose the blood type the patient needs.")]
    [Display(Name = "Blood type needed")]
    public BloodType? BloodType { get; set; }

    [Required, StringLength(HospitalMaxLength)]
    public string Hospital { get; set; } = "";

    /// <summary>Selected public blood bank. The server resolves all hospital and location data from this id.</summary>
    public int? BloodBankId { get; set; }

    [Required(ErrorMessage = "Choose a city.")]
    [Display(Name = "City (Metro Manila)")]
    public MetroManilaCity? City { get; set; }

    /// <summary>From the map pin or GPS. Null (with Longitude) means use the city centroid, approximate.</summary>
    public decimal? Latitude { get; set; }

    public decimal? Longitude { get; set; }

    [Range(1, 10, ErrorMessage = "Units needed must be between 1 and 10.")]
    [Display(Name = "Units needed")]
    public int UnitsNeeded { get; set; } = 1;

    [Required]
    public Urgency Urgency { get; set; } = Urgency.Normal;

    [Required, DataType(DataType.DateTime)]
    public DateTime Deadline { get; set; }
}
