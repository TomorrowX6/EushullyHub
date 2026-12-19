import CryptoKit
import Foundation
import Security
import SwiftUI

struct WebDavConfig: Codable, Equatable, Sendable {
    static let defaultRemotePath = "/EushullyHub/Saves"

    var enabled = false
    var autoSync = true
    var serverURL = ""
    var username = ""
    var remotePath = WebDavConfig.defaultRemotePath
    var lastSyncTime: Date?

    var isConfigured: Bool {
        let trimmed = serverURL.trimmingCharacters(in: .whitespacesAndNewlines)
        guard !trimmed.isEmpty,
              let url = URL(string: trimmed),
              let scheme = url.scheme?.lowercased(),
              scheme == "https" || scheme == "http",
              url.host?.isEmpty == false else {
            return false
        }
        return true
    }

    var isActive: Bool {
        enabled && isConfigured
    }

    func normalizedServerURL() -> String {
        var s = serverURL.trimmingCharacters(in: .whitespacesAndNewlines)
        while s.hasSuffix("/") { s.removeLast() }
        return s
    }

    func normalizedRemotePath() -> String {
        var p = remotePath.trimmingCharacters(in: .whitespacesAndNewlines)
        if p.isEmpty { p = Self.defaultRemotePath }
        if !p.hasPrefix("/") { p = "/" + p }
        while p.count > 1 && p.hasSuffix("/") { p.removeLast() }
        return p
    }
}

struct WebDavSyncSummary: Equatable, Sendable {
    var pulled = 0
    var pushed = 0
    var conflicts = 0
    var skipped = 0

    var formattedDescription: String {
        if pulled == 0 && pushed == 0 && conflicts == 0 {
            return HubLanguage.text("Saves are already up to date.")
        }
        var parts: [String] = []
        if pulled > 0 { parts.append("\(HubLanguage.text("Downloaded")): \(pulled)") }
        if pushed > 0 { parts.append("\(HubLanguage.text("Uploaded")): \(pushed)") }
        if conflicts > 0 { parts.append("\(HubLanguage.text("Conflicts preserved")): \(conflicts)") }
        return parts.joined(separator: " · ")
    }
}

enum WebDavError: LocalizedError, Sendable {
    case notConfigured
    case invalidURL
    case httpStatus(Int, String)
    case network(String)

    var errorDescription: String? {
        switch self {
        case .notConfigured: return HubLanguage.text("WebDAV is not configured.")
        case .invalidURL: return HubLanguage.text("Invalid WebDAV server URL.")
        case .httpStatus(let code, let msg): return "WebDAV HTTP \(code): \(msg)"
        case .network(let msg): return msg
        }
    }
}

private actor WebDavGameSyncGate {
    private var lockedKeys: Set<String> = []
    private var waiters: [String: [CheckedContinuation<Void, Never>]] = [:]

    func acquire(key: String) async {
        if !lockedKeys.contains(key) {
            lockedKeys.insert(key)
            return
        }
        await withCheckedContinuation { (continuation: CheckedContinuation<Void, Never>) in
            waiters[key, default: []].append(continuation)
        }
    }

    func release(key: String) {
        if var queue = waiters[key], !queue.isEmpty {
            let next = queue.removeFirst()
            if queue.isEmpty {
                waiters.removeValue(forKey: key)
            } else {
                waiters[key] = queue
            }
            next.resume()
        } else {
            lockedKeys.remove(key)
        }
    }

    func waitUntilIdle(key: String) async {
        await acquire(key: key)
        release(key: key)
    }
}

enum WebDavSync {
    private static let syncGate = WebDavGameSyncGate()
    private static let configDefaultsKey = "hub.webdav.config"
    private static let keychainService = "io.github.eushullyhub.webdav"
    private static let keychainAccount = "password"
    private static let stateFileName = ".webdav_sync_state.json"

    private struct SyncRecord: Codable {
        var localSha256: String
        var remoteEtag: String?
        var remoteModified: String?
    }

    private struct RemoteEntry {
        var href: String
        var name: String
        var isCollection: Bool
        var etag: String?
        var lastModified: String?
    }

    static func loadConfig() -> WebDavConfig {
        guard let data = UserDefaults.standard.data(forKey: configDefaultsKey),
              let cfg = try? JSONDecoder().decode(WebDavConfig.self, from: data) else {
            return WebDavConfig()
        }
        return cfg
    }

    static func saveConfig(_ config: WebDavConfig) {
        if let data = try? JSONEncoder().encode(config) {
            UserDefaults.standard.set(data, forKey: configDefaultsKey)
        }
    }

    static func loadPassword() -> String {
        let query: [String: Any] = [
            kSecClass as String: kSecClassGenericPassword,
            kSecAttrService as String: keychainService,
            kSecAttrAccount as String: keychainAccount,
            kSecReturnData as String: true,
            kSecMatchLimit as String: kSecMatchLimitOne
        ]
        var out: AnyObject?
        guard SecItemCopyMatching(query as CFDictionary, &out) == errSecSuccess,
              let data = out as? Data,
              let str = String(data: data, encoding: .utf8) else {
            return ""
        }
        return str
    }

    static func savePassword(_ password: String) {
        let base: [String: Any] = [
            kSecClass as String: kSecClassGenericPassword,
            kSecAttrService as String: keychainService,
            kSecAttrAccount as String: keychainAccount
        ]
        SecItemDelete(base as CFDictionary)
        guard !password.isEmpty, let data = password.data(using: .utf8) else { return }
        var item = base
        item[kSecValueData as String] = data
        item[kSecAttrAccessible as String] = kSecAttrAccessibleAfterFirstUnlockThisDeviceOnly
        SecItemAdd(item as CFDictionary, nil)
    }

    static func remoteGameKey(for game: InstalledGame) -> String {
        let raw = game.catalog?.id ?? game.id
        let cleaned = raw
            .replacingOccurrences(of: "/", with: "_")
            .replacingOccurrences(of: "\\", with: "_")
            .replacingOccurrences(of: "\0", with: "")
            .trimmingCharacters(in: .whitespacesAndNewlines)
        if cleaned.isEmpty || cleaned == "." || cleaned == ".." {
            return "game"
        }
        return cleaned
    }

    static func testConnection(config: WebDavConfig, password: String) async throws {
        guard config.isConfigured else { throw WebDavError.notConfigured }
        guard let url = makeURL(config: config, subpath: config.normalizedRemotePath()) else {
            throw WebDavError.invalidURL
        }
        var req = authorizedRequest(url: url, method: "PROPFIND", config: config, password: password, timeout: 15)
        req.setValue("0", forHTTPHeaderField: "Depth")
        let (_, resp) = try await URLSession.shared.data(for: req)
        let code = (resp as? HTTPURLResponse)?.statusCode ?? 0
        if code == 404 {
            try await ensureRemoteCollection(config: config, password: password, path: config.normalizedRemotePath(), timeout: 15)
            return
        }
        guard (200...299).contains(code) || code == 207 else {
            throw WebDavError.httpStatus(code, HTTPURLResponse.localizedString(forStatusCode: code))
        }
    }

    static func waitForPendingSync(for game: InstalledGame) async {
        await syncGate.waitUntilIdle(key: remoteGameKey(for: game))
    }

    static func syncGame(
        game: InstalledGame,
        storage: LibraryStorage,
        config: WebDavConfig = loadConfig(),
        password: String = loadPassword(),
        requestTimeout: TimeInterval = 25
    ) async throws -> WebDavSyncSummary {
        guard config.isActive else { throw WebDavError.notConfigured }
        let key = remoteGameKey(for: game)
        await syncGate.acquire(key: key)
        do {
            let summary = try await performSyncGame(
                game: game,
                remoteKey: key,
                storage: storage,
                config: config,
                password: password,
                requestTimeout: requestTimeout
            )
            await syncGate.release(key: key)
            return summary
        } catch {
            await syncGate.release(key: key)
            throw error
        }
    }

    static func syncAllInstalled(
        storage: LibraryStorage,
        config: WebDavConfig = loadConfig(),
        password: String = loadPassword()
    ) async throws -> WebDavSyncSummary {
        guard config.isActive else { throw WebDavError.notConfigured }
        let games = try await Task.detached(priority: .userInitiated) { try storage.installed() }.value
        var total = WebDavSyncSummary()
        for game in games {
            let part = try await syncGame(game: game, storage: storage, config: config, password: password)
            total.pulled += part.pulled
            total.pushed += part.pushed
            total.conflicts += part.conflicts
            total.skipped += part.skipped
        }
        return total
    }

    private static func performSyncGame(
        game: InstalledGame,
        remoteKey: String,
        storage: LibraryStorage,
        config: WebDavConfig,
        password: String,
        requestTimeout: TimeInterval
    ) async throws -> WebDavSyncSummary {
        try storage.prepareSaveFolder(for: game)
        let localDir = storage.saveFolder(for: game)
        let remoteBase = config.normalizedRemotePath()
        let remoteGamePath = "\(remoteBase)/\(remoteKey)"
        try await ensureRemoteCollection(config: config, password: password, path: remoteGamePath, timeout: requestTimeout)

        let fm = FileManager.default
        let stateFile = localDir.appendingPathComponent(stateFileName)
        var state: [String: SyncRecord] = (try? Data(contentsOf: stateFile)).flatMap {
            try? JSONDecoder().decode([String: SyncRecord].self, from: $0)
        } ?? [:]
        var stateDirty = false
        defer {
            if stateDirty, let encoded = try? JSONEncoder().encode(state) {
                try? encoded.write(to: stateFile, options: .atomic)
            }
        }

        let localURLs = (try? ManagedFiles.list(localDir)) ?? []
        var localFiles: [String: URL] = [:]
        for fileURL in localURLs {
            if fileURL.pathExtension.lowercased() == "log" { continue }
            guard let rel = try? ManagedFiles.relative(fileURL, under: localDir),
                  isSafeRelativeSaveKey(rel) else { continue }
            localFiles[rel] = fileURL
        }

        let remoteEntries = try await listRemoteFilesRecursive(
            config: config,
            password: password,
            remoteDirPath: remoteGamePath,
            relPrefix: "",
            depth: 0,
            timeout: requestTimeout
        )
        let remoteMap = Dictionary(
            remoteEntries.filter { !$0.isCollection && isSafeRelativeSaveKey($0.name) }.map { ($0.name, $0) },
            uniquingKeysWith: { _, latest in latest }
        )

        let allKeys = Set(localFiles.keys).union(remoteMap.keys).sorted()
        var summary = WebDavSyncSummary()
        var ensuredCollections: Set<String> = [remoteGamePath]

        func ensureParentCollection(for relKey: String) async throws {
            let parentRel = (relKey as NSString).deletingLastPathComponent
            guard !parentRel.isEmpty && parentRel != "." else { return }
            let fullRemoteDir = "\(remoteGamePath)/\(parentRel)"
            if ensuredCollections.contains(fullRemoteDir) { return }
            try await ensureRemoteCollection(config: config, password: password, path: fullRemoteDir, timeout: requestTimeout)
            ensuredCollections.insert(fullRemoteDir)
        }

        for key in allKeys {
            guard isSafeRelativeSaveKey(key) else { continue }
            let localURL = localFiles[key]
            let remoteItem = remoteMap[key]
            let prev = state[key]

            let localHash: String? = localURL.flatMap { sha256Hex(url: $0) }
            let localChanged = localHash != prev?.localSha256
            let remoteChanged: Bool = {
                guard let remoteItem else { return false }
                guard let prev else { return true }
                if let prevEtag = prev.remoteEtag, let curEtag = remoteItem.etag {
                    return prevEtag != curEtag
                }
                if let prevMod = prev.remoteModified, let curMod = remoteItem.lastModified {
                    return prevMod != curMod
                }
                return true
            }()

            if let localURL, let localHash, remoteItem == nil {
                try await ensureParentCollection(for: key)
                let meta = try await uploadFile(
                    localURL,
                    config: config,
                    password: password,
                    remotePath: "\(remoteGamePath)/\(key)",
                    timeout: requestTimeout
                )
                state[key] = SyncRecord(localSha256: localHash, remoteEtag: meta.etag, remoteModified: meta.lastModified)
                stateDirty = true
                summary.pushed += 1
            } else if localURL == nil, let remoteItem {
                let dest = try ManagedFiles.destination(key, under: localDir)
                try fm.createDirectory(at: dest.deletingLastPathComponent(), withIntermediateDirectories: true)
                let data = try await downloadFile(
                    config: config,
                    password: password,
                    remotePath: "\(remoteGamePath)/\(key)",
                    timeout: requestTimeout
                )
                try data.write(to: dest, options: .atomic)
                state[key] = SyncRecord(localSha256: sha256Hex(data: data), remoteEtag: remoteItem.etag, remoteModified: remoteItem.lastModified)
                stateDirty = true
                summary.pulled += 1
            } else if let localURL, let localHash, let remoteItem {
                if !localChanged && !remoteChanged {
                    summary.skipped += 1
                } else if localChanged && !remoteChanged {
                    try await ensureParentCollection(for: key)
                    let meta = try await uploadFile(
                        localURL,
                        config: config,
                        password: password,
                        remotePath: "\(remoteGamePath)/\(key)",
                        timeout: requestTimeout
                    )
                    state[key] = SyncRecord(
                        localSha256: localHash,
                        remoteEtag: meta.etag ?? remoteItem.etag,
                        remoteModified: meta.lastModified ?? remoteItem.lastModified
                    )
                    stateDirty = true
                    summary.pushed += 1
                } else if !localChanged && remoteChanged {
                    let data = try await downloadFile(
                        config: config,
                        password: password,
                        remotePath: "\(remoteGamePath)/\(key)",
                        timeout: requestTimeout
                    )
                    let remoteHash = sha256Hex(data: data)
                    if remoteHash != localHash {
                        try fm.createDirectory(at: localURL.deletingLastPathComponent(), withIntermediateDirectories: true)
                        try data.write(to: localURL, options: .atomic)
                        summary.pulled += 1
                    } else {
                        summary.skipped += 1
                    }
                    state[key] = SyncRecord(localSha256: remoteHash, remoteEtag: remoteItem.etag, remoteModified: remoteItem.lastModified)
                    stateDirty = true
                } else {
                    // 3-way conflict: compare content first; if truly divergent, preserve local copy as .conflict-<timestamp>.
                    let data = try await downloadFile(
                        config: config,
                        password: password,
                        remotePath: "\(remoteGamePath)/\(key)",
                        timeout: requestTimeout
                    )
                    let remoteHash = sha256Hex(data: data)
                    if remoteHash == localHash {
                        summary.skipped += 1
                    } else {
                        let conflictURL = makeConflictURL(for: localURL)
                        try? fm.copyItem(at: localURL, to: conflictURL)
                        try fm.createDirectory(at: localURL.deletingLastPathComponent(), withIntermediateDirectories: true)
                        try data.write(to: localURL, options: .atomic)
                        summary.conflicts += 1
                        summary.pulled += 1
                    }
                    state[key] = SyncRecord(localSha256: remoteHash, remoteEtag: remoteItem.etag, remoteModified: remoteItem.lastModified)
                    stateDirty = true
                }
            }
        }

        var updated = loadConfig()
        updated.lastSyncTime = Date()
        saveConfig(updated)
        return summary
    }

    static func makeConflictURL(for localURL: URL, date: Date = Date()) -> URL {
        let formatter = DateFormatter()
        formatter.locale = Locale(identifier: "en_US_POSIX")
        formatter.dateFormat = "yyyyMMdd-HHmmss"
        let stamp = formatter.string(from: date)
        let dir = localURL.deletingLastPathComponent()
        let ext = localURL.pathExtension
        let stem = ext.isEmpty ? localURL.lastPathComponent : localURL.deletingPathExtension().lastPathComponent
        let baseName = ext.isEmpty ? "\(stem).conflict-\(stamp)" : "\(stem).conflict-\(stamp).\(ext)"
        var candidate = dir.appendingPathComponent(baseName)
        var counter = 2
        while FileManager.default.fileExists(atPath: candidate.path) {
            let suffixed = ext.isEmpty ? "\(stem).conflict-\(stamp)-\(counter)" : "\(stem).conflict-\(stamp)-\(counter).\(ext)"
            candidate = dir.appendingPathComponent(suffixed)
            counter += 1
        }
        return candidate
    }

    // MARK: - HTTP / WebDAV Primitives

    static func isSafeRelativeSaveKey(_ key: String) -> Bool {
        guard !key.isEmpty, !key.hasPrefix("/"), !key.hasPrefix("."), !key.contains("\\"), !key.contains("\0") else {
            return false
        }
        let segments = key.split(separator: "/", omittingEmptySubsequences: false)
        return !segments.contains { seg in
            seg.isEmpty || seg == "." || seg == ".." || seg.hasPrefix(".")
        }
    }

    static func encodePathSegments(_ path: String) -> String {
        guard !path.isEmpty else { return "" }
        let trailingSlash = path.hasSuffix("/") && path.count > 1
        var allowed = CharacterSet.urlPathAllowed
        allowed.remove(charactersIn: "/?&#%")
        let encoded = path.split(separator: "/").map { seg -> String in
            String(seg).addingPercentEncoding(withAllowedCharacters: allowed) ?? String(seg)
        }.joined(separator: "/")
        let prefixed = path.hasPrefix("/") ? "/" + encoded : encoded
        return trailingSlash ? prefixed + "/" : prefixed
    }

    private static func makeURL(config: WebDavConfig, subpath: String) -> URL? {
        let base = config.normalizedServerURL()
        let encodedPath = encodePathSegments(subpath)
        return URL(string: base + encodedPath)
    }

    private static func authorizedRequest(
        url: URL,
        method: String,
        config: WebDavConfig,
        password: String,
        timeout: TimeInterval = 25
    ) -> URLRequest {
        var req = URLRequest(url: url, timeoutInterval: timeout)
        req.httpMethod = method
        req.setValue("EushullyHub/\(UpdateCheck.currentMarketingVersion) (iOS)", forHTTPHeaderField: "User-Agent")
        if !config.username.isEmpty {
            let token = Data("\(config.username):\(password)".utf8).base64EncodedString()
            req.setValue("Basic \(token)", forHTTPHeaderField: "Authorization")
        }
        return req
    }

    private static func ensureRemoteCollection(
        config: WebDavConfig,
        password: String,
        path: String,
        timeout: TimeInterval = 25
    ) async throws {
        let segments = path.split(separator: "/").map(String.init)
        var current = ""
        for seg in segments {
            current += "/" + seg
            guard let url = makeURL(config: config, subpath: current) else { throw WebDavError.invalidURL }
            let req = authorizedRequest(url: url, method: "MKCOL", config: config, password: password, timeout: timeout)
            let (_, resp) = try await URLSession.shared.data(for: req)
            let code = (resp as? HTTPURLResponse)?.statusCode ?? 0
            if !(200...299).contains(code) && code != 405 && code != 301 {
                throw WebDavError.httpStatus(code, HTTPURLResponse.localizedString(forStatusCode: code))
            }
        }
    }

    private static func listRemoteFilesRecursive(
        config: WebDavConfig,
        password: String,
        remoteDirPath: String,
        relPrefix: String,
        depth: Int,
        timeout: TimeInterval
    ) async throws -> [RemoteEntry] {
        let direct = try await listRemoteFiles(
            config: config,
            password: password,
            remoteDirPath: remoteDirPath,
            timeout: timeout
        )
        var out: [RemoteEntry] = []
        for entry in direct {
            let childName = entry.name
            if childName.isEmpty || childName.hasPrefix(".") || childName == ".." { continue }
            let relPath = relPrefix.isEmpty ? childName : "\(relPrefix)/\(childName)"
            if entry.isCollection {
                guard depth < 4 else { continue }
                let nested = try await listRemoteFilesRecursive(
                    config: config,
                    password: password,
                    remoteDirPath: "\(remoteDirPath)/\(childName)",
                    relPrefix: relPath,
                    depth: depth + 1,
                    timeout: timeout
                )
                out.append(contentsOf: nested)
            } else {
                var item = entry
                item.name = relPath
                out.append(item)
            }
        }
        return out
    }

    private static func listRemoteFiles(
        config: WebDavConfig,
        password: String,
        remoteDirPath: String,
        timeout: TimeInterval = 25
    ) async throws -> [RemoteEntry] {
        guard let url = makeURL(config: config, subpath: remoteDirPath + "/") else { throw WebDavError.invalidURL }
        var req = authorizedRequest(url: url, method: "PROPFIND", config: config, password: password, timeout: timeout)
        req.setValue("1", forHTTPHeaderField: "Depth")
        req.setValue("application/xml; charset=utf-8", forHTTPHeaderField: "Content-Type")
        req.httpBody = Data("""
        <?xml version="1.0" encoding="utf-8"?>
        <D:propfind xmlns:D="DAV:">
          <D:prop><D:getetag/><D:getlastmodified/><D:resourcetype/></D:prop>
        </D:propfind>
        """.utf8)
        let (data, resp) = try await URLSession.shared.data(for: req)
        let code = (resp as? HTTPURLResponse)?.statusCode ?? 0
        guard (200...299).contains(code) || code == 207 else {
            throw WebDavError.httpStatus(code, HTTPURLResponse.localizedString(forStatusCode: code))
        }
        let parser = PropfindXMLParser(basePath: remoteDirPath)
        return parser.parse(data: data)
    }

    private static func fetchRemoteMetadata(
        config: WebDavConfig,
        password: String,
        remotePath: String,
        timeout: TimeInterval
    ) async -> (etag: String?, lastModified: String?) {
        guard let url = makeURL(config: config, subpath: remotePath) else { return (nil, nil) }
        let headReq = authorizedRequest(url: url, method: "HEAD", config: config, password: password, timeout: timeout)
        if let (_, resp) = try? await URLSession.shared.data(for: headReq),
           let http = resp as? HTTPURLResponse,
           (200...299).contains(http.statusCode) {
            let etag = http.value(forHTTPHeaderField: "ETag")?.trimmingCharacters(in: .whitespacesAndNewlines)
            let mod = http.value(forHTTPHeaderField: "Last-Modified")?.trimmingCharacters(in: .whitespacesAndNewlines)
            let cleanEtag = (etag?.isEmpty == false) ? etag : nil
            let cleanMod = (mod?.isEmpty == false) ? mod : nil
            if cleanEtag != nil || cleanMod != nil {
                return (cleanEtag, cleanMod)
            }
        }
        var propReq = authorizedRequest(url: url, method: "PROPFIND", config: config, password: password, timeout: timeout)
        propReq.setValue("0", forHTTPHeaderField: "Depth")
        propReq.setValue("application/xml; charset=utf-8", forHTTPHeaderField: "Content-Type")
        propReq.httpBody = Data("""
        <?xml version="1.0" encoding="utf-8"?>
        <D:propfind xmlns:D="DAV:">
          <D:prop><D:getetag/><D:getlastmodified/></D:prop>
        </D:propfind>
        """.utf8)
        if let (data, resp) = try? await URLSession.shared.data(for: propReq),
           let http = resp as? HTTPURLResponse,
           ((200...299).contains(http.statusCode) || http.statusCode == 207) {
            let parser = PropfindXMLParser(basePath: "", includeSelf: true)
            if let first = parser.parse(data: data).first {
                return (first.etag, first.lastModified)
            }
        }
        return (nil, nil)
    }

    private static func uploadFile(
        _ fileURL: URL,
        config: WebDavConfig,
        password: String,
        remotePath: String,
        timeout: TimeInterval = 25
    ) async throws -> (etag: String?, lastModified: String?) {
        guard let url = makeURL(config: config, subpath: remotePath) else { throw WebDavError.invalidURL }
        var req = authorizedRequest(url: url, method: "PUT", config: config, password: password, timeout: timeout)
        req.setValue("application/octet-stream", forHTTPHeaderField: "Content-Type")
        let body = try Data(contentsOf: fileURL)
        let (_, resp) = try await URLSession.shared.upload(for: req, from: body)
        guard let http = resp as? HTTPURLResponse, (200...299).contains(http.statusCode) else {
            let code = (resp as? HTTPURLResponse)?.statusCode ?? 0
            throw WebDavError.httpStatus(code, HTTPURLResponse.localizedString(forStatusCode: code))
        }
        var etag = http.value(forHTTPHeaderField: "ETag")?.trimmingCharacters(in: .whitespacesAndNewlines)
        var mod = http.value(forHTTPHeaderField: "Last-Modified")?.trimmingCharacters(in: .whitespacesAndNewlines)
        if etag?.isEmpty == true { etag = nil }
        if mod?.isEmpty == true { mod = nil }
        if etag == nil || mod == nil {
            let fetched = await fetchRemoteMetadata(config: config, password: password, remotePath: remotePath, timeout: timeout)
            if etag == nil { etag = fetched.etag }
            if mod == nil { mod = fetched.lastModified }
        }
        return (etag, mod)
    }

    private static func downloadFile(
        config: WebDavConfig,
        password: String,
        remotePath: String,
        timeout: TimeInterval = 25
    ) async throws -> Data {
        guard let url = makeURL(config: config, subpath: remotePath) else { throw WebDavError.invalidURL }
        let req = authorizedRequest(url: url, method: "GET", config: config, password: password, timeout: timeout)
        let (data, resp) = try await URLSession.shared.data(for: req)
        let code = (resp as? HTTPURLResponse)?.statusCode ?? 0
        guard (200...299).contains(code) else {
            throw WebDavError.httpStatus(code, HTTPURLResponse.localizedString(forStatusCode: code))
        }
        return data
    }

    private static func sha256Hex(url: URL) -> String? {
        guard let data = try? Data(contentsOf: url) else { return nil }
        return sha256Hex(data: data)
    }

    private static func sha256Hex(data: Data) -> String {
        SHA256.hash(data: data).map { String(format: "%02x", $0) }.joined()
    }

    private final class PropfindXMLParser: NSObject, XMLParserDelegate {
        let basePath: String
        let includeSelf: Bool
        private var entries: [RemoteEntry] = []
        private var currentElement = ""
        private var currentHref = ""
        private var currentEtag = ""
        private var currentMod = ""
        private var currentIsCollection = false
        private var inResponse = false

        init(basePath: String, includeSelf: Bool = false) {
            self.basePath = basePath
            self.includeSelf = includeSelf
        }

        func parse(data: Data) -> [RemoteEntry] {
            let parser = XMLParser(data: data)
            parser.delegate = self
            parser.parse()
            return entries
        }

        private func localName(_ qname: String) -> String {
            qname.split(separator: ":").last.map(String.init)?.lowercased() ?? qname.lowercased()
        }

        func parser(_ parser: XMLParser, didStartElement elementName: String, namespaceURI: String?, qualifiedName qName: String?, attributes attributeDict: [String: String] = [:]) {
            let name = localName(elementName)
            currentElement = name
            if name == "response" {
                inResponse = true
                currentHref = ""
                currentEtag = ""
                currentMod = ""
                currentIsCollection = false
            } else if name == "collection" && inResponse {
                currentIsCollection = true
            }
        }

        func parser(_ parser: XMLParser, foundCharacters string: String) {
            guard inResponse else { return }
            switch currentElement {
            case "href": currentHref += string
            case "getetag": currentEtag += string
            case "getlastmodified": currentMod += string
            default: break
            }
        }

        func parser(_ parser: XMLParser, didEndElement elementName: String, namespaceURI: String?, qualifiedName qName: String?) {
            if localName(elementName) == "response" {
                inResponse = false
                let rawHref = currentHref.trimmingCharacters(in: .whitespacesAndNewlines)
                let trimmedEtag = currentEtag.trimmingCharacters(in: .whitespacesAndNewlines)
                let trimmedMod = currentMod.trimmingCharacters(in: .whitespacesAndNewlines)
                let etagVal: String? = trimmedEtag.isEmpty ? nil : trimmedEtag
                let modVal: String? = trimmedMod.isEmpty ? nil : trimmedMod

                let decodedHref: String
                if let comps = URLComponents(string: rawHref), !comps.path.isEmpty {
                    decodedHref = comps.path
                } else {
                    decodedHref = rawHref.removingPercentEncoding ?? rawHref
                }
                var cleaned = decodedHref
                while cleaned.count > 1 && cleaned.hasSuffix("/") { cleaned.removeLast() }
                var trimmedBase = basePath
                while trimmedBase.count > 1 && trimmedBase.hasSuffix("/") { trimmedBase.removeLast() }
                let isSelfEntry = !trimmedBase.isEmpty && (
                    cleaned == trimmedBase ||
                    cleaned.hasSuffix("/" + trimmedBase.trimmingCharacters(in: CharacterSet(charactersIn: "/")))
                )

                if includeSelf {
                    let fileName = (cleaned as NSString).lastPathComponent
                    entries.append(RemoteEntry(
                        href: decodedHref,
                        name: fileName,
                        isCollection: currentIsCollection,
                        etag: etagVal,
                        lastModified: modVal
                    ))
                } else if !cleaned.isEmpty && !isSelfEntry {
                    let fileName = (cleaned as NSString).lastPathComponent
                    if !fileName.isEmpty {
                        entries.append(RemoteEntry(
                            href: decodedHref,
                            name: fileName,
                            isCollection: currentIsCollection,
                            etag: etagVal,
                            lastModified: modVal
                        ))
                    }
                }
            }
            currentElement = ""
        }
    }
}

struct WebDavSettingsView: View {
    @Environment(\.hubThemeRevision) private var themeRevision
    @State private var config = WebDavSync.loadConfig()
    @State private var password = WebDavSync.loadPassword()
    @State private var busy = false
    @State private var statusMessage: String?
    @State private var statusIsError = false
    private let storage = LibraryStorage(documents: FileManager.default.urls(for: .documentDirectory, in: .userDomainMask)[0])

    var body: some View {
        let _ = themeRevision
        Form {
            Section {
                Toggle("Enable WebDAV sync", isOn: $config.enabled)
                Toggle("Auto-sync before launch and on exit", isOn: $config.autoSync)
                    .disabled(!config.enabled)
            }.listRowBackground(HubTheme.surface)

            Section("Server") {
                TextField("Server URL (https://...)", text: $config.serverURL)
                    .keyboardType(.URL)
                    .textInputAutocapitalization(.never)
                    .disableAutocorrection(true)
                TextField("Username", text: $config.username)
                    .textInputAutocapitalization(.never)
                    .disableAutocorrection(true)
                SecureField("Password", text: $password)
                TextField("Remote path", text: $config.remotePath)
                    .textInputAutocapitalization(.never)
                    .disableAutocorrection(true)
            }.listRowBackground(HubTheme.surface)

            Section {
                Button {
                    save()
                    runTest()
                } label: {
                    HStack {
                        Text("Test connection")
                        Spacer()
                        if busy { ProgressView() }
                    }
                }
                .disabled(busy || !config.isConfigured)

                Button {
                    save()
                    runSyncAll()
                } label: {
                    Text("Sync all saves now")
                }
                .disabled(busy || !config.isActive)

                if let statusMessage {
                    Text(statusMessage)
                        .font(.footnote)
                        .foregroundColor(statusIsError ? .red : HubTheme.success)
                }
                if let last = config.lastSyncTime {
                    HStack {
                        Text("Last synced")
                        Spacer()
                        Text(DateFormatter.localizedString(from: last, dateStyle: .short, timeStyle: .short))
                            .foregroundColor(HubTheme.secondary)
                    }
                }
            } footer: {
                Text("Password is stored securely in the iOS Keychain. Divergent edits are preserved as .conflict files.")
            }.listRowBackground(HubTheme.surface)
        }
        .listStyle(.insetGrouped).modifier(HubListStyle())
        .navigationTitle("WebDAV cloud saves")
        .navigationBarTitleDisplayMode(.inline)
        .onDisappear { save() }
    }

    private func save() {
        WebDavSync.saveConfig(config)
        WebDavSync.savePassword(password)
    }

    private func runTest() {
        busy = true
        statusMessage = nil
        let snapConfig = config
        let snapPass = password
        Task {
            do {
                try await WebDavSync.testConnection(config: snapConfig, password: snapPass)
                await MainActor.run {
                    busy = false
                    statusIsError = false
                    statusMessage = HubLanguage.text("WebDAV connection succeeded.")
                }
            } catch {
                await MainActor.run {
                    busy = false
                    statusIsError = true
                    statusMessage = error.localizedDescription
                }
            }
        }
    }

    private func runSyncAll() {
        busy = true
        statusMessage = nil
        let snapConfig = config
        let snapPass = password
        let storage = storage
        let activity = BackgroundActivity(title: HubLanguage.text("WebDAV cloud saves"))
        Task {
            do {
                let summary = try await WebDavSync.syncAllInstalled(storage: storage, config: snapConfig, password: snapPass)
                activity.end(.succeeded)
                await MainActor.run {
                    busy = false
                    config = WebDavSync.loadConfig()
                    statusIsError = false
                    statusMessage = summary.formattedDescription
                }
            } catch {
                activity.end(.failed(error.localizedDescription))
                await MainActor.run {
                    busy = false
                    statusIsError = true
                    statusMessage = error.localizedDescription
                }
            }
        }
    }
}
