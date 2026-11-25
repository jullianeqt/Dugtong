using Dugtong.Models;
using Dugtong.Models.Enums;

namespace Dugtong.ViewModels;

/// <summary>Read-only view of the signed-in user's latest verification.</summary>
public class VerificationStatusViewModel
{
    public VerificationStatus Status { get; init; }
    public DateTime SubmittedAt { get; init; }
    public BloodType DeclaredBloodType { get; init; }

    /// <summary>Only populated when the verification was rejected.</summary>
    public string? Remarks { get; init; }

    public IReadOnlyList<VerificationDocumentItem> Documents { get; init; } = [];

    /// <summary>True when the user can submit new documents after a rejection.</summary>
    public bool CanResubmit => Status == VerificationStatus.Rejected;

    /// <summary>True when a Pending submission has no documents yet (after a name or blood type change).</summary>
    public bool NeedsDocuments => Status == VerificationStatus.Pending && Documents.Count == 0;

    public static VerificationStatusViewModel From(AccountVerification v) => new()
    {
        Status = v.Status,
        SubmittedAt = v.SubmittedAt,
        DeclaredBloodType = v.DeclaredBloodType,
        Remarks = v.Status == VerificationStatus.Rejected ? v.Remarks : null,
        Documents = v.Documents
            .OrderBy(d => d.VerificationDocumentId)
            .Select(d => new VerificationDocumentItem(d.VerificationDocumentId, d.DocumentType, d.OriginalFileName))
            .ToList(),
    };
}

public sealed record VerificationDocumentItem(int Id, DocumentType DocumentType, string OriginalFileName);
