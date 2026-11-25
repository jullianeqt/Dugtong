using Dugtong.Models.Enums;

namespace Dugtong.Services;

public interface IAccountModeService
{
    Task<AccountMode> GetAsync(string userId);

    /// <summary>Flips the user's ActiveMode and returns the new mode. The mode only changes the UI.</summary>
    Task<AccountMode> SwitchAsync(string userId);
}
