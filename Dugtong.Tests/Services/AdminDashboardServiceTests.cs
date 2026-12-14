using Dugtong.Constants;
using Dugtong.Data;
using Dugtong.Models;
using Dugtong.Models.Enums;
using Dugtong.Services;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Time.Testing;

namespace Dugtong.Tests.Services;

public sealed class AdminDashboardServiceTests : IDisposable
{
    private readonly SqliteConnection _connection = new("DataSource=:memory:");
    private readonly ApplicationDbContext _db;
    private readonly FakeTimeProvider _clock = new();
    private readonly AdminDashboardService _sut;
    private readonly RecordingFiles _files = new();
    private static readonly DateTime Now = new(2026, 11, 25, 12, 0, 0);

    public AdminDashboardServiceTests()
    {
        _connection.Open();
        _db = new ApplicationDbContext(new DbContextOptionsBuilder<ApplicationDbContext>().UseSqlite(_connection).Options);
        _db.Database.EnsureCreated();
        _clock.SetLocalTimeZone(TimeZoneInfo.Utc);
        _clock.SetUtcNow(new DateTimeOffset(Now, TimeSpan.Zero));

        _db.Roles.Add(new IdentityRole { Id = "role-admin", Name = Roles.Admin, NormalizedName = "ADMIN" });
        _db.Users.Add(NewUser("admin", "Admin One", MetroManilaCity.Manila));
        _db.UserRoles.Add(new IdentityUserRole<string> { UserId = "admin", RoleId = "role-admin" });
        _db.Users.Add(NewUser("a", "Ana Cruz", MetroManilaCity.Manila, BloodType.OPositive));
        _db.Users.Add(NewUser("b", "Ben Reyes", MetroManilaCity.QuezonCity, BloodType.OPositive));
        _db.Users.Add(NewUser("c", "Cy Santos", MetroManilaCity.QuezonCity, BloodType.ANegative));
        _db.SaveChanges();

        var store = new UserStore<ApplicationUser>(_db);
        var users = new UserManager<ApplicationUser>(store, Options.Create(new IdentityOptions()),
            new PasswordHasher<ApplicationUser>(), [], [new PasswordValidator<ApplicationUser>()], new UpperInvariantLookupNormalizer(),
            new IdentityErrorDescriber(), null!, NullLogger<UserManager<ApplicationUser>>.Instance);
        var requests = new BloodRequestService(_db, null!, new DistanceService(), _clock);
        _sut = new AdminDashboardService(_db, users, new AdminVerificationQueryService(_db), requests, _files, _clock);
    }

    public void Dispose()
    {
        _db.Dispose();
        _connection.Dispose();
    }

    private ApplicationUser NewUser(string id, string name, MetroManilaCity city, BloodType? blood = null)
    {
        var u = new ApplicationUser
        {
            Id = id, UserName = id, NormalizedUserName = id.ToUpperInvariant(), Email = $"{id}@gmail.com",
            NormalizedEmail = $"{id}@gmail.com".ToUpperInvariant(), FullName = name, AddressLine = "Fake St", City = city,
            LockoutEnabled = true,
        };
        if (blood is not null)
            u.DonorProfile = new DonorProfile { BloodType = blood.Value, CreatedAt = Now, UpdatedAt = Now };
        return u;
    }

    private int AddRequest(RequestStatus status, DateTime deadline)
    {
        var r = new BloodRequest
        {
            RequesterId = "a", PatientInitials = "XY", BloodType = BloodType.APositive, Hospital = "Fake Hospital",
            City = MetroManilaCity.Manila, UnitsNeeded = 1, Deadline = deadline, Status = status, CreatedAt = Now,
        };
        _db.BloodRequests.Add(r);
        _db.SaveChanges();
        return r.BloodRequestId;
    }

    [Test]
    public async Task Stats_ExpiredCountsPastDeadlineOpenAndMatched_WithoutMutatingData()
    {
        var past = Now.AddHours(-1);
        var future = Now.AddDays(1);
        var staleOpen = AddRequest(RequestStatus.Open, past);
        AddRequest(RequestStatus.Matched, past);
        AddRequest(RequestStatus.Expired, past);
        AddRequest(RequestStatus.Open, future);
        AddRequest(RequestStatus.Matched, future);
        AddRequest(RequestStatus.Fulfilled, past);
        AddRequest(RequestStatus.Removed, future);

        var stats = await _sut.GetStatsAsync();

        Assert.That(stats.RequestsByStatus, Is.EqualTo(new RequestStatusCounts(Open: 1, Matched: 1, Fulfilled: 1, Expired: 3, Removed: 1)));
        Assert.That(stats.RecentRequests.Single(r => r.BloodRequestId == staleOpen).Status, Is.EqualTo(RequestStatus.Expired));

        _db.ChangeTracker.Clear();
        Assert.That((await _db.BloodRequests.FindAsync(staleOpen))!.Status, Is.EqualTo(RequestStatus.Open));
    }

    [Test]
    public async Task Stats_CountsUsersByBloodTypeAndCity_ExcludingAdmins()
    {
        var stats = await _sut.GetStatsAsync();

        Assert.That(stats.TotalUsers, Is.EqualTo(3));
        Assert.That(stats.UsersByBloodType.Single(x => x.BloodType == BloodType.OPositive).Count, Is.EqualTo(2));
        Assert.That(stats.UsersByBloodType.Single(x => x.BloodType == BloodType.ANegative).Count, Is.EqualTo(1));
        Assert.That(stats.UsersByCity.Single(x => x.City == MetroManilaCity.Manila).Count, Is.EqualTo(1));
        Assert.That(stats.UsersByCity.Single(x => x.City == MetroManilaCity.QuezonCity).Count, Is.EqualTo(2));
    }

    [Test]
    public async Task Stats_CountsCompletedDonations()
    {
        var profileId = _db.DonorProfiles.First().DonorProfileId;
        _db.DonationHistories.AddRange(
            new DonationHistory { DonorProfileId = profileId, DonationDate = new DateOnly(2026, 1, 1), Hospital = "H", CreatedAt = Now },
            new DonationHistory { DonorProfileId = profileId, DonationDate = new DateOnly(2026, 2, 1), Hospital = "H", CreatedAt = Now });
        _db.SaveChanges();

        Assert.That((await _sut.GetStatsAsync()).CompletedDonations, Is.EqualTo(2));
    }

    [Test]
    public async Task ListUsers_SearchIgnoresLetterCase()
    {
        Assert.That((await _sut.ListUsersAsync("reyes", null, null)).Select(u => u.FullName), Is.EqualTo(["Ben Reyes"]));
        Assert.That((await _sut.ListUsersAsync("BEN", null, null)).Select(u => u.FullName), Is.EqualTo(["Ben Reyes"]));
    }

    [Test]
    public async Task ListUsers_FiltersCombine_AndExcludeAdmins()
    {
        Assert.That((await _sut.ListUsersAsync(null, null, null)).Count, Is.EqualTo(3));
        Assert.That((await _sut.ListUsersAsync(null, MetroManilaCity.QuezonCity, BloodType.ANegative)).Select(u => u.FullName), Is.EqualTo(["Cy Santos"]));
        Assert.That((await _sut.ListUsersAsync("Reyes", MetroManilaCity.QuezonCity, BloodType.OPositive)).Select(u => u.FullName), Is.EqualTo(["Ben Reyes"]));
        Assert.That(await _sut.ListUsersAsync("Ana", MetroManilaCity.QuezonCity, null), Is.Empty);
        Assert.That((await _sut.ListUsersAsync("b@gmail", null, null)).Select(u => u.Email), Is.EqualTo(["b@gmail.com"]));
    }

    [Test]
    public async Task ListUsers_ShowsLatestVerificationAndLockState()
    {
        _db.AccountVerifications.AddRange(
            new AccountVerification { UserId = "a", Status = VerificationStatus.Rejected, SubmittedAt = Now.AddDays(-2) },
            new AccountVerification { UserId = "a", Status = VerificationStatus.Approved, SubmittedAt = Now.AddDays(-1) });
        _db.SaveChanges();
        await _sut.LockAsync("admin", "b");

        var rows = await _sut.ListUsersAsync(null, null, null);

        Assert.That(rows.Single(r => r.Id == "a").Verification, Is.EqualTo(VerificationStatus.Approved));
        Assert.That(rows.Single(r => r.Id == "c").Verification, Is.Null);
        Assert.That(rows.Single(r => r.Id == "b").IsLocked, Is.True);
        Assert.That(rows.Single(r => r.Id == "a").IsLocked, Is.False);
    }

    [Test]
    public async Task Lock_AdminCannotLockSelfOrAnotherAdmin()
    {
        Assert.That(await _sut.LockAsync("admin", "admin"), Is.EqualTo(LockOutcome.NotAllowed));
        _db.Users.Add(NewUser("admin2", "Admin Two", MetroManilaCity.Manila));
        _db.UserRoles.Add(new IdentityUserRole<string> { UserId = "admin2", RoleId = "role-admin" });
        _db.SaveChanges();
        Assert.That(await _sut.LockAsync("admin", "admin2"), Is.EqualTo(LockOutcome.NotAllowed));
        Assert.That(await _sut.LockAsync("admin", "nobody"), Is.EqualTo(LockOutcome.NotFound));
    }

    [Test]
    public async Task Lock_ChangesSecurityStamp_SoExistingSessionsEnd()
    {
        var before = (await _db.Users.AsNoTracking().SingleAsync(u => u.Id == "a")).SecurityStamp;

        Assert.That(await _sut.LockAsync("admin", "a"), Is.EqualTo(LockOutcome.Success));

        var after = (await _db.Users.AsNoTracking().SingleAsync(u => u.Id == "a")).SecurityStamp;
        Assert.That(after, Is.Not.EqualTo(before));
    }

    [Test]
    public async Task LockAndUnlock_ToggleIdentityLockout_AndKeepUser()
    {
        Assert.That(await _sut.LockAsync("admin", "a"), Is.EqualTo(LockOutcome.Success));
        _db.ChangeTracker.Clear();
        Assert.That((await _db.Users.FindAsync("a"))!.LockoutEnd, Is.EqualTo(DateTimeOffset.MaxValue));

        Assert.That(await _sut.UnlockAsync("a"), Is.EqualTo(LockOutcome.Success));
        _db.ChangeTracker.Clear();
        Assert.That((await _db.Users.FindAsync("a"))!.LockoutEnd, Is.Null);
        Assert.That(await _sut.UnlockAsync("nobody"), Is.EqualTo(LockOutcome.NotFound));
    }

    // --- Delete (D-39) ---

    [Test]
    public async Task Delete_AdminCannotDeleteSelfOrAnotherAdmin()
    {
        Assert.That(await _sut.DeleteAsync("admin", "admin"), Is.EqualTo(LockOutcome.NotAllowed));
        _db.Users.Add(NewUser("admin2", "Admin Two", MetroManilaCity.Manila));
        _db.UserRoles.Add(new IdentityUserRole<string> { UserId = "admin2", RoleId = "role-admin" });
        _db.SaveChanges();
        Assert.That(await _sut.DeleteAsync("admin", "admin2"), Is.EqualTo(LockOutcome.NotAllowed));
        Assert.That(await _sut.DeleteAsync("admin", "nobody"), Is.EqualTo(LockOutcome.NotFound));
    }

    [Test]
    public async Task Delete_AnonymizesLocksAndHidesUser_ButKeepsHistory()
    {
        var profileId = _db.DonorProfiles.Single(p => p.UserId == "a").DonorProfileId;
        var done = AddRequest(RequestStatus.Fulfilled, Now.AddDays(-10));
        _db.DonationHistories.Add(new DonationHistory { DonorProfileId = profileId, DonationDate = new DateOnly(2026, 1, 1), Hospital = "H", CreatedAt = Now });
        var v = new AccountVerification { UserId = "a", Status = VerificationStatus.Approved, SubmittedAt = Now };
        v.Documents.Add(new VerificationDocument { DocumentType = DocumentType.GovernmentId, StoredFileName = "2026/11/id.png",
            OriginalFileName = "id.png", ContentType = "image/png", SizeBytes = 1, UploadedAt = Now });
        _db.AccountVerifications.Add(v);
        var user = _db.Users.Single(u => u.Id == "a");
        user.PasswordHash = "hash"; user.PhoneNumber = "09170000000"; user.Latitude = 14.6m; user.Longitude = 121m;
        _db.SaveChanges();
        var stamp = user.SecurityStamp;

        Assert.That(await _sut.DeleteAsync("admin", "a"), Is.EqualTo(LockOutcome.Success));

        _db.ChangeTracker.Clear();
        var deleted = await _db.Users.SingleAsync(u => u.Id == "a");
        Assert.That(deleted.FullName, Is.EqualTo(AdminDashboardService.DeletedUserName));
        Assert.That(deleted.Email, Is.EqualTo("deleted-a@deleted.invalid"));
        Assert.That(deleted.PasswordHash, Is.Null);
        Assert.That(deleted.PhoneNumber, Is.Null);
        Assert.That(deleted.Latitude, Is.Null);
        Assert.That(deleted.LockoutEnd, Is.EqualTo(DateTimeOffset.MaxValue));
        Assert.That(deleted.SecurityStamp, Is.Not.EqualTo(stamp));
        Assert.That(deleted.DeletedAt, Is.Not.Null);
        Assert.That(_db.AccountVerifications.Where(x => x.UserId == "a"), Is.Empty);
        Assert.That(_db.VerificationDocuments, Is.Empty);
        Assert.That(_files.Deleted, Is.EqualTo(["2026/11/id.png"]));

        Assert.That(_db.DonationHistories.Where(h => h.DonorProfileId == profileId), Has.Exactly(1).Items);
        Assert.That((await _db.BloodRequests.FindAsync(done))!.Status, Is.EqualTo(RequestStatus.Fulfilled));
        Assert.That((await _sut.ListUsersAsync(null, null, null)).Any(r => r.Id == "a"), Is.False);
        Assert.That((await _sut.GetStatsAsync()).TotalUsers, Is.EqualTo(2));
        Assert.That(await _sut.UnlockAsync("a"), Is.EqualTo(LockOutcome.NotAllowed));
        Assert.That(await _sut.DeleteAsync("admin", "a"), Is.EqualTo(LockOutcome.NotFound));
    }

    [Test]
    public async Task Delete_RemovesLiveRequests_AndCancelsLiveResponses()
    {
        var mine = AddRequest(RequestStatus.Matched, Now.AddDays(2)); // posted by "a"
        var bProfile = _db.DonorProfiles.Single(p => p.UserId == "b").DonorProfileId;
        var aProfile = _db.DonorProfiles.Single(p => p.UserId == "a").DonorProfileId;
        var theirs = new BloodRequest
        {
            RequesterId = "c", PatientInitials = "ZZ", BloodType = BloodType.OPositive, Hospital = "Fake Hospital",
            City = MetroManilaCity.Manila, UnitsNeeded = 1, Deadline = Now.AddDays(2), Status = RequestStatus.Matched, CreatedAt = Now,
        };
        _db.BloodRequests.Add(theirs);
        _db.SaveChanges();
        _db.DonationResponses.AddRange(
            new DonationResponse { DonorProfileId = bProfile, BloodRequestId = mine, ResponseStatus = ResponseStatus.Accepted, ResponseDate = Now },
            new DonationResponse { DonorProfileId = aProfile, BloodRequestId = theirs.BloodRequestId, ResponseStatus = ResponseStatus.Accepted, ResponseDate = Now });
        _db.SaveChanges();

        Assert.That(await _sut.DeleteAsync("admin", "a"), Is.EqualTo(LockOutcome.Success));

        _db.ChangeTracker.Clear();
        var removed = (await _db.BloodRequests.FindAsync(mine))!;
        Assert.That(removed.Status, Is.EqualTo(RequestStatus.Removed));
        Assert.That(removed.RemovedById, Is.EqualTo("admin"));
        Assert.That(string.IsNullOrEmpty(removed.RemovalReason), Is.False);
        Assert.That((await _db.BloodRequests.FindAsync(theirs.BloodRequestId))!.Status, Is.EqualTo(RequestStatus.Open));
        AssertEx.All(_db.DonationResponses, d => Assert.That(d.ResponseStatus, Is.EqualTo(ResponseStatus.Cancelled)));
        Assert.That(_db.DonorProfiles.Single(p => p.DonorProfileId == aProfile).IsAvailable, Is.False);
    }

    // --- Password reset (D-40) ---

    [Test]
    public async Task ResetPassword_SetsWorkingTemporaryPassword_AndEndsSessions()
    {
        var hasher = new PasswordHasher<ApplicationUser>();
        var user = _db.Users.Single(u => u.Id == "a");
        user.PasswordHash = hasher.HashPassword(user, "OldPass1!");
        _db.SaveChanges();
        var stamp = user.SecurityStamp;

        var result = await _sut.ResetPasswordAsync("admin", "a");

        Assert.That(result.Outcome, Is.EqualTo(LockOutcome.Success));
        Assert.That(result.FullName, Is.EqualTo("Ana Cruz"));
        _db.ChangeTracker.Clear();
        var after = await _db.Users.SingleAsync(u => u.Id == "a");
        Assert.That(hasher.VerifyHashedPassword(after, after.PasswordHash!, result.TemporaryPassword!), Is.Not.EqualTo(PasswordVerificationResult.Failed));
        Assert.That(hasher.VerifyHashedPassword(after, after.PasswordHash!, "OldPass1!"), Is.EqualTo(PasswordVerificationResult.Failed));
        Assert.That(after.SecurityStamp, Is.Not.EqualTo(stamp));
    }

    [Test]
    public async Task ResetPassword_NotAllowedForSelfAdminsOrDeleted()
    {
        Assert.That((await _sut.ResetPasswordAsync("admin", "admin")).Outcome, Is.EqualTo(LockOutcome.NotAllowed));
        Assert.That((await _sut.ResetPasswordAsync("admin", "nobody")).Outcome, Is.EqualTo(LockOutcome.NotFound));
        await _sut.DeleteAsync("admin", "b");
        Assert.That((await _sut.ResetPasswordAsync("admin", "b")).Outcome, Is.EqualTo(LockOutcome.NotFound));
    }

    [Test]
    public void TemporaryPassword_MeetsDefaultIdentityRules()
    {
        for (var i = 0; i < 50; i++)
        {
            var p = AdminDashboardService.GenerateTemporaryPassword();
            Assert.That(p.Length, Is.EqualTo(14));
            Assert.That(p.Any(char.IsUpper), Is.True);
            Assert.That(p.Any(char.IsLower), Is.True);
            Assert.That(p.Any(char.IsDigit), Is.True);
            Assert.That(p.Any(c => !char.IsLetterOrDigit(c)), Is.True);
        }
    }

    private sealed class RecordingFiles : IFileStorageService
    {
        public List<string> Deleted { get; } = [];
        public FileValidationResult Validate(IFormFile file) => FileValidationResult.Ok();
        public Task<StoredFile> SaveAsync(IFormFile file, CancellationToken ct = default) => throw new NotSupportedException();
        public Task<Stream> OpenReadAsync(string storedFileName, CancellationToken ct = default) => throw new NotSupportedException();
        public Task DeleteAsync(string storedFileName, CancellationToken ct = default)
        {
            Deleted.Add(storedFileName);
            return Task.CompletedTask;
        }
    }
}
