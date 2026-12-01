import Foundation

enum HubLanguage {
    static func text(_ message: String) -> String { message }
}

struct HubCatalogGame {
    static let byID: [String: Self] = [:]
    func title(for locale: Locale) -> String { "" }
}

func eushully_extract_archive(_ source: String, _ destination: String,
                             _ password: UnsafePointer<CChar>?, _ message: UnsafeMutablePointer<CChar>,
                             _ capacity: Int32) -> Int32 { -1 }

func ome_probe_game(_ root: String, _ output: UnsafeMutablePointer<CChar>, _ capacity: Int32) -> Int32 {
    let ini = URL(fileURLWithPath: root).appendingPathComponent("SYS4INI.BIN")
    guard let id = try? String(contentsOf: ini, encoding: .utf8),
          let data = try? JSONSerialization.data(withJSONObject: [
              "ProfileId": id, "DisplayTitle": id, "EngineBuild": "", "CatalogTitle": id, "IdentityMatched": true
          ]),
          let json = String(data: data, encoding: .utf8), json.utf8CString.count <= Int(capacity)
    else { return -1 }
    for (index, byte) in json.utf8CString.enumerated() { output[index] = byte }
    return 0
}

@main
struct LibraryStorageTests {
    static func main() throws {
        let base = URL(fileURLWithPath: CommandLine.arguments[1], isDirectory: true)
        let files = FileManager.default
        let storage = LibraryStorage(documents: base.appendingPathComponent("Documents"))

        func source(_ id: String) throws -> URL {
            let dir = base.appendingPathComponent(id).appendingPathComponent("Game")
            try files.createDirectory(at: dir, withIntermediateDirectories: true)
            try Data(id.utf8).write(to: dir.appendingPathComponent("SYS4INI.BIN"))
            return dir
        }

        let first = try source("first")
        try storage.importGame(first)
        let initial = try storage.installed()
        precondition(initial.map(\.id) == ["Game"])
        let game = initial[0]
        let backup = game.root.appendingPathComponent(LibraryStorage.patchBackupName)
        try files.createDirectory(at: backup, withIntermediateDirectories: false)
        try files.copyItem(at: game.root.appendingPathComponent("SYS4INI.BIN"),
                           to: backup.appendingPathComponent("SYS4INI.BIN"))
        let patched = try storage.installed()
        precondition(patched.map(\.id) == ["Game"])
        let link = backup.appendingPathComponent("link")
        try files.createSymbolicLink(at: link, withDestinationURL: first)
        let unsafe = try storage.installed()
        precondition(unsafe.isEmpty)
        try files.removeItem(at: link)

        try storage.prepareSaveFolder(for: game)
        let saved = storage.saveFolder(for: game).appendingPathComponent("saved.dat")
        try Data([7]).write(to: saved)
        try storage.remove(game)
        let second = try source("second")
        try storage.importGame(second)
        let unrelated = try storage.installed()
        precondition(unrelated.map(\.id) == ["Game (2)"])
        precondition(files.fileExists(atPath: saved.path))
        try storage.importGame(first)
        let reinstalled = try storage.installed()
        precondition(reinstalled.first(where: { $0.id == "Game" })?.profile.ProfileId == "first")
        precondition(files.fileExists(atPath: saved.path))

        let online = try source("online")
        let legacy = storage.saves.appendingPathComponent("online")
        try files.createDirectory(at: legacy, withIntermediateDirectories: false)
        try storage.installOnline(online, at: storage.games.appendingPathComponent("online"), gameID: "online")
        let downloaded = try storage.installed()
        precondition(downloaded.first(where: { $0.id == "online (2)" })?.profile.ProfileId == "online")
        print("Library storage regressions passed")
    }
}
