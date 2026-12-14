using Dugtong.Models.Enums;
using Dugtong.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace Dugtong.Tests.Integration;

/// <summary>The verification status page shows a clear state for Pending, Approved and Rejected.</summary>
public sealed class VerificationPagesHttpTests
{
    private static DugtongWebFactory factory = null!;

    [OneTimeSetUp]
    public static void StartFactory() => factory = new DugtongWebFactory();

    [OneTimeTearDown]
    public static void StopFactory() => factory.Dispose();

    private Task SetRemarksAsync(TestUser user, string remarks) =>
        factory.WithDbAsync(async db =>
        {
            var v = await db.AccountVerifications.SingleAsync(x => x.UserId == user.Id);
            v.Remarks = remarks;
            await db.SaveChangesAsync();
        });

    [Test]
    public async Task Pending_ShowsTheTrackerAndDocuments()
    {
        var user = await factory.CreateUserAsync(verification: VerificationStatus.Pending);
        await factory.AddDocumentAsync(user);
        var client = await factory.LoginAsync(user);

        var html = await client.GetStringAsync("/Verification");

        Assert.That(html, Does.Contain("id=\"verification-status\">Pending<"));
        Assert.That(html, Does.Contain("We are checking your documents"));
        Assert.That(html, Does.Contain("Verification progress"));
        Assert.That(html, Does.Contain("id.png"));
        Assert.That(html, Does.Contain("/Verification/Document/"));
        Assert.That(html, Does.Not.Contain("Resubmit documents"));
    }

    [Test]
    public async Task Approved_LinksToTheDashboard()
    {
        var client = await factory.LoginAsync(await factory.CreateUserAsync());

        var html = await client.GetStringAsync("/Verification");

        Assert.That(html, Does.Contain("id=\"verification-status\">Approved<"));
        Assert.That(html, Does.Contain("You are verified!"));
        Assert.That(html, Does.Contain("Start using DUG+ONG"));
    }

    [Test]
    public async Task Rejected_ShowsRemarksOnStatusAndResubmitPages()
    {
        var user = await factory.CreateUserAsync(verification: VerificationStatus.Rejected);
        await SetRemarksAsync(user, "The ID photo is too blurry to read.");
        var client = await factory.LoginAsync(user);

        var status = await client.GetStringAsync("/Verification");
        Assert.That(status, Does.Contain("id=\"verification-status\">Rejected<"));
        Assert.That(status, Does.Contain("id=\"verification-remarks\""));
        Assert.That(status, Does.Contain("The ID photo is too blurry to read."));
        Assert.That(status, Does.Contain("Resubmit documents"));

        var form = await client.GetStringAsync("/Verification/Resubmit");
        Assert.That(form, Does.Contain("The ID photo is too blurry to read."));
        foreach (var name in new[] { "DeclaredBloodType", "GovernmentId", "ProofType", "BloodTypeProof" })
            Assert.That(form, Does.Contain($"name=\"{name}\""));
        Assert.That(form, Does.Match("value=\"OPositive\"[^>]*checked"));   // pre-filled with the declared type
    }
}
