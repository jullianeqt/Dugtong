# DUG+ONG presentation (release v1.0.0)

Materials for the final presentation (issue #50).

| File | What it is |
|---|---|
| Slide deck | [DUG+ONG — Blood Donation Coordination (v1.0.0)](https://claude.ai/artifact/WCZGNWvNR4nfMR7FCYSTiZ). Private until the owner shares it from the deck's Share menu. Export it as PowerPoint or PDF from the same menu. |
| [demo-script.md](demo-script.md) | Step-by-step live demo script with the seeded accounts, a pre-demo checklist, and fallbacks |
| [release-notes-v1.0.0.md](release-notes-v1.0.0.md) | Release notes published with the `v1.0.0` tag |
| [../screenshots/](../screenshots/README.md) | Fake-data screenshots, used as the demo fallback |

## Slide outline (14 slides)

| # | Slide | Point to make |
|---|---|---|
| 1 | Cover | One-line pitch; coordination only |
| 2 | The problem | Scattered appeals, wrong-type assumptions, distance and trust |
| 3 | The solution | One verified account, Donor and Requester modes, admin verification |
| 4 | Demo flow | The six steps of the PRD acceptance script |
| 5 | Requester view after accept | Contact and donor pin appear only after acceptance |
| 6 | Architecture | MVC layers; business rules in 16 services |
| 7 | Matching logic | Six match rules and the four-level sort |
| 8 | Donor view | Nearest requests, explanation, distance filter |
| 9 | Privacy and security | Before and after accept; server-side enforcement |
| 10 | RA 10173 | What the MVP has, and what a real launch needs: DPO, NPC registration, encryption at rest |
| 11 | Testing | 543 automated tests, 15/15 acceptance steps on SQL Server, I1–I27 |
| 12 | Limitations | Not medical, Metro Manila web only, no messaging, local demo |
| 13 | Team | **Fill in names and roles before presenting** |
| 14 | Thank you / Q&A | Disclaimer |

Each slide has speaker notes in the deck.

## Before presenting

- [ ] Fill in the team names and roles (slide 13) and the cover's team, course and date placeholders.
- [ ] Rehearse the live demo with [demo-script.md](demo-script.md) on a fresh database.
- [ ] Record the backup video (checklist in the demo script).
- [ ] Share the deck from its Share menu with anyone who needs it, or export it as PowerPoint or PDF.
