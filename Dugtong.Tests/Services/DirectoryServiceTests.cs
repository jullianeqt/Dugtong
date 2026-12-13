using System.Text;
using Dugtong.Data;
using Dugtong.Helpers;
using Dugtong.Models;
using Dugtong.Services;
using Dugtong.Tests.Infrastructure;
using Dugtong.ViewModels.Directory;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Time.Testing;

namespace Dugtong.Tests.Services;

/// <summary>Blood bank, blood drive (including the .ics export) and story services against in-memory SQLite.</summary>
public sealed class DirectoryServiceTests : IDisposable
{
    /// <summary>2026-11-25 04:00 UTC = 12:00 PM in Manila.</summary>
    private static readonly DateTime Now = new(2026, 11, 25, 4, 0, 0, DateTimeKind.Utc);

    private const string DetailsUrl = "https://localhost/BloodDrives/7";

    private readonly SqliteConnection _connection = TestDbFactory.OpenConnection();
    private readonly ApplicationDbContext _db;
    private readonly FakeTimeProvider _clock = new(new DateTimeOffset(Now));
    private readonly BloodBankService _banks;
    private readonly BloodDriveService _drives;
    private readonly StoryService _stories;

    public DirectoryServiceTests()
    {
        _db = TestDbFactory.CreateContext(_connection);
        _banks = new BloodBankService(_db, _clock);
        _drives = new BloodDriveService(_db, _clock);
        _stories = new StoryService(_db, _clock);
    }

    public void Dispose()
    {
        _db.Dispose();
        _connection.Dispose();
    }

    private static BloodBankFormViewModel ValidBank(string name = "Test Blood Bank", string city = "Manila") => new()
    {
        Name = name,
        City = city,
        Latitude = 14.59951m,
        Longitude = 120.98422m,
    };

    [Fact]
    public async Task SearchBanks_IgnoresLetterCase()
    {
        Assert.Equal(DirectoryOutcome.Ok, (await _banks.CreateAsync(ValidBank("Makati Medical Center", "Makati"))).Outcome);

        Assert.Single(await _banks.SearchAsync("makati med"));
        Assert.Single(await _banks.SearchAsync("MAKATI"));
    }

    /// <summary>A drive tomorrow 9 AM to 3 PM, Manila time.</summary>
    private static BloodDriveFormViewModel ValidDrive() => new()
    {
        Title = "Test blood drive",
        Venue = "Covered court, Brgy. Test",
        City = "Iloilo City",
        Latitude = 10.7202m,
        Longitude = 122.5621m,
        StartsAt = new DateTime(2026, 11, 26, 9, 0, 0),
        EndsAt = new DateTime(2026, 11, 26, 15, 0, 0),
    };

    private static StoryFormViewModel ValidStory(bool published = true, string? photoKey = null) => new()
    {
        Title = "A test story",
        Body = "A fictional story body.",
        PhotoKey = photoKey,
        IsPublished = published,
    };

    private BloodDrive SeedDrive(string title, DateTime startsAt, DateTime endsAt)
    {
        var drive = new BloodDrive
        {
            Title = title, Venue = "Test venue", City = "Davao City", Latitude = 7.0731m, Longitude = 125.6128m,
            StartsAt = startsAt, EndsAt = endsAt, CreatedAt = Now, UpdatedAt = Now,
        };
        _db.BloodDrives.Add(drive);
        _db.SaveChanges();
        return drive;
    }

    private static BloodDrive CalendarDrive(string title = "Blood drive", string venue = "Barangay hall",
        string city = "Cebu City", string? details = null) => new()
    {
        BloodDriveId = 7,
        Title = title,
        Venue = venue,
        City = city,
        Latitude = 10.31570m,
        Longitude = 123.88540m,
        StartsAt = new DateTime(2026, 12, 1, 1, 0, 0),
        EndsAt = new DateTime(2026, 12, 1, 7, 30, 0),
        Details = details,
    };

    /// <summary>Undoes RFC 5545 folding and splits into logical content lines.</summary>
    private static string[] Unfold(string ics) =>
        ics.Replace("\r\n ", "").Split("\r\n", StringSplitOptions.RemoveEmptyEntries);

    private static string Property(string ics, string name) =>
        Assert.Single(Unfold(ics), l => l.StartsWith(name + ":", StringComparison.Ordinal))[(name.Length + 1)..];

    // ---- Blood banks ----

    [Theory]
    [InlineData(14.33999, 121.0)]
    [InlineData(14.79001, 121.0)]
    [InlineData(14.6, 120.89999)]
    [InlineData(14.6, 121.14001)]
    [InlineData(10.3157, 123.8854)] // Cebu remains outside even though it is in the Philippines
    public async Task BankCreate_OutsideMetroManila_IsInvalid_OnLatitude(double lat, double lng)
    {
        var vm = ValidBank();
        vm.Latitude = (decimal)lat;
        vm.Longitude = (decimal)lng;

        var result = await _banks.CreateAsync(vm);

        Assert.Equal(DirectoryOutcome.Invalid, result.Outcome);
        Assert.Contains(result.Errors, e => e.Field == nameof(BloodBankFormViewModel.Latitude));
        Assert.False(await _db.BloodBanks.AnyAsync());
    }

    [Fact]
    public async Task BankCreate_TrimsText_AndStoresEmptyOptionalFieldsAsNull()
    {
        var vm = ValidBank(name: "  Test Blood Bank  ", city: " Manila ");
        vm.AddressLine = "   ";
        vm.Phone = "";
        vm.Hours = "  Mon–Fri 8 AM–5 PM  ";

        var result = await _banks.CreateAsync(vm);

        Assert.Equal(DirectoryOutcome.Ok, result.Outcome);
        var bank = await _banks.FindAsync(result.Id!.Value);
        Assert.NotNull(bank);
        Assert.Equal("Test Blood Bank", bank.Name);
        Assert.Equal("Manila", bank.City);
        Assert.Null(bank.AddressLine);
        Assert.Null(bank.Phone);
        Assert.Equal("Mon–Fri 8 AM–5 PM", bank.Hours);
    }

    [Fact]
    public async Task BankList_FiltersByCity_AndSortsByCityThenName()
    {
        foreach (var (name, city) in new[] { ("Zeta Bank", "Pasig"), ("Beta Bank", "Manila"), ("Alpha Bank", "Pasig"), ("Alpha Bank", "Manila") })
            Assert.Equal(DirectoryOutcome.Ok, (await _banks.CreateAsync(ValidBank(name, city))).Outcome);

        var all = await _banks.ListAsync(null);
        Assert.Equal(
            ["Manila/Alpha Bank", "Manila/Beta Bank", "Pasig/Alpha Bank", "Pasig/Zeta Bank"],
            all.Select(b => $"{b.City}/{b.Name}"));

        var pasig = await _banks.ListAsync("Pasig");
        Assert.Equal(["Alpha Bank", "Zeta Bank"], pasig.Select(b => b.Name));
        Assert.All(pasig, b => Assert.Equal("Pasig", b.City));

        Assert.Equal(4, (await _banks.ListAsync("  ")).Count);
    }

    [Fact]
    public async Task BankCities_AreDistinctAndSorted()
    {
        foreach (var (name, city) in new[] { ("A", "Pasig"), ("B", "Manila"), ("C", "Pasig"), ("D", "Quezon City") })
            await _banks.CreateAsync(ValidBank(name, city));

        Assert.Equal(["Manila", "Pasig", "Quezon City"], await _banks.CitiesAsync());
    }

    [Theory]
    [InlineData("Bangkok")]
    [InlineData("Cebu City")]
    [InlineData("Manila City")]
    public async Task BankCreate_NoncanonicalCity_IsInvalid_EvenWithoutPin(string city)
    {
        var vm = ValidBank(city: city);
        vm.Latitude = null;
        vm.Longitude = null;

        var result = await _banks.CreateAsync(vm);

        Assert.Equal(DirectoryOutcome.Invalid, result.Outcome);
        Assert.Contains(result.Errors, e => e.Field == nameof(vm.City));
        Assert.False(await _db.BloodBanks.AnyAsync());
    }

    [Fact]
    public async Task BankCreate_AddressOnly_IsPublic_AndPinUpdatesRoundOrClear()
    {
        var vm = ValidBank();
        vm.AddressLine = "1 Test Street";
        vm.Latitude = null;
        vm.Longitude = null;

        var created = await _banks.CreateAsync(vm);
        Assert.Equal(DirectoryOutcome.Ok, created.Outcome);
        var bank = Assert.Single(await _banks.ListAsync(null));
        Assert.Equal("1 Test Street", bank.AddressLine);
        Assert.Null(bank.Latitude);
        Assert.Null(bank.Longitude);

        vm.Latitude = 14.599516m;
        vm.Longitude = 120.984224m;
        Assert.Equal(DirectoryOutcome.Ok, (await _banks.UpdateAsync(bank.BloodBankId, vm)).Outcome);
        var pinned = await _banks.FindAsync(bank.BloodBankId);
        Assert.Equal(14.59952m, pinned!.Latitude);
        Assert.Equal(120.98422m, pinned.Longitude);

        vm.Latitude = null;
        vm.Longitude = null;
        Assert.Equal(DirectoryOutcome.Ok, (await _banks.UpdateAsync(bank.BloodBankId, vm)).Outcome);
        var cleared = await _banks.FindAsync(bank.BloodBankId);
        Assert.Null(cleared!.Latitude);
        Assert.Null(cleared.Longitude);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task BankCreate_PartialPin_IsInvalid(bool missingLatitude)
    {
        var vm = ValidBank();
        if (missingLatitude) vm.Latitude = null;
        else vm.Longitude = null;

        var result = await _banks.CreateAsync(vm);

        Assert.Equal(DirectoryOutcome.Invalid, result.Outcome);
        Assert.Contains(result.Errors, e => e.Field == nameof(vm.Latitude));
        Assert.False(await _db.BloodBanks.AnyAsync());
    }

    [Theory]
    [InlineData("Bangkok", 14.6, 121.0)]
    [InlineData("Manila", 10.3157, 123.8854)]
    public async Task BankUpdate_InvalidLocation_LeavesExistingRowUnchanged(string city, double lat, double lng)
    {
        var created = await _banks.CreateAsync(ValidBank());
        var vm = ValidBank("Rejected edit", city);
        vm.Latitude = (decimal)lat;
        vm.Longitude = (decimal)lng;

        var result = await _banks.UpdateAsync(created.Id!.Value, vm);

        Assert.Equal(DirectoryOutcome.Invalid, result.Outcome);
        var bank = await _banks.FindAsync(created.Id.Value);
        Assert.Equal("Test Blood Bank", bank!.Name);
        Assert.Equal("Manila", bank.City);
        Assert.Equal(14.59951m, bank.Latitude);
        Assert.Equal(120.98422m, bank.Longitude);
    }

    [Fact]
    public async Task BankPublicLists_ExcludeInvalidLegacyLocations_AdminCanManageThem()
    {
        var publicBank = await _banks.CreateAsync(ValidBank());
        var legacy = new[]
        {
            new BloodBank { Name = "Wrong city", City = "Bangkok", Latitude = 14.6m, Longitude = 121m },
            new BloodBank { Name = "Outside pin", City = "Pasig", Latitude = 10.3157m, Longitude = 123.8854m },
            new BloodBank { Name = "Partial pin", City = "Makati", Latitude = 14.6m },
            new BloodBank { Name = "Outside without pin", City = "Cebu City" },
        };
        _db.BloodBanks.AddRange(legacy);
        await _db.SaveChangesAsync();

        Assert.Equal(publicBank.Id, Assert.Single(await _banks.ListAsync(null)).BloodBankId);
        Assert.Empty(await _banks.ListAsync("Bangkok"));
        Assert.Equal(["Manila"], await _banks.CitiesAsync());
        var adminBanks = await _banks.ListAllAsync();
        Assert.All(legacy, bank => Assert.Contains(adminBanks, b => b.BloodBankId == bank.BloodBankId));

        var outside = legacy[1];
        Assert.NotNull(await _banks.FindAsync(outside.BloodBankId));
        Assert.Equal(DirectoryOutcome.Ok,
            (await _banks.UpdateAsync(outside.BloodBankId, ValidBank("Corrected bank", "Pasig"))).Outcome);
        Assert.Equal("Corrected bank", Assert.Single(await _banks.ListAsync("Pasig")).Name);
        Assert.True(await _banks.DeleteAsync(legacy[0].BloodBankId));
    }

    [Fact]
    public async Task BankUpdateAndDelete_MissingId_AreNotFound()
    {
        var update = await _banks.UpdateAsync(999, ValidBank());

        Assert.Equal(DirectoryOutcome.NotFound, update.Outcome);
        Assert.False(await _banks.DeleteAsync(999));
    }

    // ---- Blood drives ----

    [Theory]
    [InlineData(0)]      // ends when it starts
    [InlineData(-60)]    // ends before it starts
    public async Task DriveCreate_EndNotAfterStart_IsInvalid(int endOffsetMinutes)
    {
        var vm = ValidDrive();
        vm.EndsAt = vm.StartsAt!.Value.AddMinutes(endOffsetMinutes);

        var result = await _drives.CreateAsync(vm);

        Assert.Equal(DirectoryOutcome.Invalid, result.Outcome);
        Assert.Contains(result.Errors, e => e.Field == nameof(BloodDriveFormViewModel.EndsAt));
        Assert.False(await _db.BloodDrives.AnyAsync());
    }

    [Fact]
    public async Task DriveCreate_EndingInThePast_IsInvalid()
    {
        var vm = ValidDrive();
        vm.StartsAt = new DateTime(2026, 11, 25, 8, 0, 0);    // Manila, today
        vm.EndsAt = new DateTime(2026, 11, 25, 11, 59, 0);    // one minute before 12:00 PM Manila (= now)

        var result = await _drives.CreateAsync(vm);

        Assert.Equal(DirectoryOutcome.Invalid, result.Outcome);
        Assert.Contains(result.Errors, e => e.Field == nameof(BloodDriveFormViewModel.EndsAt));
    }

    [Fact]
    public async Task DriveCreate_StoresManilaInputAsUtc()
    {
        var result = await _drives.CreateAsync(ValidDrive());

        Assert.Equal(DirectoryOutcome.Ok, result.Outcome);
        var drive = await _drives.FindAsync(result.Id!.Value);
        Assert.NotNull(drive);
        Assert.Equal("Iloilo City", drive.City);
        Assert.Equal(10.7202m, drive.Latitude);
        Assert.Equal(122.5621m, drive.Longitude);
        Assert.Equal(new DateTime(2026, 11, 26, 1, 0, 0), drive.StartsAt);
        Assert.Equal(new DateTime(2026, 11, 26, 7, 0, 0), drive.EndsAt);
        Assert.Equal(new DateTime(2026, 11, 26, 9, 0, 0), BloodDriveFormViewModel.FromEntity(drive).StartsAt);
    }

    [Fact]
    public async Task DriveListUpcoming_ExcludesEndedDrives_AndOrdersByStart()
    {
        SeedDrive("Later", Now.AddDays(5), Now.AddDays(5).AddHours(6));
        SeedDrive("Ended", Now.AddDays(-1), Now.AddMinutes(-1));
        SeedDrive("Sooner", Now.AddDays(1), Now.AddDays(1).AddHours(6));
        SeedDrive("In progress", Now.AddHours(-2), Now.AddHours(2));

        var upcoming = await _drives.ListUpcomingAsync();

        Assert.Equal(["In progress", "Sooner", "Later"], upcoming.Select(d => d.Title));
    }

    [Fact]
    public void DriveHasEnded_IsTrueFromTheEndTimeOn()
    {
        Assert.False(_drives.HasEnded(new BloodDrive { StartsAt = Now.AddHours(-1), EndsAt = Now.AddMinutes(1) }));
        Assert.True(_drives.HasEnded(new BloodDrive { StartsAt = Now.AddHours(-1), EndsAt = Now }));
        Assert.True(_drives.HasEnded(new BloodDrive { StartsAt = Now.AddHours(-2), EndsAt = Now.AddHours(-1) }));
    }

    // ---- BuildCalendar ----

    [Fact]
    public void Calendar_UsesCrlf_AndFoldsLinesAt75Octets()
    {
        var title = string.Concat(Enumerable.Repeat("Dugo para sa Parañaque — ", 6)).Trim();
        var details = string.Concat(Enumerable.Repeat("Magdala ng ID at uminom ng tubig bago mag-donate. ", 15)).Trim();

        var ics = _drives.BuildCalendar(CalendarDrive(title: title, details: details), DetailsUrl);

        Assert.EndsWith("\r\n", ics, StringComparison.Ordinal);
        var physical = ics[..^2].Split("\r\n");
        Assert.All(physical, line =>
        {
            Assert.DoesNotContain("\r", line, StringComparison.Ordinal);
            Assert.DoesNotContain("\n", line, StringComparison.Ordinal);
            Assert.True(Encoding.UTF8.GetByteCount(line) <= 75, $"Line longer than 75 octets: {line}");
        });
        Assert.Contains(physical, l => l.StartsWith(' '));                       // something was folded
        Assert.Equal(title, Property(ics, "SUMMARY"));                           // and unfolds losslessly
        Assert.StartsWith(details, Property(ics, "DESCRIPTION"), StringComparison.Ordinal);
        Assert.Equal("BEGIN:VCALENDAR", physical[0]);
        Assert.Equal("END:VCALENDAR", physical[^1]);
    }

    [Fact]
    public void Calendar_EscapesTextValues()
    {
        var drive = CalendarDrive(
            title: @"Drive; A, B \ C" + "\nNext",
            venue: "Hall; 2, East",
            city: "Cebu City",
            details: "Line 1\r\nLine 2; bring ID, water");

        var ics = _drives.BuildCalendar(drive, DetailsUrl);

        Assert.Equal(@"Drive\; A\, B \\ C\nNext", Property(ics, "SUMMARY"));
        Assert.Equal(@"Hall\; 2\, East\, Cebu City", Property(ics, "LOCATION"));
        Assert.Equal(@"Line 1\nLine 2\; bring ID\, water\n\n" + DetailsUrl, Property(ics, "DESCRIPTION"));
    }

    [Fact]
    public void Calendar_HasUtcTimes_Uid_Url_AndGeo()
    {
        var ics = _drives.BuildCalendar(CalendarDrive(), DetailsUrl);

        Assert.Equal("20261201T010000Z", Property(ics, "DTSTART"));
        Assert.Equal("20261201T073000Z", Property(ics, "DTEND"));
        Assert.Equal("20261125T040000Z", Property(ics, "DTSTAMP"));
        Assert.Equal("blood-drive-7@dugtong", Property(ics, "UID"));
        Assert.Equal(DetailsUrl, Property(ics, "URL"));
        Assert.Equal("10.31570;123.88540", Property(ics, "GEO"));
        Assert.Single(Unfold(ics), l => l == "BEGIN:VEVENT");
    }

    [Fact]
    public void Calendar_NewlineInDetails_CannotInjectAProperty()
    {
        var drive = CalendarDrive(details: "Bring ID\r\nDTSTART:19990101T000000Z\nX-INJECTED:1\rEND:VEVENT");

        var ics = _drives.BuildCalendar(drive, DetailsUrl);

        var lines = Unfold(ics);
        Assert.Equal("20261201T010000Z", Property(ics, "DTSTART"));
        Assert.DoesNotContain(lines, l => l.StartsWith("X-INJECTED", StringComparison.Ordinal));
        Assert.Single(lines, l => l == "END:VEVENT");
    }

    // ---- Stories ----

    [Fact]
    public async Task StoryCreate_UnknownPhotoKey_IsInvalid_KnownKeyIsAccepted()
    {
        var bad = await _stories.CreateAsync(ValidStory(photoKey: "not-a-photo"));

        Assert.Equal(DirectoryOutcome.Invalid, bad.Outcome);
        Assert.Contains(bad.Errors, e => e.Field == nameof(StoryFormViewModel.PhotoKey));
        Assert.False(await _db.Stories.AnyAsync());

        var good = await _stories.CreateAsync(ValidStory(photoKey: Photos.Nurse.Key));
        Assert.Equal(DirectoryOutcome.Ok, good.Outcome);
        Assert.Equal(Photos.Nurse.Key, (await _stories.FindAsync(good.Id!.Value))!.PhotoKey);
    }

    [Fact]
    public async Task StoryPublishedAt_SetOnFirstPublish_KeptWhilePublished_ClearedOnUnpublish()
    {
        var created = await _stories.CreateAsync(ValidStory(published: false));
        var id = created.Id!.Value;
        Assert.Null((await _stories.FindAsync(id))!.PublishedAt);

        _clock.Advance(TimeSpan.FromHours(1));
        var firstPublish = Now.AddHours(1);
        await _stories.UpdateAsync(id, ValidStory(published: true));
        Assert.Equal(firstPublish, (await _stories.FindAsync(id))!.PublishedAt);

        _clock.Advance(TimeSpan.FromHours(1));
        var edit = ValidStory(published: true);
        edit.Title = "An edited title";
        await _stories.UpdateAsync(id, edit);
        var edited = (await _stories.FindAsync(id))!;
        Assert.Equal("An edited title", edited.Title);
        Assert.Equal(firstPublish, edited.PublishedAt);

        await _stories.UpdateAsync(id, ValidStory(published: false));
        var unpublished = (await _stories.FindAsync(id))!;
        Assert.False(unpublished.IsPublished);
        Assert.Null(unpublished.PublishedAt);
    }

    [Fact]
    public async Task StoryCreate_Published_SetsPublishedAtToNow()
    {
        var result = await _stories.CreateAsync(ValidStory(published: true));

        Assert.Equal(Now, (await _stories.FindAsync(result.Id!.Value))!.PublishedAt);
    }

    [Fact]
    public async Task StoryListPublished_ExcludesUnpublished()
    {
        var draft = ValidStory(published: false);
        draft.Title = "Draft";
        await _stories.CreateAsync(draft);
        await _stories.CreateAsync(ValidStory(published: true));

        var published = await _stories.ListPublishedAsync();

        Assert.Equal(["A test story"], published.Select(s => s.Title));
    }
}
