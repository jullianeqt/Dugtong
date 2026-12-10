using System.ComponentModel.DataAnnotations;
using Dugtong.Models.Enums;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.AspNetCore.Mvc.Rendering;

namespace Dugtong.ViewModels;

/// <summary>Form model for resubmitting (or first attaching) verification documents.</summary>
public class ResubmitDocumentsViewModel
{
    [Required, Display(Name = "Blood type")]
    public BloodType? DeclaredBloodType { get; set; }

    [Required(ErrorMessage = "Please upload your government ID."), Display(Name = "Government ID")]
    public IFormFile? GovernmentId { get; set; }

    /// <summary>Only the three proof types are allowed (not <see cref="DocumentType.GovernmentId"/>).</summary>
    [Required, Display(Name = "Blood type proof")]
    public DocumentType? ProofType { get; set; }

    [Required(ErrorMessage = "Please upload your blood type proof file."), Display(Name = "Blood type proof file")]
    public IFormFile? BloodTypeProof { get; set; }

    /// <summary>True when attaching to an empty Pending submission; the blood type is then fixed.</summary>
    [BindNever]
    public bool IsAttach { get; set; }

    [BindNever]
    public IReadOnlyList<SelectListItem> BloodTypes { get; set; } = [];

    [BindNever]
    public IReadOnlyList<SelectListItem> ProofTypes { get; set; } = [];
}
