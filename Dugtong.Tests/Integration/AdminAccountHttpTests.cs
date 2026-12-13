using System.Net;
using System.Text.RegularExpressions;
using Dugtong.Tests.Infrastructure;

namespace Dugtong.Tests.Integration;

/// <summary>Admin password reset (D-40) and anonymizing account deletion (D-39) through the real pipeline.</summary>
public sealed class AdminAccountHttpTests(DugtongWebFactory factory) : IClassFixture<DugtongWebFactory>
{
    [Fact]
    public async Task ResetPassword_ShowsTemporaryPasswordOnce_AndItSignsIn()
    {
        var user = await factory.CreateUserAsync();
        var admin = await factory.LoginAsync(await factory.CreateUserAsync(admin: true, verification: null));

        var response = await DugtongWebFactory.PostAsync(admin, $"/Admin/Users/{user.Id}/ResetPassword", tokenPage: "/Admin/Users");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("no-store", response.Headers.CacheControl!.ToString());
        var html = await response.Content.ReadAsStringAsync();
        var temp = WebUtility.HtmlDecode(Regex.Match(html, "id=\"tmp-pw\"[^>]*value=\"([^\"]+)\"").Groups[1].Value);
        Assert.Equal(14, temp.Length);

        await factory.LoginAsync(user with { Password = temp });
        await Assert.ThrowsAsync<InvalidOperationException>(() => factory.LoginAsync(user));
    }

    [Fact]
    public async Task Delete_BlocksSignIn_AndHidesUserFromList()
    {
        var user = await factory.CreateUserAsync();
        var admin = await factory.LoginAsync(await factory.CreateUserAsync(admin: true, verification: null));

        var response = await DugtongWebFactory.PostAsync(admin, $"/Admin/Users/{user.Id}/Delete", tokenPage: "/Admin/Users");

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.DoesNotContain(user.Email, await admin.GetStringAsync("/Admin/Users"));
        await Assert.ThrowsAsync<InvalidOperationException>(() => factory.LoginAsync(user));
    }

    [Fact]
    public async Task DeleteAndReset_AreDeniedForOrdinaryUsers()
    {
        var target = await factory.CreateUserAsync();
        var client = await factory.LoginAsync(await factory.CreateUserAsync());

        foreach (var action in new[] { "Delete", "ResetPassword" })
        {
            var response = await DugtongWebFactory.PostAsync(client, $"/Admin/Users/{target.Id}/{action}");
            Assert.NotEqual(HttpStatusCode.OK, response.StatusCode);
            Assert.DoesNotContain("/Admin/Users", response.Headers.Location?.OriginalString ?? "");
        }
        await factory.LoginAsync(target); // unchanged
    }
}
