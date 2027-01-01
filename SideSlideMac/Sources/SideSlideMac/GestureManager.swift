import Cocoa
import CoreGraphics

// MARK: - Gesture Manager

final class GestureManager {
    // CGEvent scroll phase values from CGEventTypes.h (not all are imported into Swift).
    private enum ScrollPhase {
        static let began: Int64 = 1
        static let changed: Int64 = 2
        static let ended: Int64 = 4
        static let cancelled: Int64 = 8
    }

    private var eventTap: CFMachPort?
    private var runLoopSource: CFRunLoopSource?
    private var config: AppConfig
    private var lastTouchTime: CFTimeInterval = 0
    private var lastTouchPoint: CGPoint = .zero
    private var activeGesture: ActiveGesture?
    private var pickerWindow: PickerWindow?
    private var osdWindow: OSDWindow?
    private let haptics = HapticFeedbackManager.shared

    init(config: AppConfig) {
        self.config = config
    }

    func updateConfig(_ newConfig: AppConfig) {
        config = newConfig
        // Apply brightness overrides from config
        BrightnessManager.shared.applyOverrides(newConfig.displayBrightnessOverrides)
        // Apply haptic feedback setting
        HapticFeedbackManager.shared.setEnabled(newConfig.hapticFeedbackEnabled)
    }

    func start() {
        // Trackpad two-finger scrolls are delivered as scrollWheel events with
        // CGEventField.scrollWheelEventScrollPhase (began/changed/ended).
        let mask = CGEventMask(1 << CGEventType.scrollWheel.rawValue)

        eventTap = CGEvent.tapCreate(
            tap: .cgSessionEventTap,
            place: .headInsertEventTap,
            options: .defaultTap,
            eventsOfInterest: mask,
            callback: { _, type, event, refcon in
                let manager = Unmanaged<GestureManager>.fromOpaque(refcon!).takeUnretainedValue()
                return manager.handleEvent(type: type, event: event)
            },
            userInfo: Unmanaged.passUnretained(self).toOpaque()
        )

        guard let tap = eventTap else {
            print("Failed to create event tap (needs Accessibility permission)")
            return
        }

        runLoopSource = CFMachPortCreateRunLoopSource(kCFAllocatorDefault, tap, 0)
        CFRunLoopAddSource(CFRunLoopGetCurrent(), runLoopSource, .commonModes)
        CGEvent.tapEnable(tap: tap, enable: true)
        print("GestureManager started")
    }

    func stop() {
        if let tap = eventTap {
            CGEvent.tapEnable(tap: tap, enable: false)
            if let source = runLoopSource {
                CFRunLoopRemoveSource(CFRunLoopGetCurrent(), source, .commonModes)
            }
            eventTap = nil
            runLoopSource = nil
        }
    }

    private func handleEvent(type: CGEventType, event: CGEvent) -> Unmanaged<CGEvent>? {
        guard config.enabled else { return Unmanaged.passUnretained(event) }

        if type == .scrollWheel {
            handleScrollWheel(event)
        }
        return Unmanaged.passUnretained(event)
    }

    private func handleScrollWheel(_ event: CGEvent) {
        // Only finger-driven scroll phases are treated as gestures; momentum
        // events (after fingers are lifted) are ignored.
        let phase = event.getIntegerValueField(.scrollWheelEventScrollPhase)
        let dx = event.getDoubleValueField(.scrollWheelEventDeltaAxis1)
        let dy = event.getDoubleValueField(.scrollWheelEventDeltaAxis2)
        let point = event.location

        if phase == ScrollPhase.began {
            startGesture(at: point)
        } else if phase == ScrollPhase.changed {
            updateGesturePosition(point)
            updateGesture(deltaX: dx, deltaY: dy)
        } else if phase == ScrollPhase.ended || phase == ScrollPhase.cancelled {
            endGesture()
        }
    }

    private func startGesture(at point: CGPoint) {
        let screen = NSScreen.main ?? NSScreen.screens.first
        let screenWidth = screen?.frame.width ?? 1920
        let screenHeight = screen?.frame.height ?? 1080
        // CGEvent locations use global display coordinates: origin at the
        // top-left of the main display, with y increasing downward.

        // Determine zone: left edge, right edge, or top strip.
        // Gesture zone size (0.5x-2.0x) scales edge width and start distance together.
        let zoneScale = min(2.0, max(0.5, config.gestureZoneSize))
        let effectiveEdgeWidth = min(0.5, max(0.01, config.edgeWidth * zoneScale))
        let effectiveActivation = min(0.16, max(0.005, config.activationDistance * zoneScale))
        let edgeThreshold = screenWidth * effectiveEdgeWidth
        let topThreshold = screenHeight * 0.05 // top 5%

        var zone: Zone = .none
        if point.x < edgeThreshold {
            // Left edge: default = brightness, swapped = volume
            zone = config.swapSides ? .left : .right
        } else if point.x > screenWidth - edgeThreshold {
            // Right edge: default = volume, swapped = brightness
            zone = config.swapSides ? .right : .left
        } else if point.y < topThreshold && config.topActionsEnabled {
            zone = .top
        }

        guard zone != .none else { return }

        activeGesture = ActiveGesture(
            zone: zone,
            startPoint: point,
            currentPoint: point,
            startTime: CACurrentMediaTime(),
            activationDistance: Double(screenHeight) * effectiveActivation
        )

        // Haptic feedback: gesture zone detected
        haptics.gestureZoneDetected()

        if zone == .top {
            showPicker(at: point)
        }
    }

    private func updateGesturePosition(_ point: CGPoint) {
        guard var g = activeGesture else { return }
        g.currentPoint = point
        activeGesture = g
    }

    private func updateGesture(deltaX: Double, deltaY: Double) {
        guard var g = activeGesture else { return }

        let dx = Double(g.currentPoint.x - g.startPoint.x)
        let dy = Double(g.currentPoint.y - g.startPoint.y)
        let distance = hypot(dx, dy)
        if !g.activated && distance < g.activationDistance {
            return
        }

        // Haptic feedback: gesture activated (first time crossing threshold)
        let wasActivated = g.activated
        g.activated = true
        if !wasActivated {
            haptics.gestureActivated()
        }

        let sensitivity = config.sensitivity * (config.adaptiveFine ? 0.6 : 1.0) // simplified

        switch g.zone {
        case .left:
            // Volume control (vertical) — right edge by default
            let delta = -deltaY * sensitivity * 0.5
            adjustVolume(by: delta)
        case .right:
            // Brightness control (vertical) — left edge by default
            let delta = -deltaY * sensitivity * 0.5
            adjustBrightness(by: delta)
        case .top:
            // Horizontal swipe for picker navigation
            // Handled by picker window
            break
        case .none:
            break
        }
    }

    private func endGesture() {
        guard let g = activeGesture else { return }

        // Haptic feedback: gesture cancelled/completed
        haptics.gestureCancelled()

        if g.zone == .top {
            hidePicker()
        }
        activeGesture = nil
    }

    private func showPicker(at point: CGPoint) {
        pickerWindow = PickerWindow(config: config, actions: config.topActions.compactMap(QuickAction.find))
        pickerWindow?.show(at: point)
    }

    private func hidePicker() {
        if let selected = pickerWindow?.selectedAction {
            selected.execute()
        }
        pickerWindow?.close()
        pickerWindow = nil
    }

    // MARK: - System Controls

    private func adjustVolume(by delta: Double) {
        let audio = AudioManager.shared
        audio.adjustOutputVolume(by: delta)
        let value = audio.getOutputVolume()
        showOSD("Volume", value: value)
    }

    private func adjustBrightness(by delta: Double) {
        BrightnessManager.shared.adjustBrightness(by: delta)
        let value = BrightnessManager.shared.getBrightness()
        showOSD("Brightness", value: value)
    }

    private func showOSD(_ label: String, value: Double) {
        osdWindow?.close()
        osdWindow = OSDWindow(label: label, value: value, duration: config.osdDurationMs, atTop: config.osdAtTop)
        osdWindow?.show()
    }
}

// MARK: - Supporting Types

enum Zone { case left, right, top, none }

struct ActiveGesture {
    let zone: Zone
    let startPoint: CGPoint
    var currentPoint: CGPoint
    let startTime: CFTimeInterval
    let activationDistance: Double
    var activated: Bool = false
}
