using Dugtong.Models;

namespace Dugtong.ViewModels.Directory;

/// <summary>The public blood bank list (/BloodBanks), optionally filtered to one city.</summary>
public sealed class BloodBankFinderViewModel
{
    public IReadOnlyList<BloodBank> Banks { get; set; } = [];

    /// <summary>Every city that has at least one blood bank, sorted.</summary>
    public IReadOnlyList<string> Cities { get; set; } = [];

    /// <summary>The applied city filter, or null for all cities.</summary>
    public string? City { get; set; }
}
