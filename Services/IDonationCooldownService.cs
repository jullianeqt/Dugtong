using System.Linq.Expressions;
using Dugtong.Models;

namespace Dugtong.Services;

/// <summary>
/// Donor cooldown: 3 calendar months after the latest COMPLETED donation
/// (<see cref="DonationHistory.DonationDate"/>). Accepting a request never starts it.
/// Requesters have no limit, so requester actions must never call this service.
/// </summary>
public interface IDonationCooldownService
{
    Task<DateOnly?> GetLastDonationDateAsync(int donorProfileId);

    /// <summary>Latest donation date plus 3 calendar months, or null if the donor has never donated.</summary>
    Task<DateOnly?> GetNextEligibleDateAsync(int donorProfileId);

    Task<bool> IsInCooldownAsync(int donorProfileId);

    /// <summary>Reusable predicate (translatable to SQL) for donors eligible to donate on <paramref name="today"/>.</summary>
    Expression<Func<DonorProfile, bool>> NotInCooldown(DateOnly today);
}
