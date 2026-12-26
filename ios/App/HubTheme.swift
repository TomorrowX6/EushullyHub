import SwiftUI
import UIKit

struct HubPaletteTokens {
    let background: UIColor
    let surface: UIColor
    let variant: UIColor
    let primary: UIColor
    let onPrimary: UIColor
    let primaryChip: UIColor
    let primaryChipBackground: UIColor
}

enum HubPalette: String, CaseIterable, Identifiable {
    case indigo, sakura, ocean, forest, amber, violet, custom

    static let storageKey = "hub.palette"
    static let customHexKey = "hub.customPaletteHex"
    static let defaultCustomHex = "#D84374"

    var id: String { rawValue }

    var title: String {
        switch self {
        case .indigo: return "Classic Indigo"
        case .sakura: return "Sakura Rose"
        case .ocean: return "Ocean Blue"
        case .forest: return "Forest Sage"
        case .amber: return "Warm Amber"
        case .violet: return "Soft Violet"
        case .custom: return "Custom"
        }
    }

    var shortTitle: String {
        switch self {
        case .indigo: return "Indigo"
        case .sakura: return "Sakura"
        case .ocean: return "Ocean"
        case .forest: return "Forest"
        case .amber: return "Amber"
        case .violet: return "Violet"
        case .custom: return "Custom"
        }
    }

    static var current: HubPalette {
        let raw = UserDefaults.standard.string(forKey: storageKey) ?? HubPalette.indigo.rawValue
        return HubPalette(rawValue: raw) ?? .indigo
    }

    static var currentCustomHex: String {
        let raw = UserDefaults.standard.string(forKey: customHexKey) ?? defaultCustomHex
        return parseHex(raw).map(formatHex) ?? defaultCustomHex
    }

    static func currentTokens(isDark: Bool) -> HubPaletteTokens {
        current.tokens(isDark: isDark, customHex: currentCustomHex)
    }

    func tokens(isDark: Bool, customHex: String = HubPalette.currentCustomHex) -> HubPaletteTokens {
        switch self {
        case .indigo:
            return isDark
                ? HubPaletteTokens(
                    background: Self.rgb(0x0E1014), surface: Self.rgb(0x181B21), variant: Self.rgb(0x242832),
                    primary: Self.rgb(0xA9B6FF), onPrimary: Self.rgb(0x0F1A5C),
                    primaryChip: Self.rgb(0xC5CEFF), primaryChipBackground: Self.rgb(0x283263))
                : HubPaletteTokens(
                    background: Self.rgb(0xF3F4F8), surface: Self.rgb(0xFFFFFF), variant: Self.rgb(0xECEEF5),
                    primary: Self.rgb(0x3F51B5), onPrimary: Self.rgb(0xFFFFFF),
                    primaryChip: Self.rgb(0x3041A6), primaryChipBackground: Self.rgb(0xE6E9FB))
        case .sakura:
            return isDark
                ? HubPaletteTokens(
                    background: Self.rgb(0x140F12), surface: Self.rgb(0x1F181C), variant: Self.rgb(0x2D2228),
                    primary: Self.rgb(0xFFAFD0), onPrimary: Self.rgb(0x5E0D34),
                    primaryChip: Self.rgb(0xFFD8E7), primaryChipBackground: Self.rgb(0x56203B))
                : HubPaletteTokens(
                    background: Self.rgb(0xFAF2F5), surface: Self.rgb(0xFFFFFF), variant: Self.rgb(0xF4E6EC),
                    primary: Self.rgb(0xC43E78), onPrimary: Self.rgb(0xFFFFFF),
                    primaryChip: Self.rgb(0x9A2258), primaryChipBackground: Self.rgb(0xFBDCE9))
        case .ocean:
            return isDark
                ? HubPaletteTokens(
                    background: Self.rgb(0x0D1318), surface: Self.rgb(0x161F27), variant: Self.rgb(0x212E3A),
                    primary: Self.rgb(0x8AD0FF), onPrimary: Self.rgb(0x00344F),
                    primaryChip: Self.rgb(0xC7E7FF), primaryChipBackground: Self.rgb(0x123B58))
                : HubPaletteTokens(
                    background: Self.rgb(0xF0F6FA), surface: Self.rgb(0xFFFFFF), variant: Self.rgb(0xE3EEF5),
                    primary: Self.rgb(0x0277BD), onPrimary: Self.rgb(0xFFFFFF),
                    primaryChip: Self.rgb(0x01579B), primaryChipBackground: Self.rgb(0xD7ECFB))
        case .forest:
            return isDark
                ? HubPaletteTokens(
                    background: Self.rgb(0x0E1411), surface: Self.rgb(0x17201B), variant: Self.rgb(0x223029),
                    primary: Self.rgb(0x8EDDB5), onPrimary: Self.rgb(0x003822),
                    primaryChip: Self.rgb(0xC0F3D8), primaryChipBackground: Self.rgb(0x14422E))
                : HubPaletteTokens(
                    background: Self.rgb(0xF1F7F4), surface: Self.rgb(0xFFFFFF), variant: Self.rgb(0xE3EFE9),
                    primary: Self.rgb(0x287A56), onPrimary: Self.rgb(0xFFFFFF),
                    primaryChip: Self.rgb(0x185B3E), primaryChipBackground: Self.rgb(0xD5EFE2))
        case .amber:
            return isDark
                ? HubPaletteTokens(
                    background: Self.rgb(0x15120D), surface: Self.rgb(0x201B14), variant: Self.rgb(0x30271C),
                    primary: Self.rgb(0xFFB95C), onPrimary: Self.rgb(0x482900),
                    primaryChip: Self.rgb(0xFFE0B2), primaryChipBackground: Self.rgb(0x53360B))
                : HubPaletteTokens(
                    background: Self.rgb(0xFAF5EE), surface: Self.rgb(0xFFFFFF), variant: Self.rgb(0xF3E9DC),
                    primary: Self.rgb(0xA66000), onPrimary: Self.rgb(0xFFFFFF),
                    primaryChip: Self.rgb(0x7C4500), primaryChipBackground: Self.rgb(0xFCE5C5))
        case .violet:
            return isDark
                ? HubPaletteTokens(
                    background: Self.rgb(0x120F17), surface: Self.rgb(0x1C1824), variant: Self.rgb(0x292336),
                    primary: Self.rgb(0xD2BCFF), onPrimary: Self.rgb(0x3A1970),
                    primaryChip: Self.rgb(0xEADDFF), primaryChipBackground: Self.rgb(0x462B78))
                : HubPaletteTokens(
                    background: Self.rgb(0xF5F2FA), surface: Self.rgb(0xFFFFFF), variant: Self.rgb(0xECE5F6),
                    primary: Self.rgb(0x6E46B8), onPrimary: Self.rgb(0xFFFFFF),
                    primaryChip: Self.rgb(0x512DA8), primaryChipBackground: Self.rgb(0xE6DCFB))
        case .custom:
            let seed = Self.parseHex(customHex) ?? Self.parseHex(Self.defaultCustomHex)!
            return Self.deriveCustomTokens(seed: seed, isDark: isDark)
        }
    }

    static func parseHex(_ raw: String) -> UIColor? {
        var cleaned = raw.trimmingCharacters(in: .whitespacesAndNewlines)
        if cleaned.hasPrefix("#") { cleaned.removeFirst() }
        if cleaned.count == 3 {
            cleaned = cleaned.map { "\($0)\($0)" }.joined()
        }
        guard cleaned.count == 6, let value = UInt32(cleaned, radix: 16) else { return nil }
        return rgb(value)
    }

    static func formatHex(_ color: UIColor) -> String {
        var r: CGFloat = 0, g: CGFloat = 0, b: CGFloat = 0, a: CGFloat = 0
        guard color.getRed(&r, green: &g, blue: &b, alpha: &a) else { return defaultCustomHex }
        return String(
            format: "#%02X%02X%02X",
            Int(round(max(0, min(1, r)) * 255)),
            Int(round(max(0, min(1, g)) * 255)),
            Int(round(max(0, min(1, b)) * 255))
        )
    }

    static func rgb(_ value: UInt32) -> UIColor {
        UIColor(
            red: CGFloat((value >> 16) & 255) / 255,
            green: CGFloat((value >> 8) & 255) / 255,
            blue: CGFloat(value & 255) / 255,
            alpha: 1
        )
    }

    private static func deriveCustomTokens(seed: UIColor, isDark: Bool) -> HubPaletteTokens {
        var h: CGFloat = 0, s: CGFloat = 0, v: CGFloat = 0, a: CGFloat = 0
        seed.getHue(&h, saturation: &s, brightness: &v, alpha: &a)
        let isNeutral = s < 0.08
        let tintSat = isNeutral ? s : max(0.30, min(0.85, s))

        if !isDark {
            let primary = tuneLightPrimary(hue: h, rawSat: s, rawVal: v, original: seed)
            let onPrimary = contrastOn(primary)
            let hueTint = UIColor(hue: h, saturation: tintSat, brightness: 0.90, alpha: 1)
            let bg = blend(rgb(0xF5F6F9), hueTint, ratio: isNeutral ? 0.02 : 0.06)
            let surface = UIColor.white
            let variant = blend(rgb(0xECEEF3), hueTint, ratio: isNeutral ? 0.04 : 0.12)
            let chipBg = blend(.white, primary, ratio: 0.17)
            let chipFg = blend(primary, .black, ratio: 0.24)
            return HubPaletteTokens(
                background: bg, surface: surface, variant: variant,
                primary: primary, onPrimary: onPrimary,
                primaryChip: chipFg, primaryChipBackground: chipBg
            )
        } else {
            let darkPrimarySat = isNeutral ? s : max(0.28, min(0.54, s))
            let primary = tuneDarkPrimary(hue: h, sat: darkPrimarySat)
            let onPrimary = UIColor(hue: h, saturation: isNeutral ? s : max(0.45, min(0.85, s)), brightness: 0.28, alpha: 1)
            let darkHue = UIColor(hue: h, saturation: isNeutral ? 0 : 0.48, brightness: 0.26, alpha: 1)
            let bg = blend(rgb(0x0E1014), darkHue, ratio: isNeutral ? 0.02 : 0.18)
            let surface = blend(rgb(0x181B21), darkHue, ratio: isNeutral ? 0.03 : 0.20)
            let variant = blend(rgb(0x242832), darkHue, ratio: isNeutral ? 0.04 : 0.24)
            let chipBg = blend(rgb(0x1A1E26), primary, ratio: 0.28)
            let chipFg = blend(primary, .white, ratio: 0.42)
            return HubPaletteTokens(
                background: bg, surface: surface, variant: variant,
                primary: primary, onPrimary: onPrimary,
                primaryChip: chipFg, primaryChipBackground: chipBg
            )
        }
    }

    private static func tuneLightPrimary(hue: CGFloat, rawSat: CGFloat, rawVal: CGFloat, original: UIColor) -> UIColor {
        if contrastRatio(original, .white) >= 4.2 && rawVal >= 0.20 {
            return original
        }
        let sat = rawSat < 0.08 ? rawSat : max(0.35, min(0.92, rawSat))
        var val = max(0.24, min(0.78, rawVal))
        var candidate = UIColor(hue: hue, saturation: sat, brightness: val, alpha: 1)
        var steps = 0
        while contrastRatio(candidate, .white) < 4.2 && val > 0.24 && steps < 18 {
            val = max(0.24, val - 0.035)
            candidate = UIColor(hue: hue, saturation: sat, brightness: val, alpha: 1)
            steps += 1
        }
        return candidate
    }

    private static func tuneDarkPrimary(hue: CGFloat, sat: CGFloat) -> UIColor {
        var v: CGFloat = 0.96
        var s = sat
        let darkSurface = rgb(0x181B21)
        var candidate = UIColor(hue: hue, saturation: s, brightness: v, alpha: 1)
        var steps = 0
        while contrastRatio(candidate, darkSurface) < 6.5 && steps < 16 {
            s = max(0.18, s - 0.03)
            v = min(1.0, v + 0.02)
            candidate = UIColor(hue: hue, saturation: s, brightness: v, alpha: 1)
            steps += 1
        }
        return candidate
    }

    private static func relativeLuminance(_ color: UIColor) -> CGFloat {
        var r: CGFloat = 0, g: CGFloat = 0, b: CGFloat = 0, a: CGFloat = 0
        color.getRed(&r, green: &g, blue: &b, alpha: &a)
        func lin(_ c: CGFloat) -> CGFloat {
            c <= 0.03928 ? c / 12.92 : pow((c + 0.055) / 1.055, 2.4)
        }
        return 0.2126 * lin(r) + 0.7152 * lin(g) + 0.0722 * lin(b)
    }

    private static func contrastRatio(_ fg: UIColor, _ bg: UIColor) -> CGFloat {
        let l1 = relativeLuminance(fg)
        let l2 = relativeLuminance(bg)
        return (max(l1, l2) + 0.05) / (min(l1, l2) + 0.05)
    }

    private static func contrastOn(_ color: UIColor) -> UIColor {
        var r: CGFloat = 0, g: CGFloat = 0, b: CGFloat = 0, a: CGFloat = 0
        color.getRed(&r, green: &g, blue: &b, alpha: &a)
        let luma = 0.299 * r + 0.587 * g + 0.114 * b
        return luma > 0.62 ? rgb(0x10141C) : .white
    }

    private static func blend(_ from: UIColor, _ to: UIColor, ratio: CGFloat) -> UIColor {
        let t = max(0, min(1, ratio))
        let inv = 1 - t
        var r1: CGFloat = 0, g1: CGFloat = 0, b1: CGFloat = 0, a1: CGFloat = 0
        var r2: CGFloat = 0, g2: CGFloat = 0, b2: CGFloat = 0, a2: CGFloat = 0
        from.getRed(&r1, green: &g1, blue: &b1, alpha: &a1)
        to.getRed(&r2, green: &g2, blue: &b2, alpha: &a2)
        return UIColor(red: r1 * inv + r2 * t, green: g1 * inv + g2 * t, blue: b1 * inv + b2 * t, alpha: 1)
    }
}

private struct HubThemeRevisionKey: EnvironmentKey {
    static let defaultValue = ""
}

extension EnvironmentValues {
    var hubThemeRevision: String {
        get { self[HubThemeRevisionKey.self] }
        set { self[HubThemeRevisionKey.self] = newValue }
    }
}

enum HubTheme {
    static var background: Color { dynamicPalette { $0.background } }
    static var surface: Color { dynamicPalette { $0.surface } }
    static var variant: Color { dynamicPalette { $0.variant } }
    static var primary: Color { dynamicPalette { $0.primary } }
    static var onPrimary: Color { dynamicPalette { $0.onPrimary } }
    static let text = adaptive(0x171A21, 0xECEEF4)
    static let secondary = adaptive(0x505666, 0xA4AAB8)
    static let neutral = adaptive(0x535B6B, 0xA8AFBF)
    static let neutralBackground = adaptive(0xEFF1F6, 0x242832)
    static let info = adaptive(0x1560BC, 0x85C2FF)
    static let infoBackground = adaptive(0xE6F2FE, 0x122B47)
    static let success = adaptive(0x17743E, 0x6EE0A0)
    static let successBackground = adaptive(0xE7F7ED, 0x112E1F)
    static let badge = success
    static let badgeBackground = successBackground
    static var primaryChip: Color { dynamicPalette { $0.primaryChip } }
    static var primaryChipBackground: Color { dynamicPalette { $0.primaryChipBackground } }
    static let warning = adaptive(0xAB5405, 0xFFC870)
    static let warningBackground = adaptive(0xFFF1DD, 0x36250E)
    static let engineSystem4 = adaptive(0x0A698A, 0x74D9F2)
    static let engineSystem4Background = adaptive(0xE2F4FA, 0x0F2E3A)
    static let engineSystem35 = adaptive(0x5D3CC2, 0xC8B6FF)
    static let engineSystem35Background = adaptive(0xF0ECFD, 0x261E46)
    static let engineSystem13 = adaptive(0xA32F65, 0xF5A4CA)
    static let engineSystem13Background = adaptive(0xFCEBF2, 0x3B1B2B)

    private static func dynamicPalette(_ pick: @escaping (HubPaletteTokens) -> UIColor) -> Color {
        Color(UIColor { traits in
            pick(HubPalette.currentTokens(isDark: traits.userInterfaceStyle == .dark))
        })
    }

    private static func adaptive(_ light: UInt32, _ dark: UInt32) -> Color {
        Color(UIColor { traits in
            HubPalette.rgb(traits.userInterfaceStyle == .dark ? dark : light)
        })
    }
}

struct HubCard: ViewModifier {
    @Environment(\.hubThemeRevision) private var themeRevision

    func body(content: Content) -> some View {
        let _ = themeRevision
        content.frame(maxWidth: .infinity, alignment: .leading).padding(20)
            .background(HubTheme.surface)
            .clipShape(RoundedRectangle(cornerRadius: 22, style: .continuous))
    }
}

struct HubListStyle: ViewModifier {
    @Environment(\.hubThemeRevision) private var themeRevision

    @ViewBuilder func body(content: Content) -> some View {
        let _ = themeRevision
        if #available(iOS 16.0, *) {
            content.scrollContentBackground(.hidden).background(HubTheme.background)
        } else {
            content.background(HubTheme.background)
        }
    }
}

struct HubPrimaryButton: ButtonStyle {
    func makeBody(configuration: Configuration) -> some View {
        ButtonBody(configuration: configuration)
    }

    private struct ButtonBody: View {
        @Environment(\.hubThemeRevision) private var themeRevision
        @Environment(\.isEnabled) private var enabled
        let configuration: Configuration

        var body: some View {
            let _ = themeRevision
            configuration.label.font(.headline).frame(maxWidth: .infinity, minHeight: 52)
                .foregroundColor(HubTheme.onPrimary)
                .background(HubTheme.primary)
                .clipShape(RoundedRectangle(cornerRadius: 16, style: .continuous))
                .opacity(enabled ? (configuration.isPressed ? 0.75 : 1) : 0.45)
        }
    }
}

struct HubBadge: View {
    @Environment(\.hubThemeRevision) private var themeRevision
    @Environment(\.colorScheme) private var colorScheme
    enum Tone {
        case neutral, info, success, primary, warning, engineSystem4, engineSystem35, engineSystem13
    }

    let title: String
    let tone: Tone

    init(title: String, tone: Tone) {
        self.title = title
        self.tone = tone
    }

    init(title: String, success: Bool = false) {
        self.title = title
        self.tone = success ? .success : .neutral
    }

    private var foreground: Color {
        switch tone {
        case .neutral: return HubTheme.neutral
        case .info: return HubTheme.info
        case .success: return HubTheme.success
        case .primary: return HubTheme.primaryChip
        case .warning: return HubTheme.warning
        case .engineSystem4: return HubTheme.engineSystem4
        case .engineSystem35: return HubTheme.engineSystem35
        case .engineSystem13: return HubTheme.engineSystem13
        }
    }

    private var background: Color {
        switch tone {
        case .neutral: return HubTheme.neutralBackground
        case .info: return HubTheme.infoBackground
        case .success: return HubTheme.successBackground
        case .primary: return HubTheme.primaryChipBackground
        case .warning: return HubTheme.warningBackground
        case .engineSystem4: return HubTheme.engineSystem4Background
        case .engineSystem35: return HubTheme.engineSystem35Background
        case .engineSystem13: return HubTheme.engineSystem13Background
        }
    }

    var body: some View {
        let _ = themeRevision
        Text(LocalizedStringKey(title)).font(.caption.weight(.medium))
            .lineLimit(1).fixedSize(horizontal: true, vertical: false)
            .padding(.horizontal, 9).padding(.vertical, 5)
            .foregroundColor(foreground)
            .background(background)
            .clipShape(Capsule())
            .overlay(
                Capsule()
                    .strokeBorder(foreground.opacity(colorScheme == .dark ? 0.26 : 0.16), lineWidth: 0.75)
            )
    }
}

struct HubSectionHeader: View {
    @Environment(\.hubThemeRevision) private var themeRevision
    let title: String
    var subtitle: String? = nil
    let symbol: String

    var body: some View {
        let _ = themeRevision
        HStack(spacing: 14) {
            Image(systemName: symbol).font(.title2)
                .foregroundColor(HubTheme.primary).frame(width: 48, height: 48)
                .background(HubTheme.variant).clipShape(RoundedRectangle(cornerRadius: 14))
            VStack(alignment: .leading, spacing: 5) {
                Text(LocalizedStringKey(title)).font(.headline).foregroundColor(HubTheme.text)
                if let subtitle {
                    Text(LocalizedStringKey(subtitle)).font(.subheadline).foregroundColor(HubTheme.secondary)
                        .fixedSize(horizontal: false, vertical: true)
                }
            }
            Spacer(minLength: 0)
        }.padding(.vertical, 8).accessibilityElement(children: .combine)
    }
}

struct HubActionLabel: View {
    @Environment(\.hubThemeRevision) private var themeRevision
    let title: String
    let symbol: String
    var destructive = false
    var navigates = true

    var body: some View {
        let _ = themeRevision
        HStack(spacing: 14) {
            Image(systemName: symbol).font(.system(size: 18, weight: .medium))
                .foregroundColor(destructive ? .red : HubTheme.primary)
                .frame(width: 42, height: 42).background(HubTheme.variant)
                .clipShape(RoundedRectangle(cornerRadius: 12))
            Text(LocalizedStringKey(title)).font(.body.weight(.semibold)).foregroundColor(destructive ? .red : HubTheme.text)
            Spacer(minLength: 8)
            if navigates {
                Image(systemName: "chevron.right").font(.caption.weight(.semibold)).foregroundColor(HubTheme.secondary)
            }
        }.padding(.vertical, 7).contentShape(Rectangle())
    }
}

enum HubAppearance: String, CaseIterable, Identifiable {
    case system, light, dark
    static let storageKey = "hub.appearance"
    var id: String { rawValue }
    var title: String {
        switch self {
        case .system: return "Follow system"
        case .light: return "Light"
        case .dark: return "Dark"
        }
    }
    var scheme: ColorScheme? {
        switch self {
        case .system: return nil
        case .light: return .light
        case .dark: return .dark
        }
    }
    var interfaceStyle: UIUserInterfaceStyle {
        switch self {
        case .system: return .unspecified
        case .light: return .light
        case .dark: return .dark
        }
    }
}

@MainActor
enum HubAppearanceTransition {
    private static let overlayTag = 0x45485452
    private static let duration: TimeInterval = 0.34
    private static var generation: UInt64 = 0

    private static var allWindows: [UIWindow] {
        UIApplication.shared.connectedScenes
            .compactMap { $0 as? UIWindowScene }
            .flatMap(\.windows)
    }

    private static func effectiveStyle(for window: UIWindow, appearance: HubAppearance) -> UIUserInterfaceStyle {
        switch appearance {
        case .light: return .light
        case .dark: return .dark
        case .system:
            return (window.windowScene?.screen ?? window.screen).traitCollection.userInterfaceStyle
        }
    }

    static func syncWindows(to appearance: HubAppearance) {
        let style = appearance.interfaceStyle
        let windows = allWindows
        for window in windows {
            if window.overrideUserInterfaceStyle != style {
                window.overrideUserInterfaceStyle = style
            }
        }
        applyPaletteChrome(to: windows)
    }

    static func transition(to next: HubAppearance, commit: () -> Void) {
        let windows = allWindows
        let visibleWindows = windows.filter { !$0.isHidden && $0.alpha > 0 }
        let styleChanges = visibleWindows.contains { window in
            window.traitCollection.userInterfaceStyle != effectiveStyle(for: window, appearance: next)
        }

        guard styleChanges, !UIAccessibility.isReduceMotionEnabled else {
            for window in windows {
                if let existing = window.viewWithTag(overlayTag) {
                    existing.layer.removeAllAnimations()
                    existing.removeFromSuperview()
                }
                window.overrideUserInterfaceStyle = next.interfaceStyle
            }
            commit()
            return
        }

        runSnapshotCrossDissolve(windows: windows, visibleWindows: visibleWindows) {
            for window in windows {
                window.overrideUserInterfaceStyle = next.interfaceStyle
            }
            commit()
        }
    }

    private static func applyPaletteChrome(to windows: [UIWindow]) {
        UITableView.appearance().backgroundColor = UIColor(HubTheme.background)
        UITableViewCell.appearance().backgroundColor = UIColor(HubTheme.surface)
        let tint = UIColor(HubTheme.primary)
        for window in windows {
            window.tintColor = tint
        }
    }

    static func transitionPalette(commit: () -> Void) {
        let windows = allWindows
        let visibleWindows = windows.filter { !$0.isHidden && $0.alpha > 0 }

        guard !visibleWindows.isEmpty, !UIAccessibility.isReduceMotionEnabled else {
            for window in windows {
                if let existing = window.viewWithTag(overlayTag) {
                    existing.layer.removeAllAnimations()
                    existing.removeFromSuperview()
                }
            }
            commit()
            applyPaletteChrome(to: windows)
            return
        }

        runSnapshotCrossDissolve(windows: windows, visibleWindows: visibleWindows) {
            commit()
            applyPaletteChrome(to: windows)
        }
    }

    private static func runSnapshotCrossDissolve(
        windows: [UIWindow],
        visibleWindows: [UIWindow],
        commit: () -> Void
    ) {
        generation &+= 1
        let currentGen = generation
        var snapshots: [UIView] = []
        for window in visibleWindows {
            let captured = window.snapshotView(afterScreenUpdates: false)
            if let existing = window.viewWithTag(overlayTag) {
                existing.layer.removeAllAnimations()
                existing.removeFromSuperview()
            }
            if let snapshot = captured {
                snapshot.frame = window.bounds
                snapshot.autoresizingMask = [.flexibleWidth, .flexibleHeight]
                snapshot.isUserInteractionEnabled = false
                snapshot.tag = overlayTag
                window.addSubview(snapshot)
                snapshots.append(snapshot)
            }
        }

        commit()
        for window in visibleWindows {
            window.layoutIfNeeded()
        }

        guard !snapshots.isEmpty else { return }
        DispatchQueue.main.async {
            guard currentGen == generation else { return }
            UIView.animate(
                withDuration: duration,
                delay: 0,
                options: [.curveEaseInOut, .allowUserInteraction]
            ) {
                for snapshot in snapshots {
                    snapshot.alpha = 0
                }
            } completion: { _ in
                for snapshot in snapshots {
                    snapshot.removeFromSuperview()
                }
            }
        }
    }
}

struct HubAppearanceModifier: ViewModifier {
    @AppStorage(HubAppearance.storageKey) private var appearance = HubAppearance.system.rawValue
    @AppStorage(HubPalette.storageKey) private var palette = HubPalette.indigo.rawValue
    @AppStorage(HubPalette.customHexKey) private var customHex = HubPalette.defaultCustomHex
    private var resolved: HubAppearance { HubAppearance(rawValue: appearance) ?? .system }

    func body(content: Content) -> some View {
        let revision = "\(palette):\(customHex)"
        content
            .environment(\.hubThemeRevision, revision)
            .tint(HubTheme.primary).accentColor(HubTheme.primary)
            .preferredColorScheme(resolved.scheme)
            .onAppear { HubAppearanceTransition.syncWindows(to: resolved) }
    }
}
