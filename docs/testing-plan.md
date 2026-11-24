# DUG+ONG — Testing Plan

## 1. Strategy

| Level | Tool | Scope |
|---|---|---|
| **Unit** | xUnit (+ FluentAssertions optional) | `BloodCompatibilityService`, `DonationCooldownService`, status-transition rules |
| **Integration** | xUnit + EF Core **SQLite in-memory** (or a LocalDB test DB) | `DonorMatchingService`, `DonationResponseService`, `BloodRequestService` ownership queries |
| **Manual / UAT** | Browser, seeded data | Acceptance script in [`prd.md` §7](prd.md#7-acceptance-criteria-mvp-demo-script) |
| **Responsive** | Browser dev tools | 375 px, 768 px, 1280 px |

Test project: `Dugtong.Tests` (xUnit), added to the solution and referencing `Dugtong`.

```powershell
dotnet new xunit -n Dugtong.Tests -o ..\Dugtong.Tests
dotnet sln add ..\Dugtong.Tests\Dugtong.Tests.csproj
dotnet add ..\Dugtong.Tests reference .\Dugtong.csproj
dotnet test
```

> SQLite in-memory doesn't behave exactly like SQL Server, for example in date functions and case sensitivity. Run the cooldown/matching integration tests against LocalDB at least once before each milestone demo.

## 2. Unit tests

### BloodCompatibilityService
| # | Case | Expected |
|---|---|---|
| U1 | All 64 donor/recipient pairs (`[Theory]` + `MemberData`) | Matches the matrix in `blood-compatibility.md` |
| U2 | `CanDonateTo(O−)` | 8 types |
| U3 | `CanDonateTo(AB+)` | `[AB+]` |
| U4 | `CanReceiveFrom(AB+)` | 8 types |
| U5 | `CanReceiveFrom(O−)` | `[O−]` |
| U6 | `CanReceiveFrom(A+)` | `{O−, O+, A−, A+}` |
| U7 | Consistency between the three methods | Holds for all pairs |

### DonationCooldownService (fixed `TimeProvider`)
| # | Last donation | Today | Expected |
|---|---|---|---|
| U8 | none | any | Eligible, next = null |
| U9 | 2026-08-24 | 2026-11-24 | Eligible |
| U10 | 2026-08-25 | 2026-11-24 | Cooldown, next = 2026-11-25 |
| U11 | 2026-08-31 | 2026-11-30 | Eligible (AddMonths clamps) |
| U12 | Two donations | — | Uses the **latest** |
| U13 | Accepted but not completed | — | Ignored (no history) |

## 3. Integration tests

| # | Scenario | Expected |
|---|---|---|
| I1 | Donor A+ / request A+ | Match, `IsExactMatch = true` |
| I2 | Donor O− / request A+ | Match, explanation "Your O− blood is compatible with this A+ request." |
| I3 | Donor B+ / request A+ | No match |
| I4 | Donor unavailable | No match |
| I5 | Donor in cooldown | No match |
| I6 | Request deadline passed (status still Open) | No match, not listed as open |
| I7 | Request Fulfilled | No match |
| I8 | Requester not verified | Request not shown to donors. `CreateAsync` fails. |
| I9 | Sorting with mixed types/cities/urgency | Exact → same city → Critical → nearest deadline |
| I10 | Accept → request Open becomes Matched | ✔ |
| I11 | Accept twice | Single row (unique index), friendly error |
| I12 | Accept creates no DonationHistory | Count unchanged |
| I13 | Complete → DonationHistory created, response Completed, in one transaction | ✔ |
| I14 | Complete by a different requester | Fails / null |
| I15 | Details by a non-owner requester | null → 404 |
| I16 | Compatible-donor projection | Has no contact number |
| I17 | Contact shown after Accept, hidden after Cancel | ✔ |
| I18 | Latest verification Rejected after an earlier Approved | Not verified |

## 4. Manual test checklist

- [ ] Register Donor / Requester. Correct role assigned and redirected.
- [ ] Donor without a profile is redirected to create one.
- [ ] Availability toggle works and updates matches immediately.
- [ ] Unverified requester cannot reach Create (UI **and** direct POST via dev tools).
- [ ] Admin approve/reject works. Remarks are shown to the requester.
- [ ] Patient full name cannot be entered (initials validation).
- [ ] Past deadline is rejected on create.
- [ ] Expired request shows as Expired and is gone from donor lists.
- [ ] Contact is hidden before accept and visible after, only to the owner.
- [ ] Tampering with IDs in URLs/forms returns 404.
- [ ] All POST forms have anti-forgery tokens (remove the token → 400).
- [ ] Disclaimer footer is visible on all main pages.
- [ ] Blood types display as `O−`, not `ONegative`.
- [ ] Layout works at 375 px wide.
- [ ] Seed data is all fake.

## 5. Bug reporting

GitHub Issue with the label `bug`, plus: steps to reproduce, expected vs actual, role used, screenshot (fake data only), and the milestone.
