namespace Dugtong.ViewModels;

public enum DonorRequestsEmptyReason
{
    /// <summary>Not empty (or there is nothing to explain).</summary>
    None,
    NoProfile,
    Unverified,
    Unavailable,
    InCooldown,
    NoMatches,
}

public class DonorRequestsViewModel
{
    public IReadOnlyList<MatchResultViewModel> Requests { get; set; } = [];
    public DonorRequestsEmptyReason EmptyReason { get; set; }
    public DateOnly? NextEligibleDate { get; set; }
    /// <summary>The applied distance filter in km, or null for "Any".</summary>
    public double? MaxKm { get; set; }
}
