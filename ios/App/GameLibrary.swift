import Darwin
import Foundation
import UniformTypeIdentifiers

struct GameProfile: Decodable, Sendable {
    let ProfileId: String
    let DisplayTitle: String
    let EngineBuild: String
    let CatalogTitle: String
    let IdentityMatched: Bool
    let SaveSubdirectory: String?
}

struct InstalledGame: Identifiable, Sendable {
    let folder: URL
    let root: URL
    let profile: GameProfile

    var id: String { folder.lastPathComponent }
    var catalog: HubCatalogGame? { profile.IdentityMatched ? HubCatalogGame.byID[profile.ProfileId] : nil }
    var title: String {
        if !profile.IdentityMatched { return id }
        return profile.DisplayTitle.isEmpty ? id : profile.DisplayTitle
    }

    func title(for locale: Locale) -> String { catalog?.title(for: locale) ?? title }
}

enum LibraryError: LocalizedError {
    case missingGame
    case ambiguousGame
    case unsafeFolder
    case saveOwnerConflict
    case unclaimedSaves
    case archivePassword
    case archiveStorage
    case alreadyInstalled
    case engine(String)

    var errorDescription: String? {
        switch self {
        case .missingGame: return HubLanguage.text("No game containing SYS4INI.BIN or SYS3INI.BIN was found.")
        case .ambiguousGame: return HubLanguage.text("Import one game at a time.")
        case .unsafeFolder: return HubLanguage.text("Game and save folders cannot contain symbolic links.")
        case .saveOwnerConflict: return HubLanguage.text("This save folder belongs to another game. Rename the game folder or import the game through the library.")
        case .unclaimedSaves: return HubLanguage.text("These saves have no recorded owner. Open Save files to recover them.")
        case .archivePassword: return HubLanguage.text("A valid archive password is required.")
        case .archiveStorage: return HubLanguage.text("Not enough free storage space.")
        case .alreadyInstalled: return HubLanguage.text("This game is already installed.")
        case .engine(let message): return message
        }
    }
}

struct LibraryStorage: Sendable {
    static let patchBackupName = ".eushullyhub_backup"
    private static let saveClaimName = ".eushullyhub-save-claim"
    private static let saveOwnerLock = NSLock()
    private struct SaveOwner: Codable {
        let profileID: String?
        let claim: UUID?
    }
    let documents: URL
    private var files: FileManager { FileManager.default }

    static let archiveTypes: [UTType] = {
        var types: [UTType] = [
            .zip, .archive, .gzip, .diskImage,
            UTType(importedAs: "org.7-zip.7-zip-archive"),
            UTType(importedAs: "com.rarlab.rar-archive"),
            UTType(importedAs: "org.tukaani.xz-archive"),
            UTType(importedAs: "io.github.eushullyhub.disc-mdf"),
            UTType(importedAs: "io.github.eushullyhub.disc-bin")
        ]
        for ext in ["iso", "mdf", "bin", "img"] {
            if let ut = UTType(filenameExtension: ext), !types.contains(ut) {
                types.append(ut)
            }
        }
        return types
    }()

    var games: URL { Self.canonicalURL(documents).appendingPathComponent("Games", isDirectory: true) }
    var saves: URL { Self.canonicalURL(documents).appendingPathComponent("Saves", isDirectory: true) }

    /// Resolves symlinks on the nearest existing ancestor and standardizes the URL
    /// without following symlinks on trailing non-existent components.
    /// Prevents false symlink errors on iOS/iPadOS (/var -> /private/var) and LiveContainer.
    static func canonicalURL(_ url: URL) -> URL {
        let standardized = url.standardizedFileURL
        let fm = FileManager.default
        var probe = standardized
        var tail: [String] = []
        while !fm.fileExists(atPath: probe.path) {
            let parent = probe.deletingLastPathComponent()
            if parent.path == probe.path { break }
            tail.append(probe.lastPathComponent)
            probe = parent
        }
        var resolved = probe.resolvingSymlinksInPath().standardizedFileURL
        for part in tail.reversed() {
            resolved.appendPathComponent(part)
        }
        return resolved.standardizedFileURL
    }

    /// Returns the path components of `url` strictly below `root`, tolerating symlinked
    /// ancestor prefixes above `root` (e.g. /var vs /private/var or LiveContainer paths)
    /// while refusing to follow any symlink at or below `root`.
    static func relativeComponents(of url: URL, under root: URL) -> [String]? {
        let base = canonicalURL(root)
        let basePath = base.path
        let rawBaseComponents = root.standardizedFileURL.pathComponents
        let targetComponents = url.standardizedFileURL.pathComponents

        if targetComponents.starts(with: base.pathComponents) {
            return Array(targetComponents.dropFirst(base.pathComponents.count))
        }
        if targetComponents.starts(with: rawBaseComponents) {
            return Array(targetComponents.dropFirst(rawBaseComponents.count))
        }

        let fm = FileManager.default
        var cursor = url.standardizedFileURL
        var suffix: [String] = []
        while true {
            if cursor.path == basePath ||
                ((try? fm.destinationOfSymbolicLink(atPath: cursor.path)) == nil && canonicalURL(cursor).path == basePath) {
                return suffix.reversed()
            }
            let parent = cursor.deletingLastPathComponent()
            if parent.path == cursor.path {
                return nil
            }
            suffix.append(cursor.lastPathComponent)
            cursor = parent
        }
    }

    static func checkedDirectory(_ directory: URL, under root: URL) throws -> URL {
        let base = canonicalURL(root)
        guard let relative = relativeComponents(of: directory, under: base) else {
            throw LibraryError.unsafeFolder
        }
        var result = base
        for part in relative {
            guard part != "." && part != ".." else { throw LibraryError.unsafeFolder }
            result.appendPathComponent(part, isDirectory: true)
            if (try? FileManager.default.destinationOfSymbolicLink(atPath: result.path)) != nil {
                throw LibraryError.unsafeFolder
            }
        }
        return result
    }

    func prepare() throws {
        for folder in [games, saves] {
            let safeFolder = try Self.checkedDirectory(folder, under: Self.canonicalURL(documents))
            try files.createDirectory(at: safeFolder, withIntermediateDirectories: true)
        }
    }

    func installed() throws -> [InstalledGame] {
        try prepare()
        return try files.contentsOfDirectory(at: games, includingPropertiesForKeys: [.isDirectoryKey, .isSymbolicLinkKey],
                                             options: .skipsHiddenFiles)
            .compactMap { entry in
                do {
                    return try recognize(folder: Self.checkedDirectory(entry, under: games))
                } catch {
                    NSLog("[EushullyHub] Skipping unrecognized game folder %@: %@",
                          entry.lastPathComponent, error.localizedDescription)
                    return nil
                }
            }
            .sorted { $0.title.localizedStandardCompare($1.title) == .orderedAscending }
    }

    func saveFolder(for game: InstalledGame) -> URL {
        saves.appendingPathComponent(game.id, isDirectory: true)
    }

    func swapSaveFolder(for game: InstalledGame, with replacement: URL) throws {
        let target = try Self.checkedDirectory(saveFolder(for: game), under: saves)
        let staged = try Self.checkedDirectory(replacement, under: saves)
        Self.saveOwnerLock.lock()
        defer { Self.saveOwnerLock.unlock() }
        guard renamex_np(target.path, staged.path, UInt32(RENAME_SWAP)) == 0 else {
            throw NSError(domain: NSPOSIXErrorDomain, code: Int(errno))
        }
    }

    func saveFilesFolder(for game: InstalledGame) -> URL {
        let base = saveFolder(for: game)
        let components = (game.profile.SaveSubdirectory ?? "")
            .split(separator: "/")
            .map(String.init)
            .filter { !$0.isEmpty && $0 != "." && $0 != ".." }
        return components.reduce(base) { url, part in
            url.appendingPathComponent(part, isDirectory: true)
        }
    }

    func importGame(_ source: URL, password: String? = nil, manageSecurityScope: Bool = true) throws {
        let access = manageSecurityScope && source.startAccessingSecurityScopedResource()
        defer { if access { source.stopAccessingSecurityScopedResource() } }
        try prepare()
        let staging = games.appendingPathComponent(".import-\(UUID().uuidString)", isDirectory: true)
        defer { try? files.removeItem(at: staging) }
        let name: String
        let info = try source.resourceValues(forKeys: [.isDirectoryKey, .isRegularFileKey, .isSymbolicLinkKey])
        guard info.isSymbolicLink != true else { throw LibraryError.unsafeFolder }
        if info.isDirectory == true {
            try files.copyItem(at: source, to: staging)
            name = source.lastPathComponent
        } else {
            guard info.isRegularFile == true else { throw LibraryError.missingGame }
            try files.createDirectory(at: staging, withIntermediateDirectories: false)
            if Iso9660Extractor.isDiscImage(source) {
                try Iso9660Extractor.extract(source, to: staging)
            } else {
                var message = [CChar](repeating: 0, count: 1024)
                let capacity = Int32(message.count)
                let status: Int32
                if let password = password {
                    status = password.withCString {
                        eushully_extract_archive(source.path, staging.path, $0, &message, capacity)
                    }
                } else {
                    status = eushully_extract_archive(source.path, staging.path, nil, &message, capacity)
                }
                if status == -2 { throw LibraryError.archivePassword }
                if status == -3 { throw LibraryError.archiveStorage }
                guard status == 0 else {
                    throw LibraryError.engine(String(cString: message))
                }
            }
            name = source.deletingPathExtension().lastPathComponent
        }
        let game = try recognize(folder: staging)
        let displayName = name.hasPrefix(".") || name.isEmpty ? "Imported Game" : name
        Self.saveOwnerLock.lock()
        defer { Self.saveOwnerLock.unlock() }
        let destination = try installDestination(named: displayName, profile: game.profile)
        try files.moveItem(at: staging, to: destination)
    }

    func remove(_ game: InstalledGame) throws {
        try prepare()
        let target = try Self.checkedDirectory(game.folder, under: games)
        guard target.pathComponents.count == games.pathComponents.count + 1 else { throw LibraryError.unsafeFolder }
        let retained = try Self.checkedDirectory(saveFolder(for: game), under: saves)
        Self.saveOwnerLock.lock()
        defer { Self.saveOwnerLock.unlock() }
        if files.fileExists(atPath: retained.path) {
            let owner = try saveOwnerFile(for: game.id)
            if let profile = profileID(game.profile), let record = try? saveOwner(at: owner), record.profileID == nil,
               let claim = try? saveClaim(in: target), record.claim == claim {
                try writeSaveOwner(SaveOwner(profileID: profile, claim: claim), to: owner)
            }
        }
        try files.removeItem(at: target)
    }

    func prepareSaveFolder(for game: InstalledGame) throws {
        try prepare()
        let target = try Self.checkedDirectory(saveFolder(for: game), under: saves)
        _ = try Self.checkedDirectory(saveFilesFolder(for: game), under: saves)
        Self.saveOwnerLock.lock()
        defer { Self.saveOwnerLock.unlock() }
        try prepareSaveOwnership(for: game, retainingSaves: files.fileExists(atPath: target.path))
        try files.createDirectory(at: target, withIntermediateDirectories: true)
    }

    func detachedLegacySaveSlots(for game: InstalledGame) throws -> [String] {
        let target = try Self.checkedDirectory(saveFolder(for: game), under: saves)
        Self.saveOwnerLock.lock()
        defer { Self.saveOwnerLock.unlock() }
        return try detachedLegacySaveSlots(for: game, target: target)
    }

    func claimLegacySaves(for game: InstalledGame, from sourceSlot: String? = nil) throws {
        try prepare()
        let target = try Self.checkedDirectory(saveFolder(for: game), under: saves)
        _ = try Self.checkedDirectory(saveFilesFolder(for: game), under: saves)
        Self.saveOwnerLock.lock()
        defer { Self.saveOwnerLock.unlock() }
        let folder = try Self.checkedDirectory(game.folder, under: games)
        let installed = try recognize(folder: folder)
        guard Self.canonicalURL(installed.root).path == Self.canonicalURL(game.root).path,
              installed.profile.ProfileId == game.profile.ProfileId,
              installed.profile.IdentityMatched == game.profile.IdentityMatched else { throw LibraryError.missingGame }
        if let sourceSlot, sourceSlot != game.id {
            guard try detachedLegacySaveSlots(for: game, target: target).contains(sourceSlot),
                  let emptyDirectories = try emptySaveDirectories(at: target) else {
                throw LibraryError.saveOwnerConflict
            }
            let source = saves.appendingPathComponent(sourceSlot, isDirectory: true)
            try prepareSaveOwnership(for: installed, retainingSaves: !emptyDirectories.isEmpty)
            for directory in emptyDirectories {
                if rmdir(directory.path) != 0 {
                    throw NSError(domain: NSPOSIXErrorDomain, code: Int(errno))
                }
            }
            try files.moveItem(at: source, to: target)
            return
        }
        let ownerFile = try saveOwnerFile(for: game.id)
        guard files.fileExists(atPath: target.path), try saveOwner(at: ownerFile) == nil else {
            throw LibraryError.saveOwnerConflict
        }
        guard try target.resourceValues(forKeys: [.isDirectoryKey]).isDirectory == true else {
            throw LibraryError.unsafeFolder
        }
        _ = try saveClaim(in: folder)
        try recordSaveOwnership(in: folder, ownerFile: ownerFile, profile: profileID(installed.profile))
    }

    private func detachedLegacySaveSlots(for game: InstalledGame, target: URL) throws -> [String] {
        guard let suffix = game.id.range(of: " (", options: .backwards) else { return [] }
        let name = String(game.id[..<suffix.lowerBound])
        guard (Self.saveSlotIndex(game.id, named: name) ?? 0) > 1,
              try emptySaveDirectories(at: target) != nil else { return [] }
        return try files.contentsOfDirectory(atPath: saves.path).compactMap { key -> (Int, String)? in
            guard let index = Self.saveSlotIndex(key, named: name), key.caseInsensitiveCompare(game.id) != .orderedSame,
                  let slot = try? Self.checkedDirectory(saves.appendingPathComponent(key), under: saves),
                  (try? slot.resourceValues(forKeys: [.isDirectoryKey]).isDirectory) == true,
                  let installed = try? Self.checkedDirectory(games.appendingPathComponent(key), under: games),
                  !files.fileExists(atPath: installed.path),
                  let owner = try? saveOwnerFile(for: key),
                  (try? files.destinationOfSymbolicLink(atPath: owner.path)) == nil,
                  !files.fileExists(atPath: owner.path) else { return nil }
            return (index, key)
        }.sorted { $0.0 < $1.0 }.map { $0.1 }
    }

    private func emptySaveDirectories(at target: URL) throws -> [URL]? {
        guard files.fileExists(atPath: target.path) else { return [] }
        let keys: Set<URLResourceKey> = [.isDirectoryKey, .isSymbolicLinkKey]
        let root = try target.resourceValues(forKeys: keys)
        guard root.isDirectory == true, root.isSymbolicLink != true else { return nil }
        var failure: Error?
        guard let entries = files.enumerator(at: target, includingPropertiesForKeys: Array(keys), options: [],
                                             errorHandler: { _, error in failure = error; return false }) else {
            return nil
        }
        var directories = [target]
        for case let entry as URL in entries {
            let info = try entry.resourceValues(forKeys: keys)
            guard info.isDirectory == true, info.isSymbolicLink != true else { return nil }
            directories.append(entry)
        }
        if let failure { throw failure }
        return Array(directories.reversed())
    }

    func prepareLaunch(for game: InstalledGame) throws {
        let root = try Self.checkedDirectory(game.root, under: games)
        guard try root.resourceValues(forKeys: [.isDirectoryKey]).isDirectory == true else {
            throw LibraryError.missingGame
        }
        try prepareSaveFolder(for: game)
    }

    func requireOnlineGameNotInstalled(_ gameID: String) throws {
        if try installed().contains(where: { profileID($0.profile) == gameID }) {
            throw LibraryError.alreadyInstalled
        }
    }

    static func excludeFromBackup(_ directory: URL) throws {
        var directory = directory
        var values = URLResourceValues()
        values.isExcludedFromBackup = true
        try directory.setResourceValues(values)
    }

    func installOnline(_ staging: URL, gameID: String) throws {
        let game = try recognize(folder: staging)
        guard game.profile.IdentityMatched, game.profile.ProfileId == gameID else {
            throw LibraryError.missingGame
        }
        Self.saveOwnerLock.lock()
        defer { Self.saveOwnerLock.unlock() }
        try requireOnlineGameNotInstalled(gameID)
        let target = try installDestination(named: gameID, profile: game.profile)
        try Self.excludeFromBackup(staging)
        try files.moveItem(at: staging, to: target)
    }

    private func saveOwnerFile(for key: String) throws -> URL {
        let owners = try Self.checkedDirectory(saves.appendingPathComponent(".owners"), under: saves)
        return owners.appendingPathComponent(key)
    }

    private func metadata(at url: URL) throws -> Data? {
        if (try? files.destinationOfSymbolicLink(atPath: url.path)) != nil {
            throw LibraryError.unsafeFolder
        }
        guard files.fileExists(atPath: url.path) else { return nil }
        let info = try url.resourceValues(forKeys: [.isRegularFileKey])
        guard info.isRegularFile == true else { throw LibraryError.unsafeFolder }
        return try Data(contentsOf: url)
    }

    private func saveOwner(at url: URL) throws -> SaveOwner? {
        guard let data = try metadata(at: url) else { return nil }
        if let owner = try? JSONDecoder().decode(SaveOwner.self, from: data) { return owner }
        let legacy = String(data: data, encoding: .utf8)
        return SaveOwner(profileID: legacy?.isEmpty == false ? legacy : nil, claim: nil)
    }

    private func profileID(_ profile: GameProfile) -> String? {
        profile.IdentityMatched && !profile.ProfileId.isEmpty ? profile.ProfileId : nil
    }

    private func saveClaim(in folder: URL) throws -> UUID? {
        try metadata(at: folder.appendingPathComponent(Self.saveClaimName))
            .flatMap { String(data: $0, encoding: .utf8) }
            .flatMap { UUID(uuidString: $0) }
    }

    private func prepareSaveOwnership(for game: InstalledGame, retainingSaves: Bool) throws {
        let folder = try Self.checkedDirectory(game.folder, under: games)
        let ownerFile = try saveOwnerFile(for: game.id)
        let profile = profileID(game.profile)

        let claim = try saveClaim(in: folder)
        let owner = try saveOwner(at: ownerFile)
        if let owner {
            if let claim, owner.claim == claim,
               profile == nil || profile == owner.profileID || owner.profileID == nil {
                if let profile, owner.profileID == nil {
                    try writeSaveOwner(SaveOwner(profileID: profile, claim: claim), to: ownerFile)
                }
                return
            }
            if retainingSaves && (profile == nil || owner.profileID != profile) {
                throw LibraryError.saveOwnerConflict
            }
        } else if retainingSaves {
            throw LibraryError.unclaimedSaves
        }
        try recordSaveOwnership(in: folder, ownerFile: ownerFile, profile: profile)
    }

    private func recordSaveOwnership(in folder: URL, ownerFile: URL, profile: String?) throws {
        let newClaim = UUID()
        try Data(newClaim.uuidString.utf8).write(to: folder.appendingPathComponent(Self.saveClaimName), options: .atomic)
        try writeSaveOwner(SaveOwner(profileID: profile, claim: newClaim), to: ownerFile)
    }

    private func writeSaveOwner(_ owner: SaveOwner, to url: URL) throws {
        try files.createDirectory(at: url.deletingLastPathComponent(), withIntermediateDirectories: true)
        try JSONEncoder().encode(owner).write(to: url, options: .atomic)
    }

    private static func saveSlotIndex(_ key: String, named name: String) -> Int? {
        if key.caseInsensitiveCompare(name) == .orderedSame { return 1 }
        guard let start = key.range(of: name + " (", options: [.anchored, .caseInsensitive]),
              key.last == ")", start.upperBound < key.endIndex,
              let index = Int(key[start.upperBound..<key.index(before: key.endIndex)]),
              index > 1, key.caseInsensitiveCompare("\(name) (\(index))") == .orderedSame else { return nil }
        return index
    }

    private func installDestination(named name: String, profile: GameProfile) throws -> URL {
        func slot(_ index: Int) -> String { index == 1 ? name : "\(name) (\(index))" }
        func available(_ key: String) -> URL? {
            let destination = games.appendingPathComponent(key)
            let retained = saves.appendingPathComponent(key)
            guard !files.fileExists(atPath: destination.path),
                  (try? Self.checkedDirectory(destination, under: games)) != nil,
                  (try? Self.checkedDirectory(retained, under: saves)) != nil else { return nil }
            return destination
        }
        if let expected = profileID(profile) {
            let savedSlots = try files.contentsOfDirectory(atPath: saves.path)
                .compactMap { Self.saveSlotIndex($0, named: name) }.sorted()
            for index in savedSlots {
                let key = slot(index)
                guard let destination = available(key), files.fileExists(atPath: saves.appendingPathComponent(key).path),
                      let owner = try? saveOwnerFile(for: key), let record = try? saveOwner(at: owner),
                      record.profileID == expected else { continue }
                return destination
            }
        }
        var index = 1
        while true {
            let key = slot(index)
            if let destination = available(key), !files.fileExists(atPath: saves.appendingPathComponent(key).path) {
                return destination
            }
            index += 1
        }
    }

    private static let ignoredIniBackupDirNames: Set<String> = [
        patchBackupName, "backup", "bak", "orig", "original", "old"
    ]

    private func directoryContainsAlfArchive(_ dir: URL) -> Bool {
        guard let children = try? files.contentsOfDirectory(
            at: dir,
            includingPropertiesForKeys: [.isRegularFileKey, .isSymbolicLinkKey],
            options: .skipsHiddenFiles
        ) else { return false }
        return children.contains { item in
            let vals = try? item.resourceValues(forKeys: [.isRegularFileKey, .isSymbolicLinkKey])
            return vals?.isRegularFile == true &&
                vals?.isSymbolicLink != true &&
                item.pathExtension.caseInsensitiveCompare("alf") == .orderedSame
        }
    }

    private func recognize(folder: URL) throws -> InstalledGame {
        let canonicalFolder = Self.canonicalURL(folder)
        let keys: Set<URLResourceKey> = [.isDirectoryKey, .isRegularFileKey, .isSymbolicLinkKey]
        let info = try canonicalFolder.resourceValues(forKeys: keys)
        guard info.isSymbolicLink != true else { throw LibraryError.unsafeFolder }
        guard info.isDirectory == true,
              let entries = files.enumerator(at: canonicalFolder, includingPropertiesForKeys: Array(keys),
                                             options: []) else { throw LibraryError.missingGame }
        var roots = Set<URL>()
        for case let entry as URL in entries {
            let info = try entry.resourceValues(forKeys: keys)
            if info.isSymbolicLink == true { throw LibraryError.unsafeFolder }
            let relParts = Self.relativeComponents(of: entry, under: canonicalFolder) ?? []
            if info.isRegularFile == true &&
                !relParts.dropLast().contains(where: {
                    Self.ignoredIniBackupDirNames.contains($0.lowercased())
                }) &&
                ["SYS5INI.BIN", "SYS4INI.BIN", "SYS3INI.BIN"].contains(entry.lastPathComponent.uppercased()) {
                roots.insert(Self.canonicalURL(entry.deletingLastPathComponent()))
            }
        }
        if roots.count > 1 {
            // When an imported game folder includes an extra SYS*INI.BIN inside a patch/doc subfolder
            // alongside one true game root containing .ALF archives, select the unique archive-bearing root.
            let archiveRoots = roots.filter { directoryContainsAlfArchive($0) }
            if archiveRoots.count == 1 {
                roots = archiveRoots
            }
        }
        guard roots.count <= 1 else { throw LibraryError.ambiguousGame }
        guard let root = roots.first else { throw LibraryError.missingGame }
        var result = [CChar](repeating: 0, count: 8192)
        let capacity = Int32(result.count)
        let status = ome_probe_game(root.path, &result, capacity)
        let JSON = String(cString: result)
        guard status == 0 else { throw LibraryError.engine(JSON) }
        let profile = try JSONDecoder().decode(GameProfile.self, from: Data(JSON.utf8))
        return InstalledGame(folder: canonicalFolder, root: root, profile: profile)
    }
}
