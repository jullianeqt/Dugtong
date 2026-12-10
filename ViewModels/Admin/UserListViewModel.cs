using Dugtong.Models.Enums;
using Dugtong.Services;

namespace Dugtong.ViewModels.Admin;

public sealed class UserListViewModel
{
    public string? Q { get; init; }
    public MetroManilaCity? City { get; init; }
    public BloodType? BloodType { get; init; }
    public IReadOnlyList<UserListRow> Users { get; init; } = [];
}
