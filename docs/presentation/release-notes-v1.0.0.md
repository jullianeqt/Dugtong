# DUG+ONG v1.0.0

The first complete release of DUG+ONG, a blood donation coordination web app for Metro Manila. It is an ASP.NET Core MVC (.NET 11) app using EF Core, SQL Server LocalDB, ASP.NET Core Identity, and Razor with Bootstrap and Leaflet.

> For coordination only. Always confirm with the hospital or blood bank.

## Features

**Accounts and verification**
- One account with a **Donor ⇄ Requester mode switch**. The mode changes only the UI; permissions come from verification and ownership.
- Registration requires a Gmail address, a PH mobile number, a Metro Manila city, a blood type, a government ID and a blood type proof (JPG, PNG or PDF, up to 5 MB).
- **Admin verification:** a queue, an inline document viewer, and approve or reject with remarks. Users can check their status, resubmit after a rejection, and re-verify after a name or blood type change.
- Only verified accounts can post requests, accept requests, or appear in matches.

**Requests and matching**
- **Creating requests:** blood requests take a Leaflet pin picker (Metro Manila only), urgency, units and a deadline.
- **Editing requests:** the owner can edit or cancel. Requests expire automatically on read, and the owner marks them fulfilled manually, with "X of Y units completed" shown.
- **Matching** uses the red-cell compatibility table, so it isn't limited to identical blood types. A match also requires:
  - the donor is available;
  - the donor is out of the 3-calendar-month cooldown;
  - both sides are verified;
  - the request isn't the donor's own.
- **Sort order:** results are sorted by Haversine distance, then exact type, then urgency, then deadline. Each result shows why it matches and how far away it is; approximate distances are labelled.

**The donation flow**
- Donors accept or decline. A donor's contact details and map pin are shown **only after they accept, and only to that request's owner** (or an admin). The server enforces this.
- Either the donor or the requester can cancel an accepted response, which hides the contact again.
- The requester marks the donation completed. That records `DonationHistory` and starts the donor's cooldown.

**Dashboards and admin**
- Donor, Requester and Admin dashboards, plus donation history pages.
- **Admin tools:**
  - statistics by blood type, city and status;
  - user lock and unlock;
  - request moderation, where removing a request requires a reason and records who removed it and when.

## Quality

- **543 automated tests:** service tests on SQLite, plus HTTP integration tests that log in through Identity with antiforgery tokens.
- **QA sign-off:** all 15 acceptance steps passed against the real app on SQL Server LocalDB, including the date logic as SQL Server runs it.
- **Demo data:** all of it is fake, under `@dugtong.test`.

## Upgrading a development database

All timestamps are stored in UTC and shown in Manila time. Databases created before this release hold local-time request rows, so recreate them:

```powershell
dotnet ef database drop --force
dotnet ef database update
dotnet user-secrets set "Seed:AdminPassword" "<fake-password>"
dotnet user-secrets set "Seed:DemoPassword" "<fake-password>"
```

See [docs/setup-guide.md](../setup-guide.md).

## Known limitations

- **Scope:** web only and limited to Metro Manila. There is no notifications, SMS, chat or routing feature.
- **Not medical:** the app doesn't screen eligibility or crossmatch blood.
- **Not manually checked:** the 375 px phone layout and the map rendering were reviewed in code only.
- **Not hosted:** there is no public deployment; that is optional issue #58.
- **Before a real launch,** RA 10173 compliance would need a DPO, NPC registration and encryption at rest (see `docs/security-and-privacy.md`).
