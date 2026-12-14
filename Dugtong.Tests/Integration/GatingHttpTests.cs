using System.Net;
using Dugtong.Models;
using Dugtong.Models.Enums;
using Dugtong.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace Dugtong.Tests.Integration;

/// <summary>Verification gating over HTTP (I3, I4, I5, I6, I27) and own-request rules (I13).</summary>
public sealed class GatingHttpTests
{
    private static DugtongWebFactory factory = null!;

    [OneTimeSetUp]
    public static void StartFactory() => factory = new DugtongWebFactory();

    [OneTimeTearDown]
    public static void StopFactory() => factory.Dispose();

    private Dictionary<string, string> ValidRequestForm() => new()
    {
        ["PatientInitials"] = "J.D.", ["BloodType"] = "APositive", ["Hospital"] = "Sample Medical Center",
        ["City"] = "Makati", ["UnitsNeeded"] = "2", ["Urgency"] = "Normal",
        ["Deadline"] = factory.LocalNow.AddDays(3).ToString("yyyy-MM-ddTHH:mm"),
    };

    // I3
    [TestCase(VerificationStatus.Pending)]
    [TestCase(VerificationStatus.Rejected)]
    public async Task UnverifiedUser_CannotCreateRequest(VerificationStatus status)
    {
        var user = await factory.CreateUserAsync(verification: status);
        var client = await factory.LoginAsync(user);

        var page = await client.GetAsync("/BloodRequest/Create");
        var post = await DugtongWebFactory.PostAsync(client, "/BloodRequest/Create", ValidRequestForm());

        Assert.That(page.Headers.Location!.OriginalString, Is.EqualTo("/Verification"));
        Assert.That(post.Headers.Location!.OriginalString, Is.EqualTo("/Verification"));
        Assert.That(await factory.WithDbAsync(db => db.BloodRequests.Where(r => r.RequesterId == user.Id).ToListAsync()), Is.Empty);
    }

    [Test]
    public async Task VerifiedUser_CanCreateRequest()
    {
        var user = await factory.CreateUserAsync();
        var client = await factory.LoginAsync(user);
        // Rule 17: a request must name a blood bank from the directory.
        var bankId = await factory.WithDbAsync(async db =>
        {
            var bank = new BloodBank
            {
                Name = "Sample Medical Center", City = "Makati", Latitude = 14.55470m, Longitude = 121.02440m,
                CreatedAt = factory.LocalNow, UpdatedAt = factory.LocalNow,
            };
            db.BloodBanks.Add(bank);
            await db.SaveChangesAsync();
            return bank.BloodBankId;
        });
        var form = ValidRequestForm();
        form["BloodBankId"] = bankId.ToString();

        Assert.That((await client.GetAsync("/BloodRequest/Create")).StatusCode, Is.EqualTo(HttpStatusCode.OK));
        var post = await DugtongWebFactory.PostAsync(client, "/BloodRequest/Create", form, tokenPage: "/BloodRequest/Create");

        Assert.That(post.StatusCode, Is.EqualTo(HttpStatusCode.Redirect));
        var saved = AssertEx.Single(await factory.WithDbAsync(db => db.BloodRequests.Where(r => r.RequesterId == user.Id).ToListAsync()));
        Assert.That(saved.Status, Is.EqualTo(RequestStatus.Open));
    }

    [Test] // I4
    public async Task UnverifiedUser_CannotAccept()
    {
        var owner = await factory.CreateUserAsync(BloodType.APositive);
        var id = await factory.CreateRequestAsync(owner, BloodType.APositive);
        var unverified = await factory.CreateUserAsync(BloodType.ONegative, VerificationStatus.Pending);

        var response = await DugtongWebFactory.PostAsync(await factory.LoginAsync(unverified), $"/DonationResponse/Accept/{id}");

        Assert.That(response.Headers.Location!.OriginalString, Is.EqualTo("/Verification"));
        Assert.That(await factory.WithDbAsync(db => db.DonationResponses.Where(r => r.BloodRequestId == id).ToListAsync()), Is.Empty);
        Assert.That(await factory.WithDbAsync(db => db.BloodRequests.Where(r => r.BloodRequestId == id).Select(r => r.Status).SingleAsync()), Is.EqualTo(RequestStatus.Open));
    }

    [Test] // I5
    public async Task UnverifiedDonor_NeverAppearsInRequesterMatchList()
    {
        var owner = await factory.CreateUserAsync(BloodType.APositive);
        var id = await factory.CreateRequestAsync(owner, BloodType.APositive);
        var verified = await factory.CreateUserAsync(BloodType.ONegative, city: MetroManilaCity.Taguig);
        var pending = await factory.CreateUserAsync(BloodType.ONegative, VerificationStatus.Pending, city: MetroManilaCity.Pasay);

        var html = await (await factory.LoginAsync(owner)).GetStringAsync($"/BloodRequest/Details/{id}");

        Assert.That(html, Does.Contain("Taguig"));
        Assert.That(html, Does.Not.Contain("Pasay"));
    }

    [Test] // I5, rule 1: a request from an unverified account is not offered to donors
    public async Task RequestOfUnverifiedAccount_IsNotShownToDonors()
    {
        var pending = await factory.CreateUserAsync(BloodType.APositive, VerificationStatus.Pending);
        await factory.CreateRequestAsync(pending, BloodType.APositive, hospital: "Unverified Requester Hospital");
        var donor = await factory.CreateUserAsync(BloodType.ONegative);

        var html = await (await factory.LoginAsync(donor)).GetStringAsync("/Donor/Requests");

        Assert.That(html, Does.Not.Contain("Unverified Requester Hospital"));
    }

    [Test] // I13
    public async Task OwnRequest_CannotBeAccepted_AndIsNotInOwnDonorList()
    {
        var user = await factory.CreateUserAsync(BloodType.ONegative);
        var id = await factory.CreateRequestAsync(user, BloodType.APositive, hospital: "Own Request Hospital");
        var client = await factory.LoginAsync(user);

        var list = await client.GetStringAsync("/Donor/Requests");
        await DugtongWebFactory.PostAsync(client, $"/DonationResponse/Accept/{id}");

        Assert.That(list, Does.Not.Contain("Own Request Hospital"));
        Assert.That(await factory.WithDbAsync(db => db.DonationResponses.Where(r => r.BloodRequestId == id).ToListAsync()), Is.Empty);
    }

    [Test] // I6 over HTTP: admin approval makes the user verified; before it, gated
    public async Task AdminApproval_UnlocksGatedActions()
    {
        var user = await factory.CreateUserAsync(verification: VerificationStatus.Pending);
        var client = await factory.LoginAsync(user);
        Assert.That((await client.GetAsync("/BloodRequest/Create")).Headers.Location!.OriginalString, Is.EqualTo("/Verification"));

        var verificationId = await factory.WithDbAsync(db => db.AccountVerifications.Where(v => v.UserId == user.Id).Select(v => v.AccountVerificationId).SingleAsync());
        var admin = await factory.LoginAsync(await factory.CreateUserAsync(admin: true, verification: null));
        var approve = await DugtongWebFactory.PostAsync(admin, $"/Admin/Verifications/{verificationId}/Approve", tokenPage: "/Admin");

        Assert.That(approve.StatusCode, Is.EqualTo(HttpStatusCode.Redirect));
        Assert.That((await client.GetAsync("/BloodRequest/Create")).StatusCode, Is.EqualTo(HttpStatusCode.OK));
    }

    [Test] // I27
    public async Task ModeSwitch_DoesNotChangeWhatTheServerAllows()
    {
        var verified = await factory.CreateUserAsync();
        var unverified = await factory.CreateUserAsync(verification: VerificationStatus.Pending);
        var vClient = await factory.LoginAsync(verified);
        var uClient = await factory.LoginAsync(unverified);

        // Verified: may create requests in either mode (and open the donor list in either mode).
        for (var i = 0; i < 2; i++)
        {
            Assert.That((await vClient.GetAsync("/BloodRequest/Create")).StatusCode, Is.EqualTo(HttpStatusCode.OK));
            Assert.That((await vClient.GetAsync("/Donor/Requests")).StatusCode, Is.EqualTo(HttpStatusCode.OK));
            Assert.That((await DugtongWebFactory.PostAsync(vClient, "/AccountMode/Switch")).StatusCode, Is.EqualTo(HttpStatusCode.Redirect));
        }

        // Unverified: gated in both modes.
        for (var i = 0; i < 2; i++)
        {
            Assert.That((await uClient.GetAsync("/BloodRequest/Create")).Headers.Location!.OriginalString, Is.EqualTo("/Verification"));
            await DugtongWebFactory.PostAsync(uClient, "/AccountMode/Switch");
        }

        var modes = await factory.WithDbAsync(db => db.Users.Where(u => u.Id == verified.Id || u.Id == unverified.Id).Select(u => u.ActiveMode).ToListAsync());
        AssertEx.All(modes, m => Assert.That(m, Is.EqualTo(AccountMode.Donor))); // switched twice: back where they started
    }
}
