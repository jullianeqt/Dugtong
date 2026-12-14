using Dugtong.Data;
using Dugtong.Models;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace Dugtong.Services;

/// <summary>
/// Stores verification uploads in the <c>UploadedFiles</c> table (D-43), because the hosting disk is
/// wiped on every restart. Reads fall back to the legacy upload folder, so files saved before D-43
/// and the seeded sample documents (<c>seed/...</c>) still open.
/// </summary>
/// <remarks>
/// A singleton that opens its own scope per call. Each save commits on its own, like the disk writes
/// it replaced, so callers keep their save-first, delete-on-failure clean-up and never commit a
/// caller's pending changes by accident.
/// </remarks>
public sealed class FileStorageService : IFileStorageService
{
    private const string InvalidTypeMessage = "Please upload a JPG, PNG or PDF file.";
    private const int MaxOriginalFileNameLength = 255;

    private readonly string _root;
    private readonly long _maxBytes;
    private readonly TimeProvider _time;
    private readonly IServiceScopeFactory _scopes;

    public FileStorageService(
        IWebHostEnvironment env, IOptions<StorageOptions> options, IServiceScopeFactory scopes, TimeProvider? time = null)
    {
        var opts = options.Value;
        _maxBytes = opts.MaxFileBytes;
        _time = time ?? TimeProvider.System;
        _scopes = scopes;
        _root = Path.GetFullPath(Path.Combine(env.ContentRootPath, opts.UploadRoot));
    }

    public FileValidationResult Validate(IFormFile file) => Inspect(file, out _);

    public async Task<StoredFile> SaveAsync(IFormFile file, CancellationToken ct = default)
    {
        var result = Inspect(file, out var kind);
        if (!result.IsValid)
            throw new InvalidOperationException(result.Error);

        var now = _time.GetUtcNow();
        var name = $"{now:yyyy}/{now:MM}/{Guid.NewGuid():N}{kind!.Extension}";

        byte[] content;
        await using (var source = file.OpenReadStream())
        using (var buffer = new MemoryStream(capacity: (int)file.Length))
        {
            await source.CopyToAsync(buffer, ct);
            content = buffer.ToArray();
        }

        await using (var scope = _scopes.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            db.UploadedFiles.Add(new UploadedFile
            {
                StoredFileName = name,
                Content = content,
                ContentType = kind.ContentType,
                SizeBytes = content.LongLength,
                CreatedAt = now.UtcDateTime,
            });
            await db.SaveChangesAsync(ct);
        }

        var original = Path.GetFileName(file.FileName ?? string.Empty);
        if (original.Length > MaxOriginalFileNameLength)
            original = original[..MaxOriginalFileNameLength];   // VerificationDocument.OriginalFileName is nvarchar(255)
        return new StoredFile(name, original, kind.ContentType, content.LongLength);
    }

    public async Task<Stream> OpenReadAsync(string storedFileName, CancellationToken ct = default)
    {
        var legacyPath = Resolve(storedFileName);   // validates the name before any lookup

        await using (var scope = _scopes.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            var content = await db.UploadedFiles.AsNoTracking()
                .Where(f => f.StoredFileName == storedFileName)
                .Select(f => f.Content)
                .FirstOrDefaultAsync(ct);
            if (content is not null)
                return new MemoryStream(content, writable: false);
        }

        if (File.Exists(legacyPath))
            return new FileStream(legacyPath, FileMode.Open, FileAccess.Read, FileShare.Read);
        throw new FileNotFoundException("The stored file does not exist.", storedFileName);
    }

    public async Task DeleteAsync(string storedFileName, CancellationToken ct = default)
    {
        var legacyPath = Resolve(storedFileName);

        await using (var scope = _scopes.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            await db.UploadedFiles.Where(f => f.StoredFileName == storedFileName).ExecuteDeleteAsync(ct);
        }

        if (File.Exists(legacyPath))
            File.Delete(legacyPath);
    }

    private FileValidationResult Inspect(IFormFile? file, out FileKind? kind)
    {
        kind = null;
        if (file is null || file.Length == 0)
            return FileValidationResult.Fail("The file is empty. Please choose a file to upload.");
        if (file.Length > _maxBytes)
            return FileValidationResult.Fail($"The file is too large. The maximum size is {_maxBytes / (1024 * 1024)} MB.");

        var ext = Path.GetExtension(Path.GetFileName(file.FileName ?? string.Empty)).ToLowerInvariant();
        var expected = Kinds.FirstOrDefault(k => k.Matches(ext));
        if (expected is null)
            return FileValidationResult.Fail(InvalidTypeMessage);

        var header = new byte[expected.Magic.Length];
        using (var stream = file.OpenReadStream())
        {
            var read = stream.ReadAtLeast(header, header.Length, throwOnEndOfStream: false);
            if (read < header.Length)
                return FileValidationResult.Fail(InvalidTypeMessage);
        }
        if (!header.AsSpan().SequenceEqual(expected.Magic))
            return FileValidationResult.Fail("The file content does not match its extension. Please upload a genuine JPG, PNG or PDF.");

        kind = expected;
        return FileValidationResult.Ok();
    }

    private string Resolve(string storedFileName)
    {
        if (string.IsNullOrWhiteSpace(storedFileName) || Path.IsPathRooted(storedFileName))
            throw new ArgumentException("Invalid stored file name.", nameof(storedFileName));

        var segments = storedFileName.Split('/', '\\');
        if (segments.Any(s => s == ".."))
            throw new ArgumentException("Invalid stored file name.", nameof(storedFileName));

        var full = Path.GetFullPath(Path.Combine(_root, storedFileName));
        var rootWithSep = _root.EndsWith(Path.DirectorySeparatorChar) ? _root : _root + Path.DirectorySeparatorChar;
        if (!full.StartsWith(rootWithSep, StringComparison.OrdinalIgnoreCase))
            throw new ArgumentException("Invalid stored file name.", nameof(storedFileName));
        return full;
    }

    private sealed record FileKind(string Extension, string[] Aliases, string ContentType, byte[] Magic)
    {
        public bool Matches(string ext) => Aliases.Contains(ext);
    }

    private static readonly FileKind[] Kinds =
    [
        new(".jpg", [".jpg", ".jpeg"], "image/jpeg", [0xFF, 0xD8, 0xFF]),
        new(".png", [".png"], "image/png", [0x89, 0x50, 0x4E, 0x47]),
        new(".pdf", [".pdf"], "application/pdf", [0x25, 0x50, 0x44, 0x46]),
    ];
}
