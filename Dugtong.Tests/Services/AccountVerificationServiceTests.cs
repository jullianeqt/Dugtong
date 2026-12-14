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

    [Test]
    public async Task NoVerification_IsNotVerified()
    {
        Assert.That(await _sut.IsVerifiedAsync("u1"), Is.False);
        Assert.That(await _sut.GetLatestAsync("u1"), Is.Null);
    }

    [Test]
    public async Task CreatePending_StoresDocumentsAndIsNotVerified()
    {
        await SubmitAsync("u1", BloodType.OPositive, "a");
        var latest = await _sut.GetLatestAsync("u1");
        Assert.That(latest!.Status, Is.EqualTo(VerificationStatus.Pending));
        Assert.That(latest.Documents.Count, Is.EqualTo(2));
        Assert.That(await _sut.IsVerifiedAsync("u1"), Is.False);
    }

    [Test]
    public async Task Approve_VerifiesAndCopiesBloodTypeToDonorProfile()
    {
        _db.DonorProfiles.Add(new DonorProfile { UserId = "u1", BloodType = BloodType.APositive });
        await _db.SaveChangesAsync();
        var id = await SubmitAsync("u1", BloodType.ONegative, "a");

        await _sut.ApproveAsync(id, "admin");

        Assert.That(await _sut.IsVerifiedAsync("u1"), Is.True);
        var v = await _sut.GetLatestAsync("u1");
        Assert.That(v!.AdminId, Is.EqualTo("admin"));
        Assert.That(v.DateVerified, Is.Not.Null);
        Assert.That((await _db.DonorProfiles.SingleAsync(p => p.UserId == "u1")).BloodType, Is.EqualTo(BloodType.ONegative));
    }

    [Test]
    public async Task Reject_RequiresRemarks()
    {
        var id = await SubmitAsync("u1", BloodType.OPositive, "a");
        await Assert.ThrowsAsync<ArgumentException>(() => _sut.RejectAsync(id, "admin", "  "));
        Assert.That((await _sut.GetLatestAsync("u1"))!.Status, Is.EqualTo(VerificationStatus.Pending));
    }

    [Test]
    public async Task Reject_NotVerifiedAndStoresRemarks()
    {
        var id = await SubmitAsync("u1", BloodType.OPositive, "a");
        await _sut.RejectAsync(id, "admin", "Name does not match ID");
        Assert.That(await _sut.IsVerifiedAsync("u1"), Is.False);
        Assert.That((await _sut.GetLatestAsync("u1"))!.Remarks, Is.EqualTo("Name does not match ID"));
    }

    [Test]
    public async Task DecidedVerification_CannotBeDecidedAgain()
    {
        var id = await SubmitAsync("u1", BloodType.OPositive, "a");
        await _sut.ApproveAsync(id, "admin");
        await Assert.ThrowsAsync<InvalidOperationException>(() => _sut.ApproveAsync(id, "admin"));
        await Assert.ThrowsAsync<InvalidOperationException>(() => _sut.RejectAsync(id, "admin", "x"));
        Assert.That(await _sut.IsVerifiedAsync("u1"), Is.True);
    }

    [Test]
    public async Task Resubmit_AfterReject_CreatesPending()
    {
        var id = await SubmitAsync("u1", BloodType.OPositive, "a");
        await _sut.RejectAsync(id, "admin", "Blurry");
        _time.Advance();

        await _sut.ResubmitAsync("u1", BloodType.OPositive, Docs("b"));

        var latest = await _sut.GetLatestAsync("u1");
        Assert.That(latest!.Status, Is.EqualTo(VerificationStatus.Pending));
        Assert.That(latest.AccountVerificationId, Is.Not.EqualTo(id));
        Assert.That(await _db.AccountVerifications.CountAsync(v => v.UserId == "u1"), Is.EqualTo(2));
    }

    [Test]
    public async Task Resubmit_WhenNotRejected_Throws()
    {
        await Assert.ThrowsAsync<InvalidOperationException>(() => _sut.ResubmitAsync("u1", BloodType.OPositive, Docs("a")));
        await SubmitAsync("u1", BloodType.OPositive, "b");
        await Assert.ThrowsAsync<InvalidOperationException>(() => _sut.ResubmitAsync("u1", BloodType.OPositive, Docs("c")));
    }

    [Test]
    public async Task Reverification_AfterApproval_MakesUserUnverified()
    {
        var id = await SubmitAsync("u1", BloodType.OPositive, "a");
        await _sut.ApproveAsync(id, "admin");
        Assert.That(await _sut.IsVerifiedAsync("u1"), Is.True);

        await _sut.RequireReverificationAsync("u1", BloodType.BPositive);

        Assert.That(await _sut.IsVerifiedAsync("u1"), Is.False);
        var latest = await _sut.GetLatestAsync("u1");
        Assert.That(latest!.Status, Is.EqualTo(VerificationStatus.Pending));
        Assert.That(latest.DeclaredBloodType, Is.EqualTo(BloodType.BPositive));
    }

    [Test]
    public async Task IsVerified_UsesOnlyLatest_AndOtherUsersAreIndependent()
    {
        var first = await SubmitAsync("u1", BloodType.OPositive, "a");
        await _sut.ApproveAsync(first, "admin");
        _time.Advance();
        await _sut.RequireReverificationAsync("u1", BloodType.OPositive);
        _time.Advance();
        var other = await SubmitAsync("u2", BloodType.APositive, "z");
        await _sut.ApproveAsync(other, "admin");

        Assert.That(await _sut.IsVerifiedAsync("u1"), Is.False);
        Assert.That(await _sut.IsVerifiedAsync("u2"), Is.True);
    }

    [Test]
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

        Assert.That(ids, Is.EqualTo(["u1"]));
    }

    [Test]
    public async Task AttachDocuments_AddsToEmptyPending()
    {
        await _sut.RequireReverificationAsync("u1", BloodType.APositive);

        await _sut.AttachDocumentsAsync("u1", Docs("a"));

        var latest = (await _sut.GetLatestAsync("u1"))!;
        Assert.That(latest.Status, Is.EqualTo(VerificationStatus.Pending));
        Assert.That(latest.Documents.Count, Is.EqualTo(2));
    }

    [Test]
    public async Task AttachDocuments_Throws_WhenPendingAlreadyHasDocuments()
    {
        await SubmitAsync("u1", BloodType.APositive, "a");

        await Assert.ThrowsAsync<InvalidOperationException>(() => _sut.AttachDocumentsAsync("u1", Docs("b")));
    }

    [Test]
    public async Task AttachDocuments_Throws_WhenNotPending()
    {
        var id = await SubmitAsync("u1", BloodType.APositive, "a");
        await _sut.RejectAsync(id, "admin", "bad");

        await Assert.ThrowsAsync<InvalidOperationException>(() => _sut.AttachDocumentsAsync("u1", Docs("b")));
    }

    [Test]
    public async Task FindDocumentForViewer_OnlyOwnerOrAdmin()
    {
        await SubmitAsync("u1", BloodType.APositive, "a");
        var docId = (await _sut.GetLatestAsync("u1"))!.Documents.First().VerificationDocumentId;

        Assert.That(await _sut.FindDocumentForViewerAsync(docId, "u1", isAdmin: false), Is.Not.Null);
        Assert.That(await _sut.FindDocumentForViewerAsync(docId, "u2", isAdmin: false), Is.Null);
        Assert.That(await _sut.FindDocumentForViewerAsync(docId, "admin", isAdmin: true), Is.Not.Null);
        Assert.That(await _sut.FindDocumentForViewerAsync(docId + 999, "u1", isAdmin: false), Is.Null);
    }

    private sealed class TestTime : TimeProvider
    {
        private DateTimeOffset _now = new(2026, 11, 25, 8, 0, 0, TimeSpan.Zero);
        public override DateTimeOffset GetUtcNow() => _now;
        public void Advance() => _now = _now.AddMinutes(1);
    }
}
