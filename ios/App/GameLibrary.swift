import Foundation
import UniformTypeIdentifiers

struct GameProfile: Decodable {
    let ProfileId: String
    let DisplayTitle: String
    let EngineBuild: String
    let CatalogTitle: String
    let IdentityMatched: Bool
    let SaveSubdirectory: String?
}

struct InstalledGame: Identifiable {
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
    case archivePassword
    case engine(String)

    var errorDescription: String? {
        switch self {
        case .missingGame: return HubLanguage.text("No game containing SYS4INI.BIN or SYS3INI.BIN was found.")
        case .ambiguousGame: return HubLanguage.text("Import one game at a time.")
        case .unsafeFolder: return HubLanguage.text("Game and save folders cannot contain symbolic links.")
        case .archivePassword: return HubLanguage.text("A valid archive password is required.")
        case .engine(let message): return message
        }
    }
}

struct LibraryStorage {
    static let patchBackupName = ".eushullyhub_backup"
    let documents: URL
    private let files = FileManager.default

    static let archiveTypes: [UTType] = [
        .zip, .archive, .gzip,
        UTType(importedAs: "org.7-zip.7-zip-archive"),
        UTType(importedAs: "com.rarlab.rar-archive"),
        UTType(importedAs: "org.tukaani.xz-archive")
    ]

    var games: URL { documents.resolvingSymlinksInPath().appendingPathComponent("Games", isDirectory: true) }
    var saves: URL { documents.resolvingSymlinksInPath().appendingPathComponent("Saves", isDirectory: true) }

    static func checkedDirectory(_ directory: URL, under root: URL) throws -> URL {
        let base = root.standardizedFileURL
        let target = directory.standardizedFileURL
        guard target.pathComponents.starts(with: base.pathComponents) else { throw LibraryError.unsafeFolder }
        var result = base
        for part in target.pathComponents.dropFirst(base.pathComponents.count) {
            result.appendPathComponent(part, isDirectory: true)
            if (try? FileManager.default.destinationOfSymbolicLink(atPath: result.path)) != nil {
                throw LibraryError.unsafeFolder
            }
        }
        return result
    }

    func prepare() throws {
        for folder in [games, saves] {
            let safeFolder = try Self.checkedDirectory(folder, under: documents.resolvingSymlinksInPath())
            try files.createDirectory(at: safeFolder, withIntermediateDirectories: true)
        }
    }

    func installed() throws -> [InstalledGame] {
        try prepare()
        return try files.contentsOfDirectory(at: games, includingPropertiesForKeys: [.isDirectoryKey, .isSymbolicLinkKey],
                                             options: .skipsHiddenFiles)
            .compactMap { try? recognize(folder: $0) }
            .sorted { $0.title.localizedStandardCompare($1.title) == .orderedAscending }
    }

    func saveFolder(for game: InstalledGame) -> URL {
        saves.appendingPathComponent(game.id, isDirectory: true)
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

    func importGame(_ source: URL, password: String? = nil) throws {
        let access = source.startAccessingSecurityScopedResource()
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
            guard status == 0 else {
                throw LibraryError.engine(String(cString: message))
            }
            name = source.deletingPathExtension().lastPathComponent
        }
        let game = try recognize(folder: staging)
        let displayName = name.hasPrefix(".") || name.isEmpty ? "Imported Game" : name
        let destination = try installDestination(named: displayName, profile: game.profile)
        try files.moveItem(at: staging, to: destination)
    }

    func remove(_ game: InstalledGame) throws {
        try prepare()
        let target = try Self.checkedDirectory(game.folder, under: games)
        guard target.pathComponents.count == games.pathComponents.count + 1 else { throw LibraryError.unsafeFolder }
        let retained = try Self.checkedDirectory(saveFolder(for: game), under: saves)
        if files.fileExists(atPath: retained.path) {
            let owner = try saveOwnerFile(for: game.id)
            try files.createDirectory(at: owner.deletingLastPathComponent(), withIntermediateDirectories: true)
            let identity = game.profile.IdentityMatched ? game.profile.ProfileId : ""
            try Data(identity.utf8).write(to: owner, options: .atomic)
        }
        try files.removeItem(at: target)
    }

    func prepareSaveFolder(for game: InstalledGame) throws {
        try prepare()
        let target = try Self.checkedDirectory(saveFolder(for: game), under: saves)
        _ = try Self.checkedDirectory(saveFilesFolder(for: game), under: saves)
        try files.createDirectory(at: target, withIntermediateDirectories: true)
    }

    func prepareLaunch(for game: InstalledGame) throws {
        try prepareSaveFolder(for: game)
        let root = try Self.checkedDirectory(game.root, under: games)
        guard try root.resourceValues(forKeys: [.isDirectoryKey]).isDirectory == true else {
            throw LibraryError.missingGame
        }
    }

    func installOnline(_ staging: URL, at destination: URL, gameID: String) throws {
        let game = try recognize(folder: staging)
        guard game.profile.IdentityMatched, game.profile.ProfileId == gameID else {
            throw LibraryError.missingGame
        }
        let target = try installDestination(named: destination.lastPathComponent, profile: game.profile)
        try files.moveItem(at: staging, to: target)
    }

    private func saveOwnerFile(for key: String) throws -> URL {
        let owners = try Self.checkedDirectory(saves.appendingPathComponent(".owners"), under: saves)
        return owners.appendingPathComponent(key)
    }

    private func installDestination(named name: String, profile: GameProfile) throws -> URL {
        var index = 1
        while true {
            let key = index == 1 ? name : "\(name) (\(index))"
            let destination = games.appendingPathComponent(key)
            let retained = saves.appendingPathComponent(key)
            if !files.fileExists(atPath: destination.path),
               (try? Self.checkedDirectory(destination, under: games)) != nil,
               (try? Self.checkedDirectory(retained, under: saves)) != nil {
                if !files.fileExists(atPath: retained.path) { return destination }
                let owner = try saveOwnerFile(for: key)
                if profile.IdentityMatched, !profile.ProfileId.isEmpty,
                   let info = try? owner.resourceValues(forKeys: [.isRegularFileKey, .isSymbolicLinkKey]),
                   info.isRegularFile == true, info.isSymbolicLink != true,
                   (try? String(contentsOf: owner, encoding: .utf8)) == profile.ProfileId {
                    return destination
                }
            }
            index += 1
        }
    }

    private func recognize(folder: URL) throws -> InstalledGame {
        let keys: Set<URLResourceKey> = [.isDirectoryKey, .isRegularFileKey, .isSymbolicLinkKey]
        let info = try folder.resourceValues(forKeys: keys)
        guard info.isSymbolicLink != true else { throw LibraryError.unsafeFolder }
        guard info.isDirectory == true,
              let entries = files.enumerator(at: folder, includingPropertiesForKeys: Array(keys),
                                             options: []) else { throw LibraryError.missingGame }
        var roots = Set<URL>()
        for case let entry as URL in entries {
            let info = try entry.resourceValues(forKeys: keys)
            if info.isSymbolicLink == true { throw LibraryError.unsafeFolder }
            if info.isRegularFile == true &&
                !entry.pathComponents.dropFirst(folder.pathComponents.count).contains(where: {
                    $0.lowercased() == Self.patchBackupName
                }) &&
                ["SYS4INI.BIN", "SYS3INI.BIN"].contains(entry.lastPathComponent.uppercased()) {
                roots.insert(entry.deletingLastPathComponent())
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
        return InstalledGame(folder: folder, root: root, profile: profile)
    }
}
