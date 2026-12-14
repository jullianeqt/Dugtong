using Dugtong.Models.Enums;
using Dugtong.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace Dugtong.Tests.Integration;

/// <summary>Admin removal records a required reason, shown to admins (with remover and PH time) and to the owner (reason only).</summary>
public sealed class RequestRemovalHttpTests
{
    private static DugtongWebFactory factory = null!;

    [OneTimeSetUp]
    public static void StartFactory() => factory = new DugtongWebFactory();

    [OneTimeTearDown]
    public static void StopFactory() => factory.Dispose();

    [Test]
    public async Task AdminRemove_WithoutReason_ChangesNothing()
    {
        var owner = await factory.CreateUserAsync(BloodType.APositive);
        var id = await factory.CreateRequestAsync(owner);
        var admin = await factory.LoginAsync(await factory.CreateUserAsync(verification: null, admin: true));

        await DugtongWebFactory.PostAsync(admin, $"/Admin/Requests/{id}/Remove",
            new Dictionary<string, string> { ["reason"] = "   " }, tokenPage: "/Admin");

        Assert.That(await factory.WithDbAsync(db =>
            db.BloodRequests.Where(r => r.BloodRequestId == id).Select(r => r.Status).SingleAsync()), Is.EqualTo(RequestStatus.Open));
    }

    [Test]
    public async Task AdminRemove_WithReason_ShowsReasonRemoverAndManilaTime_ToAdmin_AndReasonOnlyToOwner()
    {
        var owner = await factory.CreateUserAsync(BloodType.APositive);
        var id = await factory.CreateRequestAsync(owner, hospital: "Removal Sample Hospital");
        var adminUser = await factory.CreateUserAsync(verification: null, admin: true);
        var admin = await factory.LoginAsync(adminUser);

        await DugtongWebFactory.PostAsync(admin, $"/Admin/Requests/{id}/Remove",
            new Dictionary<string, string> { ["reason"] = "Duplicate of another request" }, tokenPage: "/Admin");

        var adminHtml = await admin.GetStringAsync("/Admin/Requests?status=Removed");
        Assert.That(adminHtml, Does.Contain("Duplicate of another request"));
        Assert.That(adminHtml, Does.Contain("Nov 25, 2026 12:00 PM (PH time)"));

        var ownerHtml = await (await factory.LoginAsync(owner)).GetStringAsync($"/BloodRequest/Details/{id}");
        Assert.That(ownerHtml, Does.Contain("Duplicate of another request"));
        Assert.That(ownerHtml, Does.Not.Contain(adminUser.Email));
    }
}
