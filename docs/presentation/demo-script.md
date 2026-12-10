# DUG+ONG Live Demo Script (8 to 10 minutes)

Presenter's script for the issue #50 demo. Rehearsed end to end over HTTP against a fresh throwaway database on 2026-11-25. Every account is fake (`@dugtong.test`). The password for each account is the value you set in User Secrets (`Seed:AdminPassword` for the admin, `Seed:DemoPassword` for everyone else). Do not read passwords out loud or show them on the projector.

## Pre-demo checklist (do this 30 minutes before)

1. Fresh database, from the folder that contains `Dugtong.csproj`:
   ```powershell
   dotnet restore
   dotnet ef database drop --force
   dotnet ef database update
   ```
   If you use a separate demo database, set `ConnectionStrings:DefaultConnection` in User Secrets first (see `docs/setup-guide.md` section 3).
2. User secrets, both set (the seed is skipped without them):
   ```powershell
   dotnet user-secrets set "Seed:AdminPassword" "<fake-admin-password>"
   dotnet user-secrets set "Seed:DemoPassword"  "<fake-demo-password>"
   ```
   Write the two passwords on paper or in a password manager, not in a file in the repo.
3. Start the app in Development: `dotnet run --launch-profile https` (https://localhost:7179). Run `dotnet dev-certs https --trust` once if the browser warns. Watch the console for "Demo data seeded".
4. Seeded data is relative to the time you first start the app (deadlines are 2 to 7 days out; the cooldown account donated 1 month before). Start fresh on the demo day, or the "open" requests will have expired.
5. Browser: Chrome or Edge, zoom 125 percent, one window, bookmarks bar hidden, notifications off. Use three browser profiles or one normal plus two private windows so you can be signed in as the admin, a donor and a requester at the same time. All start **logged out**.
6. Internet must be on (Leaflet tiles load from OpenStreetMap, Leaflet itself from unpkg). Open `/Donor/Requests` once beforehand to warm the tiles.
7. DevTools, Sensors, Location: set Manila (14.5995, 120.9842) so "Share my location" works without a prompt. Allow location for `localhost`.
8. Open a second tab with `docs/screenshots/` and the backup video, ready to switch to.
9. Close chat apps, mute the laptop, plug in power.

Rehearsed ids on a fresh seed (they are stable on a fresh database): request 1 is the open A+ Critical request in Manila; request 3 is the Matched O- request; request 8 is the one you post live (first new request).

## Demo accounts

| Role in the story | Email | Why |
|---|---|---|
| Admin | `admin@dugtong.test` | Verification queue and statistics |
| Donor (hero) | `donor.oneg@dugtong.test` | O-, Manila, shared location, so distances are exact. Compatible with everything |
| Donor (approximate distance) | `donor.opos@dugtong.test` | O+, Quezon City, no shared location, shows "(approx.)" |
| Requester (hero) | `donor.aneg@dugtong.test` | A-, Pasig, Requester mode. Posts the live request |
| Cooldown example | `donor.apos@dugtong.test` | Donated 1 month ago, still owns an open request |
| Blocked example | `donor.bpos@dugtong.test` | B+, sees no A+ requests |
| Pending example | `donor.pending@dugtong.test` | Appears in the admin queue |

## The script

Times are cumulative. Keep each step to its budget.

### 0:00 Landing and the pitch (1 min)

- URL: `/` (logged out).
- Say: "DUG+ONG coordinates blood donation in Metro Manila. One account, two modes. Everyone is verified by an admin. Matches are sorted by distance."
- Click **Compatibility** in the navbar (`/Home/Compatibility`).
- Audience should notice: the chart shows compatible types, not only identical ones. Note the footer: "For coordination only. Always confirm with the hospital or blood bank."

### 1:00 Registration lands as Pending (1 min)

- Show `/Identity/Account/Register`, or the screenshot `docs/screenshots/02-register.png` (do not fill the whole form live, it is slow).
- Point out: Gmail address, PH mobile, Metro Manila city only, blood type, a government ID upload, a blood type proof upload, privacy checkbox.
- Switch to the screenshot `04-verification-pending.png` (a new user sees "Status: Pending" and cannot post or accept; rehearsed: a new registrant is redirected to `/Verification` when opening the request form).
- Optional live registration: use a fake name, a fake `@gmail.com`, `09170000050` and two tiny PNGs prepared in advance.

### 2:00 Admin approves (1 min)

- Sign in as `admin@dugtong.test`. You land on `/`; click **Dashboard**, then **Verifications** (`/Admin/Verifications`).
- Open the pending row (`donor.pending@dugtong.test`, or the new registrant). Show the two document viewers, the checklist, **Approve**.
- Audience should notice: documents are only viewable by the admin and the owner. (Do not show the real IDs; these are "SAMPLE ID - NOT REAL" images.)
- Click **Approve**, then **Logout**.

### 3:00 Requester posts a request with a pin (1.5 min)

- Sign in as `donor.aneg@dugtong.test` (Requester mode, you land on `/BloodRequest/Dashboard`).
- Click **New request** (`/BloodRequest/Create`). Enter: patient initials `R.T.`, blood type **A+**, units **2**, hospital `Demo Rehearsal Hospital`, city **Manila**, urgency **Critical**, deadline in 3 days. Click the map to drop a pin in Manila (or press "use my location").
- Click save. The request appears at the top of the active list ("0 of 2 units completed"). This becomes request 8.
- Audience should notice: initials only for the patient, the pin is the hospital, and a pin outside Metro Manila is rejected.

### 4:30 Donor sees compatible requests, nearest first (1.5 min)

- In the second window, sign in as `donor.oneg@dugtong.test` and open **Nearest requests** (`/Donor/Requests`).
- Read the card aloud: **"Your O- blood is compatible with this A+ request, 1.2 km away"** (request 1, Demo General Hospital), then the new request (1.6 km, Demo Rehearsal Hospital). Expected order: 1.2 km, 1.6 km, then 6.7 km (the O- request, "matches", not "compatible"), 7.2 km.
- Click the distance filter (5 km) to show the list shrinking.
- Audience should notice: the explanation of why it is compatible, distance sorting, and that this donor is not asked for blood type matching to be identical.
- Switch to `donor.bpos@dugtong.test` in a private window (or show the screenshot): "No open requests match your blood type right now." Also mention that the requester `donor.aneg@dugtong.test` never sees their own request in their donor list.
- Optional: `donor.opos@dugtong.test` shows distances marked "(approx.)" because they have not shared a location.

### 6:00 Privacy before accept (1 min)

- In the requester window, open the new request (`/BloodRequest/Details/8`).
- Show "Compatible donors nearby": the donor appears as "Demo O. - O- - 1.5 km - Manila", with rounded distance and city, and the line "Contact details are shared only after a donor accepts." No phone number, no donor pin.
- Say: a user who is not the requester gets a 404 on this URL (rehearsed with the B+ user).

### 7:00 Accept, then contact is revealed (1 min)

- Donor window: click **Accept** on the Demo Rehearsal Hospital card. The dashboard says "You accepted this request."
- Requester window: refresh `/BloodRequest/Details/8`. Status is **Matched**. Under "Accepted donors" the audience sees the donor's phone number and the donor's pin on the map. The donor has gone from the "compatible donors" list.
- Audience should notice: privacy flips only for the requester of this one request.

### 8:00 Complete, cooldown, fulfilled (1 min)

- Requester window: click **Mark donation completed** (date defaults to today). The page shows "1 of 2 units completed".
- Donor window: refresh `/Donor/Dashboard`. It shows the cooldown: "Next eligible donation date: February 25, 2027" (3 calendar months). Open **My donations** (`/DonationHistory/Mine`) to show the history row. The requester's **Received donations** page lists the same donation.
- Back to the requester: click **Mark fulfilled** on the request. The request becomes Fulfilled and leaves every donor list.
- Say: "A history row only exists once a donation is actually completed. Accepting does not start the cooldown."
- Optional: the cooled-down donor can still switch to Requester mode and post a request. Requesters have no cooldown.

### 9:00 Admin statistics and close (1 min)

- Sign in as `admin@dugtong.test`, open `/Admin`. Show the tiles: pending verifications, users, completed donations, requests by status, users by blood type and city, recent requests.
- Close: "Coordination only. Always confirm with the hospital or blood bank."

## Fallbacks

| Problem | What to do |
|---|---|
| App will not start or database error | Say "let me switch to the recording" and play the backup video. Then use `docs/screenshots/` for specific pages |
| `sqllocaldb` instance will not start (rehearsal hit this once) | Run `sqllocaldb start MSSQLLocalDB` and retry a few times. If it keeps failing, use the backup video |
| Seed accounts cannot log in | The two seed passwords were missing or changed after first seed. Drop and recreate the DB (checklist step 1) |
| Map is grey, or no map | No internet. Continue: the card still shows the distance text. Mention that tiles need internet |
| "Share my location" does nothing | Use `localhost`, allow location in the browser, check DevTools Sensors. Fallback: the registered city centroid is used and labeled "(approx.)" |
| Request list is empty | Fresh seeds expire after 2 to 7 days. Re-seed (drop and update). Or post a new request as `donor.aneg@dugtong.test` |
| Live registration fails | Skip it and show screenshots `02-register.png` and `04-verification-pending.png` |
| A page throws an error | Do not debug live. Go back one page, or switch to the video |
| Screenshots available | `01-home`, `02-register`, `03-compatibility`, `04-verification-pending`, `05-admin-dashboard`, `06-admin-queue`, `07-admin-review`, `08-donor-dashboard`, `09-nearest-requests`, `10-requester-dashboard`, `11-request-details-owner`. Not captured: request details before accept, the create-request map picker, mobile |

## Backup video recording checklist

- [ ] Fresh DB and seeds (pre-demo steps 1 to 3). Record on the same date you will present, so deadlines are valid.
- [ ] Screen recorder at 1080p, 30 fps, microphone checked, system sounds off, only the browser visible.
- [ ] Browser zoom 125 percent, bookmarks and extensions hidden, no real emails or tabs visible.
- [ ] Use only the fake accounts above. Never show a password. Type passwords off-camera or use a password manager that does not reveal them.
- [ ] Follow the script above in order; aim for 8 to 10 minutes with a little slack.
- [ ] Include the registration form being filled and submitted with fake data.
- [ ] Record the donor list with the compatibility sentence and distances clearly on screen for at least 5 seconds.
- [ ] Record the requester details page before and after accept.
- [ ] Record the cooldown date on the donor dashboard.
- [ ] Watch it back for any real names, phone numbers or personal data.
- [ ] Export as MP4, store it on the presenting laptop and a USB drive. Do not commit video files unless the team agrees.
