# DUG+ONG — Roadmap & Milestones

These match the GitHub milestones in AGENTS.md §11. Each bullet is a suggested GitHub issue.

Status key: ✅ done · 🟡 in progress · ⬜ not started (as of 2026-11-24)

---

### 01 · Project Initialization and Setup ✅
- ✅ Create the ASP.NET Core MVC project with Individual Accounts (Identity)
- ✅ Connect LocalDB (`DugOngDB`)
- ✅ Git + GitHub repo, `.gitignore`
- ⬜ Add `AGENTS.md`, `README.md`, `/docs`

### 02 · Database Design and Configuration ⬜
- Create `ApplicationUser : IdentityUser` with `FullName`. Switch `Program.cs`, `ApplicationDbContext`, `_LoginPartial`.
- Create the enums: `BloodType`, `Urgency`, `RequestStatus`, `ResponseStatus`, `VerificationStatus`
- Create the models: `DonorProfile`, `BloodRequest`, `DonationResponse`, `DonationHistory`, `RequesterVerification`
- `OnModelCreating`: relationships, unique indexes, `Restrict` deletes, check constraint
- `Add-Migration InitialBloodDonationSchema` + `Update-Database`
- **Done when:** the DB has all tables, keys, and indexes from `database-design.md`

### 03 · Authentication and Role Management ⬜
- `.AddRoles<IdentityRole>()`, seed roles + fake admin
- Scaffold the Register page: add `FullName` + a role choice (Donor/Requester only)
- `RequireConfirmedAccount = false` (dev)
- `DashboardController` role redirect, role-aware navbar
- **Done when:** each role logs in and lands on its own (placeholder) dashboard

### 04 · Donor Profile Management ⬜
- `IDonorProfileService`, `DonorController` create/edit profile, `DonorProfileViewModel`
- Availability toggle
- Redirect donors with no profile
- **Done when:** a donor can create/edit their profile and toggle availability

### 05 · Blood Request Management ⬜
- `IRequesterVerificationService.IsVerifiedAsync` (stub returns the latest status)
- `IBloodRequestService` create/edit/cancel/fulfil, ownership checks, expiry-on-read
- `BloodRequestController` + views, `BloodRequestViewModel` with initials/deadline validation
- **Done when:** a verified requester can manage requests and an unverified one cannot post

### 06 · Blood Compatibility, Donor Matching and Availability ⬜
- `BloodCompatibilityService` + **64-pair unit tests**
- `DonationCooldownService` + `TimeProvider` + tests
- `DonorMatchingService`: SQL-side filters, sorting, explanation text
- Donor "Where your blood is needed" page, requester "Compatible donors" section
- Public `/Home/Compatibility` chart
- **Done when:** integration tests I1–I9 pass

### 07 · Donation Responses and History ⬜
- `IDonationResponseService`: accept/decline/cancel/complete, transactions
- Request status Open ↔ Matched transitions
- Contact disclosure on request details (ownership-checked projection)
- `DonationHistoryController` lists
- **Done when:** integration tests I10–I17 pass

### 08 · Dashboards (Donor, Requester) ⬜
- `IDashboardService`, `DonorDashboardViewModel`, `RequesterDashboardViewModel`
- Cooldown/next-eligible display, history tables, counts
- **Done when:** the dashboards show every item in AGENTS.md §7

### 09 · Requester Verification and Admin Dashboard ⬜
- Requester submit/resubmit verification
- Admin: verifications approve/reject, users list + lock/unlock, request moderation (Removed), stats
- **Done when:** the acceptance script steps 1 and 12 pass

### 10 · UI, Testing, and Quality Assurance ⬜
- Bootstrap polish, badges, empty states, TempData alerts, disclaimer footer partial
- Responsive check (375/768/1280)
- Full manual checklist in `testing-plan.md`
- Fix bugs and confirm seed data is fake
- **Done when:** the full acceptance script passes on a fresh DB

### 11 · Documentation and Deployment ⬜
- Update the docs to match the final code, add screenshots (fake data)
- Optional demo deployment (IIS / Azure App Service + Azure SQL)
- Final presentation

---

## Future ideas (out of scope unless asked)

Email/SMS notifications · map view and distance sorting · donor reminders when cooldown ends · blood bank directory · request sharing link · Filipino-language UI · data export for users (RA 10173).
