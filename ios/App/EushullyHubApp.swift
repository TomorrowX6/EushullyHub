import ImageIO
import SwiftUI
import UIKit
import UniformTypeIdentifiers

final class EushullyAppDelegate: NSObject, UIApplicationDelegate {
    func application(_ application: UIApplication,
                     didFinishLaunchingWithOptions launchOptions: [UIApplication.LaunchOptionsKey: Any]? = nil) -> Bool {
        let args = ProcessInfo.processInfo.arguments
        if !args.contains("--openmaid-selftest") && !args.contains("--openmaid-windowed-selftest") {
            HubPrivacyWindowController.shared.install()
        }
        return true
    }
}

@main
struct EushullyHubApp: App {
    @UIApplicationDelegateAdaptor(EushullyAppDelegate.self) private var appDelegate
    @State private var windowedSelftestStarted = false

    var body: some Scene {
        WindowGroup {
            if ProcessInfo.processInfo.arguments.contains("--openmaid-windowed-selftest") {
                Text("OpenMaid windowed self-test")
                    .task { await startWindowedSelftest() }
            } else if ProcessInfo.processInfo.arguments.contains("--openmaid-selftest") {
                Text("OpenMaid self-test")
                    .task {
                        let documents = FileManager.default.urls(for: .documentDirectory, in: .userDomainMask)[0]
                        let shot = documents.appendingPathComponent("openmaid-selftest.bmp")
                        if eushully_ios_selftest(shot.path) != 0 {
                            try? FileManager.default.removeItem(at: shot)
                        }
                    }
            } else {
                EushullyHubRootView()
            }
        }
    }

    @MainActor private func startWindowedSelftest() async {
        for _ in 0..<100 {
            if UIApplication.shared.connectedScenes.contains(where: {
                $0.activationState == .foregroundActive && ($0 as? UIWindowScene)?.keyWindow != nil
            }) { break }
            do { try await Task.sleep(nanoseconds: 100_000_000) }
            catch { return }
        }
        guard !windowedSelftestStarted, !Task.isCancelled else { return }
        windowedSelftestStarted = true
        Timer.scheduledTimer(withTimeInterval: 0.01, repeats: false) { _ in
            MainActor.assumeIsolated {
                let files = FileManager.default
                let documents = files.urls(for: .documentDirectory, in: .userDomainMask)[0]
                let pending = documents.appendingPathComponent(".openmaid-windowed-selftest.bmp")
                let done = documents.appendingPathComponent("openmaid-windowed-selftest.bmp")
                let fonts = Bundle.main.resourceURL!.appendingPathComponent("Fonts", isDirectory: true)
                try? files.removeItem(at: pending)
                defer { try? files.removeItem(at: pending) }
                guard eushully_ios_windowed_selftest(pending.path, fonts.path) == 0 else { return }
                do { try files.moveItem(at: pending, to: done) }
                catch { NSLog("Cannot publish the windowed self-test bitmap: %@", error.localizedDescription) }
            }
        }
    }
}

private struct EushullyHubRootView: View {
    @AppStorage(HubLanguage.storageKey) private var language = HubLanguage.system.rawValue
    @ObservedObject private var privacyStore = HubPrivacyStore.shared

    var body: some View {
        let locale = (HubLanguage(rawValue: language) ?? .system).locale
        HubSecureRootContainer(isSecure: privacyStore.secureScreenEnabled) {
            LauncherView()
                .environment(\.locale, locale)
                .modifier(HubAppearanceModifier())
        }
        .ignoresSafeArea()
        .environment(\.locale, locale)
        .modifier(HubAppearanceModifier())
    }
}

struct LauncherView: View {
    @Environment(\.scenePhase) private var scenePhase
    @Environment(\.locale) private var locale
    @Environment(\.hubThemeRevision) private var themeRevision
    @AppStorage("hub.gameSort") private var sortMode = HubGameSort.catalog.rawValue
    @AppStorage(HubFavorites.idsStorageKey) private var favoriteIDsRaw = ""
    @AppStorage(OnlineInstallModel.enabledKey) private var onlineEnabled = false
    @AppStorage("hub.onboardingComplete") private var onboardingComplete = false
    @AppStorage(UpdateCheck.storageKey) private var checkUpdatesOnStartup = true
    @AppStorage(UpdateCheck.dismissedTagKey) private var dismissedUpdateTag = ""
    @StateObject private var onlineInstall = OnlineInstallModel()
    @State private var games: [InstalledGame] = []
    @State private var isImporting = false
    @State private var working = false
    @State private var needsReload = false
    @State private var error: String?
    @State private var query = ""
    @State private var settings = false
    @State private var importMenu = false
    @State private var importTypes: [UTType] = [.folder]
    @State private var passwordSource: URL?
    @State private var passwordAccessActive = false
    @State private var requestsPassword = false
    @State private var password = ""
    @State private var onboarding = false
    @State private var availableUpdate: UpdateCheck.ReleaseInfo?
    @State private var showingUpdateSheet = false
    @State private var startupUpdateChecked = false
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
        let _ = themeRevision
        NavigationView {
            ScrollView {
                VStack(alignment: .leading, spacing: 24) {
                    if let update = availableUpdate, update.tag != dismissedUpdateTag {
                        HStack(spacing: 12) {
                            Image(systemName: "arrow.down.circle.fill")
                                .font(.title3)
                                .foregroundColor(HubTheme.primary)
                            VStack(alignment: .leading, spacing: 2) {
                                Text("Update available")
                                    .font(.subheadline.bold())
                                    .foregroundColor(HubTheme.text)
                                Text(update.tag)
                                    .font(.caption)
                                    .foregroundColor(HubTheme.secondary)
                            }
                            Spacer(minLength: 8)
                            Button("View") { showingUpdateSheet = true }
                                .font(.subheadline.weight(.semibold))
                                .foregroundColor(HubTheme.primary)
                            Button {
                                dismissedUpdateTag = update.tag
                            } label: {
                                Image(systemName: "xmark")
                                    .font(.caption.bold())
                                    .foregroundColor(HubTheme.secondary)
                                    .frame(width: 28, height: 28)
                            }
                            .accessibilityLabel("Dismiss")
                        }
                        .padding(.horizontal, 16).padding(.vertical, 12)
                        .background(HubTheme.surface, in: RoundedRectangle(cornerRadius: 16, style: .continuous))
                    }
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
                    .disabled(working || onlineInstall.running)
                    .padding(.horizontal, 20).padding(.vertical, 12)
                    .frame(maxWidth: 620).frame(maxWidth: .infinity)
                    .background(HubTheme.background.opacity(0.96))
            }
            .allowsHitTesting(!working)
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
                if checkUpdatesOnStartup && !startupUpdateChecked {
                    startupUpdateChecked = true
                    if case .updateAvailable(let rel) = await UpdateCheck.checkForUpdate() {
                        availableUpdate = rel
                    }
                }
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
            .sheet(isPresented: $showingUpdateSheet) {
                if let update = availableUpdate {
                    HubUpdateSheet(release: update)
                }
            }
            .alert("Couldn’t open the game library", isPresented: showing($error)) {
                Button("OK", role: .cancel) {}
            } message: {
                Text(error ?? "")
            }
            .sheet(isPresented: $requestsPassword, onDismiss: {
                password = ""
                releasePasswordAccess()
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
                                let hasAccess = passwordAccessActive
                                passwordSource = nil
                                passwordAccessActive = false
                                password = ""
                                requestsPassword = false
                                Task {
                                    await importGame(.success(source), password: passphrase,
                                                     holdingSecurityScope: hasAccess)
                                }
                            }.disabled(password.isEmpty)
                        }
                    }
                }.navigationViewStyle(.stack).modifier(HubAppearanceModifier())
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
                            await reload()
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
                        HubBadge(title: "Installed", success: true)
                    } else if let id = game.catalog?.id, onlineInstall.isDownloading(id) {
                        HubBadge(title: "Downloading game", tone: .info)
                    } else {
                        HubBadge(title: "Not installed")
                    }
                    if onlineEnabled && (game.catalog?.hasChinese == true || game.catalog?.hasOnlineChinesePack == true) {
                        HubBadge(title: "Chinese available", tone: .primary)
                    }
                }
            }
            Spacer(minLength: 0)
            Image(systemName: "chevron.right").font(.caption.bold()).foregroundColor(HubTheme.secondary)
        }
        .padding(16)
        .background(HubTheme.surface, in: RoundedRectangle(cornerRadius: 22, style: .continuous))
        .accessibilityElement(children: .combine)
    }

    @MainActor private func reload() async {
        if working {
            needsReload = true
            return
        }
        working = true
        defer { working = false }
        repeat {
            needsReload = false
            do {
                let storage = storage
                games = try await Task.detached(priority: .userInitiated) { try storage.installed() }.value
                onlineInstall.syncInstalled(games)
                try await onlineInstall.reconcile(games, storage: storage)
            } catch { self.error = error.localizedDescription }
        } while needsReload
    }

    private func releasePasswordAccess() {
        if passwordAccessActive, let source = passwordSource {
            source.stopAccessingSecurityScopedResource()
        }
        passwordAccessActive = false
        passwordSource = nil
    }

    @MainActor private func importGame(_ result: Result<URL, Error>, password: String? = nil,
                                       holdingSecurityScope: Bool = false) async {
        let source: URL
        switch result {
        case .success(let url): source = url
        case .failure(let failure):
            if (failure as NSError).code != NSUserCancelledError { error = failure.localizedDescription }
            return
        }
        guard !working else {
            if holdingSecurityScope { source.stopAccessingSecurityScopedResource() }
            return
        }
        let access = holdingSecurityScope ? true : source.startAccessingSecurityScopedResource()
        var keepAccess = false
        defer {
            if access && !keepAccess {
                source.stopAccessingSecurityScopedResource()
            }
        }
        working = true
        let activity = BackgroundActivity(title: source.lastPathComponent)
        var outcome: BackgroundActivity.Outcome = .paused
        defer {
            activity.end(outcome)
            working = false
        }
        do {
            let storage = storage
            games = try await Task.detached(priority: .userInitiated) {
                try storage.importGame(source, password: password, manageSecurityScope: false)
                return try storage.installed()
            }.value
            try await onlineInstall.reconcile(games, storage: storage)
            outcome = .succeeded
        } catch LibraryError.archivePassword {
            if password == nil {
                releasePasswordAccess()
                passwordSource = source
                passwordAccessActive = access
                keepAccess = true
                requestsPassword = true
            } else {
                outcome = .failed(LibraryError.archivePassword.localizedDescription)
                error = LibraryError.archivePassword.localizedDescription
            }
        } catch {
            outcome = .failed(error.localizedDescription)
            self.error = error.localizedDescription
        }
    }
}

private enum GameArtworkStore {
    private static let imageCache: NSCache<NSString, UIImage> = {
        let cache = NSCache<NSString, UIImage>()
        cache.countLimit = 256
        cache.totalCostLimit = 32 * 1024 * 1024
        return cache
    }()

    private static let stateLock = NSLock()
    private static var missingPaths: Set<String> = []
    private final class PendingLoad: @unchecked Sendable {
        var waiters: [UUID: CheckedContinuation<UIImage?, Never>] = [:]
        var started = false
    }
    private static var inFlight: [String: PendingLoad] = [:]
    private static let decodeQueue: OperationQueue = {
        let queue = OperationQueue()
        queue.name = "EushullyHub.GameArtwork"
        queue.qualityOfService = .userInitiated
        queue.maxConcurrentOperationCount = 2
        return queue
    }()
    private static var cacheGeneration: UInt64 = 0

    static func clearCache() {
        stateLock.lock()
        cacheGeneration &+= 1
        imageCache.removeAllObjects()
        missingPaths.removeAll()
        let cancelled = inFlight.values.flatMap { $0.waiters.values }
        inFlight.removeAll()
        stateLock.unlock()
        for waiter in cancelled { waiter.resume(returning: nil) }
    }

    static func targetPixelSize(points: CGFloat, displayScale: CGFloat) -> Int {
        let scale = max(1, displayScale)
        let raw = Int(ceil(max(16, points) * scale))
        if raw <= 192 { return 192 }
        if raw <= 320 { return 320 }
        return min(512, raw)
    }

    private static func cacheKey(path: String, maxPixelSize: Int) -> NSString {
        ("a:\(maxPixelSize):" + path) as NSString
    }

    private static func isMissing(_ path: String) -> Bool {
        stateLock.lock()
        let missing = missingPaths.contains(path)
        stateLock.unlock()
        return missing
    }

    static func memoryCachedImage(url: URL?, maxPixelSize: Int) -> UIImage? {
        guard let path = url?.path else { return nil }
        return imageCache.object(forKey: cacheKey(path: path, maxPixelSize: maxPixelSize))
    }

    private static func decodeDownsampledCGImage(at url: URL, maxPixelSize: Int) -> CGImage? {
        let sourceOptions: [CFString: Any] = [
            kCGImageSourceShouldCache: false,
        ]
        guard let source = CGImageSourceCreateWithURL(url as CFURL, sourceOptions as CFDictionary) else {
            return nil
        }
        let thumbOptions: [CFString: Any] = [
            kCGImageSourceCreateThumbnailFromImageAlways: true,
            kCGImageSourceShouldCacheImmediately: true,
            kCGImageSourceCreateThumbnailWithTransform: true,
            kCGImageSourceThumbnailMaxPixelSize: max(32, maxPixelSize),
        ]
        return CGImageSourceCreateThumbnailAtIndex(source, 0, thumbOptions as CFDictionary)
    }

    private static func decodeImage(at url: URL, maxPixelSize: Int, generation: UInt64) -> UIImage? {
        let path = url.path
        let nsKey = cacheKey(path: path, maxPixelSize: maxPixelSize)
        if let cached = imageCache.object(forKey: nsKey) {
            return cached
        }
        if isMissing(path) {
            return nil
        }
        if let cgImage = decodeDownsampledCGImage(at: url, maxPixelSize: maxPixelSize) {
            let cost = cgImage.bytesPerRow * cgImage.height
            let image = UIImage(cgImage: cgImage)
            stateLock.lock()
            if cacheGeneration == generation {
                imageCache.setObject(image, forKey: nsKey, cost: cost)
            }
            stateLock.unlock()
            return image
        }
        guard let raw = UIImage(contentsOfFile: path) else {
            stateLock.lock()
            if cacheGeneration == generation {
                missingPaths.insert(path)
            }
            stateLock.unlock()
            return nil
        }
        let cost = Int(raw.size.width * raw.size.height) * 4
        stateLock.lock()
        if cacheGeneration == generation {
            imageCache.setObject(raw, forKey: nsKey, cost: cost)
        }
        stateLock.unlock()
        return raw
    }

    private static func sharedLoad(
        dedupKey: String,
        work: @escaping @Sendable (UInt64) -> UIImage?
    ) async -> UIImage? {
        let token = UUID()
        return await withTaskCancellationHandler(operation: {
            await withCheckedContinuation { (waiter: CheckedContinuation<UIImage?, Never>) in
                stateLock.lock()
                guard !Task.isCancelled else {
                    stateLock.unlock()
                    waiter.resume(returning: nil)
                    return
                }
                if let job = inFlight[dedupKey] {
                    job.waiters[token] = waiter
                    stateLock.unlock()
                    return
                }
                let generation = cacheGeneration
                let job = PendingLoad()
                job.waiters[token] = waiter
                inFlight[dedupKey] = job
                stateLock.unlock()

                decodeQueue.addOperation {
                    stateLock.lock()
                    guard inFlight[dedupKey] === job else {
                        stateLock.unlock()
                        return
                    }
                    job.started = true
                    stateLock.unlock()
                    let image = autoreleasepool { work(generation) }
                    stateLock.lock()
                    guard inFlight[dedupKey] === job else {
                        stateLock.unlock()
                        return
                    }
                    inFlight.removeValue(forKey: dedupKey)
                    let waiters = job.waiters.values
                    stateLock.unlock()
                    for waiter in waiters { waiter.resume(returning: image) }
                }
            }
        }, onCancel: {
            stateLock.lock()
            let job = inFlight[dedupKey]
            let waiter = job?.waiters.removeValue(forKey: token)
            if let job, !job.started, job.waiters.isEmpty {
                inFlight.removeValue(forKey: dedupKey)
            }
            stateLock.unlock()
            waiter?.resume(returning: nil)
        })
    }

    static func loadArtwork(url: URL?, maxPixelSize: Int) async -> UIImage? {
        guard let url else { return nil }
        if let cached = memoryCachedImage(url: url, maxPixelSize: maxPixelSize) {
            return cached
        }
        let path = url.path
        if isMissing(path) { return nil }
        let dedupKey = "a:\(maxPixelSize):" + path
        return await sharedLoad(dedupKey: dedupKey) { gen in
            decodeImage(at: url, maxPixelSize: maxPixelSize, generation: gen)
        }
    }
}

struct GameArtwork: View {
    @Environment(\.hubThemeRevision) private var themeRevision
    @Environment(\.displayScale) private var displayScale

    let catalog: HubCatalogGame?
    var size: CGFloat = 54

    private struct ArtworkTaskID: Equatable {
        let url: URL?
        let maxPixelSize: Int
    }

    private struct LoadedArtwork {
        let id: ArtworkTaskID
        let image: UIImage
    }

    @State private var loaded: LoadedArtwork?

    static func clearCache() {
        GameArtworkStore.clearCache()
    }

    private var artworkURL: URL? { catalog?.artworkURL }

    private var maxPixelSize: Int {
        GameArtworkStore.targetPixelSize(points: size, displayScale: displayScale)
    }

    private var currentTaskID: ArtworkTaskID {
        ArtworkTaskID(url: artworkURL, maxPixelSize: maxPixelSize)
    }

    private var memoryCachedArtwork: UIImage? {
        GameArtworkStore.memoryCachedImage(url: artworkURL, maxPixelSize: maxPixelSize)
    }

    var body: some View {
        let _ = themeRevision
        let taskID = currentTaskID
        let displayArtwork = loaded?.id == taskID ? loaded?.image : memoryCachedArtwork
        Group {
            if let icon = displayArtwork {
                Image(uiImage: icon).resizable().scaledToFit()
            } else {
                Image(systemName: "gamecontroller.fill").font(.title2)
                    .foregroundColor(HubTheme.primary)
            }
        }
        .frame(width: size, height: size)
        .background(HubTheme.background, in: RoundedRectangle(cornerRadius: 14))
        .clipShape(RoundedRectangle(cornerRadius: 14))
        .accessibilityHidden(true)
        .task(id: taskID) {
            guard loaded?.id != taskID, !Task.isCancelled, taskID.url != nil else { return }
            if let displayArtwork {
                loaded = LoadedArtwork(id: taskID, image: displayArtwork)
                return
            }
            let image = await GameArtworkStore.loadArtwork(url: taskID.url, maxPixelSize: taskID.maxPixelSize)
            guard !Task.isCancelled, let image else { return }
            loaded = LoadedArtwork(id: taskID, image: image)
        }
    }
}

struct HubSettingsView: View {
    @Environment(\.dismiss) private var dismiss
    @Environment(\.hubThemeRevision) private var themeRevision
    @AppStorage(HubLanguage.storageKey) private var language = HubLanguage.system.rawValue
    @AppStorage(HubAppearance.storageKey) private var appearance = HubAppearance.system.rawValue
    @AppStorage(HubPalette.storageKey) private var palette = HubPalette.indigo.rawValue
    @AppStorage(HubPalette.customHexKey) private var customPaletteHex = HubPalette.defaultCustomHex
    @AppStorage("codepage") private var codepage = 0
    @AppStorage("speed") private var speed = 1.0
    @AppStorage(OnlineInstallModel.enabledKey) private var online = false
    @AppStorage(OnlineInstallModel.concurrencyKey) private var concurrency = 8
    @AppStorage(HubScreenAwake.storageKey) private var keepScreenOn = true
    @AppStorage(UpdateCheck.storageKey) private var checkUpdatesOnStartup = true
    @ObservedObject private var privacyStore = HubPrivacyStore.shared
    @State private var terms = false
    @State private var showingCustomPalette = false
    @State private var showingPrivacyPopup = false
    @State private var pendingCustomPaletteHex: String? = nil
    @State private var cloudSyncConfig = WebDavSync.loadConfig()
    @State private var checkingUpdate = false
    @State private var updateRelease: UpdateCheck.ReleaseInfo?
    @State private var updateStatusMessage: String?

    private var activeLocale: Locale {
        (HubLanguage(rawValue: language) ?? .system).locale
    }

    private var appearanceBinding: Binding<String> {
        Binding(
            get: { appearance },
            set: { nextRaw in
                guard nextRaw != appearance else { return }
                let next = HubAppearance(rawValue: nextRaw) ?? .system
                HubAppearanceTransition.transition(to: next) {
                    appearance = next.rawValue
                }
            }
        )
    }

    private var activePalette: HubPalette {
        HubPalette(rawValue: palette) ?? .indigo
    }

    private var paletteSummary: String {
        let _ = language
        if activePalette == .custom {
            let hex = HubPalette.parseHex(customPaletteHex).map(HubPalette.formatHex) ?? HubPalette.defaultCustomHex
            return "\(HubLanguage.text(activePalette.title)) \(hex)"
        }
        return HubLanguage.text(activePalette.title)
    }

    private func selectPresetPalette(_ next: HubPalette) {
        if next == .custom {
            showingCustomPalette = true
            return
        }
        guard next.rawValue != palette else { return }
        HubAppearanceTransition.transitionPalette {
            palette = next.rawValue
        }
    }

    private func applyCustomPalette(hex: String) {
        let normalized = HubPalette.parseHex(hex).map(HubPalette.formatHex) ?? HubPalette.defaultCustomHex
        guard palette != HubPalette.custom.rawValue || customPaletteHex != normalized else { return }
        HubAppearanceTransition.transitionPalette {
            customPaletteHex = normalized
            palette = HubPalette.custom.rawValue
        }
    }

    private func applyPendingCustomPalette() {
        guard let hex = pendingCustomPaletteHex else { return }
        pendingCustomPaletteHex = nil
        applyCustomPalette(hex: hex)
    }

    var body: some View {
        let _ = themeRevision
        NavigationView {
            List {
                Section("Language") {
                    Picker("Language", selection: $language) {
                        Text("Follow system").tag(HubLanguage.system.rawValue)
                        Text(verbatim: "English").tag(HubLanguage.english.rawValue)
                        Text(verbatim: "日本語").tag(HubLanguage.japanese.rawValue)
                        Text(verbatim: "简体中文").tag(HubLanguage.simplifiedChinese.rawValue)
                    }
                }.listRowBackground(HubTheme.surface)
                Section("Appearance") {
                    Picker("Appearance", selection: appearanceBinding) {
                        ForEach(HubAppearance.allCases) { Text(LocalizedStringKey($0.title)).tag($0.rawValue) }
                    }.pickerStyle(.segmented).padding(.vertical, 8)
                    Button { showingCustomPalette = true } label: {
                        HStack(spacing: 14) {
                            Image(systemName: "paintpalette").font(.system(size: 18, weight: .medium))
                                .foregroundColor(HubTheme.primary)
                                .frame(width: 42, height: 42).background(HubTheme.variant)
                                .clipShape(RoundedRectangle(cornerRadius: 12))
                            Text("Color Palette").font(.body.weight(.semibold)).foregroundColor(HubTheme.text)
                            Spacer(minLength: 8)
                            Text(paletteSummary)
                                .font(.caption.weight(.medium))
                                .foregroundColor(HubTheme.primaryChip)
                                .padding(.horizontal, 9).padding(.vertical, 5)
                                .background(HubTheme.primaryChipBackground)
                                .clipShape(Capsule())
                            Image(systemName: "chevron.right").font(.caption.weight(.semibold)).foregroundColor(HubTheme.secondary)
                        }.padding(.vertical, 4).contentShape(Rectangle())
                    }.buttonStyle(.plain)
                    HubPaletteStrip(
                        active: activePalette,
                        customHex: customPaletteHex,
                        onSelect: selectPresetPalette
                    ).padding(.vertical, 6)
                    Button { showingPrivacyPopup = true } label: {
                        let _ = language
                        HStack(spacing: 14) {
                            Image(systemName: "lock.shield").font(.system(size: 18, weight: .medium))
                                .foregroundColor(HubTheme.primary)
                                .frame(width: 42, height: 42).background(HubTheme.variant)
                                .clipShape(RoundedRectangle(cornerRadius: 12))
                            Text("Privacy Settings").font(.body.weight(.semibold)).foregroundColor(HubTheme.text)
                            Spacer(minLength: 8)
                            Text(verbatim: privacyStore.statusSummary())
                                .font(.caption.weight(.medium))
                                .foregroundColor(HubTheme.secondary)
                            Image(systemName: "chevron.right").font(.caption.weight(.semibold)).foregroundColor(HubTheme.secondary)
                        }.padding(.vertical, 4).contentShape(Rectangle())
                    }.buttonStyle(.plain)
                }.listRowBackground(HubTheme.surface)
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
                }.listRowBackground(HubTheme.surface)
                Section("Game") {
                    Toggle("Keep screen awake", isOn: $keepScreenOn)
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
                }.listRowBackground(HubTheme.surface)
                Section("Cloud saves") {
                    NavigationLink {
                        WebDavSettingsView {
                            cloudSyncConfig = WebDavSync.loadConfig()
                        }
                    } label: {
                        let _ = language
                        HStack(spacing: 12) {
                            Label("Cloud Save Sync", systemImage: "icloud")
                            Spacer(minLength: 8)
                            Text(verbatim: WebDavSync.statusSummary(for: cloudSyncConfig))
                                .font(.caption.weight(.medium))
                                .foregroundColor(HubTheme.secondary)
                        }
                    }
                }.listRowBackground(HubTheme.surface)
                Section("Tools") {
                    NavigationLink { HubFontsView() } label: {
                        Label("Custom fonts", systemImage: "textformat")
                    }
                    NavigationLink { HubCrashLogsView() } label: {
                        Label("Crash & engine logs", systemImage: "doc.text.magnifyingglass")
                    }
                    NavigationLink { HubCacheView() } label: {
                        Label("Storage & cache", systemImage: "internaldrive")
                    }
                    NavigationLink { HubLicensesView() } label: {
                        Label("Open-source licenses", systemImage: "doc.plaintext")
                    }
                }.listRowBackground(HubTheme.surface)
                Section("About") {
                    Toggle("Check for updates on startup", isOn: $checkUpdatesOnStartup)
                    Button {
                        guard !checkingUpdate else { return }
                        checkingUpdate = true
                        updateStatusMessage = nil
                        Task {
                            let result = await UpdateCheck.checkForUpdate()
                            await MainActor.run {
                                checkingUpdate = false
                                switch result {
                                case .updateAvailable(let rel):
                                    updateRelease = rel
                                case .upToDate:
                                    updateStatusMessage = HubLanguage.text("You’re already on the latest version.")
                                case .failed:
                                    updateStatusMessage = HubLanguage.text("Could not check for updates. Please try again later.")
                                }
                            }
                        }
                    } label: {
                        HStack {
                            Label("Check for updates", systemImage: "arrow.triangle.2.circlepath")
                            Spacer()
                            if checkingUpdate {
                                ProgressView()
                            } else {
                                Text(UpdateCheck.currentVersionLabel)
                                    .font(.caption)
                                    .foregroundColor(HubTheme.secondary)
                            }
                        }
                    }
                    .disabled(checkingUpdate)
                    if let updateStatusMessage {
                        Text(updateStatusMessage)
                            .font(.footnote)
                            .foregroundColor(HubTheme.secondary)
                    }
                    Link("Project on GitHub", destination: URL(string: "https://github.com/TomorrowX6/EushullyHub")!)
                }.listRowBackground(HubTheme.surface)
            }
            .listStyle(.insetGrouped).modifier(HubListStyle())
            .navigationTitle("Settings")
            .navigationBarTitleDisplayMode(.inline)
            .toolbar { ToolbarItem(placement: .confirmationAction) { Button("Done") { dismiss() } } }
            .onAppear { cloudSyncConfig = WebDavSync.loadConfig() }
        }
        .navigationViewStyle(.stack)
        .overlay {
            if showingPrivacyPopup {
                HubPrivacySettingsPopup {
                    showingPrivacyPopup = false
                }
            }
        }
        .environment(\.locale, activeLocale)
        .modifier(HubAppearanceModifier())
        .sheet(isPresented: $showingCustomPalette, onDismiss: applyPendingCustomPalette) {
            HubCustomPaletteSheet(
                initialHex: activePalette == .custom
                    ? customPaletteHex
                    : HubPalette.formatHex(activePalette.tokens(isDark: false, customHex: customPaletteHex).primary)
            ) { pickedHex in
                pendingCustomPaletteHex = pickedHex
            }
            .environment(\.locale, activeLocale)
            .modifier(HubAppearanceModifier())
        }
        .sheet(isPresented: $terms) { OnlineTermsView { online = true } }
        .sheet(item: $updateRelease) { release in
            HubUpdateSheet(release: release)
                .environment(\.locale, activeLocale)
        }
    }
}

private struct HubPaletteStrip: View {
    @Environment(\.colorScheme) private var colorScheme
    @Environment(\.hubThemeRevision) private var themeRevision
    let active: HubPalette
    let customHex: String
    let onSelect: (HubPalette) -> Void

    var body: some View {
        let _ = themeRevision
        ScrollView(.horizontal, showsIndicators: false) {
            HStack(spacing: 12) {
                ForEach(HubPalette.allCases) { item in
                    let selected = item == active
                    let tokens = item.tokens(isDark: colorScheme == .dark, customHex: customHex)
                    Button { onSelect(item) } label: {
                        VStack(spacing: 6) {
                            HubTriToneSwatch(tokens: tokens, selected: selected, size: 44)
                            Text(LocalizedStringKey(item.shortTitle))
                                .font(.caption2.weight(selected ? .bold : .regular))
                                .foregroundColor(selected ? HubTheme.primary : HubTheme.secondary)
                                .lineLimit(1)
                        }.frame(width: 54)
                    }.buttonStyle(.plain)
                }
            }.padding(.horizontal, 2)
        }
    }
}

private struct HubTriToneSwatch: View {
    let tokens: HubPaletteTokens
    let selected: Bool
    let size: CGFloat

    var body: some View {
        ZStack {
            if selected {
                Circle()
                    .stroke(Color(tokens.primary), lineWidth: 2.2)
                    .frame(width: size, height: size)
            }
            let inner = size - 9
            Canvas { ctx, canvasSize in
                let center = CGPoint(x: canvasSize.width / 2, y: canvasSize.height / 2)
                let radius = min(canvasSize.width, canvasSize.height) / 2

                var top = Path()
                top.move(to: center)
                top.addArc(center: center, radius: radius, startAngle: .degrees(180), endAngle: .degrees(360), clockwise: false)
                top.closeSubpath()
                ctx.fill(top, with: .color(Color(tokens.primary)))

                var bottomLeft = Path()
                bottomLeft.move(to: center)
                bottomLeft.addArc(center: center, radius: radius, startAngle: .degrees(90), endAngle: .degrees(180), clockwise: false)
                bottomLeft.closeSubpath()
                ctx.fill(bottomLeft, with: .color(Color(tokens.primaryChipBackground)))

                var bottomRight = Path()
                bottomRight.move(to: center)
                bottomRight.addArc(center: center, radius: radius, startAngle: .degrees(0), endAngle: .degrees(90), clockwise: false)
                bottomRight.closeSubpath()
                ctx.fill(bottomRight, with: .color(Color(tokens.background)))
            }
            .frame(width: inner, height: inner)
            .clipShape(Circle())
            .overlay(Circle().stroke(Color.primary.opacity(0.14), lineWidth: 1))

            if selected {
                Circle()
                    .fill(Color(tokens.primary))
                    .frame(width: inner * 0.48, height: inner * 0.48)
                Image(systemName: "checkmark")
                    .font(.system(size: max(9, inner * 0.24), weight: .bold))
                    .foregroundColor(Color(tokens.onPrimary))
            }
        }
        .frame(width: size, height: size)
    }
}

private struct HubCustomPaletteSheet: View {
    private static let quickSeeds: [String] = [
        "#D84374", "#C62828", "#E65100", "#B87300",
        "#2E7D32", "#00838F", "#1565C0", "#7B1FA2"
    ]

    @Environment(\.dismiss) private var dismiss
    @Environment(\.colorScheme) private var colorScheme
    @Environment(\.hubThemeRevision) private var themeRevision
    @State private var pickedColor: Color
    @State private var hexText: String
    let onApply: (String) -> Void

    init(initialHex: String, onApply: @escaping (String) -> Void) {
        let validHex = HubPalette.parseHex(initialHex).map(HubPalette.formatHex) ?? HubPalette.defaultCustomHex
        let initialUIColor = HubPalette.parseHex(validHex) ?? HubPalette.rgb(0xD84374)
        _pickedColor = State(initialValue: Color(initialUIColor))
        _hexText = State(initialValue: validHex)
        self.onApply = onApply
    }

    private var currentHex: String {
        HubPalette.parseHex(hexText).map(HubPalette.formatHex) ?? HubPalette.formatHex(UIColor(pickedColor))
    }

    private var previewTokens: HubPaletteTokens {
        HubPalette.custom.tokens(isDark: colorScheme == .dark, customHex: currentHex)
    }

    var body: some View {
        let _ = themeRevision
        NavigationView {
            List {
                Section {
                    HStack(spacing: 14) {
                        HubTriToneSwatch(tokens: previewTokens, selected: true, size: 54)
                        VStack(alignment: .leading, spacing: 6) {
                            Text(currentHex)
                                .font(.system(.headline, design: .monospaced))
                                .foregroundColor(HubTheme.text)
                            HStack(spacing: 6) {
                                Text("Primary")
                                    .font(.caption2.weight(.bold))
                                    .foregroundColor(Color(previewTokens.onPrimary))
                                    .padding(.horizontal, 8).padding(.vertical, 3)
                                    .background(Color(previewTokens.primary))
                                    .clipShape(Capsule())
                                Text("Tonal")
                                    .font(.caption2.weight(.bold))
                                    .foregroundColor(Color(previewTokens.primaryChip))
                                    .padding(.horizontal, 8).padding(.vertical, 3)
                                    .background(Color(previewTokens.primaryChipBackground))
                                    .clipShape(Capsule())
                                Text("Canvas")
                                    .font(.caption2.weight(.bold))
                                    .foregroundColor(HubTheme.secondary)
                                    .padding(.horizontal, 8).padding(.vertical, 3)
                                    .background(Color(previewTokens.surface))
                                    .overlay(Capsule().stroke(Color.primary.opacity(0.14), lineWidth: 1))
                                    .clipShape(Capsule())
                            }
                        }
                        Spacer(minLength: 0)
                    }
                    .padding(.vertical, 6)
                }
                .listRowBackground(Color(previewTokens.background))

                Section("Palette") {
                    ColorPicker("Pick Color", selection: Binding(
                        get: { pickedColor },
                        set: { next in
                            pickedColor = next
                            hexText = HubPalette.formatHex(UIColor(next))
                        }
                    ), supportsOpacity: false)
                    HStack {
                        Text("Hex Color").foregroundColor(HubTheme.secondary)
                        Spacer()
                        TextField("#D84374", text: $hexText)
                            .multilineTextAlignment(.trailing)
                            .font(.system(.body, design: .monospaced))
                            .textInputAutocapitalization(.characters)
                            .disableAutocorrection(true)
                            .onChange(of: hexText) { next in
                                if let parsed = HubPalette.parseHex(next) {
                                    pickedColor = Color(parsed)
                                }
                            }
                    }
                    ScrollView(.horizontal, showsIndicators: false) {
                        HStack(spacing: 10) {
                            ForEach(Self.quickSeeds, id: \.self) { seed in
                                let uiColor = HubPalette.parseHex(seed) ?? .systemPink
                                Button {
                                    pickedColor = Color(uiColor)
                                    hexText = seed
                                } label: {
                                    Circle()
                                        .fill(Color(uiColor))
                                        .frame(width: 30, height: 30)
                                        .overlay(
                                            Circle().stroke(
                                                currentHex == seed ? Color.primary : Color.primary.opacity(0.18),
                                                lineWidth: currentHex == seed ? 2.5 : 1
                                            )
                                        )
                                }.buttonStyle(.plain)
                            }
                        }.padding(.horizontal, 2).padding(.vertical, 6)
                    }
                }.listRowBackground(HubTheme.surface)
            }
            .listStyle(.insetGrouped).modifier(HubListStyle())
            .navigationTitle("Custom Color Palette").navigationBarTitleDisplayMode(.inline)
            .toolbar {
                ToolbarItem(placement: .cancellationAction) {
                    Button("Cancel") { dismiss() }
                }
                ToolbarItem(placement: .confirmationAction) {
                    Button("Apply") {
                        onApply(currentHex)
                        dismiss()
                    }
                }
            }
        }.navigationViewStyle(.stack)
    }
}

struct GameDetailView: View {
    @Environment(\.dismiss) private var dismiss
    @Environment(\.locale) private var locale
    @Environment(\.hubThemeRevision) private var themeRevision
    let game: InstalledGame
    let storage: LibraryStorage
    let onRemove: () -> Void
    private var saves: URL { storage.saveFolder(for: game) }
    private var saveFiles: URL { storage.saveFilesFolder(for: game) }
    @AppStorage(HubLanguage.storageKey) private var language = HubLanguage.system.rawValue
    @AppStorage(HubFavorites.idsStorageKey) private var favoriteIDsRaw = ""
    @AppStorage(OnlineInstallModel.enabledKey) private var onlineEnabled = false
    @State private var playing = false
    @State private var error: String?
    @State private var confirmingRemove = false
    @State private var syncingWebDav = false
    @State private var webDavNotice: String?
    private var favoriteKey: String { HubFavorites.key(catalog: game.catalog, game: game) }
    private var isFavorite: Bool { HubFavorites.contains(favoriteKey, in: favoriteIDsRaw) }

    var body: some View {
        let _ = themeRevision
        ScrollView {
            VStack(alignment: .leading, spacing: 16) {
                VStack(alignment: .leading, spacing: 10) {
                    GameArtwork(catalog: game.catalog)
                    Text(game.title(for: locale)).font(.title2.bold())
                    HStack(spacing: 6) {
                        HubBadge(title: "Installed", success: true)
                        if onlineEnabled && (game.catalog?.hasChinese == true || game.catalog?.hasOnlineChinesePack == true) {
                            HubBadge(title: "Chinese available", tone: .primary)
                        }
                    }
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
                    NavigationLink(destination: HubFontsView(gameID: game.id)) {
                        Label("Custom fonts", systemImage: "textformat")
                            .frame(maxWidth: .infinity, alignment: .leading)
                    }
                    if WebDavSync.loadConfig().isActive {
                        Button { syncSavesNow() } label: {
                            HStack {
                                Label("Sync saves now", systemImage: "icloud.and.arrow.up")
                                Spacer()
                                if syncingWebDav { ProgressView() }
                            }
                            .frame(maxWidth: .infinity, alignment: .leading)
                        }
                        .disabled(syncingWebDav || playing)
                    }
                    if let webDavNotice {
                        Text(webDavNotice)
                            .font(.footnote)
                            .foregroundColor(HubTheme.secondary)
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

    private func syncSavesNow() {
        guard !syncingWebDav else { return }
        syncingWebDav = true
        webDavNotice = nil
        let targetGame = game
        let targetStorage = storage
        let activity = BackgroundActivity(title: targetGame.title(for: locale))
        Task {
            do {
                let summary = try await WebDavSync.syncGame(game: targetGame, storage: targetStorage)
                activity.end(.succeeded)
                await MainActor.run {
                    syncingWebDav = false
                    webDavNotice = summary.formattedDescription
                }
            } catch {
                activity.end(.failed(error.localizedDescription))
                await MainActor.run {
                    syncingWebDav = false
                    self.error = error.localizedDescription
                }
            }
        }
    }

    private func play() {
        playing = true
        Task { @MainActor in
            do {
                let storage = storage
                let targetGame = game
                try await Task.detached(priority: .userInitiated) {
                    try storage.prepareLaunch(for: targetGame)
                }.value
                let davConfig = WebDavSync.loadConfig()
                if davConfig.isActive && davConfig.autoSync {
                    await WebDavSync.waitForPendingSync(for: targetGame)
                    _ = try? await WebDavSync.syncGame(
                        game: targetGame,
                        storage: storage,
                        config: davConfig,
                        requestTimeout: 12
                    )
                }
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
        defer {
            HubScreenAwake.endGame()
            playing = false
        }
        HubScreenAwake.beginGame()
        HubAudioMixer.applyAllToEngine()
        let fonts = Bundle.main.resourceURL!.appendingPathComponent("Fonts", isDirectory: true)
        let fontDirs = HubFontManager.prepareEngineFontDirArg(
            for: game.id,
            documents: storage.documents,
            bundleFontsDir: fonts
        )
        let profile = game.profile.IdentityMatched ? game.profile.ProfileId : ""
        var runtime: RuntimeGamepad?
        let status = eushully_ios_play(game.root.path, saves.path, profile, fontDirs,
                                      Int32(GameOptions.encoding(game.id)), GameOptions.speed(game.id), { host in
            let overlay = RuntimeGamepad(host: host, game: game, language: HubLanguage(rawValue: language) ?? .system)
            host.view.addSubview(overlay)
            runtime = overlay
        }, { runtime?.tick() }, { x, y in runtime?.movePointer(x, y) })
        runtime?.finish()
        let davConfig = WebDavSync.loadConfig()
        if davConfig.isActive && davConfig.autoSync {
            let targetGame = game
            let targetStorage = storage
            let title = targetGame.title(for: locale)
            let activity = BackgroundActivity(title: title)
            Task {
                do {
                    _ = try await WebDavSync.syncGame(
                        game: targetGame,
                        storage: targetStorage,
                        config: davConfig,
                        requestTimeout: 20
                    )
                    activity.end(.succeeded)
                } catch {
                    activity.end(.failed(error.localizedDescription))
                }
            }
        }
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

private struct ExportShareItem: Identifiable {
    let id = UUID()
    let url: URL
    let cleanup: Bool
}

private struct ActivityShareSheet: UIViewControllerRepresentable {
    let url: URL

    func makeUIViewController(context: Context) -> UIActivityViewController {
        UIActivityViewController(activityItems: [url], applicationActivities: nil)
    }

    func updateUIViewController(_ uiViewController: UIActivityViewController, context: Context) {}
}

private struct SaveFilesView: View {
    @Environment(\.hubThemeRevision) private var themeRevision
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
    @State private var exportItem: ExportShareItem?
    @State private var cleanupDirectory: URL?
    @State private var error: String?
    @State private var webDavStatus: String?
    private var archive: SaveArchive { SaveArchive(storage: storage, game: game) }

    var body: some View {
        let _ = themeRevision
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
                }.listRowBackground(HubTheme.surface)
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
                if WebDavSync.loadConfig().isActive {
                    Button { syncWithWebDav() } label: {
                        Label("Sync saves now", systemImage: "icloud.and.arrow.up")
                    }.disabled(!canAccessSaves || busy)
                }
                if let webDavStatus {
                    Text(webDavStatus)
                        .font(.footnote)
                        .foregroundColor(HubTheme.secondary)
                }
                Button(role: .destructive) { clearing = true } label: {
                    Label("Clear saves", systemImage: "trash")
                }.disabled(items.isEmpty)
            }.listRowBackground(HubTheme.surface)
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
            }.listRowBackground(HubTheme.surface)
        }
        .listStyle(.insetGrouped).modifier(HubListStyle())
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
            Button("Export save file") {
                if let item = selected {
                    DispatchQueue.main.async { export(item.url) }
                }
            }
            Button("Delete save file", role: .destructive) {
                guard let item = selected else { return }
                let archive = archive
                operate { try archive.remove(item.url); return nil }
            }
            Button("Cancel", role: .cancel) {}
        } message: {
            Text(selected?.relativePath ?? "")
        }
        .sheet(item: $exportItem, onDismiss: cleanupExportedArchive) { item in
            ActivityShareSheet(url: item.url)
                .ignoresSafeArea()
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

    private func syncWithWebDav() {
        guard !busy else { return }
        busy = true
        webDavStatus = nil
        let targetGame = game
        let targetStorage = storage
        Task {
            do {
                let summary = try await WebDavSync.syncGame(game: targetGame, storage: targetStorage)
                await MainActor.run {
                    webDavStatus = summary.formattedDescription
                    busy = false
                }
                await refresh()
            } catch {
                await MainActor.run {
                    busy = false
                    self.error = error.localizedDescription
                }
            }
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

    private func export(_ url: URL, cleanup: Bool = false) {
        cleanupExportedArchive()
        let item = ExportShareItem(url: url, cleanup: cleanup)
        if item.cleanup {
            cleanupDirectory = item.url.deletingLastPathComponent()
        }
        exportItem = item
    }

    private func cleanupExportedArchive() {
        guard let directory = cleanupDirectory else { return }
        cleanupDirectory = nil
        try? FileManager.default.removeItem(at: directory)
    }
}

private func showing(_ error: Binding<String?>) -> Binding<Bool> {
    Binding(get: { error.wrappedValue != nil }, set: { if !$0 { error.wrappedValue = nil } })
}
