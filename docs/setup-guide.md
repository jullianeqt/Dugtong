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

## 5. Run

Press **F5** (or `dotnet run`). In development, the app:
- Applies seed data: roles, `admin@dugtong.test`, and demo donors/requesters (all fake).
- Shows the EF migrations page if the DB is behind.

| Demo account | Role | Notes |
|---|---|---|
| `admin@dugtong.test` | Admin | Password from User Secrets |
| `requester1@dugtong.test` | Requester | Verified |
| `requester2@dugtong.test` | Requester | Pending verification |
| `donor.oneg@dugtong.test` … | Donor | One per blood type |

(Demo passwords for non-admin accounts are set in `SeedData.cs` and only work in Development.)

## 6. Tests

```powershell
dotnet test
```

## 7. Common problems

| Problem | Fix |
|---|---|
| `Cannot open database "DugOngDB"` | Run `Update-Database` |
| `A network-related or instance-specific error` | `sqllocaldb start MSSQLLocalDB` |
| New user can't log in ("confirm your account") | Set `RequireConfirmedAccount = false` in `Program.cs` (no email sender in dev) |
| `[Authorize(Roles=...)]` always denies | Add `.AddRoles<IdentityRole>()` to the Identity setup and make sure the roles are seeded |
| `_LoginPartial` crashes after switching to `ApplicationUser` | Change `@inject SignInManager<IdentityUser>` / `UserManager<IdentityUser>` to `ApplicationUser` |
| Migration fails: "multiple cascade paths" | Use `DeleteBehavior.Restrict` (see `database-design.md` §5) |
| `The term 'Add-Migration' is not recognized` | Install `Microsoft.EntityFrameworkCore.Tools` (already referenced) and restart VS |
