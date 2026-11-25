using Dugtong.Data;
using Dugtong.Models;
using Dugtong.Models.Enums;
using Microsoft.EntityFrameworkCore;

namespace Dugtong.Services;

public class AccountVerificationService(ApplicationDbContext db, TimeProvider time) : IAccountVerificationService
{
    public async Task<bool> IsVerifiedAsync(string userId)
    {
        var status = await db.AccountVerifications
            .Where(v => v.UserId == userId)
            .OrderByDescending(v => v.SubmittedAt).ThenByDescending(v => v.AccountVerificationId)
            .Select(v => (VerificationStatus?)v.Status)
            .FirstOrDefaultAsync();
        return status == VerificationStatus.Approved;
    }

    public Task<AccountVerification?> GetLatestAsync(string userId) =>
        db.AccountVerifications
            .Include(v => v.Documents)
            .Where(v => v.UserId == userId)
            .OrderByDescending(v => v.SubmittedAt).ThenByDescending(v => v.AccountVerificationId)
            .FirstOrDefaultAsync();

    public async Task CreatePendingAsync(string userId, BloodType declared, IEnumerable<StoredDocument> docs)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(userId);
        ArgumentNullException.ThrowIfNull(docs);
        AddPending(userId, declared, docs);
        await db.SaveChangesAsync();
    }

    public async Task ApproveAsync(int verificationId, string adminId)
    {
        var v = await LoadPendingAsync(verificationId);
        var now = Now();
        v.Status = VerificationStatus.Approved;
        v.AdminId = adminId;
        v.DateVerified = now;
        v.Remarks = null;

        var profile = await db.DonorProfiles.FirstOrDefaultAsync(p => p.UserId == v.UserId);
        if (profile is null)
        {
            db.DonorProfiles.Add(new DonorProfile
            {
                UserId = v.UserId,
                BloodType = v.DeclaredBloodType,
                CreatedAt = now,
                UpdatedAt = now,
            });
        }
        else
        {
            profile.BloodType = v.DeclaredBloodType;
            profile.UpdatedAt = now;
        }

        await db.SaveChangesAsync();
    }

    public async Task RejectAsync(int verificationId, string adminId, string remarks)
    {
        if (string.IsNullOrWhiteSpace(remarks))
            throw new ArgumentException("Remarks are required when rejecting.", nameof(remarks));

        var v = await LoadPendingAsync(verificationId);
        v.Status = VerificationStatus.Rejected;
        v.AdminId = adminId;
        v.DateVerified = Now();
        v.Remarks = remarks.Trim();
        await db.SaveChangesAsync();
    }

    public async Task ResubmitAsync(string userId, BloodType declared, IEnumerable<StoredDocument> docs)
    {
        ArgumentNullException.ThrowIfNull(docs);
        var latest = await GetLatestAsync(userId);
        if (latest is null || latest.Status != VerificationStatus.Rejected)
            throw new InvalidOperationException("Only a rejected verification can be resubmitted.");

        AddPending(userId, declared, docs);
        await db.SaveChangesAsync();
    }

    public async Task RequireReverificationAsync(
        string userId, BloodType newDeclared, IEnumerable<StoredDocument>? docs = null)
    {
        // One SaveChanges: any other tracked changes on this scoped context commit together with the row.
        AddPending(userId, newDeclared, docs ?? []);
        await db.SaveChangesAsync();
    }

    public async Task AttachDocumentsAsync(string userId, IEnumerable<StoredDocument> docs)
    {
        ArgumentNullException.ThrowIfNull(docs);
        var latest = await GetLatestAsync(userId);
        if (latest is null || latest.Status != VerificationStatus.Pending || latest.Documents.Count > 0)
            throw new InvalidOperationException("There is no pending verification waiting for documents.");

        var now = Now();
        foreach (var d in docs)
        {
            latest.Documents.Add(new VerificationDocument
            {
                DocumentType = d.DocumentType,
                StoredFileName = d.File.StoredFileName,
                OriginalFileName = d.File.OriginalFileName,
                ContentType = d.File.ContentType,
                SizeBytes = d.File.SizeBytes,
                UploadedAt = now,
            });
        }
        await db.SaveChangesAsync();
    }

    public Task<VerificationDocument?> FindDocumentForViewerAsync(int documentId, string viewerId, bool isAdmin) =>
        db.VerificationDocuments
            .Where(d => d.VerificationDocumentId == documentId
                        && (isAdmin || d.AccountVerification.UserId == viewerId))
            .FirstOrDefaultAsync();

    public IQueryable<ApplicationUser> WhereVerified(IQueryable<ApplicationUser> users) =>
        users.Where(u => db.AccountVerifications
            .Where(v => v.UserId == u.Id)
            .OrderByDescending(v => v.SubmittedAt).ThenByDescending(v => v.AccountVerificationId)
            .Select(v => v.Status)
            .FirstOrDefault() == VerificationStatus.Approved);

    private DateTime Now() => time.GetUtcNow().UtcDateTime;

    private void AddPending(string userId, BloodType declared, IEnumerable<StoredDocument> docs)
    {
        var now = Now();
        var v = new AccountVerification
        {
            UserId = userId,
            Status = VerificationStatus.Pending,
            DeclaredBloodType = declared,
            SubmittedAt = now,
        };
        foreach (var d in docs)
        {
            v.Documents.Add(new VerificationDocument
            {
                DocumentType = d.DocumentType,
                StoredFileName = d.File.StoredFileName,
                OriginalFileName = d.File.OriginalFileName,
                ContentType = d.File.ContentType,
                SizeBytes = d.File.SizeBytes,
                UploadedAt = now,
            });
        }
        db.AccountVerifications.Add(v);
    }

    private async Task<AccountVerification> LoadPendingAsync(int verificationId)
    {
        var v = await db.AccountVerifications.FirstOrDefaultAsync(x => x.AccountVerificationId == verificationId)
            ?? throw new InvalidOperationException("Verification not found.");
        if (v.Status != VerificationStatus.Pending)
            throw new InvalidOperationException("This verification has already been decided.");
        return v;
    }
}
