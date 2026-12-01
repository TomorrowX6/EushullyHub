import SwiftUI
import UIKit
import UniformTypeIdentifiers

@main
struct EushullyHubApp: App {
    var body: some Scene {
        WindowGroup {
            if ProcessInfo.processInfo.arguments.contains("--openmaid-selftest") {
                Text("OpenMaid self-test")
                    .task {
                        let documents = FileManager.default.urls(for: .documentDirectory, in: .userDomainMask)[0]
                        let shot = documents.appendingPathComponent("openmaid-selftest.bmp")
                        if eushully_ios_selftest(shot.path) != 0 {
                            try? FileManager.default.removeItem(at: shot)
                        }
                    }
            } else {
                LauncherView()
            }
        }
    }
}

struct LauncherView: View {
    @Environment(\.scenePhase) private var scenePhase
    @State private var games: [InstalledGame] = []
    @State private var isImporting = false
    @State private var working = false
    @State private var error: String?
    private let storage = LibraryStorage(documents: FileManager.default.urls(for: .documentDirectory, in: .userDomainMask)[0])

    var body: some View {
        NavigationView {
            List {
                if games.isEmpty {
                    Section {
                        Text("Import a game folder or ZIP, or copy a game into EushullyHub/Games using Files.")
                            .foregroundStyle(.secondary)
                    }
                }
                ForEach(games) { game in
                    NavigationLink {
                        GameDetailView(game: game,
                                       saves: storage.saveFolder(for: game),
                                       saveFiles: storage.saveFilesFolder(for: game))
                    } label: {
                        Label {
                            VStack(alignment: .leading) {
                                Text(game.title)
                                Text(game.profile.EngineBuild)
                                    .font(.caption)
                                    .foregroundStyle(.secondary)
                            }
                        } icon: {
                            Image(systemName: "gamecontroller")
                        }
                    }
                }
                if working { ProgressView() }
            }
            .navigationTitle("EushullyHub")
            .toolbar {
                ToolbarItem(placement: .navigationBarLeading) {
                    NavigationLink(destination: HubSettingsView()) {
                        Image(systemName: "gearshape").accessibilityLabel("Settings")
                    }
                }
                ToolbarItem(placement: .navigationBarTrailing) {
                    Button { isImporting = true } label: {
                        Image(systemName: "plus").accessibilityLabel("Import game")
                    }
                    .disabled(working)
                }
            }
            .refreshable { await reload() }
            .task { await reload() }
            .onChange(of: scenePhase) { phase in
                if phase == .active { Task { await reload() } }
            }
            .fileImporter(isPresented: $isImporting, allowedContentTypes: [.folder, .zip]) { result in
                Task { await importGame(result) }
            }
            .alert("Couldn’t open the game library", isPresented: showing($error)) {
                Button("OK", role: .cancel) {}
            } message: {
                Text(error ?? "")
            }
        }
        .navigationViewStyle(.stack)
    }

    @MainActor private func reload() async {
        guard !working else { return }
        working = true
        defer { working = false }
        do {
            let storage = storage
            games = try await Task.detached(priority: .userInitiated) { try storage.installed() }.value
        } catch { self.error = error.localizedDescription }
    }

    @MainActor private func importGame(_ result: Result<URL, Error>) async {
        working = true
        defer { working = false }
        do {
            let source = try result.get()
            let storage = storage
            games = try await Task.detached(priority: .userInitiated) {
                try storage.importGame(source)
                return try storage.installed()
            }.value
        } catch { self.error = error.localizedDescription }
    }
}

private struct HubSettingsView: View {
    @AppStorage("codepage") private var codepage = 0
    @AppStorage("speed") private var speed = 1.0

    var body: some View {
        Form {
            Picker("Text encoding", selection: $codepage) {
                Text("Automatic").tag(0)
                Text("Japanese (CP932)").tag(932)
                Text("Simplified Chinese (CP936)").tag(936)
            }
            Picker("Game speed", selection: $speed) {
                Text("1×").tag(1.0)
                Text("1.5×").tag(1.5)
                Text("2×").tag(2.0)
                Text("3×").tag(3.0)
            }
            Link("Project on GitHub", destination: URL(string: "https://github.com/TomorrowX6/EushullyHub")!)
        }
        .navigationTitle("Settings")
    }
}

private struct GameDetailView: View {
    let game: InstalledGame
    let saves: URL
    let saveFiles: URL
    @AppStorage("codepage") private var codepage = 0
    @AppStorage("speed") private var speed = 1.0
    @State private var playing = false
    @State private var error: String?

    var body: some View {
        Form {
            Section {
                Button { play() } label: { Label("Play", systemImage: "play.fill") }
                    .disabled(playing)
                NavigationLink(destination: SaveFilesView(root: saves, importDestination: saveFiles)) {
                    Label("Save files", systemImage: "folder")
                }
                .disabled(playing)
            }
            Section("Game") {
                Text(game.profile.CatalogTitle)
                Text(game.profile.EngineBuild)
                Text(game.id).foregroundStyle(.secondary)
            }
        }
        .navigationTitle(game.title)
        .alert("Couldn’t run the game", isPresented: showing($error)) {
            Button("OK", role: .cancel) {}
        } message: {
            Text(error ?? "")
        }
    }

    private func play() {
        playing = true
        // Let the SwiftUI button finish handling the touch before SDL starts pumping UIKit events.
        Timer.scheduledTimer(withTimeInterval: 0.01, repeats: false) { _ in
            defer { playing = false }
            do {
                try FileManager.default.createDirectory(at: saves, withIntermediateDirectories: true)
                let fonts = Bundle.main.resourceURL!.appendingPathComponent("Fonts", isDirectory: true)
                let profile = game.profile.IdentityMatched ? game.profile.ProfileId : ""
                let status = eushully_ios_play(game.root.path, saves.path, profile, fonts.path, Int32(codepage), speed)
                if status != 0 {
                    var message = [CChar](repeating: 0, count: 4096)
                    let capacity = Int32(message.count)
                    _ = ome_get_last_error(&message, capacity)
                    let detail = String(cString: message)
                    error = detail.isEmpty ? NSLocalizedString("The engine stopped. Check crash.log in the game’s save folder.", comment: "") : detail
                }
            } catch { self.error = error.localizedDescription }
        }
    }
}

private struct SaveFileItem: Identifiable {
    let url: URL
    let relativePath: String
    var id: URL { url }
}

private struct SaveFilesView: View {
    let root: URL
    let importDestination: URL
    @State private var items: [SaveFileItem] = []
    @State private var importing = false
    @State private var error: String?

    var body: some View {
        List {
            Section {
                if items.isEmpty { Text("No save files yet.").foregroundStyle(.secondary) }
                ForEach(items) { item in
                    Button {
                        export(item.url)
                    } label: {
                        Label(item.relativePath, systemImage: "square.and.arrow.up")
                    }
                }
            } footer: {
                Text("Tap a file to export it. You can also copy or back up the entire folder in Files under EushullyHub/Saves.")
            }
        }
        .navigationTitle("Save files")
        .toolbar {
            Button { importing = true } label: {
                Image(systemName: "square.and.arrow.down").accessibilityLabel("Import save file")
            }
        }
        .onAppear(perform: refresh)
        .fileImporter(isPresented: $importing, allowedContentTypes: [.data]) { result in
            do {
                let source = try result.get()
                let access = source.startAccessingSecurityScopedResource()
                defer { if access { source.stopAccessingSecurityScopedResource() } }
                let info = try source.resourceValues(forKeys: [.isRegularFileKey, .isSymbolicLinkKey])
                guard info.isRegularFile == true, info.isSymbolicLink != true else { throw CocoaError(.fileReadUnsupportedScheme) }
                let destinationFolder = source.lastPathComponent.caseInsensitiveCompare("SYS4REG.INI") == .orderedSame
                    ? root : importDestination
                let fm = FileManager.default
                try fm.createDirectory(at: destinationFolder, withIntermediateDirectories: true)
                try fm.copyItem(at: source, to: destinationFolder.appendingPathComponent(source.lastPathComponent))
                refresh()
            } catch { self.error = error.localizedDescription }
        }
        .alert("Couldn’t access the save file", isPresented: showing($error)) {
            Button("OK", role: .cancel) {}
        } message: {
            Text(error ?? "")
        }
    }

    private func refresh() {
        do {
            let fm = FileManager.default
            try fm.createDirectory(at: root, withIntermediateDirectories: true)
            let resolvedRoot = root.resolvingSymlinksInPath().standardizedFileURL
            let rootPath = resolvedRoot.path.hasSuffix("/") ? resolvedRoot.path : resolvedRoot.path + "/"
            var found: [SaveFileItem] = []
            if let entries = fm.enumerator(at: resolvedRoot,
                                           includingPropertiesForKeys: [.isRegularFileKey, .isSymbolicLinkKey],
                                           options: .skipsHiddenFiles) {
                for case let entry as URL in entries {
                    let info = try entry.resourceValues(forKeys: [.isRegularFileKey, .isSymbolicLinkKey])
                    guard info.isRegularFile == true, info.isSymbolicLink != true else { continue }
                    let fullPath = entry.resolvingSymlinksInPath().standardizedFileURL.path
                    let rel = fullPath.hasPrefix(rootPath) ? String(fullPath.dropFirst(rootPath.count)) : entry.lastPathComponent
                    found.append(SaveFileItem(url: entry, relativePath: rel))
                }
            }
            items = found.sorted { $0.relativePath.localizedStandardCompare($1.relativePath) == .orderedAscending }
        } catch { self.error = error.localizedDescription }
    }

    private func export(_ item: URL) {
        let scenes = UIApplication.shared.connectedScenes.compactMap { $0 as? UIWindowScene }
        guard let host = scenes.first(where: { $0.activationState == .foregroundActive })?.keyWindow?.rootViewController,
              let view = host.view else { return }
        let controller = UIActivityViewController(activityItems: [item], applicationActivities: nil)
        controller.popoverPresentationController?.sourceView = view
        controller.popoverPresentationController?.sourceRect = CGRect(x: view.bounds.midX, y: view.bounds.midY, width: 1, height: 1)
        host.present(controller, animated: true)
    }
}

private func showing(_ error: Binding<String?>) -> Binding<Bool> {
    Binding(get: { error.wrappedValue != nil }, set: { if !$0 { error.wrappedValue = nil } })
}
