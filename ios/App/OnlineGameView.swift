import SwiftUI
import UIKit

private struct OnlineTerms: Decodable {
    let title: String
    let msg: String
    let agree: String

    static let all: [String: Self] = {
        guard let url = Bundle.main.url(forResource: "online-terms", withExtension: "json", subdirectory: "Catalog"),
              let data = try? Data(contentsOf: url) else { return [:] }
        return (try? JSONDecoder().decode([String: Self].self, from: data)) ?? [:]
    }()
}

struct OnlineTermsView: View {
    @Environment(\.dismiss) private var dismiss
    @Environment(\.locale) private var locale
    @Environment(\.hubThemeRevision) private var themeRevision
    let accept: () -> Void

    var body: some View {
        let _ = themeRevision
        let languageKey = locale.languageCode == "zh" ? "zh-Hans" : locale.languageCode == "ja" ? "ja" : "en"
        let terms = OnlineTerms.all[languageKey] ?? OnlineTerms.all["en"]
        NavigationView {
            ScrollView {
                if let terms {
                    VStack(alignment: .leading, spacing: 14) {
                        ForEach(Array(terms.msg.components(separatedBy: "\n\n").enumerated()), id: \.offset) { entry in
                            Text(verbatim: entry.element).frame(maxWidth: .infinity, alignment: .leading)
                        }
                    }.modifier(HubCard()).padding(20)
                }
            }
            .background(HubTheme.background.ignoresSafeArea())
            .navigationTitle(terms?.title ?? HubLanguage.text("Online installation"))
            .navigationBarTitleDisplayMode(.inline)
            .toolbar {
                ToolbarItem(placement: .cancellationAction) {
                    Button("Cancel") { dismiss() }
                }
            }
            .safeAreaInset(edge: .bottom) {
                if let terms {
                    Button {
                        accept()
                        dismiss()
                    } label: { Text(verbatim: terms.agree) }
                    .buttonStyle(HubPrimaryButton())
                    .padding(20)
                    .background(HubTheme.background)
                }
            }
        }.navigationViewStyle(.stack).modifier(HubAppearanceModifier())
    }
}

@MainActor
final class OnlineInstallModel: ObservableObject {
    nonisolated static let enabledKey = "hub.onlineInstall"
    nonisolated static let concurrencyKey = "hub.downloadConcurrency"
    private static let staleKey = "hub.staleDownloads"
    @Published private var downloads = OnlineDownloadState()
    @Published private(set) var progress: Double?
    @Published private(set) var finishing = false
    @Published private(set) var activeGameTitle: String?
    @Published private(set) var installedGamesByID: [String: InstalledGame] = [:]
    @Published private(set) var recentlyInstalledIDs: Set<String> = []
    @Published private var failure: (gameID: String, message: String)?
    private var operation: Task<Void, Never>?
    private var backgroundActivity: BackgroundActivity?
    private var shouldDiscard = false
    private var counts: [Int: Int64] = [:]
    private var staleIDs = Set(UserDefaults.standard.stringArray(forKey: OnlineInstallModel.staleKey) ?? []) {
        didSet { UserDefaults.standard.set(staleIDs.sorted(), forKey: Self.staleKey) }
    }

    var running: Bool { !downloads.canStart }
    var canStart: Bool { downloads.canStart && !finishing }

    func isDownloading(_ id: String) -> Bool { downloads.activeID == id }
    func isPending(_ id: String) -> Bool { downloads.pendingIDs.contains(id) }
    func installedGame(for id: String) -> InstalledGame? { installedGamesByID[id] }
    func isInstalled(_ id: String) -> Bool { installedGamesByID[id] != nil || recentlyInstalledIDs.contains(id) }
    func error(for id: String) -> String? { failure?.gameID == id ? failure?.message : nil }

    func clearError(for id: String) {
        if failure?.gameID == id { failure = nil }
    }

    func syncInstalled(_ games: [InstalledGame]) {
        var map: [String: InstalledGame] = [:]
        for game in games {
            if let catalogID = game.catalog?.id {
                map[catalogID] = game
            }
        }
        installedGamesByID = map
        recentlyInstalledIDs = recentlyInstalledIDs.intersection(Set(map.keys))
    }

    func start(_ game: HubCatalogGame, storage: LibraryStorage, concurrency: Int, reload: @escaping @MainActor () async -> Void) {
        guard canStart else { return }
        downloads.start(game.id)
        staleIDs.remove(game.id)
        recentlyInstalledIDs.remove(game.id)
        progress = nil
        failure = nil
        counts = [:]
        let installer = OnlineGameInstaller(storage: storage)
        let title = game.title(for: Locale.current)
        activeGameTitle = title
        let activity = BackgroundActivity(title: title) { [weak self] in
            Task { @MainActor [weak self] in
                self?.pause()
            }
        }
        backgroundActivity?.end(.paused)
        backgroundActivity = activity
        operation = Task {
            UIApplication.shared.isIdleTimerDisabled = true
            var outcome: BackgroundActivity.Outcome = .paused
            defer {
                UIApplication.shared.isIdleTimerDisabled = false
                activity.end(outcome)
                if backgroundActivity === activity {
                    backgroundActivity = nil
                }
                operation = nil
                activeGameTitle = nil
                downloads.stop()
                finishing = false
                shouldDiscard = false
            }
            do {
                let manifest = try await OnlineGameInstaller.fetchManifest(game)
                let total = manifest.baseFiles.reduce(Int64(0)) { $0 + $1.size }
                try await installer.install(game, manifest: manifest, concurrency: concurrency) { [weak self] index, bytes in
                    await self?.advance(index: index, bytes: bytes, total: total)
                }
                outcome = .succeeded
                recentlyInstalledIDs.insert(game.id)
                downloads.removePending(game.id)
                downloads.stop()
                finishing = true
                await reload()
            } catch {
                if shouldDiscard {
                    do {
                        try await Task.detached { try installer.discard(game) }.value
                        downloads.removePending(game.id)
                    } catch {
                        outcome = .failed(error.localizedDescription)
                        failure = (game.id, error.localizedDescription)
                    }
                } else if !Task.isCancelled {
                    outcome = .failed(error.localizedDescription)
                    failure = (game.id, error.localizedDescription)
                }
            }
        }
    }

    private func advance(index: Int, bytes: Int64, total: Int64) {
        counts[index] = bytes
        let done = counts.values.reduce(0, +)
        let fraction = total == 0 ? 1 : Double(done) / Double(total)
        progress = fraction
        let doneStr = ByteCountFormatter.string(fromByteCount: done, countStyle: .file)
        let totalStr = ByteCountFormatter.string(fromByteCount: total, countStyle: .file)
        backgroundActivity?.update(fraction: fraction, detail: "\(doneStr) / \(totalStr)")
    }

    func pause() {
        guard running, operation != nil else { return }
        finishing = true
        operation?.cancel()
    }

    func cancel(_ game: HubCatalogGame, storage: LibraryStorage) {
        guard isPending(game.id), !finishing else { return }
        if isDownloading(game.id) {
            shouldDiscard = true
            pause()
        } else {
            guard canStart else { return }
            finishing = true
            Task {
                defer { finishing = false }
                do {
                    try await Task.detached { try OnlineGameInstaller(storage: storage).discard(game) }.value
                    downloads.removePending(game.id)
                } catch { failure = (game.id, error.localizedDescription) }
            }
        }
    }

    func reconcile(_ games: [InstalledGame], storage: LibraryStorage) async throws {
        syncInstalled(games)
        guard canStart else { return }
        for id in Set(games.compactMap { $0.catalog?.id }).intersection(downloads.pendingIDs) {
            staleIDs.insert(id)
            downloads.removePending(id)
        }
        let staleGames = staleIDs.subtracting(downloads.pendingIDs).sorted().compactMap { HubCatalogGame.byID[$0] }
        guard !staleGames.isEmpty else { return }
        finishing = true
        defer { finishing = false }
        var firstError: Error?
        for game in staleGames {
            do {
                try await Task.detached(priority: .utility) {
                    try OnlineGameInstaller(storage: storage).discard(game)
                }.value
                staleIDs.remove(game.id)
            } catch {
                if firstError == nil { firstError = error }
            }
        }
        if let firstError { throw firstError }
    }
}

struct OnlineGameDetailView: View {
    @Environment(\.locale) private var locale
    @Environment(\.hubThemeRevision) private var themeRevision
    @AppStorage(OnlineInstallModel.enabledKey) private var enabled = false
    @AppStorage(OnlineInstallModel.concurrencyKey) private var concurrency = 8
    @AppStorage(HubFavorites.idsStorageKey) private var favoriteIDsRaw = ""
    @ObservedObject var model: OnlineInstallModel
    let game: HubCatalogGame
    let storage: LibraryStorage
    let reload: @MainActor () async -> Void
    @State private var terms = false
    @State private var confirmingCancel = false
    private var favoriteKey: String { HubFavorites.key(catalog: game, game: nil) }
    private var isFavorite: Bool { HubFavorites.contains(favoriteKey, in: favoriteIDsRaw) }

    var body: some View {
        let _ = themeRevision
        Group {
            if let installed = model.installedGame(for: game.id) {
                GameDetailView(game: installed, storage: storage) {
                    Task { await reload() }
                }
            } else {
                ScrollView {
                    VStack(alignment: .leading, spacing: 16) {
                        VStack(alignment: .leading, spacing: 10) {
                            GameArtwork(catalog: game)
                            Text(game.title(for: locale)).font(.title2.bold())
                            Text(game.engineBuild).foregroundColor(HubTheme.secondary)
                            HStack(spacing: 6) {
                                if model.isInstalled(game.id) {
                                    HubBadge(title: "Installed", success: true)
                                } else if model.isDownloading(game.id) {
                                    HubBadge(title: "Downloading game", tone: .info)
                                } else {
                                    HubBadge(title: "Not installed")
                                }
                                if enabled && (game.hasChinese || game.hasOnlineChinesePack) {
                                    HubBadge(title: "Chinese available", tone: .primary)
                                }
                            }
                        }.modifier(HubCard())
                        if model.isInstalled(game.id) {
                            HStack(spacing: 12) {
                                ProgressView()
                                Text("Finishing installation…").foregroundColor(HubTheme.secondary)
                            }.frame(maxWidth: .infinity, alignment: .leading).modifier(HubCard())
                        } else if game.supportsOnlineBaseInstall {
                            if enabled {
                                installActions
                            } else {
                                Button("Enable online installation") { terms = true }
                                    .buttonStyle(HubPrimaryButton())
                            }
                        }
                    }.padding(20).frame(maxWidth: 760).frame(maxWidth: .infinity)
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
                .sheet(isPresented: $terms) { OnlineTermsView { enabled = true } }
                .confirmationDialog("Cancel download?", isPresented: $confirmingCancel, titleVisibility: .visible) {
                    Button("Discard download", role: .destructive) { model.cancel(game, storage: storage) }
                    Button("Keep download", role: .cancel) {}
                }
                .alert("Operation failed", isPresented: Binding(
                    get: { model.error(for: game.id) != nil },
                    set: { if !$0 { model.clearError(for: game.id) } }
                )) {
                    Button("OK", role: .cancel) { model.clearError(for: game.id) }
                } message: { Text(model.error(for: game.id) ?? "") }
            }
        }
    }

    @ViewBuilder private var installActions: some View {
        if model.isDownloading(game.id) {
            VStack(alignment: .leading, spacing: 12) {
                if let progress = model.progress {
                    ProgressView(value: progress) { Text("Downloading game") }
                } else {
                    ProgressView("Preparing download")
                }
                HStack {
                    Button("Pause") { model.pause() }
                    Spacer()
                    Button("Cancel", role: .destructive) { confirmingCancel = true }
                }.disabled(model.finishing)
            }.modifier(HubCard())
        } else {
            Button {
                model.start(game, storage: storage, concurrency: concurrency, reload: reload)
            } label: {
                if model.isPending(game.id) {
                    Label("Resume download", systemImage: "play.fill")
                } else {
                    Label("Download game", systemImage: "arrow.down.to.line")
                }
            }.buttonStyle(HubPrimaryButton())
                .disabled(!model.canStart)
            if !model.canStart {
                Text(LocalizedStringKey(model.finishing ? "Finishing installation…" : "Another download is in progress."))
                    .font(.footnote)
                    .foregroundColor(HubTheme.secondary)
            }
            if model.isPending(game.id) {
                Button("Discard download", role: .destructive) { confirmingCancel = true }
                    .disabled(!model.canStart)
            }
        }
    }
}

struct HubOnboardingView: View {
    @Environment(\.dismiss) private var dismiss
    @Environment(\.hubThemeRevision) private var themeRevision
    @AppStorage(OnlineInstallModel.enabledKey) private var online = false
    @State private var terms = false

    var body: some View {
        let _ = themeRevision
        NavigationView {
            ScrollView {
                VStack(alignment: .leading, spacing: 12) {
                    Image(systemName: "gamecontroller.fill")
                        .font(.largeTitle)
                        .foregroundColor(HubTheme.primary)
                    Text("Welcome to EushullyHub").font(.title2.bold())
                    Text("Import games from Files or enable online installation in Settings.")
                        .foregroundColor(HubTheme.secondary)
                    Toggle("Online installation", isOn: Binding(get: { online }, set: {
                        if $0 { terms = true } else { online = false }
                    }))
                }.modifier(HubCard()).padding(20)
            }
            .background(HubTheme.background.ignoresSafeArea())
            .navigationTitle("EushullyHub")
            .navigationBarTitleDisplayMode(.inline)
            .safeAreaInset(edge: .bottom) {
                Button("Continue") { dismiss() }
                    .buttonStyle(HubPrimaryButton())
                    .padding(20).background(HubTheme.background)
            }
        }
        .navigationViewStyle(.stack)
        .modifier(HubAppearanceModifier())
        .sheet(isPresented: $terms) { OnlineTermsView { online = true } }
    }
}
