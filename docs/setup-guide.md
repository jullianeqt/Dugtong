# DUG+ONG — Developer Setup Guide

## 1. Requirements

| Tool | Version |
|---|---|
| Windows 10/11 | — |
| Visual Studio 2026 (or latest) | Workload: **ASP.NET and web development** |
| .NET SDK | **11.0** (the project targets `net11.0`) |
| SQL Server Express **LocalDB** | Installed with the VS workload |
| Git | Latest |

Check from a terminal:

```powershell
dotnet --version          # 11.x
sqllocaldb info           # should list MSSQLLocalDB
git --version
```

## 2. Clone and open

```powershell
git clone <repo-url>
cd Dugtong
start Dugtong.slnx        # opens in Visual Studio
```

## 3. Database

The connection string is already in `appsettings.json`:

```
Server=(localdb)\MSSQLLocalDB;Database=DugOngDB;Trusted_Connection=True;MultipleActiveResultSets=true
```

Create or update the database. In Visual Studio go to **Tools → NuGet Package Manager → Package Manager Console**:

```powershell
Update-Database
```

CLI alternative:

```powershell
dotnet tool install --global dotnet-ef   # once
dotnet ef database update
```

To look at the DB: **View → SQL Server Object Explorer → (localdb)\MSSQLLocalDB → Databases → DugOngDB**.

### Resetting the local DB (dev only)
```powershell
Drop-Database
Update-Database
```

## 4. Secrets (seed admin)

```powershell
dotnet user-secrets set "Seed:AdminPassword" "<a-fake-dev-password>"
```

The project already has a `UserSecretsId`. Never put passwords in `appsettings.json`.

## 5. Uploads folder

Verification files are saved in `App_Data/uploads/` (created automatically). Make sure `.gitignore` has:

```
App_Data/uploads/
```

Never commit real IDs. Seed data generates "SAMPLE — NOT REAL" placeholder images.

## 6. Location in development

- The browser Geolocation API works on `https://localhost`. Accept the dev certificate prompt the first time (`dotnet dev-certs https --trust`).
- To test other locations: Chrome/Edge DevTools → **⋮ → More tools → Sensors → Location**. Enter Metro Manila coordinates (e.g. `14.5764, 121.0851` for Pasig). Enter `14.20, 121.00` to test the "outside Metro Manila" rejection.
- Maps (Leaflet) need internet access to load OpenStreetMap tiles.

## 7. Run

Press **F5** (or `dotnet run`). In development, the app:
- Applies seed data: roles `User`/`Admin`, `admin@dugtong.test`, and demo users (all fake, with `.test` emails that skip the Gmail rule).
- Shows the EF migrations page if the DB is behind.

| Demo account | Role | Notes |
|---|---|---|
| `admin@dugtong.test` | Admin | Password from User Secrets |
| `donor.oneg@dugtong.test` … `donor.abpos@dugtong.test` | User | One per blood type, Approved, various cities |
| `pending@dugtong.test` | User | Pending verification |
| `rejected@dugtong.test` | User | Rejected (shows resubmit) |
| `cooldown@dugtong.test` | User | Donated 1 month ago + owns an open request |

(Demo passwords for non-admin accounts are set in `SeedData.cs` and only work in Development.)

## 8. Tests

```powershell
dotnet test
```

## 9. Common problems

| Problem | Fix |
|---|---|
| `Cannot open database "DugOngDB"` | Run `Update-Database` |
| `A network-related or instance-specific error` | `sqllocaldb start MSSQLLocalDB` |
| New user can't log in ("confirm your account") | Set `RequireConfirmedAccount = false` in `Program.cs` (admin verification replaces email confirmation) |
| Upload fails with 400 / "request body too large" | Check `FormOptions.MultipartBodyLengthLimit` and that the form has `enctype="multipart/form-data"` |
| "Share my location" does nothing | Use HTTPS, allow location in the browser site settings, check the console |
| `[Authorize(Roles=...)]` always denies | Add `.AddRoles<IdentityRole>()` to the Identity setup and make sure the roles are seeded |
| `_LoginPartial` crashes after switching to `ApplicationUser` | Change `@inject SignInManager<IdentityUser>` / `UserManager<IdentityUser>` to `ApplicationUser` |
| Migration fails: "multiple cascade paths" | Use `DeleteBehavior.Restrict` (see `database-design.md` §5) |
| `The term 'Add-Migration' is not recognized` | Install `Microsoft.EntityFrameworkCore.Tools` (already referenced) and restart VS |
