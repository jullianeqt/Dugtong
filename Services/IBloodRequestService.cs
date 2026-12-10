using System.Linq.Expressions;
using Dugtong.Models;
using Dugtong.Models.Enums;
using Dugtong.ViewModels;

namespace Dugtong.Services;

public enum RequestOutcome
{
    Success,
    /// <summary>Missing, or not owned by the caller. Controllers map this to 404.</summary>
    NotFound,
    /// <summary>The request exists but its status does not allow the action.</summary>
    InvalidState,
    /// <summary>The input failed validation; see <see cref="BloodRequestResult.Errors"/>.</summary>
    Invalid,
    /// <summary>The caller's account is not verified.</summary>
    NotVerified,
}

/// <summary>Outcome of a request action. Errors are (field, message).</summary>
public sealed record BloodRequestResult(
    RequestOutcome Outcome,
    int? BloodRequestId = null,
    IReadOnlyList<(string Field, string Message)>? Errors = null)
{
    public bool Succeeded => Outcome == RequestOutcome.Success;
    public IReadOnlyList<(string Field, string Message)> ErrorList => Errors ?? [];
}

/// <summary>A request as an admin sees it when moderating. <see cref="Status"/> is the effective status (expiry-on-read).</summary>
public sealed record ModerationRequestRow(
    int BloodRequestId, string RequesterName, BloodType BloodType, string Hospital, MetroManilaCity City,
    Urgency Urgency, DateTime Deadline, RequestStatus Status, int UnitsNeeded, int CompletedUnits,
    string? RemovalReason = null, string? RemovedByName = null, DateTime? RemovedAt = null)
{
    public bool CanRemove => Status is RequestStatus.Open or RequestStatus.Matched;
}

/// <summary>Posting, editing, cancelling, fulfilling and listing blood requests, plus expiry on read.</summary>
public interface IBloodRequestService
{
    /// <summary>Local "now" from the injected clock; the same clock used for every deadline comparison.</summary>
    DateTime Now { get; }

    /// <summary>Predicate for an open request: Status is Open or Matched and Deadline is after <paramref name="now"/>. Translates to SQL.</summary>
    Expression<Func<BloodRequest, bool>> IsOpen(DateTime now);

    /// <summary>Filters to open requests as of <see cref="Now"/>. Use in every "open requests" query.</summary>
    IQueryable<BloodRequest> WhereOpen(IQueryable<BloodRequest> requests);

    /// <summary>
    /// Expiry on read: marks any Open/Matched request whose Deadline has passed as Expired and saves.
    /// Returns the number changed. Call after loading requests for display.
    /// </summary>
    Task<int> ApplyExpiryAsync(IEnumerable<BloodRequest> requests);

    /// <summary>A blank form with a default deadline of tomorrow.</summary>
    BloodRequestViewModel NewForm();

    /// <summary>
    /// A blank form prefilled from the hospital finder (query string). Each value is used only when valid and is
    /// otherwise ignored: <paramref name="hospital"/> is trimmed and cut to the model's max length;
    /// <paramref name="lat"/>/<paramref name="lng"/> are used only as a pair inside the Metro Manila bounds;
    /// <paramref name="city"/> must name a <see cref="MetroManilaCity"/> (enum name or number).
    /// </summary>
    BloodRequestViewModel NewForm(string? hospital, decimal? lat, decimal? lng, string? city);

    Task<BloodRequestResult> CreateAsync(string userId, BloodRequestViewModel vm);

    /// <summary>The owner's Open request as a form model, or null when missing, not owned, or not Open.</summary>
    Task<BloodRequestViewModel?> GetForEditAsync(string userId, int id);

    Task<BloodRequestResult> UpdateAsync(string userId, int id, BloodRequestViewModel vm);

    /// <summary>Owner only. Open to Removed.</summary>
    Task<BloodRequestResult> CancelAsync(string userId, int id);

    /// <summary>Owner or admin. Open/Matched to Fulfilled. Never automatic.</summary>
    Task<BloodRequestResult> FulfilAsync(string userId, bool isAdmin, int id);

    /// <summary>The user's requests with units progress, newest first. Applies expiry first.</summary>
    Task<RequesterDashboardViewModel> GetRequesterDashboardAsync(string userId);

    /// <summary>
    /// Admin moderation list, newest first, optionally filtered by effective status (a past-deadline Open/Matched
    /// request counts as Expired). Read-only.
    /// </summary>
    Task<IReadOnlyList<ModerationRequestRow>> ListForModerationAsync(RequestStatus? status);

    /// <summary>
    /// Admin only (checked here, not just in the controller). Open/Matched to Removed (soft delete). Pending and
    /// Accepted responses become Cancelled so contact disclosure stops. History rows are untouched.
    /// A non-admin caller gets NotFound. <paramref name="reason"/> is required (non-blank, at most
    /// <see cref="RemovalReasonMaxLength"/> characters after trimming); otherwise Invalid with a "Reason" error and
    /// nothing changes. Records the reason, the admin and the UTC time. A requester's own cancel records none of these.
    /// </summary>
    Task<BloodRequestResult> RemoveAsync(string adminId, int id, string? reason);

    const int RemovalReasonMaxLength = 500;
}
