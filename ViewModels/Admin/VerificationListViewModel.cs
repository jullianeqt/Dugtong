using Dugtong.Models.Enums;
using Dugtong.Services;

namespace Dugtong.ViewModels.Admin;

public sealed class VerificationListViewModel
{
    public VerificationStatus Status { get; init; } = VerificationStatus.Pending;

    public IReadOnlyList<VerificationQueueItem> Items { get; init; } = [];

    public int PendingCount { get; init; }

    public string? Q { get; init; }
}

/// <summary>Philippines has no daylight saving, so a fixed UTC+8 offset is exact.</summary>
public static class PhilippineTime
{
    public static string Format(DateTime utc) =>
        DateTime.SpecifyKind(utc, DateTimeKind.Utc).AddHours(8).ToString("MMM d, yyyy h:mm tt") + " PHT";
}
