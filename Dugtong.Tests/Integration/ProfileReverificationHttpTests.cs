using System.Net;
using Dugtong.Models.Enums;
using Dugtong.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace Dugtong.Tests.Integration;

/// <summary>Edit-profile re-verification commits profile, Pending verification and documents together.</summary>
public sealed class ProfileReverificationHttpTests(DugtongWebFactory factory) : IClassFixture<DugtongWebFactory>
{
    private static readonly byte[] Pdf = [0x25, 0x50, 0x44, 0x46, 0x2D, 0x31, 0x2E, 0x34, 0x0A];

    private int UploadedFileCount() =>
        Directory.Exists(factory.UploadRoot) ? Directory.GetFiles(factory.UploadRoot, "*", SearchOption.AllDirectories).Length : 0;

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

    [Fact]
    public async Task BloodTypeChange_CreatesOnePendingVerificationWithTwoDocuments()
    {
        var user = await factory.CreateUserAsync(BloodType.OPositive);

        var response = await ChangeBloodTypeAsync(user);

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        await factory.WithDbAsync(async db =>
        {
            var pending = await db.AccountVerifications.Include(v => v.Documents)
                .Where(v => v.UserId == user.Id && v.Status == VerificationStatus.Pending).ToListAsync();
            var one = Assert.Single(pending);
            Assert.Equal(BloodType.ANegative, one.DeclaredBloodType);
            Assert.Equal(2, one.Documents.Count);
            var profile = await db.DonorProfiles.Include(p => p.User).SingleAsync(p => p.UserId == user.Id);
            Assert.Equal(BloodType.OPositive, profile.BloodType); // waits for approval
            Assert.Equal("2 Changed Street", profile.User.AddressLine);
        });
    }

    [Fact]
    public async Task BloodTypeChange_SaveFailure_LeavesNothingBehind()
    {
        var user = await factory.CreateUserAsync(BloodType.OPositive);
        var before = UploadedFileCount();

        factory.FailVerificationInserts = true;
        try
        {
            var response = await ChangeBloodTypeAsync(user);
            Assert.NotEqual(HttpStatusCode.Redirect, response.StatusCode);
        }
        finally { factory.FailVerificationInserts = false; }

        await factory.WithDbAsync(async db =>
        {
            Assert.Equal(1, await db.AccountVerifications.CountAsync(v => v.UserId == user.Id));
            Assert.Equal(0, await db.AccountVerifications.CountAsync(v => v.UserId == user.Id && v.Status == VerificationStatus.Pending));
            var profile = await db.DonorProfiles.Include(p => p.User).SingleAsync(p => p.UserId == user.Id);
            Assert.Equal("Fake St", profile.User.AddressLine);
            Assert.Equal(BloodType.OPositive, profile.BloodType);
        });
        Assert.Equal(before, UploadedFileCount());
    }
}
