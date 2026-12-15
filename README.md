# DUG+ONG 🩸

**DUG+ONG** (*"Dugtong"*) is a **blood donation coordination web application** for **Metro Manila**. It connects verified donors with people who need blood using **red blood cell compatibility matching** sorted by **distance, closest first**, alongside public directories for Metro Manila blood banks, nationwide blood drives, and community stories.

> **For coordination only. Always confirm with the hospital or blood bank.**  
> DUG+ONG does not collect blood, provide medical advice, assess medical eligibility, or perform laboratory crossmatching.

> **Demo data vs. public directories:** Seeded accounts (`@dugtong.test`), sample blood requests, and sample uploaded IDs are **fictional**. Public Metro Manila blood-bank entries are added by admins and describe real facilities—always call ahead to confirm hours and availability. A new production database starts with an empty directory (Development seeds the few listings the demo requests use).

---

## Features

- **One account, two modes.** Every user has a single account and switches between **Donor mode** and **Requester mode** from the navbar. Permissions come from account verification and ownership, never mode, and users can never respond to their own requests.
- **Admin-verified accounts.** Registration requires a Metro Manila address (17 LGUs), blood type, a government ID, and a blood type proof (blood donor card, medical certificate, or blood type certification). Admins review documents before an account can post requests, accept requests, or appear in matches.
- **Compatibility matching by distance.** Matches donors and requests using the full red blood cell compatibility table (not exact matches only), ranked by straight-line (Haversine) distance nearest first, then exact match, urgency (`Critical` → `High` → `Normal`), and nearest deadline.
- **Privacy by default.** Location is shared only with explicit consent (never tracked in the background). Donor contact details and exact shared location stay hidden (requesters see only city and distance rounded to 0.5 km) until the donor accepts—and are then visible **only to that request's requester**, enforced on the server.
- **Donation lifecycle & 3-month cooldown.** Completed donations are recorded in `DonationHistory` only when confirmed by the requester, starting a **3-calendar-month donor cooldown**. Requesters have no posting limit.
- **Public discovery.** Browse **Metro Manila Blood Banks** (city filters, optional distance lookup, Leaflet map, directions, and call links), nationwide **Blood Drives** (interactive map and `.ics` calendar export), the interactive **Blood Type Compatibility** guide, and **Community Stories**.
- **Light & dark mode + emergency widget.** Switch between light and dark themes (Clinical Trust palette) or dial **911** / **Philippine Red Cross 143** from the floating bottom-right blood-drop widget.
- **Administration.** Admins review verification queues with an in-app document viewer, manage users, moderate requests, view statistics, and maintain public Blood Banks, Blood Drives, and Stories.

---

## Screenshots

All account workflows below use **fictional `@dugtong.test` demo data and sample placeholder documents**; the Blood Banks directory shows public Metro Manila facility listings.

| | |
|---|---|
| ![Home](docs/screenshots/01-home.png) **Home** — Bayanihan landing page & 3D ambulance hero | ![Metro Manila Blood Banks](docs/screenshots/02-blood-banks.png) **Metro Manila Blood Banks** — directory, city filters & map |
| ![Blood Drives](docs/screenshots/03-blood-drives.png) **Blood Drives** — upcoming drives, map & calendar export | ![Blood Type Compatibility](docs/screenshots/04-compatibility.png) **Blood Type Compatibility** — interactive donor/recipient guide |
| ![Donor Dashboard](docs/screenshots/08-donor-dashboard.png) **Donor Dashboard** — availability, location & cooldown status | ![Nearest Compatible Requests](docs/screenshots/09-nearest-requests.png) **Nearest Compatible Requests** — distance-sorted matches |
| ![Requester Dashboard](docs/screenshots/10-requester-dashboard.png) **Requester Dashboard** — active requests & unit progress | ![Request Details — Owner](docs/screenshots/12-request-details-owner.png) **Request Details (Owner)** — hospital & accepted donor map |
| ![Admin Dashboard](docs/screenshots/14-admin-dashboard.png) **Admin Dashboard** — overview, counts & moderation shortcuts | ![Admin Verification Review](docs/screenshots/15-admin-review.png) **Admin Verification Review** — ID & blood proof viewer |

See **[docs/screenshots/README.md](docs/screenshots/README.md)** for the complete **15-page gallery** (also includes Community Stories, Log in, Create account, Make a request wizard, and Verification status).

---

## Tech Stack

| Layer | Technology |
|---|---|
| Backend | C# / ASP.NET Core MVC (`.NET 11`) |
| Frontend | Razor Views, Bootstrap 5, CSS design tokens (light/dark mode), vanilla JavaScript, Three.js (progressive 3D landing hero) |
| Maps & Location | Leaflet.js + OpenStreetMap tiles (optional Google Maps + Places hospital search via `Maps:GoogleApiKey`), Browser Geolocation API |
| Database & ORM | Microsoft SQL Server (SQL Server LocalDB for development, Azure SQL Database in production), Entity Framework Core (Code-First with Migrations, `Microsoft.EntityFrameworkCore.SqlServer`) |
| Authentication | ASP.NET Core Identity (`User` and `Admin` roles) |
| File Storage | SQL Server `UploadedFiles` table (admin/owner-only access, D-43) |
| Testing | NUnit (`Dugtong.Tests/`, in-memory SQLite + test web host) |

---

## Quick Start

Requires **Windows**, the **.NET 11 SDK**, **SQL Server LocalDB** (installed with Visual Studio's "ASP.NET and web development" workload), and `dotnet-ef` (`dotnet tool install --global dotnet-ef`).

```powershell
git clone <repo-url>
cd Dugtong
dotnet restore
dotnet ef database update                                   # creates the DugtongDb SQL Server database (or Update-Database in Package Manager Console)
dotnet user-secrets set "Seed:AdminPassword" "<fake-dev-password>"
dotnet user-secrets set "Seed:DemoPassword"  "<fake-dev-password>"
dotnet run --launch-profile https                           # https://localhost:7179 (or F5 in Visual Studio)
dotnet test
```

In the `Development` environment, startup seeds roles, `admin@dugtong.test`, and fictional demo accounts, requests, responses, history, blood drives, and stories. Seeding is skipped with a warning if a password secret is not set.

### Demo Logins

Passwords are the values you set in User Secrets above.

| Email | Role / State | What It Shows |
|---|---|---|
| `admin@dugtong.test` | Admin (`Seed:AdminPassword`) | Admin dashboard, verification queue & document review, user/request/content management |
| `donor.oneg@dugtong.test` | Verified · Donor mode | O− universal donor, shared location, accepted response |
| `donor.abpos@dugtong.test` | Verified · Requester mode | Owns a `Matched` request with an accepted donor's contact & location |
| `donor.apos@dugtong.test` | Verified · Requester mode | Donor cooldown (donated 1 month ago) while still owning an open request |
| `donor.pending@dugtong.test` | Pending verification | Pending verification status page & appears in the admin queue |
| `donor.rejected@dugtong.test` | Rejected verification | Admin rejection remarks & document resubmission flow |

See [docs/setup-guide.md](docs/setup-guide.md) for the full demo account list, configuration keys (`Storage:UploadRoot`, `Maps:GoogleApiKey`, `Maps:TileUrl`), and troubleshooting.

---

## Roles & Modes

| Role / Mode | Capabilities |
|---|---|
| **Donor mode** | Toggle availability, share location with consent, browse compatible open requests sorted by distance, accept or decline requests, track donation history and 3-month cooldown |
| **Requester mode** | Post blood requests at a blood bank chosen from the Metro Manila directory, browse nearby compatible donors, view accepted donors' contact details and location, mark donations completed, mark requests fulfilled |
| **Admin** | Review and approve/reject account verifications (government ID + blood type proof), manage users, moderate requests, view statistics, and manage public Blood Banks, Blood Drives, and Stories |

---

## Documentation

| Document | Description |
|---|---|
| [AGENTS.md](AGENTS.md) | Project source of truth, architecture, and business rules |
| [docs/idea.md](docs/idea.md) | Problem statement, concept, and scope boundaries |
| [docs/prd.md](docs/prd.md) | Product requirements and acceptance criteria |
| [docs/system-design.md](docs/system-design.md) | MVC architecture, services, and state flows |
| [docs/database-design.md](docs/database-design.md) | EF Core Code-First schema, enums, and constraints |
| [docs/blood-compatibility.md](docs/blood-compatibility.md) | Red blood cell compatibility matrix, cooldown, and matching logic |
| [docs/location-and-distance.md](docs/location-and-distance.md) | Geolocation, Haversine distance, Metro Manila bounds, and privacy |
| [docs/security-and-privacy.md](docs/security-and-privacy.md) | Authorization matrix, document storage, and privacy controls |
| [docs/decisions.md](docs/decisions.md) | Recorded product and technical decisions |
| [docs/setup-guide.md](docs/setup-guide.md) | Local setup, User Secrets, demo accounts, and troubleshooting |
| [docs/google-maps-setup.md](docs/google-maps-setup.md) | Optional Google Maps & Places hospital search setup |
| [docs/ui-style-guide.md](docs/ui-style-guide.md) | Clinical Trust design tokens, dark mode, and Razor UI components |
| [docs/testing-plan.md](docs/testing-plan.md) | Automated and manual testing strategy |
| [docs/screenshots/README.md](docs/screenshots/README.md) | Complete 15-page screenshot gallery |
| [docs/README.md](docs/README.md) | Index of all project documentation |

---

## Project

**2nd Year BSCS · Application Development · Polytechnic University of the Philippines – Manila**

Verification uploads are stored in the database (`UploadedFiles` table) and are accessible only to Admins and the document owner. All demo accounts, requests, and sample IDs are fictional; public blood-bank entries are facility listings and should be confirmed by phone.

## License

Released under the [MIT License](LICENSE). Third-party libraries in `wwwroot/lib/` keep their own licenses.

**For coordination only. Always confirm with the hospital or blood bank.**
