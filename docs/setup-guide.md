# DUG+ONG — Developer Setup Guide

Fresh-clone steps, verified against the code on `integration/wave-3`. All commands run from the folder that contains `Dugtong.csproj`.

## 1. Requirements

| Tool | Version |
|---|---|
| Windows 10/11 | — |
| Visual Studio 2026 (or latest) | Workload: **ASP.NET and web development** |
| .NET SDK | **11.0** (the project targets `net11.0`) |
| SQL Server Express **LocalDB** | Installed with the VS workload |
| `dotnet-ef` CLI | `dotnet tool install --global dotnet-ef` (once) |
| Git | Latest |

Check from a terminal:

```powershell
dotnet --version          # 11.x
sqllocaldb info           # should list MSSQLLocalDB
git --version
dotnet ef --version
```

## 2. Clone and open

```powershell
git clone <repo-url>
cd Dugtong
start Dugtong.slnx        # opens in Visual Studio (optional)
```

## 3. Database

The connection string is `ConnectionStrings:DefaultConnection` in `appsettings.json`:

```
Server=(localdb)\mssqllocaldb;Database=aspnet-Dugtong-b0669a1d-a25a-4b80-963d-ddb2fb277e00;Trusted_Connection=True
```

That is the template's default database name. To use a different name (for example `DugOngDB`), override it without editing the file:

```powershell
dotnet user-secrets set "ConnectionStrings:DefaultConnection" "Server=(localdb)\mssqllocaldb;Database=DugOngDB;Trusted_Connection=True"
```

On a fresh clone, restore packages first (otherwise `dotnet ef` fails with NETSDK1004, "assets file not found"):

```powershell
dotnet restore
```

Create or update the database (applies `CreateIdentitySchema`, `InitialBloodDonationSchema` and `AddRequestRemovalAudit`):

```powershell
dotnet ef database update
```

Visual Studio alternative (**Tools → NuGet Package Manager → Package Manager Console**): `Update-Database`.

To look at the DB: **View → SQL Server Object Explorer → (localdb)\MSSQLLocalDB → Databases**.

### Resetting the local DB (dev only)
```powershell
dotnet ef database drop --force
dotnet ef database update
```
Do this after pulling the UTC timestamp change: older dev databases hold request deadlines and created times in Manila local time, which now read 8 hours off.

## 4. Secrets (seed passwords)

Seed accounts are created **only in the Development environment** and **only if their password is configured**. There is deliberately no fallback password. Set both with User Secrets (the project already has a `UserSecretsId`):

```powershell
dotnet user-secrets set "Seed:AdminPassword" "<a-fake-dev-password>"
dotnet user-secrets set "Seed:DemoPassword"  "<a-fake-dev-password>"
```

| Key | Used for |
|---|---|
| `Seed:AdminPassword` | `admin@dugtong.test` |
| `Seed:DemoPassword` | Every demo account (`donor.*@dugtong.test`), one shared password |

Passwords must satisfy the Identity rules (length, upper/lower case, digit, symbol). Never put passwords in `appsettings.json` or commit them. If a key is missing, the app starts and logs a warning saying that seeding was skipped.

Environment variables work too (`Seed__AdminPassword`, `Seed__DemoPassword`), which is handy for throwaway databases and CI.

## 5. Other configuration keys

| Key | Default (`appsettings.json`) | Purpose |
|---|---|---|
| `Storage:UploadRoot` | `App_Data/uploads` | Where verification files are saved (outside `wwwroot`, git-ignored) |
| `Storage:MaxFileBytes` | `5242880` | Max size per uploaded file (5 MB) |
| `Maps:TileUrl` | `https://tile.openstreetmap.org/{z}/{x}/{y}.png` | Leaflet tile layer (used when there is no Google key) |
| `Maps:GoogleApiKey` | empty | Google Maps browser key. **Set it with User Secrets** (`dotnet user-secrets set "Maps:GoogleApiKey" "..."`) or the `Maps__GoogleApiKey` environment variable, never in `appsettings.json`. Empty = Leaflet maps and no hospital search box on the request form |
| `Maps:GoogleMapId` | empty (→ `DEMO_MAP_ID`) | Google map ID for advanced markers |

The hospital search box on the request form **only works with a Google key**. See [google-maps-setup.md](google-maps-setup.md) for the APIs to enable and how to restrict the key. The hospital finder (`/Hospitals`) needs no key: it uses Leaflet and the bundled `wwwroot/data/hospitals-metro-manila.json` (D-26).

Uploads are saved as `{yyyy}/{MM}/{guid}.{ext}` under the upload root. Seed documents are written to `App_Data/uploads/seed/` as "SAMPLE ID — NOT REAL" images. Make sure `.gitignore` contains `App_Data/uploads/`. Never commit real IDs.

## 6. Location in development

- The browser Geolocation API works on `https://localhost` and `http://localhost`. For HTTPS, trust the dev certificate once: `dotnet dev-certs https --trust`.
- To test other locations: Chrome/Edge DevTools → **⋮ → More tools → Sensors → Location**. Enter Metro Manila coordinates (e.g. `14.5764, 121.0851` for Pasig). Enter `14.20, 121.00` to test the "outside Metro Manila" rejection.
- Maps need internet access: OpenStreetMap tiles (Leaflet, no key) or Google Maps (key configured).
- With a Google key, add your dev origins (`https://localhost:7179/*`, `http://localhost:5081/*`) to the key's website restrictions, or the map shows `RefererNotAllowedMapError`.

## 7. Run

```powershell
dotnet run --launch-profile https      # https://localhost:7179 and http://localhost:5081
```

or press **F5** in Visual Studio. With `ASPNETCORE_ENVIRONMENT=Development` (the launch profiles set it), startup:
- seeds the roles `User` and `Admin`;
- creates `admin@dugtong.test` and the demo accounts, requests, responses and history (all fake; `.test` emails skip the Gmail rule that applies to real registrations);
- shows the EF migrations page if the database is behind.

Seeding is idempotent, so restarting never duplicates rows.

### Demo logins

Emails only. The password is whatever you set in User Secrets (§4).

| Email | Role / state | Notes |
|---|---|---|
| `admin@dugtong.test` | Admin | Password = `Seed:AdminPassword`. No donor profile |
| `donor.oneg@dugtong.test` | User, Approved, Donor mode | O−, Manila, shared location. Has an accepted response and a declined one |
| `donor.opos@dugtong.test` | User, Approved, Donor mode | O+, Quezon City, no shared location (approximate distance) |
| `donor.aneg@dugtong.test` | User, Approved, Requester mode | A−, Pasig |
| `donor.apos@dugtong.test` | User, Approved, Requester mode | A+, Makati. **Donated 1 month ago (cooldown) and owns an open request** |
| `donor.bneg@dugtong.test` | User, Approved, Donor mode | B−, Taguig |
| `donor.bpos@dugtong.test` | User, Approved, Requester mode | B+, Caloocan |
| `donor.abneg@dugtong.test` | User, Approved, Donor mode | AB−, Quezon City |
| `donor.abpos@dugtong.test` | User, Approved, Requester mode | AB+, Pasig, unavailable. Owns a Matched request with an accepted donor |
| `donor.pending@dugtong.test` | User, **Pending** | Appears in the admin verification queue |
| `donor.rejected@dugtong.test` | User, **Rejected** | Shows remarks and the resubmit form |

## 8. Tests

```powershell
dotnet test
```

The suite (518 tests, xUnit) lives in `Dugtong.Tests/`. It uses an in-memory SQLite database and a test web host, so it needs neither LocalDB nor secrets. See [testing-plan.md](testing-plan.md).

## 9. Common problems

| Problem | Fix |
|---|---|
| `Cannot open database ...` | Run `dotnet ef database update` |
| `A network-related or instance-specific error` | `sqllocaldb start MSSQLLocalDB` |
| `NETSDK1004: Assets file ... not found` when running `dotnet ef` | Run `dotnet restore` (or build once) first |
| "SQL Server process failed to start" / LocalDB shows Stopped | Wait a minute and retry `sqllocaldb start MSSQLLocalDB`; a stale `sqlservr.exe` from another session can block it briefly. If it persists: `sqllocaldb stop MSSQLLocalDB -k`, then start again |
| Demo or admin users do not exist | You are not in Development, or a seed password is missing. Check the startup log for "Skipping ... seed" and set the User Secrets in §4 |
| Cannot log in as a seeded user | Use the password you set in User Secrets. The seed does not change the password of an account that already exists, so drop the DB if you changed it afterwards |
| Upload fails with 400 / "request body too large" | The form limit is 11 MB total (`FormOptions.MultipartBodyLengthLimit`); each file is limited to `Storage:MaxFileBytes`. The form needs `enctype="multipart/form-data"` |
| "Share my location" does nothing | Use `localhost`/HTTPS, allow location in the browser site settings, check the console |
| Map is grey / has no tiles | No internet, or `Maps:TileUrl` is wrong |
| `/Hospitals` says "The hospital list couldn't load" | `wwwroot/data/hospitals-metro-manila.json` is missing or blocked. Rebuild it with `tools/Update-HospitalData.ps1` |
| Google map shows an error or "For development purposes only" | Key restrictions, disabled APIs or billing. See the troubleshooting table in [google-maps-setup.md](google-maps-setup.md) |
| Unverified user is redirected to `/Verification` | Expected: posting and accepting need an Approved verification. Approve the account as admin |
| Migration fails: "multiple cascade paths" | Use `DeleteBehavior.Restrict` (see `database-design.md` §5) |
| `The term 'Add-Migration' is not recognized` | `Microsoft.EntityFrameworkCore.Tools` is already referenced. Restart VS, or use `dotnet ef migrations add <Name>` |
