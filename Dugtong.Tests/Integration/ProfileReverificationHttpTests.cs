using System.Net;
using Dugtong.Models.Enums;
using Dugtong.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace Dugtong.Tests.Integration;

/// <summary>Edit-profile re-verification commits profile, Pending verification and documents together.</summary>
public sealed class ProfileReverificationHttpTests
{
    private static DugtongWebFactory factory = null!;

    [OneTimeSetUp]
    public static void StartFactory() => factory = new DugtongWebFactory();

    [OneTimeTearDown]
    public static void StopFactory() => factory.Dispose();

    private static readonly byte[] Pdf = [0x25, 0x50, 0x44, 0x46, 0x2D, 0x31, 0x2E, 0x34, 0x0A];

    // Uploads are stored in the UploadedFiles table (D-43), not on disk.
    private Task<int> UploadedFileCount() => factory.WithDbAsync(db => db.UploadedFiles.CountAsync());

    private async Task<HttpResponseMessage> ChangeBloodTypeAsync(TestUser user)
    {
        var client = await factory.LoginAsync(user);
        var token = DugtongWebFactory.ExtractToken(await client.GetStringAsync("/Donor/Profile/Edit"));
        var form = new MultipartFormDataContent
        {
            { new StringContent(user.FullName), "FullName" },
            { new StringContent("09179876543"), "PhoneNumber" },
            { new StringContent("2 Changed Street"), "AddressLine" },
            { new StringContent("Makati"), "City" },
            { new StringContent("ANegative"), "BloodType" },
            { new StringContent("true"), "ConfirmReverification" },
            { new StringContent("BloodDonorCard"), "ProofType" },
            { new StringContent(token), "__RequestVerificationToken" },
        };
        var id = new ByteArrayContent(DugtongWebFactory.TinyPng);
        id.Headers.ContentType = new("image/png");
        form.Add(id, "GovernmentId", "id.png");
        var proof = new ByteArrayContent(Pdf);
        proof.Headers.ContentType = new("application/pdf");
        form.Add(proof, "BloodTypeProof", "card.pdf");
        return await client.PostAsync("/Donor/Profile/Edit", form);
    }

    [Test]
    public async Task BloodTypeChange_CreatesOnePendingVerificationWithTwoDocuments()
    {
        var user = await factory.CreateUserAsync(BloodType.OPositive);

        var response = await ChangeBloodTypeAsync(user);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Redirect));
        await factory.WithDbAsync(async db =>
        {
            var pending = await db.AccountVerifications.Include(v => v.Documents)
                .Where(v => v.UserId == user.Id && v.Status == VerificationStatus.Pending).ToListAsync();
            var one = AssertEx.Single(pending);
            Assert.That(one.DeclaredBloodType, Is.EqualTo(BloodType.ANegative));
            Assert.That(one.Documents.Count, Is.EqualTo(2));
            var profile = await db.DonorProfiles.Include(p => p.User).SingleAsync(p => p.UserId == user.Id);
            Assert.That(profile.BloodType, Is.EqualTo(BloodType.OPositive)); // waits for approval
            Assert.That(profile.User.AddressLine, Is.EqualTo("2 Changed Street"));
        });
    }

    [Test]
    public async Task BloodTypeChange_SaveFailure_LeavesNothingBehind()
    {
        var user = await factory.CreateUserAsync(BloodType.OPositive);
        var before = await UploadedFileCount();

        factory.FailVerificationInserts = true;
        try
        {
            var response = await ChangeBloodTypeAsync(user);
            Assert.That(response.StatusCode, Is.Not.EqualTo(HttpStatusCode.Redirect));
        }
        finally { factory.FailVerificationInserts = false; }

        await factory.WithDbAsync(async db =>
        {
            Assert.That(await db.AccountVerifications.CountAsync(v => v.UserId == user.Id), Is.EqualTo(1));
            Assert.That(await db.AccountVerifications.CountAsync(v => v.UserId == user.Id && v.Status == VerificationStatus.Pending), Is.EqualTo(0));
            var profile = await db.DonorProfiles.Include(p => p.User).SingleAsync(p => p.UserId == user.Id);
            Assert.That(profile.User.AddressLine, Is.EqualTo("Fake St"));
            Assert.That(profile.BloodType, Is.EqualTo(BloodType.OPositive));
        });
        Assert.That(await UploadedFileCount(), Is.EqualTo(before));
    }
}
