# Screenshots

All 15 screenshots below were captured at 1280 px wide from the current DUG+ONG frontend running against a throwaway LocalDB with fake seed data.

- **Fictional demo data:** Demo accounts (`*@dugtong.test`), blood requests, community stories, sample blood drives, and uploaded `SAMPLE ID NOT REAL` verification documents are entirely fictional.
- **Public blood bank listings:** The Blood Banks directory (`02-blood-banks.png`) displays public Metro Manila facility entries (seeded for Development), not fictional hospitals; some map pins mark hospital campuses rather than individual collection rooms, so always confirm with the hospital or blood bank first.
- **Map tiles:** Rendered with Leaflet.js and OpenStreetMap tiles.

## Public

| File | Route | Signed in as / notes |
|---|---|---|
| [`01-home.png`](01-home.png) | `/` | Anonymous; Bayanihan landing page with 3D ambulance hero |
| [`02-blood-banks.png`](02-blood-banks.png) | `/BloodBanks` | Anonymous; Metro Manila blood bank directory, city filters, and Leaflet map |
| [`03-blood-drives.png`](03-blood-drives.png) | `/BloodDrives` | Anonymous; upcoming blood drives and Leaflet map |
| [`04-compatibility.png`](04-compatibility.png) | `/Home/Compatibility` | Anonymous; interactive blood type compatibility selector and full RBC chart |
| [`05-stories.png`](05-stories.png) | `/Stories` | Anonymous; community stories (fictional demo stories) |
| [`06-login.png`](06-login.png) | `/Identity/Account/Login` | Anonymous; log in page |
| [`07-register.png`](07-register.png) | `/Identity/Account/Register` | Anonymous; multi-section create account page |

## Donor & Requester

| File | Route | Signed in as / notes |
|---|---|---|
| [`08-donor-dashboard.png`](08-donor-dashboard.png) | `/Donor/Dashboard` | `donor.oneg@dugtong.test`; Donor mode, availability toggle, shared location, and accepted request status |
| [`09-nearest-requests.png`](09-nearest-requests.png) | `/Donor/Requests` | `donor.oneg@dugtong.test`; compatible open requests sorted by distance with compatibility explanations and hospital map |
| [`10-requester-dashboard.png`](10-requester-dashboard.png) | `/BloodRequest/Dashboard` | `donor.abpos@dugtong.test`; Requester mode, request progress cards, and received donations |
| [`11-create-request.png`](11-create-request.png) | `/BloodRequest/Create` | `donor.abpos@dugtong.test`; step 1 of the blood request wizard (patient initials and blood type) |
| [`12-request-details-owner.png`](12-request-details-owner.png) | `/BloodRequest/Details/{id}` | `donor.abpos@dugtong.test`; request progress and owner-only map showing the hospital pin and accepted donor's shared location |

## Verification & Admin

| File | Route | Signed in as / notes |
|---|---|---|
| [`13-verification-pending.png`](13-verification-pending.png) | `/Verification` | `donor.pending@dugtong.test`; pending verification status banner and review progress |
| [`14-admin-dashboard.png`](14-admin-dashboard.png) | `/Admin` | `admin@dugtong.test`; admin overview with pending verification count, request status breakdown, and blood type/city charts |
| [`15-admin-review.png`](15-admin-review.png) | `/Admin/Verifications/{id}` | `admin@dugtong.test`; account verification review with checklist and sample placeholder ID/blood-type documents |

## How to retake

1. Run the application in `Development` against a throwaway SQL Server LocalDB with fake seed passwords (see [setup-guide.md](../setup-guide.md)).
2. Open the routes above in a browser at **1280 px** viewport width (e.g., `1280×800`) and wait for the 3D hero canvas (`/`), webfonts, and Leaflet OpenStreetMap tiles to finish rendering before capturing.
3. Keep public blood-bank facility listings distinct from fictional demo accounts, requests, and placeholder verification documents.
4. Never commit real personal data or anything from `App_Data/uploads/`.
