using Dugtong.ViewModels;

namespace Dugtong.Services;

public enum ResponseOutcome
{
    Success,
    /// <summary>Missing, or the caller has no right to see it. Controllers map this to 404.</summary>
    NotFound,
    /// <summary>The caller's account is not verified.</summary>
    NotVerified,
    /// <summary>The donor may not respond (own request, unavailable, cooldown, incompatible, request closed).</summary>
    NotEligible,
    /// <summary>The response or request is in a state that does not allow the action (e.g. already accepted).</summary>
    InvalidState,
    /// <summary>The input failed validation (e.g. donation date).</summary>
    Invalid,
}

/// <summary>Outcome of a response action. <see cref="Message"/> is safe to show to the user.</summary>
public sealed record DonationResponseResult(ResponseOutcome Outcome, string? Message = null, int? ResponseId = null)
{
    public bool Succeeded => Outcome == ResponseOutcome.Success;
}

/// <summary>
/// Donor responses to blood requests: accept, decline, cancel, and completion by the requester.
/// All guards are re-checked here; callers never trust what a list showed.
/// </summary>
public interface IDonationResponseService
{
    /// <summary>
    /// Accepts a request as the donor. Requires: donor verified, available, not in cooldown, blood compatible,
    /// request open (Open/Matched, before its deadline), requester verified, and not the donor's own request.
    /// The request becomes Matched. Never creates a DonationHistory row or starts the cooldown.
    /// A previously Declined response may be accepted; a second accept is an error and adds no row.
    /// </summary>
    Task<DonationResponseResult> AcceptAsync(string donorUserId, int bloodRequestId);

    /// <summary>Declines a request. Shares nothing. Not allowed once accepted (cancel instead).</summary>
    Task<DonationResponseResult> DeclineAsync(string donorUserId, int bloodRequestId);

    /// <summary>
    /// Backs out of an Accepted response. Allowed for the response's donor or the owner of its request;
    /// anyone else gets NotFound. Accepted becomes Cancelled; a Matched request with no remaining
    /// Accepted responses returns to Open.
    /// </summary>
    Task<DonationResponseResult> CancelAsync(string userId, int responseId);

    /// <summary>
    /// Records an actual donation. Request owner or admin only (others get NotFound). The response must be Accepted
    /// and <c>ResponseDate.Date &lt;= donationDate &lt;= today</c>. In one save: response becomes Completed and exactly one
    /// DonationHistory row is inserted, which starts the donor's cooldown. The request is not auto-fulfilled.
    /// </summary>
    Task<DonationResponseResult> CompleteAsync(string userId, bool isAdmin, int responseId, DateOnly donationDate);

    /// <summary>
    /// Accepted and Completed donors for a request, with phone number and shared location. Only the request owner or an
    /// admin may call this; the check is made here. Declined, Pending and Cancelled donors are never included.
    /// Oldest response first.
    /// </summary>
    /// <exception cref="KeyNotFoundException">The request does not exist.</exception>
    /// <exception cref="UnauthorizedAccessException">The caller is neither the owner nor an admin.</exception>
    Task<IReadOnlyList<AcceptedDonorViewModel>> GetAcceptedDonorsAsync(int bloodRequestId, string userId, bool isAdmin);
}
