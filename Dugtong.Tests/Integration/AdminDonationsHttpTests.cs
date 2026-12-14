using System.Net;
using Dugtong.Models;
using Dugtong.Models.Enums;
using Dugtong.Tests.Infrastructure;

namespace Dugtong.Tests.Integration;

public sealed class AdminDonationsHttpTests
{
    private static DugtongWebFactory factory = null!;

    [OneTimeSetUp]
    public static void StartFactory() => factory = new DugtongWebFactory();

    [OneTimeTearDown]
    public static void StopFactory() => factory.Dispose();

    private async Task<TestUser> SeedDonationAsync(string hospital)
    {
        var donor = await factory.CreateUserAsync(BloodType.ONegative, fullName: "Donation Sample Donor");
        await factory.WithDbAsync(async db =>
        {
            db.DonationHistories.Add(new DonationHistory
            {
                DonorProfileId = donor.DonorProfileId, DonationDate = new DateOnly(2026, 11, 20),
                Hospital = hospital, CreatedAt = factory.LocalNow,
            });
            await db.SaveChangesAsync();
        });
        return donor;
    }

    [TestCase("/Admin/Donations")]
    [TestCase("/Admin/Donations/Export")]
    public async Task Donations_AreDeniedForOrdinaryUsers_AndAnonymous(string url)
    {
        var anonymous = await factory.NewClient().GetAsync(url);
        Assert.That(anonymous.StatusCode, Is.EqualTo(HttpStatusCode.Redirect));

        var client = await factory.LoginAsync(await factory.CreateUserAsync());
        var response = await client.GetAsync(url);
        Assert.That(response.StatusCode is HttpStatusCode.Forbidden or HttpStatusCode.Redirect, Is.True);
        if (response.StatusCode == HttpStatusCode.Redirect)
            Assert.That(response.Headers.Location!.OriginalString, Does.Contain("AccessDenied"));
    }

    [Test]
    public async Task Admin_SeesDonationList_WithDonorName()
    {
        await SeedDonationAsync("Listed Sample Hospital");
        var client = await factory.LoginAsync(await factory.CreateUserAsync(verification: null, admin: true));

        var html = await client.GetStringAsync("/Admin/Donations");

        Assert.That(html, Does.Contain("Listed Sample Hospital"));
        Assert.That(html, Does.Contain("Donation Sample Donor"));
    }

    [Test]
    public async Task Admin_InvalidRange_ShowsErrorAndNoRows()
    {
        await SeedDonationAsync("Hidden By Range Hospital");
        var client = await factory.LoginAsync(await factory.CreateUserAsync(verification: null, admin: true));

        var html = await client.GetStringAsync("/Admin/Donations?from=2026-12-01&to=2026-01-01");

        Assert.That(html, Does.Contain("start date must be on or before"));
        Assert.That(html, Does.Not.Contain("Hidden By Range Hospital"));
    }

    [Test]
    public async Task Admin_CanExportCsv()
    {
        await SeedDonationAsync("Exported Sample Hospital");
        var client = await factory.LoginAsync(await factory.CreateUserAsync(verification: null, admin: true));

        var response = await client.GetAsync("/Admin/Donations/Export?from=2026-11-01&to=2026-11-30");

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        Assert.That(response.Content.Headers.ContentType!.ToString(), Does.StartWith("text/csv"));
        Assert.That(response.Content.Headers.ContentDisposition!.ToString(), Does.Contain("attachment"));
        var csv = await response.Content.ReadAsStringAsync();
        Assert.That(csv, Does.Contain("Date,Donor,Donor blood type"));
        Assert.That(csv, Does.Contain($"2026-11-20,Donation Sample Donor,{BloodType.ONegative.GetDisplayName()},Exported Sample Hospital"));

        var bad = await client.GetAsync("/Admin/Donations/Export?from=2026-12-01&to=2026-01-01");
        Assert.That(bad.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest));
    }
}
