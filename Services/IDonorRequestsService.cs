using Dugtong.ViewModels;

namespace Dugtong.Services;

/// <summary>Builds the donor "Nearest requests" page, including why the list may be empty.</summary>
public interface IDonorRequestsService
{
    Task<DonorRequestsViewModel> GetAsync(string donorUserId, double? maxKm);
}
