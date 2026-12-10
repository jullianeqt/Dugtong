using Dugtong.Services;

namespace Dugtong.ViewModels.Admin;

public sealed class AdminDashboardViewModel
{
    public required AdminStats Stats { get; init; }

    public IReadOnlyList<VerificationQueueItem> PendingPreview { get; init; } = [];
}
