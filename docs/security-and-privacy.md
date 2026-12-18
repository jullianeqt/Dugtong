# DUG+ONG — Security & Privacy (Revision 2)

Revision 2 adds **government IDs**, **blood type documents**, and **location**. These are the most sensitive data in the app. Treat them carefully, even in a class project.

---

## 1. Data inventory

| Data | Sensitivity | Who can see it |
|---|---|---|
| Password hash | High | Nobody (Identity) |
| **Government ID file** | **Very high** | Owner, Admin |
| **Blood type proof file** (may include medical info) | **Very high** | Owner, Admin |
| Email (Gmail), address line | High | Owner, Admin |
| Mobile number | High | Owner, Admin, requester of a request the donor **accepted** |
| **Donor shared location (lat/lng)** | High | Owner, Admin, requester of a request the donor **accepted** |
| Donor city, blood type, rounded distance | Medium | Requesters viewing compatible donors |
| Full name | Medium | Owner, Admin. Requesters see first name + last initial before accept and the full name after. |
| Hospital name + pin | Low | Compatible verified donors |
| Patient initials | Medium | Request owner, donors viewing the request, Admin |
| Donation history | Medium | Donor, requester of the related request, Admin |

**Never collected:** full patient name, diagnosis, medical records beyond the blood type proof, continuous location tracking.

## 2. Authorization matrix

| Action | Unverified user | Verified user | Request owner | Admin |
|---|:-:|:-:|:-:|:-:|
| Switch mode, edit own profile, view own status/docs | ✔ | ✔ | ✔ | — |
| Share/clear own location, toggle availability | ✔ | ✔ | ✔ | — |
| See compatible requests | — | ✔ | (not own) | ✔ |
| Accept/decline | — | ✔ (not own request) | — | — |
| Create request | — | ✔ | — | — |
| Edit/cancel request (cancel and admin removal are soft deletes to `Removed`; admin removal requires and stores a reason; the owner sees the reason, never the admin's identity) | — | — | ✔ | ✔ (remove) |
| See donor contact + pin | — | — | ✔ (accepted donors only) | ✔ |
| Mark completed / fulfilled | — | — | ✔ | ✔ |
| View anyone's documents | — | — | — | ✔ |
| Approve/reject, lock users, remove requests | — | — | — | ✔ |

Rules:
1. A fallback authorization policy requires a signed-in user for every endpoint. Only the home pages, static assets, Login and Register are anonymous.
2. Writes use the **`VerifiedAccount`** policy **and** a service re-check.
3. Ownership lives in the **query**: `.Where(r => r.RequesterId == userId)`.
4. For resources that aren't yours, return **`NotFound()`**.
5. The current user always comes from `UserManager.GetUserId(User)`, never from form fields.
6. ViewModels only. Never bind entities (so `Status`, `ActiveMode` tricks, `RequesterId`, and `IsVerified` can't be over-posted).
7. **Mode is not a permission.** Never write `if (user.ActiveMode == Requester) allow…`.

## 3. Contact & location disclosure

The disclosure lives in one place: `IDonationResponseService.GetAcceptedDonorsAsync(bloodRequestId, userId, isAdmin)`. It throws `KeyNotFoundException` for an unknown request and `UnauthorizedAccessException` unless the caller owns the request or is an admin. `IRequestDetailsService` builds the details page and calls it only for the owner or an admin; a donor viewing the same page gets no donor list at all. Simplified:

```csharp
// DonationResponseService.GetAcceptedDonorsAsync
var request = await _db.BloodRequests.FindAsync(id);                // missing → KeyNotFoundException
if (!isAdmin && request.RequesterId != userId)
    throw new UnauthorizedAccessException();                         // backstop: IRequestDetailsService checks first and returns 404

var accepted = await _db.DonationResponses
    .Where(x => x.BloodRequestId == id &&
               (x.ResponseStatus == ResponseStatus.Accepted || x.ResponseStatus == ResponseStatus.Completed))
    .Select(x => new AcceptedDonorViewModel {
        FullName    = x.DonorProfile.User.FullName,
        PhoneNumber = x.DonorProfile.User.PhoneNumber!,               // only here
        Latitude    = x.DonorProfile.User.Latitude,                   // only here
        Longitude   = x.DonorProfile.User.Longitude,
        // ...
    }).ToListAsync();
```

- The compatible-donor list (before accept) **never selects** phone or coordinates into the ViewModel. Distance is computed on the server and **rounded to 0.5 km**, so an exact position can't be triangulated from repeated views.
- After a **Cancel**, the donor's contact and pin disappear again.
- After a **Completed** donation, they stay visible to that requester in history (needed for follow-up). Remove the coordinates from history views if the team prefers.

## 4. File upload security

| Risk | Mitigation |
|---|---|
| Malicious file types | Allow-list `.jpg .jpeg .png .pdf`, **and** check magic bytes (`FF D8 FF`, `89 50 4E 47`, `25 50 44 46`). Reject everything else. |
| Huge uploads | 5 MB per file (`MaxFileBytes`), plus the request body limit in `FormOptions` |
| Path traversal | Never use the uploaded file name in a path. Save as `{Guid}.{ext}`. Keep `OriginalFileName` for display only. |
| Direct access | Stored in the database (`UploadedFiles`, D-43), **not** `wwwroot`. Served only by `/Verification/Document/{id}` (owner) and `/Admin/Document/{id}` (admin), as a stream with `X-Content-Type-Options: nosniff`. |
| Script in PDFs/images | Display inline in an `<iframe sandbox>` / `<img>`. Never with `Html.Raw`. |
| Leaking into Git | Add `App_Data/uploads/` to `.gitignore`. Seeds generate "SAMPLE — NOT REAL" images at runtime. |
| Orphan files | Registration saves files first, then the DB in a transaction. If the DB step fails, delete the files. |

## 5. Location security

| Rule | How |
|---|---|
| Consent | Only on a button click (`getCurrentPosition`). No `watchPosition`, no background tracking. |
| Validation | Server checks the Metro Manila bounds and the lat/lng ranges. |
| Precision | Stored to 5 decimals. Pre-accept lists show only distance rounded to 0.5 km + city. |
| Right to remove | "Clear location" sets lat/lng to null. |
| Transport | Geolocation requires HTTPS (already enabled). |
| Map tiles | Requested by the browser from OpenStreetMap. Only the map area is sent, never user IDs. |

## 6. OWASP basics

| Risk | Mitigation |
|---|---|
| Broken access control | Matrix §2, ownership in queries, 404 for others, integration tests |
| CSRF | Global `AutoValidateAntiforgeryTokenAttribute`. Sensitive actions (mode switch, verification resubmit/attach, all admin POSTs) also carry `[ValidateAntiForgeryToken]`. JS location posts go through a form with the token. |
| Duplicate form submission | **Post/Redirect/Get (PRG).** Every successful POST ends with `RedirectToAction` (or a local `returnUrl` redirect), and status messages ride on `TempData`, so a browser refresh never resubmits the form. Failed validation returns the same view with `ModelState` errors. |
| XSS | Razor encoding. No `Html.Raw` on user input. |
| SQL injection | EF LINQ only |
| Brute force | Identity lockout (5 attempts) |
| Secrets | User Secrets for `Seed:AdminPassword` and `Seed:DemoPassword`. Seed accounts exist only in Development and have no fallback password |
| Error leakage | Developer page in Development only |

## 7. Privacy (Philippine Data Privacy Act, RA 10173)

Collecting government IDs means the app processes **sensitive personal information** under RA 10173. For the class build:

1. **Privacy notice** on `/Home/Privacy` and a **required consent checkbox** on Register. It explains what is collected (ID, blood type proof, contact, location), why (verification and matching), who sees it (admins; requesters only after you accept), and how to request deletion.
2. **Data minimization.** Patient initials only. Location only when the user shares it. No extra ID fields typed into the DB (the ID stays an image).
3. **Purpose limitation.** IDs are used only for verification. Contact and location only for the accepted request.
4. **Retention.** Default: keep documents while the account exists and delete them when it's deleted (PRD Q7).
5. **Fake data only** in the repo, screenshots, and demos.

A real public launch would also need a Data Protection Officer, encryption at rest for documents, a breach response plan, and possibly registration with the National Privacy Commission (check the NPC's current rules). These are out of scope here but worth mentioning in the presentation.
