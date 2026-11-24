# DUG+ONG — Security & Privacy

DUG+ONG handles personal contact details and health-adjacent data (blood types, hospital locations). Treat it with care, even as a school project.

---

## 1. Data inventory

| Data | Sensitivity | Who can see it |
|---|---|---|
| Email, password hash | High | Owner. Admin sees email only. Hash is never shown. |
| Full name | Medium | Owner, Admin. Requesters see the donor's **first name + last initial** before accept and the full name after accept. |
| Donor contact number | **High** | Owner, Admin, and the **requester of a request the donor has Accepted** |
| Donor blood type, city | Medium | Owner, Admin, requesters (as match info) |
| Patient initials | Medium | Request owner, matched donors, Admin |
| Hospital, city, urgency | Low | Compatible donors, owner, Admin |
| Donation history | Medium | Owner donor, the requester of the related request, Admin |
| Verification remarks | Medium | Requester (own), Admin |

**Never collected:** full patient name, diagnosis, medical records, IDs, certificates, photos.

## 2. Authorization matrix

| Action | Donor | Requester | Admin | Server check |
|---|:-:|:-:|:-:|---|
| Edit donor profile | own | — | — | `DonorProfile.UserId == me` |
| See compatible requests | ✔ | — | ✔ | role |
| Accept/decline request | ✔ | — | — | role + eligibility re-check |
| Create request | — | verified | — | `IsVerifiedAsync(me)` |
| Edit/cancel request | — | own | — | `RequesterId == me` |
| View request details + donor contact | — | own | ✔ | `RequesterId == me` **and** response Accepted/Completed |
| Mark completed | — | own | ✔ | `request.RequesterId == me` or Admin |
| Mark fulfilled | — | own | ✔ | same |
| Approve/reject requester | — | — | ✔ | role |
| Remove request, lock user | — | — | ✔ | role |

Rules:
1. **Every** controller has `[Authorize]` or `[Authorize(Roles=...)]`. Only `HomeController` and Identity's login/register pages allow anonymous access.
2. Ownership is checked **in the service query** (`.Where(r => r.RequesterId == userId)`), never only in the view.
3. If a resource isn't yours, return **`NotFound()`**, not `Forbid()`, so other IDs can't be discovered.
4. Never trust IDs from the form for "who am I". Always use `User.FindFirstValue(ClaimTypes.NameIdentifier)` / `UserManager.GetUserId(User)`.
5. Never bind EF entities to forms (prevents over-posting `Status`, `RequesterId`, `IsVerified`…). Use ViewModels only.

## 3. Contact disclosure rule (Business Rule #6)

```csharp
// BloodRequestService.GetDetailsForRequesterAsync
var request = await _db.BloodRequests
    .Where(r => r.BloodRequestId == id && (isAdmin || r.RequesterId == userId))
    .SingleOrDefaultAsync();
if (request is null) return null;                     // → 404

var accepted = await _db.DonationResponses
    .Where(x => x.BloodRequestId == id &&
               (x.ResponseStatus == ResponseStatus.Accepted ||
                x.ResponseStatus == ResponseStatus.Completed))
    .Select(x => new AcceptedDonorViewModel {
        ResponseId    = x.DonationResponseId,
        FullName      = x.DonorProfile.User.FullName,
        ContactNumber = x.DonorProfile.ContactNumber,   // only here
        // ...
    }).ToListAsync();
```

- The compatible-donor list (before accept) **never selects** `ContactNumber`. A projection without the column is safer than hiding it in the view.
- If a donor **cancels**, their contact is no longer shown.
- Test: requester B requests `/BloodRequest/Details/{A's id}` → 404.

## 4. OWASP basics checklist

| Risk | Mitigation |
|---|---|
| Broken access control | §2 matrix, ownership in queries, tests for cross-user access |
| CSRF | `[ValidateAntiForgeryToken]` on all POSTs (or the global `AutoValidateAntiforgeryTokenAttribute`). Forms use the `<form asp-…>` tag helper. |
| XSS | Razor encodes by default. Never use `Html.Raw` on user input. |
| SQL injection | EF Core LINQ only. No string-concatenated SQL. If raw SQL is needed, use `FromSqlInterpolated`. |
| Over-posting | ViewModels. Status fields set only by services. |
| Weak passwords | Identity defaults (6+ chars, digit, upper, lower, non-alphanumeric) |
| Brute force | Identity lockout: `lockoutOnFailure: true` in Login |
| Secrets in repo | Seed passwords in **User Secrets**. `appsettings.json` has only the LocalDB connection string (no password). |
| Transport | `UseHttpsRedirection`, `UseHsts` in production |
| Error leakage | Developer exception page in development only |

## 5. Privacy principles

1. **Data minimization.** Patient initials only. No medical data.
2. **Consent before disclosure.** Contact is shared only on Accept.
3. **Purpose limitation.** Contact numbers are used only to coordinate the specific request.
4. **Fake seed data.** `.test` emails, `0900 000 00xx` numbers, no real names. This rule applies to screenshots in docs and presentations too.
5. **Disclaimer** on every relevant page: **"For coordination only. Always confirm with the hospital or blood bank."**
6. If ever deployed for real users, it would need to comply with the **Philippine Data Privacy Act of 2012 (RA 10173)**: a privacy notice, consent capture, and a way for users to request deletion of their data. This is out of scope for the class build, but the Privacy page should say so.
