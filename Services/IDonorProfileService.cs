using Dugtong.Models;
using Dugtong.Models.Enums;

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

    /// <summary>True when a verified user's name or blood type would change, so new documents are needed.</summary>
    Task<bool> RequiresReverificationAsync(string userId, string fullName, BloodType bloodType);

    /// <summary>
    /// Updates contact details directly. A name or blood type change by a verified user requires
    /// <paramref name="newDocuments"/> and starts a new Pending verification (the user becomes unverified);
    /// the profile blood type only changes when an admin approves. An unverified user's blood type
    /// cannot be changed here (it is decided by the pending verification).
    /// </summary>
    Task<ProfileUpdateResult> UpdateProfileAsync(string userId, ProfileUpdate update, IReadOnlyList<StoredDocument>? newDocuments);
}

public enum ProfileUpdateResult
{
    /// <summary>Changes saved; no re-verification needed.</summary>
    Saved,
    /// <summary>Saved, and a new Pending verification was started.</summary>
    ReverificationStarted,
    /// <summary>A verified user changed name or blood type without new documents. Nothing was saved.</summary>
    DocumentsRequired,
    NotFound,
}

/// <summary>The editable fields of the profile form.</summary>
public sealed record ProfileUpdate(string FullName, string PhoneNumber, string AddressLine, MetroManilaCity City, BloodType BloodType);

public enum LocationSaveResult { Saved, OutsideMetroManila, NotFound }
