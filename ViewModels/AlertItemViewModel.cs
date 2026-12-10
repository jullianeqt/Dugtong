namespace Dugtong.ViewModels;

public enum AlertCategory
{
    Account,
    Donor,
    Requester,
}

public enum AlertTone
{
    Ok,
    Amber,
    Crimson,
    Teal,
}

/// <summary>
/// One entry in the derived activity feed. Never carries contact details or coordinates.
/// </summary>
public class AlertItemViewModel
{
    public AlertCategory Category { get; init; }
    public AlertTone Tone { get; init; }

    /// <summary>Icon name from <c>IconHelper</c>.</summary>
    public string Icon { get; init; } = "bell";

    public string Title { get; init; } = "";
    public string Detail { get; init; } = "";

    /// <summary>When it happened, in UTC.</summary>
    public DateTime OccurredAtUtc { get; init; }

    /// <summary>True when the user has something to do (counted in the navbar bell).</summary>
    public bool NeedsAttention { get; init; }

    public string LinkController { get; init; } = "";
    public string LinkAction { get; init; } = "Index";
    public int? LinkId { get; init; }
    public string LinkLabel { get; init; } = "View";
}
