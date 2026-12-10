using Dugtong.Models.Enums;

namespace Dugtong.Services;

public interface IBloodCompatibilityService
{
    IReadOnlyList<BloodType> CanDonateTo(BloodType donor);
    IReadOnlyList<BloodType> CanReceiveFrom(BloodType recipient);
    bool IsCompatible(BloodType donor, BloodType recipient);
}
