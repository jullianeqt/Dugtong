# DUG+ONG — Project Idea

> **Dugtong** (Filipino): *to connect, to join, to link together.*
> DUG+ONG joins the word with "dugo" (blood): a web app that connects people who need blood with people who can give it.

---

## 1. The problem

When a patient in the Philippines needs blood, the hospital often tells the family to **find their own donors** or "replace" the units used. What usually happens next:

- Relatives post on Facebook, group chats, and community pages asking for a specific blood type.
- The posts spread, but **most people who see them cannot donate**: wrong blood type, donated recently, or too far away.
- People who *could* help often don't know they are compatible. For example, an O− donor can give to an A+ patient, but a post saying "Need A+" doesn't tell them that.
- Phone numbers get posted publicly and the family gets flooded with calls, including scams.
- There is no way to tell whether a request is real, still open, or already fulfilled.

The search is slow, stressful, and happens when time matters most.

## 2. The idea

A single web app where:

1. Everyone in **Metro Manila** registers **one account** with their name, Gmail, mobile number, address, blood type, a **government ID**, and a **blood type proof** (donor card, medical certificate, or blood type certification). An **admin verifies** it.
2. With one button, a user switches between **Donor mode** (offer to give) and **Requester mode** (look for donors for a patient).
3. Requesters post a request: blood type needed, hospital (with a **map pin**), units, urgency, and deadline. **No limit** on how often.
4. Donors **share their location**. The system **matches** by **blood type compatibility**, not just identical types, and shows the **closest** first.
5. Donors see **"where your blood is needed, nearest first"** and can accept or decline.
6. A donor's contact number and location are shared **only after they accept**, and **only with that requester**.
7. When the donation actually happens, the requester marks it **completed**. This saves it to history and starts the donor's **3-month cooldown**. Their requester side is unaffected.

## 3. Who it is for

| User | Need |
|---|---|
| **User in Requester mode** | Find compatible, available donors **near the hospital** quickly, without broadcasting a phone number to the whole internet. |
| **User in Donor mode** | See where their blood type is needed **nearby**, keep their number and location private until they say yes, and keep a record of donations. |
| **Admin** | Keep the platform trustworthy: verify every account's ID and blood type, remove spam, and see what's happening. |

The same person can be both: a donor today, and a requester when their own family needs blood.

## 4. What makes it different from a Facebook post

| Facebook post | DUG+ONG |
|---|---|
| "Need A+" reaches everyone | Reaches only donors whose blood is **compatible** with A+ (A+, A−, O+, O−) |
| Donors must know compatibility rules themselves | The app explains it: *"Your O− blood is compatible with this A+ request · 2.4 km away."* |
| Donors from across the country reply | Metro Manila only, **closest donors first** |
| Phone number public | Contact shared only after the donor accepts, only with that requester |
| No idea whether the request is real, or whether a donor's blood type is true | Every account is verified by an admin with a government ID and a blood type proof |
| No idea whether it's still needed | Status: Open → Matched → Fulfilled / Expired |
| Someone who donated last month gets asked again | Donors in their 3-month cooldown are left out automatically |

## 5. What it is NOT

- **Not a medical system.** It does not assess eligibility, diagnose, crossmatch, or manage blood bank inventory.
- **Not a certificate verification system.** Users do upload a blood type proof, but only so an admin can confirm their account at sign-up. The app's purpose is coordination.
- **Not a mobile app.** It is a responsive web app only.

Every relevant page carries this disclaimer:

> **"For coordination only. Always confirm with the hospital or blood bank."**

## 6. Success looks like

- A verified user can post a request and see compatible, available donors **sorted by distance** within a minute.
- A donor sees only requests they can actually help with, nearest first.
- No donor's phone number or location is ever visible to someone they did not accept.
- Every account in the system has been checked by an admin.
- Every completed donation is recorded, and that donor is automatically rested for 3 months.

## 7. Scope of this project

This is a 2nd-year BSCS **Application Development** project built with **ASP.NET Core MVC, EF Core, SQL Server LocalDB, and ASP.NET Core Identity**. Scope is kept to the core coordination loop. Notifications, SMS, chat, directions, and mobile apps are **out of scope**. Maps are used only for location sharing and distance sorting. See [`prd.md`](prd.md) for the full requirements.
