using Dugtong.Constants;
using Dugtong.Helpers;
using Dugtong.Models;
using Dugtong.Models.Enums;
using Dugtong.Services;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace Dugtong.Data;

/// <summary>
/// Idempotent startup seeding: the Identity roles, the admin account (when a password is configured),
/// the starter blood bank directory (when <c>Seed:StarterBloodBanks</c> is on and the directory is empty),
/// and (Development only) the demo data.
/// </summary>
public static class SeedData
{
    /// <summary>Fake development admin. The <c>.test</c> TLD is reserved and can never belong to a real person.</summary>
    public const string DevAdminEmail = "admin@dugtong.test";

    /// <summary>
    /// Configuration key holding the admin password: User Secrets in Development, the
    /// <c>Seed__AdminPassword</c> environment variable on Render. Used only when the account is first created.
    /// </summary>
    public const string AdminPasswordKey = "Seed:AdminPassword";

    /// <summary>
    /// Configuration key (<c>Seed__StarterBloodBanks=true</c> on Render): when the blood bank directory is
    /// empty, fill it with the curated Metro Manila listings. Admins edit them like any other listing.
    /// </summary>
    public const string StarterBloodBanksKey = "Seed:StarterBloodBanks";

    /// <summary>Configuration key (User Secrets) holding the shared password of every demo account.</summary>
    public const string DemoPasswordKey = "Seed:DemoPassword";

    public static async Task InitializeAsync(IServiceProvider services)
    {
        using var scope = services.CreateScope();
        var sp = scope.ServiceProvider;
        var logger = sp.GetRequiredService<ILoggerFactory>().CreateLogger(typeof(SeedData));

        await EnsureRolesAsync(sp.GetRequiredService<RoleManager<IdentityRole>>());

        var env = sp.GetRequiredService<IHostEnvironment>();
        var config = sp.GetRequiredService<IConfiguration>();

        // The admin account is seeded in every real environment, so a fresh deployment has someone who can
        // verify accounts. Outside Development it is created only when a password is configured; the
        // automated tests ("Testing") create their own users.
        if (env.IsDevelopment() || (!env.IsEnvironment("Testing") && !string.IsNullOrWhiteSpace(config[AdminPasswordKey])))
        {
            await EnsureDevAdminAsync(
                sp.GetRequiredService<UserManager<ApplicationUser>>(),
                config[AdminPasswordKey],
                logger);
        }
        else if (!env.IsEnvironment("Testing") && !await HasAdminAsync(sp.GetRequiredService<UserManager<ApplicationUser>>()))
        {
            logger.LogWarning("No admin account exists. Set {Key} (environment variable Seed__AdminPassword) to create {Email}.",
                AdminPasswordKey, DevAdminEmail);
        }

        if (!env.IsEnvironment("Testing") && config.GetValue<bool>(StarterBloodBanksKey))
        {
            var added = await DemoBloodBankPins.EnsureStarterDirectoryAsync(
                sp.GetRequiredService<ApplicationDbContext>(), (sp.GetService<TimeProvider>() ?? TimeProvider.System).GetUtcNow().UtcDateTime);
            if (added > 0)
                logger.LogInformation("Added {Count} starter blood bank listings to the empty directory.", added);
        }

        if (env.IsDevelopment())
            await EnsureDemoDataAsync(sp, config[DemoPasswordKey], logger);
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
    /// Seeds fake demo users, verifications, placeholder documents, requests, responses and history,
    /// plus fictional blood drives and published stories (keyed by Title).
    /// Idempotent: every row is looked up by a natural key before it is created. Development only.
    /// </summary>
    public static async Task EnsureDemoDataAsync(IServiceProvider sp, string? password, ILogger logger)
    {
        var db = sp.GetRequiredService<ApplicationDbContext>();
        var time = sp.GetRequiredService<TimeProvider>();
        var utcNow = time.GetUtcNow().UtcDateTime;

        // Reconcile the supplied local-development directory before adding any fictional demo content.
        await DemoBloodBankPins.ReconcileAsync(db);

        if (string.IsNullOrWhiteSpace(password))
        {
            logger.LogWarning(
                "Skipping demo data seed: configuration key '{Key}' is not set. " +
                "Set it with: dotnet user-secrets set \"{Key}\" \"<password>\"",
                DemoPasswordKey, DemoPasswordKey);
            return;
        }

        var userManager = sp.GetRequiredService<UserManager<ApplicationUser>>();
        var files = sp.GetRequiredService<IFileStorageService>();
        var env = sp.GetRequiredService<IHostEnvironment>();
        var storage = sp.GetRequiredService<IOptions<StorageOptions>>().Value;

        var now = utcNow;                                   // deadlines and request times are UTC like every timestamp
        var admin = await userManager.FindByEmailAsync(DevAdminEmail);

        // Blood drives and stories (keyed by Title). Fictional venues and roles; no real people or phone numbers.
        DateTime ManilaAt(int days, int hour) =>
            Dugtong.Helpers.ManilaTime.ToUtc(Dugtong.Helpers.ManilaTime.ToManila(utcNow).Date.AddDays(days).AddHours(hour));

        var driveSpecs = new[]
        {
            new BloodDrive
            {
                Title = "Community blood drive in Quezon City", Organizer = "Demo barangay health office",
                Venue = "Barangay hall, Brgy. Maligaya", City = "Quezon City", Latitude = 14.67600m, Longitude = 121.04370m,
                StartsAt = ManilaAt(3, 8), EndsAt = ManilaAt(3, 15),
                Details = "Demo listing. Bring a valid ID, eat a light meal and drink water before you donate.",
            },
            new BloodDrive
            {
                Title = "Weekend blood drive in Manila", Organizer = "Demo youth volunteers",
                Venue = "Community gym, Brgy. Bagong Pag-asa", City = "Manila", Latitude = 14.59950m, Longitude = 120.98420m,
                StartsAt = ManilaAt(9, 9), EndsAt = ManilaAt(9, 16),
                Details = "Demo listing. Walk-in donors are welcome; screening takes about 20 minutes.",
            },
            new BloodDrive
            {
                Title = "Bloodletting day in Pasig City", Organizer = null,
                Venue = "Multi-purpose hall, Brgy. Masagana", City = "Pasig City", Latitude = 14.57640m, Longitude = 121.08510m,
                StartsAt = ManilaAt(16, 8), EndsAt = ManilaAt(16, 14),
                Details = "Demo listing. Donors are usually 18 to 65 years old and weigh at least 50 kg.",
            },
            new BloodDrive
            {
                Title = "Blood drive in Makati City", Organizer = "Demo parish youth group",
                Venue = "Covered court, Brgy. Bayanihan", City = "Makati City", Latitude = 14.55470m, Longitude = 121.02440m,
                StartsAt = ManilaAt(24, 8), EndsAt = ManilaAt(24, 15),
                Details = null,
            },
        };

        var legacyDriveTitleMap = new Dictionary<string, string>
        {
            ["Weekend blood drive in Cebu City"] = "Weekend blood drive in Manila",
            ["Bloodletting day in Davao City"] = "Bloodletting day in Pasig City",
            ["Blood drive in Iloilo City"] = "Blood drive in Makati City",
        };
        var driveTitles = driveSpecs.Select(d => d.Title).Concat(legacyDriveTitleMap.Keys).ToList();
        var existingDrives = await db.BloodDrives.Where(d => driveTitles.Contains(d.Title)).ToListAsync();
        foreach (var drive in driveSpecs)
        {
            var existing = existingDrives.FirstOrDefault(d => d.Title == drive.Title)
                ?? existingDrives.FirstOrDefault(d => legacyDriveTitleMap.TryGetValue(d.Title, out var newTitle)
                    && newTitle == drive.Title);
            if (existing is null)
            {
                drive.CreatedAt = utcNow;
                drive.UpdatedAt = utcNow;
                db.BloodDrives.Add(drive);
                continue;
            }

            existing.Title = drive.Title;
            existing.Organizer = drive.Organizer;
            existing.Venue = drive.Venue;
            existing.City = drive.City;
            existing.Latitude = drive.Latitude;
            existing.Longitude = drive.Longitude;
            existing.StartsAt = drive.StartsAt;
            existing.EndsAt = drive.EndsAt;
            existing.Details = drive.Details;
            existing.UpdatedAt = utcNow;
        }

        var storySpecs = new[]
        {
            new Story
            {
                Title = "A first-time donor in Pasig",
                Body = "I had put off donating for years because I was nervous about needles. When a neighbour needed blood, " +
                       "I finally signed up. The screening was quick, the staff explained every step, and the donation itself " +
                       "took less than fifteen minutes. I am already counting the weeks until I can give again.\n\n" +
                       "This is a fictional demo story.",
                PhotoKey = Dugtong.Helpers.Photos.Bayanihan.Key,
                PublishedAt = utcNow.AddDays(-2),
            },
            new Story
            {
                Title = "A volunteer nurse at a weekend drive",
                Body = "Most donors arrive a little anxious and leave proud. My job is to make the part in between calm: check " +
                       "the arm, talk them through it, and make sure they rest and eat before heading home. Every bag we fill " +
                       "goes to someone's parent, child or friend.\n\n" +
                       "This is a fictional demo story.",
                PhotoKey = Dugtong.Helpers.Photos.Hospital.Key,
                PublishedAt = utcNow.AddDays(-5),
            },
            new Story
            {
                Title = "A regular donor in Makati",
                Body = "I donate every three months, as soon as I am eligible again. It fits into a lunch break, and knowing " +
                       "that my blood type is often in short supply keeps me coming back. Ask your doctor whether you can " +
                       "donate, then find a drive near you.\n\n" +
                       "This is a fictional demo story.",
                PhotoKey = null,
                PublishedAt = utcNow.AddDays(-9),
            },
        };

        var storyTitles = storySpecs.Select(s => s.Title).ToList();
        var existingStories = await db.Stories.Where(s => storyTitles.Contains(s.Title)).Select(s => s.Title).ToListAsync();
        foreach (var story in storySpecs.Where(s => !existingStories.Contains(s.Title)))
        {
            story.IsPublished = true;
            story.CreatedAt = story.PublishedAt!.Value;
            story.UpdatedAt = story.PublishedAt.Value;
            db.Stories.Add(story);
        }
        await db.SaveChangesAsync();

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

        // Requests are seeded against the same admin-managed blood bank directory used by the request form.
        await DemoBloodBankPins.EnsureListingsAsync(db,
        [
            "Philippine Red Cross Manila Chapter Building", "Philippine Blood Center", "Makati Medical Center",
            "The Medical City", "St. Luke’s Medical Center Quezon City", "Philippine Blood Center (San Lazaro Compound)",
        ], utcNow);
        var seedBanks = await db.BloodBanks.AsNoTracking().ToDictionaryAsync(b => b.Name);
        MetroManilaCity BankCity(BloodBank bank) => Enum.GetValues<MetroManilaCity>()
            .Single(city => city.GetDisplayName() == bank.City);
        BloodRequest Req(string by, string initials, BloodType blood, string bankName,
            int units, Urgency urgency, DateTime deadline, RequestStatus status, DateTime created)
        {
            var bank = seedBanks[bankName];
            var city = BankCity(bank);
            var approximate = bank.Latitude is null || bank.Longitude is null;
            var (centerLat, centerLng) = MetroManilaCities.Centroids[city];
            return new BloodRequest
            {
                RequesterId = users[by].Id,
                PatientInitials = initials,
                BloodType = blood,
                BloodBankId = bank.BloodBankId,
                Hospital = bank.Name,
                City = city,
                Latitude = bank.Latitude ?? (decimal)centerLat,
                Longitude = bank.Longitude ?? (decimal)centerLng,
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
            Req("opos", "A.B.", BloodType.APositive, "Philippine Red Cross Manila Chapter Building", 3, Urgency.Critical, now.AddDays(2), RequestStatus.Open, now.AddHours(-6)),
            Req("apos", "C.D.", BloodType.OPositive, "Philippine Blood Center", 2, Urgency.High, now.AddDays(5), RequestStatus.Open, now.AddDays(-1)),
            Req("abpos", "E.F.", BloodType.ONegative, "Makati Medical Center", 2, Urgency.Normal, now.AddDays(7), RequestStatus.Matched, now.AddDays(-2)),
            Req("bpos", "G.H.", BloodType.BPositive, "The Medical City", 1, Urgency.Normal, now.AddDays(-120), RequestStatus.Fulfilled, now.AddDays(-125)),
            Req("abpos", "I.J.", BloodType.ABPositive, "Makati Medical Center", 1, Urgency.High, now.AddDays(-20), RequestStatus.Fulfilled, now.AddDays(-40)),
            Req("aneg", "K.L.", BloodType.APositive, "St. Luke’s Medical Center Quezon City", 2, Urgency.Critical, now.AddDays(-2), RequestStatus.Expired, now.AddDays(-9)),
            Req("aneg", "M.N.", BloodType.ANegative, "Philippine Blood Center (San Lazaro Compound)", 1, Urgency.Normal, now.AddDays(3), RequestStatus.Open, now.AddHours(-12)),
        };

        var legacyBankNames = new Dictionary<string, string>
        {
            ["Demo General Hospital"] = "Philippine Red Cross Manila Chapter Building",
            ["Demo Medical Center"] = "Philippine Blood Center",
            ["Demo City Hospital"] = "Makati Medical Center",
            ["Demo Community Hospital"] = "The Medical City",
            ["Demo Heart Institute"] = "Makati Medical Center",
            ["Demo Children's Hospital"] = "St. Luke’s Medical Center Quezon City",
            ["Demo District Hospital"] = "Philippine Blood Center (San Lazaro Compound)",
        };
        var requests = new List<BloodRequest>();
        foreach (var spec in requestSpecs)
        {
            var candidates = await db.BloodRequests.Where(r =>
                r.RequesterId == spec.RequesterId && r.PatientInitials == spec.PatientInitials).ToListAsync();
            var existing = candidates.FirstOrDefault(r => r.Hospital == spec.Hospital ||
                (legacyBankNames.TryGetValue(r.Hospital, out var replacement) && replacement == spec.Hospital));
            if (existing is null)
            {
                db.BloodRequests.Add(spec);
                await db.SaveChangesAsync();
                existing = spec;
            }
            else
            {
                existing.BloodBankId = spec.BloodBankId;
                existing.Hospital = spec.Hospital;
                existing.City = spec.City;
                existing.Latitude = spec.Latitude;
                existing.Longitude = spec.Longitude;
                existing.IsLocationApproximate = spec.IsLocationApproximate;
                await db.SaveChangesAsync();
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

    private static async Task<bool> HasAdminAsync(UserManager<ApplicationUser> users) =>
        (await users.GetUsersInRoleAsync(Roles.Admin)).Count > 0;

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
    /// Creates the admin-only account (<see cref="DevAdminEmail"/>). Admins get no DonorProfile and are not added
    /// to the User role. Skips (with a warning) when no password is configured; there is deliberately no fallback
    /// password. An existing account's password is never changed, so rotating the setting has no effect.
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
            logger.LogInformation("Created the admin account {Email}.", DevAdminEmail);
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
