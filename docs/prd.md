# DUG+ONG — Product Requirements Document (PRD)

| | |
|---|---|
| **Product** | DUG+ONG (Dugtong): Blood Donation Coordination Web Application |
| **Type** | Web application (responsive, no mobile app) |
| **Stack** | ASP.NET Core MVC · Razor · Bootstrap · EF Core · SQL Server LocalDB · ASP.NET Core Identity |
| **Status** | In development: Identity scaffold done, domain model next |
| **Source of truth** | [`/AGENTS.md`](../AGENTS.md). If this document conflicts with it, AGENTS.md wins. |

---

## 1. Purpose

DUG+ONG connects **Requesters** (people who need blood for a patient) with **Donors** (people who can give it). Matching uses **red blood cell compatibility** and **location**. The app coordinates the donation. The actual donation, screening, and crossmatching happen at the hospital or blood bank.

See [`idea.md`](idea.md) for the background and the problem being solved.

## 2. Goals and non-goals

### Goals
- G1: Let verified requesters post blood requests with type, hospital, city, units, urgency, and deadline.
- G2: Match donors to requests by **compatibility**, availability, and cooldown, and put same-city matches first.
- G3: Keep donor contact info private until the donor accepts a specific request.
- G4: Record completed donations and enforce a 3-month donor cooldown automatically.
- G5: Give each role a dashboard showing what they need to act on.
- G6: Let admins verify requesters and moderate content.

### Non-goals (out of scope)
- Medical eligibility screening, diagnosis, or lab crossmatching
- Blood bank / hospital inventory management
- Medical certificate verification
- Mobile/native apps
- Push, email, or SMS notifications; maps; geolocation; chat
- Payment of any kind

## 3. Users and roles

| Role | Description | Identity role |
|---|---|---|
| **Donor** | A person willing to donate blood | `Donor` |
| **Requester** | A patient's relative, hospital staff, or organizer who needs donors | `Requester` |
| **Admin** | Platform moderator | `Admin` |

A user has exactly **one** role, chosen at registration (Donor or Requester). Admins are seeded, not self-registered.

### Personas

- **Maria (Requester):** Her father is admitted in a Manila hospital and needs 2 units of A+ by Friday. She doesn't know who can donate to A+. She doesn't want her number all over Facebook.
- **Paolo (Donor):** O−, lives in Quezon City. He's happy to donate but doesn't know when he's needed, and he donated 2 months ago.
- **Admin Lea:** Volunteer moderator. Checks requester sign-ups and removes fake posts.

## 4. Functional requirements

Priority: **P0** = must have for MVP · **P1** = should have · **P2** = nice to have.

### 4.1 Authentication & accounts (Milestone 03)

| ID | Requirement | Priority |
|---|---|---|
| AUTH-1 | Users register with full name, email, password, and role (Donor or Requester) using ASP.NET Core Identity. | P0 |
| AUTH-2 | Users log in and log out with Identity. No custom password system. | P0 |
| AUTH-3 | Roles `Donor`, `Requester`, `Admin` are seeded at startup. | P0 |
| AUTH-4 | At least one Admin account is seeded with **fake** credentials for development. | P0 |
| AUTH-5 | Pages and actions are restricted by role with `[Authorize(Roles = ...)]`. | P0 |
| AUTH-6 | After login, users are sent to their role's dashboard. | P1 |

### 4.2 Donor profile (Milestone 04)

| ID | Requirement | Priority |
|---|---|---|
| DON-1 | A Donor creates a profile: blood type, city, contact number, availability. | P0 |
| DON-2 | A Donor can edit their profile at any time. | P0 |
| DON-3 | A Donor can toggle availability on/off from the dashboard in one click. | P0 |
| DON-4 | A Donor without a profile is redirected to create one before seeing matches. | P0 |
| DON-5 | Contact number is validated (Philippine mobile format, e.g. `09XXXXXXXXX`). | P1 |

### 4.3 Requester verification (Milestone 09)

| ID | Requirement | Priority |
|---|---|---|
| VER-1 | A new Requester starts **unverified** and submits a verification request. | P0 |
| VER-2 | Admins see pending verifications and **approve** or **reject** them with remarks. | P0 |
| VER-3 | A rejected Requester can resubmit. Each attempt is a new `RequesterVerification` row. | P1 |
| VER-4 | The Requester dashboard shows the current verification status and remarks. | P0 |

### 4.4 Blood requests (Milestone 05)

| ID | Requirement | Priority |
|---|---|---|
| REQ-1 | Only **verified** Requesters can create a request. Enforced on the server. | P0 |
| REQ-2 | A request has: patient initials, blood type needed, hospital, city, units needed (1–10), urgency (Normal/High/Critical), deadline. | P0 |
| REQ-3 | Patient **initials only**. The form must not ask for a full patient name. | P0 |
| REQ-4 | Deadline must be in the future when created. | P0 |
| REQ-5 | The Requester can edit or cancel their own Open request. | P1 |
| REQ-6 | Requests past their deadline that are not Fulfilled become **Expired** and never appear as open. | P0 |
| REQ-7 | The Requester marks a request **Fulfilled** when enough units are met. | P0 |

### 4.5 Compatibility & matching (Milestone 06)

| ID | Requirement | Priority |
|---|---|---|
| MAT-1 | Compatibility follows the table in [`blood-compatibility.md`](blood-compatibility.md), implemented once in `BloodCompatibilityService`. | P0 |
| MAT-2 | A donor matches a request only if: compatible, available, not in cooldown, request is Open/Matched and not past deadline, requester is verified. | P0 |
| MAT-3 | Donors see compatible open requests ("Where your blood is needed"). | P0 |
| MAT-4 | Requesters see compatible available donors for each request. Contact is **hidden** at this point. | P0 |
| MAT-5 | Results sort: exact type first → same city first → urgency (Critical → High → Normal) → nearest deadline. | P0 |
| MAT-6 | Each match explains why, e.g. *"Your O− blood is compatible with this A+ request."* | P0 |
| MAT-7 | Users can filter results by city. | P1 |

### 4.6 Donation responses & history (Milestone 07)

| ID | Requirement | Priority |
|---|---|---|
| RES-1 | A Donor can **Accept** or **Decline** a request. One response per donor per request. | P0 |
| RES-2 | On first Accept, the request status becomes **Matched**. | P0 |
| RES-3 | After Accept, the donor's name and contact number are visible **only** to that request's Requester (server-side check). | P0 |
| RES-4 | A Donor can cancel an Accepted response before it is completed. | P1 |
| RES-5 | The Requester (or Admin) marks an Accepted response **Completed** with a donation date. This creates a `DonationHistory` row. | P0 |
| RES-6 | `DonationHistory` is created **only** on completion, never on Accept. | P0 |
| RES-7 | Completion starts the donor's 3-month cooldown, calculated from `DonationDate`. | P0 |

### 4.7 Dashboards (Milestones 08–09)

| ID | Requirement | Priority |
|---|---|---|
| DSH-1 | **Donor:** profile summary, availability toggle, cooldown status + next eligible date, compatible requests, pending/accepted responses, donation history. | P0 |
| DSH-2 | **Requester:** verification status, active requests with status, compatible donors per request, accepted donors with contact, history of requests and received donations. | P0 |
| DSH-3 | **Admin:** pending verifications, user list, request moderation, stats (donors by blood type; open/fulfilled/expired requests; completed donations). | P0 |
| DSH-4 | Admin can remove spam or invalid requests. | P0 |
| DSH-5 | Admin can lock or unlock a user account (Identity lockout). | P1 |

### 4.8 General UI

| ID | Requirement | Priority |
|---|---|---|
| UI-1 | Responsive Bootstrap layout that works on phone browsers. | P0 |
| UI-2 | Footer disclaimer on relevant pages: **"For coordination only. Always confirm with the hospital or blood bank."** | P0 |
| UI-3 | Blood types display as `O+`, `O−`, etc., never enum names. | P0 |
| UI-4 | Urgency shown with colored badges (Critical = red, High = orange, Normal = gray). | P1 |

## 5. Business rules

These are copied from AGENTS.md §9 and must never be broken.

1. Only **verified** requesters can publish blood requests.
2. Donors can change their own availability at any time.
3. Donors who donated within the last **3 calendar months** are left out of matching, based on the latest completed `DonationHistory.DonationDate`. Donors are never hidden permanently by hand.
4. Matching uses the **compatibility table**, not only identical types.
5. A donor can accept or decline a request.
6. Donor contact info is **private** until the donor accepts. After that, it is visible only to the requester of that request, **enforced on the server**.
7. Only the request's requester (or an Admin) can mark a donation completed or a request fulfilled.
8. Expired requests must not appear as open.
9. `DonationHistory` records only completed donations.
10. Seed/demo data is **fake**.
11. The disclaimer footer appears on relevant pages.
12. Web app only.

## 6. Non-functional requirements

| Area | Requirement |
|---|---|
| **Security** | HTTPS, Identity password rules, anti-forgery tokens on all POSTs, role + ownership checks on every action. See [`security-and-privacy.md`](security-and-privacy.md). |
| **Privacy** | Patient initials only; donor contact disclosed only after consent; no real personal data in the repo. |
| **Performance** | Match lists load in under 2 seconds with about 1,000 donors on LocalDB. Matching queries filter in SQL, not in memory. |
| **Usability** | Main actions (post request, accept, mark complete) take 3 clicks or fewer from the dashboard. |
| **Maintainability** | Business logic in Services, thin controllers, ViewModels for forms, SOLID. |
| **Testability** | Compatibility, cooldown, and matching services have unit tests. |
| **Data integrity** | `DeleteBehavior.Restrict` on history foreign keys; unique (Donor, Request) response. |

## 7. Acceptance criteria (MVP demo script)

1. Admin logs in and approves a pending requester.
2. The verified requester posts **A+, 2 units, Critical, Manila, deadline in 3 days**.
3. An **O−** donor in Manila sees the request with *"Your O− blood is compatible with this A+ request."*
4. A **B+** donor does **not** see it.
5. A donor who completed a donation 1 month ago does **not** see it. Their dashboard shows the next eligible date.
6. Before acceptance, the requester sees the O− donor in the match list **without** a phone number.
7. The donor accepts. The request becomes **Matched**. The requester now sees the donor's phone number.
8. Another requester opens the same response URL directly and gets **403/404**.
9. The requester marks the donation **Completed**. A `DonationHistory` row exists. The donor is now in cooldown.
10. The requester marks the request **Fulfilled**.
11. A request whose deadline passes shows as **Expired** and is gone from donor lists.
12. The admin dashboard stats reflect all of the above.

## 8. Milestones

See [`roadmap.md`](roadmap.md).

## 9. Open questions

| # | Question | Default until answered |
|---|---|---|
| Q1 | Should one account be able to be both Donor and Requester? | No. One role per account. |
| Q2 | What does a requester submit for verification (ID, hospital letter, or just a note)? | A free-text note plus admin review. No file uploads in MVP. |
| Q3 | Should requests auto-become Fulfilled once completed donations ≥ units needed? | No. The requester marks it manually. The UI shows a count to help. |
| Q4 | How is expiry applied: on read, or by a background job? | On read in queries, plus a status update when the request is loaded. No background service in MVP. |
| Q5 | Is the cooldown the same for all donation types? | Yes. 3 calendar months for all types in MVP. |
