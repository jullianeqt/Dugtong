using System.Security.Cryptography;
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
    IFileStorageService files,
    TimeProvider timeProvider) : IAdminDashboardService
{
    private const int MaxUserRows = 200;
    public const string DeletedUserName = "Deleted user";
    private const string DeletedRequestReason = "The requester's account was deleted by an admin.";

    private IQueryable<ApplicationUser> NonAdminUsers() =>
        db.Users.Where(u => u.DeletedAt == null && !db.UserRoles.Any(ur => ur.UserId == u.Id &&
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
            // Compare lower-cased values so the search is case-insensitive under any collation (incl. SQLite in tests).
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
        if (user.DeletedAt is not null) return LockOutcome.NotAllowed;
        await users.SetLockoutEndDateAsync(user, null);
        await users.ResetAccessFailedCountAsync(user);
        return LockOutcome.Success;
    }

    public async Task<LockOutcome> DeleteAsync(string adminId, string userId)
    {
        var (user, outcome) = await FindManageableAsync(adminId, userId);
        if (user is null) return outcome;

        var now = timeProvider.GetUtcNow().UtcDateTime;

        // Live requests by this user: removed, with an audit trail, and their live responses cancelled.
        var liveRequests = await db.BloodRequests
            .Where(r => r.RequesterId == userId && (r.Status == RequestStatus.Open || r.Status == RequestStatus.Matched))
            .ToListAsync();
        var liveRequestIds = liveRequests.Select(r => r.BloodRequestId).ToList();
        foreach (var r in liveRequests)
        {
            r.Status = RequestStatus.Removed;
            r.RemovalReason = DeletedRequestReason;
            r.RemovedById = adminId;
            r.RemovedAt = now;
        }
        foreach (var d in await db.DonationResponses
                     .Where(d => liveRequestIds.Contains(d.BloodRequestId) &&
                         (d.ResponseStatus == ResponseStatus.Pending || d.ResponseStatus == ResponseStatus.Accepted))
                     .ToListAsync())
            d.ResponseStatus = ResponseStatus.Cancelled;

        // Live responses by this user as a donor: cancelled. A Matched request with no other accepted donor reopens.
        var profile = await db.DonorProfiles.FirstOrDefaultAsync(p => p.UserId == userId);
        if (profile is not null)
        {
            profile.IsAvailable = false;
            profile.UpdatedAt = now;
            var myLive = await db.DonationResponses.Include(d => d.BloodRequest)
                .Where(d => d.DonorProfileId == profile.DonorProfileId &&
                    (d.ResponseStatus == ResponseStatus.Pending || d.ResponseStatus == ResponseStatus.Accepted))
                .ToListAsync();
            foreach (var d in myLive)
                d.ResponseStatus = ResponseStatus.Cancelled;
            foreach (var request in myLive.Select(d => d.BloodRequest).Where(r => r.Status == RequestStatus.Matched).Distinct())
            {
                var othersAccepted = await db.DonationResponses.AnyAsync(o =>
                    o.BloodRequestId == request.BloodRequestId && o.DonorProfileId != profile.DonorProfileId &&
                    o.ResponseStatus == ResponseStatus.Accepted);
                if (!othersAccepted) request.Status = RequestStatus.Open;
            }
        }

        // Verification submissions and their uploaded files (documents cascade with the submission).
        var verifications = await db.AccountVerifications.Include(v => v.Documents)
            .Where(v => v.UserId == userId).ToListAsync();
        var storedFiles = verifications.SelectMany(v => v.Documents).Select(d => d.StoredFileName).ToList();
        db.AccountVerifications.RemoveRange(verifications);

        // Other sign-in data.
        db.UserLogins.RemoveRange(db.UserLogins.Where(l => l.UserId == userId));
        db.UserTokens.RemoveRange(db.UserTokens.Where(t => t.UserId == userId));
        db.UserClaims.RemoveRange(db.UserClaims.Where(c => c.UserId == userId));

        // Anonymize the account row itself. The placeholder email frees the real one for a new registration.
        var placeholder = $"deleted-{user.Id}@deleted.invalid";
        user.FullName = DeletedUserName;
        user.AddressLine = "";
        user.PhoneNumber = null;
        user.PhoneNumberConfirmed = false;
        user.Latitude = null;
        user.Longitude = null;
        user.LocationUpdatedAt = null;
        user.UserName = user.Email = placeholder;
        user.NormalizedUserName = user.NormalizedEmail = placeholder.ToUpperInvariant();
        user.EmailConfirmed = false;
        user.PasswordHash = null;
        user.TwoFactorEnabled = false;
        user.LockoutEnabled = true;
        user.LockoutEnd = DateTimeOffset.MaxValue; // also keeps the row out of matching (D-37)
        user.SecurityStamp = Guid.NewGuid().ToString(); // ends existing sessions
        user.ConcurrencyStamp = Guid.NewGuid().ToString();
        user.DeletedAt = now;

        await db.SaveChangesAsync();

        // Files go last, once the database no longer points at them.
        foreach (var name in storedFiles)
            await files.DeleteAsync(name);
        return LockOutcome.Success;
    }

    public async Task<PasswordResetResult> ResetPasswordAsync(string adminId, string userId)
    {
        var (user, outcome) = await FindManageableAsync(adminId, userId);
        if (user is null) return new PasswordResetResult(outcome);

        var temporary = GenerateTemporaryPassword();
        if (await users.HasPasswordAsync(user))
        {
            var removed = await users.RemovePasswordAsync(user);
            if (!removed.Succeeded) return new PasswordResetResult(LockOutcome.NotAllowed);
        }
        var added = await users.AddPasswordAsync(user, temporary);
        if (!added.Succeeded) return new PasswordResetResult(LockOutcome.NotAllowed);

        await users.ResetAccessFailedCountAsync(user);
        await users.UpdateSecurityStampAsync(user); // signs out sessions that used the old password
        return new PasswordResetResult(LockOutcome.Success, user.FullName, user.Email, temporary);
    }

    /// <summary>A non-admin, non-deleted user other than the acting admin.</summary>
    private async Task<(ApplicationUser? User, LockOutcome Outcome)> FindManageableAsync(string adminId, string userId)
    {
        if (userId == adminId) return (null, LockOutcome.NotAllowed);
        var user = await users.FindByIdAsync(userId);
        if (user is null || user.DeletedAt is not null) return (null, LockOutcome.NotFound);
        if (await users.IsInRoleAsync(user, Roles.Admin)) return (null, LockOutcome.NotAllowed);
        return (user, LockOutcome.Success);
    }

    /// <summary>14 characters with upper, lower, digit and symbol; look-alike characters (0/O, 1/l/I) left out.</summary>
    public static string GenerateTemporaryPassword()
    {
        const string upper = "ABCDEFGHJKLMNPQRSTUVWXYZ", lower = "abcdefghijkmnpqrstuvwxyz", digits = "23456789", symbols = "!@#$%*?";
        const string all = upper + lower + digits + symbols;
        var chars = new List<char>
        {
            upper[RandomNumberGenerator.GetInt32(upper.Length)],
            lower[RandomNumberGenerator.GetInt32(lower.Length)],
            digits[RandomNumberGenerator.GetInt32(digits.Length)],
            symbols[RandomNumberGenerator.GetInt32(symbols.Length)],
        };
        while (chars.Count < 14)
            chars.Add(all[RandomNumberGenerator.GetInt32(all.Length)]);
        // Fisher-Yates so the guaranteed characters are not always first.
        for (var i = chars.Count - 1; i > 0; i--)
        {
            var j = RandomNumberGenerator.GetInt32(i + 1);
            (chars[i], chars[j]) = (chars[j], chars[i]);
        }
        return new string(chars.ToArray());
    }
}
