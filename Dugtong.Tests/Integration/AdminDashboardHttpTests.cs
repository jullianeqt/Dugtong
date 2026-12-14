using Dugtong.Models.Enums;
using Dugtong.Tests.Infrastructure;

namespace Dugtong.Tests.Integration;

/// <summary>QA #57: the admin dashboard must show request times as stored (naive Manila local), not shifted by +8 h.</summary>
public sealed class AdminDashboardHttpTests
{
    private static DugtongWebFactory factory = null!;

    [OneTimeSetUp]
    public static void StartFactory() => factory = new DugtongWebFactory();

    [OneTimeTearDown]
    public static void StopFactory() => factory.Dispose();

    [Test]
    public async Task RecentRequests_ShowPostedTimeInManilaTime_NotShiftedByEightHours()
    {
        var requester = await factory.CreateUserAsync(BloodType.APositive);
        await factory.CreateRequestAsync(requester, hospital: "Posted Time Sample Hospital");
        var admin = await factory.CreateUserAsync(verification: null, admin: true);
        var client = await factory.LoginAsync(admin);

        var html = await client.GetStringAsync("/Admin");

        // The fixed clock is 12:00 PM in Manila (04:00 UTC); CreatedAt is stored as UTC and displayed in Manila time.
        Assert.That(html, Does.Contain("Posted Time Sample Hospital"));
        Assert.That(html, Does.Contain("Nov 25, 2026 12:00 PM (PH time)"));
        Assert.That(html, Does.Not.Contain("Nov 25, 2026 8:00 PM (PH time)"));
    }
}
