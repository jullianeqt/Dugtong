using Dugtong.Data;
using Dugtong.Models;
using Dugtong.Models.Enums;
using Dugtong.Services;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace Dugtong.Tests.Services;

public sealed class AccountVerificationServiceTests : IDisposable
{
    private readonly SqliteConnection _connection = new("DataSource=:memory:");
    private readonly ApplicationDbContext _db;
    private readonly TestTime _time = new();
    private readonly AccountVerificationService _sut;

    public AccountVerificationServiceTests()
    {
        _connection.Open();
        _db = new ApplicationDbContext(new DbContextOptionsBuilder<ApplicationDbContext>().UseSqlite(_connection).Options);
        _db.Database.EnsureCreated();
        _db.Users.AddRange(NewUser("u1"), NewUser("u2"), NewUser("admin"));
        _db.SaveChanges();
        _sut = new AccountVerificationService(_db, _time);
    }

    public void Dispose()
    {
        _db.Dispose();
        _connection.Dispose();
    }

    private static ApplicationUser NewUser(string id) => new()
    {
        Id = id, UserName = id, NormalizedUserName = id.ToUpperInvariant(),
        Email = $"{id}@gmail.com", FullName = "Test " + id, AddressLine = "Fake St",
    };

    private static List<StoredDocument> Docs(string tag) =>
    [
        new(DocumentType.GovernmentId, new StoredFile($"2026/11/{tag}-id.pdf", "id.pdf", "application/pdf", 10)),
        new(DocumentType.BloodDonorCard, new StoredFile($"2026/11/{tag}-card.pdf", "card.pdf", "application/pdf", 10)),
    ];

    private async Task<int> SubmitAsync(string userId, BloodType type, string tag)
    {
        await _sut.CreatePendingAsync(userId, type, Docs(tag));
        _time.Advance();
        return (await _sut.GetLatestAsync(userId))!.AccountVerificationId;
    }

    [Fact]
    public async Task NoVerification_IsNotVerified()
    {
        Assert.False(await _sut.IsVerifiedAsync("u1"));
        Assert.Null(await _sut.GetLatestAsync("u1"));
    }

    [Fact]
    public async Task CreatePending_StoresDocumentsAndIsNotVerified()
    {
        await SubmitAsync("u1", BloodType.OPositive, "a");
        var latest = await _sut.GetLatestAsync("u1");
        Assert.Equal(VerificationStatus.Pending, latest!.Status);
        Assert.Equal(2, latest.Documents.Count);
        Assert.False(await _sut.IsVerifiedAsync("u1"));
    }

    [Fact]
    public async Task Approve_VerifiesAndCopiesBloodTypeToDonorProfile()
    {
        _db.DonorProfiles.Add(new DonorProfile { UserId = "u1", BloodType = BloodType.APositive });
        await _db.SaveChangesAsync();
        var id = await SubmitAsync("u1", BloodType.ONegative, "a");

        await _sut.ApproveAsync(id, "admin");

        Assert.True(await _sut.IsVerifiedAsync("u1"));
        var v = await _sut.GetLatestAsync("u1");
        Assert.Equal("admin", v!.AdminId);
        Assert.NotNull(v.DateVerified);
        Assert.Equal(BloodType.ONegative, (await _db.DonorProfiles.SingleAsync(p => p.UserId == "u1")).BloodType);
    }

    [Fact]
    public async Task Reject_RequiresRemarks()
    {
        var id = await SubmitAsync("u1", BloodType.OPositive, "a");
        await Assert.ThrowsAsync<ArgumentException>(() => _sut.RejectAsync(id, "admin", "  "));
        Assert.Equal(VerificationStatus.Pending, (await _sut.GetLatestAsync("u1"))!.Status);
    }

    [Fact]
    public async Task Reject_NotVerifiedAndStoresRemarks()
    {
        var id = await SubmitAsync("u1", BloodType.OPositive, "a");
        await _sut.RejectAsync(id, "admin", "Name does not match ID");
        Assert.False(await _sut.IsVerifiedAsync("u1"));
        Assert.Equal("Name does not match ID", (await _sut.GetLatestAsync("u1"))!.Remarks);
    }

    [Fact]
    public async Task DecidedVerification_CannotBeDecidedAgain()
    {
        var id = await SubmitAsync("u1", BloodType.OPositive, "a");
        await _sut.ApproveAsync(id, "admin");
        await Assert.ThrowsAsync<InvalidOperationException>(() => _sut.ApproveAsync(id, "admin"));
        await Assert.ThrowsAsync<InvalidOperationException>(() => _sut.RejectAsync(id, "admin", "x"));
        Assert.True(await _sut.IsVerifiedAsync("u1"));
    }

    [Fact]
    public async Task Resubmit_AfterReject_CreatesPending()
    {
        var id = await SubmitAsync("u1", BloodType.OPositive, "a");
        await _sut.RejectAsync(id, "admin", "Blurry");
        _time.Advance();

        await _sut.ResubmitAsync("u1", BloodType.OPositive, Docs("b"));

        var latest = await _sut.GetLatestAsync("u1");
        Assert.Equal(VerificationStatus.Pending, latest!.Status);
        Assert.NotEqual(id, latest.AccountVerificationId);
        Assert.Equal(2, await _db.AccountVerifications.CountAsync(v => v.UserId == "u1"));
    }

    [Fact]
    public async Task Resubmit_WhenNotRejected_Throws()
    {
        await Assert.ThrowsAsync<InvalidOperationException>(() => _sut.ResubmitAsync("u1", BloodType.OPositive, Docs("a")));
        await SubmitAsync("u1", BloodType.OPositive, "b");
        await Assert.ThrowsAsync<InvalidOperationException>(() => _sut.ResubmitAsync("u1", BloodType.OPositive, Docs("c")));
    }

    [Fact]
    public async Task Reverification_AfterApproval_MakesUserUnverified()
    {
        var id = await SubmitAsync("u1", BloodType.OPositive, "a");
        await _sut.ApproveAsync(id, "admin");
        Assert.True(await _sut.IsVerifiedAsync("u1"));

        await _sut.RequireReverificationAsync("u1", BloodType.BPositive);

        Assert.False(await _sut.IsVerifiedAsync("u1"));
        var latest = await _sut.GetLatestAsync("u1");
        Assert.Equal(VerificationStatus.Pending, latest!.Status);
        Assert.Equal(BloodType.BPositive, latest.DeclaredBloodType);
    }

    [Fact]
    public async Task IsVerified_UsesOnlyLatest_AndOtherUsersAreIndependent()
    {
        var first = await SubmitAsync("u1", BloodType.OPositive, "a");
        await _sut.ApproveAsync(first, "admin");
        _time.Advance();
        await _sut.RequireReverificationAsync("u1", BloodType.OPositive);
        _time.Advance();
        var other = await SubmitAsync("u2", BloodType.APositive, "z");
        await _sut.ApproveAsync(other, "admin");

        Assert.False(await _sut.IsVerifiedAsync("u1"));
        Assert.True(await _sut.IsVerifiedAsync("u2"));
    }

    [Fact]
    public async Task WhereVerified_ReturnsOnlyUsersWhoseLatestIsApproved()
    {
        var a = await SubmitAsync("u1", BloodType.OPositive, "a");
        await _sut.ApproveAsync(a, "admin");
        _time.Advance();
        var b = await SubmitAsync("u2", BloodType.APositive, "b");
        await _sut.ApproveAsync(b, "admin");
        _time.Advance();
        await _sut.RequireReverificationAsync("u2", BloodType.APositive);

        var ids = await _sut.WhereVerified(_db.Users).Select(u => u.Id).ToListAsync();

        Assert.Equal(["u1"], ids);
    }

    [Fact]
    public async Task AttachDocuments_AddsToEmptyPending()
    {
        await _sut.RequireReverificationAsync("u1", BloodType.APositive);

        await _sut.AttachDocumentsAsync("u1", Docs("a"));

        var latest = (await _sut.GetLatestAsync("u1"))!;
        Assert.Equal(VerificationStatus.Pending, latest.Status);
        Assert.Equal(2, latest.Documents.Count);
    }

    [Fact]
    public async Task AttachDocuments_Throws_WhenPendingAlreadyHasDocuments()
    {
        await SubmitAsync("u1", BloodType.APositive, "a");

        await Assert.ThrowsAsync<InvalidOperationException>(() => _sut.AttachDocumentsAsync("u1", Docs("b")));
    }

    [Fact]
    public async Task AttachDocuments_Throws_WhenNotPending()
    {
        var id = await SubmitAsync("u1", BloodType.APositive, "a");
        await _sut.RejectAsync(id, "admin", "bad");

        await Assert.ThrowsAsync<InvalidOperationException>(() => _sut.AttachDocumentsAsync("u1", Docs("b")));
    }

    [Fact]
    public async Task FindDocumentForViewer_OnlyOwnerOrAdmin()
    {
        await SubmitAsync("u1", BloodType.APositive, "a");
        var docId = (await _sut.GetLatestAsync("u1"))!.Documents.First().VerificationDocumentId;

        Assert.NotNull(await _sut.FindDocumentForViewerAsync(docId, "u1", isAdmin: false));
        Assert.Null(await _sut.FindDocumentForViewerAsync(docId, "u2", isAdmin: false));
        Assert.NotNull(await _sut.FindDocumentForViewerAsync(docId, "admin", isAdmin: true));
        Assert.Null(await _sut.FindDocumentForViewerAsync(docId + 999, "u1", isAdmin: false));
    }

    private sealed class TestTime : TimeProvider
    {
        private DateTimeOffset _now = new(2026, 11, 25, 8, 0, 0, TimeSpan.Zero);
        public override DateTimeOffset GetUtcNow() => _now;
        public void Advance() => _now = _now.AddMinutes(1);
    }
}
