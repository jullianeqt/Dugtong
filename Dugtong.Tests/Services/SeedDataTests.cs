using Dugtong.Constants;
using Dugtong.Data;
using Dugtong.Models;
using Dugtong.Models.Enums;
using Dugtong.Tests.Infrastructure;
using Microsoft.AspNetCore.Identity;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;

namespace Dugtong.Tests.Services;

/// <summary>Which environments seed the admin account, and from which setting.</summary>
public sealed class SeedDataTests : IDisposable
{
    private const string Password = "Seed-Passw0rd!";
    private readonly SqliteConnection _connection = TestDbFactory.OpenConnection();

    public void Dispose() => _connection.Dispose();

    private ServiceProvider Build(string environment, string? adminPassword, bool starterBloodBanks = false)
    {
        TestDbFactory.CreateContext(_connection).Dispose();

        var settings = new Dictionary<string, string?>();
        if (adminPassword is not null)
            settings[SeedData.AdminPasswordKey] = adminPassword;
        if (starterBloodBanks)
            settings[SeedData.StarterBloodBanksKey] = "true";

        var services = new ServiceCollection();
        services.AddLogging();
        services.AddSingleton<IConfiguration>(new ConfigurationBuilder().AddInMemoryCollection(settings).Build());
        services.AddSingleton<IHostEnvironment>(new FakeEnvironment(environment));
        services.AddDbContext<ApplicationDbContext>(o => o.UseSqlite(_connection));
        services.AddIdentityCore<ApplicationUser>()
            .AddRoles<IdentityRole>()
            .AddEntityFrameworkStores<ApplicationDbContext>();
        return services.BuildServiceProvider();
    }

    private async Task<ApplicationUser?> AdminAsync(ServiceProvider sp)
    {
        using var scope = sp.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>()
            .FindByEmailAsync(SeedData.DevAdminEmail);
    }

    [Test]
    public async Task Production_WithPassword_CreatesAdminInAdminRole_AndPasswordWorks()
    {
        await using var sp = Build(Environments.Production, Password);

        await SeedData.InitializeAsync(sp);

        using var scope = sp.CreateScope();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        var admin = await users.FindByEmailAsync(SeedData.DevAdminEmail);
        Assert.That(admin, Is.Not.Null);
        Assert.That(await users.IsInRoleAsync(admin, Roles.Admin), Is.True);
        Assert.That(await users.IsInRoleAsync(admin, Roles.User), Is.False);
        Assert.That(await users.CheckPasswordAsync(admin, Password), Is.True);
    }

    private async Task<List<BloodBank>> BanksAsync(ServiceProvider sp)
    {
        using var scope = sp.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<ApplicationDbContext>().BloodBanks.AsNoTracking().ToListAsync();
    }

    [Test]
    public async Task Production_StarterBloodBanksOn_FillsEmptyDirectoryWithPinnedMetroManilaListings()
    {
        await using var sp = Build(Environments.Production, null, starterBloodBanks: true);

        await SeedData.InitializeAsync(sp);

        var banks = await BanksAsync(sp);
        var cities = Enum.GetValues<MetroManilaCity>().Select(c => c.GetDisplayName()).ToHashSet();
        Assert.That(banks, Has.Count.EqualTo(11));
        Assert.That(banks.Select(b => b.Name), Is.Unique);
        Assert.That(banks, Has.All.Matches<BloodBank>(b => b.Latitude != null && b.Longitude != null));
        Assert.That(banks, Has.All.Matches<BloodBank>(b => cities.Contains(b.City)));
    }

    [Test]
    public async Task Production_StarterBloodBanksOn_RunTwice_AddsNoDuplicates()
    {
        await using var sp = Build(Environments.Production, null, starterBloodBanks: true);

        await SeedData.InitializeAsync(sp);
        await SeedData.InitializeAsync(sp);

        Assert.That(await BanksAsync(sp), Has.Count.EqualTo(11));
    }

    [Test]
    public async Task Production_StarterBloodBanksOn_DirectoryNotEmpty_LeavesItAlone()
    {
        await using var sp = Build(Environments.Production, null, starterBloodBanks: true);
        using (var scope = sp.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            db.BloodBanks.Add(new BloodBank { Name = "Admin Listing", City = "Manila", CreatedAt = DateTime.UtcNow, UpdatedAt = DateTime.UtcNow });
            await db.SaveChangesAsync();
        }

        await SeedData.InitializeAsync(sp);

        Assert.That((await BanksAsync(sp)).Select(b => b.Name), Is.EqualTo(new[] { "Admin Listing" }));
    }

    [Test]
    public async Task Production_StarterBloodBanksOff_LeavesDirectoryEmpty()
    {
        await using var sp = Build(Environments.Production, null);

        await SeedData.InitializeAsync(sp);

        Assert.That(await BanksAsync(sp), Is.Empty);
    }

    [Test]
    public async Task Testing_StarterBloodBanksOn_LeavesDirectoryEmpty()
    {
        await using var sp = Build("Testing", null, starterBloodBanks: true);

        await SeedData.InitializeAsync(sp);

        Assert.That(await BanksAsync(sp), Is.Empty);
    }

    [Test]
    public async Task Production_WithoutPassword_CreatesNoAdmin()
    {
        await using var sp = Build(Environments.Production, null);

        await SeedData.InitializeAsync(sp);

        Assert.That(await AdminAsync(sp), Is.Null);
    }

    [Test]
    public async Task Testing_WithPassword_CreatesNoAdmin()
    {
        await using var sp = Build("Testing", Password);

        await SeedData.InitializeAsync(sp);

        Assert.That(await AdminAsync(sp), Is.Null);
    }

    [Test]
    public async Task Production_RestartWithDifferentPassword_KeepsOriginalPassword()
    {
        await using (var first = Build(Environments.Production, Password))
            await SeedData.InitializeAsync(first);

        await using var second = Build(Environments.Production, "Other-Passw0rd!");
        await SeedData.InitializeAsync(second);

        using var scope = second.CreateScope();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        var admin = await users.FindByEmailAsync(SeedData.DevAdminEmail);
        Assert.That(await users.CheckPasswordAsync(admin!, Password), Is.True);
    }

    private sealed class FakeEnvironment(string name) : IHostEnvironment
    {
        public string EnvironmentName { get; set; } = name;
        public string ApplicationName { get; set; } = "Dugtong";
        public string ContentRootPath { get; set; } = AppContext.BaseDirectory;
        public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
    }
}
