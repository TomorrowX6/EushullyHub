import Foundation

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
    var title: String {
        if !profile.IdentityMatched { return id }
        return profile.DisplayTitle.isEmpty ? id : profile.DisplayTitle
    }
}

enum LibraryError: LocalizedError {
    case missingGame
    case ambiguousGame
    case unsafeFolder
    case engine(String)

    var errorDescription: String? {
        switch self {
        case .missingGame: return NSLocalizedString("No game containing SYS4INI.BIN or SYS3INI.BIN was found.", comment: "")
        case .ambiguousGame: return NSLocalizedString("Import one game at a time.", comment: "")
        case .unsafeFolder: return NSLocalizedString("Game folders cannot contain symbolic links.", comment: "")
        case .engine(let message): return message
        }
    }
}

struct LibraryStorage {
    let documents: URL
    private let files = FileManager.default

    var games: URL { documents.appendingPathComponent("Games", isDirectory: true) }
    var saves: URL { documents.appendingPathComponent("Saves", isDirectory: true) }

    func prepare() throws {
        for folder in [games, saves] {
            try files.createDirectory(at: folder, withIntermediateDirectories: true)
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

    func importGame(_ source: URL) throws {
        let access = source.startAccessingSecurityScopedResource()
        defer { if access { source.stopAccessingSecurityScopedResource() } }
        try prepare()
        let staging = games.appendingPathComponent(".import-\(UUID().uuidString)", isDirectory: true)
        defer { try? files.removeItem(at: staging) }
        let name: String
        if try source.resourceValues(forKeys: [.isDirectoryKey]).isDirectory == true {
            try files.copyItem(at: source, to: staging)
            name = source.lastPathComponent
        } else {
            try files.createDirectory(at: staging, withIntermediateDirectories: false)
            var message = [CChar](repeating: 0, count: 1024)
            let capacity = Int32(message.count)
            guard eushully_extract_zip(source.path, staging.path, &message, capacity) == 0 else {
                throw LibraryError.engine(String(cString: message))
            }
            name = source.deletingPathExtension().lastPathComponent
        }
        _ = try recognize(folder: staging)
        let displayName = name.hasPrefix(".") || name.isEmpty ? "Imported Game" : name
        var destination = games.appendingPathComponent(displayName)
        var duplicate = 2
        while files.fileExists(atPath: destination.path) {
            destination = games.appendingPathComponent("\(displayName) (\(duplicate))")
            duplicate += 1
        }
        try files.moveItem(at: staging, to: destination)
    }

    private func recognize(folder: URL) throws -> InstalledGame {
        let keys: Set<URLResourceKey> = [.isDirectoryKey, .isRegularFileKey, .isSymbolicLinkKey]
        let info = try folder.resourceValues(forKeys: keys)
        guard info.isSymbolicLink != true else { throw LibraryError.unsafeFolder }
        guard info.isDirectory == true,
              let entries = files.enumerator(at: folder, includingPropertiesForKeys: Array(keys),
                                             options: .skipsHiddenFiles) else { throw LibraryError.missingGame }
        var roots = Set<URL>()
        for case let entry as URL in entries {
            let info = try entry.resourceValues(forKeys: keys)
            if info.isSymbolicLink == true { throw LibraryError.unsafeFolder }
            if info.isRegularFile == true &&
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
