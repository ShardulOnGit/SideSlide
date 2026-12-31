import Foundation
import AppKit

// MARK: - Haptic Feedback Manager

/// Manages haptic feedback for trackpad gestures using NSHapticFeedbackPerformer.
/// Provides tactile feedback for gesture recognition events.
final class HapticFeedbackManager {
    static let shared = HapticFeedbackManager()

    private var performer: NSHapticFeedbackPerformer?
    private var enabled = true

    private init() {
        // Get the haptic feedback performer from the main window
        // We'll try to get it from the key window when needed
    }

    /// Enable or disable haptic feedback
    func setEnabled(_ enabled: Bool) {
        self.enabled = enabled
    }

    /// Perform haptic feedback for a specific pattern
    func performFeedback(_ pattern: NSHapticFeedbackManager.FeedbackPattern, performanceTime: NSHapticFeedbackManager.PerformanceTime = .default) {
        guard enabled else { return }

        // Try to get performer from key window
        if let window = NSApp.keyWindow, let performer = window.contentView?.hapticFeedbackPerformer {
            performer.perform(pattern, performanceTime: performanceTime)
        } else if let window = NSApp.mainWindow, let performer = window.contentView?.hapticFeedbackPerformer {
            performer.perform(pattern, performanceTime: performanceTime)
        } else {
            // Fallback: use the first available window
            for window in NSApp.windows {
                if let performer = window.contentView?.hapticFeedbackPerformer {
                    performer.perform(pattern, performanceTime: performanceTime)
                    break
                }
            }
        }
    }

    // MARK: - Convenience methods for specific gesture events

    /// Light feedback when gesture zone is first detected
    func gestureZoneDetected() {
        performFeedback(.generic, performanceTime: .default)
    }

    /// Stronger feedback when gesture activates (passes activation distance)
    func gestureActivated() {
        performFeedback(.alignment, performanceTime: .default)
    }

    /// Light feedback when picker selection changes
    func pickerSelectionChanged() {
        performFeedback(.levelChange, performanceTime: .default)
    }

    /// Feedback when action is committed
    func actionCommitted() {
        performFeedback(.generic, performanceTime: .now)
    }

    /// Feedback when gesture is cancelled
    func gestureCancelled() {
        performFeedback(.generic, performanceTime: .default)
    }
}

// MARK: - NSHapticFeedbackManager extension for convenience

extension NSHapticFeedbackManager {
    /// Feedback patterns available on macOS
    enum FeedbackPattern {
        case generic        // Generic light tap
        case alignment      // Alignment/snap feedback (stronger)
        case levelChange    // Level/step change (medium)
        case selection      // Selection change
        
        var nsPattern: NSHapticFeedbackManager.FeedbackPattern {
            switch self {
            case .generic: return .generic
            case .alignment: return .alignment
            case .levelChange: return .levelChange
            case .selection: return .selection
            }
        }
    }

    enum PerformanceTime {
        case `default`
        case now
        case drawCycle

        var nsTime: NSHapticFeedbackManager.PerformanceTime {
            switch self {
            case .default: return .default
            case .now: return .now
            case .drawCycle: return .drawCycle
            }
        }
    }
}