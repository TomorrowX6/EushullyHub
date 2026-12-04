import SwiftUI
import UIKit
import UniformTypeIdentifiers

@main
struct EushullyHubApp: App {
    @AppStorage(HubLanguage.storageKey) private var language = HubLanguage.system.rawValue
    @AppStorage("hub.appearance") private var appearance = HubAppearance.system.rawValue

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
                    .environment(\.locale, (HubLanguage(rawValue: language) ?? .system).locale)
                    .tint(HubTheme.primary)
                    .preferredColorScheme(HubAppearance(rawValue: appearance)?.scheme)
            }
        }
    }
}

struct LauncherView: View {
    @Environment(\.scenePhase) private var scenePhase
    @Environment(\.locale) private var locale
    @AppStorage("hub.gameSort") private var sortMode = HubGameSort.catalog.rawValue
    @AppStorage(HubFavorites.idsStorageKey) private var favoriteIDsRaw = ""
    @AppStorage(OnlineInstallModel.enabledKey) private var onlineEnabled = false
    @AppStorage("hub.onboardingComplete") private var onboardingComplete = false
    @StateObject private var onlineInstall = OnlineInstallModel()
    @State private var games: [InstalledGame] = []
    @State private var isImporting = false
    @State private var working = false
    @State private var error: String?
    @State private var query = ""
    @State private var settings = false
    @State private var importMenu = false
    @State private var importTypes: [UTType] = [.folder]
    @State private var passwordSource: URL?
    @State private var requestsPassword = false
    @State private var password = ""
    @State private var onboarding = false
    private let storage = LibraryStorage(documents: FileManager.default.urls(for: .documentDirectory, in: .userDomainMask)[0])

    private var visibleGames: [HubLibraryEntry] {
        let search = query.trimmingCharacters(in: .whitespacesAndNewlines)
        let recognized = Set(games.compactMap { $0.catalog?.id })
        let notInstalled = HubCatalogGame.entries.filter { !recognized.contains($0.id) }
        let entries = games.map(HubLibraryEntry.installed) + notInstalled.map(HubLibraryEntry.catalogued)
        let filtered = entries.filter { game in
            search.isEmpty ||
                game.searchTerms(for: locale).contains { $0.localizedStandardContains(search) }
        }
        return filtered.sorted { left, right in
            switch HubGameSort(rawValue: sortMode) ?? .catalog {
            case .catalog:
                if left.isInstalled != right.isInstalled { return left.isInstalled }
                let leftIndex = left.catalog.flatMap { HubCatalogGame.order[$0.id] } ?? Int.max
                let rightIndex = right.catalog.flatMap { HubCatalogGame.order[$0.id] } ?? Int.max
                if leftIndex != rightIndex { return leftIndex < rightIndex }
            case .release:
                let leftYear = left.catalog?.year ?? 0
                let rightYear = right.catalog?.year ?? 0
                if leftYear != rightYear { return leftYear > rightYear }
                let leftIndex = left.catalog.flatMap { HubCatalogGame.order[$0.id] } ?? Int.max
                let rightIndex = right.catalog.flatMap { HubCatalogGame.order[$0.id] } ?? Int.max
                if leftIndex != rightIndex { return leftIndex < rightIndex }
            case .title: break
            }
            return left.title(for: locale).compare(right.title(for: locale),
                                                  options: [.caseInsensitive, .numeric], locale: locale) == .orderedAscending
        }
    }

    var body: some View {
        NavigationView {
            ScrollView {
                VStack(alignment: .leading, spacing: 24) {
                    HStack(spacing: 10) {
                        Image(systemName: "magnifyingglass").foregroundColor(HubTheme.secondary)
                        TextField("Search games", text: $query)
                            .submitLabel(.search)
                            .disableAutocorrection(true)
                            .textInputAutocapitalization(.never)
                        if !query.isEmpty {
                            Button { query = "" } label: {
                                Image(systemName: "xmark.circle.fill").foregroundColor(HubTheme.secondary)
                            }
                            .accessibilityLabel("Clear search")
                        }
                    }
                    .padding(.horizontal, 16).frame(minHeight: 52)
                    .background(HubTheme.surface, in: RoundedRectangle(cornerRadius: 16))
                    HStack {
                        Text("Game library").font(.title3.bold())
                        Spacer()
                        Menu {
                            Picker("Sort", selection: $sortMode) {
                                Text("Catalog order").tag(HubGameSort.catalog.rawValue)
                                Text("Title").tag(HubGameSort.title.rawValue)
                                Text("Release year").tag(HubGameSort.release.rawValue)
                            }
                        } label: {
                            Label("Sort", systemImage: "arrow.up.arrow.down")
                                .font(.subheadline.bold()).foregroundColor(HubTheme.primary)
                                .padding(.horizontal, 12).frame(minHeight: 44)
                                .background(HubTheme.surface, in: Capsule())
                        }
                    }
                    if visibleGames.isEmpty {
                        VStack(spacing: 12) {
                            Image(systemName: query.isEmpty ? "gamecontroller" : "magnifyingglass")
                                .font(.largeTitle).foregroundColor(HubTheme.secondary)
                            if query.isEmpty {
                                Text("No games installed").font(.headline)
                            } else {
                                Text("No matching games").font(.headline)
                                Button("Clear search") { query = "" }
                            }
                        }.frame(maxWidth: .infinity).padding(12).modifier(HubCard())
                    } else {
                        let partitioned = HubFavorites.partition(visibleGames, rawIDs: favoriteIDsRaw)
                        if partitioned.favorites.isEmpty {
                            gameGrid(visibleGames)
                        } else {
                            VStack(alignment: .leading, spacing: 12) {
                                HStack(spacing: 6) {
                                    Image(systemName: "star.fill").font(.caption).foregroundColor(.orange)
                                    Text("My Favorites").font(.subheadline.bold()).foregroundColor(HubTheme.primary)
                                    Spacer()
                                    Text(partitioned.favorites.count.formatted()).font(.caption).foregroundColor(HubTheme.secondary)
                                }
                                gameGrid(partitioned.favorites)
                            }
                            if !partitioned.others.isEmpty {
                                VStack(alignment: .leading, spacing: 12) {
                                    HStack(spacing: 6) {
                                        Text("All Games").font(.subheadline.bold()).foregroundColor(HubTheme.primary)
                                        Spacer()
                                        Text(partitioned.others.count.formatted()).font(.caption).foregroundColor(HubTheme.secondary)
                                    }
                                    gameGrid(partitioned.others)
                                }
                            }
                        }
                    }
                }
                .padding(20).frame(maxWidth: 1000).frame(maxWidth: .infinity)
            }
            .background(HubTheme.background.ignoresSafeArea())
            .navigationTitle("EushullyHub")
            .navigationBarTitleDisplayMode(.inline)
            .toolbar {
                ToolbarItem(placement: .navigationBarTrailing) {
                    Button { settings = true } label: {
                        Image(systemName: "gearshape").frame(width: 32, height: 32).accessibilityLabel("Settings")
                    }
                }
            }
            .safeAreaInset(edge: .bottom) {
                Button { importMenu = true } label: { Label("Import game", systemImage: "plus") }
                    .buttonStyle(HubPrimaryButton())
                    .disabled(onlineInstall.running)
                    .padding(.horizontal, 20).padding(.vertical, 12)
                    .frame(maxWidth: 620).frame(maxWidth: .infinity)
                    .background(HubTheme.background.opacity(0.96))
            }
            .disabled(working)
            .overlay {
                if working {
                    ProgressView().padding(24)
                        .background(.regularMaterial, in: RoundedRectangle(cornerRadius: 24))
                }
            }
            .refreshable { await reload() }
            .task {
                await reload()
                onboarding = !onboardingComplete
            }
            .onChange(of: onlineEnabled) { enabled in
                if !enabled { onlineInstall.pause() }
            }
            .onChange(of: scenePhase) { phase in
                if phase == .active { Task { await reload() } }
            }
            .confirmationDialog("Import game", isPresented: $importMenu, titleVisibility: .visible) {
                Button("Game folder") { chooseImport([.folder]) }
                Button("Game archive") { chooseImport(LibraryStorage.archiveTypes) }
                Button("Cancel", role: .cancel) {}
            }
            .fileImporter(isPresented: $isImporting, allowedContentTypes: importTypes) { result in
                Task { await importGame(result) }
            }
            .sheet(isPresented: $settings) { HubSettingsView() }
            .sheet(isPresented: $onboarding, onDismiss: { onboardingComplete = true }) { HubOnboardingView() }
            .alert("Couldn’t open the game library", isPresented: showing($error)) {
                Button("OK", role: .cancel) {}
            } message: {
                Text(error ?? "")
            }
            .sheet(isPresented: $requestsPassword, onDismiss: {
                password = ""
                passwordSource = nil
            }) {
                NavigationView {
                    Form {
                        SecureField("Password", text: $password)
                    }
                    .navigationTitle("Archive password")
                    .toolbar {
                        ToolbarItem(placement: .cancellationAction) {
                            Button("Cancel") { requestsPassword = false }
                        }
                        ToolbarItem(placement: .confirmationAction) {
                            Button("Import game") {
                                guard let source = passwordSource else { return }
                                let passphrase = password
                                requestsPassword = false
                                Task { await importGame(.success(source), password: passphrase) }
                            }.disabled(password.isEmpty)
                        }
                    }
                }.navigationViewStyle(.stack)
            }
        }
        .navigationViewStyle(.stack)
    }

    private func chooseImport(_ types: [UTType]) {
        importTypes = types
        DispatchQueue.main.async { isImporting = true }
    }

    private func gameGrid(_ entries: [HubLibraryEntry]) -> some View {
        LazyVGrid(columns: [GridItem(.adaptive(minimum: 280), spacing: 14)], spacing: 14) {
            ForEach(entries) { entry in
                NavigationLink {
                    switch entry {
                    case .installed(let game):
                        GameDetailView(game: game, storage: storage) { Task { await reload() } }
                    case .catalogued(let game):
                        OnlineGameDetailView(model: onlineInstall, game: game, storage: storage) {
                            Task { await reload() }
                        }
                    }
                } label: {
                    gameCard(entry)
                }.buttonStyle(.plain)
            }
        }
    }

    private func gameCard(_ game: HubLibraryEntry) -> some View {
        HStack(spacing: 16) {
            GameArtwork(catalog: game.catalog)
            VStack(alignment: .leading, spacing: 8) {
                Text(game.title(for: locale)).font(.headline).foregroundColor(HubTheme.text).lineLimit(2)
                HStack(spacing: 6) {
                    if game.isInstalled {
                        HubBadge(title: "Installed")
                    } else if onlineInstall.running && onlineInstall.pendingID == game.catalog?.id {
                        HubBadge(title: "Downloading game")
                    } else {
                        HubBadge(title: "Not installed")
                    }
                    if game.catalog?.hasChinese == true || game.catalog?.hasOnlineChinesePack == true {
                        HubBadge(title: "Chinese available")
                    }
                }
            }
            Spacer(minLength: 0)
            Image(systemName: "chevron.right").font(.caption.bold()).foregroundColor(HubTheme.secondary)
        }
        .padding(16)
        .background(HubTheme.surface, in: RoundedRectangle(cornerRadius: 22))
        .accessibilityElement(children: .combine)
    }

    @MainActor private func reload() async {
        guard !working else { return }
        working = true
        defer { working = false }
        do {
            let storage = storage
            games = try await Task.detached(priority: .userInitiated) { try storage.installed() }.value
            try await onlineInstall.reconcile(games, storage: storage)
        } catch { self.error = error.localizedDescription }
    }

    @MainActor private func importGame(_ result: Result<URL, Error>, password: String? = nil) async {
        guard !working else { return }
        working = true
        defer { working = false }
        let source: URL
        switch result {
        case .success(let url): source = url
        case .failure(let failure):
            if (failure as NSError).code != NSUserCancelledError { error = failure.localizedDescription }
            return
        }
        do {
            let storage = storage
            games = try await Task.detached(priority: .userInitiated) {
                try storage.importGame(source, password: password)
                return try storage.installed()
            }.value
            try await onlineInstall.reconcile(games, storage: storage)
        } catch LibraryError.archivePassword {
            if password == nil {
                passwordSource = source
                requestsPassword = true
            } else {
                error = LibraryError.archivePassword.localizedDescription
            }
        } catch { self.error = error.localizedDescription }
    }
}

struct GameArtwork: View {
    private static let cache: NSCache<NSString, UIImage> = {
        let cache = NSCache<NSString, UIImage>()
        cache.countLimit = 64
        return cache
    }()

    let catalog: HubCatalogGame?

    private var image: UIImage? {
        guard let path = catalog?.artworkURL?.path else { return nil }
        let key = path as NSString
        if let cached = Self.cache.object(forKey: key) {
            return cached
        }
        guard let decoded = UIImage(contentsOfFile: path) else { return nil }
        Self.cache.setObject(decoded, forKey: key)
        return decoded
    }

    var body: some View {
        Group {
            if let icon = image {
                Image(uiImage: icon).resizable().scaledToFit()
            } else {
                Image(systemName: "gamecontroller.fill").font(.title2)
                    .foregroundColor(HubTheme.primary)
            }
        }
        .frame(width: 54, height: 54)
        .background(HubTheme.background, in: RoundedRectangle(cornerRadius: 14))
        .clipShape(RoundedRectangle(cornerRadius: 14))
        .accessibilityHidden(true)
    }
}

struct HubSettingsView: View {
    @Environment(\.dismiss) private var dismiss
    @AppStorage(HubLanguage.storageKey) private var language = HubLanguage.system.rawValue
    @AppStorage("hub.appearance") private var appearance = HubAppearance.system.rawValue
    @AppStorage("codepage") private var codepage = 0
    @AppStorage("speed") private var speed = 1.0
    @AppStorage(OnlineInstallModel.enabledKey) private var online = false
    @AppStorage(OnlineInstallModel.concurrencyKey) private var concurrency = 8
    @State private var terms = false

    var body: some View {
        NavigationView {
            Form {
                Section("Language") {
                    Picker("Language", selection: $language) {
                        Text("Follow system").tag(HubLanguage.system.rawValue)
                        Text(verbatim: "English").tag(HubLanguage.english.rawValue)
                        Text(verbatim: "日本語").tag(HubLanguage.japanese.rawValue)
                        Text(verbatim: "简体中文").tag(HubLanguage.simplifiedChinese.rawValue)
                    }
                }
                Section("Appearance") {
                    Picker("Appearance", selection: $appearance) {
                        Text("Follow system").tag(HubAppearance.system.rawValue)
                        Text("Light").tag(HubAppearance.light.rawValue)
                        Text("Dark").tag(HubAppearance.dark.rawValue)
                    }
                }
                Section("Downloads") {
                    Toggle("Online installation", isOn: Binding(get: { online }, set: {
                        if $0 { terms = true } else { online = false }
                    }))
                    Stepper(value: $concurrency, in: 1...16) {
                        HStack {
                            Text("Concurrent downloads")
                            Spacer()
                            Text(concurrency.formatted()).foregroundColor(.secondary)
                        }
                    }
                }
                Section("Game") {
                    NavigationLink("Gamepad and touch controls") { GamepadSettingsView(gameID: nil) }
                    Picker("Text encoding", selection: $codepage) {
                        Text("Automatic").tag(0)
                        Text("Japanese (CP932)").tag(932)
                        Text("Simplified Chinese (CP936)").tag(936)
                        Text("UTF-8").tag(65001)
                    }
                    Picker("Game speed", selection: $speed) {
                        Text("1×").tag(1.0)
                        Text("1.5×").tag(1.5)
                        Text("2×").tag(2.0)
                        Text("3×").tag(3.0)
                    }
                }
                Section("About") {
                    Link("Project on GitHub", destination: URL(string: "https://github.com/TomorrowX6/EushullyHub")!)
                }
            }
            .navigationTitle("Settings")
            .toolbar { ToolbarItem(placement: .confirmationAction) { Button("Done") { dismiss() } } }
        }
        .navigationViewStyle(.stack)
        .sheet(isPresented: $terms) { OnlineTermsView { online = true } }
    }
}

private struct GameDetailView: View {
    @Environment(\.dismiss) private var dismiss
    @Environment(\.locale) private var locale
    let game: InstalledGame
    let storage: LibraryStorage
    let onRemove: () -> Void
    private var saves: URL { storage.saveFolder(for: game) }
    private var saveFiles: URL { storage.saveFilesFolder(for: game) }
    @AppStorage(HubLanguage.storageKey) private var language = HubLanguage.system.rawValue
    @AppStorage(HubFavorites.idsStorageKey) private var favoriteIDsRaw = ""
    @State private var playing = false
    @State private var error: String?
    @State private var confirmingRemove = false
    private var favoriteKey: String { HubFavorites.key(catalog: game.catalog, game: game) }
    private var isFavorite: Bool { HubFavorites.contains(favoriteKey, in: favoriteIDsRaw) }

    var body: some View {
        ScrollView {
            VStack(alignment: .leading, spacing: 16) {
                VStack(alignment: .leading, spacing: 10) {
                    GameArtwork(catalog: game.catalog)
                    Text(game.title(for: locale)).font(.title2.bold())
                    HubBadge(title: "Installed")
                    Text(game.profile.EngineBuild).foregroundColor(HubTheme.secondary)
                }.modifier(HubCard())
                Button { play() } label: { Label("Play", systemImage: "play.fill") }
                    .buttonStyle(HubPrimaryButton())
                VStack(alignment: .leading, spacing: 12) {
                    Text("Game").font(.headline)
                    NavigationLink(destination: SaveFilesView(root: saves, importDestination: saveFiles,
                                                              storage: storage, game: game)) {
                        Label("Save files", systemImage: "folder").frame(maxWidth: .infinity, alignment: .leading)
                    }
                    NavigationLink(destination: ModManagerView(storage: storage, game: game)) {
                        Label("Mods and patches", systemImage: "wrench.and.screwdriver")
                            .frame(maxWidth: .infinity, alignment: .leading)
                    }
                    NavigationLink(destination: GameModifierView(game: game)) {
                        Label("Modifier", systemImage: "slider.horizontal.3")
                            .frame(maxWidth: .infinity, alignment: .leading)
                    }
                    NavigationLink(destination: GamepadSettingsView(gameID: game.id)) {
                        Label("Gamepad and touch controls", systemImage: "gamecontroller")
                            .frame(maxWidth: .infinity, alignment: .leading)
                    }
                    Button(role: .destructive) { confirmingRemove = true } label: {
                        Label("Uninstall game", systemImage: "trash")
                    }
                }.modifier(HubCard())
            }.disabled(playing).padding(20).frame(maxWidth: 760).frame(maxWidth: .infinity)
        }
        .background(HubTheme.background.ignoresSafeArea())
        .navigationTitle(game.title(for: locale))
        .navigationBarTitleDisplayMode(.inline)
        .toolbar {
            ToolbarItem(placement: .navigationBarTrailing) {
                Button {
                    favoriteIDsRaw = HubFavorites.toggled(favoriteKey, in: favoriteIDsRaw)
                } label: {
                    Image(systemName: isFavorite ? "star.fill" : "star")
                        .foregroundColor(isFavorite ? .orange : HubTheme.primary)
                }
                .accessibilityLabel(isFavorite ? Text("Remove Favorite") : Text("Favorite"))
            }
        }
        .confirmationDialog("Uninstall game", isPresented: $confirmingRemove, titleVisibility: .visible) {
            Button("Uninstall game", role: .destructive) {
                Task {
                    playing = true
                    defer { playing = false }
                    do {
                        try await Task.detached(priority: .userInitiated) { try storage.remove(game) }.value
                        dismiss()
                        onRemove()
                    } catch { self.error = error.localizedDescription }
                }
            }
            Button("Cancel", role: .cancel) {}
        } message: {
            Text("Save files will not be removed.")
        }
        .alert("Operation failed", isPresented: showing($error)) {
            Button("OK", role: .cancel) {}
        } message: {
            Text(error ?? "")
        }
    }

    private func play() {
        playing = true
        Task { @MainActor in
            do {
                let storage = storage
                try await Task.detached(priority: .userInitiated) {
                    try storage.prepareLaunch(for: game)
                }.value
                // SDL pumps the run loop during play; start outside the main dispatch queue.
                Timer.scheduledTimer(withTimeInterval: 0.01, repeats: false) { _ in
                    MainActor.assumeIsolated { runGame() }
                }
            } catch {
                playing = false
                self.error = error.localizedDescription
            }
        }
    }

    @MainActor private func runGame() {
        defer { playing = false }
        let fonts = Bundle.main.resourceURL!.appendingPathComponent("Fonts", isDirectory: true)
        let profile = game.profile.IdentityMatched ? game.profile.ProfileId : ""
        var runtime: RuntimeGamepad?
        let status = eushully_ios_play(game.root.path, saves.path, profile, fonts.path,
                                      Int32(GameOptions.encoding(game.id)), GameOptions.speed(game.id), { host in
            let overlay = RuntimeGamepad(host: host, game: game, language: HubLanguage(rawValue: language) ?? .system)
            host.view.addSubview(overlay)
            runtime = overlay
        }, { runtime?.tick() }, { x, y in runtime?.movePointer(x, y) })
        runtime?.finish()
        if status != 0 {
            var message = [CChar](repeating: 0, count: 4096)
            let capacity = Int32(message.count)
            _ = ome_get_last_error(&message, capacity)
            let detail = String(cString: message)
            error = detail.isEmpty ? HubLanguage.text("The engine stopped. Check crash.log in the game’s save folder.") : detail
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
    let storage: LibraryStorage
    let game: InstalledGame
    @State private var items: [SaveFileItem] = []
    @State private var canAccessSaves = false
    @State private var claimableSlots: [String] = []
    @State private var claimSlot: String?
    @State private var confirmingClaim = false
    @State private var importing = false
    @State private var restoring = false
    @State private var clearing = false
    @State private var showPath = false
    @State private var busy = false
    @State private var selected: SaveFileItem?
    @State private var confirmingDelete = false
    @State private var error: String?
    private var archive: SaveArchive { SaveArchive(storage: storage, game: game) }

    var body: some View {
        List {
            if !claimableSlots.isEmpty {
                Section {
                    ForEach(claimableSlots, id: \.self) { slot in
                        Button {
                            claimSlot = slot
                            confirmingClaim = true
                        } label: {
                            VStack(alignment: .leading) {
                                Text("Claim these saves for this game")
                                Text(slot).font(.caption).foregroundStyle(.secondary)
                            }
                        }
                    }
                } footer: {
                    Text("These saves have no recorded owner. Claim them only if they belong to this game.")
                }
            }
            Section("Backup") {
                Button {
                    let archive = archive
                    operate { try archive.backup() }
                } label: { Label("Export ZIP backup", systemImage: "square.and.arrow.up") }
                .disabled(items.isEmpty)
                Button { restoring = true; importing = true } label: {
                    Label("Restore ZIP backup", systemImage: "square.and.arrow.down")
                }.disabled(!canAccessSaves)
                Button { showPath = true } label: { Label("Save folder", systemImage: "folder") }
                    .disabled(!canAccessSaves)
                Button(role: .destructive) { clearing = true } label: {
                    Label("Clear saves", systemImage: "trash")
                }.disabled(items.isEmpty)
            }
            Section {
                if items.isEmpty && canAccessSaves { Text("No save files yet.").foregroundStyle(.secondary) }
                ForEach(items) { item in
                    Button {
                        selected = item
                        confirmingDelete = true
                    } label: {
                        Label(item.relativePath, systemImage: "doc")
                    }
                }
            }
        }
        .disabled(busy)
        .overlay { if busy { ProgressView().padding(22).background(.regularMaterial, in: RoundedRectangle(cornerRadius: 16)) } }
        .navigationTitle("Save files")
        .navigationBarBackButtonHidden(busy)
        .toolbar {
            Button { restoring = false; importing = true } label: {
                Image(systemName: "square.and.arrow.down").accessibilityLabel("Import save file")
            }.disabled(busy || !canAccessSaves)
        }
        .task { await refresh() }
        .fileImporter(isPresented: $importing, allowedContentTypes: restoring ? [.zip] : [.data]) { result in
            if restoring {
                let archive = archive
                operate {
                    try archive.restore(result.get())
                    return nil
                }
            } else {
                Task { await importFile(result) }
            }
        }
        .confirmationDialog("Clear saves", isPresented: $clearing, titleVisibility: .visible) {
            Button("Clear saves", role: .destructive) {
                let archive = archive
                operate { try archive.clear(); return nil }
            }
            Button("Cancel", role: .cancel) {}
        }
        .confirmationDialog("Claim these saves for this game", isPresented: $confirmingClaim, titleVisibility: .visible) {
            Button("Claim these saves for this game") {
                guard let claimSlot else { return }
                let storage = storage
                let game = game
                operate { try storage.claimLegacySaves(for: game, from: claimSlot); return nil }
            }
            Button("Cancel", role: .cancel) {}
        } message: {
            Text(verbatim: claimSlot.map { $0 + "\n" } ?? "") +
                Text("These saves have no recorded owner. Claim them only if they belong to this game.")
        }
        .confirmationDialog("Save file", isPresented: $confirmingDelete, titleVisibility: .visible) {
            Button("Export save file") { if let selected { export(selected.url) } }
            Button("Delete save file", role: .destructive) {
                guard let item = selected else { return }
                let archive = archive
                operate { try archive.remove(item.url); return nil }
            }
            Button("Cancel", role: .cancel) {}
        } message: {
            Text(selected?.relativePath ?? "")
        }
        .alert("Save folder", isPresented: $showPath) {
            Button("Copy path") { UIPasteboard.general.string = root.path }
            Button("OK", role: .cancel) {}
        } message: {
            Text("EushullyHub/Saves/" + game.id)
        }
        .alert("Couldn’t access the save file", isPresented: showing($error)) {
            Button("OK", role: .cancel) {}
        } message: {
            Text(error ?? "")
        }
    }

    private func operate(_ action: @escaping @Sendable () throws -> URL?) {
        guard !busy else { return }
        busy = true
        Task {
            defer { busy = false }
            do {
                if let output = try await Task.detached(operation: action).value {
                    export(output, cleanup: true)
                } else {
                    await refresh()
                }
            } catch { self.error = error.localizedDescription }
        }
    }

    @MainActor private func importFile(_ result: Result<URL, Error>) async {
        guard !busy else { return }
        busy = true
        defer { busy = false }
        do {
            let source = try result.get()
            try await Task.detached(priority: .userInitiated) {
                let access = source.startAccessingSecurityScopedResource()
                defer { if access { source.stopAccessingSecurityScopedResource() } }
                let info = try source.resourceValues(forKeys: [.isRegularFileKey, .isSymbolicLinkKey])
                guard info.isRegularFile == true, info.isSymbolicLink != true else { throw CocoaError(.fileReadUnsupportedScheme) }
                let directory = source.lastPathComponent.caseInsensitiveCompare("SYS4REG.INI") == .orderedSame
                    ? root : importDestination
                let fm = FileManager.default
                try storage.prepareSaveFolder(for: game)
                try fm.createDirectory(at: directory, withIntermediateDirectories: true)
                let destination = try ManagedFiles.destination(source.lastPathComponent, under: directory)
                try ManagedFiles.replaceFile(at: destination, with: source)
            }.value
            await refresh()
        } catch { self.error = error.localizedDescription }
    }

    @MainActor private func refresh() async {
        do {
            let result = try await Task.detached(priority: .userInitiated) {
                try storage.prepareSaveFolder(for: game)
                let resolvedRoot = root.resolvingSymlinksInPath().standardizedFileURL
                let rootPath = resolvedRoot.path.hasSuffix("/") ? resolvedRoot.path : resolvedRoot.path + "/"
                let keys: [URLResourceKey] = [.isRegularFileKey, .isSymbolicLinkKey]
                var found: [SaveFileItem] = []
                if let entries = FileManager.default.enumerator(at: resolvedRoot, includingPropertiesForKeys: keys,
                                                               options: .skipsHiddenFiles) {
                    for case let entry as URL in entries {
                        let info = try entry.resourceValues(forKeys: Set(keys))
                        guard info.isRegularFile == true, info.isSymbolicLink != true else { continue }
                        let fullPath = entry.resolvingSymlinksInPath().standardizedFileURL.path
                        guard fullPath.hasPrefix(rootPath) else { continue }
                        found.append(SaveFileItem(url: entry, relativePath: String(fullPath.dropFirst(rootPath.count))))
                    }
                }
                let detached = (try? storage.detachedLegacySaveSlots(for: game)) ?? []
                return (found.sorted { $0.relativePath.localizedStandardCompare($1.relativePath) == .orderedAscending },
                        detached)
            }.value
            items = result.0
            canAccessSaves = true
            claimableSlots = result.1
        } catch LibraryError.unclaimedSaves {
            items = []
            canAccessSaves = false
            claimableSlots = [game.id]
        } catch {
            items = []
            canAccessSaves = false
            claimableSlots = []
            self.error = error.localizedDescription
        }
    }

    private func export(_ item: URL, cleanup: Bool = false) {
        let scenes = UIApplication.shared.connectedScenes.compactMap { $0 as? UIWindowScene }
        guard let host = scenes.first(where: { $0.activationState == .foregroundActive })?.keyWindow?.rootViewController,
              let view = host.view else { return }
        let controller = UIActivityViewController(activityItems: [item], applicationActivities: nil)
        if cleanup {
            controller.completionWithItemsHandler = { _, _, _, _ in
                try? FileManager.default.removeItem(at: item.deletingLastPathComponent())
            }
        }
        controller.popoverPresentationController?.sourceView = view
        controller.popoverPresentationController?.sourceRect = CGRect(x: view.bounds.midX, y: view.bounds.midY, width: 1, height: 1)
        host.present(controller, animated: true)
    }
}

private func showing(_ error: Binding<String?>) -> Binding<Bool> {
    Binding(get: { error.wrappedValue != nil }, set: { if !$0 { error.wrappedValue = nil } })
}
