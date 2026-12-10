using System.Net;
using System.Text.RegularExpressions;
using Dugtong.Constants;
using Dugtong.Data;
using Dugtong.Models;
using Dugtong.Models.Enums;
using Dugtong.Services;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Time.Testing;

namespace Dugtong.Tests.Infrastructure;

public sealed record TestUser(string Id, string Email, string Password, string FullName, string Phone, int DonorProfileId);

/// <summary>
/// Boots the real app (real Identity, real antiforgery, real Razor) against SQLite in-memory in the
/// "Testing" environment, with a fixed clock and a temporary upload folder.
/// </summary>
public sealed class DugtongWebFactory : WebApplicationFactory<Program>
{
    public const string Password = "Test-Passw0rd!";

    private readonly SqliteConnection _connection = TestDbFactory.OpenConnection();
    private readonly FailingSaveInterceptor _interceptor = new();
    private int _seq;

    public string UploadRoot { get; } = Path.Combine(Path.GetTempPath(), "dugtong-tests-" + Guid.NewGuid().ToString("N"));

    public FakeTimeProvider Clock { get; } = CreateClock();

    /// <summary>When true, saving a new AccountVerification throws (simulates a DB failure mid-registration).</summary>
    public bool FailVerificationInserts { get => _interceptor.Fail; set => _interceptor.Fail = value; }

    public DateTime LocalNow => Clock.GetUtcNow().UtcDateTime;   // UTC; the name is kept for the many call sites

    private static FakeTimeProvider CreateClock()
    {
        var clock = new FakeTimeProvider();
        clock.SetLocalTimeZone(TimeZoneInfo.CreateCustomTimeZone("PHT", TimeSpan.FromHours(8), "PHT", "PHT"));
        clock.SetUtcNow(new DateTimeOffset(2026, 11, 25, 4, 0, 0, TimeSpan.Zero));
        return clock;
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        builder.ConfigureAppConfiguration(c => c.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Storage:UploadRoot"] = UploadRoot,
        }));

        builder.ConfigureTestServices(services =>
        {
            services.RemoveAll<DbContextOptions<ApplicationDbContext>>();
            foreach (var d in services.Where(d => d.ServiceType.IsGenericType && d.ServiceType.GetGenericArguments().Contains(typeof(ApplicationDbContext)) && d.ServiceType.Name.StartsWith("IDbContextOptionsConfiguration")).ToList()) services.Remove(d);
            services.AddDbContext<ApplicationDbContext>(o => o.UseSqlite(_connection).AddInterceptors(_interceptor));

            services.RemoveAll<TimeProvider>();
            services.AddSingleton<TimeProvider>(Clock);

            // Seeding runs inside Program.cs right after Build, so the schema must exist before that.
            using var db = new ApplicationDbContext(TestDbFactory.Options(_connection));
            db.Database.EnsureCreated();
        });
    }

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        if (!disposing) return;
        _connection.Dispose();
        try { if (Directory.Exists(UploadRoot)) Directory.Delete(UploadRoot, true); } catch { /* best effort */ }
    }

    // ----- seeding -----

    public async Task<T> WithDbAsync<T>(Func<ApplicationDbContext, Task<T>> work)
    {
        using var scope = Services.CreateScope();
        return await work(scope.ServiceProvider.GetRequiredService<ApplicationDbContext>());
    }

    public Task WithDbAsync(Func<ApplicationDbContext, Task> work) =>
        WithDbAsync<int>(async db => { await work(db); return 0; });

    public async Task<TestUser> CreateUserAsync(
        BloodType blood = BloodType.OPositive,
        VerificationStatus? verification = VerificationStatus.Approved,
        bool admin = false,
        bool available = true,
        MetroManilaCity city = MetroManilaCity.Makati,
        decimal? lat = null, decimal? lng = null,
        string? phone = null, string? fullName = null)
    {
        var n = Interlocked.Increment(ref _seq);
        var email = $"user{n}@gmail.com";
        phone ??= $"0917{n:D7}";
        fullName ??= $"Test Person{n}";
        using var scope = Services.CreateScope();
        var sp = scope.ServiceProvider;
        var users = sp.GetRequiredService<UserManager<ApplicationUser>>();
        var db = sp.GetRequiredService<ApplicationDbContext>();

        var user = new ApplicationUser
        {
            UserName = email, Email = email, EmailConfirmed = true, PhoneNumber = phone, FullName = fullName,
            AddressLine = "Fake St", City = city, Latitude = lat, Longitude = lng,
            LocationUpdatedAt = lat is null ? null : LocalNow, CreatedAt = LocalNow,
        };
        var created = await users.CreateAsync(user, Password);
        if (!created.Succeeded)
            throw new InvalidOperationException(string.Join("; ", created.Errors.Select(e => e.Description)));
        await users.AddToRoleAsync(user, admin ? Roles.Admin : Roles.User);

        var profile = new DonorProfile { UserId = user.Id, BloodType = blood, IsAvailable = available, CreatedAt = LocalNow, UpdatedAt = LocalNow };
        db.DonorProfiles.Add(profile);
        if (verification is { } status)
            db.AccountVerifications.Add(new AccountVerification
            {
                UserId = user.Id, Status = status, DeclaredBloodType = blood, SubmittedAt = LocalNow.AddDays(-10),
                DateVerified = status == VerificationStatus.Approved ? LocalNow.AddDays(-9) : null,
            });
        await db.SaveChangesAsync();
        return new TestUser(user.Id, email, Password, fullName, phone, profile.DonorProfileId);
    }

    public Task<int> CreateRequestAsync(
        TestUser requester, BloodType type = BloodType.APositive, string hospital = "Sample General Hospital",
        decimal lat = 14.5547m, decimal lng = 121.0244m, RequestStatus status = RequestStatus.Open,
        DateTime? deadline = null, int units = 2, Urgency urgency = Urgency.Normal) =>
        WithDbAsync(async db =>
        {
            var r = new BloodRequest
            {
                RequesterId = requester.Id, PatientInitials = "AB", BloodType = type, Hospital = hospital,
                City = MetroManilaCity.Makati, Latitude = lat, Longitude = lng, UnitsNeeded = units, Urgency = urgency,
                Deadline = deadline ?? LocalNow.AddDays(2), Status = status, CreatedAt = LocalNow,
            };
            db.BloodRequests.Add(r);
            await db.SaveChangesAsync();
            return r.BloodRequestId;
        });

    public Task<int> CreateResponseAsync(TestUser donor, int requestId, ResponseStatus status) =>
        WithDbAsync(async db =>
        {
            var r = new DonationResponse
            {
                DonorProfileId = donor.DonorProfileId, BloodRequestId = requestId, ResponseStatus = status, ResponseDate = LocalNow,
            };
            db.DonationResponses.Add(r);
            await db.SaveChangesAsync();
            return r.DonationResponseId;
        });

    /// <summary>Writes a tiny PNG under the upload root and attaches it to the user's latest verification.</summary>
    public async Task<int> AddDocumentAsync(TestUser user)
    {
        var relative = $"2026/11/{Guid.NewGuid():N}.png";
        var full = Path.Combine(UploadRoot, relative.Replace('/', Path.DirectorySeparatorChar));
        Directory.CreateDirectory(Path.GetDirectoryName(full)!);
        await File.WriteAllBytesAsync(full, TinyPng);
        return await WithDbAsync(async db =>
        {
            var v = await db.AccountVerifications.Where(a => a.UserId == user.Id).OrderByDescending(a => a.AccountVerificationId).FirstAsync();
            var d = new VerificationDocument
            {
                AccountVerificationId = v.AccountVerificationId, DocumentType = DocumentType.GovernmentId,
                StoredFileName = relative, OriginalFileName = "id.png", ContentType = "image/png",
                SizeBytes = TinyPng.Length, UploadedAt = LocalNow,
            };
            db.VerificationDocuments.Add(d);
            await db.SaveChangesAsync();
            return d.VerificationDocumentId;
        });
    }

    public static readonly byte[] TinyPng = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 0, 0, 0, 0];

    // ----- HTTP -----

    public HttpClient NewClient() => CreateClient(new WebApplicationFactoryClientOptions
    {
        AllowAutoRedirect = false, HandleCookies = true,
    });

    public async Task<HttpClient> LoginAsync(TestUser user)
    {
        var client = NewClient();
        var login = await client.GetAsync("/Identity/Account/Login");
        var token = ExtractToken(await login.Content.ReadAsStringAsync());
        var response = await client.PostAsync("/Identity/Account/Login", new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["Input.Email"] = user.Email, ["Input.Password"] = user.Password, ["Input.RememberMe"] = "false",
            ["__RequestVerificationToken"] = token,
        }));
        if (response.StatusCode != HttpStatusCode.Redirect)
            throw new InvalidOperationException($"Login failed for {user.Email}: {response.StatusCode}");
        return client;
    }

    public static string ExtractToken(string html)
    {
        var m = Regex.Match(html, "name=\"__RequestVerificationToken\"[^>]*value=\"([^\"]+)\"");
        if (!m.Success) throw new InvalidOperationException("No antiforgery token in page.");
        return m.Groups[1].Value;
    }

    /// <summary>POSTs a form with a fresh antiforgery token taken from <paramref name="tokenPage"/>.</summary>
    public static async Task<HttpResponseMessage> PostAsync(
        HttpClient client, string url, IDictionary<string, string>? fields = null, string tokenPage = "/Verification", bool withToken = true)
    {
        var form = new Dictionary<string, string>(fields ?? new Dictionary<string, string>());
        if (withToken)
            form["__RequestVerificationToken"] = ExtractToken(await client.GetStringAsync(tokenPage));
        return await client.PostAsync(url, new FormUrlEncodedContent(form));
    }

    private sealed class FailingSaveInterceptor : SaveChangesInterceptor
    {
        public volatile bool Fail;

        public override ValueTask<InterceptionResult<int>> SavingChangesAsync(
            DbContextEventData eventData, InterceptionResult<int> result, CancellationToken ct = default)
        {
            if (Fail && eventData.Context!.ChangeTracker.Entries<AccountVerification>().Any(e => e.State == EntityState.Added))
                throw new DbUpdateException("Simulated database failure.");
            return base.SavingChangesAsync(eventData, result, ct);
        }
    }
}
