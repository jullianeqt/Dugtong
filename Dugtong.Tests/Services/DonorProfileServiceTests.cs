using Dugtong.Data;
using Dugtong.Models;
using Dugtong.Models.Enums;
using Dugtong.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Time.Testing;

namespace Dugtong.Tests.Services;

public class DonorProfileServiceTests
{
    private static readonly DateTimeOffset Start = new(2026, 11, 25, 8, 0, 0, TimeSpan.Zero);

    private static ApplicationDbContext NewDb() =>
        new(new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);

    private static async Task<(ApplicationDbContext Db, DonorProfileService Sut, FakeTimeProvider Time)> ArrangeAsync()
    {
        var db = NewDb();
        foreach (var id in new[] { "u1", "u2" })
        {
            db.Users.Add(new ApplicationUser
            {
                Id = id, UserName = id + "@test", FullName = "Test " + id, City = MetroManilaCity.Manila,
            });
            db.DonorProfiles.Add(new DonorProfile
            {
                UserId = id, BloodType = BloodType.OPositive, IsAvailable = true,
                CreatedAt = Start.UtcDateTime, UpdatedAt = Start.UtcDateTime,
            });
        }
        await db.SaveChangesAsync();
        var time = new FakeTimeProvider(Start);
        return (db, new DonorProfileService(db, time), time);
    }

    [Fact]
    public async Task Toggle_FlipsAvailability_SetsUpdatedAt_AndPersists()
    {
        var (db, sut, time) = await ArrangeAsync();
        time.Advance(TimeSpan.FromHours(1));

        Assert.False(await sut.ToggleAvailabilityAsync("u1"));
        var p = await db.DonorProfiles.AsNoTracking().SingleAsync(x => x.UserId == "u1");
        Assert.False(p.IsAvailable);
        Assert.Equal(Start.UtcDateTime.AddHours(1), p.UpdatedAt);

        Assert.True(await sut.ToggleAvailabilityAsync("u1"));
    }

    [Fact]
    public async Task Toggle_OnlyChangesTheCallersProfile()
    {
        var (db, sut, _) = await ArrangeAsync();
        await sut.ToggleAvailabilityAsync("u1");
        Assert.True((await db.DonorProfiles.AsNoTracking().SingleAsync(x => x.UserId == "u2")).IsAvailable);
    }

    [Fact]
    public async Task Toggle_UnknownUser_ReturnsNull()
    {
        var (_, sut, _) = await ArrangeAsync();
        Assert.Null(await sut.ToggleAvailabilityAsync("nobody"));
    }

    [Fact]
    public async Task GetForUser_IncludesUser()
    {
        var (_, sut, _) = await ArrangeAsync();
        var p = await sut.GetForUserAsync("u1");
        Assert.Equal("Test u1", p!.User.FullName);
        Assert.Null(await sut.GetForUserAsync("nobody"));
    }
}
