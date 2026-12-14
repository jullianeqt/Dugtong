using System.ComponentModel.DataAnnotations;
using Dugtong.Data;
using Dugtong.Models;
using Dugtong.Models.Enums;
using Dugtong.Services;
using Dugtong.ViewModels;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Time.Testing;

namespace Dugtong.Tests.Services;

public sealed class BloodRequestServiceTests : IDisposable
{
    private sealed class StubVerification : IAccountVerificationService
    {
        public HashSet<string> Verified { get; } = ["owner", "other"];
        public Task<bool> IsVerifiedAsync(string userId) => Task.FromResult(Verified.Contains(userId));
        public Task<AccountVerification?> GetLatestAsync(string userId) => throw new NotImplementedException();
        public Task CreatePendingAsync(string userId, BloodType declared, IEnumerable<StoredDocument> docs) => throw new NotImplementedException();
        public Task ApproveAsync(int verificationId, string adminId) => throw new NotImplementedException();
        public Task RejectAsync(int verificationId, string adminId, string remarks) => throw new NotImplementedException();
        public Task ResubmitAsync(string userId, BloodType declared, IEnumerable<StoredDocument> docs) => throw new NotImplementedException();
        public Task RequireReverificationAsync(string userId, BloodType newDeclared, IEnumerable<StoredDocument>? docs = null) => throw new NotImplementedException();
        public IQueryable<ApplicationUser> WhereVerified(IQueryable<ApplicationUser> users) => throw new NotImplementedException();
        public Task AttachDocumentsAsync(string userId, IEnumerable<StoredDocument> docs) => throw new NotImplementedException();
        public Task<VerificationDocument?> FindDocumentForViewerAsync(int documentId, string viewerId, bool isAdmin) => throw new NotImplementedException();
    }

    private readonly SqliteConnection _connection = new("DataSource=:memory:");
    private readonly ApplicationDbContext _db;
    private readonly FakeTimeProvider _clock = new();
    private readonly StubVerification _verification = new();
    private readonly BloodRequestService _sut;

    public BloodRequestServiceTests()
    {
        _connection.Open();
        _db = new ApplicationDbContext(new DbContextOptionsBuilder<ApplicationDbContext>().UseSqlite(_connection).Options);
        _db.Database.EnsureCreated();
        _db.Users.AddRange(NewUser("owner"), NewUser("other"), NewUser("unverified"), NewUser("admin"));
        _db.SaveChanges();
        _clock.SetLocalTimeZone(TimeZoneInfo.CreateCustomTimeZone("PHT", TimeSpan.FromHours(8), "PHT", "PHT"));
        _clock.SetUtcNow(new DateTimeOffset(2026, 11, 25, 12, 0, 0, TimeSpan.Zero));
        _sut = new BloodRequestService(_db, _verification, new DistanceService(), _clock);
    }

    public void Dispose()
    {
        _db.Dispose();
        _connection.Dispose();
    }

    private static ApplicationUser NewUser(string id) => new()
    {
        Id = id, UserName = id, NormalizedUserName = id.ToUpperInvariant(),
        Email = $"{id}@gmail.com", FullName = "Test " + id, AddressLine = "Fake St",
    };

    private BloodRequestViewModel Valid() => new()
    {
        PatientInitials = "J.D.C.",
        BloodType = BloodType.APositive,
        Hospital = "Fake General Hospital",
        City = MetroManilaCity.Makati,
        UnitsNeeded = 2,
        Urgency = Urgency.High,
        Deadline = _sut.Now.AddDays(1),
    };

    private BloodRequest Seed(string owner, RequestStatus status, DateTime deadline, int units = 3)
    {
        var r = new BloodRequest
        {
            RequesterId = owner, PatientInitials = "A.B.", BloodType = BloodType.OPositive, Hospital = "Fake Hospital",
            City = MetroManilaCity.Manila, Latitude = 14.6m, Longitude = 120.98m, UnitsNeeded = units,
            Urgency = Urgency.Normal, Deadline = deadline, Status = status, CreatedAt = _sut.Now,
        };
        _db.BloodRequests.Add(r);
        _db.SaveChanges();
        return r;
    }

    private static List<ValidationResult> Validate(BloodRequestViewModel m)
    {
        var results = new List<ValidationResult>();
        Validator.TryValidateObject(m, new ValidationContext(m), results, validateAllProperties: true);
        return results;
    }

    // ---- New form ----

    [Test]
    public void NewForm_IsABlankForm()
    {
        var vm = _sut.NewForm();

        Assert.That(vm.Hospital, Is.EqualTo(""));
        Assert.That(vm.City, Is.Null);
        Assert.That(vm.Latitude, Is.Null);
    }

    // ---- #30 Create ----

    [Test]
    public async Task Create_Verified_SavesOpenRequestOwnedByCaller()
    {
        var result = await _sut.CreateAsync("owner", Valid());

        Assert.That(result.Succeeded, Is.True);
        var saved = await _db.BloodRequests.SingleAsync();
        Assert.That(saved.RequesterId, Is.EqualTo("owner"));
        Assert.That(saved.Status, Is.EqualTo(RequestStatus.Open));
        Assert.That(saved.CreatedAt, Is.EqualTo(_sut.Now));
    }

    [Test]
    public async Task Create_Unverified_IsRefusedAndNothingSaved()
    {
        var result = await _sut.CreateAsync("unverified", Valid());

        Assert.That(result.Outcome, Is.EqualTo(RequestOutcome.NotVerified));
        Assert.That(_db.BloodRequests, Is.Empty);
    }

    [Test]
    public async Task Create_PastOrCurrentDeadline_IsRejected()
    {
        var vm = Valid();
        vm.Deadline = _sut.Now;

        var result = await _sut.CreateAsync("owner", vm);

        Assert.That(result.Outcome, Is.EqualTo(RequestOutcome.Invalid));
        Assert.That(result.ErrorList.Any(e => e.Field == nameof(vm.Deadline)), Is.True);
        Assert.That(_db.BloodRequests, Is.Empty);
    }

    [TestCase(0)]
    [TestCase(11)]
    public async Task Create_UnitsOutOfRange_IsRejected(int units)
    {
        var vm = Valid();
        vm.UnitsNeeded = units;

        Assert.That((await _sut.CreateAsync("owner", vm)).Outcome, Is.EqualTo(RequestOutcome.Invalid));
        Assert.That(Validate(vm).Any(r => r.MemberNames.Contains(nameof(vm.UnitsNeeded))), Is.True);
    }

    [TestCase("Juan Dela Cruz")]
    [TestCase("J.D.C.X.Y.Z.")]
    [TestCase("12")]
    public void ViewModel_RejectsNonInitials(string text)
    {
        var vm = Valid();
        vm.PatientInitials = text;
        Assert.That(Validate(vm).Any(r => r.MemberNames.Contains(nameof(vm.PatientInitials))), Is.True);
    }

    [TestCase("J.D.C.")]
    [TestCase("JDC")]
    [TestCase("A")]
    public void ViewModel_AcceptsInitials(string text)
    {
        var vm = Valid();
        vm.PatientInitials = text;
        Assert.That(Validate(vm), Is.Empty);
    }

    [Test]
    public async Task Create_NoLocation_UsesCityCentroidAndMarksApproximate()
    {
        await _sut.CreateAsync("owner", Valid());

        var saved = await _db.BloodRequests.SingleAsync();
        var centroid = MetroManilaCities.Centroids[MetroManilaCity.Makati];
        Assert.That(saved.IsLocationApproximate, Is.True);
        Assert.That(saved.Latitude, Is.EqualTo(Math.Round((decimal)centroid.Latitude, 5)));
        Assert.That(saved.Longitude, Is.EqualTo(Math.Round((decimal)centroid.Longitude, 5)));
    }

    [Test]
    public async Task Create_WithPin_StoresPinAsExact()
    {
        var vm = Valid();
        vm.Latitude = 14.55470m;
        vm.Longitude = 121.02440m;

        await _sut.CreateAsync("owner", vm);

        var saved = await _db.BloodRequests.SingleAsync();
        Assert.That(saved.IsLocationApproximate, Is.False);
        Assert.That(saved.Latitude, Is.EqualTo(14.55470m));
        Assert.That(saved.Longitude, Is.EqualTo(121.02440m));
    }

    [TestCase(10.0, 121.0)]   // far south of the box
    [TestCase(14.6, 125.0)]   // far east
    [TestCase(14.34, 120.89)] // just outside west edge
    public async Task Create_OutsideMetroManila_IsRejected(double lat, double lng)
    {
        var vm = Valid();
        vm.Latitude = (decimal)lat;
        vm.Longitude = (decimal)lng;

        var result = await _sut.CreateAsync("owner", vm);

        Assert.That(result.Outcome, Is.EqualTo(RequestOutcome.Invalid));
        Assert.That(_db.BloodRequests, Is.Empty);
    }

    [Test]
    public async Task Create_OnlyOneCoordinate_IsRejected()
    {
        var vm = Valid();
        vm.Latitude = 14.6m;

        Assert.That((await _sut.CreateAsync("owner", vm)).Outcome, Is.EqualTo(RequestOutcome.Invalid));
    }

    [Test]
    public async Task Create_NoPostingLimit_AllowsManyRequests()
    {
        for (var i = 0; i < 5; i++)
            Assert.That((await _sut.CreateAsync("owner", Valid())).Succeeded, Is.True);

        Assert.That(await _db.BloodRequests.CountAsync(), Is.EqualTo(5));
    }

    // ---- #32 Edit / cancel ----

    [Test]
    public async Task Edit_Owner_UpdatesOpenRequest()
    {
        var id = (await _sut.CreateAsync("owner", Valid())).BloodRequestId!.Value;
        var vm = Valid();
        vm.Hospital = "Another Fake Hospital";
        vm.UnitsNeeded = 4;

        var result = await _sut.UpdateAsync("owner", id, vm);

        Assert.That(result.Succeeded, Is.True);
        var saved = await _db.BloodRequests.SingleAsync();
        Assert.That(saved.Hospital, Is.EqualTo("Another Fake Hospital"));
        Assert.That(saved.UnitsNeeded, Is.EqualTo(4));
    }

    [Test]
    public async Task Edit_NonOwner_GetsNotFoundAndNothingChanges()
    {
        var id = (await _sut.CreateAsync("owner", Valid())).BloodRequestId!.Value;
        var vm = Valid();
        vm.Hospital = "Hijacked";

        Assert.That(await _sut.GetForEditAsync("other", id), Is.Null);
        Assert.That((await _sut.UpdateAsync("other", id, vm)).Outcome, Is.EqualTo(RequestOutcome.NotFound));
        Assert.That((await _db.BloodRequests.SingleAsync()).Hospital, Is.EqualTo("Fake General Hospital"));
    }

    [TestCase(RequestStatus.Matched)]
    [TestCase(RequestStatus.Fulfilled)]
    [TestCase(RequestStatus.Expired)]
    [TestCase(RequestStatus.Removed)]
    public async Task Edit_NotOpen_IsRefused(RequestStatus status)
    {
        var r = Seed("owner", status, _sut.Now.AddDays(1));

        Assert.That(await _sut.GetForEditAsync("owner", r.BloodRequestId), Is.Null);
        Assert.That((await _sut.UpdateAsync("owner", r.BloodRequestId, Valid())).Outcome, Is.EqualTo(RequestOutcome.InvalidState));
    }

    [Test]
    public async Task Edit_OpenButPastDeadline_BecomesExpiredAndIsRefused()
    {
        var r = Seed("owner", RequestStatus.Open, _sut.Now.AddMinutes(-5));

        Assert.That((await _sut.UpdateAsync("owner", r.BloodRequestId, Valid())).Outcome, Is.EqualTo(RequestOutcome.InvalidState));
        Assert.That((await _db.BloodRequests.SingleAsync()).Status, Is.EqualTo(RequestStatus.Expired));
    }

    [Test]
    public async Task Edit_UnverifiedOwner_IsRefused()
    {
        var r = Seed("owner", RequestStatus.Open, _sut.Now.AddDays(1));
        _verification.Verified.Remove("owner");

        Assert.That((await _sut.UpdateAsync("owner", r.BloodRequestId, Valid())).Outcome, Is.EqualTo(RequestOutcome.NotVerified));
    }

    [Test]
    public async Task Edit_InvalidInput_IsRejected()
    {
        var r = Seed("owner", RequestStatus.Open, _sut.Now.AddDays(1));
        var vm = Valid();
        vm.Deadline = _sut.Now.AddDays(-1);

        Assert.That((await _sut.UpdateAsync("owner", r.BloodRequestId, vm)).Outcome, Is.EqualTo(RequestOutcome.Invalid));
    }

    [Test]
    public async Task Edit_Form_ShowsNoPinForApproximateLocation()
    {
        var id = (await _sut.CreateAsync("owner", Valid())).BloodRequestId!.Value;

        var form = await _sut.GetForEditAsync("owner", id);

        Assert.That(form, Is.Not.Null);
        Assert.That(form.Latitude, Is.Null);
        Assert.That(form.Longitude, Is.Null);
    }

    [Test]
    public async Task Cancel_OwnerOpen_BecomesRemoved()
    {
        var r = Seed("owner", RequestStatus.Open, _sut.Now.AddDays(1));

        Assert.That((await _sut.CancelAsync("owner", r.BloodRequestId)).Succeeded, Is.True);
        Assert.That((await _db.BloodRequests.SingleAsync()).Status, Is.EqualTo(RequestStatus.Removed));
    }

    [Test]
    public async Task Cancel_NonOwner_GetsNotFound()
    {
        var r = Seed("owner", RequestStatus.Open, _sut.Now.AddDays(1));

        Assert.That((await _sut.CancelAsync("other", r.BloodRequestId)).Outcome, Is.EqualTo(RequestOutcome.NotFound));
        Assert.That((await _db.BloodRequests.SingleAsync()).Status, Is.EqualTo(RequestStatus.Open));
    }

    [Test]
    public async Task Cancel_Matched_RemovesRequest_AndReleasesLiveDonorsButKeepsCompleted()
    {
        var r = Seed("owner", RequestStatus.Matched, _sut.Now.AddDays(1));
        var accepted = AddResponse(r.BloodRequestId, "d1", ResponseStatus.Accepted);
        var completed = AddResponse(r.BloodRequestId, "d2", ResponseStatus.Completed);

        Assert.That((await _sut.CancelAsync("owner", r.BloodRequestId)).Outcome, Is.EqualTo(RequestOutcome.Success));

        _db.ChangeTracker.Clear();
        Assert.That((await _db.BloodRequests.SingleAsync()).Status, Is.EqualTo(RequestStatus.Removed));
        Assert.That((await _db.DonationResponses.FindAsync(accepted))!.ResponseStatus, Is.EqualTo(ResponseStatus.Cancelled));
        Assert.That((await _db.DonationResponses.FindAsync(completed))!.ResponseStatus, Is.EqualTo(ResponseStatus.Completed));
    }

    [TestCase(RequestStatus.Fulfilled)]
    [TestCase(RequestStatus.Removed)]
    public async Task Cancel_ClosedRequest_IsRefused(RequestStatus status)
    {
        var r = Seed("owner", status, _sut.Now.AddDays(1));

        Assert.That((await _sut.CancelAsync("owner", r.BloodRequestId)).Outcome, Is.EqualTo(RequestOutcome.InvalidState));
    }

    private int AddResponse(int requestId, string donorId, ResponseStatus status)
    {
        var user = NewUser(donorId);
        _db.Users.Add(user);
        var profile = new DonorProfile { UserId = user.Id, BloodType = BloodType.OPositive };
        _db.DonorProfiles.Add(profile);
        _db.SaveChanges();
        var response = new DonationResponse
        {
            DonorProfileId = profile.DonorProfileId, BloodRequestId = requestId,
            ResponseStatus = status, ResponseDate = _sut.Now,
        };
        _db.DonationResponses.Add(response);
        _db.SaveChanges();
        return response.DonationResponseId;
    }

    // ---- UTC storage regressions ----

    private void SetUtc(int y, int mo, int d, int h, int mi = 0) =>
        _clock.SetUtcNow(new DateTimeOffset(y, mo, d, h, mi, 0, TimeSpan.Zero));

    [Test]
    public async Task DeadlinePassedOneHourAgoUtc_IsNotOpenAtManila8Am()
    {
        SetUtc(2026, 11, 26, 0);                       // 8:00 AM in Manila
        var past = Seed("owner", RequestStatus.Open, _sut.Now.AddHours(-1));
        var future = Seed("owner", RequestStatus.Open, _sut.Now.AddHours(1));

        var open = await _sut.WhereOpen(_db.BloodRequests).Select(r => r.BloodRequestId).ToListAsync();

        Assert.That(open, Does.Not.Contain(past.BloodRequestId));
        Assert.That(open, Does.Contain(future.BloodRequestId));
    }

    [Test]
    public async Task ManilaDeadline_IsStoredAsUtc_AndRoundTripsOnEdit()
    {
        var vm = Valid();
        vm.Deadline = new DateTime(2026, 11, 26, 10, 0, 0);   // typed by the user in Manila time

        var created = await _sut.CreateAsync("owner", vm);

        Assert.That(created.Succeeded, Is.True);
        var saved = await _db.BloodRequests.SingleAsync();
        Assert.That(saved.Deadline, Is.EqualTo(new DateTime(2026, 11, 26, 2, 0, 0)));
        Assert.That(saved.CreatedAt, Is.EqualTo(_sut.Now));

        var form = await _sut.GetForEditAsync("owner", saved.BloodRequestId);
        Assert.That(form!.Deadline, Is.EqualTo(new DateTime(2026, 11, 26, 10, 0, 0)));

        Assert.That((await _sut.UpdateAsync("owner", saved.BloodRequestId, form)).Succeeded, Is.True);
        _db.ChangeTracker.Clear();
        Assert.That((await _db.BloodRequests.SingleAsync()).Deadline, Is.EqualTo(new DateTime(2026, 11, 26, 2, 0, 0)));
    }

    [Test]
    public async Task Create_DeadlineValidationComparesInUtc()
    {
        SetUtc(2026, 11, 25, 12);                      // 8:00 PM in Manila
        var vm = Valid();
        vm.Deadline = new DateTime(2026, 11, 25, 19, 0, 0);   // 7 PM Manila = 11:00 UTC, already past

        var result = await _sut.CreateAsync("owner", vm);

        Assert.That(result.Outcome, Is.EqualTo(RequestOutcome.Invalid));
    }

    [Test]
    public async Task Expiry_FlipsAtTheExactUtcInstant()
    {
        var r = Seed("owner", RequestStatus.Open, new DateTime(2026, 11, 26, 2, 0, 0));

        SetUtc(2026, 11, 26, 1, 59);
        Assert.That(await _sut.ApplyExpiryAsync(await _db.BloodRequests.ToListAsync()), Is.EqualTo(0));
        Assert.That(await _sut.WhereOpen(_db.BloodRequests).ToListAsync(), Has.Exactly(1).Items);

        SetUtc(2026, 11, 26, 2, 0);                    // Deadline <= now
        Assert.That(await _sut.WhereOpen(_db.BloodRequests).ToListAsync(), Is.Empty);
        Assert.That(await _sut.ApplyExpiryAsync(await _db.BloodRequests.ToListAsync()), Is.EqualTo(1));
        Assert.That((await _db.BloodRequests.FindAsync(r.BloodRequestId))!.Status, Is.EqualTo(RequestStatus.Expired));
    }

    // ---- #33 Expiry, fulfil, units ----

    [Test]
    public async Task ApplyExpiry_PastDeadlineOpenAndMatched_BecomeExpired()
    {
        var open = Seed("owner", RequestStatus.Open, _sut.Now.AddMinutes(-1));
        var matched = Seed("owner", RequestStatus.Matched, _sut.Now);
        var future = Seed("owner", RequestStatus.Open, _sut.Now.AddHours(1));
        var fulfilled = Seed("owner", RequestStatus.Fulfilled, _sut.Now.AddDays(-1));

        var changed = await _sut.ApplyExpiryAsync(await _db.BloodRequests.ToListAsync());

        Assert.That(changed, Is.EqualTo(2));
        _db.ChangeTracker.Clear();
        Assert.That((await _db.BloodRequests.FindAsync(open.BloodRequestId))!.Status, Is.EqualTo(RequestStatus.Expired));
        Assert.That((await _db.BloodRequests.FindAsync(matched.BloodRequestId))!.Status, Is.EqualTo(RequestStatus.Expired));
        Assert.That((await _db.BloodRequests.FindAsync(future.BloodRequestId))!.Status, Is.EqualTo(RequestStatus.Open));
        Assert.That((await _db.BloodRequests.FindAsync(fulfilled.BloodRequestId))!.Status, Is.EqualTo(RequestStatus.Fulfilled));
    }

    [Test]
    public async Task WhereOpen_ExcludesExpiredPastDeadlineAndClosedStatuses()
    {
        var good = Seed("owner", RequestStatus.Open, _sut.Now.AddHours(1));
        var matched = Seed("owner", RequestStatus.Matched, _sut.Now.AddHours(1));
        Seed("owner", RequestStatus.Open, _sut.Now.AddMinutes(-1)); // stored Open but already past deadline
        Seed("owner", RequestStatus.Expired, _sut.Now.AddHours(1));
        Seed("owner", RequestStatus.Fulfilled, _sut.Now.AddHours(1));
        Seed("owner", RequestStatus.Removed, _sut.Now.AddHours(1));

        var ids = await _sut.WhereOpen(_db.BloodRequests).Select(r => r.BloodRequestId).ToListAsync();

        Assert.That(ids.Order().ToList(), Is.EqualTo([good.BloodRequestId, matched.BloodRequestId]));
    }

    [Test]
    public async Task Fulfil_Owner_FromOpenAndMatched()
    {
        var open = Seed("owner", RequestStatus.Open, _sut.Now.AddDays(1));
        var matched = Seed("owner", RequestStatus.Matched, _sut.Now.AddDays(1));

        Assert.That((await _sut.FulfilAsync("owner", false, open.BloodRequestId)).Succeeded, Is.True);
        Assert.That((await _sut.FulfilAsync("owner", false, matched.BloodRequestId)).Succeeded, Is.True);
        AssertEx.All(await _db.BloodRequests.ToListAsync(), r => Assert.That(r.Status, Is.EqualTo(RequestStatus.Fulfilled)));
    }

    [Test]
    public async Task Fulfil_Admin_CanFulfilAnyRequest()
    {
        var r = Seed("owner", RequestStatus.Matched, _sut.Now.AddDays(1));

        Assert.That((await _sut.FulfilAsync("admin", true, r.BloodRequestId)).Succeeded, Is.True);
    }

    [Test]
    public async Task Fulfil_NonOwnerNonAdmin_GetsNotFound()
    {
        var r = Seed("owner", RequestStatus.Open, _sut.Now.AddDays(1));

        Assert.That((await _sut.FulfilAsync("other", false, r.BloodRequestId)).Outcome, Is.EqualTo(RequestOutcome.NotFound));
        Assert.That((await _db.BloodRequests.SingleAsync()).Status, Is.EqualTo(RequestStatus.Open));
    }

    [TestCase(RequestStatus.Fulfilled)]
    [TestCase(RequestStatus.Removed)]
    public async Task Fulfil_ClosedRequest_IsRefused(RequestStatus status)
    {
        var r = Seed("owner", status, _sut.Now.AddDays(1));

        Assert.That((await _sut.FulfilAsync("owner", false, r.BloodRequestId)).Outcome, Is.EqualTo(RequestOutcome.InvalidState));
    }

    [Test]
    public async Task Fulfil_PastDeadline_IsAllowed_UnitsCanArriveAfterTheDeadline()
    {
        var r = Seed("owner", RequestStatus.Open, _sut.Now.AddMinutes(-1));
        AddResponse(r.BloodRequestId, "d1", ResponseStatus.Completed);

        Assert.That((await _sut.FulfilAsync("owner", false, r.BloodRequestId)).Outcome, Is.EqualTo(RequestOutcome.Success));
        Assert.That((await _db.BloodRequests.SingleAsync()).Status, Is.EqualTo(RequestStatus.Fulfilled));
    }

    [Test]
    public async Task Fulfil_WithAcceptedDonorNotYetCompleted_IsRefused()
    {
        var r = Seed("owner", RequestStatus.Matched, _sut.Now.AddDays(1));
        AddResponse(r.BloodRequestId, "d1", ResponseStatus.Accepted);

        Assert.That((await _sut.FulfilAsync("owner", false, r.BloodRequestId)).Outcome, Is.EqualTo(RequestOutcome.PendingDonations));
        Assert.That((await _db.BloodRequests.SingleAsync()).Status, Is.EqualTo(RequestStatus.Matched));
    }

    [Test]
    public async Task Dashboard_ShowsCompletedUnitsAndSplitsActiveFromClosed()
    {
        var active = Seed("owner", RequestStatus.Matched, _sut.Now.AddDays(1), units: 3);
        Seed("owner", RequestStatus.Open, _sut.Now.AddMinutes(-1));
        Seed("owner", RequestStatus.Fulfilled, _sut.Now.AddDays(1));
        Seed("other", RequestStatus.Open, _sut.Now.AddDays(1));

        for (var i = 0; i < 4; i++)
        {
            var donorUser = NewUser($"donor{i}");
            _db.Users.Add(donorUser);
            _db.DonorProfiles.Add(new DonorProfile { UserId = donorUser.Id, BloodType = BloodType.OPositive });
        }
        _db.SaveChanges();
        var profiles = _db.DonorProfiles.OrderBy(p => p.DonorProfileId).ToList();
        var statuses = new[] { ResponseStatus.Completed, ResponseStatus.Completed, ResponseStatus.Accepted, ResponseStatus.Cancelled };
        for (var i = 0; i < 4; i++)
        {
            _db.DonationResponses.Add(new DonationResponse
            {
                DonorProfileId = profiles[i].DonorProfileId, BloodRequestId = active.BloodRequestId,
                ResponseStatus = statuses[i], ResponseDate = _sut.Now,
            });
        }
        _db.SaveChanges();

        var vm = await _sut.GetRequesterDashboardAsync("owner");

        var item = AssertEx.Single(vm.Active);
        Assert.That(item.CompletedUnits, Is.EqualTo(2));
        Assert.That(item.UnitsNeeded, Is.EqualTo(3));
        Assert.That(vm.Closed.Count, Is.EqualTo(2));
        Assert.That(vm.Closed.Any(c => c.Status == RequestStatus.Expired), Is.True);
        Assert.That(vm.Closed.Any(c => c.Status == RequestStatus.Fulfilled), Is.True);
    }
}
