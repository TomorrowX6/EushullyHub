import SwiftUI
import UIKit

enum HubTheme {
    static let background = adaptive(0xF3F4F8, 0x0E1014)
    static let surface = adaptive(0xFFFFFF, 0x181B21)
    static let primary = adaptive(0x3F51B5, 0xA9B6FF)
    static let onPrimary = adaptive(0xFFFFFF, 0x0F1A5C)
    static let text = adaptive(0x171A21, 0xECEEF4)
    static let secondary = adaptive(0x5B6170, 0xA4AAB8)
    static let badge = adaptive(0x1F7A3D, 0x7FD79A)
    static let badgeBackground = adaptive(0xE0F4E6, 0x12301D)

    private static func adaptive(_ light: UInt32, _ dark: UInt32) -> Color {
        Color(UIColor { traits in
            let color = traits.userInterfaceStyle == .dark ? dark : light
            return UIColor(red: CGFloat((color >> 16) & 255) / 255,
                           green: CGFloat((color >> 8) & 255) / 255,
                           blue: CGFloat(color & 255) / 255, alpha: 1)
        })
    }
}

struct HubCard: ViewModifier {
    func body(content: Content) -> some View {
        content.frame(maxWidth: .infinity, alignment: .leading)
            .padding(20)
            .background(HubTheme.surface, in: RoundedRectangle(cornerRadius: 22))
    }
}

struct HubPrimaryButton: ButtonStyle {
    @Environment(\.isEnabled) private var enabled

    func makeBody(configuration: Configuration) -> some View {
        configuration.label.font(.headline)
            .frame(maxWidth: .infinity, minHeight: 52)
            .foregroundColor(HubTheme.onPrimary)
            .background(HubTheme.primary, in: RoundedRectangle(cornerRadius: 16))
            .opacity(enabled ? (configuration.isPressed ? 0.75 : 1) : 0.45)
    }
}

struct HubBadge: View {
    let title: LocalizedStringKey

    var body: some View {
        Text(title).font(.caption.weight(.semibold))
            .foregroundColor(HubTheme.badge)
            .padding(.horizontal, 9).padding(.vertical, 4)
            .background(HubTheme.badgeBackground, in: Capsule())
    }
}

enum HubAppearance: String, CaseIterable {
    case system, light, dark

    var scheme: ColorScheme? {
        switch self {
        case .system: return nil
        case .light: return .light
        case .dark: return .dark
        }
    }
}
