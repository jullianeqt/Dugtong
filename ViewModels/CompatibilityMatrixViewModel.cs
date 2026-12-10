using Dugtong.Models.Enums;

namespace Dugtong.ViewModels;

public class CompatibilityMatrixViewModel
{
    public IReadOnlyList<BloodType> BloodTypes { get; init; } = [];

    /// <summary>Row = donor, column = recipient.</summary>
    public IReadOnlyDictionary<(BloodType Donor, BloodType Recipient), bool> Cells { get; init; }
        = new Dictionary<(BloodType, BloodType), bool>();

    /// <summary>The interactive "pick a type" explainer shown above the matrix.</summary>
    public CompatExplorerViewModel? Explorer { get; init; }
}
