using Dugtong.Data;
using Dugtong.Models;
using Microsoft.EntityFrameworkCore;

namespace Dugtong.Services;

public class DonorProfileService(ApplicationDbContext db, TimeProvider time) : IDonorProfileService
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

    private DateTime Now() => time.GetUtcNow().UtcDateTime;
}
