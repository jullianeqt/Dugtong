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
        return (db, new DonorProfileService(db, new DistanceService(), time), time);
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
    public async Task SaveLocation_Inside_RoundsTo5Decimals_AndStamps()
    {
        var (db, sut, _) = await ArrangeAsync();
        Assert.Equal(LocationSaveResult.Saved, await sut.SaveLocationAsync("u1", 14.599512345, 120.984198765));
        var u = await db.Users.AsNoTracking().SingleAsync(x => x.Id == "u1");
        Assert.Equal(14.59951m, u.Latitude);
        Assert.Equal(120.98420m, u.Longitude);
        Assert.Equal(Start.UtcDateTime, u.LocationUpdatedAt);
    }

    [Theory]
    [InlineData(14.2, 121.0)]   // Laguna side
    [InlineData(14.6, 122.0)]
    [InlineData(double.NaN, 121.0)]
    public async Task SaveLocation_Outside_IsRejected_NothingSaved(double lat, double lng)
    {
        var (db, sut, _) = await ArrangeAsync();
        Assert.Equal(LocationSaveResult.OutsideMetroManila, await sut.SaveLocationAsync("u1", lat, lng));
        var u = await db.Users.AsNoTracking().SingleAsync(x => x.Id == "u1");
        Assert.Null(u.Latitude);
        Assert.Null(u.Longitude);
        Assert.Null(u.LocationUpdatedAt);
    }

    [Fact]
    public async Task SaveLocation_UnknownUser_NotFound()
    {
        var (_, sut, _) = await ArrangeAsync();
        Assert.Equal(LocationSaveResult.NotFound, await sut.SaveLocationAsync("nobody", 14.6, 121.0));
    }

    [Fact]
    public async Task ClearLocation_NullsCoordinatesAndTimestamp_OnlyForCaller()
    {
        var (db, sut, _) = await ArrangeAsync();
        await sut.SaveLocationAsync("u1", 14.6, 121.0);
        await sut.SaveLocationAsync("u2", 14.6, 121.0);

        Assert.True(await sut.ClearLocationAsync("u1"));
        var u1 = await db.Users.AsNoTracking().SingleAsync(x => x.Id == "u1");
        Assert.Null(u1.Latitude);
        Assert.Null(u1.LocationUpdatedAt);
        Assert.NotNull((await db.Users.AsNoTracking().SingleAsync(x => x.Id == "u2")).Latitude);
        Assert.False(await sut.ClearLocationAsync("nobody"));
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
