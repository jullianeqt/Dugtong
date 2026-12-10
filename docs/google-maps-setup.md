# Google Maps Setup

DUG+ONG uses **Google Maps Platform** for maps and hospital search when an API key is configured (decision D-25 in [decisions.md](decisions.md)).

> **Hospital search only works with a configured key.** Without a key, `/Hospitals` says that search isn't set up, and the "Find the hospital on Google Maps" box on the request form is hidden. The app never shows made-up hospitals.

## 1. What works with and without a key

| Feature | No key (default) | Key configured |
|---|---|---|
| Request form map (drop/drag a pin, "Use my current location", city recentre) | Leaflet + OpenStreetMap | Google Maps (advanced markers) |
| Request details / donor request list maps | Leaflet + OpenStreetMap | Google Maps |
| Hospital finder (`/Hospitals`) | "Not set up yet" card, no map | Nearby search, name search, blood bank search |
| Hospital search on the request form | Hidden (type the name, drop a pin) | Picks a hospital and fills name, city, and pin |
| Distance sorting of matches (server) | Unchanged (Haversine, D-11) | Unchanged |

The server never calls Google. All Google requests come from the browser with a key that is restricted to the site's addresses.

## 2. Create the key

1. Open the [Google Cloud console](https://console.cloud.google.com/) and create a project (or pick one). Billing must be enabled. Google gives a monthly free usage allowance, but it still needs a billing account.
2. **APIs & Services → Library**, then enable both:
   - **Maps JavaScript API**
   - **Places API (New)** (not the legacy "Places API")
3. **APIs & Services → Credentials → Create credentials → API key**.
4. Restrict the key (**Edit API key**):
   - **Application restrictions → Websites**. Add each origin that serves the app, for example
     `https://localhost:7179/*` and `http://localhost:5081/*` for development, and `https://your-domain.example/*` for production.
   - **API restrictions → Restrict key**, and select only **Maps JavaScript API** and **Places API (New)**.
5. Use a **separate key per environment** (dev, production), so a leaked dev key can be deleted without breaking production.
6. **Quotas:** under **APIs & Services → Places API (New) → Quotas**, set a daily request cap (for example a few hundred per day for a class demo). Add a **budget alert** under Billing.

A browser key is visible in the page source. That is normal for the Maps JavaScript API. The website and API restrictions are what protect it, so never skip them.

## 3. Configure the app

Never put the key in `appsettings.json` or commit it. `appsettings.json` keeps `Maps:GoogleApiKey` empty on purpose.

**Development (User Secrets):**

```powershell
dotnet user-secrets set "Maps:GoogleApiKey" "<your-dev-browser-key>"
# optional, see below
dotnet user-secrets set "Maps:GoogleMapId" "<your-map-id>"
```

**Production (environment variables):**

```
Maps__GoogleApiKey=<your-production-browser-key>
Maps__GoogleMapId=<your-map-id>          (optional)
```

| Key | Default | Purpose |
|---|---|---|
| `Maps:GoogleApiKey` | empty | Turns Google Maps on. Empty = Leaflet fallback, no hospital search |
| `Maps:GoogleMapId` | empty → `DEMO_MAP_ID` | Map ID, required for advanced markers. `DEMO_MAP_ID` is fine for testing. For production create one under **Google Maps Platform → Map management** (JavaScript, Vector) |
| `Maps:TileUrl` | OpenStreetMap | Leaflet tiles, used only when there is no key |

Restart the app after changing secrets. The key is only written into the page's Maps loader script. It is never logged.

## 4. How it is built

- `Views/Shared/_GoogleMapsLoader.cshtml` renders `window.dugtongMaps` and Google's **dynamic library import** bootstrap (`v: "weekly"`, `language: "en"`, `region: "PH"`) once per page, then `wwwroot/js/map.js`.
- `wwwroot/js/map.js` (`DugMap`) wraps Google (`importLibrary("maps" | "marker" | "core")`, `AdvancedMarkerElement`) and Leaflet behind one small API, plus Haversine, Metro Manila bounds and nearest-city helpers.
- `/Hospitals` (`HospitalsController`, `wwwroot/js/hospitals.js`) uses **Places API (New)**:
  - `Place.searchNearby` with `includedPrimaryTypes: ["hospital"]`, a 2/5/10 km circle, `rankPreference: DISTANCE`, up to 20 results;
  - `Place.searchByText` for a name search (`includedType: "hospital"`) or "blood bank", restricted to the Metro Manila rectangle.
- The request form's hospital box (`_HospitalSearch.cshtml`, `wwwroot/js/hospital-search.js`) uses **Text Search** on demand (Search button or Enter), not the Place Autocomplete widget. This sends one request per search instead of one per keystroke, and keeps the form's own inputs.
- Results outside the Metro Manila box and permanently closed places are dropped. Distances are straight-line estimates computed in the browser.

### Billing notes

Places requests are billed by the most expensive field requested. The list asks only for `id`, `displayName`, `formattedAddress`, `location`, `googleMapsURI` and `businessStatus` (Pro). Phone, opening hours and website (Enterprise fields) are fetched with `place.fetchFields` only when a user opens **Details** on one result. Map loads are billed per page view that shows a map.

## 5. Troubleshooting

Open the browser console (F12). Google logs the exact error name.

| Error | Meaning | Fix |
|---|---|---|
| `RefererNotAllowedMapError` | The page's address isn't in the key's website restrictions | Add the exact origin with `/*` (scheme and port matter: `https://localhost:7179/*`) |
| `ApiNotActivatedMapError` | Maps JavaScript API isn't enabled for the key's project | Enable it under APIs & Services → Library |
| `InvalidKeyMapError` | Wrong or deleted key | Check the User Secret / environment variable value |
| `ApiTargetBlockedMapError` | The key's API restrictions exclude an API the page uses | Allow both Maps JavaScript API and Places API (New) |
| Places `PERMISSION_DENIED` / "Places API (New) has not been used" | Places API (New) isn't enabled (only the legacy one is) | Enable **Places API (New)** |
| `RESOURCE_EXHAUSTED` / `OVER_QUERY_LIMIT` | Quota or daily cap reached | Wait, or raise the cap |
| Grey map with "For development purposes only" | Billing isn't enabled | Enable billing on the project |
| Advanced markers missing, console mentions map ID | Invalid `Maps:GoogleMapId` | Clear it to use `DEMO_MAP_ID`, or fix the ID |
| `/Hospitals` still says "not set up" | The app can't see the key | Check `dotnet user-secrets list`, the environment name (User Secrets load in Development only) and restart |

The UI shows friendly messages for these cases (key rejected, quota, no connection) and never prints the key or raw error text.
