using Dugtong.Controllers;
using Dugtong.Data;
using Dugtong.Models;
using Dugtong.Models.Enums;
using Dugtong.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Dugtong.Tests.Services;

public class AccountModeServiceTests
{
    private static ApplicationDbContext NewDb()
    {
        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;
        return new ApplicationDbContext(options);
    }

    private static async Task<(ApplicationDbContext Db, AccountModeService Sut)> ArrangeAsync(AccountMode mode)
    {
        var db = NewDb();
        db.Users.Add(new ApplicationUser { Id = "u1", UserName = "u1@test", ActiveMode = mode });
        await db.SaveChangesAsync();
        return (db, new AccountModeService(db));
    }

    [Test]
    public async Task GetAsync_ReturnsStoredMode()
    {
        var (_, sut) = await ArrangeAsync(AccountMode.Requester);
        Assert.That(await sut.GetAsync("u1"), Is.EqualTo(AccountMode.Requester));
    }

    [Test]
    public async Task SwitchAsync_FlipsBackAndForth_AndPersists()
    {
        var (db, sut) = await ArrangeAsync(AccountMode.Donor);

        Assert.That(await sut.SwitchAsync("u1"), Is.EqualTo(AccountMode.Requester));
        Assert.That((await db.Users.AsNoTracking().SingleAsync()).ActiveMode, Is.EqualTo(AccountMode.Requester));

        Assert.That(await sut.SwitchAsync("u1"), Is.EqualTo(AccountMode.Donor));
        Assert.That(await sut.GetAsync("u1"), Is.EqualTo(AccountMode.Donor));
    }

    [Test]
    public async Task SwitchAsync_UnknownUser_Throws()
    {
        var (_, sut) = await ArrangeAsync(AccountMode.Donor);
        await Assert.ThrowsAsync<InvalidOperationException>(() => sut.SwitchAsync("nope"));
    }

    [Test]
    public void Switch_Action_IsPostOnlyWithAntiforgery()
    {
        var method = typeof(AccountModeController).GetMethod(nameof(AccountModeController.Switch))!;
        Assert.That(Attribute.GetCustomAttribute(method, typeof(HttpPostAttribute)), Is.Not.Null);
        Assert.That(Attribute.GetCustomAttribute(method, typeof(ValidateAntiForgeryTokenAttribute)), Is.Not.Null);
    }
}
