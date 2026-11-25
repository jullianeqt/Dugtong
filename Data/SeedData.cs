using Dugtong.Constants;
using Dugtong.Models;
using Dugtong.Models.Enums;
using Microsoft.AspNetCore.Identity;

namespace Dugtong.Data;

/// <summary>
/// Idempotent startup seeding: the Identity roles, plus (Development only) a fake admin account.
/// </summary>
public static class SeedData
{
    /// <summary>Fake development admin. The <c>.test</c> TLD is reserved and can never belong to a real person.</summary>
    public const string DevAdminEmail = "admin@dugtong.test";

    /// <summary>Configuration key (User Secrets) holding the dev admin password.</summary>
    public const string AdminPasswordKey = "Seed:AdminPassword";

    public static async Task InitializeAsync(IServiceProvider services)
    {
        using var scope = services.CreateScope();
        var sp = scope.ServiceProvider;
        var logger = sp.GetRequiredService<ILoggerFactory>().CreateLogger(typeof(SeedData));

        await EnsureRolesAsync(sp.GetRequiredService<RoleManager<IdentityRole>>());

        if (sp.GetRequiredService<IHostEnvironment>().IsDevelopment())
        {
            await EnsureDevAdminAsync(
                sp.GetRequiredService<UserManager<ApplicationUser>>(),
                sp.GetRequiredService<IConfiguration>()[AdminPasswordKey],
                logger);
        }
    }

    public static async Task EnsureRolesAsync(RoleManager<IdentityRole> roleManager)
    {
        foreach (var role in new[] { Roles.User, Roles.Admin })
        {
            if (!await roleManager.RoleExistsAsync(role))
            {
                var result = await roleManager.CreateAsync(new IdentityRole(role));
                if (!result.Succeeded)
                    throw new InvalidOperationException($"Could not create role '{role}': {Describe(result)}");
            }
        }
    }

    /// <summary>
    /// Creates the admin-only dev account. Admins get no DonorProfile and are not added to the User role.
    /// Skips (with a warning) when no password is configured; there is deliberately no fallback password.
    /// </summary>
    public static async Task EnsureDevAdminAsync(
        UserManager<ApplicationUser> userManager, string? password, ILogger logger)
    {
        var admin = await userManager.FindByEmailAsync(DevAdminEmail);
        if (admin is null)
        {
            if (string.IsNullOrWhiteSpace(password))
            {
                logger.LogWarning(
                    "Skipping dev admin seed: configuration key '{Key}' is not set. " +
                    "Set it with: dotnet user-secrets set \"{Key}\" \"<password>\"",
                    AdminPasswordKey, AdminPasswordKey);
                return;
            }

            admin = new ApplicationUser
            {
                UserName = DevAdminEmail,
                Email = DevAdminEmail,
                EmailConfirmed = true,
                FullName = "Demo Admin",
                AddressLine = "1 Fake Street, Barangay Demo",
                City = MetroManilaCity.Manila,
                PhoneNumber = "09000000000",
                ActiveMode = AccountMode.Donor,
                CreatedAt = DateTime.UtcNow,
            };

            var created = await userManager.CreateAsync(admin, password);
            if (!created.Succeeded)
            {
                logger.LogWarning("Could not create dev admin: {Errors}", Describe(created));
                return;
            }
        }

        if (!await userManager.IsInRoleAsync(admin, Roles.Admin))
        {
            var added = await userManager.AddToRoleAsync(admin, Roles.Admin);
            if (!added.Succeeded)
                logger.LogWarning("Could not add dev admin to role: {Errors}", Describe(added));
        }
    }

    private static string Describe(IdentityResult result) =>
        string.Join("; ", result.Errors.Select(e => e.Description));
}
