using System.Net;
using Dugtong.Models.Enums;
using Dugtong.Tests.Infrastructure;

namespace Dugtong.Tests.Integration;

/// <summary>Requester pages over HTTP: create-form prefill, dashboard status tabs, details redirects.</summary>
public sealed class RequesterPagesHttpTests(DugtongWebFactory factory) : IClassFixture<DugtongWebFactory>
{
    [Fact]
    public async Task Create_PrefillsHospitalPinAndCity_FromQuery()
    {
        var client = await factory.LoginAsync(await factory.CreateUserAsync());

        var html = await client.GetStringAsync(
            "/BloodRequest/Create?hospital=%20Prefill%20Sample%20Hospital%20&lat=14.5547&lng=121.0244&city=Makati");

        Assert.Contains("value=\"Prefill Sample Hospital\"", html);
        Assert.Contains("value=\"14.5547\"", html);
        Assert.Contains("value=\"121.0244\"", html);
        Assert.Contains($"<option selected=\"selected\" value=\"{(int)MetroManilaCity.Makati}\">", html);
    }

    [Fact]
    public async Task Create_IgnoresInvalidPrefill()
    {
        var client = await factory.LoginAsync(await factory.CreateUserAsync());

        var html = await client.GetStringAsync("/BloodRequest/Create?lat=10.3157&lng=123.8854&city=Cebu&hospital=");

        Assert.DoesNotContain("10.3157", html);
        Assert.DoesNotContain("123.8854", html);
        Assert.DoesNotContain("Cebu", html);
        Assert.DoesNotContain("<option selected=\"selected\"", html.Split("id=\"City\"")[1].Split("</select>")[0]);
    }

    [Fact]
    public async Task Dashboard_Tabs_FilterByStatus()
    {
        var owner = await factory.CreateUserAsync(BloodType.APositive);
        await factory.CreateRequestAsync(owner, hospital: "Tab Open Sample Hospital");
        await factory.CreateRequestAsync(owner, hospital: "Tab Fulfilled Sample Hospital", status: RequestStatus.Fulfilled);
        await factory.CreateRequestAsync(owner, hospital: "Tab Removed Sample Hospital", status: RequestStatus.Removed);
        var client = await factory.LoginAsync(owner);

        var all = await client.GetStringAsync("/BloodRequest/Dashboard");
        var active = await client.GetStringAsync("/BloodRequest/Dashboard?tab=active");
        var fulfilled = await client.GetStringAsync("/BloodRequest/Dashboard?tab=Fulfilled");
        var closed = await client.GetStringAsync("/BloodRequest/Dashboard?tab=closed");
        var junk = await client.GetStringAsync("/BloodRequest/Dashboard?tab=%3Cscript%3E");

        foreach (var html in new[] { all, junk })
        {
            Assert.Contains("Tab Open Sample Hospital", html);
            Assert.Contains("Tab Fulfilled Sample Hospital", html);
            Assert.Contains("Tab Removed Sample Hospital", html);
        }

        Assert.Contains("Tab Open Sample Hospital", active);
        Assert.DoesNotContain("Tab Fulfilled Sample Hospital", active);

        Assert.Contains("Tab Fulfilled Sample Hospital", fulfilled);
        Assert.DoesNotContain("Tab Open Sample Hospital", fulfilled);
        Assert.DoesNotContain("Tab Removed Sample Hospital", fulfilled);

        Assert.Contains("Tab Removed Sample Hospital", closed);
        Assert.DoesNotContain("Tab Open Sample Hospital", closed);
        Assert.DoesNotContain("<script>", junk.Split("<main")[1].Split("</main>")[0]);
    }

    [Fact]
    public async Task Fulfil_FromDetails_ReturnsToDetails_AndAdminFallsBackToDetails()
    {
        var owner = await factory.CreateUserAsync(BloodType.APositive);
        var mine = await factory.CreateRequestAsync(owner);
        var byAdmin = await factory.CreateRequestAsync(owner);
        var admin = await factory.LoginAsync(await factory.CreateUserAsync(verification: null, admin: true));

        var ownerPost = await DugtongWebFactory.PostAsync(await factory.LoginAsync(owner), $"/BloodRequest/Fulfil/{mine}",
            new Dictionary<string, string> { ["returnUrl"] = $"/BloodRequest/Details/{mine}" }, tokenPage: "/BloodRequest/Dashboard");
        var adminPost = await DugtongWebFactory.PostAsync(admin, $"/BloodRequest/Fulfil/{byAdmin}", tokenPage: "/Admin");
        var offsite = await DugtongWebFactory.PostAsync(await factory.LoginAsync(owner), $"/BloodRequest/Cancel/{mine}",
            new Dictionary<string, string> { ["returnUrl"] = "https://example.com/" }, tokenPage: "/BloodRequest/Dashboard");

        Assert.Equal($"/BloodRequest/Details/{mine}", ownerPost.Headers.Location!.OriginalString);
        Assert.Equal($"/BloodRequest/Details/{byAdmin}", adminPost.Headers.Location!.OriginalString);
        Assert.Equal(HttpStatusCode.Redirect, offsite.StatusCode);
        Assert.Equal("/BloodRequest/Dashboard", offsite.Headers.Location!.OriginalString);
    }

    [Fact]
    public async Task Details_Owner_SeesBloodBankTipAndPrivacyNote()
    {
        var owner = await factory.CreateUserAsync(BloodType.APositive);
        var id = await factory.CreateRequestAsync(owner, hospital: "Tip Sample Hospital");

        var html = await (await factory.LoginAsync(owner)).GetStringAsync($"/BloodRequest/Details/{id}");

        Assert.Contains("Tip Sample Hospital", html);
        Assert.Contains("Call the hospital blood bank first", html);
        Assert.Contains("Contact details are shared only after a donor accepts", html);
        Assert.Contains("0 of 2 units completed", html);
    }
}
