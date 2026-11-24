# DUG+ONG — Database Design

| | |
|---|---|
| **Engine** | SQL Server LocalDB |
| **Database** | `DugOngDB` |
| **Approach** | EF Core Code-First + Migrations |
| **Context** | `Dugtong.Data.ApplicationDbContext : IdentityDbContext<ApplicationUser>` |
| **First domain migration** | `InitialBloodDonationSchema` |

---

## 1. ER diagram

```mermaid
erDiagram
    AspNetUsers ||--o| DonorProfiles : "has (Donor)"
    AspNetUsers ||--o{ BloodRequests : "posts (Requester)"
    AspNetUsers ||--o{ RequesterVerifications : "submits"
    AspNetUsers |o--o{ RequesterVerifications : "reviews (Admin)"
    DonorProfiles ||--o{ DonationResponses : "responds"
    BloodRequests ||--o{ DonationResponses : "receives"
    DonorProfiles ||--o{ DonationHistories : "donated"
    BloodRequests |o--o{ DonationHistories : "fulfilled by"

    AspNetUsers {
        nvarchar450 Id PK
        nvarchar100 FullName
        nvarchar256 Email
        nvarchar256 UserName
        string PasswordHash "Identity-managed"
    }
    DonorProfiles {
        int DonorProfileId PK
        nvarchar450 UserId FK "unique"
        int BloodType "enum"
        nvarchar100 City
        nvarchar20 ContactNumber
        bit IsAvailable
        datetime2 CreatedAt
        datetime2 UpdatedAt
    }
    BloodRequests {
        int BloodRequestId PK
        nvarchar450 RequesterId FK
        nvarchar10 PatientInitials
        int BloodType "enum, needed"
        nvarchar150 Hospital
        nvarchar100 City
        int UnitsNeeded
        int Urgency "enum"
        datetime2 Deadline
        int Status "enum"
        datetime2 CreatedAt
    }
    DonationResponses {
        int DonationResponseId PK
        int DonorProfileId FK
        int BloodRequestId FK
        int ResponseStatus "enum"
        datetime2 ResponseDate
    }
    DonationHistories {
        int DonationHistoryId PK
        int DonorProfileId FK
        int BloodRequestId FK "nullable"
        date DonationDate
        nvarchar50 DonationType
        nvarchar150 Hospital
        datetime2 CreatedAt
    }
    RequesterVerifications {
        int RequesterVerificationId PK
        nvarchar450 RequesterId FK
        nvarchar450 AdminId FK "nullable"
        int Status "enum"
        datetime2 SubmittedAt
        datetime2 DateVerified "nullable"
        nvarchar500 Remarks "nullable"
    }
```

Identity's own tables (`AspNetRoles`, `AspNetUserRoles`, `AspNetUserClaims`, `AspNetUserLogins`, `AspNetUserTokens`, `AspNetRoleClaims`) already exist from the scaffold migration `00000000000000_CreateIdentitySchema` and are not shown.

## 2. Enums

| Enum | Values (stored as `int`) |
|---|---|
| `BloodType` | `ONegative`=0, `OPositive`=1, `ANegative`=2, `APositive`=3, `BNegative`=4, `BPositive`=5, `ABNegative`=6, `ABPositive`=7 |
| `Urgency` | `Normal`=0, `High`=1, `Critical`=2 |
| `RequestStatus` | `Open`=0, `Matched`=1, `Fulfilled`=2, `Expired`=3, *(optional)* `Removed`=4 |
| `ResponseStatus` | `Pending`=0, `Accepted`=1, `Declined`=2, `Completed`=3, `Cancelled`=4 |
| `VerificationStatus` | `Pending`=0, `Approved`=1, `Rejected`=2 |

`Urgency` values go up with severity, so `OrderByDescending(r => r.Urgency)` gives Critical → High → Normal.

## 3. Tables

### 3.1 `AspNetUsers` (ApplicationUser)
| Column | Type | Rules |
|---|---|---|
| *(Identity columns)* | | Managed by Identity |
| `FullName` | `nvarchar(100)` | Required |

### 3.2 `DonorProfiles`
| Column | Type | Rules |
|---|---|---|
| `DonorProfileId` | `int` identity | PK |
| `UserId` | `nvarchar(450)` | FK → `AspNetUsers.Id`, **unique**, required |
| `BloodType` | `int` | Required |
| `City` | `nvarchar(100)` | Required |
| `ContactNumber` | `nvarchar(20)` | Required, PH mobile format |
| `IsAvailable` | `bit` | Default `1` |
| `CreatedAt`, `UpdatedAt` | `datetime2` | Required |

### 3.3 `BloodRequests`
| Column | Type | Rules |
|---|---|---|
| `BloodRequestId` | `int` identity | PK |
| `RequesterId` | `nvarchar(450)` | FK → `AspNetUsers.Id`, required |
| `PatientInitials` | `nvarchar(10)` | Required. Initials only, e.g. `J.D.C.` |
| `BloodType` | `int` | Required (type the patient needs) |
| `Hospital` | `nvarchar(150)` | Required |
| `City` | `nvarchar(100)` | Required |
| `UnitsNeeded` | `int` | Required, CHECK 1–10 |
| `Urgency` | `int` | Required |
| `Deadline` | `datetime2` | Required, in the future when created |
| `Status` | `int` | Default `Open` |
| `CreatedAt` | `datetime2` | Required |

### 3.4 `DonationResponses`
| Column | Type | Rules |
|---|---|---|
| `DonationResponseId` | `int` identity | PK |
| `DonorProfileId` | `int` | FK → `DonorProfiles` |
| `BloodRequestId` | `int` | FK → `BloodRequests` |
| `ResponseStatus` | `int` | Required |
| `ResponseDate` | `datetime2` | Required, updated on each status change |
| | | **Unique (`DonorProfileId`, `BloodRequestId`)** |

### 3.5 `DonationHistories`
| Column | Type | Rules |
|---|---|---|
| `DonationHistoryId` | `int` identity | PK |
| `DonorProfileId` | `int` | FK → `DonorProfiles`, required |
| `BloodRequestId` | `int?` | FK → `BloodRequests`, nullable |
| `DonationDate` | `date` | Required, ≤ today |
| `DonationType` | `nvarchar(50)` | Default `"Whole Blood"` |
| `Hospital` | `nvarchar(150)` | Required (copied from the request when it is created) |
| `CreatedAt` | `datetime2` | Required |

### 3.6 `RequesterVerifications`
| Column | Type | Rules |
|---|---|---|
| `RequesterVerificationId` | `int` identity | PK |
| `RequesterId` | `nvarchar(450)` | FK → `AspNetUsers.Id`, required |
| `AdminId` | `nvarchar(450)` | FK → `AspNetUsers.Id`, nullable until reviewed |
| `Status` | `int` | Default `Pending` |
| `SubmittedAt` | `datetime2` | Required |
| `DateVerified` | `datetime2?` | Set on approve/reject |
| `Remarks` | `nvarchar(500)` | Requester's note on submit. Admin remarks on review (required on reject). |

> If you want the requester's note and the admin's remarks kept separately, add a `Note nvarchar(500)` column. Default: one `Remarks` field, as in AGENTS.md.

## 4. Indexes

| Table | Index | Purpose |
|---|---|---|
| `DonorProfiles` | Unique `UserId` | 1:1 with user |
| `DonorProfiles` | `(IsAvailable, BloodType)` | Matching filter |
| `BloodRequests` | `(Status, Deadline)` | Open-request lists |
| `BloodRequests` | `RequesterId` | Requester dashboard |
| `DonationResponses` | Unique `(DonorProfileId, BloodRequestId)` | One response per donor per request |
| `DonationHistories` | `(DonorProfileId, DonationDate DESC)` | Cooldown lookup |
| `RequesterVerifications` | `(RequesterId, SubmittedAt DESC)` | Latest verification |

## 5. Delete behavior

| FK | Behavior | Reason |
|---|---|---|
| `DonorProfiles.UserId` → Users | `Restrict` | Deleting a user must not wipe donation history. Use Identity lockout instead. |
| `BloodRequests.RequesterId` → Users | `Restrict` | Same |
| `DonationResponses.*` | `Restrict` | Keeps the audit trail |
| `DonationHistories.DonorProfileId` | `Restrict` | **History is never lost** |
| `DonationHistories.BloodRequestId` | `Restrict` (or `SetNull`) | Never cascade |
| `RequesterVerifications.RequesterId` | `Restrict` | |
| `RequesterVerifications.AdminId` | `Restrict` (or `SetNull`) | Two FKs to `AspNetUsers`. SQL Server rejects multiple cascade paths anyway. |

## 6. `OnModelCreating` sketch

```csharp
public class ApplicationDbContext(DbContextOptions<ApplicationDbContext> options)
    : IdentityDbContext<ApplicationUser>(options)
{
    public DbSet<DonorProfile> DonorProfiles => Set<DonorProfile>();
    public DbSet<BloodRequest> BloodRequests => Set<BloodRequest>();
    public DbSet<DonationResponse> DonationResponses => Set<DonationResponse>();
    public DbSet<DonationHistory> DonationHistories => Set<DonationHistory>();
    public DbSet<RequesterVerification> RequesterVerifications => Set<RequesterVerification>();

    protected override void OnModelCreating(ModelBuilder b)
    {
        base.OnModelCreating(b); // keep Identity mappings

        b.Entity<ApplicationUser>().Property(u => u.FullName).HasMaxLength(100).IsRequired();

        b.Entity<DonorProfile>(e =>
        {
            e.HasIndex(x => x.UserId).IsUnique();
            e.HasIndex(x => new { x.IsAvailable, x.BloodType });
            e.HasOne(x => x.User).WithOne(u => u.DonorProfile)
             .HasForeignKey<DonorProfile>(x => x.UserId).OnDelete(DeleteBehavior.Restrict);
            e.Property(x => x.City).HasMaxLength(100).IsRequired();
            e.Property(x => x.ContactNumber).HasMaxLength(20).IsRequired();
        });

        b.Entity<BloodRequest>(e =>
        {
            e.HasIndex(x => new { x.Status, x.Deadline });
            e.HasOne(x => x.Requester).WithMany(u => u.BloodRequests)
             .HasForeignKey(x => x.RequesterId).OnDelete(DeleteBehavior.Restrict);
            e.Property(x => x.PatientInitials).HasMaxLength(10).IsRequired();
            e.Property(x => x.Hospital).HasMaxLength(150).IsRequired();
            e.Property(x => x.City).HasMaxLength(100).IsRequired();
            e.ToTable(t => t.HasCheckConstraint("CK_BloodRequest_Units", "[UnitsNeeded] BETWEEN 1 AND 10"));
        });

        b.Entity<DonationResponse>(e =>
        {
            e.HasIndex(x => new { x.DonorProfileId, x.BloodRequestId }).IsUnique();
            e.HasOne(x => x.DonorProfile).WithMany(d => d.DonationResponses)
             .HasForeignKey(x => x.DonorProfileId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.BloodRequest).WithMany(r => r.DonationResponses)
             .HasForeignKey(x => x.BloodRequestId).OnDelete(DeleteBehavior.Restrict);
        });

        b.Entity<DonationHistory>(e =>
        {
            e.HasIndex(x => new { x.DonorProfileId, x.DonationDate });
            e.Property(x => x.DonationDate).HasColumnType("date");
            e.Property(x => x.DonationType).HasMaxLength(50).HasDefaultValue("Whole Blood");
            e.HasOne(x => x.DonorProfile).WithMany(d => d.DonationHistories)
             .HasForeignKey(x => x.DonorProfileId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.BloodRequest).WithMany(r => r.DonationHistories)
             .HasForeignKey(x => x.BloodRequestId).OnDelete(DeleteBehavior.Restrict);
        });

        b.Entity<RequesterVerification>(e =>
        {
            e.HasIndex(x => new { x.RequesterId, x.SubmittedAt });
            e.HasOne(x => x.Requester).WithMany(u => u.VerificationsSubmitted)
             .HasForeignKey(x => x.RequesterId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.Admin).WithMany(u => u.VerificationsReviewed)
             .HasForeignKey(x => x.AdminId).OnDelete(DeleteBehavior.Restrict);
            e.Property(x => x.Remarks).HasMaxLength(500);
        });
    }
}
```

## 7. Migrations

Run these in **Package Manager Console** (Visual Studio):

```powershell
# after creating ApplicationUser, enums, and models, and updating the DbContext
Add-Migration InitialBloodDonationSchema
Update-Database
```

Or with the .NET CLI: `dotnet ef migrations add InitialBloodDonationSchema` then `dotnet ef database update`.

> ⚠️ Switching from `IdentityUser` to `ApplicationUser` adds a `FullName` column to `AspNetUsers`. If the dev database already has users, either give `FullName` a default value in the migration or reset the DB with `Drop-Database` then `Update-Database`. Only do this on a local dev DB.

Rules:
- Never edit a migration that has been pushed. Add a new one.
- One migration per logical change, named in PascalCase (`AddRemovedRequestStatus`).
- Commit the migration and the model snapshot together.

## 8. Seed data (fake only)

`Data/SeedData.cs` runs at startup (development only) and is idempotent:

1. Roles: `Donor`, `Requester`, `Admin`
2. Admin: `admin@dugtong.test` (password from User Secrets)
3. Demo requesters: `requester1@dugtong.test` (Approved), `requester2@dugtong.test` (Pending)
4. Demo donors: one per blood type, spread across Manila, Quezon City, Pasig, Calapan. Names like `Demo Donor A+`. Contact numbers `0900 000 00xx`.
5. Demo requests: mixed urgency and deadlines, including one already expired
6. One donor with a completed donation 1 month ago (to show cooldown)

Use the reserved `.test` domain and obviously fake numbers. **No real names, numbers, or patient data.**
