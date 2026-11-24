using Dugtong.Services;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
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

    private readonly FileStorageService _sut;

    public FileStorageServiceTests()
    {
        Directory.CreateDirectory(_contentRoot);
        _sut = new FileStorageService(
            new StubEnv(_contentRoot),
            Options.Create(new StorageOptions { UploadRoot = "App_Data/uploads", MaxFileBytes = Max }));
    }

    public void Dispose()
    {
        try { Directory.Delete(_contentRoot, recursive: true); } catch (IOException) { }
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
    [Theory]
    [InlineData("id.jpg", "jpg")]
    [InlineData("ID.JPEG", "jpg")]
    [InlineData("scan.png", "png")]
    [InlineData("proof.PDF", "pdf")]
    public async Task U21_ValidFile_IsAcceptedAndSavedWithGuidName(string name, string ext)
    {
        var header = ext switch { "jpg" => Jpeg, "png" => Png, _ => Pdf };
        var file = MakeFile(header, name, "text/html"); // client header must be ignored

        Assert.True(_sut.Validate(file).IsValid);
        var stored = await _sut.SaveAsync(file);

        var parts = stored.StoredFileName.Split('/');
        Assert.Equal(3, parts.Length);
        Assert.Equal(DateTime.UtcNow.ToString("yyyy"), parts[0]);
        Assert.Equal(2, parts[1].Length);
        Assert.Matches("^[0-9a-f]{32}\\." + ext + "$", parts[2]);
        Assert.Equal(name, stored.OriginalFileName);
        Assert.Equal(header.Length, stored.SizeBytes);
        Assert.Equal(ext switch { "jpg" => "image/jpeg", "png" => "image/png", _ => "application/pdf" }, stored.ContentType);
        Assert.True(File.Exists(Path.Combine(_contentRoot, "App_Data", "uploads", stored.StoredFileName.Replace('/', Path.DirectorySeparatorChar))));
    }

    [Fact]
    public void U21_ExactlyMaxSize_IsAccepted()
    {
        var file = MakeFile(WithHeader(Pdf, (int)Max), "big.pdf");
        Assert.True(_sut.Validate(file).IsValid);
    }

    // U22
    [Fact]
    public async Task U22_OverMaxSize_IsRejected()
    {
        var file = MakeFile(WithHeader(Pdf, (int)Max + 1), "big.pdf");

        var result = _sut.Validate(file);

        Assert.False(result.IsValid);
        Assert.False(string.IsNullOrWhiteSpace(result.Error));
        await Assert.ThrowsAsync<InvalidOperationException>(() => _sut.SaveAsync(file));
    }

    [Fact]
    public void EmptyFile_IsRejected()
    {
        Assert.False(_sut.Validate(MakeFile([], "empty.pdf")).IsValid);
    }

    [Theory]
    [InlineData("malware.exe")]
    [InlineData("noext")]
    [InlineData("page.html")]
    public void DisallowedExtension_IsRejected(string name)
    {
        Assert.False(_sut.Validate(MakeFile(Pdf, name)).IsValid);
    }

    // U23
    [Theory]
    [InlineData("invoice.pdf")]
    [InlineData("photo.jpg")]
    [InlineData("photo.png")]
    public async Task U23_WrongMagicBytes_AreRejected(string name)
    {
        var file = MakeFile(Exe, name, "application/pdf");

        var result = _sut.Validate(file);

        Assert.False(result.IsValid);
        await Assert.ThrowsAsync<InvalidOperationException>(() => _sut.SaveAsync(file));
        Assert.Empty(Directory.GetFiles(Path.Combine(_contentRoot, "App_Data", "uploads"), "*", SearchOption.AllDirectories));
    }

    [Fact]
    public void PngBytesWithPdfExtension_AreRejected()
    {
        Assert.False(_sut.Validate(MakeFile(Png, "x.pdf")).IsValid);
    }

    // U24
    [Fact]
    public async Task U24_TraversalFileName_IsSavedAsGuidInsideRoot()
    {
        var file = MakeFile(Pdf, "../../web.config.pdf");

        var stored = await _sut.SaveAsync(file);

        Assert.Equal("web.config.pdf", stored.OriginalFileName);
        Assert.DoesNotContain("..", stored.StoredFileName);
        Assert.DoesNotContain("web.config", stored.StoredFileName);
        Assert.Matches("^\\d{4}/\\d{2}/[0-9a-f]{32}\\.pdf$", stored.StoredFileName);
        Assert.False(File.Exists(Path.Combine(_contentRoot, "web.config.pdf")));
    }

    [Fact]
    public async Task OriginalFileName_LongerThan255_IsTruncatedToFitColumn()
    {
        var stored = await _sut.SaveAsync(MakeFile(Pdf, new string('a', 300) + ".pdf"));

        Assert.Equal(255, stored.OriginalFileName.Length);
    }

    [Fact]
    public void U24_TraversalFileNameWithoutAllowedExtension_IsRejected()
    {
        Assert.False(_sut.Validate(MakeFile(Pdf, "../../web.config")).IsValid);
    }

    [Fact]
    public async Task SaveOpenReadDelete_RoundTrip()
    {
        var stored = await _sut.SaveAsync(MakeFile(Png, "a.png"));

        await using (var stream = _sut.OpenRead(stored.StoredFileName))
        {
            var buffer = new byte[Png.Length];
            await stream.ReadExactlyAsync(buffer);
            Assert.Equal(Png, buffer);
        }

        _sut.Delete(stored.StoredFileName);
        Assert.Throws<FileNotFoundException>(() => _sut.OpenRead(stored.StoredFileName));
    }

    [Fact]
    public void Delete_MissingFile_IsNoOp()
    {
        _sut.Delete("2020/01/" + new string('a', 32) + ".pdf");
    }

    [Theory]
    [InlineData("../secret.pdf")]
    [InlineData("2024/../../secret.pdf")]
    [InlineData("2024\\..\\..\\secret.pdf")]
    [InlineData("..")]
    [InlineData("")]
    [InlineData("   ")]
    public void OpenReadAndDelete_RejectTraversal(string name)
    {
        Assert.Throws<ArgumentException>(() => _sut.OpenRead(name));
        Assert.Throws<ArgumentException>(() => _sut.Delete(name));
    }

    [Fact]
    public void OpenReadAndDelete_RejectRootedPaths()
    {
        var rooted = Path.Combine(_contentRoot, "outside.pdf");
        File.WriteAllBytes(rooted, Pdf);

        Assert.Throws<ArgumentException>(() => _sut.OpenRead(rooted));
        Assert.Throws<ArgumentException>(() => _sut.Delete(rooted));
        Assert.Throws<ArgumentException>(() => _sut.Delete("/etc/passwd"));
        Assert.True(File.Exists(rooted));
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
