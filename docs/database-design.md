# DUG+ONG — Database Design (Revision 2)

| | |
|---|---|
| **Engine** | Microsoft SQL Server via `Microsoft.EntityFrameworkCore.SqlServer`: SQL Server LocalDB for development, **Azure SQL Database** (free serverless offer) in production (D-44) |
| **Database** | Name set by `ConnectionStrings:DefaultConnection` (default `DugtongDb` on `(localdb)\MSSQLLocalDB`). In production set `ConnectionStrings__DefaultConnection` (the Azure SQL connection string) as an environment variable |
| **Approach** | EF Core Code-First + Migrations |
| **Context** | `Dugtong.Data.ApplicationDbContext : IdentityDbContext<ApplicationUser>` |
| **Migrations** | Three SQL Server migrations in `Data/Migrations/`: `InitialSqlServer` (Identity tables + all domain and directory tables), `AddUploadedFiles` (D-43) and `AddDataProtectionKeys` (D-45), see §7 |
| **Resilience** | `EnableRetryOnFailure` (6 retries, up to 30 s) so transient Azure SQL errors, such as a paused serverless database resuming, are retried. Code that opens its own transaction runs it through `Database.CreateExecutionStrategy()` |

---

## 1. ER diagram

```mermaid
erDiagram
    AspNetUsers ||--|| DonorProfiles : "has"
    AspNetUsers ||--o{ BloodRequests : "posts (Requester mode)"
    AspNetUsers ||--o{ AccountVerifications : "submits"
    AspNetUsers |o--o{ AccountVerifications : "reviews (Admin)"
    AccountVerifications ||--o{ VerificationDocuments : "has"
    DonorProfiles ||--o{ DonationResponses : "responds"
    BloodRequests ||--o{ DonationResponses : "receives"
    DonorProfiles ||--o{ DonationHistories : "donated"
    BloodRequests |o--o{ DonationHistories : "fulfilled by"

    AspNetUsers {
        nvarchar450 Id PK
        nvarchar100 FullName
        nvarchar256 Email "Gmail, unique"
        nvarchar20 PhoneNumber "Identity column"
        nvarchar200 AddressLine
        int City "MetroManilaCity"
        int ActiveMode "Donor/Requester"
        decimal Latitude "nullable"
        decimal Longitude "nullable"
        datetime2 LocationUpdatedAt "nullable"
        datetime2 CreatedAt
    }
    DonorProfiles {
        int DonorProfileId PK
        nvarchar450 UserId FK "unique"
        int BloodType
        bit IsAvailable
        datetime2 CreatedAt
        datetime2 UpdatedAt
    }
    AccountVerifications {
        int AccountVerificationId PK
        nvarchar450 UserId FK
        nvarchar450 AdminId FK "nullable"
        int Status
        int DeclaredBloodType
        datetime2 SubmittedAt
        datetime2 DateVerified "nullable"
        nvarchar500 Remarks "nullable"
    }
    VerificationDocuments {
        int VerificationDocumentId PK
        int AccountVerificationId FK
        int DocumentType
        nvarchar100 StoredFileName "unique"
        nvarchar255 OriginalFileName
        nvarchar100 ContentType
        bigint SizeBytes
        datetime2 UploadedAt
    }
    BloodRequests {
        int BloodRequestId PK
        nvarchar450 RequesterId FK
        nvarchar10 PatientInitials
        int BloodType
        nvarchar150 Hospital
        int City "MetroManilaCity"
        decimal Latitude
        decimal Longitude
        bit IsLocationApproximate
        int UnitsNeeded
        int Urgency
        datetime2 Deadline
        int Status
        datetime2 CreatedAt
        nvarchar500 RemovalReason "nullable"
        nvarchar450 RemovedById FK "nullable"
        datetime2 RemovedAt "nullable, UTC"
    }
    DonationResponses {
        int DonationResponseId PK
        int DonorProfileId FK
        int BloodRequestId FK
        int ResponseStatus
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
    BloodBanks {
        int BloodBankId PK
        nvarchar150 Name
        nvarchar200 AddressLine "nullable"
        nvarchar80 City "any Philippine city"
        decimal Latitude
        decimal Longitude
        nvarchar40 Phone "nullable"
        nvarchar120 Hours "nullable"
        datetime2 CreatedAt
        datetime2 UpdatedAt
    }
    BloodDrives {
        int BloodDriveId PK
        nvarchar150 Title
        nvarchar150 Organizer "nullable"
        nvarchar200 Venue
        nvarchar80 City
        decimal Latitude
        decimal Longitude
        datetime2 StartsAt "UTC"
        datetime2 EndsAt "UTC"
        nvarchar1000 Details "nullable"
        datetime2 CreatedAt
        datetime2 UpdatedAt
    }
    Stories {
        int StoryId PK
        nvarchar150 Title
        nvarchar1500 Body
        nvarchar40 PhotoKey "nullable"
        bit IsPublished
        datetime2 PublishedAt "nullable"
        datetime2 CreatedAt
        datetime2 UpdatedAt
    }
```

Identity's own tables are created by `InitialSqlServer` along with the domain tables. `BloodBanks`, `BloodDrives` and `Stories` are standalone directory tables with no foreign keys.

## 2. Enums (stored as `int`)

| Enum | Values |
|---|---|
| `BloodType` | `ONegative`=0, `OPositive`=1, `ANegative`=2, `APositive`=3, `BNegative`=4, `BPositive`=5, `ABNegative`=6, `ABPositive`=7 |
| `Urgency` | `Normal`=0, `High`=1, `Critical`=2 |
| `RequestStatus` | `Open`=0, `Matched`=1, `Fulfilled`=2, `Expired`=3, `Removed`=4 |
| `ResponseStatus` | `Pending`=0, `Accepted`=1, `Declined`=2, `Completed`=3, `Cancelled`=4 |
| `VerificationStatus` | `Pending`=0, `Approved`=1, `Rejected`=2 |
| `AccountMode` | `Donor`=0, `Requester`=1 |
| `DocumentType` | `GovernmentId`=0, `BloodDonorCard`=1, `MedicalCertificate`=2, `BloodTypeCertification`=3 |
| `MetroManilaCity` | `Caloocan`=0, `LasPinas`=1, `Makati`=2, `Malabon`=3, `Mandaluyong`=4, `Manila`=5, `Marikina`=6, `Muntinlupa`=7, `Navotas`=8, `Paranaque`=9, `Pasay`=10, `Pasig`=11, `Pateros`=12, `QuezonCity`=13, `SanJuan`=14, `Taguig`=15, `Valenzuela`=16 |

Use `[Display(Name = "Las Piñas")]` etc. for display names.

## 3. Tables

### 3.1 `AspNetUsers` (ApplicationUser)
| Column | Type | Rules |
|---|---|---|
| *(Identity columns)* | | `Email` unique (`RequireUniqueEmail`), must end in `@gmail.com` |
| `FullName` | `nvarchar(100)` | Required |
| `PhoneNumber` | `nvarchar(20)` | **Required** (Identity column, made required in the ViewModel), PH mobile |
| `AddressLine` | `nvarchar(200)` | Required (house no., street, barangay) |
| `City` | `int` | Required, `MetroManilaCity` |
| `ActiveMode` | `int` | Default `Donor` |
| `Latitude`, `Longitude` | `decimal(8,5)` | Nullable. Donor's last shared location. |
| `LocationUpdatedAt` | `datetime2` | Nullable |
| `CreatedAt` | `datetime2` | Required |

### 3.2 `DonorProfiles`
| Column | Type | Rules |
|---|---|---|
| `DonorProfileId` | `int` identity | PK |
| `UserId` | `nvarchar(450)` | FK, **unique** |
| `BloodType` | `int` | Required. Changed only through re-verification. |
| `IsAvailable` | `bit` | Default `1` |
| `CreatedAt`, `UpdatedAt` | `datetime2` | |

> City and contact number moved to `ApplicationUser` because every account has them.

### 3.3 `AccountVerifications`
| Column | Type | Rules |
|---|---|---|
| `AccountVerificationId` | `int` identity | PK |
| `UserId` | `nvarchar(450)` | FK → users |
| `AdminId` | `nvarchar(450)` | FK → users, nullable until reviewed |
| `Status` | `int` | Default `Pending` |
| `DeclaredBloodType` | `int` | The blood type the user claimed for this submission |
| `SubmittedAt` | `datetime2` | Required |
| `DateVerified` | `datetime2` | Set on approve/reject |
| `Remarks` | `nvarchar(500)` | Required when rejected |

On **approve**, the service copies `DeclaredBloodType` → `DonorProfile.BloodType` (they match unless it's a blood-type change).

### 3.4 `VerificationDocuments`
| Column | Type | Rules |
|---|---|---|
| `VerificationDocumentId` | `int` identity | PK |
| `AccountVerificationId` | `int` | FK |
| `DocumentType` | `int` | One `GovernmentId` + one of the three proof types per verification |
| `StoredFileName` | `nvarchar(100)` | **Unique**, e.g. `2026/11/3f2a…e1.pdf` |
| `OriginalFileName` | `nvarchar(255)` | Display only. Never used as a path. |
| `ContentType` | `nvarchar(100)` | `image/jpeg`, `image/png`, `application/pdf` |
| `SizeBytes` | `bigint` | ≤ 5,242,880 |
| `UploadedAt` | `datetime2` | |

### 3.4a `UploadedFiles` (D-43)
| Column | Type | Rules |
|---|---|---|
| `StoredFileName` | `nvarchar(100)` | **PK**. The same value as `VerificationDocuments.StoredFileName`. No FK: the file is saved before the document row that names it |
| `Content` | `varbinary(max)` | Required. The file bytes (≤ 5 MB) |
| `ContentType` | `nvarchar(100)` | Required. From the validated file type |
| `SizeBytes` | `bigint` | |
| `CreatedAt` | `datetime2` | **UTC** |

Kept apart from `VerificationDocuments` so loading documents never loads the file bytes.

### 3.4b `DataProtectionKeys` (D-45)

ASP.NET Core's own table (`Microsoft.AspNetCore.DataProtection.EntityFrameworkCore`): `Id` (PK), `FriendlyName`, `Xml`. It holds the keys that protect sign-in cookies and antiforgery tokens, written by the framework, never by app code. No foreign keys.

### 3.5 `BloodRequests`
| Column | Type | Rules |
|---|---|---|
| `BloodRequestId` | `int` identity | PK |
| `RequesterId` | `nvarchar(450)` | FK → users |
| `PatientInitials` | `nvarchar(10)` | Initials only |
| `BloodType` | `int` | Type the patient needs |
| `Hospital` | `nvarchar(150)` | Required |
| `City` | `int` | `MetroManilaCity` |
| `Latitude`, `Longitude` | `decimal(8,5)` | Required (pin, GPS, or city centroid) |
| `IsLocationApproximate` | `bit` | `1` if the city centroid was used |
| `UnitsNeeded` | `int` | CHECK 1–10 |
| `Urgency` | `int` | |
| `Deadline` | `datetime2` | **UTC**. The form accepts Manila time and converts it on save. Must be in the future when created |
| `Status` | `int` | Default `Open` |
| `CreatedAt` | `datetime2` | |
| `RemovalReason` | `nvarchar(500)` | Nullable. Set only when an **admin** removes the request (required then) |
| `RemovedById` | `nvarchar(450)` | Nullable FK → users, `Restrict`. The removing admin. Null for a requester's own cancel |
| `RemovedAt` | `datetime2` | Nullable, **UTC** (shown in PH time). Set with `RemovedById` |

A requester's own cancel sets `Status = Removed` and leaves all three removal columns null. (Part of `InitialSqlServer`.)

### 3.6 `DonationResponses` and 3.7 `DonationHistories`
Unchanged from Revision 1. `DonationResponses` has a unique index on (`DonorProfileId`, `BloodRequestId`). `DonationHistories.DonationDate` is a `date`, and `DonationType` defaults to `"Whole Blood"`.

### 3.8 `BloodBanks`
| Column | Type | Rules |
|---|---|---|
| `BloodBankId` | `int` identity | PK |
| `Name` | `nvarchar(150)` | Required |
| `AddressLine` | `nvarchar(200)` | Nullable |
| `City` | `nvarchar(80)` | Required. Display name of a Metro Manila LGU |
| `Latitude`, `Longitude` | `decimal(8,5)` | Both null or both inside the Metro Manila bounds |
| `Phone` | `nvarchar(40)` | Nullable. Never invented for a real place |
| `Hours` | `nvarchar(120)` | Nullable. Never invented for a real place |
| `CreatedAt`, `UpdatedAt` | `datetime2` | **UTC** |

### 3.9 `BloodDrives`
| Column | Type | Rules |
|---|---|---|
| `BloodDriveId` | `int` identity | PK |
| `Title` | `nvarchar(150)` | Required |
| `Organizer` | `nvarchar(150)` | Nullable |
| `Venue` | `nvarchar(200)` | Required |
| `City` | `nvarchar(80)` | Required. Free text, anywhere in the Philippines |
| `Latitude`, `Longitude` | `decimal(8,5)` | Required, inside the Philippine bounds |
| `StartsAt`, `EndsAt` | `datetime2` | **UTC**. The admin form takes Manila time. `EndsAt` must be after `StartsAt`, and in the future when created |
| `Details` | `nvarchar(1000)` | Nullable |
| `CreatedAt`, `UpdatedAt` | `datetime2` | **UTC** |

### 3.10 `Stories`
| Column | Type | Rules |
|---|---|---|
| `StoryId` | `int` identity | PK |
| `Title` | `nvarchar(150)` | Required |
| `Body` | `nvarchar(1500)` | Required |
| `PhotoKey` | `nvarchar(40)` | Nullable. Must be a key in `Photos.All` (credited site photos) |
| `IsPublished` | `bit` | Only published stories are public |
| `PublishedAt` | `datetime2` | Nullable, **UTC**. Set the first time the story is published, cleared when it is unpublished |
| `CreatedAt`, `UpdatedAt` | `datetime2` | **UTC** |

## 4. Indexes

| Table | Index | Purpose |
|---|---|---|
| `DonorProfiles` | Unique `UserId` | 1:1 |
| `DonorProfiles` | `(IsAvailable, BloodType)` | Matching |
| `AccountVerifications` | `(UserId, SubmittedAt DESC)` | Latest verification |
| `AccountVerifications` | `Status` | Admin queue |
| `VerificationDocuments` | Unique `StoredFileName` | |
| `BloodRequests` | `(Status, Deadline)` | Open lists |
| `BloodRequests` | `RequesterId` | Requester dashboard |
| `DonationResponses` | Unique `(DonorProfileId, BloodRequestId)` | One response each |
| `DonationHistories` | `(DonorProfileId, DonationDate)` | Cooldown |
| `BloodBanks` | `City` | City filter |
| `BloodDrives` | `EndsAt` | Upcoming drives |
| `Stories` | `(IsPublished, PublishedAt)` | Public story list |

## 5. Delete behavior

Everything is `Restrict`. Two FKs from `AccountVerifications` to `AspNetUsers` (`UserId`, `AdminId`) would create multiple cascade paths anyway. `VerificationDocuments → AccountVerifications` may be `Cascade` (documents belong to their verification). The service must also delete the **files** on disk when it deletes rows.

Users are never hard-deleted in normal use. Lock the account with Identity lockout instead.

The directory tables (`BloodBanks`, `BloodDrives`, `Stories`) have no foreign keys. Admins delete their rows outright; nothing else references them.

## 6. `OnModelCreating` sketch

```csharp
public class ApplicationDbContext(DbContextOptions<ApplicationDbContext> options)
    : IdentityDbContext<ApplicationUser>(options)
{
    public DbSet<DonorProfile> DonorProfiles => Set<DonorProfile>();
    public DbSet<AccountVerification> AccountVerifications => Set<AccountVerification>();
    public DbSet<VerificationDocument> VerificationDocuments => Set<VerificationDocument>();
    public DbSet<BloodRequest> BloodRequests => Set<BloodRequest>();
    public DbSet<DonationResponse> DonationResponses => Set<DonationResponse>();
    public DbSet<DonationHistory> DonationHistories => Set<DonationHistory>();
    public DbSet<BloodBank> BloodBanks => Set<BloodBank>();
    public DbSet<BloodDrive> BloodDrives => Set<BloodDrive>();
    public DbSet<Story> Stories => Set<Story>();

    protected override void OnModelCreating(ModelBuilder b)
    {
        base.OnModelCreating(b);

        b.Entity<ApplicationUser>(e =>
        {
            e.Property(u => u.FullName).HasMaxLength(100).IsRequired();
            e.Property(u => u.AddressLine).HasMaxLength(200).IsRequired();
            e.Property(u => u.Latitude).HasPrecision(8, 5);
            e.Property(u => u.Longitude).HasPrecision(8, 5);
            e.Property(u => u.ActiveMode).HasDefaultValue(AccountMode.Donor);
        });

        b.Entity<DonorProfile>(e =>
        {
            e.HasIndex(x => x.UserId).IsUnique();
            e.HasIndex(x => new { x.IsAvailable, x.BloodType });
            e.HasOne(x => x.User).WithOne(u => u.DonorProfile)
             .HasForeignKey<DonorProfile>(x => x.UserId).OnDelete(DeleteBehavior.Restrict);
        });

        b.Entity<AccountVerification>(e =>
        {
            e.HasIndex(x => new { x.UserId, x.SubmittedAt });
            e.HasIndex(x => x.Status);
            e.HasOne(x => x.User).WithMany(u => u.VerificationsSubmitted)
             .HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.Admin).WithMany(u => u.VerificationsReviewed)
             .HasForeignKey(x => x.AdminId).OnDelete(DeleteBehavior.Restrict);
            e.Property(x => x.Remarks).HasMaxLength(500);
        });

        b.Entity<VerificationDocument>(e =>
        {
            e.HasIndex(x => x.StoredFileName).IsUnique();
            e.Property(x => x.StoredFileName).HasMaxLength(100).IsRequired();
            e.Property(x => x.OriginalFileName).HasMaxLength(255);
            e.Property(x => x.ContentType).HasMaxLength(100);
            e.HasOne(x => x.AccountVerification).WithMany(v => v.Documents)
             .HasForeignKey(x => x.AccountVerificationId).OnDelete(DeleteBehavior.Cascade);
        });

        b.Entity<BloodRequest>(e =>
        {
            e.HasIndex(x => new { x.Status, x.Deadline });
            e.HasOne(x => x.Requester).WithMany(u => u.BloodRequests)
             .HasForeignKey(x => x.RequesterId).OnDelete(DeleteBehavior.Restrict);
            e.Property(x => x.Latitude).HasPrecision(8, 5);
            e.Property(x => x.Longitude).HasPrecision(8, 5);
            e.Property(x => x.PatientInitials).HasMaxLength(10).IsRequired();
            e.Property(x => x.Hospital).HasMaxLength(150).IsRequired();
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

        b.Entity<BloodBank>(e =>
        {
            e.HasIndex(x => x.City);
            e.Property(x => x.Name).HasMaxLength(150).IsRequired();
            e.Property(x => x.AddressLine).HasMaxLength(200);
            e.Property(x => x.City).HasMaxLength(80).IsRequired();
            e.Property(x => x.Latitude).HasPrecision(8, 5);
            e.Property(x => x.Longitude).HasPrecision(8, 5);
            e.Property(x => x.Phone).HasMaxLength(40);
            e.Property(x => x.Hours).HasMaxLength(120);
        });

        b.Entity<BloodDrive>(e =>
        {
            e.HasIndex(x => x.EndsAt);
            e.Property(x => x.Title).HasMaxLength(150).IsRequired();
            e.Property(x => x.Organizer).HasMaxLength(150);
            e.Property(x => x.Venue).HasMaxLength(200).IsRequired();
            e.Property(x => x.City).HasMaxLength(80).IsRequired();
            e.Property(x => x.Latitude).HasPrecision(8, 5);
            e.Property(x => x.Longitude).HasPrecision(8, 5);
            e.Property(x => x.Details).HasMaxLength(1000);
        });

        b.Entity<Story>(e =>
        {
            e.HasIndex(x => new { x.IsPublished, x.PublishedAt });
            e.Property(x => x.Title).HasMaxLength(150).IsRequired();
            e.Property(x => x.Body).HasMaxLength(1500).IsRequired();
            e.Property(x => x.PhotoKey).HasMaxLength(40);
        });
    }
}
```

> Latitude/longitude use `decimal(8,5)`, enough for ±180.00000. Convert to `double` in `DistanceService` for the math.

## 7. Migrations

```powershell
dotnet ef database update                      # apply (Package Manager Console: Update-Database)
dotnet ef migrations add <Name>                # when the model changes (Add-Migration <Name>)
dotnet ef database drop --force                # dev only: start over
```

Migrations live in `Data/Migrations/`. `InitialSqlServer` creates the Identity tables, the `ApplicationUser` columns on `AspNetUsers`, the domain tables, indexes, the `CK_BloodRequest_Units` check, `Restrict` FKs, the request removal columns, the `BloodRequests.BloodBankId` link and the `BloodBanks`, `BloodDrives` and `Stories` tables. `AddUploadedFiles` adds the `UploadedFiles` table (D-43). `AddDataProtectionKeys` adds the `DataProtectionKeys` table (D-45). Outside Development the app applies pending migrations on startup.

Rules: never edit pushed migrations, commit the migration and snapshot together, and use PascalCase names.

## 8. Seed data (fake only, Development)

1. Roles: `User`, `Admin`
2. Admin: `admin@dugtong.test`. The password comes from User Secrets `Seed:AdminPassword`. The admin has no `DonorProfile` and is not in the `User` role. Skipped (with a log warning) if the key is unset.
3. Demo users (role `User`), all **Approved** unless noted. One shared password from User Secrets `Seed:DemoPassword` (skipped with a warning if unset). One per blood type, spread across Manila, Quezon City, Pasig, Makati, Taguig, and Caloocan, with coordinates near each city centroid:
   - Names like `Demo Donor OPos`, emails like `donor.opos@dugtong.test`, mobiles `0900 000 00xx`
   - Seed data uses the reserved **`.test`** domain, **not** `@gmail.com`, because a made-up Gmail address could belong to a real person. Seeding goes through `UserManager` directly, so the Gmail-only rule (which lives in the Register ViewModel) doesn't block it.
   - One **Pending** user and one **Rejected** user (for the admin queue)
4. Placeholder documents: generate a simple PNG saying **"SAMPLE ID — NOT REAL"** at seed time into `App_Data/uploads/seed/` (read through the storage service's disk fallback, D-43). Never commit real ID images.
5. Demo requests: mixed urgency, cities, and deadlines, including one expired and one with an approximate location
6. One user (`donor.apos@dugtong.test`) with a completed donation 1 month ago (cooldown demo) who also owns an open request (both modes demo)
7. Responses: one Accepted (on a Matched request, so the owner sees contact + map), one Declined, two Completed with history rows. Everything is looked up by a natural key first, so restarting never duplicates data.
8. Directory demo content: a few fictional upcoming blood drives and published stories, looked up by `Title`. Demo stories use only photos from `Photos.All`.

Seeding runs only in the Development environment. See [setup-guide.md](setup-guide.md) for the account list.

**Blood banks.** `InitialSqlServer` inserts **no** blood banks, so a new production database starts with an empty directory. With `Seed:StarterBloodBanks` set to `true` (Render: `Seed__StarterBloodBanks`), startup fills an **empty** directory with the 11 curated listings in `DemoBloodBankPins` (public facilities, not personal data) and never touches it again once any listing exists. Otherwise an admin adds listings at `/Admin/BloodBanks`. Blood requests need at least one listing (rule 17). In Development, `DemoBloodBankPins.EnsureListingsAsync` adds the six listings the demo requests use when they are missing.
