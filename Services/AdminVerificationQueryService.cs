using Dugtong.Data;
using Dugtong.Models;
using Dugtong.Models.Enums;
using Microsoft.EntityFrameworkCore;

namespace Dugtong.Services;

public class AdminVerificationQueryService(ApplicationDbContext db) : IAdminVerificationQueryService
{
    private IQueryable<AccountVerification> LatestPerUser() =>
        db.AccountVerifications.AsNoTracking().Where(v => !db.AccountVerifications.Any(o =>
            o.UserId == v.UserId &&
            (o.SubmittedAt > v.SubmittedAt ||
             (o.SubmittedAt == v.SubmittedAt && o.AccountVerificationId > v.AccountVerificationId))));

    public async Task<IReadOnlyList<VerificationQueueItem>> ListLatestAsync(VerificationStatus status, string? q = null)
    {
        var query = LatestPerUser().Where(v => v.Status == status);
        if (!string.IsNullOrWhiteSpace(q))
        {
            // Compare lower-cased values so the search is case-insensitive under any collation (incl. SQLite in tests).
            var term = q.Trim().ToLowerInvariant();
            query = query.Where(v => v.User.FullName.ToLower().Contains(term) || (v.User.Email != null && v.User.Email.ToLower().Contains(term)));
        }
        query = status == VerificationStatus.Pending
            ? query.OrderBy(v => v.SubmittedAt).ThenBy(v => v.AccountVerificationId)
            : query.OrderByDescending(v => v.SubmittedAt).ThenByDescending(v => v.AccountVerificationId);

        var rows = await query.Select(v => new
        {
            v.AccountVerificationId, v.User.FullName, v.User.Email, v.User.PhoneNumber, v.User.City,
            v.DeclaredBloodType, v.SubmittedAt, v.Status,
            Attempt = db.AccountVerifications.Count(o => o.UserId == v.UserId &&
                (o.SubmittedAt < v.SubmittedAt ||
                 (o.SubmittedAt == v.SubmittedAt && o.AccountVerificationId <= v.AccountVerificationId))),
        }).ToListAsync();

        return rows.Select(r => new VerificationQueueItem(r.AccountVerificationId, r.FullName, r.Email,
            r.PhoneNumber, r.City, r.DeclaredBloodType, r.SubmittedAt, r.Attempt, r.Status)).ToList();
    }

    public Task<int> CountPendingAsync() =>
        LatestPerUser().CountAsync(v => v.Status == VerificationStatus.Pending);

    public async Task<VerificationReviewDetails?> GetReviewAsync(int verificationId)
    {
        var v = await db.AccountVerifications.AsNoTracking()
            .Include(x => x.User).Include(x => x.Documents)
            .FirstOrDefaultAsync(x => x.AccountVerificationId == verificationId);
        if (v is null) return null;

        var all = await db.AccountVerifications.AsNoTracking()
            .Where(x => x.UserId == v.UserId)
            .OrderBy(x => x.SubmittedAt).ThenBy(x => x.AccountVerificationId)
            .ToListAsync();
        var earlier = all.TakeWhile(x => x.AccountVerificationId != v.AccountVerificationId).ToList();
        return new VerificationReviewDetails(v, v.User, earlier.Count + 1,
            earlier.OrderByDescending(x => x.SubmittedAt).ToList());
    }

    public Task<VerificationDocument?> GetDocumentAsync(int documentId) =>
        db.VerificationDocuments.AsNoTracking().FirstOrDefaultAsync(d => d.VerificationDocumentId == documentId);
}
