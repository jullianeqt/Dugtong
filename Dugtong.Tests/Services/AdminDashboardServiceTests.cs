using Dugtong.Constants;
using Dugtong.Data;
using Dugtong.Models;
using Dugtong.Models.Enums;
using Dugtong.Services;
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
            new PasswordHasher<ApplicationUser>(), [], [], new UpperInvariantLookupNormalizer(),
            new IdentityErrorDescriber(), null!, NullLogger<UserManager<ApplicationUser>>.Instance);
        var requests = new BloodRequestService(_db, null!, new DistanceService(), _clock);
        _sut = new AdminDashboardService(_db, users, new AdminVerificationQueryService(_db), requests, _clock);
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

    [Fact]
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

        Assert.Equal(new RequestStatusCounts(Open: 1, Matched: 1, Fulfilled: 1, Expired: 3, Removed: 1), stats.RequestsByStatus);
        Assert.Equal(RequestStatus.Expired, stats.RecentRequests.Single(r => r.BloodRequestId == staleOpen).Status);

        _db.ChangeTracker.Clear();
        Assert.Equal(RequestStatus.Open, (await _db.BloodRequests.FindAsync(staleOpen))!.Status);
    }

    [Fact]
    public async Task Stats_CountsUsersByBloodTypeAndCity_ExcludingAdmins()
    {
        var stats = await _sut.GetStatsAsync();

        Assert.Equal(3, stats.TotalUsers);
        Assert.Equal(2, stats.UsersByBloodType.Single(x => x.BloodType == BloodType.OPositive).Count);
        Assert.Equal(1, stats.UsersByBloodType.Single(x => x.BloodType == BloodType.ANegative).Count);
        Assert.Equal(1, stats.UsersByCity.Single(x => x.City == MetroManilaCity.Manila).Count);
        Assert.Equal(2, stats.UsersByCity.Single(x => x.City == MetroManilaCity.QuezonCity).Count);
    }

    [Fact]
    public async Task Stats_CountsCompletedDonations()
    {
        var profileId = _db.DonorProfiles.First().DonorProfileId;
        _db.DonationHistories.AddRange(
            new DonationHistory { DonorProfileId = profileId, DonationDate = new DateOnly(2026, 1, 1), Hospital = "H", CreatedAt = Now },
            new DonationHistory { DonorProfileId = profileId, DonationDate = new DateOnly(2026, 2, 1), Hospital = "H", CreatedAt = Now });
        _db.SaveChanges();

        Assert.Equal(2, (await _sut.GetStatsAsync()).CompletedDonations);
    }

    [Fact]
    public async Task ListUsers_SearchIgnoresLetterCase()
    {
        Assert.Equal(["Ben Reyes"], (await _sut.ListUsersAsync("reyes", null, null)).Select(u => u.FullName));
        Assert.Equal(["Ben Reyes"], (await _sut.ListUsersAsync("BEN", null, null)).Select(u => u.FullName));
    }

    [Fact]
    public async Task ListUsers_FiltersCombine_AndExcludeAdmins()
    {
        Assert.Equal(3, (await _sut.ListUsersAsync(null, null, null)).Count);
        Assert.Equal(["Cy Santos"], (await _sut.ListUsersAsync(null, MetroManilaCity.QuezonCity, BloodType.ANegative)).Select(u => u.FullName));
        Assert.Equal(["Ben Reyes"], (await _sut.ListUsersAsync("Reyes", MetroManilaCity.QuezonCity, BloodType.OPositive)).Select(u => u.FullName));
        Assert.Empty(await _sut.ListUsersAsync("Ana", MetroManilaCity.QuezonCity, null));
        Assert.Equal(["b@gmail.com"], (await _sut.ListUsersAsync("b@gmail", null, null)).Select(u => u.Email));
    }

    [Fact]
    public async Task ListUsers_ShowsLatestVerificationAndLockState()
    {
        _db.AccountVerifications.AddRange(
            new AccountVerification { UserId = "a", Status = VerificationStatus.Rejected, SubmittedAt = Now.AddDays(-2) },
            new AccountVerification { UserId = "a", Status = VerificationStatus.Approved, SubmittedAt = Now.AddDays(-1) });
        _db.SaveChanges();
        await _sut.LockAsync("admin", "b");

        var rows = await _sut.ListUsersAsync(null, null, null);

        Assert.Equal(VerificationStatus.Approved, rows.Single(r => r.Id == "a").Verification);
        Assert.Null(rows.Single(r => r.Id == "c").Verification);
        Assert.True(rows.Single(r => r.Id == "b").IsLocked);
        Assert.False(rows.Single(r => r.Id == "a").IsLocked);
    }

    [Fact]
    public async Task Lock_AdminCannotLockSelfOrAnotherAdmin()
    {
        Assert.Equal(LockOutcome.NotAllowed, await _sut.LockAsync("admin", "admin"));
        _db.Users.Add(NewUser("admin2", "Admin Two", MetroManilaCity.Manila));
        _db.UserRoles.Add(new IdentityUserRole<string> { UserId = "admin2", RoleId = "role-admin" });
        _db.SaveChanges();
        Assert.Equal(LockOutcome.NotAllowed, await _sut.LockAsync("admin", "admin2"));
        Assert.Equal(LockOutcome.NotFound, await _sut.LockAsync("admin", "nobody"));
    }

    [Fact]
    public async Task Lock_ChangesSecurityStamp_SoExistingSessionsEnd()
    {
        var before = (await _db.Users.AsNoTracking().SingleAsync(u => u.Id == "a")).SecurityStamp;

        Assert.Equal(LockOutcome.Success, await _sut.LockAsync("admin", "a"));

        var after = (await _db.Users.AsNoTracking().SingleAsync(u => u.Id == "a")).SecurityStamp;
        Assert.NotEqual(before, after);
    }

    [Fact]
    public async Task LockAndUnlock_ToggleIdentityLockout_AndKeepUser()
    {
        Assert.Equal(LockOutcome.Success, await _sut.LockAsync("admin", "a"));
        _db.ChangeTracker.Clear();
        Assert.Equal(DateTimeOffset.MaxValue, (await _db.Users.FindAsync("a"))!.LockoutEnd);

        Assert.Equal(LockOutcome.Success, await _sut.UnlockAsync("a"));
        _db.ChangeTracker.Clear();
        Assert.Null((await _db.Users.FindAsync("a"))!.LockoutEnd);
        Assert.Equal(LockOutcome.NotFound, await _sut.UnlockAsync("nobody"));
    }
}
