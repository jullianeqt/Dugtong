# DUG+ONG — Project Context for AI Agents

> Read this file before writing any code. It is the source of truth for what DUG+ONG is, how it is built, and which rules must never be broken. If a request conflicts with this file, stop and ask.
>
> **Revision 2 (2026-11-24):** single account with a Donor/Requester mode switch; every account is verified by an admin using uploaded documents; Metro Manila only; location sharing and distance-based sorting. See [`docs/decisions.md`](docs/decisions.md).
>
> **Revision 4 (2026-12-12):** the public Blood bank finder is Metro Manila only. Blood drive events stay nationwide; Stories are unchanged. See D-32 in [`docs/decisions.md`](docs/decisions.md).
>
> **Revision 5 (2026-12-15):** the database is Microsoft SQL Server again (SQL Server LocalDB for development), replacing PostgreSQL. See D-41 in [`docs/decisions.md`](docs/decisions.md).
>
> **Revision 6 (2026-12-15):** verification uploads are stored in the database (`UploadedFiles` table), not on disk, so they survive restarts on hosts with a temporary disk. See D-43 in [`docs/decisions.md`](docs/decisions.md).
>
> **Revision 7 (2026-12-15):** production uses an **Azure SQL Database** (free serverless offer) with the Render web service. EF Core retries transient errors; code that opens its own transaction must use `Database.CreateExecutionStrategy()`. See D-44 in [`docs/decisions.md`](docs/decisions.md).
>
> **Revision 8 (2026-12-15):** Data Protection keys are stored in the database (`DataProtectionKeys`), so sign-ins survive restarts. `Seed:StarterBloodBanks=true` fills an empty blood bank directory with curated listings on startup. See D-45 in [`docs/decisions.md`](docs/decisions.md).

---

## 1. What DUG+ONG is

**DUG+ONG** ("Dugtong") is a **Blood Donation Coordination Web Application** for **Metro Manila**.

It connects **people who need blood (Requesters)** with **people who can give blood (Donors)**. Matching uses **blood type compatibility**. Results are sorted by **distance**, closest first.

- **One account, two modes.** Every user has one account and can switch between **Donor mode** and **Requester mode** with a button.
- Every account is **verified by an Admin** before it can donate or request. Users upload a government ID and a blood type proof at registration.
- It is a **web application only**. There is **no mobile app**, and no native or mobile-specific code should be written. The web UI should still be responsive (Bootstrap).
- It **coordinates** donations. It does **not** collect blood, diagnose, assess medical eligibility, perform lab crossmatching, or manage hospital blood inventory.
- It is **not** a medical certificate verification system. Blood type documents are checked by an admin only to confirm the user's identity and declared blood type at sign-up.
- **Public directories.** Anyone can browse the **Blood bank finder**, **Blood drive events** and **Stories** without signing in. Admins manage them. Blood banks, accounts, requests and matching are **Metro Manila** only; blood drive events cover the whole **Philippines**.

Footer disclaimer, shown on all relevant pages:

> **"For coordination only. Always confirm with the hospital or blood bank."**

---

## 2. Technology stack (fixed — do not change)

| Layer | Technology |
|---|---|
| Backend | C# / ASP.NET Core MVC (.NET 11) |
| Frontend | Razor Views, HTML, CSS, JavaScript, Bootstrap |
| Maps (P1) | **Google Maps JavaScript API + Places API (New)** when `Maps:GoogleApiKey` is configured; Leaflet.js + OpenStreetMap tiles as the no-key fallback (see D-25). The blood bank and blood drive pages always use Leaflet (D-30) |
| UI design | "Bayanihan" design system ported from the Figma Make prototype, with palette A (**Clinical Trust**) active and light/dark mode, see [`docs/ui-style-guide.md`](docs/ui-style-guide.md) |
| Location | Browser Geolocation API (with user consent) |
| Database | Microsoft SQL Server (SQL Server LocalDB for development; **Azure SQL Database** in production, with EF Core's retry policy, D-44) |
| ORM | Entity Framework Core |
| DB approach | Code-First with Migrations |
| Auth | ASP.NET Core Identity (already set up — preserve it) |
| File storage | SQL Server `UploadedFiles` table (D-43), served only through authorized actions (admin or owner). Files saved on disk before D-43, and the dev seed samples, are still read from `App_Data/uploads` |
| IDE | Microsoft Visual Studio |
| Version control | Git + GitHub |

**Do NOT introduce:** React, Next.js, Node.js, Python, a separate SPA, a mobile framework, any maps/geocoding API other than Google Maps Platform (D-25), or a custom password/account system. Never commit an API key.

**Do NOT create a new project.** Build on the existing Dugtong ASP.NET Core MVC solution and keep its working Identity configuration.

---

## 3. Architecture

- **MVC** with server-side rendering (Razor Views).
- **Controllers** handle requests and authorization. Keep them thin.
- **Services** hold business logic: matching, compatibility, cooldown, distance, verification, file storage.
- **ViewModels** shape data for screens. Never bind EF entities directly to forms.
- **EF Core** (`ApplicationDbContext`) for all data access.
- **Identity roles** for admin access. A **verified-account policy** for donor/requester actions.
- Follow SOLID principles and standard ASP.NET Core MVC conventions.

```
Users (one account: Donor mode ⇄ Requester mode · Admin)
        │
Presentation  → Razor Views, Bootstrap, JS (Geolocation, Google Maps / Leaflet fallback)
        │
Application   → Controllers · Services · ViewModels · Identity
        │
Data Access   → EF Core · ApplicationDbContext · Migrations
        │
SQL Server / Azure SQL (data + verification files in UploadedFiles)
```

---

## 4. Accounts, modes, and roles

### 4.1 One account, two modes

| Mode | Can do |
|---|---|
| **Donor mode** | Toggle availability, share location, see compatible open requests sorted by distance, accept/decline, view own donation history and cooldown |
| **Requester mode** | Post blood requests (with the hospital's location), see compatible donors sorted by distance, see accepted donors' contact and location, mark donations completed and requests fulfilled, view request history |

- The **mode switch** is a button in the navbar. It is stored on the user (`ActiveMode`) and only changes which dashboard and menu the user sees.
- **Permissions don't depend on the mode.** They depend on **verification** and **ownership**.
- A user can **never respond to their own request**. Their own requests are excluded from their donor list.

### 4.2 Cooldowns

| Side | Limit |
|---|---|
| **Donor** | 3 calendar months after a **completed** donation (from `DonationHistory.DonationDate`). Accepting does **not** start it. |
| **Requester** | **No limit.** A user can post requests at any time, even while their donor side is in cooldown. |

### 4.3 Identity roles

| Role | Who |
|---|---|
| `User` | Every registered account (assigned at registration) |
| `Admin` | Seeded moderators. Verify accounts, manage users, remove spam or invalid requests, view statistics, manage blood banks, blood drives and stories |

---

## 5. Registration & account verification

### 5.1 Required at registration

| Field | Rule |
|---|---|
| Full name | Required, must match the government ID |
| Email | Required, **Gmail address** (`@gmail.com`) |
| Mobile number | Required, PH mobile (`09XXXXXXXXX`) |
| Address | Street/barangay + **City**, chosen from the **17 Metro Manila LGUs** only |
| Blood type | Required (enum) |
| Government ID | Upload, required (JPG/PNG/PDF, ≤ 5 MB) |
| Blood type proof | Upload, required. One of: **Blood donor card**, **Medical certificate**, **Blood type certification** |
| Password | Identity rules |

### 5.2 Verification

1. On registration, an `AccountVerification` row is created with status **Pending**, with its documents attached.
2. An **Admin** reviews the documents. The name must match the ID, and the blood type must match the proof. The admin then **approves** or **rejects** with remarks.
3. **Unverified** users can log in, see their status, and edit/resubmit documents. They **cannot** post requests, accept requests, or appear in matches.
4. Changing **blood type** or **full name** after approval requires a new verification.
5. A user is verified when their **latest** `AccountVerification` is `Approved`.

---

## 6. Blood type compatibility & matchmaking (core feature)

### 6.1 How it works

1. A user in **Requester mode** posts a request for the blood type the patient needs and selects an available Metro Manila blood bank from the directory. The bank's saved location is used; when no pin is saved, the city center is approximate.
2. A user in **Donor mode** **shares their location** (browser GPS with consent). If they don't, their registered city is used as an approximate location.
3. The **system matches** them when the donor's blood is **compatible** with the requested type, not only when the types are identical.
4. Both sides see matches **sorted by distance, closest first**:
   - **Donors** see open requests **where their blood can be given**.
   - **Requesters** see **available donors whose blood is compatible** with their request.

### 6.2 Compatibility table (red blood cell donation)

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

```csharp
public interface IBloodCompatibilityService
{
    IReadOnlyList<BloodType> CanDonateTo(BloodType donor);
    IReadOnlyList<BloodType> CanReceiveFrom(BloodType recipient);
    bool IsCompatible(BloodType donor, BloodType recipient);
}
```

### 6.3 Matching rules

A donor is a **match** for a request only if **all** of these are true:

1. `IsCompatible(donor.BloodType, request.BloodType)` is true.
2. The donor's `IsAvailable` is `true`.
3. The donor is **not in cooldown**. Their last *completed* donation was **3 or more calendar months ago**, or they have no donations.
4. The request `Status` is `Open` or `Matched`, and its `Deadline` has not passed.
5. **Both** the donor and the requester are **verified accounts**.
6. The donor is **not** the requester (no self-matching).

### 6.4 Sorting (distance first)

1. **Distance**, nearest first. Use straight-line (Haversine) km between the donor's location and the request's hospital location.
2. Exact blood type match before other compatible types
3. Urgency: Critical → High → Normal
4. Nearest deadline

A location is either **shared** (GPS/pin) or **approximate** (city centroid). Approximate distances are labeled "approx." Logic lives in `DistanceService`. See [`docs/location-and-distance.md`](docs/location-and-distance.md).

The UI must show **why** a match is compatible and **how far** it is, e.g. *"Your O− blood is compatible with this A+ request · 2.4 km away."* Compatibility shown by the app is **not** a substitute for hospital or blood bank crossmatching.

Logic lives in `DonorMatchingService`, which uses `IBloodCompatibilityService`, `IDonationCooldownService`, and `IDistanceService`.

### 6.5 Location privacy

| Location | Before donor accepts | After donor accepts |
|---|---|---|
| Hospital location (request) | Visible to compatible donors (pin + distance) | Same |
| Donor location | Requester sees **distance (rounded to 0.5 km) and city only** | Requester of **that request** sees the donor's shared location on a map, plus contact |

Enforce this on the server, like contact info.

---

## 7. Donation flow & history

```
Verified user (Requester mode) posts request + hospital pin ──► Status: Open
        │
System shows compatible donors by distance / donors see compatible requests by distance
        │
Donor ACCEPTS ──► DonationResponse = Accepted ──► Request Status: Matched
        │           (donor contact + location now visible to THIS requester only)
        │
Donor DECLINES ──► DonationResponse = Declined (nothing shared)
        │
Donation actually happens at hospital / blood bank
        │
Requester marks donation COMPLETED
        │
DonationHistory record created (saved to database)
DonationResponse = Completed
Donor cooldown starts (3 months from DonationDate)
        │
Requester marks request Fulfilled manually (UI shows "X of Y units completed")
Deadline passes while not fulfilled ──► Status: Expired (applied on read)
```

**Key rule:** a `DonationHistory` row is created **only when a donation is actually completed**. Never create one just because a donor accepted.

### Request statuses
`Open` → `Matched` → `Fulfilled`, or `Expired` (deadline passed), or `Removed` (cancelled by requester / removed by admin).

### Response statuses
`Pending`, `Accepted`, `Declined`, `Completed`, `Cancelled`.

### Expiry
Applied **on read**. Queries filter `Deadline > now`, and the stored status is updated to `Expired` when the request is loaded. No background service in MVP.

---

## 8. Dashboards

| Dashboard | Shows |
|---|---|
| **Donor mode** | Verification status, profile summary, availability toggle, "share my location", cooldown status and next eligible date, compatible open requests by distance, pending/accepted responses, **donation history** |
| **Requester mode** | Verification status, active requests and their status, "X of Y units completed", compatible donors per request by distance, accepted donors with contact + location, **history of requests and received donations** |
| **Admin** | Pending account verifications (with document viewer), user management, request moderation, statistics (users by blood type and city, open/fulfilled/expired requests, completed donations), content management (blood banks, blood drives, stories) |

---

## 9. Data model (EF Core Code-First)

> Full detail in [`docs/database-design.md`](docs/database-design.md). Prefer `DeleteBehavior.Restrict` on history-related FKs.

### ApplicationUser (extends `IdentityUser`)
- `FullName`, `PhoneNumber` (Identity), `AddressLine`, `City` (enum `MetroManilaCity`)
- `ActiveMode` (enum `AccountMode`: `Donor`, `Requester`)
- `Latitude?`, `Longitude?`, `LocationUpdatedAt?` (donor's last shared location)
- `CreatedAt`

### DonorProfile (1:1 with ApplicationUser, created at registration)
- `DonorProfileId` (PK), `UserId` (FK, unique), `BloodType` (enum), `IsAvailable` (bool), `CreatedAt`, `UpdatedAt`

### BloodRequest
- `BloodRequestId` (PK), `RequesterId` (FK → AspNetUsers), `BloodBankId?` (FK → BloodBanks)
- `PatientInitials` (initials only), `BloodType`, `Hospital` (directory snapshot), `City` (enum), `Latitude`, `Longitude`
- `UnitsNeeded`, `Urgency` (`Normal`, `High`, `Critical`), `Deadline`
- `Status` (`Open`, `Matched`, `Fulfilled`, `Expired`, `Removed`), `CreatedAt`

### DonationResponse
- `DonationResponseId` (PK), `DonorProfileId` (FK), `BloodRequestId` (FK), `ResponseStatus`, `ResponseDate`
- Unique index on (`DonorProfileId`, `BloodRequestId`)

### DonationHistory
- `DonationHistoryId` (PK), `DonorProfileId` (FK), `BloodRequestId` (FK, nullable), `DonationDate`, `DonationType`, `Hospital`, `CreatedAt`

### AccountVerification (replaces RequesterVerification)
- `AccountVerificationId` (PK), `UserId` (FK), `AdminId` (FK, nullable), `Status` (`Pending`, `Approved`, `Rejected`), `DeclaredBloodType`, `SubmittedAt`, `DateVerified`, `Remarks`

### VerificationDocument
- `VerificationDocumentId` (PK), `AccountVerificationId` (FK), `DocumentType` (`GovernmentId`, `BloodDonorCard`, `MedicalCertificate`, `BloodTypeCertification`), `StoredFileName`, `OriginalFileName`, `ContentType`, `SizeBytes`, `UploadedAt`

### BloodBank (public directory, admin-managed)
- `BloodBankId` (PK), `Name`, `AddressLine?`, `City` (one of the 17 Metro Manila LGUs), `Latitude?`, `Longitude?` (optional pin pair), `Phone?`, `Hours?`, `CreatedAt`, `UpdatedAt`; requests retain a nullable FK and directory snapshot

### BloodDrive (public directory, admin-managed)
- `BloodDriveId` (PK), `Title`, `Organizer?`, `Venue`, `City` (text), `Latitude`, `Longitude`, `StartsAt`, `EndsAt` (UTC), `Details?`, `CreatedAt`, `UpdatedAt`

### Story (admin-posted)
- `StoryId` (PK), `Title`, `Body`, `PhotoKey?` (a key in `Photos.All`), `IsPublished`, `PublishedAt?`, `CreatedAt`, `UpdatedAt`

---

## 10. Business rules (never break these)

1. Only **verified** accounts can post requests, accept requests, or appear in matches.
2. Every account submits a **government ID** and a **blood type proof** at registration and is reviewed by an Admin.
3. Account addresses, request locations, and public blood bank entries are limited to **Metro Manila**. Blood drives may be anywhere in the **Philippines**.
4. One account can switch between Donor and Requester mode. The mode changes the UI only. Permissions come from verification and ownership.
5. A user can never respond to their own request.
6. Donors who donated within the last **3 calendar months** are excluded from matching, based on the latest completed `DonationHistory.DonationDate`. Requesters have **no** posting limit.
7. Matching uses the **compatibility table** in §6.2, not only identical types. Results are sorted **by distance**.
8. Donor **contact info and exact location** are private until the donor accepts. After that they are visible **only to the requester of that specific request**, enforced on the server.
9. Only the request's requester (or an Admin) can mark a donation completed or a request fulfilled. Fulfilled is **manual**.
10. Expired requests (past deadline) must not appear as open.
11. `DonationHistory` records **only completed donations**.
12. Verification files are stored in the database (`UploadedFiles`), never in `wwwroot`, never committed to Git, and viewable **only by Admins** (and the owner).
13. Location is collected **only with consent** (a button press). The app never tracks in the background.
14. Demo/seed data must be **fake**. No real names, phone numbers, IDs, or patient data in the repo.
15. Footer on relevant pages: **"For coordination only. Always confirm with the hospital or blood bank."**
16. Web app only. No mobile app code.
17. Blood requests must use an available Metro Manila blood bank from the admin-managed directory. The server resolves the bank name, city and coordinates; do not accept arbitrary hospital text or client-supplied request locations.

---

## 11. Folder structure

```
Dugtong/
├── App_Data/uploads/          (git-ignored; legacy files and dev seed samples only)
├── Areas/Identity/
├── Controllers/
│   ├── HomeController.cs
│   ├── DashboardController.cs
│   ├── AccountModeController.cs
│   ├── VerificationController.cs
│   ├── DonorController.cs
│   ├── BloodRequestController.cs
│   ├── DonationResponseController.cs
│   ├── DonationHistoryController.cs
│   ├── AdminController.cs
│   ├── AdminContentController.cs    (admin: blood banks, drives, stories)
│   ├── BloodBanksController.cs      (public)
│   ├── BloodDrivesController.cs     (public, .ics export)
│   ├── StoriesController.cs         (public)
│   └── AlertsController.cs          (in-app alerts page)
├── Authorization/             (verified-account requirement + handlers)
├── Constants/                 (Roles, Policies)
├── Helpers/                   (DisplayFormat, IconHelper, ManilaTime, Photos)
├── Models/
│   ├── ApplicationUser.cs
│   ├── DonorProfile.cs
│   ├── BloodRequest.cs
│   ├── DonationResponse.cs
│   ├── DonationHistory.cs
│   ├── AccountVerification.cs
│   ├── VerificationDocument.cs
│   ├── UploadedFile.cs        (file bytes, D-43)
│   ├── BloodBank.cs
│   ├── BloodDrive.cs
│   ├── Story.cs
│   └── Enums/ (BloodType, RequestStatus, ResponseStatus, Urgency, VerificationStatus,
│               AccountMode, MetroManilaCity, DocumentType)
├── Data/
│   ├── ApplicationDbContext.cs
│   ├── MetroManilaCities.cs   (city centroids + bounds)
│   ├── PhilippinesBounds.cs   (directory coordinate bounds)
│   ├── SeedData.cs, SeedSampleDocument.cs, DemoBloodBankPins.cs  (fake demo data)
│   └── Migrations/            (SQL Server migrations)
├── Services/                  (each service has a matching I<Name>Service interface)
│   ├── BloodCompatibilityService.cs
│   ├── DonorMatchingService.cs
│   ├── DonationCooldownService.cs
│   ├── DistanceService.cs
│   ├── AccountVerificationService.cs
│   ├── AccountModeService.cs
│   ├── DonorProfileService.cs
│   ├── DonorRequestsService.cs
│   ├── BloodRequestService.cs
│   ├── RequestDetailsService.cs
│   ├── DonationResponseService.cs
│   ├── DonationHistoryService.cs
│   ├── DashboardService.cs
│   ├── AdminDashboardService.cs, AdminDonationsService.cs, AdminVerificationQueryService.cs
│   ├── AlertService.cs
│   ├── PublicStatsService.cs
│   ├── FileStorageService.cs
│   ├── BloodBankService.cs
│   ├── BloodDriveService.cs
│   └── StoryService.cs
├── ViewModels/
├── Views/                     (incl. BloodBanks/, BloodDrives/, Stories/, AdminContent/, Alerts/)
├── wwwroot/  (css/site.css design system + per-area sheets, js/location.js, js/map.js, js/directory-map.js, lib/)
├── Dugtong.Tests/             (NUnit: Services/, Controllers/, Integration/, ViewModels/, Helpers/)
├── Program.cs
└── appsettings.json
```

Register services with dependency injection in `Program.cs`.

---

## 12. GitHub milestones

| # | Milestone |
|---|---|
| 01 | Project Initialization and Setup |
| 02 | Database Design and Configuration |
| 03 | Authentication, Registration, and Account Modes |
| 04 | Account Verification (uploads + Admin review) |
| 05 | Donor Profile, Availability, and Location |
| 06 | Blood Request Management |
| 07 | Blood Compatibility, Distance, and Donor Matching |
| 08 | Donation Responses and History |
| 09 | Dashboards (Donor, Requester, Admin) |
| 10 | UI, Maps, Testing, and Quality Assurance |
| 11 | Documentation and Deployment |

---

## 13. Rules for AI agents

- Do not change the tech stack or create a new project.
- Do not remove or replace the existing Identity setup.
- Put business logic in Services, not Controllers or Views.
- Enforce authorization on the server for every action that reads or changes another user's data, including documents, contact info, and location.
- Do not build features outside this document (notifications, SMS, chat, payments, routing/directions, etc.) unless asked.
- Use clear, conventional C# naming and keep commits small and descriptive.
- When unsure about a requirement, ask instead of guessing.
