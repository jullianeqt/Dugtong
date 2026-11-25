using Dugtong.Data;
using Dugtong.Models.Enums;
using Microsoft.EntityFrameworkCore;

namespace Dugtong.Services;

public class AccountModeService : IAccountModeService
{
    private readonly ApplicationDbContext _db;

    public AccountModeService(ApplicationDbContext db) => _db = db;

    public async Task<AccountMode> GetAsync(string userId)
    {
        var user = await _db.Users.AsNoTracking().FirstOrDefaultAsync(u => u.Id == userId)
            ?? throw new InvalidOperationException("User not found.");
        return user.ActiveMode;
    }

    public async Task<AccountMode> SwitchAsync(string userId)
    {
        var user = await _db.Users.FirstOrDefaultAsync(u => u.Id == userId)
            ?? throw new InvalidOperationException("User not found.");
        user.ActiveMode = user.ActiveMode == AccountMode.Donor ? AccountMode.Requester : AccountMode.Donor;
        await _db.SaveChangesAsync();
        return user.ActiveMode;
    }
}
