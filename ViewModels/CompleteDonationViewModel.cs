using System.ComponentModel.DataAnnotations;

namespace Dugtong.ViewModels;

/// <summary>Form posted by the request owner to record that an accepted donor actually donated.</summary>
public class CompleteDonationViewModel
{
    [Required]
    [DataType(DataType.Date)]
    [Display(Name = "Donation date")]
    public DateOnly DonationDate { get; set; }
}
