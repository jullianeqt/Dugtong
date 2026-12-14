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

    [TestCase(VerificationStatus.Pending, "under review", false)]
    [TestCase(VerificationStatus.Approved, "is verified", false)]
    [TestCase(VerificationStatus.Rejected, "needs changes", true)]
    public async Task Verification_ProducesAccountAlert(VerificationStatus status, string titlePart, bool attention)
    {
        var (u, _) = AddUser(status, remarks: status == VerificationStatus.Rejected ? "Blurry ID" : null);

        var vm = await _sut.GetAsync(u.Id, AlertCategory.Account);

        var item = AssertEx.Single(vm.Items);
        Assert.That(item.Title, Does.Contain(titlePart));
        Assert.That(item.NeedsAttention, Is.EqualTo(attention));
        Assert.That(item.LinkController, Is.EqualTo("Verification"));
        if (status == VerificationStatus.Rejected) Assert.That(item.Detail, Does.Contain("Blurry ID"));
    }

    [Test]
    public async Task Requester_SeesAcceptedDonor_AsNeedsAttention()
    {
        var (requester, _) = AddUser();
        var (_, donor) = AddUser();
        var request = AddRequest(requester, RequestStatus.Matched);
        AddResponse(donor, request, ResponseStatus.Accepted);

        var vm = await _sut.GetAsync(requester.Id, AlertCategory.Requester);

        var item = AssertEx.Single(vm.Items, i => i.Title == "A donor accepted your request");
        Assert.That(item.NeedsAttention, Is.True);
        Assert.That(item.LinkId, Is.EqualTo(request.BloodRequestId));
        Assert.That(await _sut.CountNeedsAttentionAsync(requester.Id), Is.EqualTo(1));
    }

    [Test]
    public async Task Requester_SeesCompletedDonation_AndDonorSeesRecordedDonation()
    {
        var (requester, _) = AddUser();
        var (donorUser, donor) = AddUser();
        var request = AddRequest(requester, RequestStatus.Matched, units: 2);
        AddResponse(donor, request, ResponseStatus.Completed);
        AddDonation(donor, request, new DateOnly(2026, 11, 25));

        var req = await _sut.GetAsync(requester.Id, AlertCategory.Requester);
        var don = await _sut.GetAsync(donorUser.Id, AlertCategory.Donor);

        Assert.That(req.Items.Any(i => i.Title == "A donation was completed"), Is.True);
        var progress = AssertEx.Single(req.Items, i => i.Title == "Donations in progress");
        Assert.That(progress.Detail, Does.Contain("1 of 2 units completed"));
        Assert.That(progress.NeedsAttention, Is.False);
        Assert.That(don.Items.Any(i => i.Title == "Your donation was recorded"), Is.True);
    }

    [Test]
    public async Task AllUnitsDone_PromptsToMarkFulfilled()
    {
        var (requester, _) = AddUser();
        var (_, donor) = AddUser();
        var request = AddRequest(requester, RequestStatus.Matched, units: 1);
        AddDonation(donor, request, new DateOnly(2026, 11, 25));

        var vm = await _sut.GetAsync(requester.Id, AlertCategory.Requester);

        var item = AssertEx.Single(vm.Items, i => i.Title == "Ready to mark fulfilled");
        Assert.That(item.NeedsAttention, Is.True);
    }

    [TestCase(RequestStatus.Expired)]
    [TestCase(RequestStatus.Open)]     // deadline passed but status not yet updated (effective expiry)
    [TestCase(RequestStatus.Matched)]
    public async Task PastDeadlineRequest_ShowsExpired(RequestStatus stored)
    {
        var (requester, _) = AddUser();
        AddRequest(requester, stored, deadline: Now.AddHours(-3));

        var vm = await _sut.GetAsync(requester.Id, AlertCategory.Requester);

        AssertEx.Single(vm.Items, i => i.Title == "A request expired");
    }

    [Test]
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

        var item = AssertEx.Single(vm.Items, i => i.Title.Contains("removed"));
        Assert.That(item.Detail, Does.Contain("Duplicate request"));
        Assert.That(item.Detail + item.Title, Does.Not.Contain("Secret Admin Name"));
    }

    [Test]
    public async Task RequesterCancelledRequest_ProducesNoAlert()
    {
        var (requester, _) = AddUser();
        AddRequest(requester, RequestStatus.Removed);   // no RemovalReason: cancelled by the requester

        var vm = await _sut.GetAsync(requester.Id, AlertCategory.Requester);

        Assert.That(vm.Items, Is.Empty);
    }

    [Test]
    public async Task Donor_CooldownInProgress_ShowsNextEligibleDate()
    {
        var (u, donor) = AddUser();
        AddDonation(donor, null, new DateOnly(2026, 11, 20));

        var vm = await _sut.GetAsync(u.Id, AlertCategory.Donor);

        var item = AssertEx.Single(vm.Items, i => i.Title == "Resting after your donation");
        Assert.That(item.Detail, Does.Contain("February 20, 2027"));
    }

    [Test]
    public async Task Donor_CooldownEnded_ShowsCanDonateAgain()
    {
        var (u, donor) = AddUser();
        AddDonation(donor, null, new DateOnly(2026, 8, 1));

        var vm = await _sut.GetAsync(u.Id, AlertCategory.Donor);

        AssertEx.Single(vm.Items, i => i.Title == "You can donate again");
    }

    [Test]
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

        var item = AssertEx.Single(vm.Items, i => i.Title.Contains("new request"));
        Assert.That(item.Title, Does.StartWith("1 new request"));
        Assert.That(item.NeedsAttention, Is.True);
        Assert.That(item.LinkAction, Is.EqualTo("Requests"));
    }

    [Test]
    public async Task OwnRequest_NeverCountsAsNewRequestForItsOwner()
    {
        var (u, _) = AddUser();
        AddRequest(u);

        var vm = await _sut.GetAsync(u.Id, AlertCategory.Donor);

        Assert.That(vm.Items.Any(i => i.Title.Contains("new request")), Is.False);
    }

    [Test]
    public async Task UnavailableOrCooldownDonor_GetsNoNewRequestAlert()
    {
        var (requester, _) = AddUser();
        AddRequest(requester);
        var (unavailable, profile) = AddUser();
        profile.IsAvailable = false;
        _db.SaveChanges();
        var (resting, donor) = AddUser();
        AddDonation(donor, null, new DateOnly(2026, 11, 1));

        Assert.That((await _sut.GetAsync(unavailable.Id, null)).Items.Any(i => i.Title.Contains("new request")), Is.False);
        Assert.That((await _sut.GetAsync(resting.Id, null)).Items.Any(i => i.Title.Contains("new request")), Is.False);
    }

    [Test]
    public async Task UnverifiedDonor_GetsNoDonorItems_OnlyAccountAlert()
    {
        var (requester, _) = AddUser();
        AddRequest(requester);
        var (u, donor) = AddUser(VerificationStatus.Pending);
        AddDonation(donor, null, new DateOnly(2026, 8, 1));

        var vm = await _sut.GetAsync(u.Id, null);

        AssertEx.All(vm.Items, i => Assert.That(i.Category, Is.EqualTo(AlertCategory.Account)));
        Assert.That(await _sut.CountNeedsAttentionAsync(u.Id), Is.EqualTo(0));
    }

    [Test]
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
            Assert.That(vm.Items, Is.Not.Empty);
            foreach (var i in vm.Items)
            {
                var text = $"{i.Title} {i.Detail}";
                Assert.That(text, Does.Not.Contain(FakePhone));
                Assert.That(text, Does.Not.Contain("14.55"));
                Assert.That(text, Does.Not.Contain("121.02"));
                Assert.That(text, Does.Not.Contain("@gmail.com"));
            }
        }
    }

    [Test]
    public async Task Items_AreNewestFirst_AndFilterNarrows()
    {
        var (requester, _) = AddUser();
        var (_, donor) = AddUser();
        var request = AddRequest(requester, RequestStatus.Matched);
        AddResponse(donor, request, ResponseStatus.Accepted);

        var all = await _sut.GetAsync(requester.Id, null);
        var account = await _sut.GetAsync(requester.Id, AlertCategory.Account);

        Assert.That(all.Items.Select(i => i.Title), Is.EqualTo(all.Items.OrderByDescending(i => i.OccurredAtUtc).Select(i => i.Title)));
        AssertEx.All(account.Items, i => Assert.That(i.Category, Is.EqualTo(AlertCategory.Account)));
        Assert.That(all.TotalCount > account.Items.Count, Is.True);
    }

    [Test]
    public async Task NothingToReport_ForUserWithoutVerificationRows()
    {
        var (u, _) = AddUser(status: null);

        var vm = await _sut.GetAsync(u.Id, null);

        Assert.That(vm.Items, Is.Empty);
        Assert.That(await _sut.CountNeedsAttentionAsync(u.Id), Is.EqualTo(0));
    }
}
