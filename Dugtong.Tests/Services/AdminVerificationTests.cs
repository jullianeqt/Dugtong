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

    [Fact]
    public async Task Pending_ListsOldestFirst()
    {
        var first = Add("u2");
        var second = Add("u1");
        var list = await _queries.ListLatestAsync(VerificationStatus.Pending);
        Assert.Equal([first, second], list.Select(i => i.VerificationId));
    }

    [Fact]
    public async Task Search_FiltersByNameOrEmail()
    {
        Add("u1");
        var second = Add("u2");

        Assert.Equal(second, Assert.Single(await _queries.ListLatestAsync(VerificationStatus.Pending, "Test u2")).VerificationId);
        Assert.Equal(second, Assert.Single(await _queries.ListLatestAsync(VerificationStatus.Pending, "u2@gmail")).VerificationId);
        Assert.Empty(await _queries.ListLatestAsync(VerificationStatus.Pending, "nobody"));
        Assert.Equal(2, (await _queries.ListLatestAsync(VerificationStatus.Pending, "  ")).Count);
    }

    [Fact]
    public async Task OnlyLatestPerUser_AndStatusFilterApplies()
    {
        Add("u1", VerificationStatus.Rejected, "blurry");
        var latest = Add("u1");
        Add("u2", VerificationStatus.Approved);

        var pending = await _queries.ListLatestAsync(VerificationStatus.Pending);
        Assert.Equal(latest, Assert.Single(pending).VerificationId);
        Assert.Equal(2, pending[0].AttemptNumber);
        Assert.Empty(await _queries.ListLatestAsync(VerificationStatus.Rejected));
        Assert.Single(await _queries.ListLatestAsync(VerificationStatus.Approved));
        Assert.Equal(1, await _queries.CountPendingAsync());
    }

    [Fact]
    public async Task GetReview_ReturnsPreviousAttemptsWithRemarks()
    {
        Add("u1", VerificationStatus.Rejected, "blurry");
        var current = Add("u1");
        var review = await _queries.GetReviewAsync(current);
        Assert.NotNull(review);
        Assert.Equal(2, review.AttemptNumber);
        Assert.Equal("blurry", Assert.Single(review.PreviousAttempts).Remarks);
        Assert.Null(await _queries.GetReviewAsync(9999));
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

    [Fact]
    public void Controller_RequiresAdminRole()
    {
        var attr = typeof(AdminController).GetCustomAttributes(typeof(AuthorizeAttribute), true)
            .Cast<AuthorizeAttribute>().Single();
        Assert.Equal(Roles.Admin, attr.Roles);
    }

    [Fact]
    public async Task Approve_AlreadyDecided_ShowsErrorInsteadOfThrowing()
    {
        var id = Add("u1", VerificationStatus.Approved);
        var c = Controller();
        var result = await c.Approve(id);
        Assert.IsType<RedirectToActionResult>(result);
        Assert.NotNull(c.TempData["Error"]);
    }

    [Fact]
    public async Task Reject_BlankRemarks_RedisplaysReviewAndKeepsPending()
    {
        var id = Add("u1");
        var c = Controller();
        c.ModelState.AddModelError("Remarks", "required");
        var result = await c.Reject(id, new ReviewDecisionViewModel());
        Assert.IsType<ViewResult>(result);
        Assert.Single(await _queries.ListLatestAsync(VerificationStatus.Pending));
    }

    [Fact]
    public async Task Reject_WithRemarks_StoresThemForTheUser()
    {
        var id = Add("u1");
        var c = Controller();
        await c.Reject(id, new ReviewDecisionViewModel { Remarks = " Photo is blurry " });
        var latest = await _verification.GetLatestAsync("u1");
        Assert.Equal(VerificationStatus.Rejected, latest!.Status);
        Assert.Equal("Photo is blurry", latest.Remarks);
    }

    [Fact]
    public async Task Approve_MakesUserVerified()
    {
        var id = Add("u1");
        await Controller().Approve(id);
        Assert.True(await _verification.IsVerifiedAsync("u1"));
    }

    [Fact]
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
        var file = Assert.IsType<FileStreamResult>(result);
        Assert.Equal("application/pdf", file.ContentType);
        Assert.Equal("nosniff", c.Response.Headers["X-Content-Type-Options"]);
        Assert.Equal("inline", c.Response.Headers.ContentDisposition);

        Assert.IsType<NotFoundResult>(await c.Document(9999));
    }

    private sealed class FakeFiles : IFileStorageService
    {
        public FileValidationResult Validate(IFormFile file) => FileValidationResult.Ok();
        public Task<StoredFile> SaveAsync(IFormFile file, CancellationToken ct = default) => throw new NotSupportedException();
        public Stream OpenRead(string storedFileName) => new MemoryStream([1, 2, 3]);
        public void Delete(string storedFileName) { }
    }

    private sealed class FakeTempDataProvider : ITempDataProvider
    {
        public IDictionary<string, object> LoadTempData(HttpContext context) => new Dictionary<string, object>();
        public void SaveTempData(HttpContext context, IDictionary<string, object> values) { }
    }
}
