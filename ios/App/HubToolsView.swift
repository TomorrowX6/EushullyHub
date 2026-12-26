import SwiftUI
import UIKit
import UniformTypeIdentifiers

// MARK: - Custom Font Manager

enum HubFontManager {
    static let globalFontKey = "hub.customFont"
    private static let supportedExtensions: Set<String> = ["ttf", "otf", "ttc", "otc"]
    private static let activeFontDirName = "active_font"
    private static let activeSansName = "NotoSansCJK-Regular.ttc"
    private static let activeSerifName = "NotoSerifCJK-Regular.ttc"
    private static let activeMarkerName = ".active_font_sig"

    static func fontsDirectory(documents: URL) -> URL {
        LibraryStorage.canonicalURL(documents).appendingPathComponent("Fonts", isDirectory: true)
    }

    private static func perGameKey(_ gameID: String) -> String {
        "hub.customFont." + Data(gameID.utf8).base64EncodedString()
    }

    static func selectedFontName(for gameID: String? = nil) -> String? {
        if let gameID, let perGame = UserDefaults.standard.string(forKey: perGameKey(gameID)), !perGame.isEmpty {
            return perGame
        }
        guard let global = UserDefaults.standard.string(forKey: globalFontKey), !global.isEmpty else {
            return nil
        }
        return global
    }

    static func setSelectedFontName(_ name: String?, for gameID: String? = nil) {
        let key = gameID.map(perGameKey) ?? globalFontKey
        if let name, !name.isEmpty {
            UserDefaults.standard.set(name, forKey: key)
        } else {
            UserDefaults.standard.removeObject(forKey: key)
        }
    }

    static func availableFonts(documents: URL) -> [URL] {
        let dir = fontsDirectory(documents: documents)
        let fm = FileManager.default
        guard let items = try? fm.contentsOfDirectory(
            at: dir,
            includingPropertiesForKeys: [.isRegularFileKey, .isSymbolicLinkKey],
            options: .skipsHiddenFiles
        ) else { return [] }
        return items.filter { url in
            let info = try? url.resourceValues(forKeys: [.isRegularFileKey, .isSymbolicLinkKey])
            return info?.isRegularFile == true &&
                info?.isSymbolicLink != true &&
                supportedExtensions.contains(url.pathExtension.lowercased())
        }.sorted { $0.lastPathComponent.localizedStandardCompare($1.lastPathComponent) == .orderedAscending }
    }

    static func importFont(from source: URL, documents: URL) throws -> String {
        let access = source.startAccessingSecurityScopedResource()
        defer { if access { source.stopAccessingSecurityScopedResource() } }
        let ext = source.pathExtension.lowercased()
        guard supportedExtensions.contains(ext) else {
            throw LibraryError.engine(HubLanguage.text("Unsupported font file. Choose a .ttf, .otf, or .ttc font."))
        }
        let info = try source.resourceValues(forKeys: [.isRegularFileKey, .isSymbolicLinkKey, .fileSizeKey])
        guard info.isRegularFile == true, info.isSymbolicLink != true, (info.fileSize ?? 0) > 0 else {
            throw LibraryError.engine(HubLanguage.text("The selected font file is empty or unreadable."))
        }
        let rawName = source.lastPathComponent
            .replacingOccurrences(of: "/", with: "_")
            .replacingOccurrences(of: "\\", with: "_")
            .replacingOccurrences(of: "\0", with: "")
            .trimmingCharacters(in: .whitespacesAndNewlines)
        guard !rawName.isEmpty, rawName != ".", rawName != ".." else {
            throw LibraryError.unsafeFolder
        }
        let dir = fontsDirectory(documents: documents)
        let safeDir = try LibraryStorage.checkedDirectory(dir, under: LibraryStorage.canonicalURL(documents))
        try FileManager.default.createDirectory(at: safeDir, withIntermediateDirectories: true)
        let dest = try ManagedFiles.destination(rawName, under: safeDir)
        try ManagedFiles.replaceFile(at: dest, with: source)
        return dest.lastPathComponent
    }

    static func deleteFont(_ url: URL, documents: URL) throws {
        let dir = fontsDirectory(documents: documents)
        let safe = try LibraryStorage.checkedDirectory(url, under: dir)
        try FileManager.default.removeItem(at: safe)
        if selectedFontName(for: nil) == safe.lastPathComponent {
            setSelectedFontName(nil, for: nil)
        }
    }

    /// Stages the selected custom font into `<caches>/active_font` as both
    /// `NotoSansCJK-Regular.ttc` and `NotoSerifCJK-Regular.ttc` so `eushully_sdl`'s
    /// FreeType font loader uses it for all base slots while falling back cleanly to bundled fonts.
    static func prepareEngineFontDirArg(for gameID: String, documents: URL, bundleFontsDir: URL) -> String {
        let fm = FileManager.default
        let caches = fm.urls(for: .cachesDirectory, in: .userDomainMask)[0]
        let activeDir = caches.appendingPathComponent(activeFontDirName, isDirectory: true)
        let sansTarget = activeDir.appendingPathComponent(activeSansName)
        let serifTarget = activeDir.appendingPathComponent(activeSerifName)
        let markerFile = activeDir.appendingPathComponent(activeMarkerName)

        guard let selectedName = selectedFontName(for: gameID) else {
            clearStaged(activeDir: activeDir, targets: [sansTarget, serifTarget, markerFile])
            return bundleFontsDir.path
        }

        let dir = fontsDirectory(documents: documents)
        guard let src = try? LibraryStorage.checkedDirectory(dir.appendingPathComponent(selectedName), under: dir),
              let vals = try? src.resourceValues(forKeys: [.isRegularFileKey, .isSymbolicLinkKey, .fileSizeKey, .contentModificationDateKey]),
              vals.isRegularFile == true, vals.isSymbolicLink != true,
              let size = vals.fileSize, size > 0 else {
            clearStaged(activeDir: activeDir, targets: [sansTarget, serifTarget, markerFile])
            return bundleFontsDir.path
        }

        let mtime = Int64(vals.contentModificationDate?.timeIntervalSince1970 ?? 0)
        let sig = "\(src.path)|\(size)|\(mtime)"
        do {
            try fm.createDirectory(at: activeDir, withIntermediateDirectories: true)
            let sansSize = (try? sansTarget.resourceValues(forKeys: [.fileSizeKey]).fileSize) ?? -1
            let serifSize = (try? serifTarget.resourceValues(forKeys: [.fileSizeKey]).fileSize) ?? -1
            let existingSig = try? String(contentsOf: markerFile, encoding: .utf8)
            if sansSize != size || serifSize != size || existingSig != sig {
                try ManagedFiles.replaceFile(at: sansTarget, with: src)
                try ManagedFiles.replaceFile(at: serifTarget, with: src)
                try Data(sig.utf8).write(to: markerFile, options: .atomic)
            }
            return "\(activeDir.path):\(bundleFontsDir.path)"
        } catch {
            clearStaged(activeDir: activeDir, targets: [sansTarget, serifTarget, markerFile])
            return bundleFontsDir.path
        }
    }

    private static func clearStaged(activeDir: URL, targets: [URL]) {
        let fm = FileManager.default
        for item in targets where fm.fileExists(atPath: item.path) {
            try? fm.removeItem(at: item)
        }
        if fm.fileExists(atPath: activeDir.path),
           ((try? fm.contentsOfDirectory(atPath: activeDir.path)) ?? []).isEmpty {
            try? fm.removeItem(at: activeDir)
        }
    }
}

struct HubFontsView: View {
    @Environment(\.hubThemeRevision) private var themeRevision
    var gameID: String? = nil
    @State private var fonts: [URL] = []
    @State private var selectedName: String? = nil
    @State private var importing = false
    @State private var error: String?
    private let documents = FileManager.default.urls(for: .documentDirectory, in: .userDomainMask)[0]

    private var fontUTTypes: [UTType] {
        var types: [UTType] = [.font]
        for ext in ["ttf", "otf", "ttc", "otc"] {
            if let t = UTType(filenameExtension: ext) { types.append(t) }
        }
        return types
    }

    var body: some View {
        let _ = themeRevision
        List {
            Section {
                Button { importing = true } label: {
                    Label("Import font (.ttf / .otf / .ttc)", systemImage: "plus.circle")
                }
            }.listRowBackground(HubTheme.surface)

            Section {
                Button {
                    HubFontManager.setSelectedFontName(nil, for: gameID)
                    selectedName = nil
                } label: {
                    HStack {
                        Text("Built-in default font").foregroundColor(HubTheme.text)
                        Spacer()
                        if selectedName == nil {
                            Image(systemName: "checkmark").foregroundColor(HubTheme.primary)
                        }
                    }
                }
                ForEach(fonts, id: \.lastPathComponent) { url in
                    Button {
                        HubFontManager.setSelectedFontName(url.lastPathComponent, for: gameID)
                        selectedName = url.lastPathComponent
                    } label: {
                        HStack {
                            Text(url.lastPathComponent).foregroundColor(HubTheme.text)
                            Spacer()
                            if selectedName == url.lastPathComponent {
                                Image(systemName: "checkmark").foregroundColor(HubTheme.primary)
                            }
                        }
                    }
                }
                .onDelete { offsets in
                    let victims = offsets.map { fonts[$0] }
                    for url in victims {
                        try? HubFontManager.deleteFont(url, documents: documents)
                    }
                    reload()
                }
            } header: {
                Text("Installed fonts")
            } footer: {
                Text("Custom fonts take effect the next time you launch a game.")
            }.listRowBackground(HubTheme.surface)
        }
        .listStyle(.insetGrouped).modifier(HubListStyle())
        .navigationTitle("Custom fonts")
        .navigationBarTitleDisplayMode(.inline)
        .onAppear { reload() }
        .fileImporter(isPresented: $importing, allowedContentTypes: fontUTTypes) { result in
            switch result {
            case .success(let url):
                let docs = documents
                Task {
                    do {
                        let imported = try await Task.detached(priority: .userInitiated) {
                            try HubFontManager.importFont(from: url, documents: docs)
                        }.value
                        await MainActor.run {
                            HubFontManager.setSelectedFontName(imported, for: gameID)
                            reload()
                        }
                    } catch {
                        await MainActor.run { self.error = error.localizedDescription }
                    }
                }
            case .failure(let failure):
                if (failure as NSError).code != NSUserCancelledError {
                    error = failure.localizedDescription
                }
            }
        }
        .alert("Operation failed", isPresented: Binding(get: { error != nil }, set: { if !$0 { error = nil } })) {
            Button("OK", role: .cancel) {}
        } message: { Text(error ?? "") }
    }

    private func reload() {
        selectedName = HubFontManager.selectedFontName(for: gameID)
        fonts = HubFontManager.availableFonts(documents: documents)
    }
}

// MARK: - Crash & Engine Logs Viewer

struct HubLogItem: Identifiable, Sendable {
    let id: String
    let title: String
    let subtitle: String
    let url: URL
}

enum HubLogScanner {
    static func scan(documents: URL) -> [HubLogItem] {
        let fm = FileManager.default
        let canonicalDocs = LibraryStorage.canonicalURL(documents)
        var found: [HubLogItem] = []

        let logsDir = canonicalDocs.appendingPathComponent("Logs", isDirectory: true)
        for name in ["crash.log", "engine.log"] {
            let file = logsDir.appendingPathComponent(name)
            if isNonEmptyRegularFile(file) {
                found.append(HubLogItem(id: file.path, title: name, subtitle: "Logs", url: file))
            }
        }

        let savesDir = canonicalDocs.appendingPathComponent("Saves", isDirectory: true)
        if let gameDirs = try? fm.contentsOfDirectory(at: savesDir, includingPropertiesForKeys: [.isDirectoryKey, .isSymbolicLinkKey], options: .skipsHiddenFiles) {
            for dir in gameDirs.sorted(by: { $0.lastPathComponent.localizedStandardCompare($1.lastPathComponent) == .orderedAscending }) {
                let info = try? dir.resourceValues(forKeys: [.isDirectoryKey, .isSymbolicLinkKey])
                guard info?.isDirectory == true, info?.isSymbolicLink != true else { continue }
                for name in ["crash.log", "crash_history.log", "engine.log"] {
                    let file = dir.appendingPathComponent(name)
                    if isNonEmptyRegularFile(file) {
                        found.append(HubLogItem(
                            id: file.path,
                            title: "\(dir.lastPathComponent) / \(name)",
                            subtitle: dir.lastPathComponent,
                            url: file
                        ))
                    }
                }
            }
        }
        return found
    }

    static func logTail(_ url: URL, limit: UInt64 = 256 * 1024) -> String? {
        guard let handle = try? FileHandle(forReadingFrom: url) else { return nil }
        defer { try? handle.close() }
        do {
            let end = try handle.seekToEnd()
            try handle.seek(toOffset: end > limit ? end - limit : 0)
            let data = try handle.read(upToCount: Int(limit)) ?? Data()
            return data.isEmpty ? nil : String(decoding: data, as: UTF8.self)
        } catch {
            return nil
        }
    }

    private static func isNonEmptyRegularFile(_ url: URL) -> Bool {
        guard let vals = try? url.resourceValues(forKeys: [.isRegularFileKey, .isSymbolicLinkKey, .fileSizeKey]) else {
            return false
        }
        return vals.isRegularFile == true && vals.isSymbolicLink != true && (vals.fileSize ?? 0) > 0
    }
}

struct HubCrashLogsView: View {
    @Environment(\.hubThemeRevision) private var themeRevision
    @State private var logs: [HubLogItem] = []
    @State private var loading = true
    @State private var confirmingClearAll = false
    private let documents = FileManager.default.urls(for: .documentDirectory, in: .userDomainMask)[0]

    var body: some View {
        let _ = themeRevision
        List {
            if loading {
                ProgressView().listRowBackground(HubTheme.surface)
            } else if logs.isEmpty {
                Text("No logs available")
                    .foregroundColor(HubTheme.secondary)
                    .listRowBackground(HubTheme.surface)
            } else {
                Section("Logs") {
                    ForEach(logs) { item in
                        NavigationLink {
                            HubLogDetailView(item: item) { Task { await reload() } }
                        } label: {
                            VStack(alignment: .leading, spacing: 2) {
                                Text(item.title).foregroundColor(HubTheme.text)
                                Text(item.subtitle).font(.caption).foregroundColor(HubTheme.secondary)
                            }
                        }
                    }
                }.listRowBackground(HubTheme.surface)
                Section {
                    Button("Clear all logs", role: .destructive) {
                        confirmingClearAll = true
                    }
                }.listRowBackground(HubTheme.surface)
            }
        }
        .listStyle(.insetGrouped).modifier(HubListStyle())
        .navigationTitle("Crash & engine logs")
        .navigationBarTitleDisplayMode(.inline)
        .task { await reload() }
        .confirmationDialog("Clear all logs", isPresented: $confirmingClearAll, titleVisibility: .visible) {
            Button("Clear all logs", role: .destructive) {
                let targets = logs.map(\.url)
                Task {
                    await Task.detached(priority: .utility) {
                        for url in targets {
                            try? FileManager.default.removeItem(at: url)
                        }
                    }.value
                    await reload()
                }
            }
            Button("Cancel", role: .cancel) {}
        }
    }

    @MainActor
    private func reload() async {
        loading = true
        let docs = documents
        logs = await Task.detached(priority: .utility) { HubLogScanner.scan(documents: docs) }.value
        loading = false
    }
}

private struct HubLogDetailView: View {
    @Environment(\.dismiss) private var dismiss
    @Environment(\.hubThemeRevision) private var themeRevision
    let item: HubLogItem
    let onDeleted: () -> Void
    @State private var content: String?
    @State private var sharing = false
    @State private var confirmingDelete = false

    private var sharePayload: String {
        let header = "EushullyHub \(UpdateCheck.currentVersionLabel) · iOS \(UIDevice.current.systemVersion) · \(item.title)"
        return "\(header)\n\n\(content ?? "")"
    }

    var body: some View {
        let _ = themeRevision
        ScrollView {
            VStack(alignment: .leading, spacing: 14) {
                if let content {
                    Text(content)
                        .font(.system(.caption, design: .monospaced))
                        .textSelection(.enabled)
                        .frame(maxWidth: .infinity, alignment: .leading)
                        .modifier(HubCard())
                } else {
                    ProgressView().frame(maxWidth: .infinity).padding(24)
                }
            }.padding(20)
        }
        .background(HubTheme.background.ignoresSafeArea())
        .navigationTitle(item.title)
        .navigationBarTitleDisplayMode(.inline)
        .toolbar {
            ToolbarItemGroup(placement: .navigationBarTrailing) {
                if content != nil {
                    Button { sharing = true } label: {
                        Image(systemName: "square.and.arrow.up")
                    }
                    Button(role: .destructive) { confirmingDelete = true } label: {
                        Image(systemName: "trash")
                    }
                }
            }
        }
        .task(id: item.url) {
            let url = item.url
            content = await Task.detached(priority: .utility) {
                HubLogScanner.logTail(url) ?? HubLanguage.text("Unable to read file")
            }.value
        }
        .sheet(isPresented: $sharing) {
            HubTextShareSheet(text: sharePayload).ignoresSafeArea()
        }
        .confirmationDialog("Delete log", isPresented: $confirmingDelete, titleVisibility: .visible) {
            Button("Delete", role: .destructive) {
                try? FileManager.default.removeItem(at: item.url)
                onDeleted()
                dismiss()
            }
            Button("Cancel", role: .cancel) {}
        }
    }
}

private struct HubTextShareSheet: UIViewControllerRepresentable {
    let text: String
    func makeUIViewController(context: Context) -> UIActivityViewController {
        UIActivityViewController(activityItems: [text], applicationActivities: nil)
    }
    func updateUIViewController(_ controller: UIActivityViewController, context: Context) {}
}

// MARK: - Storage & Cache Cleaner

struct HubCacheStats: Sendable {
    let gamesBytes: Int64
    let savesBytes: Int64
    let routineCacheBytes: Int64
    let downloadCacheBytes: Int64
}

enum HubCacheCleaner {
    static func directorySize(_ url: URL) -> Int64 {
        let fm = FileManager.default
        guard let values = try? url.resourceValues(forKeys: [.isRegularFileKey, .isDirectoryKey, .isSymbolicLinkKey, .fileSizeKey]),
              values.isSymbolicLink != true else { return 0 }
        if values.isRegularFile == true {
            return Int64(values.fileSize ?? 0)
        }
        guard values.isDirectory == true,
              let children = try? fm.contentsOfDirectory(at: url, includingPropertiesForKeys: [.isRegularFileKey, .isDirectoryKey, .isSymbolicLinkKey, .fileSizeKey]) else {
            return 0
        }
        return children.reduce(0) { $0 + directorySize($1) }
    }

    static func routineTargets(caches: URL, games: URL, saves: URL) -> [URL] {
        let fm = FileManager.default
        var targets: [URL] = []
        if let cacheChildren = try? fm.contentsOfDirectory(at: caches, includingPropertiesForKeys: nil) {
            targets.append(contentsOf: cacheChildren.filter { $0.lastPathComponent != "active_font" })
        }
        let staleCutoff: TimeInterval = 600
        let now = Date()
        for dir in [games, saves] {
            if let children = try? fm.contentsOfDirectory(at: dir, includingPropertiesForKeys: [.contentModificationDateKey]) {
                for item in children {
                    let name = item.lastPathComponent
                    if name.hasPrefix(".import-") || name.hasPrefix(".unpack-") || name.hasPrefix(".restore-") || name.hasPrefix(".empty-") {
                        let mtime = (try? item.resourceValues(forKeys: [.contentModificationDateKey]).contentModificationDate) ?? .distantPast
                        if now.timeIntervalSince(mtime) >= staleCutoff {
                            targets.append(item)
                        }
                    }
                }
            }
        }
        return targets
    }

    static func downloadTargets(games: URL) -> [URL] {
        let fm = FileManager.default
        guard let children = try? fm.contentsOfDirectory(at: games, includingPropertiesForKeys: nil) else { return [] }
        return children.filter { $0.lastPathComponent.hasPrefix(".download-") }
    }

    static func measure(documents: URL, caches: URL) -> HubCacheStats {
        let storage = LibraryStorage(documents: documents)
        let routine = routineTargets(caches: caches, games: storage.games, saves: storage.saves)
        let downloads = downloadTargets(games: storage.games)
        let dlBytes = downloads.reduce(Int64(0)) { $0 + directorySize($1) }
        let totalGamesDir = directorySize(storage.games)
        return HubCacheStats(
            gamesBytes: max(0, totalGamesDir - dlBytes),
            savesBytes: directorySize(storage.saves),
            routineCacheBytes: routine.reduce(Int64(0)) { $0 + directorySize($1) },
            downloadCacheBytes: dlBytes
        )
    }

    static func clear(documents: URL, caches: URL, includeDownloads: Bool) throws {
        let storage = LibraryStorage(documents: documents)
        let fm = FileManager.default
        URLCache.shared.removeAllCachedResponses()
        var targets = routineTargets(caches: caches, games: storage.games, saves: storage.saves)
        if includeDownloads {
            targets.append(contentsOf: downloadTargets(games: storage.games))
        }
        var firstError: Error?
        for url in targets {
            do { try fm.removeItem(at: url) }
            catch let err as NSError where err.domain == NSCocoaErrorDomain && err.code == NSFileNoSuchFileError { continue }
            catch { if firstError == nil { firstError = error } }
        }
        if let firstError { throw firstError }
    }
}

struct HubCacheView: View {
    @Environment(\.locale) private var locale
    @Environment(\.hubThemeRevision) private var themeRevision
    @State private var stats: HubCacheStats?
    @State private var busy = false
    @State private var confirmAll: Bool?
    @State private var resultMessage: String?

    private let documents = FileManager.default.urls(for: .documentDirectory, in: .userDomainMask)[0]
    private let caches = FileManager.default.urls(for: .cachesDirectory, in: .userDomainMask)[0]

    var body: some View {
        let _ = themeRevision
        List {
            if let stats {
                Section("Storage overview") {
                    sizeRow("Installed games", stats.gamesBytes)
                    sizeRow("Save files", stats.savesBytes)
                    sizeRow("Temporary cache", stats.routineCacheBytes)
                    sizeRow("Download cache", stats.downloadCacheBytes)
                }.listRowBackground(HubTheme.surface)

                Section {
                    Button("Clear temporary cache", role: .destructive) {
                        confirmAll = false
                    }.disabled(busy)

                    if stats.downloadCacheBytes > 0 {
                        Button("Clear all cache", role: .destructive) {
                            confirmAll = true
                        }.disabled(busy)
                    }
                } footer: {
                    Text("Installed games and save files are never removed.")
                }.listRowBackground(HubTheme.surface)
            } else {
                ProgressView().listRowBackground(HubTheme.surface)
            }
        }
        .listStyle(.insetGrouped).modifier(HubListStyle())
        .navigationTitle("Storage & cache")
        .navigationBarTitleDisplayMode(.inline)
        .task { await scan() }
        .alert("Clear cache", isPresented: Binding(get: { confirmAll != nil }, set: { if !$0 { confirmAll = nil } })) {
            Button("Cancel", role: .cancel) {}
            Button("Clear", role: .destructive) {
                let all = confirmAll ?? false
                Task { await clear(includeDownloads: all) }
            }
        } message: {
            Text(confirmAll == true
                 ? "Incomplete downloads will start over. Installed games and saves will not be removed."
                 : "Download progress, installed games, and saves will be preserved.")
        }
        .alert("Storage & cache", isPresented: Binding(get: { resultMessage != nil }, set: { if !$0 { resultMessage = nil } })) {
            Button("OK", role: .cancel) {}
        } message: { Text(resultMessage ?? "") }
    }

    private func sizeRow(_ title: LocalizedStringKey, _ bytes: Int64) -> some View {
        HStack {
            Text(title)
            Spacer()
            Text(ByteCountFormatter.string(fromByteCount: bytes, countStyle: .file))
                .foregroundColor(HubTheme.secondary)
        }
    }

    @MainActor
    private func scan() async {
        let docs = documents
        let cacheDir = caches
        stats = await Task.detached(priority: .utility) {
            HubCacheCleaner.measure(documents: docs, caches: cacheDir)
        }.value
    }

    @MainActor
    private func clear(includeDownloads: Bool) async {
        guard !busy else { return }
        if HubTransferActivity.isActive {
            resultMessage = HubLanguage.text("A download or import is currently in progress. Please wait before clearing cache.")
            return
        }
        busy = true
        defer { busy = false }
        let docs = documents
        let cacheDir = caches
        resultMessage = await Task.detached(priority: .utility) {
            do {
                try HubCacheCleaner.clear(documents: docs, caches: cacheDir, includeDownloads: includeDownloads)
                return HubLanguage.text("Cache cleared.")
            } catch {
                return HubLanguage.text("Some cached files could not be cleared.")
            }
        }.value
        GameArtwork.clearCache()
        await scan()
    }
}

// MARK: - Open-Source Licenses Viewer

struct HubLicensesView: View {
    @Environment(\.hubThemeRevision) private var themeRevision

    struct LicenseItem: Identifiable, Sendable {
        let id: String
        let name: String
        let license: String
        let summary: String
        let url: URL?
        let fileURL: URL?
    }

    private static let builtInLicenses: [LicenseItem] = [
        LicenseItem(id: "eushullyhub", name: "EushullyHub", license: "GPL-2.0",
                    summary: "Eushully & Anastasia AGE multi-platform native launcher.",
                    url: URL(string: "https://github.com/TomorrowX6/EushullyHub"), fileURL: nil),
        LicenseItem(id: "openmaid", name: "OpenMaidEngine", license: "GPL-2.0 / MIT",
                    summary: "AGE SYS3 / SYS4 / SYS5 engine core and runtime implementation.",
                    url: URL(string: "https://github.com/OpenMaid/OpenMaidEngine"), fileURL: nil),
        LicenseItem(id: "sdl2", name: "SDL2", license: "zlib",
                    summary: "Simple DirectMedia Layer cross-platform multimedia library.",
                    url: URL(string: "https://www.libsdl.org/"), fileURL: nil),
        LicenseItem(id: "freetype", name: "FreeType", license: "FTL / GPL-2.0",
                    summary: "FreeType font rasterization library.",
                    url: URL(string: "https://freetype.org/"), fileURL: nil),
        LicenseItem(id: "ffmpeg", name: "FFmpeg (libavcodec / libavformat / libavutil)", license: "LGPL-2.1",
                    summary: "Video and xWMA/audio decoding framework.",
                    url: URL(string: "https://ffmpeg.org/"), fileURL: nil),
        LicenseItem(id: "libvorbis", name: "libogg / libvorbis", license: "BSD-3-Clause",
                    summary: "Ogg Vorbis audio container and decoder.",
                    url: URL(string: "https://xiph.org/vorbis/"), fileURL: nil),
        LicenseItem(id: "libarchive", name: "libarchive", license: "BSD-2-Clause",
                    summary: "Multi-format archive extraction (ZIP / 7z / RAR / TAR).",
                    url: URL(string: "https://www.libarchive.org/"), fileURL: nil),
        LicenseItem(id: "mbedtls", name: "mbedTLS", license: "Apache-2.0",
                    summary: "TLS and cryptographic library for FTPS and SFTP save sync.",
                    url: URL(string: "https://www.trustedfirmware.org/projects/mbed-tls/"), fileURL: nil),
        LicenseItem(id: "libsmb2", name: "libsmb2", license: "LGPL-2.1",
                    summary: "Userspace SMB2/SMB3 client library for save cloud sync.",
                    url: URL(string: "https://github.com/sahlberg/libsmb2"), fileURL: nil),
        LicenseItem(id: "libssh2", name: "libssh2", license: "BSD-3-Clause",
                    summary: "SSH2 and SFTP client library for save cloud sync.",
                    url: URL(string: "https://libssh2.org/"), fileURL: nil),
        LicenseItem(id: "libnfs", name: "libnfs", license: "LGPL-2.1",
                    summary: "Userspace NFSv3/NFSv4 client library for save cloud sync.",
                    url: URL(string: "https://github.com/sahlberg/libnfs"), fileURL: nil),
        LicenseItem(id: "xz", name: "XZ Utils (liblzma)", license: "0BSD",
                    summary: "LZMA/XZ compression library.",
                    url: URL(string: "https://tukaani.org/xz/"), fileURL: nil),
        LicenseItem(id: "zlib", name: "zlib", license: "zlib",
                    summary: "General-purpose lossless data compression library.",
                    url: URL(string: "https://zlib.net/"), fileURL: nil),
        LicenseItem(id: "noto-cjk", name: "Noto Sans CJK", license: "SIL OFL 1.1",
                    summary: "Bundled CJK fallback font family.",
                    url: URL(string: "https://github.com/notofonts/noto-cjk"),
                    fileURL: Bundle.main.url(forResource: "OFL", withExtension: "txt", subdirectory: "Fonts"))
    ]

    var body: some View {
        let _ = themeRevision
        List {
            ForEach(Self.builtInLicenses) { item in
                NavigationLink {
                    HubLicenseDetailView(item: item)
                } label: {
                    HStack(spacing: 8) {
                        Text(item.name).foregroundColor(HubTheme.text)
                        Spacer(minLength: 8)
                        Text(item.license)
                            .font(.caption)
                            .foregroundColor(HubTheme.secondary)
                    }
                }
                .listRowBackground(HubTheme.surface)
            }
        }
        .listStyle(.insetGrouped).modifier(HubListStyle())
        .navigationTitle("Open-source licenses")
        .navigationBarTitleDisplayMode(.inline)
    }
}

private struct HubLicenseDetailView: View {
    @Environment(\.hubThemeRevision) private var themeRevision
    let item: HubLicensesView.LicenseItem
    @State private var fullText: String?

    var body: some View {
        let _ = themeRevision
        ScrollView {
            VStack(alignment: .leading, spacing: 14) {
                VStack(alignment: .leading, spacing: 6) {
                    Text(item.name).font(.title3.bold()).foregroundColor(HubTheme.text)
                    Text(item.license).font(.subheadline.weight(.semibold)).foregroundColor(HubTheme.primary)
                    Text(item.summary).font(.subheadline).foregroundColor(HubTheme.secondary)
                    if let url = item.url {
                        Link(url.absoluteString, destination: url)
                            .font(.footnote)
                            .padding(.top, 4)
                    }
                }.modifier(HubCard())

                if let fullText {
                    Text(fullText)
                        .font(.system(.caption, design: .monospaced))
                        .textSelection(.enabled)
                        .frame(maxWidth: .infinity, alignment: .leading)
                        .modifier(HubCard())
                }
            }.padding(20)
        }
        .background(HubTheme.background.ignoresSafeArea())
        .navigationTitle(item.name)
        .navigationBarTitleDisplayMode(.inline)
        .task(id: item.id) {
            guard let url = item.fileURL else { return }
            fullText = await Task.detached(priority: .utility) {
                try? String(contentsOf: url, encoding: .utf8)
            }.value
        }
    }
}
