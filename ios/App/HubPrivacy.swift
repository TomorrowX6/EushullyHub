#if os(iOS)
import Combine
import CryptoKit
import Security
import SwiftUI
import UIKit

@MainActor
final class HubPrivacyStore: ObservableObject {
    static let shared = HubPrivacyStore()
    static let minPatternLength = 4
    static let maxFailedAttempts = 5
    static let cooldownDuration: TimeInterval = 30

    private static let secureScreenKey = "hub.privacy.secureScreen"
    private static let appLockEnabledKey = "hub.privacy.appLockEnabled"
    private static let fallbackDigestKey = "hub.privacy.patternDigestFallback"
    private static let keychainService = "io.github.eushullyhub.privacy"
    private static let keychainAccount = "pattern_digest"

    @Published private(set) var secureScreenEnabled: Bool
    @Published private(set) var appLockEnabled: Bool
    @Published private(set) var isLocked: Bool

    private var failedAttempts = 0
    private var cooldownUntil: Date?

    private init() {
        let defaults = UserDefaults.standard
        let secure = defaults.bool(forKey: Self.secureScreenKey)
        let hasDigest = Self.readStoredDigest() != nil
        let lockOn = defaults.bool(forKey: Self.appLockEnabledKey) && hasDigest
        self.secureScreenEnabled = secure
        self.appLockEnabled = lockOn
        self.isLocked = lockOn
    }

    func setSecureScreenEnabled(_ enabled: Bool) {
        secureScreenEnabled = enabled
        UserDefaults.standard.set(enabled, forKey: Self.secureScreenKey)
        HubPrivacyWindowController.shared.refreshOverlays()
    }

    func savePatternAndEnable(_ dots: [Int]) -> Bool {
        let normalized = Self.normalizePattern(dots)
        guard normalized.count >= Self.minPatternLength else { return false }
        let salt = Self.generateSaltHex()
        let hash = Self.hashPattern(normalized, saltHex: salt)
        let record = "\(salt):\(hash)"
        Self.writeStoredDigest(record)
        UserDefaults.standard.set(true, forKey: Self.appLockEnabledKey)
        appLockEnabled = true
        markUnlocked()
        return true
    }

    func verifyPattern(_ dots: [Int]) -> Bool {
        guard let record = Self.readStoredDigest() else { return false }
        let parts = record.split(separator: ":", maxSplits: 1)
        guard parts.count == 2 else { return false }
        let salt = String(parts[0])
        let expected = String(parts[1])
        let normalized = Self.normalizePattern(dots)
        guard normalized.count >= Self.minPatternLength else { return false }
        let actual = Self.hashPattern(normalized, saltHex: salt)
        return Self.constantTimeEquals(expected, actual)
    }

    func disableAppLock() {
        Self.deleteStoredDigest()
        UserDefaults.standard.set(false, forKey: Self.appLockEnabledKey)
        appLockEnabled = false
        markUnlocked()
    }

    func lockIfEnabled() {
        if appLockEnabled && Self.readStoredDigest() != nil {
            isLocked = true
            HubPrivacyWindowController.shared.refreshOverlays()
        }
    }

    func markUnlocked() {
        isLocked = false
        failedAttempts = 0
        cooldownUntil = nil
        HubPrivacyWindowController.shared.refreshOverlays()
    }

    func remainingCooldownSeconds() -> Int {
        guard let until = cooldownUntil else { return 0 }
        let remaining = until.timeIntervalSinceNow
        if remaining <= 0 {
            cooldownUntil = nil
            return 0
        }
        return Int(ceil(remaining))
    }

    func recordFailedAttempt() -> Int {
        failedAttempts += 1
        if failedAttempts >= Self.maxFailedAttempts {
            cooldownUntil = Date().addingTimeInterval(Self.cooldownDuration)
            failedAttempts = 0
        }
        return remainingCooldownSeconds()
    }

    func statusSummary() -> String {
        switch (secureScreenEnabled, appLockEnabled) {
        case (true, true):
            return "\(HubLanguage.text("Secure Screen")) · \(HubLanguage.text("App Lock"))"
        case (true, false):
            return HubLanguage.text("Secure Screen")
        case (false, true):
            return HubLanguage.text("App Lock")
        case (false, false):
            return HubLanguage.text("Off")
        }
    }

    static func intermediateDot(from: Int, to: Int) -> Int? {
        guard (0...8).contains(from), (0...8).contains(to), from != to else { return nil }
        let r1 = from / 3, c1 = from % 3
        let r2 = to / 3, c2 = to % 3
        if (r2 - r1).isMultiple(of: 2) && (c2 - c1).isMultiple(of: 2) {
            let mid = ((r1 + r2) / 2) * 3 + ((c1 + c2) / 2)
            if mid != from && mid != to { return mid }
        }
        return nil
    }

    static func normalizePattern(_ dots: [Int]) -> [Int] {
        var out: [Int] = []
        for dot in dots {
            guard (0...8).contains(dot), !out.contains(dot) else { continue }
            if let last = out.last, let mid = intermediateDot(from: last, to: dot), !out.contains(mid) {
                out.append(mid)
            }
            out.append(dot)
        }
        return out
    }

    private static func hashPattern(_ dots: [Int], saltHex: String) -> String {
        let payload = "\(saltHex):\(dots.map(String.init).joined(separator: "-"))"
        let digest = SHA256.hash(data: Data(payload.utf8))
        return digest.map { String(format: "%02x", $0) }.joined()
    }

    private static func generateSaltHex() -> String {
        var bytes = [UInt8](repeating: 0, count: 16)
        let status = SecRandomCopyBytes(kSecRandomDefault, bytes.count, &bytes)
        if status == errSecSuccess {
            return bytes.map { String(format: "%02x", $0) }.joined()
        }
        return UUID().uuidString.replacingOccurrences(of: "-", with: "").lowercased()
    }

    private static func constantTimeEquals(_ a: String, _ b: String) -> Bool {
        let aBytes = Array(a.utf8)
        let bBytes = Array(b.utf8)
        guard aBytes.count == bBytes.count else { return false }
        var diff: UInt8 = 0
        for i in 0..<aBytes.count {
            diff |= aBytes[i] ^ bBytes[i]
        }
        return diff == 0
    }

    private static func readStoredDigest() -> String? {
        let query: [String: Any] = [
            kSecClass as String: kSecClassGenericPassword,
            kSecAttrService as String: keychainService,
            kSecAttrAccount as String: keychainAccount,
            kSecReturnData as String: true,
            kSecMatchLimit as String: kSecMatchLimitOne,
        ]
        var item: CFTypeRef?
        let status = SecItemCopyMatching(query as CFDictionary, &item)
        if status == errSecSuccess, let data = item as? Data, let str = String(data: data, encoding: .utf8), !str.isEmpty {
            return str
        }
        let fallback = UserDefaults.standard.string(forKey: fallbackDigestKey)
        return (fallback?.isEmpty == false) ? fallback : nil
    }

    private static func writeStoredDigest(_ value: String) {
        deleteStoredDigest()
        let data = Data(value.utf8)
        let query: [String: Any] = [
            kSecClass as String: kSecClassGenericPassword,
            kSecAttrService as String: keychainService,
            kSecAttrAccount as String: keychainAccount,
            kSecAttrAccessible as String: kSecAttrAccessibleAfterFirstUnlockThisDeviceOnly,
            kSecValueData as String: data,
        ]
        let status = SecItemAdd(query as CFDictionary, nil)
        if status != errSecSuccess {
            UserDefaults.standard.set(value, forKey: fallbackDigestKey)
        }
    }

    private static func deleteStoredDigest() {
        let query: [String: Any] = [
            kSecClass as String: kSecClassGenericPassword,
            kSecAttrService as String: keychainService,
            kSecAttrAccount as String: keychainAccount,
        ]
        SecItemDelete(query as CFDictionary)
        UserDefaults.standard.removeObject(forKey: fallbackDigestKey)
    }
}

@MainActor
final class HubPrivacyWindowController {
    static let shared = HubPrivacyWindowController()

    private var installed = false
    private var observers: [NSObjectProtocol] = []
    private var coverWindow: UIWindow?
    private var lockWindow: UIWindow?
    private var appIsInactive = false

    private init() {}

    func install() {
        guard !installed else { return }
        installed = true
        let nc = NotificationCenter.default
        observers.append(nc.addObserver(forName: UIScene.willDeactivateNotification, object: nil, queue: .main) { [weak self] _ in
            Task { @MainActor in
                self?.appIsInactive = true
                self?.refreshOverlays()
            }
        })
        observers.append(nc.addObserver(forName: UIScene.didEnterBackgroundNotification, object: nil, queue: .main) { [weak self] _ in
            Task { @MainActor in
                self?.appIsInactive = true
                HubPrivacyStore.shared.lockIfEnabled()
                self?.refreshOverlays()
            }
        })
        observers.append(nc.addObserver(forName: UIScene.willEnterForegroundNotification, object: nil, queue: .main) { [weak self] _ in
            Task { @MainActor in
                self?.refreshOverlays()
            }
        })
        observers.append(nc.addObserver(forName: UIScene.didActivateNotification, object: nil, queue: .main) { [weak self] _ in
            Task { @MainActor in
                self?.appIsInactive = false
                self?.refreshOverlays()
            }
        })
        observers.append(nc.addObserver(forName: UIScreen.capturedDidChangeNotification, object: nil, queue: .main) { [weak self] _ in
            Task { @MainActor in
                self?.refreshOverlays()
            }
        })
        DispatchQueue.main.async { [weak self] in
            self?.refreshOverlays()
        }
    }

    func refreshOverlays() {
        let store = HubPrivacyStore.shared
        let isCaptured = UIScreen.main.isCaptured
        let needCover = store.secureScreenEnabled && (appIsInactive || isCaptured)
        let needLock = store.isLocked && store.appLockEnabled

        if needCover {
            showCoverWindow()
        } else {
            hideCoverWindow()
        }

        if needLock {
            showLockWindow()
        } else {
            hideLockWindow()
        }
    }

    private func activeWindowScene() -> UIWindowScene? {
        let scenes = UIApplication.shared.connectedScenes.compactMap { $0 as? UIWindowScene }
        return scenes.first(where: { $0.activationState == .foregroundActive })
            ?? scenes.first(where: { $0.activationState == .foregroundInactive })
            ?? scenes.first
    }

    private func showCoverWindow() {
        guard let scene = activeWindowScene() else { return }
        if coverWindow == nil || coverWindow?.windowScene !== scene {
            let win = UIWindow(windowScene: scene)
            win.windowLevel = .alert + 2
            let vc = UIViewController()
            vc.view.backgroundColor = UIColor.systemBackground
            win.rootViewController = vc
            coverWindow = win
        }
        coverWindow?.rootViewController?.view.backgroundColor = UIColor(HubTheme.background)
        coverWindow?.isHidden = false
    }

    private func hideCoverWindow() {
        coverWindow?.isHidden = true
        coverWindow = nil
    }

    private func showLockWindow() {
        guard let scene = activeWindowScene() else { return }
        if lockWindow == nil || lockWindow?.windowScene !== scene {
            let win = UIWindow(windowScene: scene)
            win.windowLevel = .alert + 3
            let host = UIHostingController(
                rootView: HubAppLockScreenView()
                    .environment(\.locale, HubLanguage.current.locale)
                    .modifier(HubAppearanceModifier())
            )
            host.view.backgroundColor = UIColor(HubTheme.background)
            win.rootViewController = host
            lockWindow = win
        }
        lockWindow?.makeKeyAndVisible()
    }

    private func hideLockWindow() {
        guard let win = lockWindow else { return }
        win.isHidden = true
        lockWindow = nil
    }
}

private final class SecureCanvasField: UITextField {
    override var canBecomeFirstResponder: Bool { false }
    override func becomeFirstResponder() -> Bool { false }
    override func textRect(forBounds bounds: CGRect) -> CGRect { bounds }
    override func editingRect(forBounds bounds: CGRect) -> CGRect { bounds }
    override func layoutSubviews() {
        super.layoutSubviews()
        for sub in subviews {
            sub.frame = bounds
            sub.isUserInteractionEnabled = true
        }
    }
}

private final class HubSecureContainerViewController<Content: View>: UIViewController {
    private let secureField = SecureCanvasField()
    private let hosting: UIHostingController<Content>
    private var mountedInSecureCanvas = false

    init(rootView: Content, isSecure: Bool) {
        self.hosting = UIHostingController(rootView: rootView)
        super.init(nibName: nil, bundle: nil)
        secureField.isSecureTextEntry = true
        secureField.backgroundColor = .clear
        secureField.borderStyle = .none
        secureField.autocorrectionType = .no
        secureField.isSecureTextEntry = isSecure
    }

    @available(*, unavailable)
    required init?(coder: NSCoder) { fatalError() }

    override func viewDidLoad() {
        super.viewDidLoad()
        view.backgroundColor = .clear
        addChild(hosting)
        hosting.view.backgroundColor = .clear
        hosting.view.translatesAutoresizingMaskIntoConstraints = false

        let initialSecure = secureField.isSecureTextEntry
        secureField.isSecureTextEntry = true
        secureField.translatesAutoresizingMaskIntoConstraints = false
        view.addSubview(secureField)
        NSLayoutConstraint.activate([
            secureField.topAnchor.constraint(equalTo: view.topAnchor),
            secureField.bottomAnchor.constraint(equalTo: view.bottomAnchor),
            secureField.leadingAnchor.constraint(equalTo: view.leadingAnchor),
            secureField.trailingAnchor.constraint(equalTo: view.trailingAnchor),
        ])
        secureField.layoutIfNeeded()

        if let secureCanvas = secureField.subviews.first {
            mountedInSecureCanvas = true
            secureCanvas.isUserInteractionEnabled = true
            secureCanvas.addSubview(hosting.view)
            NSLayoutConstraint.activate([
                hosting.view.topAnchor.constraint(equalTo: secureField.topAnchor),
                hosting.view.bottomAnchor.constraint(equalTo: secureField.bottomAnchor),
                hosting.view.leadingAnchor.constraint(equalTo: secureField.leadingAnchor),
                hosting.view.trailingAnchor.constraint(equalTo: secureField.trailingAnchor),
            ])
        } else {
            mountedInSecureCanvas = false
            view.addSubview(hosting.view)
            NSLayoutConstraint.activate([
                hosting.view.topAnchor.constraint(equalTo: view.topAnchor),
                hosting.view.bottomAnchor.constraint(equalTo: view.bottomAnchor),
                hosting.view.leadingAnchor.constraint(equalTo: view.leadingAnchor),
                hosting.view.trailingAnchor.constraint(equalTo: view.trailingAnchor),
            ])
        }
        secureField.isSecureTextEntry = initialSecure
        hosting.didMove(toParent: self)
    }

    func update(rootView: Content, isSecure: Bool) {
        hosting.rootView = rootView
        if mountedInSecureCanvas && secureField.isSecureTextEntry != isSecure {
            secureField.isSecureTextEntry = isSecure
        }
    }
}

struct HubSecureRootContainer<Content: View>: UIViewControllerRepresentable {
    let isSecure: Bool
    let content: Content

    init(isSecure: Bool, @ViewBuilder content: () -> Content) {
        self.isSecure = isSecure
        self.content = content()
    }

    func makeUIViewController(context: Context) -> UIViewController {
        HubSecureContainerViewController(rootView: content, isSecure: isSecure)
    }

    func updateUIViewController(_ uiViewController: UIViewController, context: Context) {
        (uiViewController as? HubSecureContainerViewController<Content>)?
            .update(rootView: content, isSecure: isSecure)
    }
}

struct HubPatternLockGridView: View {
    @Environment(\.hubThemeRevision) private var themeRevision
    let isError: Bool
    let isDisabled: Bool
    let onStart: () -> Void
    let onComplete: ([Int]) -> Void

    @State private var selectedDots: [Int] = []
    @State private var currentDragPoint: CGPoint?
    @State private var isDrawing = false

    private let impact = UIImpactFeedbackGenerator(style: .light)

    private func dotCenter(index: Int, size: CGFloat) -> CGPoint {
        let cell = size / 3
        let row = CGFloat(index / 3)
        let col = CGFloat(index % 3)
        return CGPoint(x: cell * (col + 0.5), y: cell * (row + 0.5))
    }

    private func handleTouch(at point: CGPoint, size: CGFloat) {
        let hitRadius = (size / 3) * 0.34
        for idx in 0..<9 {
            guard !selectedDots.contains(idx) else { continue }
            let center = dotCenter(index: idx, size: size)
            let dist = hypot(point.x - center.x, point.y - center.y)
            if dist <= hitRadius {
                if let last = selectedDots.last,
                   let mid = HubPrivacyStore.intermediateDot(from: last, to: idx),
                   !selectedDots.contains(mid) {
                    selectedDots.append(mid)
                }
                selectedDots.append(idx)
                impact.impactOccurred()
                break
            }
        }
    }

    var body: some View {
        let _ = themeRevision
        GeometryReader { geo in
            let size = min(geo.size.width, geo.size.height)
            let cell = size / 3
            let ringRadius = cell * 0.25
            let dotRadius = cell * 0.085
            let activeColor = isError ? Color.red : HubTheme.primary

            Canvas { ctx, canvasSize in
                let dim = min(canvasSize.width, canvasSize.height)
                if !selectedDots.isEmpty {
                    var path = Path()
                    path.move(to: dotCenter(index: selectedDots[0], size: dim))
                    for idx in selectedDots.dropFirst() {
                        path.addLine(to: dotCenter(index: idx, size: dim))
                    }
                    if isDrawing, let drag = currentDragPoint {
                        path.addLine(to: drag)
                    }
                    ctx.stroke(
                        path,
                        with: .color(activeColor.opacity(0.75)),
                        style: StrokeStyle(lineWidth: 4.5, lineCap: .round, lineJoin: .round)
                    )
                }

                for idx in 0..<9 {
                    let c = dotCenter(index: idx, size: dim)
                    let selected = selectedDots.contains(idx)
                    let r = selected ? ringRadius : ringRadius * 0.85
                    let ringRect = CGRect(x: c.x - r, y: c.y - r, width: r * 2, height: r * 2)
                    if selected {
                        ctx.fill(Path(ellipseIn: ringRect), with: .color(activeColor.opacity(0.16)))
                        ctx.stroke(Path(ellipseIn: ringRect), with: .color(activeColor), lineWidth: 2)
                        let dr = dotRadius * 1.15
                        let dotRect = CGRect(x: c.x - dr, y: c.y - dr, width: dr * 2, height: dr * 2)
                        ctx.fill(Path(ellipseIn: dotRect), with: .color(activeColor))
                    } else {
                        ctx.stroke(Path(ellipseIn: ringRect), with: .color(HubTheme.secondary.opacity(0.25)), lineWidth: 1.5)
                        let dotRect = CGRect(x: c.x - dotRadius, y: c.y - dotRadius, width: dotRadius * 2, height: dotRadius * 2)
                        ctx.fill(Path(ellipseIn: dotRect), with: .color(HubTheme.secondary.opacity(0.75)))
                    }
                }
            }
            .frame(width: size, height: size)
            .contentShape(Rectangle())
            .gesture(
                DragGesture(minimumDistance: 0)
                    .onChanged { value in
                        guard !isDisabled else { return }
                        if !isDrawing {
                            isDrawing = true
                            selectedDots = []
                            onStart()
                        }
                        currentDragPoint = value.location
                        handleTouch(at: value.location, size: size)
                    }
                    .onEnded { _ in
                        guard isDrawing else { return }
                        isDrawing = false
                        currentDragPoint = nil
                        let result = selectedDots
                        if !result.isEmpty {
                            onComplete(result)
                        }
                        DispatchQueue.main.asyncAfter(deadline: .now() + 0.55) {
                            if !isDrawing {
                                selectedDots = []
                            }
                        }
                    }
            )
            .frame(maxWidth: .infinity, maxHeight: .infinity)
        }
        .opacity(isDisabled ? 0.45 : 1)
    }
}

struct HubPrivacySettingsPopup: View {
    @Environment(\.hubThemeRevision) private var themeRevision
    @ObservedObject private var store = HubPrivacyStore.shared
    let onDismiss: () -> Void

    private enum PatternStep {
        case none
        case setupFirst
        case setupConfirm
        case verifyDisable
        case verifyChange
    }

    @State private var step: PatternStep = .none
    @State private var firstPattern: [Int] = []
    @State private var hintText = ""
    @State private var isError = false

    private func begin(_ next: PatternStep) {
        firstPattern = []
        step = next
        isError = false
        hintText = defaultHint(for: next)
    }

    private func title(for step: PatternStep) -> String {
        switch step {
        case .setupFirst: return HubLanguage.text("Draw Unlock Pattern")
        case .setupConfirm: return HubLanguage.text("Confirm Pattern")
        case .verifyDisable, .verifyChange: return HubLanguage.text("Verify Current Pattern")
        case .none: return HubLanguage.text("Privacy Settings")
        }
    }

    private func defaultHint(for step: PatternStep) -> String {
        switch step {
        case .setupFirst: return HubLanguage.text("Connect at least 4 dots")
        case .setupConfirm: return HubLanguage.text("Draw the pattern again to confirm")
        case .verifyDisable, .verifyChange: return HubLanguage.text("Draw your current unlock pattern")
        case .none: return ""
        }
    }

    private func handlePattern(_ raw: [Int]) {
        let pattern = HubPrivacyStore.normalizePattern(raw)
        if pattern.count < HubPrivacyStore.minPatternLength {
            isError = true
            hintText = HubLanguage.text("Connect at least 4 dots")
            return
        }
        switch step {
        case .setupFirst:
            firstPattern = pattern
            step = .setupConfirm
            isError = false
            hintText = defaultHint(for: .setupConfirm)
        case .setupConfirm:
            if pattern == firstPattern {
                _ = store.savePatternAndEnable(pattern)
                step = .none
            } else {
                isError = true
                hintText = HubLanguage.text("Patterns do not match. Try again.")
            }
        case .verifyDisable:
            if store.verifyPattern(pattern) {
                store.disableAppLock()
                step = .none
            } else {
                isError = true
                hintText = HubLanguage.text("Incorrect pattern. Try again.")
            }
        case .verifyChange:
            if store.verifyPattern(pattern) {
                firstPattern = []
                step = .setupFirst
                isError = false
                hintText = defaultHint(for: .setupFirst)
            } else {
                isError = true
                hintText = HubLanguage.text("Incorrect pattern. Try again.")
            }
        case .none:
            break
        }
    }

    var body: some View {
        let _ = themeRevision
        ZStack {
            Color.black.opacity(0.45)
                .ignoresSafeArea()
                .onTapGesture {
                    if step != .none {
                        step = .none
                    } else {
                        onDismiss()
                    }
                }

            if step == .none {
                VStack(alignment: .leading, spacing: 14) {
                    HStack(spacing: 12) {
                        Image(systemName: "lock.shield.fill")
                            .font(.system(size: 18, weight: .semibold))
                            .foregroundColor(HubTheme.primary)
                            .frame(width: 40, height: 40)
                            .background(HubTheme.variant)
                            .clipShape(RoundedRectangle(cornerRadius: 12))
                        Text("Privacy Settings")
                            .font(.headline.weight(.bold))
                            .foregroundColor(HubTheme.text)
                        Spacer()
                    }

                    VStack(spacing: 0) {
                        // Row 1: Secure Screen
                        HStack(spacing: 12) {
                            VStack(alignment: .leading, spacing: 3) {
                                Text("Secure Screen")
                                    .font(.body.weight(.semibold))
                                    .foregroundColor(HubTheme.text)
                                Text("Show blank preview in App Switcher and block screenshots")
                                    .font(.caption)
                                    .foregroundColor(HubTheme.secondary)
                                    .fixedSize(horizontal: false, vertical: true)
                            }
                            Spacer(minLength: 8)
                            Toggle("", isOn: Binding(
                                get: { store.secureScreenEnabled },
                                set: { store.setSecureScreenEnabled($0) }
                            ))
                            .labelsHidden()
                            .tint(HubTheme.primary)
                        }
                        .padding(.vertical, 12)

                        Divider()

                        // Row 2: App Lock (+ Change Pattern row when enabled)
                        HStack(spacing: 12) {
                            VStack(alignment: .leading, spacing: 3) {
                                Text("App Lock")
                                    .font(.body.weight(.semibold))
                                    .foregroundColor(HubTheme.text)
                                Text("Require drawing a pattern to unlock the app")
                                    .font(.caption)
                                    .foregroundColor(HubTheme.secondary)
                                    .fixedSize(horizontal: false, vertical: true)
                            }
                            Spacer(minLength: 8)
                            Toggle("", isOn: Binding(
                                get: { store.appLockEnabled },
                                set: { next in
                                    if next {
                                        begin(.setupFirst)
                                    } else {
                                        begin(.verifyDisable)
                                    }
                                }
                            ))
                            .labelsHidden()
                            .tint(HubTheme.primary)
                        }
                        .padding(.vertical, 12)

                        if store.appLockEnabled {
                            Divider()
                            Button {
                                begin(.verifyChange)
                            } label: {
                                HStack {
                                    Text("Change Unlock Pattern")
                                        .font(.subheadline.weight(.medium))
                                        .foregroundColor(HubTheme.primary)
                                    Spacer()
                                    Image(systemName: "chevron.right")
                                        .font(.caption.weight(.semibold))
                                        .foregroundColor(HubTheme.secondary)
                                }
                                .padding(.vertical, 12)
                                .contentShape(Rectangle())
                            }
                            .buttonStyle(.plain)
                        }
                    }

                    Button {
                        onDismiss()
                    } label: {
                        Text("Close")
                            .font(.body.weight(.medium))
                            .foregroundColor(HubTheme.text)
                            .frame(maxWidth: .infinity)
                            .padding(.vertical, 11)
                            .background(HubTheme.variant)
                            .clipShape(RoundedRectangle(cornerRadius: 14))
                    }
                    .buttonStyle(.plain)
                }
                .padding(20)
                .frame(maxWidth: 400)
                .background(HubTheme.surface)
                .clipShape(RoundedRectangle(cornerRadius: 24))
                .shadow(color: .black.opacity(0.22), radius: 24, y: 10)
                .padding(.horizontal, 20)
            } else {
                VStack(spacing: 12) {
                    Text(verbatim: title(for: step))
                        .font(.headline.weight(.bold))
                        .foregroundColor(HubTheme.text)

                    Text(verbatim: hintText)
                        .font(.subheadline)
                        .foregroundColor(isError ? .red : HubTheme.secondary)
                        .multilineTextAlignment(.center)

                    HubPatternLockGridView(
                        isError: isError,
                        isDisabled: false,
                        onStart: {
                            isError = false
                            hintText = defaultHint(for: step)
                        },
                        onComplete: handlePattern
                    )
                    .frame(width: 244, height: 244)

                    HStack(spacing: 10) {
                        if step == .setupConfirm {
                            Button {
                                begin(.setupFirst)
                            } label: {
                                Text("Redraw")
                                    .font(.subheadline.weight(.medium))
                                    .foregroundColor(HubTheme.primary)
                                    .frame(maxWidth: .infinity)
                                    .padding(.vertical, 10)
                                    .background(HubTheme.variant)
                                    .clipShape(RoundedRectangle(cornerRadius: 12))
                            }
                            .buttonStyle(.plain)
                        }
                        Button {
                            step = .none
                        } label: {
                            Text("Cancel")
                                .font(.subheadline.weight(.medium))
                                .foregroundColor(HubTheme.text)
                                .frame(maxWidth: .infinity)
                                .padding(.vertical, 10)
                                .background(HubTheme.variant)
                                .clipShape(RoundedRectangle(cornerRadius: 12))
                        }
                        .buttonStyle(.plain)
                    }
                }
                .padding(20)
                .frame(maxWidth: 360)
                .background(HubTheme.surface)
                .clipShape(RoundedRectangle(cornerRadius: 24))
                .shadow(color: .black.opacity(0.22), radius: 24, y: 10)
                .padding(.horizontal, 20)
            }
        }
    }
}

struct HubAppLockScreenView: View {
    @Environment(\.hubThemeRevision) private var themeRevision
    @ObservedObject private var store = HubPrivacyStore.shared

    @State private var hintText = ""
    @State private var isError = false
    @State private var cooldownSeconds = 0
    private let timer = Timer.publish(every: 0.5, on: .main, in: .common).autoconnect()

    var body: some View {
        let _ = themeRevision
        VStack(spacing: 16) {
            Image(systemName: "lock.shield.fill")
                .font(.system(size: 26, weight: .semibold))
                .foregroundColor(HubTheme.primary)
                .frame(width: 58, height: 58)
                .background(HubTheme.variant)
                .clipShape(RoundedRectangle(cornerRadius: 16))

            Text("EushullyHub Locked")
                .font(.title3.weight(.bold))
                .foregroundColor(HubTheme.text)

            Text(verbatim: hintText.isEmpty ? HubLanguage.text("Draw your pattern to unlock") : hintText)
                .font(.subheadline)
                .foregroundColor(isError ? .red : HubTheme.secondary)
                .multilineTextAlignment(.center)

            HubPatternLockGridView(
                isError: isError,
                isDisabled: cooldownSeconds > 0,
                onStart: {
                    guard store.remainingCooldownSeconds() <= 0 else { return }
                    isError = false
                    hintText = HubLanguage.text("Draw your pattern to unlock")
                },
                onComplete: { raw in
                    guard store.remainingCooldownSeconds() <= 0 else { return }
                    let pattern = HubPrivacyStore.normalizePattern(raw)
                    if pattern.count < HubPrivacyStore.minPatternLength {
                        isError = true
                        hintText = HubLanguage.text("Connect at least 4 dots")
                        return
                    }
                    if store.verifyPattern(pattern) {
                        isError = false
                        hintText = ""
                        store.markUnlocked()
                    } else {
                        let rem = store.recordFailedAttempt()
                        cooldownSeconds = rem
                        isError = true
                        if rem > 0 {
                            hintText = HubLanguage.format("Too many attempts. Try again in %lld s.", Int64(rem))
                        } else {
                            hintText = HubLanguage.text("Incorrect pattern. Try again.")
                        }
                    }
                }
            )
            .frame(width: 268, height: 268)
        }
        .padding(24)
        .frame(maxWidth: .infinity, maxHeight: .infinity)
        .background(HubTheme.background.ignoresSafeArea())
        .onAppear {
            cooldownSeconds = store.remainingCooldownSeconds()
            if cooldownSeconds > 0 {
                isError = true
                hintText = HubLanguage.format("Too many attempts. Try again in %lld s.", Int64(cooldownSeconds))
            } else {
                isError = false
                hintText = HubLanguage.text("Draw your pattern to unlock")
            }
        }
        .onReceive(timer) { _ in
            let prev = cooldownSeconds
            let rem = store.remainingCooldownSeconds()
            cooldownSeconds = rem
            if rem > 0 {
                isError = true
                hintText = HubLanguage.format("Too many attempts. Try again in %lld s.", Int64(rem))
            } else if prev > 0 {
                isError = false
                hintText = HubLanguage.text("Draw your pattern to unlock")
            }
        }
    }
}
#endif
