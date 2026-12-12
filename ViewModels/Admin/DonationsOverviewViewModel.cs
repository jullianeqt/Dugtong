using Dugtong.Services;

namespace Dugtong.ViewModels.Admin;

public sealed class DonationsOverviewViewModel
{
    /// <summary>Manila calendar dates; null means open-ended.</summary>
    public DateOnly? From { get; init; }

    public DateOnly? To { get; init; }

    public string? RangeError { get; init; }

    public AdminDonationsReport Report { get; init; } = new([], 0, 0, false);
}
