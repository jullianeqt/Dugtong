using System.ComponentModel.DataAnnotations;

namespace Dugtong.Models.Enums;

public enum Urgency
{
    [Display(Name = "Normal")]
    Normal = 0,

    [Display(Name = "High")]
    High = 1,

    [Display(Name = "Critical")]
    Critical = 2,
}
