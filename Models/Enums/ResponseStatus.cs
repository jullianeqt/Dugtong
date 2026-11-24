using System.ComponentModel.DataAnnotations;

namespace Dugtong.Models.Enums;

public enum ResponseStatus
{
    [Display(Name = "Pending")]
    Pending = 0,

    [Display(Name = "Accepted")]
    Accepted = 1,

    [Display(Name = "Declined")]
    Declined = 2,

    [Display(Name = "Completed")]
    Completed = 3,

    [Display(Name = "Cancelled")]
    Cancelled = 4,
}
