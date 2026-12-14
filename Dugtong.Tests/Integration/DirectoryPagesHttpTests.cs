using System.Net;
using System.Text.RegularExpressions;
using Dugtong.Data;
using Dugtong.Models;
using Dugtong.Tests.Infrastructure;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;

namespace Dugtong.Tests.Integration;

/// <summary>
/// Public directory pages (blood banks, blood drives, stories) and the site chrome that links to them.
/// The fixture clock is 2026-11-25 04:00 UTC (12:00 PM PH time).
/// </summary>
public sealed class DirectoryPagesHttpTests
{
    private static DugtongWebFactory factory = null!;

    [OneTimeSetUp]
    public static void StartFactory() => factory = new DugtongWebFactory();

    [OneTimeTearDown]
    public static void StopFactory() => factory.Dispose();

    private const string Disclaimer = "For coordination only. Always confirm with the hospital or blood bank.";

    private Task<int> AddBankAsync(string name, string city, string? phone = null, decimal lat = 14.55470m, decimal lng = 121.02440m) =>
        factory.WithDbAsync(async db =>
        {
            var b = new BloodBank
            {
                Name = name, AddressLine = "1 Sample Road", City = city, Latitude = lat, Longitude = lng, Phone = phone,
                CreatedAt = factory.LocalNow, UpdatedAt = factory.LocalNow,
            };
            db.BloodBanks.Add(b);
            await db.SaveChangesAsync();
            return b.BloodBankId;
        });

    private Task<int> AddDriveAsync(string title, DateTime startsAt, DateTime endsAt) =>
        factory.WithDbAsync(async db =>
        {
            var d = new BloodDrive
            {
                Title = title, Organizer = "Sample Barangay Council", Venue = "Sample Covered Court", City = "Iloilo City",
                Latitude = 10.72020m, Longitude = 122.56210m, StartsAt = startsAt, EndsAt = endsAt, Details = "Bring a valid ID.",
                CreatedAt = factory.LocalNow, UpdatedAt = factory.LocalNow,
            };
            db.BloodDrives.Add(d);
            await db.SaveChangesAsync();
            return d.BloodDriveId;
        });

    private Task<int> AddStoryAsync(string title, bool published) =>
        factory.WithDbAsync(async db =>
        {
            var s = new Story
            {
                Title = title, Body = "A short fictional story for the tests.", IsPublished = published,
                PublishedAt = published ? factory.LocalNow.AddDays(-1) : null,
                CreatedAt = factory.LocalNow, UpdatedAt = factory.LocalNow,
            };
            db.Stories.Add(s);
            await db.SaveChangesAsync();
            return s.StoryId;
        });

    /// <summary>The markup of one blood bank card: from its id to the next card or the end of the list.</summary>
    private static string BankCard(string html, int id)
    {
        var start = html.IndexOf($"id=\"bank-{id}\"", StringComparison.Ordinal);
        Assert.That(start >= 0, Is.True, $"card bank-{id} not found");
        var next = html.IndexOf("id=\"bank-", start + 1, StringComparison.Ordinal);
        var end = next >= 0 ? next : html.IndexOf("</ol>", start, StringComparison.Ordinal);
        return html[start..end];
    }

    private static string Footer(string html)
    {
        var start = html.IndexOf("<footer class=\"site-footer\"", StringComparison.Ordinal);
        Assert.That(start >= 0, Is.True, "footer not found");
        return html[start..html.IndexOf("</footer>", start, StringComparison.Ordinal)];
    }

    // ----- blood banks -----

    [Test]
    public async Task BloodBanks_IsAnonymous_AndListsTheBanks()
    {
        await AddBankAsync("Alpha Test Blood Center", "Makati");
        await AddBankAsync("Beta Test Blood Center", "Manila");

        var response = await factory.NewClient().GetAsync("/BloodBanks");

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        var html = await response.Content.ReadAsStringAsync();
        Assert.That(html, Does.Contain("Alpha Test Blood Center"));
        Assert.That(html, Does.Contain("Beta Test Blood Center"));
    }

    [Test]
    public async Task BloodBanks_CityFilter_NarrowsTheList_AndMarksTheActiveChip()
    {
        await AddBankAsync("Makati Filter Blood Bank", "Makati");
        await AddBankAsync("Manila Filter Blood Bank", "Manila");

        var html = await factory.NewClient().GetStringAsync("/BloodBanks?city=Makati");

        Assert.That(html, Does.Contain("Makati Filter Blood Bank"));
        Assert.That(html, Does.Not.Contain("Manila Filter Blood Bank"));
        Assert.That(html, Does.Match("<a[^>]*aria-current=\"page\"[^>]*>Makati</a>"));
        Assert.That(html, Does.Not.Match("<a[^>]*aria-current=\"page\"[^>]*>All cities</a>"));
        Assert.That(html, Does.Not.Match("<a[^>]*aria-current=\"page\"[^>]*>Manila</a>"));
    }

    [Test]
    public async Task BloodBanks_CallLink_OnlyWithAPhone_AndDialsDigitsAndPlusOnly()
    {
        var withPhone = await AddBankAsync("Phone Test Blood Bank", "Makati", phone: "+63 (2) 8527-0861");
        var withoutPhone = await AddBankAsync("No Phone Test Blood Bank", "Makati");

        var html = await factory.NewClient().GetStringAsync("/BloodBanks");

        // Razor may encode "+" as &#x2B; inside attributes; decode to compare the dialled value.
        var phoned = WebUtility.HtmlDecode(BankCard(html, withPhone));
        Assert.That(phoned, Does.Contain("href=\"tel:+63285270861\""));
        foreach (Match m in Regex.Matches(phoned, "href=\"tel:([^\"]*)\""))
            Assert.That(m.Groups[1].Value, Does.Match("^[0-9+]+$"));
        Assert.That(WebUtility.HtmlDecode(BankCard(html, withoutPhone)), Does.Not.Contain("tel:"));
    }

    [Test]
    public async Task BloodBanks_DirectionsLink_UsesTheBankCoordinates_AndOpensSafely()
    {
        var id = await AddBankAsync("Directions Test Blood Bank", "Makati", lat: 14.55471m, lng: 121.02441m);

        var html = await factory.NewClient().GetStringAsync("/BloodBanks");

        var card = BankCard(html, id);
        var link = Regex.Match(card, "<a[^>]*href=\"https://www\\.google\\.com/maps/dir/\\?api=1&(?:amp;)?destination=14\\.55471,121\\.02441\"[^>]*>");
        Assert.That(link.Success, Is.True, "directions link with the bank's coordinates not found");
        Assert.That(link.Value, Does.Contain("rel=\"noopener\""));
        Assert.That(link.Value, Does.Contain("target=\"_blank\""));
    }

    [Test]
    public async Task BloodBanks_EncodesAdminEnteredText()
    {
        await AddBankAsync("<script>alert(1)</script> Test Bank", "Makati");

        var html = await factory.NewClient().GetStringAsync("/BloodBanks");

        Assert.That(html, Does.Not.Contain("<script>alert(1)</script>"));
        Assert.That(html, Does.Contain("&lt;script&gt;alert(1)&lt;/script&gt; Test Bank"));
    }

    [TestCase(false)]
    [TestCase(true)]
    public async Task BloodBanks_AddressOnlyCards_HaveDirectionsWithoutInventedPins(bool includePinnedBank)
    {
        using var isolated = new DugtongWebFactory();
        var ids = await isolated.WithDbAsync(async db =>
        {
            db.BloodBanks.RemoveRange(db.BloodBanks);
            var addressOnly = new BloodBank
            {
                Name = "Address & Care Blood Center", AddressLine = "12 A/B Street", City = "Makati",
                Latitude = null, Longitude = null, Hours = "Open 24 hours",
                CreatedAt = isolated.LocalNow, UpdatedAt = isolated.LocalNow,
            };
            var pinned = new BloodBank
            {
                Name = "Pinned Blood Center", AddressLine = "1 Sample Road", City = "Makati",
                Latitude = 14.55471m, Longitude = 121.02441m,
                CreatedAt = isolated.LocalNow, UpdatedAt = isolated.LocalNow,
            };
            db.BloodBanks.Add(addressOnly);
            if (includePinnedBank) db.BloodBanks.Add(pinned);
            await db.SaveChangesAsync();
            return (AddressOnly: addressOnly.BloodBankId, Pinned: pinned.BloodBankId);
        });

        var rawHtml = await isolated.NewClient().GetStringAsync("/BloodBanks");
        var html = WebUtility.HtmlDecode(rawHtml);
        var card = BankCard(html, ids.AddressOnly);
        Assert.That(card, Does.Contain("12 A/B Street, Makati"));
        Assert.That(card, Does.Contain("Open 24 hours"));
        Assert.That(card, Does.Contain("href=\"https://www.google.com/maps/dir/?api=1&destination="
            + Uri.EscapeDataString("Address & Care Blood Center, 12 A/B Street, Makati") + "\""));
        Assert.That(card, Does.Contain("target=\"_blank\""));
        Assert.That(card, Does.Contain("rel=\"noopener\""));
        Assert.That(card, Does.Not.Contain("data-distance"));
        Assert.That(card, Does.Not.Contain("data-show-on-map"));
        Assert.That(html, Does.Contain("Metro Manila"));

        if (includePinnedBank)
        {
            var pinnedCard = BankCard(html, ids.Pinned);
            Assert.That(pinnedCard, Does.Contain($"data-show-on-map=\"{ids.Pinned}\""));
            Assert.That(pinnedCard, Does.Contain("destination=14.55471,121.02441"));
            var markerAttribute = Regex.Match(rawHtml, "data-markers=\"([^\"]*)\"");
            Assert.That(markerAttribute.Success, Is.True);
            using var markers = System.Text.Json.JsonDocument.Parse(WebUtility.HtmlDecode(markerAttribute.Groups[1].Value));
            var marker = AssertEx.Single(markers.RootElement.EnumerateArray());
            Assert.That(marker.GetProperty("id").GetInt32(), Is.EqualTo(ids.Pinned));
            Assert.That(html, Does.Contain($"data-min-lat=\"{MetroManilaCities.MinLatitude.ToString(System.Globalization.CultureInfo.InvariantCulture)}\""));
            Assert.That(html, Does.Contain($"data-max-lat=\"{MetroManilaCities.MaxLatitude.ToString(System.Globalization.CultureInfo.InvariantCulture)}\""));
            Assert.That(html, Does.Contain($"data-min-lng=\"{MetroManilaCities.MinLongitude.ToString(System.Globalization.CultureInfo.InvariantCulture)}\""));
            Assert.That(html, Does.Contain($"data-max-lng=\"{MetroManilaCities.MaxLongitude.ToString(System.Globalization.CultureInfo.InvariantCulture)}\""));
            Assert.That(html, Does.Contain("data-default-zoom=\"11\""));
        }
        else
        {
            Assert.That(html, Does.Contain("Map pins are not available"));
            Assert.That(html, Does.Not.Contain("data-directory-map"));
            Assert.That(html, Does.Not.Contain("data-locate"));
            Assert.That(html, Does.Not.Contain("/js/directory-map.js"));
            Assert.That(html, Does.Not.Contain("/js/map.js"));
            Assert.That(html, Does.Not.Contain("leaflet.js"));
        }
    }

    // ----- blood drives -----

    [Test]
    public async Task BloodDrives_ListsUpcomingDrivesInPhTime_AndHidesEndedOnes()
    {
        var now = factory.LocalNow;
        await AddDriveAsync("Upcoming Test Drive", now.AddDays(2), now.AddDays(2).AddHours(6));
        await AddDriveAsync("Ended Test Drive", now.AddDays(-3), now.AddDays(-3).AddHours(6));

        var response = await factory.NewClient().GetAsync("/BloodDrives");

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        var html = WebUtility.HtmlDecode(await response.Content.ReadAsStringAsync());
        Assert.That(html, Does.Contain("Upcoming Test Drive"));
        Assert.That(html, Does.Contain("Fri, Nov 27 · 12:00 PM – 6:00 PM"));   // 04:00–10:00 UTC
        Assert.That(html, Does.Not.Contain("Ended Test Drive"));
    }

    [Test]
    public async Task BloodDriveDetails_Renders_AndShowsTheEndedNoticeOnlyOnceEnded()
    {
        var now = factory.LocalNow;
        var upcoming = await AddDriveAsync("Details Upcoming Drive", now.AddDays(5), now.AddDays(5).AddHours(4));
        var ended = await AddDriveAsync("Details Ended Drive", now.AddDays(-2), now.AddDays(-2).AddHours(4));
        var client = factory.NewClient();

        var upcomingResponse = await client.GetAsync($"/BloodDrives/{upcoming}");
        Assert.That(upcomingResponse.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        var upcomingHtml = await upcomingResponse.Content.ReadAsStringAsync();
        Assert.That(upcomingHtml, Does.Contain("Details Upcoming Drive"));
        Assert.That(upcomingHtml, Does.Contain("Sample Covered Court"));
        Assert.That(upcomingHtml, Does.Contain($"href=\"/BloodDrives/{upcoming}/calendar.ics\""));
        Assert.That(upcomingHtml, Does.Not.Contain("This blood drive has ended."));

        var endedHtml = await client.GetStringAsync($"/BloodDrives/{ended}");
        Assert.That(endedHtml, Does.Contain("Details Ended Drive"));
        Assert.That(endedHtml, Does.Contain("This blood drive has ended."));
    }

    [TestCase("/BloodDrives/999999")]
    [TestCase("/BloodDrives/999999/calendar.ics")]
    public async Task BloodDrive_MissingId_Returns404(string url)
    {
        var response = await factory.NewClient().GetAsync(url);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.NotFound));
    }

    [Test]
    public async Task BloodDriveCalendar_DownloadsAnIcsFile()
    {
        var now = factory.LocalNow;
        var id = await AddDriveAsync("Calendar Test Drive", now.AddDays(3), now.AddDays(3).AddHours(5));

        var response = await factory.NewClient().GetAsync($"/BloodDrives/{id}/calendar.ics");

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        Assert.That(response.Content.Headers.ContentType?.MediaType, Is.EqualTo("text/calendar"));
        var disposition = response.Content.Headers.ContentDisposition;
        Assert.That(disposition, Is.Not.Null);
        Assert.That(disposition.DispositionType, Is.EqualTo("attachment"));
        Assert.That(disposition.FileName?.Trim('"'), Is.EqualTo($"blood-drive-{id}.ics"));
        var body = await response.Content.ReadAsStringAsync();
        Assert.That(body, Does.StartWith("BEGIN:VCALENDAR"));
        Assert.That(body, Does.Contain("Calendar Test Drive"));
    }

    // ----- stories -----

    [Test]
    public async Task Stories_ShowsPublishedStoriesOnly()
    {
        await AddStoryAsync("Published Test Story", published: true);
        await AddStoryAsync("Draft Test Story", published: false);

        var response = await factory.NewClient().GetAsync("/Stories");

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        var html = await response.Content.ReadAsStringAsync();
        Assert.That(html, Does.Contain("Published Test Story"));
        Assert.That(html, Does.Not.Contain("Draft Test Story"));
    }

    // ----- chrome -----

    [Test]
    public async Task AnonymousNav_LinksToBloodBanksAndBloodDrives()
    {
        var html = await factory.NewClient().GetStringAsync("/");
        // The footer links to both pages too, so look inside the main nav only.
        var nav = Regex.Match(html, "<nav[^>]*aria-label=\"Main\"[^>]*>[\\s\\S]*?</nav>");
        Assert.That(nav.Success, Is.True, "main nav not found");

        Assert.That(nav.Value, Does.Contain("href=\"/BloodBanks\""));
        Assert.That(nav.Value, Does.Contain("href=\"/BloodDrives\""));
    }

    [TestCase("/")]
    [TestCase("/Home/Help")]
    [TestCase("/Home/Eligibility")]
    [TestCase("/BloodBanks")]
    [TestCase("/BloodDrives")]
    [TestCase("/Stories")]
    public async Task NoPage_LinksToTheRemovedHospitalFinder(string url)
    {
        var html = await factory.NewClient().GetStringAsync(url);

        Assert.That(html, Does.Not.Contain("href=\"/Hospitals"));
    }

    [Test]
    public async Task HospitalFinder_IsGone()
    {
        // Signed in, so the fallback authorization policy can't turn the missing page into a login redirect.
        var client = await factory.LoginAsync(await factory.CreateUserAsync());

        var response = await client.GetAsync("/Hospitals");

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.NotFound));
    }

    [Test]
    public async Task Footer_LinksToTheDirectories_HelpAndDisclaimer_WithoutMailtoWhenNoSupportEmail()
    {
        var html = await factory.NewClient().GetStringAsync("/Home/Privacy");
        var footer = Footer(html);

        Assert.That(footer, Does.Contain("href=\"/BloodDrives\""));
        Assert.That(footer, Does.Contain("href=\"/BloodBanks\""));
        Assert.That(footer, Does.Contain("href=\"/Stories\""));
        Assert.That(footer, Does.Contain("href=\"/Home/Help#contact\""));
        Assert.That(footer, Does.Contain("#myths\""));
        Assert.That(footer, Does.Contain(Disclaimer));
        Assert.That(footer, Does.Match("class=\"footer-icon-link\"[^>]*href=\"/Home/Help#contact\""));
        Assert.That(html, Does.Not.Contain("mailto:"));
    }

    [Test]
    public async Task Footer_WithSupportEmail_HasAMailtoLink()
    {
        using var configured = factory.WithWebHostBuilder(b => b.UseSetting("Support:Email", "help-desk@example.test"));
        var client = configured.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });

        var html = await client.GetStringAsync("/Home/Privacy");

        Assert.That(Footer(html), Does.Contain("href=\"mailto:help-desk@example.test\""));
    }

    // ----- static assets -----

    [TestCase("/js/directory-map.js", "text/javascript")]
    [TestCase("/css/directory.css", "text/css")]
    public async Task DirectoryAssets_AreServed(string url, string mediaType)
    {
        using var response = await factory.NewClient().GetAsync(url);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        Assert.That(response.Content.Headers.ContentType?.MediaType, Is.EqualTo(mediaType));
    }
}
