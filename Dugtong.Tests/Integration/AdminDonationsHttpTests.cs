using System.Net;
using Dugtong.Models;
using Dugtong.Models.Enums;
using Dugtong.Tests.Infrastructure;

namespace Dugtong.Tests.Integration;

public sealed class AdminDonationsHttpTests(DugtongWebFactory factory) : IClassFixture<DugtongWebFactory>
{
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

    [Theory]
    [InlineData("/Admin/Donations")]
    [InlineData("/Admin/Donations/Export")]
    public async Task Donations_AreDeniedForOrdinaryUsers_AndAnonymous(string url)
    {
        var anonymous = await factory.NewClient().GetAsync(url);
        Assert.Equal(HttpStatusCode.Redirect, anonymous.StatusCode);

        var client = await factory.LoginAsync(await factory.CreateUserAsync());
        var response = await client.GetAsync(url);
        Assert.True(response.StatusCode is HttpStatusCode.Forbidden or HttpStatusCode.Redirect);
        if (response.StatusCode == HttpStatusCode.Redirect)
            Assert.Contains("AccessDenied", response.Headers.Location!.OriginalString);
    }

    [Fact]
    public async Task Admin_SeesDonationList_WithDonorName()
    {
        await SeedDonationAsync("Listed Sample Hospital");
        var client = await factory.LoginAsync(await factory.CreateUserAsync(verification: null, admin: true));

        var html = await client.GetStringAsync("/Admin/Donations");

        Assert.Contains("Listed Sample Hospital", html);
        Assert.Contains("Donation Sample Donor", html);
    }

    [Fact]
    public async Task Admin_InvalidRange_ShowsErrorAndNoRows()
    {
        await SeedDonationAsync("Hidden By Range Hospital");
        var client = await factory.LoginAsync(await factory.CreateUserAsync(verification: null, admin: true));

        var html = await client.GetStringAsync("/Admin/Donations?from=2026-12-01&to=2026-01-01");

        Assert.Contains("start date must be on or before", html);
        Assert.DoesNotContain("Hidden By Range Hospital", html);
    }

    [Fact]
    public async Task Admin_CanExportCsv()
    {
        await SeedDonationAsync("Exported Sample Hospital");
        var client = await factory.LoginAsync(await factory.CreateUserAsync(verification: null, admin: true));

        var response = await client.GetAsync("/Admin/Donations/Export?from=2026-11-01&to=2026-11-30");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.StartsWith("text/csv", response.Content.Headers.ContentType!.ToString());
        Assert.Contains("attachment", response.Content.Headers.ContentDisposition!.ToString());
        var csv = await response.Content.ReadAsStringAsync();
        Assert.Contains("Date,Donor,Donor blood type", csv);
        Assert.Contains($"2026-11-20,Donation Sample Donor,{BloodType.ONegative.GetDisplayName()},Exported Sample Hospital", csv);

        var bad = await client.GetAsync("/Admin/Donations/Export?from=2026-12-01&to=2026-01-01");
        Assert.Equal(HttpStatusCode.BadRequest, bad.StatusCode);
    }
}
