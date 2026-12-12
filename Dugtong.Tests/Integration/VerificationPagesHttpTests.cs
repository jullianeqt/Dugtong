using Dugtong.Models.Enums;
using Dugtong.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace Dugtong.Tests.Integration;

/// <summary>The verification status page shows a clear state for Pending, Approved and Rejected.</summary>
public sealed class VerificationPagesHttpTests(DugtongWebFactory factory) : IClassFixture<DugtongWebFactory>
{
    private Task SetRemarksAsync(TestUser user, string remarks) =>
        factory.WithDbAsync(async db =>
        {
            var v = await db.AccountVerifications.SingleAsync(x => x.UserId == user.Id);
            v.Remarks = remarks;
            await db.SaveChangesAsync();
        });

    [Fact]
    public async Task Pending_ShowsTheTrackerAndDocuments()
    {
        var user = await factory.CreateUserAsync(verification: VerificationStatus.Pending);
        await factory.AddDocumentAsync(user);
        var client = await factory.LoginAsync(user);

        var html = await client.GetStringAsync("/Verification");

        Assert.Contains("id=\"verification-status\">Pending<", html);
        Assert.Contains("We are checking your documents", html);
        Assert.Contains("Verification progress", html);
        Assert.Contains("id.png", html);
        Assert.Contains("/Verification/Document/", html);
        Assert.DoesNotContain("Resubmit documents", html);
    }

    [Fact]
    public async Task Approved_LinksToTheDashboard()
    {
        var client = await factory.LoginAsync(await factory.CreateUserAsync());

        var html = await client.GetStringAsync("/Verification");

        Assert.Contains("id=\"verification-status\">Approved<", html);
        Assert.Contains("You are verified!", html);
        Assert.Contains("Start using DUG+ONG", html);
    }

    [Fact]
    public async Task Rejected_ShowsRemarksOnStatusAndResubmitPages()
    {
        var user = await factory.CreateUserAsync(verification: VerificationStatus.Rejected);
        await SetRemarksAsync(user, "The ID photo is too blurry to read.");
        var client = await factory.LoginAsync(user);

        var status = await client.GetStringAsync("/Verification");
        Assert.Contains("id=\"verification-status\">Rejected<", status);
        Assert.Contains("id=\"verification-remarks\"", status);
        Assert.Contains("The ID photo is too blurry to read.", status);
        Assert.Contains("Resubmit documents", status);

        var form = await client.GetStringAsync("/Verification/Resubmit");
        Assert.Contains("The ID photo is too blurry to read.", form);
        foreach (var name in new[] { "DeclaredBloodType", "GovernmentId", "ProofType", "BloodTypeProof" })
            Assert.Contains($"name=\"{name}\"", form);
        Assert.Matches("value=\"OPositive\"[^>]*checked", form);   // pre-filled with the declared type
    }
}
