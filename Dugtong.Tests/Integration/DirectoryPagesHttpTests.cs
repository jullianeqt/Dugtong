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
public sealed class DirectoryPagesHttpTests(DugtongWebFactory factory) : IClassFixture<DugtongWebFactory>
{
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
        Assert.True(start >= 0, $"card bank-{id} not found");
        var next = html.IndexOf("id=\"bank-", start + 1, StringComparison.Ordinal);
        var end = next >= 0 ? next : html.IndexOf("</ol>", start, StringComparison.Ordinal);
        return html[start..end];
    }

    private static string Footer(string html)
    {
        var start = html.IndexOf("<footer class=\"site-footer\"", StringComparison.Ordinal);
        Assert.True(start >= 0, "footer not found");
        return html[start..html.IndexOf("</footer>", start, StringComparison.Ordinal)];
    }

    // ----- blood banks -----

    [Fact]
    public async Task BloodBanks_IsAnonymous_AndListsTheBanks()
    {
        await AddBankAsync("Alpha Test Blood Center", "Makati");
        await AddBankAsync("Beta Test Blood Center", "Manila");

        var response = await factory.NewClient().GetAsync("/BloodBanks");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var html = await response.Content.ReadAsStringAsync();
        Assert.Contains("Alpha Test Blood Center", html);
        Assert.Contains("Beta Test Blood Center", html);
    }

    [Fact]
    public async Task BloodBanks_CityFilter_NarrowsTheList_AndMarksTheActiveChip()
    {
        await AddBankAsync("Makati Filter Blood Bank", "Makati");
        await AddBankAsync("Manila Filter Blood Bank", "Manila");

        var html = await factory.NewClient().GetStringAsync("/BloodBanks?city=Makati");

        Assert.Contains("Makati Filter Blood Bank", html);
        Assert.DoesNotContain("Manila Filter Blood Bank", html);
        Assert.Matches(new Regex("<a[^>]*aria-current=\"page\"[^>]*>Makati</a>"), html);
        Assert.DoesNotMatch(new Regex("<a[^>]*aria-current=\"page\"[^>]*>All cities</a>"), html);
        Assert.DoesNotMatch(new Regex("<a[^>]*aria-current=\"page\"[^>]*>Manila</a>"), html);
    }

    [Fact]
    public async Task BloodBanks_CallLink_OnlyWithAPhone_AndDialsDigitsAndPlusOnly()
    {
        var withPhone = await AddBankAsync("Phone Test Blood Bank", "Makati", phone: "+63 (2) 8527-0861");
        var withoutPhone = await AddBankAsync("No Phone Test Blood Bank", "Makati");

        var html = await factory.NewClient().GetStringAsync("/BloodBanks");

        // Razor may encode "+" as &#x2B; inside attributes; decode to compare the dialled value.
        var phoned = WebUtility.HtmlDecode(BankCard(html, withPhone));
        Assert.Contains("href=\"tel:+63285270861\"", phoned);
        foreach (Match m in Regex.Matches(phoned, "href=\"tel:([^\"]*)\""))
            Assert.Matches("^[0-9+]+$", m.Groups[1].Value);
        Assert.DoesNotContain("tel:", WebUtility.HtmlDecode(BankCard(html, withoutPhone)));
    }

    [Fact]
    public async Task BloodBanks_DirectionsLink_UsesTheBankCoordinates_AndOpensSafely()
    {
        var id = await AddBankAsync("Directions Test Blood Bank", "Makati", lat: 14.55471m, lng: 121.02441m);

        var html = await factory.NewClient().GetStringAsync("/BloodBanks");

        var card = BankCard(html, id);
        var link = Regex.Match(card, "<a[^>]*href=\"https://www\\.google\\.com/maps/dir/\\?api=1&(?:amp;)?destination=14\\.55471,121\\.02441\"[^>]*>");
        Assert.True(link.Success, "directions link with the bank's coordinates not found");
        Assert.Contains("rel=\"noopener\"", link.Value);
        Assert.Contains("target=\"_blank\"", link.Value);
    }

    [Fact]
    public async Task BloodBanks_EncodesAdminEnteredText()
    {
        await AddBankAsync("<script>alert(1)</script> Test Bank", "Makati");

        var html = await factory.NewClient().GetStringAsync("/BloodBanks");

        Assert.DoesNotContain("<script>alert(1)</script>", html);
        Assert.Contains("&lt;script&gt;alert(1)&lt;/script&gt; Test Bank", html);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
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
        Assert.Contains("12 A/B Street, Makati", card);
        Assert.Contains("Open 24 hours", card);
        Assert.Contains("href=\"https://www.google.com/maps/dir/?api=1&destination="
            + Uri.EscapeDataString("Address & Care Blood Center, 12 A/B Street, Makati") + "\"", card);
        Assert.Contains("target=\"_blank\"", card);
        Assert.Contains("rel=\"noopener\"", card);
        Assert.DoesNotContain("data-distance", card);
        Assert.DoesNotContain("data-show-on-map", card);
        Assert.Contains("Metro Manila", html);

        if (includePinnedBank)
        {
            var pinnedCard = BankCard(html, ids.Pinned);
            Assert.Contains($"data-show-on-map=\"{ids.Pinned}\"", pinnedCard);
            Assert.Contains("destination=14.55471,121.02441", pinnedCard);
            var markerAttribute = Regex.Match(rawHtml, "data-markers=\"([^\"]*)\"");
            Assert.True(markerAttribute.Success);
            using var markers = System.Text.Json.JsonDocument.Parse(WebUtility.HtmlDecode(markerAttribute.Groups[1].Value));
            var marker = Assert.Single(markers.RootElement.EnumerateArray());
            Assert.Equal(ids.Pinned, marker.GetProperty("id").GetInt32());
            Assert.Contains($"data-min-lat=\"{MetroManilaCities.MinLatitude.ToString(System.Globalization.CultureInfo.InvariantCulture)}\"", html);
            Assert.Contains($"data-max-lat=\"{MetroManilaCities.MaxLatitude.ToString(System.Globalization.CultureInfo.InvariantCulture)}\"", html);
            Assert.Contains($"data-min-lng=\"{MetroManilaCities.MinLongitude.ToString(System.Globalization.CultureInfo.InvariantCulture)}\"", html);
            Assert.Contains($"data-max-lng=\"{MetroManilaCities.MaxLongitude.ToString(System.Globalization.CultureInfo.InvariantCulture)}\"", html);
            Assert.Contains("data-default-zoom=\"11\"", html);
        }
        else
        {
            Assert.Contains("Map pins are not available", html);
            Assert.DoesNotContain("data-directory-map", html);
            Assert.DoesNotContain("data-locate", html);
            Assert.DoesNotContain("/js/directory-map.js", html);
            Assert.DoesNotContain("/js/map.js", html);
            Assert.DoesNotContain("leaflet.js", html);
        }
    }

    // ----- blood drives -----

    [Fact]
    public async Task BloodDrives_ListsUpcomingDrivesInPhTime_AndHidesEndedOnes()
    {
        var now = factory.LocalNow;
        await AddDriveAsync("Upcoming Test Drive", now.AddDays(2), now.AddDays(2).AddHours(6));
        await AddDriveAsync("Ended Test Drive", now.AddDays(-3), now.AddDays(-3).AddHours(6));

        var response = await factory.NewClient().GetAsync("/BloodDrives");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var html = WebUtility.HtmlDecode(await response.Content.ReadAsStringAsync());
        Assert.Contains("Upcoming Test Drive", html);
        Assert.Contains("Fri, Nov 27 · 12:00 PM – 6:00 PM", html);   // 04:00–10:00 UTC
        Assert.DoesNotContain("Ended Test Drive", html);
    }

    [Fact]
    public async Task BloodDriveDetails_Renders_AndShowsTheEndedNoticeOnlyOnceEnded()
    {
        var now = factory.LocalNow;
        var upcoming = await AddDriveAsync("Details Upcoming Drive", now.AddDays(5), now.AddDays(5).AddHours(4));
        var ended = await AddDriveAsync("Details Ended Drive", now.AddDays(-2), now.AddDays(-2).AddHours(4));
        var client = factory.NewClient();

        var upcomingResponse = await client.GetAsync($"/BloodDrives/{upcoming}");
        Assert.Equal(HttpStatusCode.OK, upcomingResponse.StatusCode);
        var upcomingHtml = await upcomingResponse.Content.ReadAsStringAsync();
        Assert.Contains("Details Upcoming Drive", upcomingHtml);
        Assert.Contains("Sample Covered Court", upcomingHtml);
        Assert.Contains($"href=\"/BloodDrives/{upcoming}/calendar.ics\"", upcomingHtml);
        Assert.DoesNotContain("This blood drive has ended.", upcomingHtml);

        var endedHtml = await client.GetStringAsync($"/BloodDrives/{ended}");
        Assert.Contains("Details Ended Drive", endedHtml);
        Assert.Contains("This blood drive has ended.", endedHtml);
    }

    [Theory]
    [InlineData("/BloodDrives/999999")]
    [InlineData("/BloodDrives/999999/calendar.ics")]
    public async Task BloodDrive_MissingId_Returns404(string url)
    {
        var response = await factory.NewClient().GetAsync(url);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task BloodDriveCalendar_DownloadsAnIcsFile()
    {
        var now = factory.LocalNow;
        var id = await AddDriveAsync("Calendar Test Drive", now.AddDays(3), now.AddDays(3).AddHours(5));

        var response = await factory.NewClient().GetAsync($"/BloodDrives/{id}/calendar.ics");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("text/calendar", response.Content.Headers.ContentType?.MediaType);
        var disposition = response.Content.Headers.ContentDisposition;
        Assert.NotNull(disposition);
        Assert.Equal("attachment", disposition.DispositionType);
        Assert.Equal($"blood-drive-{id}.ics", disposition.FileName?.Trim('"'));
        var body = await response.Content.ReadAsStringAsync();
        Assert.StartsWith("BEGIN:VCALENDAR", body);
        Assert.Contains("Calendar Test Drive", body);
    }

    // ----- stories -----

    [Fact]
    public async Task Stories_ShowsPublishedStoriesOnly()
    {
        await AddStoryAsync("Published Test Story", published: true);
        await AddStoryAsync("Draft Test Story", published: false);

        var response = await factory.NewClient().GetAsync("/Stories");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var html = await response.Content.ReadAsStringAsync();
        Assert.Contains("Published Test Story", html);
        Assert.DoesNotContain("Draft Test Story", html);
    }

    // ----- chrome -----

    [Fact]
    public async Task AnonymousNav_LinksToBloodBanksAndBloodDrives()
    {
        var html = await factory.NewClient().GetStringAsync("/");
        // The footer links to both pages too, so look inside the main nav only.
        var nav = Regex.Match(html, "<nav[^>]*aria-label=\"Main\"[^>]*>[\\s\\S]*?</nav>");
        Assert.True(nav.Success, "main nav not found");

        Assert.Contains("href=\"/BloodBanks\"", nav.Value);
        Assert.Contains("href=\"/BloodDrives\"", nav.Value);
    }

    [Theory]
    [InlineData("/")]
    [InlineData("/Home/Help")]
    [InlineData("/Home/Eligibility")]
    [InlineData("/BloodBanks")]
    [InlineData("/BloodDrives")]
    [InlineData("/Stories")]
    public async Task NoPage_LinksToTheRemovedHospitalFinder(string url)
    {
        var html = await factory.NewClient().GetStringAsync(url);

        Assert.DoesNotContain("href=\"/Hospitals", html);
    }

    [Fact]
    public async Task HospitalFinder_IsGone()
    {
        // Signed in, so the fallback authorization policy can't turn the missing page into a login redirect.
        var client = await factory.LoginAsync(await factory.CreateUserAsync());

        var response = await client.GetAsync("/Hospitals");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task Footer_LinksToTheDirectories_HelpAndDisclaimer_WithoutMailtoWhenNoSupportEmail()
    {
        var html = await factory.NewClient().GetStringAsync("/Home/Privacy");
        var footer = Footer(html);

        Assert.Contains("href=\"/BloodDrives\"", footer);
        Assert.Contains("href=\"/BloodBanks\"", footer);
        Assert.Contains("href=\"/Stories\"", footer);
        Assert.Contains("href=\"/Home/Help#contact\"", footer);
        Assert.Contains("#myths\"", footer);
        Assert.Contains(Disclaimer, footer);
        Assert.Matches(new Regex("class=\"footer-icon-link\"[^>]*href=\"/Home/Help#contact\""), footer);
        Assert.DoesNotContain("mailto:", html);
    }

    [Fact]
    public async Task Footer_WithSupportEmail_HasAMailtoLink()
    {
        using var configured = factory.WithWebHostBuilder(b => b.UseSetting("Support:Email", "help-desk@example.test"));
        var client = configured.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });

        var html = await client.GetStringAsync("/Home/Privacy");

        Assert.Contains("href=\"mailto:help-desk@example.test\"", Footer(html));
    }

    // ----- static assets -----

    [Theory]
    [InlineData("/js/directory-map.js", "text/javascript")]
    [InlineData("/css/directory.css", "text/css")]
    public async Task DirectoryAssets_AreServed(string url, string mediaType)
    {
        using var response = await factory.NewClient().GetAsync(url);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(mediaType, response.Content.Headers.ContentType?.MediaType);
    }
}
