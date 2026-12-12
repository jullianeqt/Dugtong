using System.Net;
using System.Text.RegularExpressions;
using Dugtong.Models;
using Dugtong.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace Dugtong.Tests.Integration;

/// <summary>Admin management of blood banks, blood drives and stories (Admin/BloodBanks, Admin/BloodDrives, Admin/Stories).</summary>
public sealed class AdminContentHttpTests(DugtongWebFactory factory) : IClassFixture<DugtongWebFactory>
{
    private async Task<HttpClient> AdminAsync() =>
        await factory.LoginAsync(await factory.CreateUserAsync(verification: null, admin: true));

    private static Dictionary<string, string> BankForm(string name, string lat = "14.59951", string lng = "120.98422") => new()
    {
        ["Name"] = name,
        ["AddressLine"] = "1 Sample Street",
        ["City"] = "Manila",
        ["Latitude"] = lat,
        ["Longitude"] = lng,
        ["Phone"] = "(02) 8000 0000",
        ["Hours"] = "Mon-Fri 8:00 AM-5:00 PM",
    };

    private Task<int> AddBankAsync(string name) =>
        factory.WithDbAsync(async db =>
        {
            var bank = new BloodBank
            {
                Name = name, City = "Sample City", Latitude = 14.59951m, Longitude = 120.98422m,
                CreatedAt = factory.LocalNow, UpdatedAt = factory.LocalNow,
            };
            db.BloodBanks.Add(bank);
            await db.SaveChangesAsync();
            return bank.BloodBankId;
        });

    private Task<int> CountBanksAsync(string name) =>
        factory.WithDbAsync(db => db.BloodBanks.CountAsync(b => b.Name == name));

    // ---- Blood banks ----

    [Fact]
    public async Task BloodBank_Create_WithValidData_SavesRowAndRedirectsToList()
    {
        var admin = await AdminAsync();

        var response = await DugtongWebFactory.PostAsync(admin, "/Admin/BloodBanks/New", BankForm("  Create Sample Blood Bank  "), tokenPage: "/Admin");

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Equal("/Admin/BloodBanks", response.Headers.Location!.OriginalString);
        var bank = await factory.WithDbAsync(db => db.BloodBanks.SingleAsync(b => b.Name == "Create Sample Blood Bank"));
        Assert.Equal("Manila", bank.City);
        Assert.Equal(14.59951m, bank.Latitude);
        Assert.Equal(120.98422m, bank.Longitude);
        Assert.Equal("(02) 8000 0000", bank.Phone);
        Assert.Contains("Create Sample Blood Bank", await admin.GetStringAsync("/Admin/BloodBanks"));
    }

    [Fact]
    public async Task BloodBank_Create_OutsideMetroManila_RerendersFormWithErrorAndSavesNothing()
    {
        var admin = await AdminAsync();

        var response = await DugtongWebFactory.PostAsync(admin, "/Admin/BloodBanks/New",
            BankForm("Cebu Sample Blood Bank", lat: "10.31570", lng: "123.88540"), tokenPage: "/Admin");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("The location must be inside Metro Manila.", await response.Content.ReadAsStringAsync());
        Assert.Equal(0, await CountBanksAsync("Cebu Sample Blood Bank"));
    }

    [Fact]
    public async Task BloodBank_Create_AddressOnly_SavesAndAppearsInAdmin()
    {
        var admin = await AdminAsync();
        var response = await DugtongWebFactory.PostAsync(admin, "/Admin/BloodBanks/New",
            BankForm("Address Only Sample Blood Bank", lat: "", lng: ""), tokenPage: "/Admin");

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        var bank = await factory.WithDbAsync(db =>
            db.BloodBanks.SingleAsync(b => b.Name == "Address Only Sample Blood Bank"));
        Assert.Null(bank.Latitude);
        Assert.Null(bank.Longitude);
        Assert.Equal("1 Sample Street", bank.AddressLine);
        Assert.Contains(bank.Name, await admin.GetStringAsync("/Admin/BloodBanks"));
    }

    [Theory]
    [InlineData("Bangkok", "", "", "Select a Metro Manila city or municipality.")]
    [InlineData("Cebu City", "", "", "Select a Metro Manila city or municipality.")]
    [InlineData("Manila", "14.59951", "", "Enter both coordinates or leave both blank.")]
    [InlineData("Manila", "", "120.98422", "Enter both coordinates or leave both blank.")]
    public async Task BloodBank_Create_InvalidCityOrPartialPin_IsRejected(
        string city, string lat, string lng, string error)
    {
        var admin = await AdminAsync();
        var name = $"Invalid {city} {lat} {lng} Bank";
        var form = BankForm(name, lat, lng);
        form["City"] = city;

        var response = await DugtongWebFactory.PostAsync(admin, "/Admin/BloodBanks/New", form, tokenPage: "/Admin");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains(error, await response.Content.ReadAsStringAsync());
        Assert.Equal(0, await CountBanksAsync(name));
    }

    [Fact]
    public async Task BloodBank_LegacyOutsideCity_RemainsVisibleAndCorrectableInAdmin()
    {
        var id = await AddBankAsync("Legacy Outside Sample Blood Bank");
        var admin = await AdminAsync();

        Assert.Contains("Legacy Outside Sample Blood Bank", await admin.GetStringAsync("/Admin/BloodBanks"));
        Assert.Contains("Legacy Outside Sample Blood Bank", await admin.GetStringAsync($"/Admin/BloodBanks/{id}/Edit"));

        var corrected = await DugtongWebFactory.PostAsync(admin, $"/Admin/BloodBanks/{id}/Edit",
            BankForm("Corrected Address Only Sample Blood Bank", lat: "", lng: ""), tokenPage: "/Admin");

        Assert.Equal(HttpStatusCode.Redirect, corrected.StatusCode);
        var bank = await factory.WithDbAsync(db => db.BloodBanks.SingleAsync(b => b.BloodBankId == id));
        Assert.Equal("Manila", bank.City);
        Assert.Null(bank.Latitude);
        Assert.Null(bank.Longitude);
    }

    [Fact]
    public async Task BloodBank_Edit_UpdatesRow()
    {
        var id = await AddBankAsync("Edit Sample Blood Bank");
        var admin = await AdminAsync();
        var form = BankForm("Edited Sample Blood Bank", lat: "14.57640", lng: "121.08510");
        form["City"] = "Pasig";

        var response = await DugtongWebFactory.PostAsync(admin, $"/Admin/BloodBanks/{id}/Edit", form, tokenPage: "/Admin");

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Equal("/Admin/BloodBanks", response.Headers.Location!.OriginalString);
        var bank = await factory.WithDbAsync(db => db.BloodBanks.SingleAsync(b => b.BloodBankId == id));
        Assert.Equal("Edited Sample Blood Bank", bank.Name);
        Assert.Equal("Pasig", bank.City);
        Assert.Equal(14.5764m, bank.Latitude);
        Assert.Equal(121.0851m, bank.Longitude);
    }

    [Fact]
    public async Task BloodBank_Delete_RemovesRow()
    {
        var id = await AddBankAsync("Delete Sample Blood Bank");
        var admin = await AdminAsync();

        var response = await DugtongWebFactory.PostAsync(admin, $"/Admin/BloodBanks/{id}/Delete", tokenPage: "/Admin");

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Equal("/Admin/BloodBanks", response.Headers.Location!.OriginalString);
        Assert.False(await factory.WithDbAsync(db => db.BloodBanks.AnyAsync(b => b.BloodBankId == id)));
    }

    [Fact]
    public async Task BloodBank_Posts_AsOrdinaryUser_AreDeniedAndChangeNothing()
    {
        var id = await AddBankAsync("Guarded Sample Blood Bank");
        var user = await factory.LoginAsync(await factory.CreateUserAsync());

        var create = await DugtongWebFactory.PostAsync(user, "/Admin/BloodBanks/New", BankForm("Intruder Sample Blood Bank"));
        var edit = await DugtongWebFactory.PostAsync(user, $"/Admin/BloodBanks/{id}/Edit", BankForm("Renamed Sample Blood Bank"));
        var delete = await DugtongWebFactory.PostAsync(user, $"/Admin/BloodBanks/{id}/Delete");

        AssertDenied(create);
        AssertDenied(edit);
        AssertDenied(delete);
        Assert.Equal(0, await CountBanksAsync("Intruder Sample Blood Bank"));
        Assert.Equal("Guarded Sample Blood Bank", await factory.WithDbAsync(db =>
            db.BloodBanks.Where(b => b.BloodBankId == id).Select(b => b.Name).SingleAsync()));
    }

    // ---- Blood drives ----

    private static Dictionary<string, string> DriveForm(string title, string startsAt, string endsAt) => new()
    {
        ["Title"] = title,
        ["Organizer"] = "Sample Volunteers",
        ["Venue"] = "Sample Covered Court",
        ["City"] = "Sample City",
        ["Latitude"] = "14.65070",
        ["Longitude"] = "121.04930",
        ["StartsAt"] = startsAt,
        ["EndsAt"] = endsAt,
        ["Details"] = "Bring a valid ID.",
    };

    [Fact]
    public async Task BloodDrive_Create_StoresManilaTimesAsUtc()
    {
        var admin = await AdminAsync();

        var response = await DugtongWebFactory.PostAsync(admin, "/Admin/BloodDrives/New",
            DriveForm("Utc Sample Blood Drive", "2026-12-05T09:00", "2026-12-05T15:30"), tokenPage: "/Admin");

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Equal("/Admin/BloodDrives", response.Headers.Location!.OriginalString);
        var drive = await factory.WithDbAsync(db => db.BloodDrives.SingleAsync(d => d.Title == "Utc Sample Blood Drive"));
        Assert.Equal(new DateTime(2026, 12, 5, 1, 0, 0), drive.StartsAt);
        Assert.Equal(new DateTime(2026, 12, 5, 7, 30, 0), drive.EndsAt);
    }

    [Fact]
    public async Task BloodDrive_Create_EndingBeforeStart_RerendersFormWithErrorAndSavesNothing()
    {
        var admin = await AdminAsync();

        var response = await DugtongWebFactory.PostAsync(admin, "/Admin/BloodDrives/New",
            DriveForm("Backwards Sample Blood Drive", "2026-12-05T15:00", "2026-12-05T09:00"), tokenPage: "/Admin");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("The end time must be after the start time.", await response.Content.ReadAsStringAsync());
        Assert.False(await factory.WithDbAsync(db => db.BloodDrives.AnyAsync(d => d.Title == "Backwards Sample Blood Drive")));
    }

    // ---- Stories ----

    [Fact]
    public async Task Story_CreatePublished_AppearsOnPublicStoriesPage()
    {
        var admin = await AdminAsync();

        var response = await DugtongWebFactory.PostAsync(admin, "/Admin/Stories/New", new Dictionary<string, string>
        {
            ["Title"] = "Published Sample Story",
            ["Body"] = "A fictional volunteer gave blood for the first time.",
            ["PhotoKey"] = "beds",
            ["IsPublished"] = "true",
        }, tokenPage: "/Admin");

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Equal("/Admin/Stories", response.Headers.Location!.OriginalString);
        var html = await factory.NewClient().GetStringAsync("/Stories");
        Assert.Contains("Published Sample Story", html);
        Assert.Contains("A fictional volunteer gave blood for the first time.", html);
    }

    [Fact]
    public async Task Story_Create_WithUnknownPhotoKey_IsRejected()
    {
        var admin = await AdminAsync();

        var response = await DugtongWebFactory.PostAsync(admin, "/Admin/Stories/New", new Dictionary<string, string>
        {
            ["Title"] = "Unknown Photo Sample Story",
            ["Body"] = "A fictional story with a photo that does not exist.",
            ["PhotoKey"] = "not-a-photo",
            ["IsPublished"] = "true",
        }, tokenPage: "/Admin");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("Choose one of the site", await response.Content.ReadAsStringAsync());
        Assert.False(await factory.WithDbAsync(db => db.Stories.AnyAsync(s => s.Title == "Unknown Photo Sample Story")));
    }

    // ---- Admin nav ----

    [Fact]
    public async Task AdminNav_ShowsContentLink()
    {
        var html = await (await AdminAsync()).GetStringAsync("/Admin");

        Assert.Matches(new Regex("<a[^>]*href=\"/Admin/BloodBanks\"[^>]*>\\s*Content\\s*</a>"), html);
    }

    private static void AssertDenied(HttpResponseMessage response)
    {
        var denied = response.StatusCode == HttpStatusCode.Forbidden
            || (response.StatusCode == HttpStatusCode.Redirect
                && response.Headers.Location!.OriginalString.Contains("AccessDenied", StringComparison.OrdinalIgnoreCase));
        Assert.True(denied, $"Expected 403 or AccessDenied redirect, got {(int)response.StatusCode} {response.Headers.Location}");
    }
}
