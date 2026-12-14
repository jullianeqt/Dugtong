using System.Net;
using Dugtong.Tests.Infrastructure;

namespace Dugtong.Tests.Integration;

/// <summary>The restyled Register page and the scaffolded Login page keep Identity's behaviour.</summary>
public sealed class IdentityPagesHttpTests
{
    private static DugtongWebFactory factory = null!;

    [OneTimeSetUp]
    public static void StartFactory() => factory = new DugtongWebFactory();

    [OneTimeTearDown]
    public static void StopFactory() => factory.Dispose();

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

    [Test]
    public async Task Register_KeepsEveryFieldName()
    {
        var html = await factory.NewClient().GetStringAsync("/Identity/Account/Register");

        foreach (var name in new[]
        {
            "Input.FullName", "Input.Email", "Input.PhoneNumber", "Input.AddressLine", "Input.City", "Input.BloodType",
            "Input.GovernmentId", "Input.ProofType", "Input.BloodTypeProof", "Input.Password", "Input.ConfirmPassword",
            "Input.AgreeToPrivacyNotice",
        })
            Assert.That(html, Does.Contain($"name=\"{name}\""));

        Assert.That(html, Does.Contain("id=\"registerSubmit\""));
        Assert.That(html, Does.Contain("data-val-range-min=\"True\""));     // the privacy box keeps its must-be-ticked rule
        Assert.That(html, Does.Contain("/js/validation-extensions"));
        Assert.That(html.Split("accept=\".jpg,.jpeg,.png,.pdf\"").Length, Is.EqualTo(3));
    }

    [Test]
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

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        Assert.That(html, Does.Match("value=\"BNegative\"[^>]*checked"));
        Assert.That(html, Does.Match("value=\"MedicalCertificate\"[^>]*checked"));
        Assert.That(html, Does.Not.Match("value=\"OPositive\"[^>]*checked"));
    }

    [Test]
    public async Task Login_WrongPassword_ShowsAnError()
    {
        var user = await factory.CreateUserAsync();

        var response = await PostLoginAsync(factory.NewClient(), user.Email, "Wrong-Passw0rd!");

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        Assert.That(await response.Content.ReadAsStringAsync(), Does.Contain("Invalid login attempt."));
    }

    [Test]
    public async Task Login_RedirectsToALocalReturnUrl_ButNotToAnotherSite()
    {
        var user = await factory.CreateUserAsync();

        var local = await PostLoginAsync(factory.NewClient(), user.Email, user.Password, "/Verification");
        Assert.That(local.StatusCode, Is.EqualTo(HttpStatusCode.Redirect));
        Assert.That(local.Headers.Location!.OriginalString, Is.EqualTo("/Verification"));

        var external = await PostLoginAsync(factory.NewClient(), user.Email, user.Password, "https://evil.example/");
        Assert.That(external.StatusCode, Is.Not.EqualTo(HttpStatusCode.Redirect));   // LocalRedirect refuses it
    }

    [Test]
    public async Task Login_LocksTheAccountAfterRepeatedFailures()
    {
        var user = await factory.CreateUserAsync();

        HttpResponseMessage last = null!;
        for (var i = 0; i < 5; i++)
            last = await PostLoginAsync(factory.NewClient(), user.Email, "Wrong-Passw0rd!");

        Assert.That(last.StatusCode, Is.EqualTo(HttpStatusCode.Redirect));
        Assert.That(last.Headers.Location!.OriginalString, Does.Contain("/Account/Lockout"));
        var correct = await PostLoginAsync(factory.NewClient(), user.Email, user.Password);
        Assert.That(correct.Headers.Location!.OriginalString, Does.Contain("/Account/Lockout"));
    }

    [Test]
    public async Task ForgotPassword_SaysResetByEmailIsOff_AndHasNoForm()
    {
        var response = await factory.NewClient().GetAsync("/Identity/Account/ForgotPassword");
        var html = await response.Content.ReadAsStringAsync();

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        Assert.That(html, Does.Contain("isn't turned on"));
        Assert.That(html, Does.Not.Contain("name=\"Input.Email\""));    // no form that pretends to send an e-mail
    }
}
