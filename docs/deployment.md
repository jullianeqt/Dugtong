# DUG+ONG — Deployment (SQL Server)

DUG+ONG runs as one ASP.NET Core MVC app backed by **Microsoft SQL Server**. The Razor frontend is served by the same app; there is no separate frontend service. For a full Azure App Service / IIS walkthrough see [deployment-sqlserver-archive.md](deployment-sqlserver-archive.md).

## Deploy

1. Provision a SQL Server database the host can reach: **Azure SQL Database**, or SQL Server / SQL Server Express on a VM. Create an empty database (for example `DugtongDb`) and a login for the app.
2. Set the connection string as an environment variable on the host (never commit it):
   `ConnectionStrings__DefaultConnection = Server=tcp:<server>,1433;Database=DugtongDb;User ID=<user>;Password=<password>;Encrypt=True;`
3. Deploy the app. Either publish from Visual Studio / `dotnet publish`, or use the Dockerfile (for example with `render.yaml`, which creates only the web service because Render has no managed SQL Server).
4. Outside Development the app applies EF Core migrations on startup (`InitialSqlServer`). To apply them yourself instead, run `dotnet ef database update --connection "<connection string>"` or generate a script with `dotnet ef migrations script --idempotent -o dugtong.sql` and run it in SSMS.
5. Open the site and confirm the home page loads.

## After the first deploy

Outside Development the app creates the `User` and `Admin` roles, and the `admin@dugtong.test` account only if `Seed__AdminPassword` is set. It creates **no demo data or blood banks** (`SeedData` seeds those in Development only, and the migration inserts no blood banks). Until you do the steps below, nobody can be verified and no request can be posted.

1. **Create the first admin.** The quickest way: in the host's environment settings (Render: **dugtong → Environment**) add `Seed__AdminPassword` with a strong password (uppercase, lowercase, number and symbol, at least 6 characters), save, and let the service redeploy. On startup the app creates **`admin@dugtong.test`** with that password (the log shows "Created the admin account"). Sign in with it. The setting is read only when the account is first created: changing it later does not change the password (use **Manage account → Password** instead), and removing it does not delete the account.

   Alternatively, promote your own account: register normally on the live site with a Gmail address you control. Then connect to the database in SSMS (or Azure Query editor) and run, with your own email:

   ```sql
   INSERT INTO [AspNetUserRoles] ([UserId], [RoleId])
   SELECT u.[Id], r.[Id]
   FROM [AspNetUsers] u, [AspNetRoles] r
   WHERE u.[NormalizedEmail] = UPPER('your.name@gmail.com')
     AND r.[NormalizedName] = 'ADMIN';
   ```

   Sign out and back in so the new role is in your cookie. `/Dashboard` now opens `/Admin`.
2. **Add blood banks.** Go to `/Admin/BloodBanks` and add the Metro Manila blood banks requesters can choose. Blood requests require one (rule 17).
3. Optionally add blood drives (`/Admin/BloodDrives`) and stories (`/Admin/Stories`).

## Free preview limits

The Blueprint uses free instances to avoid charges. Free web service filesystems are ephemeral, so uploaded verification documents and data-protection keys do not survive restarts. Use fictional demo data only. Because uploads are lost on restart, the privacy notice's statement that documents are kept while an account is active does not hold on the free tier: an admin may find a pending account's files missing and must ask the user to resubmit. Use a paid web service, add persistent storage for verification files and data-protection keys, and configure backups before collecting real account data.

The app has no separate image-upload feature added for this deployment. Existing account-verification document upload flows are part of the current app.
