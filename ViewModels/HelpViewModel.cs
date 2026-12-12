namespace Dugtong.ViewModels;

public sealed class HelpViewModel
{
    /// <summary>From the optional "Support:Email" setting. Null when not configured.</summary>
    public string? SupportEmail { get; init; }
}
