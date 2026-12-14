using System.Security.Claims;
using Dugtong.Constants;
using Dugtong.Controllers;
using Dugtong.Data;
using Dugtong.Models;
using Dugtong.Models.Enums;
using Dugtong.Services;
using Dugtong.ViewModels.Admin;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ViewFeatures;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace Dugtong.Tests.Services;

public sealed class AdminVerificationTests : IDisposable
{
    private readonly SqliteConnection _connection = new("DataSource=:memory:");
    private readonly ApplicationDbContext _db;
    private readonly AdminVerificationQueryService _queries;
    private readonly AccountVerificationService _verification;
    private int _minute;

    public AdminVerificationTests()
    {
        _connection.Open();
        _db = new ApplicationDbContext(new DbContextOptionsBuilder<ApplicationDbContext>().UseSqlite(_connection).Options);
        _db.Database.EnsureCreated();
        foreach (var id in new[] { "u1", "u2", "u3", "admin" })
        {
            _db.Users.Add(new ApplicationUser
            {
                Id = id, UserName = id, NormalizedUserName = id.ToUpperInvariant(),
                Email = $"{id}@gmail.com", FullName = "Test " + id, AddressLine = "Fake St",
            });
        }
        _db.SaveChanges();
        _queries = new AdminVerificationQueryService(_db);
        _verification = new AccountVerificationService(_db, TimeProvider.System);
    }

    public void Dispose()
    {
        _db.Dispose();
        _connection.Dispose();
    }

    private int Add(string userId, VerificationStatus status = VerificationStatus.Pending, string? remarks = null)
    {
        var v = new AccountVerification
        {
            UserId = userId, Status = status, DeclaredBloodType = BloodType.OPositive, Remarks = remarks,
            SubmittedAt = new DateTime(2026, 11, 1, 0, 0, 0, DateTimeKind.Utc).AddMinutes(_minute++),
        };
        _db.AccountVerifications.Add(v);
        _db.SaveChanges();
        return v.AccountVerificationId;
    }

    [Test]
    public async Task Pending_ListsOldestFirst()
    {
        var first = Add("u2");
        var second = Add("u1");
        var list = await _queries.ListLatestAsync(VerificationStatus.Pending);
        Assert.That(list.Select(i => i.VerificationId), Is.EqualTo([first, second]));
    }

    [Test]
    public async Task Search_FiltersByNameOrEmail()
    {
        Add("u1");
        var second = Add("u2");

        Assert.That(AssertEx.Single(await _queries.ListLatestAsync(VerificationStatus.Pending, "Test u2")).VerificationId, Is.EqualTo(second));
        Assert.That(AssertEx.Single(await _queries.ListLatestAsync(VerificationStatus.Pending, "u2@gmail")).VerificationId, Is.EqualTo(second));
        Assert.That(await _queries.ListLatestAsync(VerificationStatus.Pending, "nobody"), Is.Empty);
        Assert.That((await _queries.ListLatestAsync(VerificationStatus.Pending, "  ")).Count, Is.EqualTo(2));
    }

    [Test]
    public async Task OnlyLatestPerUser_AndStatusFilterApplies()
    {
        Add("u1", VerificationStatus.Rejected, "blurry");
        var latest = Add("u1");
        Add("u2", VerificationStatus.Approved);

        var pending = await _queries.ListLatestAsync(VerificationStatus.Pending);
        Assert.That(AssertEx.Single(pending).VerificationId, Is.EqualTo(latest));
        Assert.That(pending[0].AttemptNumber, Is.EqualTo(2));
        Assert.That(await _queries.ListLatestAsync(VerificationStatus.Rejected), Is.Empty);
        Assert.That(await _queries.ListLatestAsync(VerificationStatus.Approved), Has.Exactly(1).Items);
        Assert.That(await _queries.CountPendingAsync(), Is.EqualTo(1));
    }

    [Test]
    public async Task GetReview_ReturnsPreviousAttemptsWithRemarks()
    {
        Add("u1", VerificationStatus.Rejected, "blurry");
        var current = Add("u1");
        var review = await _queries.GetReviewAsync(current);
        Assert.That(review, Is.Not.Null);
        Assert.That(review.AttemptNumber, Is.EqualTo(2));
        Assert.That(AssertEx.Single(review.PreviousAttempts).Remarks, Is.EqualTo("blurry"));
        Assert.That(await _queries.GetReviewAsync(9999), Is.Null);
    }

    private AdminController Controller(IFileStorageService? files = null)
    {
        var c = new AdminController(_queries, _verification, files ?? new FakeFiles(), null!, null!, null!)
        {
            ControllerContext = new ControllerContext
            {
                HttpContext = new DefaultHttpContext
                {
                    User = new ClaimsPrincipal(new ClaimsIdentity(
                        [new Claim(ClaimTypes.NameIdentifier, "admin")], "test")),
                },
            },
        };
        c.TempData = new TempDataDictionary(c.HttpContext, new FakeTempDataProvider());
        return c;
    }

    [Test]
    public void Controller_RequiresAdminRole()
    {
        var attr = typeof(AdminController).GetCustomAttributes(typeof(AuthorizeAttribute), true)
            .Cast<AuthorizeAttribute>().Single();
        Assert.That(attr.Roles, Is.EqualTo(Roles.Admin));
    }

    [Test]
    public async Task Approve_AlreadyDecided_ShowsErrorInsteadOfThrowing()
    {
        var id = Add("u1", VerificationStatus.Approved);
        var c = Controller();
        var result = await c.Approve(id);
        Assert.That(result, Is.TypeOf<RedirectToActionResult>());
        Assert.That(c.TempData["Error"], Is.Not.Null);
    }

    [Test]
    public async Task Reject_BlankRemarks_RedisplaysReviewAndKeepsPending()
    {
        var id = Add("u1");
        var c = Controller();
        c.ModelState.AddModelError("Remarks", "required");
        var result = await c.Reject(id, new ReviewDecisionViewModel());
        Assert.That(result, Is.TypeOf<ViewResult>());
        Assert.That(await _queries.ListLatestAsync(VerificationStatus.Pending), Has.Exactly(1).Items);
    }

    [Test]
    public async Task Reject_WithRemarks_StoresThemForTheUser()
    {
        var id = Add("u1");
        var c = Controller();
        await c.Reject(id, new ReviewDecisionViewModel { Remarks = " Photo is blurry " });
        var latest = await _verification.GetLatestAsync("u1");
        Assert.That(latest!.Status, Is.EqualTo(VerificationStatus.Rejected));
        Assert.That(latest.Remarks, Is.EqualTo("Photo is blurry"));
    }

    [Test]
    public async Task Approve_MakesUserVerified()
    {
        var id = Add("u1");
        await Controller().Approve(id);
        Assert.That(await _verification.IsVerifiedAsync("u1"), Is.True);
    }

    [Test]
    public async Task Document_StreamsInlineWithNoSniff_AndUnknownIs404()
    {
        var id = Add("u1");
        _db.VerificationDocuments.Add(new VerificationDocument
        {
            AccountVerificationId = id, DocumentType = DocumentType.GovernmentId,
            StoredFileName = "2026/11/a.pdf", OriginalFileName = "a.pdf", ContentType = "application/pdf",
            SizeBytes = 3, UploadedAt = DateTime.UtcNow,
        });
        _db.SaveChanges();
        var docId = _db.VerificationDocuments.Single().VerificationDocumentId;

        var c = Controller();
        var result = await c.Document(docId);
        var file = AssertEx.IsType<FileStreamResult>(result);
        Assert.That(file.ContentType, Is.EqualTo("application/pdf"));
        Assert.That(c.Response.Headers["X-Content-Type-Options"], Is.EqualTo("nosniff"));
        Assert.That(c.Response.Headers.ContentDisposition, Is.EqualTo("inline"));

        Assert.That(await c.Document(9999), Is.TypeOf<NotFoundResult>());
    }

    private sealed class FakeFiles : IFileStorageService
    {
        public FileValidationResult Validate(IFormFile file) => FileValidationResult.Ok();
        public Task<StoredFile> SaveAsync(IFormFile file, CancellationToken ct = default) => throw new NotSupportedException();
        public Task<Stream> OpenReadAsync(string storedFileName, CancellationToken ct = default) =>
            Task.FromResult<Stream>(new MemoryStream([1, 2, 3]));
        public Task DeleteAsync(string storedFileName, CancellationToken ct = default) => Task.CompletedTask;
    }

    private sealed class FakeTempDataProvider : ITempDataProvider
    {
        public IDictionary<string, object> LoadTempData(HttpContext context) => new Dictionary<string, object>();
        public void SaveTempData(HttpContext context, IDictionary<string, object> values) { }
    }
}
