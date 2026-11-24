# DUG+ONG 🩸

**DUG+ONG** ("Dugtong") is a blood donation coordination web app. It connects people who **need blood** with people who **can give it**, matching by **blood type compatibility** and **location**.

> **For coordination only. Always confirm with the hospital or blood bank.**

## Features

- **Compatibility matching.** An A+ request reaches O−, O+, A−, and A+ donors, not just A+. Each match explains why.
- **Private contact info.** A donor's number is shown only after they accept, and only to that requester.
- **Verified requesters.** Admins approve requesters before they can post.
- **Automatic 3-month cooldown** after a completed donation.
- **Dashboards** for donors, requesters, and admins, including donation history.

## Tech stack

ASP.NET Core MVC (.NET 11) · Razor + Bootstrap · Entity Framework Core (Code-First) · SQL Server LocalDB · ASP.NET Core Identity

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
| [docs/](docs/README.md) | Everything else |

## Roles

| Role | Can |
|---|---|
| Donor | Manage profile and availability, see where their blood is needed, accept/decline, view history |
| Requester | Get verified, post requests, see compatible donors, contact accepted donors, mark donations completed |
| Admin | Verify requesters, moderate requests, manage users, view stats |

## Project

2nd Year BSCS · Application Development · Polytechnic University of the Philippines – Manila

Seed and demo data in this repo is **fake**. DUG+ONG does not provide medical advice, eligibility screening, or crossmatching.
