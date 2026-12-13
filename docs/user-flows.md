# DUG+ONG — User Flows & User Stories (Revision 2)

## 1. End-to-end flow

```mermaid
flowchart TD
    A[Register: name, Gmail, mobile, Metro Manila address,<br/>blood type, government ID, blood type proof] --> B[Verification: Pending]
    B --> C{Admin reviews documents}
    C -- Rejected --> R[Re-upload] --> B
    C -- Approved --> V[Verified account]
    V --> SW{Switch mode}
    SW -- Requester mode --> D[Post request at a directory blood bank<br/>Status: Open]
    SW -- Donor mode --> L[Share my location<br/>toggle availability]
    D --> E[System: compatible, available, verified,<br/>not in cooldown, not self → sort by distance]
    L --> E
    E --> F[Donor sees: 'Your O− blood is compatible<br/>with this A+ request · 2.4 km away']
    F --> G{Donor decides}
    G -- Decline --> H[Declined: nothing shared]
    G -- Accept --> I[Accepted → Request Matched]
    I --> J[Requester sees donor's contact + location pin]
    J --> K[Donation at hospital / blood bank]
    K --> M[Requester marks Completed]
    M --> N[DonationHistory saved<br/>Donor cooldown: 3 months]
    N --> O{Enough units?<br/>'X of Y completed'}
    O -- No --> E
    O -- Yes --> P[Requester marks Fulfilled manually]
    D -. deadline passes .-> Q[Expired on next read]
```

## 2. Flows

### 2.1 Registration & verification
1. **Register** with full name (as on ID), Gmail, mobile, address line, **city (Metro Manila dropdown)**, blood type, **government ID upload**, **proof type + upload**, password, and a privacy-notice checkbox.
2. The user is signed in with a **"Pending verification"** banner. Donor/requester actions are disabled.
3. **Admin** opens the queue, views the ID and proof, checks that the name and blood type match, and approves or rejects with remarks.
4. **Rejected:** the user sees the remarks, clicks **Re-upload**, and goes back to Pending.
5. **Approved:** the banner disappears and everything unlocks.

### 2.2 Switching modes
- The navbar shows "🩸 Donor mode | Switch to Requester" (or the reverse). One click saves `ActiveMode` and redirects to that dashboard.
- A user in donor cooldown can still switch to Requester mode and post. **Requests have no limit.**

### 2.3 Donor mode
1. Dashboard shows availability, location status ("Location shared 2 hours ago" or "Using Pasig (approx.)"), cooldown, and the nearest requests.
2. **Share my location** → the browser asks for permission → saved (must be in Metro Manila).
3. Browse requests, **nearest first** (optional max distance). Each card shows the blood type, hospital, distance, urgency, and deadline. The hospital pin can be viewed on a map.
4. **Accept** → confirmation: *"Your name, mobile number and shared location will be visible to this requester only."*
5. After completion: added to history and the next eligible date is shown.

### 2.4 Requester mode
1. **Post request:** initials and blood type, then type and select an available blood bank. Its city and location are filled from the directory and shown on the map. Enter units, urgency and deadline.
2. **Details:** "1 of 2 units completed". Compatible donors nearest first (blood type, city, ≈ distance, no contact). Accepted donors with **mobile number + map pin**.
3. **Mark completed** per donor. **Mark fulfilled** when done (manual).

### 2.5 Admin
Verification queue → review page (documents side by side) → approve/reject · Users (filter, lock) · Requests (remove) · Stats.

## 3. User stories

### Account
| ID | Story | AC |
|---|---|---|
| US-1 | As a new user, I want to register once with my details and documents. | One form. Gmail, mobile, and Metro Manila city are validated. Two uploads ≤ 5 MB (JPG/PNG/PDF). |
| US-2 | As a user, I want to know my verification status. | Banner + `/Verification` page with remarks. |
| US-3 | As a rejected user, I want to re-upload. | New Pending submission. Old one kept for the audit trail. |
| US-4 | As a user, I want to switch between donating and requesting without a second account. | 1-click switch. Dashboards change. No re-login. |

### Donor mode
| ID | Story | AC |
|---|---|---|
| US-D1 | As a donor, I want to share my location so I see the nearest requests first. | Button → browser permission → saved. Rejected outside Metro Manila. Can clear it. |
| US-D2 | As a donor, I want to turn availability off. | 1 click. I disappear from requester lists right away. |
| US-D3 | As a donor, I want to see only requests my blood can help, closest first. | Compatible, open, verified requesters only, not mine, sorted by km. |
| US-D4 | As a donor, I want to know why and how far. | "Your O− … · 2.4 km away". |
| US-D5 | As a donor, I want my number and location hidden until I agree. | Not in any pre-accept response, including the page source. |
| US-D6 | As a donor, I want to see when I can donate again. | Next eligible date = last completed donation + 3 months. |

### Requester mode
| ID | Story | AC |
|---|---|---|
| US-R1 | As a requester, I want to choose the hospital's blood bank so nearby donors see it first. | Selected from the Metro Manila blood bank directory; its saved pin is used, or the city centroid with an "approx." label. |
| US-R2 | As a requester, I want to post as often as I need. | No posting limit or cooldown. |
| US-R3 | As a requester, I want nearby compatible donors. | Sorted by distance. Shows ≈ km + city. No contact. |
| US-R4 | As a requester, I want accepted donors' number and location. | Only on my own request details page. |
| US-R5 | As a requester, I want to track units. | "X of Y units completed". Fulfilled is manual. |

### Admin
| ID | Story | AC |
|---|---|---|
| US-A1 | As an admin, I want to review IDs and blood type proofs. | Inline viewer. Approve/reject with remarks. Reviewer and date saved. |
| US-A2 | As an admin, I want to remove fake requests. | → Removed. Gone from all lists. |
| US-A3 | As an admin, I want stats by blood type and city. | Dashboard counts. |

## 4. Wireframes (low-fi)

### Registration
```
┌──────────────────────── Create your DUG+ONG account ─────────────────────┐
│ Full name (as on your ID) [_______________________]                       │
│ Gmail                     [__________@gmail.com___]                       │
│ Mobile number             [09_________]                                   │
│ House no., street, brgy   [_______________________]                       │
│ City (Metro Manila)       [ Pasig                ▾]                       │
│ Blood type                [ O−                   ▾]                       │
│ Government ID             [Choose file…] JPG/PNG/PDF ≤ 5 MB               │
│ Blood type proof          ( ) Blood donor card ( ) Medical certificate    │
│                           ( ) Blood type certification  [Choose file…]    │
│ Password / Confirm        [********] [********]                           │
│ [✓] I agree to the privacy notice                                         │
│                                         [ Submit for verification ]       │
└──────────────────────────────────────────────────────────────────────────┘
```

### Donor dashboard
```
┌──────────────────────────────────────────────────────────────────────┐
│ DUG+ONG   🩸 Donor mode  [Switch to Requester]   Dashboard  History ▾ │
├──────────────────────────────────────────────────────────────────────┤
│ ✔ Verified    [ O− ]  Pasig                                           │
│ Available [■■ ON]   📍 Location shared 2h ago [Update] [Clear]        │
│ Next eligible: Now ✔                                                  │
├──────────────────────────────────────────────────────────────────────┤
│ NEAREST REQUESTS FOR YOUR BLOOD               Max distance [Any ▾]    │
│ ┌──────────────────────────────────────────────────────────────────┐ │
│ │ 1.8 km  [A+] CRITICAL  The Medical City · Pasig · 2 units          │ │
│ │ Your O− blood is compatible with this A+ request.                  │ │
│ │ Deadline Nov 27, 5:00 PM   [View map] [Decline] [Accept]           │ │
│ └──────────────────────────────────────────────────────────────────┘ │
│ ┌──────────────────────────────────────────────────────────────────┐ │
│ │ 11 km   [O−] HIGH  Manila hospital · 1 unit                        │ │
│ └──────────────────────────────────────────────────────────────────┘ │
├──────────────────────────────────────────────────────────────────────┤
│ For coordination only. Always confirm with the hospital or blood bank.│
└──────────────────────────────────────────────────────────────────────┘
```

### Requester: request details
```
┌──────────────────────────────────────────────────────────────────────┐
│ Request #12 [A+] CRITICAL  MATCHED     1 of 2 units completed          │
│ J.D.C. · The Medical City · Pasig     [Mark Fulfilled] [Cancel]        │
│ ┌──────────────── map ────────────────┐                                │
│ │  🏥 hospital pin   🧍 accepted donor │                                │
│ └──────────────────────────────────────┘                               │
│ ACCEPTED DONORS                                                        │
│ Paolo R.  O−  1.8 km  0917 xxx xxxx   [Mark Completed] [Cancel]        │
│ COMPATIBLE DONORS NEARBY (contact hidden until they accept)            │
│ ≈ 2.5 km · Pasig · A+ exact    ≈ 4 km · Mandaluyong · O+              │
└──────────────────────────────────────────────────────────────────────┘
```
