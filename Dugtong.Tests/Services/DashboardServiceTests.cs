using Dugtong.Data;
using Dugtong.Models;
using Dugtong.Models.Enums;
using Dugtong.Services;
using Dugtong.ViewModels;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Time.Testing;

namespace Dugtong.Tests.Services;

public sealed class DashboardServiceTests : IDisposable
{
    private readonly SqliteConnection _connection = new("DataSource=:memory:");
    private readonly ApplicationDbContext _db;
    private readonly FakeTimeProvider _clock = new();
    private readonly DashboardService _sut;
    private int _seq;

    public DashboardServiceTests()
    {
        _clock.SetLocalTimeZone(TimeZoneInfo.CreateCustomTimeZone("PHT", TimeSpan.FromHours(8), "PHT", "PHT"));
        _clock.SetUtcNow(new DateTimeOffset(2026, 11, 25, 4, 0, 0, TimeSpan.Zero));
        _connection.Open();
        _db = new ApplicationDbContext(new DbContextOptionsBuilder<ApplicationDbContext>().UseSqlite(_connection).Options);
        _db.Database.EnsureCreated();

        var distance = new DistanceService();
        var verification = new AccountVerificationService(_db, _clock);
        var cooldown = new DonationCooldownService(_db, _clock);
        var matching = new DonorMatchingService(_db, new BloodCompatibilityService(), cooldown, distance, verification, _clock);
        var profiles = new DonorProfileService(_db, distance, verification, _clock);
        _sut = new DashboardService(
            _db, profiles, verification,
            new DonorRequestsService(matching, profiles, verification, cooldown),
            new DonationHistoryService(_db, cooldown, _clock),
            new BloodRequestService(_db, verification, distance, _clock),
            matching);
    }

    public void Dispose()
    {
        _db.Dispose();
        _connection.Dispose();
    }

    private DateTime Now => _clock.GetUtcNow().UtcDateTime;

    private (ApplicationUser User, DonorProfile Profile) AddUser(
        VerificationStatus status = VerificationStatus.Approved, BloodType type = BloodType.ONegative, string? remarks = null)
    {
        var id = $"u{++_seq}";
        var user = new ApplicationUser
        {
            Id = id, UserName = id, NormalizedUserName = id.ToUpperInvariant(), Email = $"{id}@gmail.com",
            PhoneNumber = "09170000000", FullName = $"Test Person{id}", AddressLine = "Fake St", City = MetroManilaCity.Makati,
            Latitude = 14.5547m, Longitude = 121.0244m, LocationUpdatedAt = Now,
        };
        _db.Users.Add(user);
        _db.AccountVerifications.Add(new AccountVerification
        {
            UserId = id, Status = status, SubmittedAt = Now.AddDays(-30), Remarks = remarks, DeclaredBloodType = type,
        });
        var profile = new DonorProfile { UserId = id, BloodType = type, IsAvailable = true };
        _db.DonorProfiles.Add(profile);
        _db.SaveChanges();
        return (user, profile);
    }

    private BloodRequest AddRequest(ApplicationUser requester, RequestStatus status = RequestStatus.Open,
        DateTime? deadline = null, int units = 2, string hospital = "Fake Hospital")
    {
        var r = new BloodRequest
        {
            RequesterId = requester.Id, PatientInitials = "AB", BloodType = BloodType.APositive, Hospital = hospital,
            City = MetroManilaCity.Makati, Latitude = 14.55m, Longitude = 121.02m, UnitsNeeded = units,
            Urgency = Urgency.Normal, Deadline = deadline ?? Now.AddDays(2), Status = status, CreatedAt = Now,
        };
        _db.BloodRequests.Add(r);
        _db.SaveChanges();
        return r;
    }

    private void AddResponse(DonorProfile donor, BloodRequest request, ResponseStatus status)
    {
        _db.DonationResponses.Add(new DonationResponse
        {
            DonorProfileId = donor.DonorProfileId, BloodRequestId = request.BloodRequestId,
            ResponseStatus = status, ResponseDate = Now,
        });
        _db.SaveChanges();
    }

    // ---------- Donor ----------

    [Test]
    public async Task Donor_NoProfile_ReturnsNull()
    {
        Assert.That(await _sut.BuildDonorAsync("nobody"), Is.Null);
    }

    [Test]
    public async Task Donor_Verified_ShowsNearestRequests_CappedAtFive()
    {
        var (requester, _) = AddUser(type: BloodType.APositive);
        var (donor, _) = AddUser();
        for (var i = 0; i < 7; i++) AddRequest(requester);

        var vm = (await _sut.BuildDonorAsync(donor.Id))!;

        Assert.That(vm.IsVerified, Is.True);
        Assert.That(vm.NearestRequests.Count, Is.EqualTo(5));
        Assert.That(vm.NearestRequestsEmptyReason, Is.EqualTo(DonorRequestsEmptyReason.None));
        Assert.That(vm.HasSharedLocation, Is.True);
    }

    [Test]
    public async Task Donor_Unverified_SeesStatusAndNoRequests()
    {
        var (requester, _) = AddUser(type: BloodType.APositive);
        AddRequest(requester);
        var (donor, _) = AddUser(VerificationStatus.Rejected, remarks: "ID unreadable");

        var vm = (await _sut.BuildDonorAsync(donor.Id))!;

        Assert.That(vm.IsVerified, Is.False);
        Assert.That(vm.VerificationStatus, Is.EqualTo(VerificationStatus.Rejected));
        Assert.That(vm.VerificationRemarks, Is.EqualTo("ID unreadable"));
        Assert.That(vm.NearestRequests, Is.Empty);
        Assert.That(vm.NearestRequestsEmptyReason, Is.EqualTo(DonorRequestsEmptyReason.Unverified));
    }

    [Test]
    public async Task Donor_Cooldown_ShowsNextEligibleDateAndHidesRequests()
    {
        var (requester, _) = AddUser(type: BloodType.APositive);
        AddRequest(requester);
        var (donor, profile) = AddUser();
        _db.DonationHistories.Add(new DonationHistory
        {
            DonorProfileId = profile.DonorProfileId, DonationDate = new DateOnly(2026, 10, 20),
            Hospital = "Fake Hospital", DonationType = "Whole blood", CreatedAt = Now,
        });
        _db.SaveChanges();

        var vm = (await _sut.BuildDonorAsync(donor.Id))!;

        Assert.That(vm.InCooldown, Is.True);
        Assert.That(vm.LastDonationDate, Is.EqualTo(new DateOnly(2026, 10, 20)));
        Assert.That(vm.NextEligibleDate, Is.EqualTo(new DateOnly(2027, 1, 20)));
        Assert.That(vm.NearestRequests, Is.Empty);
        Assert.That(vm.NearestRequestsEmptyReason, Is.EqualTo(DonorRequestsEmptyReason.InCooldown));
        Assert.That(vm.History, Has.Exactly(1).Items);
    }

    [Test]
    public async Task Donor_ActiveResponses_OnlyPendingOrAcceptedOnOpenRequests()
    {
        var (requester, _) = AddUser(type: BloodType.APositive);
        var (donor, profile) = AddUser();
        var (_, other) = AddUser();
        AddResponse(profile, AddRequest(requester, hospital: "Accepted H"), ResponseStatus.Accepted);
        AddResponse(profile, AddRequest(requester, hospital: "Pending H"), ResponseStatus.Pending);
        AddResponse(profile, AddRequest(requester, hospital: "Declined H"), ResponseStatus.Declined);
        AddResponse(profile, AddRequest(requester, hospital: "Expired H", deadline: Now.AddDays(-1)), ResponseStatus.Accepted);
        AddResponse(profile, AddRequest(requester, RequestStatus.Removed, hospital: "Removed H"), ResponseStatus.Accepted);
        AddResponse(other, AddRequest(requester, hospital: "Not mine"), ResponseStatus.Accepted);

        var vm = (await _sut.BuildDonorAsync(donor.Id))!;

        Assert.That(vm.ActiveResponses.Select(r => r.Hospital).Order(), Is.EqualTo(["Accepted H", "Pending H"]));
    }

    // ---------- Requester ----------

    [Test]
    public async Task Requester_SplitsActiveAndClosed_AndExpiresOnRead()
    {
        var (requester, _) = AddUser();
        AddRequest(requester, hospital: "Live");
        AddRequest(requester, hospital: "Late", deadline: Now.AddHours(-1));
        AddRequest(requester, RequestStatus.Fulfilled, hospital: "Done");

        var vm = await _sut.BuildRequesterAsync(requester.Id);

        Assert.That(vm.IsVerified, Is.True);
        Assert.That(vm.Active.Select(r => r.Hospital), Is.EqualTo(["Live"]));
        Assert.That(vm.Closed.Select(r => r.Hospital).Order(), Is.EqualTo(["Done", "Late"]));
        Assert.That(vm.Closed.Single(r => r.Hospital == "Late").Status, Is.EqualTo(RequestStatus.Expired));
    }

    [Test]
    public async Task Requester_ShowsAcceptedCount_UnitsAndNearestDonor_WithoutContact()
    {
        var (requester, _) = AddUser();
        var (_, accepted) = AddUser();
        var (_, completed) = AddUser();
        var (_, declined) = AddUser();
        AddUser(); // no response: the only donor still listed as nearby
        var request = AddRequest(requester, units: 3);
        AddResponse(accepted, request, ResponseStatus.Accepted);
        AddResponse(completed, request, ResponseStatus.Completed);
        AddResponse(declined, request, ResponseStatus.Declined);

        var vm = await _sut.BuildRequesterAsync(requester.Id);

        var item = AssertEx.Single(vm.Active);
        Assert.That(item.AcceptedCount, Is.EqualTo(1));
        Assert.That(item.CompletedUnits, Is.EqualTo(1));
        Assert.That(item.UnitsNeeded, Is.EqualTo(3));
        Assert.That(item.NearestDonorKm, Is.Not.Null);
        Assert.That(item.NearestDonorKm!.Value * 2 % 1, Is.EqualTo(0)); // rounded to 0.5 km
        // The row type has no phone, e-mail or coordinate members.
        Assert.That(typeof(RequesterRequestItem).GetProperties().Any(p => p.Name.Contains("Phone") || p.Name.Contains("Email") || p.Name.Contains("Latitude")), Is.False);
    }

    [Test]
    public async Task Requester_Unverified_IsFlagged_AndOtherUsersRequestsAreNotShown()
    {
        var (verified, _) = AddUser();
        AddRequest(verified, hospital: "Someone else");
        var (me, _) = AddUser(VerificationStatus.Pending);

        var vm = await _sut.BuildRequesterAsync(me.Id);

        Assert.That(vm.IsVerified, Is.False);
        Assert.That(vm.VerificationStatus, Is.EqualTo(VerificationStatus.Pending));
        Assert.That(vm.Active, Is.Empty);
        Assert.That(vm.Closed, Is.Empty);
    }

    [Test]
    public async Task Requester_ReceivedDonations_ListsCompletedForOwnRequests()
    {
        var (requester, _) = AddUser();
        var (_, donor) = AddUser();
        var request = AddRequest(requester);
        _db.DonationHistories.Add(new DonationHistory
        {
            DonorProfileId = donor.DonorProfileId, BloodRequestId = request.BloodRequestId,
            DonationDate = new DateOnly(2026, 11, 1), Hospital = "Fake Hospital", DonationType = "Whole blood", CreatedAt = Now,
        });
        _db.SaveChanges();

        var vm = await _sut.BuildRequesterAsync(requester.Id);

        Assert.That(vm.ReceivedDonations, Has.Exactly(1).Items);
    }
}
