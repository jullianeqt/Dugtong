using Dugtong.Data;
using Dugtong.Models.Enums;
using Dugtong.ViewModels;
using Microsoft.EntityFrameworkCore;

namespace Dugtong.Services;

public class DonationHistoryService(ApplicationDbContext db, IDonationCooldownService cooldown) : IDonationHistoryService
{
    public async Task<MyDonationsViewModel> GetMineAsync(string userId)
    {
        var profile = await db.DonorProfiles.AsNoTracking()
            .Where(p => p.UserId == userId)
            .Select(p => new { p.DonorProfileId })
            .FirstOrDefaultAsync();
        if (profile is null)
            return new MyDonationsViewModel();

        var rows = await db.DonationHistories.AsNoTracking()
            .Where(h => h.DonorProfileId == profile.DonorProfileId)
            .Select(h => new
            {
                h.DonationHistoryId, h.DonationDate, h.Hospital, h.DonationType, h.CreatedAt,
                RequestBloodType = h.BloodRequest == null ? (BloodType?)null : h.BloodRequest.BloodType,
                RequestStatus = h.BloodRequest == null ? (RequestStatus?)null : h.BloodRequest.Status,
            })
            .ToListAsync();

        // Sorted in memory: SQLite cannot order by DateOnly reliably and the list is one person's donations.
        var items = rows
            .OrderByDescending(r => r.DonationDate).ThenByDescending(r => r.CreatedAt)
            .Select(r => new DonationHistoryItemViewModel
            {
                DonationHistoryId = r.DonationHistoryId,
                DonationDate = r.DonationDate,
                Hospital = r.Hospital,
                DonationType = r.DonationType,
                RequestBloodType = r.RequestBloodType?.GetDisplayName(),
                RequestStatus = r.RequestStatus,
            })
            .ToList();

        return new MyDonationsViewModel
        {
            Items = items,
            LastDonationDate = await cooldown.GetLastDonationDateAsync(profile.DonorProfileId),
            NextEligibleDate = await cooldown.GetNextEligibleDateAsync(profile.DonorProfileId),
            InCooldown = await cooldown.IsInCooldownAsync(profile.DonorProfileId),
        };
    }

    public async Task<ReceivedDonationsViewModel> GetReceivedAsync(string userId)
    {
        var rows = await db.DonationHistories.AsNoTracking()
            .Where(h => h.BloodRequest != null && h.BloodRequest.RequesterId == userId)
            .Select(h => new
            {
                h.DonationHistoryId, h.DonationDate, h.Hospital, h.DonationType, h.CreatedAt,
                DonorName = h.DonorProfile.User.FullName,
                DonorBloodType = h.DonorProfile.BloodType,
                RequestBloodType = h.BloodRequest!.BloodType,
            })
            .ToListAsync();

        var items = rows
            .OrderByDescending(r => r.DonationDate).ThenByDescending(r => r.CreatedAt)
            .Select(r => new DonationHistoryItemViewModel
            {
                DonationHistoryId = r.DonationHistoryId,
                DonationDate = r.DonationDate,
                Hospital = r.Hospital,
                DonationType = r.DonationType,
                RequestBloodType = r.RequestBloodType.GetDisplayName(),
                DonorFullName = r.DonorName,
                DonorBloodType = r.DonorBloodType.GetDisplayName(),
            })
            .ToList();

        return new ReceivedDonationsViewModel { Items = items };
    }
}
