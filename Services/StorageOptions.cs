namespace Dugtong.Services;

/// <summary>Bound to the "Storage" configuration section.</summary>
public sealed class StorageOptions
{
    /// <summary>Upload root, relative to the content root (never wwwroot).</summary>
    public string UploadRoot { get; set; } = "App_Data/uploads";

    /// <summary>Maximum size of a single uploaded file, in bytes (default 5 MB).</summary>
    public long MaxFileBytes { get; set; } = 5 * 1024 * 1024;
}
