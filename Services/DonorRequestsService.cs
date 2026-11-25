using Dugtong.ViewModels;

namespace Dugtong.Services;

public class DonorRequestsService(
    IDonorMatchingService matching,
    IDonorProfileService profiles,
    IAccountVerificationService verifications,
    IDonationCooldownService cooldown) : IDonorRequestsService
{
    /// <summary>Distance filters offered by the UI. Anything else is treated as "Any".</summary>
    public static readonly double[] AllowedMaxKm = [5, 10, 20];

    public async Task<DonorRequestsViewModel> GetAsync(string donorUserId, double? maxKm)
    {
        if (maxKm is { } km && !AllowedMaxKm.Contains(km)) maxKm = null;
        var vm = new DonorRequestsViewModel { MaxKm = maxKm };

        var profile = await profiles.GetForUserAsync(donorUserId);
        if (profile is null)
        {
            vm.EmptyReason = DonorRequestsEmptyReason.NoProfile;
            return vm;
        }
        if (!await verifications.IsVerifiedAsync(donorUserId))
        {
            vm.EmptyReason = DonorRequestsEmptyReason.Unverified;
            return vm;
        }
        if (await cooldown.IsInCooldownAsync(profile.DonorProfileId))
        {
            vm.EmptyReason = DonorRequestsEmptyReason.InCooldown;
            vm.NextEligibleDate = await cooldown.GetNextEligibleDateAsync(profile.DonorProfileId);
            return vm;
        }
        if (!profile.IsAvailable)
        {
            vm.EmptyReason = DonorRequestsEmptyReason.Unavailable;
            return vm;
        }

        vm.Requests = await matching.GetCompatibleRequestsForDonorAsync(donorUserId, maxKm);
        vm.EmptyReason = vm.Requests.Count == 0 ? DonorRequestsEmptyReason.NoMatches : DonorRequestsEmptyReason.None;
        return vm;
    }
}
