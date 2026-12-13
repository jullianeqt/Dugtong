using Dugtong.Models.Enums;

namespace Dugtong.Services;

/// <summary>Request counts by effective status (expiry-on-read applied in the query, nothing is saved).</summary>
public sealed record RequestStatusCounts(int Open, int Matched, int Fulfilled, int Expired, int Removed)
{
    public int Total => Open + Matched + Fulfilled + Expired + Removed;
}

public sealed record AdminStats(
    int PendingVerifications,
    int TotalUsers,
    IReadOnlyList<(BloodType BloodType, int Count)> UsersByBloodType,
    IReadOnlyList<(MetroManilaCity City, int Count)> UsersByCity,
    RequestStatusCounts RequestsByStatus,
    int CompletedDonations,
    IReadOnlyList<RecentRequestRow> RecentRequests);

public sealed record RecentRequestRow(
    int BloodRequestId, string RequesterName, BloodType BloodType, string Hospital, MetroManilaCity City,
    RequestStatus Status, DateTime CreatedAt);

public sealed record UserListRow(
    string Id, string FullName, string? Email, MetroManilaCity City, BloodType? BloodType,
    VerificationStatus? Verification, bool IsLocked);

public enum LockOutcome { Success, NotFound, NotAllowed }

/// <param name="TemporaryPassword">Set only on success. Shown once to the admin, never stored in plain text.</param>
public sealed record PasswordResetResult(LockOutcome Outcome, string? FullName = null, string? Email = null,
    string? TemporaryPassword = null);

/// <summary>Admin-only statistics and user management. Separate from the donor/requester dashboard service.</summary>
public interface IAdminDashboardService
{
    /// <summary>Read-only. A past-deadline Open/Matched request counts as Expired even if not yet saved as such.</summary>
    Task<AdminStats> GetStatsAsync();

    /// <summary>Filters combine with AND. Admin and deleted accounts are excluded.</summary>
    Task<IReadOnlyList<UserListRow>> ListUsersAsync(string? q, MetroManilaCity? city, BloodType? bloodType);

    /// <summary>Locks via Identity lockout. An admin cannot lock themselves or another admin.</summary>
    Task<LockOutcome> LockAsync(string adminId, string userId);

    Task<LockOutcome> UnlockAsync(string userId);

    /// <summary>
    /// Deletes an account by anonymizing it (D-39): personal details, documents, location and the password
    /// are removed, live requests are removed and live responses cancelled, and the login is locked for good.
    /// Donation and request history stays, shown as "Deleted user". Not allowed for self or another admin.
    /// </summary>
    Task<LockOutcome> DeleteAsync(string adminId, string userId);

    /// <summary>
    /// Replaces the user's password with a random temporary one and signs out their sessions.
    /// Passwords are stored as one-way hashes, so the old one can never be shown. Not allowed for self or another admin.
    /// </summary>
    Task<PasswordResetResult> ResetPasswordAsync(string adminId, string userId);
}
