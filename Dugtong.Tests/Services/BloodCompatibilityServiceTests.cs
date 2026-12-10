using Dugtong.Models.Enums;
using Dugtong.Services;

namespace Dugtong.Tests.Services;

public class BloodCompatibilityServiceTests
{
    private static readonly BloodType[] All = Enum.GetValues<BloodType>();

    // Independently written matrix: rows = donor, columns = recipient,
    // order O-, O+, A-, A+, B-, B+, AB-, AB+ (docs/blood-compatibility.md).
    private static readonly int[][] Matrix =
    [
        [1, 1, 1, 1, 1, 1, 1, 1], // O-
        [0, 1, 0, 1, 0, 1, 0, 1], // O+
        [0, 0, 1, 1, 0, 0, 1, 1], // A-
        [0, 0, 0, 1, 0, 0, 0, 1], // A+
        [0, 0, 0, 0, 1, 1, 1, 1], // B-
        [0, 0, 0, 0, 0, 1, 0, 1], // B+
        [0, 0, 0, 0, 0, 0, 1, 1], // AB-
        [0, 0, 0, 0, 0, 0, 0, 1], // AB+
    ];

    private static readonly BloodType[] MatrixOrder =
    [
        BloodType.ONegative, BloodType.OPositive, BloodType.ANegative, BloodType.APositive,
        BloodType.BNegative, BloodType.BPositive, BloodType.ABNegative, BloodType.ABPositive,
    ];

    private readonly BloodCompatibilityService _sut = new();

    public static TheoryData<BloodType, BloodType, bool> AllPairs()
    {
        var data = new TheoryData<BloodType, BloodType, bool>();
        for (var d = 0; d < 8; d++)
            for (var r = 0; r < 8; r++)
                data.Add(MatrixOrder[d], MatrixOrder[r], Matrix[d][r] == 1);
        return data;
    }

    public static TheoryData<BloodType, BloodType> AllPairsWithoutExpectation()
    {
        var data = new TheoryData<BloodType, BloodType>();
        foreach (var d in All)
            foreach (var r in All)
                data.Add(d, r);
        return data;
    }

    // U1
    [Theory]
    [MemberData(nameof(AllPairs))]
    public void IsCompatible_MatchesMatrix(BloodType donor, BloodType recipient, bool expected)
    {
        Assert.Equal(expected, _sut.IsCompatible(donor, recipient));
    }

    [Fact]
    public void IsCompatible_HasExactly27CompatiblePairsOutOf64()
    {
        var pairs = (from d in All from r in All select (d, r)).ToList();
        Assert.Equal(64, pairs.Count);
        Assert.Equal(27, pairs.Count(p => _sut.IsCompatible(p.d, p.r)));
    }

    // U2
    [Fact]
    public void CanDonateTo_ONegative_IsAllEightTypes()
    {
        Assert.Equal(All, _sut.CanDonateTo(BloodType.ONegative));
    }

    // U3
    [Fact]
    public void CanDonateTo_ABPositive_IsOnlyABPositive()
    {
        Assert.Equal([BloodType.ABPositive], _sut.CanDonateTo(BloodType.ABPositive));
    }

    // U4
    [Fact]
    public void CanReceiveFrom_ABPositive_IsAllEightTypes()
    {
        Assert.Equal(All, _sut.CanReceiveFrom(BloodType.ABPositive));
    }

    // U5
    [Fact]
    public void CanReceiveFrom_ONegative_IsOnlyONegative()
    {
        Assert.Equal([BloodType.ONegative], _sut.CanReceiveFrom(BloodType.ONegative));
    }

    // U6
    [Fact]
    public void CanReceiveFrom_APositive_IsOMinusOPlusAMinusAPlus()
    {
        Assert.Equal(
            [BloodType.ONegative, BloodType.OPositive, BloodType.ANegative, BloodType.APositive],
            _sut.CanReceiveFrom(BloodType.APositive));
    }

    // U7
    [Theory]
    [MemberData(nameof(AllPairsWithoutExpectation))]
    public void ThreeMethods_Agree(BloodType donor, BloodType recipient)
    {
        var viaIsCompatible = _sut.IsCompatible(donor, recipient);
        Assert.Equal(viaIsCompatible, _sut.CanDonateTo(donor).Contains(recipient));
        Assert.Equal(viaIsCompatible, _sut.CanReceiveFrom(recipient).Contains(donor));
    }
}
