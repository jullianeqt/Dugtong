using Dugtong.Data;
using Dugtong.Models.Enums;
using Dugtong.ViewModels;
using Microsoft.EntityFrameworkCore;

namespace Dugtong.Services;

public class DashboardService(
    ApplicationDbContext db,
    IDonorProfileService profiles,
    IAccountVerificationService verifications,
    IDonorRequestsService donorRequests,
    IDonationHistoryService history,
    IBloodRequestService bloodRequests,
    IDonorMatchingService matching) : IDashboardService
{
    private const int Top = 5;

    public async Task<DonorDashboardViewModel?> BuildDonorAsync(string userId)
    {
        var profile = await profiles.GetForUserAsync(userId);
        if (profile is null) return null;

        var latest = await verifications.GetLatestAsync(userId);
        var mine = await history.GetMineAsync(userId);
        var nearest = await donorRequests.GetAsync(userId, null);

        return new DonorDashboardViewModel
        {
            FullName = profile.User.FullName,
            BloodType = profile.BloodType,
            City = profile.User.City,
            IsAvailable = profile.IsAvailable,
            VerificationStatus = latest?.Status,
            VerificationRemarks = latest?.Status == VerificationStatus.Rejected ? latest.Remarks : null,
            LastDonationDate = mine.LastDonationDate,
            NextEligibleDate = mine.NextEligibleDate,
            InCooldown = mine.InCooldown,
            DaysUntilEligible = mine.DaysUntilEligible,
            CooldownPercent = mine.CooldownPercent,
            EligibilityCalendar = mine.EligibilityCalendar,
            TotalDonations = mine.TotalDonations,
            LocationUpdatedAtUtc = profile.User.LocationUpdatedAt,
            NearestRequests = nearest.Requests.Take(Top).ToList(),
            NearestRequestsEmptyReason = nearest.EmptyReason,
            ActiveResponses = await GetActiveResponsesAsync(profile.DonorProfileId),
            History = mine.Items.Take(Top).ToList(),
        };
    }

    public async Task<RequesterDashboardViewModel> BuildRequesterAsync(string userId)
    {
        var vm = await bloodRequests.GetRequesterDashboardAsync(userId);
        var latest = await verifications.GetLatestAsync(userId);
        vm.VerificationStatus = latest?.Status;
        vm.IsVerified = latest?.Status == VerificationStatus.Approved;

        var activeIds = vm.Active.Select(r => r.BloodRequestId).ToList();
        var accepted = await db.DonationResponses
            .Where(d => activeIds.Contains(d.BloodRequestId) && d.ResponseStatus == ResponseStatus.Accepted)
            .GroupBy(d => d.BloodRequestId)
            .Select(g => new { Id = g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.Id, x => x.Count);

        foreach (var item in vm.Active)
        {
            item.AcceptedCount = accepted.GetValueOrDefault(item.BloodRequestId);
            // Privacy-safe result: distance rounded to 0.5 km; only the distance is used here.
            var donors = await matching.GetCompatibleDonorsForRequestAsync(item.BloodRequestId, userId, false);
            if (donors.Count > 0)
            {
                item.NearestDonorKm = donors[0].DistanceKm;
                item.NearestDonorIsApproximate = donors[0].IsDistanceApproximate;
            }
        }

        vm.ReceivedDonations = (await history.GetReceivedAsync(userId)).Items.Take(Top).ToList();
        return vm;
    }

    private async Task<IReadOnlyList<DonorResponseItem>> GetActiveResponsesAsync(int donorProfileId)
    {
        var now = bloodRequests.Now;
        var rows = await db.DonationResponses
            .Where(d => d.DonorProfileId == donorProfileId
                && (d.ResponseStatus == ResponseStatus.Pending || d.ResponseStatus == ResponseStatus.Accepted))
            .Include(d => d.BloodRequest)
            .OrderByDescending(d => d.ResponseDate)
            .ToListAsync();

        return rows
            .Where(d => d.BloodRequest.Status is RequestStatus.Open or RequestStatus.Matched && d.BloodRequest.Deadline > now)
            .Select(d => new DonorResponseItem
            {
                DonationResponseId = d.DonationResponseId,
                BloodRequestId = d.BloodRequestId,
                ResponseStatus = d.ResponseStatus,
                ResponseDate = d.ResponseDate,
                Hospital = d.BloodRequest.Hospital,
                City = d.BloodRequest.City,
                RequestBloodType = d.BloodRequest.BloodType,
                Deadline = d.BloodRequest.Deadline,
            })
            .ToList();
    }
}
