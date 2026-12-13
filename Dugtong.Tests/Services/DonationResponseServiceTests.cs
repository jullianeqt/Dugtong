using Dugtong.Data;
using Dugtong.Models;
using Dugtong.Models.Enums;
using Dugtong.Services;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Time.Testing;

namespace Dugtong.Tests.Services;

public sealed class DonationResponseServiceTests : IDisposable
{
    private static readonly TimeZoneInfo Manila =
        TimeZoneInfo.CreateCustomTimeZone("PHT", TimeSpan.FromHours(8), "PHT", "PHT");

    private readonly SqliteConnection _connection = new("DataSource=:memory:");
    private readonly ApplicationDbContext _db;
    private readonly FakeTimeProvider _clock = new();
    private readonly DonationResponseService _sut;
    private readonly DonationCooldownService _cooldown;
    private int _seq;

    public DonationResponseServiceTests()
    {
        _clock.SetLocalTimeZone(Manila);
        _clock.SetUtcNow(new DateTimeOffset(2026, 11, 25, 4, 0, 0, TimeSpan.Zero)); // noon in Manila
        _connection.Open();
        _db = new ApplicationDbContext(new DbContextOptionsBuilder<ApplicationDbContext>().UseSqlite(_connection).Options);
        _db.Database.EnsureCreated();

        var verification = new AccountVerificationService(_db, _clock);
        _cooldown = new DonationCooldownService(_db, _clock);
        var requests = new BloodRequestService(_db, verification, new DistanceService(), _clock);
        _sut = new DonationResponseService(_db, new BloodCompatibilityService(), _cooldown, verification, requests, _clock);
    }

    public void Dispose()
    {
        _db.Dispose();
        _connection.Dispose();
    }

    private DateTime LocalNow => _clock.GetUtcNow().UtcDateTime;   // UTC, like every stored timestamp
    private static readonly DateOnly Today = new(2026, 11, 25);

    private ApplicationUser AddUser(bool verified = true)
    {
        var id = $"u{++_seq}";
        var user = new ApplicationUser
        {
            Id = id, UserName = id, NormalizedUserName = id.ToUpperInvariant(), Email = $"{id}@gmail.com",
            PhoneNumber = "09170000000", FullName = "Test Person", AddressLine = "Fake St", City = MetroManilaCity.Makati,
        };
        _db.Users.Add(user);
        _db.AccountVerifications.Add(new AccountVerification
        {
            UserId = id,
            Status = verified ? VerificationStatus.Approved : VerificationStatus.Pending,
            SubmittedAt = LocalNow.AddDays(-30),
        });
        _db.SaveChanges();
        return user;
    }

    private DonorProfile AddDonor(ApplicationUser user, BloodType type, bool available = true, DateOnly? lastDonation = null)
    {
        var profile = new DonorProfile { UserId = user.Id, BloodType = type, IsAvailable = available };
        if (lastDonation is not null)
            profile.DonationHistories.Add(new DonationHistory { DonationDate = lastDonation.Value });
        _db.DonorProfiles.Add(profile);
        _db.SaveChanges();
        return profile;
    }

    private BloodRequest AddRequest(ApplicationUser requester, BloodType type = BloodType.APositive,
        RequestStatus status = RequestStatus.Open, DateTime? deadline = null, int units = 2)
    {
        var request = new BloodRequest
        {
            RequesterId = requester.Id, PatientInitials = "AB", BloodType = type, Hospital = "Fake Hospital",
            City = MetroManilaCity.Makati, Latitude = 14.55m, Longitude = 121.02m, UnitsNeeded = units,
            Urgency = Urgency.Normal, Deadline = deadline ?? LocalNow.AddDays(2), Status = status, CreatedAt = LocalNow,
        };
        _db.BloodRequests.Add(request);
        _db.SaveChanges();
        return request;
    }

    private DonationResponse AddResponse(DonorProfile donor, BloodRequest request, ResponseStatus status, DateTime? date = null)
    {
        var response = new DonationResponse
        {
            DonorProfileId = donor.DonorProfileId, BloodRequestId = request.BloodRequestId,
            ResponseStatus = status, ResponseDate = date ?? LocalNow,
        };
        _db.DonationResponses.Add(response);
        _db.SaveChanges();
        return response;
    }

    private void Reload() => _db.ChangeTracker.Clear();

    // ---------- #39 Accept / Decline ----------

    [Fact]
    public async Task Accept_SetsResponseAcceptedAndRequestMatched()
    {
        var requester = AddUser();
        var donorUser = AddUser();
        var donor = AddDonor(donorUser, BloodType.ONegative);
        var request = AddRequest(requester);

        var result = await _sut.AcceptAsync(donorUser.Id, request.BloodRequestId);

        Assert.True(result.Succeeded);
        Reload();
        var response = Assert.Single(_db.DonationResponses);
        Assert.Equal(ResponseStatus.Accepted, response.ResponseStatus);
        Assert.Equal(donor.DonorProfileId, response.DonorProfileId);
        Assert.Equal(RequestStatus.Matched, _db.BloodRequests.Single().Status);
    }

    [Fact] // I20
    public async Task Accept_DoesNotCreateHistoryOrStartCooldown()
    {
        var requester = AddUser();
        var donorUser = AddUser();
        var donor = AddDonor(donorUser, BloodType.ONegative);
        var request = AddRequest(requester);

        await _sut.AcceptAsync(donorUser.Id, request.BloodRequestId);

        Assert.Empty(_db.DonationHistories);
        Assert.False(await _cooldown.IsInCooldownAsync(donor.DonorProfileId));
    }

    [Fact] // I13
    public async Task Accept_OwnRequest_IsRejected()
    {
        var user = AddUser();
        AddDonor(user, BloodType.ONegative);
        var request = AddRequest(user);

        var result = await _sut.AcceptAsync(user.Id, request.BloodRequestId);

        Assert.Equal(ResponseOutcome.NotEligible, result.Outcome);
        Assert.Empty(_db.DonationResponses);
        Assert.Equal(RequestStatus.Open, _db.BloodRequests.Single().Status);
    }

    [Fact] // I19
    public async Task Accept_Twice_DoesNotCreateSecondRow()
    {
        var requester = AddUser();
        var donorUser = AddUser();
        AddDonor(donorUser, BloodType.ONegative);
        var request = AddRequest(requester);

        await _sut.AcceptAsync(donorUser.Id, request.BloodRequestId);
        var second = await _sut.AcceptAsync(donorUser.Id, request.BloodRequestId);

        Assert.Equal(ResponseOutcome.InvalidState, second.Outcome);
        Assert.False(string.IsNullOrWhiteSpace(second.Message));
        Assert.Single(_db.DonationResponses);
    }

    [Fact]
    public async Task Accept_AfterDecline_IsAllowedAndReusesRow()
    {
        var requester = AddUser();
        var donorUser = AddUser();
        AddDonor(donorUser, BloodType.ONegative);
        var request = AddRequest(requester);

        await _sut.DeclineAsync(donorUser.Id, request.BloodRequestId);
        var result = await _sut.AcceptAsync(donorUser.Id, request.BloodRequestId);

        Assert.True(result.Succeeded);
        Reload();
        Assert.Equal(ResponseStatus.Accepted, Assert.Single(_db.DonationResponses).ResponseStatus);
        Assert.Equal(RequestStatus.Matched, _db.BloodRequests.Single().Status);
    }

    [Fact]
    public async Task Accept_SecondDonorOnMatchedRequest_IsAllowed()
    {
        var requester = AddUser();
        var d1 = AddUser();
        var d2 = AddUser();
        AddDonor(d1, BloodType.ONegative);
        AddDonor(d2, BloodType.APositive);
        var request = AddRequest(requester);

        Assert.True((await _sut.AcceptAsync(d1.Id, request.BloodRequestId)).Succeeded);
        Assert.True((await _sut.AcceptAsync(d2.Id, request.BloodRequestId)).Succeeded);

        Assert.Equal(2, _db.DonationResponses.Count(r => r.ResponseStatus == ResponseStatus.Accepted));
    }

    [Fact]
    public async Task Accept_IncompatibleBloodType_IsRejected()
    {
        var requester = AddUser();
        var donorUser = AddUser();
        AddDonor(donorUser, BloodType.BPositive);
        var request = AddRequest(requester, BloodType.APositive);

        var result = await _sut.AcceptAsync(donorUser.Id, request.BloodRequestId);

        Assert.Equal(ResponseOutcome.NotEligible, result.Outcome);
        Assert.Empty(_db.DonationResponses);
    }

    [Fact]
    public async Task Accept_UnavailableDonor_IsRejected()
    {
        var requester = AddUser();
        var donorUser = AddUser();
        AddDonor(donorUser, BloodType.ONegative, available: false);
        var request = AddRequest(requester);

        Assert.Equal(ResponseOutcome.NotEligible, (await _sut.AcceptAsync(donorUser.Id, request.BloodRequestId)).Outcome);
    }

    [Fact]
    public async Task Accept_DonorInCooldown_IsRejected()
    {
        var requester = AddUser();
        var donorUser = AddUser();
        AddDonor(donorUser, BloodType.ONegative, lastDonation: Today.AddMonths(-1));
        var request = AddRequest(requester);

        Assert.Equal(ResponseOutcome.NotEligible, (await _sut.AcceptAsync(donorUser.Id, request.BloodRequestId)).Outcome);
        Assert.Empty(_db.DonationResponses);
    }

    [Fact]
    public async Task Accept_UnverifiedDonor_IsRejected()
    {
        var requester = AddUser();
        var donorUser = AddUser(verified: false);
        AddDonor(donorUser, BloodType.ONegative);
        var request = AddRequest(requester);

        Assert.Equal(ResponseOutcome.NotVerified, (await _sut.AcceptAsync(donorUser.Id, request.BloodRequestId)).Outcome);
        Assert.Empty(_db.DonationResponses);
    }

    [Fact]
    public async Task Accept_UnverifiedRequester_IsRejected()
    {
        var requester = AddUser(verified: false);
        var donorUser = AddUser();
        AddDonor(donorUser, BloodType.ONegative);
        var request = AddRequest(requester);

        Assert.Equal(ResponseOutcome.NotEligible, (await _sut.AcceptAsync(donorUser.Id, request.BloodRequestId)).Outcome);
    }

    [Theory]
    [InlineData(RequestStatus.Fulfilled)]
    [InlineData(RequestStatus.Removed)]
    [InlineData(RequestStatus.Expired)]
    public async Task Accept_ClosedRequest_IsRejected(RequestStatus status)
    {
        var requester = AddUser();
        var donorUser = AddUser();
        AddDonor(donorUser, BloodType.ONegative);
        var request = AddRequest(requester, status: status);

        Assert.Equal(ResponseOutcome.NotEligible, (await _sut.AcceptAsync(donorUser.Id, request.BloodRequestId)).Outcome);
    }

    [Fact]
    public async Task Accept_PastDeadline_IsRejectedAndStatusUnchanged()
    {
        var requester = AddUser();
        var donorUser = AddUser();
        AddDonor(donorUser, BloodType.ONegative);
        var request = AddRequest(requester, deadline: LocalNow.AddHours(-1));

        Assert.Equal(ResponseOutcome.NotEligible, (await _sut.AcceptAsync(donorUser.Id, request.BloodRequestId)).Outcome);
        Assert.Empty(_db.DonationResponses);
    }

    [Fact]
    public async Task Accept_MissingRequest_IsNotFound()
    {
        var donorUser = AddUser();
        AddDonor(donorUser, BloodType.ONegative);

        Assert.Equal(ResponseOutcome.NotFound, (await _sut.AcceptAsync(donorUser.Id, 999)).Outcome);
    }

    [Fact]
    public async Task Decline_CreatesDeclinedRow_AndLeavesRequestOpen()
    {
        var requester = AddUser();
        var donorUser = AddUser();
        AddDonor(donorUser, BloodType.ONegative);
        var request = AddRequest(requester);

        var result = await _sut.DeclineAsync(donorUser.Id, request.BloodRequestId);

        Assert.True(result.Succeeded);
        Assert.Equal(ResponseStatus.Declined, Assert.Single(_db.DonationResponses).ResponseStatus);
        Assert.Equal(RequestStatus.Open, _db.BloodRequests.Single().Status);
        Assert.Empty(_db.DonationHistories);
    }

    [Fact]
    public async Task Decline_AfterAccept_IsRejected()
    {
        var requester = AddUser();
        var donorUser = AddUser();
        AddDonor(donorUser, BloodType.ONegative);
        var request = AddRequest(requester);
        await _sut.AcceptAsync(donorUser.Id, request.BloodRequestId);

        var result = await _sut.DeclineAsync(donorUser.Id, request.BloodRequestId);

        Assert.Equal(ResponseOutcome.InvalidState, result.Outcome);
        Assert.Equal(ResponseStatus.Accepted, _db.DonationResponses.Single().ResponseStatus);
    }

    [Fact]
    public async Task Decline_OwnRequest_IsRejected()
    {
        var user = AddUser();
        AddDonor(user, BloodType.ONegative);
        var request = AddRequest(user);

        Assert.Equal(ResponseOutcome.NotEligible, (await _sut.DeclineAsync(user.Id, request.BloodRequestId)).Outcome);
        Assert.Empty(_db.DonationResponses);
    }

    // ---------- #41 Cancel ----------

    private async Task<(ApplicationUser Requester, ApplicationUser DonorUser, DonorProfile Donor, BloodRequest Request, int ResponseId)> Accepted()
    {
        var requester = AddUser();
        var donorUser = AddUser();
        var donor = AddDonor(donorUser, BloodType.ONegative);
        var request = AddRequest(requester);
        var result = await _sut.AcceptAsync(donorUser.Id, request.BloodRequestId);
        return (requester, donorUser, donor, request, result.ResponseId!.Value);
    }

    [Fact]
    public async Task Cancel_ByDonor_ReturnsRequestToOpen()
    {
        var (_, donorUser, _, request, responseId) = await Accepted();

        var result = await _sut.CancelAsync(donorUser.Id, responseId);

        Assert.True(result.Succeeded);
        Reload();
        Assert.Equal(ResponseStatus.Cancelled, _db.DonationResponses.Single().ResponseStatus);
        Assert.Equal(RequestStatus.Open, _db.BloodRequests.Single(r => r.BloodRequestId == request.BloodRequestId).Status);
    }

    [Fact]
    public async Task Cancel_ByRequestOwner_IsAllowed()
    {
        var (requester, _, _, _, responseId) = await Accepted();

        Assert.True((await _sut.CancelAsync(requester.Id, responseId)).Succeeded);
        Assert.Equal(ResponseStatus.Cancelled, _db.DonationResponses.Single().ResponseStatus);
    }

    [Fact] // I24
    public async Task Cancel_ByStranger_IsNotFound_AndChangesNothing()
    {
        var (_, _, _, _, responseId) = await Accepted();
        var stranger = AddUser();

        var result = await _sut.CancelAsync(stranger.Id, responseId);

        Assert.Equal(ResponseOutcome.NotFound, result.Outcome);
        Assert.Equal(ResponseStatus.Accepted, _db.DonationResponses.Single().ResponseStatus);
    }

    [Fact]
    public async Task Cancel_WithAnotherAcceptedDonor_KeepsRequestMatched()
    {
        var (_, donorUser, _, request, responseId) = await Accepted();
        var other = AddUser();
        AddDonor(other, BloodType.APositive);
        await _sut.AcceptAsync(other.Id, request.BloodRequestId);

        await _sut.CancelAsync(donorUser.Id, responseId);

        Reload();
        Assert.Equal(RequestStatus.Matched, _db.BloodRequests.Single().Status);
    }

    [Fact]
    public async Task Cancel_NonAccepted_IsInvalidState()
    {
        var requester = AddUser();
        var donorUser = AddUser();
        var donor = AddDonor(donorUser, BloodType.ONegative);
        var request = AddRequest(requester);
        var declined = AddResponse(donor, request, ResponseStatus.Declined);

        Assert.Equal(ResponseOutcome.InvalidState, (await _sut.CancelAsync(donorUser.Id, declined.DonationResponseId)).Outcome);
    }

    [Fact]
    public async Task Cancel_Completed_IsInvalidState()
    {
        var (requester, donorUser, _, _, responseId) = await Accepted();
        await _sut.CompleteAsync(requester.Id, false, responseId, Today);

        var result = await _sut.CancelAsync(donorUser.Id, responseId);

        Assert.Equal(ResponseOutcome.InvalidState, result.Outcome);
        Assert.Equal(ResponseStatus.Completed, _db.DonationResponses.Single().ResponseStatus);
    }

    // ---------- #42 Complete ----------

    [Fact]
    public async Task Complete_SecondDonationWithinThreeMonths_IsInvalid_AndCreatesNothing()
    {
        // The donor accepted two requests while eligible; only the first completion may be recorded.
        var (requester, donorUser, donor, _, firstId) = await Accepted();
        var second = AddRequest(AddUser());
        var secondId = (await _sut.AcceptAsync(donorUser.Id, second.BloodRequestId)).ResponseId!.Value;
        Assert.True((await _sut.CompleteAsync(requester.Id, false, firstId, Today)).Succeeded);

        var result = await _sut.CompleteAsync(second.RequesterId, false, secondId, Today);

        Assert.Equal(ResponseOutcome.Invalid, result.Outcome);
        Reload();
        Assert.Single(_db.DonationHistories);
        Assert.Equal(ResponseStatus.Accepted, _db.DonationResponses.Single(r => r.DonationResponseId == secondId).ResponseStatus);
    }

    [Fact]
    public async Task Complete_ThreeMonthsAfterPreviousDonation_IsAllowed()
    {
        var requester = AddUser();
        var donorUser = AddUser();
        var donor = AddDonor(donorUser, BloodType.ONegative, lastDonation: Today.AddMonths(-3));
        var request = AddRequest(requester);
        var responseId = (await _sut.AcceptAsync(donorUser.Id, request.BloodRequestId)).ResponseId!.Value;

        Assert.True((await _sut.CompleteAsync(requester.Id, false, responseId, Today)).Succeeded);
    }

    [Fact]
    public async Task Accept_RequestOfAdminLockedRequester_IsNotEligible()
    {
        var requester = AddUser();
        requester.LockoutEnd = DateTimeOffset.MaxValue;
        _db.SaveChanges();
        var donorUser = AddUser();
        AddDonor(donorUser, BloodType.ONegative);
        var request = AddRequest(requester);

        var result = await _sut.AcceptAsync(donorUser.Id, request.BloodRequestId);

        Assert.Equal(ResponseOutcome.NotEligible, result.Outcome);
        Reload();
        Assert.Empty(_db.DonationResponses);
    }

    [Fact] // I21
    public async Task Complete_CreatesExactlyOneHistoryRow_AndMarksCompleted()
    {
        var (requester, _, donor, request, responseId) = await Accepted();

        var result = await _sut.CompleteAsync(requester.Id, false, responseId, Today);

        Assert.True(result.Succeeded);
        Reload();
        Assert.Equal(ResponseStatus.Completed, _db.DonationResponses.Single().ResponseStatus);
        var history = Assert.Single(_db.DonationHistories);
        Assert.Equal(donor.DonorProfileId, history.DonorProfileId);
        Assert.Equal(request.BloodRequestId, history.BloodRequestId);
        Assert.Equal(Today, history.DonationDate);
        Assert.Equal("Whole Blood", history.DonationType);
        Assert.Equal("Fake Hospital", history.Hospital);
    }

    [Fact]
    public async Task Complete_StartsCooldown_NextEligibleIsThreeMonthsLater()
    {
        var (requester, _, donor, _, responseId) = await Accepted();
        var date = Today;

        await _sut.CompleteAsync(requester.Id, false, responseId, date);

        Assert.True(await _cooldown.IsInCooldownAsync(donor.DonorProfileId));
        Assert.Equal(date.AddMonths(3), await _cooldown.GetNextEligibleDateAsync(donor.DonorProfileId));
    }

    [Fact]
    public async Task Complete_DoesNotAutoFulfilRequest()
    {
        var (requester, _, _, request, responseId) = await Accepted();
        _db.BloodRequests.Single().UnitsNeeded = 1;
        _db.SaveChanges();

        await _sut.CompleteAsync(requester.Id, false, responseId, Today);

        Reload();
        Assert.Equal(RequestStatus.Matched, _db.BloodRequests.Single(r => r.BloodRequestId == request.BloodRequestId).Status);
    }

    [Fact]
    public async Task Complete_DonorCanStillPostRequests_RequesterSideUnaffected()
    {
        // The donor's cooldown never touches requester actions: they are still verified and own no limit.
        var (requester, donorUser, _, _, responseId) = await Accepted();
        await _sut.CompleteAsync(requester.Id, false, responseId, Today);

        var requests = new BloodRequestService(_db, new AccountVerificationService(_db, _clock), new DistanceService(), _clock);
        var vm = requests.NewForm();
        vm.PatientInitials = "XY";
        vm.BloodType = BloodType.OPositive;
        vm.Hospital = "Fake Hospital";
        vm.City = MetroManilaCity.Makati;
        vm.Latitude = 14.55m;
        vm.Longitude = 121.02m;
        vm.UnitsNeeded = 1;

        var created = await requests.CreateAsync(donorUser.Id, vm);
        Assert.True(created.Succeeded, string.Join("; ", created.ErrorList.Select(e => e.Message)));
    }

    [Fact] // I22
    public async Task Complete_ByNonOwner_IsNotFound_AndCreatesNothing()
    {
        var (_, donorUser, _, _, responseId) = await Accepted();
        var stranger = AddUser();

        Assert.Equal(ResponseOutcome.NotFound, (await _sut.CompleteAsync(stranger.Id, false, responseId, Today)).Outcome);
        // The donor cannot confirm their own donation either.
        Assert.Equal(ResponseOutcome.NotFound, (await _sut.CompleteAsync(donorUser.Id, false, responseId, Today)).Outcome);
        Assert.Empty(_db.DonationHistories);
        Assert.Equal(ResponseStatus.Accepted, _db.DonationResponses.Single().ResponseStatus);
    }

    [Fact]
    public async Task Complete_ByAdmin_IsAllowed()
    {
        var (_, _, _, _, responseId) = await Accepted();
        var admin = AddUser();

        Assert.True((await _sut.CompleteAsync(admin.Id, true, responseId, Today)).Succeeded);
        Assert.Single(_db.DonationHistories);
    }

    [Fact]
    public async Task Complete_Twice_CreatesOnlyOneRow()
    {
        var (requester, _, _, _, responseId) = await Accepted();

        await _sut.CompleteAsync(requester.Id, false, responseId, Today);
        var second = await _sut.CompleteAsync(requester.Id, false, responseId, Today);

        Assert.Equal(ResponseOutcome.InvalidState, second.Outcome);
        Assert.Single(_db.DonationHistories);
    }

    [Fact]
    public async Task Complete_FutureDate_IsInvalid()
    {
        var (requester, _, _, _, responseId) = await Accepted();

        var result = await _sut.CompleteAsync(requester.Id, false, responseId, Today.AddDays(1));

        Assert.Equal(ResponseOutcome.Invalid, result.Outcome);
        Assert.Empty(_db.DonationHistories);
    }

    [Fact]
    public async Task Complete_DateBeforeAcceptance_IsInvalid()
    {
        var (requester, _, _, _, responseId) = await Accepted();

        var result = await _sut.CompleteAsync(requester.Id, false, responseId, Today.AddDays(-1));

        Assert.Equal(ResponseOutcome.Invalid, result.Outcome);
        Assert.Empty(_db.DonationHistories);
    }

    [Fact]
    public async Task Complete_NonAcceptedResponse_IsInvalidState()
    {
        var requester = AddUser();
        var donorUser = AddUser();
        var donor = AddDonor(donorUser, BloodType.ONegative);
        var request = AddRequest(requester);
        var declined = AddResponse(donor, request, ResponseStatus.Declined);

        Assert.Equal(ResponseOutcome.InvalidState, (await _sut.CompleteAsync(requester.Id, false, declined.DonationResponseId, Today)).Outcome);
        Assert.Empty(_db.DonationHistories);
    }

    [Fact]
    public async Task Complete_OnRemovedRequest_IsInvalidState()
    {
        var (requester, _, _, request, responseId) = await Accepted();
        _db.BloodRequests.Single(r => r.BloodRequestId == request.BloodRequestId).Status = RequestStatus.Removed;
        _db.SaveChanges();

        Assert.Equal(ResponseOutcome.InvalidState, (await _sut.CompleteAsync(requester.Id, false, responseId, Today)).Outcome);
    }

    [Fact]
    public async Task Complete_UnitsProgressCountsCompletedResponses()
    {
        var (requester, _, _, _, responseId) = await Accepted();
        await _sut.CompleteAsync(requester.Id, false, responseId, Today);

        var requests = new BloodRequestService(_db, new AccountVerificationService(_db, _clock), new DistanceService(), _clock);
        var dashboard = await requests.GetRequesterDashboardAsync(requester.Id);

        Assert.Equal(1, Assert.Single(dashboard.Active).CompletedUnits);
    }
}
