using System.ComponentModel.DataAnnotations;

namespace Dugtong.ViewModels.Admin;

public sealed class ReviewDecisionViewModel
{
    [Required(ErrorMessage = "Remarks are required when rejecting."), StringLength(500)]
    public string Remarks { get; set; } = "";
}
