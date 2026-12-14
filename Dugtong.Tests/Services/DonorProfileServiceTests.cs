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
        return (db, new DonorProfileService(db, new DistanceService(), new AccountVerificationService(db, time), time), time);
    }

    [Test]
    public async Task Toggle_FlipsAvailability_SetsUpdatedAt_AndPersists()
    {
        var (db, sut, time) = await ArrangeAsync();
        time.Advance(TimeSpan.FromHours(1));

        Assert.That(await sut.ToggleAvailabilityAsync("u1"), Is.False);
        var p = await db.DonorProfiles.AsNoTracking().SingleAsync(x => x.UserId == "u1");
        Assert.That(p.IsAvailable, Is.False);
        Assert.That(p.UpdatedAt, Is.EqualTo(Start.UtcDateTime.AddHours(1)));

        Assert.That(await sut.ToggleAvailabilityAsync("u1"), Is.True);
    }

    [Test]
    public async Task Toggle_OnlyChangesTheCallersProfile()
    {
        var (db, sut, _) = await ArrangeAsync();
        await sut.ToggleAvailabilityAsync("u1");
        Assert.That((await db.DonorProfiles.AsNoTracking().SingleAsync(x => x.UserId == "u2")).IsAvailable, Is.True);
    }

    [Test]
    public async Task Toggle_UnknownUser_ReturnsNull()
    {
        var (_, sut, _) = await ArrangeAsync();
        Assert.That(await sut.ToggleAvailabilityAsync("nobody"), Is.Null);
    }

    [Test]
    public async Task SaveLocation_Inside_RoundsTo5Decimals_AndStamps()
    {
        var (db, sut, _) = await ArrangeAsync();
        Assert.That(await sut.SaveLocationAsync("u1", 14.599512345, 120.984198765), Is.EqualTo(LocationSaveResult.Saved));
        var u = await db.Users.AsNoTracking().SingleAsync(x => x.Id == "u1");
        Assert.That(u.Latitude, Is.EqualTo(14.59951m));
        Assert.That(u.Longitude, Is.EqualTo(120.98420m));
        Assert.That(u.LocationUpdatedAt, Is.EqualTo(Start.UtcDateTime));
    }

    [TestCase(14.2, 121.0)]   // Laguna side
    [TestCase(14.6, 122.0)]
    [TestCase(double.NaN, 121.0)]
    public async Task SaveLocation_Outside_IsRejected_NothingSaved(double lat, double lng)
    {
        var (db, sut, _) = await ArrangeAsync();
        Assert.That(await sut.SaveLocationAsync("u1", lat, lng), Is.EqualTo(LocationSaveResult.OutsideMetroManila));
        var u = await db.Users.AsNoTracking().SingleAsync(x => x.Id == "u1");
        Assert.That(u.Latitude, Is.Null);
        Assert.That(u.Longitude, Is.Null);
        Assert.That(u.LocationUpdatedAt, Is.Null);
    }

    [Test]
    public async Task SaveLocation_UnknownUser_NotFound()
    {
        var (_, sut, _) = await ArrangeAsync();
        Assert.That(await sut.SaveLocationAsync("nobody", 14.6, 121.0), Is.EqualTo(LocationSaveResult.NotFound));
    }

    [Test]
    public async Task ClearLocation_NullsCoordinatesAndTimestamp_OnlyForCaller()
    {
        var (db, sut, _) = await ArrangeAsync();
        await sut.SaveLocationAsync("u1", 14.6, 121.0);
        await sut.SaveLocationAsync("u2", 14.6, 121.0);

        Assert.That(await sut.ClearLocationAsync("u1"), Is.True);
        var u1 = await db.Users.AsNoTracking().SingleAsync(x => x.Id == "u1");
        Assert.That(u1.Latitude, Is.Null);
        Assert.That(u1.LocationUpdatedAt, Is.Null);
        Assert.That((await db.Users.AsNoTracking().SingleAsync(x => x.Id == "u2")).Latitude, Is.Not.Null);
        Assert.That(await sut.ClearLocationAsync("nobody"), Is.False);
    }

    private static async Task VerifyAsync(ApplicationDbContext db, string userId)
    {
        db.AccountVerifications.Add(new AccountVerification
        {
            UserId = userId, Status = VerificationStatus.Approved,
            DeclaredBloodType = BloodType.OPositive, SubmittedAt = Start.UtcDateTime.AddDays(-1),
        });
        await db.SaveChangesAsync();
    }

    private static readonly IReadOnlyList<StoredDocument> Docs =
    [
        new(DocumentType.GovernmentId, new StoredFile("2026/11/a.pdf", "id.pdf", "application/pdf", 10)),
        new(DocumentType.BloodDonorCard, new StoredFile("2026/11/b.pdf", "card.pdf", "application/pdf", 10)),
    ];

    private static ProfileUpdate Update(string name = "Test u1", BloodType bt = BloodType.OPositive) =>
        new(name, "09171234567", "1 New St", MetroManilaCity.Makati, bt);

    [Test]
    public async Task Update_ContactChange_VerifiedUser_SavesWithoutReverification()
    {
        var (db, sut, _) = await ArrangeAsync();
        await VerifyAsync(db, "u1");

        Assert.That(await sut.RequiresReverificationAsync("u1", "Test u1", BloodType.OPositive), Is.False);
        Assert.That(await sut.UpdateProfileAsync("u1", Update(), null), Is.EqualTo(ProfileUpdateResult.Saved));

        var u = await db.Users.AsNoTracking().SingleAsync(x => x.Id == "u1");
        Assert.That(u.PhoneNumber, Is.EqualTo("09171234567"));
        Assert.That(u.AddressLine, Is.EqualTo("1 New St"));
        Assert.That(u.City, Is.EqualTo(MetroManilaCity.Makati));
        Assert.That(await db.AccountVerifications.CountAsync(), Is.EqualTo(1));
    }

    [Test]
    public async Task Update_BloodTypeChange_VerifiedUser_WithoutDocs_SavesNothing()
    {
        var (db, sut, _) = await ArrangeAsync();
        await VerifyAsync(db, "u1");

        Assert.That(await sut.RequiresReverificationAsync("u1", "Test u1", BloodType.ANegative), Is.True);
        Assert.That(await sut.UpdateProfileAsync("u1", Update(bt: BloodType.ANegative), null), Is.EqualTo(ProfileUpdateResult.DocumentsRequired));

        Assert.That((await db.Users.AsNoTracking().SingleAsync(x => x.Id == "u1")).AddressLine, Is.EqualTo(""));
        Assert.That(await db.AccountVerifications.CountAsync(), Is.EqualTo(1));
    }

    [Test]
    public async Task Update_BloodTypeChange_CreatesPending_WithDocs_KeepsOldProfileBloodType()
    {
        var (db, sut, _) = await ArrangeAsync();
        await VerifyAsync(db, "u1");
        var verifications = new AccountVerificationService(db, new FakeTimeProvider(Start.AddMinutes(5)));
        var sut2 = new DonorProfileService(db, new DistanceService(), verifications, new FakeTimeProvider(Start.AddMinutes(5)));

        Assert.That(await sut2.UpdateProfileAsync("u1", Update(bt: BloodType.ANegative), Docs), Is.EqualTo(ProfileUpdateResult.ReverificationStarted));

        var latest = await verifications.GetLatestAsync("u1");
        Assert.That(latest!.Status, Is.EqualTo(VerificationStatus.Pending));
        Assert.That(latest.DeclaredBloodType, Is.EqualTo(BloodType.ANegative));
        Assert.That(latest.Documents.Count, Is.EqualTo(2));
        Assert.That(await verifications.IsVerifiedAsync("u1"), Is.False);
        Assert.That((await db.DonorProfiles.AsNoTracking().SingleAsync(x => x.UserId == "u1")).BloodType, Is.EqualTo(BloodType.OPositive));
    }

    [Test]
    public async Task Update_NameChange_VerifiedUser_StartsReverification()
    {
        var (db, _, time) = await ArrangeAsync();
        await VerifyAsync(db, "u1");
        var verifications = new AccountVerificationService(db, time);
        var sut = new DonorProfileService(db, new DistanceService(), verifications, time);
        time.Advance(TimeSpan.FromMinutes(5));

        Assert.That(await sut.UpdateProfileAsync("u1", Update(name: "New Name"), Docs), Is.EqualTo(ProfileUpdateResult.ReverificationStarted));
        Assert.That(await verifications.IsVerifiedAsync("u1"), Is.False);
    }

    [Test]
    public async Task Update_UnverifiedUser_BloodTypeNeverChangesProfile_NoNewVerification()
    {
        var (db, sut, _) = await ArrangeAsync();

        Assert.That(await sut.UpdateProfileAsync("u1", Update(bt: BloodType.ABPositive), null), Is.EqualTo(ProfileUpdateResult.Saved));

        Assert.That((await db.DonorProfiles.AsNoTracking().SingleAsync(x => x.UserId == "u1")).BloodType, Is.EqualTo(BloodType.OPositive));
        Assert.That(await db.AccountVerifications.CountAsync(), Is.EqualTo(0));
    }

    [Test]
    public async Task Update_OnlyAffectsCaller_AndUnknownUserNotFound()
    {
        var (db, sut, _) = await ArrangeAsync();
        await sut.UpdateProfileAsync("u1", Update(), null);
        Assert.That((await db.Users.AsNoTracking().SingleAsync(x => x.Id == "u2")).AddressLine, Is.EqualTo(""));
        Assert.That(await sut.UpdateProfileAsync("nobody", Update(), null), Is.EqualTo(ProfileUpdateResult.NotFound));
    }

    [Test]
    public async Task GetForUser_IncludesUser()
    {
        var (_, sut, _) = await ArrangeAsync();
        var p = await sut.GetForUserAsync("u1");
        Assert.That(p!.User.FullName, Is.EqualTo("Test u1"));
        Assert.That(await sut.GetForUserAsync("nobody"), Is.Null);
    }
}
