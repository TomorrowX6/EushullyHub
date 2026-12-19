import CryptoKit
import SwiftUI
import UIKit

struct HubUpdateSheet: View {
    let release: UpdateCheck.ReleaseInfo
    @Environment(\.dismiss) private var dismiss
    @Environment(\.openURL) private var openURL
    @Environment(\.hubThemeRevision) private var themeRevision
    @StateObject private var downloader = HubUpdateIPADownloader()
    @State private var shareURL: URL?

    private var formattedSize: String? {
        guard release.ipaSize > 0 else { return nil }
        return ByteCountFormatter.string(fromByteCount: release.ipaSize, countStyle: .file)
    }

    private var cleanNotes: String {
        let trimmed = release.notes
            .replacingOccurrences(of: "\r\n", with: "\n")
            .trimmingCharacters(in: .whitespacesAndNewlines)
        if trimmed.count > 3200 {
            return String(trimmed.prefix(3200)) + "\n…"
        }
        return trimmed
    }

    var body: some View {
        let _ = themeRevision
        NavigationView {
            List {
                Section("Version information") {
                    HStack {
                        Text("Current version")
                        Spacer()
                        Text(UpdateCheck.currentVersionLabel).foregroundColor(HubTheme.secondary)
                    }
                    HStack {
                        Text("Latest version")
                        Spacer()
                        Text(release.tag)
                            .font(.body.weight(.semibold))
                            .foregroundColor(HubTheme.primary)
                    }
                    if let size = formattedSize {
                        HStack {
                            Text("Package size")
                            Spacer()
                            Text(size).foregroundColor(HubTheme.secondary)
                        }
                    }
                }.listRowBackground(HubTheme.surface)

                Section("Release notes") {
                    ReleaseNotesView(
                        notes: cleanNotes,
                        sectionTitle: HubLanguage.text("Release notes"),
                        fallback: HubLanguage.text("A new version is ready. Update through SideStore, AltStore, or by downloading the IPA package.")
                    )
                    .font(.footnote)
                    .foregroundColor(HubTheme.secondary)
                    .textSelection(.enabled)
                    .padding(.vertical, 4)
                }.listRowBackground(HubTheme.surface)

                Section {
                    Button { openURL(UpdateCheck.sideStoreURL) } label: {
                        Label("Update in SideStore", systemImage: "arrow.down.app")
                    }.disabled(downloader.isDownloading)

                    Button { openURL(UpdateCheck.altStoreURL) } label: {
                        Label("Update in AltStore", systemImage: "arrow.down.circle")
                    }.disabled(downloader.isDownloading)

                    if !release.ipaURLs.isEmpty {
                        if downloader.isDownloading {
                            VStack(alignment: .leading, spacing: 8) {
                                HStack {
                                    Text("Downloading IPA…").font(.subheadline.weight(.medium))
                                    Spacer()
                                    Button("Cancel", role: .cancel) { downloader.cancel() }
                                        .font(.subheadline)
                                }
                                if let fraction = downloader.fraction {
                                    ProgressView(value: fraction)
                                } else {
                                    ProgressView()
                                }
                                Text(downloader.detailText)
                                    .font(.caption)
                                    .foregroundColor(HubTheme.secondary)
                            }.padding(.vertical, 4)
                        } else {
                            Button {
                                downloader.download(release: release) { url in
                                    shareURL = url
                                }
                            } label: {
                                Label("Download and share IPA", systemImage: "square.and.arrow.down")
                            }
                        }
                    }

                    Link(destination: release.releaseURL) {
                        Label("View release page", systemImage: "safari")
                    }
                } header: {
                    Text("Update options")
                } footer: {
                    if let failure = downloader.failureMessage {
                        Text(failure).foregroundColor(.red)
                    } else {
                        Text("Use SideStore or AltStore for direct updates, or download the IPA to install with TrollStore, LiveContainer, or another signing tool.")
                    }
                }.listRowBackground(HubTheme.surface)
            }
            .listStyle(.insetGrouped).modifier(HubListStyle())
            .navigationTitle("Update available")
            .navigationBarTitleDisplayMode(.inline)
            .toolbar {
                ToolbarItem(placement: .confirmationAction) {
                    Button("Close") {
                        downloader.cancel()
                        dismiss()
                    }
                }
            }
            .sheet(isPresented: Binding(get: { shareURL != nil }, set: { if !$0 { shareURL = nil } })) {
                if let url = shareURL {
                    HubUpdateFileShareSheet(url: url).ignoresSafeArea()
                }
            }
        }
        .navigationViewStyle(.stack)
        .modifier(HubAppearanceModifier())
        .onDisappear { downloader.cancel() }
    }
}

private final class HubUpdateIPADownloader: NSObject, ObservableObject, URLSessionDownloadDelegate, @unchecked Sendable {
    @Published var isDownloading = false
    @Published var fraction: Double?
    @Published var detailText = ""
    @Published var failureMessage: String?

    private let lock = NSLock()
    private var session: URLSession?
    private var activeTask: URLSessionDownloadTask?
    private var remainingURLs: [URL] = []
    private var activeRelease: UpdateCheck.ReleaseInfo?
    private var completion: (@MainActor @Sendable (URL) -> Void)?
    private var activity: BackgroundActivity?
    private var cancelled = false

    @MainActor
    func download(release: UpdateCheck.ReleaseInfo, onComplete: @escaping @MainActor @Sendable (URL) -> Void) {
        lock.lock()
        let busy = activeTask != nil || session != nil
        lock.unlock()
        guard !busy, !isDownloading else { return }

        if let cached = cachedValidIPA(for: release) {
            onComplete(cached)
            return
        }
        lock.lock()
        cancelled = false
        activeRelease = release
        remainingURLs = release.ipaURLs
        completion = onComplete
        activity = BackgroundActivity(title: release.ipaName) { [weak self] in
            self?.cancel()
        }
        lock.unlock()

        failureMessage = nil
        fraction = release.ipaSize > 0 ? 0 : nil
        detailText = ""
        isDownloading = true
        startNextURL()
    }

    func cancel() {
        lock.lock()
        cancelled = true
        let task = activeTask
        let oldSession = session
        let bg = activity
        activeTask = nil
        session = nil
        activity = nil
        remainingURLs.removeAll()
        completion = nil
        lock.unlock()

        task?.cancel()
        oldSession?.invalidateAndCancel()
        bg?.end(.paused)
        Task { @MainActor [weak self] in
            self?.isDownloading = false
        }
    }

    private func updatesDir() -> URL {
        let caches = FileManager.default.urls(for: .cachesDirectory, in: .userDomainMask)[0]
        return caches.appendingPathComponent("app_updates", isDirectory: true)
    }

    private func destinationURL(for release: UpdateCheck.ReleaseInfo) -> URL {
        let safe = release.ipaName.components(separatedBy: CharacterSet(charactersIn: "/\\")).last
            ?? "EushullyHub-\(release.tag).ipa"
        let clean = safe.lowercased().hasSuffix(".ipa") ? safe : "EushullyHub-\(release.tag).ipa"
        return updatesDir().appendingPathComponent(clean)
    }

    private func cachedValidIPA(for release: UpdateCheck.ReleaseInfo) -> URL? {
        let dst = destinationURL(for: release)
        return verifyIPA(at: dst, expectedSize: release.ipaSize, expectedSha256: release.sha256) ? dst : nil
    }

    private func verifyIPA(at url: URL, expectedSize: Int64, expectedSha256: String?) -> Bool {
        guard let attrs = try? FileManager.default.attributesOfItem(atPath: url.path),
              let size = attrs[.size] as? Int64,
              size >= 4 else { return false }
        if expectedSize > 0 && size != expectedSize { return false }
        guard let fh = try? FileHandle(forReadingFrom: url) else { return false }
        defer { try? fh.close() }
        guard let magic = try? fh.read(upToCount: 4),
              magic.count == 4,
              magic[0] == 0x50, magic[1] == 0x4B, magic[2] == 0x03, magic[3] == 0x04 else {
            return false
        }
        if let expected = expectedSha256, !expected.isEmpty {
            try? fh.seek(toOffset: 0)
            var hasher = SHA256()
            while true {
                guard let chunk = try? fh.read(upToCount: 64 * 1024), !chunk.isEmpty else { break }
                hasher.update(data: chunk)
            }
            let actual = hasher.finalize().map { String(format: "%02x", $0) }.joined()
            if actual.caseInsensitiveCompare(expected) != .orderedSame {
                return false
            }
        }
        return true
    }

    private func startNextURL() {
        lock.lock()
        if cancelled {
            lock.unlock()
            return
        }
        let oldSession = session
        session = nil
        activeTask = nil
        guard !remainingURLs.isEmpty else {
            let bg = activity
            activity = nil
            lock.unlock()
            oldSession?.invalidateAndCancel()
            let errText = HubLanguage.text("Failed to download or verify the IPA package. Please try again or open the release page.")
            bg?.end(.failed(errText))
            Task { @MainActor [weak self] in
                self?.isDownloading = false
                self?.failureMessage = errText
            }
            return
        }
        let next = remainingURLs.removeFirst()
        let config = URLSessionConfiguration.ephemeral
        config.timeoutIntervalForRequest = 20
        config.timeoutIntervalForResource = 600
        let newSession = URLSession(configuration: config, delegate: self, delegateQueue: nil)
        var request = URLRequest(url: next)
        request.setValue("EushullyHub/\(UpdateCheck.currentMarketingVersion) (iOS)", forHTTPHeaderField: "User-Agent")
        let task = newSession.downloadTask(with: request)
        session = newSession
        activeTask = task
        lock.unlock()

        oldSession?.invalidateAndCancel()
        task.resume()
    }

    func urlSession(_ session: URLSession, downloadTask: URLSessionDownloadTask,
                    didWriteData bytesWritten: Int64, totalBytesWritten: Int64,
                    totalBytesExpectedToWrite: Int64) {
        lock.lock()
        let valid = !cancelled && session === self.session && downloadTask === self.activeTask
        let expectedSize = activeRelease?.ipaSize ?? 0
        let bg = activity
        lock.unlock()
        guard valid else { return }

        let expected = totalBytesExpectedToWrite > 0 ? totalBytesExpectedToWrite : expectedSize
        let doneStr = ByteCountFormatter.string(fromByteCount: totalBytesWritten, countStyle: .file)
        let text: String
        let frac: Double?
        if expected > 0 {
            let totalStr = ByteCountFormatter.string(fromByteCount: expected, countStyle: .file)
            frac = min(1.0, max(0.0, Double(totalBytesWritten) / Double(expected)))
            text = "\(doneStr) / \(totalStr)"
        } else {
            frac = nil
            text = doneStr
        }
        bg?.update(fraction: frac, detail: text)
        Task { @MainActor [weak self] in
            self?.fraction = frac
            self?.detailText = text
        }
    }

    func urlSession(_ session: URLSession, downloadTask: URLSessionDownloadTask,
                    didFinishDownloadingTo location: URL) {
        lock.lock()
        let valid = !cancelled && session === self.session && downloadTask === self.activeTask
        let release = activeRelease
        lock.unlock()
        guard valid, let release else { return }

        if let http = downloadTask.response as? HTTPURLResponse,
           http.statusCode != 200 || http.url?.scheme?.lowercased() != "https" {
            startNextURL()
            return
        }
        let dir = updatesDir()
        let dst = destinationURL(for: release)
        do {
            try FileManager.default.createDirectory(at: dir, withIntermediateDirectories: true)
            if let existing = try? FileManager.default.contentsOfDirectory(at: dir, includingPropertiesForKeys: nil) {
                for item in existing where item.lastPathComponent != dst.lastPathComponent {
                    try? FileManager.default.removeItem(at: item)
                }
            }
            if FileManager.default.fileExists(atPath: dst.path) {
                try FileManager.default.removeItem(at: dst)
            }
            try FileManager.default.moveItem(at: location, to: dst)
            guard verifyIPA(at: dst, expectedSize: release.ipaSize, expectedSha256: release.sha256) else {
                try? FileManager.default.removeItem(at: dst)
                startNextURL()
                return
            }
            lock.lock()
            let doneCallback = completion
            let finishedSession = self.session
            let bg = activity
            self.session = nil
            self.activeTask = nil
            self.completion = nil
            self.activity = nil
            lock.unlock()

            finishedSession?.finishTasksAndInvalidate()
            bg?.end(.succeeded)
            Task { @MainActor [weak self] in
                self?.isDownloading = false
                doneCallback?(dst)
            }
        } catch {
            try? FileManager.default.removeItem(at: dst)
            startNextURL()
        }
    }

    func urlSession(_ session: URLSession, task: URLSessionTask, didCompleteWithError error: Error?) {
        lock.lock()
        let valid = !cancelled && session === self.session && task === self.activeTask
        lock.unlock()
        guard valid, error != nil else { return }
        startNextURL()
    }
}

private struct HubUpdateFileShareSheet: UIViewControllerRepresentable {
    let url: URL
    func makeUIViewController(context: Context) -> UIActivityViewController {
        UIActivityViewController(activityItems: [url], applicationActivities: nil)
    }
    func updateUIViewController(_ controller: UIActivityViewController, context: Context) {}
}
