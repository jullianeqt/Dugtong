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

    [Fact]
    public async Task GetAsync_ReturnsStoredMode()
    {
        var (_, sut) = await ArrangeAsync(AccountMode.Requester);
        Assert.Equal(AccountMode.Requester, await sut.GetAsync("u1"));
    }

    [Fact]
    public async Task SwitchAsync_FlipsBackAndForth_AndPersists()
    {
        var (db, sut) = await ArrangeAsync(AccountMode.Donor);

        Assert.Equal(AccountMode.Requester, await sut.SwitchAsync("u1"));
        Assert.Equal(AccountMode.Requester, (await db.Users.AsNoTracking().SingleAsync()).ActiveMode);

        Assert.Equal(AccountMode.Donor, await sut.SwitchAsync("u1"));
        Assert.Equal(AccountMode.Donor, await sut.GetAsync("u1"));
    }

    [Fact]
    public async Task SwitchAsync_UnknownUser_Throws()
    {
        var (_, sut) = await ArrangeAsync(AccountMode.Donor);
        await Assert.ThrowsAsync<InvalidOperationException>(() => sut.SwitchAsync("nope"));
    }

    [Fact]
    public void Switch_Action_IsPostOnlyWithAntiforgery()
    {
        var method = typeof(AccountModeController).GetMethod(nameof(AccountModeController.Switch))!;
        Assert.NotNull(Attribute.GetCustomAttribute(method, typeof(HttpPostAttribute)));
        Assert.NotNull(Attribute.GetCustomAttribute(method, typeof(ValidateAntiForgeryTokenAttribute)));
    }
}
