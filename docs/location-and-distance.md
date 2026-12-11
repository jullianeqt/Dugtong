# Location, Distance & Metro Manila Limits

Reference for **Milestone 05** (donor location) and **Milestone 07** (distance sorting). Decisions: [`decisions.md`](decisions.md) D-7 to D-12.

> Distances are straight-line estimates for prioritizing matches. They are not travel times or directions.

---

## 1. Where locations come from

| Who | Location | How it's captured | Fallback |
|---|---|---|---|
| **Donor** | Their current/home location | "📍 Share my location" button → browser **Geolocation API** (user must allow). P1: drag a pin on a map. | Centroid of their registered **city** |
| **Requester** | The **hospital** in the request | Pin on the map on the Create Request form (Google Maps with a key, Leaflet without), a Google hospital search (key only), or "Use my current location" if they're at the hospital | Centroid of the request's **city** (required field) |

Rules:
- Location is captured **only when the user presses the button**. No background tracking, no `watchPosition`.
- The server **re-validates** coordinates. They must be inside the Metro Manila bounds (§3), or they are rejected.
- Coordinates are stored rounded to **5 decimals** (~1 m), which is plenty.
- A donor can **clear** their shared location. The app then falls back to the city centroid.

### Browser code (`wwwroot/js/location.js`)

```js
document.getElementById('shareLocationBtn')?.addEventListener('click', () => {
  if (!navigator.geolocation) { alert('Location is not supported by this browser.'); return; }
  navigator.geolocation.getCurrentPosition(
    pos => {
      document.getElementById('Latitude').value  = pos.coords.latitude.toFixed(5);
      document.getElementById('Longitude').value = pos.coords.longitude.toFixed(5);
      document.getElementById('shareLocationForm').submit();   // POST + antiforgery token
    },
    err => alert('Could not get your location: ' + err.message),
    { enableHighAccuracy: true, timeout: 10000, maximumAge: 60000 }
  );
});
```

> Geolocation only works over **HTTPS** or on `localhost`. The project already uses `UseHttpsRedirection`, so this is fine.

### Map (P1, `wwwroot/js/map.js`)

- Provider (D-25): **Google Maps** (advanced markers) when `Maps:GoogleApiKey` is set, otherwise **Leaflet** (CDN) with **OpenStreetMap** tiles. `DugMap` in `map.js` hides the difference. See [google-maps-setup.md](google-maps-setup.md).
- Create Request form: click the map to place a pin (drag to adjust). This fills the hidden `Latitude`/`Longitude` fields. With a Google key, a "Find the hospital on Google Maps" search above the map fills the hospital name, pin, and city (nearest centroid inside Metro Manila).
- Request details (after accept): show the hospital pin and the accepted donor's pin.
- Respect the OSM tile usage policy when on Leaflet: show the attribution and keep traffic light (fine for a class project).

### Hospital finder (`/Hospitals`, Leaflet only)

- Public page (D-26). Always Leaflet + OpenStreetMap, even with a Google key. The map can't pan outside the Metro Manila box, and zooming out stops where the whole box fits, so tiles load only for Metro Manila and a margin around it.
- Places come from `wwwroot/data/hospitals-metro-manila.json`, a bundled OpenStreetMap extract of hospitals and blood banks inside the Metro Manila box (about 300 places, 26 KB). Refresh it with `tools/Update-HospitalData.ps1`. Search and filters run in the browser. Nothing is stored on the server.
- With an empty search, the list shows the places in the current map view, nearest to the map centre first (up to 50). "Search this area" refreshes it after the user moves the map. A name or city search covers all of Metro Manila.
- "Near me" uses Geolocation on button press only (inside Metro Manila). Distances are then straight-line (Haversine) estimates from the user, computed in the browser. Directions open Google Maps in a new tab.
- "Request blood" (signed-in members) prefills the request form with the place's name, pin and nearest city.

---

## 2. Distance

```csharp
public interface IDistanceService
{
    double Kilometers(GeoPoint a, GeoPoint b);              // Haversine
    GeoPoint ResolveUserLocation(ApplicationUser user);      // shared or city centroid
    bool IsInsideMetroManila(double lat, double lng);
}

public readonly record struct GeoPoint(double Latitude, double Longitude, bool IsApproximate);
```

```csharp
public double Kilometers(GeoPoint a, GeoPoint b)
{
    const double R = 6371.0; // km
    double dLat = ToRad(b.Latitude - a.Latitude);
    double dLng = ToRad(b.Longitude - a.Longitude);
    double h = Math.Sin(dLat / 2) * Math.Sin(dLat / 2) +
               Math.Cos(ToRad(a.Latitude)) * Math.Cos(ToRad(b.Latitude)) *
               Math.Sin(dLng / 2) * Math.Sin(dLng / 2);
    return 2 * R * Math.Asin(Math.Sqrt(h));
}
static double ToRad(double deg) => deg * Math.PI / 180.0;
```

**Where to compute it:** filter candidates in SQL (compatibility, availability, cooldown, status, verification), then compute distance and sort **in memory**. Metro Manila's user count for this project is small, so this is fast and avoids SQL Server geography types.

### Display

| Case | Text |
|---|---|
| Both shared | "2.4 km away" |
| Either side approximate | "≈ 3 km away (approx.)" |
| Requester viewing a donor **before accept** | Rounded to the nearest **0.5 km** + city: "≈ 2.5 km · Pasig" |
| Under 0.5 km | "< 0.5 km away" |

---

## 3. Metro Manila: cities and bounds

### `MetroManilaCity` enum (17 LGUs)

`Caloocan, LasPinas, Makati, Malabon, Mandaluyong, Manila, Marikina, Muntinlupa, Navotas, Paranaque, Pasay, Pasig, Pateros, QuezonCity, SanJuan, Taguig, Valenzuela`

Display names: "Las Piñas", "Parañaque", "Quezon City", "San Juan". Pateros is a municipality. The rest are cities.

### Approximate centroids (`Data/MetroManilaCities.cs`)

> ⚠️ These are **approximate** city-center coordinates for fallback sorting only. Check them on a map (e.g. openstreetmap.org) before relying on them.

| City | Lat | Lng |
|---|---|---|
| Caloocan (South) | 14.6507 | 120.9668 |
| Las Piñas | 14.4445 | 120.9939 |
| Makati | 14.5547 | 121.0244 |
| Malabon | 14.6681 | 120.9658 |
| Mandaluyong | 14.5794 | 121.0359 |
| Manila | 14.5995 | 120.9842 |
| Marikina | 14.6507 | 121.1029 |
| Muntinlupa | 14.4081 | 121.0415 |
| Navotas | 14.6667 | 120.9417 |
| Parañaque | 14.4793 | 121.0198 |
| Pasay | 14.5378 | 121.0014 |
| Pasig | 14.5764 | 121.0851 |
| Pateros | 14.5456 | 121.0687 |
| Quezon City | 14.6760 | 121.0437 |
| San Juan | 14.6019 | 121.0355 |
| Taguig | 14.5176 | 121.0509 |
| Valenzuela | 14.7011 | 120.9830 |

Caloocan is split into two parts (South and North). For North Caloocan users, the shared GPS location matters more than the centroid.

### Bounding box check

Approximate Metro Manila bounds: **lat 14.34 – 14.79, lng 120.90 – 121.14**. A coordinate outside this box is rejected with *"DUG+ONG currently covers Metro Manila only."*

The box is a rough rectangle, so it also includes slivers of Cavite, Rizal, and Bulacan near the borders. That's acceptable for MVP. The registered **city** dropdown is the real Metro Manila restriction.

---

## 4. Privacy rules for location

| Data | Who sees it | When |
|---|---|---|
| Hospital pin (request) | Compatible verified donors, owner, Admin | While the request is open |
| Donor shared pin | **Only the requester of a request the donor Accepted**, and Admin | After accept, until completed/cancelled |
| Donor distance + city | Requesters viewing compatible donors | Before accept (rounded to 0.5 km) |
| Donor's own pin | The donor | Always. They can clear it. |

The donor-pin projection is built in the same ownership-checked query that returns the contact number (see [`security-and-privacy.md`](security-and-privacy.md) §3). The pre-accept donor list **never selects** `Latitude`/`Longitude`. Distance is computed on the server and only the rounded number is sent.

---

## 5. Tests

| Test | Expected |
|---|---|
| Haversine Manila centroid ↔ Makati centroid | ≈ 6.6 km (allow ±0.1) |
| Same point | 0 |
| `IsInsideMetroManila(14.5995, 120.9842)` | true |
| `IsInsideMetroManila(14.2, 121.0)` (Laguna side) | false |
| Donor with no shared location | Uses city centroid, `IsApproximate = true` |
| Sorting: 1 km O+ vs 5 km A+ exact for an A+ request | 1 km O+ first (distance first) |
| Pre-accept donor list | Has no coordinates. Distance is rounded to 0.5 km. |
| POST location outside bounds | Rejected, nothing saved |
