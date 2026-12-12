using Dugtong.Models;
using Dugtong.ViewModels.Directory;

namespace Dugtong.Services;

/// <summary>The admin-managed list of blood banks across the Philippines. Role checks belong to the controller.</summary>
public interface IBloodBankService
{
    /// <summary>Sorted by City, then Name. A blank <paramref name="city"/> lists every bank.</summary>
    Task<IReadOnlyList<BloodBank>> ListAsync(string? city);

    /// <summary>Distinct cities that have a blood bank, sorted.</summary>
    Task<IReadOnlyList<string>> CitiesAsync();

    Task<BloodBank?> FindAsync(int id);

    Task<DirectoryResult> CreateAsync(BloodBankFormViewModel vm);

    Task<DirectoryResult> UpdateAsync(int id, BloodBankFormViewModel vm);

    /// <summary>False when no bank has that id.</summary>
    Task<bool> DeleteAsync(int id);
}
