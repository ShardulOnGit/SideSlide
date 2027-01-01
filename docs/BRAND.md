# SideSlide brand guidelines

**Version 1.0 · Brand system for SideSlide**

![SideSlide brand board: the mark, color palette, typography and voice](../assets/brand/brand-board.png)

> **Slide the edge. Stay in flow.**

This document is the source of truth for how SideSlide looks, sounds, and shows up — in the app, on GitHub, in release notes, and in social posts.

---

## 1. Brand at a glance

| | |
|---|---|
| **Name** | SideSlide |
| **Tagline** | Slide the edge. Stay in flow. |
| **Descriptor** | Touchpad controls for Windows & macOS |
| **One-liner** | Touchpad edge sliders for brightness and volume, plus a 5-slot quick-action picker — native on Windows 10/11 and macOS 13+. |
| **What it is** | A tiny, local-only utility that turns the edges of a laptop touchpad into controls: left edge = brightness, right edge = volume, top strip = five configurable quick actions. |
| **Personality** | Calm · precise · human · quietly confident |
| **Audience** | Laptop power users, developers, designers, and creators who care about speed, focus, and tools that stay out of the way |
| **Proof points** | ~100 KB Windows `.exe`; native Swift/AppKit macOS app; universal DMG (Apple Silicon + Intel); no admin, no drivers, no accounts, no telemetry, no network calls; MIT licensed |

### Positioning

SideSlide is the **quiet utility**: it does one small job extremely well and then disappears. Brand communication should feel the same way — clean, direct, and useful, never loud or overpromising.

### Naming and capitalization

- Write **SideSlide** — one word, capital **S** in the middle. Never "Side Slide", "Sideslide", "side slide", or "SideSlide App".
- Platforms: **Windows 10/11**, **macOS 13+** (lowercase "macOS", capital "W" in Windows).
- Technology names: **Swift/AppKit**, **.NET Framework 4.x**, **Precision Touchpad**, **Shortcuts.app**.
- Repo: `ShardulOnGit/SideSlide`.

---

## 2. Logo and mark

### 2.1 The mark

The mark is a **touchpad seen from above**:

- A rounded-square tile in **Midnight** → **Deep Slate** gradient with a subtle top rim highlight and two soft ambient glows.
- Two vertical edge rails inside the tile:
  - **Left rail — Sunbeam amber** (`#FFBE3C`): screen **brightness**
  - **Right rail — Cyan** (`#4CC2FF`): **volume**
- **White knobs** on each rail: the point of control, where your finger meets the surface.
- **Five dots along the top**: the top-strip action picker's five slots. The **second dot is Cyan** to show the highlighted/selected slot.

The left/right amber/cyan assignment is fixed in the brand assets even though the app lets users swap sides in Settings. In the product, amber always means brightness and cyan always means volume.

### 2.2 Variants

| Variant | Files | Use |
|---|---|---|
| **Mark** | `assets/brand/logo-mark.svg`, `logo-mark-1024.png`, `logo-mark-512.png`, `logo-mark-256.png`, `logo-mark-128.png` | App icon source, favicons, avatars, watermarks, small spaces |
| **Wordmark (dark)** | `assets/brand/logo-wordmark-dark.svg` / `.png` | On Midnight / Deep Slate or photo-dark backgrounds |
| **Wordmark (light)** | `assets/brand/logo-wordmark-light.svg` / `.png` | On white / Cloud backgrounds |
| **Lockup (dark)** | `assets/brand/logo-lockup-dark.svg` / `.png` | Primary logo on dark surfaces: README hero, decks, title slides |
| **Lockup (light)** | `assets/brand/logo-lockup-light.svg` / `.png` | Primary logo on light surfaces: docs, invoices, light web pages |
| **macOS app icon** | `assets/brand/app-icon-macos-1024.png` → `SideSlideMac/Sources/SideSlideMac/Resources/AppIcon.iconset/` | macOS Finder, Dock, DMG, Settings; includes transparent margin and layered shadow |
| **Windows app icon** | `assets/SideSlide.ico` | `SideSlide.exe` icon and file explorer; 16–256 px frames |

**Wordmark construction:** "Side" is set in Ink (`#F5F8FC` on dark, `#0B1424` on light) and "Slide" in a left-to-right Cyan gradient (`#6CD4FF` → `#4CC2FF` on dark, `#0F6CBD` → `#2E9BFF` on light). Set in **Sora Bold (700)** with −2.5% tracking.

**Mark construction reference:** the 1024-unit artwork uses a 32-unit margin, a 960-unit rounded tile with 224-unit corner radius, 104-unit rails, five 38-unit dots, and white knobs with soft shadows. Match the SVG geometry when recreating the mark.

### 2.3 Clear space and minimum sizes

- **Clear space:** keep at least **25% of the mark's tile width** clear on all sides. For lockups, clear space is measured from the mark's tile width; no text or other logos inside it.
- **Minimum sizes (digital):**

| Asset | Minimum width |
|---|---|
| Mark | 16 px (16–24 px: use the tile mark only, no wordmark) |
| Horizontal lockup | 160 px |
| Wordmark only | 96 px |
| Windows `.ico` | 16 px (full multi-size file includes 16, 20, 24, 32, 40, 48, 64, 128, 256) |
| macOS app icon | Provided as a complete `.iconset`; do not crop or add your own mask |

- For print, keep the mark at least 8 mm wide and the lockup at least 32 mm wide.

### 2.4 Logo don'ts

- **Don't** swap the rail colors — amber stays left/brightness, cyan stays right/volume.
- **Don't** remove, recolor, or add dots to the five-dot action strip.
- **Don't** rotate, skew, stretch, outline, or add drop shadows/glows to the wordmark or lockup beyond the supplied assets.
- **Don't** place the light wordmark on white/Cloud, or the dark wordmark on busy/mid-tone imagery.
- **Don't** put the colored mark inside another shape, badge, or circle. The rounded tile is the container.
- **Don't** use the mark as a letter "S" or substitute it for text in a sentence.
- **Don't** use the SideSlide name, icon, or lockup to imply endorsement or official status for a modified fork — see [Section 7](#7-usage-and-governance).

---

## 3. Color

### 3.1 Brand palette

| Token | Hex | RGB | Role |
|---|---|---|---|
| **Midnight** | `#0B1424` | 11, 20, 36 | Primary dark surface; darkest tile gradient stop; Ink on light |
| **Deep Slate** | `#14243F` | 20, 36, 63 | Raised dark surface; tile gradient start; dark cards |
| **Sunbeam** | `#FFBE3C` | 255, 190, 60 | Brightness; left rail; warm accent on dark |
| **Sunbeam Light** | `#FFD666` | 255, 214, 102 | Amber gradient start (rail fill and glows) |
| **Sunbeam Deep** | `#F59E0B` | 245, 158, 11 | Amber gradient end (rail fill) |
| **Cyan** | `#4CC2FF` | 76, 194, 255 | Volume; right rail; primary brand accent on dark; highlighted slot dot |
| **Cyan Light** | `#6CD4FF` | 108, 212, 255 | Cyan gradient start; subhead accents on dark |
| **Azure** | `#2E9BFF` | 46, 155, 255 | Cyan gradient end; secondary accent |
| **Brand Blue** | `#0F6CBD` | 15, 108, 189 | Accent on light UI, links, buttons, focus states |
| **Mist** | `#A9B8CC` | 169, 184, 204 | Secondary text on dark surfaces |
| **Cloud** | `#F6F8FB` | 246, 248, 251 | Primary light surface / page background |

### 3.2 Product UI neutrals (Windows settings & light surfaces)

| Token | Hex | Role |
|---|---|---|
| Window Background | `#F6F8FA` | Settings window background |
| Card Background | `#FFFFFF` | Cards, inputs, dialogs |
| Card Border | `#E3E8EE` | Card borders and separators |
| Heading | `#1B2A38` | Titles and strong labels |
| Body | `#33414F` | Primary body text |
| Muted | `#6B7A89` | Secondary labels, hints, captions |
| Track Background | `#D8DFE7` | Slider tracks |
| Switch Off | `#C7D0DA` | Inactive toggles |

### 3.3 Contrast and accessibility

- On **Midnight**, `#F5F8FC` text is **17.3:1**, Mist is **9.1:1**, Cyan is **9.2:1**, and Sunbeam is **11.1:1** — all comfortably above WCAG AA for text and UI graphics.
- **Brand Blue on white** is **5.4:1**; on Cloud **5.1:1** — safe for button text and links at normal sizes.
- Avoid using **Brightness/Sunbeam** as text color on white (low contrast). Use Sunbeam only on Midnight/Deep Slate or as a non-text graphic.
- Never rely on color alone to communicate state in the product — sliders also show position, labels, and values.

### 3.4 Color balance

- Dark surfaces should lead with **Midnight / Deep Slate**; use cyan and amber as **small, deliberate accents** (rails, glows, progress, status).
- Do not let amber and cyan compete as large 50/50 background blocks. If both appear, keep the left-amber / right-cyan spatial logic from the mark.
- On light surfaces, prefer **Brand Blue** for interactive accents and reserve amber/cyan for illustrations, icons, and the mark.

---

## 4. Typography

### 4.1 Brand and display: Sora

**Sora** is the brand display face — geometric, calm, and technical without feeling cold.

- **Weights:** Bold (700) for the wordmark and headlines; SemiBold (600) for subheads, eyebrows, and callouts; Regular/Medium for short brand copy when needed.
- **Wordmark:** Sora Bold, tracking −2.5%.
- **Headline tracking:** −1% to −2.5% for large sizes; 0 for small text.
- **Source:** Sora is open source under the **SIL Open Font License 1.1**. The variable font and license are included in [`assets/brand/fonts/`](../assets/brand/fonts/) so the wordmark and banners can be regenerated. The product UI does not need to bundle Sora.

### 4.2 Product UI: native system fonts

The app should feel native on each platform, so product UI uses system fonts:

| Platform | UI | Monospace |
|---|---|---|
| Windows | Segoe UI Variable / Segoe UI | Cascadia Mono / Consolas |
| macOS | SF Pro (system) | SF Mono / Menlo |
| GitHub / docs | System UI stack (GitHub default) | Monospace for commands and paths |

### 4.3 Type scale

| Role | Display (brand/marketing) | Product UI (Windows) | Product UI (macOS) |
|---|---|---|---|
| Display | Sora Bold 56–64 px, −2.5% | — | — |
| H1 / page title | Sora Bold 40–48 px | Segoe UI Bold 13 pt | SF Pro Bold 22 pt |
| H2 / section | Sora SemiBold 28–32 px | Segoe UI Bold 9.5 pt | SF Pro Semibold 15–16 pt |
| H3 / card title | Sora SemiBold 20–24 px | Segoe UI Bold 9.5 pt | SF Pro Semibold 13 pt |
| Body | Sora Regular 16–18 px (short copy) | Segoe UI 9 pt | SF Pro Regular 12–13 pt |
| Caption / metadata | Sora Regular 12–14 px | Segoe UI 8.5 pt | SF Pro Regular 11 pt |
| Mono | Sora not used — use system mono | Consolas 9–10 pt | SF Mono 11–12 pt |

Use sentence case for headings and labels. Use ALL CAPS only for tiny eyebrows with generous letter-spacing (e.g., `TOUCHPAD CONTROLS FOR WINDOWS & MACOS`).

---

## 5. Voice and tone

### 5.1 Principles

1. **Calm, not hype.** State what it does and why it helps. Skip "revolutionary", "magic", "game-changing", and exclamation marks.
2. **Concrete, not vague.** Prefer numbers and specifics: "~100 KB", "5 slots", "no admin", "no telemetry".
3. **Human, not corporate.** Short sentences. Speak to one person ("your touchpad", "your finger").
4. **Honest about limits.** Say what is not supported (e.g., macOS gesture input comes from trackpad scroll events near edges) before users discover it.
5. **Focus on flow.** The benefit is staying in your work: no menus, no keys, no interruptions.

### 5.2 Voice attributes

| We are | We are not |
|---|---|
| Calm | Sleepy or vague |
| Precise | Jargon-heavy or robotic |
| Human | Cutesy or chummy |
| Quietly confident | Boastful |
| Useful | Spammy or salesy |

### 5.3 Copy bank

**Tagline**
> Slide the edge. Stay in flow.

**Short description (GitHub "About")**
> Touchpad edge sliders for brightness and volume, plus a 5-slot quick-action picker — Windows tray app and native macOS menu-bar app.

**One-liner**
> One finger on the touchpad edge. Brightness, volume, and a 5-slot action picker — no keys, no menus.

**LinkedIn / social launch**
> SideSlide v1.3.3 is out — touchpad edge sliders for brightness and volume plus a 5-slot quick-action picker. This release adds a native macOS menu-bar app with a universal DMG for Apple Silicon and Intel, alongside the ~100 KB Windows tray app. Free and open source under MIT: https://github.com/ShardulOnGit/SideSlide/releases/tag/v1.3.3

**Release note opener**
> A small release that makes SideSlide feel at home on more laptops.

**Call to action**
> Download the latest release · Read the docs · Try it for a day

### 5.4 Do / Don't

| Do | Don't |
|---|---|
| "~100 KB, no installer, no admin." | "The most powerful touchpad tool ever built!!!" |
| "Left edge = brightness, right edge = volume." | "Effortlessly unleash seamless touchpad magic." |
| "Works on Windows 10/11 with a Precision Touchpad and macOS 13+." | "Works on every laptop." |
| "Not Apple-notarized yet — right-click → Open on first launch." | Ignore limitations or hide caveats in fine print. |

### 5.5 Naming the features

Use the same names everywhere:

- **Edge sliders** — the left/right touchpad edge gestures
- **Top-strip action picker** (or **action picker**) — the 5-slot row
- **On-screen display (OSD)** — the brightness pill or circular HUD
- **Quick actions** — clipboard, window, media, system, and Shortcuts actions
- **Settings** — the configuration window

---

## 6. Application

### 6.1 GitHub and README

- Start the README with `assets/brand/banner-readme.png` (1600×440), then the H1 and the brand-voice summary.
- **Social preview:** use `assets/social-preview.png` (1280×640). GitHub has no API for this — upload it under **Settings → General → Social preview**.
- **Shields.io badges:** use brand palette colors where practical (Brand Blue `0F6CBD`, Midnight `0B1424`, Deep Slate `14243F`, Cyan `4CC2FF`, Sunbeam `FFBE3C`).
- Keep the app icon and screenshots consistent with the current release; README screenshots should show the real app, not mockups.

### 6.2 App icons

- **Windows:** `assets/SideSlide.ico` is the executable icon (multi-size). At runtime, the tray and settings header draw the mark with GDI+ in `TrayContext.CreateAppIcon` and `BrandTile.OnPaint` so the icon stays crisp at any DPI.
- **macOS:** `SideSlideMac/Sources/SideSlideMac/Resources/AppIcon.iconset/` is compiled into `AppIcon.icns` by `SideSlideMac/build.sh`.
- **Menu bar (macOS):** use the system SF Symbol `touchpad.fill` as a template image rather than the colored app icon, so it adapts to light/dark menu bars.
- **Action icons:** use SF Symbols on macOS and the app's existing system-style glyphs on Windows; do not mix the brand mark into action rows.

### 6.3 Imagery and layout

- **Surfaces:** Midnight/Deep Slate gradient (`#14243F` → `#0B1424`) with a cyan glow top-right, a faint amber glow lower-left, and a subtle dotted grid on the right for banners and previews.
- **Glass panels:** rounded cards (22–26 px radius) with `#FFFFFF` at 4–6% fill and a 1 px white border at ~12–15% opacity. Avoid heavy blur or glossy 3D.
- **Spacing:** generous margins (64–88 px on 1280–1600 px canvases), clear hierarchy, one idea per section.
- **Product screenshots:** show real UI (Settings, picker HUD, OSD) in a clean context. The picker HUD is a dark five-slot pill with a Cyan highlight on the selected action.

### 6.4 OSD and in-app accents

- **Volume:** Cyan (`#4CC2FF`) progress; **Brightness:** Sunbeam (`#FFBE3C`) progress; **Mute / inactive:** Mist / neutral track.
- **Picker:** dark pill (`#2D2D2D` range) with cyan highlight on the selected slot; white text.
- **Settings (Windows):** light Cloud/window background, white cards, Brand Blue active controls, amber/cyan only in the touchpad preview and brand tile.
- **Settings (macOS):** native vibrant materials, system accent for controls, system symbols for actions.

---

## 7. Usage and governance

- **Source of truth:** this document and the files in [`assets/brand/`](../assets/brand/). If a change is needed, update both the asset and this document in the same commit.
- **Asset generation:** the SVG mark is the vector master; 1024 px PNG masters are the bitmap reference for icons. Platform outputs:
  - `assets/SideSlide.ico` — frames at 16, 20, 24, 32, 40, 48, 64, 128, 256 px
  - `SideSlideMac/Sources/SideSlideMac/Resources/AppIcon.iconset/` — 10 files (16–1024 px) compiled with `iconutil`
- **Changing the mark:** update the SVG first, regenerate PNG masters, `.ico`, `.iconset`, README banner, social preview, and board, then update `TrayContext.CreateAppIcon` and `BrandTile.OnPaint` so runtime drawings match.
- **Open source:** SideSlide code is MIT licensed. Brand assets are part of the public repository so users and contributors can reference and share SideSlide accurately. If you fork or redistribute a modified version, use a distinct name and icon so users do not confuse it with the official project.
- **Fonts:** Sora is used under the SIL Open Font License 1.1; see `assets/brand/fonts/OFL.txt`.

---

## 8. Asset index

| Path | Size / format | Purpose |
|---|---|---|
| `assets/brand/logo-mark.svg` | SVG, 1024 viewBox | Vector master of the mark |
| `assets/brand/logo-mark-1024.png` | 1024×1024 PNG | High-resolution mark |
| `assets/brand/logo-mark-512.png` | 512×512 PNG | Mark for docs and previews |
| `assets/brand/logo-mark-256.png` | 256×256 PNG | Mark for avatars and small cards |
| `assets/brand/logo-mark-128.png` | 128×128 PNG | Mark for compact UI |
| `assets/brand/logo-wordmark-dark.svg` / `.png` | SVG / PNG (1024×240) | Wordmark on dark |
| `assets/brand/logo-wordmark-light.svg` / `.png` | SVG / PNG (1024×240) | Wordmark on light |
| `assets/brand/logo-lockup-dark.svg` / `.png` | SVG / PNG | Horizontal logo on dark |
| `assets/brand/logo-lockup-light.svg` / `.png` | SVG / PNG | Horizontal logo on light |
| `assets/brand/app-icon-macos-1024.png` | 1024×1024 PNG | macOS icon master with margin + shadow |
| `assets/brand/banner-readme.png` | 1600×440 PNG | README / docs hero banner |
| `assets/brand/brand-board.png` | 1600×1520 PNG | One-page visual brand reference |
| `assets/brand/fonts/Sora-Variable.ttf` | Variable TTF | Brand display font (OFL) |
| `assets/brand/fonts/OFL.txt` | License text | Sora license |
| `assets/social-preview.png` | 1280×640 PNG | GitHub social preview (upload manually) |
| `assets/SideSlide.ico` | ICO, 9 sizes | Windows executable icon |
| `SideSlideMac/Sources/SideSlideMac/Resources/AppIcon.iconset/` | 10 PNGs + `Contents.json` | macOS app icon source |
| `docs/BRAND.md` | Markdown | This guide |

---

*SideSlide brand system v1.0. Built for calm, precise, human tools.*
