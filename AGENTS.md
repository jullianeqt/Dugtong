# DUG+ONG — Project Context for AI Agents

> Read this file before writing any code. It is the source of truth for what DUG+ONG is, how it is built, and which rules must never be broken. If a request conflicts with this file, stop and ask.

---

## 1. What DUG+ONG is

**DUG+ONG** ("Dugtong") is a **Blood Donation Coordination Web Application**.

It connects **people who need blood (Requesters)** with **people who can give blood (Donors)**. Matching uses **blood type compatibility** and **location**.

- It is a **web application only**. There is **no mobile app**, and no native or mobile-specific code should be written. The web UI should still be responsive (Bootstrap).
- It is **NOT** a medical certificate verification system. Ignore any earlier context, code, or naming that describes it that way.
- It **coordinates** donations. It does **not** collect blood, diagnose, assess medical eligibility, perform lab crossmatching, or manage hospital blood inventory.

Footer disclaimer, shown on all relevant pages:

> **"For coordination only. Always confirm with the hospital or blood bank."**

---

## 2. Technology stack (fixed — do not change)

| Layer | Technology |
|---|---|
| Backend | C# / ASP.NET Core MVC |
| Frontend | Razor Views, HTML, CSS, JavaScript, Bootstrap |
| Database | Microsoft SQL Server LocalDB |
| ORM | Entity Framework Core |
| DB approach | Code-First with Migrations |
| Auth | ASP.NET Core Identity (already set up — preserve it) |
| IDE | Microsoft Visual Studio |
| Version control | Git + GitHub |

**Do NOT introduce:** React, Next.js, Node.js, Python, a separate SPA, a mobile framework, or a custom password/account system.

**Do NOT create a new project.** Build on the existing Dugtong ASP.NET Core MVC solution and keep its working Identity configuration.

---

## 3. Architecture

- **MVC** with server-side rendering (Razor Views).
- **Controllers** handle requests and authorization. Keep them thin.
- **Services** hold business logic: matching, compatibility, cooldown, verification.
- **ViewModels** shape data for screens. Never bind EF entities directly to forms.
- **EF Core** (`ApplicationDbContext`) for all data access.
- **Identity roles** for access control.
- Follow SOLID principles and standard ASP.NET Core MVC conventions.

```
Users (Donor · Requester · Admin)
        │
Presentation  → Razor Views, Bootstrap, JS
        │
Application   → Controllers · Services · ViewModels · Identity
        │
Data Access   → EF Core · ApplicationDbContext · Migrations
        │
SQL Server LocalDB
```

---

## 4. Roles

| Role | Can do |
|---|---|
| **Donor** | Manage profile (blood type, city, contact, availability), see compatible open requests, accept/decline requests, view own donation history dashboard |
| **Requester** | Get verified by an Admin, post blood requests (blood type needed, hospital, units, urgency, deadline), see matched donors, see accepted donors' contact info, mark donations completed and requests fulfilled, view own request/donation history dashboard |
| **Admin** | Verify or reject requesters, manage users, remove spam or invalid requests, view system-wide dashboard and statistics |

Roles are **Identity roles**: `Donor`, `Requester`, `Admin`.

---

## 5. Blood type compatibility & matchmaking (core feature)

### 5.1 How it works

1. A **Requester posts** a request for the blood type the patient needs.
2. A **Donor registers** the blood type they have.
3. The **system matches** them when the donor's blood is **compatible** with the requested type, not only when the types are identical.
4. Each side sees the matches:
   - **Donors** see open requests **where their blood can be given** (where it is needed and compatible).
   - **Requesters** see **available donors whose blood is compatible** with their request.

### 5.2 Compatibility table (red blood cell donation)

Use this as the single source of truth. Implement it once in a `BloodCompatibilityService`. Do not hard-code it in controllers or views.

| Donor type | Can donate to | Can receive from |
|---|---|---|
| **O−** | O−, O+, A−, A+, B−, B+, AB−, AB+ (universal donor) | O− |
| **O+** | O+, A+, B+, AB+ | O−, O+ |
| **A−** | A−, A+, AB−, AB+ | O−, A− |
| **A+** | A+, AB+ | O−, O+, A−, A+ |
| **B−** | B−, B+, AB−, AB+ | O−, B− |
| **B+** | B+, AB+ | O−, O+, B−, B+ |
| **AB−** | AB−, AB+ | O−, A−, B−, AB− |
| **AB+** | AB+ | All types (universal recipient) |

Store blood type as an **enum** (`OPositive`, `ONegative`, `APositive`, …) with display names (`O+`, `O−`, …).

Suggested service interface:

```csharp
public interface IBloodCompatibilityService
{
    IReadOnlyList<BloodType> CanDonateTo(BloodType donor);
    IReadOnlyList<BloodType> CanReceiveFrom(BloodType recipient);
    bool IsCompatible(BloodType donor, BloodType recipient);
}
```

### 5.3 Matching rules

A donor is a **match** for a request only if **all** of these are true:

1. `IsCompatible(donor.BloodType, request.BloodType)` is true.
2. The donor's `IsAvailable` is `true`.
3. The donor is **not in cooldown**. Their last *completed* donation was **3 or more calendar months ago**, or they have no donations.
4. The request `Status` is `Open` or `Matched`, and its `Deadline` has not passed.
5. The request was posted by a **verified** requester.

**Location:** show same-city matches first, or filter by city. Location is a filter or sort, not a compatibility rule.

**Sorting suggestion:** exact blood type match first, then other compatible types; same city first; urgency (Critical → High → Normal); nearest deadline.

The UI must show **why** a match is compatible, e.g. *"Your O− blood is compatible with this A+ request."* It must also show the footer disclaimer. Compatibility shown by the app is **not** a substitute for hospital or blood bank crossmatching.

Logic lives in `DonorMatchingService`, which uses `IBloodCompatibilityService` and `DonationCooldownService`.

---

## 6. Donation flow & history

```
Requester (verified) posts request ──► Status: Open
        │
System shows compatible donors / donors see compatible requests
        │
Donor ACCEPTS ──► DonationResponse = Accepted ──► Request Status: Matched
        │           (donor contact now visible to THIS requester only)
        │
Donor DECLINES ──► DonationResponse = Declined (no contact shared)
        │
Donation actually happens at hospital / blood bank
        │
Requester marks donation COMPLETED
        │
DonationHistory record created (saved to database)
DonationResponse = Completed
Donor cooldown starts (3 months from DonationDate)
        │
When units needed are met ──► Requester marks request Fulfilled
Deadline passes while not fulfilled ──► Status: Expired
```

**Key rule:** a `DonationHistory` row is created **only when a donation is actually completed**. Never create one just because a donor accepted.

### Request statuses
`Open` → `Matched` → `Fulfilled`, or `Expired` (deadline passed).

### Response statuses
`Pending`, `Accepted`, `Declined`, `Completed`, `Cancelled`.

---

## 7. Dashboards

| Dashboard | Shows |
|---|---|
| **Donor dashboard** | Profile summary, availability toggle, cooldown status and next eligible date, compatible open requests ("where your blood is needed"), pending/accepted responses, **donation history** (date, request, hospital, blood type requested) |
| **Requester dashboard** | Verification status, active requests and their status, compatible available donors per request, accepted donors with contact info, **history of requests and received donations** (which donors donated, when, for which request) |
| **Admin dashboard** | Pending requester verifications, user management, request moderation, statistics (donors by blood type, open/fulfilled/expired requests, completed donations) |

---

## 8. Data model (EF Core Code-First)

> Conceptual design. Configure exact keys, unique indexes, and delete behavior in `ApplicationDbContext.OnModelCreating`. Prefer `DeleteBehavior.Restrict` on history-related FKs so records are never lost by cascading deletes.

### ApplicationUser (extends `IdentityUser`)
- `FullName`
- Identity manages `Email`, `PasswordHash`, etc.

### DonorProfile (1:1 with ApplicationUser)
- `DonorProfileId` (PK)
- `UserId` (FK → AspNetUsers, unique)
- `BloodType` (enum)
- `City`
- `ContactNumber`
- `IsAvailable` (bool)
- `CreatedAt`, `UpdatedAt`

### BloodRequest (M:1 with ApplicationUser as requester)
- `BloodRequestId` (PK)
- `RequesterId` (FK → AspNetUsers)
- `PatientInitials` (initials only, never a full patient name)
- `BloodType` (enum, type the patient needs)
- `Hospital`
- `City`
- `UnitsNeeded`
- `Urgency` (enum: `Normal`, `High`, `Critical`)
- `Deadline`
- `Status` (enum: `Open`, `Matched`, `Fulfilled`, `Expired`)
- `CreatedAt`

### DonationResponse
- `DonationResponseId` (PK)
- `DonorProfileId` (FK)
- `BloodRequestId` (FK)
- `ResponseStatus` (enum: `Pending`, `Accepted`, `Declined`, `Completed`, `Cancelled`)
- `ResponseDate`
- Unique index on (`DonorProfileId`, `BloodRequestId`): one response per donor per request

### DonationHistory
- `DonationHistoryId` (PK)
- `DonorProfileId` (FK)
- `BloodRequestId` (FK, nullable; links the donation to the request so the requester's history works)
- `DonationDate`
- `DonationType` (e.g. Whole Blood)
- `Hospital`
- `CreatedAt`

### RequesterVerification
- `RequesterVerificationId` (PK)
- `RequesterId` (FK → AspNetUsers)
- `AdminId` (FK → AspNetUsers, nullable until reviewed)
- `Status` (enum: `Pending`, `Approved`, `Rejected`)
- `SubmittedAt`, `DateVerified`
- `Remarks`

### Relationships
| Relationship | Cardinality |
|---|---|
| ApplicationUser → DonorProfile | 1 : 1 |
| ApplicationUser (Requester) → BloodRequest | 1 : M |
| DonorProfile → DonationResponse | 1 : M |
| BloodRequest → DonationResponse | 1 : M |
| DonorProfile → DonationHistory | 1 : M |
| BloodRequest → DonationHistory | 1 : M |
| ApplicationUser (Requester) → RequesterVerification | 1 : M |
| ApplicationUser (Admin) → RequesterVerification | 1 : M (as reviewer) |

---

## 9. Business rules (never break these)

1. Only **verified** requesters can publish blood requests.
2. Donors can change their own availability at any time.
3. Donors who donated within the last **3 calendar months** are excluded from matching. Calculate this from the latest completed `DonationHistory.DonationDate`. Never manually hide donors permanently.
4. Matching uses the **compatibility table** in §5.2, not exact type equality only.
5. A donor can **accept or decline** a request.
6. Donor contact info is **private** until the donor accepts. After that it is visible **only to the requester of that specific request**, enforced server-side with authorization checks, not only hidden in the view.
7. Only the request's requester (or an Admin) can mark a donation completed or a request fulfilled.
8. Expired requests (past deadline) must not appear as open.
9. `DonationHistory` records **only completed donations**, never mere acceptances.
10. Demo/seed data must be **fake**. No real names, phone numbers, or patient data in the repo.
11. Footer on relevant pages: **"For coordination only. Always confirm with the hospital or blood bank."**
12. Web app only. No mobile app code.

---

## 10. Folder structure

```
Dugtong/
├── Areas/Identity/
├── Controllers/
│   ├── HomeController.cs
│   ├── DashboardController.cs
│   ├── DonorController.cs
│   ├── BloodRequestController.cs
│   ├── DonationResponseController.cs
│   ├── DonationHistoryController.cs
│   └── AdminController.cs
├── Models/
│   ├── ApplicationUser.cs
│   ├── DonorProfile.cs
│   ├── BloodRequest.cs
│   ├── DonationResponse.cs
│   ├── DonationHistory.cs
│   ├── RequesterVerification.cs
│   └── Enums/ (BloodType, RequestStatus, ResponseStatus, Urgency, VerificationStatus)
├── Data/
│   ├── ApplicationDbContext.cs
│   └── SeedData.cs
├── Services/
│   ├── BloodCompatibilityService.cs
│   ├── DonorMatchingService.cs
│   ├── DonationCooldownService.cs
│   └── RequesterVerificationService.cs
├── ViewModels/
│   ├── DonorProfileViewModel.cs
│   ├── BloodRequestViewModel.cs
│   ├── MatchResultViewModel.cs
│   ├── DonorDashboardViewModel.cs
│   ├── RequesterDashboardViewModel.cs
│   └── AdminDashboardViewModel.cs
├── Views/
├── wwwroot/
├── Migrations/
├── Program.cs
└── appsettings.json
```

Register services with dependency injection in `Program.cs`, e.g. `builder.Services.AddScoped<IBloodCompatibilityService, BloodCompatibilityService>();`.

---

## 11. GitHub milestones

| # | Milestone |
|---|---|
| 01 | Project Initialization and Setup |
| 02 | Database Design and Configuration |
| 03 | Authentication and Role Management |
| 04 | Donor Profile Management |
| 05 | Blood Request Management |
| 06 | Blood Compatibility, Donor Matching and Availability |
| 07 | Donation Responses and History |
| 08 | Dashboards (Donor, Requester) |
| 09 | Requester Verification and Admin Dashboard |
| 10 | UI, Testing, and Quality Assurance |
| 11 | Documentation and Deployment |

---

## 12. Immediate next steps

1. Review the existing `ApplicationDbContext.cs`.
2. Create `ApplicationUser.cs` and switch Identity to use it.
3. Create the enums and the five domain models.
4. Configure relationships, unique indexes, and delete behavior.
5. Add the migration (`Add-Migration InitialBloodDonationSchema`) and `Update-Database`.
6. Implement and unit-test `BloodCompatibilityService` against the table in §5.2.
7. Seed roles (`Donor`, `Requester`, `Admin`) and fake demo users.

---

## 13. Rules for AI agents

- Do not change the tech stack or create a new project.
- Do not remove or replace the existing Identity setup.
- Put business logic in Services, not Controllers or Views.
- Enforce authorization on the server for every action that reads or changes another user's data.
- Do not build features outside this document (notifications, maps, SMS, etc.) unless asked.
- Use clear, conventional C# naming and keep commits small and descriptive.
- When unsure about a requirement, ask instead of guessing.
