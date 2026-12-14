using Dugtong.Data;
using Dugtong.Services;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Options;

namespace Dugtong.Tests.Services;

public sealed class FileStorageServiceTests : IDisposable
{
    private const long Max = 5 * 1024 * 1024;

    private static readonly byte[] Jpeg = [0xFF, 0xD8, 0xFF, 0xE0, 1, 2, 3];
    private static readonly byte[] Png = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A];
    private static readonly byte[] Pdf = [0x25, 0x50, 0x44, 0x46, 0x2D, 0x31, 0x2E, 0x34];
    private static readonly byte[] Exe = [0x4D, 0x5A, 0x90, 0x00, 0x03, 0x00];

    private readonly string _contentRoot =
        Path.Combine(Path.GetTempPath(), "dugtong-tests-" + Guid.NewGuid().ToString("N"));

    private readonly SqliteConnection _connection = TestDbFactory.OpenConnection();
    private readonly ServiceProvider _services;
    private readonly FileStorageService _sut;

    public FileStorageServiceTests()
    {
        Directory.CreateDirectory(_contentRoot);
        _services = new ServiceCollection()
            .AddDbContext<ApplicationDbContext>(o => o.UseSqlite(_connection))
            .BuildServiceProvider();
        using (var scope = _services.CreateScope())
            scope.ServiceProvider.GetRequiredService<ApplicationDbContext>().Database.EnsureCreated();

        _sut = new FileStorageService(
            new StubEnv(_contentRoot),
            Options.Create(new StorageOptions { UploadRoot = "App_Data/uploads", MaxFileBytes = Max }),
            _services.GetRequiredService<IServiceScopeFactory>());
    }

    public void Dispose()
    {
        _services.Dispose();
        _connection.Dispose();
        try { Directory.Delete(_contentRoot, recursive: true); } catch (IOException) { }
    }

    private string UploadRoot => Path.Combine(_contentRoot, "App_Data", "uploads");

    private ApplicationDbContext NewDb() => TestDbFactory.CreateContext(_connection, ensureCreated: false);

    private string WriteLegacyFile(string storedFileName, byte[] content)
    {
        var path = Path.Combine(UploadRoot, storedFileName.Replace('/', Path.DirectorySeparatorChar));
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllBytes(path, content);
        return path;
    }

    private static FormFile MakeFile(byte[] content, string fileName, string contentType = "application/octet-stream")
        => new(new MemoryStream(content), 0, content.Length, "file", fileName) { Headers = new HeaderDictionary(), ContentType = contentType };

    private static byte[] WithHeader(byte[] header, int totalLength)
    {
        var data = new byte[totalLength];
        header.CopyTo(data, 0);
        return data;
    }

    // U21
    [TestCase("id.jpg", "jpg")]
    [TestCase("ID.JPEG", "jpg")]
    [TestCase("scan.png", "png")]
    [TestCase("proof.PDF", "pdf")]
    public async Task U21_ValidFile_IsAcceptedAndSavedWithGuidName(string name, string ext)
    {
        var header = ext switch { "jpg" => Jpeg, "png" => Png, _ => Pdf };
        var file = MakeFile(header, name, "text/html"); // client header must be ignored

        Assert.That(_sut.Validate(file).IsValid, Is.True);
        var stored = await _sut.SaveAsync(file);

        var parts = stored.StoredFileName.Split('/');
        Assert.That(parts.Length, Is.EqualTo(3));
        Assert.That(parts[0], Is.EqualTo(DateTime.UtcNow.ToString("yyyy")));
        Assert.That(parts[1].Length, Is.EqualTo(2));
        Assert.That(parts[2], Does.Match("^[0-9a-f]{32}\\." + ext + "$"));
        Assert.That(stored.OriginalFileName, Is.EqualTo(name));
        Assert.That(stored.SizeBytes, Is.EqualTo(header.Length));
        Assert.That(stored.ContentType, Is.EqualTo(ext switch { "jpg" => "image/jpeg", "png" => "image/png", _ => "application/pdf" }));

        using var db = NewDb();
        var row = await db.UploadedFiles.SingleAsync(f => f.StoredFileName == stored.StoredFileName);
        Assert.That(row.Content, Is.EqualTo(header));
        Assert.That(row.ContentType, Is.EqualTo(stored.ContentType));
        Assert.That(row.SizeBytes, Is.EqualTo(header.Length));
    }

    [Test]
    public async Task Save_WritesToTheDatabase_NotToDisk()
    {
        await _sut.SaveAsync(MakeFile(Pdf, "id.pdf"));

        Assert.That(Directory.Exists(UploadRoot) ? Directory.GetFiles(UploadRoot, "*", SearchOption.AllDirectories) : [], Is.Empty);
    }

    [Test]
    public void U21_ExactlyMaxSize_IsAccepted()
    {
        var file = MakeFile(WithHeader(Pdf, (int)Max), "big.pdf");
        Assert.That(_sut.Validate(file).IsValid, Is.True);
    }

    // U22
    [Test]
    public async Task U22_OverMaxSize_IsRejected()
    {
        var file = MakeFile(WithHeader(Pdf, (int)Max + 1), "big.pdf");

        var result = _sut.Validate(file);

        Assert.That(result.IsValid, Is.False);
        Assert.That(string.IsNullOrWhiteSpace(result.Error), Is.False);
        await Assert.ThrowsAsync<InvalidOperationException>(() => _sut.SaveAsync(file));
    }

    [Test]
    public void EmptyFile_IsRejected()
    {
        Assert.That(_sut.Validate(MakeFile([], "empty.pdf")).IsValid, Is.False);
    }

    [TestCase("malware.exe")]
    [TestCase("noext")]
    [TestCase("page.html")]
    public void DisallowedExtension_IsRejected(string name)
    {
        Assert.That(_sut.Validate(MakeFile(Pdf, name)).IsValid, Is.False);
    }

    // U23
    [TestCase("invoice.pdf")]
    [TestCase("photo.jpg")]
    [TestCase("photo.png")]
    public async Task U23_WrongMagicBytes_AreRejected(string name)
    {
        var file = MakeFile(Exe, name, "application/pdf");

        var result = _sut.Validate(file);

        Assert.That(result.IsValid, Is.False);
        await Assert.ThrowsAsync<InvalidOperationException>(() => _sut.SaveAsync(file));
        using var db = NewDb();
        Assert.That(await db.UploadedFiles.CountAsync(), Is.Zero);
    }

    [Test]
    public void PngBytesWithPdfExtension_AreRejected()
    {
        Assert.That(_sut.Validate(MakeFile(Png, "x.pdf")).IsValid, Is.False);
    }

    // U24
    [Test]
    public async Task U24_TraversalFileName_IsSavedAsGuidInsideRoot()
    {
        var file = MakeFile(Pdf, "../../web.config.pdf");

        var stored = await _sut.SaveAsync(file);

        Assert.That(stored.OriginalFileName, Is.EqualTo("web.config.pdf"));
        Assert.That(stored.StoredFileName, Does.Not.Contain(".."));
        Assert.That(stored.StoredFileName, Does.Not.Contain("web.config"));
        Assert.That(stored.StoredFileName, Does.Match("^\\d{4}/\\d{2}/[0-9a-f]{32}\\.pdf$"));
        Assert.That(File.Exists(Path.Combine(_contentRoot, "web.config.pdf")), Is.False);
    }

    [Test]
    public async Task OriginalFileName_LongerThan255_IsTruncatedToFitColumn()
    {
        var stored = await _sut.SaveAsync(MakeFile(Pdf, new string('a', 300) + ".pdf"));

        Assert.That(stored.OriginalFileName.Length, Is.EqualTo(255));
    }

    [Test]
    public void U24_TraversalFileNameWithoutAllowedExtension_IsRejected()
    {
        Assert.That(_sut.Validate(MakeFile(Pdf, "../../web.config")).IsValid, Is.False);
    }

    [Test]
    public async Task SaveOpenReadDelete_RoundTrip()
    {
        var stored = await _sut.SaveAsync(MakeFile(Png, "a.png"));

        await using (var stream = await _sut.OpenReadAsync(stored.StoredFileName))
        {
            var buffer = new byte[Png.Length];
            await stream.ReadExactlyAsync(buffer);
            Assert.That(buffer, Is.EqualTo(Png));
        }

        await _sut.DeleteAsync(stored.StoredFileName);
        await Assert.ThrowsAsync<FileNotFoundException>(() => _sut.OpenReadAsync(stored.StoredFileName));
        using var db = NewDb();
        Assert.That(await db.UploadedFiles.CountAsync(), Is.Zero);
    }

    [Test]
    public async Task OpenRead_FallsBackToLegacyDiskFile()
    {
        // Files uploaded before D-43, and the seeded samples, are still on disk.
        WriteLegacyFile("seed/sample.png", Png);

        await using var stream = await _sut.OpenReadAsync("seed/sample.png");
        var buffer = new byte[Png.Length];
        await stream.ReadExactlyAsync(buffer);
        Assert.That(buffer, Is.EqualTo(Png));
    }

    [Test]
    public async Task Delete_RemovesLegacyDiskFile()
    {
        var path = WriteLegacyFile("2024/05/" + new string('b', 32) + ".pdf", Pdf);

        await _sut.DeleteAsync("2024/05/" + new string('b', 32) + ".pdf");

        Assert.That(File.Exists(path), Is.False);
    }

    [Test]
    public async Task OpenRead_MissingEverywhere_ThrowsFileNotFound()
    {
        await Assert.ThrowsAsync<FileNotFoundException>(() => _sut.OpenReadAsync("2020/01/" + new string('a', 32) + ".pdf"));
    }

    [Test]
    public async Task Delete_MissingFile_IsNoOp()
    {
        await _sut.DeleteAsync("2020/01/" + new string('a', 32) + ".pdf");
    }

    [TestCase("../secret.pdf")]
    [TestCase("2024/../../secret.pdf")]
    [TestCase("2024\\..\\..\\secret.pdf")]
    [TestCase("..")]
    [TestCase("")]
    [TestCase("   ")]
    public async Task OpenReadAndDelete_RejectTraversal(string name)
    {
        await Assert.ThrowsAsync<ArgumentException>(() => _sut.OpenReadAsync(name));
        await Assert.ThrowsAsync<ArgumentException>(() => _sut.DeleteAsync(name));
    }

    [Test]
    public async Task OpenReadAndDelete_RejectRootedPaths()
    {
        var rooted = Path.Combine(_contentRoot, "outside.pdf");
        await File.WriteAllBytesAsync(rooted, Pdf);

        await Assert.ThrowsAsync<ArgumentException>(() => _sut.OpenReadAsync(rooted));
        await Assert.ThrowsAsync<ArgumentException>(() => _sut.DeleteAsync(rooted));
        await Assert.ThrowsAsync<ArgumentException>(() => _sut.DeleteAsync("/etc/passwd"));
        Assert.That(File.Exists(rooted), Is.True);
    }

    private sealed class StubEnv(string contentRoot) : IWebHostEnvironment
    {
        public string ApplicationName { get; set; } = "Dugtong.Tests";
        public IFileProvider WebRootFileProvider { get; set; } = new NullFileProvider();
        public string WebRootPath { get; set; } = Path.Combine(contentRoot, "wwwroot");
        public string EnvironmentName { get; set; } = "Testing";
        public string ContentRootPath { get; set; } = contentRoot;
        public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
    }
}
