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

        // A donor sees the request only while it is a current match for them.
        var mine = (await matching.GetCompatibleRequestsForDonorAsync(userId))
            .FirstOrDefault(m => m.BloodRequestId == id);
        if (mine is null)
            return null;

        vm.MyMatch = mine;
        return vm;
    }
}
