# DUG+ONG — Render Deployment

DUG+ONG runs as one ASP.NET Core MVC Docker web service with Render PostgreSQL. The Razor frontend is served by the same app; there is no separate frontend service.

## Deploy

1. Connect the GitHub repository to Render and select **Blueprint**.
2. Select the branch containing this file and apply `render.yaml`.
3. Render creates the web service and PostgreSQL database in Singapore. The app applies EF Core migrations on startup.
4. Open the generated `onrender.com` URL and confirm the home page loads.

The Dockerfile builds and runs the .NET 11 app. Render injects `DATABASE_URL`; `Program.cs` converts the URL into an Npgsql connection string.

## After the first deploy

Outside Development the app creates the `User` and `Admin` roles, and the `admin@dugtong.test` account only if `Seed__AdminPassword` is set. It creates **no demo data or blood banks** (`SeedData` seeds those in Development only, and the PostgreSQL migration inserts no blood banks). Until you do the steps below, nobody can be verified and no request can be posted.

1. **Create the first admin.** The quickest way: in the Render dashboard open **dugtong → Environment**, add `Seed__AdminPassword` with a strong password (uppercase, lowercase, number and symbol, at least 6 characters), save, and let the service redeploy. On startup the app creates **`admin@dugtong.test`** with that password (the log shows "Created the admin account"). Sign in with it. The setting is read only when the account is first created: changing it later does not change the password (use **Manage account → Password** instead), and removing it does not delete the account.

   Alternatively, promote your own account: register normally on the live site with a Gmail address you control. Then open the database from the Render dashboard (**dugtong-db → Connect → PSQL Command**) and run, with your own email:

   ```sql
   INSERT INTO "AspNetUserRoles" ("UserId", "RoleId")
   SELECT u."Id", r."Id"
   FROM "AspNetUsers" u, "AspNetRoles" r
   WHERE u."NormalizedEmail" = UPPER('your.name@gmail.com')
     AND r."NormalizedName" = 'ADMIN';
   ```

   Sign out and back in so the new role is in your cookie. `/Dashboard` now opens `/Admin`.
2. **Add blood banks.** Go to `/Admin/BloodBanks` and add the Metro Manila blood banks requesters can choose. Blood requests require one (rule 17).
3. Optionally add blood drives (`/Admin/BloodDrives`) and stories (`/Admin/Stories`).

## Free preview limits

The Blueprint uses free instances to avoid charges. Render free Postgres expires 30 days after creation and has no backups. Free web service filesystems are ephemeral, so uploaded verification documents and data-protection keys do not survive restarts. Use fictional demo data only. Because uploads are lost on restart, the privacy notice's statement that documents are kept while an account is active does not hold on the free tier: an admin may find a pending account's files missing and must ask the user to resubmit. Upgrade the database and web service, add persistent storage for verification files and data-protection keys, and configure backups before collecting real account data.

The app has no separate image-upload feature added for this deployment. Existing account-verification document upload flows are part of the current app.
