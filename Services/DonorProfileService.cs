using Dugtong.Data;
using Dugtong.Models;
using Microsoft.EntityFrameworkCore;

namespace Dugtong.Services;

public class DonorProfileService(ApplicationDbContext db, IDistanceService distance, TimeProvider time) : IDonorProfileService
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

    private DateTime Now() => time.GetUtcNow().UtcDateTime;
}
