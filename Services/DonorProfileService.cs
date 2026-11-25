using Dugtong.Data;
using Dugtong.Models;
using Dugtong.Models.Enums;
using Microsoft.EntityFrameworkCore;

namespace Dugtong.Services;

public class DonorProfileService(
    ApplicationDbContext db,
    IDistanceService distance,
    IAccountVerificationService verifications,
    TimeProvider time) : IDonorProfileService
{
    public Task<DonorProfile?> GetForUserAsync(string userId) =>
        db.DonorProfiles.Include(p => p.User).FirstOrDefaultAsync(p => p.UserId == userId);

    public async Task<bool?> ToggleAvailabilityAsync(string userId)
    {
        var profile = await db.DonorProfiles.FirstOrDefaultAsync(p => p.UserId == userId);
        if (profile is null) return null;
        profile.IsAvailable = !profile.IsAvailable;
        profile.UpdatedAt = Now();
        await db.SaveChangesAsync();
        return profile.IsAvailable;
    }

    public async Task<LocationSaveResult> SaveLocationAsync(string userId, double latitude, double longitude)
    {
        var user = await db.Users.FirstOrDefaultAsync(u => u.Id == userId);
        if (user is null) return LocationSaveResult.NotFound;
        if (!double.IsFinite(latitude) || !double.IsFinite(longitude)
            || !distance.IsInsideMetroManila(latitude, longitude))
            return LocationSaveResult.OutsideMetroManila;

        user.Latitude = Math.Round((decimal)latitude, 5);
        user.Longitude = Math.Round((decimal)longitude, 5);
        user.LocationUpdatedAt = Now();
        await db.SaveChangesAsync();
        return LocationSaveResult.Saved;
    }

    public async Task<bool> ClearLocationAsync(string userId)
    {
        var user = await db.Users.FirstOrDefaultAsync(u => u.Id == userId);
        if (user is null) return false;
        user.Latitude = null;
        user.Longitude = null;
        user.LocationUpdatedAt = null;
        await db.SaveChangesAsync();
        return true;
    }

    public async Task<bool> RequiresReverificationAsync(string userId, string fullName, BloodType bloodType)
    {
        var profile = await GetForUserAsync(userId);
        return profile is not null
            && await verifications.IsVerifiedAsync(userId)
            && IdentityChanged(profile, fullName, bloodType);
    }

    public async Task<ProfileUpdateResult> UpdateProfileAsync(
        string userId, ProfileUpdate update, IReadOnlyList<StoredDocument>? newDocuments)
    {
        var profile = await GetForUserAsync(userId);
        if (profile is null) return ProfileUpdateResult.NotFound;

        var verified = await verifications.IsVerifiedAsync(userId);
        var reverify = verified && IdentityChanged(profile, update.FullName, update.BloodType);

        if (reverify && (newDocuments is null || newDocuments.Count == 0))
            return ProfileUpdateResult.DocumentsRequired;

        var user = profile.User;
        user.PhoneNumber = update.PhoneNumber.Trim();
        user.AddressLine = update.AddressLine.Trim();
        user.City = update.City;
        user.FullName = update.FullName.Trim();
        profile.UpdatedAt = Now();
        await db.SaveChangesAsync();

        if (!reverify) return ProfileUpdateResult.Saved;

        // Profile.BloodType stays the old value until an admin approves the new declaration.
        await verifications.RequireReverificationAsync(userId, update.BloodType);
        var latest = await verifications.GetLatestAsync(userId);
        var pending = await db.AccountVerifications
            .FirstAsync(v => v.AccountVerificationId == latest!.AccountVerificationId);
        var now = Now();
        foreach (var d in newDocuments!)
        {
            pending.Documents.Add(new VerificationDocument
            {
                DocumentType = d.DocumentType,
                StoredFileName = d.File.StoredFileName,
                OriginalFileName = d.File.OriginalFileName,
                ContentType = d.File.ContentType,
                SizeBytes = d.File.SizeBytes,
                UploadedAt = now,
            });
        }
        await db.SaveChangesAsync();
        return ProfileUpdateResult.ReverificationStarted;
    }

    private static bool IdentityChanged(DonorProfile profile, string fullName, BloodType bloodType) =>
        profile.BloodType != bloodType
        || !string.Equals(profile.User.FullName.Trim(), fullName.Trim(), StringComparison.Ordinal);

    private DateTime Now() => time.GetUtcNow().UtcDateTime;
}
