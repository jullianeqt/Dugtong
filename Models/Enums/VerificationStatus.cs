using System.ComponentModel.DataAnnotations;

namespace Dugtong.Models.Enums;

public enum VerificationStatus
{
    [Display(Name = "Pending")]
    Pending = 0,

    [Display(Name = "Approved")]
    Approved = 1,

    [Display(Name = "Rejected")]
    Rejected = 2,
}
