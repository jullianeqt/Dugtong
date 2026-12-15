using Dugtong.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace Dugtong.Tests.Integration;

/// <summary>Sign-in and antiforgery keys are kept in the database, so they survive restarts on a temporary disk.</summary>
public sealed class DataProtectionHttpTests
{
    private static DugtongWebFactory factory = null!;

    [OneTimeSetUp]
    public static void StartFactory() => factory = new DugtongWebFactory();

    [OneTimeTearDown]
    public static void StopFactory() => factory.Dispose();

    [Test]
    public async Task FirstProtectedPage_StoresDataProtectionKeyInDatabase()
    {
        var client = factory.CreateClient();

        // The login form carries an antiforgery token, which needs a Data Protection key.
        var response = await client.GetAsync("/Identity/Account/Login");
        response.EnsureSuccessStatusCode();

        var keys = await factory.WithDbAsync(db => db.DataProtectionKeys.AsNoTracking().ToListAsync());
        Assert.That(keys, Is.Not.Empty);
        Assert.That(keys, Has.All.Matches<Microsoft.AspNetCore.DataProtection.EntityFrameworkCore.DataProtectionKey>(
            k => !string.IsNullOrEmpty(k.Xml) && k.Xml.Contains("<key ")));
    }
}
