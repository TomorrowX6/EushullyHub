import CryptoKit
import Foundation
import Security
import SwiftUI

enum SyncProtocol: String, Codable, CaseIterable, Identifiable, Sendable {
    case webdav
    case smb
    case sftp
    case ftp
    case nfs

    var id: String { rawValue }

    static let uiOrder: [SyncProtocol] = [.smb, .sftp, .webdav, .ftp, .nfs]

    var displayName: String {
        switch self {
        case .smb: return "SMB"
        case .sftp: return "SFTP"
        case .webdav: return "WebDAV"
        case .ftp: return "FTP"
        case .nfs: return "NFS"
        }
    }

    var defaultScheme: String {
        switch self {
        case .smb: return "smb"
        case .sftp: return "sftp"
        case .webdav: return "https"
        case .ftp: return "ftp"
        case .nfs: return "nfs"
        }
    }

    var urlPlaceholder: String {
        switch self {
        case .smb: return "smb://192.168.1.10/Share"
        case .sftp: return "sftp://192.168.1.10:22"
        case .webdav: return "https://example.com/dav/"
        case .ftp: return "ftp://192.168.1.10:21"
        case .nfs: return "nfs://192.168.1.10/export/saves"
        }
    }

    var supportsAuth: Bool { self != .nfs }
    var supportsSmbDomain: Bool { self == .smb }
    var supportsSshKey: Bool { self == .sftp }
    var supportsTlsInsecure: Bool { self == .ftp }

    func normalizeServerUrl(_ raw: String) -> String {
        let trimmed = raw.trimmingCharacters(in: .whitespacesAndNewlines)
        guard !trimmed.isEmpty else { return "" }
        let withScheme = trimmed.contains("://") ? trimmed : "\(defaultScheme)://\(trimmed)"
        var out = withScheme
        while out.hasSuffix("/") && !out.hasSuffix("://") {
            out.removeLast()
        }
        return out
    }

    static func fromId(_ raw: String?) -> SyncProtocol {
        switch raw?.trimmingCharacters(in: .whitespacesAndNewlines).lowercased() ?? "" {
        case "smb", "smb2", "smb3": return .smb
        case "sftp", "ssh": return .sftp
        case "ftp", "ftps", "ftpes": return .ftp
        case "nfs", "nfs3", "nfs4": return .nfs
        default: return .webdav
        }
    }

    static func fromUrl(_ url: String?) -> SyncProtocol {
        let lower = url?.trimmingCharacters(in: .whitespacesAndNewlines).lowercased() ?? ""
        if lower.hasPrefix("smb://") { return .smb }
        if lower.hasPrefix("sftp://") { return .sftp }
        if lower.hasPrefix("ftp://") || lower.hasPrefix("ftps://") || lower.hasPrefix("ftpes://") { return .ftp }
        if lower.hasPrefix("nfs://") { return .nfs }
        return .webdav
    }
}

struct WebDavConfig: Codable, Equatable, Sendable {
    static let defaultRemotePath = "/EushullyHub/Saves"

    var enabled = false
    var autoSync = true
    var serverURL = ""
    var username = ""
    var remotePath = WebDavConfig.defaultRemotePath
    var lastSyncTime: Date?
    var syncProtocol: SyncProtocol = .webdav
    var smbDomain = ""
    var tlsInsecure = false

    enum CodingKeys: String, CodingKey {
        case enabled, autoSync, serverURL, username, remotePath, lastSyncTime
        case syncProtocol, smbDomain, tlsInsecure
    }

    init(
        enabled: Bool = false,
        autoSync: Bool = true,
        serverURL: String = "",
        username: String = "",
        remotePath: String = WebDavConfig.defaultRemotePath,
        lastSyncTime: Date? = nil,
        syncProtocol: SyncProtocol = .webdav,
        smbDomain: String = "",
        tlsInsecure: Bool = false
    ) {
        self.enabled = enabled
        self.autoSync = autoSync
        self.serverURL = serverURL
        self.username = username
        self.remotePath = remotePath
        self.lastSyncTime = lastSyncTime
        self.syncProtocol = syncProtocol
        self.smbDomain = smbDomain
        self.tlsInsecure = tlsInsecure
    }

    init(from decoder: Decoder) throws {
        let c = try decoder.container(keyedBy: CodingKeys.self)
        self.enabled = try c.decodeIfPresent(Bool.self, forKey: .enabled) ?? false
        self.autoSync = try c.decodeIfPresent(Bool.self, forKey: .autoSync) ?? true
        let decodedURL = try c.decodeIfPresent(String.self, forKey: .serverURL) ?? ""
        self.serverURL = decodedURL
        self.username = try c.decodeIfPresent(String.self, forKey: .username) ?? ""
        let decodedPath = try c.decodeIfPresent(String.self, forKey: .remotePath) ?? Self.defaultRemotePath
        self.remotePath = decodedPath.isEmpty ? Self.defaultRemotePath : decodedPath
        self.lastSyncTime = try c.decodeIfPresent(Date.self, forKey: .lastSyncTime)
        if let decodedProto = try c.decodeIfPresent(SyncProtocol.self, forKey: .syncProtocol) {
            self.syncProtocol = decodedProto
        } else {
            self.syncProtocol = SyncProtocol.fromUrl(decodedURL)
        }
        self.smbDomain = try c.decodeIfPresent(String.self, forKey: .smbDomain) ?? ""
        self.tlsInsecure = try c.decodeIfPresent(Bool.self, forKey: .tlsInsecure) ?? false
    }

    var isConfigured: Bool {
        let trimmed = serverURL.trimmingCharacters(in: .whitespacesAndNewlines)
        guard !trimmed.isEmpty else { return false }
        if syncProtocol == .webdav {
            let normalized = normalizedServerURL()
            guard let url = URL(string: normalized),
                  let scheme = url.scheme?.lowercased(),
                  scheme == "https" || scheme == "http",
                  url.host?.isEmpty == false else {
                return false
            }
            return true
        }
        return !normalizedServerURL().isEmpty
    }

    var isActive: Bool {
        enabled && isConfigured
    }

    func normalizedServerURL() -> String {
        syncProtocol.normalizeServerUrl(serverURL)
    }

    func normalizedRemotePath() -> String {
        let replaced = remotePath.replacingOccurrences(of: "\\", with: "/")
        let parts = replaced
            .split(separator: "/")
            .map { $0.trimmingCharacters(in: .whitespacesAndNewlines) }
            .filter { !$0.isEmpty && $0 != "." && $0 != ".." }
        if parts.isEmpty {
            return Self.defaultRemotePath
        }
        return "/" + parts.joined(separator: "/")
    }

    func serverFingerprint() -> String {
        let user = username.trimmingCharacters(in: .whitespacesAndNewlines)
        let key: String
        if syncProtocol == .webdav {
            key = "\(normalizedServerURL())|\(user)|\(normalizedRemotePath())"
        } else {
            let domain = smbDomain.trimmingCharacters(in: .whitespacesAndNewlines)
            key = "\(syncProtocol.rawValue)|\(normalizedServerURL())|\(user)|\(domain)|\(normalizedRemotePath())"
        }
        let digest = SHA256.hash(data: Data(key.utf8)).map { String(format: "%02x", $0) }.joined()
        return String(digest.prefix(16))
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
    case authenticationFailed(Int)
    case httpStatus(Int, String)
    case network(String)
    case cancelled

    var errorDescription: String? {
        switch self {
        case .notConfigured: return HubLanguage.text("Cloud save sync is not configured.")
        case .invalidURL: return HubLanguage.text("Invalid server URL.")
        case .authenticationFailed(let code):
            return HubLanguage.format("Authentication failed (HTTP %lld). Check your username and password.", Int64(code))
        case .httpStatus(let code, let msg): return "HTTP \(code): \(msg)"
        case .network(let msg): return msg
        case .cancelled: return HubLanguage.text("Sync cancelled.")
        }
    }
}

private final class SyncCancelFlag: @unchecked Sendable {
    private let lock = NSLock()
    private var cancelled = false

    func cancel() {
        lock.lock()
        cancelled = true
        lock.unlock()
    }

    var isCancelled: Bool {
        lock.lock()
        defer { lock.unlock() }
        return cancelled
    }
}

private struct NativeRemoteEntry: Equatable, Sendable {
    let name: String
    let relativePath: String
    let isDirectory: Bool
    let size: Int64
    let etag: String?
    let lastModified: String?
}

private final class NativeSyncTransport {
    private static let maxFileBytes = 64 * 1024 * 1024
    private let config: WebDavConfig
    private let password: String
    private let sshPrivateKey: String
    private let timeoutMs: Int32
#if ALICEHUB_HAS_SYNC_TRANSPORT
    private var session: OpaquePointer?

    private final class CancelBox {
        let fn: () -> Bool
        init(_ fn: @escaping () -> Bool) { self.fn = fn }
    }

    private static let cancelTrampoline: AliceSyncCancelFn = { ctx in
        guard let ctx else { return false }
        return Unmanaged<CancelBox>.fromOpaque(ctx).takeUnretainedValue().fn()
    }

    private static func withCancelContext<T>(_ isCancelled: () -> Bool, _ body: (UnsafeMutableRawPointer) throws -> T) rethrows -> T {
        try withoutActuallyEscaping(isCancelled) { escapable in
            let box = CancelBox(escapable)
            return try body(Unmanaged.passUnretained(box).toOpaque())
        }
    }

    private static func readCString<T>(_ value: T) -> String {
        withUnsafeBytes(of: value) { raw in
            guard let ptr = raw.baseAddress?.assumingMemoryBound(to: UInt8.self) else { return "" }
            var len = 0
            while len < raw.count && ptr[len] != 0 { len += 1 }
            return String(decoding: UnsafeBufferPointer(start: ptr, count: len), as: UTF8.self)
        }
    }

    private static func cProtocol(_ proto: SyncProtocol) -> AliceSyncProtocol {
        switch proto {
        case .webdav: return ALICE_SYNC_PROTO_WEBDAV
        case .smb: return ALICE_SYNC_PROTO_SMB
        case .sftp: return ALICE_SYNC_PROTO_SFTP
        case .ftp: return ALICE_SYNC_PROTO_FTP
        case .nfs: return ALICE_SYNC_PROTO_NFS
        }
    }

    private func buildEndpoint(remoteRootOverride: String? = nil) -> AliceSyncEndpoint {
        var ep = AliceSyncEndpoint()
        let url = config.normalizedServerURL()
        let user = config.username.trimmingCharacters(in: .whitespacesAndNewlines)
        let remotePath: String = {
            if let override = remoteRootOverride, !override.isEmpty {
                return override
            }
            return config.normalizedRemotePath()
        }()
        let domain = config.smbDomain.trimmingCharacters(in: .whitespacesAndNewlines)
        url.withCString { cUrl in
            user.withCString { cUser in
                password.withCString { cPass in
                    remotePath.withCString { cRemote in
                        domain.withCString { cDomain in
                            sshPrivateKey.withCString { cKey in
                                alice_sync_endpoint_init(
                                    &ep,
                                    Self.cProtocol(config.syncProtocol),
                                    cUrl,
                                    cUser,
                                    cPass,
                                    cRemote,
                                    cDomain,
                                    cKey,
                                    config.tlsInsecure,
                                    timeoutMs
                                )
                            }
                        }
                    }
                }
            }
        }
        return ep
    }

    private static func mapError(_ rc: AliceSyncResult, errBuf: [CChar], op: String) -> Error {
        let msg = String(cString: errBuf).trimmingCharacters(in: .whitespacesAndNewlines)
        switch rc {
        case ALICE_SYNC_ERR_AUTH:
            return WebDavError.authenticationFailed(401)
        case ALICE_SYNC_ERR_CONFLICT:
            return WebDavError.httpStatus(412, op)
        case ALICE_SYNC_ERR_CANCELLED:
            return WebDavError.cancelled
        case ALICE_SYNC_ERR_INVALID:
            return msg.isEmpty ? WebDavError.invalidURL : WebDavError.network(msg)
        default:
            return WebDavError.network(msg.isEmpty ? HubLanguage.text("Unexpected server response.") : msg)
        }
    }

    private func requireSession(isCancelled: () -> Bool) throws -> OpaquePointer {
        if isCancelled() { throw WebDavError.cancelled }
        if let session { return session }
        var ep = buildEndpoint()
        var err = [CChar](repeating: 0, count: Int(ALICE_SYNC_ERR_SIZE))
        let opened = Self.withCancelContext(isCancelled) { ctx in
            alice_sync_session_open(&ep, Self.cancelTrampoline, ctx, &err, err.count)
        }
        guard let opened else {
            let msg = String(cString: err).trimmingCharacters(in: .whitespacesAndNewlines)
            if msg.lowercased().contains("auth") || msg.contains("530") || msg.lowercased().contains("password") {
                throw WebDavError.authenticationFailed(401)
            }
            throw WebDavError.network(msg.isEmpty ? HubLanguage.text("Unexpected server response.") : msg)
        }
        session = opened
        return opened
    }
#endif

    init(config: WebDavConfig, password: String, sshPrivateKey: String, timeout: TimeInterval = 15) throws {
        guard config.isConfigured else { throw WebDavError.invalidURL }
        self.config = config
        self.password = password
        self.sshPrivateKey = sshPrivateKey
        self.timeoutMs = Int32(max(3000, Int(timeout * 1000)))
    }

    deinit {
#if ALICEHUB_HAS_SYNC_TRANSPORT
        if let session {
            alice_sync_session_close(session)
        }
#endif
    }

    func testConnection(remoteRoot: String, isCancelled: () -> Bool = { false }) throws {
#if ALICEHUB_HAS_SYNC_TRANSPORT
        var ep = buildEndpoint(remoteRootOverride: remoteRoot.isEmpty ? nil : remoteRoot)
        var err = [CChar](repeating: 0, count: Int(ALICE_SYNC_ERR_SIZE))
        let rc = Self.withCancelContext(isCancelled) { ctx in
            alice_sync_test(&ep, Self.cancelTrampoline, ctx, &err, err.count)
        }
        if rc != ALICE_SYNC_OK {
            throw Self.mapError(rc, errBuf: err, op: "TEST")
        }
#else
        throw WebDavError.network("Native sync transport unavailable in standalone test build")
#endif
    }

    func ensureDirectory(_ relativeDirPath: String, isCancelled: () -> Bool) throws {
#if ALICEHUB_HAS_SYNC_TRANSPORT
        let sess = try requireSession(isCancelled: isCancelled)
        let clean = relativeDirPath.trimmingCharacters(in: CharacterSet(charactersIn: "/"))
        var err = [CChar](repeating: 0, count: Int(ALICE_SYNC_ERR_SIZE))
        let rc = Self.withCancelContext(isCancelled) { ctx in
            clean.withCString { cdir in
                alice_sync_ensure_dir(sess, cdir, Self.cancelTrampoline, ctx, &err, err.count)
            }
        }
        if rc != ALICE_SYNC_OK {
            throw Self.mapError(rc, errBuf: err, op: "MKCOL")
        }
#else
        throw WebDavError.network("Native sync transport unavailable in standalone test build")
#endif
    }

    func listDirectory(_ relativeDirPath: String, parentRelPath: String, isCancelled: () -> Bool) throws -> [NativeRemoteEntry]? {
#if ALICEHUB_HAS_SYNC_TRANSPORT
        let sess = try requireSession(isCancelled: isCancelled)
        let cleanDir = relativeDirPath.trimmingCharacters(in: CharacterSet(charactersIn: "/"))
        let cleanParent = parentRelPath.trimmingCharacters(in: CharacterSet(charactersIn: "/"))
        var list = AliceSyncEntryList()
        defer { alice_sync_entry_list_free(&list) }
        var err = [CChar](repeating: 0, count: Int(ALICE_SYNC_ERR_SIZE))
        let rc = Self.withCancelContext(isCancelled) { ctx in
            cleanDir.withCString { cdir in
                cleanParent.withCString { cparent in
                    alice_sync_list_dir(sess, cdir, cparent, &list, Self.cancelTrampoline, ctx, &err, err.count)
                }
            }
        }
        if rc == ALICE_SYNC_ERR_NOT_FOUND { return nil }
        if rc != ALICE_SYNC_OK {
            throw Self.mapError(rc, errBuf: err, op: "LIST")
        }
        var out: [NativeRemoteEntry] = []
        out.reserveCapacity(list.count)
        if let items = list.items {
            for idx in 0..<list.count {
                let item = items[idx]
                let name = Self.readCString(item.name)
                let rel = Self.readCString(item.rel_path)
                let meta = Self.readCString(item.meta_tag)
                let mtime = item.mtime_sec > 0 ? String(item.mtime_sec) : nil
                out.append(NativeRemoteEntry(
                    name: name,
                    relativePath: rel,
                    isDirectory: item.is_dir,
                    size: item.size,
                    etag: meta.isEmpty ? nil : meta,
                    lastModified: mtime
                ))
            }
        }
        return out
#else
        throw WebDavError.network("Native sync transport unavailable in standalone test build")
#endif
    }

    func download(_ relativeFilePath: String, expected: NativeRemoteEntry, isCancelled: () -> Bool) throws -> Data {
#if ALICEHUB_HAS_SYNC_TRANSPORT
        let sess = try requireSession(isCancelled: isCancelled)
        let clean = relativeFilePath.trimmingCharacters(in: CharacterSet(charactersIn: "/"))
        var outPtr: UnsafeMutablePointer<UInt8>? = nil
        var outLen: Int = 0
        defer { if let outPtr { alice_sync_free(outPtr) } }
        var err = [CChar](repeating: 0, count: Int(ALICE_SYNC_ERR_SIZE))
        let rc = Self.withCancelContext(isCancelled) { ctx in
            clean.withCString { cpath in
                alice_sync_download(
                    sess,
                    cpath,
                    Self.maxFileBytes,
                    &outPtr,
                    &outLen,
                    Self.cancelTrampoline,
                    ctx,
                    &err,
                    err.count
                )
            }
        }
        if rc != ALICE_SYNC_OK {
            throw Self.mapError(rc, errBuf: err, op: "GET")
        }
        let data = outPtr.map { Data(bytes: $0, count: outLen) } ?? Data()
        if expected.size >= 0 && Int64(data.count) != expected.size {
            throw WebDavError.network(HubLanguage.text("Unexpected server response."))
        }
        return data
#else
        throw WebDavError.network("Native sync transport unavailable in standalone test build")
#endif
    }

    func upload(
        _ relativeFilePath: String,
        data: Data,
        expectedEtag: String?,
        createOnly: Bool,
        isCancelled: () -> Bool
    ) throws -> (etag: String?, lastModified: String?) {
#if ALICEHUB_HAS_SYNC_TRANSPORT
        let sess = try requireSession(isCancelled: isCancelled)
        let clean = relativeFilePath.trimmingCharacters(in: CharacterSet(charactersIn: "/"))
        var entry = AliceSyncEntry()
        var err = [CChar](repeating: 0, count: Int(ALICE_SYNC_ERR_SIZE))
        let expectedTag = expectedEtag?.trimmingCharacters(in: .whitespacesAndNewlines) ?? ""
        let rc: AliceSyncResult = Self.withCancelContext(isCancelled) { ctx in
            clean.withCString { cpath in
                expectedTag.withCString { cexpected in
                    let expPtr: UnsafePointer<CChar>? = expectedTag.isEmpty ? nil : cexpected
                    if data.isEmpty {
                        return alice_sync_upload(
                            sess, cpath, nil, 0, expPtr, createOnly, &entry,
                            Self.cancelTrampoline, ctx, &err, err.count
                        )
                    }
                    return data.withUnsafeBytes { raw in
                        let ptr = raw.bindMemory(to: UInt8.self).baseAddress
                        return alice_sync_upload(
                            sess, cpath, ptr, data.count, expPtr, createOnly, &entry,
                            Self.cancelTrampoline, ctx, &err, err.count
                        )
                    }
                }
            }
        }
        if rc != ALICE_SYNC_OK {
            throw Self.mapError(rc, errBuf: err, op: "PUT")
        }
        let meta = Self.readCString(entry.meta_tag)
        let mtime = entry.mtime_sec > 0 ? String(entry.mtime_sec) : nil
        return (meta.isEmpty ? nil : meta, mtime)
#else
        throw WebDavError.network("Native sync transport unavailable in standalone test build")
#endif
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
    private static let keychainSshKeyAccount = "ssh_private_key"
    private static let stateFileName = ".webdav_sync_state.json"

    private struct SyncRecord: Codable {
        var localSha256: String
        var remoteEtag: String?
        var remoteModified: String?
        var endpointFingerprint: String? = nil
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

    static func clearConfig() {
        UserDefaults.standard.removeObject(forKey: configDefaultsKey)
        deleteKeychainSecret(account: keychainAccount)
        deleteKeychainSecret(account: keychainSshKeyAccount)
    }

    static func statusSummary(for config: WebDavConfig = loadConfig()) -> String {
        if !config.isConfigured {
            return HubLanguage.text("Not configured")
        }
        let state: String
        if !config.enabled {
            state = HubLanguage.text("Disabled")
        } else {
            state = config.autoSync ? HubLanguage.text("Auto-sync") : HubLanguage.text("Manual sync")
        }
        return "\(config.syncProtocol.displayName) · \(state)"
    }

    private static func loadKeychainSecret(account: String) -> String {
        let query: [String: Any] = [
            kSecClass as String: kSecClassGenericPassword,
            kSecAttrService as String: keychainService,
            kSecAttrAccount as String: account,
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

    private static func saveKeychainSecret(_ secret: String, account: String) {
        let base: [String: Any] = [
            kSecClass as String: kSecClassGenericPassword,
            kSecAttrService as String: keychainService,
            kSecAttrAccount as String: account
        ]
        SecItemDelete(base as CFDictionary)
        guard !secret.isEmpty, let data = secret.data(using: .utf8) else { return }
        var item = base
        item[kSecValueData as String] = data
        item[kSecAttrAccessible as String] = kSecAttrAccessibleAfterFirstUnlockThisDeviceOnly
        SecItemAdd(item as CFDictionary, nil)
    }

    private static func deleteKeychainSecret(account: String) {
        let base: [String: Any] = [
            kSecClass as String: kSecClassGenericPassword,
            kSecAttrService as String: keychainService,
            kSecAttrAccount as String: account
        ]
        SecItemDelete(base as CFDictionary)
    }

    static func loadPassword() -> String {
        loadKeychainSecret(account: keychainAccount)
    }

    static func savePassword(_ password: String) {
        saveKeychainSecret(password, account: keychainAccount)
    }

    static func loadSshPrivateKey() -> String {
        loadKeychainSecret(account: keychainSshKeyAccount)
    }

    static func saveSshPrivateKey(_ privateKey: String) {
        saveKeychainSecret(privateKey.trimmingCharacters(in: .whitespacesAndNewlines), account: keychainSshKeyAccount)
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

    static func testConnection(
        config: WebDavConfig,
        password: String,
        sshPrivateKey: String = loadSshPrivateKey()
    ) async throws {
        guard config.isConfigured else { throw WebDavError.notConfigured }
        if config.syncProtocol != .webdav {
            let cancelFlag = SyncCancelFlag()
            try await withTaskCancellationHandler {
                try await Task.detached(priority: .userInitiated) {
                    let transport = try NativeSyncTransport(
                        config: config,
                        password: password,
                        sshPrivateKey: sshPrivateKey,
                        timeout: 15
                    )
                    try transport.testConnection(
                        remoteRoot: config.normalizedRemotePath(),
                        isCancelled: { cancelFlag.isCancelled }
                    )
                }.value
            } onCancel: {
                cancelFlag.cancel()
            }
            return
        }
        guard let url = makeURL(config: config, subpath: config.normalizedRemotePath()) else {
            throw WebDavError.invalidURL
        }
        var req = authorizedRequest(url: url, method: "PROPFIND", config: config, password: password, timeout: 15)
        req.setValue("0", forHTTPHeaderField: "Depth")
        let (_, resp) = try await URLSession.shared.data(for: req)
        let code = (resp as? HTTPURLResponse)?.statusCode ?? 0
        if code == 401 || code == 403 {
            throw WebDavError.authenticationFailed(code)
        }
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
        sshPrivateKey: String = loadSshPrivateKey(),
        requestTimeout: TimeInterval = 25
    ) async throws -> WebDavSyncSummary {
        guard config.isActive else { throw WebDavError.notConfigured }
        let key = remoteGameKey(for: game)
        await syncGate.acquire(key: key)
        do {
            let summary: WebDavSyncSummary
            if config.syncProtocol == .webdav {
                summary = try await performWebDavSyncGame(
                    game: game,
                    remoteKey: key,
                    storage: storage,
                    config: config,
                    password: password,
                    requestTimeout: requestTimeout
                )
            } else {
                let cancelFlag = SyncCancelFlag()
                summary = try await withTaskCancellationHandler {
                    try await Task.detached(priority: .userInitiated) {
                        try performNativeSyncGame(
                            game: game,
                            remoteKey: key,
                            storage: storage,
                            config: config,
                            password: password,
                            sshPrivateKey: sshPrivateKey,
                            requestTimeout: requestTimeout,
                            isCancelled: { cancelFlag.isCancelled }
                        )
                    }.value
                } onCancel: {
                    cancelFlag.cancel()
                }
            }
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
        password: String = loadPassword(),
        sshPrivateKey: String = loadSshPrivateKey()
    ) async throws -> WebDavSyncSummary {
        guard config.isActive else { throw WebDavError.notConfigured }
        let games = try await Task.detached(priority: .userInitiated) { try storage.installed() }.value
        var total = WebDavSyncSummary()
        for game in games {
            let part = try await syncGame(
                game: game,
                storage: storage,
                config: config,
                password: password,
                sshPrivateKey: sshPrivateKey
            )
            total.pulled += part.pulled
            total.pushed += part.pushed
            total.conflicts += part.conflicts
            total.skipped += part.skipped
        }
        return total
    }

    private static func shouldIgnoreFileName(_ name: String) -> Bool {
        if name.isEmpty || name.hasPrefix(".") { return true }
        let lower = name.lowercased()
        if lower.hasSuffix(".log") || lower.hasSuffix(".tmp") || lower.hasSuffix(".part") || lower.hasSuffix(".hub-edit.bak") {
            return true
        }
        if lower.contains(".conflict-") { return true }
        return false
    }

    private static func performNativeSyncGame(
        game: InstalledGame,
        remoteKey: String,
        storage: LibraryStorage,
        config: WebDavConfig,
        password: String,
        sshPrivateKey: String,
        requestTimeout: TimeInterval,
        isCancelled: () -> Bool
    ) throws -> WebDavSyncSummary {
        try storage.prepareSaveFolder(for: game)
        let localDir = storage.saveFolder(for: game)
        let remoteRoot = String(config.normalizedRemotePath().drop(while: { $0 == "/" }))
        let remoteGamePath = remoteRoot.isEmpty ? remoteKey : "\(remoteRoot)/\(remoteKey)"
        let fingerprint = config.serverFingerprint()

        let transport = try NativeSyncTransport(
            config: config,
            password: password,
            sshPrivateKey: sshPrivateKey,
            timeout: requestTimeout
        )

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
            if shouldIgnoreFileName(fileURL.lastPathComponent) { continue }
            guard let rel = try? ManagedFiles.relative(fileURL, under: localDir),
                  isSafeRelativeSaveKey(rel) else { continue }
            localFiles[rel] = fileURL
        }

        var remoteMap: [String: NativeRemoteEntry] = [:]
        func scanRemote(_ dir: String, _ prefix: String, _ depth: Int) throws {
            guard depth <= 8, !isCancelled() else { return }
            guard let entries = try transport.listDirectory(dir, parentRelPath: prefix, isCancelled: isCancelled) else {
                return
            }
            for entry in entries {
                if isCancelled() { throw WebDavError.cancelled }
                if shouldIgnoreFileName(entry.name) || entry.name == ".." || entry.name == "." { continue }
                if entry.isDirectory {
                    try scanRemote("\(dir)/\(entry.name)", entry.relativePath, depth + 1)
                } else if isSafeRelativeSaveKey(entry.relativePath) {
                    remoteMap[entry.relativePath] = entry
                }
            }
        }
        try scanRemote(remoteGamePath, "", 0)

        let allKeys = Set(localFiles.keys).union(remoteMap.keys).sorted()
        var summary = WebDavSyncSummary()
        var ensuredDirs: Set<String> = []

        func ensureParentDir(for relKey: String) throws {
            let parentRel = (relKey as NSString).deletingLastPathComponent
            let targetDir = (parentRel.isEmpty || parentRel == ".") ? remoteGamePath : "\(remoteGamePath)/\(parentRel)"
            if ensuredDirs.insert(targetDir).inserted {
                try transport.ensureDirectory(targetDir, isCancelled: isCancelled)
            }
        }

        func uploadWithConflictFallback(
            relKey: String,
            localURL: URL,
            localHash: String,
            expectedEtag: String?,
            createOnly: Bool
        ) throws {
            try ensureParentDir(for: relKey)
            let localData = try Data(contentsOf: localURL)
            let remoteFilePath = "\(remoteGamePath)/\(relKey)"
            do {
                let meta = try transport.upload(
                    remoteFilePath,
                    data: localData,
                    expectedEtag: expectedEtag,
                    createOnly: createOnly,
                    isCancelled: isCancelled
                )
                state[relKey] = SyncRecord(
                    localSha256: localHash,
                    remoteEtag: meta.etag ?? expectedEtag,
                    remoteModified: meta.lastModified,
                    endpointFingerprint: fingerprint
                )
                stateDirty = true
                summary.pushed += 1
            } catch WebDavError.httpStatus(412, _) {
                let parentPath = (remoteFilePath as NSString).deletingLastPathComponent
                let fileName = (remoteFilePath as NSString).lastPathComponent
                guard let fresh = try transport.listDirectory(parentPath, parentRelPath: "", isCancelled: isCancelled)?
                    .first(where: { !$0.isDirectory && $0.name == fileName }) else {
                    throw WebDavError.httpStatus(412, "PUT")
                }
                let remoteData = try transport.download(remoteFilePath, expected: fresh, isCancelled: isCancelled)
                let remoteHash = sha256Hex(data: remoteData)
                if remoteHash == localHash {
                    summary.skipped += 1
                } else {
                    let conflictURL = makeConflictURL(for: localURL)
                    try? fm.copyItem(at: localURL, to: conflictURL)
                    try fm.createDirectory(at: localURL.deletingLastPathComponent(), withIntermediateDirectories: true)
                    try remoteData.write(to: localURL, options: .atomic)
                    summary.conflicts += 1
                    summary.pulled += 1
                }
                state[relKey] = SyncRecord(
                    localSha256: remoteHash,
                    remoteEtag: fresh.etag,
                    remoteModified: fresh.lastModified,
                    endpointFingerprint: fingerprint
                )
                stateDirty = true
            }
        }

        for key in allKeys {
            if isCancelled() { throw WebDavError.cancelled }
            guard isSafeRelativeSaveKey(key) else { continue }
            let localURL = localFiles[key]
            let remoteItem = remoteMap[key]
            let rawPrev = state[key]
            let prev: SyncRecord? = (rawPrev?.endpointFingerprint == fingerprint) ? rawPrev : nil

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
                try uploadWithConflictFallback(
                    relKey: key,
                    localURL: localURL,
                    localHash: localHash,
                    expectedEtag: nil,
                    createOnly: true
                )
            } else if localURL == nil, let remoteItem {
                let dest = try ManagedFiles.destination(key, under: localDir)
                try fm.createDirectory(at: dest.deletingLastPathComponent(), withIntermediateDirectories: true)
                let data = try transport.download("\(remoteGamePath)/\(key)", expected: remoteItem, isCancelled: isCancelled)
                try data.write(to: dest, options: .atomic)
                state[key] = SyncRecord(
                    localSha256: sha256Hex(data: data),
                    remoteEtag: remoteItem.etag,
                    remoteModified: remoteItem.lastModified,
                    endpointFingerprint: fingerprint
                )
                stateDirty = true
                summary.pulled += 1
            } else if let localURL, let localHash, let remoteItem {
                if !localChanged && !remoteChanged {
                    summary.skipped += 1
                } else if localChanged && !remoteChanged {
                    try uploadWithConflictFallback(
                        relKey: key,
                        localURL: localURL,
                        localHash: localHash,
                        expectedEtag: remoteItem.etag,
                        createOnly: false
                    )
                } else if !localChanged && remoteChanged {
                    let data = try transport.download("\(remoteGamePath)/\(key)", expected: remoteItem, isCancelled: isCancelled)
                    let remoteHash = sha256Hex(data: data)
                    if remoteHash != localHash {
                        try fm.createDirectory(at: localURL.deletingLastPathComponent(), withIntermediateDirectories: true)
                        try data.write(to: localURL, options: .atomic)
                        summary.pulled += 1
                    } else {
                        summary.skipped += 1
                    }
                    state[key] = SyncRecord(
                        localSha256: remoteHash,
                        remoteEtag: remoteItem.etag,
                        remoteModified: remoteItem.lastModified,
                        endpointFingerprint: fingerprint
                    )
                    stateDirty = true
                } else {
                    let data = try transport.download("\(remoteGamePath)/\(key)", expected: remoteItem, isCancelled: isCancelled)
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
                    state[key] = SyncRecord(
                        localSha256: remoteHash,
                        remoteEtag: remoteItem.etag,
                        remoteModified: remoteItem.lastModified,
                        endpointFingerprint: fingerprint
                    )
                    stateDirty = true
                }
            }
        }

        var updated = loadConfig()
        updated.lastSyncTime = Date()
        saveConfig(updated)
        return summary
    }

    private static func performWebDavSyncGame(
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
        let fingerprint = config.serverFingerprint()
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
            if shouldIgnoreFileName(fileURL.lastPathComponent) { continue }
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
            remoteEntries.filter { !$0.isCollection && isSafeRelativeSaveKey($0.name) && !shouldIgnoreFileName(($0.name as NSString).lastPathComponent) }.map { ($0.name, $0) },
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
            let rawPrev = state[key]
            let prev: SyncRecord? = (rawPrev?.endpointFingerprint == nil || rawPrev?.endpointFingerprint == fingerprint) ? rawPrev : nil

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
                state[key] = SyncRecord(localSha256: localHash, remoteEtag: meta.etag, remoteModified: meta.lastModified, endpointFingerprint: fingerprint)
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
                state[key] = SyncRecord(localSha256: sha256Hex(data: data), remoteEtag: remoteItem.etag, remoteModified: remoteItem.lastModified, endpointFingerprint: fingerprint)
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
                        remoteModified: meta.lastModified ?? remoteItem.lastModified,
                        endpointFingerprint: fingerprint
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
                    state[key] = SyncRecord(localSha256: remoteHash, remoteEtag: remoteItem.etag, remoteModified: remoteItem.lastModified, endpointFingerprint: fingerprint)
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
                    state[key] = SyncRecord(localSha256: remoteHash, remoteEtag: remoteItem.etag, remoteModified: remoteItem.lastModified, endpointFingerprint: fingerprint)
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
        guard let url = URL(string: base + encodedPath),
              let scheme = url.scheme?.lowercased(),
              scheme == "http" || scheme == "https" else {
            return nil
        }
        return url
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
            if code == 401 || code == 403 {
                throw WebDavError.authenticationFailed(code)
            }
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
        if code == 401 || code == 403 {
            throw WebDavError.authenticationFailed(code)
        }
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
            if code == 401 || code == 403 {
                throw WebDavError.authenticationFailed(code)
            }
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
        if code == 401 || code == 403 {
            throw WebDavError.authenticationFailed(code)
        }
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

// MARK: - Two-Level Multi-Protocol Cloud Save Sync Settings UI

struct WebDavSettingsView: View {
    @Environment(\.hubThemeRevision) private var themeRevision
    @Environment(\.colorScheme) private var colorScheme
    var onChanged: () -> Void = {}
    @State private var savedConfig = WebDavSync.loadConfig()

    private func protocolColor(_ proto: SyncProtocol) -> Color {
        switch proto {
        case .smb: return Color(red: 0.10, green: 0.46, blue: 0.82)
        case .sftp: return Color(red: 0.18, green: 0.49, blue: 0.20)
        case .webdav: return Color(red: 0.96, green: 0.49, blue: 0.00)
        case .ftp: return Color(red: 0.56, green: 0.14, blue: 0.67)
        case .nfs: return Color(red: 0.00, green: 0.59, blue: 0.65)
        }
    }

    private func protocolSymbol(_ proto: SyncProtocol) -> String {
        switch proto {
        case .smb: return "server.rack"
        case .sftp: return "lock.fill"
        case .webdav: return "globe"
        case .ftp: return "tray.full.fill"
        case .nfs: return "list.bullet.rectangle.fill"
        }
    }

    private func protocolSubtitle(_ proto: SyncProtocol) -> String {
        switch proto {
        case .smb: return HubLanguage.text("Windows shares, Mac File Sharing, Samba and most NAS drives.")
        case .sftp: return HubLanguage.text("SSH file transfer: Linux servers, NAS, Macs with Remote Login")
        case .webdav: return HubLanguage.text("Synology, QNAP and other WebDAV servers.")
        case .ftp: return HubLanguage.text("FTP and FTPS servers, NAS devices and web hosts.")
        case .nfs: return HubLanguage.text("Network File System exports on Linux, NAS and Unix servers.")
        }
    }

    var body: some View {
        let _ = themeRevision
        List {
            Section {
                ForEach(SyncProtocol.uiOrder) { proto in
                    NavigationLink {
                        CloudSyncProtocolConfigView(targetProtocol: proto) {
                            savedConfig = WebDavSync.loadConfig()
                            onChanged()
                        }
                    } label: {
                        HStack(spacing: 12) {
                            Image(systemName: protocolSymbol(proto))
                                .font(.system(size: 16, weight: .semibold))
                                .foregroundColor(.white)
                                .frame(width: 34, height: 34)
                                .background(protocolColor(proto))
                                .clipShape(RoundedRectangle(cornerRadius: 8))
                            VStack(alignment: .leading, spacing: 2) {
                                HStack(spacing: 6) {
                                    Text(proto.displayName)
                                        .font(.body.weight(.semibold))
                                        .foregroundColor(HubTheme.text)
                                    if savedConfig.isConfigured && savedConfig.syncProtocol == proto {
                                        let fg = savedConfig.enabled ? HubTheme.primaryChip : HubTheme.neutral
                                        let bg = savedConfig.enabled ? HubTheme.primaryChipBackground : HubTheme.neutralBackground
                                        Text(LocalizedStringKey(savedConfig.enabled ? "Enabled" : "Disabled"))
                                            .font(.caption2.weight(.medium))
                                            .foregroundColor(fg)
                                            .padding(.horizontal, 7).padding(.vertical, 2)
                                            .background(bg)
                                            .clipShape(Capsule())
                                            .overlay(
                                                Capsule()
                                                    .strokeBorder(fg.opacity(colorScheme == .dark ? 0.26 : 0.16), lineWidth: 0.75)
                                            )
                                    }
                                }
                                Text(verbatim: protocolSubtitle(proto))
                                    .font(.caption)
                                    .foregroundColor(HubTheme.secondary)
                                    .fixedSize(horizontal: false, vertical: true)
                            }
                        }
                        .padding(.vertical, 3)
                    }
                }
            } header: {
                Text("Protocols")
            } footer: {
                Text("Not sure? Most NAS drives and computers sharing folders on your network use SMB.")
            }.listRowBackground(HubTheme.surface)
        }
        .listStyle(.insetGrouped).modifier(HubListStyle())
        .navigationTitle("Cloud Save Sync")
        .navigationBarTitleDisplayMode(.inline)
        .onAppear { savedConfig = WebDavSync.loadConfig() }
    }
}

private struct CloudSyncProtocolConfigView: View {
    @Environment(\.hubThemeRevision) private var themeRevision
    let targetProtocol: SyncProtocol
    let onChanged: () -> Void

    @State private var enabled = true
    @State private var autoSync = true
    @State private var serverURL = ""
    @State private var username = ""
    @State private var password = ""
    @State private var smbDomain = ""
    @State private var sshPrivateKey = ""
    @State private var tlsInsecure = false
    @State private var remotePath = WebDavConfig.defaultRemotePath
    @State private var lastSyncTime: Date?
    @State private var showPassword = false
    @State private var hasSavedConfig = false
    @State private var busy = false
    @State private var statusMessage: String?
    @State private var statusIsError = false
    @State private var confirmClear = false
    @State private var loadedOnce = false

    private let storage = LibraryStorage(documents: FileManager.default.urls(for: .documentDirectory, in: .userDomainMask)[0])

    private func loadInitial(force: Bool = false) {
        if loadedOnce && !force { return }
        loadedOnce = true
        let cfg = WebDavSync.loadConfig()
        let same = cfg.isConfigured && cfg.syncProtocol == targetProtocol
        hasSavedConfig = same
        enabled = same ? cfg.enabled : true
        autoSync = cfg.autoSync
        serverURL = same ? cfg.serverURL : ""
        username = same ? cfg.username : ""
        password = same ? WebDavSync.loadPassword() : ""
        smbDomain = same ? cfg.smbDomain : ""
        sshPrivateKey = same ? WebDavSync.loadSshPrivateKey() : ""
        tlsInsecure = same ? cfg.tlsInsecure : false
        remotePath = cfg.remotePath.isEmpty ? WebDavConfig.defaultRemotePath : cfg.remotePath
        lastSyncTime = same ? cfg.lastSyncTime : nil
    }

    private func draftConfig() -> WebDavConfig {
        let trimmedPath = remotePath.trimmingCharacters(in: .whitespacesAndNewlines)
        return WebDavConfig(
            enabled: enabled,
            autoSync: autoSync,
            serverURL: serverURL.trimmingCharacters(in: .whitespacesAndNewlines),
            username: targetProtocol.supportsAuth ? username.trimmingCharacters(in: .whitespacesAndNewlines) : "",
            remotePath: trimmedPath.isEmpty ? WebDavConfig.defaultRemotePath : trimmedPath,
            lastSyncTime: lastSyncTime,
            syncProtocol: targetProtocol,
            smbDomain: targetProtocol.supportsSmbDomain ? smbDomain.trimmingCharacters(in: .whitespacesAndNewlines) : "",
            tlsInsecure: targetProtocol.supportsTlsInsecure ? tlsInsecure : false
        )
    }

    private func saveDraft() -> WebDavConfig? {
        let cfg = draftConfig()
        if cfg.enabled && !cfg.isConfigured {
            statusIsError = true
            statusMessage = HubLanguage.text("Please enter a valid server URL.")
            return nil
        }
        if cfg.isConfigured {
            WebDavSync.saveConfig(cfg)
            WebDavSync.savePassword(targetProtocol.supportsAuth ? password : "")
            WebDavSync.saveSshPrivateKey(targetProtocol.supportsSshKey ? sshPrivateKey : "")
            hasSavedConfig = true
        } else {
            WebDavSync.clearConfig()
            hasSavedConfig = false
        }
        onChanged()
        return cfg
    }

    var body: some View {
        let _ = themeRevision
        List {
            Section {
                Toggle("Enable Save Sync", isOn: $enabled)
                Toggle("Auto-sync before launch and on exit", isOn: $autoSync)
                    .disabled(!enabled)
            } header: {
                Text("Sync options")
            }.listRowBackground(HubTheme.surface).disabled(busy)

            Section("Server") {
                VStack(alignment: .leading, spacing: 4) {
                    Text("Server URL").font(.caption).foregroundColor(HubTheme.secondary)
                    TextField("", text: $serverURL, prompt: Text(verbatim: targetProtocol.urlPlaceholder))
                        .keyboardType(.URL)
                        .textInputAutocapitalization(.never)
                        .disableAutocorrection(true)
                }
                if targetProtocol.supportsAuth {
                    VStack(alignment: .leading, spacing: 4) {
                        Text("Username").font(.caption).foregroundColor(HubTheme.secondary)
                        TextField("", text: $username)
                            .textInputAutocapitalization(.never)
                            .disableAutocorrection(true)
                    }
                    VStack(alignment: .leading, spacing: 4) {
                        Text(LocalizedStringKey(targetProtocol == .sftp ? "Password / Key Passphrase" : "Password"))
                            .font(.caption)
                            .foregroundColor(HubTheme.secondary)
                        HStack {
                            if showPassword {
                                TextField("", text: $password)
                                    .textInputAutocapitalization(.never)
                                    .disableAutocorrection(true)
                            } else {
                                SecureField("", text: $password)
                                    .textInputAutocapitalization(.never)
                                    .disableAutocorrection(true)
                            }
                            Button(LocalizedStringKey(showPassword ? "Hide password" : "Show password")) {
                                showPassword.toggle()
                            }
                            .font(.caption.weight(.medium))
                            .foregroundColor(HubTheme.primary)
                        }
                    }
                }
                if targetProtocol.supportsSmbDomain {
                    VStack(alignment: .leading, spacing: 4) {
                        Text("Domain / Workgroup (Optional)").font(.caption).foregroundColor(HubTheme.secondary)
                        TextField("", text: $smbDomain, prompt: Text(verbatim: "WORKGROUP"))
                            .textInputAutocapitalization(.never)
                            .disableAutocorrection(true)
                    }
                }
                if targetProtocol.supportsSshKey {
                    VStack(alignment: .leading, spacing: 4) {
                        HStack {
                            Text("SSH Private Key (Optional)").font(.caption).foregroundColor(HubTheme.secondary)
                            Spacer()
                            if !sshPrivateKey.isEmpty {
                                Button("Clear Key") { sshPrivateKey = "" }
                                    .font(.caption.weight(.medium))
                                    .foregroundColor(HubTheme.primary)
                            }
                        }
                        TextEditor(text: $sshPrivateKey)
                            .font(.system(.caption, design: .monospaced))
                            .frame(minHeight: 72, maxHeight: 120)
                            .disableAutocorrection(true)
                    }
                }
                if targetProtocol.supportsTlsInsecure {
                    Toggle("Allow Self-Signed TLS Certificate", isOn: $tlsInsecure)
                }
                VStack(alignment: .leading, spacing: 4) {
                    Text("Remote path").font(.caption).foregroundColor(HubTheme.secondary)
                    TextField("", text: $remotePath, prompt: Text(verbatim: WebDavConfig.defaultRemotePath))
                        .textInputAutocapitalization(.never)
                        .disableAutocorrection(true)
                }
            }.listRowBackground(HubTheme.surface).disabled(busy)

            Section {
                Button {
                    if saveDraft() != nil {
                        statusIsError = false
                        statusMessage = HubLanguage.text("Sync settings saved.")
                    }
                } label: {
                    HubActionLabel(title: "Save settings", symbol: "checkmark.circle", navigates: false)
                }
                .buttonStyle(.plain)
                .disabled(busy)

                Button {
                    runTest()
                } label: {
                    HStack {
                        HubActionLabel(title: "Test connection", symbol: "network", navigates: false)
                        if busy { ProgressView() }
                    }
                }
                .buttonStyle(.plain)
                .disabled(busy || !draftConfig().isConfigured)

                Button {
                    runSyncAll()
                } label: {
                    HStack {
                        HubActionLabel(title: "Sync all saves now", symbol: "arrow.triangle.2.circlepath", navigates: false)
                        if busy { ProgressView() }
                    }
                }
                .buttonStyle(.plain)
                .disabled(busy || !draftConfig().isActive)

                if hasSavedConfig {
                    Button {
                        confirmClear = true
                    } label: {
                        HubActionLabel(title: "Clear configuration", symbol: "trash", destructive: true, navigates: false)
                    }
                    .buttonStyle(.plain)
                    .disabled(busy)
                }

                if let statusMessage {
                    Text(statusMessage)
                        .font(.footnote)
                        .foregroundColor(statusIsError ? .red : HubTheme.success)
                }
                if let last = lastSyncTime {
                    HStack {
                        Text("Last synced")
                        Spacer()
                        Text(DateFormatter.localizedString(from: last, dateStyle: .short, timeStyle: .short))
                            .foregroundColor(HubTheme.secondary)
                    }
                }
            } footer: {
                Text("Credentials are stored securely in the iOS Keychain. Divergent edits are preserved as .conflict files.")
            }.listRowBackground(HubTheme.surface)
        }
        .listStyle(.insetGrouped).modifier(HubListStyle())
        .navigationTitle(targetProtocol.displayName)
        .navigationBarTitleDisplayMode(.inline)
        .navigationBarBackButtonHidden(busy)
        .onAppear { loadInitial() }
        .alert("Clear configuration", isPresented: $confirmClear) {
            Button("Cancel", role: .cancel) {}
            Button("Clear configuration", role: .destructive) {
                WebDavSync.clearConfig()
                loadInitial(force: true)
                statusIsError = false
                statusMessage = nil
                onChanged()
            }
        } message: {
            Text("Only removes local sync configuration. Local and remote saves are not deleted.")
        }
    }

    private func runTest() {
        let snapConfig = draftConfig()
        guard snapConfig.isConfigured else {
            statusIsError = true
            statusMessage = HubLanguage.text("Please enter a valid server URL.")
            return
        }
        busy = true
        statusIsError = false
        statusMessage = HubLanguage.text("Testing connection…")
        let snapPass = targetProtocol.supportsAuth ? password : ""
        let snapKey = targetProtocol.supportsSshKey ? sshPrivateKey.trimmingCharacters(in: .whitespacesAndNewlines) : ""
        Task {
            do {
                try await WebDavSync.testConnection(config: snapConfig, password: snapPass, sshPrivateKey: snapKey)
                await MainActor.run {
                    busy = false
                    statusIsError = false
                    statusMessage = HubLanguage.text("Connection succeeded.")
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
        guard let snapConfig = saveDraft(), snapConfig.isActive else { return }
        busy = true
        statusIsError = false
        statusMessage = HubLanguage.text("Syncing saves…")
        let snapPass = targetProtocol.supportsAuth ? password : ""
        let snapKey = targetProtocol.supportsSshKey ? sshPrivateKey.trimmingCharacters(in: .whitespacesAndNewlines) : ""
        let storage = storage
        let activity = BackgroundActivity(title: HubLanguage.text("Cloud Save Sync"))
        Task {
            do {
                let summary = try await WebDavSync.syncAllInstalled(
                    storage: storage,
                    config: snapConfig,
                    password: snapPass,
                    sshPrivateKey: snapKey
                )
                activity.end(.succeeded)
                await MainActor.run {
                    busy = false
                    lastSyncTime = WebDavSync.loadConfig().lastSyncTime
                    statusIsError = false
                    statusMessage = summary.formattedDescription
                    onChanged()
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
