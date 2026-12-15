# DUG+ONG — Deployment (SQL Server)

DUG+ONG runs as one ASP.NET Core MVC app backed by **Microsoft SQL Server**. The Razor frontend is served by the same app; there is no separate frontend service.

## Deploy: Render web service + Azure SQL Database (free offer)

Render runs the Docker web service (`render.yaml`). Render has no managed SQL Server, so the database is an **Azure SQL Database** on Microsoft's free offer (serverless, 32 GB, auto-pauses when idle).

### 1. Create the Azure SQL database

1. In the [Azure portal](https://portal.azure.com) choose **Create a resource → SQL Database**. On the page, click **Apply offer** on the "Want to try Azure SQL Database for free?" banner.
2. Resource group: new, e.g. `dugtong-rg`. Database name: `DugtongDb`.
3. Server: **Create new**. Pick a region near the Render service (Render runs in Singapore, so **Southeast Asia**). Authentication: **Use SQL authentication**. Choose an admin login and a strong password, and keep them for step 3.
4. Under the free offer, set **Behavior when free limit reached** to **Auto-pause the database until next month**, so it never bills.
5. **Networking:** connectivity method **Public endpoint**. Turn **Allow Azure services and resources to access this server** off, and **Add current client IP address** on (lets you use SSMS from your PC).
6. Review and create.

### 2. Let Render reach the database

Render's outbound IPs are listed in the Render dashboard: **dugtong → Connect → Outbound**. In the Azure portal open the SQL **server** → **Security → Networking → Firewall rules** and add one rule per range (or per address), then **Save**.

### 3. Point Render at the database

In the Render dashboard open **dugtong → Environment**:

1. Add `ConnectionStrings__DefaultConnection`:
   `Server=tcp:<your-server>.database.windows.net,1433;Initial Catalog=DugtongDb;User ID=<admin login>;Password=<password>;Encrypt=True;TrustServerCertificate=False;Connection Timeout=60;`
   (Azure portal → the database → **Connection strings → ADO.NET** shows the first part; `Connection Timeout=60` gives a paused database time to resume.)
2. Delete `DATABASE_URL` (left over from PostgreSQL; the app no longer reads it).
3. Add `Seed__AdminPassword` if you want the `admin@dugtong.test` account (see below).
4. **Save, rebuild, and deploy.**

On startup the app applies the EF Core migrations (`InitialSqlServer`, `AddUploadedFiles`) to the empty database, so no manual SQL is needed. Transient errors (including the one Azure returns while a paused database resumes) are retried by EF Core's `EnableRetryOnFailure`. To apply the schema yourself instead, run `dotnet ef database update --connection "<connection string>"`, or `dotnet ef migrations script --idempotent -o dugtong.sql` and run the script in SSMS.

### Other SQL Server hosts

Any SQL Server the web service can reach works the same way: set `ConnectionStrings__DefaultConnection` and deploy. For Azure App Service or IIS hosting see [deployment-sqlserver-archive.md](deployment-sqlserver-archive.md).

## After the first deploy

Outside Development the app creates the `User` and `Admin` roles, the `admin@dugtong.test` account only if `Seed__AdminPassword` is set (otherwise the log warns "No admin account exists"), and the starter blood bank directory if `Seed__StarterBloodBanks` is `true` (set in `render.yaml`). It creates **no demo data**. Until there is an admin, nobody can be verified and no request can be posted.

1. **Create the first admin.** The quickest way: in the host's environment settings (Render: **dugtong → Environment**) add `Seed__AdminPassword` with a strong password (uppercase, lowercase, number and symbol, at least 6 characters), save, and let the service redeploy. On startup the app creates **`admin@dugtong.test`** with that password (the log shows "Created the admin account"). Sign in with it. The setting is read only when the account is first created: changing it later does not change the password (use **Manage account → Password** instead), and removing it does not delete the account.

   Alternatively, promote your own account: register normally on the live site with a Gmail address you control. Then connect to the database in SSMS (or the Azure portal **Query editor**) and run, with your own email:

   ```sql
   INSERT INTO [AspNetUserRoles] ([UserId], [RoleId])
   SELECT u.[Id], r.[Id]
   FROM [AspNetUsers] u, [AspNetRoles] r
   WHERE u.[NormalizedEmail] = UPPER('your.name@gmail.com')
     AND r.[NormalizedName] = 'ADMIN';
   ```

   Sign out and back in so the new role is in your cookie. `/Dashboard` now opens `/Admin`.
2. **Check the blood banks.** With `Seed__StarterBloodBanks=true` (the Blueprint sets it), the first startup fills the empty directory with 11 curated Metro Manila blood banks and hospitals (Philippine Red Cross, Philippine Blood Center, PGH, NKTI, St. Luke's QC, UERM, Makati Medical Center, The Medical City), each with an address, hours and a map pin (the log shows "Added 11 starter blood bank listings"). It never runs again once the directory has any listing, so your edits and deletions stay. Open `/Admin/BloodBanks`, confirm the hours and add phone numbers before relying on them. Without the setting, add listings there yourself. Blood requests require one (rule 17).
3. Optionally add blood drives (`/Admin/BloodDrives`) and stories (`/Admin/Stories`).

## Free preview limits

The Blueprint uses free instances to avoid charges. Free web service filesystems are ephemeral. Verification documents (D-43) and the Data Protection keys behind sign-in cookies and antiforgery tokens (D-45) are stored in the database, so both survive restarts and redeploys. Documents uploaded before D-43 were lost with the old disk; ask those users to resubmit. The keys are not encrypted inside the database, so keep the database firewall and credentials private. Configure backups before collecting real account data.

The app has no separate image-upload feature added for this deployment. Existing account-verification document upload flows are part of the current app.
