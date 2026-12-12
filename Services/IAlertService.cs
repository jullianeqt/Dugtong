using Dugtong.ViewModels;

namespace Dugtong.Services;

/// <summary>
/// A derived activity feed. There is no notifications table: alerts are computed on read from
/// verification, requests, responses and donation history. Contact details and coordinates never appear.
/// </summary>
public interface IAlertService
{
    /// <summary>The user's alerts, newest first, optionally limited to one category.</summary>
    Task<AlertsViewModel> GetAsync(string userId, AlertCategory? filter);

    /// <summary>Number of actionable alerts (for the navbar bell). Counts only.</summary>
    Task<int> CountNeedsAttentionAsync(string userId);
}
