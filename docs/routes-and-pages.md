# DUG+ONG — Routes, Pages & ViewModels

Conventional routing: `{controller=Home}/{action=Index}/{id?}`. Identity pages live under `/Identity/Account/*`.

Legend: **GET** pages render a view · **POST** actions need an anti-forgery token and redirect (PRG pattern).

---

## 1. Public

| Method | Route | Action | Notes |
|---|---|---|---|
| GET | `/` | `Home/Index` | Landing page: what DUG+ONG does, "Register as Donor / Requester" |
| GET | `/Home/Compatibility` | `Home/Compatibility` | Public compatibility chart (from `BloodCompatibilityService`) |
| GET | `/Home/Privacy` | `Home/Privacy` | Privacy notice |
| GET/POST | `/Identity/Account/Register` | Identity | Scaffolded. Adds `FullName` and a role radio (Donor/Requester). |
| GET/POST | `/Identity/Account/Login`, `/Logout` | Identity | Default |

## 2. Shared

| Method | Route | Roles | Action |
|---|---|---|---|
| GET | `/Dashboard` | any signed-in user | Redirect → `/Donor/Dashboard`, `/BloodRequest/Dashboard` (Requester), or `/Admin` |

## 3. Donor — `DonorController` `[Authorize(Roles="Donor")]`

| Method | Route | Purpose | ViewModel |
|---|---|---|---|
| GET | `/Donor/Dashboard` | Donor dashboard | `DonorDashboardViewModel` |
| GET | `/Donor/Profile/Create` | First-time profile | `DonorProfileViewModel` |
| POST | `/Donor/Profile/Create` | Save profile | `DonorProfileViewModel` |
| GET | `/Donor/Profile/Edit` | Edit own profile | `DonorProfileViewModel` |
| POST | `/Donor/Profile/Edit` | Save | `DonorProfileViewModel` |
| POST | `/Donor/ToggleAvailability` | Flip `IsAvailable` | — |
| GET | `/Donor/Requests?city=` | "Where your blood is needed" | `IReadOnlyList<MatchResultViewModel>` |

The profile routes have no `{id}`. The donor always edits **their own** profile, found by the current user's ID.

## 4. Requester — `BloodRequestController`

| Method | Route | Roles | Purpose | ViewModel |
|---|---|---|---|---|
| GET | `/BloodRequest/Dashboard` | Requester | Requester dashboard | `RequesterDashboardViewModel` |
| GET | `/BloodRequest/Create` | Requester (verified) | New request form | `BloodRequestViewModel` |
| POST | `/BloodRequest/Create` | Requester (verified) | Save (service re-checks verification) | `BloodRequestViewModel` |
| GET | `/BloodRequest/Edit/{id}` | Requester (owner) | Edit an Open request | `BloodRequestViewModel` |
| POST | `/BloodRequest/Edit/{id}` | Requester (owner) | Save | `BloodRequestViewModel` |
| GET | `/BloodRequest/Details/{id}` | Requester (owner), Admin | Request + compatible donors + accepted donors' contact | `RequestDetailsViewModel` |
| POST | `/BloodRequest/Fulfil/{id}` | Requester (owner), Admin | Mark Fulfilled | — |
| POST | `/BloodRequest/Cancel/{id}` | Requester (owner) | Cancel (→ Removed) | — |

An unverified requester who visits `/BloodRequest/Create` is redirected to `/RequesterVerification/Submit` with a message.

## 5. Verification — `RequesterVerificationController` `[Authorize(Roles="Requester")]`

| Method | Route | Purpose |
|---|---|---|
| GET | `/RequesterVerification/Submit` | Form (note to admin) + current status |
| POST | `/RequesterVerification/Submit` | Create a Pending row (blocked if one is already Pending or Approved) |

## 6. Responses — `DonationResponseController`

| Method | Route | Roles | Purpose |
|---|---|---|---|
| POST | `/DonationResponse/Accept/{requestId}` | Donor | Accept (re-checks eligibility) |
| POST | `/DonationResponse/Decline/{requestId}` | Donor | Decline |
| POST | `/DonationResponse/Cancel/{responseId}` | Donor (own), Requester (owner of request) | Cancel an Accepted response |
| POST | `/DonationResponse/Complete/{responseId}` | Requester (owner of request), Admin | Mark Completed + create history. Body: `DonationDate` |

## 7. History — `DonationHistoryController`

| Method | Route | Roles | Purpose |
|---|---|---|---|
| GET | `/DonationHistory/Mine` | Donor | Own donations |
| GET | `/DonationHistory/Received` | Requester | Donations received across own requests |

## 8. Admin — `AdminController` `[Authorize(Roles="Admin")]`

| Method | Route | Purpose | ViewModel |
|---|---|---|---|
| GET | `/Admin` | Admin dashboard + stats | `AdminDashboardViewModel` |
| GET | `/Admin/Verifications` | Pending list | `VerificationListViewModel` |
| POST | `/Admin/Verifications/{id}/Approve` | Approve | — |
| POST | `/Admin/Verifications/{id}/Reject` | Reject (remarks required) | `ReviewVerificationViewModel` |
| GET | `/Admin/Users?role=&q=` | User list | `UserListViewModel` |
| POST | `/Admin/Users/{id}/Lock` / `Unlock` | Identity lockout | — |
| GET | `/Admin/Requests?status=` | All requests | `RequestModerationViewModel` |
| POST | `/Admin/Requests/{id}/Remove` | Remove spam/invalid (→ Removed) | — |

Use `[HttpPost("...")]` attribute routes for the nested admin paths, or flatten them to `/Admin/ApproveVerification/{id}`. Pick one style and use it everywhere.

---

## 9. ViewModels

### `DonorProfileViewModel`
```csharp
[Required, Display(Name = "Blood type")] public BloodType? BloodType { get; set; }
[Required, StringLength(100)] public string City { get; set; } = "";
[Required, RegularExpression(@"^(09|\+639)\d{9}$", ErrorMessage = "Use 09XXXXXXXXX")]
[Display(Name = "Contact number")] public string ContactNumber { get; set; } = "";
[Display(Name = "Available to donate")] public bool IsAvailable { get; set; } = true;
```

### `BloodRequestViewModel`
```csharp
public int? BloodRequestId { get; set; }
[Required, StringLength(10), RegularExpression(@"^[A-Za-z]\.?([A-Za-z]\.?){0,4}$",
  ErrorMessage = "Initials only, e.g. J.D.C.")] public string PatientInitials { get; set; } = "";
[Required, Display(Name = "Blood type needed")] public BloodType? BloodType { get; set; }
[Required, StringLength(150)] public string Hospital { get; set; } = "";
[Required, StringLength(100)] public string City { get; set; } = "";
[Range(1, 10)] public int UnitsNeeded { get; set; } = 1;
[Required] public Urgency Urgency { get; set; } = Urgency.Normal;
[Required, DataType(DataType.DateTime)] public DateTime Deadline { get; set; }   // future check in service
```

### `MatchResultViewModel`
```csharp
// Donor-side fields (a request)
public int BloodRequestId { get; set; }
public string RequestBloodType { get; set; } = "";   // "A+"
public string Hospital { get; set; } = "";
public string City { get; set; } = "";
public Urgency Urgency { get; set; }
public DateTime Deadline { get; set; }
public int UnitsNeeded { get; set; }
public ResponseStatus? MyResponse { get; set; }

// Requester-side fields (a donor), no contact here
public int? DonorProfileId { get; set; }
public string? DonorDisplayName { get; set; }        // first name + last initial
public string DonorBloodType { get; set; } = "";

// Both
public bool IsExactMatch { get; set; }
public bool IsSameCity { get; set; }
public string Explanation { get; set; } = "";        // "Your O− blood is compatible with this A+ request."
```

### `RequestDetailsViewModel`
Request fields, `CompletedUnits`, `IReadOnlyList<MatchResultViewModel> CompatibleDonors`, and `IReadOnlyList<AcceptedDonorViewModel> AcceptedDonors` (`ResponseId`, `FullName`, `BloodType`, `City`, **`ContactNumber`**, `Status`, `ResponseDate`). `AcceptedDonors` is the **only** ViewModel that carries a contact number, and it is filled only after the ownership check.

### `DonorDashboardViewModel`
`FullName`, `BloodType`, `City`, `IsAvailable`, `HasProfile`, `LastDonationDate?`, `NextEligibleDate?`, `IsInCooldown`, `CompatibleRequests` (top 5), `ActiveResponses`, `History` (`DonationDate`, `Hospital`, `RequestBloodType`).

### `RequesterDashboardViewModel`
`VerificationStatus?`, `VerificationRemarks?`, `ActiveRequests` (each with status, units, accepted count, completed count, compatible-donor count), `ClosedRequests`, `ReceivedDonations` (donor display name, date, request).

### `AdminDashboardViewModel`
`PendingVerificationsCount`, `DonorsByBloodType` (`Dictionary<BloodType,int>`), `OpenRequests`, `MatchedRequests`, `FulfilledRequests`, `ExpiredRequests`, `CompletedDonations`, `TotalDonors`, `TotalRequesters`, `RecentRequests`.

---

## 10. Views

```
Views/
├── Shared/
│   ├── _Layout.cshtml              (nav by role, TempData alerts, disclaimer footer)
│   ├── _DisclaimerFooter.cshtml
│   ├── _BloodTypeBadge.cshtml
│   ├── _UrgencyBadge.cshtml
│   ├── _MatchCard.cshtml           (explanation text + badges)
│   └── _ValidationScriptsPartial.cshtml
├── Home/        Index, Compatibility, Privacy
├── Donor/       Dashboard, CreateProfile, EditProfile, Requests
├── BloodRequest/ Dashboard, Create, Edit, Details
├── RequesterVerification/ Submit
├── DonationHistory/ Mine, Received
└── Admin/       Index, Verifications, Users, Requests
```
