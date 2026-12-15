using Dugtong.Authorization;
using Dugtong.Constants;
using Dugtong.Data;
using Dugtong.Models;
using Dugtong.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

// Add services to the container.
var connectionString = builder.Configuration.GetConnectionString("DefaultConnection");
if (string.IsNullOrWhiteSpace(connectionString))
{
    throw new InvalidOperationException("Set ConnectionStrings:DefaultConnection (or the ConnectionStrings__DefaultConnection environment variable).");
}
builder.Services.AddDbContext<ApplicationDbContext>(options =>
    // Retry transient SQL errors, e.g. Azure SQL serverless resuming from auto-pause. Code that opens
    // its own transaction must run it through Database.CreateExecutionStrategy() (see Register).
    options.UseSqlServer(connectionString, sql => sql.EnableRetryOnFailure(
        maxRetryCount: 6, maxRetryDelay: TimeSpan.FromSeconds(30), errorNumbersToAdd: null)));
// Keep the Data Protection keys (sign-in cookies, antiforgery tokens) in the database so sign-ins survive
// restarts and redeploys on hosts with a temporary disk (Render). DataProtection:KeyPath overrides this
// with a folder, e.g. for IIS.
var dataProtection = builder.Services.AddDataProtection().SetApplicationName("Dugtong");
if (builder.Configuration["DataProtection:KeyPath"] is { Length: > 0 } keyPath)
{
    dataProtection.PersistKeysToFileSystem(new DirectoryInfo(keyPath));
}
else
{
    dataProtection.PersistKeysToDbContext<ApplicationDbContext>();
}
builder.Services.AddDatabaseDeveloperPageExceptionFilter();
builder.Services.Configure<StorageOptions>(builder.Configuration.GetSection("Storage"));
builder.Services.Configure<MapsOptions>(builder.Configuration.GetSection(MapsOptions.SectionName));
builder.Services.Configure<Microsoft.AspNetCore.Http.Features.FormOptions>(o => o.MultipartBodyLengthLimit = 11 * 1024 * 1024);
builder.Services.AddSingleton<IFileStorageService, FileStorageService>();

builder.Services.AddDefaultIdentity<ApplicationUser>(options =>
    {
        options.SignIn.RequireConfirmedAccount = false;
        options.User.RequireUniqueEmail = true;
        options.Lockout.MaxFailedAccessAttempts = 5;
    })
    .AddRoles<IdentityRole>()
    .AddEntityFrameworkStores<ApplicationDbContext>();
// Re-check the security stamp every minute so an admin lock ends existing sessions quickly.
builder.Services.Configure<SecurityStampValidatorOptions>(o => o.ValidationInterval = TimeSpan.FromMinutes(1));
builder.Services.AddControllersWithViews(o => o.Filters.Add(new AutoValidateAntiforgeryTokenAttribute()));
builder.Services.AddAuthorizationBuilder()
    .SetFallbackPolicy(new AuthorizationPolicyBuilder().RequireAuthenticatedUser().Build())
    .AddPolicy(Policies.VerifiedAccount, p => p.RequireRole(Roles.User)
        .AddRequirements(new VerifiedAccountRequirement()));
builder.Services.AddScoped<IAuthorizationHandler, VerifiedAccountHandler>();
builder.Services.AddSingleton<IAuthorizationMiddlewareResultHandler, VerifiedAccountResultHandler>();
builder.Services.AddSingleton<IBloodCompatibilityService, BloodCompatibilityService>();

builder.Services.AddSingleton<IDistanceService, DistanceService>();
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddScoped<IAccountModeService, AccountModeService>();
builder.Services.AddScoped<IAccountVerificationService, AccountVerificationService>();
builder.Services.AddScoped<IAdminVerificationQueryService, AdminVerificationQueryService>();
builder.Services.AddScoped<IDonationCooldownService, DonationCooldownService>();
builder.Services.AddScoped<IDonorMatchingService, DonorMatchingService>();
builder.Services.AddScoped<IDonorProfileService, DonorProfileService>();
builder.Services.AddScoped<IDonorRequestsService, DonorRequestsService>();
builder.Services.AddScoped<IBloodRequestService, BloodRequestService>();
builder.Services.AddScoped<IRequestDetailsService, RequestDetailsService>();
builder.Services.AddScoped<IDonationResponseService, DonationResponseService>();
builder.Services.AddScoped<IDonationHistoryService, DonationHistoryService>();
builder.Services.AddScoped<IDashboardService, DashboardService>();
builder.Services.AddScoped<IAdminDashboardService, AdminDashboardService>();
builder.Services.AddScoped<IAlertService, AlertService>();
builder.Services.AddScoped<IAdminDonationsService, AdminDonationsService>();
builder.Services.AddScoped<IPublicStatsService, PublicStatsService>();
builder.Services.AddScoped<IBloodBankService, BloodBankService>();
builder.Services.AddScoped<IBloodDriveService, BloodDriveService>();
builder.Services.AddScoped<IStoryService, StoryService>();

var app = builder.Build();

// Apply migrations on real deployments only. Development uses `dotnet ef database update`, and the
// "Testing" environment builds its SQLite schema with EnsureCreated (the migrations are SQL Server-only).
if (!app.Environment.IsDevelopment() && !app.Environment.IsEnvironment("Testing"))
{
    await using var migrationScope = app.Services.CreateAsyncScope();
    var db = migrationScope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
    await db.Database.MigrateAsync();
}

await SeedData.InitializeAsync(app.Services);

// Configure the HTTP request pipeline.
if (app.Environment.IsDevelopment())
{
    app.UseMigrationsEndPoint();
}
else
{
    app.UseExceptionHandler("/Home/Error");
    // The default HSTS value is 30 days. You may want to change this for production scenarios, see https://aka.ms/aspnetcore-hsts.
    app.UseHsts();
}

var forwardedHeaders = new ForwardedHeadersOptions
{
    ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto
};
forwardedHeaders.KnownIPNetworks.Clear();
forwardedHeaders.KnownProxies.Clear();
app.UseForwardedHeaders(forwardedHeaders);
app.UseHttpsRedirection();
app.UseRouting();

app.UseAuthorization();

app.MapStaticAssets().AllowAnonymous();

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}")
    .WithStaticAssets();

app.MapRazorPages()
   .WithStaticAssets();

app.Run();
public partial class Program { }
