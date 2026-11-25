# Screenshots

Captured from a throwaway LocalDB with the Development seed data only: fake `@dugtong.test` accounts, "SAMPLE ID - NOT REAL" documents, fictional hospitals. Nothing real is shown. The map tiles are OpenStreetMap.

| File | Page | Signed in as |
|---|---|---|
| `01-home.png` | `/` | anonymous |
| `02-register.png` | `/Identity/Account/Register` | anonymous |
| `03-compatibility.png` | `/Home/Compatibility` | anonymous |
| `04-verification-pending.png` | `/Verification` | `donor.pending@dugtong.test` |
| `05-admin-dashboard.png` | `/Admin` | `admin@dugtong.test` |
| `06-admin-queue.png` | `/Admin/Verifications` | `admin@dugtong.test` |
| `07-admin-review.png` | `/Admin/Verifications/{id}` | `admin@dugtong.test` |
| `08-donor-dashboard.png` | `/Donor/Dashboard` | `donor.oneg@dugtong.test` |
| `09-nearest-requests.png` | `/Donor/Requests` | `donor.oneg@dugtong.test` |
| `10-requester-dashboard.png` | `/BloodRequest/Dashboard` | `donor.abpos@dugtong.test` |
| `11-request-details-owner.png` | `/BloodRequest/Details/{id}` (accepted donor, contact and map visible to the owner) | `donor.abpos@dugtong.test` |

## Not captured (TODO)

- Request details **before** a donor accepts (the donor view, with no contact or donor location) next to the "after accept" owner view above.
- Create-request form with the map pin picker.
- Mobile (375 px) layouts.

## How to retake

Run the app against a throwaway database with fake seed passwords (see [setup-guide.md](../setup-guide.md)), then capture each page with a browser at 1280 px wide. Do not commit anything from `App_Data/uploads/`.
