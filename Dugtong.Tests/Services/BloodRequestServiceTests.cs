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

    // ---- New form prefill (hospital finder) ----

    [Fact]
    public void NewForm_Prefill_ValidValues_AreUsed()
    {
        var vm = _sut.NewForm("  Fake Medical Center  ", 14.5547m, 121.0244m, "Makati");

        Assert.Equal("Fake Medical Center", vm.Hospital);
        Assert.Equal(14.5547m, vm.Latitude);
        Assert.Equal(121.0244m, vm.Longitude);
        Assert.Equal(MetroManilaCity.Makati, vm.City);
        Assert.Equal(_sut.NewForm().Deadline, vm.Deadline);
    }

    [Theory]
    [InlineData("quezoncity", MetroManilaCity.QuezonCity)]
    [InlineData("1", MetroManilaCity.LasPinas)]
    public void NewForm_Prefill_CityByNameOrNumber(string city, MetroManilaCity expected) =>
        Assert.Equal(expected, _sut.NewForm(null, null, null, city).City);

    [Theory]
    [InlineData("Cebu")]
    [InlineData("99")]
    [InlineData("-1")]
    [InlineData("   ")]
    public void NewForm_Prefill_InvalidCity_IsIgnored(string city) =>
        Assert.Null(_sut.NewForm(null, null, null, city).City);

    [Theory]
    [InlineData(10.3157, 123.8854)]   // Cebu: outside Metro Manila
    [InlineData(14.20, 121.00)]       // just south of the bounds
    [InlineData(14.55, 121.50)]       // east of the bounds
    public void NewForm_Prefill_PinOutsideMetroManila_IsIgnored(double lat, double lng)
    {
        var vm = _sut.NewForm("Fake Hospital", (decimal)lat, (decimal)lng, "Makati");

        Assert.Null(vm.Latitude);
        Assert.Null(vm.Longitude);
        Assert.Equal(MetroManilaCity.Makati, vm.City);
    }

    [Fact]
    public void NewForm_Prefill_HalfAPin_IsIgnored()
    {
        Assert.Null(_sut.NewForm(null, 14.55m, null, null).Latitude);
        Assert.Null(_sut.NewForm(null, null, 121.02m, null).Longitude);
    }

    [Fact]
    public void NewForm_Prefill_LongHospitalName_IsCutToMaxLength()
    {
        var vm = _sut.NewForm(new string('H', 400), null, null, null);

        Assert.Equal(BloodRequestViewModel.HospitalMaxLength, vm.Hospital.Length);
    }

    [Fact]
    public void NewForm_Prefill_NothingGiven_IsABlankForm()
    {
        var vm = _sut.NewForm(null, null, null, null);

        Assert.Equal("", vm.Hospital);
        Assert.Null(vm.City);
        Assert.Null(vm.Latitude);
    }

    // ---- #30 Create ----

    [Fact]
    public async Task Create_Verified_SavesOpenRequestOwnedByCaller()
    {
        var result = await _sut.CreateAsync("owner", Valid());

        Assert.True(result.Succeeded);
        var saved = await _db.BloodRequests.SingleAsync();
        Assert.Equal("owner", saved.RequesterId);
        Assert.Equal(RequestStatus.Open, saved.Status);
        Assert.Equal(_sut.Now, saved.CreatedAt);
    }

    [Fact]
    public async Task Create_Unverified_IsRefusedAndNothingSaved()
    {
        var result = await _sut.CreateAsync("unverified", Valid());

        Assert.Equal(RequestOutcome.NotVerified, result.Outcome);
        Assert.Empty(_db.BloodRequests);
    }

    [Fact]
    public async Task Create_PastOrCurrentDeadline_IsRejected()
    {
        var vm = Valid();
        vm.Deadline = _sut.Now;

        var result = await _sut.CreateAsync("owner", vm);

        Assert.Equal(RequestOutcome.Invalid, result.Outcome);
        Assert.Contains(result.ErrorList, e => e.Field == nameof(vm.Deadline));
        Assert.Empty(_db.BloodRequests);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(11)]
    public async Task Create_UnitsOutOfRange_IsRejected(int units)
    {
        var vm = Valid();
        vm.UnitsNeeded = units;

        Assert.Equal(RequestOutcome.Invalid, (await _sut.CreateAsync("owner", vm)).Outcome);
        Assert.Contains(Validate(vm), r => r.MemberNames.Contains(nameof(vm.UnitsNeeded)));
    }

    [Theory]
    [InlineData("Juan Dela Cruz")]
    [InlineData("J.D.C.X.Y.Z.")]
    [InlineData("12")]
    public void ViewModel_RejectsNonInitials(string text)
    {
        var vm = Valid();
        vm.PatientInitials = text;
        Assert.Contains(Validate(vm), r => r.MemberNames.Contains(nameof(vm.PatientInitials)));
    }

    [Theory]
    [InlineData("J.D.C.")]
    [InlineData("JDC")]
    [InlineData("A")]
    public void ViewModel_AcceptsInitials(string text)
    {
        var vm = Valid();
        vm.PatientInitials = text;
        Assert.Empty(Validate(vm));
    }

    [Fact]
    public async Task Create_NoLocation_UsesCityCentroidAndMarksApproximate()
    {
        await _sut.CreateAsync("owner", Valid());

        var saved = await _db.BloodRequests.SingleAsync();
        var centroid = MetroManilaCities.Centroids[MetroManilaCity.Makati];
        Assert.True(saved.IsLocationApproximate);
        Assert.Equal(Math.Round((decimal)centroid.Latitude, 5), saved.Latitude);
        Assert.Equal(Math.Round((decimal)centroid.Longitude, 5), saved.Longitude);
    }

    [Fact]
    public async Task Create_WithPin_StoresPinAsExact()
    {
        var vm = Valid();
        vm.Latitude = 14.55470m;
        vm.Longitude = 121.02440m;

        await _sut.CreateAsync("owner", vm);

        var saved = await _db.BloodRequests.SingleAsync();
        Assert.False(saved.IsLocationApproximate);
        Assert.Equal(14.55470m, saved.Latitude);
        Assert.Equal(121.02440m, saved.Longitude);
    }

    [Theory]
    [InlineData(10.0, 121.0)]   // far south of the box
    [InlineData(14.6, 125.0)]   // far east
    [InlineData(14.34, 120.89)] // just outside west edge
    public async Task Create_OutsideMetroManila_IsRejected(double lat, double lng)
    {
        var vm = Valid();
        vm.Latitude = (decimal)lat;
        vm.Longitude = (decimal)lng;

        var result = await _sut.CreateAsync("owner", vm);

        Assert.Equal(RequestOutcome.Invalid, result.Outcome);
        Assert.Empty(_db.BloodRequests);
    }

    [Fact]
    public async Task Create_OnlyOneCoordinate_IsRejected()
    {
        var vm = Valid();
        vm.Latitude = 14.6m;

        Assert.Equal(RequestOutcome.Invalid, (await _sut.CreateAsync("owner", vm)).Outcome);
    }

    [Fact]
    public async Task Create_NoPostingLimit_AllowsManyRequests()
    {
        for (var i = 0; i < 5; i++)
            Assert.True((await _sut.CreateAsync("owner", Valid())).Succeeded);

        Assert.Equal(5, await _db.BloodRequests.CountAsync());
    }

    // ---- #32 Edit / cancel ----

    [Fact]
    public async Task Edit_Owner_UpdatesOpenRequest()
    {
        var id = (await _sut.CreateAsync("owner", Valid())).BloodRequestId!.Value;
        var vm = Valid();
        vm.Hospital = "Another Fake Hospital";
        vm.UnitsNeeded = 4;

        var result = await _sut.UpdateAsync("owner", id, vm);

        Assert.True(result.Succeeded);
        var saved = await _db.BloodRequests.SingleAsync();
        Assert.Equal("Another Fake Hospital", saved.Hospital);
        Assert.Equal(4, saved.UnitsNeeded);
    }

    [Fact]
    public async Task Edit_NonOwner_GetsNotFoundAndNothingChanges()
    {
        var id = (await _sut.CreateAsync("owner", Valid())).BloodRequestId!.Value;
        var vm = Valid();
        vm.Hospital = "Hijacked";

        Assert.Null(await _sut.GetForEditAsync("other", id));
        Assert.Equal(RequestOutcome.NotFound, (await _sut.UpdateAsync("other", id, vm)).Outcome);
        Assert.Equal("Fake General Hospital", (await _db.BloodRequests.SingleAsync()).Hospital);
    }

    [Theory]
    [InlineData(RequestStatus.Matched)]
    [InlineData(RequestStatus.Fulfilled)]
    [InlineData(RequestStatus.Expired)]
    [InlineData(RequestStatus.Removed)]
    public async Task Edit_NotOpen_IsRefused(RequestStatus status)
    {
        var r = Seed("owner", status, _sut.Now.AddDays(1));

        Assert.Null(await _sut.GetForEditAsync("owner", r.BloodRequestId));
        Assert.Equal(RequestOutcome.InvalidState, (await _sut.UpdateAsync("owner", r.BloodRequestId, Valid())).Outcome);
    }

    [Fact]
    public async Task Edit_OpenButPastDeadline_BecomesExpiredAndIsRefused()
    {
        var r = Seed("owner", RequestStatus.Open, _sut.Now.AddMinutes(-5));

        Assert.Equal(RequestOutcome.InvalidState, (await _sut.UpdateAsync("owner", r.BloodRequestId, Valid())).Outcome);
        Assert.Equal(RequestStatus.Expired, (await _db.BloodRequests.SingleAsync()).Status);
    }

    [Fact]
    public async Task Edit_UnverifiedOwner_IsRefused()
    {
        var r = Seed("owner", RequestStatus.Open, _sut.Now.AddDays(1));
        _verification.Verified.Remove("owner");

        Assert.Equal(RequestOutcome.NotVerified, (await _sut.UpdateAsync("owner", r.BloodRequestId, Valid())).Outcome);
    }

    [Fact]
    public async Task Edit_InvalidInput_IsRejected()
    {
        var r = Seed("owner", RequestStatus.Open, _sut.Now.AddDays(1));
        var vm = Valid();
        vm.Deadline = _sut.Now.AddDays(-1);

        Assert.Equal(RequestOutcome.Invalid, (await _sut.UpdateAsync("owner", r.BloodRequestId, vm)).Outcome);
    }

    [Fact]
    public async Task Edit_Form_ShowsNoPinForApproximateLocation()
    {
        var id = (await _sut.CreateAsync("owner", Valid())).BloodRequestId!.Value;

        var form = await _sut.GetForEditAsync("owner", id);

        Assert.NotNull(form);
        Assert.Null(form.Latitude);
        Assert.Null(form.Longitude);
    }

    [Fact]
    public async Task Cancel_OwnerOpen_BecomesRemoved()
    {
        var r = Seed("owner", RequestStatus.Open, _sut.Now.AddDays(1));

        Assert.True((await _sut.CancelAsync("owner", r.BloodRequestId)).Succeeded);
        Assert.Equal(RequestStatus.Removed, (await _db.BloodRequests.SingleAsync()).Status);
    }

    [Fact]
    public async Task Cancel_NonOwner_GetsNotFound()
    {
        var r = Seed("owner", RequestStatus.Open, _sut.Now.AddDays(1));

        Assert.Equal(RequestOutcome.NotFound, (await _sut.CancelAsync("other", r.BloodRequestId)).Outcome);
        Assert.Equal(RequestStatus.Open, (await _db.BloodRequests.SingleAsync()).Status);
    }

    [Fact]
    public async Task Cancel_Matched_IsRefused()
    {
        var r = Seed("owner", RequestStatus.Matched, _sut.Now.AddDays(1));

        Assert.Equal(RequestOutcome.InvalidState, (await _sut.CancelAsync("owner", r.BloodRequestId)).Outcome);
        Assert.Equal(RequestStatus.Matched, (await _db.BloodRequests.SingleAsync()).Status);
    }

    // ---- UTC storage regressions ----

    private void SetUtc(int y, int mo, int d, int h, int mi = 0) =>
        _clock.SetUtcNow(new DateTimeOffset(y, mo, d, h, mi, 0, TimeSpan.Zero));

    [Fact]
    public async Task DeadlinePassedOneHourAgoUtc_IsNotOpenAtManila8Am()
    {
        SetUtc(2026, 11, 26, 0);                       // 8:00 AM in Manila
        var past = Seed("owner", RequestStatus.Open, _sut.Now.AddHours(-1));
        var future = Seed("owner", RequestStatus.Open, _sut.Now.AddHours(1));

        var open = await _sut.WhereOpen(_db.BloodRequests).Select(r => r.BloodRequestId).ToListAsync();

        Assert.DoesNotContain(past.BloodRequestId, open);
        Assert.Contains(future.BloodRequestId, open);
    }

    [Fact]
    public async Task ManilaDeadline_IsStoredAsUtc_AndRoundTripsOnEdit()
    {
        var vm = Valid();
        vm.Deadline = new DateTime(2026, 11, 26, 10, 0, 0);   // typed by the user in Manila time

        var created = await _sut.CreateAsync("owner", vm);

        Assert.True(created.Succeeded);
        var saved = await _db.BloodRequests.SingleAsync();
        Assert.Equal(new DateTime(2026, 11, 26, 2, 0, 0), saved.Deadline);
        Assert.Equal(_sut.Now, saved.CreatedAt);

        var form = await _sut.GetForEditAsync("owner", saved.BloodRequestId);
        Assert.Equal(new DateTime(2026, 11, 26, 10, 0, 0), form!.Deadline);

        Assert.True((await _sut.UpdateAsync("owner", saved.BloodRequestId, form)).Succeeded);
        _db.ChangeTracker.Clear();
        Assert.Equal(new DateTime(2026, 11, 26, 2, 0, 0), (await _db.BloodRequests.SingleAsync()).Deadline);
    }

    [Fact]
    public async Task Create_DeadlineValidationComparesInUtc()
    {
        SetUtc(2026, 11, 25, 12);                      // 8:00 PM in Manila
        var vm = Valid();
        vm.Deadline = new DateTime(2026, 11, 25, 19, 0, 0);   // 7 PM Manila = 11:00 UTC, already past

        var result = await _sut.CreateAsync("owner", vm);

        Assert.Equal(RequestOutcome.Invalid, result.Outcome);
    }

    [Fact]
    public async Task Expiry_FlipsAtTheExactUtcInstant()
    {
        var r = Seed("owner", RequestStatus.Open, new DateTime(2026, 11, 26, 2, 0, 0));

        SetUtc(2026, 11, 26, 1, 59);
        Assert.Equal(0, await _sut.ApplyExpiryAsync(await _db.BloodRequests.ToListAsync()));
        Assert.Single(await _sut.WhereOpen(_db.BloodRequests).ToListAsync());

        SetUtc(2026, 11, 26, 2, 0);                    // Deadline <= now
        Assert.Empty(await _sut.WhereOpen(_db.BloodRequests).ToListAsync());
        Assert.Equal(1, await _sut.ApplyExpiryAsync(await _db.BloodRequests.ToListAsync()));
        Assert.Equal(RequestStatus.Expired, (await _db.BloodRequests.FindAsync(r.BloodRequestId))!.Status);
    }

    // ---- #33 Expiry, fulfil, units ----

    [Fact]
    public async Task ApplyExpiry_PastDeadlineOpenAndMatched_BecomeExpired()
    {
        var open = Seed("owner", RequestStatus.Open, _sut.Now.AddMinutes(-1));
        var matched = Seed("owner", RequestStatus.Matched, _sut.Now);
        var future = Seed("owner", RequestStatus.Open, _sut.Now.AddHours(1));
        var fulfilled = Seed("owner", RequestStatus.Fulfilled, _sut.Now.AddDays(-1));

        var changed = await _sut.ApplyExpiryAsync(await _db.BloodRequests.ToListAsync());

        Assert.Equal(2, changed);
        _db.ChangeTracker.Clear();
        Assert.Equal(RequestStatus.Expired, (await _db.BloodRequests.FindAsync(open.BloodRequestId))!.Status);
        Assert.Equal(RequestStatus.Expired, (await _db.BloodRequests.FindAsync(matched.BloodRequestId))!.Status);
        Assert.Equal(RequestStatus.Open, (await _db.BloodRequests.FindAsync(future.BloodRequestId))!.Status);
        Assert.Equal(RequestStatus.Fulfilled, (await _db.BloodRequests.FindAsync(fulfilled.BloodRequestId))!.Status);
    }

    [Fact]
    public async Task WhereOpen_ExcludesExpiredPastDeadlineAndClosedStatuses()
    {
        var good = Seed("owner", RequestStatus.Open, _sut.Now.AddHours(1));
        var matched = Seed("owner", RequestStatus.Matched, _sut.Now.AddHours(1));
        Seed("owner", RequestStatus.Open, _sut.Now.AddMinutes(-1)); // stored Open but already past deadline
        Seed("owner", RequestStatus.Expired, _sut.Now.AddHours(1));
        Seed("owner", RequestStatus.Fulfilled, _sut.Now.AddHours(1));
        Seed("owner", RequestStatus.Removed, _sut.Now.AddHours(1));

        var ids = await _sut.WhereOpen(_db.BloodRequests).Select(r => r.BloodRequestId).ToListAsync();

        Assert.Equal([good.BloodRequestId, matched.BloodRequestId], ids.Order().ToList());
    }

    [Fact]
    public async Task Fulfil_Owner_FromOpenAndMatched()
    {
        var open = Seed("owner", RequestStatus.Open, _sut.Now.AddDays(1));
        var matched = Seed("owner", RequestStatus.Matched, _sut.Now.AddDays(1));

        Assert.True((await _sut.FulfilAsync("owner", false, open.BloodRequestId)).Succeeded);
        Assert.True((await _sut.FulfilAsync("owner", false, matched.BloodRequestId)).Succeeded);
        Assert.All(await _db.BloodRequests.ToListAsync(), r => Assert.Equal(RequestStatus.Fulfilled, r.Status));
    }

    [Fact]
    public async Task Fulfil_Admin_CanFulfilAnyRequest()
    {
        var r = Seed("owner", RequestStatus.Matched, _sut.Now.AddDays(1));

        Assert.True((await _sut.FulfilAsync("admin", true, r.BloodRequestId)).Succeeded);
    }

    [Fact]
    public async Task Fulfil_NonOwnerNonAdmin_GetsNotFound()
    {
        var r = Seed("owner", RequestStatus.Open, _sut.Now.AddDays(1));

        Assert.Equal(RequestOutcome.NotFound, (await _sut.FulfilAsync("other", false, r.BloodRequestId)).Outcome);
        Assert.Equal(RequestStatus.Open, (await _db.BloodRequests.SingleAsync()).Status);
    }

    [Theory]
    [InlineData(RequestStatus.Fulfilled)]
    [InlineData(RequestStatus.Removed)]
    [InlineData(RequestStatus.Expired)]
    public async Task Fulfil_ClosedRequest_IsRefused(RequestStatus status)
    {
        var r = Seed("owner", status, _sut.Now.AddDays(1));

        Assert.Equal(RequestOutcome.InvalidState, (await _sut.FulfilAsync("owner", false, r.BloodRequestId)).Outcome);
    }

    [Fact]
    public async Task Fulfil_PastDeadline_IsExpiredNotFulfilled()
    {
        var r = Seed("owner", RequestStatus.Open, _sut.Now.AddMinutes(-1));

        Assert.Equal(RequestOutcome.InvalidState, (await _sut.FulfilAsync("owner", false, r.BloodRequestId)).Outcome);
        Assert.Equal(RequestStatus.Expired, (await _db.BloodRequests.SingleAsync()).Status);
    }

    [Fact]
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

        var item = Assert.Single(vm.Active);
        Assert.Equal(2, item.CompletedUnits);
        Assert.Equal(3, item.UnitsNeeded);
        Assert.Equal(2, vm.Closed.Count);
        Assert.Contains(vm.Closed, c => c.Status == RequestStatus.Expired);
        Assert.Contains(vm.Closed, c => c.Status == RequestStatus.Fulfilled);
    }
}
