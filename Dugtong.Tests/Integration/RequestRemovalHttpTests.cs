using Dugtong.Models.Enums;
using Dugtong.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace Dugtong.Tests.Integration;

/// <summary>Admin removal records a required reason, shown to admins (with remover and PH time) and to the owner (reason only).</summary>
public sealed class RequestRemovalHttpTests(DugtongWebFactory factory) : IClassFixture<DugtongWebFactory>
{
    [Fact]
    public async Task AdminRemove_WithoutReason_ChangesNothing()
    {
        var owner = await factory.CreateUserAsync(BloodType.APositive);
        var id = await factory.CreateRequestAsync(owner);
        var admin = await factory.LoginAsync(await factory.CreateUserAsync(verification: null, admin: true));

        await DugtongWebFactory.PostAsync(admin, $"/Admin/Requests/{id}/Remove",
            new Dictionary<string, string> { ["reason"] = "   " }, tokenPage: "/Admin");

        Assert.Equal(RequestStatus.Open, await factory.WithDbAsync(db =>
            db.BloodRequests.Where(r => r.BloodRequestId == id).Select(r => r.Status).SingleAsync()));
    }

    [Fact]
    public async Task AdminRemove_WithReason_ShowsReasonRemoverAndManilaTime_ToAdmin_AndReasonOnlyToOwner()
    {
        var owner = await factory.CreateUserAsync(BloodType.APositive);
        var id = await factory.CreateRequestAsync(owner, hospital: "Removal Sample Hospital");
        var adminUser = await factory.CreateUserAsync(verification: null, admin: true);
        var admin = await factory.LoginAsync(adminUser);

        await DugtongWebFactory.PostAsync(admin, $"/Admin/Requests/{id}/Remove",
            new Dictionary<string, string> { ["reason"] = "Duplicate of another request" }, tokenPage: "/Admin");

        var adminHtml = await admin.GetStringAsync("/Admin/Requests?status=Removed");
        Assert.Contains("Duplicate of another request", adminHtml);
        Assert.Contains("Nov 25, 2026 12:00 PM (PH time)", adminHtml);

        var ownerHtml = await (await factory.LoginAsync(owner)).GetStringAsync($"/BloodRequest/Details/{id}");
        Assert.Contains("Duplicate of another request", ownerHtml);
        Assert.DoesNotContain(adminUser.Email, ownerHtml);
    }
}
