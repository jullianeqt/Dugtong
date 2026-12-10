using System.ComponentModel.DataAnnotations;

namespace Dugtong.Models.Enums;

public enum RequestStatus
{
    [Display(Name = "Open")]
    Open = 0,

    [Display(Name = "Matched")]
    Matched = 1,

    [Display(Name = "Fulfilled")]
    Fulfilled = 2,

    [Display(Name = "Expired")]
    Expired = 3,

    [Display(Name = "Removed")]
    Removed = 4,
}
