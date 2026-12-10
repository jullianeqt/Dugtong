using System.Text.Json;
using Dugtong.Models.Enums;
using Dugtong.Services;
using Dugtong.ViewModels;

namespace Dugtong.Tests.ViewModels;

public sealed class CompatExplorerViewModelTests
{
    private readonly BloodCompatibilityService _compat = new();

    [Fact]
    public void From_BuildsEveryTypeFromTheCompatibilityService()
    {
        var vm = CompatExplorerViewModel.From(_compat);

        Assert.Equal(Enum.GetValues<BloodType>(), vm.Entries.Select(e => e.Type));
        foreach (var e in vm.Entries)
        {
            Assert.Equal(e.Type.GetDisplayName(), e.Label);
            Assert.Equal(_compat.CanDonateTo(e.Type).Select(t => t.GetDisplayName()), e.GivesTo);
            Assert.Equal(_compat.CanReceiveFrom(e.Type).Select(t => t.GetDisplayName()), e.ReceivesFrom);
        }
    }

    [Fact]
    public void From_DefaultsToAPositive_AndAcceptsAValidSelection()
    {
        Assert.Equal(BloodType.APositive, CompatExplorerViewModel.From(_compat).Selected);
        Assert.Equal(BloodType.APositive, CompatExplorerViewModel.From(_compat, (BloodType)99).Selected);

        var vm = CompatExplorerViewModel.From(_compat, BloodType.ONegative);
        Assert.Equal(BloodType.ONegative, vm.Selected);
        Assert.Equal(8, vm.SelectedEntry.GivesTo.Count);       // universal donor
        Assert.Equal(["O−"], vm.SelectedEntry.ReceivesFrom);
    }

    [Fact]
    public void ToJson_IsKeyedByEnumName_WithLabelsAndBothLists()
    {
        using var doc = JsonDocument.Parse(CompatExplorerViewModel.From(_compat).ToJson());

        var abPos = doc.RootElement.GetProperty("ABPositive");
        Assert.Equal("AB+", abPos.GetProperty("label").GetString());
        Assert.Equal(["AB+"], abPos.GetProperty("givesTo").EnumerateArray().Select(x => x.GetString()));
        Assert.Equal(8, abPos.GetProperty("receivesFrom").GetArrayLength());   // universal recipient
        Assert.Equal(8, doc.RootElement.EnumerateObject().Count());
    }
}
