using Dugtong.Models;
using Dugtong.ViewModels.Directory;

namespace Dugtong.Services;

/// <summary>The Metro Manila public blood bank directory and its admin management. Role checks belong to the controller.</summary>
public interface IBloodBankService
{
    /// <summary>Public Metro Manila banks, sorted by City, then Name. A blank city lists every public bank.</summary>
    Task<IReadOnlyList<BloodBank>> ListAsync(string? city);

    /// <summary>Distinct cities that have a public Metro Manila blood bank, sorted.</summary>
    Task<IReadOnlyList<string>> CitiesAsync();

    /// <summary>All banks for admin correction or removal, including legacy out-of-region records.</summary>
    Task<IReadOnlyList<BloodBank>> ListAllAsync();

    Task<BloodBank?> FindAsync(int id);

    Task<DirectoryResult> CreateAsync(BloodBankFormViewModel vm);

    Task<DirectoryResult> UpdateAsync(int id, BloodBankFormViewModel vm);

    /// <summary>False when no bank has that id.</summary>
    Task<bool> DeleteAsync(int id);
}
