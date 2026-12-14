using System.Security.Claims;
using System.Text;
using Dugtong.Constants;
using Dugtong.Controllers;
using Dugtong.Data;
using Dugtong.Models;
using Dugtong.Models.Enums;
using Dugtong.Services;
using Dugtong.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;

namespace Dugtong.Tests.Controllers;

public sealed class VerificationControllerTests : IDisposable
{
    private readonly SqliteConnection _connection = new("DataSource=:memory:");
    private readonly ApplicationDbContext _db;
    private readonly AccountVerificationService _service;
    private readonly FakeFiles _files = new();

    public VerificationControllerTests()
    {
        _connection.Open();
        _db = new ApplicationDbContext(new DbContextOptionsBuilder<ApplicationDbContext>().UseSqlite(_connection).Options);
        _db.Database.EnsureCreated();
        foreach (var id in new[] { "u1", "u2", "admin" })
            _db.Users.Add(new ApplicationUser
            {
                Id = id, UserName = id, NormalizedUserName = id.ToUpperInvariant(),
                Email = $"{id}@gmail.com", FullName = id, AddressLine = "Fake St",
            });
        _db.SaveChanges();
        _service = new AccountVerificationService(_db, TimeProvider.System);
    }

    public void Dispose()
    {
        _db.Dispose();
        _connection.Dispose();
    }

    private sealed class FakeFiles : IFileStorageService
    {
        public List<string> Saved { get; } = [];
        public List<string> Deleted { get; } = [];
        public HashSet<string> Missing { get; } = [];
        private int _n;

        public FileValidationResult Validate(IFormFile file) => FileValidationResult.Ok();

        public Task<StoredFile> SaveAsync(IFormFile file, CancellationToken ct = default)
        {
            var name = $"2026/11/f{++_n}.pdf";
            Saved.Add(name);
            return Task.FromResult(new StoredFile(name, file.FileName, "application/pdf", file.Length));
        }

        public Stream OpenRead(string storedFileName) =>
            Missing.Contains(storedFileName)
                ? throw new FileNotFoundException()
                : new MemoryStream(Encoding.ASCII.GetBytes("%PDF-fake"));

        public void Delete(string storedFileName) => Deleted.Add(storedFileName);
    }

    private VerificationController Build(string userId, params string[] roles)
    {
        var claims = new List<Claim> { new(ClaimTypes.NameIdentifier, userId) };
        claims.AddRange(roles.Select(r => new Claim(ClaimTypes.Role, r)));
        return new VerificationController(_service, _files, NullLogger<VerificationController>.Instance)
        {
            ControllerContext = new ControllerContext
            {
                HttpContext = new DefaultHttpContext { User = new ClaimsPrincipal(new ClaimsIdentity(claims, "test")) }
            },
            TempData = new Microsoft.AspNetCore.Mvc.ViewFeatures.TempDataDictionary(
                new DefaultHttpContext(), new FakeTempDataProvider()),
        };
    }

    private sealed class FakeTempDataProvider : Microsoft.AspNetCore.Mvc.ViewFeatures.ITempDataProvider
    {
        public IDictionary<string, object> LoadTempData(HttpContext context) => new Dictionary<string, object>();
        public void SaveTempData(HttpContext context, IDictionary<string, object> values) { }
    }

    private static IFormFile Form(string name) =>
        new FormFile(new MemoryStream(Encoding.ASCII.GetBytes("%PDF-x")), 0, 6, name, name + ".pdf");

    private static ResubmitDocumentsViewModel Model() => new()
    {
        DeclaredBloodType = BloodType.APositive,
        GovernmentId = Form("id"),
        ProofType = DocumentType.BloodDonorCard,
        BloodTypeProof = Form("proof"),
    };

    private static List<StoredDocument> Docs(string tag) =>
    [
        new(DocumentType.GovernmentId, new StoredFile($"2026/11/{tag}-id.pdf", "id.pdf", "application/pdf", 10)),
        new(DocumentType.BloodDonorCard, new StoredFile($"2026/11/{tag}-card.pdf", "card.pdf", "application/pdf", 10)),
    ];

    private async Task<int> RejectedAsync(string userId)
    {
        await _service.CreatePendingAsync(userId, BloodType.OPositive, Docs(userId));
        var id = (await _service.GetLatestAsync(userId))!.AccountVerificationId;
        await _service.RejectAsync(id, "admin", "Blurry");
        await Task.Delay(5);
        return id;
    }

    // ----- Index -----

    [Fact]
    public async Task Index_ShowsOwnLatest()
    {
        await RejectedAsync("u1");

        var view = Assert.IsType<ViewResult>(await Build("u1", Roles.User).Index());
        var vm = Assert.IsType<VerificationStatusViewModel>(view.Model);
        Assert.Equal(VerificationStatus.Rejected, vm.Status);
        Assert.Equal("Blurry", vm.Remarks);
    }

    // ----- Resubmit -----

    [Fact]
    public async Task Resubmit_CreatesNewPendingWithTwoDocuments()
    {
        await RejectedAsync("u1");

        var result = await Build("u1", Roles.User).Resubmit(Model());

        Assert.IsType<RedirectToActionResult>(result);
        var latest = (await _service.GetLatestAsync("u1"))!;
        Assert.Equal(VerificationStatus.Pending, latest.Status);
        Assert.Equal(2, latest.Documents.Count);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Resubmit_Unavailable_WhenPendingOrApproved(bool approve)
    {
        await _service.CreatePendingAsync("u1", BloodType.OPositive, Docs("a"));
        if (approve)
            await _service.ApproveAsync((await _service.GetLatestAsync("u1"))!.AccountVerificationId, "admin");
        var before = _db.AccountVerifications.Count();

        var sut = Build("u1", Roles.User);
        Assert.IsType<RedirectToActionResult>(await sut.Resubmit());
        Assert.IsType<RedirectToActionResult>(await sut.Resubmit(Model()));

        Assert.Equal(before, _db.AccountVerifications.Count());
        Assert.Empty(_files.Saved);
    }

    [Fact]
    public async Task Resubmit_InvalidProofType_ReturnsViewAndSavesNothing()
    {
        await RejectedAsync("u1");
        var model = Model();
        model.ProofType = DocumentType.GovernmentId;

        var result = await Build("u1", Roles.User).Resubmit(model);

        Assert.IsType<ViewResult>(result);
        Assert.Empty(_files.Saved);
    }

    [Fact]
    public async Task Resubmit_DeletesFiles_WhenDatabaseStepFails()
    {
        var sut = Build("u1", Roles.User);

        // A service whose latest is Rejected but whose submit step throws.
        var failing = new VerificationController(new FailingSubmitService(), _files, NullLogger<VerificationController>.Instance)
        {
            ControllerContext = sut.ControllerContext,
        };
        var result = await failing.Resubmit(Model());

        Assert.IsType<ViewResult>(result);
        Assert.Equal(_files.Saved.Order(), _files.Deleted.Order());
        Assert.Equal(2, _files.Deleted.Count);
    }

    private sealed class FailingSubmitService : IAccountVerificationService
    {
        public Task<AccountVerification?> GetLatestAsync(string userId) =>
            Task.FromResult<AccountVerification?>(new AccountVerification { Status = VerificationStatus.Rejected });
        public Task ResubmitAsync(string userId, BloodType declared, IEnumerable<StoredDocument> docs) =>
            throw new InvalidOperationException("boom");

        public Task<bool> IsVerifiedAsync(string userId) => throw new NotSupportedException();
        public Task CreatePendingAsync(string userId, BloodType declared, IEnumerable<StoredDocument> docs) => throw new NotSupportedException();
        public Task ApproveAsync(int verificationId, string adminId) => throw new NotSupportedException();
        public Task RejectAsync(int verificationId, string adminId, string remarks) => throw new NotSupportedException();
        public Task RequireReverificationAsync(string userId, BloodType newDeclared, IEnumerable<StoredDocument>? docs = null) => throw new NotSupportedException();
        public Task AttachDocumentsAsync(string userId, IEnumerable<StoredDocument> docs) => throw new NotSupportedException();
        public Task<VerificationDocument?> FindDocumentForViewerAsync(int documentId, string viewerId, bool isAdmin) => throw new NotSupportedException();
        public IQueryable<ApplicationUser> WhereVerified(IQueryable<ApplicationUser> users) => throw new NotSupportedException();
    }

    // ----- Attach -----

    [Fact]
    public async Task Attach_AddsDocumentsToEmptyPending()
    {
        await _service.RequireReverificationAsync("u1", BloodType.BPositive);

        var sut = Build("u1", Roles.User);
        var result = await sut.Attach(Model());

        Assert.IsType<RedirectToActionResult>(result);
        var latest = (await _service.GetLatestAsync("u1"))!;
        Assert.Equal(2, latest.Documents.Count);
        Assert.Equal(BloodType.BPositive, latest.DeclaredBloodType); // not taken from the form
    }

    [Fact]
    public async Task Attach_Unavailable_WhenPendingHasDocuments()
    {
        await _service.CreatePendingAsync("u1", BloodType.OPositive, Docs("a"));

        var sut = Build("u1", Roles.User);
        Assert.IsType<RedirectToActionResult>(await sut.Attach());
        Assert.IsType<RedirectToActionResult>(await sut.Attach(Model()));
        Assert.Empty(_files.Saved);
    }

    // ----- Document streaming (I25) -----

    private async Task<int> DocIdAsync(string userId)
    {
        await _service.CreatePendingAsync(userId, BloodType.OPositive, Docs(userId));
        return (await _service.GetLatestAsync(userId))!.Documents.First().VerificationDocumentId;
    }

    [Fact]
    public async Task Document_Owner_StreamsInlineWithNoSniff()
    {
        var id = await DocIdAsync("u1");
        var sut = Build("u1", Roles.User);

        var result = await sut.Document(id);

        var file = Assert.IsType<FileStreamResult>(result);
        Assert.Equal("application/pdf", file.ContentType);
        Assert.Equal("nosniff", sut.Response.Headers["X-Content-Type-Options"].ToString());
        Assert.Equal("inline", sut.Response.Headers.ContentDisposition.ToString());
    }

    [Fact]
    public async Task Document_AnotherUser_GetsNotFound()
    {
        var id = await DocIdAsync("u1");

        Assert.IsType<NotFoundResult>(await Build("u2", Roles.User).Document(id));
    }

    [Fact]
    public async Task Document_Admin_CanOpen()
    {
        var id = await DocIdAsync("u1");

        Assert.IsType<FileStreamResult>(await Build("admin", Roles.Admin).Document(id));
    }

    [Fact]
    public async Task Document_UnknownIdOrMissingFile_GetsNotFound()
    {
        var id = await DocIdAsync("u1");
        var sut = Build("u1", Roles.User);
        Assert.IsType<NotFoundResult>(await sut.Document(id + 999));

        _files.Missing.Add((await _service.FindDocumentForViewerAsync(id, "u1", false))!.StoredFileName);
        Assert.IsType<NotFoundResult>(await sut.Document(id));
    }

    [Fact]
    public void Authorization_Attributes()
    {
        var type = typeof(VerificationController);
        Assert.NotNull(Attribute.GetCustomAttribute(type, typeof(AuthorizeAttribute)));

        foreach (var name in new[] { "Index", "Resubmit", "Attach" })
            foreach (var m in type.GetMethods().Where(m => m.Name == name))
                Assert.Equal(Roles.User, ((AuthorizeAttribute)Attribute.GetCustomAttribute(m, typeof(AuthorizeAttribute))!).Roles);

        foreach (var m in type.GetMethods().Where(m => m.Name is "Resubmit" or "Attach" && m.GetParameters().Length == 1))
            Assert.NotNull(Attribute.GetCustomAttribute(m, typeof(ValidateAntiForgeryTokenAttribute)));
    }
}
