# DUG+ONG — User Flows & User Stories

## 1. End-to-end donation flow

```mermaid
flowchart TD
    A[Requester registers] --> B[Submits verification]
    B --> C{Admin reviews}
    C -- Rejected --> B
    C -- Approved --> D[Requester posts blood request<br/>Status: Open]
    D --> E[System finds compatible, available,<br/>non-cooldown donors]
    E --> F[Donor sees request:<br/>'Your O− blood is compatible with this A+ request']
    F --> G{Donor decides}
    G -- Decline --> H[Response: Declined<br/>no contact shared]
    G -- Accept --> I[Response: Accepted<br/>Request: Matched]
    I --> J[Requester sees donor's contact]
    J --> K[Donation happens at hospital / blood bank]
    K --> L[Requester marks donation Completed]
    L --> M[DonationHistory saved<br/>Donor cooldown starts: 3 months]
    M --> N{Units met?}
    N -- No --> E
    N -- Yes --> O[Requester marks request Fulfilled]
    D -. deadline passes .-> P[Status: Expired<br/>hidden from donors]
```

## 2. Flows by role

### 2.1 Donor
1. **Register** → choose *Donor* → log in.
2. **Create profile** (blood type, city, contact, availability). The app redirects here until a profile exists.
3. **Dashboard** shows availability toggle, cooldown status, and the top compatible requests.
4. **Browse** "Where your blood is needed" and filter by city.
5. **Accept** → confirmation modal: *"Your name and contact number will be shared with this requester only."* → Accepted.
6. **Decline** → no contact shared.
7. After the requester marks the donation completed, it appears in **History** and the dashboard shows *"Next eligible: Feb 24, 2027"*.

### 2.2 Requester
1. **Register** → choose *Requester* → log in.
2. Dashboard shows **"Not verified yet"** → **Submit verification** with a short note (relation to patient, hospital).
3. Wait for an admin. The dashboard shows Pending / Approved / Rejected + remarks.
4. Once approved: **Post request** (initials, blood type, hospital, city, units, urgency, deadline).
5. **Request details** show compatible donors (no contact) and accepted donors (**with contact**).
6. Contact donors outside the app and coordinate at the hospital.
7. **Mark completed** per donor, with the donation date.
8. **Mark fulfilled** when enough units are in.

### 2.3 Admin
1. Log in with the seeded admin account.
2. **Verifications** → approve, or reject with remarks.
3. **Requests** → remove spam/invalid.
4. **Users** → lock/unlock abusive accounts.
5. **Dashboard** → stats.

## 3. User stories

Format: *As a … I want … so that …* — with acceptance criteria (AC).

### Donor
| ID | Story | AC |
|---|---|---|
| US-D1 | As a donor, I want to register my blood type and city so the app can match me. | Profile saved. Blood type shows as `O−` etc. |
| US-D2 | As a donor, I want to turn my availability off when I can't donate. | Toggle takes 1 click. I disappear from requester match lists right away. |
| US-D3 | As a donor, I want to see only requests my blood can help. | Only compatible, open, non-expired requests from verified requesters are shown. |
| US-D4 | As a donor, I want to know *why* a request matches me. | Each card shows the explanation sentence. |
| US-D5 | As a donor, I want my number hidden until I agree. | Requesters cannot see my number before I accept, even by editing URLs. |
| US-D6 | As a donor, I want to see when I can donate again. | Dashboard shows last donation date + next eligible date. |
| US-D7 | As a donor, I want a record of my donations. | History lists date, hospital, and blood type requested. |

### Requester
| ID | Story | AC |
|---|---|---|
| US-R1 | As a requester, I want to get verified so I can post. | Submit form exists. Status is visible. Posting is blocked until Approved. |
| US-R2 | As a requester, I want to post a request quickly. | Form has 7 fields, validates, and defaults urgency to Normal. |
| US-R3 | As a requester, I want to see compatible donors for my request. | Sorted exact → same city. No contact shown. |
| US-R4 | As a requester, I want contact info of donors who accepted. | Shown only on my own request's details page. |
| US-R5 | As a requester, I want to record completed donations. | Creates history. Donor goes into cooldown. |
| US-R6 | As a requester, I want to close my request when it's fulfilled. | Status Fulfilled. Hidden from donors. |
| US-R7 | As a requester, I want to see who donated for my past requests. | Received-donations list. |

### Admin
| ID | Story | AC |
|---|---|---|
| US-A1 | As an admin, I want to approve or reject requesters. | Pending list. Approve/Reject with remarks. Reviewer and date saved. |
| US-A2 | As an admin, I want to remove fake requests. | Removed requests disappear from all match lists. |
| US-A3 | As an admin, I want system stats. | Donors by type, request counts by status, completed donations. |
| US-A4 | As an admin, I want to lock abusive users. | Locked users cannot log in. |

## 4. Screen wireframes (low-fi)

### Donor dashboard
```
┌──────────────────────────────────────────────────────────────┐
│ DUG+ONG                     Dashboard  Requests  History  ▾  │
├──────────────────────────────────────────────────────────────┤
│ Hi, Paolo                         [ O− ]  Quezon City        │
│ Available to donate  [■■■ ON ]    Next eligible: Now ✔       │
├──────────────────────────────────────────────────────────────┤
│ WHERE YOUR BLOOD IS NEEDED                         See all → │
│ ┌──────────────────────────────────────────────────────────┐ │
│ │ [A+] CRITICAL  📍 Same city   St. Luke's QC  · 2 units   │ │
│ │ Your O− blood is compatible with this A+ request.        │ │
│ │ Deadline: Nov 27, 5:00 PM          [Decline] [Accept]    │ │
│ └──────────────────────────────────────────────────────────┘ │
├──────────────────────────────────────────────────────────────┤
│ MY RESPONSES   Accepted · St. Luke's QC · A+ · Nov 24        │
│ HISTORY        Aug 12, 2026 · PGH · B+                        │
├──────────────────────────────────────────────────────────────┤
│ For coordination only. Always confirm with the hospital or   │
│ blood bank.                                                  │
└──────────────────────────────────────────────────────────────┘
```

### Requester — request details
```
┌──────────────────────────────────────────────────────────────┐
│ Request #12   [A+]  CRITICAL   Status: MATCHED               │
│ Patient: J.D.C. · St. Luke's QC · Quezon City                │
│ Units: 1 of 2 completed · Deadline Nov 27, 5:00 PM           │
│                                  [Mark Fulfilled] [Cancel]   │
├──────────────────────────────────────────────────────────────┤
│ ACCEPTED DONORS                                              │
│ Paolo R.  O−  Quezon City  0917 xxx xxxx  [Mark Completed]   │
├──────────────────────────────────────────────────────────────┤
│ COMPATIBLE AVAILABLE DONORS (contact hidden until they accept)│
│ A+  · exact match · 📍 same city                              │
│ O+  · compatible  · Manila                                    │
└──────────────────────────────────────────────────────────────┘
```
