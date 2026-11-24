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

## Quick start

```powershell
git clone <repo-url>
cd Dugtong
dotnet user-secrets set "Seed:AdminPassword" "<fake-dev-password>"
dotnet ef database update      # or Update-Database in Package Manager Console
dotnet run                     # or F5 in Visual Studio
```

Full instructions: [docs/setup-guide.md](docs/setup-guide.md)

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
