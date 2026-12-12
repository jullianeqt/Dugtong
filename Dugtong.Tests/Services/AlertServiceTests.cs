using Dugtong.Data;
using Dugtong.Models;
using Dugtong.Models.Enums;
using Dugtong.Services;
using Dugtong.Tests.Infrastructure;
using Dugtong.ViewModels;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Time.Testing;

namespace Dugtong.Tests.Services;

public sealed class AlertServiceTests : IDisposable
{
    private const string FakePhone = "09171234567";
    private const decimal HospLat = 14.5547m, HospLng = 121.0244m;

    private readonly SqliteConnection _connection = TestDbFactory.OpenConnection();
    private readonly ApplicationDbContext _db;
    private readonly FakeTimeProvider _clock = new();
    private readonly AlertService _sut;
    private int _seq;

    public AlertServiceTests()
    {
        _clock.SetUtcNow(new DateTimeOffset(2026, 11, 25, 4, 0, 0, TimeSpan.Zero));
        _db = TestDbFactory.CreateContext(_connection);
        var distance = new DistanceService();
        var verification = new AccountVerificationService(_db, _clock);
        var cooldown = new DonationCooldownService(_db, _clock);
        var profiles = new DonorProfileService(_db, distance, verification, _clock);
        var matching = new DonorMatchingService(_db, new BloodCompatibilityService(), cooldown, distance, verification, _clock);
        var donorRequests = new DonorRequestsService(matching, profiles, verification, cooldown);
        _sut = new AlertService(_db, verification, profiles, cooldown, donorRequests, _clock);
    }

    public void Dispose()
    {
        _db.Dispose();
        _connection.Dispose();
    }

    private DateTime Now => _clock.GetUtcNow().UtcDateTime;

    private (ApplicationUser User, DonorProfile Profile) AddUser(VerificationStatus? status = VerificationStatus.Approved, string? remarks = null)
    {
        var id = $"u{++_seq}";
        var user = new ApplicationUser
        {
            Id = id, UserName = id, NormalizedUserName = id.ToUpperInvariant(), Email = $"{id}@gmail.com",
            PhoneNumber = FakePhone, FullName = "Test Person", AddressLine = "Fake St", City = MetroManilaCity.Makati,
            Latitude = HospLat, Longitude = HospLng,
        };
        var profile = new DonorProfile { UserId = id, BloodType = BloodType.ONegative, IsAvailable = true };
        _db.Users.Add(user);
        _db.DonorProfiles.Add(profile);
        if (status is { } s)
            _db.AccountVerifications.Add(new AccountVerification
            {
                UserId = id, Status = s, SubmittedAt = Now.AddDays(-30), Remarks = remarks,
                DateVerified = s == VerificationStatus.Pending ? null : Now.AddDays(-29),
            });
        _db.SaveChanges();
        return (user, profile);
    }

    private BloodRequest AddRequest(ApplicationUser requester, RequestStatus status = RequestStatus.Open, int units = 2,
        DateTime? deadline = null, BloodType type = BloodType.APositive)
    {
        var r = new BloodRequest
        {
            RequesterId = requester.Id, PatientInitials = "AB", BloodType = type, Hospital = "Fake Hospital",
            City = MetroManilaCity.Makati, Latitude = HospLat, Longitude = HospLng, UnitsNeeded = units,
            Urgency = Urgency.Normal, Deadline = deadline ?? Now.AddDays(2), Status = status, CreatedAt = Now.AddDays(-1),
        };
        _db.BloodRequests.Add(r);
        _db.SaveChanges();
        return r;
    }

    private void AddResponse(DonorProfile donor, BloodRequest request, ResponseStatus status)
    {
        _db.DonationResponses.Add(new DonationResponse
        {
            DonorProfileId = donor.DonorProfileId, BloodRequestId = request.BloodRequestId, ResponseStatus = status, ResponseDate = Now.AddHours(-2),
        });
        _db.SaveChanges();
    }

    private void AddDonation(DonorProfile donor, BloodRequest? request, DateOnly date)
    {
        _db.DonationHistories.Add(new DonationHistory
        {
            DonorProfileId = donor.DonorProfileId, BloodRequestId = request?.BloodRequestId, DonationDate = date,
            Hospital = "Fake Hospital", CreatedAt = Now.AddHours(-1),
        });
        _db.SaveChanges();
    }

    [Theory]
    [InlineData(VerificationStatus.Pending, "under review", false)]
    [InlineData(VerificationStatus.Approved, "is verified", false)]
    [InlineData(VerificationStatus.Rejected, "needs changes", true)]
    public async Task Verification_ProducesAccountAlert(VerificationStatus status, string titlePart, bool attention)
    {
        var (u, _) = AddUser(status, remarks: status == VerificationStatus.Rejected ? "Blurry ID" : null);

        var vm = await _sut.GetAsync(u.Id, AlertCategory.Account);

        var item = Assert.Single(vm.Items);
        Assert.Contains(titlePart, item.Title);
        Assert.Equal(attention, item.NeedsAttention);
        Assert.Equal("Verification", item.LinkController);
        if (status == VerificationStatus.Rejected) Assert.Contains("Blurry ID", item.Detail);
    }

    [Fact]
    public async Task Requester_SeesAcceptedDonor_AsNeedsAttention()
    {
        var (requester, _) = AddUser();
        var (_, donor) = AddUser();
        var request = AddRequest(requester, RequestStatus.Matched);
        AddResponse(donor, request, ResponseStatus.Accepted);

        var vm = await _sut.GetAsync(requester.Id, AlertCategory.Requester);

        var item = Assert.Single(vm.Items, i => i.Title == "A donor accepted your request");
        Assert.True(item.NeedsAttention);
        Assert.Equal(request.BloodRequestId, item.LinkId);
        Assert.Equal(1, await _sut.CountNeedsAttentionAsync(requester.Id));
    }

    [Fact]
    public async Task Requester_SeesCompletedDonation_AndDonorSeesRecordedDonation()
    {
        var (requester, _) = AddUser();
        var (donorUser, donor) = AddUser();
        var request = AddRequest(requester, RequestStatus.Matched, units: 2);
        AddResponse(donor, request, ResponseStatus.Completed);
        AddDonation(donor, request, new DateOnly(2026, 11, 25));

        var req = await _sut.GetAsync(requester.Id, AlertCategory.Requester);
        var don = await _sut.GetAsync(donorUser.Id, AlertCategory.Donor);

        Assert.Contains(req.Items, i => i.Title == "A donation was completed");
        var progress = Assert.Single(req.Items, i => i.Title == "Donations in progress");
        Assert.Contains("1 of 2 units completed", progress.Detail);
        Assert.False(progress.NeedsAttention);
        Assert.Contains(don.Items, i => i.Title == "Your donation was recorded");
    }

    [Fact]
    public async Task AllUnitsDone_PromptsToMarkFulfilled()
    {
        var (requester, _) = AddUser();
        var (_, donor) = AddUser();
        var request = AddRequest(requester, RequestStatus.Matched, units: 1);
        AddDonation(donor, request, new DateOnly(2026, 11, 25));

        var vm = await _sut.GetAsync(requester.Id, AlertCategory.Requester);

        var item = Assert.Single(vm.Items, i => i.Title == "Ready to mark fulfilled");
        Assert.True(item.NeedsAttention);
    }

    [Theory]
    [InlineData(RequestStatus.Expired)]
    [InlineData(RequestStatus.Open)]     // deadline passed but status not yet updated (effective expiry)
    [InlineData(RequestStatus.Matched)]
    public async Task PastDeadlineRequest_ShowsExpired(RequestStatus stored)
    {
        var (requester, _) = AddUser();
        AddRequest(requester, stored, deadline: Now.AddHours(-3));

        var vm = await _sut.GetAsync(requester.Id, AlertCategory.Requester);

        Assert.Single(vm.Items, i => i.Title == "A request expired");
    }

    [Fact]
    public async Task AdminRemoval_ShowsReason_ButNotAdminIdentity()
    {
        var (requester, _) = AddUser();
        var (admin, _) = AddUser();
        admin.FullName = "Secret Admin Name";
        var request = AddRequest(requester, RequestStatus.Removed);
        request.RemovalReason = "Duplicate request";
        request.RemovedById = admin.Id;
        request.RemovedAt = Now.AddHours(-1);
        _db.SaveChanges();

        var vm = await _sut.GetAsync(requester.Id, null);

        var item = Assert.Single(vm.Items, i => i.Title.Contains("removed"));
        Assert.Contains("Duplicate request", item.Detail);
        Assert.DoesNotContain("Secret Admin Name", item.Detail + item.Title);
    }

    [Fact]
    public async Task RequesterCancelledRequest_ProducesNoAlert()
    {
        var (requester, _) = AddUser();
        AddRequest(requester, RequestStatus.Removed);   // no RemovalReason: cancelled by the requester

        var vm = await _sut.GetAsync(requester.Id, AlertCategory.Requester);

        Assert.Empty(vm.Items);
    }

    [Fact]
    public async Task Donor_CooldownInProgress_ShowsNextEligibleDate()
    {
        var (u, donor) = AddUser();
        AddDonation(donor, null, new DateOnly(2026, 11, 20));

        var vm = await _sut.GetAsync(u.Id, AlertCategory.Donor);

        var item = Assert.Single(vm.Items, i => i.Title == "Resting after your donation");
        Assert.Contains("February 20, 2027", item.Detail);
    }

    [Fact]
    public async Task Donor_CooldownEnded_ShowsCanDonateAgain()
    {
        var (u, donor) = AddUser();
        AddDonation(donor, null, new DateOnly(2026, 8, 1));

        var vm = await _sut.GetAsync(u.Id, AlertCategory.Donor);

        Assert.Single(vm.Items, i => i.Title == "You can donate again");
    }

    [Fact]
    public async Task Donor_SeesNewCompatibleRequests_ButNotOwnOrAlreadyRespondedOrIncompatible()
    {
        var (donorUser, donor) = AddUser();                                  // O-
        var (requester, _) = AddUser();
        AddRequest(requester);                                               // compatible, new
        var responded = AddRequest(requester);                               // compatible, already accepted
        AddResponse(donor, responded, ResponseStatus.Accepted);
        AddRequest(donorUser);                                               // own request
        AddRequest(requester, deadline: Now.AddHours(-1));                   // expired

        var vm = await _sut.GetAsync(donorUser.Id, AlertCategory.Donor);

        var item = Assert.Single(vm.Items, i => i.Title.Contains("new request"));
        Assert.StartsWith("1 new request", item.Title);
        Assert.True(item.NeedsAttention);
        Assert.Equal("Requests", item.LinkAction);
    }

    [Fact]
    public async Task OwnRequest_NeverCountsAsNewRequestForItsOwner()
    {
        var (u, _) = AddUser();
        AddRequest(u);

        var vm = await _sut.GetAsync(u.Id, AlertCategory.Donor);

        Assert.DoesNotContain(vm.Items, i => i.Title.Contains("new request"));
    }

    [Fact]
    public async Task UnavailableOrCooldownDonor_GetsNoNewRequestAlert()
    {
        var (requester, _) = AddUser();
        AddRequest(requester);
        var (unavailable, profile) = AddUser();
        profile.IsAvailable = false;
        _db.SaveChanges();
        var (resting, donor) = AddUser();
        AddDonation(donor, null, new DateOnly(2026, 11, 1));

        Assert.DoesNotContain((await _sut.GetAsync(unavailable.Id, null)).Items, i => i.Title.Contains("new request"));
        Assert.DoesNotContain((await _sut.GetAsync(resting.Id, null)).Items, i => i.Title.Contains("new request"));
    }

    [Fact]
    public async Task UnverifiedDonor_GetsNoDonorItems_OnlyAccountAlert()
    {
        var (requester, _) = AddUser();
        AddRequest(requester);
        var (u, donor) = AddUser(VerificationStatus.Pending);
        AddDonation(donor, null, new DateOnly(2026, 8, 1));

        var vm = await _sut.GetAsync(u.Id, null);

        Assert.All(vm.Items, i => Assert.Equal(AlertCategory.Account, i.Category));
        Assert.Equal(0, await _sut.CountNeedsAttentionAsync(u.Id));
    }

    [Fact]
    public async Task Alerts_NeverContainPhoneOrCoordinates()
    {
        var (requester, _) = AddUser();
        var (donorUser, donor) = AddUser();
        var request = AddRequest(requester, RequestStatus.Matched);
        AddResponse(donor, request, ResponseStatus.Accepted);
        AddDonation(donor, request, new DateOnly(2026, 11, 25));
        AddRequest(requester);

        foreach (var id in new[] { requester.Id, donorUser.Id })
        {
            var vm = await _sut.GetAsync(id, null);
            Assert.NotEmpty(vm.Items);
            foreach (var i in vm.Items)
            {
                var text = $"{i.Title} {i.Detail}";
                Assert.DoesNotContain(FakePhone, text);
                Assert.DoesNotContain("14.55", text);
                Assert.DoesNotContain("121.02", text);
                Assert.DoesNotContain("@gmail.com", text);
            }
        }
    }

    [Fact]
    public async Task Items_AreNewestFirst_AndFilterNarrows()
    {
        var (requester, _) = AddUser();
        var (_, donor) = AddUser();
        var request = AddRequest(requester, RequestStatus.Matched);
        AddResponse(donor, request, ResponseStatus.Accepted);

        var all = await _sut.GetAsync(requester.Id, null);
        var account = await _sut.GetAsync(requester.Id, AlertCategory.Account);

        Assert.Equal(all.Items.OrderByDescending(i => i.OccurredAtUtc).Select(i => i.Title), all.Items.Select(i => i.Title));
        Assert.All(account.Items, i => Assert.Equal(AlertCategory.Account, i.Category));
        Assert.True(all.TotalCount > account.Items.Count);
    }

    [Fact]
    public async Task NothingToReport_ForUserWithoutVerificationRows()
    {
        var (u, _) = AddUser(status: null);

        var vm = await _sut.GetAsync(u.Id, null);

        Assert.Empty(vm.Items);
        Assert.Equal(0, await _sut.CountNeedsAttentionAsync(u.Id));
    }
}
