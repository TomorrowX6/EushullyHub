import Foundation

#if os(iOS)
import UIKit

/// Keeps the screen awake while a game is running.
///
/// Uses `UIApplication.shared.isIdleTimerDisabled` during gameplay (default ON)
/// and always restores it to `false` on game exit or app backgrounding.
enum HubScreenAwake {
    static let storageKey = "hub.keepScreenOn"

    /// Defaults to `true` when the user has not explicitly configured it.
    static var isEnabled: Bool {
        guard UserDefaults.standard.object(forKey: storageKey) != nil else { return true }
        return UserDefaults.standard.bool(forKey: storageKey)
    }

    @MainActor
    static func beginGame() {
        UIApplication.shared.isIdleTimerDisabled = isEnabled
    }

    @MainActor
    static func apply(_ enabled: Bool) {
        UserDefaults.standard.set(enabled, forKey: storageKey)
        UIApplication.shared.isIdleTimerDisabled = enabled
    }

    @MainActor
    static func endGame() {
        UIApplication.shared.isIdleTimerDisabled = false
    }

    @MainActor
    static func handleBackground() {
        UIApplication.shared.isIdleTimerDisabled = false
    }

    @MainActor
    static func handleForeground(inGame: Bool) {
        UIApplication.shared.isIdleTimerDisabled = inGame && isEnabled
    }
}
#endif
