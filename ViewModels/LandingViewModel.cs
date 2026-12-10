using Dugtong.Services;

namespace Dugtong.ViewModels;

/// <summary>Public landing page: anonymous aggregate counts and the compatibility explorer.</summary>
public sealed class LandingViewModel
{
    public required PublicStats Stats { get; init; }

    public required CompatExplorerViewModel Explorer { get; init; }
}
