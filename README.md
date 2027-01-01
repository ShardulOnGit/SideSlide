![SideSlide — Slide the edge. Stay in flow.](assets/brand/banner-readme.png)

# SideSlide

**Slide the edge. Stay in flow.** Touchpad edge sliders for brightness and volume, plus a 5-slot quick-action picker — one tiny, portable app for Windows 10/11 and macOS 13+.

[![Version](https://img.shields.io/badge/version-1.3.3-0F6CBD)](https://github.com/ShardulOnGit/SideSlide/releases/tag/v1.3.3)
[![Platform](https://img.shields.io/badge/platform-Windows%2010%2F11%20%7C%20macOS%2013%2B-0B1424)](#requirements)
[![Windows](https://img.shields.io/badge/Windows-.NET%20Framework%204.x-14243F)](#windows)
[![macOS](https://img.shields.io/badge/macOS-Swift%2FAppKit-4CC2FF)](#macos)
[![Size](https://img.shields.io/badge/size-~100%20KB-FFBE3C)](#why-it-is-lightweight-and-reliable)
[![Brand](https://img.shields.io/badge/brand-guide-4CC2FF)](docs/BRAND.md)
[![License](https://img.shields.io/badge/license-MIT-2E9BFF)](LICENSE)

SideSlide is a free, open-source app that turns your **Precision Touchpad** into dedicated brightness and volume controls and a quick-action launcher:

- **Left touchpad edge**: slide one finger up/down → **screen brightness**
- **Right touchpad edge**: slide one finger up/down → **volume**
- **Top strip**: swipe one finger left/right → **five-action picker**; lift your finger to run the highlighted action

No admin rights, no drivers, no background services, no installer, no network access. Just one ~100 KB `SideSlide.exe` (Windows) or native macOS app.

---

## 📥 Installation

### Windows

**Option 1: Direct download (simplest)**
1. Download [`SideSlide.exe`](https://github.com/ShardulOnGit/SideSlide/releases/latest) from the latest release
2. Double-click — runs immediately in system tray

**Option 2: Scoop (install directly from this repo's manifest)**
```powershell
scoop install https://raw.githubusercontent.com/ShardulOnGit/SideSlide/main/scoop/sideslide.json
```

**Option 3: Auto-install script**
```powershell
# Interactive install with prompts
irm https://raw.githubusercontent.com/ShardulOnGit/SideSlide/main/install-windows.ps1 | iex

# Silent install with auto-start and Start Menu shortcut
iex "& { $(irm https://raw.githubusercontent.com/ShardulOnGit/SideSlide/main/install-windows.ps1) } -AutoStart -CreateShortcut -NoPrompt"
```

**Option 4: Portable (manual)**
1. Create a folder (e.g., `C:\Tools\SideSlide`)
2. Download `SideSlide.exe` there and double-click it
3. Settings are stored in `%LOCALAPPDATA%\SideSlide\settings.ini`

> ℹ️ Winget and Chocolatey manifests are included in [`winget/`](winget/) and [`chocolatey/`](chocolatey/), but they are **not yet published** to those repositories — `winget install` / `choco install` will not work until they are accepted. Use one of the options above for now.

---

### macOS

**Option 1: Build from source**
```bash
git clone https://github.com/ShardulOnGit/SideSlide.git
cd SideSlide/SideSlideMac

# Build and run
swift build -c release
swift run SideSlideMac

# Or create .app bundle (add --dmg for a drag-to-Applications disk image)
./build.sh --bundle --dmg
open SideSlide.app
```

**Option 2: Download the universal `.dmg`**
1. Download [`SideSlide-1.3.3.dmg`](https://github.com/ShardulOnGit/SideSlide/releases/download/v1.3.3/SideSlide-1.3.3.dmg) (or grab the latest release from [Releases](https://github.com/ShardulOnGit/SideSlide/releases/latest))
2. Open the disk image and drag **SideSlide.app** into **Applications**
3. Launch SideSlide from Applications and grant Accessibility permission when prompted

The release DMG is built on every `v*` tag by the release workflow and is a universal binary for both Apple Silicon (arm64) and Intel (x86_64) Macs.

> ⚠️ **First run on macOS**: Grant Accessibility permission when prompted:
> System Settings → Privacy & Security → Accessibility → enable SideSlide
>
> Release builds are not Apple-notarized, so if macOS blocks the first launch, use **right-click → Open** or **System Settings → Privacy & Security → Open Anyway**.

---

### First run (both platforms)

| Platform | Action |
|----------|--------|
| **Windows** | App starts in system tray. Right-click tray icon → **Settings...** |
| **macOS** | App appears in menu bar (touchpad icon). Click → **Settings…** |

**Default gestures:**
- **Left edge** (vertical): Brightness
- **Right edge** (vertical): Volume
- **Top strip** (horizontal): Action picker (5 slots)

**Global hotkey to open Settings:**
- Windows: `Ctrl+Alt+S`
- macOS: `⌘⌥S`

![SideSlide five-slot touchpad action picker HUD showing Mute mic, Screenshot, Copy, Paste, Select all](assets/picker-hud.png)

*The top-strip action picker (actual HUD render at 150% DPI): Mute mic · Screenshot · Copy · Paste · Select all.*

## Key facts

| | |
|---|---|
| **What it is** | Touchpad brightness and volume sliders plus a 5-slot quick-action picker — Windows tray app and native macOS menu-bar app |
| **Works on** | Windows 10/11 laptops with a Precision Touchpad · macOS 13+ (Apple Silicon and Intel via the universal DMG) |
| **Gestures** | One finger only: left edge = brightness, right edge = volume, top strip = action picker (two or more fingers are ignored) |
| **Download** | Windows: [`SideSlide.exe`](https://github.com/ShardulOnGit/SideSlide/releases/latest) — portable, no installer · macOS: [`SideSlide-1.3.3.dmg`](https://github.com/ShardulOnGit/SideSlide/releases/download/v1.3.3/SideSlide-1.3.3.dmg) |
| **Requirements** | Windows: built-in .NET Framework 4.x · macOS: Accessibility permission (source builds need Xcode 15+ / Swift 5.9+) |
| **Footprint** | Windows: one ~100 KB `.exe`; macOS: native Swift/AppKit app — no admin, no drivers, no idle polling, fully offline |
| **Configurable** | Sensitivity, edge width, start distance, gesture zone size, OSD position/duration, five picker actions, auto-start |
| **License** | MIT |

## Quick start

1. Download [`SideSlide.exe`](https://github.com/ShardulOnGit/SideSlide/releases/latest) (Windows) or [`SideSlide-1.3.3.dmg`](https://github.com/ShardulOnGit/SideSlide/releases/download/v1.3.3/SideSlide-1.3.3.dmg) (macOS) from the latest release.
2. Windows: double-click the exe — it starts in the system tray; no installer or admin prompt appears. macOS: open the DMG, drag **SideSlide.app** to Applications, launch it, and grant Accessibility permission when prompted.
3. Slide one finger:
   - up/down on the **left edge** of the touchpad → brightness
   - up/down on the **right edge** → volume
   - left/right across the **top strip** → action picker; lift to run the highlighted action
4. Windows: right-click the tray icon for **Settings...**, **Reload settings file**, or **Exit**. macOS: click the menu-bar icon for **Settings…**, **Enabled**, or **Quit**.
5. Press **Ctrl+Alt+S** (Windows) / **⌘⌥S** (macOS) from anywhere to open Settings instantly.

On first run SideSlide enables per-user auto-start and shows a one-time tray tip. See [Run and auto-start](#run-and-auto-start) for details.

## Contents

- [Quick start](#quick-start)
- [How to use](#how-to-use)
- [Top-strip action picker](#top-strip-action-picker)
- [Run and auto-start](#run-and-auto-start)
- [Configuration](#configuration)
- [Why it is lightweight and reliable](#why-it-is-lightweight-and-reliable)
- [Requirements](#requirements)
- [Build and test](#build-and-test)
- [Project layout](#project-layout)
- [Brand and assets](#brand-and-assets)
- [Notes and limits](#notes-and-limits)
- [FAQ](#faq)
- [License](#license)

---

## How to use

| Gesture | Action |
|---|---|
| One finger slides vertically in the **left outer ~12%** of the touchpad | Brightness up (slide up) / down (slide down) |
| One finger slides vertically in the **right outer ~12%** of the touchpad | Volume up (slide up) / down (slide down) |
| One finger lands in the **top ~18%** and swipes left/right | Opens the action picker HUD; slide to highlight a slot, lift to run it |
| Two or more fingers anywhere | Ignored — normal Windows gestures keep working |

- A slider starts only after a short vertical move (3% of pad height) that is mostly vertical, so taps, horizontal moves and accidental edge touches do nothing.
- Moving the finger more than 5% of pad width inward cancels the slider.
- **Adaptive fine control**: slow finger movement gives finer steps (40% of normal change), while quick slides keep full sensitivity. A full pad-height slow slide changes the value by ~40% instead of 100%, making it easy to land on an exact level. Can be turned off in Settings.
- **Mute at zero**: sliding volume down to 0% mutes the device (the native Windows OSD shows the muted speaker), and sliding back up from 0% unmutes it. A mute you set separately with the keyboard or Windows UI while the level is above 0% is left alone.
- While a slider is active the app pins the mouse pointer to where it was when you started (toggleable in the tray menu or Settings).
- **Volume** slides show the **genuine Windows 11 volume OSD** (the same bottom-center pill the keyboard volume keys bring up, with the real speaker icon, blue bar and number). SideSlide briefly taps the system volume key so Windows draws its own animation, then immediately restores the exact level and mute state it set, so the OSD always shows the value you slid to and your volume never actually jumps.
- **Brightness** slides show a pixel-matched Windows 11-style pill (sun icon, blue bar, number, slide-up + fade animation) because Windows only displays its native brightness OSD for hardware brightness keys, not for WMI/DDC brightness changes. Both OSDs work at any display scaling (DPI) and never take focus from the active window. The brightness pill can be pinned to the bottom (default) or top of the screen and its visible time adjusted in Settings.

### Top-strip action picker

- Touch down in the **top ~18% of the pad** and swipe **left or right**: once you have moved ~5% of the pad width (mostly horizontally) a dark five-slot HUD slides in at the **bottom center of the screen, at the same height as the native Windows volume OSD**. The highlight follows your finger across the pad (left edge → right edge), and **lifting your finger runs the highlighted action**.
- Just touching or moving vertically in the strip does nothing; lifting before the swipe opens the HUD does nothing. In the top corners the strip takes priority over the edge sliders.
- The picker is **cancelled without running anything** by a second finger, a different contact, dropping the finger well below the strip, or if touch frames stop arriving for ~6 seconds (watchdog). The remaining contact is ignored until you lift your finger, so nothing else starts mid-gesture.
- While the picker is open the pointer is held in place, exactly like a slider gesture. After the HUD closes, the chosen action runs on a background worker so touch input is never stalled; actions that need feedback (mic/speaker mute) show a short status pill in the same spot.
- **Default slots**: `Mute mic` · `Screenshot` · `Copy` · `Paste` · `Select all`. All five are configurable in Settings → **Top-strip actions** (or in `settings.ini`):
  - Mute mic (toggles the default communications microphone via Core Audio, falling back to the default capture device, and shows "Microphone muted"/"Microphone on")
  - Mute speakers, Play/Pause, Next track, Previous track
  - Copy, Paste, Cut, Undo, Redo, Select all, Clipboard history (Win+V), Emoji panel (Win+.)
  - Screenshot (Win+Shift+S), Lock PC, Show desktop, None (runs nothing and stays silent)

Right-click the **tray icon** to change:

- **Settings...** — opens a settings window with every option in one place:
  - Enable edge sliders, swap sides, invert slide direction, pin cursor
  - Adaptive fine control, mute at zero
  - Top-strip action picker on/off and the five slot actions
  - Sensitivity (0.2x–3.0x), edge width (5–25%), start distance (1–8%)
  - OSD position (bottom/top) and visible time (0.4–5.0 s) with a **Preview OSD** button
  - Start with Windows; **Save** applies everything and writes `settings.ini`, **Cancel** discards edits, **Reset defaults** restores defaults in the dialog
- Enabled
- Swap sides (left = volume, right = brightness)
- Invert slide direction
- Pin cursor while sliding
- Sensitivity (0.5x, 0.75x, 1.0x, 1.5x, 2.0x)
- Start with Windows (sign-in)
- How to use / Open settings file / Reload settings file / Open log folder / Exit

## Run and auto-start

1. Download `SideSlide.exe` from the [latest release](https://github.com/ShardulOnGit/SideSlide/releases/latest) (or build it yourself with `build.ps1`, which writes `dist\SideSlide.exe`), then double-click it.
2. On first run the app **enables auto-start automatically** via `HKCU\Software\Microsoft\Windows\CurrentVersion\Run`
   (`"<path>\SideSlide.exe" --background`) and shows a one-time tray tip.
3. After that it starts silently at every sign-in — no clicks or prompts.
4. Only one instance can run; launching a second copy exits quietly (or shows a short notice when started normally).

Auto-start is per-user and needs no admin rights. If the folder is moved, run the exe once from the new location and the stored auto-start path refreshes itself on startup.

## Configuration

Settings live in `%LOCALAPPDATA%\SideSlide\settings.ini` on Windows (also editable from the tray menu) and in `~/Library/Application Support/SideSlide/settings.json` on macOS (editable from the Settings window):

![SideSlide settings window with touchpad diagram, toggle switches for edge sliders, five picker slots, response sliders and OSD options](assets/settings-dialog.png)

```ini
enabled=true
swap_sides=false
pin_cursor=true
invert_direction=false
sensitivity=1.0      # 0.2 .. 3.0   (1.0 = a full pad-height slide changes the value by 100%)
edge_width=0.12      # 0.05 .. 0.25 (outer fraction of pad width per side)
activation_distance=0.03  # 0.01 .. 0.08 (vertical travel needed before the slider starts)
adaptive_fine=true   # slow finger movement gives finer steps (40% gain); quick slides stay 100%
mute_at_zero=true    # reaching 0% volume mutes; sliding up from 0% unmutes
osd_position=bottom  # bottom | top (placement of the SideSlide brightness OSD)
osd_duration_ms=1300 # 400 .. 5000 (how long the brightness OSD stays fully visible)
top_actions_enabled=true        # top-strip action picker on/off
top_action_1=mic_mute           # leftmost slot
top_action_2=screenshot
top_action_3=copy
top_action_4=paste
top_action_5=select_all         # rightmost slot
tip_shown=true
```

Valid action names: `none`, `mic_mute`, `screenshot`, `copy`, `paste`, `cut`, `undo`, `redo`, `select_all`, `play_pause`, `next_track`, `prev_track`, `speaker_mute`, `clipboard_history`, `emoji`, `lock_pc`, `show_desktop`. Unknown values fall back to that slot's default.

After hand-editing the file choose **Reload settings file** from the tray menu.

Logs: `%LOCALAPPDATA%\SideSlide\logs\SideSlide.log` (rotated at 512 KB).

## Why it is lightweight and reliable

- **Raw input, driver-free**: reads Precision Touchpad HID reports through the built-in Win32 Raw Input API and `hid.dll`
  (`HidP_GetValueCaps`, `HidP_GetUsageValue`, `HidP_GetUsages`). No hooks, no filter drivers, no admin, no installer.
- **Dedicated reader thread**: a message-only window/STA thread handles `WM_INPUT`; the UI thread only paints the OSD.
  The raw-input buffer is pinned once and the report, contact list and snapshot buffers are reused, so handling a touch
  frame allocates no memory and creates no GC pressure at the touchpad report rate.
- **Zero idle background work**: the brightness worker blocks with no timeout and no polling (no periodic WMI/DDC queries),
  the OSD timer runs only while the pill is on screen, and the 2-second watchdog is the only idle heartbeat. The launch
  working set is released once shortly after startup; there is no recurring forced trimming, so Windows never sees
  page-out/page-in churn while you use the mouse or play games.
- **Below-normal priority**: the tray process lowers its own CPU priority at startup, so touchpad work can never compete
  with the foreground app, mouse input or games.
- **Single instance** via a per-session mutex, so auto-start + manual launch never double-handle slides.
- **Logging + guarded entry points**: every thread entry point and event handler is wrapped; errors go to the log instead of crashing.
- **Volume** uses Core Audio (`IAudioEndpointVolume.SetMasterVolumeLevelScalar`), immediately, re-acquiring the endpoint if the default device changes. Before each volume slide it re-reads the device's actual level and mute state so changes made with keyboard keys or the Windows UI are picked up. For mute-at-zero it toggles `SetMute` only when the state actually needs to change. For the native OSD it rate-limits the injected volume key and uses a worker thread that restores the exact volume and mute state twice (≈20 ms and ≈105 ms later), so the shell's own key step can never leak through.
- **Per-pixel alpha OSD**: the brightness pill is a layered window (`UpdateLayeredWindow`, `WS_EX_LAYERED | WS_EX_NOACTIVATE | WS_EX_TOOLWINDOW`) drawn at the real monitor DPI, so rounded corners, icons and text stay crisp at 125–200% scaling. The app opts into DPI awareness at startup. The pill's content is drawn once per value change and cached as a GDI bitmap; the animation only moves/blends that cached bitmap at ~33 fps, so no GDI+ drawing or bitmap allocation happens per frame.
- **Brightness** uses WMI (`root\WMI`, `WmiMonitorBrightnessMethods.WmiSetBrightness`) for built-in/laptop panels and falls back to
  **DDC/CI** (`dxva2.dll`) for monitors without WMI. Writes are coalesced on a worker thread (one hardware write per short
  burst, with backoff on failure) so slow hardware never blocks gesture input, and the thread sleeps indefinitely when idle.
- **Pure gesture state machines** (`GestureEngine`, `TopActionEngine`) are UI-free and covered by unit tests (31 + 58 assertions); the picker shares the same allocation-free touch path, runs no timer while its HUD is idle on screen, and executes actions only after lift. Idle cost is unchanged: no polling, no idle timers.

## Requirements

- Windows 10/11 with a **Precision Touchpad** (most modern laptops; built-in .NET Framework 4.x is used, nothing to install).
- Brightness needs either a panel exposing WMI brightness or a DDC/CI-capable monitor. If neither exists the app still runs and the brightness edge is simply inactive (logged).
- macOS 13 (Ventura) or later with a trackpad. The release `.dmg` is universal (Apple Silicon + Intel); building from source needs Xcode 15+ / Swift 5.9+ and Accessibility permission.

## Build and test

Requires only the .NET Framework C# compiler shipped with Windows (`%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe`).

Run from the repository root:

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File .\build.ps1
# include the hardware integration probe (briefly changes and restores real volume/brightness):
powershell -NoProfile -ExecutionPolicy Bypass -File .\build.ps1 -Probe
```

The build writes `dist\SideSlide.exe` and the test executables under `tests\`; those are generated artifacts and are not committed.

On macOS, build from `SideSlideMac/` (Xcode 15+ / Swift 5.9+):

```bash
cd SideSlideMac
./build.sh --bundle --dmg              # native-architecture .app + .dmg
./build.sh --bundle --dmg --universal  # universal arm64 + x86_64 release build
```

What the checks cover:

- `tests\GestureEngineTests.cs` — 31 assertions for edge zones, activation thresholds, diagonal/horizontal bias,
  inward drift, multi-finger cancellation/suppression, id swaps, reset, boundaries, direction, sensitivity, and
  adaptive fine control (slow slides use the 0.4x gain, fast slides keep full sensitivity, off by default).
- `tests\TopActionEngineTests.cs` — 58 assertions for the top-strip picker: opening threshold and horizontal bias,
  vertical moves and taps doing nothing, absolute five-slot mapping with hysteresis, lift-to-commit, second finger /
  id swap / downward drift / timeout cancellation with suppression until release, band boundary and edge starts.
- `tests\IntegrationProbe.cs` (`-Probe`) — 14 assertions: feeds synthetic touch frames through the real
  `GestureController` → `BrightnessController`/`VolumeController` → OSD, verifies the actual system values change by the
  expected amount, the OSD becomes visible, the original values are restored, and mute-at-zero mutes at 0%, unmutes when
  sliding up from 0%, leaves a separately set mute alone above 0%, and restores the original volume and mute state; also
  checks that a touch below the top strip does not block a later top-strip swipe from the same contact id.
- Additional harnesses (not committed; run during development) covered the settings dialog with the five picker slots,
  picker HUD placement and rendering at 150% DPI, cursor pin/cancel/timeout/reset wiring, end-to-end commit → worker →
  toast, speaker mute, and the injected key chords.

## Project layout

```
SideSlide\
  build.ps1                 builds dist\SideSlide.exe and runs the checks (Windows)
  uninstall.ps1             stops the app, removes auto-start entry, settings and logs
  assets\
    SideSlide.ico           Windows app icon (multi-size, generated from the brand mark)
    social-preview.png      GitHub social preview (1280×640)
    brand\                  Logo, wordmark, lockups, app icon masters, banner, brand board, Sora font
  docs\BRAND.md             brand guidelines: voice, palette, typography, logo usage
  dist\SideSlide.exe        the app (generated by build.ps1)
  SideSlideMac/             macOS native port (Swift/AppKit)
    Package.swift           SwiftPM manifest
    build.sh                build script (creates .app bundle, codesign)
    Sources/SideSlideMac/
      main.swift            entry point, NSApplication setup
      AppDelegate.swift     menu bar, config store, app lifecycle
      GestureManager.swift  CGEventTap, gesture state machine
      PickerWindow.swift    top-strip action picker (NSCollectionView)
      OSDWindow.swift       circular progress HUD
      SettingsViewController.swift  premium settings UI
      Resources/            Info.plist, AppIcon.iconset (brand icon set)
  src\
    Program.cs              entry point, single instance, UI thread exception guards
    TrayContext.cs          tray icon, menu, watchdog, first-run auto-start, cleanup
    TouchpadReader.cs       Raw Input + hid.dll Precision Touchpad reader thread
    GestureEngine.cs        pure edge-slider gesture state machine
    TopActionEngine.cs      pure top-strip action-picker state machine (opens, selects, commits or cancels)
    GestureController.cs    wires gestures to controllers, cursor clipping pin, picker HUD/actions, OSD updates
    QuickActions.cs         picker action catalogue, key-chord injection and dispatch
    MicrophoneController.cs Core Audio capture-endpoint mute toggle (default communications microphone)
    VolumeController.cs     Core Audio master volume COM interop
    BrightnessController.cs WMI brightness + DDC/CI fallback, coalesced worker
    OsdForm.cs              no-activation Win11-style layered OSD: level pill, action picker HUD, status toast
    SettingsForm.cs         settings window (controls, top-strip actions, touch response, OSD + live preview)
    AppConfig.cs            settings.ini load/save
    AutoStart.cs            per-user Run key management
    Log.cs / AppPaths       logging and paths
    TouchContact.cs         normalized contact struct
    NativeMethods.cs        Win32 P/Invoke: cursor/clip, DPI, layered windows, key injection, lock workstation, working set trim
    AssemblyInfo.cs         version/title metadata
  tests\
    GestureEngineTests.cs   edge-slider unit tests
    TopActionEngineTests.cs top-strip picker unit tests
    IntegrationProbe.cs     hardware wiring probe
```

## macOS (SideSlideMac)

A native Swift/AppKit port lives in [`SideSlideMac/`](SideSlideMac/). It mirrors the Windows feature set:

- **Menu-bar app** (no dock icon) with the same gesture design
- **Edge sliders** for volume/brightness, **top-strip picker** for 23 actions
- **Circular OSD** with accent progress ring
- **Premium settings window** with live touchpad preview
- **Settings stored in** `~/Library/Application Support/SideSlide/settings.json`
- **Auto-start via Login Items**

### Building on macOS

```bash
cd SideSlideMac
swift build -c release
swift run SideSlideMac
# Or create .app bundle (add --dmg for a drag-to-Applications disk image):
./build.sh --bundle --dmg
```

### Requirements

- macOS 13 (Ventura) or later
- Xcode 15+ / Swift 5.9+
- **Accessibility permission** (System Settings → Privacy & Security → Accessibility)

### Known macOS limitations

- Built-in display brightness uses IOKit; external display DDC/CI brightness needs a DDC helper (optional MonitorControl integration) and is unavailable on some monitors/cables
- Microphone mute uses AppleScript shortcut; no direct system API
- Global event tap needs Accessibility grant

See [SideSlideMac/README.md](SideSlideMac/README.md) for full details.

## Brand and assets

**Slide the edge. Stay in flow.** The SideSlide identity is a touchpad seen from above: a midnight rounded tile with an amber left rail for brightness, a cyan right rail for volume, white control knobs, and a five-dot action strip along the top. The full system — logo usage, palette, typography, voice, and asset index — lives in [`docs/BRAND.md`](docs/BRAND.md).

| | |
|---|---|
| **Mark** | Amber `#FFBE3C` = brightness (left), Cyan `#4CC2FF` = volume (right), Midnight `#0B1424` = surface, Brand Blue `#0F6CBD` = accent on light |
| **Display type** | [Sora](assets/brand/fonts/OFL.txt) Bold/SemiBold; UI uses native Segoe UI Variable (Windows) and SF Pro (macOS) |
| **Assets** | [`assets/brand/`](assets/brand/) — SVG/PNG mark, wordmark and lockups, banner, brand board, app icon masters |
| **Platform icons** | `assets/SideSlide.ico` (Windows, 16–256 px) · `SideSlideMac/Sources/SideSlideMac/Resources/AppIcon.iconset/` (macOS) |

## Notes and limits

- Precision Touchpad only (HID usage page `0x0D`, usage `0x05`). Older PS/2/Synaptics "legacy" touchpads that do not expose a PTP collection are not detected; the app logs this and keeps retrying in the background.
- The gesture is passive: the touchpad still reports normal pointer motion to Windows, so while a slider is active the pointer is confined to a 1×1 clip rectangle at its start position (no per-frame `SetCursorPos` calls) and released the moment the finger lifts or the gesture is cancelled. If touch frames stop arriving for 6 seconds mid-gesture, the watchdog releases the clip automatically. Turning off "Pin cursor while sliding" lets the cursor move normally.
- Brightness is read from the panel once at startup and when Settings is opened or reloaded; changes made with hardware brightness keys while SideSlide is running are picked up there (or after a restart), not continuously polled.
- Touchpad gestures like three-finger swipe and pinch are intentionally left alone.
- Adaptive fine control reacts to finger speed: very slow slides (under ~0.35 pad-heights per second) use the fine gain, medium speeds blend smoothly, and fast slides (over ~1.2 pad-heights per second) use full sensitivity.
- The OSD position and duration settings apply to the SideSlide brightness pill; the native Windows volume OSD stays wherever Windows places it. The action picker and status toasts always appear at the bottom, aligned with the volume OSD, and are dismissed on lift/cancel rather than by a hold timer (toasts do auto-hide after the configured OSD duration).
- Picker actions are sent to the **foreground window**; Windows blocks synthetic input into elevated (administrator) windows unless SideSlide is also elevated (it deliberately is not, by default). If a game or app runs as administrator and Copy/Paste etc. do nothing there, that is UIPI, not a gesture problem. "Screenshot" opens the Windows Snipping Tool overlay; "Lock PC" locks the session immediately.
- "Mute mic" acts on the current default capture device at the moment you run it, so switching microphones in Windows needs no restart. If no capture device is present it shows "Microphone unavailable" and changes nothing.
- The picker uses the same passive-touch model as the sliders: the pointer is pinned while the HUD is open and released on lift/cancel, with the 6-second watchdog as a safety net. Multi-touch sequences are left to Windows.
- DDC/CI support varies by monitor and connection (some monitors disable DDC/CI by default in their OSD).

## FAQ

**How do I control volume or brightness from my laptop touchpad?**
Run SideSlide on any Windows 10/11 laptop with a Precision Touchpad. Slide one finger vertically along the right edge of the pad to change volume and along the left edge to change brightness. A gesture starts only after a short vertical move, so taps and horizontal swipes do nothing.

**Does SideSlide work with any touchpad?**
It requires a Precision Touchpad (HID usage page `0x0D`, usage `0x05`). Most modern Windows laptops expose one. Older PS/2 or vendor touchpads that do not expose a Precision Touchpad collection are not supported; the app logs this and keeps looking for a compatible device.

**Does it need admin rights, drivers, or an installer?**
No. SideSlide is a single portable `.exe` that uses built-in Windows APIs (Raw Input, Core Audio, WMI/DDC-CI). Auto-start is a per-user `HKCU\...\Run` entry; nothing is installed system-wide.

**Does it work on Windows 10 and Windows 11?**
Yes. Volume gestures show the native Windows volume OSD; brightness gestures show a pixel-matched Windows 11-style OSD whose position and duration are configurable.

**Will it interfere with normal touchpad gestures?**
No. Two or more fingers are always ignored, so multi-finger gestures like pinch-to-zoom and three-finger swipes keep working, and single-finger movement outside the edge strips and top band is left to Windows. While a SideSlide gesture is active the pointer is held still (this can be turned off in Settings).

**Is SideSlide free, and does it collect data?**
Yes, it is free and open source under the MIT license. It runs fully offline: no accounts, no telemetry, no network calls. Settings and logs stay in `%LOCALAPPDATA%\SideSlide`.

**How do I uninstall it?**
Run `uninstall.ps1` from the repository, or choose **Exit** from the tray menu and delete the folder containing `SideSlide.exe`. `uninstall.ps1` stops the app, removes the per-user auto-start entry, and deletes settings and logs.

**Is there a keyboard shortcut to open Settings?**
Yes: **Ctrl+Alt+S** on Windows, **⌘⌥S** on macOS. Works from anywhere, even in full-screen apps or games.

## License

[MIT](LICENSE)
