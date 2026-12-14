# DUG+ONG Documentation

Start with [`/AGENTS.md`](../AGENTS.md), the source of truth. These docs expand on it.

| Doc | What's inside | Read when |
|---|---|---|
| [decisions.md](decisions.md) | Answered product questions + defaults (Revision 2) | Before changing behavior |
| [idea.md](idea.md) | Problem, concept, what makes it different, what it is NOT | Pitching / onboarding |
| [prd.md](prd.md) | Goals, roles, numbered requirements, business rules, NFRs, acceptance script, open questions | Planning a feature |
| [system-design.md](system-design.md) | Architecture, components, services, DI, state machines, sequence diagrams, design decisions | Writing code |
| [database-design.md](database-design.md) | ERD, tables, enums, indexes, delete behavior, `OnModelCreating`, migrations, seed data | Milestone 02 |
| [blood-compatibility.md](blood-compatibility.md) | Compatibility table + matrix, service code, cooldown, matching rules, sorting, tests | Milestone 07 |
| [location-and-distance.md](location-and-distance.md) | Geolocation, maps, Haversine, Metro Manila cities and bounds, location privacy | Milestones 05–07 |
| [routes-and-pages.md](routes-and-pages.md) | Every route by role, ViewModels, view folder layout | Building controllers/views |
| [user-flows.md](user-flows.md) | End-to-end flow, per-role flows, user stories, wireframes | UI work |
| [security-and-privacy.md](security-and-privacy.md) | Data inventory, authorization matrix, contact/location disclosure, upload security, RA 10173 | Any action touching another user's data |
| [testing-plan.md](testing-plan.md) | Unit, integration, and manual test cases | Before every PR / demo |
| [setup-guide.md](setup-guide.md) | Install, DB, secrets, run, troubleshooting | First day |
| [deployment.md](deployment.md) | Deployment with SQL Server (Docker web service + an external SQL Server / Azure SQL), first admin, limits. The longer Azure / IIS guide is in [deployment-sqlserver-archive.md](deployment-sqlserver-archive.md) | Milestone 11 / deploying |
| [google-maps-setup.md](google-maps-setup.md) | Google Maps key, APIs to enable, restrictions, no-key fallback | Before using maps / hospital search |
| [ui-style-guide.md](ui-style-guide.md) | Design system ported from the Figma Make prototype: tokens, components, page patterns | Any view work |
| [roadmap.md](roadmap.md) | Milestones 01–11 with issues and "done when" | Sprint planning |
| [screenshots/](screenshots/README.md) | Fake-data screenshots of every key page | README, presentation |
| [presentation/](presentation/README.md) | Slide deck link and outline, live demo script, v1.0.0 release notes | Final presentation |
| [contributing.md](contributing.md) | Branches, commits, PR checklist, code style | Before your first PR |
| [glossary.md](glossary.md) | Terms | Anytime |

Diagrams use **Mermaid**. GitHub renders them automatically. In Visual Studio, install a Markdown/Mermaid preview extension, or view them on GitHub.

> For coordination only. Always confirm with the hospital or blood bank.
