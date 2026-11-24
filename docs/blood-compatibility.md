# Blood Type Compatibility & Matching

This document is the reference for **Milestone 06**. The table below is the **single source of truth**. It is implemented once, in `Services/BloodCompatibilityService.cs`. Never hard-code compatibility in controllers or views.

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

A donor is a **match** for a request only when **all five** are true:

| # | Rule | Source |
|---|---|---|
| 1 | `IsCompatible(donor.BloodType, request.BloodType)` | `BloodCompatibilityService` |
| 2 | `donor.IsAvailable == true` | `DonorProfile` |
| 3 | Not in cooldown | `DonationCooldownService` |
| 4 | `request.Status` is `Open` or `Matched`, **and** `request.Deadline > now` | `BloodRequest` |
| 5 | The requester has an **Approved** verification | `RequesterVerification` |

**Location is not a compatibility rule.** City is used to **sort** (same city first) and as an optional **filter**.

### Sort order
1. Exact blood type match first (`donor.BloodType == request.BloodType`)
2. Same city first (case-insensitive, trimmed)
3. Urgency: Critical → High → Normal
4. Nearest deadline first

### Explanation text
Every match card shows **why** it matched:

| Case | Text |
|---|---|
| Exact | "Your **A+** blood is an exact match for this **A+** request." |
| Compatible | "Your **O−** blood is compatible with this **A+** request." |
| Requester view | "**O−** donor, compatible with your **A+** request." |
| Same city | Add the badge "📍 Same city" |

### Service

```csharp
public interface IDonorMatchingService
{
    // Donor side: "where your blood is needed"
    Task<IReadOnlyList<MatchResultViewModel>> GetCompatibleRequestsForDonorAsync(
        int donorProfileId, string? cityFilter = null);

    // Requester side: compatible available donors for one request (no contact info)
    Task<IReadOnlyList<MatchResultViewModel>> GetCompatibleDonorsForRequestAsync(
        int bloodRequestId, string? cityFilter = null);
}
```

### Query strategy (keep it in SQL)

```csharp
var allowedDonorTypes = _compat.CanReceiveFrom(request.BloodType);   // e.g. A+ → [O−, O+, A−, A+]
var today = _time.GetLocalNow().Date;

var donors = await _db.DonorProfiles
    .Where(d => d.IsAvailable && allowedDonorTypes.Contains(d.BloodType))
    // in cooldown while today < DonationDate + 3 months (EF translates AddMonths to DATEADD(month, ...))
    .Where(d => !d.DonationHistories.Any(h => h.DonationDate.AddMonths(3) > today))
    .Select(d => new { d.DonorProfileId, d.BloodType, d.City, d.User.FullName })
    .ToListAsync();
// then sort in memory with the rules above and map to MatchResultViewModel
```

> ⚠️ Do **not** rewrite this as `DonationDate > today.AddMonths(-3)`. The two forms disagree at month ends because `AddMonths` clamps to the last day of the month. Example: donation on Aug 31, today Nov 30. Aug 31 + 3 months = Nov 30, so the donor is eligible. But Nov 30 − 3 months = Aug 30, and Aug 31 > Aug 30, so the rewritten form says "in cooldown". Always add months to the **donation date**, the same way `DonationCooldownService` does, so the query and the dashboard agree.

---

## 6. Unit tests (Milestone 06)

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
| Matching excludes unavailable / cooldown / expired / unverified | Not returned |
| Matching sort | Exact → same city → urgency → deadline |
