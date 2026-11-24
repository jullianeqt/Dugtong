# Glossary

| Term | Meaning in DUG+ONG |
|---|---|
| **Dugtong** | Filipino for "to connect/join". The app name DUG+ONG also plays on *dugo* (blood). |
| **Donor** | A user who can give blood. Has one `DonorProfile`. |
| **Requester** | A user who posts blood requests for a patient. Must be verified. |
| **Admin** | Moderator who verifies requesters and removes spam. |
| **Verified requester** | A requester whose latest `RequesterVerification` is `Approved`. |
| **Blood request** | A post asking for units of a given blood type at a hospital by a deadline. |
| **Compatible** | The donor's red blood cells can be given to the recipient's type, per the table in `blood-compatibility.md`. |
| **Exact match** | Donor type = requested type. Sorted first. |
| **Universal donor** | O−: can give to every type. |
| **Universal recipient** | AB+: can receive from every type. |
| **Match** | A donor–request pair that passes all 5 matching rules. |
| **Cooldown** | The 3 calendar months after a completed donation when the donor is left out of matching. |
| **Next eligible date** | Last `DonationDate` + 3 months. |
| **Response** | A donor's answer to a request: Pending, Accepted, Declined, Completed, or Cancelled. |
| **Completed donation** | Confirmed by the requester. The only thing that creates `DonationHistory`. |
| **Fulfilled** | The requester closed the request because enough units were received. |
| **Expired** | The deadline passed before the request was fulfilled. |
| **Urgency** | Normal, High, or Critical. Affects sort order. |
| **Unit** | One bag of donated whole blood (~450 mL). |
| **Crossmatching** | A lab test done by the hospital/blood bank. **Not** done by this app. |
| **LocalDB** | Lightweight SQL Server for development (`(localdb)\MSSQLLocalDB`). |
| **Code-First** | EF Core creates the DB schema from C# classes via migrations. |
