# SideSlide

A tiny Windows tray app that turns the **left and right edges of your Precision Touchpad into sliders**:

- **Left touchpad edge**: slide one finger up/down → **screen brightness**
- **Right touchpad edge**: slide one finger up/down → **volume**

No admin rights, no drivers, no background services, no installer. One ~72 KB executable.

---

## How to use

| Gesture | Action |
|---|---|
| One finger slides vertically in the **left outer ~12%** of the touchpad | Brightness up (slide up) / down (slide down) |
| One finger slides vertically in the **right outer ~12%** of the touchpad | Volume up (slide up) / down (slide down) |
| Two or more fingers anywhere | Ignored — normal Windows gestures keep working |

- A slider starts only after a short vertical move (3% of pad height) that is mostly vertical, so taps, horizontal moves and accidental edge touches do nothing.
- Moving the finger more than 5% of pad width inward cancels the slider.
- **Adaptive fine control**: slow finger movement gives finer steps (40% of normal change), while quick slides keep full sensitivity. A full pad-height slow slide changes the value by ~40% instead of 100%, making it easy to land on an exact level. Can be turned off in Settings.
- **Mute at zero**: sliding volume down to 0% mutes the device (the native Windows OSD shows the muted speaker), and sliding back up from 0% unmutes it. A mute you set separately with the keyboard or Windows UI while the level is above 0% is left alone.
- While a slider is active the app pins the mouse pointer to where it was when you started (toggleable in the tray menu or Settings).
- **Volume** slides show the **genuine Windows 11 volume OSD** (the same bottom-center pill the keyboard volume keys bring up, with the real speaker icon, blue bar and number). SideSlide briefly taps the system volume key so Windows draws its own animation, then immediately restores the exact level and mute state it set, so the OSD always shows the value you slid to and your volume never actually jumps.
- **Brightness** slides show a pixel-matched Windows 11-style pill (sun icon, blue bar, number, slide-up + fade animation) because Windows only displays its native brightness OSD for hardware brightness keys, not for WMI/DDC brightness changes. Both OSDs work at any display scaling (DPI) and never take focus from the active window. The brightness pill can be pinned to the bottom (default) or top of the screen and its visible time adjusted in Settings.

Right-click the **tray icon** to change:

- **Settings...** — opens a settings window with every option in one place:
  - Enable edge sliders, swap sides, invert slide direction, pin cursor
  - Adaptive fine control, mute at zero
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

1. Start `dist\SideSlide.exe` (double-click).
2. On first run the app **enables auto-start automatically** via `HKCU\Software\Microsoft\Windows\CurrentVersion\Run`
   (`"<path>\SideSlide.exe" --background`) and shows a one-time tray tip.
3. After that it starts silently at every sign-in — no clicks or prompts.
4. Only one instance can run; launching a second copy exits quietly (or shows a short notice when started normally).

Auto-start is per-user and needs no admin rights. If the folder is moved, run the exe once from the new location and the stored auto-start path refreshes itself on startup.

## Configuration

Settings live in `%LOCALAPPDATA%\SideSlide\settings.ini` (also editable from the tray menu):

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
tip_shown=true
```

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
- **Pure gesture state machine** (`GestureEngine`) is UI-free and covered by unit tests (31 assertions), including adaptive fine control at slow vs. fast finger speeds using deterministic timestamps.

## Requirements

- Windows 10/11 with a **Precision Touchpad** (most modern laptops; built-in .NET Framework 4.x is used, nothing to install).
- Brightness needs either a panel exposing WMI brightness or a DDC/CI-capable monitor. If neither exists the app still runs and the brightness edge is simply inactive (logged).

## Build and test

Requires only the .NET Framework C# compiler shipped with Windows (`%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe`).

Run from the repository root:

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File .\build.ps1
# include the hardware integration probe (briefly changes and restores real volume/brightness):
powershell -NoProfile -ExecutionPolicy Bypass -File .\build.ps1 -Probe
```

The build writes `dist\SideSlide.exe` and the test executables under `tests\`; those are generated artifacts and are not committed.

What the checks cover:

- `tests\GestureEngineTests.cs` — 31 assertions for edge zones, activation thresholds, diagonal/horizontal bias,
  inward drift, multi-finger cancellation/suppression, id swaps, reset, boundaries, direction, sensitivity, and
  adaptive fine control (slow slides use the 0.4x gain, fast slides keep full sensitivity, off by default).
- `tests\IntegrationProbe.cs` (`-Probe`) — 11 assertions: feeds synthetic touch frames through the real
  `GestureController` → `BrightnessController`/`VolumeController` → OSD, verifies the actual system values change by the
  expected amount, the OSD becomes visible, the original values are restored, and mute-at-zero mutes at 0%, unmutes when
  sliding up from 0%, leaves a separately set mute alone above 0%, and restores the original volume and mute state.

## Project layout

```
SideSlide\
  build.ps1                 builds dist\SideSlide.exe and runs the checks
  uninstall.ps1             stops the app, removes auto-start entry, settings and logs
  assets\SideSlide.ico      app / tray icon
  dist\SideSlide.exe        the app (generated by build.ps1)
  src\
    Program.cs              entry point, single instance, UI thread exception guards
    TrayContext.cs          tray icon, menu, watchdog, first-run auto-start, cleanup
    TouchpadReader.cs       Raw Input + hid.dll Precision Touchpad reader thread
    GestureEngine.cs        pure edge-slider gesture state machine
    GestureController.cs    wires gestures to controllers, cursor clipping pin, OSD updates
    VolumeController.cs     Core Audio master volume COM interop
    BrightnessController.cs WMI brightness + DDC/CI fallback, coalesced worker
    OsdForm.cs              no-activation Win11-style layered OSD (per-pixel alpha, DPI-aware, top/bottom, configurable hold)
    SettingsForm.cs         settings window (controls, touch response, OSD position/duration + live preview)
    AppConfig.cs            settings.ini load/save
    AutoStart.cs            per-user Run key management
    Log.cs / AppPaths       logging and paths
    TouchContact.cs         normalized contact struct
    NativeMethods.cs        Win32 P/Invoke: cursor/clip, DPI, layered windows, keybd_event, one-time working set trim
    AssemblyInfo.cs         version/title metadata
  tests\
    GestureEngineTests.cs   unit tests
    IntegrationProbe.cs     hardware wiring probe
```

## Notes and limits

- Precision Touchpad only (HID usage page `0x0D`, usage `0x05`). Older PS/2/Synaptics "legacy" touchpads that do not expose a PTP collection are not detected; the app logs this and keeps retrying in the background.
- The gesture is passive: the touchpad still reports normal pointer motion to Windows, so while a slider is active the pointer is confined to a 1×1 clip rectangle at its start position (no per-frame `SetCursorPos` calls) and released the moment the finger lifts or the gesture is cancelled. If touch frames stop arriving for 6 seconds mid-gesture, the watchdog releases the clip automatically. Turning off "Pin cursor while sliding" lets the cursor move normally.
- Brightness is read from the panel once at startup and when Settings is opened or reloaded; changes made with hardware brightness keys while SideSlide is running are picked up there (or after a restart), not continuously polled.
- Touchpad gestures like three-finger swipe and pinch are intentionally left alone.
- Adaptive fine control reacts to finger speed: very slow slides (under ~0.35 pad-heights per second) use the fine gain, medium speeds blend smoothly, and fast slides (over ~1.2 pad-heights per second) use full sensitivity.
- The OSD position and duration settings apply to the SideSlide brightness pill; the native Windows volume OSD stays wherever Windows places it.
- DDC/CI support varies by monitor and connection (some monitors disable DDC/CI by default in their OSD).

## License

[MIT](LICENSE)
