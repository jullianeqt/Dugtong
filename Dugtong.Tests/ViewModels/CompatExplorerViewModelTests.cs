using System.Text.Json;
using Dugtong.Models.Enums;
using Dugtong.Services;
using Dugtong.ViewModels;

namespace Dugtong.Tests.ViewModels;

public sealed class CompatExplorerViewModelTests
{
    private readonly BloodCompatibilityService _compat = new();

    [Test]
    public void From_BuildsEveryTypeFromTheCompatibilityService()
    {
        var vm = CompatExplorerViewModel.From(_compat);

        Assert.That(vm.Entries.Select(e => e.Type), Is.EqualTo(Enum.GetValues<BloodType>()));
        foreach (var e in vm.Entries)
        {
            Assert.That(e.Label, Is.EqualTo(e.Type.GetDisplayName()));
            Assert.That(e.GivesTo, Is.EqualTo(_compat.CanDonateTo(e.Type).Select(t => t.GetDisplayName())));
            Assert.That(e.ReceivesFrom, Is.EqualTo(_compat.CanReceiveFrom(e.Type).Select(t => t.GetDisplayName())));
        }
    }

    [Test]
    public void From_DefaultsToAPositive_AndAcceptsAValidSelection()
    {
        Assert.That(CompatExplorerViewModel.From(_compat).Selected, Is.EqualTo(BloodType.APositive));
        Assert.That(CompatExplorerViewModel.From(_compat, (BloodType)99).Selected, Is.EqualTo(BloodType.APositive));

        var vm = CompatExplorerViewModel.From(_compat, BloodType.ONegative);
        Assert.That(vm.Selected, Is.EqualTo(BloodType.ONegative));
        Assert.That(vm.SelectedEntry.GivesTo.Count, Is.EqualTo(8));       // universal donor
        Assert.That(vm.SelectedEntry.ReceivesFrom, Is.EqualTo(["O−"]));
    }

    [Test]
    public void ToJson_IsKeyedByEnumName_WithLabelsAndBothLists()
    {
        using var doc = JsonDocument.Parse(CompatExplorerViewModel.From(_compat).ToJson());

        var abPos = doc.RootElement.GetProperty("ABPositive");
        Assert.That(abPos.GetProperty("label").GetString(), Is.EqualTo("AB+"));
        Assert.That(abPos.GetProperty("givesTo").EnumerateArray().Select(x => x.GetString()), Is.EqualTo(["AB+"]));
        Assert.That(abPos.GetProperty("receivesFrom").GetArrayLength(), Is.EqualTo(8));   // universal recipient
        Assert.That(doc.RootElement.EnumerateObject().Count(), Is.EqualTo(8));
    }
}
