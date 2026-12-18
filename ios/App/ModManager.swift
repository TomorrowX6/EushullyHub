import Foundation
import SwiftUI
import UniformTypeIdentifiers

struct GamePatches {
    private struct Plan {
        let target: URL
        let source: URL?
    }

    private static let manifestName = ".ios-originals.json"
    private static let supportedExtensions: Set<String> = ["bin", "agf", "alf", "aai", "mai"]
    private static let payloadFolders: Set<String> = ["mai", "bgm", "voice", "se", "movie", "data", "script", "cg"]
    let storage: LibraryStorage
    let game: InstalledGame
    private var root: URL { LibraryStorage.canonicalURL(game.root) }
    private var backup: URL { root.appendingPathComponent(LibraryStorage.patchBackupName, isDirectory: true) }
    private var manifest: URL { backup.appendingPathComponent(Self.manifestName) }

    func hasBackup() -> Bool { FileManager.default.fileExists(atPath: manifest.path) }

    func applyLocal(_ source: URL) throws {
        let access = source.startAccessingSecurityScopedResource()
        defer { if access { source.stopAccessingSecurityScopedResource() } }
        try storage.prepareLaunch(for: game)
        let work = temporaryDirectory()
        let manager = FileManager.default
        defer { try? manager.removeItem(at: work) }
        let properties = try source.resourceValues(forKeys: [.isDirectoryKey, .isSymbolicLinkKey])
        guard properties.isSymbolicLink != true else { throw LibraryError.unsafeFolder }
        if properties.isDirectory == true {
            _ = try ManagedFiles.list(source)
            try manager.copyItem(at: source, to: work)
        } else {
            try ManagedFiles.unpack(source, to: work, zipOnly: false)
        }
        try apply([work])
    }

    func applyOnline(_ catalog: HubCatalogGame, progress: @escaping @Sendable (Double) async -> Void) async throws {
        try storage.prepareLaunch(for: game)
        let manifest = try await OnlineGameInstaller.fetchManifest(catalog)
        let patches = manifest.files.filter(\.isChinesePatch)
        guard !patches.isEmpty else { throw LibraryError.engine(HubLanguage.text("No compatible patch files were found.")) }
        let total = patches.reduce(Int64(0)) { $0 + $1.size }
        var downloaded: Int64 = 0
        let work = temporaryDirectory()
        let manager = FileManager.default
        try manager.createDirectory(at: work, withIntermediateDirectories: false)
        defer { try? manager.removeItem(at: work) }
        var payloads: [URL] = []
        for (index, patch) in patches.enumerated() {
            let archive = work.appendingPathComponent("\(index).zip")
            let previous = downloaded
            try await OnlineGameInstaller.download(patch, game: catalog, to: archive) { bytes in
                await progress(total == 0 ? 1 : Double(previous + bytes) / Double(total))
            }
            downloaded += patch.size
            let payload = work.appendingPathComponent("\(index)", isDirectory: true)
            try ManagedFiles.unpack(archive, to: payload, zipOnly: true)
            payloads.append(payload)
        }
        try Task.checkCancellation()
        try apply(payloads, chinesePatch: true)
    }

    func restore() throws {
        try storage.prepareLaunch(for: game)
        let original = try originals()
        let plan = try original.sorted(by: { $0.key < $1.key }).map { path, existed in
            let target = try ManagedFiles.destination(path, under: root)
            let source = existed ? try ManagedFiles.destination(path, under: backup) : nil
            return Plan(target: target, source: source)
        }
        try execute(plan)
        if hasBackup() { try FileManager.default.removeItem(at: backup) }
    }

    private func apply(_ payloads: [URL], chinesePatch: Bool = false) throws {
        var plan: [String: Plan] = [:]
        var containsMai = false
        for payload in payloads {
            let source = try unwrap(payload)
            let files = try ManagedFiles.list(source)
            var eligibleFiles: [(file: URL, path: String, parts: [Substring])] = []
            for file in files {
                let path = try ManagedFiles.relative(file, under: source)
                let parts = path.lowercased().split(separator: "/")
                guard !parts.contains("__macosx"), !parts.contains(".ds_store"),
                      !parts.contains(Substring(LibraryStorage.patchBackupName)),
                      !["exe", "dll"].contains(file.pathExtension.lowercased()) else {
                    continue
                }
                eligibleFiles.append((file: file, path: path, parts: parts))
            }
            guard eligibleFiles.contains(where: { Self.supportedExtensions.contains($0.file.pathExtension.lowercased()) }) else {
                throw LibraryError.engine(HubLanguage.text("No compatible patch files were found."))
            }
            for entry in eligibleFiles {
                if entry.parts.first == "mai" || entry.file.pathExtension.lowercased() == "mai" { containsMai = true }
                let target = try ManagedFiles.destination(entry.path, under: root)
                let relative = try ManagedFiles.relative(target, under: root)
                plan[relative.lowercased()] = Plan(target: target, source: entry.file)
            }
        }
        guard !plan.isEmpty else { throw LibraryError.engine(HubLanguage.text("No compatible patch files were found.")) }
        let manager = FileManager.default
        let marker = storage.games.appendingPathComponent(".cn-marker-" + UUID().uuidString)
        defer { try? manager.removeItem(at: marker) }
        if chinesePatch && !containsMai {
            let target = try ManagedFiles.destination("cn_patch.marker", under: root)
            try Data().write(to: marker)
            plan["cn_patch.marker"] = Plan(target: target, source: marker)
        }
        let ordered = plan.values.sorted { $0.target.path < $1.target.path }
        for operation in ordered {
            if (try? manager.destinationOfSymbolicLink(atPath: operation.target.path)) != nil {
                throw LibraryError.unsafeFolder
            }
            if manager.fileExists(atPath: operation.target.path) {
                let info = try operation.target.resourceValues(forKeys: [.isRegularFileKey, .isSymbolicLinkKey])
                guard info.isRegularFile == true, info.isSymbolicLink != true else {
                    throw LibraryError.unsafeFolder
                }
            }
        }
        var original = try originals()
        let backupExisted = manager.fileExists(atPath: backup.path)
        let priorManifestData: Data? = manager.fileExists(atPath: manifest.path) ? try Data(contentsOf: manifest) : nil
        var createdBackups: [URL] = []
        do {
            try manager.createDirectory(at: backup, withIntermediateDirectories: true)
            for operation in ordered {
                let relative = try ManagedFiles.relative(operation.target, under: root)
                guard !original.keys.contains(where: { $0.caseInsensitiveCompare(relative) == .orderedSame }) else { continue }
                let existed = manager.fileExists(atPath: operation.target.path)
                if existed {
                    let saved = try ManagedFiles.destination(relative, under: backup)
                    try ManagedFiles.replaceFile(at: saved, with: operation.target)
                    createdBackups.append(saved)
                }
                original[relative] = existed
            }
            try JSONEncoder().encode(original).write(to: manifest, options: .atomic)
            try execute(ordered)
        } catch {
            if !backupExisted {
                try? manager.removeItem(at: backup)
            } else {
                let backupPath = LibraryStorage.canonicalURL(backup).path
                let backupPrefix = backupPath.hasSuffix("/") ? backupPath : backupPath + "/"
                for saved in createdBackups.reversed() {
                    try? manager.removeItem(at: saved)
                    var parent = saved.deletingLastPathComponent()
                    while LibraryStorage.canonicalURL(parent).path.hasPrefix(backupPrefix),
                          let contents = try? manager.contentsOfDirectory(atPath: parent.path),
                          contents.isEmpty {
                        try? manager.removeItem(at: parent)
                        parent = parent.deletingLastPathComponent()
                    }
                }
                if let priorManifestData {
                    try? priorManifestData.write(to: manifest, options: .atomic)
                } else {
                    try? manager.removeItem(at: manifest)
                }
            }
            throw error
        }
    }

    private func originals() throws -> [String: Bool] {
        let checked = try LibraryStorage.checkedDirectory(backup, under: root)
        guard checked.path == LibraryStorage.canonicalURL(backup).path else { throw LibraryError.unsafeFolder }
        let manifestFile = checked.appendingPathComponent(Self.manifestName)
        if !FileManager.default.fileExists(atPath: manifestFile.path) { return [:] }
        let info = try manifestFile.resourceValues(forKeys: [.isRegularFileKey, .isSymbolicLinkKey])
        guard info.isRegularFile == true, info.isSymbolicLink != true else { throw LibraryError.unsafeFolder }
        let entries = try JSONDecoder().decode([String: Bool].self, from: Data(contentsOf: manifestFile))
        guard entries.keys.allSatisfy({
            OnlineManifest.validPath($0) && $0.split(separator: "/").first?.lowercased() != LibraryStorage.patchBackupName
        }) else {
            throw LibraryError.unsafeFolder
        }
        return entries
    }

    private func execute(_ operations: [Plan]) throws {
        let manager = FileManager.default
        let rollback = temporaryDirectory()
        try manager.createDirectory(at: rollback, withIntermediateDirectories: false)
        var undo: [Plan] = []
        do {
            for (index, operation) in operations.enumerated() {
                let target = operation.target
                let prior: URL?
                if manager.fileExists(atPath: target.path) {
                    let info = try target.resourceValues(forKeys: [.isRegularFileKey, .isSymbolicLinkKey])
                    guard info.isRegularFile == true, info.isSymbolicLink != true else { throw LibraryError.unsafeFolder }
                    let saved = rollback.appendingPathComponent(String(index))
                    try manager.copyItem(at: target, to: saved)
                    prior = saved
                } else {
                    prior = nil
                }
                undo.append(Plan(target: target, source: prior))
                try perform(operation)
            }
        } catch {
            var allRestored = true
            for operation in undo.reversed() {
                do {
                    try perform(operation)
                } catch {
                    allRestored = false
                }
            }
            if allRestored {
                try? manager.removeItem(at: rollback)
            }
            throw error
        }
        try? manager.removeItem(at: rollback)
    }

    private func perform(_ operation: Plan) throws {
        if let source = operation.source {
            try ManagedFiles.replaceFile(at: operation.target, with: source)
        } else if FileManager.default.fileExists(atPath: operation.target.path) {
            try FileManager.default.removeItem(at: operation.target)
        }
    }

    private func unwrap(_ initial: URL) throws -> URL {
        var folder = initial
        for _ in 0..<3 {
            let children = try FileManager.default.contentsOfDirectory(at: folder, includingPropertiesForKeys: [.isDirectoryKey],
                                                                       options: .skipsHiddenFiles)
                .filter { $0.lastPathComponent.lowercased() != "__macosx" }
            guard children.count == 1, let child = children.first,
                  try child.resourceValues(forKeys: [.isDirectoryKey]).isDirectory == true,
                  !Self.payloadFolders.contains(child.lastPathComponent.lowercased()) else { break }
            folder = child
        }
        return folder
    }

    private func temporaryDirectory() -> URL {
        storage.games.appendingPathComponent(".mod-" + UUID().uuidString, isDirectory: true)
    }
}

struct ModManagerView: View {
    @Environment(\.hubThemeRevision) private var themeRevision
    @AppStorage(OnlineInstallModel.enabledKey) private var onlineEnabled = false
    let storage: LibraryStorage
    let game: InstalledGame
    @State private var picking = false
    @State private var pickingFolder = false
    @State private var terms = false
    @State private var restoring = false
    @State private var busy = false
    @State private var backedUp = false
    @State private var progress: Double?
    @State private var error: String?
    private var patches: GamePatches { GamePatches(storage: storage, game: game) }

    var body: some View {
        let _ = themeRevision
        ScrollView {
            VStack(alignment: .leading, spacing: 16) {
                VStack(alignment: .leading, spacing: 12) {
                    Text("Local patches").font(.headline)
                    Button("Import patch archive") { pickingFolder = false; picking = true }
                    Button("Import patch folder") { pickingFolder = true; picking = true }
                }.modifier(HubCard())
                if let catalog = game.catalog, catalog.hasOnlineChinesePack {
                    VStack(alignment: .leading, spacing: 12) {
                        Text("Online patches").font(.headline)
                        if onlineEnabled {
                            Button("Install Chinese patch") { applyOnline(catalog) }
                        } else {
                            Button("Enable online installation") { terms = true }
                        }
                    }.modifier(HubCard())
                }
                if backedUp {
                    Button("Restore original files", role: .destructive) { restoring = true }
                        .modifier(HubCard())
                }
            }.disabled(busy).padding(20).frame(maxWidth: 760).frame(maxWidth: .infinity)
        }
        .background(HubTheme.background.ignoresSafeArea())
        .navigationTitle("Mods and patches")
        .navigationBarBackButtonHidden(busy)
        .onAppear { backedUp = patches.hasBackup() }
        .overlay {
            if busy {
                Group {
                    if let progress { ProgressView(value: progress) } else { ProgressView() }
                }.padding(22).frame(maxWidth: 240).background(.regularMaterial, in: RoundedRectangle(cornerRadius: 16))
            }
        }
        .fileImporter(isPresented: $picking, allowedContentTypes: pickingFolder ? [.folder] : LibraryStorage.archiveTypes) { result in
            let patches = patches
            run {
                let source = try result.get()
                try patches.applyLocal(source)
            }
        }
        .sheet(isPresented: $terms) { OnlineTermsView { onlineEnabled = true } }
        .confirmationDialog("Restore original files", isPresented: $restoring, titleVisibility: .visible) {
            Button("Restore original files", role: .destructive) {
                let patches = patches
                run { try patches.restore() }
            }
            Button("Cancel", role: .cancel) {}
        }
        .alert("Operation failed", isPresented: Binding(get: { error != nil }, set: { if !$0 { error = nil } })) {
            Button("OK", role: .cancel) { error = nil }
        } message: { Text(error ?? "") }
    }

    private func run(_ action: @escaping @Sendable () throws -> Void) {
        guard !busy else { return }
        busy = true
        Task {
            defer { busy = false; backedUp = patches.hasBackup() }
            do { try await Task.detached(operation: action).value }
            catch { self.error = error.localizedDescription }
        }
    }

    private func applyOnline(_ catalog: HubCatalogGame) {
        guard !busy else { return }
        busy = true
        progress = nil
        let patches = patches
        Task {
            defer { busy = false; progress = nil; backedUp = patches.hasBackup() }
            do {
                try await patches.applyOnline(catalog) { bytes in
                    await MainActor.run { progress = bytes }
                }
            } catch { self.error = error.localizedDescription }
        }
    }
}
