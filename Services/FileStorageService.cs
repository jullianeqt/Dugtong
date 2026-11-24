using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Options;

namespace Dugtong.Services;

public sealed class FileStorageService : IFileStorageService
{
    private const string InvalidTypeMessage = "Please upload a JPG, PNG or PDF file.";
    private const int MaxOriginalFileNameLength = 255;

    private readonly string _root;
    private readonly long _maxBytes;
    private readonly TimeProvider _time;

    public FileStorageService(IWebHostEnvironment env, IOptions<StorageOptions> options, TimeProvider? time = null)
    {
        var opts = options.Value;
        _maxBytes = opts.MaxFileBytes;
        _time = time ?? TimeProvider.System;
        _root = Path.GetFullPath(Path.Combine(env.ContentRootPath, opts.UploadRoot));
        Directory.CreateDirectory(_root);
    }

    public FileValidationResult Validate(IFormFile file) => Inspect(file, out _);

    public async Task<StoredFile> SaveAsync(IFormFile file, CancellationToken ct = default)
    {
        var result = Inspect(file, out var kind);
        if (!result.IsValid)
            throw new InvalidOperationException(result.Error);

        var now = _time.GetUtcNow();
        var relative = $"{now:yyyy}/{now:MM}/{Guid.NewGuid():N}{kind!.Extension}";
        var fullPath = Resolve(relative);
        Directory.CreateDirectory(Path.GetDirectoryName(fullPath)!);

        await using (var target = new FileStream(fullPath, FileMode.CreateNew, FileAccess.Write, FileShare.None))
        await using (var source = file.OpenReadStream())
        {
            await source.CopyToAsync(target, ct);
        }

        var original = Path.GetFileName(file.FileName ?? string.Empty);
        if (original.Length > MaxOriginalFileNameLength)
            original = original[..MaxOriginalFileNameLength];   // VerificationDocument.OriginalFileName is nvarchar(255)
        return new StoredFile(relative, original, kind.ContentType, file.Length);
    }

    public Stream OpenRead(string storedFileName)
        => new FileStream(Resolve(storedFileName), FileMode.Open, FileAccess.Read, FileShare.Read);

    public void Delete(string storedFileName)
    {
        var path = Resolve(storedFileName);
        if (File.Exists(path))
            File.Delete(path);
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
