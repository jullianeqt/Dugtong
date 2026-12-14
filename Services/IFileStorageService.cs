using Microsoft.AspNetCore.Http;

namespace Dugtong.Services;

public interface IFileStorageService
{
    /// <summary>Checks extension, magic bytes and size.</summary>
    FileValidationResult Validate(IFormFile file);

    /// <summary>
    /// Validates and saves the file under a new name, yyyy/MM/{guid}.{ext}, in the database.
    /// Throws <see cref="InvalidOperationException"/> if invalid.
    /// </summary>
    Task<StoredFile> SaveAsync(IFormFile file, CancellationToken ct = default);

    /// <summary>
    /// Opens a stored file for reading. Throws <see cref="ArgumentException"/> for an unsafe name and
    /// <see cref="FileNotFoundException"/> when no such file exists.
    /// </summary>
    Task<Stream> OpenReadAsync(string storedFileName, CancellationToken ct = default);

    /// <summary>Deletes a stored file. A missing file is a no-op.</summary>
    Task DeleteAsync(string storedFileName, CancellationToken ct = default);
}

/// <param name="StoredFileName">Server-generated name, yyyy/MM/{guid}.{ext}, using forward slashes.</param>
/// <param name="OriginalFileName">Display-only name supplied by the client.</param>
/// <param name="ContentType">Derived from the validated file type, not the client header.</param>
public sealed record StoredFile(string StoredFileName, string OriginalFileName, string ContentType, long SizeBytes);

public sealed record FileValidationResult(bool IsValid, string? Error)
{
    public static FileValidationResult Ok() => new(true, null);
    public static FileValidationResult Fail(string error) => new(false, error);
}
