import CryptoKit
import Foundation

struct OnlineManifest: Decodable {
    struct Entry: Decodable {
        let path: String
        let key: String
        let size: Int64
        let sha256: String
        let extract: Bool

        private enum CodingKeys: String, CodingKey {
            case path, key, size, sha256, extract
        }

        init(from decoder: Decoder) throws {
            let values = try decoder.container(keyedBy: CodingKeys.self)
            path = try values.decode(String.self, forKey: .path).trimmingCharacters(in: .whitespacesAndNewlines)
            key = try values.decode(String.self, forKey: .key).trimmingCharacters(in: .whitespacesAndNewlines)
            size = try values.decode(Int64.self, forKey: .size)
            sha256 = try values.decode(String.self, forKey: .sha256).trimmingCharacters(in: .whitespacesAndNewlines).lowercased()
            extract = try values.decodeIfPresent(Bool.self, forKey: .extract) ?? false
            guard OnlineManifest.validPath(path), OnlineManifest.validPath(key), size >= 0,
                  sha256.utf8.count == 64, sha256.utf8.allSatisfy({ (48...57).contains($0) || (97...102).contains($0) }) else {
                throw OnlineInstallError.invalidManifest
            }
        }

        var isChinesePatch: Bool {
            guard extract, let name = path.split(separator: "/").last?.lowercased() else { return false }
            return name == "mai_cn_patch.zip" || name == "patch_cn.zip" || name.contains("cn_patch")
        }
    }

    let files: [Entry]

    var baseFiles: [Entry] { files.filter { !$0.isChinesePatch } }

    static func validPath(_ path: String) -> Bool {
        !path.isEmpty && !path.contains("\\") && !path.contains("\0") &&
            path.split(separator: "/", omittingEmptySubsequences: false)
                .allSatisfy { !$0.isEmpty && $0 != "." && $0 != ".." }
    }

    static func decode(_ data: Data) throws -> OnlineManifest {
        let manifest = try JSONDecoder().decode(Self.self, from: data)
        guard !manifest.files.isEmpty else { throw OnlineInstallError.invalidManifest }
        var paths = Set<String>()
        var bytes: Int64 = 0
        for file in manifest.files {
            let (total, overflow) = bytes.addingReportingOverflow(file.size)
            guard paths.insert(file.path.precomposedStringWithCanonicalMapping.lowercased()).inserted, !overflow else {
                throw OnlineInstallError.invalidManifest
            }
            bytes = total
        }
        return manifest
    }
}

enum OnlineInstallError: LocalizedError {
    case invalidManifest
    case response
    case digest(String)
    case insufficientStorage(required: Int64, available: Int64)

    var errorDescription: String? {
        switch self {
        case .invalidManifest: return HubLanguage.text("The download manifest is invalid.")
        case .response: return HubLanguage.text("The download server returned an unexpected response.")
        case .digest(let path): return HubLanguage.text("The download did not match its checksum.") + " " + path
        case .insufficientStorage(let required, let available):
            let needStr = ByteCountFormatter.string(fromByteCount: required, countStyle: .file)
            let availStr = ByteCountFormatter.string(fromByteCount: available, countStyle: .file)
            return HubLanguage.text("Not enough free storage space.") + " (\(needStr) / \(availStr))"
        }
    }
}

struct OnlineGameInstaller {
    private static let chunkSize: Int64 = 8 * 1024 * 1024
    private static let userAgent = "EushullyHub/1.0 (iOS)"
    let storage: LibraryStorage

    static func fetchManifest(_ game: HubCatalogGame) async throws -> OnlineManifest {
        let (data, response) = try await URLSession.shared.data(for: request(baseURL(game).appendingPathComponent("manifest.json")))
        guard (response as? HTTPURLResponse)?.statusCode == 200 else { throw OnlineInstallError.response }
        return try OnlineManifest.decode(data)
    }

    private static func baseURL(_ game: HubCatalogGame) -> URL {
        URL(string: "https://eushully.000.moe")!.appendingPathComponent(game.id)
    }

    private static func request(_ url: URL) -> URLRequest {
        var request = URLRequest(url: url, timeoutInterval: 90)
        request.setValue(userAgent, forHTTPHeaderField: "User-Agent")
        request.setValue("identity", forHTTPHeaderField: "Accept-Encoding")
        return request
    }

    private static func fileURL(_ base: URL, path: String) -> URL {
        path.split(separator: "/").reduce(base) { url, part in url.appendingPathComponent(String(part)) }
    }

    func workDirectory(_ game: HubCatalogGame) throws -> URL {
        try storage.prepare()
        let url = storage.games.appendingPathComponent(".download-" + game.id, isDirectory: true)
        return try LibraryStorage.checkedDirectory(url, under: storage.games)
    }

    func discard(_ game: HubCatalogGame) throws {
        let work = try workDirectory(game)
        if FileManager.default.fileExists(atPath: work.path) { try FileManager.default.removeItem(at: work) }
    }

    func install(_ game: HubCatalogGame, manifest: OnlineManifest, concurrency: Int,
                 progress: @escaping @Sendable (Int, Int64) async -> Void) async throws {
        let files = manifest.baseFiles
        guard !files.isEmpty else { throw OnlineInstallError.invalidManifest }
        let fm = FileManager.default
        try storage.requireOnlineGameNotInstalled(game.id)
        let work = try workDirectory(game)
        let downloads = try LibraryStorage.checkedDirectory(work.appendingPathComponent("downloads"), under: work)
        let staging = try LibraryStorage.checkedDirectory(work.appendingPathComponent("staging"), under: work)
        try fm.createDirectory(at: downloads, withIntermediateDirectories: true)
        try LibraryStorage.excludeFromBackup(work)
        Self.recoverStagedFiles(files: files, from: staging, to: downloads)
        if fm.fileExists(atPath: staging.path) { try fm.removeItem(at: staging) }
        try fm.createDirectory(at: staging, withIntermediateDirectories: true)
        defer { try? fm.removeItem(at: staging) }

        let totalBytes = files.reduce(Int64(0)) { $0 + $1.size }
        let workers = min(files.count, min(16, max(1, concurrency)))
        var existingBytes: Int64 = 0
        for (index, entry) in files.enumerated() {
            let verified = downloads.appendingPathComponent(Self.verifiedName(index, entry))
            let partial = downloads.appendingPathComponent(Self.cacheName(index, entry))
            if fm.fileExists(atPath: verified.path), let size = try? Self.fileSize(verified) {
                existingBytes += min(size, entry.size)
            } else if let size = try? Self.fileSize(partial) {
                existingBytes += min(size, entry.size)
            }
        }
        let remainingBytes = max(Int64(0), totalBytes - existingBytes)
        let overhead = Int64(workers) * Self.chunkSize + 64 * 1024 * 1024
        let (requiredBytes, overflow) = remainingBytes.addingReportingOverflow(overhead)
        guard !overflow else { throw OnlineInstallError.invalidManifest }
        let volumeValues = try storage.games.resourceValues(forKeys: [.volumeAvailableCapacityForImportantUsageKey, .volumeAvailableCapacityKey])
        let availableBytes: Int64? = volumeValues.volumeAvailableCapacityForImportantUsage
            ?? volumeValues.volumeAvailableCapacity.map(Int64.init)
        if let availableBytes, availableBytes < requiredBytes {
            throw OnlineInstallError.insufficientStorage(required: requiredBytes, available: availableBytes)
        }

        try await withThrowingTaskGroup(of: Void.self) { group in
            for worker in 0..<workers {
                group.addTask {
                    for index in stride(from: worker, to: files.count, by: workers) {
                        let entry = files[index]
                        let target = downloads.appendingPathComponent(Self.cacheName(index, entry))
                        let verified = downloads.appendingPathComponent(Self.verifiedName(index, entry))
                        try await Self.download(entry, game: game, to: target, verified: verified) { bytes in
                            await progress(index, bytes)
                        }
                    }
                }
            }
            try await group.waitForAll()
        }

        var moved: [(source: URL, destination: URL)] = []
        do {
            for (index, entry) in files.enumerated() where !entry.extract {
                try Task.checkCancellation()
                let verified = downloads.appendingPathComponent(Self.verifiedName(index, entry))
                let partial = downloads.appendingPathComponent(Self.cacheName(index, entry))
                let downloaded = fm.fileExists(atPath: verified.path) ? verified : partial
                let output = Self.fileURL(staging, path: entry.path)
                try fm.createDirectory(at: output.deletingLastPathComponent(), withIntermediateDirectories: true)
                try fm.moveItem(at: downloaded, to: output)
                moved.append((source: downloaded, destination: output))
            }
            for (index, entry) in files.enumerated() where entry.extract {
                try Task.checkCancellation()
                let verified = downloads.appendingPathComponent(Self.verifiedName(index, entry))
                let partial = downloads.appendingPathComponent(Self.cacheName(index, entry))
                let downloaded = fm.fileExists(atPath: verified.path) ? verified : partial
                let unpacked = try LibraryStorage.checkedDirectory(work.appendingPathComponent("unpacked"), under: work)
                if fm.fileExists(atPath: unpacked.path) { try fm.removeItem(at: unpacked) }
                try fm.createDirectory(at: unpacked, withIntermediateDirectories: true)
                defer { try? fm.removeItem(at: unpacked) }
                try ManagedFiles.extract(downloaded, to: unpacked, zipOnly: true)
                try Self.merge(unpacked, into: staging)
            }
            try Task.checkCancellation()
            try storage.installOnline(staging, gameID: game.id)
        } catch {
            for item in moved.reversed() {
                if fm.fileExists(atPath: item.destination.path), !fm.fileExists(atPath: item.source.path) {
                    try? fm.moveItem(at: item.destination, to: item.source)
                }
            }
            throw error
        }
        try? fm.removeItem(at: work)
    }

    private static func cacheName(_ index: Int, _ entry: OnlineManifest.Entry) -> String {
        "\(index)-\(entry.sha256).part"
    }

    private static func verifiedName(_ index: Int, _ entry: OnlineManifest.Entry) -> String {
        "\(index)-\(entry.sha256).ok"
    }

    private static func recoverStagedFiles(files: [OnlineManifest.Entry], from staging: URL, to downloads: URL) {
        let fm = FileManager.default
        guard fm.fileExists(atPath: staging.path) else { return }
        for (index, entry) in files.enumerated() where !entry.extract {
            let staged = fileURL(staging, path: entry.path)
            let verified = downloads.appendingPathComponent(verifiedName(index, entry))
            let partial = downloads.appendingPathComponent(cacheName(index, entry))
            guard fm.fileExists(atPath: staged.path),
                  !fm.fileExists(atPath: verified.path),
                  !fm.fileExists(atPath: partial.path),
                  let size = try? fileSize(staged),
                  size == entry.size else { continue }
            try? fm.moveItem(at: staged, to: partial)
        }
    }

    static func merge(_ source: URL, into destination: URL) throws {
        let fm = FileManager.default
        for entry in try fm.contentsOfDirectory(at: source, includingPropertiesForKeys: [.isDirectoryKey]) {
            try Task.checkCancellation()
            let target = destination.appendingPathComponent(entry.lastPathComponent)
            let isDirectory = try entry.resourceValues(forKeys: [.isDirectoryKey]).isDirectory == true
            var existingDirectory: ObjCBool = false
            if fm.fileExists(atPath: target.path, isDirectory: &existingDirectory) {
                if isDirectory && existingDirectory.boolValue {
                    try merge(entry, into: target)
                    continue
                }
                try fm.removeItem(at: target)
            }
            try fm.moveItem(at: entry, to: target)
        }
    }

    static func download(_ entry: OnlineManifest.Entry, game: HubCatalogGame, to target: URL, verified: URL? = nil,
                         progress: @escaping @Sendable (Int64) async -> Void) async throws {
        let url = fileURL(baseURL(game).appendingPathComponent("files"), path: entry.key)
        let fm = FileManager.default
        if let verified {
            if (try? fm.destinationOfSymbolicLink(atPath: verified.path)) != nil { throw LibraryError.unsafeFolder }
            if fm.fileExists(atPath: verified.path) {
                if (try? fileSize(verified)) == entry.size {
                    if fm.fileExists(atPath: target.path) { try? fm.removeItem(at: target) }
                    await progress(entry.size)
                    return
                }
                try? fm.removeItem(at: verified)
            }
        }
        if (try? fm.destinationOfSymbolicLink(atPath: target.path)) != nil { throw LibraryError.unsafeFolder }
        for attempt in 0..<3 {
            do {
                var offset = try fileSize(target)
                if offset > entry.size {
                    try fm.removeItem(at: target)
                    offset = 0
                }
                if !fm.fileExists(atPath: target.path) {
                    guard fm.createFile(atPath: target.path, contents: nil) else { throw CocoaError(.fileWriteUnknown) }
                }
                await progress(offset)
                while offset < entry.size {
                    try Task.checkCancellation()
                    let end = offset + min(chunkSize, entry.size - offset) - 1
                    var request = request(url)
                    request.setValue("bytes=\(offset)-\(end)", forHTTPHeaderField: "Range")
                    let (chunk, raw) = try await URLSession.shared.download(for: request)
                    defer { try? fm.removeItem(at: chunk) }
                    try Task.checkCancellation()
                    guard let response = raw as? HTTPURLResponse else { throw OnlineInstallError.response }
                    if response.statusCode == 416, offset > 0 {
                        try fm.removeItem(at: target)
                        throw OnlineInstallError.response
                    } else if response.statusCode == 200, try fileSize(chunk) == entry.size {
                        try append(chunk, to: target, offset: 0)
                        offset = entry.size
                    } else {
                        let range = "bytes \(offset)-\(end)/\(entry.size)"
                        guard response.statusCode == 206,
                              response.value(forHTTPHeaderField: "Content-Range")?.lowercased() == range,
                              try fileSize(chunk) == end - offset + 1 else {
                            throw OnlineInstallError.response
                        }
                        try append(chunk, to: target, offset: offset)
                        offset = end + 1
                    }
                    await progress(offset)
                }
                if try digest(target) == entry.sha256 {
                    if let verified {
                        if fm.fileExists(atPath: verified.path) { try? fm.removeItem(at: verified) }
                        try fm.moveItem(at: target, to: verified)
                    }
                    return
                }
                try fm.removeItem(at: target)
                throw OnlineInstallError.digest(entry.path)
            } catch {
                try Task.checkCancellation()
                if attempt == 2 { throw error }
                try await Task.sleep(nanoseconds: UInt64(attempt + 1) * 500_000_000)
            }
        }
    }

    private static func fileSize(_ url: URL) throws -> Int64 {
        guard FileManager.default.fileExists(atPath: url.path) else { return 0 }
        var fresh = url
        fresh.removeAllCachedResourceValues()
        let info = try fresh.resourceValues(forKeys: [.isRegularFileKey, .fileSizeKey])
        guard info.isRegularFile == true, let size = info.fileSize else { throw LibraryError.unsafeFolder }
        return Int64(size)
    }

    private static func append(_ source: URL, to target: URL, offset: Int64) throws {
        let input = try FileHandle(forReadingFrom: source)
        let output = try FileHandle(forWritingTo: target)
        defer { try? input.close(); try? output.close() }
        try output.truncate(atOffset: UInt64(offset))
        try output.seek(toOffset: UInt64(offset))
        while true {
            let shouldContinue: Bool = try autoreleasepool {
                try Task.checkCancellation()
                guard let data = try input.read(upToCount: 256 * 1024), !data.isEmpty else {
                    return false
                }
                try output.write(contentsOf: data)
                return true
            }
            if !shouldContinue { break }
        }
    }

    private static func digest(_ source: URL) throws -> String {
        let input = try FileHandle(forReadingFrom: source)
        defer { try? input.close() }
        var digest = SHA256()
        while true {
            let shouldContinue: Bool = try autoreleasepool {
                try Task.checkCancellation()
                guard let data = try input.read(upToCount: 256 * 1024), !data.isEmpty else {
                    return false
                }
                digest.update(data: data)
                return true
            }
            if !shouldContinue { break }
        }
        return digest.finalize().map { String(format: "%02x", Int($0)) }.joined()
    }
}
