import Foundation

struct OnlineDownloadState {
    private static let pendingKey = "hub.pendingInstall"
    private let defaults: UserDefaults
    private(set) var pendingIDs: Set<String>
    private(set) var activeID: String?

    init(defaults: UserDefaults = .standard) {
        self.defaults = defaults
        if let ids = defaults.stringArray(forKey: Self.pendingKey) {
            pendingIDs = Set(ids)
        } else if let legacyID = defaults.string(forKey: Self.pendingKey) {
            pendingIDs = [legacyID]
        } else {
            pendingIDs = []
        }
    }

    var canStart: Bool { activeID == nil }

    mutating func start(_ id: String) {
        activeID = id
        pendingIDs.insert(id)
        savePending()
    }

    mutating func stop() {
        activeID = nil
    }

    mutating func removePending(_ id: String) {
        pendingIDs.remove(id)
        savePending()
    }

    private func savePending() {
        defaults.set(pendingIDs.sorted(), forKey: Self.pendingKey)
    }
}
