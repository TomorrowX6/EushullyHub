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
    private static let pendingKey = "hub.pendingInstall"
    private static let staleKey = "hub.staleDownloads"
    @Published private(set) var pendingID = UserDefaults.standard.string(forKey: OnlineInstallModel.pendingKey)
    @Published private(set) var progress: Double?
    @Published private(set) var running = false
    @Published private(set) var finishing = false
    @Published var error: String?
    private var operation: Task<Void, Never>?
    private var shouldDiscard = false
    private var counts: [Int: Int64] = [:]
    private var staleIDs = Set(UserDefaults.standard.stringArray(forKey: OnlineInstallModel.staleKey) ?? []) {
        didSet { UserDefaults.standard.set(staleIDs.sorted(), forKey: Self.staleKey) }
    }

    func start(_ game: HubCatalogGame, storage: LibraryStorage, concurrency: Int, reload: @escaping () -> Void) {
        guard !running, !finishing, pendingID == nil || pendingID == game.id else { return }
        setPending(game.id)
        staleIDs.remove(game.id)
        running = true
        finishing = false
        progress = nil
        error = nil
        counts = [:]
        let installer = OnlineGameInstaller(storage: storage)
        operation = Task {
            let background = UIApplication.shared.beginBackgroundTask(withName: "EushullyHub install") { [weak self] in
                Task { @MainActor in self?.pause() }
            }
            defer {
                if background != .invalid { UIApplication.shared.endBackgroundTask(background) }
                operation = nil
                running = false
                finishing = false
                shouldDiscard = false
            }
            do {
                let manifest = try await OnlineGameInstaller.fetchManifest(game)
                let total = manifest.baseFiles.reduce(Int64(0)) { $0 + $1.size }
                try await installer.install(game, manifest: manifest, concurrency: concurrency) { [weak self] index, bytes in
                    await self?.advance(index: index, bytes: bytes, total: total)
                }
                setPending(nil)
                reload()
            } catch {
                if shouldDiscard {
                    do {
                        try await Task.detached { try installer.discard(game) }.value
                        setPending(nil)
                    } catch { self.error = error.localizedDescription }
                } else if !Task.isCancelled {
                    self.error = error.localizedDescription
                }
            }
        }
    }

    private func advance(index: Int, bytes: Int64, total: Int64) {
        counts[index] = bytes
        progress = total == 0 ? 1 : Double(counts.values.reduce(0, +)) / Double(total)
    }

    func pause() {
        guard running, operation != nil else { return }
        finishing = true
        operation?.cancel()
    }

    func cancel(_ game: HubCatalogGame, storage: LibraryStorage) {
        guard pendingID == game.id, !finishing else { return }
        if running {
            shouldDiscard = true
            pause()
        } else {
            finishing = true
            Task {
                defer { finishing = false }
                do {
                    try await Task.detached { try OnlineGameInstaller(storage: storage).discard(game) }.value
                    setPending(nil)
                } catch { self.error = error.localizedDescription }
            }
        }
    }

    private func setPending(_ id: String?) {
        pendingID = id
        UserDefaults.standard.set(id, forKey: Self.pendingKey)
    }

    func reconcile(_ games: [InstalledGame], storage: LibraryStorage) async throws {
        guard !running, !finishing else { return }
        if let pendingID, games.contains(where: { $0.catalog?.id == pendingID }) {
            staleIDs.insert(pendingID)
            setPending(nil)
        }
        let staleGames = staleIDs.sorted().filter { $0 != pendingID }.compactMap { HubCatalogGame.byID[$0] }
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
    let reload: () -> Void
    @State private var terms = false
    @State private var confirmingCancel = false
    private var favoriteKey: String { HubFavorites.key(catalog: game, game: nil) }
    private var isFavorite: Bool { HubFavorites.contains(favoriteKey, in: favoriteIDsRaw) }

    var body: some View {
        let _ = themeRevision
        ScrollView {
            VStack(alignment: .leading, spacing: 16) {
                VStack(alignment: .leading, spacing: 10) {
                    GameArtwork(catalog: game)
                    Text(game.title(for: locale)).font(.title2.bold())
                    Text(game.engineBuild).foregroundColor(HubTheme.secondary)
                    HubBadge(title: "Not installed")
                }.modifier(HubCard())
                if game.supportsOnlineBaseInstall {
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
            get: { model.error != nil && model.pendingID == game.id },
            set: { if !$0 { model.error = nil } }
        )) {
            Button("OK", role: .cancel) { model.error = nil }
        } message: { Text(model.error ?? "") }
    }

    @ViewBuilder private var installActions: some View {
        if model.running, model.pendingID == game.id {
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
                if model.pendingID == game.id {
                    Label("Resume download", systemImage: "play.fill")
                } else {
                    Label("Download game", systemImage: "arrow.down.to.line")
                }
            }.buttonStyle(HubPrimaryButton())
                .disabled(model.finishing || (model.pendingID != nil && model.pendingID != game.id))
            if model.pendingID == game.id {
                Button("Discard download", role: .destructive) { confirmingCancel = true }
                    .disabled(model.finishing)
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
