using Dugtong.Models.Enums;

namespace Dugtong.ViewModels.Admin;

public sealed class VerificationReviewViewModel
{
    public int VerificationId { get; init; }
    public VerificationStatus Status { get; init; }
    public int AttemptNumber { get; init; }
    public string FullName { get; init; } = "";
    public string? Email { get; init; }
    public string? PhoneNumber { get; init; }
    public string Address { get; init; } = "";
    public MetroManilaCity City { get; init; }
    public BloodType DeclaredBloodType { get; init; }
    public DateTime SubmittedAtUtc { get; init; }
    public string? Remarks { get; init; }
    public IReadOnlyList<ReviewDocumentViewModel> Documents { get; init; } = [];
    public IReadOnlyList<PreviousAttemptViewModel> PreviousAttempts { get; init; } = [];
    public ReviewDecisionViewModel Decision { get; init; } = new();
    public bool CanDecide => Status == VerificationStatus.Pending;
}

public sealed record ReviewDocumentViewModel(
    int DocumentId, DocumentType DocumentType, string OriginalFileName, string ContentType, bool IsImage, bool IsPdf);

public sealed record PreviousAttemptViewModel(
    VerificationStatus Status, DateTime SubmittedAtUtc, DateTime? DecidedAtUtc, string? Remarks);
