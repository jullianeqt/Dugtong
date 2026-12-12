using Dugtong.Models;

namespace Dugtong.ViewModels.Directory;

/// <summary>One blood drive (/BloodDrives/{id}).</summary>
public sealed class BloodDriveDetailsViewModel
{
    public BloodDrive Drive { get; set; } = null!;

    /// <summary>True once the drive's end time has passed.</summary>
    public bool HasEnded { get; set; }
}
