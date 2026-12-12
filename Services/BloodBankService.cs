using Dugtong.Data;
using Dugtong.Models;
using Dugtong.ViewModels.Directory;
using Microsoft.EntityFrameworkCore;

namespace Dugtong.Services;

public class BloodBankService(ApplicationDbContext db, TimeProvider timeProvider) : IBloodBankService
{
    private DateTime Now => timeProvider.GetUtcNow().UtcDateTime;

    public async Task<IReadOnlyList<BloodBank>> ListAsync(string? city)
    {
        var query = db.BloodBanks.AsNoTracking();
        if (DirectoryInput.Optional(city) is { } c)
            query = query.Where(b => b.City == c);
        return await query.OrderBy(b => b.City).ThenBy(b => b.Name).ToListAsync();
    }

    public async Task<IReadOnlyList<string>> CitiesAsync() =>
        await db.BloodBanks.AsNoTracking().Select(b => b.City).Distinct().OrderBy(c => c).ToListAsync();

    public Task<BloodBank?> FindAsync(int id) =>
        db.BloodBanks.AsNoTracking().FirstOrDefaultAsync(b => b.BloodBankId == id);

    public async Task<DirectoryResult> CreateAsync(BloodBankFormViewModel vm)
    {
        var bank = new BloodBank { CreatedAt = Now };
        var errors = Apply(bank, vm);
        if (errors.Count > 0)
            return DirectoryResult.Invalid(errors);

        bank.UpdatedAt = bank.CreatedAt;
        db.BloodBanks.Add(bank);
        await db.SaveChangesAsync();
        return DirectoryResult.Ok(bank.BloodBankId);
    }

    public async Task<DirectoryResult> UpdateAsync(int id, BloodBankFormViewModel vm)
    {
        var bank = await db.BloodBanks.FirstOrDefaultAsync(b => b.BloodBankId == id);
        if (bank is null)
            return DirectoryResult.NotFound();

        var errors = Apply(bank, vm);
        if (errors.Count > 0)
            return DirectoryResult.Invalid(errors);

        bank.UpdatedAt = Now;
        await db.SaveChangesAsync();
        return DirectoryResult.Ok(id);
    }

    public async Task<bool> DeleteAsync(int id)
    {
        var bank = await db.BloodBanks.FirstOrDefaultAsync(b => b.BloodBankId == id);
        if (bank is null)
            return false;

        db.BloodBanks.Remove(bank);
        await db.SaveChangesAsync();
        return true;
    }

    /// <summary>Validates and copies the form onto the entity. The entity is only changed when there are no errors.</summary>
    private static List<(string, string)> Apply(BloodBank bank, BloodBankFormViewModel vm)
    {
        var errors = new List<(string, string)>();
        var name = DirectoryInput.Required(vm.Name, nameof(vm.Name), "Name", errors);
        var city = DirectoryInput.Required(vm.City, nameof(vm.City), "City", errors);
        var location = DirectoryInput.Location(vm.Latitude, vm.Longitude, nameof(vm.Latitude), errors);
        if (errors.Count > 0)
            return errors;

        bank.Name = name;
        bank.AddressLine = DirectoryInput.Optional(vm.AddressLine);
        bank.City = city;
        (bank.Latitude, bank.Longitude) = location!.Value;
        bank.Phone = DirectoryInput.Optional(vm.Phone);
        bank.Hours = DirectoryInput.Optional(vm.Hours);
        return errors;
    }
}
