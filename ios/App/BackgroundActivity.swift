import Foundation
#if os(iOS)
import BackgroundTasks
import UIKit
import UserNotifications
#endif

/// Tracks active transfer/import tasks so tools like cache cleaning avoid deleting in-use staging folders.
enum HubTransferActivity {
    private final class Counter: @unchecked Sendable {
        private let lock = NSLock()
        private var count = 0

        var isActive: Bool {
            lock.lock()
            defer { lock.unlock() }
            return count > 0
        }

        func increment() {
            lock.lock()
            count += 1
            lock.unlock()
        }

        func decrement() {
            lock.lock()
            count = max(0, count - 1)
            lock.unlock()
        }
    }

    private static let counter = Counter()

    static var isActive: Bool { counter.isActive }

    fileprivate static func increment() { counter.increment() }

    fileprivate static func decrement() { counter.decrement() }
}

/// Keeps a user-started download, extraction, or sync running briefly after leaving the foreground.
/// On iOS 26+, also registers a continued processing task when supported by the SDK;
/// on iOS 15-25, uses `UIApplication.beginBackgroundTask` and cleanly triggers `onExpire` if time runs out.
final class BackgroundActivity: @unchecked Sendable {
    enum Outcome: Sendable {
        case succeeded
        case failed(String)
        case paused
    }

    static let taskPrefix = "io.github.eushullyhub.download."

    private let title: String
    private let onExpire: @Sendable () -> Void
    private let lock = NSLock()
    private var ended = false
    private var didExpire = false
    private var resumable = false
    private var fraction: Double?
    private var detail = ""
    private var lastPush = Date.distantPast
#if os(iOS)
    private var legacyTask = UIBackgroundTaskIdentifier.invalid
    private var continuedTask: AnyObject?
#endif

    var expired: Bool {
        lock.lock()
        defer { lock.unlock() }
        return didExpire
    }

    var autoResumes: Bool {
        lock.lock()
        defer { lock.unlock() }
        return didExpire && resumable
    }

    init(title: String, onExpire: @escaping @Sendable () -> Void = {}) {
        self.title = title
        self.onExpire = onExpire
        HubTransferActivity.increment()
#if os(iOS)
        Task { @MainActor [weak self] in
            self?.beginOnMain()
        }
#endif
    }

    deinit {
        lock.lock()
        let needsDecrement = !ended
        ended = true
        lock.unlock()
        if needsDecrement {
            HubTransferActivity.decrement()
        }
    }

    func update(fraction: Double?, detail: String = "") {
        lock.lock()
        if let fraction {
            self.fraction = min(1, max(0, fraction))
        }
        self.detail = detail.split(separator: "\n").first.map(String.init) ?? ""
        let now = Date()
        let shouldPush = !ended && now.timeIntervalSince(lastPush) >= 0.5
        if shouldPush {
            lastPush = now
        }
        lock.unlock()
#if os(iOS)
        if shouldPush {
            Task { @MainActor [weak self] in
                self?.pushProgressOnMain()
            }
        }
#endif
    }

    func end(_ outcome: Outcome) {
        lock.lock()
        guard !ended else {
            lock.unlock()
            return
        }
        ended = true
        lock.unlock()
        HubTransferActivity.decrement()
#if os(iOS)
        Task { @MainActor [weak self] in
            self?.finishOnMain(outcome)
        }
#endif
    }

    private func expire(resumable: Bool) {
        lock.lock()
        guard !ended && !didExpire else {
            lock.unlock()
            return
        }
        didExpire = true
        self.resumable = resumable
        lock.unlock()
        onExpire()
    }

#if os(iOS)
    @MainActor
    private func beginOnMain() {
        lock.lock()
        let alreadyEnded = ended
        lock.unlock()
        guard !alreadyEnded else { return }

        let taskID = UIApplication.shared.beginBackgroundTask(withName: title) { [weak self] in
            guard let self else { return }
            self.lock.lock()
            let hasContinued = self.continuedTask != nil
            self.lock.unlock()
            if !hasContinued {
                self.expire(resumable: true)
            }
            Task { @MainActor [weak self] in
                self?.endLegacyTaskOnMain()
            }
        }
        lock.lock()
        if ended {
            lock.unlock()
            if taskID != .invalid {
                UIApplication.shared.endBackgroundTask(taskID)
            }
            return
        }
        legacyTask = taskID
        lock.unlock()
#if compiler(>=6.2)
        if #available(iOS 26.0, *) {
            submitContinuedTaskOnMain()
        }
#endif
        UNUserNotificationCenter.current().requestAuthorization(options: [.alert, .sound]) { _, _ in }
    }

#if compiler(>=6.2)
    @available(iOS 26.0, *)
    @MainActor
    private func submitContinuedTaskOnMain() {
        let identifier = Self.taskPrefix + UUID().uuidString
        let registered = BGTaskScheduler.shared.register(forTaskWithIdentifier: identifier, using: .main) { [weak self] task in
            guard let continued = task as? BGContinuedProcessingTask, let self else {
                task.setTaskCompleted(success: false)
                return
            }
            self.attachContinuedTask(continued)
        }
        guard registered else { return }
        let request = BGContinuedProcessingTaskRequest(
            identifier: identifier,
            title: title,
            subtitle: HubLanguage.text("Preparing download")
        )
        request.strategy = .fail
        try? BGTaskScheduler.shared.submit(request)
    }

    @available(iOS 26.0, *)
    private func attachContinuedTask(_ task: BGContinuedProcessingTask) {
        lock.lock()
        if ended {
            let didExpire = self.didExpire
            lock.unlock()
            task.setTaskCompleted(success: !didExpire)
            return
        }
        task.progress.totalUnitCount = 1000
        task.expirationHandler = { [weak self] in
            self?.expire(resumable: false)
        }
        continuedTask = task
        lock.unlock()
        Task { @MainActor [weak self] in
            self?.pushProgressOnMain()
        }
    }
#endif

    @MainActor
    private func pushProgressOnMain() {
#if compiler(>=6.2)
        guard #available(iOS 26.0, *) else { return }
        lock.lock()
        let task = continuedTask as? BGContinuedProcessingTask
        let currentFraction = fraction
        let currentDetail = detail
        let finished = ended
        lock.unlock()
        guard !finished, let task else { return }
        if let currentFraction {
            task.progress.completedUnitCount = Int64(currentFraction * 1000)
        }
        task.updateTitle(title, subtitle: currentDetail)
#endif
    }

    @MainActor
    private func finishOnMain(_ outcome: Outcome) {
        lock.lock()
        let continued = continuedTask
        continuedTask = nil
        lock.unlock()
#if compiler(>=6.2)
        if #available(iOS 26.0, *), let task = continued as? BGContinuedProcessingTask {
            let success: Bool
            if case .succeeded = outcome {
                task.progress.completedUnitCount = task.progress.totalUnitCount
                success = true
            } else {
                success = false
            }
            task.setTaskCompleted(success: success)
        }
#else
        _ = continued
#endif
        if UIApplication.shared.applicationState != .active {
            notify(outcome)
        }
        endLegacyTaskOnMain()
    }

    @MainActor
    private func endLegacyTaskOnMain() {
        lock.lock()
        let taskID = legacyTask
        legacyTask = .invalid
        lock.unlock()
        guard taskID != .invalid else { return }
        UIApplication.shared.endBackgroundTask(taskID)
    }

    private func notify(_ outcome: Outcome) {
        let content = UNMutableNotificationContent()
        switch outcome {
        case .succeeded:
            content.title = HubLanguage.text("Download completed")
            content.body = title
        case .failed(let message):
            content.title = HubLanguage.text("Download failed")
            content.body = "\(title)\n\(message)"
        case .paused:
            content.title = HubLanguage.text("Download paused")
            content.body = "\(title)\n\(HubLanguage.text("Return to EushullyHub to resume."))"
        }
        content.sound = .default
        let request = UNNotificationRequest(
            identifier: Self.taskPrefix + "result",
            content: content,
            trigger: nil
        )
        UNUserNotificationCenter.current().add(request)
    }
#endif
}
