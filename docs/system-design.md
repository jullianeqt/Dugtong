# DUG+ONG — System Design

| | |
|---|---|
| **Architecture** | Layered monolith, ASP.NET Core MVC, server-side rendering |
| **Runtime** | .NET 11 (`net11.0`) |
| **Database** | SQL Server LocalDB: `(localdb)\MSSQLLocalDB`, database `DugOngDB` |
| **ORM** | EF Core 11, Code-First with Migrations |
| **Auth** | ASP.NET Core Identity (default UI, Razor Pages under `Areas/Identity`) |
| **UI** | Razor Views, Bootstrap 5, a small amount of vanilla JS |

Related: [`database-design.md`](database-design.md) · [`blood-compatibility.md`](blood-compatibility.md) · [`routes-and-pages.md`](routes-and-pages.md) · [`security-and-privacy.md`](security-and-privacy.md)

---

## 1. Context

```mermaid
flowchart LR
    D([Donor]) -->|browser| APP
    R([Requester]) -->|browser| APP
    A([Admin]) -->|browser| APP
    APP[DUG+ONG<br/>ASP.NET Core MVC] --> DB[(SQL Server LocalDB<br/>DugOngDB)]
    R -. real donation happens at .-> H[[Hospital / Blood Bank]]
    D -. real donation happens at .-> H
```

DUG+ONG has **no external integrations**: no SMS, email sending, maps, or third-party APIs. The hospital or blood bank is outside the system. The app only coordinates people. (Identity's email confirmation uses the default no-op sender in development. See §8.)

## 2. Layered architecture

```mermaid
flowchart TB
    subgraph Presentation
        V[Razor Views + Bootstrap + JS]
        IDUI[Identity Razor Pages<br/>Areas/Identity]
    end
    subgraph Application
        C[Controllers<br/>thin: auth, model binding, redirects]
        VM[ViewModels]
        S[Services<br/>business logic]
    end
    subgraph DataAccess[Data Access]
        CTX[ApplicationDbContext<br/>IdentityDbContext&lt;ApplicationUser&gt;]
        MIG[Migrations]
        SEED[SeedData]
    end
    DB[(SQL Server LocalDB)]

    V --> C
    IDUI --> CTX
    C --> VM
    C --> S
    S --> CTX
    CTX --> DB
    MIG --> DB
    SEED --> CTX
```

| Layer | Responsibility | Must NOT |
|---|---|---|
| **Views** | Render ViewModels, forms with `asp-for`, anti-forgery tokens | Query the DB, decide compatibility, decide who can see contact info |
| **Controllers** | `[Authorize]`, read the current user, call services, choose the view or redirect | Contain matching, cooldown, or status-transition logic |
| **Services** | All business rules: compatibility, cooldown, matching, status transitions, verification, ownership checks | Return EF entities to views |
| **ViewModels** | Shape data for one screen, hold validation attributes | Be EF entities |
| **DbContext** | Mapping, relationships, indexes, delete behavior | Hold business logic |

## 3. Components

### 3.1 Controllers

| Controller | Roles | Purpose |
|---|---|---|
| `HomeController` | Anonymous | Landing page, about, compatibility chart, privacy |
| `DashboardController` | Any signed-in user | `/Dashboard` redirects to the role's dashboard |
| `DonorController` | `Donor` | Profile create/edit, availability toggle, donor dashboard, matched requests |
| `BloodRequestController` | `Requester` (+ `Admin` for read/remove) | Create/edit/cancel/fulfil requests, request details with matched donors |
| `DonationResponseController` | `Donor` (respond/cancel), `Requester` (complete) | Accept, decline, cancel, mark completed |
| `DonationHistoryController` | `Donor`, `Requester` | Donation history lists |
| `AdminController` | `Admin` | Verifications, users, request moderation, stats |
| `RequesterVerificationController`* | `Requester` | Submit/resubmit verification |

\* Can be folded into a `RequesterController` if you prefer. AGENTS.md lists the first seven.

### 3.2 Services

| Interface | Lifetime | Responsibility |
|---|---|---|
| `IBloodCompatibilityService` | Singleton | The compatibility table: `CanDonateTo`, `CanReceiveFrom`, `IsCompatible` |
| `IDonationCooldownService` | Scoped | Last donation, next eligible date, `IsInCooldown` |
| `IDonorMatchingService` | Scoped | Compatible requests for a donor, compatible donors for a request, sorting, explanation text |
| `IRequesterVerificationService` | Scoped | Submit, approve, reject, `IsVerifiedAsync(userId)` |
| `IBloodRequestService` | Scoped | Create/edit/cancel/fulfil, apply expiry, ownership checks |
| `IDonationResponseService` | Scoped | Accept/decline/cancel/complete, status transitions, creating `DonationHistory` |
| `IDonorProfileService` | Scoped | Get/create/update profile, toggle availability |
| `IDashboardService` | Scoped | Builds the three dashboard ViewModels |

`TimeProvider.System` is registered as a singleton and injected wherever "now" is needed, so tests can control time.

### 3.3 Registration (`Program.cs`, target state)

```csharp
builder.Services.AddDbContext<ApplicationDbContext>(o => o.UseSqlServer(connectionString));

builder.Services.AddDefaultIdentity<ApplicationUser>(o => o.SignIn.RequireConfirmedAccount = false)
    .AddRoles<IdentityRole>()                       // ← needed for [Authorize(Roles=...)]
    .AddEntityFrameworkStores<ApplicationDbContext>();

builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddSingleton<IBloodCompatibilityService, BloodCompatibilityService>();
builder.Services.AddScoped<IDonationCooldownService, DonationCooldownService>();
builder.Services.AddScoped<IDonorMatchingService, DonorMatchingService>();
builder.Services.AddScoped<IRequesterVerificationService, RequesterVerificationService>();
builder.Services.AddScoped<IBloodRequestService, BloodRequestService>();
builder.Services.AddScoped<IDonationResponseService, DonationResponseService>();
builder.Services.AddScoped<IDonorProfileService, DonorProfileService>();
builder.Services.AddScoped<IDashboardService, DashboardService>();

// ...
app.UseAuthentication();   // explicit, before UseAuthorization
app.UseAuthorization();

// after Build(): seed roles + fake admin/demo users
await SeedData.InitializeAsync(app.Services);
```

**Changes from the current scaffold:**

| Current | Change to | Why |
|---|---|---|
| `AddDefaultIdentity<IdentityUser>` | `AddDefaultIdentity<ApplicationUser>` | Needs `FullName` |
| No `.AddRoles<IdentityRole>()` | Add it | Role-based authorization and seeding |
| `IdentityDbContext(options)` | `IdentityDbContext<ApplicationUser>(options)` | Custom user type |
| `RequireConfirmedAccount = true` | `false` in development | No email sender is configured, so new users couldn't log in |
| `_LoginPartial` uses `IdentityUser` | `ApplicationUser` | Otherwise it breaks at runtime |

## 4. Domain model (summary)

```mermaid
classDiagram
    class ApplicationUser { FullName }
    class DonorProfile { BloodType; City; ContactNumber; IsAvailable }
    class BloodRequest { PatientInitials; BloodType; Hospital; City; UnitsNeeded; Urgency; Deadline; Status }
    class DonationResponse { ResponseStatus; ResponseDate }
    class DonationHistory { DonationDate; DonationType; Hospital }
    class RequesterVerification { Status; SubmittedAt; DateVerified; Remarks }

    ApplicationUser "1" -- "0..1" DonorProfile
    ApplicationUser "1" -- "*" BloodRequest : requester
    ApplicationUser "1" -- "*" RequesterVerification : requester
    ApplicationUser "0..1" -- "*" RequesterVerification : admin reviewer
    DonorProfile "1" -- "*" DonationResponse
    BloodRequest "1" -- "*" DonationResponse
    DonorProfile "1" -- "*" DonationHistory
    BloodRequest "0..1" -- "*" DonationHistory
```

Full columns, keys, and indexes are in [`database-design.md`](database-design.md).

## 5. State machines

### 5.1 BloodRequest.Status

```mermaid
stateDiagram-v2
    [*] --> Open : verified requester posts
    Open --> Matched : first donor accepts
    Matched --> Open : all accepted responses cancelled
    Open --> Fulfilled : requester marks fulfilled
    Matched --> Fulfilled : requester marks fulfilled
    Open --> Expired : deadline passes
    Matched --> Expired : deadline passes
    Open --> Removed : admin removes (spam) / requester cancels
    Matched --> Removed : admin removes
    Fulfilled --> [*]
    Expired --> [*]
    Removed --> [*]
```

> `Removed` is a suggested **fifth status** for admin moderation and requester cancellation. It's a soft delete, so history is never lost by a hard delete. AGENTS.md lists four statuses. If you don't want a fifth, hard-delete only requests that have **no** responses or history, and block the rest.

**Expiry rule:** a request is *effectively expired* when `Deadline <= now` and its status is `Open` or `Matched`. All "open request" queries filter on `Deadline > now`, so an expired request never shows as open, even before its status column is updated. `BloodRequestService.ApplyExpiryAsync()` updates the stored status to `Expired` when a requester or admin loads their lists. No background job is needed.

### 5.2 DonationResponse.ResponseStatus

```mermaid
stateDiagram-v2
    [*] --> Pending : (optional) created when the donor views/saves
    [*] --> Accepted : donor accepts
    [*] --> Declined : donor declines
    Pending --> Accepted
    Pending --> Declined
    Accepted --> Cancelled : donor or requester cancels
    Accepted --> Completed : requester marks completed
    Declined --> Accepted : donor changes mind (request still open)
    Completed --> [*]
    Cancelled --> [*]
```

Only `Accepted → Completed` creates a `DonationHistory` row. That step and the status change happen **in one transaction**.

| Transition | Who | Guard |
|---|---|---|
| → Accepted | Donor | Request is open and not past its deadline. Donor is compatible, available, and not in cooldown. No other response from this donor on this request is Accepted/Completed. |
| → Declined | Donor | Request is open |
| Accepted → Cancelled | Donor, or the request's Requester | Not yet completed |
| Accepted → Completed | The request's Requester, or an Admin | Donation date ≤ today and ≥ response date |

### 5.3 RequesterVerification.Status

```mermaid
stateDiagram-v2
    [*] --> Pending : requester submits
    Pending --> Approved : admin approves
    Pending --> Rejected : admin rejects (remarks required)
    Rejected --> [*]
    Approved --> [*]
    note right of Rejected : requester may submit a new Pending row
```

A requester is **verified** when their **latest** verification row is `Approved`.

## 6. Key sequences

### 6.1 Donor accepts → contact shared

```mermaid
sequenceDiagram
    actor Donor
    participant C as DonationResponseController
    participant S as DonationResponseService
    participant M as DonorMatchingService
    participant DB as DbContext

    Donor->>C: POST /DonationResponse/Accept/{requestId} (+antiforgery)
    C->>C: [Authorize(Roles="Donor")], get userId
    C->>S: AcceptAsync(userId, requestId)
    S->>DB: load DonorProfile by userId, BloodRequest by id
    S->>M: IsEligibleMatch(donor, request)?
    M-->>S: true (compatible, available, no cooldown, open, verified)
    S->>DB: upsert DonationResponse = Accepted, ResponseDate = now
    S->>DB: if request.Status == Open → Matched
    S->>DB: SaveChanges (transaction)
    S-->>C: Result.Success
    C-->>Donor: redirect to dashboard + TempData "You accepted…"
```

### 6.2 Requester views accepted donor contact

```mermaid
sequenceDiagram
    actor Requester
    participant C as BloodRequestController
    participant S as BloodRequestService
    participant DB as DbContext

    Requester->>C: GET /BloodRequest/Details/{id}
    C->>S: GetDetailsForRequesterAsync(userId, id)
    S->>DB: load request WHERE Id = id AND RequesterId = userId
    alt not owner
        S-->>C: null → 404 NotFound
    else owner
        S->>DB: accepted/completed responses + DonorProfile.ContactNumber
        S->>DB: compatible donors (no contact) via DonorMatchingService
        S-->>C: RequestDetailsViewModel
        C-->>Requester: view (contact shown only for accepted donors)
    end
```

The ownership check lives in the **query** (`RequesterId == userId`), not in the view.

### 6.3 Mark donation completed

```mermaid
sequenceDiagram
    actor Requester
    participant C as DonationResponseController
    participant S as DonationResponseService
    participant DB as DbContext
    Requester->>C: POST /DonationResponse/Complete/{responseId} {donationDate}
    C->>S: CompleteAsync(userId, responseId, donationDate, isAdmin)
    S->>DB: load response + request
    S->>S: guard: owner or admin, status == Accepted, date valid
    S->>DB: BEGIN TRANSACTION
    S->>DB: response.Status = Completed
    S->>DB: INSERT DonationHistory(DonorProfileId, BloodRequestId, DonationDate, "Whole Blood", Hospital)
    S->>DB: COMMIT
    C-->>Requester: redirect to request details
```

## 7. Cross-cutting concerns

| Concern | Approach |
|---|---|
| **Authorization** | `[Authorize(Roles=...)]` on controllers, plus ownership checks in services (`RequesterId == currentUserId`, `DonorProfile.UserId == currentUserId`). Return `NotFound()` for resources the user doesn't own, so IDs aren't revealed. |
| **Verified-requester gate** | `RequesterVerificationService.IsVerifiedAsync` is checked in `BloodRequestService.CreateAsync`, not just by hiding the button. |
| **Validation** | DataAnnotations on ViewModels, `ModelState.IsValid` in controllers, client-side via `_ValidationScriptsPartial`. |
| **CSRF** | `[ValidateAntiForgeryToken]` on every POST (or the global `AutoValidateAntiforgeryTokenAttribute` filter). |
| **Errors** | `UseExceptionHandler("/Home/Error")` in production, developer page in development. Services return a result object instead of throwing for rule violations. |
| **Feedback** | `TempData["Success"]` / `TempData["Error"]` shown as Bootstrap alerts in `_Layout`. |
| **Time** | `TimeProvider`. Store `DateTime` in local Philippine time (single-region app) **or** store UTC and convert in views. Pick one. Default: local time via `TimeProvider.GetLocalNow()`. |
| **Concurrency** | Unique index (DonorProfileId, BloodRequestId) stops duplicate responses. Catch `DbUpdateException` and show a friendly message. |
| **Disclaimer** | Partial `_DisclaimerFooter.cshtml` rendered in `_Layout.cshtml`. |

## 8. Configuration

| Setting | Where | Value |
|---|---|---|
| Connection string | `appsettings.json` → `ConnectionStrings:DefaultConnection` | `Server=(localdb)\MSSQLLocalDB;Database=DugOngDB;Trusted_Connection=True;MultipleActiveResultSets=true` |
| Seed admin password | **User Secrets** (`Seed:AdminPassword`). Never commit it. | Fake, development only |
| Email sender | Not configured (Identity no-op). `RequireConfirmedAccount = false`. | — |

## 9. Deployment

Development target: **Visual Studio + LocalDB** on the developer machine. See [`setup-guide.md`](setup-guide.md).

For a demo deployment (optional, Milestone 11): publish to IIS or Azure App Service with Azure SQL. Change only the connection string and `ASPNETCORE_ENVIRONMENT`. No code changes are needed because EF Core uses the same SQL Server provider.

## 10. Design decisions

| # | Decision | Alternatives | Reason |
|---|---|---|---|
| D1 | MVC monolith with server-side rendering | SPA + API | Fits the course stack, simpler auth (cookie), fixed by AGENTS.md |
| D2 | Compatibility as a static lookup table | Rule-based ABO/Rh logic | Readable, matches the documented table exactly, easy to test |
| D3 | Cooldown derived from `DonationHistory` | `NextEligibleDate` column on DonorProfile | One source of truth, never drifts, no manual hiding |
| D4 | Expiry applied on read | Background `IHostedService` | Fewer moving parts. Queries already filter by deadline. |
| D5 | Contact shown via an ownership-checked query | Hide in view | Rule #6 requires server-side enforcement |
| D6 | One role per account | Multi-role | Simpler dashboards and authorization. Can revisit later. |
| D7 | Soft "Removed" status for moderation | Hard delete | Keeps history and FK integrity (`Restrict`) |
