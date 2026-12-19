import Foundation

enum UpdateCheck {
    static let storageKey = "hub.checkForUpdates"
    static let dismissedTagKey = "hub.dismissedUpdateTag"

    private static let apiBase = "https://api.github.com/repos/TomorrowX6/EushullyHub"
    static let storeAltSourceURL = URL(string: "https://eushully.000.moe/store/files/altstore/source.json")!
    static let sideStoreURL = URL(string: "sidestore://source?url=https%3A%2F%2Feushully.000.moe%2Fstore%2Ffiles%2Faltstore%2Fsource.json")!
    static let altStoreURL = URL(string: "altstore://source?url=https%3A%2F%2Feushully.000.moe%2Fstore%2Ffiles%2Faltstore%2Fsource.json")!

    struct Semver: Comparable, Sendable {
        let major: Int
        let minor: Int
        let patch: Int

        static func parse(_ raw: String) -> Semver? {
            var s = raw.trimmingCharacters(in: .whitespacesAndNewlines)
            if s.hasPrefix("v") || s.hasPrefix("V") { s.removeFirst() }
            if let dash = s.firstIndex(of: "-") { s = String(s[..<dash]) }
            if let plus = s.firstIndex(of: "+") { s = String(s[..<plus]) }
            let parts = s.split(separator: ".").compactMap { Int($0) }
            guard parts.count >= 2 else { return nil }
            return Semver(major: parts[0], minor: parts[1], patch: parts.count > 2 ? parts[2] : 0)
        }

        static func < (lhs: Semver, rhs: Semver) -> Bool {
            if lhs.major != rhs.major { return lhs.major < rhs.major }
            if lhs.minor != rhs.minor { return lhs.minor < rhs.minor }
            return lhs.patch < rhs.patch
        }
    }

    struct ReleaseInfo: Identifiable, Equatable, Sendable {
        var id: String { tag }
        let tag: String
        let title: String
        let notes: String
        let releaseURL: URL
        let ipaURLs: [URL]
        let ipaName: String
        let ipaSize: Int64
        let sha256: String?
    }

    enum CheckResult: Equatable, Sendable {
        case updateAvailable(ReleaseInfo)
        case upToDate
        case failed
    }

    private struct GitHubAsset: Decodable {
        let name: String
        let size: Int64?
        let browser_download_url: String
    }

    private struct GitHubRelease: Decodable {
        let tag_name: String
        let name: String?
        let body: String?
        let html_url: String?
        let assets: [GitHubAsset]?
    }

    private struct AltSourceVersion: Decodable {
        let version: String?
        let buildVersion: String?
        let localizedDescription: String?
        let downloadURL: String?
        let size: Int64?
        let sha256: String?
    }

    private struct AltSourceApp: Decodable {
        let bundleIdentifier: String?
        let version: String?
        let downloadURL: String?
        let size: Int64?
        let versionDescription: String?
        let versions: [AltSourceVersion]?
    }

    private struct AltSourceRoot: Decodable {
        let apps: [AltSourceApp]?
    }

    static var isAutoCheckEnabled: Bool {
        guard UserDefaults.standard.object(forKey: storageKey) != nil else { return true }
        return UserDefaults.standard.bool(forKey: storageKey)
    }

    static var currentMarketingVersion: String {
        (Bundle.main.object(forInfoDictionaryKey: "CFBundleShortVersionString") as? String) ?? "0.5.21"
    }

    static var currentVersionLabel: String {
        let ver = currentMarketingVersion
        return ver.hasPrefix("v") ? ver : "v\(ver)"
    }

    static var currentBuildNumber: Int {
        Int((Bundle.main.object(forInfoDictionaryKey: "CFBundleVersion") as? String) ?? "1") ?? 1
    }

    static func releaseURL(tag: String) -> URL {
        let clean = tag.addingPercentEncoding(withAllowedCharacters: .urlPathAllowed) ?? tag
        return URL(string: "https://github.com/TomorrowX6/EushullyHub/releases/tag/\(clean)")
            ?? URL(string: "https://github.com/TomorrowX6/EushullyHub/releases/latest")!
    }

    private static func isHexSHA256(_ value: String) -> Bool {
        let bytes = value.utf8
        return bytes.count == 64 && bytes.allSatisfy {
            (48...57).contains($0) || (65...70).contains($0) || (97...102).contains($0)
        }
    }

    private static func isNewer(remoteVersion: String, remoteBuild: Int?, currentVersion: String, currentBuild: Int) -> Bool {
        if let remoteSemver = Semver.parse(remoteVersion), let localSemver = Semver.parse(currentVersion) {
            if remoteSemver != localSemver {
                return remoteSemver > localSemver
            }
            if let remoteBuild, currentBuild > 1 {
                return remoteBuild > currentBuild
            }
            return false
        }
        if let remoteBuild, currentBuild > 1 {
            return remoteBuild > currentBuild
        }
        return false
    }

    static func parseGitHubRelease(_ data: Data) -> ReleaseInfo? {
        guard let rel = try? JSONDecoder().decode(GitHubRelease.self, from: data) else { return nil }
        let tag = rel.tag_name.trimmingCharacters(in: .whitespacesAndNewlines)
        guard !tag.isEmpty else { return nil }
        let title = (rel.name?.trimmingCharacters(in: .whitespacesAndNewlines)).flatMap { $0.isEmpty ? nil : $0 } ?? "EushullyHub \(tag)"
        let notes = rel.body?.trimmingCharacters(in: .whitespacesAndNewlines) ?? ""
        let htmlURL: URL = {
            if let raw = rel.html_url, raw.hasPrefix("https://"), let url = URL(string: raw) {
                return url
            }
            return releaseURL(tag: tag)
        }()

        var ipaURLs: [URL] = []
        var ipaName = "EushullyHub-\(tag)-ios-unsigned.ipa"
        var ipaSize: Int64 = 0
        if let assets = rel.assets {
            for asset in assets {
                if asset.name.lowercased().hasSuffix(".ipa"),
                   asset.browser_download_url.hasPrefix("https://"),
                   let url = URL(string: asset.browser_download_url) {
                    ipaURLs.append(url)
                    ipaName = asset.name
                    ipaSize = max(0, asset.size ?? 0)
                    break
                }
            }
        }
        return ReleaseInfo(
            tag: tag,
            title: title,
            notes: notes,
            releaseURL: htmlURL,
            ipaURLs: ipaURLs,
            ipaName: ipaName,
            ipaSize: ipaSize,
            sha256: nil
        )
    }

    static func parseAltStoreSource(_ data: Data, currentVersion: String, currentBuild: Int) -> ReleaseInfo? {
        guard let root = try? JSONDecoder().decode(AltSourceRoot.self, from: data),
              let app = root.apps?.first(where: { $0.bundleIdentifier == "io.github.eushullyhub" }) ?? root.apps?.first else {
            return nil
        }
        let latest = app.versions?.first
        guard let rawURL = latest?.downloadURL ?? app.downloadURL,
              rawURL.hasPrefix("https://"),
              let mirrorURL = URL(string: rawURL) else { return nil }
        let filename = mirrorURL.lastPathComponent
        guard filename.lowercased().hasSuffix(".ipa") else { return nil }

        let versionRaw = (latest?.version ?? app.version ?? "").trimmingCharacters(in: .whitespacesAndNewlines)
        guard !versionRaw.isEmpty else { return nil }
        let tag = versionRaw.hasPrefix("v") ? versionRaw : "v\(versionRaw)"
        let remoteBuild = latest?.buildVersion.flatMap(Int.init)
        guard isNewer(remoteVersion: versionRaw, remoteBuild: remoteBuild,
                      currentVersion: currentVersion, currentBuild: currentBuild) else {
            return nil
        }

        let sha = latest?.sha256.flatMap { isHexSHA256($0) ? $0.lowercased() : nil }
        let size = max(0, latest?.size ?? app.size ?? 0)
        let notes = (latest?.localizedDescription ?? app.versionDescription ?? "").trimmingCharacters(in: .whitespacesAndNewlines)
        var urls = [mirrorURL]
        if let ghURL = URL(string: "https://github.com/TomorrowX6/EushullyHub/releases/download/\(tag)/\(filename)"),
           ghURL != mirrorURL {
            urls.append(ghURL)
        }
        return ReleaseInfo(
            tag: tag,
            title: "EushullyHub \(tag)",
            notes: notes,
            releaseURL: releaseURL(tag: tag),
            ipaURLs: urls,
            ipaName: filename,
            ipaSize: size,
            sha256: sha
        )
    }

    static func mergeAltStoreMirror(_ release: ReleaseInfo, sourceData: Data?) -> ReleaseInfo {
        guard let data = sourceData,
              let root = try? JSONDecoder().decode(AltSourceRoot.self, from: data),
              let app = root.apps?.first(where: { $0.bundleIdentifier == "io.github.eushullyhub" }) ?? root.apps?.first else {
            return release
        }
        let latest = app.versions?.first
        guard let rawURL = latest?.downloadURL ?? app.downloadURL,
              rawURL.hasPrefix("https://"),
              let mirrorURL = URL(string: rawURL) else {
            return release
        }
        let mirrorVersion = (latest?.version ?? app.version ?? "").trimmingCharacters(in: .whitespacesAndNewlines)
        guard let remoteSem = Semver.parse(release.tag),
              let mirrorSem = Semver.parse(mirrorVersion),
              remoteSem == mirrorSem else {
            return release
        }

        var merged = [mirrorURL]
        for existing in release.ipaURLs where existing != mirrorURL {
            merged.append(existing)
        }
        let mirrorSha = latest?.sha256.flatMap { isHexSHA256($0) ? $0.lowercased() : nil }
        let mirrorSize = max(0, latest?.size ?? app.size ?? 0)
        return ReleaseInfo(
            tag: release.tag,
            title: release.title,
            notes: release.notes,
            releaseURL: release.releaseURL,
            ipaURLs: merged,
            ipaName: release.ipaName,
            ipaSize: release.ipaSize > 0 ? release.ipaSize : mirrorSize,
            sha256: release.sha256 ?? mirrorSha
        )
    }

    private static func fetch(_ url: URL, timeout: TimeInterval = 8) async -> Data? {
        var request = URLRequest(url: url, timeoutInterval: timeout)
        request.setValue("EushullyHub/\(currentMarketingVersion) (iOS)", forHTTPHeaderField: "User-Agent")
        request.setValue("application/vnd.github+json, application/json", forHTTPHeaderField: "Accept")
        guard let (data, response) = try? await URLSession.shared.data(for: request),
              (response as? HTTPURLResponse)?.statusCode == 200 else { return nil }
        return data
    }

    static func checkForUpdate() async -> CheckResult {
        let currentVer = currentMarketingVersion
        let currentBuild = currentBuildNumber

        if let data = await fetch(URL(string: "\(apiBase)/releases/latest")!, timeout: 8),
           let parsed = parseGitHubRelease(data) {
            if isNewer(remoteVersion: parsed.tag, remoteBuild: nil,
                       currentVersion: currentVer, currentBuild: currentBuild) {
                let mirrorData = await fetch(storeAltSourceURL, timeout: 4)
                return .updateAvailable(mergeAltStoreMirror(parsed, sourceData: mirrorData))
            }
            return .upToDate
        }

        if let storeData = await fetch(storeAltSourceURL, timeout: 8) {
            if let fromStore = parseAltStoreSource(storeData, currentVersion: currentVer, currentBuild: currentBuild) {
                return .updateAvailable(fromStore)
            }
            return .upToDate
        }
        return .failed
    }
}
