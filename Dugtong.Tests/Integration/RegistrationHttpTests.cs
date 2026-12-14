using System.Net;
using Dugtong.Constants;
using Dugtong.Models.Enums;
using Dugtong.Tests.Infrastructure;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Dugtong.Tests.Integration;

/// <summary>Registration through the real Identity page (I1, I2, I8, I9).</summary>
public sealed class RegistrationHttpTests
{
    private static DugtongWebFactory factory = null!;

    [OneTimeSetUp]
    public static void StartFactory() => factory = new DugtongWebFactory();

    [OneTimeTearDown]
    public static void StopFactory() => factory.Dispose();

    private static readonly byte[] Pdf = [0x25, 0x50, 0x44, 0x46, 0x2D, 0x31, 0x2E, 0x34, 0x0A];
    private int _n;

    private async Task<HttpResponseMessage> RegisterAsync(string? email = null, string city = "Makati", bool pdfProof = true)
    {
        email ??= $"register{Interlocked.Increment(ref _n)}-{Guid.NewGuid():N}@gmail.com";
        var client = factory.NewClient();
        var token = DugtongWebFactory.ExtractToken(await client.GetStringAsync("/Identity/Account/Register"));

        var form = new MultipartFormDataContent
        {
            { new StringContent("Sample Registrant"), "Input.FullName" },
            { new StringContent(email), "Input.Email" },
            { new StringContent("09171234567"), "Input.PhoneNumber" },
            { new StringContent("1 Fake Street, Brgy Sample"), "Input.AddressLine" },
            { new StringContent(city), "Input.City" },
            { new StringContent("OPositive"), "Input.BloodType" },
            { new StringContent("BloodDonorCard"), "Input.ProofType" },
            { new StringContent("Test-Passw0rd!"), "Input.Password" },
            { new StringContent("Test-Passw0rd!"), "Input.ConfirmPassword" },
            { new StringContent("true"), "Input.AgreeToPrivacyNotice" },
            { new StringContent(token), "__RequestVerificationToken" },
        };
        form.Add(File(DugtongWebFactory.TinyPng, "image/png"), "Input.GovernmentId", "id.png");
        form.Add(File(pdfProof ? Pdf : DugtongWebFactory.TinyPng, pdfProof ? "application/pdf" : "image/png"),
            "Input.BloodTypeProof", pdfProof ? "card.pdf" : "card.png");
        LastEmail = email;
        return await client.PostAsync("/Identity/Account/Register", form);
    }

    private string LastEmail = "";

    private static ByteArrayContent File(byte[] bytes, string type)
    {
        var c = new ByteArrayContent(bytes);
        c.Headers.ContentType = new System.Net.Http.Headers.MediaTypeHeaderValue(type);
        return c;
    }

    // Uploads are stored in the UploadedFiles table (D-43), not on disk.
    private Task<int> UploadedFileCount() => factory.WithDbAsync(db => db.UploadedFiles.CountAsync());

    [Test] // I1
    public async Task Registration_CreatesUserProfilePendingVerificationAndTwoDocuments()
    {
        var response = await RegisterAsync();

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Redirect));
        Assert.That(response.Headers.Location!.OriginalString, Does.Contain("/Dashboard"));

        await factory.WithDbAsync(async db =>
        {
            var user = await db.Users.SingleAsync(u => u.Email == LastEmail);
            Assert.That(user.ActiveMode, Is.EqualTo(AccountMode.Donor));
            Assert.That(user.City, Is.EqualTo(MetroManilaCity.Makati));

            var profile = await db.DonorProfiles.SingleAsync(p => p.UserId == user.Id);
            Assert.That(profile.BloodType, Is.EqualTo(BloodType.OPositive));

            var verification = await db.AccountVerifications.Include(v => v.Documents).SingleAsync(v => v.UserId == user.Id);
            Assert.That(verification.Status, Is.EqualTo(VerificationStatus.Pending));
            Assert.That(verification.Documents.Count, Is.EqualTo(2));
            Assert.That(verification.Documents.Any(d => d.DocumentType == DocumentType.GovernmentId), Is.True);
            Assert.That(verification.Documents.Any(d => d.DocumentType == DocumentType.BloodDonorCard), Is.True);
            AssertEx.All(verification.Documents, d => Assert.That(d.StoredFileName, Does.Not.Contain("id.png"))); // original name is never the path

            using var scope = factory.Services.CreateScope();
            var users = scope.ServiceProvider.GetRequiredService<UserManager<Dugtong.Models.ApplicationUser>>();
            Assert.That(await users.GetRolesAsync(user), Is.EqualTo([Roles.User]));
        });
        Assert.That(await UploadedFileCount(), Is.GreaterThanOrEqualTo(2));
    }

    [Test] // I2
    public async Task Registration_DatabaseFailure_LeavesNoUserAndDeletesUploads()
    {
        var before = await UploadedFileCount();
        factory.FailVerificationInserts = true;
        string email;
        HttpResponseMessage response;
        try
        {
            response = await RegisterAsync();
            email = LastEmail;
        }
        finally { factory.FailVerificationInserts = false; }

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK)); // the form is shown again
        Assert.That(await response.Content.ReadAsStringAsync(), Does.Contain("could not create your account").IgnoreCase);
        Assert.That(await factory.WithDbAsync(db => db.Users.AnyAsync(u => u.Email == email)), Is.False);
        Assert.That(await UploadedFileCount(), Is.EqualTo(before));
    }

    [Test] // I8
    public async Task NonGmailAddress_IsRejected()
    {
        var response = await RegisterAsync("someone@yahoo.com");

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        Assert.That(await response.Content.ReadAsStringAsync(), Does.Contain("Gmail address"));
        Assert.That(await factory.WithDbAsync(db => db.Users.AnyAsync(u => u.Email == "someone@yahoo.com")), Is.False);
    }

    // I9
    [TestCase("99")]
    [TestCase("-1")]
    [TestCase("Cebu")]
    public async Task CityOutsideTheMetroManilaList_IsRejected(string city)
    {
        var before = await UploadedFileCount();

        var response = await RegisterAsync(city: city);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        Assert.That(await factory.WithDbAsync(db => db.Users.AnyAsync(u => u.Email == LastEmail)), Is.False);
        Assert.That(await UploadedFileCount(), Is.EqualTo(before));
    }

    [Test]
    public async Task DuplicateEmail_IsRejected()
    {
        var first = await RegisterAsync();
        Assert.That(first.StatusCode, Is.EqualTo(HttpStatusCode.Redirect));
        var email = LastEmail;

        var second = await RegisterAsync(email);

        Assert.That(second.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        Assert.That(await factory.WithDbAsync(db => db.Users.CountAsync(u => u.Email == email)), Is.EqualTo(1));
    }

    [Test]
    public async Task SameGmailInboxWithDots_IsRejected()
    {
        var local = $"dotted{Guid.NewGuid():N}";
        Assert.That((await RegisterAsync($"{local}@gmail.com")).StatusCode, Is.EqualTo(HttpStatusCode.Redirect));

        var second = await RegisterAsync($"{local[..3]}.{local[3..]}@gmail.com");

        Assert.That(second.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        Assert.That(await second.Content.ReadAsStringAsync(), Does.Contain("An account with this email already exists."));
    }

    [Test]
    public async Task UppercaseGmailDomain_IsAccepted_AndStoredLowercase()
    {
        var local = $"upper{Guid.NewGuid():N}";

        Assert.That((await RegisterAsync($"{local}@Gmail.COM")).StatusCode, Is.EqualTo(HttpStatusCode.Redirect));
        Assert.That(await factory.WithDbAsync(db => db.Users.CountAsync(u => u.Email == $"{local}@gmail.com")), Is.EqualTo(1));
    }

    [Test]
    public async Task PlusAlias_IsRejected()
    {
        var response = await RegisterAsync($"alias{Guid.NewGuid():N}+x@gmail.com");

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK));
    }
}
