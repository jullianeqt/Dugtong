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

    [Test]
    public async Task SearchBanks_IgnoresLetterCase()
    {
        Assert.That((await _banks.CreateAsync(ValidBank("Makati Medical Center", "Makati"))).Outcome, Is.EqualTo(DirectoryOutcome.Ok));

        Assert.That(await _banks.SearchAsync("makati med"), Has.Exactly(1).Items);
        Assert.That(await _banks.SearchAsync("MAKATI"), Has.Exactly(1).Items);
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
        AssertEx.Single(Unfold(ics), l => l.StartsWith(name + ":", StringComparison.Ordinal))[(name.Length + 1)..];

    // ---- Blood banks ----

    [TestCase(14.33999, 121.0)]
    [TestCase(14.79001, 121.0)]
    [TestCase(14.6, 120.89999)]
    [TestCase(14.6, 121.14001)]
    [TestCase(10.3157, 123.8854)] // Cebu remains outside even though it is in the Philippines
    public async Task BankCreate_OutsideMetroManila_IsInvalid_OnLatitude(double lat, double lng)
    {
        var vm = ValidBank();
        vm.Latitude = (decimal)lat;
        vm.Longitude = (decimal)lng;

        var result = await _banks.CreateAsync(vm);

        Assert.That(result.Outcome, Is.EqualTo(DirectoryOutcome.Invalid));
        Assert.That(result.Errors.Any(e => e.Field == nameof(BloodBankFormViewModel.Latitude)), Is.True);
        Assert.That(await _db.BloodBanks.AnyAsync(), Is.False);
    }

    [Test]
    public async Task BankCreate_TrimsText_AndStoresEmptyOptionalFieldsAsNull()
    {
        var vm = ValidBank(name: "  Test Blood Bank  ", city: " Manila ");
        vm.AddressLine = "   ";
        vm.Phone = "";
        vm.Hours = "  Mon–Fri 8 AM–5 PM  ";

        var result = await _banks.CreateAsync(vm);

        Assert.That(result.Outcome, Is.EqualTo(DirectoryOutcome.Ok));
        var bank = await _banks.FindAsync(result.Id!.Value);
        Assert.That(bank, Is.Not.Null);
        Assert.That(bank.Name, Is.EqualTo("Test Blood Bank"));
        Assert.That(bank.City, Is.EqualTo("Manila"));
        Assert.That(bank.AddressLine, Is.Null);
        Assert.That(bank.Phone, Is.Null);
        Assert.That(bank.Hours, Is.EqualTo("Mon–Fri 8 AM–5 PM"));
    }

    [Test]
    public async Task BankList_FiltersByCity_AndSortsByCityThenName()
    {
        foreach (var (name, city) in new[] { ("Zeta Bank", "Pasig"), ("Beta Bank", "Manila"), ("Alpha Bank", "Pasig"), ("Alpha Bank", "Manila") })
            Assert.That((await _banks.CreateAsync(ValidBank(name, city))).Outcome, Is.EqualTo(DirectoryOutcome.Ok));

        var all = await _banks.ListAsync(null);
        Assert.That(all.Select(b => $"{b.City}/{b.Name}"), Is.EqualTo(["Manila/Alpha Bank", "Manila/Beta Bank", "Pasig/Alpha Bank", "Pasig/Zeta Bank"]));

        var pasig = await _banks.ListAsync("Pasig");
        Assert.That(pasig.Select(b => b.Name), Is.EqualTo(["Alpha Bank", "Zeta Bank"]));
        AssertEx.All(pasig, b => Assert.That(b.City, Is.EqualTo("Pasig")));

        Assert.That((await _banks.ListAsync("  ")).Count, Is.EqualTo(4));
    }

    [Test]
    public async Task BankCities_AreDistinctAndSorted()
    {
        foreach (var (name, city) in new[] { ("A", "Pasig"), ("B", "Manila"), ("C", "Pasig"), ("D", "Quezon City") })
            await _banks.CreateAsync(ValidBank(name, city));

        Assert.That(await _banks.CitiesAsync(), Is.EqualTo(["Manila", "Pasig", "Quezon City"]));
    }

    [TestCase("Bangkok")]
    [TestCase("Cebu City")]
    [TestCase("Manila City")]
    public async Task BankCreate_NoncanonicalCity_IsInvalid_EvenWithoutPin(string city)
    {
        var vm = ValidBank(city: city);
        vm.Latitude = null;
        vm.Longitude = null;

        var result = await _banks.CreateAsync(vm);

        Assert.That(result.Outcome, Is.EqualTo(DirectoryOutcome.Invalid));
        Assert.That(result.Errors.Any(e => e.Field == nameof(vm.City)), Is.True);
        Assert.That(await _db.BloodBanks.AnyAsync(), Is.False);
    }

    [Test]
    public async Task BankCreate_AddressOnly_IsPublic_AndPinUpdatesRoundOrClear()
    {
        var vm = ValidBank();
        vm.AddressLine = "1 Test Street";
        vm.Latitude = null;
        vm.Longitude = null;

        var created = await _banks.CreateAsync(vm);
        Assert.That(created.Outcome, Is.EqualTo(DirectoryOutcome.Ok));
        var bank = AssertEx.Single(await _banks.ListAsync(null));
        Assert.That(bank.AddressLine, Is.EqualTo("1 Test Street"));
        Assert.That(bank.Latitude, Is.Null);
        Assert.That(bank.Longitude, Is.Null);

        vm.Latitude = 14.599516m;
        vm.Longitude = 120.984224m;
        Assert.That((await _banks.UpdateAsync(bank.BloodBankId, vm)).Outcome, Is.EqualTo(DirectoryOutcome.Ok));
        var pinned = await _banks.FindAsync(bank.BloodBankId);
        Assert.That(pinned!.Latitude, Is.EqualTo(14.59952m));
        Assert.That(pinned.Longitude, Is.EqualTo(120.98422m));

        vm.Latitude = null;
        vm.Longitude = null;
        Assert.That((await _banks.UpdateAsync(bank.BloodBankId, vm)).Outcome, Is.EqualTo(DirectoryOutcome.Ok));
        var cleared = await _banks.FindAsync(bank.BloodBankId);
        Assert.That(cleared!.Latitude, Is.Null);
        Assert.That(cleared.Longitude, Is.Null);
    }

    [TestCase(true)]
    [TestCase(false)]
    public async Task BankCreate_PartialPin_IsInvalid(bool missingLatitude)
    {
        var vm = ValidBank();
        if (missingLatitude) vm.Latitude = null;
        else vm.Longitude = null;

        var result = await _banks.CreateAsync(vm);

        Assert.That(result.Outcome, Is.EqualTo(DirectoryOutcome.Invalid));
        Assert.That(result.Errors.Any(e => e.Field == nameof(vm.Latitude)), Is.True);
        Assert.That(await _db.BloodBanks.AnyAsync(), Is.False);
    }

    [TestCase("Bangkok", 14.6, 121.0)]
    [TestCase("Manila", 10.3157, 123.8854)]
    public async Task BankUpdate_InvalidLocation_LeavesExistingRowUnchanged(string city, double lat, double lng)
    {
        var created = await _banks.CreateAsync(ValidBank());
        var vm = ValidBank("Rejected edit", city);
        vm.Latitude = (decimal)lat;
        vm.Longitude = (decimal)lng;

        var result = await _banks.UpdateAsync(created.Id!.Value, vm);

        Assert.That(result.Outcome, Is.EqualTo(DirectoryOutcome.Invalid));
        var bank = await _banks.FindAsync(created.Id.Value);
        Assert.That(bank!.Name, Is.EqualTo("Test Blood Bank"));
        Assert.That(bank.City, Is.EqualTo("Manila"));
        Assert.That(bank.Latitude, Is.EqualTo(14.59951m));
        Assert.That(bank.Longitude, Is.EqualTo(120.98422m));
    }

    [Test]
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

        Assert.That(AssertEx.Single(await _banks.ListAsync(null)).BloodBankId, Is.EqualTo(publicBank.Id));
        Assert.That(await _banks.ListAsync("Bangkok"), Is.Empty);
        Assert.That(await _banks.CitiesAsync(), Is.EqualTo(["Manila"]));
        var adminBanks = await _banks.ListAllAsync();
        AssertEx.All(legacy, bank => Assert.That(adminBanks.Any(b => b.BloodBankId == bank.BloodBankId), Is.True));

        var outside = legacy[1];
        Assert.That(await _banks.FindAsync(outside.BloodBankId), Is.Not.Null);
        Assert.That((await _banks.UpdateAsync(outside.BloodBankId, ValidBank("Corrected bank", "Pasig"))).Outcome, Is.EqualTo(DirectoryOutcome.Ok));
        Assert.That(AssertEx.Single(await _banks.ListAsync("Pasig")).Name, Is.EqualTo("Corrected bank"));
        Assert.That(await _banks.DeleteAsync(legacy[0].BloodBankId), Is.True);
    }

    [Test]
    public async Task BankUpdateAndDelete_MissingId_AreNotFound()
    {
        var update = await _banks.UpdateAsync(999, ValidBank());

        Assert.That(update.Outcome, Is.EqualTo(DirectoryOutcome.NotFound));
        Assert.That(await _banks.DeleteAsync(999), Is.False);
    }

    // ---- Blood drives ----

    [TestCase(0)]      // ends when it starts
    [TestCase(-60)]    // ends before it starts
    public async Task DriveCreate_EndNotAfterStart_IsInvalid(int endOffsetMinutes)
    {
        var vm = ValidDrive();
        vm.EndsAt = vm.StartsAt!.Value.AddMinutes(endOffsetMinutes);

        var result = await _drives.CreateAsync(vm);

        Assert.That(result.Outcome, Is.EqualTo(DirectoryOutcome.Invalid));
        Assert.That(result.Errors.Any(e => e.Field == nameof(BloodDriveFormViewModel.EndsAt)), Is.True);
        Assert.That(await _db.BloodDrives.AnyAsync(), Is.False);
    }

    [Test]
    public async Task DriveCreate_EndingInThePast_IsInvalid()
    {
        var vm = ValidDrive();
        vm.StartsAt = new DateTime(2026, 11, 25, 8, 0, 0);    // Manila, today
        vm.EndsAt = new DateTime(2026, 11, 25, 11, 59, 0);    // one minute before 12:00 PM Manila (= now)

        var result = await _drives.CreateAsync(vm);

        Assert.That(result.Outcome, Is.EqualTo(DirectoryOutcome.Invalid));
        Assert.That(result.Errors.Any(e => e.Field == nameof(BloodDriveFormViewModel.EndsAt)), Is.True);
    }

    [Test]
    public async Task DriveCreate_StoresManilaInputAsUtc()
    {
        var result = await _drives.CreateAsync(ValidDrive());

        Assert.That(result.Outcome, Is.EqualTo(DirectoryOutcome.Ok));
        var drive = await _drives.FindAsync(result.Id!.Value);
        Assert.That(drive, Is.Not.Null);
        Assert.That(drive.City, Is.EqualTo("Iloilo City"));
        Assert.That(drive.Latitude, Is.EqualTo(10.7202m));
        Assert.That(drive.Longitude, Is.EqualTo(122.5621m));
        Assert.That(drive.StartsAt, Is.EqualTo(new DateTime(2026, 11, 26, 1, 0, 0)));
        Assert.That(drive.EndsAt, Is.EqualTo(new DateTime(2026, 11, 26, 7, 0, 0)));
        Assert.That(BloodDriveFormViewModel.FromEntity(drive).StartsAt, Is.EqualTo(new DateTime(2026, 11, 26, 9, 0, 0)));
    }

    [Test]
    public async Task DriveListUpcoming_ExcludesEndedDrives_AndOrdersByStart()
    {
        SeedDrive("Later", Now.AddDays(5), Now.AddDays(5).AddHours(6));
        SeedDrive("Ended", Now.AddDays(-1), Now.AddMinutes(-1));
        SeedDrive("Sooner", Now.AddDays(1), Now.AddDays(1).AddHours(6));
        SeedDrive("In progress", Now.AddHours(-2), Now.AddHours(2));

        var upcoming = await _drives.ListUpcomingAsync();

        Assert.That(upcoming.Select(d => d.Title), Is.EqualTo(["In progress", "Sooner", "Later"]));
    }

    [Test]
    public void DriveHasEnded_IsTrueFromTheEndTimeOn()
    {
        Assert.That(_drives.HasEnded(new BloodDrive { StartsAt = Now.AddHours(-1), EndsAt = Now.AddMinutes(1) }), Is.False);
        Assert.That(_drives.HasEnded(new BloodDrive { StartsAt = Now.AddHours(-1), EndsAt = Now }), Is.True);
        Assert.That(_drives.HasEnded(new BloodDrive { StartsAt = Now.AddHours(-2), EndsAt = Now.AddHours(-1) }), Is.True);
    }

    // ---- BuildCalendar ----

    [Test]
    public void Calendar_UsesCrlf_AndFoldsLinesAt75Octets()
    {
        var title = string.Concat(Enumerable.Repeat("Dugo para sa Parañaque — ", 6)).Trim();
        var details = string.Concat(Enumerable.Repeat("Magdala ng ID at uminom ng tubig bago mag-donate. ", 15)).Trim();

        var ics = _drives.BuildCalendar(CalendarDrive(title: title, details: details), DetailsUrl);

        Assert.That(ics, Does.EndWith("\r\n"));
        var physical = ics[..^2].Split("\r\n");
        AssertEx.All(physical, line =>
        {
            Assert.That(line, Does.Not.Contain("\r"));
            Assert.That(line, Does.Not.Contain("\n"));
            Assert.That(Encoding.UTF8.GetByteCount(line) <= 75, Is.True, $"Line longer than 75 octets: {line}");
        });
        Assert.That(physical.Any(l => l.StartsWith(' ')), Is.True);                       // something was folded
        Assert.That(Property(ics, "SUMMARY"), Is.EqualTo(title));                           // and unfolds losslessly
        Assert.That(Property(ics, "DESCRIPTION"), Does.StartWith(details));
        Assert.That(physical[0], Is.EqualTo("BEGIN:VCALENDAR"));
        Assert.That(physical[^1], Is.EqualTo("END:VCALENDAR"));
    }

    [Test]
    public void Calendar_EscapesTextValues()
    {
        var drive = CalendarDrive(
            title: @"Drive; A, B \ C" + "\nNext",
            venue: "Hall; 2, East",
            city: "Cebu City",
            details: "Line 1\r\nLine 2; bring ID, water");

        var ics = _drives.BuildCalendar(drive, DetailsUrl);

        Assert.That(Property(ics, "SUMMARY"), Is.EqualTo(@"Drive\; A\, B \\ C\nNext"));
        Assert.That(Property(ics, "LOCATION"), Is.EqualTo(@"Hall\; 2\, East\, Cebu City"));
        Assert.That(Property(ics, "DESCRIPTION"), Is.EqualTo(@"Line 1\nLine 2\; bring ID\, water\n\n" + DetailsUrl));
    }

    [Test]
    public void Calendar_HasUtcTimes_Uid_Url_AndGeo()
    {
        var ics = _drives.BuildCalendar(CalendarDrive(), DetailsUrl);

        Assert.That(Property(ics, "DTSTART"), Is.EqualTo("20261201T010000Z"));
        Assert.That(Property(ics, "DTEND"), Is.EqualTo("20261201T073000Z"));
        Assert.That(Property(ics, "DTSTAMP"), Is.EqualTo("20261125T040000Z"));
        Assert.That(Property(ics, "UID"), Is.EqualTo("blood-drive-7@dugtong"));
        Assert.That(Property(ics, "URL"), Is.EqualTo(DetailsUrl));
        Assert.That(Property(ics, "GEO"), Is.EqualTo("10.31570;123.88540"));
        AssertEx.Single(Unfold(ics), l => l == "BEGIN:VEVENT");
    }

    [Test]
    public void Calendar_NewlineInDetails_CannotInjectAProperty()
    {
        var drive = CalendarDrive(details: "Bring ID\r\nDTSTART:19990101T000000Z\nX-INJECTED:1\rEND:VEVENT");

        var ics = _drives.BuildCalendar(drive, DetailsUrl);

        var lines = Unfold(ics);
        Assert.That(Property(ics, "DTSTART"), Is.EqualTo("20261201T010000Z"));
        Assert.That(lines.Any(l => l.StartsWith("X-INJECTED", StringComparison.Ordinal)), Is.False);
        AssertEx.Single(lines, l => l == "END:VEVENT");
    }

    // ---- Stories ----

    [Test]
    public async Task StoryCreate_UnknownPhotoKey_IsInvalid_KnownKeyIsAccepted()
    {
        var bad = await _stories.CreateAsync(ValidStory(photoKey: "not-a-photo"));

        Assert.That(bad.Outcome, Is.EqualTo(DirectoryOutcome.Invalid));
        Assert.That(bad.Errors.Any(e => e.Field == nameof(StoryFormViewModel.PhotoKey)), Is.True);
        Assert.That(await _db.Stories.AnyAsync(), Is.False);

        var good = await _stories.CreateAsync(ValidStory(photoKey: Photos.Nurse.Key));
        Assert.That(good.Outcome, Is.EqualTo(DirectoryOutcome.Ok));
        Assert.That((await _stories.FindAsync(good.Id!.Value))!.PhotoKey, Is.EqualTo(Photos.Nurse.Key));
    }

    [Test]
    public async Task StoryPublishedAt_SetOnFirstPublish_KeptWhilePublished_ClearedOnUnpublish()
    {
        var created = await _stories.CreateAsync(ValidStory(published: false));
        var id = created.Id!.Value;
        Assert.That((await _stories.FindAsync(id))!.PublishedAt, Is.Null);

        _clock.Advance(TimeSpan.FromHours(1));
        var firstPublish = Now.AddHours(1);
        await _stories.UpdateAsync(id, ValidStory(published: true));
        Assert.That((await _stories.FindAsync(id))!.PublishedAt, Is.EqualTo(firstPublish));

        _clock.Advance(TimeSpan.FromHours(1));
        var edit = ValidStory(published: true);
        edit.Title = "An edited title";
        await _stories.UpdateAsync(id, edit);
        var edited = (await _stories.FindAsync(id))!;
        Assert.That(edited.Title, Is.EqualTo("An edited title"));
        Assert.That(edited.PublishedAt, Is.EqualTo(firstPublish));

        await _stories.UpdateAsync(id, ValidStory(published: false));
        var unpublished = (await _stories.FindAsync(id))!;
        Assert.That(unpublished.IsPublished, Is.False);
        Assert.That(unpublished.PublishedAt, Is.Null);
    }

    [Test]
    public async Task StoryCreate_Published_SetsPublishedAtToNow()
    {
        var result = await _stories.CreateAsync(ValidStory(published: true));

        Assert.That((await _stories.FindAsync(result.Id!.Value))!.PublishedAt, Is.EqualTo(Now));
    }

    [Test]
    public async Task StoryListPublished_ExcludesUnpublished()
    {
        var draft = ValidStory(published: false);
        draft.Title = "Draft";
        await _stories.CreateAsync(draft);
        await _stories.CreateAsync(ValidStory(published: true));

        var published = await _stories.ListPublishedAsync();

        Assert.That(published.Select(s => s.Title), Is.EqualTo(["A test story"]));
    }
}
