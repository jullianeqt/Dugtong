# DUG+ONG — Routes, Pages & ViewModels (Revision 2)

Conventional routing: `{controller=Home}/{action=Index}/{id?}`. Identity pages live under `/Identity/Account/*`.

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
| GET | `/Verification/Document/{documentId}` | Streams **own** document only (Owner check → else 404) |

## 3. Donor mode — `DonorController` [User]

| Method | Route | Access | Purpose | ViewModel |
|---|---|---|---|---|
| GET | `/Donor/Dashboard` | User | Donor dashboard | `DonorDashboardViewModel` |
| POST | `/Donor/ToggleAvailability` | User | Flip `IsAvailable` | — |
| POST | `/Donor/Location` | User | Save shared lat/lng (Metro Manila check) | `LocationInputModel` |
| POST | `/Donor/Location/Clear` | User | Remove shared location | — |
| GET/POST | `/Donor/Profile/Edit` | User | Address, city, mobile. Blood type/name changes trigger re-verification. | `ProfileEditViewModel` |
| GET | `/Donor/Requests?maxKm=` | Verified | Compatible requests, nearest first | `IReadOnlyList<MatchResultViewModel>` |

Unverified users get a "Pending verification" panel instead of the request list.

## 4. Requester mode — `BloodRequestController`

| Method | Route | Access | Purpose | ViewModel |
|---|---|---|---|---|
| GET | `/BloodRequest/Dashboard` | User | Requester dashboard | `RequesterDashboardViewModel` |
| GET | `/BloodRequest/Create` | Verified | Form with map pin / "use my location" | `BloodRequestViewModel` |
| POST | `/BloodRequest/Create` | Verified | Save (no rate limit) | `BloodRequestViewModel` |
| GET/POST | `/BloodRequest/Edit/{id}` | Verified + Owner | Edit an Open request | `BloodRequestViewModel` |
| GET | `/BloodRequest/Details/{id}` | Owner or Admin | Request, units X/Y, compatible donors, accepted donors (contact + map) | `RequestDetailsViewModel` |
| POST | `/BloodRequest/Fulfil/{id}` | Owner or Admin | Mark Fulfilled | — |
| POST | `/BloodRequest/Cancel/{id}` | Owner | → Removed | — |

## 5. Responses — `DonationResponseController`

| Method | Route | Access | Purpose |
|---|---|---|---|
| POST | `/DonationResponse/Accept/{requestId}` | Verified | Accept (re-checks eligibility, not own request) |
| POST | `/DonationResponse/Decline/{requestId}` | Verified | Decline |
| POST | `/DonationResponse/Cancel/{responseId}` | Owner (donor or request owner) | Cancel Accepted |
| POST | `/DonationResponse/Complete/{responseId}` | Request owner or Admin | Completed + history. Body: `DonationDate` |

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
| GET | `/Admin/Users?q=&city=&bloodType=` | Users | `UserListViewModel` |
| POST | `/Admin/Users/{id}/Lock`, `/Unlock` | Identity lockout | — |
| GET | `/Admin/Requests?status=` | All requests | `RequestModerationViewModel` |
| POST | `/Admin/Requests/{id}/Remove` | → Removed | — |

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
[Required, StringLength(150)] public string Hospital { get; set; } = "";
[Required, Display(Name = "City (Metro Manila)")] public MetroManilaCity? City { get; set; }
public decimal? Latitude { get; set; }     // from map pin / GPS. Null → city centroid (approximate).
public decimal? Longitude { get; set; }
[Range(1, 10)] public int UnitsNeeded { get; set; } = 1;
[Required] public Urgency Urgency { get; set; } = Urgency.Normal;
[Required, DataType(DataType.DateTime)] public DateTime Deadline { get; set; }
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
Request fields + hospital lat/lng, `CompletedUnits`, `UnitsNeeded` (shown as "X of Y units completed"), `CompatibleDonors` (`MatchResultViewModel`), and `AcceptedDonors` (`AcceptedDonorViewModel`: `ResponseId`, `FullName`, `BloodType`, `City`, **`PhoneNumber`**, **`Latitude?`**, **`Longitude?`**, `LocationUpdatedAt?`, `Status`, `ResponseDate`). This is the **only** ViewModel that carries a donor's contact or coordinates, and it is filled only after the ownership check.

### `DonorDashboardViewModel`
`FullName`, `BloodType`, `City`, `VerificationStatus`, `VerificationRemarks?`, `IsAvailable`, `HasSharedLocation`, `LocationUpdatedAt?`, `LastDonationDate?`, `NextEligibleDate?`, `IsInCooldown`, `NearestRequests` (top 5), `ActiveResponses`, `History`.

### `RequesterDashboardViewModel`
`VerificationStatus`, `ActiveRequests` (status, units X of Y, accepted count, nearest compatible donor distance), `ClosedRequests`, `ReceivedDonations`.

### `VerificationReviewViewModel` (admin)
User: `FullName`, `Email`, `PhoneNumber`, `AddressLine`, `City`, `DeclaredBloodType`, `SubmittedAt`, previous attempts. `Documents` (`DocumentId`, `DocumentType`, `ContentType`, `OriginalFileName`). PDFs open in an `<iframe>` and images in an `<img>`, both pointing at `/Admin/Document/{id}`.

### `AdminDashboardViewModel`
`PendingVerifications`, `UsersByBloodType`, `UsersByCity`, `RequestsByStatus`, `CompletedDonations`, `TotalUsers`, `RecentRequests`.

---

## 9. Views

```
Views/
├── Shared/
│   ├── _Layout.cshtml            (navbar: mode badge + Switch button, alerts, disclaimer)
│   ├── _ModeSwitch.cshtml
│   ├── _VerificationBanner.cshtml
│   ├── _DisclaimerFooter.cshtml
│   ├── _BloodTypeBadge.cshtml, _UrgencyBadge.cshtml, _DistanceBadge.cshtml
│   ├── _MatchCard.cshtml
│   └── _Map.cshtml               (Leaflet container + data attributes)
├── Home/          Index, Compatibility, Privacy
├── Verification/  Index, Resubmit
├── Donor/         Dashboard, EditProfile, Requests
├── BloodRequest/  Dashboard, Create, Edit, Details
├── DonationHistory/ Mine, Received
└── Admin/         Index, Verifications, Review, Users, Requests
Areas/Identity/Pages/Account/Register.cshtml(.cs)   (scaffolded + extended)
wwwroot/js/location.js, wwwroot/js/map.js
```
