# DUG+ONG — Routes, Pages & ViewModels (Revision 2)

Conventional routing: `{controller=Home}/{action=Index}/{id?}`. Identity pages live under `/Identity/Account/*`.

All timestamps, including deadlines, are stored as UTC and shown in Manila time as "(PH time)". The request form takes Manila time and converts it to UTC on save. The donor cooldown uses Manila calendar dates.

**Access legend:** *Anon* = anyone · *User* = signed in with role `User` · *Verified* = `VerifiedAccount` policy · *Owner* = service ownership check · *Admin* = role `Admin`. All POSTs require an anti-forgery token (global filter).

---

## 1. Public & account

| Method | Route | Access | Purpose |
|---|---|---|---|
| GET | `/` | Anon | Landing page |
| GET | `/Home/Compatibility` | Anon | Compatibility chart |
| GET | `/Home/Privacy` | Anon | Privacy notice (what's collected, who sees IDs/location) |
| GET/POST | `/Identity/Account/Register` | Anon | **Scaffolded + extended**: full name, Gmail, mobile, address, city, blood type, ID upload, proof type + upload, password |
| GET/POST | `/Identity/Account/Login`, `/Logout` | Anon/User | Default |
| GET | `/Dashboard` | User/Admin | Redirect by `ActiveMode`, or `/Admin` for admins |
| POST | `/AccountMode/Switch` | User | Toggle Donor ⇄ Requester, then redirect to that dashboard |

## 2. Verification — `VerificationController` [User]

| Method | Route | Purpose |
|---|---|---|
| GET | `/Verification` | Status (Pending/Approved/Rejected), remarks, submitted docs |
| GET | `/Verification/Resubmit` | Form: re-upload ID + proof (allowed when Rejected) |
| POST | `/Verification/Resubmit` | Creates a new Pending verification |
| GET/POST | `/Verification/Attach` | Upload documents for an empty Pending submission created by a name or blood type change |
| GET | `/Verification/Document/{documentId}` | Streams the **owner's** document (or any document for an Admin). Anyone else gets 404 |

## 3. Donor mode — `DonorController` [User]

| Method | Route | Access | Purpose | ViewModel |
|---|---|---|---|---|
| GET | `/Donor/Dashboard` | User | Donor dashboard | `DonorDashboardViewModel` |
| POST | `/Donor/ToggleAvailability` | User | Flip `IsAvailable` | — |
| POST | `/Donor/Location` | User | Save shared lat/lng (Metro Manila check) | `LocationInputModel` |
| POST | `/Donor/Location/Clear` | User | Remove shared location | — |
| GET/POST | `/Donor/Profile/Edit` | User | Address, city, mobile. Blood type/name changes trigger re-verification. | `ProfileEditViewModel` |
| GET | `/Donor/Requests?maxKm=` | User (verification checked in the view) | Compatible requests, nearest first, with map and distance filter (Any / 5 / 10 / 20 km) | `DonorRequestsViewModel` (`IDonorRequestsService`) |

Unverified users get a "Pending verification" panel instead of the request list. `POST /DonationResponse/Accept` still requires the `VerifiedAccount` policy.

## 4. Requester mode — `BloodRequestController`

| Method | Route | Access | Purpose | ViewModel |
|---|---|---|---|---|
| GET | `/BloodRequest/Dashboard` | User | Requester dashboard | `RequesterDashboardViewModel` |
| GET | `/BloodRequest/Create` | Verified | Form: search and select a blood bank from the Metro Manila directory; the map previews its saved location | `BloodRequestViewModel` |
| POST | `/BloodRequest/Create` | Verified | Save (no rate limit) | `BloodRequestViewModel` |
| GET/POST | `/BloodRequest/Edit/{id}` | Verified + Owner | Edit an Open request | `BloodRequestViewModel` |
| GET | `/BloodRequest/Details/{id}` | Owner, Admin, a currently compatible donor, or a donor who accepted/completed it | Request, units X/Y, map. Owner/Admin also get compatible donors (distance only) and accepted donors (contact + map). A donor sees only the request and their own match. Anyone else gets 404 | `RequestDetailsViewModel` (`IRequestDetailsService`) |
| POST | `/BloodRequest/Fulfil/{id}` | Owner or Admin | Mark Fulfilled | — |
| POST | `/BloodRequest/Cancel/{id}` | Verified + Owner | Open request → Removed (soft delete; stores no reason, remover or time) | — |

## 5. Responses — `DonationResponseController`

| Method | Route | Access | Purpose |
|---|---|---|---|
| POST | `/DonationResponse/Accept/{requestId}` | Verified | Accept (re-checks eligibility, not own request) |
| POST | `/DonationResponse/Decline/{requestId}` | Verified | Decline |
| POST | `/DonationResponse/Cancel/{responseId}` | Verified + (response's donor or request owner) | Accepted → Cancelled. A Matched request with no remaining Accepted responses returns to Open |
| POST | `/DonationResponse/Complete/{responseId}` | Request owner or Admin (others get 404) | Completed + one history row in one save. Body: `CompleteDonationViewModel.DonationDate` (not before the accept date, not in the future) |

## 6. History — `DonationHistoryController` [User]

| Method | Route | Purpose |
|---|---|---|
| GET | `/DonationHistory/Mine` | Donations I gave |
| GET | `/DonationHistory/Received` | Donations received for my requests |

## 7. Admin — `AdminController` [Admin]

| Method | Route | Purpose | ViewModel |
|---|---|---|---|
| GET | `/Admin` | Dashboard + stats | `AdminDashboardViewModel` |
| GET | `/Admin/Verifications?status=Pending` | Queue | `VerificationListViewModel` |
| GET | `/Admin/Verifications/{id}` | Review page: user info + document viewer | `VerificationReviewViewModel` |
| GET | `/Admin/Document/{documentId}` | Stream any document (inline) | — |
| POST | `/Admin/Verifications/{id}/Approve` | Approve | — |
| POST | `/Admin/Verifications/{id}/Reject` | Reject (remarks required) | `ReviewDecisionViewModel` |
| GET | `/Admin/Users?q=&city=&bloodType=` | Users (admins and deleted accounts excluded) | `UserListViewModel` |
| POST | `/Admin/Users/{id}/Lock`, `/Unlock` | Identity lockout. An admin cannot lock themselves or another admin. A deleted account cannot be unlocked | — |
| POST | `/Admin/Users/{id}/ResetPassword` | Sets a random temporary password and renders it once (D-40). Not for self, admins or deleted accounts | `PasswordResetViewModel` |
| POST | `/Admin/Users/{id}/Delete` | Anonymizing delete (D-39): personal data, documents and login removed, history kept as "Deleted user". Not for self or admins | — |
| GET | `/Admin/Requests?status=` | All requests | `RequestModerationViewModel` |
| POST | `/Admin/Requests/{id}/Remove` | Form field `reason` (required, 1-500 chars). → Removed (soft delete). Stores reason, admin and UTC time; a missing/blank/too-long reason is rejected and nothing changes. The Removed rows show reason, remover and PH time; the owner's details page shows the reason only | — |

---

## 8. ViewModels

### `RegisterInputModel` (Identity Register page)
```csharp
[Required, StringLength(100), Display(Name = "Full name (as on your ID)")]
public string FullName { get; set; } = "";

[Required, EmailAddress, RegularExpression(@"^[A-Za-z0-9._%+-]+@gmail\.com$",
  ErrorMessage = "Please use a Gmail address (@gmail.com).")]
public string Email { get; set; } = "";

[Required, RegularExpression(@"^(09|\+639)\d{9}$", ErrorMessage = "Use 09XXXXXXXXX")]
[Display(Name = "Mobile number")] public string PhoneNumber { get; set; } = "";

[Required, StringLength(200), Display(Name = "House no., street, barangay")]
public string AddressLine { get; set; } = "";

[Required, Display(Name = "City (Metro Manila)")] public MetroManilaCity? City { get; set; }
[Required, Display(Name = "Blood type")] public BloodType? BloodType { get; set; }

[Required, Display(Name = "Government ID")] public IFormFile? GovernmentId { get; set; }
[Required, Display(Name = "Blood type proof")] public DocumentType? ProofType { get; set; }   // 3 proof types only
[Required] public IFormFile? BloodTypeProof { get; set; }

[Required, StringLength(100, MinimumLength = 8), DataType(DataType.Password)] public string Password { get; set; } = "";
[DataType(DataType.Password), Compare(nameof(Password))] public string ConfirmPassword { get; set; } = "";
[Range(typeof(bool), "true", "true", ErrorMessage = "Please agree to the privacy notice.")]
public bool AgreeToPrivacyNotice { get; set; }
```
The form needs `enctype="multipart/form-data"` and `accept=".jpg,.jpeg,.png,.pdf"`. File size and type are checked again on the server (`FileStorageService`).

### `LocationInputModel`
```csharp
[Range(-90, 90)]  public decimal Latitude  { get; set; }
[Range(-180, 180)] public decimal Longitude { get; set; }
// service also checks IsInsideMetroManila
```

### `BloodRequestViewModel`
```csharp
public int? BloodRequestId { get; set; }
[Required, StringLength(10), RegularExpression(@"^[A-Za-z]\.?([A-Za-z]\.?){0,4}$",
  ErrorMessage = "Initials only, e.g. J.D.C.")] public string PatientInitials { get; set; } = "";
[Required, Display(Name = "Blood type needed")] public BloodType? BloodType { get; set; }
[Required, StringLength(150)] public string Hospital { get; set; } = "";   // display only; the server uses the bank's name
public int? BloodBankId { get; set; }      // selected directory blood bank; required on save (rule 17)
[Required, Display(Name = "City (Metro Manila)")] public MetroManilaCity? City { get; set; }
public decimal? Latitude { get; set; }     // preview only. The server resolves name, city and coordinates from BloodBankId;
public decimal? Longitude { get; set; }    // a bank without a pin uses the city centroid (approximate).
[Range(1, 10)] public int UnitsNeeded { get; set; } = 1;
[Required] public Urgency Urgency { get; set; } = Urgency.Normal;
[Required, DataType(DataType.DateTime)] public DateTime Deadline { get; set; }   // entered as Manila time, stored as UTC
```

### `MatchResultViewModel`
```csharp
// request side (donor viewing)
public int BloodRequestId { get; set; }
public string RequestBloodType { get; set; } = "";
public string Hospital { get; set; } = "";
public string City { get; set; } = "";
public decimal? HospitalLatitude { get; set; }     // hospital pin is OK to show donors
public decimal? HospitalLongitude { get; set; }
public Urgency Urgency { get; set; }
public DateTime Deadline { get; set; }
public int UnitsNeeded { get; set; }
public ResponseStatus? MyResponse { get; set; }

// donor side (requester viewing) — NO contact, NO coordinates
public int? DonorProfileId { get; set; }
public string? DonorDisplayName { get; set; }      // "Paolo R."
public string DonorBloodType { get; set; } = "";
public string? DonorCity { get; set; }

// both
public double DistanceKm { get; set; }             // rounded to 0.5 on the requester side
public bool IsDistanceApproximate { get; set; }
public bool IsExactMatch { get; set; }
public string Explanation { get; set; } = "";
```

### `RequestDetailsViewModel`
Request fields + hospital lat/lng, `IsLocationApproximate`, `CompletedUnits`, `UnitsNeeded` (shown as "X of Y units completed"), `IsOwner`, `IsAdminViewer`, `CompatibleDonors` (`MatchResultViewModel`, no contact), `MyMatch` (the viewing donor's own match) and `AcceptedDonors` (`AcceptedDonorViewModel`: `ResponseId`, `FullName`, `BloodType`, `City`, **`PhoneNumber`**, **`Latitude?`**, **`Longitude?`**, `LocationUpdatedAt?`, `Status`, `ResponseDate`). `AcceptedDonorViewModel` is the **only** ViewModel that carries a donor's contact or coordinates. It is filled by `IDonationResponseService.GetAcceptedDonorsAsync`, which checks that the caller is the request owner or an admin (and returns Accepted and Completed donors only).

### `DonorDashboardViewModel`
`FullName`, `BloodType`, `City`, `VerificationStatus?`, `VerificationRemarks?`, `IsAvailable`, `HasSharedLocation` (from `LocationUpdatedAtUtc`), `LastDonationDate?`, `NextEligibleDate?`, `InCooldown`, `NearestRequests` + `NearestRequestsEmptyReason`, `ActiveResponses` (`DonorResponseItem`), `History`. Built by `IDashboardService.BuildDonorAsync`.

### `RequesterDashboardViewModel`
`VerificationStatus?`, `IsVerified`, `Active` and `Closed` (`RequesterRequestItem`: status, units X of Y, accepted count, nearest compatible donor distance), `ReceivedDonations`. Built by `IDashboardService.BuildRequesterAsync`. It never carries donor contact or coordinates.

### `VerificationReviewViewModel` (admin)
User: `FullName`, `Email`, `PhoneNumber`, `AddressLine`, `City`, `DeclaredBloodType`, `SubmittedAt`, previous attempts. `Documents` (`DocumentId`, `DocumentType`, `ContentType`, `OriginalFileName`). PDFs open in an `<iframe>` and images in an `<img>`, both pointing at `/Admin/Document/{id}`.

### `AdminDashboardViewModel`
A single `Stats` (`AdminStats`, from `IAdminDashboardService.GetStatsAsync`): `PendingVerifications`, `TotalUsers`, `UsersByBloodType`, `UsersByCity`, `RequestsByStatus` (effective status, expiry applied read-only), `CompletedDonations`, `RecentRequests`. User list and lock/unlock are in the same service; the verification queue is `IAdminVerificationQueryService`.

---

## 9. Views

```
Views/
├── Shared/
│   ├── _Layout.cshtml            (navbar: mode badge + Switch button, alerts, disclaimer)
│   ├── _ModeSwitch.cshtml
│   ├── _VerificationBanner.cshtml
│   ├── _DisclaimerFooter.cshtml
│   ├── _SiteNav.cshtml, _BottomNav.cshtml, _SiteFooter.cshtml, _AlertsBell.cshtml, _Alerts.cshtml, _HospitalSearch.cshtml, _GoogleMapsLoader.cshtml, _LeafletAssets.cshtml
│   ├── _BloodTypeBadge.cshtml, _UrgencyBadge.cshtml, _DistanceBadge.cshtml, _StatusBadge.cshtml
│   ├── _MatchCard.cshtml
│   └── _Map.cshtml               (Leaflet container + data attributes)
├── Home/          Index, Compatibility, Privacy
├── Verification/  Index, Resubmit, Attach, _DocumentForm
├── Donor/         Dashboard, EditProfile, Requests
├── BloodRequest/  Dashboard, Create, Edit, Details, _RequestForm
├── DonationResponse/ _RespondButtons
├── DonationHistory/ Mine, Received
├── BloodBanks/    Index
├── BloodDrives/   Index, Details
├── Stories/       Index
├── Admin/         Index, Verifications, Review, Users, Requests
└── AdminContent/  list and form views for blood banks, blood drives and stories
Areas/Identity/Pages/Account/Register.cshtml(.cs)   (scaffolded + extended)
wwwroot/js/location.js, wwwroot/js/map.js, wwwroot/js/directory-map.js, wwwroot/css/directory.css
```

---

## 9. Pages added with the Make frontend integration (2026-12-11)

| Method | Route | Access | Purpose |
|---|---|---|---|
| GET | `/Home/Help` | Anon | Help Center: searchable FAQ, `#myths` Myth or Fact cards, `#contact` (optional `Support:Email`) |
| GET | `/Home/Safety`, `/Home/Terms` | Anon | Legal pages, sharing tabs with `/Home/Privacy` |
| GET | `/Home/Eligibility` | Anon | "Can I donate?" guide, answered in the browser, nothing stored |
| GET | `/Home/Index?type=`, `/Home/Compatibility?type=` | Anon | Compatibility explorer works without JS via `?type=` |
| GET | `/BloodRequest/Dashboard?tab=` | User | Tabs: all, active, fulfilled, closed |
| GET | `/Alerts?filter=` | User | Activity feed derived on read (no table): account, donor, requester |
| GET | `/Admin/Donations?from=&to=` | Admin | Completed donations by Manila date range |
| GET | `/Admin/Donations/Export?from=&to=` | Admin | CSV export (formula-injection safe) |
| GET | `/Admin/Verifications?status=&q=` | Admin | Queue now has a name/email search |
| GET | `/Identity/Account/Login` | Anon | Scaffolded, styled login (same behaviour as Identity UI) |
| GET | `/Identity/Account/ForgotPassword` | Anon | Explains that reset by e-mail is off (no e-mail sender is configured) |

No schema changes or migrations were needed. UI conventions: [ui-style-guide.md](ui-style-guide.md). Maps setup: [google-maps-setup.md](google-maps-setup.md).

---

## 10. Directories (Revision 3, 2026-12-12)

Blood drives cover the whole Philippines. Blood banks, accounts and requests are Metro Manila only (D-32, Revision 4). Decisions: D-27 to D-33 in [decisions.md](decisions.md). The Hospitals finder (`/Hospitals`) and the request-form prefill (`/BloodRequest/Create?hospital=&lat=&lng=&city=`) are removed (D-31).

### Public — `BloodBanksController`, `BloodDrivesController`, `StoriesController` [Anon]

| Method | Route | Purpose | ViewModel |
|---|---|---|---|
| GET | `/BloodBanks?city=` | Blood bank finder: list and Leaflet map, optional city filter | `BloodBankFinderViewModel` |
| GET | `/BloodDrives` | Upcoming blood drives (not yet ended), soonest first, with a map | `BloodDriveListViewModel` |
| GET | `/BloodDrives/{id}` | Drive details; an ended drive is marked as ended | `BloodDriveDetailsViewModel` |
| GET | `/BloodDrives/{id}/calendar.ics` | Downloads the drive as an `.ics` file (`text/calendar`, `blood-drive-{id}.ics`). Nothing is stored | — |
| GET | `/Stories` | Published stories, newest first | `StoryListViewModel` |

### Admin content — `AdminContentController` [Admin]

One **Content** item in the admin nav opens `/Admin/BloodBanks`. POSTs redirect to the list with a success or error message; invalid input re-renders the form with its errors.

| Method | Route | Purpose | ViewModel |
|---|---|---|---|
| GET | `/Admin/BloodBanks` | Blood bank list | — |
| GET/POST | `/Admin/BloodBanks/New` | Add a blood bank in one of the 17 Metro Manila LGUs (pin optional; if given, inside the Metro Manila bounds) | `BloodBankFormViewModel` |
| GET/POST | `/Admin/BloodBanks/{id}/Edit` | Edit a blood bank | `BloodBankFormViewModel` |
| POST | `/Admin/BloodBanks/{id}/Delete` | Delete a blood bank | — |
| GET | `/Admin/BloodDrives` | All drives, latest start first | — |
| GET/POST | `/Admin/BloodDrives/New` | Add a drive. Times are Manila time; the end must be after the start and in the future | `BloodDriveFormViewModel` |
| GET/POST | `/Admin/BloodDrives/{id}/Edit` | Edit a drive (end after start) | `BloodDriveFormViewModel` |
| POST | `/Admin/BloodDrives/{id}/Delete` | Delete a drive | — |
| GET | `/Admin/Stories` | All stories, published or not | — |
| GET/POST | `/Admin/Stories/New` | Add a story: title, text, optional credited photo, published flag | `StoryFormViewModel` |
| GET/POST | `/Admin/Stories/{id}/Edit` | Edit a story. Publishing sets the publish date; unpublishing clears it | `StoryFormViewModel` |
| POST | `/Admin/Stories/{id}/Delete` | Delete a story | — |

Migration: `AddDirectories` (see [database-design.md](database-design.md)).
