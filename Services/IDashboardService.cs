using Dugtong.ViewModels;

namespace Dugtong.Services;

/// <summary>Composes the Donor and Requester dashboards from the existing services. Holds no rules of its own.</summary>
public interface IDashboardService
{
    /// <summary>The donor dashboard, or null when the user has no donor profile.</summary>
    Task<DonorDashboardViewModel?> BuildDonorAsync(string userId);

    /// <summary>
    /// The requester dashboard. Applies expiry first. Carries counts and distances only,
    /// never donor contact or coordinates (those stay on the request details page).
    /// </summary>
    Task<RequesterDashboardViewModel> BuildRequesterAsync(string userId);
}
