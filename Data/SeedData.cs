using Dugtong.Constants;
using Dugtong.Models;
using Dugtong.Models.Enums;
using Dugtong.Services;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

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

    /// <summary>Configuration key (User Secrets) holding the shared password of every demo account.</summary>
    public const string DemoPasswordKey = "Seed:DemoPassword";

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

            await EnsureDemoDataAsync(sp, sp.GetRequiredService<IConfiguration>()[DemoPasswordKey], logger);
        }
    }

    private sealed record DemoUser(
        string Slug, string Name, BloodType Blood, MetroManilaCity City, bool SharesLocation,
        bool Available = true, VerificationStatus Status = VerificationStatus.Approved,
        AccountMode Mode = AccountMode.Donor);

    private static readonly DemoUser[] DemoUsers =
    [
        new("oneg", "Demo Donor ONeg", BloodType.ONegative, MetroManilaCity.Manila, true),
        new("opos", "Demo Donor OPos", BloodType.OPositive, MetroManilaCity.QuezonCity, false),
        new("aneg", "Demo Donor ANeg", BloodType.ANegative, MetroManilaCity.Pasig, true, Mode: AccountMode.Requester),
        // Both-modes demo: donated one month ago (donor cooldown) and owns an open request.
        new("apos", "Demo Donor APos", BloodType.APositive, MetroManilaCity.Makati, true, Mode: AccountMode.Requester),
        new("bneg", "Demo Donor BNeg", BloodType.BNegative, MetroManilaCity.Taguig, true),
        new("bpos", "Demo Donor BPos", BloodType.BPositive, MetroManilaCity.Caloocan, false, Mode: AccountMode.Requester),
        new("abneg", "Demo Donor ABNeg", BloodType.ABNegative, MetroManilaCity.QuezonCity, true),
        new("abpos", "Demo Donor ABPos", BloodType.ABPositive, MetroManilaCity.Pasig, false, Available: false, Mode: AccountMode.Requester),
        new("pending", "Demo Pending User", BloodType.OPositive, MetroManilaCity.Manila, false, Status: VerificationStatus.Pending),
        new("rejected", "Demo Rejected User", BloodType.BPositive, MetroManilaCity.Makati, false, Status: VerificationStatus.Rejected),
    ];

    private static string DemoEmail(string slug) => $"donor.{slug}@dugtong.test";

    /// <summary>
    /// Seeds fake demo users, verifications, placeholder documents, requests, responses and history.
    /// Idempotent: every row is looked up by a natural key before it is created. Development only.
    /// </summary>
    public static async Task EnsureDemoDataAsync(IServiceProvider sp, string? password, ILogger logger)
    {
        if (string.IsNullOrWhiteSpace(password))
        {
            logger.LogWarning(
                "Skipping demo data seed: configuration key '{Key}' is not set. " +
                "Set it with: dotnet user-secrets set \"{Key}\" \"<password>\"",
                DemoPasswordKey, DemoPasswordKey);
            return;
        }

        var db = sp.GetRequiredService<ApplicationDbContext>();
        var userManager = sp.GetRequiredService<UserManager<ApplicationUser>>();
        var files = sp.GetRequiredService<IFileStorageService>();
        var time = sp.GetRequiredService<TimeProvider>();
        var env = sp.GetRequiredService<IHostEnvironment>();
        var storage = sp.GetRequiredService<IOptions<StorageOptions>>().Value;

        var utcNow = time.GetUtcNow().UtcDateTime;
        var now = utcNow;                                   // deadlines and request times are UTC like every timestamp
        var admin = await userManager.FindByEmailAsync(DevAdminEmail);

        var samplePng = SeedSampleDocument.CreatePng();
        var seedDir = Path.Combine(Path.GetFullPath(Path.Combine(env.ContentRootPath, storage.UploadRoot)), "seed");
        Directory.CreateDirectory(seedDir);

        // Users, profiles, verifications and documents.
        var profiles = new Dictionary<string, DonorProfile>();
        var users = new Dictionary<string, ApplicationUser>();
        for (var i = 0; i < DemoUsers.Length; i++)
        {
            var d = DemoUsers[i];
            var email = DemoEmail(d.Slug);
            var user = await userManager.FindByEmailAsync(email);
            if (user is null)
            {
                var (lat, lng) = MetroManilaCities.Centroids[d.City];
                user = new ApplicationUser
                {
                    UserName = email,
                    Email = email,
                    EmailConfirmed = true,
                    FullName = d.Name,
                    AddressLine = $"{i + 1} Fake Street, Barangay Demo",
                    City = d.City,
                    PhoneNumber = $"090000000{i + 1:D2}",
                    ActiveMode = d.Mode,
                    CreatedAt = utcNow,
                };
                if (d.SharesLocation)
                {
                    user.Latitude = (decimal)Math.Round(lat + ((i % 3) - 1) * 0.006, 6);
                    user.Longitude = (decimal)Math.Round(lng + (((i + 1) % 3) - 1) * 0.006, 6);
                    user.LocationUpdatedAt = utcNow;
                }

                var created = await userManager.CreateAsync(user, password);
                if (!created.Succeeded)
                {
                    logger.LogWarning("Could not create demo user {Email}: {Errors}", email, Describe(created));
                    continue;
                }
            }

            if (!await userManager.IsInRoleAsync(user, Roles.User))
                await userManager.AddToRoleAsync(user, Roles.User);

            users[d.Slug] = user;

            var profile = await db.DonorProfiles.FirstOrDefaultAsync(p => p.UserId == user.Id);
            if (profile is null)
            {
                profile = new DonorProfile
                {
                    UserId = user.Id,
                    BloodType = d.Blood,
                    IsAvailable = d.Available,
                    CreatedAt = utcNow,
                    UpdatedAt = utcNow,
                };
                db.DonorProfiles.Add(profile);
                await db.SaveChangesAsync();
            }
            profiles[d.Slug] = profile;

            if (!await db.AccountVerifications.AnyAsync(v => v.UserId == user.Id))
            {
                var verification = new AccountVerification
                {
                    UserId = user.Id,
                    Status = d.Status,
                    DeclaredBloodType = d.Blood,
                    SubmittedAt = utcNow.AddDays(-14),
                };
                if (d.Status != VerificationStatus.Pending)
                {
                    verification.AdminId = admin?.Id;
                    verification.DateVerified = utcNow.AddDays(-13);
                    if (d.Status == VerificationStatus.Rejected)
                        verification.Remarks = "Demo rejection: the uploaded sample ID does not match the full name.";
                }

                var proofType = (i % 3) switch
                {
                    0 => DocumentType.BloodDonorCard,
                    1 => DocumentType.MedicalCertificate,
                    _ => DocumentType.BloodTypeCertification,
                };
                foreach (var type in new[] { DocumentType.GovernmentId, proofType })
                    verification.Documents.Add(await WriteSampleDocumentAsync(
                        files, seedDir, samplePng, d.Slug, type, utcNow));

                db.AccountVerifications.Add(verification);
                await db.SaveChangesAsync();
            }
        }

        if (users.Count < DemoUsers.Length)
        {
            logger.LogWarning("Demo data seed incomplete: some users could not be created; requests were skipped.");
            return;
        }

        // Requests (keyed by requester + patient initials + hospital).
        BloodRequest Req(string by, string initials, BloodType blood, string hospital, MetroManilaCity city,
            int units, Urgency urgency, DateTime deadline, RequestStatus status, DateTime created,
            int offset, bool approximate = false)
        {
            var (lat, lng) = MetroManilaCities.Centroids[city];
            return new BloodRequest
            {
                RequesterId = users[by].Id,
                PatientInitials = initials,
                BloodType = blood,
                Hospital = hospital,
                City = city,
                Latitude = (decimal)Math.Round(approximate ? lat : lat + offset * 0.004, 6),
                Longitude = (decimal)Math.Round(approximate ? lng : lng - offset * 0.004, 6),
                IsLocationApproximate = approximate,
                UnitsNeeded = units,
                Urgency = urgency,
                Deadline = deadline,
                Status = status,
                CreatedAt = created,
            };
        }

        var requestSpecs = new[]
        {
            Req("opos", "A.B.", BloodType.APositive, "Demo General Hospital", MetroManilaCity.Manila, 3, Urgency.Critical, now.AddDays(2), RequestStatus.Open, now.AddHours(-6), 1),
            Req("apos", "C.D.", BloodType.OPositive, "Demo Medical Center", MetroManilaCity.QuezonCity, 2, Urgency.High, now.AddDays(5), RequestStatus.Open, now.AddDays(-1), 0, approximate: true),
            Req("abpos", "E.F.", BloodType.ONegative, "Demo City Hospital", MetroManilaCity.Makati, 2, Urgency.Normal, now.AddDays(7), RequestStatus.Matched, now.AddDays(-2), -1),
            Req("bpos", "G.H.", BloodType.BPositive, "Demo Community Hospital", MetroManilaCity.Pasig, 1, Urgency.Normal, now.AddDays(-120), RequestStatus.Fulfilled, now.AddDays(-125), 0),
            Req("abpos", "I.J.", BloodType.ABPositive, "Demo Heart Institute", MetroManilaCity.Taguig, 1, Urgency.High, now.AddDays(-20), RequestStatus.Fulfilled, now.AddDays(-40), 1),
            Req("aneg", "K.L.", BloodType.APositive, "Demo Children's Hospital", MetroManilaCity.QuezonCity, 2, Urgency.Critical, now.AddDays(-2), RequestStatus.Expired, now.AddDays(-9), -1),
            Req("aneg", "M.N.", BloodType.ANegative, "Demo District Hospital", MetroManilaCity.Caloocan, 1, Urgency.Normal, now.AddDays(3), RequestStatus.Open, now.AddHours(-12), 1),
        };

        var requests = new List<BloodRequest>();
        foreach (var spec in requestSpecs)
        {
            var existing = await db.BloodRequests.FirstOrDefaultAsync(r =>
                r.RequesterId == spec.RequesterId && r.PatientInitials == spec.PatientInitials && r.Hospital == spec.Hospital);
            if (existing is null)
            {
                db.BloodRequests.Add(spec);
                await db.SaveChangesAsync();
                existing = spec;
            }
            requests.Add(existing);
        }

        // Responses (unique per donor + request) and history (only for completed donations).
        async Task RespondAsync(string donor, BloodRequest request, ResponseStatus status, DateTime when)
        {
            var donorProfile = profiles[donor];
            if (!await db.DonationResponses.AnyAsync(r =>
                    r.DonorProfileId == donorProfile.DonorProfileId && r.BloodRequestId == request.BloodRequestId))
            {
                db.DonationResponses.Add(new DonationResponse
                {
                    DonorProfileId = donorProfile.DonorProfileId,
                    BloodRequestId = request.BloodRequestId,
                    ResponseStatus = status,
                    ResponseDate = when,
                });
            }

            if (status == ResponseStatus.Completed &&
                !await db.DonationHistories.AnyAsync(h =>
                    h.DonorProfileId == donorProfile.DonorProfileId && h.BloodRequestId == request.BloodRequestId))
            {
                db.DonationHistories.Add(new DonationHistory
                {
                    DonorProfileId = donorProfile.DonorProfileId,
                    BloodRequestId = request.BloodRequestId,
                    DonationDate = Dugtong.Helpers.ManilaTime.DateOf(when),
                    DonationType = "Whole Blood",
                    Hospital = request.Hospital,
                    CreatedAt = when,
                });
            }
            await db.SaveChangesAsync();
        }

        await RespondAsync("oneg", requests[2], ResponseStatus.Accepted, now.AddDays(-1));
        await RespondAsync("bneg", requests[3], ResponseStatus.Completed, now.AddDays(-121));
        // Donated exactly one month ago: the donor is in cooldown for about two more months.
        await RespondAsync("apos", requests[4], ResponseStatus.Completed, now.AddMonths(-1));
        await RespondAsync("oneg", requests[6], ResponseStatus.Declined, now.AddHours(-3));

        logger.LogInformation("Demo data seeded: {Users} users, {Requests} requests.", users.Count, requests.Count);
    }

    private static async Task<VerificationDocument> WriteSampleDocumentAsync(
        IFileStorageService files, string seedDir, byte[] png, string slug, DocumentType type, DateTime uploadedAt)
    {
        var fileName = $"{slug}-{type.ToString().ToLowerInvariant()}.png";
        var path = Path.Combine(seedDir, fileName);
        if (!File.Exists(path))
            await File.WriteAllBytesAsync(path, png);

        // Run the bytes through the real validator so the seeded files are guaranteed upload-legal.
        await using var stream = new MemoryStream(png);
        var check = files.Validate(new FormFile(stream, 0, png.Length, "file", fileName));
        if (!check.IsValid)
            throw new InvalidOperationException($"Sample document failed validation: {check.Error}");

        return new VerificationDocument
        {
            DocumentType = type,
            StoredFileName = $"seed/{fileName}",
            OriginalFileName = fileName,
            ContentType = SeedSampleDocument.ContentType,
            SizeBytes = png.Length,
            UploadedAt = uploadedAt,
        };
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
