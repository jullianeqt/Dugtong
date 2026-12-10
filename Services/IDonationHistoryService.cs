using Dugtong.ViewModels;

namespace Dugtong.Services;

/// <summary>Read-only donation history for the two history pages. Every query is filtered by the caller's user id.</summary>
public interface IDonationHistoryService
{
    /// <summary>Donations the user gave, newest first, with last donation and next eligible date from the cooldown service.</summary>
    Task<MyDonationsViewModel> GetMineAsync(string userId);

    /// <summary>Donations completed for requests the user posted, newest first.</summary>
    Task<ReceivedDonationsViewModel> GetReceivedAsync(string userId);
}
