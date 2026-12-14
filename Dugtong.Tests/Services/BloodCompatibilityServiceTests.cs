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

    public static IEnumerable<TestCaseData> AllPairs()
    {
        for (var d = 0; d < 8; d++)
            for (var r = 0; r < 8; r++)
                yield return new TestCaseData(MatrixOrder[d], MatrixOrder[r], Matrix[d][r] == 1);
    }

    public static IEnumerable<TestCaseData> AllPairsWithoutExpectation()
    {
        foreach (var d in All)
            foreach (var r in All)
                yield return new TestCaseData(d, r);
    }

    // U1
    [TestCaseSource(nameof(AllPairs))]
    public void IsCompatible_MatchesMatrix(BloodType donor, BloodType recipient, bool expected)
    {
        Assert.That(_sut.IsCompatible(donor, recipient), Is.EqualTo(expected));
    }

    [Test]
    public void IsCompatible_HasExactly27CompatiblePairsOutOf64()
    {
        var pairs = (from d in All from r in All select (d, r)).ToList();
        Assert.That(pairs.Count, Is.EqualTo(64));
        Assert.That(pairs.Count(p => _sut.IsCompatible(p.d, p.r)), Is.EqualTo(27));
    }

    // U2
    [Test]
    public void CanDonateTo_ONegative_IsAllEightTypes()
    {
        Assert.That(_sut.CanDonateTo(BloodType.ONegative), Is.EqualTo(All));
    }

    // U3
    [Test]
    public void CanDonateTo_ABPositive_IsOnlyABPositive()
    {
        Assert.That(_sut.CanDonateTo(BloodType.ABPositive), Is.EqualTo([BloodType.ABPositive]));
    }

    // U4
    [Test]
    public void CanReceiveFrom_ABPositive_IsAllEightTypes()
    {
        Assert.That(_sut.CanReceiveFrom(BloodType.ABPositive), Is.EqualTo(All));
    }

    // U5
    [Test]
    public void CanReceiveFrom_ONegative_IsOnlyONegative()
    {
        Assert.That(_sut.CanReceiveFrom(BloodType.ONegative), Is.EqualTo([BloodType.ONegative]));
    }

    // U6
    [Test]
    public void CanReceiveFrom_APositive_IsOMinusOPlusAMinusAPlus()
    {
        Assert.That(_sut.CanReceiveFrom(BloodType.APositive), Is.EqualTo([BloodType.ONegative, BloodType.OPositive, BloodType.ANegative, BloodType.APositive]));
    }

    // U7
    [TestCaseSource(nameof(AllPairsWithoutExpectation))]
    public void ThreeMethods_Agree(BloodType donor, BloodType recipient)
    {
        var viaIsCompatible = _sut.IsCompatible(donor, recipient);
        Assert.That(_sut.CanDonateTo(donor).Contains(recipient), Is.EqualTo(viaIsCompatible));
        Assert.That(_sut.CanReceiveFrom(recipient).Contains(donor), Is.EqualTo(viaIsCompatible));
    }
}
