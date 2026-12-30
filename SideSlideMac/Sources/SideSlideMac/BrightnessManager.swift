import Foundation
import IOKit
import IOKit.graphics

// MonitorControl is an optional dependency for DDC/CI external display support.
// If not available, only built-in displays (via IOKit) will be supported.
#if canImport(MonitorControl)
import MonitorControl
#endif

// MARK: - Brightness Manager

/// Unified brightness control for both built-in (IOKit) and external (DDC/CI via MonitorControl) displays.
final class BrightnessManager {
    static let shared = BrightnessManager()

    private(set) var builtInDisplays: [BuiltInDisplay] = []
    private(set) var externalDisplays: [ExternalDisplay] = []
    private var allDisplays: [AnyDisplay] = []

    private init() {
        refreshDisplays()
    }

    /// Re-scan for connected displays.
    func refreshDisplays() {
        builtInDisplays = enumerateBuiltInDisplays()
        externalDisplays = enumerateExternalDisplays()
        allDisplays = builtInDisplays.map { $0 as AnyDisplay } + externalDisplays.map { $0 as AnyDisplay }
        print("BrightnessManager: found \(builtInDisplays.count) built-in, \(externalDisplays.count) external display(s)")
    }

    /// Get current brightness of the primary display (0.0–1.0).
    func getBrightness() -> Double {
        guard let primary = allDisplays.first else { return 0.5 }
        return primary.getBrightness()
    }

    /// Set brightness on all displays (0.0–1.0).
    func setBrightness(_ value: Double) {
        let clamped = max(0.0, min(1.0, value))
        for display in allDisplays {
            display.setBrightness(clamped)
        }
    }

    /// Adjust brightness by delta (-1.0 to 1.0).
    func adjustBrightness(by delta: Double) {
        let current = getBrightness()
        let newValue = max(0.0, min(1.0, current + delta))
        setBrightness(newValue)
    }

    // MARK: - Built-in Display (IOKit / IODisplay)

    private func enumerateBuiltInDisplays() -> [BuiltInDisplay] {
        var displays: [BuiltInDisplay] = []

        // Get all display services matching "IODisplayConnect"
        let serviceMatch = IOServiceMatching("IODisplayConnect")
        var iterator: io_iterator_t = 0
        let kr = IOServiceGetMatchingServices(kIOMainPortDefault, serviceMatch, &iterator)
        guard kr == KERN_SUCCESS else { return displays }

        var service = IOIteratorNext(iterator)
        while service != 0 {
            defer { IOObjectRelease(service) }

            // Check if this is a built-in display (has "IODisplayParameters" with "brightness")
            var props: Unmanaged<CFMutableDictionary>?
            if IORegistryEntryCreateCFProperties(service, &props, kCFAllocatorDefault, 0) == KERN_SUCCESS,
               let dict = props?.takeRetainedValue() as? [String: Any] {

                // Built-in displays typically have "IODisplayParameters" with brightness key
                if dict["IODisplayParameters"] != nil || dict["brightness"] != nil {
                    if let display = BuiltInDisplay(service: service, properties: dict) {
                        displays.append(display)
                    }
                }
            }

            service = IOIteratorNext(iterator)
        }
        IOObjectRelease(iterator)

        return displays
    }

    private func enumerateExternalDisplays() -> [ExternalDisplay] {
        #if canImport(MonitorControl)
        // Use MonitorControl's DisplayManager to find DDC-capable displays
        let mcDisplays = DisplayManager.shared.displays
        return mcDisplays.compactMap { mcDisplay in
            ExternalDisplay(display: mcDisplay)
        }
        #else
        // MonitorControl not available - external display brightness not supported
        return []
        #endif
    }
}

// MARK: - Display Protocols

protocol AnyDisplay {
    func getBrightness() -> Double
    func setBrightness(_ value: Double)
    var name: String { get }
    var isBuiltIn: Bool { get }
}

extension AnyDisplay {
    var isBuiltIn: Bool { false }
}

// MARK: - Built-in Display (IOKit)

final class BuiltInDisplay: AnyDisplay {
    let service: io_service_t
    let name: String
    let isBuiltIn = true
    private var brightnessKey: String = "brightness"

    init?(service: io_service_t, properties: [String: Any]) {
        self.service = service

        // Extract display name
        self.name = (properties["IODisplayParameters"] as? [String: Any])?["IODisplayName"] as? String
            ?? (properties["IODisplayName"] as? String)
            ?? "Built-in Display"

        // Retain the service
        IOObjectRetain(service)
    }

    deinit {
        IOObjectRelease(service)
    }

    func getBrightness() -> Double {
        var brightness: Float = 0.5
        let kr = IODisplayGetFloatParameter(service, IOOptionBits(kIODisplayNoOptionalParameters), brightnessKey as CFString, &brightness)
        return kr == KERN_SUCCESS ? Double(brightness) : 0.5
    }

    func setBrightness(_ value: Double) {
        let floatValue = Float(max(0.0, min(1.0, value)))
        _ = IODisplaySetFloatParameter(service, IOOptionBits(kIODisplayNoOptionalParameters), brightnessKey as CFString, floatValue)
    }
}

// MARK: - External Display (MonitorControl / DDC)

#if canImport(MonitorControl)
final class ExternalDisplay: AnyDisplay {
    let display: Display
    let name: String
    let isBuiltIn = false

    init?(display: Display) {
        self.display = display
        self.name = display.name ?? "External Display"

        // Verify DDC brightness is supported
        guard display.supportsDDC else { return nil }
    }

    func getBrightness() -> Double {
        // MonitorControl's Display has a brightness property (0-100)
        return Double(display.brightness.uint8Value) / 100.0
    }

    func setBrightness(_ value: Double) {
        let uint8Value = UInt8(max(0, min(100, Int(value * 100))))
        display.brightness = uint8Value.ns
    }
}
#else
// Fallback when MonitorControl is not available
final class ExternalDisplay: AnyDisplay {
    let name: String = "External Display (DDC unavailable)"
    let isBuiltIn = false

    init?(display: Any) { return nil } // Never create

    func getBrightness() -> Double { return 0.5 }
    func setBrightness(_ value: Double) { }
}
#endif

// MARK: - Helpers

private extension UInt8 {
    var ns: NSNumber { NSNumber(value: self) }
}