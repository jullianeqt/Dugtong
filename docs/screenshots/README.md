# Screenshots

The refreshed public-page captures are `01-home.png`, `02-register.png`, `15-login.png`, and `16-blood-banks.png`. Older account-workflow captures (03–11) remain for historical context; they may not reflect the current public-facing design. Demo accounts and blood requests are fictional. The public Blood Banks directory contains facility entries (12 source entries in a fresh Development demo), not fictional hospitals; some map pins represent hospital campuses rather than individual collection sites, so call ahead. The map tiles are OpenStreetMap.

| File | Page | Signed in as / notes |
|---|---|---|
| `01-home.png` | `/` | anonymous; current Bayanihan home |
| `02-register.png` | `/Identity/Account/Register` | anonymous; current create-account page |
| `15-login.png` | `/Identity/Account/Login` | anonymous; current login page |
| `16-blood-banks.png` | `/BloodBanks` | anonymous; current Metro Manila directory |
| `03-compatibility.png` | `/Home/Compatibility` | anonymous; older capture |
| `04-verification-pending.png` | `/Verification` | `donor.pending@dugtong.test`; older capture |
| `05-admin-dashboard.png` | `/Admin` | `admin@dugtong.test`; older capture |
| `06-admin-queue.png` | `/Admin/Verifications` | `admin@dugtong.test`; older capture |
| `07-admin-review.png` | `/Admin/Verifications/{id}` | `admin@dugtong.test`; older capture |
| `08-donor-dashboard.png` | `/Donor/Dashboard` | `donor.oneg@dugtong.test`; older capture |
| `09-nearest-requests.png` | `/Donor/Requests` | `donor.oneg@dugtong.test`; older capture |
| `10-requester-dashboard.png` | `/BloodRequest/Dashboard` | `donor.abpos@dugtong.test`; older capture |
| `11-request-details-owner.png` | `/BloodRequest/Details/{id}` | `donor.abpos@dugtong.test`; older capture; accepted donor contact and map shown to owner |

## How to retake

Run the app against a throwaway database with fake seed passwords (see [setup-guide.md](../setup-guide.md)), then capture pages with a browser at 1280 px wide. Keep public facility listings distinct from fictional demo accounts and requests. Do not commit anything from `App_Data/uploads/`.
