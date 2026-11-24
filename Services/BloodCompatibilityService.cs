using Dugtong.Models.Enums;

namespace Dugtong.Services;

/// <summary>
/// Red blood cell compatibility (AGENTS.md section 6.2). The single source of truth;
/// all three methods are derived from the one table below.
/// </summary>
public class BloodCompatibilityService : IBloodCompatibilityService
{
    private static readonly BloodType[] AllTypes = Enum.GetValues<BloodType>();

    private static readonly IReadOnlyDictionary<BloodType, IReadOnlyList<BloodType>> DonateTo =
        new Dictionary<BloodType, IReadOnlyList<BloodType>>
        {
            [BloodType.ONegative] = AllTypes,
            [BloodType.OPositive] = [BloodType.OPositive, BloodType.APositive, BloodType.BPositive, BloodType.ABPositive],
            [BloodType.ANegative] = [BloodType.ANegative, BloodType.APositive, BloodType.ABNegative, BloodType.ABPositive],
            [BloodType.APositive] = [BloodType.APositive, BloodType.ABPositive],
            [BloodType.BNegative] = [BloodType.BNegative, BloodType.BPositive, BloodType.ABNegative, BloodType.ABPositive],
            [BloodType.BPositive] = [BloodType.BPositive, BloodType.ABPositive],
            [BloodType.ABNegative] = [BloodType.ABNegative, BloodType.ABPositive],
            [BloodType.ABPositive] = [BloodType.ABPositive],
        };

    private static readonly IReadOnlyDictionary<BloodType, IReadOnlyList<BloodType>> ReceiveFrom =
        AllTypes.ToDictionary(
            recipient => recipient,
            recipient => (IReadOnlyList<BloodType>)AllTypes.Where(donor => DonateTo[donor].Contains(recipient)).ToArray());

    public IReadOnlyList<BloodType> CanDonateTo(BloodType donor) => DonateTo[donor];

    public IReadOnlyList<BloodType> CanReceiveFrom(BloodType recipient) => ReceiveFrom[recipient];

    public bool IsCompatible(BloodType donor, BloodType recipient) => DonateTo[donor].Contains(recipient);
}
