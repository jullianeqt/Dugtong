using System.Reflection;
using Dugtong.Data;
using Dugtong.Models;
using Dugtong.Models.Enums;
using Dugtong.Services;
using Dugtong.ViewModels;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Time.Testing;

namespace Dugtong.Tests.Services;

public sealed class DonorMatchingServiceTests : IDisposable
{
    private const double HospLat = 14.5547;
    private const double HospLng = 121.0244;

    private static readonly TimeZoneInfo Manila =
        TimeZoneInfo.CreateCustomTimeZone("PHT", TimeSpan.FromHours(8), "PHT", "PHT");

    private readonly SqliteConnection _connection = new("DataSource=:memory:");
    private readonly ApplicationDbContext _db;
    private readonly FakeTimeProvider _clock = new();
    private readonly DonorMatchingService _sut;
    private int _seq;

    public DonorMatchingServiceTests()
    {
        _clock.SetLocalTimeZone(Manila);
        _clock.SetUtcNow(new DateTimeOffset(2026, 11, 25, 4, 0, 0, TimeSpan.Zero)); // noon in Manila
        _connection.Open();
        _db = new ApplicationDbContext(new DbContextOptionsBuilder<ApplicationDbContext>().UseSqlite(_connection).Options);
        _db.Database.EnsureCreated();

        var verification = new AccountVerificationService(_db, _clock);
        _sut = new DonorMatchingService(
            _db,
            new BloodCompatibilityService(),
            new DonationCooldownService(_db, _clock),
            new DistanceService(),
            verification,
            _clock);
    }

    public void Dispose()
    {
        _db.Dispose();
        _connection.Dispose();
    }

    private DateTime Now => _clock.GetUtcNow().UtcDateTime;

    private ApplicationUser AddUser(string name = "Test Person", bool verified = true,
        MetroManilaCity city = MetroManilaCity.Makati, double? lat = null, double? lng = null,
        VerificationStatus? status = null)
    {
        var id = $"u{++_seq}";
        var user = new ApplicationUser
        {
            Id = id, UserName = id, NormalizedUserName = id.ToUpperInvariant(), Email = $"{id}@gmail.com",
            PhoneNumber = "09170000000", FullName = name, AddressLine = "Fake St", City = city,
            Latitude = (decimal?)lat, Longitude = (decimal?)lng,
        };
        _db.Users.Add(user);
        _db.AccountVerifications.Add(new AccountVerification
        {
            UserId = id,
            Status = status ?? (verified ? VerificationStatus.Approved : VerificationStatus.Pending),
            SubmittedAt = Now.AddDays(-30),
        });
        _db.SaveChanges();
        return user;
    }

    private DonorProfile AddDonor(ApplicationUser user, BloodType type, bool available = true, DateOnly? lastDonation = null)
    {
        var profile = new DonorProfile { UserId = user.Id, BloodType = type, IsAvailable = available };
        if (lastDonation is not null)
        {
            profile.DonationHistories.Add(new DonationHistory { DonationDate = lastDonation.Value });
        }

        _db.DonorProfiles.Add(profile);
        _db.SaveChanges();
        return profile;
    }

    /// <summary>A donor with a shared location offset from the hospital pin (0.01 degrees of latitude is about 1.1 km).</summary>
    private (ApplicationUser User, DonorProfile Profile) NewDonor(BloodType type, double latOffset = 0.01, string name = "Paolo Reyes",
        bool available = true, DateOnly? lastDonation = null, bool verified = true)
    {
        var user = AddUser(name, verified, lat: HospLat + latOffset, lng: HospLng);
        return (user, AddDonor(user, type, available, lastDonation));
    }

    private BloodRequest AddRequest(ApplicationUser requester, BloodType type, RequestStatus status = RequestStatus.Open,
        DateTime? deadline = null, Urgency urgency = Urgency.Normal, bool approximate = false,
        double lat = HospLat, double lng = HospLng)
    {
        var request = new BloodRequest
        {
            RequesterId = requester.Id, PatientInitials = "AB", BloodType = type, Hospital = "Fake Hospital",
            City = MetroManilaCity.Makati, Latitude = (decimal)lat, Longitude = (decimal)lng,
            IsLocationApproximate = approximate, UnitsNeeded = 2, Urgency = urgency,
            Deadline = deadline ?? Now.AddDays(2), Status = status, CreatedAt = Now,
        };
        _db.BloodRequests.Add(request);
        _db.SaveChanges();
        return request;
    }

    private static readonly DateOnly Today = new(2026, 11, 25);

    // ---------- Donor view: filters ----------

    [Test] // I10
    public async Task ONegativeDonor_SeesAPositiveRequest_WithExplanationAndDistance()
    {
        var requester = AddUser();
        var (donor, _) = NewDonor(BloodType.ONegative);
        var request = AddRequest(requester, BloodType.APositive);

        var results = await _sut.GetCompatibleRequestsForDonorAsync(donor.Id);

        var match = AssertEx.Single(results);
        Assert.That(match.BloodRequestId, Is.EqualTo(request.BloodRequestId));
        Assert.That(match.IsExactMatch, Is.False);
        Assert.That(match.IsDistanceApproximate, Is.False);
        Assert.That(match.DistanceKm, Is.InRange(1.0, 1.2));
        Assert.That(match.Explanation, Does.StartWith("Your O− blood is compatible with this A+ request · 1.1 km away"));
        Assert.That(match.HospitalLatitude, Is.EqualTo(request.Latitude));
    }

    [Test]
    public async Task AdminLockedRequester_RequestIsHidden_AndLockedDonorIsNotListed()
    {
        var requester = AddUser();
        var (donor, _) = NewDonor(BloodType.ONegative);
        var request = AddRequest(requester, BloodType.APositive);
        requester.LockoutEnd = DateTimeOffset.MaxValue;
        _db.SaveChanges();

        Assert.That(await _sut.GetCompatibleRequestsForDonorAsync(donor.Id), Is.Empty);

        requester.LockoutEnd = null;
        donor.LockoutEnd = DateTimeOffset.MaxValue;
        _db.SaveChanges();
        Assert.That(await _sut.GetCompatibleDonorsForRequestAsync(request.BloodRequestId, requester.Id, false), Is.Empty);
    }

    [Test]
    public async Task TemporaryLoginLockout_DoesNotHideDonor()
    {
        var requester = AddUser();
        var (donor, _) = NewDonor(BloodType.ONegative);
        var request = AddRequest(requester, BloodType.APositive);
        donor.LockoutEnd = new DateTimeOffset(Now.AddMinutes(5), TimeSpan.Zero);   // 5 failed sign-ins
        _db.SaveChanges();

        Assert.That(await _sut.GetCompatibleDonorsForRequestAsync(request.BloodRequestId, requester.Id, false), Has.Exactly(1).Items);
    }

    [Test] // I11
    public async Task BPositiveDonor_DoesNotSeeAPositiveRequest()
    {
        var requester = AddUser();
        var (donor, _) = NewDonor(BloodType.BPositive);
        AddRequest(requester, BloodType.APositive);

        Assert.That(await _sut.GetCompatibleRequestsForDonorAsync(donor.Id), Is.Empty);
    }

    [Test]
    public async Task ExactTypeMatch_UsesMatchesWording()
    {
        var requester = AddUser();
        var (donor, _) = NewDonor(BloodType.APositive);
        AddRequest(requester, BloodType.APositive);

        var match = AssertEx.Single(await _sut.GetCompatibleRequestsForDonorAsync(donor.Id));
        Assert.That(match.IsExactMatch, Is.True);
        Assert.That(match.Explanation, Does.StartWith("Your A+ blood matches this A+ request"));
    }

    [Test] // I12
    public async Task UnavailableDonor_SeesNothing()
    {
        var requester = AddUser();
        var (donor, _) = NewDonor(BloodType.ONegative, available: false);
        AddRequest(requester, BloodType.APositive);

        Assert.That(await _sut.GetCompatibleRequestsForDonorAsync(donor.Id), Is.Empty);
    }

    [Test] // I12
    public async Task DonorInCooldown_SeesNothing()
    {
        var requester = AddUser();
        var (donor, _) = NewDonor(BloodType.ONegative, lastDonation: new DateOnly(2026, 8, 26));
        AddRequest(requester, BloodType.APositive);

        Assert.That(await _sut.GetCompatibleRequestsForDonorAsync(donor.Id), Is.Empty);
    }

    [Test]
    public async Task DonorOnExactCooldownEndDay_IsEligible()
    {
        var requester = AddUser();
        var (donor, _) = NewDonor(BloodType.ONegative, lastDonation: new DateOnly(2026, 8, 25));
        AddRequest(requester, BloodType.APositive);

        Assert.That(await _sut.GetCompatibleRequestsForDonorAsync(donor.Id), Has.Exactly(1).Items);
    }

    [Test]
    public async Task CooldownDay_UsesPhilippineLocalDate()
    {
        // 17:00 UTC on 24 Nov is 01:00 on 25 Nov in Manila. A donation on 25 Aug ends cooldown on 25 Nov (local).
        var late = new FakeTimeProvider();
        late.SetLocalTimeZone(Manila);
        late.SetUtcNow(new DateTimeOffset(2026, 11, 24, 17, 0, 0, TimeSpan.Zero));
        var sut = new DonorMatchingService(_db, new BloodCompatibilityService(), new DonationCooldownService(_db, late),
            new DistanceService(), new AccountVerificationService(_db, late), late);
        var requester = AddUser();
        var (donor, _) = NewDonor(BloodType.ONegative, lastDonation: new DateOnly(2026, 8, 25));
        AddRequest(requester, BloodType.APositive, deadline: Now.AddDays(1));

        Assert.That(await sut.GetCompatibleRequestsForDonorAsync(donor.Id), Has.Exactly(1).Items);
    }

    [Test]
    public async Task UnverifiedDonor_SeesNothing()
    {
        var requester = AddUser();
        var (donor, _) = NewDonor(BloodType.ONegative, verified: false);
        AddRequest(requester, BloodType.APositive);

        Assert.That(await _sut.GetCompatibleRequestsForDonorAsync(donor.Id), Is.Empty);
    }

    [Test]
    public async Task RejectedDonor_SeesNothing()
    {
        var requester = AddUser();
        var user = AddUser(status: VerificationStatus.Rejected, lat: HospLat, lng: HospLng);
        AddDonor(user, BloodType.ONegative);
        AddRequest(requester, BloodType.APositive);

        Assert.That(await _sut.GetCompatibleRequestsForDonorAsync(user.Id), Is.Empty);
    }

    [Test]
    public async Task RequestFromUnverifiedRequester_IsHidden()
    {
        var requester = AddUser(verified: false);
        var (donor, _) = NewDonor(BloodType.ONegative);
        AddRequest(requester, BloodType.APositive);

        Assert.That(await _sut.GetCompatibleRequestsForDonorAsync(donor.Id), Is.Empty);
    }

    // I12
    [TestCase(RequestStatus.Fulfilled)]
    [TestCase(RequestStatus.Removed)]
    [TestCase(RequestStatus.Expired)]
    public async Task ClosedRequestStatuses_AreHidden(RequestStatus status)
    {
        var requester = AddUser();
        var (donor, _) = NewDonor(BloodType.ONegative);
        AddRequest(requester, BloodType.APositive, status);

        Assert.That(await _sut.GetCompatibleRequestsForDonorAsync(donor.Id), Is.Empty);
    }

    [Test]
    public async Task MatchedRequest_IsStillVisible()
    {
        var requester = AddUser();
        var (donor, _) = NewDonor(BloodType.ONegative);
        AddRequest(requester, BloodType.APositive, RequestStatus.Matched);

        Assert.That(await _sut.GetCompatibleRequestsForDonorAsync(donor.Id), Has.Exactly(1).Items);
    }

    [Test] // I12
    public async Task PastDeadline_IsHidden_EvenIfStatusStillOpen_AndStatusIsNotWritten()
    {
        var requester = AddUser();
        var (donor, _) = NewDonor(BloodType.ONegative);
        var request = AddRequest(requester, BloodType.APositive, deadline: Now.AddMinutes(-1));

        Assert.That(await _sut.GetCompatibleRequestsForDonorAsync(donor.Id), Is.Empty);

        _db.ChangeTracker.Clear();
        Assert.That((await _db.BloodRequests.FindAsync(request.BloodRequestId))!.Status, Is.EqualTo(RequestStatus.Open));
    }

    private void Respond(DonorProfile profile, BloodRequest request, ResponseStatus status)
    {
        _db.DonationResponses.Add(new DonationResponse
        {
            DonorProfileId = profile.DonorProfileId, BloodRequestId = request.BloodRequestId,
            ResponseStatus = status, ResponseDate = Now,
        });
        _db.SaveChanges();
    }

    [Test]
    public async Task Requester_DeclinedDonor_IsHiddenForThatRequestOnly()
    {
        var requester = AddUser();
        var declined = NewDonor(BloodType.ONegative).Profile;
        var other = NewDonor(BloodType.ONegative, latOffset: 0.01).Profile;
        var first = AddRequest(requester, BloodType.APositive);
        var second = AddRequest(requester, BloodType.APositive);
        Respond(declined, first, ResponseStatus.Declined);

        var forFirst = await _sut.GetCompatibleDonorsForRequestAsync(first.BloodRequestId, requester.Id, false);
        var forSecond = await _sut.GetCompatibleDonorsForRequestAsync(second.BloodRequestId, requester.Id, false);

        Assert.That(forFirst.Select(m => m.DonorProfileId), Is.EqualTo([other.DonorProfileId]));
        Assert.That(forSecond.Any(m => m.DonorProfileId == declined.DonorProfileId), Is.True);
    }

    [TestCase(ResponseStatus.Accepted)]
    [TestCase(ResponseStatus.Completed)]
    public async Task Requester_AcceptedOrCompletedDonor_IsNotInNearbyList(ResponseStatus status)
    {
        var requester = AddUser();
        var donor = NewDonor(BloodType.ONegative).Profile;
        var request = AddRequest(requester, BloodType.APositive);
        Respond(donor, request, status);

        Assert.That(await _sut.GetCompatibleDonorsForRequestAsync(request.BloodRequestId, requester.Id, false), Is.Empty);
    }

    [Test]
    public async Task Requester_CancelledDonor_IsListedAgain()
    {
        var requester = AddUser();
        var donor = NewDonor(BloodType.ONegative).Profile;
        var request = AddRequest(requester, BloodType.APositive);
        Respond(donor, request, ResponseStatus.Cancelled);

        var match = AssertEx.Single(await _sut.GetCompatibleDonorsForRequestAsync(request.BloodRequestId, requester.Id, false));
        Assert.That(match.DonorProfileId, Is.EqualTo(donor.DonorProfileId));
    }

    [Test] // I13
    public async Task OwnRequest_NeverAppearsInOwnDonorList()
    {
        var (user, _) = NewDonor(BloodType.ONegative);
        AddRequest(user, BloodType.APositive);

        Assert.That(await _sut.GetCompatibleRequestsForDonorAsync(user.Id), Is.Empty);
    }

    [Test]
    public async Task OwnRequestHidden_ButOthersStillShown()
    {
        var other = AddUser();
        var (user, _) = NewDonor(BloodType.ONegative);
        AddRequest(user, BloodType.APositive);
        var theirs = AddRequest(other, BloodType.BPositive);

        var match = AssertEx.Single(await _sut.GetCompatibleRequestsForDonorAsync(user.Id));
        Assert.That(match.BloodRequestId, Is.EqualTo(theirs.BloodRequestId));
    }

    [Test]
    public async Task UserWithoutDonorProfile_SeesNothing()
    {
        var requester = AddUser();
        var user = AddUser();
        AddRequest(requester, BloodType.APositive);

        Assert.That(await _sut.GetCompatibleRequestsForDonorAsync(user.Id), Is.Empty);
    }

    [Test]
    public async Task MyResponse_IsReported()
    {
        var requester = AddUser();
        var (donor, profile) = NewDonor(BloodType.ONegative);
        var request = AddRequest(requester, BloodType.APositive);
        _db.DonationResponses.Add(new DonationResponse
        {
            DonorProfileId = profile.DonorProfileId, BloodRequestId = request.BloodRequestId,
            ResponseStatus = ResponseStatus.Accepted, ResponseDate = Now,
        });
        _db.SaveChanges();

        var match = AssertEx.Single(await _sut.GetCompatibleRequestsForDonorAsync(donor.Id));
        Assert.That(match.MyResponse, Is.EqualTo(ResponseStatus.Accepted));
    }

    [Test]
    public async Task MaxKm_FiltersFarRequests()
    {
        var requester = AddUser();
        var (donor, _) = NewDonor(BloodType.ONegative); // ~1.1 km from the default hospital
        AddRequest(requester, BloodType.APositive);
        var far = AddRequest(requester, BloodType.APositive, lat: HospLat + 0.1);

        var all = await _sut.GetCompatibleRequestsForDonorAsync(donor.Id);
        var near = await _sut.GetCompatibleRequestsForDonorAsync(donor.Id, maxKm: 5);

        Assert.That(all.Count, Is.EqualTo(2));
        Assert.That(near.Any(m => m.BloodRequestId == far.BloodRequestId), Is.False);
        Assert.That(near, Has.Exactly(1).Items);
    }

    // ---------- Sorting ----------

    [Test] // I14
    public async Task OnePointOneKmOPositive_SortsBeforeFiveKmExactAPositive()
    {
        var requester = AddUser();
        var user = AddUser(lat: HospLat, lng: HospLng);
        AddDonor(user, BloodType.OPositive);
        var nearAp = AddRequest(requester, BloodType.APositive, lat: HospLat + 0.01);   // ~1.1 km
        var farAp = AddRequest(requester, BloodType.APositive, lat: HospLat + 0.045);   // ~5 km
        // O+ can give to A+ (compatible, not exact). Add an O+ request 5 km out too: exact but far.
        var farOp = AddRequest(requester, BloodType.OPositive, lat: HospLat + 0.045);

        var results = await _sut.GetCompatibleRequestsForDonorAsync(user.Id);

        Assert.That(results[0].BloodRequestId, Is.EqualTo(nearAp.BloodRequestId));
        Assert.That(results[1].BloodRequestId, Is.EqualTo(farOp.BloodRequestId)); // exact beats compatible at equal distance
        Assert.That(results[2].BloodRequestId, Is.EqualTo(farAp.BloodRequestId));
    }

    [Test] // I15
    public async Task EqualDistance_ExactTypeFirst_ThenUrgency_ThenDeadline()
    {
        var requester = AddUser();
        var (donor, _) = NewDonor(BloodType.OPositive);

        var compatCritical = AddRequest(requester, BloodType.APositive, urgency: Urgency.Critical);
        var exactNormalLate = AddRequest(requester, BloodType.OPositive, urgency: Urgency.Normal, deadline: Now.AddDays(5));
        var exactNormalSoon = AddRequest(requester, BloodType.OPositive, urgency: Urgency.Normal, deadline: Now.AddDays(1));
        var exactHigh = AddRequest(requester, BloodType.OPositive, urgency: Urgency.High, deadline: Now.AddDays(9));
        var exactCritical = AddRequest(requester, BloodType.OPositive, urgency: Urgency.Critical, deadline: Now.AddDays(9));

        var ids = (await _sut.GetCompatibleRequestsForDonorAsync(donor.Id)).Select(m => m.BloodRequestId).ToList();

        Assert.That(ids, Is.EqualTo([exactCritical.BloodRequestId, exactHigh.BloodRequestId, exactNormalSoon.BloodRequestId,
             exactNormalLate.BloodRequestId, compatCritical.BloodRequestId]));
    }

    [Test]
    public async Task Distance_BeatsUrgencyAndExactType()
    {
        var requester = AddUser();
        var (donor, _) = NewDonor(BloodType.OPositive, latOffset: 0);
        var nearNormal = AddRequest(requester, BloodType.APositive, urgency: Urgency.Normal, lat: HospLat + 0.005);
        var farCriticalExact = AddRequest(requester, BloodType.OPositive, urgency: Urgency.Critical, lat: HospLat + 0.05);

        var ids = (await _sut.GetCompatibleRequestsForDonorAsync(donor.Id)).Select(m => m.BloodRequestId).ToList();

        Assert.That(ids, Is.EqualTo([nearNormal.BloodRequestId, farCriticalExact.BloodRequestId]));
    }

    // ---------- Approximate distances ----------

    [Test]
    public async Task DonorWithoutSharedLocation_UsesCityCentroid_AndIsApproximate()
    {
        var requester = AddUser();
        var user = AddUser(city: MetroManilaCity.Makati); // no lat/lng
        AddDonor(user, BloodType.ONegative);
        AddRequest(requester, BloodType.APositive, lat: 14.5995, lng: 120.9842); // Manila centroid

        var match = AssertEx.Single(await _sut.GetCompatibleRequestsForDonorAsync(user.Id));

        Assert.That(match.IsDistanceApproximate, Is.True);
        Assert.That(match.Explanation, Does.Contain("(approx.)"));
        Assert.That(match.Explanation, Does.Contain("≈"));
        Assert.That(match.DistanceKm, Is.InRange(5.0, 8.0));
    }

    [Test]
    public async Task ApproximateHospital_MakesDistanceApproximate_EvenWithSharedDonorLocation()
    {
        var requester = AddUser();
        var (donor, _) = NewDonor(BloodType.ONegative);
        AddRequest(requester, BloodType.APositive, approximate: true);

        var match = AssertEx.Single(await _sut.GetCompatibleRequestsForDonorAsync(donor.Id));
        Assert.That(match.IsDistanceApproximate, Is.True);
        Assert.That(match.Explanation, Does.Contain("(approx.)"));
    }

    [Test]
    public async Task SharedLocationAndPin_IsNotApproximate()
    {
        var requester = AddUser();
        var (donor, _) = NewDonor(BloodType.ONegative);
        AddRequest(requester, BloodType.APositive);

        var match = AssertEx.Single(await _sut.GetCompatibleRequestsForDonorAsync(donor.Id));
        Assert.That(match.IsDistanceApproximate, Is.False);
        Assert.That(match.Explanation, Does.Not.Contain("approx"));
    }

    // ---------- Requester view ----------

    [Test] // I10
    public async Task Requester_SeesCompatibleDonor_WithRoundedDistanceAndExplanation()
    {
        var requester = AddUser();
        var (_, profile) = NewDonor(BloodType.ONegative, latOffset: 0.0225); // ~2.5 km
        var request = AddRequest(requester, BloodType.APositive);

        var match = AssertEx.Single(await _sut.GetCompatibleDonorsForRequestAsync(request.BloodRequestId, requester.Id, false));

        Assert.That(match.DonorProfileId, Is.EqualTo(profile.DonorProfileId));
        Assert.That(match.DonorBloodType, Is.EqualTo("O−"));
        Assert.That(match.DonorCity, Is.EqualTo("Makati"));
        Assert.That(match.DistanceKm, Is.EqualTo(2.5));
        Assert.That(match.Explanation, Is.EqualTo("O− donor can give to your A+ patient · ≈ 2.5 km · Makati"));
    }

    [Test] // I11
    public async Task Requester_DoesNotSeeIncompatibleDonor()
    {
        var requester = AddUser();
        NewDonor(BloodType.BPositive);
        var request = AddRequest(requester, BloodType.APositive);

        Assert.That(await _sut.GetCompatibleDonorsForRequestAsync(request.BloodRequestId, requester.Id, false), Is.Empty);
    }

    [Test]
    public async Task Requester_ExcludesUnavailableCooldownAndUnverifiedDonors()
    {
        var requester = AddUser();
        NewDonor(BloodType.ONegative, available: false);
        NewDonor(BloodType.ONegative, lastDonation: new DateOnly(2026, 10, 1));
        NewDonor(BloodType.ONegative, verified: false);
        var good = NewDonor(BloodType.ONegative).Profile;
        var request = AddRequest(requester, BloodType.APositive);

        var match = AssertEx.Single(await _sut.GetCompatibleDonorsForRequestAsync(request.BloodRequestId, requester.Id, false));
        Assert.That(match.DonorProfileId, Is.EqualTo(good.DonorProfileId));
    }

    [Test] // I13
    public async Task Requester_IsNotMatchedWithOwnDonorProfile()
    {
        var (user, _) = NewDonor(BloodType.ONegative);
        var request = AddRequest(user, BloodType.APositive);

        Assert.That(await _sut.GetCompatibleDonorsForRequestAsync(request.BloodRequestId, user.Id, false), Is.Empty);
    }

    [Test]
    public async Task Requester_GetsEmpty_ForUnverifiedRequesterOrClosedOrExpiredRequest()
    {
        NewDonor(BloodType.ONegative);
        var unverified = AddUser(verified: false);
        var verified = AddUser();
        var fromUnverified = AddRequest(unverified, BloodType.APositive);
        var fulfilled = AddRequest(verified, BloodType.APositive, RequestStatus.Fulfilled);
        var expired = AddRequest(verified, BloodType.APositive, deadline: Now.AddHours(-1));

        Assert.That(await _sut.GetCompatibleDonorsForRequestAsync(fromUnverified.BloodRequestId, unverified.Id, false), Is.Empty);
        Assert.That(await _sut.GetCompatibleDonorsForRequestAsync(fulfilled.BloodRequestId, verified.Id, false), Is.Empty);
        Assert.That(await _sut.GetCompatibleDonorsForRequestAsync(expired.BloodRequestId, verified.Id, false), Is.Empty);
    }

    [Test]
    public async Task Requester_NonOwner_IsRejected_ButAdminAndOwnerAreAllowed()
    {
        var requester = AddUser();
        var stranger = AddUser();
        NewDonor(BloodType.ONegative);
        var request = AddRequest(requester, BloodType.APositive);

        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => _sut.GetCompatibleDonorsForRequestAsync(request.BloodRequestId, stranger.Id, false));
        Assert.That(await _sut.GetCompatibleDonorsForRequestAsync(request.BloodRequestId, stranger.Id, true), Has.Exactly(1).Items);
        Assert.That(await _sut.GetCompatibleDonorsForRequestAsync(request.BloodRequestId, requester.Id, false), Has.Exactly(1).Items);
    }

    [Test]
    public async Task Requester_UnknownRequest_Throws()
    {
        await Assert.ThrowsAsync<KeyNotFoundException>(() => _sut.GetCompatibleDonorsForRequestAsync(999, "x", true));
    }

    [Test] // I14 on the requester side
    public async Task Requester_SortsNearestFirst_ThenExactType()
    {
        var requester = AddUser();
        var near = NewDonor(BloodType.OPositive, latOffset: 0.01).Profile;
        var farExact = NewDonor(BloodType.APositive, latOffset: 0.045).Profile;
        var farCompat = NewDonor(BloodType.ONegative, latOffset: 0.045).Profile;
        var request = AddRequest(requester, BloodType.APositive);

        var ids = (await _sut.GetCompatibleDonorsForRequestAsync(request.BloodRequestId, requester.Id, false))
            .Select(m => m.DonorProfileId).ToList();

        Assert.That(ids, Is.EqualTo([near.DonorProfileId, farExact.DonorProfileId, farCompat.DonorProfileId]));
    }

    [Test]
    public async Task Requester_DonorWithoutSharedLocation_IsApproximate()
    {
        var requester = AddUser();
        var user = AddUser(city: MetroManilaCity.Pasig);
        AddDonor(user, BloodType.ONegative);
        var request = AddRequest(requester, BloodType.APositive);

        var match = AssertEx.Single(await _sut.GetCompatibleDonorsForRequestAsync(request.BloodRequestId, requester.Id, false));
        Assert.That(match.IsDistanceApproximate, Is.True);
        Assert.That(match.Explanation, Does.Contain("(approx.)"));
        Assert.That(match.Explanation, Does.EndWith("· Pasig"));
    }

    [Test] // I16
    public async Task Requester_ResultsCarryNoContactOrCoordinates()
    {
        var requester = AddUser();
        var (donor, _) = NewDonor(BloodType.ONegative, name: "Paolo Santos Reyes");
        var request = AddRequest(requester, BloodType.APositive);

        var match = AssertEx.Single(await _sut.GetCompatibleDonorsForRequestAsync(request.BloodRequestId, requester.Id, false));

        Assert.That(match.DonorDisplayName, Is.EqualTo("Paolo R."));
        Assert.That(match.HospitalLatitude, Is.Null);
        Assert.That(match.HospitalLongitude, Is.Null);

        // Nothing in the object graph may contain the donor's phone, e-mail, full name or exact coordinates.
        var dump = string.Join("|", typeof(MatchResultViewModel)
            .GetProperties(BindingFlags.Public | BindingFlags.Instance)
            .Select(p => p.GetValue(match)?.ToString() ?? ""));
        Assert.That(dump, Does.Not.Contain(donor.PhoneNumber!));
        Assert.That(dump, Does.Not.Contain(donor.Email!));
        Assert.That(dump, Does.Not.Contain("Santos"));
        Assert.That(dump, Does.Not.Contain(donor.Latitude!.Value.ToString(System.Globalization.CultureInfo.InvariantCulture)));
        Assert.That(typeof(MatchResultViewModel).GetProperties().Select(p => p.Name).Any(n => n.Contains("Phone") || n.Contains("Email") || n.Contains("DonorLatitude") || n.Contains("DonorLongitude")), Is.False);
    }

    [TestCase("Paolo Reyes", "Paolo R.")]
    [TestCase("  maria  de la  cruz ", "maria C.")]
    [TestCase("Cher", "Cher")]
    [TestCase("", "Donor")]
    public void ShortName_FirstNameAndLastInitial(string full, string expected) =>
        Assert.That(DonorMatchingService.ShortName(full), Is.EqualTo(expected));
}
