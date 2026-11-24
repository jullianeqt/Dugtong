using System.ComponentModel.DataAnnotations;

namespace Dugtong.Models.Enums;

public enum BloodType
{
    [Display(Name = "O−")]
    ONegative = 0,

    [Display(Name = "O+")]
    OPositive = 1,

    [Display(Name = "A−")]
    ANegative = 2,

    [Display(Name = "A+")]
    APositive = 3,

    [Display(Name = "B−")]
    BNegative = 4,

    [Display(Name = "B+")]
    BPositive = 5,

    [Display(Name = "AB−")]
    ABNegative = 6,

    [Display(Name = "AB+")]
    ABPositive = 7,
}
