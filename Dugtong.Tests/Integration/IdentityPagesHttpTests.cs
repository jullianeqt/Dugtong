using System.Net;
using Dugtong.Tests.Infrastructure;

namespace Dugtong.Tests.Integration;

/// <summary>The restyled Register page and the scaffolded Login page keep Identity's behaviour.</summary>
public sealed class IdentityPagesHttpTests(DugtongWebFactory factory) : IClassFixture<DugtongWebFactory>
{
    private static async Task<HttpResponseMessage> PostLoginAsync(HttpClient client, string email, string password, string? returnUrl = null)
    {
        var url = "/Identity/Account/Login" + (returnUrl is null ? "" : "?returnUrl=" + Uri.EscapeDataString(returnUrl));
        var token = DugtongWebFactory.ExtractToken(await client.GetStringAsync(url));
        return await client.PostAsync(url, new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["Input.Email"] = email, ["Input.Password"] = password, ["Input.RememberMe"] = "false",
            ["__RequestVerificationToken"] = token,
        }));
    }

    [Fact]
    public async Task Register_KeepsEveryFieldName()
    {
        var html = await factory.NewClient().GetStringAsync("/Identity/Account/Register");

        foreach (var name in new[]
        {
            "Input.FullName", "Input.Email", "Input.PhoneNumber", "Input.AddressLine", "Input.City", "Input.BloodType",
            "Input.GovernmentId", "Input.ProofType", "Input.BloodTypeProof", "Input.Password", "Input.ConfirmPassword",
            "Input.AgreeToPrivacyNotice",
        })
            Assert.Contains($"name=\"{name}\"", html);

        Assert.Contains("id=\"registerSubmit\"", html);
        Assert.Contains("data-val-range-min=\"True\"", html);     // the privacy box keeps its must-be-ticked rule
        Assert.Contains("/js/validation-extensions", html);
        Assert.Equal(3, html.Split("accept=\".jpg,.jpeg,.png,.pdf\"").Length);
    }

    [Fact]
    public async Task Register_InvalidPost_KeepsTheChosenBloodTypeAndProof()
    {
        var client = factory.NewClient();
        var token = DugtongWebFactory.ExtractToken(await client.GetStringAsync("/Identity/Account/Register"));
        var form = new MultipartFormDataContent
        {
            { new StringContent("BNegative"), "Input.BloodType" },
            { new StringContent("MedicalCertificate"), "Input.ProofType" },
            { new StringContent(token), "__RequestVerificationToken" },
        };

        var response = await client.PostAsync("/Identity/Account/Register", form);
        var html = await response.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Matches("value=\"BNegative\"[^>]*checked", html);
        Assert.Matches("value=\"MedicalCertificate\"[^>]*checked", html);
        Assert.DoesNotMatch("value=\"OPositive\"[^>]*checked", html);
    }

    [Fact]
    public async Task Login_WrongPassword_ShowsAnError()
    {
        var user = await factory.CreateUserAsync();

        var response = await PostLoginAsync(factory.NewClient(), user.Email, "Wrong-Passw0rd!");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("Invalid login attempt.", await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Login_RedirectsToALocalReturnUrl_ButNotToAnotherSite()
    {
        var user = await factory.CreateUserAsync();

        var local = await PostLoginAsync(factory.NewClient(), user.Email, user.Password, "/Verification");
        Assert.Equal(HttpStatusCode.Redirect, local.StatusCode);
        Assert.Equal("/Verification", local.Headers.Location!.OriginalString);

        var external = await PostLoginAsync(factory.NewClient(), user.Email, user.Password, "https://evil.example/");
        Assert.NotEqual(HttpStatusCode.Redirect, external.StatusCode);   // LocalRedirect refuses it
    }

    [Fact]
    public async Task Login_LocksTheAccountAfterRepeatedFailures()
    {
        var user = await factory.CreateUserAsync();

        HttpResponseMessage last = null!;
        for (var i = 0; i < 5; i++)
            last = await PostLoginAsync(factory.NewClient(), user.Email, "Wrong-Passw0rd!");

        Assert.Equal(HttpStatusCode.Redirect, last.StatusCode);
        Assert.Contains("/Account/Lockout", last.Headers.Location!.OriginalString);
        var correct = await PostLoginAsync(factory.NewClient(), user.Email, user.Password);
        Assert.Contains("/Account/Lockout", correct.Headers.Location!.OriginalString);
    }

    [Fact]
    public async Task ForgotPassword_SaysResetByEmailIsOff_AndHasNoForm()
    {
        var response = await factory.NewClient().GetAsync("/Identity/Account/ForgotPassword");
        var html = await response.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("isn't turned on", html);
        Assert.DoesNotContain("name=\"Input.Email\"", html);    // no form that pretends to send an e-mail
    }
}
