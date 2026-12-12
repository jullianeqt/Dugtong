using Dugtong.Models;

namespace Dugtong.ViewModels.Directory;

/// <summary>The public list of upcoming blood drives (/BloodDrives).</summary>
public sealed class BloodDriveListViewModel
{
    public IReadOnlyList<BloodDrive> Drives { get; set; } = [];
}
