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

    [Theory]
    [InlineData(null, RequesterTab.All)]
    [InlineData("", RequesterTab.All)]
    [InlineData("active", RequesterTab.Active)]
    [InlineData("FULFILLED", RequesterTab.Fulfilled)]
    [InlineData(" closed ", RequesterTab.Closed)]
    [InlineData("2", RequesterTab.All)]
    [InlineData("99", RequesterTab.All)]
    [InlineData("<script>", RequesterTab.All)]
    public void ParseTab_IsLenientAndDefaultsToAll(string? value, RequesterTab expected) =>
        Assert.Equal(expected, RequesterDashboardViewModel.ParseTab(value));

    [Theory]
    [InlineData(RequesterTab.All, new[] { 1, 2, 3, 4, 5 })]
    [InlineData(RequesterTab.Active, new[] { 1, 2 })]
    [InlineData(RequesterTab.Fulfilled, new[] { 3 })]
    [InlineData(RequesterTab.Closed, new[] { 4, 5 })]
    public void Visible_FiltersByTab_ActiveFirst(RequesterTab tab, int[] ids)
    {
        var vm = Sample();
        vm.Tab = tab;

        Assert.Equal(ids, vm.Visible.Select(r => r.BloodRequestId));
        Assert.Equal(ids.Length, vm.CountFor(tab));
    }
}
