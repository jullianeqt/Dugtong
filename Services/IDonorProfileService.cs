using Dugtong.Models;

namespace Dugtong.Services;

public interface IDonorProfileService
{
    /// <summary>The user's donor profile with its user loaded, or null.</summary>
    Task<DonorProfile?> GetForUserAsync(string userId);

    /// <summary>Flips IsAvailable and sets UpdatedAt. Returns the new value, or null if the user has no profile.</summary>
    Task<bool?> ToggleAvailabilityAsync(string userId);

    /// <summary>Saves the donor's shared location (rounded to 5 decimals) when it lies inside Metro Manila.</summary>
    Task<LocationSaveResult> SaveLocationAsync(string userId, double latitude, double longitude);

    /// <summary>Clears the shared location so the city centroid is used again. False if the user is unknown.</summary>
    Task<bool> ClearLocationAsync(string userId);
}

public enum LocationSaveResult { Saved, OutsideMetroManila, NotFound }
