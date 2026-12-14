using Dugtong.Data;
using Dugtong.Models;
using Dugtong.Models.Enums;
using Dugtong.ViewModels.Directory;
using Microsoft.EntityFrameworkCore;

namespace Dugtong.Services;

public class BloodBankService(ApplicationDbContext db, TimeProvider timeProvider) : IBloodBankService
{
    private DateTime Now => timeProvider.GetUtcNow().UtcDateTime;

    private static readonly string[] PublicCities =
        Enum.GetValues<MetroManilaCity>().Select(c => c.GetDisplayName()).ToArray();

    private IQueryable<BloodBank> PublicBanks() =>
        db.BloodBanks.AsNoTracking().Where(b => PublicCities.Contains(b.City) &&
            ((b.Latitude == null && b.Longitude == null) ||
             (b.Latitude >= (decimal)MetroManilaCities.MinLatitude &&
              b.Latitude <= (decimal)MetroManilaCities.MaxLatitude &&
              b.Longitude >= (decimal)MetroManilaCities.MinLongitude &&
              b.Longitude <= (decimal)MetroManilaCities.MaxLongitude)));

    public async Task<IReadOnlyList<BloodBank>> ListAsync(string? city)
    {
        var query = PublicBanks();
        if (DirectoryInput.Optional(city) is { } c)
            query = query.Where(b => b.City == c);
        return await query.OrderBy(b => b.City).ThenBy(b => b.Name).ToListAsync();
    }

    public async Task<IReadOnlyList<BloodBank>> SearchAsync(string? query)
    {
        var term = DirectoryInput.Optional(query);
        if (term is null || term.Length < 2)
            return [];

        // Compare lower-cased values so the search is case-insensitive under any collation (incl. SQLite in tests).
        term = term[..Math.Min(term.Length, 80)].ToLowerInvariant();
        return await PublicBanks()
            .Where(b => b.Name.ToLower().Contains(term)
                || (b.AddressLine != null && b.AddressLine.ToLower().Contains(term))
                || b.City.ToLower().Contains(term))
            .OrderBy(b => b.Name).ThenBy(b => b.City)
            .Take(10)
            .ToListAsync();
    }

    public Task<BloodBank?> FindPublicAsync(int id) =>
        PublicBanks().FirstOrDefaultAsync(b => b.BloodBankId == id);

    public Task<BloodBank?> FindPublicAsync(string name, string city) =>
        PublicBanks().FirstOrDefaultAsync(b => b.Name == name && b.City == city);

    public async Task<IReadOnlyList<string>> CitiesAsync() =>
        await PublicBanks().Select(b => b.City).Distinct().OrderBy(c => c).ToListAsync();

    public async Task<IReadOnlyList<BloodBank>> ListAllAsync() =>
        await db.BloodBanks.AsNoTracking().OrderBy(b => b.City).ThenBy(b => b.Name).ToListAsync();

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
        if (!PublicCities.Contains(city))
            errors.Add((nameof(vm.City), "Select a Metro Manila city or municipality."));

        if (vm.Latitude.HasValue != vm.Longitude.HasValue)
            errors.Add((nameof(vm.Latitude), "Enter both coordinates or leave both blank."));
        else if (vm.Latitude is { } latitude && vm.Longitude is { } longitude &&
                 (latitude < (decimal)MetroManilaCities.MinLatitude ||
                  latitude > (decimal)MetroManilaCities.MaxLatitude ||
                  longitude < (decimal)MetroManilaCities.MinLongitude ||
                  longitude > (decimal)MetroManilaCities.MaxLongitude))
            errors.Add((nameof(vm.Latitude), "The location must be inside Metro Manila."));
        if (errors.Count > 0)
            return errors;

        bank.Name = name;
        bank.AddressLine = DirectoryInput.Optional(vm.AddressLine);
        bank.City = city;
        bank.Latitude = vm.Latitude is { } lat ? Math.Round(lat, 5) : null;
        bank.Longitude = vm.Longitude is { } lng ? Math.Round(lng, 5) : null;
        bank.Phone = DirectoryInput.Optional(vm.Phone);
        bank.Hours = DirectoryInput.Optional(vm.Hours);
        return errors;
    }
}
