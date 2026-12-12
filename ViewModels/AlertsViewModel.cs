namespace Dugtong.ViewModels;

public class AlertsViewModel
{
    /// <summary>Null means "All".</summary>
    public AlertCategory? Filter { get; init; }

    public IReadOnlyList<AlertItemViewModel> Items { get; init; } = [];

    /// <summary>Items per category before filtering, for the tab badges.</summary>
    public IReadOnlyDictionary<AlertCategory, int> Counts { get; init; } = new Dictionary<AlertCategory, int>();

    public int TotalCount { get; init; }

    /// <summary>Server clock at build time, used for relative times.</summary>
    public DateTime NowUtc { get; init; }
}
