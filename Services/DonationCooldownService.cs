using System.Linq.Expressions;
using Dugtong.Data;
using Dugtong.Models;
using Microsoft.EntityFrameworkCore;

namespace Dugtong.Services;

public class DonationCooldownService(ApplicationDbContext db, TimeProvider timeProvider) : IDonationCooldownService
{
    public const int CooldownMonths = 3;

    public async Task<DateOnly?> GetLastDonationDateAsync(int donorProfileId)
    {
        var dates = await db.DonationHistories
            .AsNoTracking()
            .Where(h => h.DonorProfileId == donorProfileId)
            .Select(h => h.DonationDate)
            .ToListAsync();

        return dates.Count == 0 ? null : dates.Max();
    }

    public async Task<DateOnly?> GetNextEligibleDateAsync(int donorProfileId)
    {
        var last = await GetLastDonationDateAsync(donorProfileId);
        return last?.AddMonths(CooldownMonths);
    }

    public async Task<bool> IsInCooldownAsync(int donorProfileId)
    {
        var next = await GetNextEligibleDateAsync(donorProfileId);
        return next is not null && Today() < next.Value;
    }

    public Expression<Func<DonorProfile, bool>> NotInCooldown(DateOnly today) =>
        p => !p.DonationHistories.Any()
             || p.DonationHistories.Max(h => h.DonationDate).AddMonths(CooldownMonths) <= today;

    private DateOnly Today() => Helpers.ManilaTime.DateOf(timeProvider.GetUtcNow().UtcDateTime);   // Manila calendar date
}
