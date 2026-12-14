# DUG+ONG — Testing Plan (Revision 2)

## 1. Strategy

| Level | Tool | Scope |
|---|---|---|
| **Unit** | NUnit | Compatibility, cooldown, distance/bounds, file validation, status transitions |
| **Integration** | NUnit + EF Core on in-memory SQLite, plus an ASP.NET Core test host (`WebApplicationFactory`) for HTTP-level authorization, gating and disclosure tests | Matching, verification gating, ownership/disclosure queries, registration transaction |
| **Manual / UAT** | Browser + seeded data | Acceptance script in [`prd.md` §7](prd.md#7-acceptance-criteria-mvp-demo-script) |
| **Responsive** | Dev tools | 375 / 768 / 1280 px |

```powershell
dotnet test        # 796 tests; needs no database server and no secrets
```

The project is `Dugtong.Tests/` (already in `Dugtong.slnx`). Layout:

| Folder | Contents |
|---|---|
| `Services/` | One test class per service (compatibility, cooldown, distance, file storage, matching, verification, requests, responses, history, dashboards, admin, policy) plus controller tests |
| `Integration/` | HTTP tests through the real pipeline: `AuthorizationHttpTests`, `GatingHttpTests`, `DisclosureHttpTests`, `MatchingHttpTests`, `RegistrationHttpTests` |
| `ViewModels/` | Registration validation, verification status view model |
| `Infrastructure/` | `TestDbFactory`, `DugtongWebFactory` (SQLite in memory) |

> SQLite translates some date arithmetic differently from SQL Server. Before each demo, also run the manual checklist (§4) against a SQL Server LocalDB database with the demo seed data.

## 2. Unit tests

### Compatibility
| # | Case | Expected |
|---|---|---|
| U1 | All 64 pairs | Matches the matrix (27 compatible) |
| U2–U6 | `CanDonateTo(O−)`=8, `CanDonateTo(AB+)`=[AB+], `CanReceiveFrom(AB+)`=8, `CanReceiveFrom(O−)`=[O−], `CanReceiveFrom(A+)`={O−,O+,A−,A+} | ✔ |
| U7 | The three methods agree | All pairs |

### Cooldown (fixed `TimeProvider`)
| # | Last donation | Today | Expected |
|---|---|---|---|
| U8 | none | any | Eligible |
| U9 | 2026-08-24 | 2026-11-24 | Eligible |
| U10 | 2026-08-25 | 2026-11-24 | Cooldown, next 2026-11-25 |
| U11 | 2026-08-31 | 2026-11-30 | Eligible |
| U12 | Two donations | — | Uses the latest |
| U13 | Accepted only | — | No cooldown |
| U14 | Donor in cooldown | — | **Can still create a request** |

### Distance & bounds
| # | Case | Expected |
|---|---|---|
| U15 | Haversine Manila ↔ Makati centroids | ≈ 6.6 km |
| U16 | Same point | 0 |
| U17 | `IsInsideMetroManila(14.5995, 120.9842)` | true |
| U18 | `IsInsideMetroManila(14.20, 121.00)` | false |
| U19 | No shared location | City centroid, approximate |
| U20 | Rounding 2.26 km → 2.5, 0.3 → "< 0.5" | ✔ |

### File validation
| # | Case | Expected |
|---|---|---|
| U21 | Valid PDF/PNG/JPG ≤ 5 MB | Accepted |
| U22 | 5 MB + 1 byte | Rejected |
| U23 | `.exe` renamed to `.pdf` (bad magic bytes) | Rejected |
| U24 | Filename `../../web.config` | Saved as a GUID. Original name not used as a path. |

## 3. Integration tests

### Verification gating
| # | Scenario | Expected |
|---|---|---|
| I1 | Registration creates user + DonorProfile + Pending verification + 2 docs | All saved, role `User` |
| I2 | Registration DB failure | No user, files deleted |
| I3 | Unverified user creates a request | Fails |
| I4 | Unverified user accepts | Fails |
| I5 | Unverified donor | Not in any match list |
| I6 | Approve → verified. Reject → not verified. Resubmit → Pending. | ✔ |
| I7 | Blood type change after approval | New Pending, not verified |
| I8 | Gmail rule: `x@yahoo.com` | Validation error |
| I9 | City outside the enum (posted value 99) | Validation error |

### Matching & distance
| # | Scenario | Expected |
|---|---|---|
| I10 | O− donor / A+ request | Match + explanation + km |
| I11 | B+ donor / A+ request | No match |
| I12 | Unavailable / cooldown / expired / fulfilled / removed | No match |
| I13 | Own request | Not in own donor list. Accept is rejected. |
| I14 | Sorting: 1 km O+ vs 5 km A+ (A+ request) | 1 km first |
| I15 | Equal distance | Exact type first, then urgency, then deadline |
| I16 | Requester's donor list | No phone, no coordinates in the ViewModel |
| I17 | Location POST outside Metro Manila | Rejected |

### Responses & disclosure
| # | Scenario | Expected |
|---|---|---|
| I18 | Accept → Open becomes Matched | ✔ |
| I19 | Accept twice | One row, friendly error |
| I20 | Accept creates no history | ✔ |
| I21 | Complete → history + Completed (one transaction). "X of Y" updates. | ✔ |
| I22 | Complete by a non-owner | Fails |
| I23 | Details by a non-owner | 404 |
| I24 | Contact + pin after Accept, hidden after Cancel | ✔ |
| I25 | `/Verification/Document/{otherUsersDoc}` | 404 |
| I26 | `/Admin/Document/{id}` as a non-admin | 403/redirect |
| I27 | Mode switch doesn't change what the server allows | ✔ |

## 4. Manual checklist

- [ ] Register with each proof type. Uploads over 5 MB and wrong types are rejected with clear messages.
- [ ] A non-Gmail address is rejected. A mobile number in the wrong format is rejected. Only the 17 cities are in the dropdown.
- [ ] Pending banner appears. Donor/requester actions are disabled.
- [ ] Admin views a PDF and an image inline. Approve/reject works. Remarks are shown to the user.
- [ ] Mode switch works and the badge updates.
- [ ] "Share my location": the permission prompt appears, the location saves, and "Clear" works. A spoofed outside location (dev tools → Sensors) is rejected.
- [ ] Create request with a map pin and with "use my location". The no-pin fallback shows "approx."
- [ ] Lists are sorted nearest first. Distance labels are correct.
- [ ] Contact + map hidden before accept, visible after (owner only), hidden after cancel.
- [ ] URL tampering returns 404 for requests and documents.
- [ ] A user in cooldown can still post a request.
- [ ] Expired requests are hidden from donors.
- [ ] `App_Data/uploads` doesn't appear in `git status`.
- [ ] Disclaimer on all main pages. Blood types show as `O−`. City names show ñ.
- [ ] 375 px layout, including the map.
- [ ] All seed data is fake ("SAMPLE — NOT REAL" docs).
- [ ] Screenshots under `docs/screenshots/` show only seed data.

## 5. QA sign-off results (issue #57, 2026-11-25)

Run before the PostgreSQL move, against the real app on a throwaway SQL Server LocalDB database, with fake seed data, driven over HTTP (register with multipart uploads, antiforgery tokens, cookie jars).

| PRD §7 step | Result |
|---|---|
| 1 Register (Gmail, mobile, Pasig, O−, ID + donor card) → Pending, cannot post/accept | Pass |
| 2 Admin views both documents inline, approves (reject with remarks also checked) | Pass |
| 3 Requester mode, post A+ x2 Critical with Manila pin | Pass |
| 4 O− donor shares location, sees "compatible … km away" | Pass |
| 5 B+, unverified and the requester themselves do not see it | Pass |
| 6 Nearest first, "(approx.)" without shared location | Pass |
| 7 Before accept: no phone, no donor coordinates | Pass |
| 8 Accept → Matched, phone + pin visible to the requester | Pass |
| 9 Other user 404 on request, other user's document 404, non-admin blocked on admin document | Pass |
| 10 Complete → history row, cooldown (next eligible 2027-02-25), "1 of 2 units completed" | Pass |
| 11 Donor in cooldown can still post a request | Pass |
| 12 Fulfil | Pass |
| 13 Past deadline → Expired, hidden from donors, stored status updated on read | Pass |
| 14 Location POST and request pin outside Metro Manila rejected | Pass |
| 15 Admin stats match the database counts | Pass |

SQL Server translation: `DATEADD(month, 3, MAX(DonationDate)) <= @today`, the `WhereVerified` subquery and the matching queries translate and behave correctly. Boundaries checked: donated exactly 3 months ago is eligible, 3 months minus 1 day is in cooldown.

Bug found and fixed: the admin dashboard "Posted" column was shifted by +8 hours.

Not checked: 375 px layout, map rendering and the DevTools Sensors spoof (no browser run).
