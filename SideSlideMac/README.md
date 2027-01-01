# SideSlideMac

Native macOS port of [SideSlide](https://github.com/ShardulOnGit/SideSlide) — touchpad edge gestures for volume, brightness, and a top-strip quick-action picker.

## Features (matching Windows v1.3.2)

- **Edge sliders**: Left edge = brightness, right edge = volume (swappable)
- **Top-strip picker**: Swipe horizontally along the top edge to trigger actions
- **23 actions**: Media keys, window management, system controls, clipboard, screenshots
- **On-screen display**: Circular progress HUD for volume/brightness
- **Settings window**: Premium macOS-style UI with live touchpad preview
- **Menu bar app**: No dock icon, runs as accessory
- **Login item**: Auto-start at login
- **Persistence**: `~/Library/Application Support/SideSlide/settings.json`

## Requirements

- macOS 13 (Ventura) or later
- Xcode 15+ or Swift 5.9+
- **Accessibility permission** (required for global event tap)

## Building

```bash
# Clone and build
git clone https://github.com/ShardulOnGit/SideSlide.git
cd SideSlide/SideSlideMac
swift build -c release

# Run directly
swift run SideSlideMac

# Or create .app bundle
swift package --allow-writing-to-package-directory generate-xcodeproj
open SideSlideMac.xcodeproj
# In Xcode: Product → Archive → Distribute → Copy App
```

## First Run

1. Launch the app — a touchpad icon appears in the menu bar
2. macOS will prompt for **Accessibility permission** — grant it in System Settings → Privacy & Security → Accessibility
3. Click the menu bar icon → **Settings…** to configure
4. Default gestures:
   - **Right edge** (vertical): Volume
   - **Left edge** (vertical): Brightness
   - **Top edge** (horizontal): Action picker (5 slots)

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
  ]
}
```

## Action Catalogue (23)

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
├── main.swift              # Entry point, NSApplication setup
├── AppDelegate.swift       # Menu bar, config store, app lifecycle
├── GestureManager.swift    # CGEventTap, gesture state machine
├── PickerWindow.swift      # Top-strip action picker (NSCollectionView)
├── OSDWindow.swift         # Circular progress HUD
├── SettingsViewController  # Premium settings UI (NSScrollView + cards)
└── Resources/
    ├── Info.plist
    └── AppIcon.iconset/
```

## Differences from Windows Version

| Windows | macOS |
|---------|-------|
| System tray | Menu bar (NSStatusItem) |
| `settings.ini` | `settings.json` (Application Support) |
| Win32 `SendInput` | CGEvent + AppleScript/`osascript` |
| Brightness via WMI | IOKit (built-in display) + optional DDC/CI for external displays |
| Auto-start via `HKCU\Run` | Login Items (ServiceManagement) |
| DPI scaling (150%+) | Native @2x/@3x (no manual scaling) |

## Known Limitations

- **Brightness control**: Built-in displays use IOKit. External-display DDC/CI brightness needs a DDC helper and is compiled behind `#if canImport(MonitorControl)`; when the helper is not linked, external displays show as unsupported instead of failing the build. MonitorControl is an Xcode project without a SwiftPM manifest, so it is not a package dependency.
- **Microphone mute**: No direct API; uses AppleScript shortcut (⌘⇧M in some apps).
- **Global event tap**: Requires Accessibility permission; fails silently if denied.
- **Notarization**: Required for distribution outside Mac App Store.

## License

MIT — same as Windows SideSlide.