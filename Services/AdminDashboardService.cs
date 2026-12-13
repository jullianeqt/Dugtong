using Dugtong.Constants;
using Dugtong.Data;
using Dugtong.Models;
using Dugtong.Models.Enums;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace Dugtong.Services;

public class AdminDashboardService(
    ApplicationDbContext db,
    UserManager<ApplicationUser> users,
    IAdminVerificationQueryService verificationQueries,
    IBloodRequestService requests,
    TimeProvider timeProvider) : IAdminDashboardService
{
    private const int MaxUserRows = 200;

    private IQueryable<ApplicationUser> NonAdminUsers() =>
        db.Users.Where(u => !db.UserRoles.Any(ur => ur.UserId == u.Id &&
            db.Roles.Any(r => r.Id == ur.RoleId && r.Name == Roles.Admin)));

    public async Task<AdminStats> GetStatsAsync()
    {
        var now = requests.Now;
        var all = db.BloodRequests.AsNoTracking();

        var open = await all.CountAsync(r => r.Status == RequestStatus.Open && r.Deadline > now);
        var matched = await all.CountAsync(r => r.Status == RequestStatus.Matched && r.Deadline > now);
        var fulfilled = await all.CountAsync(r => r.Status == RequestStatus.Fulfilled);
        var removed = await all.CountAsync(r => r.Status == RequestStatus.Removed);
        var expired = await all.CountAsync(r => r.Status == RequestStatus.Expired ||
            ((r.Status == RequestStatus.Open || r.Status == RequestStatus.Matched) && r.Deadline <= now));

        var byBlood = await NonAdminUsers().Where(u => u.DonorProfile != null)
            .GroupBy(u => u.DonorProfile!.BloodType)
            .Select(g => new { g.Key, Count = g.Count() }).ToListAsync();
        var byCity = await NonAdminUsers().GroupBy(u => u.City)
            .Select(g => new { g.Key, Count = g.Count() }).ToListAsync();

        var recent = await all.OrderByDescending(r => r.CreatedAt).ThenByDescending(r => r.BloodRequestId)
            .Take(10)
            .Select(r => new { r.BloodRequestId, r.Requester.FullName, r.BloodType, r.Hospital, r.City, r.Status, r.Deadline, r.CreatedAt })
            .ToListAsync();

        return new AdminStats(
            await verificationQueries.CountPendingAsync(),
            await NonAdminUsers().CountAsync(),
            byBlood.OrderBy(x => x.Key).Select(x => (x.Key, x.Count)).ToList(),
            byCity.OrderBy(x => x.Key).Select(x => (x.Key, x.Count)).ToList(),
            new RequestStatusCounts(open, matched, fulfilled, expired, removed),
            await db.DonationHistories.CountAsync(),
            recent.Select(r => new RecentRequestRow(r.BloodRequestId, r.FullName, r.BloodType, r.Hospital, r.City,
                r.Status is RequestStatus.Open or RequestStatus.Matched && r.Deadline <= now ? RequestStatus.Expired : r.Status,
                r.CreatedAt)).ToList());
    }

    public async Task<IReadOnlyList<UserListRow>> ListUsersAsync(string? q, MetroManilaCity? city, BloodType? bloodType)
    {
        var query = NonAdminUsers().AsNoTracking();
        if (!string.IsNullOrWhiteSpace(q))
        {
            // PostgreSQL LIKE is case-sensitive, so compare lower-cased values.
            var term = q.Trim().ToLowerInvariant();
            query = query.Where(u => u.FullName.ToLower().Contains(term) || (u.Email != null && u.Email.ToLower().Contains(term)));
        }
        if (city is not null) query = query.Where(u => u.City == city);
        if (bloodType is not null) query = query.Where(u => u.DonorProfile != null && u.DonorProfile.BloodType == bloodType);

        var rows = await query.OrderBy(u => u.FullName).ThenBy(u => u.Id).Take(MaxUserRows)
            .Select(u => new
            {
                u.Id, u.FullName, u.Email, u.City, u.LockoutEnd,
                BloodType = u.DonorProfile != null ? (BloodType?)u.DonorProfile.BloodType : null,
                Verification = db.AccountVerifications.Where(v => v.UserId == u.Id)
                    .OrderByDescending(v => v.SubmittedAt).ThenByDescending(v => v.AccountVerificationId)
                    .Select(v => (VerificationStatus?)v.Status).FirstOrDefault(),
            }).ToListAsync();

        var now = timeProvider.GetUtcNow();
        return rows.Select(r => new UserListRow(r.Id, r.FullName, r.Email, r.City, r.BloodType, r.Verification,
            r.LockoutEnd is { } end && end > now)).ToList();
    }

    public async Task<LockOutcome> LockAsync(string adminId, string userId)
    {
        if (userId == adminId) return LockOutcome.NotAllowed;
        var user = await users.FindByIdAsync(userId);
        if (user is null) return LockOutcome.NotFound;
        if (await users.IsInRoleAsync(user, Roles.Admin)) return LockOutcome.NotAllowed;

        await users.SetLockoutEnabledAsync(user, true);
        var result = await users.SetLockoutEndDateAsync(user, DateTimeOffset.MaxValue);
        if (!result.Succeeded) return LockOutcome.NotAllowed;

        // A lockout only blocks the next sign-in. Changing the security stamp also ends the sessions
        // the user already has (checked by the SecurityStampValidator, see Program.cs).
        await users.UpdateSecurityStampAsync(user);
        return LockOutcome.Success;
    }

    public async Task<LockOutcome> UnlockAsync(string userId)
    {
        var user = await users.FindByIdAsync(userId);
        if (user is null) return LockOutcome.NotFound;
        await users.SetLockoutEndDateAsync(user, null);
        await users.ResetAccessFailedCountAsync(user);
        return LockOutcome.Success;
    }
}
