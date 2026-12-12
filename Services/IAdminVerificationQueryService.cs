using Dugtong.Models;
using Dugtong.Models.Enums;

namespace Dugtong.Services;

/// <summary>One account in the admin verification queue (its latest submission).</summary>
public sealed record VerificationQueueItem(
    int VerificationId, string FullName, string? Email, string? PhoneNumber, MetroManilaCity City,
    BloodType DeclaredBloodType, DateTime SubmittedAtUtc, int AttemptNumber, VerificationStatus Status);

/// <summary>A submission with the user details and earlier attempts, for the admin review page.</summary>
public sealed record VerificationReviewDetails(
    AccountVerification Verification, ApplicationUser User, int AttemptNumber,
    IReadOnlyList<AccountVerification> PreviousAttempts);

/// <summary>Read-side queries for admin verification review. Role checks belong to the controller.</summary>
public interface IAdminVerificationQueryService
{
    /// <summary>Accounts whose latest submission has the given status. Pending is oldest first, others newest first.</summary>
    /// <param name="q">Optional name or email search.</param>
    Task<IReadOnlyList<VerificationQueueItem>> ListLatestAsync(VerificationStatus status, string? q = null);

    /// <summary>Number of accounts whose latest submission is Pending.</summary>
    Task<int> CountPendingAsync();

    /// <summary>Null when the verification does not exist.</summary>
    Task<VerificationReviewDetails?> GetReviewAsync(int verificationId);

    /// <summary>Document metadata for streaming, or null.</summary>
    Task<VerificationDocument?> GetDocumentAsync(int documentId);
}
