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

    [TestCase(RequestStatus.Open)]
    [TestCase(RequestStatus.Matched)]
    public async Task Remove_AdminRemovesOpenOrMatched_AndCancelsLiveResponses(RequestStatus status)
    {
        var id = AddRequest(status);
        var responseId = AddResponse(id, ResponseStatus.Accepted);

        var result = await _sut.RemoveAsync("admin", id, "Spam");

        Assert.That(result.Outcome, Is.EqualTo(RequestOutcome.Success));
        _db.ChangeTracker.Clear();
        Assert.That((await _db.BloodRequests.FindAsync(id))!.Status, Is.EqualTo(RequestStatus.Removed));
        Assert.That((await _db.DonationResponses.FindAsync(responseId))!.ResponseStatus, Is.EqualTo(ResponseStatus.Cancelled));
        Assert.That(_sut.WhereOpen(_db.BloodRequests), Is.Empty);
    }

    [Test]
    public async Task Remove_StoresTrimmedReason_Remover_AndUtcTime()
    {
        var id = AddRequest(RequestStatus.Open);

        Assert.That((await _sut.RemoveAsync("admin", id, "  Fake request  ")).Outcome, Is.EqualTo(RequestOutcome.Success));

        _db.ChangeTracker.Clear();
        var r = await _db.BloodRequests.FindAsync(id);
        Assert.That(r!.RemovalReason, Is.EqualTo("Fake request"));
        Assert.That(r.RemovedById, Is.EqualTo("admin"));
        Assert.That(r.RemovedAt, Is.EqualTo(Now));
    }

    [TestCase(null)]
    [TestCase("")]
    [TestCase("   ")]
    [TestCase("TOOLONG")]
    public async Task Remove_WithoutValidReason_IsInvalidAndChangesNothing(string? reason)
    {
        if (reason == "TOOLONG") reason = new string('x', 501);
        var id = AddRequest(RequestStatus.Open);
        var responseId = AddResponse(id, ResponseStatus.Accepted);

        var result = await _sut.RemoveAsync("admin", id, reason);

        Assert.That(result.Outcome, Is.EqualTo(RequestOutcome.Invalid));
        Assert.That(result.ErrorList.Any(e => e.Field == "Reason"), Is.True);
        _db.ChangeTracker.Clear();
        var r = await _db.BloodRequests.FindAsync(id);
        Assert.That(r!.Status, Is.EqualTo(RequestStatus.Open));
        Assert.That(r.RemovalReason, Is.Null);
        Assert.That(r.RemovedById, Is.Null);
        Assert.That(r.RemovedAt, Is.Null);
        Assert.That((await _db.DonationResponses.FindAsync(responseId))!.ResponseStatus, Is.EqualTo(ResponseStatus.Accepted));
    }

    [Test]
    public async Task ListForModeration_ShowsReasonAndRemover()
    {
        var id = AddRequest(RequestStatus.Open);
        await _sut.RemoveAsync("admin", id, "Duplicate");

        var row = AssertEx.Single(await _sut.ListForModerationAsync(RequestStatus.Removed));
        Assert.That(row.RemovalReason, Is.EqualTo("Duplicate"));
        Assert.That(row.RemovedByName, Is.EqualTo("Test admin"));
        Assert.That(row.RemovedAt, Is.EqualTo(Now));
    }

    [Test]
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

        Assert.That((await _sut.RemoveAsync("admin", id, "Spam")).Outcome, Is.EqualTo(RequestOutcome.Success));

        _db.ChangeTracker.Clear();
        Assert.That((await _db.DonationResponses.FindAsync(completed))!.ResponseStatus, Is.EqualTo(ResponseStatus.Completed));
        Assert.That(await _db.DonationHistories.CountAsync(h => h.BloodRequestId == id), Is.EqualTo(1));
    }

    [TestCase("owner")]
    [TestCase("donor")]
    [TestCase("nobody")]
    public async Task Remove_NonAdmin_IsNotFoundAndChangesNothing(string callerId)
    {
        var id = AddRequest(RequestStatus.Open);
        var responseId = AddResponse(id, ResponseStatus.Accepted);

        Assert.That((await _sut.RemoveAsync(callerId, id, "Spam")).Outcome, Is.EqualTo(RequestOutcome.NotFound));

        _db.ChangeTracker.Clear();
        Assert.That((await _db.BloodRequests.FindAsync(id))!.Status, Is.EqualTo(RequestStatus.Open));
        Assert.That((await _db.DonationResponses.FindAsync(responseId))!.ResponseStatus, Is.EqualTo(ResponseStatus.Accepted));
    }

    [Test]
    public async Task Remove_MissingRequest_IsNotFound() =>
        Assert.That((await _sut.RemoveAsync("admin", 9999, "Spam")).Outcome, Is.EqualTo(RequestOutcome.NotFound));

    [TestCase(RequestStatus.Fulfilled)]
    [TestCase(RequestStatus.Removed)]
    [TestCase(RequestStatus.Expired)]
    public async Task Remove_ClosedRequest_IsInvalidState(RequestStatus status)
    {
        var id = AddRequest(status);
        Assert.That((await _sut.RemoveAsync("admin", id, "Spam")).Outcome, Is.EqualTo(RequestOutcome.InvalidState));
    }

    [Test]
    public async Task Remove_PastDeadlineOpen_IsInvalidStateBecauseItExpired()
    {
        var id = AddRequest(RequestStatus.Open, Now.AddHours(-1));
        Assert.That((await _sut.RemoveAsync("admin", id, "Spam")).Outcome, Is.EqualTo(RequestOutcome.InvalidState));
    }

    [Test]
    public async Task ListForModeration_FiltersByEffectiveStatus_AndShowsUnitProgress()
    {
        var open = AddRequest(RequestStatus.Open);
        var stale = AddRequest(RequestStatus.Open, Now.AddHours(-1));
        AddRequest(RequestStatus.Removed);
        AddResponse(open, ResponseStatus.Completed);

        var all = await _sut.ListForModerationAsync(null);
        Assert.That(all.Count, Is.EqualTo(3));
        Assert.That(all.Single(r => r.BloodRequestId == stale).Status, Is.EqualTo(RequestStatus.Expired));
        Assert.That(all.Single(r => r.BloodRequestId == stale).CanRemove, Is.False);
        Assert.That(all.Single(r => r.BloodRequestId == open).CompletedUnits, Is.EqualTo(1));
        Assert.That(all.First().RequesterName, Is.EqualTo("Test owner"));

        Assert.That((await _sut.ListForModerationAsync(RequestStatus.Open)).Select(r => r.BloodRequestId), Is.EqualTo([open]));
        Assert.That((await _sut.ListForModerationAsync(RequestStatus.Expired)).Select(r => r.BloodRequestId), Is.EqualTo([stale]));
        Assert.That(await _sut.ListForModerationAsync(RequestStatus.Removed), Has.Exactly(1).Items);

        // read-only: the stale request is not saved as Expired by listing
        _db.ChangeTracker.Clear();
        Assert.That((await _db.BloodRequests.FindAsync(stale))!.Status, Is.EqualTo(RequestStatus.Open));
    }

    [Test]
    public void AdminController_RequiresAdminRole_AndPostActionsRequireAntiForgery()
    {
        var auth = typeof(AdminController).GetCustomAttribute<AuthorizeAttribute>();
        Assert.That(auth?.Roles, Is.EqualTo(Roles.Admin));

        foreach (var name in new[] { nameof(AdminController.Remove), nameof(AdminController.Lock), nameof(AdminController.Unlock) })
        {
            var method = typeof(AdminController).GetMethod(name)!;
            Assert.That(method.GetCustomAttribute<ValidateAntiForgeryTokenAttribute>(), Is.Not.Null);
            Assert.That(method.GetCustomAttribute<HttpPostAttribute>(), Is.Not.Null);
            Assert.That(method.GetCustomAttribute<AllowAnonymousAttribute>(), Is.Null);
        }
    }
}
