using Microsoft.AspNetCore.Http;

namespace Dugtong.Services;

public interface IFileStorageService
{
    /// <summary>Checks extension, magic bytes and size.</summary>
    FileValidationResult Validate(IFormFile file);

    /// <summary>Validates and saves the file as yyyy/MM/{guid}.{ext}. Throws <see cref="InvalidOperationException"/> if invalid.</summary>
    Task<StoredFile> SaveAsync(IFormFile file, CancellationToken ct = default);

    /// <summary>Opens a stored file for reading. Throws if the name escapes the upload root.</summary>
    Stream OpenRead(string storedFileName);

    /// <summary>Deletes a stored file. A missing file is a no-op.</summary>
    void Delete(string storedFileName);
}

/// <param name="StoredFileName">Relative path under the upload root, using forward slashes.</param>
/// <param name="OriginalFileName">Display-only name supplied by the client.</param>
/// <param name="ContentType">Derived from the validated file type, not the client header.</param>
public sealed record StoredFile(string StoredFileName, string OriginalFileName, string ContentType, long SizeBytes);

public sealed record FileValidationResult(bool IsValid, string? Error)
{
    public static FileValidationResult Ok() => new(true, null);
    public static FileValidationResult Fail(string error) => new(false, error);
}
