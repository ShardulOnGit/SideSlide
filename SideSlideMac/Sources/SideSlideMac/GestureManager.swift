import Cocoa
import CoreGraphics

// MARK: - Gesture Manager

final class GestureManager {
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
        let mask = (1 << CGEventType.touchpadGesture.rawValue) |
                   (1 << CGEventType.scrollWheel.rawValue) |
                   (1 << CGEventType.leftMouseDown.rawValue) |
                   (1 << CGEventType.leftMouseUp.rawValue) |
                   (1 << CGEventType.rightMouseDown.rawValue) |
                   (1 << CGEventType.rightMouseUp.rawValue) |
                   (1 << CGEventType.mouseMoved.rawValue)

        eventTap = CGEvent.tapCreate(
            tap: .cgSessionEventTap,
            place: .headInsertEventTap,
            options: .defaultTap,
            eventsOfInterest: CGEventMask(mask),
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
            CFRunLoopRemoveSource(CFRunLoopGetCurrent(), runLoopSource, .commonModes)
            eventTap = nil
            runLoopSource = nil
        }
    }

    private func handleEvent(type: CGEventType, event: CGEvent) -> Unmanaged<CGEvent>? {
        guard config.enabled else { return Unmanaged.passRetained(event) }

        switch type {
        case .touchpadGesture:
            handleTouchpadGesture(event)
        case .scrollWheel:
            handleScrollWheel(event)
        case .leftMouseDown, .rightMouseDown:
            lastTouchPoint = event.location
            lastTouchTime = CACurrentMediaTime()
        case .leftMouseUp, .rightMouseUp:
            endGesture()
        case .mouseMoved:
            updateGesturePosition(event.location)
        default:
            break
        }
        return Unmanaged.passRetained(event)
    }

    private func handleTouchpadGesture(_ event: CGEvent) {
        let phase = event.getIntegerValueField(.gesturePhase)
        let dx = event.getDoubleValueField(.scrollWheelEventDeltaAxis1)
        let dy = event.getDoubleValueField(.scrollWheelEventDeltaAxis2)

        if phase == kCGEventGesturePhaseBegan {
            startGesture(at: event.location)
        } else if phase == kCGEventGesturePhaseEnded || phase == kCGEventGesturePhaseCancelled {
            endGesture()
        } else if phase == kCGEventGesturePhaseUpdated {
            updateGesture(deltaX: dx, deltaY: dy)
        }
    }

    private func handleScrollWheel(_ event: CGEvent) {
        // Two-finger scroll on trackpad also comes as scrollWheel with momentum phase
        let phase = event.getIntegerValueField(.scrollWheelEventMomentumPhase)
        let dy = event.getDoubleValueField(.scrollWheelEventDeltaAxis2)

        if phase == kCGScrollWheelEventMomentumPhaseBegan {
            startGesture(at: event.location)
        } else if phase == kCGScrollWheelEventMomentumPhaseEnded || phase == kCGScrollWheelEventMomentumPhaseCancelled {
            endGesture()
        } else if phase == kCGScrollWheelEventMomentumPhaseNone {
            // Continuous scroll - treat as gesture update if we have active gesture
            if activeGesture != nil {
                updateGesture(deltaX: 0, deltaY: dy)
            }
        }
    }

    private func startGesture(at point: CGPoint) {
        let screenWidth = NSScreen.main?.frame.width ?? 1920
        let screenHeight = NSScreen.main?.frame.height ?? 1080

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
        } else if point.y > screenHeight - topThreshold && config.topActionsEnabled {
            zone = .top
        }

        guard zone != .none else { return }

        activeGesture = ActiveGesture(
            zone: zone,
            startPoint: point,
            startTime: CACurrentMediaTime(),
            activationDistance: screenHeight * effectiveActivation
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

        let distance = hypot(g.currentPoint.x - g.startPoint.x, g.currentPoint.y - g.startPoint.y)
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