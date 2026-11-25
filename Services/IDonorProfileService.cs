using Dugtong.Models;

namespace Dugtong.Services;

public interface IDonorProfileService
{
    /// <summary>The user's donor profile with its user loaded, or null.</summary>
    Task<DonorProfile?> GetForUserAsync(string userId);

    /// <summary>Flips IsAvailable and sets UpdatedAt. Returns the new value, or null if the user has no profile.</summary>
    Task<bool?> ToggleAvailabilityAsync(string userId);
}
