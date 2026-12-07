import Foundation

@main
struct OnlineDownloadStateTests {
    static func main() {
        let suite = UUID().uuidString
        let defaults = UserDefaults(suiteName: suite)!
        defer { defaults.removePersistentDomain(forName: suite) }
        defaults.set("previous-game", forKey: "hub.pendingInstall")

        var state = OnlineDownloadState(defaults: defaults)
        precondition(state.pendingIDs == ["previous-game"])
        precondition(state.canStart)

        state.start("bg0")
        precondition(!state.canStart && state.activeID == "bg0")
        state.stop()
        precondition(state.canStart && state.activeID == nil)

        var restored = OnlineDownloadState(defaults: defaults)
        precondition(restored.canStart && restored.pendingIDs == ["previous-game", "bg0"])
        restored.start("previous-game")
        restored.removePending("previous-game")
        precondition(!restored.canStart)
        restored.stop()
        precondition(OnlineDownloadState(defaults: defaults).pendingIDs == ["bg0"])
        print("Online download state regressions passed")
    }
}
