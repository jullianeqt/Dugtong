using Dugtong.Data;
using Dugtong.Models;
using Dugtong.Models.Enums;
using Dugtong.Services;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Time.Testing;

namespace Dugtong.Tests.Services;

public sealed class PublicStatsServiceTests : IDisposable
{
    private readonly SqliteConnection _connection = new("DataSource=:memory:");
    private readonly ApplicationDbContext _db;
    private readonly FakeTimeProvider _clock = new();
    private readonly PublicStatsService _sut;
    private static readonly DateTime Now = new(2026, 11, 25, 12, 0, 0, DateTimeKind.Utc);
    private int _seq;

    public PublicStatsServiceTests()
    {
        _connection.Open();
        _db = new ApplicationDbContext(new DbContextOptionsBuilder<ApplicationDbContext>().UseSqlite(_connection).Options);
        _db.Database.EnsureCreated();
        _clock.SetUtcNow(new DateTimeOffset(Now, TimeSpan.Zero));
        _sut = new PublicStatsService(_db, new AccountVerificationService(_db, _clock), _clock);
    }

    public void Dispose()
    {
        _db.Dispose();
        _connection.Dispose();
    }

    private ApplicationUser AddUser(params VerificationStatus[] history)
    {
        var id = $"u{++_seq}";
        var user = new ApplicationUser
        {
            Id = id, UserName = id, NormalizedUserName = id.ToUpperInvariant(), Email = $"{id}@gmail.com",
            FullName = "Fake Person", AddressLine = "Fake St", City = MetroManilaCity.Manila,
            DonorProfile = new DonorProfile { BloodType = BloodType.OPositive, IsAvailable = true, CreatedAt = Now, UpdatedAt = Now },
        };
        _db.Users.Add(user);
        for (var i = 0; i < history.Length; i++)
            _db.AccountVerifications.Add(new AccountVerification
            {
                UserId = id, Status = history[i], DeclaredBloodType = BloodType.OPositive, SubmittedAt = Now.AddDays(-10 + i),
            });
        _db.SaveChanges();
        return user;
    }

    private BloodRequest AddRequest(string requesterId, RequestStatus status, DateTime deadline)
    {
        var r = new BloodRequest
        {
            RequesterId = requesterId, PatientInitials = "XY", BloodType = BloodType.APositive, Hospital = "Fake Hospital",
            City = MetroManilaCity.Manila, UnitsNeeded = 1, Deadline = deadline, Status = status, CreatedAt = Now,
        };
        _db.BloodRequests.Add(r);
        _db.SaveChanges();
        return r;
    }

    [Test]
    public async Task EmptyDatabase_ReturnsZeros()
    {
        var stats = await _sut.GetAsync();

        Assert.That(stats, Is.EqualTo(new PublicStats(0, 0, 0, 0)));
        Assert.That(stats.IsEmpty, Is.True);
    }

    [Test]
    public async Task VerifiedDonors_CountsOnlyAccountsWhoseLatestVerificationIsApproved()
    {
        AddUser(VerificationStatus.Approved);
        AddUser(VerificationStatus.Rejected, VerificationStatus.Approved);   // approved on the second try
        AddUser(VerificationStatus.Pending);
        AddUser(VerificationStatus.Approved, VerificationStatus.Pending);    // re-verification pending
        AddUser(VerificationStatus.Rejected);
        AddUser();                                                           // no verification (e.g. an admin)

        var stats = await _sut.GetAsync();

        Assert.That(stats.VerifiedDonors, Is.EqualTo(2));
        Assert.That(stats.IsEmpty, Is.False);
    }

    [Test]
    public async Task OpenRequests_UsesEffectiveStatus_AndDoesNotSaveExpiry()
    {
        var requester = AddUser(VerificationStatus.Approved);
        AddRequest(requester.Id, RequestStatus.Open, Now.AddDays(1));
        AddRequest(requester.Id, RequestStatus.Matched, Now.AddHours(1));
        var pastOpen = AddRequest(requester.Id, RequestStatus.Open, Now.AddMinutes(-1));
        AddRequest(requester.Id, RequestStatus.Matched, Now);                // deadline == now counts as expired
        AddRequest(requester.Id, RequestStatus.Expired, Now.AddDays(1));
        AddRequest(requester.Id, RequestStatus.Removed, Now.AddDays(1));
        AddRequest(requester.Id, RequestStatus.Fulfilled, Now.AddDays(1));
        AddRequest(requester.Id, RequestStatus.Fulfilled, Now.AddDays(-5));

        var stats = await _sut.GetAsync();

        Assert.That(stats.OpenRequests, Is.EqualTo(2));
        Assert.That(stats.FulfilledRequests, Is.EqualTo(2));
        _db.ChangeTracker.Clear();
        Assert.That((await _db.BloodRequests.SingleAsync(r => r.BloodRequestId == pastOpen.BloodRequestId)).Status, Is.EqualTo(RequestStatus.Open));
    }

    [Test]
    public async Task CompletedDonations_CountsDonationHistoryRows()
    {
        var donor = AddUser(VerificationStatus.Approved);
        var requester = AddUser(VerificationStatus.Approved);
        var request = AddRequest(requester.Id, RequestStatus.Fulfilled, Now.AddDays(-1));
        _db.DonationHistories.AddRange(
            new DonationHistory { DonorProfileId = donor.DonorProfile!.DonorProfileId, BloodRequestId = request.BloodRequestId, DonationDate = new DateOnly(2026, 11, 20), Hospital = "Fake Hospital", CreatedAt = Now },
            new DonationHistory { DonorProfileId = donor.DonorProfile!.DonorProfileId, DonationDate = new DateOnly(2026, 6, 1), Hospital = "Fake Hospital", CreatedAt = Now });
        _db.SaveChanges();

        Assert.That((await _sut.GetAsync()).CompletedDonations, Is.EqualTo(2));
    }
}
