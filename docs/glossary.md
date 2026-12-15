# Glossary

| Term | Meaning in DUG+ONG |
|---|---|
| **Dugtong** | Filipino for "to connect/join". The app name DUG+ONG also plays on *dugo* (blood). |
| **Account mode** | Donor mode or Requester mode. One account switches between them with a button. It changes the UI only. |
| **Donor (mode)** | Using the app to give blood. Every account has a `DonorProfile`. |
| **Requester (mode)** | Using the app to find donors for a patient. No posting limit. |
| **Admin** | Moderator who verifies accounts and removes spam. |
| **Verified account** | An account whose latest `AccountVerification` is `Approved`. |
| **Government ID** | Photo/scan of a valid ID uploaded at registration, viewable only by admins and the owner. |
| **Blood type proof** | Blood donor card, medical certificate, or blood type certification uploaded at registration. |
| **Shared location** | Coordinates the user chose to share with the "Share my location" button. |
| **City centroid** | Approximate center point of a Metro Manila city, used when no location was shared. |
| **Haversine distance** | Straight-line distance between two coordinates, in km. |
| **Metro Manila LGUs** | The 16 cities + 1 municipality (Pateros) of the National Capital Region. |
| **Blood request** | A post asking for units of a given blood type at a hospital by a deadline. |
| **Compatible** | The donor's red blood cells can be given to the recipient's type, per the table in `blood-compatibility.md`. |
| **Exact match** | Donor type = requested type. Sorted first. |
| **Universal donor** | O−: can give to every type. |
| **Universal recipient** | AB+: can receive from every type. |
| **Match** | A donor–request pair that passes all 6 matching rules. Sorted by distance. |
| **Cooldown** | The 3 calendar months after a completed donation when the donor is left out of matching. |
| **Next eligible date** | Last `DonationDate` + 3 months. |
| **Response** | A donor's answer to a request: Pending, Accepted, Declined, Completed, or Cancelled. |
| **Completed donation** | Confirmed by the requester. The only thing that creates `DonationHistory`. |
| **Fulfilled** | The requester closed the request manually because enough units were received. |
| **Expired** | The deadline passed before the request was fulfilled (applied on read). |
| **Removed** | Cancelled by the requester or removed by an admin (soft delete). |
| **Urgency** | Normal, High, or Critical. Affects sort order. |
| **Unit** | One bag of donated whole blood (~450 mL). |
| **Crossmatching** | A lab test done by the hospital/blood bank. **Not** done by this app. |
| **SQL Server** | The database. SQL Server LocalDB for development; Azure SQL Database in production (D-44). |
| **Code-First** | EF Core creates the DB schema from C# classes via migrations. |
