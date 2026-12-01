import Foundation

enum ManagedFiles {
    private static let keys: Set<URLResourceKey> = [.isRegularFileKey, .isDirectoryKey, .isSymbolicLinkKey]

    static func list(_ root: URL) throws -> [URL] {
        var failure: Error?
        let manager = FileManager.default
        guard let children = manager.enumerator(at: root, includingPropertiesForKeys: Array(keys), errorHandler: { _, error in
            failure = error
            return false
        }) else { throw CocoaError(.fileReadUnknown) }
        var files: [URL] = []
        for case let item as URL in children {
            let values = try item.resourceValues(forKeys: keys)
            guard values.isSymbolicLink != true else { throw LibraryError.unsafeFolder }
            if values.isRegularFile == true {
                files.append(item)
            } else if values.isDirectory != true {
                throw CocoaError(.fileReadUnsupportedScheme)
            }
        }
        if let failure { throw failure }
        return files
    }

    static func relative(_ item: URL, under root: URL) throws -> String {
        let file = item.standardizedFileURL.pathComponents
        let parent = root.standardizedFileURL.pathComponents
        guard file.starts(with: parent), file.count > parent.count else { throw LibraryError.unsafeFolder }
        let relative = file.dropFirst(parent.count).joined(separator: "/")
        guard OnlineManifest.validPath(relative) else { throw LibraryError.unsafeFolder }
        return relative
    }

    static func destination(_ path: String, under root: URL) throws -> URL {
        guard OnlineManifest.validPath(path) else { throw LibraryError.unsafeFolder }
        let manager = FileManager.default
        var target = root
        for part in path.split(separator: "/").map(String.init) {
            let exact = target.appendingPathComponent(part)
            if !manager.fileExists(atPath: exact.path), manager.fileExists(atPath: target.path),
               let match = try manager.contentsOfDirectory(atPath: target.path).sorted().first(where: {
                   $0.compare(part, options: [.caseInsensitive], locale: Locale(identifier: "en_US_POSIX")) == .orderedSame
               }) {
                target.appendPathComponent(match)
            } else {
                target = exact
            }
            if (try? manager.destinationOfSymbolicLink(atPath: target.path)) != nil {
                throw LibraryError.unsafeFolder
            }
        }
        return target
    }

    static func unpack(_ source: URL, to output: URL, zipOnly: Bool) throws {
        try FileManager.default.createDirectory(at: output, withIntermediateDirectories: false)
        var message = [CChar](repeating: 0, count: 1024)
        let capacity = Int32(message.count)
        let result = zipOnly ? eushully_extract_zip(source.path, output.path, &message, capacity)
            : eushully_extract_archive(source.path, output.path, nil, &message, capacity)
        guard result == 0 else { throw LibraryError.engine(String(cString: message)) }
    }

    static func replaceFile(at original: URL, with source: URL) throws {
        let manager = FileManager.default
        try manager.createDirectory(at: original.deletingLastPathComponent(), withIntermediateDirectories: true)
        let temporary = original.deletingLastPathComponent().appendingPathComponent(".incoming-" + UUID().uuidString)
        defer { try? manager.removeItem(at: temporary) }
        try manager.copyItem(at: source, to: temporary)
        if manager.fileExists(atPath: original.path) {
            let values = try original.resourceValues(forKeys: keys)
            guard values.isRegularFile == true, values.isSymbolicLink != true else { throw LibraryError.unsafeFolder }
            _ = try manager.replaceItemAt(original, withItemAt: temporary)
        } else {
            try manager.moveItem(at: temporary, to: original)
        }
    }
}

struct SaveArchive {
    let storage: LibraryStorage
    let game: InstalledGame
    private var root: URL { storage.saveFolder(for: game) }

    func backup() throws -> URL {
        try storage.prepareSaveFolder(for: game)
        let files = try ManagedFiles.list(root).filter { $0.pathExtension.lowercased() != "log" }
        guard !files.isEmpty else { throw LibraryError.engine(HubLanguage.text("No save files yet.")) }
        let directory = FileManager.default.temporaryDirectory.appendingPathComponent(UUID().uuidString)
        let output = directory.appendingPathComponent(game.id + "_saves_pc.zip")
        let manager = FileManager.default
        try manager.createDirectory(at: directory, withIntermediateDirectories: false)
        var complete = false
        defer { if !complete { try? manager.removeItem(at: directory) } }
        guard let archive = eushully_zip_open(output.path) else { throw CocoaError(.fileWriteUnknown) }
        var open = true
        defer { if open { _ = eushully_zip_close(archive) } }
        for file in files {
            let relative = try ManagedFiles.relative(file, under: root)
            guard eushully_zip_add(archive, file.path, relative) == 0 else { throw CocoaError(.fileWriteUnknown) }
        }
        open = false
        guard eushully_zip_close(archive) == 0 else { throw CocoaError(.fileWriteUnknown) }
        complete = true
        return output
    }

    func restore(_ archive: URL) throws {
        let access = archive.startAccessingSecurityScopedResource()
        defer { if access { archive.stopAccessingSecurityScopedResource() } }
        try storage.prepareSaveFolder(for: game)
        let manager = FileManager.default
        let unpacked = storage.saves.appendingPathComponent(".unpack-" + UUID().uuidString)
        let merged = storage.saves.appendingPathComponent(".restore-" + UUID().uuidString)
        defer {
            try? manager.removeItem(at: unpacked)
            try? manager.removeItem(at: merged)
        }
        try ManagedFiles.unpack(archive, to: unpacked, zipOnly: true)
        let files = try ManagedFiles.list(unpacked).filter { file in
            !file.pathComponents.contains("__MACOSX") && file.lastPathComponent != ".DS_Store"
        }
        guard !files.isEmpty else { throw LibraryError.engine(HubLanguage.text("No save files yet.")) }
        _ = try ManagedFiles.list(root)
        try manager.copyItem(at: root, to: merged)
        for file in files {
            let target = try ManagedFiles.destination(ManagedFiles.relative(file, under: unpacked), under: merged)
            try ManagedFiles.replaceFile(at: target, with: file)
        }
        try swapSaves(with: merged)
    }

    func remove(_ file: URL) throws {
        try storage.prepareSaveFolder(for: game)
        let relative = try ManagedFiles.relative(file, under: root)
        let target = try ManagedFiles.destination(relative, under: root)
        let info = try target.resourceValues(forKeys: [.isRegularFileKey, .isSymbolicLinkKey])
        guard info.isRegularFile == true, info.isSymbolicLink != true else { throw LibraryError.unsafeFolder }
        try FileManager.default.removeItem(at: target)
    }

    func clear() throws {
        try storage.prepareSaveFolder(for: game)
        let empty = storage.saves.appendingPathComponent(".empty-" + UUID().uuidString)
        let manager = FileManager.default
        try manager.createDirectory(at: empty, withIntermediateDirectories: false)
        defer { try? manager.removeItem(at: empty) }
        try swapSaves(with: empty)
    }

    private func swapSaves(with replacement: URL) throws {
        let manager = FileManager.default
        let rollback = storage.saves.appendingPathComponent(".rollback-" + game.id + "-" + UUID().uuidString)
        try manager.moveItem(at: root, to: rollback)
        do {
            try manager.moveItem(at: replacement, to: root)
        } catch {
            try manager.moveItem(at: rollback, to: root)
            throw error
        }
        try? manager.removeItem(at: rollback)
    }
}
