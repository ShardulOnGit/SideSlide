import Foundation
import AppKit

// MARK: - Haptic Feedback Manager

/// Manages haptic feedback for trackpad gestures using NSHapticFeedbackManager.
/// Provides tactile feedback for gesture recognition events.
final class HapticFeedbackManager {
    static let shared = HapticFeedbackManager()

    private var enabled = true

    private init() {}

    /// Enable or disable haptic feedback
    func setEnabled(_ enabled: Bool) {
        self.enabled = enabled
    }

    /// Perform haptic feedback for a specific pattern
    func performFeedback(_ pattern: NSHapticFeedbackManager.FeedbackPattern,
                         performanceTime: NSHapticFeedbackManager.PerformanceTime = .default) {
        guard enabled else { return }
        NSHapticFeedbackManager.defaultPerformer.perform(pattern, performanceTime: performanceTime)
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
