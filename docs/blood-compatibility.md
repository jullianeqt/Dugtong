# Blood Type Compatibility & Matching

This document is the reference for **Milestone 07**. The table below is the **single source of truth**. It is implemented once, in `Services/BloodCompatibilityService.cs`. Never hard-code compatibility in controllers or views.

> ⚠️ Compatibility shown by DUG+ONG is for **coordination only**. It is **not** a substitute for hospital or blood bank screening and crossmatching.

---

## 1. Red blood cell compatibility table

| Donor | Can donate to | Can receive from |
|---|---|---|
| **O−** | O−, O+, A−, A+, B−, B+, AB−, AB+ *(universal donor)* | O− |
| **O+** | O+, A+, B+, AB+ | O−, O+ |
| **A−** | A−, A+, AB−, AB+ | O−, A− |
| **A+** | A+, AB+ | O−, O+, A−, A+ |
| **B−** | B−, B+, AB−, AB+ | O−, B− |
| **B+** | B+, AB+ | O−, O+, B−, B+ |
| **AB−** | AB−, AB+ | O−, A−, B−, AB− |
| **AB+** | AB+ | All types *(universal recipient)* |

### Matrix view (✔ = donor row can give to recipient column)

| Donor ↓ / Recipient → | O− | O+ | A− | A+ | B− | B+ | AB− | AB+ |
|---|:-:|:-:|:-:|:-:|:-:|:-:|:-:|:-:|
| **O−**  | ✔ | ✔ | ✔ | ✔ | ✔ | ✔ | ✔ | ✔ |
| **O+**  |   | ✔ |   | ✔ |   | ✔ |   | ✔ |
| **A−**  |   |   | ✔ | ✔ |   |   | ✔ | ✔ |
| **A+**  |   |   |   | ✔ |   |   |   | ✔ |
| **B−**  |   |   |   |   | ✔ | ✔ | ✔ | ✔ |
| **B+**  |   |   |   |   |   | ✔ |   | ✔ |
| **AB−** |   |   |   |   |   |   | ✔ | ✔ |
| **AB+** |   |   |   |   |   |   |   | ✔ |

Total compatible pairs: **27** of 64. Unit tests should check all 64.

### The rule behind the table

A donor can give to a recipient when:
1. **ABO:** every antigen the donor has (A, B) is also in the recipient's type. O has none, so it fits everyone.
2. **Rh:** an Rh− recipient can only receive Rh− blood. An Rh+ recipient can receive either.

---

## 2. Enum

```csharp
// Models/Enums/BloodType.cs
using System.ComponentModel.DataAnnotations;

public enum BloodType
{
    [Display(Name = "O−")]  ONegative  = 0,
    [Display(Name = "O+")]  OPositive  = 1,
    [Display(Name = "A−")]  ANegative  = 2,
    [Display(Name = "A+")]  APositive  = 3,
    [Display(Name = "B−")]  BNegative  = 4,
    [Display(Name = "B+")]  BPositive  = 5,
    [Display(Name = "AB−")] ABNegative = 6,
    [Display(Name = "AB+")] ABPositive = 7
}
```

Store it as an `int` (the EF Core default). Use a small `GetDisplayName()` extension or `Html.GetEnumSelectList<BloodType>()` for dropdowns so users never see `ONegative`.

> Use the real minus sign `−` (U+2212) in display names to match the docs, or a plain hyphen `-` if you prefer. Pick one and use it everywhere.

---

## 3. Service

```csharp
public interface IBloodCompatibilityService
{
    IReadOnlyList<BloodType> CanDonateTo(BloodType donor);
    IReadOnlyList<BloodType> CanReceiveFrom(BloodType recipient);
    bool IsCompatible(BloodType donor, BloodType recipient);
}
```

Reference implementation (a lookup table, so it matches §1 exactly):

```csharp
public class BloodCompatibilityService : IBloodCompatibilityService
{
    private static readonly IReadOnlyDictionary<BloodType, BloodType[]> DonateTo =
        new Dictionary<BloodType, BloodType[]>
        {
            [BloodType.ONegative]  = Enum.GetValues<BloodType>(),
            [BloodType.OPositive]  = [BloodType.OPositive, BloodType.APositive, BloodType.BPositive, BloodType.ABPositive],
            [BloodType.ANegative]  = [BloodType.ANegative, BloodType.APositive, BloodType.ABNegative, BloodType.ABPositive],
            [BloodType.APositive]  = [BloodType.APositive, BloodType.ABPositive],
            [BloodType.BNegative]  = [BloodType.BNegative, BloodType.BPositive, BloodType.ABNegative, BloodType.ABPositive],
            [BloodType.BPositive]  = [BloodType.BPositive, BloodType.ABPositive],
            [BloodType.ABNegative] = [BloodType.ABNegative, BloodType.ABPositive],
            [BloodType.ABPositive] = [BloodType.ABPositive],
        };

    public IReadOnlyList<BloodType> CanDonateTo(BloodType donor) => DonateTo[donor];

    public IReadOnlyList<BloodType> CanReceiveFrom(BloodType recipient) =>
        DonateTo.Where(kv => kv.Value.Contains(recipient)).Select(kv => kv.Key).ToList();

    public bool IsCompatible(BloodType donor, BloodType recipient) =>
        DonateTo[donor].Contains(recipient);
}
```

Register it as a **singleton** (it holds no state): `builder.Services.AddSingleton<IBloodCompatibilityService, BloodCompatibilityService>();`

---

## 4. Cooldown

```csharp
public interface IDonationCooldownService
{
    DateTime? GetLastDonationDate(int donorProfileId);
    DateTime? GetNextEligibleDate(int donorProfileId);   // null = eligible now
    bool IsInCooldown(int donorProfileId, DateTime today);
}
```

- Cooldown length: **3 calendar months**, using `lastDonationDate.AddMonths(3)`.
- A donor is **eligible** when they have no completed donations, **or** `today >= lastDonationDate.AddMonths(3)`.
- Use **only** `DonationHistory.DonationDate`. Never use the Accept date.
- Inject time through `TimeProvider` (built into .NET) so tests can fix "today".

Examples:

| Last donation | Next eligible | On 2026-11-24 |
|---|---|---|
| none | — | Eligible |
| 2026-08-24 | 2026-11-24 | Eligible (same day counts) |
| 2026-09-01 | 2026-12-01 | In cooldown |
| 2026-08-31 | 2026-11-30 | In cooldown (`AddMonths` clamps to month end) |

---

## 5. Matching rules

A donor is a **match** for a request only when **all six** are true:

| # | Rule | Source |
|---|---|---|
| 1 | `IsCompatible(donor.BloodType, request.BloodType)` | `BloodCompatibilityService` |
| 2 | `donor.IsAvailable == true` | `DonorProfile` |
| 3 | Not in cooldown | `DonationCooldownService` |
| 4 | `request.Status` is `Open` or `Matched`, **and** `request.Deadline > now` | `BloodRequest` |
| 5 | **Both** the donor and the requester have a latest `AccountVerification` that is **Approved** | `AccountVerificationService` |
| 6 | `donor.UserId != request.RequesterId` (no self-matching) | — |

**Location is not a compatibility rule.** It decides the **order**: closest first. See [`location-and-distance.md`](location-and-distance.md).

### Sort order
1. **Distance**, nearest first (Haversine km. Uses the city centroid if no location was shared.)
2. Exact blood type match first (`donor.BloodType == request.BloodType`)
3. Urgency: Critical → High → Normal
4. Nearest deadline first

### Explanation text
Every match card shows **why** it matched and **how far** it is:

| Case | Text |
|---|---|
| Exact | "Your **A+** blood is an exact match for this **A+** request · 1.2 km away." |
| Compatible | "Your **O−** blood is compatible with this **A+** request · 2.4 km away." |
| Approximate | "… · ≈ 3 km away (approx.)" |
| Requester view (before accept) | "**O−** donor, compatible with your **A+** request · ≈ 2.5 km · Pasig" |

### Service

```csharp
public interface IDonorMatchingService
{
    // Donor side: "where your blood is needed", nearest first. Excludes the donor's own requests.
    Task<IReadOnlyList<MatchResultViewModel>> GetCompatibleRequestsForDonorAsync(
        string userId, double? maxKm = null);

    // Requester side: compatible available donors for one request, nearest first.
    // No contact, no coordinates. Distance rounded to 0.5 km.
    Task<IReadOnlyList<MatchResultViewModel>> GetCompatibleDonorsForRequestAsync(
        int bloodRequestId, double? maxKm = null);
}
```

### Query strategy (filter in SQL, sort by distance in memory)

```csharp
var allowedDonorTypes = _compat.CanReceiveFrom(request.BloodType);   // e.g. A+ → [O−, O+, A−, A+]
var today = _time.GetLocalNow().Date;

var candidates = await _db.DonorProfiles
    .Where(d => d.IsAvailable && allowedDonorTypes.Contains(d.BloodType))
    .Where(d => d.UserId != request.RequesterId)
    // verified = latest verification is Approved
    .Where(d => _db.AccountVerifications
        .Where(v => v.UserId == d.UserId)
        .OrderByDescending(v => v.SubmittedAt)
        .Select(v => v.Status)
        .FirstOrDefault() == VerificationStatus.Approved)
    // in cooldown while today < DonationDate + 3 months (EF translates AddMonths to DATEADD(month, ...))
    .Where(d => !d.DonationHistories.Any(h => h.DonationDate.AddMonths(3) > today))
    .Select(d => new { d.DonorProfileId, d.BloodType, d.User.FullName, d.User.City,
                       d.User.Latitude, d.User.Longitude })   // coords used server-side only
    .ToListAsync();

var requestPoint = new GeoPoint((double)request.Latitude, (double)request.Longitude, request.IsLocationApproximate);
var results = candidates
    .Select(c => new { c, km = _distance.Kilometers(_distance.Resolve(c.Latitude, c.Longitude, c.City), requestPoint) })
    .Where(x => maxKm is null || x.km <= maxKm)
    .OrderBy(x => x.km)
    .ThenByDescending(x => x.c.BloodType == request.BloodType)
    .Select(x => /* map to MatchResultViewModel, round km to 0.5, drop coords */)
    .ToList();
```

> ⚠️ Do **not** rewrite this as `DonationDate > today.AddMonths(-3)`. The two forms disagree at month ends because `AddMonths` clamps to the last day of the month. Example: donation on Aug 31, today Nov 30. Aug 31 + 3 months = Nov 30, so the donor is eligible. But Nov 30 − 3 months = Aug 30, and Aug 31 > Aug 30, so the rewritten form says "in cooldown". Always add months to the **donation date**, the same way `DonationCooldownService` does, so the query and the dashboard agree.

---

## 6. Unit tests (Milestone 07)

| Test | Expectation |
|---|---|
| `IsCompatible` over all 64 pairs | Matches the matrix in §1 exactly |
| `CanDonateTo(ONegative)` | All 8 types |
| `CanReceiveFrom(ABPositive)` | All 8 types |
| `CanReceiveFrom(ONegative)` | Only O− |
| Symmetry | For all pairs, `IsCompatible(d, r)` ⇔ `CanDonateTo(d).Contains(r)` ⇔ `CanReceiveFrom(r).Contains(d)` |
| Cooldown: no history | Eligible |
| Cooldown: exactly 3 months | Eligible |
| Cooldown: 3 months minus 1 day | In cooldown |
| Matching excludes unavailable / cooldown / expired / unverified donor / unverified requester / own request | Not returned |
| Matching sort | Distance → exact → urgency → deadline |
| Requester-side results | No contact number or coordinates. Distance rounded to 0.5 km. |
