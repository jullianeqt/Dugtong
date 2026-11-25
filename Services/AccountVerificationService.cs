using Dugtong.Data;
using Dugtong.Models;
using Dugtong.Models.Enums;

namespace Dugtong.Services;

public sealed class AccountVerificationService : IAccountVerificationService
{
    private readonly ApplicationDbContext _db;
    private readonly TimeProvider _time;

    public AccountVerificationService(ApplicationDbContext db, TimeProvider? time = null)
    {
        _db = db;
        _time = time ?? TimeProvider.System;
    }

    public async Task<AccountVerification> CreatePendingAsync(
        string userId,
        BloodType declaredBloodType,
        IEnumerable<NewVerificationDocument> documents,
        CancellationToken ct = default)
    {
        var now = _time.GetUtcNow().UtcDateTime;
        var verification = new AccountVerification
        {
            UserId = userId,
            Status = VerificationStatus.Pending,
            DeclaredBloodType = declaredBloodType,
            SubmittedAt = now,
        };

        foreach (var doc in documents)
        {
            verification.Documents.Add(new VerificationDocument
            {
                DocumentType = doc.DocumentType,
                StoredFileName = doc.File.StoredFileName,
                OriginalFileName = doc.File.OriginalFileName,
                ContentType = doc.File.ContentType,
                SizeBytes = doc.File.SizeBytes,
                UploadedAt = now,
            });
        }

        _db.AccountVerifications.Add(verification);
        await _db.SaveChangesAsync(ct);
        return verification;
    }
}
