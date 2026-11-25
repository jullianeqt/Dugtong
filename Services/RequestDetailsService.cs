using Dugtong.Data;
using Dugtong.Models.Enums;
using Dugtong.ViewModels;
using Microsoft.EntityFrameworkCore;

namespace Dugtong.Services;

public class RequestDetailsService(
    ApplicationDbContext db,
    IBloodRequestService requests,
    IDonorMatchingService matching,
    IDonationResponseService responses) : IRequestDetailsService
{
    public async Task<RequestDetailsViewModel?> GetDetailsAsync(string userId, bool isAdmin, int id)
    {
        var request = await db.BloodRequests.FirstOrDefaultAsync(r => r.BloodRequestId == id);
        if (request is null)
            return null;

        await requests.ApplyExpiryAsync([request]);

        var isOwner = request.RequesterId == userId;
        var vm = new RequestDetailsViewModel
        {
            BloodRequestId = request.BloodRequestId,
            PatientInitials = request.PatientInitials,
            BloodType = request.BloodType,
            Hospital = request.Hospital,
            City = request.City,
            Latitude = request.Latitude,
            Longitude = request.Longitude,
            IsLocationApproximate = request.IsLocationApproximate,
            UnitsNeeded = request.UnitsNeeded,
            Urgency = request.Urgency,
            Deadline = request.Deadline,
            Status = request.Status,
            RemovalReason = isOwner || isAdmin ? request.RemovalReason : null,
            IsOwner = isOwner,
            IsAdminViewer = isAdmin && !isOwner,
        };

        if (isOwner || isAdmin)
        {
            vm.CompletedUnits = await db.DonationResponses.CountAsync(d =>
                d.BloodRequestId == id && d.ResponseStatus == ResponseStatus.Completed);
            vm.CompatibleDonors = await matching.GetCompatibleDonorsForRequestAsync(id, userId, isAdmin);
            // Contact and location: owner/admin only (AGENTS.md §6.5). The service re-checks ownership.
            vm.AcceptedDonors = await responses.GetAcceptedDonorsAsync(id, userId, isAdmin);
            return vm;
        }

        // A donor sees the request while it is a current match for them...
        var mine = (await matching.GetCompatibleRequestsForDonorAsync(userId))
            .FirstOrDefault(m => m.BloodRequestId == id);

        // ...or while they have an accepted/completed response to it, even if it no longer matches
        // (they went unavailable, entered cooldown after donating, or are being re-verified).
        // Without this they could not reach the Cancel button for a request they accepted.
        mine ??= await GetOwnResponseViewAsync(userId, request);
        if (mine is null)
            return null;

        vm.MyMatch = mine;
        return vm;
    }

    private async Task<MatchResultViewModel?> GetOwnResponseViewAsync(string userId, Models.BloodRequest request)
    {
        var response = await db.DonationResponses.AsNoTracking()
            .Where(d => d.BloodRequestId == request.BloodRequestId
                && d.DonorProfile.UserId == userId
                && (d.ResponseStatus == ResponseStatus.Accepted || d.ResponseStatus == ResponseStatus.Completed))
            .Select(d => new { d.DonationResponseId, d.ResponseStatus })
            .FirstOrDefaultAsync();
        if (response is null)
            return null;

        return new MatchResultViewModel
        {
            BloodRequestId = request.BloodRequestId,
            RequestBloodType = request.BloodType.GetDisplayName(),
            Hospital = request.Hospital,
            City = request.City.GetDisplayName(),
            HospitalLatitude = request.Latitude,
            HospitalLongitude = request.Longitude,
            Urgency = request.Urgency,
            Deadline = request.Deadline,
            UnitsNeeded = request.UnitsNeeded,
            MyResponse = response.ResponseStatus,
            MyResponseId = response.DonationResponseId,
            Explanation = response.ResponseStatus == ResponseStatus.Completed
                ? "You completed a donation for this request. Thank you!"
                : "You accepted this request. It no longer appears in your matches, but you can still view it or cancel your acceptance.",
        };
    }
}
