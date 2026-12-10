using System.ComponentModel.DataAnnotations;

namespace Dugtong.Models.Enums;

public enum AccountMode
{
    [Display(Name = "Donor")]
    Donor = 0,

    [Display(Name = "Requester")]
    Requester = 1,
}
