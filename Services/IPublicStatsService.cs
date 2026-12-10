namespace Dugtong.Services;

/// <summary>
/// Aggregate, anonymous counts for the public landing page. No names, contacts, locations or cities.
/// </summary>
public sealed record PublicStats(int VerifiedDonors, int OpenRequests, int FulfilledRequests, int CompletedDonations)
{
    /// <summary>True when every count is zero (a brand new site).</summary>
    public bool IsEmpty => VerifiedDonors == 0 && OpenRequests == 0 && FulfilledRequests == 0 && CompletedDonations == 0;
}

public interface IPublicStatsService
{
    /// <summary>
    /// Read-only. Open requests use the effective status: a past-deadline Open/Matched request is not counted
    /// (it is Expired on read), and nothing is saved.
    /// </summary>
    Task<PublicStats> GetAsync(CancellationToken ct = default);
}
