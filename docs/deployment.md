# DUG+ONG — Deployment Guide

Step-by-step instructions for deploying **DUG+ONG** on its current technology stack ([AGENTS.md](../AGENTS.md) §2, [system-design.md](system-design.md) §9), with zero framework, database provider, or authentication changes.

---

## 1. Current stack & hosting options

DUG+ONG is a server-side rendered **ASP.NET Core MVC (`.NET 11`)** monolith backed by **Microsoft SQL Server** and **local persistent disk** for verification uploads:

| Layer | Current implementation | Production requirement |
|---|---|---|
| **Web app** | ASP.NET Core MVC (`net11.0`), Razor Views, Bootstrap, `wwwroot` (`MapStaticAssets`) | Windows host running `.NET 11` (framework-dependent or self-contained publish), **single instance** while uploads live on local disk |
| **Authentication** | ASP.NET Core Identity (cookie auth, roles `User` and `Admin`) | **HTTPS** + persisted ASP.NET Core Data Protection keys so login cookies and antiforgery tokens survive restarts |
| **Database** | EF Core 11 + `Microsoft.EntityFrameworkCore.SqlServer` (+ `Microsoft.Data.SqlClient.Extensions.Azure`) | **Azure SQL Database** or **SQL Server / SQL Server Express** (existing migrations work as-is) |
| **Verification uploads** | `FileStorageService` writing JPG/PNG/PDF (`<= 5 MB` each, `11 MB` form limit) to `Storage:UploadRoot` | **Persistent writable disk outside `wwwroot`** and outside the publish folder so redeploys never wipe uploaded IDs |
| **Maps & location** | Browser Geolocation API + Leaflet 1.9.4 (loaded from `unpkg.com` CDN in `Views/Shared/_Map.cshtml`) + OpenStreetMap tiles (`Maps:TileUrl`) | **HTTPS** (required by browsers for `navigator.geolocation`); outbound internet from the user's browser to `unpkg.com` and OpenStreetMap tiles |
| **Time zone** | All DB timestamps stored in **UTC**; `ManilaTime` converts to/from UTC+8 | Independent of host OS timezone |

### Supported deployment paths

Choose the path that fits your environment — both run the exact codebase on `main`:

- **Path A — Azure App Service (Windows) + Azure SQL Database (Recommended cloud option):** Built-in HTTPS, managed SQL Server, persistent storage at `D:\home\data\uploads`, and automatic Data Protection key persistence.
- **Path B — Windows Server + IIS + SQL Server / SQL Server Express (Self-hosted / VM / on-premises):** Full control on a Windows machine with IIS, NTFS-scoped upload storage, and an HTTPS certificate.

```mermaid
flowchart LR
    Browser["User Browser (HTTPS + Geolocation)"]
    Host["Azure App Service Windows / IIS (ASP.NET Core MVC .NET 11)"]
    SqlDb["Azure SQL Database / SQL Server (DugOngDB)"]
    Disk["Persistent Disk outside wwwroot (uploads/ + Data Protection keys)"]
    Osm["Leaflet CDN (unpkg.com) & OpenStreetMap Tiles (browser only)"]

    Browser -->|"HTTPS requests"| Host
    Browser -.->|"Map tiles"| Osm
    Host -->|"EF Core + Identity (TLS)"| SqlDb
    Host -->|"Verification IDs & keys"| Disk
```

---

## 2. Pre-deployment checklist

Run these checks locally from the repository root (the folder containing `Dugtong.csproj`) before deploying:

1. **Verify tests and Release build pass:**
   ```powershell
   dotnet restore
   dotnet test
   dotnet build -c Release
   ```
2. **Verify no secrets or real uploads are tracked by Git:**
   - Confirm `appsettings.json` contains only the local LocalDB connection string and default settings — never production passwords.
   - Confirm `.gitignore` ignores `App_Data/uploads/`, `publish/`, and `*.pubxml`.
   - Confirm no local dev sample files exist inside any folder you publish.
3. **Know what changes in `ASPNETCORE_ENVIRONMENT=Production`:**
   - `Program.cs` disables `UseMigrationsEndPoint()`, enables `UseExceptionHandler("/Home/Error")`, enables `UseHsts()`, and keeps `UseHttpsRedirection()`.
   - `SeedData.InitializeAsync` (`Data/SeedData.cs`) runs on startup and **only ensures the `User` and `Admin` roles exist**. It skips `admin@dugtong.test` and all `@dugtong.test` demo data ([AGENTS.md](../AGENTS.md) rule 14).
   - **Important:** Because `SeedData.InitializeAsync` queries `AspNetRoles` at startup, **you must apply EF Core migrations to the production database before starting the web app for the first time**, or startup will fail with `Invalid object name 'AspNetRoles'`.
4. **Keep instance count at 1:**
   - Because `FileStorageService` stores verification documents on local disk (`Storage:UploadRoot`), run **1 web instance** until storage is moved to shared object storage (e.g., Azure Blob Storage).
5. **If placing an external reverse proxy (Cloudflare, Nginx, Front Door) in front of the app:**
   - IIS and Azure App Service handle their own front-end TLS termination automatically via IIS integration. If you add an extra proxy in front of IIS/App Service, configure `ForwardedHeadersMiddleware` (`X-Forwarded-For`, `X-Forwarded-Proto`) in `Program.cs` before `UseHttpsRedirection()`.

---

## 3. Production configuration reference

Every setting below overrides `appsettings.json` via environment variables (use `__` for nested keys) or Azure App Service Configuration. Never edit `appsettings.json` with production credentials.

| Config key | Environment variable / App Setting | Default (`appsettings.json`) | Recommended production value |
|---|---|---|---|
| Environment | `ASPNETCORE_ENVIRONMENT` | *(launchSettings only)* | `Production` |
| DB connection string | `ConnectionStrings__DefaultConnection` | LocalDB | Production Azure SQL / SQL Server connection string (`Encrypt=True`) |
| Upload root | `Storage__UploadRoot` | `App_Data/uploads` | **Absolute path outside `wwwroot` and app folder** — Azure: `D:\home\data\uploads`; IIS: `C:\DugtongData\uploads` |
| Max upload size | `Storage__MaxFileBytes` | `5242880` (5 MB) | `5242880` (must stay `<= 5 MB` per file; `FormOptions.MultipartBodyLengthLimit` in `Program.cs` is `11 MB` total) |
| Map tile URL | `Maps__TileUrl` | `https://tile.openstreetmap.org/{z}/{x}/{y}.png` | Keep default (or another compatible OSM tile server) |
| Allowed hosts | `AllowedHosts` | `*` | Semicolon-separated production hostnames, e.g. `dugtong.azurewebsites.net;dugtong.example.org` |

> **Never set `Seed__AdminPassword` or `Seed__DemoPassword` in production.** Demo accounts use fake `.test` emails and are restricted to `Development` by `SeedData.cs`.

---

## 4. Path A — Deploy to Azure App Service (Windows) + Azure SQL Database

### Prerequisites
- An Azure account (Azure for Students or Pay-As-You-Go)
- Local machine with `.NET 11` SDK, `dotnet-ef` (`dotnet tool install --global dotnet-ef`), and either **Azure CLI** (`az`) or **Visual Studio** / **Azure Portal**
- Choose **Southeast Asia (Singapore)** for both App Service and Azure SQL to minimize latency for Metro Manila users

### Step 1: Create the Azure SQL Server and Database

1. In the [Azure Portal](https://portal.azure.com/) → **Create a resource → SQL Database**:
   - **Resource group:** e.g. `rg-dugtong-prod`
   - **Database name:** `DugOngDB`
   - **Server:** Create new (e.g. `sql-dugtong-prod`), region **Southeast Asia**, SQL authentication with a strong admin username and password (store in a password manager).
   - **Compute + storage:** Basic or Free/Serverless General Purpose tier (sufficient for class/demo traffic).
2. Under **Networking**:
   - **Connectivity method:** Public endpoint
   - **Allow Azure services and resources to access this server:** **Yes**
   - **Add current client IP address:** **Yes** (temporarily, so you can run EF migrations and bootstrap the first admin from your workstation)
3. After creation, open the database → **Connection strings → ADO.NET** and copy the connection string, replacing `{your_password}` with your SQL password:
   ```text
   Server=tcp:sql-dugtong-prod.database.windows.net,1433;Initial Catalog=DugOngDB;Persist Security Info=False;User ID=<sql-admin>;Password=<strong-password>;MultipleActiveResultSets=False;Encrypt=True;TrustServerCertificate=False;Connection Timeout=30;
   ```

### Step 2: Apply EF Core migrations to Azure SQL (before starting the app)

The project has three SQL Server migrations in `Data/Migrations/`:
1. `00000000000000_CreateIdentitySchema`
2. `20261125025339_InitialBloodDonationSchema`
3. `20261125042251_AddRequestRemovalAudit`

Apply them from your repo root using a temporary shell environment variable (do **not** paste the connection string into `appsettings.json`):

```powershell
dotnet restore
$env:ConnectionStrings__DefaultConnection = "Server=tcp:sql-dugtong-prod.database.windows.net,1433;Initial Catalog=DugOngDB;User ID=<sql-admin>;Password=<strong-password>;Encrypt=True;TrustServerCertificate=False;Connection Timeout=30;"
dotnet ef database update
Remove-Item Env:ConnectionStrings__DefaultConnection
```

**Alternative (SQL script via Azure Portal Query Editor or SSMS):**
```powershell
dotnet ef migrations script --idempotent -o migrate.sql
```
Run `migrate.sql` against `DugOngDB`, then delete the local `migrate.sql` file.

### Step 3: Create the Azure App Service (Windows)

1. In Azure Portal → **Create a resource → Web App**:
   - **Resource group:** `rg-dugtong-prod`
   - **Name:** e.g. `dugtong-app` (produces `https://dugtong-app.azurewebsites.net`)
   - **Publish:** Code
   - **Runtime stack:** `.NET 11` (if `.NET 11` is not yet listed on your App Service stamp, select the latest Windows `.NET` stack and use the **self-contained** publish command in Step 5)
   - **Operating System:** **Windows**
   - **Region:** **Southeast Asia**
   - **Pricing plan:** Free (`F1`, 32-bit only) for quick testing, or **Basic (`B1`)** for **Always On**, custom domain TLS, and 64-bit workers
2. Once created, configure these baseline settings:
   - **Settings → Configuration → General settings:**
     - **Platform:** **64 Bit** (when using `B1+` with `-r win-x64`; Windows App Service defaults to 32-bit, and `F1` supports 32-bit only — deploying `-r win-x64` onto a 32-bit worker fails with HTTP `500.32`)
     - **HTTPS Only:** **On** (also under **Settings → TLS/SSL settings**; required for Browser Geolocation)
     - **Minimum Inbound TLS Version:** **1.2**
     - **Always On:** **On** (if on `B1` or higher)
   - **Settings → Scale out:** keep **Instance count = 1** (required while verification documents are stored on App Service local storage).

### Step 4: Configure Connection Strings and Environment Variables

In the Web App → **Settings → Environment variables**:

1. **Connection strings tab** → **Add**:
   - **Name:** `DefaultConnection`
   - **Value:** your Azure SQL ADO.NET connection string from Step 1
   - **Type:** `SQLAzure`
2. **App settings tab** → **Add** each of the following:
   - `ASPNETCORE_ENVIRONMENT` = `Production`
   - `Storage__UploadRoot` = `D:\home\data\uploads`
   - `Storage__MaxFileBytes` = `5242880`
   - `Maps__TileUrl` = `https://tile.openstreetmap.org/{z}/{x}/{y}.png`
   - `AllowedHosts` = `dugtong-app.azurewebsites.net` *(add `;your-custom-domain.com` if you attach a custom domain)*
3. Click **Apply** and confirm the restart.

> **Why `D:\home\data\uploads` instead of `App_Data/uploads`?**
> `FileStorageService` runs `Path.GetFullPath(Path.Combine(env.ContentRootPath, opts.UploadRoot))`, so an absolute path works with zero code changes. On Azure App Service Windows, `D:\home\data\` is persistent storage **outside** `D:\home\site\wwwroot`: it stays writable even when Zip Deploy mounts the app read-only (`WEBSITE_RUN_FROM_PACKAGE=1`), is never overwritten during redeploys, and is never publicly served as static content.
>
> **Data Protection keys on Azure App Service:** ASP.NET Core automatically detects Azure App Service and persists Data Protection keys to `%HOME%\ASP.NET\DataProtection-Keys`, so login cookies and antiforgery tokens survive restarts and deployments.

### Step 5: Publish and Deploy

From the repository root in PowerShell:

1. **Publish a clean Release build** (choose **self-contained** if Azure App Service does not yet have the `.NET 11` runtime pre-installed; match the RID to your App Service **Platform** setting — `win-x64` for 64-bit `B1+`, or `win-x86` for 32-bit/`F1`):
   ```powershell
   # Option 1a: Self-contained 64-bit (B1+ with Platform = 64 Bit)
   dotnet publish Dugtong.csproj -c Release -r win-x64 --self-contained true -o .\publish

   # Option 1b: Self-contained 32-bit (required on Free F1 or default 32-bit Platform)
   # dotnet publish Dugtong.csproj -c Release -r win-x86 --self-contained true -o .\publish

   # Option 2: Framework-dependent (only if .NET 11 is natively available on your App Service)
   # dotnet publish Dugtong.csproj -c Release -o .\publish
   ```
2. **Verify no local uploads were copied** into `.\publish`:
   ```powershell
   Test-Path .\publish\App_Data\uploads
   ```
   If `True`, delete `.\publish\App_Data\uploads` before zipping.
3. **Zip and deploy with Azure CLI:**
   ```powershell
   Compress-Archive -Path .\publish\* -DestinationPath .\dugtong-release.zip -Force
   az login
   az webapp deploy --resource-group rg-dugtong-prod --name dugtong-app --src-path .\dugtong-release.zip --type zip
   Remove-Item .\dugtong-release.zip
   Remove-Item .\publish -Recurse -Force
   ```
   *(Visual Studio alternative: Right-click `Dugtong.csproj` → **Publish** → **Azure** → **Azure App Service (Windows)** → select `dugtong-app` → keep `*.pubxml` git-ignored → **Publish**.)*
4. Open `https://dugtong-app.azurewebsites.net/` and confirm the home page renders. On first boot, `SeedData.EnsureRolesAsync` automatically seeds the `User` and `Admin` roles in `AspNetRoles`.
5. **(Recommended)** After finishing [§6 Bootstrapping the first production Admin account](#6-bootstrapping-the-first-production-admin-account), remove your temporary workstation IP from the Azure SQL firewall.

---

## 5. Path B — Deploy to Windows Server + IIS + SQL Server

Use this path when hosting on a Windows Server VM, campus lab server, or on-premises machine.

### Prerequisites
- Windows Server 2022/2025 (or Windows 10/11 Pro for local/LAN staging) with **IIS (Web Server)** enabled
- **SQL Server** (Express, Standard, or Developer for non-production staging)
- **.NET 11 ASP.NET Core Hosting Bundle** installed on the server (install *after* enabling IIS, then run `iisreset`; installs the ASP.NET Core Module v2 `AspNetCoreModuleV2` needed to host either framework-dependent or self-contained apps)
- A valid **TLS/HTTPS certificate** bound to port `443` (e.g., Let's Encrypt via `win-acme`, or an institutional/CA certificate) — required for Browser Geolocation

### Step 1: Create the SQL Server Database and Login

In SQL Server Management Studio (SSMS) or `sqlcmd`, create the database and a least-privilege login (or grant access to the IIS Application Pool identity `IIS AppPool\Dugtong` when SQL Server is on the same machine):

```sql
CREATE DATABASE DugOngDB;
GO

-- Option 1: SQL login (works for local or remote SQL Server)
CREATE LOGIN dugtong_app WITH PASSWORD = '<strong-unique-password>';
GO
USE DugOngDB;
GO
CREATE USER dugtong_app FOR LOGIN dugtong_app;
ALTER ROLE db_datareader ADD MEMBER dugtong_app;
ALTER ROLE db_datawriter ADD MEMBER dugtong_app;
GO

-- Option 2 (same-machine Windows auth): replace dugtong_app with [IIS AppPool\Dugtong]
-- Note: use a separate migration login (db_owner / db_ddladmin) when running EF migrations.
```

### Step 2: Apply EF Core Migrations

From a developer machine with network access to SQL Server (or using a generated idempotent SQL script on the server):

```powershell
# Generate an idempotent script on your dev machine:
dotnet restore
dotnet ef migrations script --idempotent -o migrate.sql
```

Execute `migrate.sql` against `DugOngDB` in SSMS using a login with schema permissions (`db_owner` or `db_ddladmin`).

*(Alternatively, run `dotnet ef database update` directly with `$env:ConnectionStrings__DefaultConnection` set temporarily.)*

### Step 3: Prepare Directories and NTFS Permissions

Keep the published site and uploaded verification files in **separate folders**:

1. Create the web application folder: `C:\inetpub\dugtong`
2. Create the persistent upload folder (outside `wwwroot` and outside the site folder): `C:\DugtongData\uploads`
3. (Recommended) Create a folder for IIS app logs if troubleshooting: `C:\DugtongData\logs`

After creating the IIS Application Pool `Dugtong` in Step 5, grant least-privilege NTFS permissions:
- `C:\inetpub\dugtong` → `IIS AppPool\Dugtong`: **Read & execute** (read-only)
- `C:\DugtongData\uploads` → `IIS AppPool\Dugtong`: **Modify** (Read, Write, Delete — needed by `FileStorageService` to save and clean up files)
- Verify `Users` / `Everyone` have **no** access to `C:\DugtongData\uploads` (contains sensitive government IDs and medical/blood-type proofs).

### Step 4: Publish the Application

On your build machine:

```powershell
# Framework-dependent (requires .NET 11 ASP.NET Core Hosting Bundle on the server)
dotnet publish Dugtong.csproj -c Release -o .\publish

# Or self-contained (still requires AspNetCoreModuleV2 from the Hosting Bundle, but bundles .NET 11 runtime)
# dotnet publish Dugtong.csproj -c Release -r win-x64 --self-contained true -o .\publish
```

Ensure `.\publish\App_Data\uploads` does **not** exist, then copy the contents of `.\publish\` into `C:\inetpub\dugtong\`.

### Step 5: Configure IIS, HTTPS, and Environment Variables

1. **Create the Application Pool** in IIS Manager (**Application Pools → Add Application Pool**):
   - **Name:** `Dugtong`
   - **.NET CLR version:** **No Managed Code** (ASP.NET Core runs via `AspNetCoreModuleV2` — in-process by default — not the .NET Framework CLR)
   - **Managed pipeline mode:** Integrated
   - Open **Advanced Settings** on the `Dugtong` AppPool:
     - **Load User Profile:** **`True`** (ensures ASP.NET Core Data Protection keys persist across AppPool recycles so users are not logged out and CSRF tokens stay valid)
     - **Start Mode:** `AlwaysRunning` (optional, prevents cold start delay)
2. **Create the Website** (**Sites → Add Website**):
   - **Site name:** `Dugtong`
   - **Application pool:** `Dugtong`
   - **Physical path:** `C:\inetpub\dugtong`
   - **Binding:** Type `https`, Port `443`, Host name `dugtong.example.org`, select your valid TLS certificate.
   - Add an `http` (port `80`) binding if you want `app.UseHttpsRedirection()` to redirect HTTP visitors to HTTPS.
3. **Configure Production Environment Variables:**
   Set these at the site/application pool level (via IIS Configuration Editor → `system.webServer/aspNetCore` section → `environmentVariables` collection, Windows system environment variables, or an untracked server-only `appsettings.Production.json` outside Git with restricted NTFS ACLs):
   - `ASPNETCORE_ENVIRONMENT` = `Production`
   - `ConnectionStrings__DefaultConnection` = `Server=<sql-host>;Database=DugOngDB;User Id=dugtong_app;Password=<strong-password>;Encrypt=True;TrustServerCertificate=False;` *(or `Integrated Security=True` if using `IIS AppPool\Dugtong` locally)*
   - `Storage__UploadRoot` = `C:\DugtongData\uploads`
   - `Storage__MaxFileBytes` = `5242880`
   - `AllowedHosts` = `dugtong.example.org`
4. **Verify IIS Upload Limit (`web.config`):**
   - DUG+ONG allows two files of up to 5 MB each (`FormOptions.MultipartBodyLengthLimit = 11 MB`).
   - IIS's default `requestFiltering` `maxAllowedContentLength` is `30000000` (~28.6 MB), which already accommodates 11 MB. If your server enforces a lower global limit, set `<requestLimits maxAllowedContentLength="12582912" />` (12 MB) in `web.config` under `<system.webServer><security><requestFiltering>`.
5. **Start the Site** and browse to `https://dugtong.example.org/`.

---

## 6. Bootstrapping the first production Admin account

In `Production`, `SeedData.InitializeAsync` creates only the `User` and `Admin` Identity roles — it deliberately does **not** create `admin@dugtong.test` or any default admin credentials.

Follow these steps once after the first deployment:

1. **Register the admin's real account** on the live site at `/Identity/Account/Register`:
   - Use a real `@gmail.com` address controlled by the administrator and a strong password.
   - Upload two placeholder JPG/PNG images (you will delete them in Step 3).
2. **Promote the account to `Admin` and remove its `User`/donor records** using Azure Portal Query Editor or SSMS against `DugOngDB` (matching `SeedData.EnsureDevAdminAsync`, where admins have only the `Admin` role and no `DonorProfile`):
   ```sql
   DECLARE @AdminEmail nvarchar(256) = N'your-admin@gmail.com';
   DECLARE @UserId nvarchar(450);

   SELECT @UserId = Id
   FROM dbo.AspNetUsers
   WHERE NormalizedEmail = UPPER(@AdminEmail);

   IF @UserId IS NULL
   BEGIN
       THROW 51000, 'User not found. Register the account first.', 1;
   END

   -- Preview temporary files to delete from disk after this script
   SELECT vd.StoredFileName
   FROM dbo.VerificationDocuments vd
   INNER JOIN dbo.AccountVerifications av ON av.AccountVerificationId = vd.AccountVerificationId
   WHERE av.UserId = @UserId;

   BEGIN TRANSACTION;

   -- 1. Grant Admin role
   INSERT INTO dbo.AspNetUserRoles (UserId, RoleId)
   SELECT @UserId, r.Id
   FROM dbo.AspNetRoles r
   WHERE r.NormalizedName = N'ADMIN'
     AND NOT EXISTS (
         SELECT 1 FROM dbo.AspNetUserRoles ur
         WHERE ur.UserId = @UserId AND ur.RoleId = r.Id
     );

   -- 2. Remove User role
   DELETE ur
   FROM dbo.AspNetUserRoles ur
   INNER JOIN dbo.AspNetRoles r ON r.Id = ur.RoleId
   WHERE ur.UserId = @UserId
     AND r.NormalizedName = N'USER';

   -- 3. Remove the temporary verification & donor profile created by Register
   DELETE vd
   FROM dbo.VerificationDocuments vd
   INNER JOIN dbo.AccountVerifications av ON av.AccountVerificationId = vd.AccountVerificationId
   WHERE av.UserId = @UserId;

   DELETE FROM dbo.AccountVerifications WHERE UserId = @UserId;
   DELETE FROM dbo.DonorProfiles WHERE UserId = @UserId;

   COMMIT TRANSACTION;
   ```
3. **Delete the temporary uploaded files** printed by the `SELECT vd.StoredFileName` query from your `Storage__UploadRoot` folder (`D:\home\data\uploads\...` on Azure via Kudu/SSH, or `C:\DugtongData\uploads\...` on IIS).
4. **Sign out and sign back in** as the admin so the auth cookie picks up the `Admin` role claim.
5. Open `/Admin` and confirm the Admin Dashboard, verification queue (`/Admin/Verifications`), user list (`/Admin/Users`), and request moderation (`/Admin/Requests`) all load cleanly.

---

## 7. Post-deployment verification checklist

Run these checks against the live `https://` URL right after deploying (see [testing-plan.md](testing-plan.md) for the full acceptance script):

### Core functionality
- [ ] Anonymous public pages load over HTTPS without redirecting to Login: `/`, `/Home/Compatibility`, `/Home/Privacy`.
- [ ] Static assets (Bootstrap, `site.css`, `favicon.svg`, `InterVariable.woff2`) load with `200 OK`.
- [ ] Registration (`/Identity/Account/Register`) works with a `@gmail.com` address, Metro Manila city, privacy consent, and two uploads (JPG/PNG/PDF, each `<= 5 MB`):
  - Files are created inside `Storage__UploadRoot/{yyyy}/{MM}/{guid}.{ext}`.
  - Direct static URL access to the upload path returns `404`.
- [ ] Unverified user can log in and view `/Verification`, but hitting `/BloodRequest/Create` or accepting a request redirects to `/Verification`.
- [ ] Admin logs in, opens `/Admin/Verifications`, previews both uploaded files via `/Admin/Document/{id}` (confirm `X-Content-Type-Options: nosniff`), and approves the account.
- [ ] Verified user can switch between **Donor mode** and **Requester mode** via the navbar switch.
- [ ] Over `https://`, **"Share my location"** prompts for browser permission, saves coordinates inside Metro Manila, and rejects coordinates outside Metro Manila.
- [ ] Leaflet map tiles load from OpenStreetMap on request create/details pages.
- [ ] End-to-end flow succeeds: post blood request with hospital pin → compatible donor sees it sorted by distance with compatibility reason → donor accepts → requester (owner) sees donor's contact + map pin → requester marks donation completed (`DonationHistory` row created, 3-month donor cooldown starts) → requester marks request fulfilled.
- [ ] Footer disclaimer is visible: *"For coordination only. Always confirm with the hospital or blood bank."*

### Persistence across restarts
- [ ] Restart the Azure App Service (or recycle the IIS AppPool):
  - An already signed-in browser stays signed in and can submit a POST form without a `400` antiforgery error (Data Protection keys persisted).
  - Previously uploaded verification documents still render at `/Admin/Document/{id}` and `/Verification/Document/{id}` (upload storage persisted).

### Security & privacy ([security-and-privacy.md](security-and-privacy.md))
- [ ] `ASPNETCORE_ENVIRONMENT` is `Production` (errors render `/Home/Error` with no stack traces or EF migration page).
- [ ] HTTP redirects to HTTPS (`UseHttpsRedirection` + HSTS enabled).
- [ ] `AspNetUsers` contains **no** `@dugtong.test` demo accounts.
- [ ] Unauthenticated requests to `/Dashboard`, `/Donor/Requests`, `/BloodRequest/Create`, `/Admin`, `/Verification/Document/1`, and `/Admin/Document/1` redirect to Login or fail authorization.
- [ ] A verified user cannot open another user's `/Verification/Document/{id}` (`404`) or see unaccepted donors' phone numbers/coordinates.
- [ ] `AllowedHosts` is restricted to your real production hostname(s).

---

## 8. Updating, rollbacks, and backups

### Deploying an update
1. **Back up the SQL database and the upload directory together** before applying changes (keeping `VerificationDocuments.StoredFileName` in sync with files on disk).
2. Run `dotnet test` locally and verify any new EF Core migrations.
3. Apply new migrations to `DugOngDB` (`dotnet ef database update` or `dotnet ef migrations script --idempotent`).
4. Publish and deploy the updated Release binaries (`.\publish`). Because `Storage__UploadRoot` lives outside the app folder, existing verification files remain untouched.
5. Re-run the smoke checks in [§7](#7-post-deployment-verification-checklist).

### Backups & RA 10173 privacy notice
- **Coordinated backups:** Configure automated Azure SQL backups (built-in) or SQL Server maintenance plans **plus** encrypted, access-restricted backups of `Storage__UploadRoot`.
- **Sensitive personal information:** Verification uploads contain government IDs and medical/blood-type documents covered by the **Philippine Data Privacy Act (RA 10173)**. Keep disk/backup permissions restricted to administrators only. As noted in [security-and-privacy.md](security-and-privacy.md) §7, any real public launch beyond a class/demo deployment requires a Data Protection Officer, encryption at rest for uploaded documents, a breach response plan, and National Privacy Commission compliance review.

---

## 9. Troubleshooting

| Symptom | Likely cause | Fix |
|---|---|---|
| Startup fails with `Invalid object name 'AspNetRoles'` | App booted before EF Core migrations were applied (`SeedData.EnsureRolesAsync` runs at startup) | Apply migrations to `DugOngDB` ([Path A Step 2](#step-2-apply-ef-core-migrations-to-azure-sql-before-starting-the-app) / [Path B Step 2](#step-2-apply-ef-core-migrations)), then restart the app |
| HTTP `500.31` / "Failed to load ASP.NET Core runtime" | `.NET 11` runtime or Hosting Bundle not installed on host | Install the `.NET 11` ASP.NET Core Hosting Bundle on IIS, or republish as self-contained (`-r win-x64 --self-contained true`) |
| `UnauthorizedAccessException` or read-only error when uploading IDs | `Storage__UploadRoot` points inside a read-only `WEBSITE_RUN_FROM_PACKAGE` app folder, or IIS AppPool lacks NTFS `Modify` rights | Point `Storage__UploadRoot` to `D:\home\data\uploads` (Azure) or `C:\DugtongData\uploads` (IIS) and grant `Modify` to `IIS AppPool\Dugtong` |
| Uploaded documents return `404` / `FileNotFoundException` after redeploy | Files were saved inside the published `App_Data/uploads` folder and wiped on redeploy | Move `Storage__UploadRoot` outside the publish directory (`D:\home\data\uploads` or `C:\DugtongData\uploads`) and restore from backup |
| Users are logged out or get `400 Bad Request` on POST forms after restart | Data Protection keys were not persisted across AppPool recycles | On IIS, set **Load User Profile = True** on the `Dugtong` AppPool (Azure App Service persists keys automatically) |
| HTTP `500.32` on Azure App Service | Self-contained RID (`win-x64` vs `win-x86`) does not match the App Service **Platform** bitness | Set **Platform = 64 Bit** on `B1+` for `win-x64`, or publish with `-r win-x86` for `F1` / 32-bit workers |
| Upload fails with HTTP `413` / IIS `404.13`, or form error (`400`/`500`) | HTTP `413` / IIS `404.13`: IIS `maxAllowedContentLength` or Kestrel `MaxRequestBodySize` exceeded. Form binding error (`400`/`500`): combined multipart body exceeds `11 MB` (`FormOptions.MultipartBodyLengthLimit`). Inline validation error (`200 OK`): a single file exceeds `5 MB` (`Storage:MaxFileBytes`) | Keep each file `<= 5 MB` (total `<= 11 MB`) and verify IIS `maxAllowedContentLength >= 12582912` (12 MB) |
| "Share my location" button does nothing or reports blocked | Site opened over plain `http://` instead of `https://`, or browser denied permission | Enforce HTTPS with a valid TLS certificate and allow location access in browser site settings |
| Map is grey / tiles fail to load / map stays blank | Client has no internet access, `unpkg.com` (Leaflet 1.9.4 CSS/JS) is blocked, or `Maps__TileUrl` is misconfigured | Allow `https://unpkg.com` and `https://tile.openstreetmap.org`, verify `Maps__TileUrl`, and check the browser console/network tab |
| `admin@dugtong.test` login fails on the live site | Expected — demo accounts and dev admin are never seeded in `Production` | Bootstrap a real admin account using [§6](#6-bootstrapping-the-first-production-admin-account) |
| `Cannot open server ... requested by the login` / `Login failed` on Azure SQL | Azure SQL firewall blocks the App Service or your workstation IP, or `DefaultConnection` is misconfigured | Enable **Allow Azure services** in Azure SQL Networking, temporarily allow your IP for migrations, and verify `DefaultConnection` uses `Encrypt=True` |
| `400 Bad Request` — Invalid Hostname | `AllowedHosts` does not include the domain used in the browser | Add the exact hostname (semicolon-separated) to `AllowedHosts` and restart |

---

> For coordination only. Always confirm with the hospital or blood bank.
