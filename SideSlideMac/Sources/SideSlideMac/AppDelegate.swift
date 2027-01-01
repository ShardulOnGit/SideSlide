import Cocoa
import Carbon.HIToolbox // for CGEventTap

// MARK: - Configuration (mirrors Windows AppConfig)

struct AppConfig: Codable {
    var enabled: Bool = true
    var swapSides: Bool = false
    var pinCursor: Bool = true
    var invertDirection: Bool = false
    var sensitivity: Double = 1.0
    var edgeWidth: Double = 0.10      // matches Windows v1.3.2 default
    var activationDistance: Double = 0.02
    var gestureZoneSize: Double = 1.0      // 0.5 to 2.0, scales both edge width and activation distance
    var adaptiveFine: Bool = true
    var muteAtZero: Bool = true
    var osdAtTop: Bool = false
    var osdDurationMs: Int = 1300
    var topActionsEnabled: Bool = true
    var topActions: [String] = [
        QuickAction.micMute.key,
        QuickAction.screenshot.key,
        QuickAction.copy.key,
        QuickAction.paste.key,
        QuickAction.selectAll.key
    ]
    var displayBrightnessOverrides: [String: Double] = [:]  // Per-monitor brightness
    var hapticFeedbackEnabled: Bool = true  // Trackpad haptic feedback
}

final class ConfigStore {
    static let shared = ConfigStore()
    private let url: URL

    private init() {
        let support = FileManager.default.urls(for: .applicationSupportDirectory, in: .userDomainMask)[0]
        let dir = support.appendingPathComponent("SideSlide", isDirectory: true)
        try? FileManager.default.createDirectory(at: dir, withIntermediateDirectories: true)
        url = dir.appendingPathComponent("settings.json")
    }

    func load() -> AppConfig {
        guard let data = try? Data(contentsOf: url),
              let cfg = try? JSONDecoder().decode(AppConfig.self, from: data) else {
            return AppConfig()
        }
        return cfg
    }

    func save(_ cfg: AppConfig) {
        let data = try! JSONEncoder().encode(cfg)
        try? data.write(to: url, options: .atomic)
    }
}

// MARK: - Quick Actions (mirrors Windows QuickActions.cs)

struct QuickAction: Codable, Hashable {
    let key: String
    let label: String
    let symbol: String // SF Symbol name

    static let shortcutPrefix = "shortcut:"

    static let all: [QuickAction] = [
        .none,
        .micMute,
        .screenshot,
        .copy,
        .paste,
        .selectAll,
        .undo,
        .redo,
        .lockScreen,
        .showDesktop,
        .minimizeAll,
        .restoreWindows,
        .switchWindow,
        .taskView,
        .notifications,
        .recordScreen,
        .playPause,
        .nextTrack,
        .prevTrack,
        .volumeUp,
        .volumeDown,
        .volumeMute,
        .sleep,
        .settings
    ]

    static let byKey: [String: QuickAction] = Dictionary(uniqueKeysWithValues: all.map { ($0.key, $0) })

    static func find(_ key: String) -> QuickAction? {
        if key.hasPrefix(shortcutPrefix) {
            let shortcutName = String(key.dropFirst(shortcutPrefix.count))
            return QuickAction(key: key, label: "Shortcut: \(shortcutName)", symbol: "shortcuts")
        }
        return byKey[key] ?? QuickAction.none
    }

    /// Create a custom shortcut action
    static func makeShortcutAction(name: String) -> QuickAction {
        return QuickAction(key: shortcutPrefix + name, label: "Shortcut: \(name)", symbol: "shortcuts")
    }

    // --- predefined actions ---
    static let none           = QuickAction(key: "none",           label: "None",           symbol: "minus")
    static let micMute        = QuickAction(key: "mic_mute",       label: "Mute Mic",       symbol: "mic.slash.fill")
    static let screenshot     = QuickAction(key: "screenshot",     label: "Screenshot",     symbol: "camera.fill")
    static let copy           = QuickAction(key: "copy",           label: "Copy",           symbol: "doc.on.doc.fill")
    static let paste          = QuickAction(key: "paste",          label: "Paste",          symbol: "doc.on.clipboard.fill")
    static let selectAll      = QuickAction(key: "select_all",     label: "Select All",     symbol: "text.select.all")
    static let undo           = QuickAction(key: "undo",           label: "Undo",           symbol: "arrow.uturn.backward")
    static let redo           = QuickAction(key: "redo",           label: "Redo",           symbol: "arrow.uturn.forward")
    static let lockScreen     = QuickAction(key: "lock_screen",    label: "Lock Screen",    symbol: "lock.fill")
    static let showDesktop    = QuickAction(key: "show_desktop",   label: "Show Desktop",   symbol: "rectangle.bottomthird.inset.filled")
    static let minimizeAll    = QuickAction(key: "minimize_all",   label: "Minimize All",   symbol: "minus.rectangle.fill")
    static let restoreWindows = QuickAction(key: "restore_windows",label: "Restore Windows",symbol: "plus.rectangle.on.rectangle.fill")
    static let switchWindow   = QuickAction(key: "switch_window",  label: "Switch Window",  symbol: "rectangle.on.rectangle")
    static let taskView       = QuickAction(key: "task_view",      label: "Mission Control",symbol: "rectangle.3.group.fill")
    static let notifications  = QuickAction(key: "notifications",  label: "Notifications",  symbol: "bell.fill")
    static let recordScreen   = QuickAction(key: "record_screen",  label: "Record Screen",  symbol: "record.circle.fill")
    static let playPause      = QuickAction(key: "play_pause",     label: "Play/Pause",     symbol: "playpause.fill")
    static let nextTrack      = QuickAction(key: "next_track",     label: "Next Track",     symbol: "forward.fill")
    static let prevTrack      = QuickAction(key: "prev_track",     label: "Previous Track", symbol: "backward.fill")
    static let volumeUp       = QuickAction(key: "volume_up",      label: "Volume Up",      symbol: "speaker.wave.2.fill")
    static let volumeDown     = QuickAction(key: "volume_down",    label: "Volume Down",    symbol: "speaker.wave.1.fill")
    static let volumeMute     = QuickAction(key: "volume_mute",    label: "Mute Volume",    symbol: "speaker.slash.fill")
    static let sleep          = QuickAction(key: "sleep",          label: "Sleep",          symbol: "moon.fill")
    static let settings       = QuickAction(key: "settings",       label: "Settings",       symbol: "gearshape.fill")

    func execute() {
        let audio = AudioManager.shared
        switch key {
        case "none": return
        case "mic_mute":     audio.toggleInputMute()
        case "screenshot":   takeScreenshot()
        case "copy":         sendKey(8, modifiers: [.command])          // C
        case "paste":        sendKey(9, modifiers: [.command])          // V
        case "select_all":   sendKey(0, modifiers: [.command])          // A
        case "undo":         sendKey(6, modifiers: [.command])          // Z
        case "redo":         sendKey(6, modifiers: [.command, .shift])  // Shift+Z
        case "lock_screen":  lockScreen()
        case "show_desktop": sendKey(4, modifiers: [.command])          // H
        case "minimize_all": sendKey(46, modifiers: [.command, .option]) // M
        case "restore_windows": sendKey(46, modifiers: [.command, .option]) // toggle
        case "switch_window": sendKey(48, modifiers: [.command])        // Tab
        case "task_view":    sendKey(126, modifiers: [.control])        // Up arrow
        case "notifications": sendKey(45, modifiers: [.command, .option]) // N
        case "record_screen": sendKey(23, modifiers: [.command, .shift]) // 5
        case "play_pause":   sendMediaKey(Int32(NX_KEYTYPE_PLAY))
        case "next_track":   sendMediaKey(Int32(NX_KEYTYPE_NEXT))
        case "prev_track":   sendMediaKey(Int32(NX_KEYTYPE_PREVIOUS))
        case "volume_up":    audio.adjustOutputVolume(by: 0.05)
        case "volume_down":  audio.adjustOutputVolume(by: -0.05)
        case "volume_mute":  audio.setOutputMute(!audio.getOutputMute())
        case "sleep":        sleepSystem()
        case "settings":     NotificationCenter.default.post(name: .openSettings, object: nil)
        default:
            if key.hasPrefix(QuickAction.shortcutPrefix) {
                let shortcutName = String(key.dropFirst(QuickAction.shortcutPrefix.count))
                ShortcutManager.shared.runShortcutAsync(name: shortcutName) { result in
                    if case .failure(let error) = result {
                        print("Shortcut failed: \(error)")
                    }
                }
            }
            return
        }
    }

    /// Converts AppKit modifier flags into CoreGraphics event flags.
    private func cgFlags(from modifiers: [NSEvent.ModifierFlags]) -> CGEventFlags {
        var flags: CGEventFlags = []
        for modifier in modifiers {
            if modifier.contains(.command) { flags.insert(.maskCommand) }
            if modifier.contains(.shift) { flags.insert(.maskShift) }
            if modifier.contains(.option) { flags.insert(.maskAlternate) }
            if modifier.contains(.control) { flags.insert(.maskControl) }
        }
        return flags
    }

    /// Posts a synthesized keyboard shortcut for the given virtual key code.
    private func sendKey(_ keyCode: CGKeyCode, modifiers: [NSEvent.ModifierFlags]) {
        guard let src = CGEventSource(stateID: .hidSystemState),
              let down = CGEvent(keyboardEventSource: src, virtualKey: keyCode, keyDown: true),
              let up = CGEvent(keyboardEventSource: src, virtualKey: keyCode, keyDown: false) else {
            return
        }
        let flags = cgFlags(from: modifiers)
        down.flags = flags
        up.flags = flags
        down.post(tap: .cghidEventTap)
        up.post(tap: .cghidEventTap)
    }

    private func sendMediaKey(_ key: Int32) {
        let keyCode = Int((key << 16) | (0xA << 8))
        let upCode = Int((key << 16) | (0xB << 8))
        if let down = NSEvent.otherEvent(with: .systemDefined,
                                         location: .zero,
                                         modifierFlags: [],
                                         timestamp: 0,
                                         windowNumber: 0,
                                         context: nil,
                                         subtype: 8,
                                         data1: keyCode,
                                         data2: -1)?.cgEvent {
            down.post(tap: .cghidEventTap)
        }
        if let up = NSEvent.otherEvent(with: .systemDefined,
                                       location: .zero,
                                       modifierFlags: [],
                                       timestamp: 0,
                                       windowNumber: 0,
                                       context: nil,
                                       subtype: 8,
                                       data1: upCode,
                                       data2: -1)?.cgEvent {
            up.post(tap: .cghidEventTap)
        }
    }

    // Mic mute now handled by AudioManager.shared.toggleInputMute()

    private func takeScreenshot() {
        sendKey(21, modifiers: [.command, .shift]) // number 4 key
    }

    private func lockScreen() {
        let script = "osascript -e 'tell application \"System Events\" to key code 12 using {control down, command down}'"
        _ = Process.launchedProcess(launchPath: "/bin/bash", arguments: ["-c", script])
    }

    private func sleepSystem() {
        let script = "pmset sleepnow"
        _ = Process.launchedProcess(launchPath: "/bin/bash", arguments: ["-c", script])
    }
}

extension Notification.Name {
    static let openSettings = Notification.Name("SideSlideMac.openSettings")
}

// MARK: - App Delegate

final class AppDelegate: NSObject, NSApplicationDelegate {
    var statusItem: NSStatusItem!
    var gestureManager: GestureManager!
    var settingsWindow: NSWindow?
    var config: AppConfig = ConfigStore.shared.load()

    func applicationDidFinishLaunching(_ notification: Notification) {
        setupMenuBar()
        // Initialize brightness manager early to detect displays
        _ = BrightnessManager.shared
        // Apply saved brightness overrides
        BrightnessManager.shared.applyOverrides(config.displayBrightnessOverrides)
        // Apply haptic feedback setting
        HapticFeedbackManager.shared.setEnabled(config.hapticFeedbackEnabled)
        
        gestureManager = GestureManager(config: config)
        gestureManager.start()

        NotificationCenter.default.addObserver(forName: .openSettings, object: nil, queue: .main) { _ in
            self.showSettings()
        }

        // Listen for display configuration changes
        NotificationCenter.default.addObserver(forName: NSApplication.didChangeScreenParametersNotification, object: nil, queue: .main) { _ in
            BrightnessManager.shared.refreshDisplays()
            // Re-apply overrides after refresh
            BrightnessManager.shared.applyOverrides(self.config.displayBrightnessOverrides)
        }

        // Global hotkey: Cmd+Option+S opens Settings
        NSEvent.addGlobalMonitorForEvents(matching: .keyDown) { [weak self] event in
            if event.modifierFlags.contains([.command, .option]) && event.keyCode == 1 { // 'S' key = 1
                self?.showSettings()
            }
        }
    }

    func applicationWillTerminate(_ notification: Notification) {
        gestureManager?.stop()
    }

    private func setupMenuBar() {
        statusItem = NSStatusBar.system.statusItem(withLength: NSStatusItem.variableLength)
        if let button = statusItem.button {
            button.image = NSImage(systemSymbolName: "touchpad.fill", accessibilityDescription: "SideSlide")
            button.image?.isTemplate = true
        }
        let menu = NSMenu()
        menu.addItem(NSMenuItem(title: "SideSlide", action: nil, keyEquivalent: ""))
        menu.addItem(NSMenuItem.separator())
        let settingsItem = NSMenuItem(title: "Settings…", action: #selector(showSettings), keyEquivalent: ",")
        settingsItem.target = self
        menu.addItem(settingsItem)
        let enabledItem = NSMenuItem(title: "Enabled", action: #selector(toggleEnabled), keyEquivalent: "e")
        enabledItem.target = self
        enabledItem.state = config.enabled ? .on : .off
        menu.addItem(enabledItem)
        menu.addItem(NSMenuItem.separator())
        menu.addItem(NSMenuItem(title: "Quit", action: #selector(NSApplication.terminate(_:)), keyEquivalent: "q"))
        statusItem.menu = menu
    }

    @objc func showSettings() {
        if settingsWindow == nil {
            let vc = SettingsViewController(config: config) { newConfig in
                self.config = newConfig
                ConfigStore.shared.save(newConfig)
                self.gestureManager.updateConfig(newConfig)
                self.updateMenuState()
            }
            let window = NSWindow(
                contentRect: NSRect(x: 0, y: 0, width: 520, height: 680),
                styleMask: [.titled, .closable, .miniaturizable],
                backing: .buffered,
                defer: false
            )
            window.center()
            window.title = "SideSlide Settings"
            window.contentViewController = vc
            window.isReleasedWhenClosed = false
            settingsWindow = window
        }
        settingsWindow?.makeKeyAndOrderFront(nil)
        NSApp.activate(ignoringOtherApps: true)
    }

    @objc func toggleEnabled(_ sender: NSMenuItem) {
        config.enabled.toggle()
        sender.state = config.enabled ? .on : .off
        ConfigStore.shared.save(config)
        gestureManager.updateConfig(config)
    }

    private func updateMenuState() {
        if let item = statusItem.menu?.item(withTitle: "Enabled") {
            item.state = config.enabled ? .on : .off
        }
    }
}