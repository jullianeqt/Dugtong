# DUG+ONG — Decision Log

Product decisions answered by the team. When a decision changes, add a new entry. Don't rewrite old ones.

---

## 2026-11-24 — Open questions answered (Revision 2)

| # | Question | Decision |
|---|---|---|
| Q1 | Can one account be both Donor and Requester? | **Yes.** One account with a **switch button** between Donor mode and Requester mode. The **donor side** has a 3-month cooldown that starts only when a donation is **completed**. The **requester side** has **no limit**. A user can request at any time. |
| Q2 | What does a requester submit for verification? | Nothing extra as a requester. **Every account** is verified once at registration. Required: **name, Gmail, mobile number, address (Metro Manila only), government ID, and blood type proof** (blood donor card, medical certificate, or blood type certification). An admin reviews and approves or rejects. |
| Q3 | Should requests auto-become Fulfilled? | **No.** The requester marks it manually. The UI shows "X of Y units completed". |
| Q4 | How is expiry applied? | **On read** in queries, plus a status update when the request is loaded. No background service in MVP. |
| Q5 | Is the cooldown the same for all donation types? | **Yes.** 3 calendar months for all types in MVP. |
| Q6 | (New) Location | Donors and requesters **share location**. Matches are sorted **by distance, closest first**. |

## Defaults chosen to implement the answers

These follow from the answers above. Change them here if the team disagrees.

| # | Topic | Default | Why |
|---|---|---|---|
| D-1 | Identity roles | `User` (everyone) + `Admin`. The mode is a field (`ActiveMode`), not a role. | Switching modes shouldn't require re-login or role changes |
| D-2 | Does mode affect permissions? | **No.** Mode only changes the UI. Verification and ownership decide permissions. | Simpler and safer |
| D-3 | Self-matching | A user can't accept their own request | Prevents fake "completed" donations |
| D-4 | Unverified users | Can log in, see status, and resubmit. Can't request, donate, or appear in matches. | Matches Q2 |
| D-5 | Blood type / name change after approval | Triggers re-verification | Keeps verification meaningful |
| D-6 | "Gmail" | Email must end in `@gmail.com` | Taken literally from Q2. Relax to any email if the team prefers. |
| D-7 | Metro Manila limit | City dropdown of the **17 LGUs**. Shared GPS/pins must fall inside the Metro Manila bounding box. | Matches Q2 |
| D-8 | How location is captured | Browser **Geolocation API** ("Use my current location" button) **or** clicking a pin on a **Leaflet/OpenStreetMap** map. No paid geocoding API. | Free, no new server dependencies, fits the stack |
| D-9 | If a donor never shares location | Use their **city centroid** and label the distance "approx." | Everyone still gets sorted |
| D-10 | What the requester sees of the donor's location | **Before accept:** distance (rounded to 0.5 km) + city. **After accept:** donor's shared pin on a map + contact. | Same consent rule as contact info. A home location is sensitive. |
| D-11 | Distance method | Straight-line (Haversine) km. No road routing. | No external API needed |
| D-12 | Sort order | Distance → exact type → urgency → deadline | Q6 asked for distance first |
| D-13 | Upload limits | JPG/PNG/PDF, ≤ 5 MB each, stored in `App_Data/uploads` with random names, git-ignored | Privacy and safety |
| D-14 | Request status `Removed` | Adopted (requester cancel / admin removal, soft delete) | Keeps history intact |

## Superseded

- Revision 1's **"Requester" and "Donor" Identity roles** and **requester-only verification** were replaced by D-1 and Q2.
- Revision 1's **"same city first"** sort was replaced by **distance first** (D-12).
- Revision 1 listed **maps** as out of scope. Maps are now **in scope** for location sharing (P1).

## 2026-11-25 — Implementation decisions (added during build, see #49)

New entries. The ones above are unchanged.

| # | Topic | Decision | Why |
|---|---|---|---|
| D-15 | Where donor contact is disclosed | Only `IDonationResponseService.GetAcceptedDonorsAsync`, which checks owner/admin itself. Details pages come from `IRequestDetailsService`. | One auditable place, enforced on the server |
| D-16 | Who can open request details | Owner, admin, a donor the request is currently compatible with, or a donor with an Accepted/Completed response to it (so they can always cancel). Everyone else gets 404. Only owner/admin see donor lists. | Donors need the hospital pin and their own match before accepting |
| D-17 | Removal reason (superseded) | ~~`Removed` stores no reason.~~ Superseded: an **admin** removal now requires a reason (1-500 chars) and records `RemovalReason`, `RemovedById` (admin) and `RemovedAt` (UTC). A **requester cancel** stores none of the three (all null), which also tells the two kinds of removal apart. The owner sees the reason on the details page, never the admin's identity | Moderation needs an audit trail, and owners deserve an explanation. Soft delete still preserves history |
| D-18 | Time zone | **Every stored timestamp is UTC** (`TimeProvider.GetUtcNow()`), including request `Deadline` and `CreatedAt`, and is displayed in Manila time as "(PH time)". The request form takes Manila time and is converted on save and on edit (`ManilaTime`). The donor cooldown and `DonationHistory.DonationDate` use the **Manila calendar date**. | One convention removes 8-hour errors in expiry and matching. Manila is UTC+8 with no DST |
| D-19 | Admin statistics | `IAdminDashboardService` (separate from `IDashboardService`). Counts use the **effective** status (past-deadline Open/Matched counted as Expired) and save nothing. | Admin pages stay read-only |
| D-20 | Admin lock | Admins can lock/unlock users through Identity lockout and never lock themselves or another admin. ~~Admins never delete users.~~ The no-delete part is superseded by D-39 | Moderation without data loss |
| D-21 | Seed configuration | `Seed:AdminPassword` and `Seed:DemoPassword` (User Secrets), Development only, **no fallback password**. Demo accounts use `@dugtong.test`. | No default credentials in the repo |
| D-22 | Config keys | `Storage:UploadRoot`, `Storage:MaxFileBytes`, `Maps:TileUrl`. | Documented in [setup-guide.md](setup-guide.md) |
| D-23 | Unverified users | Redirected to `/Verification` with a message (not a raw 403) when they hit a `VerifiedAccount` action. A name or blood type change creates an empty Pending submission to complete at `/Verification/Attach`. | Friendlier, consistent with D-4 and D-5 |
| D-24 | Requester's "Compatible donors nearby" | Excludes donors whose response to **that request** is `Declined`, `Accepted` or `Completed` (SQL `NOT EXISTS`). `Cancelled` or no response still lists. Other requests are unaffected. The requester dashboard's nearest-donor distance uses the same method. | A donor who said no is not available for it. Accepted/completed donors already show under Accepted donors, so listing them twice is confusing |

## 2026-12-11 — Maps provider

| # | Topic | Decision | Why |
|---|---|---|---|
| D-25 | Maps and hospital search | **Google Maps Platform** (Maps JavaScript API + Places API (New)) when `Maps:GoogleApiKey` is set; **Leaflet + OpenStreetMap stays as the fallback** when it is empty, so pin picking and maps keep working in dev and tests. Hospital discovery (the hospital search on the request form) needs Google and shows a "not set up" state without a key, never sample data. All Google calls run in the browser with a key restricted by website and API; the server never calls Google. List searches request Pro fields only; phone/hours load on demand. Server-side matching and distance (D-11, D-12) are unchanged. Amends D-8 ("no paid geocoding API"). Setup: [google-maps-setup.md](google-maps-setup.md) | Requested by the user: real nearby hospitals instead of hardcoded lists, with a free fallback |

## 2026-12-12 — Hospital finder data

| # | Topic | Decision | Why |
|---|---|---|---|
| D-26 | Hospital finder (`/Hospitals`) (superseded) | ~~Always **Leaflet + OpenStreetMap**, even when a Google key is set (`ViewData["ForceLeaflet"]`). Places come from a committed OpenStreetMap extract of hospitals and blood banks inside the Metro Manila box (`wwwroot/data/hospitals-metro-manila.json`, about 300 rows, rebuilt with `tools/Update-HospitalData.ps1` from an Overpass endpoint) and are searched in the browser. The map can't pan outside Metro Manila, and zooming out stops where the box fits, so tiles load only for Metro Manila and a margin around it. Amends D-25 for `/Hospitals` only; the request form keeps Google with a key. Rejected: live Overpass queries (a new runtime API with unreliable public servers) and a whole-Philippines list (about 2,000 rows, 164 KB, and a country-wide map: heavier, and outside the Metro Manila scope of rule 3).~~ Superseded by D-31: the finder, its data file and the update script are removed. Blood banks now come from the admin-managed directory (D-27) | Requested by the user: the page should work without a key, render only Metro Manila so it stays light, and drop the "not set up" text. Data © OpenStreetMap contributors, ODbL 1.0 |

## 2026-12-12 — Public directories (Revision 3)

New entries. The ones above are unchanged except where marked superseded.

| # | Topic | Decision | Why |
|---|---|---|---|
| D-27 | Blood banks and blood drives | Public **Blood bank finder** (`/BloodBanks`) and **Blood drive events** (`/BloodDrives`), covering the whole **Philippines**. Accounts, addresses, requests and matching stay Metro Manila (rule 3 unchanged). Admins add, edit and delete entries under `/Admin/BloodBanks` and `/Admin/BloodDrives`; coordinates must be inside the Philippine bounds, checked on the server. The list starts with 4 blood banks from the old OpenStreetMap extract, inserted by the `AddDirectories` migration (© OpenStreetMap contributors, ODbL 1.0). Hours and phone numbers of real places are never invented: they stay empty until an admin enters them | Requested by the user: one directory for the whole country, kept up to date by admins |
| D-28 | Blood drive calendar | Each drive has an **Add to calendar** link that downloads an `.ics` file with one event (`/BloodDrives/{id}/calendar.ics`). No RSVP, no sign-in, and nothing is stored about the visitor. The public list shows only drives that haven't ended | Works with any calendar app and collects no personal data |
| D-29 | Stories | Admins post stories (`/Admin/Stories`): a title, a short text and an optional photo chosen from the site's credited photos (`Helpers/Photos.cs`), so every photo is listed on Photo credits. No uploads. Only published stories appear on `/Stories`, newest first. Demo stories (and demo drives) are fictional and seeded in Development only | No real people's data (rule 14) and no unlicensed images |
| D-30 | Directory maps | The blood bank and blood drive maps always use **Leaflet + OpenStreetMap**, even when a Google key is set (`ViewData["ForceLeaflet"]`), and are limited to the Philippine bounds (lat 4.5–21.2, lng 116.0–127.0). Pin kinds `bloodbank` and `drive`. Amends D-25 for these pages | Public pages work without a key and add no Google billing |
| D-31 | Hospitals finder removed | `/Hospitals`, `wwwroot/data/hospitals-metro-manila.json` and `tools/Update-HospitalData.ps1` are removed; **Blood banks** replaces the finder in the nav and footer. The request-form prefill (`/BloodRequest/Create?hospital=&lat=&lng=&city=`) is dropped with it. The request form's Google hospital search (`_HospitalSearch`, D-25) stays. Supersedes D-26 | Requested by the user: the admin-managed directory replaces a static Metro Manila extract |
| D-32 | Metro Manila blood banks | `/BloodBanks` lists only Metro Manila LGUs. Banks can be listed by address without a map pin; any pin must be within the existing Metro Manila bounds. Existing out-of-scope entries stay available for admins to correct or remove. Blood drives continue to cover the Philippines. Amends D-27 and D-30 for blood banks only | Use the supplied Metro Manila directory without guessing coordinates |

## 2026-12-12 — Request hospital selection

| # | Topic | Decision | Why |
|---|---|---|---|
| D-33 | Hospital on a blood request | Requesters must type and select a blood bank from the admin-managed Metro Manila blood bank directory. The server resolves the selected bank and stores a nullable `BloodBankId` link plus a name, city and coordinate snapshot; arbitrary hospital names or client-supplied coordinates are rejected. The map previews that bank's pin. If the directory has no pin, the map shows the bank's city center as approximate. Existing Development demo requests are backfilled to directory banks; unmatched non-demo legacy requests remain visible as unlinked in admin moderation. Supersedes the request-form hospital search and manual pin selection in D-25 and D-31; map providers are unchanged | Keep request locations tied to an available, maintained blood bank record |

## 2026-12-13 — Request lifecycle and account fixes

| # | Topic | Decision | Why |
|---|---|---|---|
| D-34 | Fulfilling a request | A request can be marked **Fulfilled** from `Open`, `Matched` **or `Expired`**, but only when no donor is still `Accepted`: each accepted donor must first be marked completed or have their acceptance cancelled. Pending responses are cancelled with it | Fulfilling with an accepted donor outstanding meant their donation could never be recorded (no history, no cooldown) and their contact stayed visible. Units can arrive after the deadline |
| D-35 | Cancelling a request | The requester can cancel a `Matched` request as well as an `Open` one. Pending and Accepted responses are cancelled (contact hidden again); Completed ones and their history stay | A requester had no way to withdraw a request once a donor accepted |
| D-36 | Cooldown on completion | Marking a donation completed is refused if the donor already has a recorded donation less than 3 calendar months before or after the new date | Cooldown was only checked on accept, so a donor who accepted several requests could have two donations recorded inside 3 months (rule 6) |
| D-37 | Admin lock | Locking an account also changes its security stamp (sessions end within a minute) and removes the user from matching on both sides. Temporary lockouts from failed sign-ins don't hide anyone | A lock previously only blocked the next sign-in |
| D-38 | Gmail addresses | Emails are stored in lower case and the domain is matched in any case. `+` aliases are refused, and an address that differs from an existing one only by dots is treated as a duplicate | Gmail ignores dots and `+suffix`, so one inbox could register several accounts |
| D-39 | Admin account deletion | Admins can delete a non-admin account other than their own. Deletion **anonymizes** instead of removing the row: name becomes "Deleted user", email/username become a `deleted-{id}@deleted.invalid` placeholder (the real email can register again), phone, address, location, password, logins and claims are cleared, verification submissions and their uploaded files are deleted, the login is locked for good and `DeletedAt` is set. Open/Matched requests are Removed with an audit reason; the user's Pending/Accepted responses are Cancelled (a Matched request with no other accepted donor reopens). Completed donations, history and past requests stay. Deleted accounts are hidden from the Users list and statistics and cannot be unlocked | Requested by the user. Anonymizing keeps other people's donation and request history intact (rule 11, `Restrict` FKs) while removing the person's data |
| D-40 | Admin password reset | Passwords are one-way hashes, so nobody (admins included) can view a user's password. An admin can instead **reset** it: the app generates a random 14-character temporary password, shows it once to the admin (rendered directly, never stored readable, put in TempData or a URL, page sent `no-store`), and changes the security stamp so old sessions end. Not allowed for self, other admins or deleted accounts. The user should change it under Password &amp; security | Requested for users who forgot their password. The app has no email sender, so a reset link cannot be mailed |

## 2026-12-15 — Database engine

| # | Topic | Decision | Why |
|---|---|---|---|
| D-41 | SQL Server | The database is **Microsoft SQL Server** via `Microsoft.EntityFrameworkCore.SqlServer`, replacing PostgreSQL/Npgsql. Development uses SQL Server LocalDB (`DugtongDb`). The PostgreSQL migrations and the older archived SQL Server migrations are replaced by one fresh migration, `InitialSqlServer`, matching the current model. Production reads `ConnectionStrings__DefaultConnection`; the Render `DATABASE_URL` conversion is removed. Tests still use in-memory SQLite. | The team develops with Visual Studio, SSMS and SQL Server LocalDB. A fresh migration avoids replaying provider-specific PostgreSQL column types. |
| D-42 | Test framework | The suite uses **NUnit** (constraint model, `Assert.That`) instead of xUnit. Each test gets a new class instance (`FixtureLifeCycle(InstancePerTestCase)`), test classes run in parallel (`ParallelScope.Fixtures`), and each HTTP test class owns one `DugtongWebFactory` created in `[OneTimeSetUp]`. `AssertEx` covers assertions that return a value (`Single`, `IsType`). | Team preference; the settings keep xUnit's per-test isolation and per-class parallelism. |
| D-43 | Upload storage | Verification uploads are stored in the database, in an `UploadedFiles` table keyed by the same stored name `VerificationDocument.StoredFileName` holds (`yyyy/MM/{guid}.{ext}`), instead of on disk under `App_Data/uploads`. `FileStorageService` keeps the same validation (extension, magic bytes, 5 MB) and opens its own database scope per call, so each save commits on its own and callers keep their save-first, delete-on-failure clean-up. Reads fall back to the old upload folder, so files saved before this change and the dev seed samples still open. Supersedes the storage part of D-13. | Render's free web service has a temporary disk that is wiped on every deploy and every wake-up, so uploaded IDs vanished before an admin could review them. Files are at most 5 MB and few, so they fit easily in the database, and they get its backups for free. |
| D-44 | Production database | Production uses an **Azure SQL Database** on Microsoft's free serverless offer (Southeast Asia, auto-pause, "auto-pause until next month" when the free limit is reached), with the Docker web service on Render. The app reads `ConnectionStrings__DefaultConnection` (`Encrypt=True`, `Connection Timeout=60`); the firewall allows only Render's outbound IPs and the developer's IP. `UseSqlServer` enables `EnableRetryOnFailure` (6 retries, up to 30 s), so code that opens its own transaction (registration) runs it through `Database.CreateExecutionStrategy()`. Migrations are applied on startup. Development stays on SQL Server LocalDB. | Render has no managed SQL Server, and the free Azure offer costs nothing. Retries cover the error a paused serverless database returns while it resumes. |
| D-45 | Data Protection keys and starter directory | **Keys:** the ASP.NET Core Data Protection keys (sign-in cookies, antiforgery tokens) are stored in a `DataProtectionKeys` table through `PersistKeysToDbContext<ApplicationDbContext>` (`Microsoft.AspNetCore.DataProtection.EntityFrameworkCore`), with the application name fixed to `Dugtong`. `DataProtection:KeyPath` still overrides this with a folder. **Starter directory:** with `Seed:StarterBloodBanks=true`, startup fills an **empty** blood bank directory with the 11 curated Metro Manila listings in `DemoBloodBankPins`; once any listing exists it does nothing, so admin edits and deletions stay. `render.yaml` turns it on. **Admin:** still created from `Seed:AdminPassword`; without it and without any admin, startup logs a warning. | Render's disk is wiped on every restart, so file-stored keys signed everyone out. A fresh deployment had an empty directory, so no request could be posted until an admin typed in every listing. The listings are public facilities already curated for Development, not personal data, so rule 14 does not apply. |
