# DUG+ONG — Roadmap & Milestones (Revision 2)

Matches AGENTS.md §12. Each bullet is a suggested GitHub issue.

Status key: ✅ done · 🟡 in progress · ⬜ not started (as of 2026-11-25)

All feature milestones (01-10) are merged to `main` with 543 automated tests, QA sign-off (#57) and updated docs (#49). Release v1.0.0 (#50) is tagged with the presentation. The database is SQL Server (D-41); a hosted deployment needs an external SQL Server and persistent upload storage (#58, see [deployment.md](deployment.md)).

---

### 01 · Project Initialization and Setup ✅
- ✅ ASP.NET Core MVC project with Individual Accounts (Identity)
- ✅ Local database (SQL Server LocalDB; PostgreSQL briefly for the Render preview, back to SQL Server since D-41; Azure SQL Database in production since D-44)
- ✅ Git + GitHub repo
- ✅ `AGENTS.md`, `README.md`, `/docs` (Revision 2; refreshed to match the code in #49)
- ✅ `App_Data/uploads/` is in `.gitignore`

### 02 · Database Design and Configuration ✅
- `ApplicationUser` (FullName, AddressLine, City, ActiveMode, Latitude/Longitude, LocationUpdatedAt, CreatedAt). Switch `Program.cs`, DbContext, `_LoginPartial`.
- Enums: BloodType, Urgency, RequestStatus (+Removed), ResponseStatus, VerificationStatus, AccountMode, DocumentType, MetroManilaCity
- Models: DonorProfile, AccountVerification, VerificationDocument, BloodRequest, DonationResponse, DonationHistory
- `OnModelCreating`: precision, indexes, `Restrict`, check constraint
- `Add-Migration InitialBloodDonationSchema` + `Update-Database`
- **Done when:** schema matches `database-design.md`

### 03 · Authentication, Registration, and Account Modes ✅
- `.AddRoles<IdentityRole>()`. Seed `User`/`Admin` + fake admin.
- Scaffold + extend **Register**: all fields, Gmail/mobile/city validation, privacy consent, multipart form
- `FileStorageService` (validation, GUID names, App_Data)
- Registration transaction: user + DonorProfile + Pending verification + docs
- `AccountModeController` + navbar switch + mode badge
- `DashboardController` redirect by mode
- **Done when:** a user can register with documents, log in, and switch modes

### 04 · Account Verification ✅
- `AccountVerificationService` (IsVerified, approve, reject, resubmit, re-verify on blood type/name change)
- `VerifiedAccount` authorization policy + handler
- User: `/Verification` status + resubmit + own document streaming
- Admin: queue, review page with document viewer, approve/reject
- **Done when:** unverified users are blocked server-side and admins can approve

### 05 · Donor Profile, Availability, and Location ✅
- Availability toggle
- `location.js` (Geolocation), `POST /Donor/Location`, Clear
- `DistanceService`: Haversine, `MetroManilaCities` centroids, bounds check
- Profile edit (address/city/mobile)
- **Done when:** a donor can share/clear their location and outside locations are rejected

### 06 · Blood Request Management ✅
- `BloodRequestService`: create (verified, no limit), edit, cancel → Removed, fulfil (manual), expiry on read, X of Y units
- Create form: "use my location" (P0) + Leaflet pin picker (P1), city-centroid fallback
- **Done when:** verified users can manage requests with a location

### 07 · Blood Compatibility, Distance, and Donor Matching ✅
- `BloodCompatibilityService` + 64-pair tests
- `DonationCooldownService` + tests
- `DonorMatchingService`: SQL filters (incl. both verified, no self) → distance sort → explanation
- Donor "Nearest requests" page with max-distance filter
- Requester "Compatible donors nearby" (rounded, no contact; hides donors who declined, accepted or completed that request)
- **Done when:** integration tests I10–I17 pass

### 08 · Donation Responses and History ✅
- Accept/decline/cancel/complete with guards and transactions
- Disclosure: contact + donor pin on request details (owner or admin only), via `IDonationResponseService.GetAcceptedDonorsAsync`; the page is built by `IRequestDetailsService`
- History pages
- **Done when:** integration tests I18–I24 pass

### 09 · Dashboards (Donor, Requester, Admin) ✅
- `DashboardService` (donor + requester ViewModels) and `AdminDashboardService` (stats, user list, lock/unlock)
- Admin: users (filter/lock), request moderation, stats by blood type/city/status
- **Done when:** the dashboards show everything in AGENTS.md §8

### 10 · UI, Maps, Testing, and Quality Assurance 🟡
- Leaflet maps: request details (hospital + accepted donors), optional donor map view
- Bootstrap polish, badges, empty states, alerts, disclaimer
- Full manual checklist + responsive check
- **Done when:** the acceptance script passes on a fresh DB
- **Status:** Done. The acceptance script passed on a fresh SQL Server LocalDB (#57), before the move to PostgreSQL. The suite now has 806 automated tests (as of 2026-12-15).

### 11 · Documentation and Deployment 🟡 (deployment optional)
- ✅ Update docs to match the code, add screenshots (fake data) (#49)
- 🟡 Deployment (#58): Render web service + Azure SQL Database (free offer, D-44). Uploads (D-43) and sign-in keys (D-45) are in the database, and startup fills the empty blood bank directory with curated listings. Still to do on the live site: set `Seed__AdminPassword` in the Render dashboard to create the first admin ([deployment.md](deployment.md))
- ✅ Presentation (include the RA 10173 privacy notes) and release v1.0.0 (#50)

---

## Still out of scope

Email/SMS/push notifications · chat · turn-by-turn directions/travel time · areas outside Metro Manila · mobile apps · payments.
