# DUG+ONG — System Design

| | |
|---|---|
| **Architecture** | Layered monolith, ASP.NET Core MVC, server-side rendering |
| **Runtime** | .NET 11 (`net11.0`) |
| **Database** | Microsoft SQL Server (database name comes from `ConnectionStrings:DefaultConnection`) |
| **File storage** | SQL Server `UploadedFiles` table (D-43); legacy files and dev seed samples are read from `App_Data/uploads/` |
| **ORM** | EF Core 11, Code-First with Migrations |
| **Auth** | ASP.NET Core Identity (Razor Pages under `Areas/Identity`), roles `User` + `Admin` |
| **UI** | Razor Views, Bootstrap 5, vanilla JS (Geolocation API), Leaflet + OpenStreetMap (P1) |
| **Revision** | 2: one account with modes, admin-verified accounts, distance sorting |

Related: [`database-design.md`](database-design.md) · [`blood-compatibility.md`](blood-compatibility.md) · [`location-and-distance.md`](location-and-distance.md) · [`routes-and-pages.md`](routes-and-pages.md) · [`security-and-privacy.md`](security-and-privacy.md) · [`decisions.md`](decisions.md)

---

## 1. Context

```mermaid
flowchart LR
    U([User<br/>Donor ⇄ Requester mode]) -->|browser| APP
    A([Admin]) -->|browser| APP
    APP[DUG+ONG<br/>ASP.NET Core MVC] --> DB[(SQL Server)]
    APP --> FS[[UploadedFiles table<br/>ID + blood type proof]]
    U -. Geolocation API .-> BR{{Browser}}
    BR -. map tiles .-> OSM[(OpenStreetMap tiles)]
    U -. real donation happens at .-> H[[Hospital / Blood Bank]]
```

The only outside services are **OpenStreetMap map tiles**, loaded by the browser for maps (P1). The server makes **no** external calls: no geocoding API, SMS, or email sending. Location comes from the user's browser with consent.

## 2. Layered architecture

```mermaid
flowchart TB
    subgraph Presentation
        V[Razor Views + Bootstrap<br/>location.js · map.js]
        IDUI[Identity Razor Pages<br/>Register extended]
    end
    subgraph Application
        C[Controllers<br/>thin]
        F[Filters / Policies<br/>VerifiedAccount, Admin]
        VM[ViewModels]
        S[Services]
    end
    subgraph DataAccess[Data Access]
        CTX[ApplicationDbContext<br/>IdentityDbContext&lt;ApplicationUser&gt;]
        FST[FileStorageService]
        SEED[SeedData]
    end
    DB[(SQL Server)]
    FS[[UploadedFiles table]]

    V --> C
    IDUI --> S
    C --> F
    C --> VM
    C --> S
    S --> CTX
    S --> FST
    CTX --> DB
    FST --> FS
    SEED --> CTX
```

| Layer | Responsibility | Must NOT |
|---|---|---|
| **Views** | Render ViewModels, forms, buttons for location/mode | Query the DB. Decide who sees contact, location, or documents. |
| **Controllers** | `[Authorize]`, read the current user, call services, choose the view or redirect | Contain matching, cooldown, distance, or status logic |
| **Services** | All business rules, ownership checks, transactions | Return EF entities to views |
| **FileStorageService** | Save/read/delete upload files, validate type/size | Expose real file paths to the browser |

## 3. Components

### 3.1 Controllers

| Controller | Access | Purpose |
|---|---|---|
| `HomeController` | Anonymous | Landing, compatibility chart, privacy |
| `DashboardController` | Signed in | `/Dashboard` redirects by `ActiveMode` (or to `/Admin`) |
| `AccountModeController` | Signed in (`User`) | `POST /AccountMode/Switch` |
| `VerificationController` | Signed in (`User`) | Status page, resubmit documents, stream **own** documents |
| `DonorController` | `User` | Donor dashboard, availability, share/clear location, profile edit, compatible requests |
| `BloodRequestController` | `User` (verified for writes), `Admin` (read/remove) | Requester dashboard, create/edit/cancel/fulfil, details |
| `DonationResponseController` | `User` (verified) / `Admin` | Accept, decline, cancel, complete |
| `DonationHistoryController` | `User` | My donations, received donations |
| `AdminController` | `Admin` | Verification queue + document viewer, users, requests, stats |

### 3.2 Services

| Interface | Lifetime | Responsibility |
|---|---|---|
| `IBloodCompatibilityService` | Singleton | Compatibility table |
| `IDistanceService` | Singleton | Haversine, city centroids, Metro Manila bounds, resolve a user's location |
| `IDonationCooldownService` | Scoped | Last donation, next eligible date, `IsInCooldown` |
| `IDonorMatchingService` | Scoped | Compatible requests for a donor / donors for a request, sorted by distance, with explanation text |
| `IAccountVerificationService` | Scoped | Create on registration, resubmit, approve, reject, `IsVerifiedAsync(userId)` |
| `IFileStorageService` | Singleton | `SaveAsync(IFormFile) → storedName`, `OpenRead(storedName)`, `Delete`, validation |
| `IAccountModeService` | Scoped | Get/set `ActiveMode` |
| `IDonorProfileService` | Scoped | Availability, location share/clear, profile edits (with re-verification trigger) |
| `IBloodRequestService` | Scoped | CRUD, expiry on read, ownership checks, unit counts |
| `IDonorRequestsService` | Scoped | Donor "Nearest requests" page: runs the matcher, applies the max-distance filter, reports the empty reason |
| `IRequestDetailsService` | Scoped | Builds `RequestDetailsViewModel` for the owner, an admin, or a compatible donor (null = 404). Applies expiry on read |
| `IDonationResponseService` | Scoped | Accept/decline/cancel/complete, history creation, and `GetAcceptedDonorsAsync` (the **only** place donor contact and location are disclosed; owner/admin check inside) |
| `IDonationHistoryService` | Scoped | "My donations" and "Received donations" |
| `IDashboardService` | Scoped | Donor and Requester dashboard ViewModels (composes the other services, no rules of its own) |
| `IAdminDashboardService` | Scoped | Admin statistics (effective request status, read-only), user list, lock/unlock |
| `IAdminVerificationQueryService` | Scoped | Admin verification queue and review ViewModels |

`TimeProvider.System` is registered as a singleton for testable "now".

### 3.3 Authorization policy: `VerifiedAccount`

```csharp
builder.Services.AddAuthorizationBuilder()
    .SetFallbackPolicy(new AuthorizationPolicyBuilder().RequireAuthenticatedUser().Build())   // everything needs sign-in unless [AllowAnonymous]
    .AddPolicy(Policies.VerifiedAccount, p => p.RequireRole(Roles.User)
        .AddRequirements(new VerifiedAccountRequirement()));
builder.Services.AddScoped<IAuthorizationHandler, VerifiedAccountHandler>();                 // calls IsVerifiedAsync
builder.Services.AddSingleton<IAuthorizationMiddlewareResultHandler, VerifiedAccountResultHandler>(); // unverified → /Verification with a message
```

Use `[Authorize(Policy = "VerifiedAccount")]` on create-request, accept/decline, and complete actions. The services **also** re-check, so they stay safe if called from elsewhere.

### 3.4 `Program.cs` (abridged)

```csharp
builder.Services.AddDbContext<ApplicationDbContext>(o => o.UseSqlServer(connectionString));
builder.Services.Configure<StorageOptions>(builder.Configuration.GetSection("Storage"));

builder.Services.AddDefaultIdentity<ApplicationUser>(o =>
    {
        o.SignIn.RequireConfirmedAccount = false;   // no email sender; admin verification gates usage instead
        o.User.RequireUniqueEmail = true;
        o.Lockout.MaxFailedAccessAttempts = 5;
    })
    .AddRoles<IdentityRole>()
    .AddEntityFrameworkStores<ApplicationDbContext>();

builder.Services.Configure<FormOptions>(o => o.MultipartBodyLengthLimit = 11 * 1024 * 1024); // 2 files × 5 MB + form

builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddSingleton<IBloodCompatibilityService, BloodCompatibilityService>();
builder.Services.AddSingleton<IDistanceService, DistanceService>();
builder.Services.AddSingleton<IFileStorageService, FileStorageService>();
builder.Services.AddScoped<IDonationCooldownService, DonationCooldownService>();
builder.Services.AddScoped<IDonorMatchingService, DonorMatchingService>();
builder.Services.AddScoped<IAccountVerificationService, AccountVerificationService>();
builder.Services.AddScoped<IAccountModeService, AccountModeService>();
builder.Services.AddScoped<IDonorProfileService, DonorProfileService>();
builder.Services.AddScoped<IBloodRequestService, BloodRequestService>();
builder.Services.AddScoped<IDonorRequestsService, DonorRequestsService>();
builder.Services.AddScoped<IRequestDetailsService, RequestDetailsService>();
builder.Services.AddScoped<IDonationResponseService, DonationResponseService>();
builder.Services.AddScoped<IDonationHistoryService, DonationHistoryService>();
builder.Services.AddScoped<IAdminVerificationQueryService, AdminVerificationQueryService>();
builder.Services.AddScoped<IDashboardService, DashboardService>();
builder.Services.AddScoped<IAdminDashboardService, AdminDashboardService>();
// + VerifiedAccount policy (3.3)

builder.Services.AddControllersWithViews(o =>
    o.Filters.Add(new AutoValidateAntiforgeryTokenAttribute()));

// ...
app.UseRouting();
app.UseAuthorization();   // authentication middleware is added by AddDefaultIdentity
await SeedData.InitializeAsync(app.Services);   // roles always; fake admin + demo data in Development only, and only when Seed:AdminPassword / Seed:DemoPassword are set
```

**What changed from the Identity scaffold** (all done):

| Current | Change to |
|---|---|
| `AddDefaultIdentity<IdentityUser>` | `AddDefaultIdentity<ApplicationUser>` |
| No roles | `.AddRoles<IdentityRole>()`, roles `User`, `Admin` |
| `IdentityDbContext(options)` | `IdentityDbContext<ApplicationUser>(options)` |
| `RequireConfirmedAccount = true` | `false` (admin verification replaces email confirmation) |
| Default Register page | **Scaffold** `Account/Register` and extend it with the new fields + file uploads (`enctype="multipart/form-data"`) |
| `_LoginPartial` uses `IdentityUser` | `ApplicationUser`, and add the mode switch button |
| `.gitignore` | Add `App_Data/uploads/` |

## 4. Domain model (summary)

```mermaid
classDiagram
    class ApplicationUser { FullName; PhoneNumber; AddressLine; City; ActiveMode; Latitude?; Longitude?; LocationUpdatedAt? }
    class DonorProfile { BloodType; IsAvailable }
    class AccountVerification { Status; DeclaredBloodType; SubmittedAt; DateVerified; Remarks }
    class VerificationDocument { DocumentType; StoredFileName; ContentType; SizeBytes }
    class BloodRequest { PatientInitials; BloodType; Hospital; City; Latitude; Longitude; IsLocationApproximate; UnitsNeeded; Urgency; Deadline; Status }
    class DonationResponse { ResponseStatus; ResponseDate }
    class DonationHistory { DonationDate; DonationType; Hospital }

    ApplicationUser "1" -- "1" DonorProfile
    ApplicationUser "1" -- "*" AccountVerification : submits
    ApplicationUser "0..1" -- "*" AccountVerification : reviews (Admin)
    AccountVerification "1" -- "*" VerificationDocument
    ApplicationUser "1" -- "*" BloodRequest : requests
    DonorProfile "1" -- "*" DonationResponse
    BloodRequest "1" -- "*" DonationResponse
    DonorProfile "1" -- "*" DonationHistory
    BloodRequest "0..1" -- "*" DonationHistory
```

Full schema: [`database-design.md`](database-design.md).

## 5. State machines

### 5.1 Account (verification)

```mermaid
stateDiagram-v2
    [*] --> Pending : registers with ID + blood type proof
    Pending --> Approved : admin approves
    Pending --> Rejected : admin rejects (remarks)
    Rejected --> Pending : user re-uploads
    Approved --> Pending : user changes blood type / full name
```

"Verified" = latest `AccountVerification.Status == Approved`. Only verified users can request, respond, or appear in matches.

### 5.2 Account mode

```mermaid
stateDiagram-v2
    [*] --> Donor : default after registration
    Donor --> Requester : Switch button
    Requester --> Donor : Switch button
```

Mode is UI state only (D-2). The donor cooldown and the open requests are independent of it.

### 5.3 BloodRequest.Status

```mermaid
stateDiagram-v2
    [*] --> Open : verified user posts
    Open --> Matched : first donor accepts
    Matched --> Open : all accepted responses cancelled
    Open --> Fulfilled : owner marks fulfilled (manual)
    Matched --> Fulfilled : owner marks fulfilled (manual)
    Open --> Expired : deadline passes (applied on read)
    Matched --> Expired : deadline passes (applied on read)
    Open --> Removed : owner cancels / admin removes
    Matched --> Removed : admin removes
```

### 5.4 DonationResponse.ResponseStatus

```mermaid
stateDiagram-v2
    [*] --> Accepted : donor accepts
    [*] --> Declined : donor declines
    Declined --> Accepted : donor changes mind (request still open)
    Accepted --> Cancelled : donor or requester cancels
    Accepted --> Completed : requester / admin marks completed
```

| Transition | Who | Guard |
|---|---|---|
| → Accepted | Verified donor | Request open and not past deadline. Compatible, available, not in cooldown. **Donor ≠ requester.** |
| → Declined | Verified donor | Request open |
| Accepted → Cancelled | Donor, or request owner | Not completed |
| Accepted → Completed | Request owner or Admin | Date ≤ today, ≥ response date. Creates `DonationHistory` in the same transaction. |

## 6. Key sequences

### 6.1 Registration with documents

```mermaid
sequenceDiagram
    actor U as New user
    participant P as Register page
    participant FS as FileStorageService
    participant UM as UserManager
    participant V as AccountVerificationService
    participant DB as DbContext

    U->>P: POST form + 2 files (multipart, antiforgery)
    P->>P: validate fields (Gmail, 09XXXXXXXXX, Metro Manila city)
    P->>FS: validate + save ID → storedName1
    P->>FS: validate + save proof → storedName2
    P->>DB: BEGIN TRANSACTION
    P->>UM: CreateAsync(user, password) + AddToRole("User")
    P->>DB: DonorProfile(BloodType, IsAvailable=true)
    P->>V: CreatePending(user, bloodType, [doc1, doc2])
    P->>DB: COMMIT
    alt any failure
        P->>DB: ROLLBACK
        P->>FS: delete storedName1, storedName2
    end
    P-->>U: sign in → Dashboard (banner: "Pending verification")
```

### 6.2 Donor shares location → sees nearest requests

```mermaid
sequenceDiagram
    actor D as Donor
    participant JS as location.js
    participant C as DonorController
    participant DS as DistanceService
    participant M as DonorMatchingService

    D->>JS: click "Share my location"
    JS->>JS: navigator.geolocation.getCurrentPosition (user allows)
    JS->>C: POST /Donor/Location {lat, lng}
    C->>DS: IsInsideMetroManila?
    alt outside
        C-->>D: error "Metro Manila only"
    else inside
        C->>C: save lat/lng/LocationUpdatedAt
        C->>M: GetCompatibleRequestsForDonorAsync(userId)
        M->>M: SQL filter → distance per request → sort
        C-->>D: list "O− compatible with A+ · 1.8 km away"
    end
```

### 6.3 Requester views request details (contact + location disclosure)

```mermaid
sequenceDiagram
    actor R as Requester
    participant C as BloodRequestController
    participant S as BloodRequestService
    participant M as DonorMatchingService
    participant DB as DbContext

    R->>C: GET /BloodRequest/Details/{id}
    C->>S: GetDetailsForOwnerAsync(userId, id, isAdmin)
    S->>DB: request WHERE Id=id AND (RequesterId=userId OR isAdmin)
    alt not owner
        S-->>C: null → 404
    else owner
        S->>M: compatible donors (rounded distance, city, no contact/coords)
        S->>DB: Accepted/Completed responses → name, phone, donor lat/lng
        S-->>C: RequestDetailsViewModel
        C-->>R: list + map (hospital pin + accepted donor pins)
    end
```

### 6.4 Mark donation completed

Same as Revision 1: owner/Admin check, `Accepted → Completed`, and an `INSERT DonationHistory`, all in one transaction. The donor's next eligible date becomes `DonationDate.AddMonths(3)`.

## 7. Cross-cutting concerns

| Concern | Approach |
|---|---|
| **Authorization** | `[Authorize]` everywhere except Home. `VerifiedAccount` policy for writes. Ownership in service queries. `NotFound()` for others' resources. |
| **File uploads** | `FileStorageService` checks extension (`.jpg .jpeg .png .pdf`), **magic bytes**, and size ≤ 5 MB. Saves the bytes in the `UploadedFiles` table under the name `yyyy/MM/{Guid}.{ext}` (D-43). Files are streamed with `PhysicalFile` from an authorized action, with `Content-Disposition: inline` and `X-Content-Type-Options: nosniff`. Never served as static files. |
| **Location** | Captured only on button click. Server checks Metro Manila bounds. Stored to 5 decimals. Pre-accept lists never include coordinates. |
| **Validation** | DataAnnotations on ViewModels + service checks. Client-side validation via `_ValidationScriptsPartial`. |
| **CSRF** | Global `AutoValidateAntiforgeryTokenAttribute`. JS location posts submit a form with the token. |
| **Transactions** | Registration (user + profile + verification + docs) uses `BeginTransactionAsync` inside `Database.CreateExecutionStrategy()`, as the SQL Server retry policy requires. Completion (response + history + request) is one `SaveChangesAsync`, which is a single transaction. |
| **Time** | `TimeProvider`. All timestamps, including request deadlines and `CreatedAt`, are **UTC** (`GetUtcNow()`) and displayed in Manila time as "(PH time)" by `DisplayFormat`. The request form takes Manila time and `ManilaTime` converts it. The donor cooldown and `DonationHistory.DonationDate` use the Manila calendar date. |
| **Feedback** | TempData alerts in `_Layout`. |
| **Disclaimer** | `_DisclaimerFooter.cshtml` partial in `_Layout`. |

## 8. Configuration

| Setting | Where | Value |
|---|---|---|
| Connection string | `appsettings.json` → `ConnectionStrings:DefaultConnection` (override with User Secrets or env `ConnectionStrings__DefaultConnection`) | `Server=(localdb)\MSSQLLocalDB;Database=DugtongDb;Trusted_Connection=True;MultipleActiveResultSets=true;TrustServerCertificate=True` |
| Data Protection keys | `DataProtectionKeys` table by default (D-45); `DataProtection:KeyPath` stores them in a folder instead | unset |
| Starter blood banks | `Seed:StarterBloodBanks` (env `Seed__StarterBloodBanks`) | unset; `true` in `render.yaml` |
| Upload root | `appsettings.json` → `Storage:UploadRoot` | `App_Data/uploads` |
| Max upload | `Storage:MaxFileBytes` | `5242880` |
| Seed admin password | User Secrets `Seed:AdminPassword` | Fake, dev only. No fallback: seeding is skipped if unset |
| Seed demo password | User Secrets `Seed:DemoPassword` | Fake, dev only. Shared by all demo accounts (`*@dugtong.test`) |
| Map tiles URL | `Maps:TileUrl` | `https://tile.openstreetmap.org/{z}/{x}/{y}.png` |

## 9. Deployment

Development runs on **Visual Studio + SQL Server LocalDB**. Production runs the Docker web service on Render with an **Azure SQL Database** (free serverless offer, D-44), connected through `ConnectionStrings__DefaultConnection`; EF Core retries transient errors such as the database resuming from auto-pause. See [deployment.md](deployment.md). Uploads (D-43) and Data Protection keys (D-45) are in the database, so the web service needs no persistent disk.

## 10. Design decisions

| # | Decision | Reason |
|---|---|---|
| D1 | MVC monolith, server-side rendering | Course stack, cookie auth |
| D2 | Compatibility as a lookup table | Matches the documented table, testable |
| D3 | Cooldown derived from `DonationHistory` | Single source of truth |
| D4 | Expiry on read | No background jobs (Q4) |
| D5 | Ownership-checked projections for contact/location/documents | Server-side privacy |
| D6 | One account + `ActiveMode` field; roles `User`/`Admin` | Q1, no re-login to switch |
| D7 | Admin verification of every account at registration | Q2 |
| D8 | Browser Geolocation + Leaflet/OSM, Haversine in C# | Free, no server-side external APIs |
| D9 | Distance-first sort with city-centroid fallback | Q6 |
| D10 | Files in the database (`UploadedFiles`, D-43; was local disk) | Private, survives restarts on hosts with a temporary disk, backed up with the data |
| D11 | Soft `Removed` status | Keeps history and FK integrity |


