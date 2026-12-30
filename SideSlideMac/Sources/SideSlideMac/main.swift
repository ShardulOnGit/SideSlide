import Cocoa

// SideSlideMac — menu-bar touchpad gesture utility for macOS
// Mirrors the Windows SideSlide behaviour: edge swipes control volume/brightness,
// top-strip swipe opens a quick-action picker.

let app = NSApplication.shared
let delegate = AppDelegate()
app.delegate = delegate
app.setActivationPolicy(.accessory) // menu-bar only, no dock icon
_ = NSApplicationMain(CommandLine.argc, CommandLine.unsafeArgv)