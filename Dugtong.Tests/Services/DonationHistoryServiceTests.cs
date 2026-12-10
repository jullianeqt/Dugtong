using Dugtong.Data;
using Dugtong.Models;
using Dugtong.Models.Enums;
using Dugtong.Services;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Time.Testing;

namespace Dugtong.Tests.Services;

public sealed class DonationHistoryServiceTests : IDisposable
{
    private static readonly TimeZoneInfo Manila =
        TimeZoneInfo.CreateCustomTimeZone("PHT", TimeSpan.FromHours(8), "PHT", "PHT");

    private readonly SqliteConnection _connection = new("DataSource=:memory:");
    private readonly ApplicationDbContext _db;
    private readonly FakeTimeProvider _clock = new();
    private readonly DonationHistoryService _sut;
    private readonly DonationResponseService _responses;
    private int _seq;

    public DonationHistoryServiceTests()
    {
        _clock.SetLocalTimeZone(Manila);
        _clock.SetUtcNow(new DateTimeOffset(2026, 11, 25, 4, 0, 0, TimeSpan.Zero));
        _connection.Open();
        _db = new ApplicationDbContext(new DbContextOptionsBuilder<ApplicationDbContext>().UseSqlite(_connection).Options);
        _db.Database.EnsureCreated();

        var verification = new AccountVerificationService(_db, _clock);
        var cooldown = new DonationCooldownService(_db, _clock);
        _sut = new DonationHistoryService(_db, cooldown, _clock);
        _responses = new DonationResponseService(_db, new BloodCompatibilityService(), cooldown, verification,
            new BloodRequestService(_db, verification, new DistanceService(), _clock), _clock);
    }

    public void Dispose()
    {
        _db.Dispose();
        _connection.Dispose();
    }

    private DateTime LocalNow => _clock.GetUtcNow().UtcDateTime;   // UTC, like every stored timestamp

    private (ApplicationUser User, DonorProfile? Profile) AddUser(string name, BloodType? donorType = null,
        decimal? lat = null, decimal? lng = null, string phone = "09170000000")
    {
        var id = $"u{++_seq}";
        var user = new ApplicationUser
        {
            Id = id, UserName = id, NormalizedUserName = id.ToUpperInvariant(), Email = $"{id}@gmail.com",
            PhoneNumber = phone, FullName = name, AddressLine = "Fake St", City = MetroManilaCity.Makati,
            Latitude = lat, Longitude = lng, LocationUpdatedAt = lat is null ? null : LocalNow,
        };
        _db.Users.Add(user);
        _db.AccountVerifications.Add(new AccountVerification
        {
            UserId = id, Status = VerificationStatus.Approved, SubmittedAt = LocalNow.AddDays(-30),
        });
        DonorProfile? profile = null;
        if (donorType is not null)
        {
            profile = new DonorProfile { UserId = id, BloodType = donorType.Value };
            _db.DonorProfiles.Add(profile);
        }
        _db.SaveChanges();
        return (user, profile);
    }

    private BloodRequest AddRequest(ApplicationUser requester, string hospital = "Fake Hospital", BloodType type = BloodType.APositive)
    {
        var request = new BloodRequest
        {
            RequesterId = requester.Id, PatientInitials = "AB", BloodType = type, Hospital = hospital,
            City = MetroManilaCity.Makati, Latitude = 14.55m, Longitude = 121.02m, UnitsNeeded = 2,
            Urgency = Urgency.Normal, Deadline = LocalNow.AddDays(2), Status = RequestStatus.Open, CreatedAt = LocalNow,
        };
        _db.BloodRequests.Add(request);
        _db.SaveChanges();
        return request;
    }

    private void AddHistory(DonorProfile donor, BloodRequest? request, DateOnly date, string hospital = "Fake Hospital") =>
        _db.DonationHistories.Add(new DonationHistory
        {
            DonorProfileId = donor.DonorProfileId, BloodRequestId = request?.BloodRequestId,
            DonationDate = date, Hospital = hospital, CreatedAt = LocalNow,
        });

    // ---------- #54 history pages ----------

    [Fact]
    public async Task Mine_ShowsOnlyOwnDonations_NewestFirst()
    {
        var (requester, _) = AddUser("Req Uester");
        var (me, myProfile) = AddUser("Me Donor", BloodType.ONegative);
        var (_, otherProfile) = AddUser("Other Donor", BloodType.ONegative);
        var request = AddRequest(requester);
        AddHistory(myProfile!, request, new DateOnly(2026, 3, 1), "Old Hospital");
        AddHistory(myProfile!, request, new DateOnly(2026, 7, 1), "New Hospital");
        AddHistory(otherProfile!, request, new DateOnly(2026, 5, 1), "Not Mine");
        _db.SaveChanges();

        var vm = await _sut.GetMineAsync(me.Id);

        Assert.Equal(["New Hospital", "Old Hospital"], vm.Items.Select(i => i.Hospital));
        Assert.Equal("A+", vm.Items[0].RequestBloodType);
        Assert.Equal(RequestStatus.Open, vm.Items[0].RequestStatus);
    }

    [Fact]
    public async Task Mine_CooldownSummaryMatchesCooldownService()
    {
        var (me, profile) = AddUser("Me Donor", BloodType.ONegative);
        AddHistory(profile!, null, new DateOnly(2026, 10, 20));
        AddHistory(profile!, null, new DateOnly(2026, 6, 1));
        _db.SaveChanges();
        var cooldown = new DonationCooldownService(_db, _clock);

        var vm = await _sut.GetMineAsync(me.Id);

        Assert.Equal(new DateOnly(2026, 10, 20), vm.LastDonationDate);
        Assert.Equal(await cooldown.GetNextEligibleDateAsync(profile!.DonorProfileId), vm.NextEligibleDate);
        Assert.Equal(new DateOnly(2027, 1, 20), vm.NextEligibleDate);
        Assert.True(vm.InCooldown);
    }

    [Fact]
    public async Task Mine_DerivesMilestonesAndCooldownProgress()
    {
        var (me, profile) = AddUser("Me Donor", BloodType.ONegative);
        AddHistory(profile!, null, new DateOnly(2025, 2, 1));
        AddHistory(profile!, null, new DateOnly(2025, 8, 1));
        AddHistory(profile!, null, new DateOnly(2026, 10, 25));   // today is Nov 25, 2026 in Manila
        _db.SaveChanges();

        var vm = await _sut.GetMineAsync(me.Id);

        Assert.Equal(3, vm.TotalDonations);
        Assert.Equal(new DateOnly(2025, 2, 1), vm.Milestones.Single(m => m.Count == 1).ReachedOn);
        Assert.Equal(new DateOnly(2026, 10, 25), vm.Milestones.Single(m => m.Count == 3).ReachedOn);
        Assert.False(vm.Milestones.Single(m => m.Count == 5).Reached);
        Assert.Equal(5, vm.NextMilestone);
        Assert.Equal(new DateOnly(2027, 1, 25), vm.NextEligibleDate);
        Assert.Equal(61, vm.DaysUntilEligible);                    // Nov 25 -> Jan 25
        Assert.Equal(33, vm.CooldownPercent);                      // 31 of 92 days
        Assert.Contains("DTSTART;VALUE=DATE:20270125", vm.EligibilityCalendar);
    }

    [Fact]
    public async Task Mine_NotInCooldown_HasNoCalendarAndFullProgress()
    {
        var (me, profile) = AddUser("Me Donor", BloodType.ONegative);
        AddHistory(profile!, null, new DateOnly(2026, 1, 1));
        _db.SaveChanges();

        var vm = await _sut.GetMineAsync(me.Id);

        Assert.False(vm.InCooldown);
        Assert.Equal(100, vm.CooldownPercent);
        Assert.Equal(0, vm.DaysUntilEligible);
        Assert.Null(vm.EligibilityCalendar);
    }

    [Fact]
    public async Task Mine_NoDonations_IsEmptyAndNotInCooldown()
    {
        var (me, _) = AddUser("Me Donor", BloodType.ONegative);

        var vm = await _sut.GetMineAsync(me.Id);

        Assert.Empty(vm.Items);
        Assert.Null(vm.LastDonationDate);
        Assert.Null(vm.NextEligibleDate);
        Assert.False(vm.InCooldown);
    }

    [Fact]
    public async Task Received_ShowsOnlyDonationsForMyRequests()
    {
        var (me, _) = AddUser("Req Uester");
        var (other, _) = AddUser("Someone Else");
        var (_, donor) = AddUser("Dona Tor", BloodType.ONegative);
        var mine = AddRequest(me, "My Hospital");
        var theirs = AddRequest(other, "Their Hospital");
        AddHistory(donor!, mine, new DateOnly(2026, 11, 1), "My Hospital");
        AddHistory(donor!, theirs, new DateOnly(2026, 11, 2), "Their Hospital");
        AddHistory(donor!, null, new DateOnly(2026, 11, 3), "No Request");
        _db.SaveChanges();

        var vm = await _sut.GetReceivedAsync(me.Id);

        var item = Assert.Single(vm.Items);
        Assert.Equal("Dona Tor", item.DonorFullName);
        Assert.Equal("O−", item.DonorBloodType);
        Assert.Equal("My Hospital", item.Hospital);
    }

    [Fact]
    public async Task Received_EmptyState()
    {
        var (me, _) = AddUser("Req Uester");

        Assert.Empty((await _sut.GetReceivedAsync(me.Id)).Items);
    }

    // ---------- #40 accepted donors ----------

    [Fact]
    public async Task AcceptedDonors_OwnerSeesPhoneAndLocation_AfterAccept()
    {
        var (requester, _) = AddUser("Req Uester");
        var (donorUser, _) = AddUser("Dona Tor", BloodType.ONegative, 14.56m, 121.03m, "09171234567");
        var request = AddRequest(requester);
        await _responses.AcceptAsync(donorUser.Id, request.BloodRequestId);

        var donors = await _responses.GetAcceptedDonorsAsync(request.BloodRequestId, requester.Id, false);

        var d = Assert.Single(donors);
        Assert.Equal("Dona Tor", d.FullName);
        Assert.Equal("09171234567", d.PhoneNumber);
        Assert.Equal(14.56m, d.Latitude);
        Assert.True(d.HasSharedLocation);
        Assert.Equal(ResponseStatus.Accepted, d.Status);
    }

    [Fact]
    public async Task AcceptedDonors_AbsentBeforeAccept_DeclinedAndCancelled()
    {
        var (requester, _) = AddUser("Req Uester");
        var (declinedUser, _) = AddUser("Dec Liner", BloodType.ONegative, phone: "09175550001");
        var (cancelledUser, _) = AddUser("Can Celler", BloodType.ONegative, phone: "09175550002");
        var (_, _) = AddUser("Never Responded", BloodType.ONegative, phone: "09175550003");
        var request = AddRequest(requester);

        Assert.Empty(await _responses.GetAcceptedDonorsAsync(request.BloodRequestId, requester.Id, false));

        await _responses.DeclineAsync(declinedUser.Id, request.BloodRequestId);
        var accepted = await _responses.AcceptAsync(cancelledUser.Id, request.BloodRequestId);
        await _responses.CancelAsync(cancelledUser.Id, accepted.ResponseId!.Value);

        Assert.Empty(await _responses.GetAcceptedDonorsAsync(request.BloodRequestId, requester.Id, false));
    }

    [Fact]
    public async Task AcceptedDonors_CompletedStillIncluded()
    {
        var (requester, _) = AddUser("Req Uester");
        var (donorUser, _) = AddUser("Dona Tor", BloodType.ONegative);
        var request = AddRequest(requester);
        var accepted = await _responses.AcceptAsync(donorUser.Id, request.BloodRequestId);
        await _responses.CompleteAsync(requester.Id, false, accepted.ResponseId!.Value, new DateOnly(2026, 11, 25));

        var d = Assert.Single(await _responses.GetAcceptedDonorsAsync(request.BloodRequestId, requester.Id, false));
        Assert.Equal(ResponseStatus.Completed, d.Status);
    }

    [Fact]
    public async Task AcceptedDonors_NoSharedLocation_HasNoCoordinates()
    {
        var (requester, _) = AddUser("Req Uester");
        var (donorUser, _) = AddUser("Dona Tor", BloodType.ONegative);
        var request = AddRequest(requester);
        await _responses.AcceptAsync(donorUser.Id, request.BloodRequestId);

        var d = Assert.Single(await _responses.GetAcceptedDonorsAsync(request.BloodRequestId, requester.Id, false));
        Assert.False(d.HasSharedLocation);
        Assert.Equal("Makati", d.City);
    }

    [Fact]
    public async Task AcceptedDonors_OtherUserAndDonor_AreRefused_AdminAllowed()
    {
        var (requester, _) = AddUser("Req Uester");
        var (donorUser, _) = AddUser("Dona Tor", BloodType.ONegative);
        var (stranger, _) = AddUser("Stranger Danger");
        var request = AddRequest(requester);
        await _responses.AcceptAsync(donorUser.Id, request.BloodRequestId);

        await Assert.ThrowsAsync<UnauthorizedAccessException>(() =>
            _responses.GetAcceptedDonorsAsync(request.BloodRequestId, stranger.Id, false));
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() =>
            _responses.GetAcceptedDonorsAsync(request.BloodRequestId, donorUser.Id, false));
        Assert.Single(await _responses.GetAcceptedDonorsAsync(request.BloodRequestId, stranger.Id, true));
    }

    [Fact]
    public async Task AcceptedDonors_MissingRequest_Throws()
    {
        var (requester, _) = AddUser("Req Uester");

        await Assert.ThrowsAsync<KeyNotFoundException>(() => _responses.GetAcceptedDonorsAsync(999, requester.Id, false));
    }
}
