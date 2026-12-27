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
              "ProfileId": id, "DisplayTitle": id, "EngineBuild": "", "CatalogTitle": id,
              "IdentityMatched": id != "unidentified"
          ]),
          let json = String(data: data, encoding: .utf8), json.utf8CString.count <= Int(capacity)
    else { return -1 }
    for (index, byte) in json.utf8CString.enumerated() { output[index] = byte }
    return 0
}

@main
struct LibraryStorageTests {
    static func testGamepadProfiles() {
        let gameID = UUID().uuidString
        defer { GamepadProfiles.reset(gameID) }
        var profile = GamepadProfile()
        precondition(profile.binding(for: "↑") == .key(38))
        precondition(profile.binding(for: "↑").selecting(.joyButton) == PadAction(kind: .joyButton))
        profile.bindings["↑"] = PadAction(kind: .joyButton, code: 38)
        profile.bindings["X"] = PadAction(kind: .joyButton, code: 31)
        profile.controls[0].action = PadAction(kind: .joyButton, code: -1)
        GamepadProfiles.save(profile, for: gameID)

        let restored = GamepadProfiles.load(gameID)
        precondition(restored.binding(for: "↑") == PadAction())
        precondition(restored.binding(for: "X") == PadAction(kind: .joyButton, code: 31))
        precondition(restored.controls[0].action == PadAction())
        print("Gamepad profile regressions passed")
    }

    static func main() throws {
        testGamepadProfiles()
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
        let alias = storage.games.appendingPathComponent("Alias")
        try files.createSymbolicLink(at: alias, withDestinationURL: first)
        let withoutAlias = try storage.installed()
        precondition(withoutAlias.map(\.id) == ["Game"])
        try files.removeItem(at: alias)
        let link = backup.appendingPathComponent("link")
        try files.createSymbolicLink(at: link, withDestinationURL: first)
        let unsafe = try storage.installed()
        precondition(unsafe.isEmpty)
        try files.removeItem(at: link)

        try storage.prepareSaveFolder(for: game)
        let saved = storage.saveFolder(for: game).appendingPathComponent("saved.dat")
        try Data([7]).write(to: saved)
        let stagedSaves = storage.saves.appendingPathComponent(".test-swap")
        try files.createDirectory(at: stagedSaves, withIntermediateDirectories: false)
        let stagedFile = stagedSaves.appendingPathComponent("saved.dat")
        try Data([8]).write(to: stagedFile)
        try storage.swapSaveFolder(for: game, with: stagedSaves)
        let activeSaves = try Data(contentsOf: saved)
        let previousSaves = try Data(contentsOf: stagedFile)
        precondition(activeSaves == Data([8]) && previousSaves == Data([7]))
        try files.removeItem(at: stagedSaves)
        do {
            try storage.swapSaveFolder(for: game, with: stagedSaves)
            preconditionFailure("A missing replacement must not remove the active saves")
        } catch let error as NSError {
            precondition(error.domain == NSPOSIXErrorDomain)
        }
        precondition(files.fileExists(atPath: saved.path))
        let ini = game.root.appendingPathComponent("SYS4INI.BIN")
        try Data("unidentified".utf8).write(to: ini)
        let patchedProfile = try storage.installed()[0]
        precondition(!patchedProfile.profile.IdentityMatched)
        try storage.prepareSaveFolder(for: patchedProfile)
        try Data("first".utf8).write(to: ini)
        try storage.remove(game)
        let second = try source("second")
        let marker = storage.saves.appendingPathComponent(".owners").appendingPathComponent("Game")
        let originalOwner = try Data(contentsOf: marker)
        try files.copyItem(at: second, to: game.folder)
        let copied = try storage.installed()[0]
        precondition(copied.profile.ProfileId == "second")
        do {
            try storage.prepareLaunch(for: copied)
            preconditionFailure("A Files copy cannot open another game's retained saves")
        } catch LibraryError.saveOwnerConflict {}
        try storage.remove(copied)
        let retainedOwner = try Data(contentsOf: marker)
        precondition(retainedOwner == originalOwner)
        try storage.importGame(second)
        let unrelated = try storage.installed()
        precondition(unrelated.map(\.id) == ["Game (2)"])
        precondition(files.fileExists(atPath: saved.path))
        try storage.importGame(first)
        let reinstalled = try storage.installed()
        let restored = reinstalled.first(where: { $0.id == "Game" })
        precondition(restored?.profile.ProfileId == "first")
        try storage.prepareSaveFolder(for: restored!)
        precondition(files.fileExists(atPath: saved.path))

        for reopenAfterRestore in [false, true] {
            let name = "Patched-\(reopenAfterRestore)"
            let directory = storage.games.appendingPathComponent(name)
            try files.createDirectory(at: directory, withIntermediateDirectories: false)
            let ini = directory.appendingPathComponent("SYS4INI.BIN")
            try Data("unidentified".utf8).write(to: ini)
            let patched = try storage.installed().first(where: { $0.id == name })!
            try storage.prepareSaveFolder(for: patched)
            let retained = storage.saveFolder(for: patched).appendingPathComponent("keep.dat")
            try Data([9]).write(to: retained)
            try Data(name.utf8).write(to: ini)
            let recognized = try storage.installed().first(where: { $0.id == name })!
            if reopenAfterRestore { try storage.prepareSaveFolder(for: recognized) }
            try storage.remove(recognized)
            let reinstall = try source(name)
            try storage.installOnline(reinstall, gameID: name)
            let sameGame = try storage.installed().first(where: { $0.id == name })!
            try storage.prepareSaveFolder(for: sameGame)
            precondition(files.fileExists(atPath: retained.path))
        }

        try storage.remove(restored!)
        try files.removeItem(at: storage.saveFolder(for: restored!))
        try storage.importGame(second)
        let reclaimed = try storage.installed().first(where: { $0.id == "Game" })!
        precondition(reclaimed.profile.ProfileId == "second")
        try storage.prepareLaunch(for: reclaimed)
        precondition(!files.fileExists(atPath: saved.path))

        let suffixed = try storage.installed().first(where: { $0.id == "Game (2)" })!
        try storage.prepareLaunch(for: suffixed)
        let suffixedSave = storage.saveFolder(for: suffixed).appendingPathComponent("suffix.dat")
        try Data([10]).write(to: suffixedSave)
        try storage.remove(suffixed)
        try storage.remove(reclaimed)
        try files.removeItem(at: storage.saveFolder(for: reclaimed))
        try storage.importGame(second)
        let recoveredSuffix = try storage.installed().first(where: { $0.profile.ProfileId == "second" })!
        precondition(recoveredSuffix.id == "Game (2)")
        try storage.prepareLaunch(for: recoveredSuffix)
        precondition(files.fileExists(atPath: suffixedSave.path))

        let legacyGame = storage.games.appendingPathComponent("Legacy")
        let legacySaves = storage.saves.appendingPathComponent("Legacy")
        let legacySave = legacySaves.appendingPathComponent("legacy.dat")
        let legacyMarker = storage.saves.appendingPathComponent(".owners/Legacy")
        try files.createDirectory(at: legacySaves, withIntermediateDirectories: false)
        try Data([11]).write(to: legacySave)
        try files.copyItem(at: second, to: legacyGame)
        let replacement = try storage.installed().first(where: { $0.id == "Legacy" })!
        do {
            try storage.prepareLaunch(for: replacement)
            preconditionFailure("Legacy saves must be claimed explicitly")
        } catch LibraryError.unclaimedSaves {}
        try storage.remove(replacement)
        precondition(!files.fileExists(atPath: legacyMarker.path))
        try files.copyItem(at: first, to: legacyGame)
        let original = try storage.installed().first(where: { $0.id == "Legacy" })!
        do {
            try storage.claimLegacySaves(for: replacement)
            preconditionFailure("A stale game entry cannot claim legacy saves for a replacement")
        } catch LibraryError.missingGame {}
        try storage.claimLegacySaves(for: original)
        try storage.prepareLaunch(for: original)
        let legacyContents = try Data(contentsOf: legacySave)
        precondition(legacyContents == Data([11]))
        let claimedMarker = try Data(contentsOf: legacyMarker)
        do {
            try storage.claimLegacySaves(for: original)
            preconditionFailure("A recorded owner cannot be replaced by legacy recovery")
        } catch LibraryError.saveOwnerConflict {}
        let preservedMarker = try Data(contentsOf: legacyMarker)
        precondition(claimedMarker == preservedMarker)

        let online = try source("online")
        let legacy = storage.saves.appendingPathComponent("online")
        try files.createDirectory(at: legacy, withIntermediateDirectories: false)
        let occupyingGame = storage.games.appendingPathComponent("online")
        try files.copyItem(at: first, to: occupyingGame)
        try storage.installOnline(online, gameID: "online")
        let duplicate = try source("online")
        do {
            try storage.installOnline(duplicate, gameID: "online")
            preconditionFailure("The same online profile must not install twice")
        } catch LibraryError.alreadyInstalled {}
        try files.removeItem(at: occupyingGame)
        let downloaded = try storage.installed()
        precondition(downloaded.first(where: { $0.id == "online (2)" })?.profile.ProfileId == "online")
        let reinstalledOnline = downloaded.first(where: { $0.id == "online (2)" })!
        let detachedSave = legacy.appendingPathComponent("detached.dat")
        try Data([12]).write(to: detachedSave)
        try storage.prepareSaveFolder(for: reinstalledOnline)
        let recoverySlots = try storage.detachedLegacySaveSlots(for: reinstalledOnline)
        precondition(recoverySlots == ["online"])
        precondition(files.fileExists(atPath: detachedSave.path))
        let destination = storage.saveFolder(for: reinstalledOnline)
        let subfolder = destination.appendingPathComponent("Save")
        try files.createDirectory(at: subfolder, withIntermediateDirectories: false)
        let newSave = subfolder.appendingPathComponent("new.dat")
        try Data([13]).write(to: newSave)
        do {
            try storage.claimLegacySaves(for: reinstalledOnline, from: "online")
            preconditionFailure("Detached legacy recovery cannot replace new saves")
        } catch LibraryError.saveOwnerConflict {}
        precondition(files.fileExists(atPath: detachedSave.path) && files.fileExists(atPath: newSave.path))
        try files.removeItem(at: newSave)
        let nestedRecoverySlots = try storage.detachedLegacySaveSlots(for: reinstalledOnline)
        precondition(nestedRecoverySlots == ["online"])
        try storage.claimLegacySaves(for: reinstalledOnline, from: "online")
        try storage.prepareLaunch(for: reinstalledOnline)
        let detachedContents = try Data(contentsOf: destination.appendingPathComponent("detached.dat"))
        precondition(detachedContents == Data([12]))
        precondition(!files.fileExists(atPath: legacy.path))

        let localSource = base.appendingPathComponent("LocalLegacy")
        try files.copyItem(at: first, to: localSource)
        let localFolder = storage.games.appendingPathComponent("LocalLegacy")
        try files.copyItem(at: localSource, to: localFolder)
        let localOriginal = try storage.installed().first(where: { $0.id == "LocalLegacy" })!
        let localSaveFolder = storage.saveFolder(for: localOriginal)
        try files.createDirectory(at: localSaveFolder, withIntermediateDirectories: false)
        try Data([14]).write(to: localSaveFolder.appendingPathComponent("prior.dat"))
        try storage.remove(localOriginal)
        try storage.importGame(localSource)
        let localReinstall = try storage.installed().first(where: { $0.id == "LocalLegacy (2)" })!
        let localSlots = try storage.detachedLegacySaveSlots(for: localReinstall)
        precondition(localSlots == ["LocalLegacy"])
        try storage.claimLegacySaves(for: localReinstall, from: "LocalLegacy")
        try storage.prepareLaunch(for: localReinstall)
        let localSave = storage.saveFolder(for: localReinstall).appendingPathComponent("prior.dat")
        let localContents = try Data(contentsOf: localSave)
        precondition(localContents == Data([14]))

        // Verify game folder with backup/ and patch/ extra SYS4INI.BIN alongside archive-bearing root is recognized
        let veritaDir = base.appendingPathComponent("VeritaWithExtras")
        try files.createDirectory(at: veritaDir.appendingPathComponent("backup"), withIntermediateDirectories: true)
        try files.createDirectory(at: veritaDir.appendingPathComponent("patch"), withIntermediateDirectories: true)
        try Data("verita".utf8).write(to: veritaDir.appendingPathComponent("SYS4INI.BIN"))
        try Data("alf".utf8).write(to: veritaDir.appendingPathComponent("DATA1.ALF"))
        try Data("verita".utf8).write(to: veritaDir.appendingPathComponent("backup/SYS4INI.BIN"))
        try Data("verita".utf8).write(to: veritaDir.appendingPathComponent("patch/SYS4INI.BIN"))
        try storage.importGame(veritaDir)
        let veritaInstalled = try storage.installed().first(where: { $0.profile.ProfileId == "verita" })
        precondition(veritaInstalled != nil)
        try storage.remove(veritaInstalled!)

        // Two distinct game roots (both lacking or both having .ALF) must still fail with ambiguousGame
        let ambiguousDir = base.appendingPathComponent("TwoGames")
        try files.createDirectory(at: ambiguousDir.appendingPathComponent("GameA"), withIntermediateDirectories: true)
        try files.createDirectory(at: ambiguousDir.appendingPathComponent("GameB"), withIntermediateDirectories: true)
        try Data("a".utf8).write(to: ambiguousDir.appendingPathComponent("GameA/SYS4INI.BIN"))
        try Data("a".utf8).write(to: ambiguousDir.appendingPathComponent("GameA/DATA1.ALF"))
        try Data("b".utf8).write(to: ambiguousDir.appendingPathComponent("GameB/SYS4INI.BIN"))
        try Data("b".utf8).write(to: ambiguousDir.appendingPathComponent("GameB/DATA1.ALF"))
        do {
            try storage.importGame(ambiguousDir)
            preconditionFailure("Two distinct games in one folder must be rejected as ambiguous")
        } catch LibraryError.ambiguousGame {}
        print("Library storage regressions passed")
    }
}
