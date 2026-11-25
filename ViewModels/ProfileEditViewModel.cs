using System.ComponentModel.DataAnnotations;
using Dugtong.Models.Enums;
using Microsoft.AspNetCore.Http;

namespace Dugtong.ViewModels;

/// <summary>Form model for Donor/Profile/Edit. Never carries a user id.</summary>
public class ProfileEditViewModel
{
    [Required, StringLength(100), Display(Name = "Full name (as on your ID)")]
    public string FullName { get; set; } = "";

    [Required, RegularExpression(@"^(09|\+639)\d{9}$", ErrorMessage = "Use 09XXXXXXXXX")]
    [Display(Name = "Mobile number")]
    public string PhoneNumber { get; set; } = "";

    [Required, StringLength(200), Display(Name = "House no., street, barangay")]
    public string AddressLine { get; set; } = "";

    [Required, Display(Name = "City (Metro Manila)")]
    public MetroManilaCity? City { get; set; }

    [Required, Display(Name = "Blood type")]
    public BloodType? BloodType { get; set; }

    // Re-verification step (only used when a verified user changes name or blood type).
    [Display(Name = "I understand I will need to be re-verified")]
    public bool ConfirmReverification { get; set; }

    [Display(Name = "Government ID")]
    public IFormFile? GovernmentId { get; set; }

    [Display(Name = "Blood type proof")]
    public DocumentType? ProofType { get; set; }

    [Display(Name = "Blood type proof file")]
    public IFormFile? BloodTypeProof { get; set; }

    // Set by the controller for the view; ignored on post.
    public bool NeedsReverification { get; set; }
    public bool IsVerified { get; set; }
}
