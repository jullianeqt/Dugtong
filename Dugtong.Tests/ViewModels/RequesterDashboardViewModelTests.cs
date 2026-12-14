using Dugtong.Models.Enums;
using Dugtong.ViewModels;

namespace Dugtong.Tests.ViewModels;

public class RequesterDashboardViewModelTests
{
    private static RequesterRequestItem Item(int id, RequestStatus status) => new() { BloodRequestId = id, Status = status };

    private static RequesterDashboardViewModel Sample() => new()
    {
        Active = [Item(1, RequestStatus.Open), Item(2, RequestStatus.Matched)],
        Closed = [Item(3, RequestStatus.Fulfilled), Item(4, RequestStatus.Expired), Item(5, RequestStatus.Removed)],
    };

    [TestCase(null, RequesterTab.All)]
    [TestCase("", RequesterTab.All)]
    [TestCase("active", RequesterTab.Active)]
    [TestCase("FULFILLED", RequesterTab.Fulfilled)]
    [TestCase(" closed ", RequesterTab.Closed)]
    [TestCase("2", RequesterTab.All)]
    [TestCase("99", RequesterTab.All)]
    [TestCase("<script>", RequesterTab.All)]
    public void ParseTab_IsLenientAndDefaultsToAll(string? value, RequesterTab expected) =>
        Assert.That(RequesterDashboardViewModel.ParseTab(value), Is.EqualTo(expected));

    [TestCase(RequesterTab.All, new[] { 1, 2, 3, 4, 5 })]
    [TestCase(RequesterTab.Active, new[] { 1, 2 })]
    [TestCase(RequesterTab.Fulfilled, new[] { 3 })]
    [TestCase(RequesterTab.Closed, new[] { 4, 5 })]
    public void Visible_FiltersByTab_ActiveFirst(RequesterTab tab, int[] ids)
    {
        var vm = Sample();
        vm.Tab = tab;

        Assert.That(vm.Visible.Select(r => r.BloodRequestId), Is.EqualTo(ids));
        Assert.That(vm.CountFor(tab), Is.EqualTo(ids.Length));
    }
}
