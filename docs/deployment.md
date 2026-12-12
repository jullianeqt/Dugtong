# DUG+ONG — Render Deployment

DUG+ONG runs as one ASP.NET Core MVC Docker web service with Render PostgreSQL. The Razor frontend is served by the same app; there is no separate frontend service.

## Deploy

1. Connect the GitHub repository to Render and select **Blueprint**.
2. Select the branch containing this file and apply `render.yaml`.
3. Render creates the web service and PostgreSQL database in Singapore. The app applies EF Core migrations on startup.
4. Open the generated `onrender.com` URL and confirm the home page loads.

The Dockerfile builds and runs the .NET 11 app. Render injects `DATABASE_URL`; `Program.cs` converts the URL into an Npgsql connection string.

## Free preview limits

The Blueprint uses free instances to avoid charges. Render free Postgres expires 30 days after creation and has no backups. Free web service filesystems are ephemeral, so uploaded verification documents and data-protection keys do not survive restarts. Use fictional demo data only. Upgrade the database and web service, add persistent storage for verification files and data-protection keys, and configure backups before collecting real account data.

The app has no separate image-upload feature added for this deployment. Existing account-verification document upload flows are part of the current app.
