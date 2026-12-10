using Dugtong.Data;
using Dugtong.Models.Enums;
using Microsoft.EntityFrameworkCore;

namespace Dugtong.Services;

public class PublicStatsService(
    ApplicationDbContext db,
    IAccountVerificationService verification,
    TimeProvider timeProvider) : IPublicStatsService
{
    public async Task<PublicStats> GetAsync(CancellationToken ct = default)
    {
        var now = timeProvider.GetUtcNow().UtcDateTime;

        // A verified donor is an account whose latest verification is Approved and that has a donor profile.
        // Admin accounts have no verification rows, so they are never counted.
        var verifiedDonors = await verification.WhereVerified(db.Users.AsNoTracking())
            .CountAsync(u => u.DonorProfile != null, ct);

        var requests = db.BloodRequests.AsNoTracking();
        var open = await requests.CountAsync(r =>
            (r.Status == RequestStatus.Open || r.Status == RequestStatus.Matched) && r.Deadline > now, ct);
        var fulfilled = await requests.CountAsync(r => r.Status == RequestStatus.Fulfilled, ct);
        var donations = await db.DonationHistories.AsNoTracking().CountAsync(ct);

        return new PublicStats(verifiedDonors, open, fulfilled, donations);
    }
}
