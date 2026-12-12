# DUG+ONG UI Style Guide

The look and feel comes from the Figma Make prototype ("Blood Donation Coordination.make"), ported to
Razor + Bootstrap 5. The prototype is the reference for page structure and tone, but the app's rules
(AGENTS.md) win: **Metro Manila only**, an **ID plus a blood-type proof** at sign-up, no hardcoded data.

Shared styles live in [`wwwroot/css/site.css`](../wwwroot/css/site.css), with the active palette in
[`wwwroot/css/palettes/palette-a.css`](../wwwroot/css/palettes/palette-a.css) and page-specific stylesheets loaded by each view. Don't add inline colours. Use the tokens and classes below.

## Tokens

Palette A (**Clinical Trust**) is active: `<html data-palette="a">` selects its overrides for every colour
token. The `:root` and `[data-theme="dark"]` blocks in `site.css` are the base or fallback layer.

| Token | Light value | Dark value | Use |
|---|---|---|---|
| `--paper` / `--paper-2` | `#f5f8fc` / `#eaf0f6` | `#0e1620` / `#162330` | Page background / soft panels |
| `--ink` | `#182b3c` | `#edf4fc` | Text, borders, offset shadows |
| `--crimson` | `#c61f35` | `#cf4554` | Primary action, blood type, Donor mode |
| `--teal` | `#146b78` | `#29818b` | Requester mode, info |
| `--mango` | `#eeb948` | `#eeb948` | Highlights, tips |
| `--ok` | `#247249` | `#2b8473` | Success, verified, completed |
| `--maroon` | `#780f26` | `#cf4554` | Destructive actions |
| `--focus-ring` | `0 0 0 3px #146b78` | `0 0 0 3px #eeb948` | Keyboard focus |

Other tokens: `--card`, `--paper-3`, the `-soft` tints, and text tints `--crimson-ink`, `--mango-ink`, `--grey-ink`.
`--navy` / `--on-navy` are for chrome that stays navy in both themes (emergency drop panel, footer, hero).

### Light and dark mode

- The theme is the `data-theme` (and Bootstrap `data-bs-theme`) attribute on `<html>`: `light` or `dark`.
- An inline script at the top of `_Layout` sets it before the stylesheets load (no flash): the saved choice
  (`localStorage["dug-theme"]`) wins, otherwise the site uses light mode (the default).
- Emergency hotlines and the **Dark / Light** toggle live in the bottom-right floating blood-drop widget (`_EmergencyDrop`; `[data-theme-toggle]`, handled by `site.js`).
  It fires a `dug:theme` event on `document` if a script needs to react.
- Dark palette values live in `:root[data-palette="a"][data-theme="dark"]` in `palette-a.css`, alongside
  the light `:root[data-palette="a"]` values. **Use tokens, never `#fff` or a fixed navy**, so new styles work in both themes. Only colours that sit on a photo or a fixed navy/crimson band may be literal.
- OpenStreetMap tiles are dimmed in dark mode; Google Maps keeps its default style.

Fonts: **Nunito** (body, 400–900) and **Caveat** (`.font-hand`, `.eyebrow`, `.hand`) for short handwritten accents only.

## Layout

- `_Layout.cshtml` renders: mode stripe, flush full-width header (`_SiteNav`) that morphs into a floating pill on scroll, page, footer (`_SiteFooter`), mobile bottom nav (`_BottomNav`) for signed-in users, and the bottom-right emergency blood-drop widget (`_EmergencyDrop`).
- Set `ViewData["FullWidth"] = true` for edge-to-edge pages (landing). Wrap content in `<div class="container">` yourself.
- TempData alerts and the verification banner are rendered by the layout. Views must not render them.
- The landing page uses `_StatsBand`, `_HowItWorks`, `_LocalPrivacy`, `_Bayanihan` and `_ConnectWithUs`, styled by
  `landing-stats.css`, `landing-steps.css`, `landing-privacy.css`, `landing-bayanihan.css` and `landing-connect.css`
  respectively; `public.css` styles the hero and other public sections.
- Landing colours use **flat fills only**, never smooth colour gradients. Hard-stop stripe patterns and
  an alpha `mask-image` fade on decorative lines are allowed.
- Directory pages (Blood banks, Blood drives, Stories) load `directory.css`. Their maps use `DugMap` with the pin kinds
  `bloodbank` and `drive` (`.dug-pin.is-bloodbank`, `.dug-pin.is-drive` in `site.css`).
- The footer has a round mail icon link: `mailto:` when `Support:Email` is set, otherwise `/Home/Help#contact`.

## Page header

```html
<header class="page-head">
  <div>
    <p class="eyebrow">Optional handwritten line</p>
    <h1>Page title</h1>
    <p class="lead">One-sentence description of the screen.</p>
  </div>
  <div class="d-flex gap-2"><!-- primary actions --></div>
</header>
```

Section headings: `<div class="section-title"><h2>Title</h2><a class="btn btn-link">See all</a></div>`.

## Components

| Need | Markup |
|---|---|
| Card | `.card` (inked border + offset shadow). `.card-flat` for nested/quiet cards. `.card-tone-crimson/teal/mango/ok` adds a colour strip |
| Buttons | `.btn-primary` (crimson), `.btn-outline-secondary` (white outlined), `.btn-teal`, `.btn-success`, `.btn-outline-danger` / `.btn-danger` (destructive), `.btn-link` (tertiary). Add icons with `@Html.Icon("name")` |
| Blood type | `<partial name="_BloodTypeBadge" model="..." />`, wrap in `.badge-lg-wrap` for large |
| Status | `_StatusBadge`, `_UrgencyBadge`, `_DistanceBadge` partials, or `.chip .chip-ok/amber/crimson/teal/mango/ink` |
| Tip | `<div class="tip">@Html.Icon("info", "tip-icon")<div><p class="tip-title">Tip</p><p>…</p></div></div>` |
| Empty state | `<div class="empty-state">@Html.Icon("droplet", "empty-icon")<h2>Title</h2><p>Text</p><a class="btn btn-primary">Action</a></div>` |
| Private info | `<div class="lock-note">@Html.Icon("lock")<span>Contact stays private until…</span></div>` |
| Progress steps | `<ol class="tracker"><li class="is-done">Open</li><li class="is-current">Matched</li><li>Fulfilled</li></ol>` |
| Stat tile | `<a class="card stat-card"><div class="card-body"><div class="stat-value">12</div><div class="stat-label">Label</div></div></a>` |
| Icon bubble | `<span class="icon-circle is-teal">@Html.Icon("map-pin")</span>` |
| Key/value | `<dl class="kv"><dt>Label</dt><dd>Value</dd></dl>` |
| Tabs | `.nav-tabs` or `.nav-pills.dug-tabs` (pill-shaped) |
| Map | `<div class="map-frame">` + `<p class="map-status" role="status">` |

Icons: `@Html.Icon("name", "optional-class", "optional accessible label")`. Names are in
[`Helpers/IconHelper.cs`](../Helpers/IconHelper.cs). Add a Lucide icon there if you need a new one.

## Illustrations, mascot and photos

Hand-drawn art, the mascot and photos carry over from the Figma Make prototype; the landing hero uses a Three.js scene.

| What | How |
|---|---|
| Interactive landing scene | Flat navy `.landing-hero` with a Three.js ambulance scene. `wwwroot/js/ambulance-hero.js` lazy-loads `wwwroot/js/ambulance/viewer.js`, `model.js` and `scenery.js` from the same directory. The scene is hidden when JavaScript or WebGL is unavailable. |
| Hand-drawn art | `<partial name="Art/_HospitalGate" />`, `_Bench`, `_HandsBag`, `_Jeepney`, `_BloodDriveCanopy`, `_BarangayHall` (inline SVG, filters from `Art/_ArtDefs` in the layout). On the landing page, `.lc-hall` frames the barangay hall (cream paper in dark mode so the ink outlines stay readable); the landing steps use their own inline SVGs in `.hiw-art`. |
| Drop-y mascot | `<partial name="_DropY" model='"happy"' />` (moods: `happy`, `calm`, `sad`, `wow`, `sleepy`). Decorative only. |
| Photos | `<partial name="_Photo" model='new PhotoFigure(Photos.Nurse, "alt text", "optional caption")' />`. Every photo must be in [`Helpers/Photos.cs`](../Helpers/Photos.cs) with its author, licence and source, so it shows on **Photo credits** (`/Home/Credits`). Only add photos with a free licence (CC0, public domain, CC BY / BY-SA with credit). |

Motion is gentle and decorative (wobble, draw, bob, pop). The global reduced-motion rule in `site.css` stops it.

## States

Every list needs an **empty state**. Every form shows **server validation** (`asp-validation-for`, `asp-validation-summary`)
and keeps the user's input. Success and error messages go through `TempData["Success" | "Error" | "Warning" | "Info"]`.
Buttons that submit long operations can add `data-loading-text="Working…"` (handled by `site.js`).

## Copy

- Plain, warm, short. A Filipino accent line is fine (`.eyebrow`), but every instruction is in English.
- Say "Metro Manila" for accounts and requests, never "nationwide". The blood bank and blood drive directories cover the Philippines.
- Keep the footer disclaimer: *"For coordination only. Always confirm with the hospital or blood bank."*
- Never show seed/demo data as if it were real, and never hardcode lists that come from the database.
