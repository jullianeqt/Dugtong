# DUG+ONG — Product Requirements Document (PRD)

| | |
|---|---|
| **Product** | DUG+ONG (Dugtong): Blood Donation Coordination Web Application |
| **Coverage** | Metro Manila only |
| **Type** | Web application (responsive, no mobile app) |
| **Stack** | ASP.NET Core MVC · Razor · Bootstrap · EF Core · SQL Server · ASP.NET Core Identity · Leaflet/OSM (maps) |
| **Revision** | 2 (2026-11-24): see [`decisions.md`](decisions.md) |
| **Source of truth** | [`/AGENTS.md`](../AGENTS.md). If this document conflicts with it, AGENTS.md wins. |

---

## 1. Purpose

DUG+ONG connects people who **need blood** with people who **can give it** in Metro Manila. Matching uses **red blood cell compatibility**, and results are sorted **by distance, closest first**. Every account is **verified by an admin** using a government ID and a blood type proof. The app coordinates the donation. The actual donation, screening, and crossmatching happen at the hospital or blood bank.

See [`idea.md`](idea.md) for the background.

## 2. Goals and non-goals

### Goals
- G1: One verified account that can **switch** between Donor mode and Requester mode.
- G2: Verify every account (ID + blood type proof) before it can donate or request.
- G3: Let users post blood requests with a **hospital location pin**.
- G4: Match donors to requests by **compatibility**, availability, and cooldown, sorted **by distance**.
- G5: Keep donor contact info and exact location private until the donor accepts.
- G6: Record completed donations and enforce the 3-month donor cooldown automatically.
- G7: Dashboards for each mode and for admins.

### Non-goals (out of scope)
- Medical eligibility screening, diagnosis, or lab crossmatching
- Blood bank / hospital inventory management
- Turn-by-turn directions, travel-time estimates, live tracking
- Coverage outside Metro Manila
- Mobile/native apps
- Push, email, or SMS notifications; chat; payments

## 3. Users

| Actor | Description | Identity role |
|---|---|---|
| **User (Donor mode)** | Any verified account offering to donate | `User` |
| **User (Requester mode)** | Any verified account looking for donors for a patient | `User` |
| **Admin** | Verifies accounts, moderates content | `Admin` |

One person has **one account** and switches modes with a button. The mode changes the dashboard and menu, not the permissions.

### Personas
- **Maria:** Her father in a Manila hospital needs 2 units of A+ by Friday. She registers, gets verified, switches to Requester mode, and selects the hospital's blood bank from the directory.
- **Paolo:** O−, lives in Pasig, donated 2 months ago. He's in cooldown, so his dashboard shows when he can donate again. He can still post a request for his own family if needed.
- **Admin Lea:** Checks each new account's ID and blood type proof.

## 4. Functional requirements

Priority: **P0** = must have for MVP · **P1** = should have · **P2** = nice to have.

### 4.1 Registration & authentication (Milestone 03)

| ID | Requirement | Priority |
|---|---|---|
| AUTH-1 | Registration collects: **full name, Gmail address, mobile number, address line, city (17 Metro Manila LGUs), blood type, government ID upload, blood type proof upload** (+ proof type), and password. | P0 |
| AUTH-2 | Email must be a `@gmail.com` address. | P0 |
| AUTH-3 | Mobile must match `09XXXXXXXXX` (or `+639XXXXXXXXX`). | P0 |
| AUTH-4 | City must be one of the 17 Metro Manila LGUs. Other cities can't be selected. | P0 |
| AUTH-5 | Registration creates the user (role `User`), a `DonorProfile` (blood type, available = true), and a **Pending** `AccountVerification` with both documents, in **one transaction**. If the file save fails, nothing is saved. | P0 |
| AUTH-6 | Login/logout with Identity. No custom password system. | P0 |
| AUTH-7 | Roles `User` and `Admin` are seeded. One fake Admin is seeded for development. | P0 |
| AUTH-8 | After login, the user lands on the dashboard for their `ActiveMode` (default **Donor**). | P0 |

### 4.2 Account modes (Milestone 03)

| ID | Requirement | Priority |
|---|---|---|
| MODE-1 | The navbar shows a **"Switch to Requester / Switch to Donor"** button for signed-in users. | P0 |
| MODE-2 | Switching saves `ActiveMode` on the user and redirects to that mode's dashboard. No re-login. | P0 |
| MODE-3 | The navbar shows a mode badge ("Donor mode" / "Requester mode"). | P1 |
| MODE-4 | Mode doesn't change permissions. Server checks use verification and ownership. | P0 |

### 4.3 Account verification (Milestone 04)

| ID | Requirement | Priority |
|---|---|---|
| VER-1 | Uploads: JPG, PNG, or PDF, **≤ 5 MB** each, checked by extension **and** file signature. | P0 |
| VER-2 | Blood type proof type is one of: Blood donor card, Medical certificate, Blood type certification. | P0 |
| VER-3 | Files are stored in the database (`UploadedFiles`, never in `wwwroot`) with random names and served only through an authorized action (owner or Admin). | P0 |
| VER-4 | Admin sees a queue of Pending accounts with name, email, mobile, city, declared blood type, and an inline **document viewer**. | P0 |
| VER-5 | Admin **approves** or **rejects** (remarks required on reject). Saves reviewer and date. | P0 |
| VER-6 | Unverified users see a status banner. They can't request, accept, or appear in matches. | P0 |
| VER-7 | A rejected user can re-upload documents, which creates a new Pending verification. | P0 |
| VER-8 | Changing blood type or full name after approval creates a new Pending verification. The user is unverified until approved. | P1 |

### 4.4 Donor side (Milestone 05)

| ID | Requirement | Priority |
|---|---|---|
| DON-1 | Donor can toggle availability in one click. | P0 |
| DON-2 | Donor can **share location** with a button (browser Geolocation, with consent) and **clear** it. | P0 |
| DON-3 | Shared coordinates must be inside Metro Manila (server check). | P0 |
| DON-4 | Donor can edit address, city, and mobile number. Blood type/name changes trigger VER-8. | P1 |
| DON-5 | Donor can set their location by dragging a pin on a map. | P1 |

### 4.5 Blood requests (Milestone 06)

| ID | Requirement | Priority |
|---|---|---|
| REQ-1 | Only **verified** users can create a request (server-side). **No limit** on how many or how often. | P0 |
| REQ-2 | Fields: patient initials, blood type needed, **selected blood bank from the Metro Manila directory**, its city and saved location (lat/lng; approximate city center only when no pin is stored), units (1–10), urgency, deadline. | P0 |
| REQ-3 | Hospital location: taken on the server from the **selected blood bank's** directory entry. Requesters cannot type a hospital or send their own coordinates (rule 17, D-33). A bank without a saved pin uses its city centroid, marked approximate. | P0 |
| REQ-4 | Patient **initials only**. | P0 |
| REQ-5 | Deadline must be in the future when created. | P0 |
| REQ-6 | Owner can edit or cancel (→ Removed) an Open request. | P1 |
| REQ-7 | Expiry is applied **on read**: queries filter `Deadline > now`, and the stored status is set to Expired when loaded. | P0 |
| REQ-8 | Owner marks the request **Fulfilled manually**. The page shows "**X of Y units completed**". | P0 |

### 4.6 Compatibility, distance & matching (Milestone 07)

| ID | Requirement | Priority |
|---|---|---|
| MAT-1 | Compatibility follows [`blood-compatibility.md`](blood-compatibility.md), implemented once in `BloodCompatibilityService`. | P0 |
| MAT-2 | Match rules: compatible, donor available, not in cooldown, request Open/Matched and not past deadline, **both users verified**, donor ≠ requester. | P0 |
| MAT-3 | Sort: **distance** (nearest first) → exact type → urgency → deadline. | P0 |
| MAT-4 | Distance = Haversine km between the donor location (shared or city centroid) and the request location. Approximate distances are labeled. | P0 |
| MAT-5 | Each match shows why + how far: *"Your O− blood is compatible with this A+ request · 2.4 km away."* | P0 |
| MAT-6 | Requester's donor list before accept: blood type, city, distance rounded to 0.5 km, first name + last initial. **No contact, no coordinates.** Donors who declined, accepted or completed this request are not listed (accepted ones appear under Accepted donors). | P0 |
| MAT-7 | Optional max-distance filter (e.g. 5 / 10 / 20 km / any). | P1 |
| MAT-8 | Map view of requests near the donor. | P2 |

### 4.7 Donation responses & history (Milestone 08)

| ID | Requirement | Priority |
|---|---|---|
| RES-1 | Donor can Accept or Decline. One response per donor per request. Can't respond to own request. | P0 |
| RES-2 | First Accept sets the request to **Matched**. | P0 |
| RES-3 | After Accept, the requester of **that** request sees the donor's full name, mobile number, and **shared location on a map** (server-side check). | P0 |
| RES-4 | Donor or requester can cancel an Accepted response before completion. Contact and location are then hidden again. | P1 |
| RES-5 | Requester (or Admin) marks Accepted → **Completed** with the donation date, which creates `DonationHistory`. | P0 |
| RES-6 | `DonationHistory` only on completion. | P0 |
| RES-7 | Completion starts the donor's 3-month cooldown. The requester side is unaffected. | P0 |

### 4.8 Dashboards (Milestone 09)

| ID | Requirement | Priority |
|---|---|---|
| DSH-1 | **Donor mode:** verification status, availability toggle, share-location button + "location last shared", cooldown + next eligible date, compatible requests by distance, my responses, donation history. | P0 |
| DSH-2 | **Requester mode:** verification status, active requests (status, X of Y units), compatible donors per request by distance, accepted donors with contact + map, request and received-donation history. | P0 |
| DSH-3 | **Admin:** pending verifications count + queue, users (search by name/city/blood type, lock/unlock), request moderation, stats (users by blood type, users by city, requests by status, completed donations). | P0 |

### 4.9 General UI

| ID | Requirement | Priority |
|---|---|---|
| UI-1 | Responsive Bootstrap layout. | P0 |
| UI-2 | Footer disclaimer: **"For coordination only. Always confirm with the hospital or blood bank."** | P0 |
| UI-3 | Blood types display as `O+`, `O−`. City names with ñ (Las Piñas, Parañaque). | P0 |
| UI-4 | Urgency badges: Critical = red, High = orange, Normal = gray. | P1 |
| UI-5 | Leaflet maps with OSM attribution. | P1 |

## 5. Business rules

See AGENTS.md §10. Summary: verified accounts only · documents reviewed by an admin · Metro Manila only · mode is UI only · no self-matching · donor cooldown 3 months after completion, no requester limit · compatibility table · distance-first sort · contact + exact location only after accept, only to that requester · only owner/Admin completes/fulfils · fulfilled is manual · expiry on read · history only on completion · uploads outside wwwroot, never in Git · location only with consent · fake seed data · disclaimer · web only.

## 6. Non-functional requirements

| Area | Requirement |
|---|---|
| **Security** | HTTPS, Identity password rules + lockout, anti-forgery on POSTs, ownership checks, safe upload handling. See [`security-and-privacy.md`](security-and-privacy.md). |
| **Privacy** | Patient initials only. Government IDs viewable only by admins and the owner. Donor location/contact shared only after consent. Location captured only on button press. Follows RA 10173 principles. |
| **Performance** | Match lists < 2 s with ~1,000 users. SQL filtering, then in-memory distance sort. |
| **Usability** | Mode switch is 1 click. Post request ≤ 1 page. Accept ≤ 2 clicks. |
| **Maintainability** | Services for logic, thin controllers, ViewModels, SOLID. |
| **Testability** | Unit tests for compatibility, cooldown, distance. Integration tests for matching and authorization. |
| **Storage** | Uploads ≤ 5 MB, stored in the database. `App_Data/uploads` (legacy files, dev seed samples) is git-ignored. |

## 7. Acceptance criteria (MVP demo script)

1. A new user registers with Gmail, mobile, Pasig address, O−, ID, and blood donor card. Status: **Pending**. They can't post or accept.
2. Admin opens the queue, views both documents, and **approves**.
3. A second verified user switches to **Requester mode** and posts **A+, 2 units, Critical, pin at a Manila hospital, deadline in 3 days**.
4. The O− user (Donor mode) shares location and sees the request: *"Your O− blood is compatible with this A+ request · X km away."*
5. A verified **B+** user doesn't see it. An **unverified** user doesn't see it. The **requester themselves** doesn't see it in their own donor list.
6. Donors are sorted **nearest first**. A donor without a shared location shows "(approx.)".
7. Before accept, the requester sees the O− donor with a rounded distance and city, and **no** phone number or pin.
8. The donor accepts. The request becomes **Matched**. The requester sees the phone number and the donor's pin on a map.
9. Another user opening the same request URL gets **404**. Opening the donor's ID document URL as a non-admin gets **404**.
10. The requester marks the donation **Completed**. History is saved, the donor is in cooldown, and the page shows "1 of 2 units completed".
11. The donor (now in cooldown) switches to Requester mode and **can still post** a request.
12. The requester marks the first request **Fulfilled**.
13. A request past its deadline shows **Expired** and is gone from donor lists.
14. A location POST outside Metro Manila is rejected.
15. Admin stats reflect all of the above.

## 8. Milestones

See [`roadmap.md`](roadmap.md).

## 9. Answered questions

All Revision 1 open questions were answered on 2026-11-24. See [`decisions.md`](decisions.md).

## 10. Remaining open questions

| # | Question | Default until answered |
|---|---|---|
| Q7 | Keep government ID files after approval, or delete them? | Delete them after approval.
| Q8 | Should the Gmail requirement accept other email providers? | No. `@gmail.com` only. |
| Q9 | Can an admin also use Donor/Requester modes? | No. Admin accounts are admin-only. |
| Q10 | Default max-distance filter? | "Any" (no filter). Sorting by distance is enough. |
