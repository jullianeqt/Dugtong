using System.Net;
using Dugtong.Constants;
using Dugtong.Models.Enums;
using Dugtong.Tests.Infrastructure;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Dugtong.Tests.Integration;

/// <summary>Registration through the real Identity page (I1, I2, I8, I9).</summary>
public sealed class RegistrationHttpTests(DugtongWebFactory factory) : IClassFixture<DugtongWebFactory>
{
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

    private int UploadedFileCount() =>
        Directory.Exists(factory.UploadRoot) ? Directory.GetFiles(factory.UploadRoot, "*", SearchOption.AllDirectories).Length : 0;

    [Fact] // I1
    public async Task Registration_CreatesUserProfilePendingVerificationAndTwoDocuments()
    {
        var response = await RegisterAsync();

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Contains("/Dashboard", response.Headers.Location!.OriginalString);

        await factory.WithDbAsync(async db =>
        {
            var user = await db.Users.SingleAsync(u => u.Email == LastEmail);
            Assert.Equal(AccountMode.Donor, user.ActiveMode);
            Assert.Equal(MetroManilaCity.Makati, user.City);

            var profile = await db.DonorProfiles.SingleAsync(p => p.UserId == user.Id);
            Assert.Equal(BloodType.OPositive, profile.BloodType);

            var verification = await db.AccountVerifications.Include(v => v.Documents).SingleAsync(v => v.UserId == user.Id);
            Assert.Equal(VerificationStatus.Pending, verification.Status);
            Assert.Equal(2, verification.Documents.Count);
            Assert.Contains(verification.Documents, d => d.DocumentType == DocumentType.GovernmentId);
            Assert.Contains(verification.Documents, d => d.DocumentType == DocumentType.BloodDonorCard);
            Assert.All(verification.Documents, d => Assert.DoesNotContain("id.png", d.StoredFileName)); // original name is never the path

            using var scope = factory.Services.CreateScope();
            var users = scope.ServiceProvider.GetRequiredService<UserManager<Dugtong.Models.ApplicationUser>>();
            Assert.Equal([Roles.User], await users.GetRolesAsync(user));
        });
        Assert.True(UploadedFileCount() >= 2);
    }

    [Fact] // I2
    public async Task Registration_DatabaseFailure_LeavesNoUserAndDeletesUploads()
    {
        var before = UploadedFileCount();
        factory.FailVerificationInserts = true;
        string email;
        HttpResponseMessage response;
        try
        {
            response = await RegisterAsync();
            email = LastEmail;
        }
        finally { factory.FailVerificationInserts = false; }

        Assert.Equal(HttpStatusCode.OK, response.StatusCode); // the form is shown again
        Assert.Contains("could not create your account", await response.Content.ReadAsStringAsync(), StringComparison.OrdinalIgnoreCase);
        Assert.False(await factory.WithDbAsync(db => db.Users.AnyAsync(u => u.Email == email)));
        Assert.Equal(before, UploadedFileCount());
    }

    [Fact] // I8
    public async Task NonGmailAddress_IsRejected()
    {
        var response = await RegisterAsync("someone@yahoo.com");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("Gmail address", await response.Content.ReadAsStringAsync());
        Assert.False(await factory.WithDbAsync(db => db.Users.AnyAsync(u => u.Email == "someone@yahoo.com")));
    }

    [Theory] // I9
    [InlineData("99")]
    [InlineData("-1")]
    [InlineData("Cebu")]
    public async Task CityOutsideTheMetroManilaList_IsRejected(string city)
    {
        var before = UploadedFileCount();

        var response = await RegisterAsync(city: city);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.False(await factory.WithDbAsync(db => db.Users.AnyAsync(u => u.Email == LastEmail)));
        Assert.Equal(before, UploadedFileCount());
    }

    [Fact]
    public async Task DuplicateEmail_IsRejected()
    {
        var first = await RegisterAsync();
        Assert.Equal(HttpStatusCode.Redirect, first.StatusCode);
        var email = LastEmail;

        var second = await RegisterAsync(email);

        Assert.Equal(HttpStatusCode.OK, second.StatusCode);
        Assert.Equal(1, await factory.WithDbAsync(db => db.Users.CountAsync(u => u.Email == email)));
    }

    [Fact]
    public async Task SameGmailInboxWithDots_IsRejected()
    {
        var local = $"dotted{Guid.NewGuid():N}";
        Assert.Equal(HttpStatusCode.Redirect, (await RegisterAsync($"{local}@gmail.com")).StatusCode);

        var second = await RegisterAsync($"{local[..3]}.{local[3..]}@gmail.com");

        Assert.Equal(HttpStatusCode.OK, second.StatusCode);
        Assert.Contains("An account with this email already exists.", await second.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task UppercaseGmailDomain_IsAccepted_AndStoredLowercase()
    {
        var local = $"upper{Guid.NewGuid():N}";

        Assert.Equal(HttpStatusCode.Redirect, (await RegisterAsync($"{local}@Gmail.COM")).StatusCode);
        Assert.Equal(1, await factory.WithDbAsync(db => db.Users.CountAsync(u => u.Email == $"{local}@gmail.com")));
    }

    [Fact]
    public async Task PlusAlias_IsRejected()
    {
        var response = await RegisterAsync($"alias{Guid.NewGuid():N}+x@gmail.com");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }
}
