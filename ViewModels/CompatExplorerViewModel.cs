using System.Text.Json;
using Dugtong.Models.Enums;
using Dugtong.Services;

namespace Dugtong.ViewModels;

/// <summary>
/// The "Who can donate?" explorer. Built from <see cref="IBloodCompatibilityService"/> so the table is never
/// duplicated in views or JavaScript. The selected type is rendered on the server (works without JS);
/// <see cref="ToJson"/> feeds the client-side picker.
/// </summary>
public sealed class CompatExplorerViewModel
{
    public required IReadOnlyList<CompatExplorerEntry> Entries { get; init; }

    public required BloodType Selected { get; init; }

    public CompatExplorerEntry SelectedEntry => Entries.First(e => e.Type == Selected);

    public static CompatExplorerViewModel From(IBloodCompatibilityService compatibility, BloodType? selected = null)
    {
        ArgumentNullException.ThrowIfNull(compatibility);
        var entries = Enum.GetValues<BloodType>()
            .Select(t => new CompatExplorerEntry(
                t,
                t.GetDisplayName(),
                compatibility.CanDonateTo(t).Select(x => x.GetDisplayName()).ToList(),
                compatibility.CanReceiveFrom(t).Select(x => x.GetDisplayName()).ToList()))
            .ToList();

        var pick = selected is { } s && Enum.IsDefined(s) ? s : BloodType.APositive;
        return new CompatExplorerViewModel { Entries = entries, Selected = pick };
    }

    /// <summary>{ "APositive": { "label": "A+", "givesTo": [...], "receivesFrom": [...] }, ... }</summary>
    public string ToJson() => JsonSerializer.Serialize(
        Entries.ToDictionary(e => e.Type.ToString(), e => new { label = e.Label, givesTo = e.GivesTo, receivesFrom = e.ReceivesFrom }));
}

public sealed record CompatExplorerEntry(
    BloodType Type, string Label, IReadOnlyList<string> GivesTo, IReadOnlyList<string> ReceivesFrom);
