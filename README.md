# DUG+ONG 🩸

**DUG+ONG** ("Dugtong") is a blood donation coordination web app for **Metro Manila**. It connects people who **need blood** with people who **can give it**, matching by **blood type compatibility** and showing the **closest** first.

> **For coordination only. Always confirm with the hospital or blood bank.**

## Features

- **One account, two modes.** Switch between Donor and Requester mode with one button.
- **Verified accounts.** Every user uploads a government ID and a blood type proof, and an admin approves it.
- **Compatibility matching.** An A+ request reaches O−, O+, A−, and A+ donors, not just A+. Each match explains why.
- **Nearest first.** Donors share their location and requesters pin the hospital. Matches are sorted by distance.
- **Private contact and location.** Shown only after the donor accepts, and only to that requester.
- **Automatic 3-month donor cooldown** after a completed donation. No limit on requests.
- **Dashboards** for each mode and for admins, including donation history.

## Tech stack

ASP.NET Core MVC (.NET 11) · Razor + Bootstrap · Entity Framework Core (Code-First) · SQL Server LocalDB · ASP.NET Core Identity · Browser Geolocation + Leaflet/OpenStreetMap

## Screenshots

All screenshots use fake seed data (`@dugtong.test` demo accounts and "SAMPLE ID - NOT REAL" documents).

| | |
|---|---|
| ![Home](docs/screenshots/01-home.png) **Home** | ![Register](docs/screenshots/02-register.png) **Register** (with ID and blood type proof uploads) |
| ![Donor dashboard](docs/screenshots/08-donor-dashboard.png) **Donor dashboard** | ![Nearest requests](docs/screenshots/09-nearest-requests.png) **Nearest requests**, sorted by distance, with the reason each one is compatible |
| ![Request details](docs/screenshots/11-request-details-owner.png) **Request details (owner)**: accepted donor contact and map | ![Requester dashboard](docs/screenshots/10-requester-dashboard.png) **Requester dashboard** |
| ![Verification pending](docs/screenshots/04-verification-pending.png) **Verification pending** | ![Admin review](docs/screenshots/07-admin-review.png) **Admin review** with the document viewer |
| ![Admin dashboard](docs/screenshots/05-admin-dashboard.png) **Admin dashboard** | ![Compatibility](docs/screenshots/03-compatibility.png) **Compatibility chart** |

More are listed in [docs/screenshots/README.md](docs/screenshots/README.md).

## Quick start

Requires Windows, the .NET 11 SDK, SQL Server LocalDB and `dotnet-ef` (`dotnet tool install --global dotnet-ef`).

```powershell
git clone <repo-url>
cd Dugtong
dotnet ef database update                                   # or Update-Database in Package Manager Console
dotnet user-secrets set "Seed:AdminPassword" "<fake-dev-password>"
dotnet user-secrets set "Seed:DemoPassword"  "<fake-dev-password>"
dotnet run --launch-profile https                           # https://localhost:7179, or F5 in Visual Studio
dotnet test                                                 # 518 tests
```

In the Development environment the app seeds the roles, an admin and demo accounts. Seeding is skipped (with a log warning) if a password key is not set.

| Demo login (password = the one you set in User Secrets) | What it shows |
|---|---|
| `admin@dugtong.test` (`Seed:AdminPassword`) | Admin dashboard, verification queue, user and request moderation |
| `donor.oneg@dugtong.test` | Donor mode, O−, shared location, accepted response |
| `donor.abpos@dugtong.test` | Requester mode, owns a Matched request with an accepted donor |
| `donor.apos@dugtong.test` | Donor cooldown (donated 1 month ago) and an open request |
| `donor.pending@dugtong.test` / `donor.rejected@dugtong.test` | Pending and Rejected verification |

The full list of demo accounts, configuration keys (`Storage:UploadRoot`, `Maps:GoogleApiKey`, `Maps:TileUrl`, ...) and troubleshooting are in [docs/setup-guide.md](docs/setup-guide.md).

## Documentation

| | |
|---|---|
| [AGENTS.md](AGENTS.md) | Source of truth + rules for contributors and AI agents |
| [docs/idea.md](docs/idea.md) | The idea |
| [docs/prd.md](docs/prd.md) | Product requirements |
| [docs/system-design.md](docs/system-design.md) | Architecture |
| [docs/database-design.md](docs/database-design.md) | Data model |
| [docs/blood-compatibility.md](docs/blood-compatibility.md) | Matching logic |
| [docs/location-and-distance.md](docs/location-and-distance.md) | Location and distance |
| [docs/decisions.md](docs/decisions.md) | Product decisions |
| [docs/google-maps-setup.md](docs/google-maps-setup.md) | Google Maps / hospital search setup |
| [docs/ui-style-guide.md](docs/ui-style-guide.md) | UI design system |
| [docs/](docs/README.md) | Everything else |

## Roles

| Mode / role | Can |
|---|---|
| Donor mode | Toggle availability, share location, see nearby requests their blood can help, accept/decline, view history |
| Requester mode | Post requests with a hospital pin, see nearby compatible donors, contact accepted donors, mark donations completed |
| Admin | Verify accounts (ID + blood type proof), moderate requests, manage users, view stats |

## Project

2nd Year BSCS · Application Development · Polytechnic University of the Philippines – Manila

Seed and demo data in this repo is **fake**. Uploaded IDs are stored in `App_Data/uploads/`, which is git-ignored. DUG+ONG does not provide medical advice, eligibility screening, or crossmatching.
