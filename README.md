# DUG+ONG 🩸

**DUG+ONG** ("Dugtong") is a blood donation coordination web app. Its Bayanihan home page features a yellow 3D ambulance, with a centered hero and jump links to sign in or create an account. People can find Metro Manila blood banks and nationwide blood drives, or read community Stories.

Blood-bank listings are public facility information, distinct from fictional demo accounts and blood requests. The fresh Development demo includes 12 source blood-bank entries; some hospitals have campus-level map pins, so confirm the location and availability by calling ahead. Blood-drive listings and Stories are managed as public content. **For coordination only. Always confirm with the hospital or blood bank.**

## Features

- **Public discovery.** Browse Metro Manila blood banks, with directions, map pins where available, and call links; discover nationwide Blood Drives and export events to a calendar.
- **Stories.** Read community stories alongside public service listings.
- **Donor and requester accounts.** Create an account, sign in, and use donor or requester features; admin review applies to account verification.
- **Compatibility matching.** Requests are matched to compatible donors and prioritized by proximity.
- **Privacy.** Donor contact and location are shown only after acceptance and to the relevant requester.
- **Administration.** Admins review accounts and moderate requests, and can manage public Blood Banks, Blood Drives, and Stories.

## Tech stack

ASP.NET Core MVC (.NET 11) · Razor + Bootstrap · Entity Framework Core (Code-First) · SQL Server LocalDB · ASP.NET Core Identity · Three.js (progressive 3D hero) · Leaflet/OpenStreetMap

## Screenshots

Screenshots show the current public experience and selected older account workflows. Demo accounts, requests, and uploaded verification documents are fictional; public blood-bank entries are facility listings, not fake demo accounts or requests. The home and registration images are refreshed captures; login and blood-bank screenshots are also included.

| | |
|---|---|
| ![Home](docs/screenshots/01-home.png) **Bayanihan home** — centered hero and yellow ambulance | ![Create account](docs/screenshots/02-register.png) **Create account** |
| ![Login](docs/screenshots/15-login.png) **Login** | ![Blood banks](docs/screenshots/16-blood-banks.png) **Metro Manila blood banks** |
| ![Donor dashboard](docs/screenshots/08-donor-dashboard.png) **Older donor dashboard** | ![Nearest requests](docs/screenshots/09-nearest-requests.png) **Older nearest-requests view** |
| ![Request details](docs/screenshots/11-request-details-owner.png) **Older request details (owner)** | ![Requester dashboard](docs/screenshots/10-requester-dashboard.png) **Older requester dashboard** |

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
dotnet test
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

Demo accounts, sample blood requests, and uploaded IDs are **fictional**; the public blood-bank directory contains facility entries and is not demo-account or request data. Uploaded IDs are stored in `App_Data/uploads/`, which is git-ignored. DUG+ONG does not provide medical advice, eligibility screening, or crossmatching.
