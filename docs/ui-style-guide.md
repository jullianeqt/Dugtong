# DUG+ONG UI Style Guide

The look and feel comes from the Figma Make prototype ("Blood Donation Coordination.make"), ported to
Razor + Bootstrap 5. The prototype is the reference for page structure and tone, but the app's rules
(AGENTS.md) win: **Metro Manila only**, an **ID plus a blood-type proof** at sign-up, no hardcoded data.

All styles live in [`wwwroot/css/site.css`](../wwwroot/css/site.css). Don't add inline colours. Use the tokens and classes below.

## Tokens

| Token | Value | Use |
|---|---|---|
| `--paper` / `--paper-2` | `#fff8f0` / `#f7ebdc` | Page background / soft panels |
| `--ink` | `#1b2a41` | Text, borders, offset shadows |
| `--crimson` | `#d7263d` | Primary action, blood type, Donor mode |
| `--teal` | `#1fa39a` | Requester mode, info |
| `--mango` | `#ffb627` | Focus ring, highlights, tips |
| `--ok` | `#2e9e6b` | Success, verified, completed |
| `--maroon` | `#7a0a1c` | Destructive actions |

Fonts: **Nunito** (body, 400–900) and **Caveat** (`.font-hand`, `.eyebrow`, `.hand`) for short handwritten accents only.

## Layout

- `_Layout.cshtml` renders: emergency utility bar, mode stripe, sticky header (`_SiteNav`), page, footer (`_SiteFooter`), and a mobile bottom nav (`_BottomNav`) for signed-in users.
- Set `ViewData["FullWidth"] = true` for edge-to-edge pages (landing). Wrap content in `<div class="container">` yourself.
- TempData alerts and the verification banner are rendered by the layout. Views must not render them.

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

## States

Every list needs an **empty state**. Every form shows **server validation** (`asp-validation-for`, `asp-validation-summary`)
and keeps the user's input. Success and error messages go through `TempData["Success" | "Error" | "Warning" | "Info"]`.
Buttons that submit long operations can add `data-loading-text="Working…"` (handled by `site.js`).

## Copy

- Plain, warm, short. A Filipino accent line is fine (`.eyebrow`), but every instruction is in English.
- Say "Metro Manila", never "nationwide".
- Keep the footer disclaimer: *"For coordination only. Always confirm with the hospital or blood bank."*
- Never show seed/demo data as if it were real, and never hardcode lists that come from the database.
