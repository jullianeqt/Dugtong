using Dugtong.Models;
using Dugtong.Models.Enums;

namespace Dugtong.Services;

public interface IAccountVerificationService
{
    /// <summary>
    /// Adds one Pending <see cref="AccountVerification"/> with its documents and saves it.
    /// Uses the caller's ambient transaction, if any; it never commits one itself.
    /// </summary>
    Task<AccountVerification> CreatePendingAsync(
        string userId,
        BloodType declaredBloodType,
        IEnumerable<NewVerificationDocument> documents,
        CancellationToken ct = default);
}

/// <summary>A stored file and the kind of document it is.</summary>
public sealed record NewVerificationDocument(DocumentType DocumentType, StoredFile File);
