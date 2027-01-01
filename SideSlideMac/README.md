# SideSlideMac

Native macOS menu-bar port of [SideSlide](https://github.com/ShardulOnGit/SideSlide) — touchpad edge gestures for volume, brightness, and a top-strip quick-action picker.

## Install

### Download the universal `.dmg`

1. Download [`SideSlide-1.3.3.dmg`](https://github.com/ShardulOnGit/SideSlide/releases/download/v1.3.3/SideSlide-1.3.3.dmg) (or grab the latest release from [Releases](https://github.com/ShardulOnGit/SideSlide/releases/latest))
2. Open the disk image and drag **SideSlide.app** into **Applications**
3. Launch SideSlide from Applications and grant **Accessibility permission** when prompted: System Settings → Privacy & Security → Accessibility → enable SideSlide

The release DMG is built on every `v*` tag by the release workflow and is a universal binary for both Apple Silicon (arm64) and Intel (x86_64) Macs.

> Release builds are not Apple-notarized, so if macOS blocks the first launch, use **right-click → Open** or **System Settings → Privacy & Security → Open Anyway**.

### Build from source

Requirements:

- macOS 13 (Ventura) or later
- Xcode 15+ / Swift 5.9+

```bash
git clone https://github.com/ShardulOnGit/SideSlide.git
cd SideSlide/SideSlideMac

# Create SideSlide.app and a drag-to-Applications SideSlide-<version>.dmg
./build.sh --bundle --dmg --version 1.3.3

# Universal build for Apple Silicon + Intel
./build.sh --bundle --dmg --universal --version 1.3.3

open SideSlide.app
```

For a quick development run without bundling:

```bash
swift build -c release
swift run SideSlideMac
```

## First run

1. Launch the app — a touchpad icon appears in the menu bar (no Dock icon)
2. Grant **Accessibility permission** when prompted (required for the global gesture event tap and hotkey)
3. Click the menu bar icon → **Settings…** to configure, or press **⌘⌥S** from anywhere
4. Default gestures:
   - **Left edge** (vertical): Brightness
   - **Right edge** (vertical): Volume
   - **Top strip** (horizontal): Action picker (5 slots)

## Features

- **Menu-bar app**: accessory app with no Dock icon; status menu for Settings, Enabled, and Quit
- **Edge sliders**: left edge = brightness, right edge = volume (swappable)
- **Top-strip picker**: five configurable slots, with lift-to-run selection
- **23 built-in actions plus None**: clipboard, window management, media keys, system controls, and **Shortcuts.app** integration via a per-slot **Run Shortcut…** entry
- **On-screen display**: circular progress HUD for volume/brightness, with configurable position and duration
- **Haptic feedback** for gesture detection, activation, selection, and commit
- **Settings window**: toggles, response sliders (sensitivity, edge width, start distance, gesture zone size), per-display brightness, action pickers, and live touchpad preview
- **Brightness**: IOKit for built-in displays; external DDC/CI when the optional MonitorControl helper is linked
- **Volume and microphone mute**: direct CoreAudio APIs
- **Global hotkey**: **⌘⌥S** opens Settings
- **Login item toggle** in Settings
- **Persistence**: `~/Library/Application Support/SideSlide/settings.json`

## Configuration

Settings are stored in `~/Library/Application Support/SideSlide/settings.json`:

```json
{
  "enabled": true,
  "swapSides": false,
  "pinCursor": true,
  "invertDirection": false,
  "sensitivity": 1.0,
  "edgeWidth": 0.10,
  "activationDistance": 0.02,
  "gestureZoneSize": 1.0,
  "adaptiveFine": true,
  "muteAtZero": true,
  "osdAtTop": false,
  "osdDurationMs": 1300,
  "topActionsEnabled": true,
  "topActions": [
    "mic_mute",
    "screenshot",
    "copy",
    "paste",
    "select_all"
  ],
  "displayBrightnessOverrides": {},
  "hapticFeedbackEnabled": true
}
```

Top actions can use any built-in key below, `"none"`, or `"shortcut:<Shortcut Name>"` to run an Apple Shortcut.

## Action catalogue (23 built-in actions + None)

| Key | Label | SF Symbol |
|-----|-------|-----------|
| `none` | None | `minus` |
| `mic_mute` | Mute Mic | `mic.slash.fill` |
| `screenshot` | Screenshot | `camera.fill` |
| `copy` | Copy | `doc.on.doc.fill` |
| `paste` | Paste | `doc.on.clipboard.fill` |
| `select_all` | Select All | `text.select.all` |
| `undo` | Undo | `arrow.uturn.backward` |
| `redo` | Redo | `arrow.uturn.forward` |
| `lock_screen` | Lock Screen | `lock.fill` |
| `show_desktop` | Show Desktop | `rectangle.bottomthird.inset.filled` |
| `minimize_all` | Minimize All | `minus.rectangle.fill` |
| `restore_windows` | Restore Windows | `plus.rectangle.on.rectangle.fill` |
| `switch_window` | Switch Window | `rectangle.on.rectangle` |
| `task_view` | Mission Control | `rectangle.3.group.fill` |
| `notifications` | Notifications | `bell.fill` |
| `record_screen` | Record Screen | `record.circle.fill` |
| `play_pause` | Play/Pause | `playpause.fill` |
| `next_track` | Next Track | `forward.fill` |
| `prev_track` | Previous Track | `backward.fill` |
| `volume_up` | Volume Up | `speaker.wave.2.fill` |
| `volume_down` | Volume Down | `speaker.wave.1.fill` |
| `volume_mute` | Mute Volume | `speaker.slash.fill` |
| `sleep` | Sleep | `moon.fill` |
| `settings` | Settings | `gearshape.fill` |

## Architecture

```
Sources/SideSlideMac/
├── main.swift                   # Entry point, NSApplication setup
├── AppDelegate.swift            # Menu bar, config store, quick actions, app lifecycle
├── GestureManager.swift         # CGEventTap, edge/top gesture handling
├── PickerWindow.swift           # Top-strip action picker (NSCollectionView)
├── OSDWindow.swift              # Circular progress HUD
├── SettingsViewController.swift # Settings UI (NSScrollView + cards) and touchpad preview
├── AudioManager.swift           # CoreAudio output/input volume and mute
├── BrightnessManager.swift      # IOKit built-in brightness + optional DDC/CI
├── HapticFeedback.swift         # NSHapticFeedbackManager wrapper
├── ShortcutManager.swift        # Shortcuts.app CLI integration
└── Resources/
    ├── Info.plist
    └── AppIcon.iconset/
```

## Differences from Windows version

| Windows | macOS |
|---------|-------|
| System tray | Menu bar (`NSStatusItem`) |
| `settings.ini` | `settings.json` (Application Support) |
| Win32 `SendInput` | CGEvent + `osascript` |
| Brightness via WMI/DDC | IOKit (built-in display) + optional DDC/CI for external displays |
| Auto-start via `HKCU\Run` | Login item toggle via System Events |
| DPI scaling (150%+) | Native @2x/@3x (no manual scaling) |
| Native Precision Touchpad HID stream | Public macOS scroll-wheel phase/delta events in the edge/top zones |

## Known limitations

- **Gesture input on macOS**: macOS does not expose a public raw Precision Touchpad HID stream. Gestures are derived from trackpad scroll events in the configured edge/top zones, so scrolling with a mouse wheel near an edge can also adjust volume or brightness. Windows-only options such as cursor pinning, direction inversion, mute-at-zero, and the full adaptive-fine curve are not implemented on macOS.
- **Unsigned release**: The DMG is not Developer ID signed or notarized; use **right-click → Open** on first launch.
- **Brightness control**: Built-in displays use IOKit. External-display DDC/CI brightness needs a DDC helper and is compiled behind `#if canImport(MonitorControl)`; when the helper is not linked, external displays show as unsupported instead of failing the build. MonitorControl is an Xcode project without a SwiftPM manifest, so it is not a package dependency.
- **Microphone mute**: Uses CoreAudio input mute on the default input device; not all USB microphones expose a hardware mute control.
- **Global event tap / hotkey**: Requires Accessibility permission; fails silently if denied.
- **Shortcuts.app**: Requires macOS 12+ and the `shortcuts` command-line tool.

## Brand

The app icon is generated from the SideSlide brand mark (`Resources/AppIcon.iconset`, compiled to `AppIcon.icns` by `build.sh`). The menu bar uses the system `touchpad.fill` SF Symbol as a template image so it adapts to light and dark menu bars. See [docs/BRAND.md](../docs/BRAND.md) for the palette, typography, logo usage, and asset index.

## License

MIT — same as Windows SideSlide.
