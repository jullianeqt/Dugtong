using Dugtong.Models;
using Dugtong.Models.Enums;

namespace Dugtong.Services;

/// <summary>A saved upload plus the kind of document it is, ready to attach to a submission.</summary>
public sealed record StoredDocument(DocumentType DocumentType, StoredFile File);

/// <summary>
/// Single home of the verification rules. A user is verified when their latest
/// <see cref="AccountVerification"/> (by SubmittedAt) is Approved.
/// </summary>
public interface IAccountVerificationService
{
    /// <summary>True when the user's latest verification is Approved.</summary>
    Task<bool> IsVerifiedAsync(string userId);

    /// <summary>The user's most recent verification (documents included), or null.</summary>
    Task<AccountVerification?> GetLatestAsync(string userId);

    /// <summary>Creates a Pending verification. Called by registration (#17).</summary>
    Task CreatePendingAsync(string userId, BloodType declared, IEnumerable<StoredDocument> docs);

    /// <summary>Approves a Pending verification and copies the declared blood type to the DonorProfile.</summary>
    /// <exception cref="InvalidOperationException">Not found or already decided.</exception>
    Task ApproveAsync(int verificationId, string adminId);

    /// <summary>Rejects a Pending verification. Remarks are required.</summary>
    /// <exception cref="ArgumentException">Remarks are empty.</exception>
    /// <exception cref="InvalidOperationException">Not found or already decided.</exception>
    Task RejectAsync(int verificationId, string adminId, string remarks);

    /// <summary>Submits new documents after a rejection. The latest verification must be Rejected.</summary>
    /// <exception cref="InvalidOperationException">The latest verification is not Rejected.</exception>
    Task ResubmitAsync(string userId, BloodType declared, IEnumerable<StoredDocument> docs);

    /// <summary>
    /// Starts a new Pending verification after a name or blood type change, which makes the user
    /// unverified until an admin approves it. With <paramref name="docs"/> the row and its documents
    /// are saved in one SaveChanges (together with any other pending changes on the same context);
    /// without them the row is created empty and documents are attached later.
    /// </summary>
    Task RequireReverificationAsync(string userId, BloodType newDeclared, IEnumerable<StoredDocument>? docs = null);

    /// <summary>
    /// Attaches documents to the user's latest verification when it is Pending and has none
    /// (the row <see cref="RequireReverificationAsync"/> creates).
    /// </summary>
    /// <exception cref="InvalidOperationException">The latest verification is not an empty Pending one.</exception>
    Task AttachDocumentsAsync(string userId, IEnumerable<StoredDocument> docs);

    /// <summary>
    /// Finds a document the viewer may open: it must belong to one of the viewer's own
    /// verifications, unless the viewer is an admin. Returns null otherwise.
    /// </summary>
    Task<VerificationDocument?> FindDocumentForViewerAsync(int documentId, string viewerId, bool isAdmin);

    /// <summary>Filters users to those whose latest verification is Approved. Translates to SQL.</summary>
    IQueryable<ApplicationUser> WhereVerified(IQueryable<ApplicationUser> users);
}
