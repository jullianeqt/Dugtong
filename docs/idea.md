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

1. **Requesters** (patients' families, hospital staff, or organizers) who have been **verified by an admin** post a blood request: blood type needed, hospital, city, units, urgency, and deadline.
2. **Donors** register once with their blood type, city, and availability.
3. The system **matches** them using **blood type compatibility**, not just identical types, and puts same-city matches first.
4. Donors see **"where your blood is needed"** and can accept or decline.
5. A donor's contact number is shared **only after they accept**, and **only with that requester**.
6. When the donation actually happens, the requester marks it **completed**. This saves it to the donor's history and starts their **3-month cooldown**.

## 3. Who it is for

| User | Need |
|---|---|
| **Requester** | Find compatible, available donors quickly without broadcasting a phone number to the whole internet. |
| **Donor** | Know where their blood type is actually needed, keep their number private until they say yes, and keep a record of their donations. |
| **Admin** | Keep the platform trustworthy: verify requesters, remove spam, and see what's happening. |

## 4. What makes it different from a Facebook post

| Facebook post | DUG+ONG |
|---|---|
| "Need A+" reaches everyone | Reaches only donors whose blood is **compatible** with A+ (A+, A−, O+, O−) |
| Donors must know compatibility rules themselves | The app explains it: *"Your O− blood is compatible with this A+ request."* |
| Phone number public | Contact shared only after the donor accepts, only with that requester |
| No idea whether the request is real | Requesters are verified by an admin |
| No idea whether it's still needed | Status: Open → Matched → Fulfilled / Expired |
| Someone who donated last month gets asked again | Donors in their 3-month cooldown are left out automatically |

## 5. What it is NOT

- **Not a medical system.** It does not assess eligibility, diagnose, crossmatch, or manage blood bank inventory.
- **Not a certificate verification system.** (An earlier version of the idea described it that way. That direction has been dropped.)
- **Not a mobile app.** It is a responsive web app only.

Every relevant page carries this disclaimer:

> **"For coordination only. Always confirm with the hospital or blood bank."**

## 6. Success looks like

- A verified requester can post a request and see compatible, available donors within a minute.
- A donor sees only requests they can actually help with.
- No donor's phone number is ever visible to someone they did not accept.
- Every completed donation is recorded, and that donor is automatically rested for 3 months.

## 7. Scope of this project

This is a 2nd-year BSCS **Application Development** project built with **ASP.NET Core MVC, EF Core, SQL Server LocalDB, and ASP.NET Core Identity**. Scope is kept to the core coordination loop. Notifications, maps, SMS, and mobile apps are **out of scope** unless requested later. See [`prd.md`](prd.md) for the full requirements.
