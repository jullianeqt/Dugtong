using System.Reflection;
using System.Security.Claims;
using Dugtong.Constants;
using Dugtong.Controllers;
using Dugtong.Data;
using Dugtong.Models;
using Dugtong.Models.Enums;
using Dugtong.Services;
using Dugtong.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Time.Testing;

namespace Dugtong.Tests.Services;

public sealed class RequestDetailsServiceTests : IDisposable
{
    private const double HospLat = 14.5547;
    private const double HospLng = 121.0244;

    private static readonly TimeZoneInfo Manila =
        TimeZoneInfo.CreateCustomTimeZone("PHT", TimeSpan.FromHours(8), "PHT", "PHT");

    private readonly SqliteConnection _connection = new("DataSource=:memory:");
    private readonly ApplicationDbContext _db;
    private readonly FakeTimeProvider _clock = new();
    private readonly RequestDetailsService _sut;
    private int _seq;

    public RequestDetailsServiceTests()
    {
        _clock.SetLocalTimeZone(Manila);
        _clock.SetUtcNow(new DateTimeOffset(2026, 11, 25, 4, 0, 0, TimeSpan.Zero));
        _connection.Open();
        _db = new ApplicationDbContext(new DbContextOptionsBuilder<ApplicationDbContext>().UseSqlite(_connection).Options);
        _db.Database.EnsureCreated();

        var verification = new AccountVerificationService(_db, _clock);
        var matching = new DonorMatchingService(
            _db, new BloodCompatibilityService(), new DonationCooldownService(_db, _clock),
            new DistanceService(), verification, _clock);
        var requests = new BloodRequestService(_db, verification, new DistanceService(), _clock);
        var responses = new DonationResponseService(
            _db, new BloodCompatibilityService(), new DonationCooldownService(_db, _clock), verification, requests, _clock);
        _sut = new RequestDetailsService(_db, requests, matching, responses);
    }

    public void Dispose()
    {
        _db.Dispose();
        _connection.Dispose();
    }

    private DateTime Now => _clock.GetUtcNow().UtcDateTime;

    private ApplicationUser AddUser(string name = "Test Person", bool verified = true, double? lat = null, double? lng = null)
    {
        var id = $"u{++_seq}";
        var user = new ApplicationUser
        {
            Id = id, UserName = id, NormalizedUserName = id.ToUpperInvariant(), Email = $"{id}@gmail.com",
            PhoneNumber = "09170000000", FullName = name, AddressLine = "Fake St", City = MetroManilaCity.Makati,
            Latitude = (decimal?)lat, Longitude = (decimal?)lng,
        };
        _db.Users.Add(user);
        _db.AccountVerifications.Add(new AccountVerification
        {
            UserId = id,
            Status = verified ? VerificationStatus.Approved : VerificationStatus.Pending,
            SubmittedAt = Now.AddDays(-30),
        });
        _db.SaveChanges();
        return user;
    }

    private (ApplicationUser User, DonorProfile Profile) AddDonor(BloodType type, string name = "Paolo Reyes")
    {
        var user = AddUser(name, lat: HospLat + 0.02, lng: HospLng);
        var profile = new DonorProfile { UserId = user.Id, BloodType = type, IsAvailable = true };
        _db.DonorProfiles.Add(profile);
        _db.SaveChanges();
        return (user, profile);
    }

    private BloodRequest AddRequest(ApplicationUser requester, BloodType type, RequestStatus status = RequestStatus.Open,
        DateTime? deadline = null)
    {
        var request = new BloodRequest
        {
            RequesterId = requester.Id, PatientInitials = "AB", BloodType = type, Hospital = "Fake Hospital",
            City = MetroManilaCity.Makati, Latitude = (decimal)HospLat, Longitude = (decimal)HospLng,
            UnitsNeeded = 3, Urgency = Urgency.High, Deadline = deadline ?? Now.AddDays(2), Status = status, CreatedAt = Now,
        };
        _db.BloodRequests.Add(request);
        _db.SaveChanges();
        return request;
    }

    [Fact]
    public async Task Owner_SeesRequestAndPrivacySafeDonorList()
    {
        var owner = AddUser();
        var (_, profile) = AddDonor(BloodType.ONegative); // completed: leaves the nearby list
        AddDonor(BloodType.ONegative); // no response: still listed
        var request = AddRequest(owner, BloodType.APositive);
        _db.DonationResponses.Add(new DonationResponse
        {
            DonorProfileId = profile.DonorProfileId, BloodRequestId = request.BloodRequestId,
            ResponseStatus = ResponseStatus.Completed, ResponseDate = Now,
        });
        _db.SaveChanges();

        var vm = await _sut.GetDetailsAsync(owner.Id, false, request.BloodRequestId);

        Assert.NotNull(vm);
        Assert.True(vm.IsOwner);
        Assert.Equal(1, vm.CompletedUnits);
        Assert.Equal(3, vm.UnitsNeeded);
        var donor = Assert.Single(vm.CompatibleDonors);
        Assert.Equal("Paolo R.", donor.DonorDisplayName);
        Assert.Equal(0, donor.DistanceKm % 0.5);
        Assert.Null(donor.MyResponse);
    }

    [Fact]
    public async Task NonOwnerNonAdmin_WithIncompatibleBlood_GetsNothing()
    {
        var owner = AddUser();
        var (other, _) = AddDonor(BloodType.BPositive);
        var request = AddRequest(owner, BloodType.APositive);

        Assert.Null(await _sut.GetDetailsAsync(other.Id, false, request.BloodRequestId));
    }

    [Fact]
    public async Task NonOwnerWithoutDonorProfile_GetsNothing()
    {
        var owner = AddUser();
        var stranger = AddUser("Stranger");
        var request = AddRequest(owner, BloodType.APositive);

        Assert.Null(await _sut.GetDetailsAsync(stranger.Id, false, request.BloodRequestId));
    }

    [Fact]
    public async Task CompatibleDonor_SeesOwnMatchButNoDonorList()
    {
        var owner = AddUser();
        var (donor, _) = AddDonor(BloodType.ONegative);
        AddDonor(BloodType.OPositive, "Maria Santos");
        var request = AddRequest(owner, BloodType.APositive);

        var vm = await _sut.GetDetailsAsync(donor.Id, false, request.BloodRequestId);

        Assert.NotNull(vm);
        Assert.False(vm.IsOwner);
        Assert.Empty(vm.CompatibleDonors);
        Assert.False(vm.CanSeeDonors);
        Assert.NotNull(vm.MyMatch);
        Assert.StartsWith("Your O− blood is compatible with this A+ request", vm.MyMatch!.Explanation);
    }

    [Fact]
    public async Task AcceptedDonor_WhoWentUnavailable_StillSeesRequestAndCanCancel()
    {
        var owner = AddUser();
        var (donor, profile) = AddDonor(BloodType.ONegative);
        var request = AddRequest(owner, BloodType.APositive, RequestStatus.Matched);
        var response = new DonationResponse
        {
            DonorProfileId = profile.DonorProfileId, BloodRequestId = request.BloodRequestId,
            ResponseStatus = ResponseStatus.Accepted, ResponseDate = Now,
        };
        _db.DonationResponses.Add(response);
        profile.IsAvailable = false; // no longer a current match
        _db.SaveChanges();

        var vm = await _sut.GetDetailsAsync(donor.Id, false, request.BloodRequestId);

        Assert.NotNull(vm);
        Assert.False(vm.CanSeeDonors);
        Assert.Empty(vm.AcceptedDonors);
        Assert.Equal(ResponseStatus.Accepted, vm.MyMatch!.MyResponse);
        Assert.Equal(response.DonationResponseId, vm.MyMatch.MyResponseId);
    }

    [Fact]
    public async Task CompletedDonor_InCooldown_StillSeesRequest()
    {
        var owner = AddUser();
        var (donor, profile) = AddDonor(BloodType.ONegative);
        var request = AddRequest(owner, BloodType.APositive, RequestStatus.Matched);
        _db.DonationResponses.Add(new DonationResponse
        {
            DonorProfileId = profile.DonorProfileId, BloodRequestId = request.BloodRequestId,
            ResponseStatus = ResponseStatus.Completed, ResponseDate = Now,
        });
        _db.DonationHistories.Add(new DonationHistory
        {
            DonorProfileId = profile.DonorProfileId, BloodRequestId = request.BloodRequestId,
            DonationDate = DateOnly.FromDateTime(Now), Hospital = request.Hospital, CreatedAt = Now,
        });
        _db.SaveChanges();

        var vm = await _sut.GetDetailsAsync(donor.Id, false, request.BloodRequestId);

        Assert.NotNull(vm);
        Assert.Equal(ResponseStatus.Completed, vm.MyMatch!.MyResponse);
    }

    [Theory]
    [InlineData(ResponseStatus.Declined)]
    [InlineData(ResponseStatus.Cancelled)]
    public async Task DonorWhoNoLongerMatches_WithoutActiveResponse_GetsNothing(ResponseStatus status)
    {
        var owner = AddUser();
        var (donor, profile) = AddDonor(BloodType.ONegative);
        var request = AddRequest(owner, BloodType.APositive);
        _db.DonationResponses.Add(new DonationResponse
        {
            DonorProfileId = profile.DonorProfileId, BloodRequestId = request.BloodRequestId,
            ResponseStatus = status, ResponseDate = Now,
        });
        profile.IsAvailable = false;
        _db.SaveChanges();

        Assert.Null(await _sut.GetDetailsAsync(donor.Id, false, request.BloodRequestId));
    }

    [Fact]
    public void CancelAction_IsNotGatedOnVerification()
    {
        var method = typeof(Dugtong.Controllers.DonationResponseController)
            .GetMethod(nameof(Dugtong.Controllers.DonationResponseController.Cancel))!;
        var auth = Assert.Single(method.GetCustomAttributes(typeof(Microsoft.AspNetCore.Authorization.AuthorizeAttribute), false)
            .Cast<Microsoft.AspNetCore.Authorization.AuthorizeAttribute>());
        Assert.Null(auth.Policy);
        Assert.Equal(Dugtong.Constants.Roles.User, auth.Roles);
    }

    [Fact]
    public async Task Admin_SeesDonorList()
    {
        var owner = AddUser();
        var admin = AddUser("Admin Person");
        AddDonor(BloodType.ONegative);
        var request = AddRequest(owner, BloodType.APositive);

        var vm = await _sut.GetDetailsAsync(admin.Id, true, request.BloodRequestId);

        Assert.NotNull(vm);
        Assert.True(vm.IsAdminViewer);
        Assert.Single(vm.CompatibleDonors);
    }

    [Fact]
    public async Task MissingRequest_ReturnsNull()
    {
        var owner = AddUser();
        Assert.Null(await _sut.GetDetailsAsync(owner.Id, false, 9999));
    }

    [Fact]
    public async Task PastDeadline_ShowsExpired_AndNoDonors()
    {
        var owner = AddUser();
        AddDonor(BloodType.ONegative);
        var request = AddRequest(owner, BloodType.APositive, deadline: Now.AddHours(-1));

        var vm = await _sut.GetDetailsAsync(owner.Id, false, request.BloodRequestId);

        Assert.NotNull(vm);
        Assert.Equal(RequestStatus.Expired, vm.Status);
        Assert.Empty(vm.CompatibleDonors);
        Assert.True(vm.CanFulfil);    // units may arrive after the deadline
        Assert.False(vm.CanCancel);
    }

    [Fact]
    public void DonorListViewModel_HasNoContactOrCoordinateMembers_ForDonorSide()
    {
        // The donor-side fields of MatchResultViewModel must stay free of contact info.
        var names = typeof(MatchResultViewModel).GetProperties(BindingFlags.Public | BindingFlags.Instance)
            .Where(p => p.Name.StartsWith("Donor")).Select(p => p.Name).ToList();
        Assert.DoesNotContain(names, n => n.Contains("Phone") || n.Contains("Email") || n.Contains("Latitude") || n.Contains("Longitude"));
    }

    [Fact]
    public void DetailsAction_RequiresAuthorization()
    {
        var method = typeof(BloodRequestController).GetMethod(nameof(BloodRequestController.Details))!;
        var attr = Assert.Single(method.GetCustomAttributes<AuthorizeAttribute>());
        Assert.Contains(Roles.User, attr.Roles!);
    }

    private sealed class FakeDetails(RequestDetailsViewModel? vm) : IRequestDetailsService
    {
        public Task<RequestDetailsViewModel?> GetDetailsAsync(string userId, bool isAdmin, int id) => Task.FromResult(vm);
    }

    [Fact]
    public async Task Controller_ReturnsNotFound_WhenServiceReturnsNull()
    {
        var identity = new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, "u1"), new Claim(ClaimTypes.Role, Roles.User)], "test");
        var controller = new BloodRequestController(null!, new FakeDetails(null))
        {
            ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext { User = new ClaimsPrincipal(identity) } }
        };

        Assert.IsType<NotFoundResult>(await controller.Details(1));
    }

    private void AddResponse(DonorProfile p, BloodRequest r, ResponseStatus st) =>
        _db.DonationResponses.Add(new DonationResponse
        {
            DonorProfileId = p.DonorProfileId, BloodRequestId = r.BloodRequestId, ResponseStatus = st, ResponseDate = Now,
        });

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task OwnerOrAdmin_GetsAcceptedAndCompletedDonorsOnly(bool asAdmin)
    {
        var owner = AddUser();
        var admin = AddUser("Admin Person");
        var request = AddRequest(owner, BloodType.APositive);
        var (_, accepted) = AddDonor(BloodType.ONegative, "Ana Cruz");
        var (_, completed) = AddDonor(BloodType.OPositive, "Ben Cruz");
        var (_, declined) = AddDonor(BloodType.APositive, "Cara Cruz");
        var (_, cancelled) = AddDonor(BloodType.ANegative, "Dan Cruz");
        AddResponse(accepted, request, ResponseStatus.Accepted);
        AddResponse(completed, request, ResponseStatus.Completed);
        AddResponse(declined, request, ResponseStatus.Declined);
        AddResponse(cancelled, request, ResponseStatus.Cancelled);
        _db.SaveChanges();

        var vm = await _sut.GetDetailsAsync(asAdmin ? admin.Id : owner.Id, asAdmin, request.BloodRequestId);

        Assert.NotNull(vm);
        Assert.Equal(["Ana Cruz", "Ben Cruz"], vm.AcceptedDonors.Select(d => d.FullName).Order().ToArray());
        Assert.All(vm.AcceptedDonors, d => Assert.Equal("09170000000", d.PhoneNumber));
        Assert.All(vm.AcceptedDonors, d => Assert.True(d.HasSharedLocation));
    }

    [Fact]
    public async Task DonorViewer_GetsNoAcceptedDonors()
    {
        var owner = AddUser();
        var request = AddRequest(owner, BloodType.APositive);
        var (viewer, viewerProfile) = AddDonor(BloodType.ONegative, "Viewer Donor");
        var (_, other) = AddDonor(BloodType.OPositive, "Other Donor");
        AddResponse(viewerProfile, request, ResponseStatus.Accepted);
        AddResponse(other, request, ResponseStatus.Accepted);
        _db.SaveChanges();

        var vm = await _sut.GetDetailsAsync(viewer.Id, false, request.BloodRequestId);

        Assert.NotNull(vm);
        Assert.Empty(vm.AcceptedDonors);
    }
}
