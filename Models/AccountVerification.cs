using System.ComponentModel.DataAnnotations;
using Dugtong.Models.Enums;

namespace Dugtong.Models;

/// <summary>
/// One verification submission for an account. A user is verified when their latest
/// submission (by <see cref="SubmittedAt"/>) is <see cref="VerificationStatus.Approved"/>.
/// There is intentionally no stored "IsVerified" flag.
/// </summary>
public class AccountVerification
{
    public int AccountVerificationId { get; set; }

    public string UserId { get; set; } = "";

    public ApplicationUser User { get; set; } = null!;

    /// <summary>The reviewing admin. Null until reviewed.</summary>
    public string? AdminId { get; set; }

    public ApplicationUser? Admin { get; set; }

    public VerificationStatus Status { get; set; } = VerificationStatus.Pending;

    /// <summary>The blood type the user claimed for this submission.</summary>
    public BloodType DeclaredBloodType { get; set; }

    public DateTime SubmittedAt { get; set; }

    /// <summary>Set when the submission is approved or rejected.</summary>
    public DateTime? DateVerified { get; set; }

    /// <summary>Required when rejected (enforced by the verification service).</summary>
    [MaxLength(500)]
    public string? Remarks { get; set; }

    public ICollection<VerificationDocument> Documents { get; set; } = [];
}
