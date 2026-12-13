using Dugtong.Helpers;
using Dugtong.Data;
using Dugtong.Models;
using Dugtong.Models.Enums;
using Dugtong.ViewModels;
using Microsoft.EntityFrameworkCore;

namespace Dugtong.Services;

public class DonationResponseService(
    ApplicationDbContext db,
    IBloodCompatibilityService compatibility,
    IDonationCooldownService cooldown,
    IAccountVerificationService verification,
    IBloodRequestService requests,
    TimeProvider timeProvider) : IDonationResponseService
{
    private DateTime Now => timeProvider.GetUtcNow().UtcDateTime;

    public async Task<DonationResponseResult> AcceptAsync(string donorUserId, int bloodRequestId)
    {
        var guard = await LoadForResponseAsync(donorUserId, bloodRequestId);
        if (guard.Failure is not null)
            return guard.Failure;
        var (donor, request) = (guard.Donor!, guard.Request!);

        if (!donor.IsAvailable)
            return NotEligible("Turn on your availability before accepting a request.");
        if (await cooldown.IsInCooldownAsync(donor.DonorProfileId))
            return NotEligible("You are in your 3-month donation cooldown.");
        if (!compatibility.IsCompatible(donor.BloodType, request.BloodType))
            return NotEligible("Your blood type is not compatible with this request.");

        var existing = await db.DonationResponses
            .FirstOrDefaultAsync(r => r.DonorProfileId == donor.DonorProfileId && r.BloodRequestId == bloodRequestId);

        if (existing is { ResponseStatus: ResponseStatus.Accepted })
            return new(ResponseOutcome.InvalidState, "You have already accepted this request.", existing.DonationResponseId);
        if (existing is { ResponseStatus: ResponseStatus.Completed })
            return new(ResponseOutcome.InvalidState, "You have already donated for this request.", existing.DonationResponseId);
        if (existing is { ResponseStatus: ResponseStatus.Cancelled })
            return new(ResponseOutcome.InvalidState, "This response was cancelled and cannot be accepted again.", existing.DonationResponseId);

        if (existing is null)
        {
            existing = new DonationResponse { DonorProfileId = donor.DonorProfileId, BloodRequestId = bloodRequestId };
            db.DonationResponses.Add(existing);
        }

        existing.ResponseStatus = ResponseStatus.Accepted;
        existing.ResponseDate = Now;
        request.Status = RequestStatus.Matched;

        // One SaveChanges is one transaction: the response and the request status change together.
        try
        {
            await db.SaveChangesAsync();
        }
        catch (DbUpdateException)
        {
            // Lost a race against the unique (donor, request) index.
            return new(ResponseOutcome.InvalidState, "You have already responded to this request.");
        }

        return new(ResponseOutcome.Success, "You accepted this request. The requester can now contact you.", existing.DonationResponseId);
    }

    public async Task<DonationResponseResult> DeclineAsync(string donorUserId, int bloodRequestId)
    {
        var guard = await LoadForResponseAsync(donorUserId, bloodRequestId);
        if (guard.Failure is not null)
            return guard.Failure;
        var donor = guard.Donor!;

        var existing = await db.DonationResponses
            .FirstOrDefaultAsync(r => r.DonorProfileId == donor.DonorProfileId && r.BloodRequestId == bloodRequestId);

        if (existing is { ResponseStatus: ResponseStatus.Accepted })
            return new(ResponseOutcome.InvalidState, "You already accepted this request. Cancel it instead.", existing.DonationResponseId);
        if (existing is { ResponseStatus: ResponseStatus.Completed or ResponseStatus.Cancelled })
            return new(ResponseOutcome.InvalidState, "You can no longer respond to this request.", existing.DonationResponseId);

        if (existing is null)
        {
            existing = new DonationResponse { DonorProfileId = donor.DonorProfileId, BloodRequestId = bloodRequestId };
            db.DonationResponses.Add(existing);
        }

        existing.ResponseStatus = ResponseStatus.Declined;
        existing.ResponseDate = Now;

        try
        {
            await db.SaveChangesAsync();
        }
        catch (DbUpdateException)
        {
            return new(ResponseOutcome.InvalidState, "You have already responded to this request.");
        }

        return new(ResponseOutcome.Success, "You declined this request.", existing.DonationResponseId);
    }

    public async Task<DonationResponseResult> CancelAsync(string userId, int responseId)
    {
        var response = await db.DonationResponses
            .Include(r => r.BloodRequest)
            .Include(r => r.DonorProfile)
            .FirstOrDefaultAsync(r => r.DonationResponseId == responseId);

        // Strangers cannot learn the response exists.
        if (response is null
            || (response.DonorProfile.UserId != userId && response.BloodRequest.RequesterId != userId))
            return new(ResponseOutcome.NotFound);

        if (response.ResponseStatus != ResponseStatus.Accepted)
            return new(ResponseOutcome.InvalidState, "Only an accepted response can be cancelled.");

        response.ResponseStatus = ResponseStatus.Cancelled;

        var request = response.BloodRequest;
        if (request.Status == RequestStatus.Matched)
        {
            var othersAccepted = await db.DonationResponses.AnyAsync(r =>
                r.BloodRequestId == request.BloodRequestId
                && r.DonationResponseId != responseId
                && r.ResponseStatus == ResponseStatus.Accepted);
            if (!othersAccepted)
                request.Status = RequestStatus.Open;
        }

        await db.SaveChangesAsync();
        return new(ResponseOutcome.Success, "The accepted response was cancelled.", responseId);
    }

    public async Task<DonationResponseResult> CompleteAsync(string userId, bool isAdmin, int responseId, DateOnly donationDate)
    {
        var response = await db.DonationResponses
            .Include(r => r.BloodRequest)
            .FirstOrDefaultAsync(r => r.DonationResponseId == responseId);

        if (response is null || (!isAdmin && response.BloodRequest.RequesterId != userId))
            return new(ResponseOutcome.NotFound);

        if (response.ResponseStatus != ResponseStatus.Accepted)
            return new(ResponseOutcome.InvalidState, "Only an accepted response can be marked as completed.");

        var request = response.BloodRequest;
        if (request.Status is RequestStatus.Removed or RequestStatus.Fulfilled)
            return new(ResponseOutcome.InvalidState, "This request is closed.");

        // Re-check the 3-month rule here: a donor can accept several requests while eligible, so only one
        // completed donation may fall within any 3-month window.
        var windowStart = donationDate.AddMonths(-DonationCooldownService.CooldownMonths);
        var windowEnd = donationDate.AddMonths(DonationCooldownService.CooldownMonths);
        var clash = await db.DonationHistories.AsNoTracking()
            .Where(h => h.DonorProfileId == response.DonorProfileId
                && h.DonationDate > windowStart && h.DonationDate < windowEnd)
            .Select(h => (DateOnly?)h.DonationDate)
            .FirstOrDefaultAsync();
        if (clash is { } other)
            return new(ResponseOutcome.Invalid,
                $"This donor already has a donation recorded on {other:MMM d, yyyy}. Donations must be at least 3 months apart; cancel this acceptance instead.");

        // DonationDate is a Manila calendar date, so compare Manila dates (timestamps are UTC).
        var today = ManilaTime.DateOf(Now);
        var earliest = ManilaTime.DateOf(response.ResponseDate);
        if (donationDate > today)
            return new(ResponseOutcome.Invalid, "The donation date cannot be in the future.");
        if (donationDate < earliest)
            return new(ResponseOutcome.Invalid, $"The donation date cannot be before the donor accepted ({earliest:MMM d, yyyy}).");

        response.ResponseStatus = ResponseStatus.Completed;
        db.DonationHistories.Add(new DonationHistory
        {
            DonorProfileId = response.DonorProfileId,
            BloodRequestId = request.BloodRequestId,
            DonationDate = donationDate,
            DonationType = "Whole Blood",
            Hospital = request.Hospital,
            CreatedAt = Now,
        });

        await db.SaveChangesAsync();
        return new(ResponseOutcome.Success, "The donation was recorded.", responseId);
    }

    public async Task<IReadOnlyList<AcceptedDonorViewModel>> GetAcceptedDonorsAsync(int bloodRequestId, string userId, bool isAdmin)
    {
        var ownerId = await db.BloodRequests.AsNoTracking()
            .Where(r => r.BloodRequestId == bloodRequestId)
            .Select(r => r.RequesterId)
            .FirstOrDefaultAsync()
            ?? throw new KeyNotFoundException($"Blood request {bloodRequestId} was not found.");

        if (!isAdmin && ownerId != userId)
            throw new UnauthorizedAccessException("Only the requester or an admin can see accepted donors.");

        var rows = await db.DonationResponses.AsNoTracking()
            .Where(r => r.BloodRequestId == bloodRequestId
                && (r.ResponseStatus == ResponseStatus.Accepted || r.ResponseStatus == ResponseStatus.Completed))
            .Select(r => new
            {
                r.DonationResponseId, r.ResponseStatus, r.ResponseDate,
                r.DonorProfile.User.FullName,
                r.DonorProfile.BloodType,
                r.DonorProfile.User.City,
                r.DonorProfile.User.PhoneNumber,
                r.DonorProfile.User.Latitude,
                r.DonorProfile.User.Longitude,
                r.DonorProfile.User.LocationUpdatedAt,
            })
            .ToListAsync();

        return rows
            .OrderBy(r => r.ResponseDate)
            .Select(r => new AcceptedDonorViewModel
            {
                ResponseId = r.DonationResponseId,
                FullName = r.FullName,
                BloodType = r.BloodType.GetDisplayName(),
                City = r.City.GetDisplayName(),
                PhoneNumber = r.PhoneNumber,
                Latitude = r.Latitude,
                Longitude = r.Longitude,
                LocationUpdatedAt = r.LocationUpdatedAt,
                Status = r.ResponseStatus,
                ResponseDate = r.ResponseDate,
            })
            .ToList();
    }

    private static DonationResponseResult NotEligible(string message) => new(ResponseOutcome.NotEligible, message);

    private sealed record Guard(DonorProfile? Donor, BloodRequest? Request, DonationResponseResult? Failure);

    /// <summary>Shared guards for accept and decline: verified donor, open request, not own, requester verified.</summary>
    private async Task<Guard> LoadForResponseAsync(string donorUserId, int bloodRequestId)
    {
        if (!await verification.IsVerifiedAsync(donorUserId))
            return new(null, null, new(ResponseOutcome.NotVerified, "Your account must be verified first."));

        var donor = await db.DonorProfiles.AsNoTracking().FirstOrDefaultAsync(p => p.UserId == donorUserId);
        if (donor is null)
            return new(null, null, NotEligible("You do not have a donor profile."));

        var request = await db.BloodRequests.FirstOrDefaultAsync(r => r.BloodRequestId == bloodRequestId);
        if (request is null)
            return new(null, null, new(ResponseOutcome.NotFound));

        if (request.RequesterId == donorUserId)
            return new(null, null, NotEligible("You cannot respond to your own request."));

        if (!requests.IsOpen(requests.Now).Compile()(request))
            return new(null, null, NotEligible("This request is no longer open."));

        if (!await verification.IsVerifiedAsync(request.RequesterId)
            || await db.Users.AnyAsync(u => u.Id == request.RequesterId && u.LockoutEnd == DateTimeOffset.MaxValue))
            return new(null, null, NotEligible("This request is not available."));

        return new(donor, request, null);
    }
}
