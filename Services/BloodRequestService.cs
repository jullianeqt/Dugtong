using System.Linq.Expressions;
using Dugtong.Constants;
using Dugtong.Data;
using Dugtong.Helpers;
using Dugtong.Models;
using Dugtong.Models.Enums;
using Dugtong.ViewModels;
using Microsoft.EntityFrameworkCore;

namespace Dugtong.Services;

public class BloodRequestService(
    ApplicationDbContext db,
    IAccountVerificationService verification,
    IDistanceService distance,
    TimeProvider timeProvider) : IBloodRequestService
{
    /// <summary>Current UTC time; request Deadline and CreatedAt are stored in UTC.</summary>
    public DateTime Now => timeProvider.GetUtcNow().UtcDateTime;

    public Expression<Func<BloodRequest, bool>> IsOpen(DateTime now) =>
        r => (r.Status == RequestStatus.Open || r.Status == RequestStatus.Matched) && r.Deadline > now;

    public IQueryable<BloodRequest> WhereOpen(IQueryable<BloodRequest> requests) => requests.Where(IsOpen(Now));

    public async Task<int> ApplyExpiryAsync(IEnumerable<BloodRequest> requests)
    {
        var now = Now;
        var changed = 0;
        foreach (var r in requests)
        {
            if (r.Status is RequestStatus.Open or RequestStatus.Matched && r.Deadline <= now)
            {
                r.Status = RequestStatus.Expired;
                changed++;
            }
        }

        if (changed > 0)
            await db.SaveChangesAsync();
        return changed;
    }

    public BloodRequestViewModel NewForm() => new() { Deadline = RoundToMinute(ManilaTime.ToManila(Now.AddDays(1))) };

    public async Task<BloodRequestResult> CreateAsync(string userId, BloodRequestViewModel vm)
    {
        if (!await verification.IsVerifiedAsync(userId))
            return new BloodRequestResult(RequestOutcome.NotVerified);

        var errors = new List<(string, string)>();
        var location = Validate(vm, errors);
        if (errors.Count > 0)
            return new BloodRequestResult(RequestOutcome.Invalid, Errors: errors);

        var request = new BloodRequest
        {
            RequesterId = userId,
            Status = RequestStatus.Open,
            CreatedAt = Now,
        };
        Apply(request, vm, location!.Value);
        db.BloodRequests.Add(request);
        await db.SaveChangesAsync();
        return new BloodRequestResult(RequestOutcome.Success, request.BloodRequestId);
    }

    public async Task<BloodRequestViewModel?> GetForEditAsync(string userId, int id)
    {
        var request = await LoadOwnedAsync(userId, id);
        if (request is null || request.Status != RequestStatus.Open)
            return null;

        return new BloodRequestViewModel
        {
            BloodRequestId = request.BloodRequestId,
            BloodBankId = request.BloodBankId,
            PatientInitials = request.PatientInitials,
            BloodType = request.BloodType,
            Hospital = request.Hospital,
            City = request.City,
            // An approximate location is the city centroid; show no pin so it stays approximate.
            Latitude = request.IsLocationApproximate ? null : request.Latitude,
            Longitude = request.IsLocationApproximate ? null : request.Longitude,
            UnitsNeeded = request.UnitsNeeded,
            Urgency = request.Urgency,
            Deadline = ManilaTime.ToManila(request.Deadline),   // the form field is Manila wall-clock time
        };
    }

    public async Task<BloodRequestResult> UpdateAsync(string userId, int id, BloodRequestViewModel vm)
    {
        if (!await verification.IsVerifiedAsync(userId))
            return new BloodRequestResult(RequestOutcome.NotVerified);

        var request = await LoadOwnedAsync(userId, id);
        if (request is null)
            return new BloodRequestResult(RequestOutcome.NotFound);
        if (request.Status != RequestStatus.Open)
            return new BloodRequestResult(RequestOutcome.InvalidState, id);

        var errors = new List<(string, string)>();
        var location = Validate(vm, errors);
        if (errors.Count > 0)
            return new BloodRequestResult(RequestOutcome.Invalid, id, errors);

        Apply(request, vm, location!.Value);
        await db.SaveChangesAsync();
        return new BloodRequestResult(RequestOutcome.Success, id);
    }

    public async Task<BloodRequestResult> CancelAsync(string userId, int id)
    {
        var request = await LoadOwnedAsync(userId, id);
        if (request is null)
            return new BloodRequestResult(RequestOutcome.NotFound);
        // A matched request can be withdrawn too (e.g. the patient no longer needs blood).
        if (request.Status is not (RequestStatus.Open or RequestStatus.Matched))
            return new BloodRequestResult(RequestOutcome.InvalidState, id);

        // Release donors who have not donated yet; their contact is hidden again. Completed ones stay.
        await CancelLiveResponsesAsync(id);
        request.Status = RequestStatus.Removed;
        await db.SaveChangesAsync();
        return new BloodRequestResult(RequestOutcome.Success, id);
    }

    public async Task<BloodRequestResult> FulfilAsync(string userId, bool isAdmin, int id)
    {
        var request = await db.BloodRequests
            .FirstOrDefaultAsync(r => r.BloodRequestId == id && (isAdmin || r.RequesterId == userId));
        if (request is null)
            return new BloodRequestResult(RequestOutcome.NotFound);

        await ApplyExpiryAsync([request]);
        // Expired is allowed: the units may have been given after the deadline passed.
        if (request.Status is not (RequestStatus.Open or RequestStatus.Matched or RequestStatus.Expired))
            return new BloodRequestResult(RequestOutcome.InvalidState, id);

        // Fulfilling with accepted donors outstanding would strand them: their donation could no longer be
        // recorded (no history, no cooldown) and their contact would stay visible.
        var outstanding = await db.DonationResponses.AnyAsync(d =>
            d.BloodRequestId == id && d.ResponseStatus == ResponseStatus.Accepted);
        if (outstanding)
            return new BloodRequestResult(RequestOutcome.PendingDonations, id);

        // Pending (not yet accepted) responses lapse with the request.
        await CancelLiveResponsesAsync(id);
        request.Status = RequestStatus.Fulfilled;
        await db.SaveChangesAsync();
        return new BloodRequestResult(RequestOutcome.Success, id);
    }

    public async Task<IReadOnlyList<ModerationRequestRow>> ListForModerationAsync(RequestStatus? status)
    {
        var now = Now;
        var query = db.BloodRequests.AsNoTracking();
        if (status is RequestStatus.Expired)
            query = query.Where(r => r.Status == RequestStatus.Expired ||
                ((r.Status == RequestStatus.Open || r.Status == RequestStatus.Matched) && r.Deadline <= now));
        else if (status is RequestStatus.Open or RequestStatus.Matched)
            query = query.Where(r => r.Status == status && r.Deadline > now);
        else if (status is not null)
            query = query.Where(r => r.Status == status);

        var rows = await query.OrderByDescending(r => r.CreatedAt).ThenByDescending(r => r.BloodRequestId)
            .Take(300)
            .Select(r => new
            {
                r.BloodRequestId, r.Requester.FullName, r.BloodType, r.Hospital, r.City, r.Urgency, r.Deadline,
                r.BloodBankId,
                BloodBankName = r.BloodBank == null ? null : r.BloodBank.Name,
                BloodBankAddress = r.BloodBank == null ? null : r.BloodBank.AddressLine,
                BloodBankCity = r.BloodBank == null ? null : r.BloodBank.City,
                r.Status, r.UnitsNeeded, r.RemovalReason, r.RemovedAt,
                RemovedByName = r.RemovedBy == null ? null : r.RemovedBy.FullName,
                Completed = r.DonationResponses.Count(d => d.ResponseStatus == ResponseStatus.Completed),
            }).ToListAsync();

        return rows.Select(r => new ModerationRequestRow(r.BloodRequestId, r.FullName, r.BloodType, r.Hospital,
            r.City, r.Urgency, r.Deadline,
            r.Status is RequestStatus.Open or RequestStatus.Matched && r.Deadline <= now ? RequestStatus.Expired : r.Status,
            r.UnitsNeeded, r.Completed, r.RemovalReason, r.RemovedByName, r.RemovedAt)
        {
            BloodBankId = r.BloodBankId,
            BloodBankName = r.BloodBankName,
            BloodBankAddress = r.BloodBankAddress,
            BloodBankCity = r.BloodBankCity,
        }).ToList();
    }

    public async Task<BloodRequestResult> RemoveAsync(string adminId, int id, string? reason)
    {
        var isAdmin = await db.UserRoles.AnyAsync(ur => ur.UserId == adminId &&
            db.Roles.Any(r => r.Id == ur.RoleId && r.Name == Roles.Admin));
        if (!isAdmin)
            return new BloodRequestResult(RequestOutcome.NotFound);

        var trimmed = reason?.Trim();
        if (string.IsNullOrEmpty(trimmed))
            return new BloodRequestResult(RequestOutcome.Invalid, id,
                [("Reason", "Enter a reason for removing this request.")]);
        if (trimmed.Length > IBloodRequestService.RemovalReasonMaxLength)
            return new BloodRequestResult(RequestOutcome.Invalid, id,
                [("Reason", $"The reason can be at most {IBloodRequestService.RemovalReasonMaxLength} characters.")]);

        var request = await db.BloodRequests.FirstOrDefaultAsync(r => r.BloodRequestId == id);
        if (request is null)
            return new BloodRequestResult(RequestOutcome.NotFound);

        await ApplyExpiryAsync([request]);
        if (request.Status is not (RequestStatus.Open or RequestStatus.Matched))
            return new BloodRequestResult(RequestOutcome.InvalidState, id);

        await CancelLiveResponsesAsync(id);

        request.Status = RequestStatus.Removed;
        request.RemovalReason = trimmed;
        request.RemovedById = adminId;
        request.RemovedAt = timeProvider.GetUtcNow().UtcDateTime;
        await db.SaveChangesAsync();
        return new BloodRequestResult(RequestOutcome.Success, id);
    }

    public async Task<RequesterDashboardViewModel> GetRequesterDashboardAsync(string userId)
    {
        var requests = await db.BloodRequests
            .Where(r => r.RequesterId == userId)
            .OrderByDescending(r => r.CreatedAt)
            .ToListAsync();
        await ApplyExpiryAsync(requests);

        var ids = requests.Select(r => r.BloodRequestId).ToList();
        var completed = await db.DonationResponses
            .Where(d => ids.Contains(d.BloodRequestId) && d.ResponseStatus == ResponseStatus.Completed)
            .GroupBy(d => d.BloodRequestId)
            .Select(g => new { Id = g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.Id, x => x.Count);

        var items = requests.Select(r => new RequesterRequestItem
        {
            BloodRequestId = r.BloodRequestId,
            PatientInitials = r.PatientInitials,
            BloodType = r.BloodType,
            Hospital = r.Hospital,
            City = r.City,
            Urgency = r.Urgency,
            Deadline = r.Deadline,
            Status = r.Status,
            UnitsNeeded = r.UnitsNeeded,
            CompletedUnits = completed.GetValueOrDefault(r.BloodRequestId),
        }).ToList();

        return new RequesterDashboardViewModel
        {
            Active = items.Where(i => i.IsActive).ToList(),
            Closed = items.Where(i => !i.IsActive).ToList(),
        };
    }

    /// <summary>Marks the request's Pending and Accepted responses Cancelled (saved by the caller).</summary>
    private async Task CancelLiveResponsesAsync(int requestId)
    {
        var live = await db.DonationResponses
            .Where(d => d.BloodRequestId == requestId &&
                (d.ResponseStatus == ResponseStatus.Pending || d.ResponseStatus == ResponseStatus.Accepted))
            .ToListAsync();
        foreach (var d in live)
            d.ResponseStatus = ResponseStatus.Cancelled;
    }

    // Ownership lives in the query: someone else's request is indistinguishable from a missing one.
    private async Task<BloodRequest?> LoadOwnedAsync(string userId, int id)
    {
        var request = await db.BloodRequests
            .FirstOrDefaultAsync(r => r.BloodRequestId == id && r.RequesterId == userId);
        if (request is not null)
            await ApplyExpiryAsync([request]);
        return request;
    }

    /// <summary>Validates rules the data annotations can't express. Returns the resolved location.</summary>
    private GeoPoint? Validate(BloodRequestViewModel vm, List<(string, string)> errors)
    {
        if (ManilaTime.ToUtc(vm.Deadline) <= Now)
            errors.Add((nameof(vm.Deadline), "The deadline must be in the future."));
        if (vm.UnitsNeeded is < 1 or > 10)
            errors.Add((nameof(vm.UnitsNeeded), "Units needed must be between 1 and 10."));
        if (vm.BloodType is null)
            errors.Add((nameof(vm.BloodType), "Choose the blood type the patient needs."));
        if (vm.City is null)
        {
            errors.Add((nameof(vm.City), "Choose a city."));
            return null;
        }

        if (vm.Latitude.HasValue != vm.Longitude.HasValue)
        {
            errors.Add((nameof(vm.Latitude), "Set both latitude and longitude, or neither."));
            return null;
        }

        if (vm.Latitude is { } lat && vm.Longitude is { } lng)
        {
            if (!distance.IsInsideMetroManila((double)lat, (double)lng))
            {
                errors.Add((nameof(vm.Latitude), "The location must be inside Metro Manila."));
                return null;
            }

            return new GeoPoint((double)lat, (double)lng, false);
        }

        return distance.CityCentroid(vm.City.Value);
    }

    private static decimal Round5(double value) => Math.Round((decimal)value, 5);

    private static void Apply(BloodRequest request, BloodRequestViewModel vm, GeoPoint location)
    {
        request.PatientInitials = vm.PatientInitials.Trim();
        request.BloodType = vm.BloodType!.Value;
        request.Hospital = vm.Hospital.Trim();
        request.BloodBankId = vm.BloodBankId;
        request.City = vm.City!.Value;
        request.Latitude = Round5(location.Latitude);
        request.Longitude = Round5(location.Longitude);
        request.IsLocationApproximate = location.IsApproximate;
        request.UnitsNeeded = vm.UnitsNeeded;
        request.Urgency = vm.Urgency;
        request.Deadline = ManilaTime.ToUtc(vm.Deadline);   // entered as Manila time, stored as UTC
    }

    private static DateTime RoundToMinute(DateTime t) => new(t.Year, t.Month, t.Day, t.Hour, t.Minute, 0);
}
