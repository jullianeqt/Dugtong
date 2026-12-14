using System.Net;
using System.Text.RegularExpressions;
using Dugtong.Tests.Infrastructure;

namespace Dugtong.Tests.Integration;

/// <summary>Admin password reset (D-40) and anonymizing account deletion (D-39) through the real pipeline.</summary>
public sealed class AdminAccountHttpTests
{
    private static DugtongWebFactory factory = null!;

    [OneTimeSetUp]
    public static void StartFactory() => factory = new DugtongWebFactory();

    [OneTimeTearDown]
    public static void StopFactory() => factory.Dispose();

    [Test]
    public async Task ResetPassword_ShowsTemporaryPasswordOnce_AndItSignsIn()
    {
        var user = await factory.CreateUserAsync();
        var admin = await factory.LoginAsync(await factory.CreateUserAsync(admin: true, verification: null));

        var response = await DugtongWebFactory.PostAsync(admin, $"/Admin/Users/{user.Id}/ResetPassword", tokenPage: "/Admin/Users");

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        Assert.That(response.Headers.CacheControl!.ToString(), Does.Contain("no-store"));
        var html = await response.Content.ReadAsStringAsync();
        var temp = WebUtility.HtmlDecode(Regex.Match(html, "id=\"tmp-pw\"[^>]*value=\"([^\"]+)\"").Groups[1].Value);
        Assert.That(temp.Length, Is.EqualTo(14));

        await factory.LoginAsync(user with { Password = temp });
        await Assert.ThrowsAsync<InvalidOperationException>(() => factory.LoginAsync(user));
    }

    [Test]
    public async Task Delete_BlocksSignIn_AndHidesUserFromList()
    {
        var user = await factory.CreateUserAsync();
        var admin = await factory.LoginAsync(await factory.CreateUserAsync(admin: true, verification: null));

        var response = await DugtongWebFactory.PostAsync(admin, $"/Admin/Users/{user.Id}/Delete", tokenPage: "/Admin/Users");

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Redirect));
        Assert.That(await admin.GetStringAsync("/Admin/Users"), Does.Not.Contain(user.Email));
        await Assert.ThrowsAsync<InvalidOperationException>(() => factory.LoginAsync(user));
    }

    [Test]
    public async Task DeleteAndReset_AreDeniedForOrdinaryUsers()
    {
        var target = await factory.CreateUserAsync();
        var client = await factory.LoginAsync(await factory.CreateUserAsync());

        foreach (var action in new[] { "Delete", "ResetPassword" })
        {
            var response = await DugtongWebFactory.PostAsync(client, $"/Admin/Users/{target.Id}/{action}");
            Assert.That(response.StatusCode, Is.Not.EqualTo(HttpStatusCode.OK));
            Assert.That(response.Headers.Location?.OriginalString ?? "", Does.Not.Contain("/Admin/Users"));
        }
        await factory.LoginAsync(target); // unchanged
    }
}
