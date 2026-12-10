using Dugtong.ViewModels;

namespace Dugtong.Services;

/// <summary>
/// Matches compatible donors and blood requests (AGENTS.md §6.3). Results are sorted by distance
/// (nearest first), then exact blood type, then urgency (Critical first), then nearest deadline.
/// </summary>
public interface IDonorMatchingService
{
    /// <summary>
    /// Open requests this donor can give to. Empty when the donor is not verified, unavailable or in cooldown.
    /// Never includes the donor's own requests.
    /// </summary>
    /// <param name="maxKm">Optional distance cap in km.</param>
    Task<IReadOnlyList<MatchResultViewModel>> GetCompatibleRequestsForDonorAsync(string donorUserId, double? maxKm = null);

    /// <summary>
    /// Donors who can give to this request, privacy-safe (name as "Paolo R.", city, distance rounded to 0.5 km).
    /// Empty when the request is not open or its requester is not verified.
    /// </summary>
    /// <exception cref="KeyNotFoundException">The request does not exist.</exception>
    /// <exception cref="UnauthorizedAccessException">The caller is neither the requester nor an admin.</exception>
    Task<IReadOnlyList<MatchResultViewModel>> GetCompatibleDonorsForRequestAsync(int bloodRequestId, string requesterUserId, bool isAdmin);
}
