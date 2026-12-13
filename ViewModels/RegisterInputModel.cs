using System.ComponentModel.DataAnnotations;
using Dugtong.Models.Enums;
using Microsoft.AspNetCore.Http;

namespace Dugtong.ViewModels;

/// <summary>Form model for the Register page. Never bound to entities.</summary>
public class RegisterInputModel
{
    [Required, StringLength(100), Display(Name = "Full name (as on your ID)")]
    public string FullName { get; set; } = "";

    // "+" aliases are refused (one inbox, one account), and the
    // domain is matched in any letter case. Explicit classes instead of (?i) so client-side validation works too.
    [Required, EmailAddress, RegularExpression(@"^\s*[A-Za-z0-9._-]+@[Gg][Mm][Aa][Ii][Ll]\.[Cc][Oo][Mm]\s*$",
        ErrorMessage = "Please use a Gmail address (@gmail.com) without a \"+\" alias.")]
    public string Email { get; set; } = "";

    [Required, RegularExpression(@"^(09|\+639)\d{9}$", ErrorMessage = "Use 09XXXXXXXXX")]
    [Display(Name = "Mobile number")]
    public string PhoneNumber { get; set; } = "";

    [Required, StringLength(200), Display(Name = "House no., street, barangay")]
    public string AddressLine { get; set; } = "";

    [Required, Display(Name = "City (Metro Manila)")]
    public MetroManilaCity? City { get; set; }

    [Required, Display(Name = "Blood type")]
    public BloodType? BloodType { get; set; }

    [Required(ErrorMessage = "Please upload your government ID."), Display(Name = "Government ID")]
    public IFormFile? GovernmentId { get; set; }

    /// <summary>Only the three proof types are allowed (not <see cref="DocumentType.GovernmentId"/>).</summary>
    [Required, Display(Name = "Blood type proof")]
    public DocumentType? ProofType { get; set; }

    [Required(ErrorMessage = "Please upload your blood type proof file."), Display(Name = "Blood type proof file")]
    public IFormFile? BloodTypeProof { get; set; }

    [Required, StringLength(100, MinimumLength = 8), DataType(DataType.Password)]
    public string Password { get; set; } = "";

    [DataType(DataType.Password), Display(Name = "Confirm password")]
    [Compare(nameof(Password), ErrorMessage = "The password and confirmation password do not match.")]
    public string ConfirmPassword { get; set; } = "";

    [Range(typeof(bool), "true", "true", ErrorMessage = "Please agree to the privacy notice.")]
    [Display(Name = "I agree to the privacy notice")]
    public bool AgreeToPrivacyNotice { get; set; }
}
