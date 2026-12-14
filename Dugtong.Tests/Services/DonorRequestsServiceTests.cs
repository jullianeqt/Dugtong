using Dugtong.Data;
using Dugtong.Models;
using Dugtong.Models.Enums;
using Dugtong.Services;
using Dugtong.ViewModels;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Time.Testing;

namespace Dugtong.Tests.Services;

public sealed class DonorRequestsServiceTests : IDisposable
{
    private const double HospLat = 14.5547;
    private const double HospLng = 121.0244;

    private readonly SqliteConnection _connection = new("DataSource=:memory:");
    private readonly ApplicationDbContext _db;
    private readonly FakeTimeProvider _clock = new();
    private readonly DonorRequestsService _sut;
    private int _seq;

    public DonorRequestsServiceTests()
    {
        _clock.SetLocalTimeZone(TimeZoneInfo.CreateCustomTimeZone("PHT", TimeSpan.FromHours(8), "PHT", "PHT"));
        _clock.SetUtcNow(new DateTimeOffset(2026, 11, 25, 4, 0, 0, TimeSpan.Zero));
        _connection.Open();
        _db = new ApplicationDbContext(new DbContextOptionsBuilder<ApplicationDbContext>().UseSqlite(_connection).Options);
        _db.Database.EnsureCreated();

        var verification = new AccountVerificationService(_db, _clock);
        var cooldown = new DonationCooldownService(_db, _clock);
        var matching = new DonorMatchingService(_db, new BloodCompatibilityService(), cooldown, new DistanceService(), verification, _clock);
        _sut = new DonorRequestsService(matching, new DonorProfileService(_db, new DistanceService(), verification, _clock), verification, cooldown);
    }

    public void Dispose()
    {
        _db.Dispose();
        _connection.Dispose();
    }

    private DateTime Now => _clock.GetUtcNow().UtcDateTime;

    private ApplicationUser AddUser(bool verified = true)
    {
        var id = $"u{++_seq}";
        var user = new ApplicationUser
        {
            Id = id, UserName = id, NormalizedUserName = id.ToUpperInvariant(), Email = $"{id}@gmail.com",
            PhoneNumber = "09170000000", FullName = "Test Person", AddressLine = "Fake St", City = MetroManilaCity.Makati,
            Latitude = (decimal)HospLat, Longitude = (decimal)HospLng,
        };
        _db.Users.Add(user);
        _db.AccountVerifications.Add(new AccountVerification
        {
            UserId = id, Status = verified ? VerificationStatus.Approved : VerificationStatus.Pending, SubmittedAt = Now.AddDays(-30),
        });
        _db.SaveChanges();
        return user;
    }

    private DonorProfile AddDonor(ApplicationUser user, bool available = true, DateOnly? lastDonation = null)
    {
        var profile = new DonorProfile { UserId = user.Id, BloodType = BloodType.ONegative, IsAvailable = available };
        if (lastDonation is not null)
            profile.DonationHistories.Add(new DonationHistory { DonationDate = lastDonation.Value });
        _db.DonorProfiles.Add(profile);
        _db.SaveChanges();
        return profile;
    }

    private void AddRequest(ApplicationUser requester, double latOffset)
    {
        _db.BloodRequests.Add(new BloodRequest
        {
            RequesterId = requester.Id, PatientInitials = "AB", BloodType = BloodType.APositive, Hospital = "Fake Hospital",
            City = MetroManilaCity.Makati, Latitude = (decimal)(HospLat + latOffset), Longitude = (decimal)HospLng,
            UnitsNeeded = 1, Urgency = Urgency.Normal, Deadline = Now.AddDays(2), Status = RequestStatus.Open, CreatedAt = Now,
        });
        _db.SaveChanges();
    }

    [Test]
    public async Task Unverified_ReportsUnverified()
    {
        var u = AddUser(verified: false);
        AddDonor(u);
        var vm = await _sut.GetAsync(u.Id, null);
        Assert.That(vm.EmptyReason, Is.EqualTo(DonorRequestsEmptyReason.Unverified));
        Assert.That(vm.Requests, Is.Empty);
    }

    [Test]
    public async Task Unavailable_ReportsUnavailable()
    {
        var u = AddUser();
        AddDonor(u, available: false);
        var vm = await _sut.GetAsync(u.Id, null);
        Assert.That(vm.EmptyReason, Is.EqualTo(DonorRequestsEmptyReason.Unavailable));
    }

    [Test]
    public async Task InCooldown_ReportsNextEligibleDate()
    {
        var u = AddUser();
        AddDonor(u, lastDonation: new DateOnly(2026, 10, 1));
        var vm = await _sut.GetAsync(u.Id, null);
        Assert.That(vm.EmptyReason, Is.EqualTo(DonorRequestsEmptyReason.InCooldown));
        Assert.That(vm.NextEligibleDate, Is.EqualTo(new DateOnly(2027, 1, 1)));
    }

    [Test]
    public async Task NoRequests_ReportsNoMatches()
    {
        var u = AddUser();
        AddDonor(u);
        var vm = await _sut.GetAsync(u.Id, null);
        Assert.That(vm.EmptyReason, Is.EqualTo(DonorRequestsEmptyReason.NoMatches));
    }

    [Test]
    public async Task NoProfile_ReportsNoProfile()
    {
        var vm = await _sut.GetAsync("missing", null);
        Assert.That(vm.EmptyReason, Is.EqualTo(DonorRequestsEmptyReason.NoProfile));
    }

    [Test]
    public async Task Matches_AreNearestFirst_AndFilterApplies()
    {
        var donor = AddUser();
        AddDonor(donor);
        var requester = AddUser();
        AddRequest(requester, 0.15);  // ~16.7 km
        AddRequest(requester, 0.02);  // ~2.2 km
        AddRequest(requester, 0.30);  // ~33 km

        var all = await _sut.GetAsync(donor.Id, null);
        Assert.That(all.EmptyReason, Is.EqualTo(DonorRequestsEmptyReason.None));
        Assert.That(all.Requests.Count, Is.EqualTo(3));
        Assert.That(all.Requests[0].DistanceKm < all.Requests[1].DistanceKm, Is.True);
        Assert.That(all.Requests[1].DistanceKm < all.Requests[2].DistanceKm, Is.True);

        var within20 = await _sut.GetAsync(donor.Id, 20);
        Assert.That(within20.Requests.Count, Is.EqualTo(2));
        Assert.That(within20.MaxKm, Is.EqualTo(20));

        var within5 = await _sut.GetAsync(donor.Id, 5);
        Assert.That(within5.Requests, Has.Exactly(1).Items);
    }

    [Test]
    public async Task UnsupportedFilterValue_IsTreatedAsAny()
    {
        var donor = AddUser();
        AddDonor(donor);
        AddRequest(AddUser(), 0.30);
        var vm = await _sut.GetAsync(donor.Id, 1);
        Assert.That(vm.MaxKm, Is.Null);
        Assert.That(vm.Requests, Has.Exactly(1).Items);
    }
}
