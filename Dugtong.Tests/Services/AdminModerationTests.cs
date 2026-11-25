using System.Reflection;
using Dugtong.Constants;
using Dugtong.Controllers;
using Dugtong.Data;
using Dugtong.Models;
using Dugtong.Models.Enums;
using Dugtong.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Time.Testing;

namespace Dugtong.Tests.Services;

public sealed class AdminModerationTests : IDisposable
{
    private readonly SqliteConnection _connection = new("DataSource=:memory:");
    private readonly ApplicationDbContext _db;
    private readonly FakeTimeProvider _clock = new();
    private readonly BloodRequestService _sut;
    private static readonly DateTime Now = new(2026, 11, 25, 12, 0, 0);

    public AdminModerationTests()
    {
        _connection.Open();
        _db = new ApplicationDbContext(new DbContextOptionsBuilder<ApplicationDbContext>().UseSqlite(_connection).Options);
        _db.Database.EnsureCreated();
        _clock.SetLocalTimeZone(TimeZoneInfo.Utc);
        _clock.SetUtcNow(new DateTimeOffset(Now, TimeSpan.Zero));

        _db.Roles.Add(new IdentityRole { Id = "role-admin", Name = Roles.Admin, NormalizedName = "ADMIN" });
        foreach (var id in new[] { "admin", "owner", "donor" })
            _db.Users.Add(new ApplicationUser
            {
                Id = id, UserName = id, NormalizedUserName = id.ToUpperInvariant(), Email = $"{id}@gmail.com",
                FullName = "Test " + id, AddressLine = "Fake St",
            });
        _db.UserRoles.Add(new IdentityUserRole<string> { UserId = "admin", RoleId = "role-admin" });
        _db.DonorProfiles.Add(new DonorProfile { UserId = "donor", BloodType = BloodType.ONegative, CreatedAt = Now, UpdatedAt = Now });
        _db.SaveChanges();
        _sut = new BloodRequestService(_db, null!, new DistanceService(), _clock);
    }

    public void Dispose()
    {
        _db.Dispose();
        _connection.Dispose();
    }

    private int AddRequest(RequestStatus status, DateTime? deadline = null)
    {
        var r = new BloodRequest
        {
            RequesterId = "owner", PatientInitials = "XY", BloodType = BloodType.APositive, Hospital = "Fake Hospital",
            City = MetroManilaCity.Manila, UnitsNeeded = 2, Deadline = deadline ?? Now.AddDays(1), Status = status, CreatedAt = Now,
        };
        _db.BloodRequests.Add(r);
        _db.SaveChanges();
        return r.BloodRequestId;
    }

    private int AddResponse(int requestId, ResponseStatus status)
    {
        var d = new DonationResponse
        {
            BloodRequestId = requestId, DonorProfileId = _db.DonorProfiles.Single().DonorProfileId,
            ResponseStatus = status, ResponseDate = Now,
        };
        _db.DonationResponses.Add(d);
        _db.SaveChanges();
        return d.DonationResponseId;
    }

    [Theory]
    [InlineData(RequestStatus.Open)]
    [InlineData(RequestStatus.Matched)]
    public async Task Remove_AdminRemovesOpenOrMatched_AndCancelsLiveResponses(RequestStatus status)
    {
        var id = AddRequest(status);
        var responseId = AddResponse(id, ResponseStatus.Accepted);

        var result = await _sut.RemoveAsync("admin", id, "Spam");

        Assert.Equal(RequestOutcome.Success, result.Outcome);
        _db.ChangeTracker.Clear();
        Assert.Equal(RequestStatus.Removed, (await _db.BloodRequests.FindAsync(id))!.Status);
        Assert.Equal(ResponseStatus.Cancelled, (await _db.DonationResponses.FindAsync(responseId))!.ResponseStatus);
        Assert.Empty(_sut.WhereOpen(_db.BloodRequests));
    }

    [Fact]
    public async Task Remove_StoresTrimmedReason_Remover_AndUtcTime()
    {
        var id = AddRequest(RequestStatus.Open);

        Assert.Equal(RequestOutcome.Success, (await _sut.RemoveAsync("admin", id, "  Fake request  ")).Outcome);

        _db.ChangeTracker.Clear();
        var r = await _db.BloodRequests.FindAsync(id);
        Assert.Equal("Fake request", r!.RemovalReason);
        Assert.Equal("admin", r.RemovedById);
        Assert.Equal(Now, r.RemovedAt);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("TOOLONG")]
    public async Task Remove_WithoutValidReason_IsInvalidAndChangesNothing(string? reason)
    {
        if (reason == "TOOLONG") reason = new string('x', 501);
        var id = AddRequest(RequestStatus.Open);
        var responseId = AddResponse(id, ResponseStatus.Accepted);

        var result = await _sut.RemoveAsync("admin", id, reason);

        Assert.Equal(RequestOutcome.Invalid, result.Outcome);
        Assert.Contains(result.ErrorList, e => e.Field == "Reason");
        _db.ChangeTracker.Clear();
        var r = await _db.BloodRequests.FindAsync(id);
        Assert.Equal(RequestStatus.Open, r!.Status);
        Assert.Null(r.RemovalReason);
        Assert.Null(r.RemovedById);
        Assert.Null(r.RemovedAt);
        Assert.Equal(ResponseStatus.Accepted, (await _db.DonationResponses.FindAsync(responseId))!.ResponseStatus);
    }

    [Fact]
    public async Task ListForModeration_ShowsReasonAndRemover()
    {
        var id = AddRequest(RequestStatus.Open);
        await _sut.RemoveAsync("admin", id, "Duplicate");

        var row = Assert.Single(await _sut.ListForModerationAsync(RequestStatus.Removed));
        Assert.Equal("Duplicate", row.RemovalReason);
        Assert.Equal("Test admin", row.RemovedByName);
        Assert.Equal(Now, row.RemovedAt);
    }

    [Fact]
    public async Task Remove_KeepsCompletedResponsesAndHistory()
    {
        var id = AddRequest(RequestStatus.Matched);
        var completed = AddResponse(id, ResponseStatus.Completed);
        _db.DonationHistories.Add(new DonationHistory
        {
            DonorProfileId = _db.DonorProfiles.Single().DonorProfileId, BloodRequestId = id,
            DonationDate = new DateOnly(2026, 11, 20), Hospital = "Fake Hospital", CreatedAt = Now,
        });
        _db.SaveChanges();

        Assert.Equal(RequestOutcome.Success, (await _sut.RemoveAsync("admin", id, "Spam")).Outcome);

        _db.ChangeTracker.Clear();
        Assert.Equal(ResponseStatus.Completed, (await _db.DonationResponses.FindAsync(completed))!.ResponseStatus);
        Assert.Equal(1, await _db.DonationHistories.CountAsync(h => h.BloodRequestId == id));
    }

    [Theory]
    [InlineData("owner")]
    [InlineData("donor")]
    [InlineData("nobody")]
    public async Task Remove_NonAdmin_IsNotFoundAndChangesNothing(string callerId)
    {
        var id = AddRequest(RequestStatus.Open);
        var responseId = AddResponse(id, ResponseStatus.Accepted);

        Assert.Equal(RequestOutcome.NotFound, (await _sut.RemoveAsync(callerId, id, "Spam")).Outcome);

        _db.ChangeTracker.Clear();
        Assert.Equal(RequestStatus.Open, (await _db.BloodRequests.FindAsync(id))!.Status);
        Assert.Equal(ResponseStatus.Accepted, (await _db.DonationResponses.FindAsync(responseId))!.ResponseStatus);
    }

    [Fact]
    public async Task Remove_MissingRequest_IsNotFound() =>
        Assert.Equal(RequestOutcome.NotFound, (await _sut.RemoveAsync("admin", 9999, "Spam")).Outcome);

    [Theory]
    [InlineData(RequestStatus.Fulfilled)]
    [InlineData(RequestStatus.Removed)]
    [InlineData(RequestStatus.Expired)]
    public async Task Remove_ClosedRequest_IsInvalidState(RequestStatus status)
    {
        var id = AddRequest(status);
        Assert.Equal(RequestOutcome.InvalidState, (await _sut.RemoveAsync("admin", id, "Spam")).Outcome);
    }

    [Fact]
    public async Task Remove_PastDeadlineOpen_IsInvalidStateBecauseItExpired()
    {
        var id = AddRequest(RequestStatus.Open, Now.AddHours(-1));
        Assert.Equal(RequestOutcome.InvalidState, (await _sut.RemoveAsync("admin", id, "Spam")).Outcome);
    }

    [Fact]
    public async Task ListForModeration_FiltersByEffectiveStatus_AndShowsUnitProgress()
    {
        var open = AddRequest(RequestStatus.Open);
        var stale = AddRequest(RequestStatus.Open, Now.AddHours(-1));
        AddRequest(RequestStatus.Removed);
        AddResponse(open, ResponseStatus.Completed);

        var all = await _sut.ListForModerationAsync(null);
        Assert.Equal(3, all.Count);
        Assert.Equal(RequestStatus.Expired, all.Single(r => r.BloodRequestId == stale).Status);
        Assert.False(all.Single(r => r.BloodRequestId == stale).CanRemove);
        Assert.Equal(1, all.Single(r => r.BloodRequestId == open).CompletedUnits);
        Assert.Equal("Test owner", all.First().RequesterName);

        Assert.Equal([open], (await _sut.ListForModerationAsync(RequestStatus.Open)).Select(r => r.BloodRequestId));
        Assert.Equal([stale], (await _sut.ListForModerationAsync(RequestStatus.Expired)).Select(r => r.BloodRequestId));
        Assert.Single(await _sut.ListForModerationAsync(RequestStatus.Removed));

        // read-only: the stale request is not saved as Expired by listing
        _db.ChangeTracker.Clear();
        Assert.Equal(RequestStatus.Open, (await _db.BloodRequests.FindAsync(stale))!.Status);
    }

    [Fact]
    public void AdminController_RequiresAdminRole_AndPostActionsRequireAntiForgery()
    {
        var auth = typeof(AdminController).GetCustomAttribute<AuthorizeAttribute>();
        Assert.Equal(Roles.Admin, auth?.Roles);

        foreach (var name in new[] { nameof(AdminController.Remove), nameof(AdminController.Lock), nameof(AdminController.Unlock) })
        {
            var method = typeof(AdminController).GetMethod(name)!;
            Assert.NotNull(method.GetCustomAttribute<ValidateAntiForgeryTokenAttribute>());
            Assert.NotNull(method.GetCustomAttribute<HttpPostAttribute>());
            Assert.Null(method.GetCustomAttribute<AllowAnonymousAttribute>());
        }
    }
}
