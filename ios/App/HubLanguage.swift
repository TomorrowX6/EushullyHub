import Foundation

enum HubLanguage: String, CaseIterable {
    static let storageKey = "hub.language"

    case system, english = "en", japanese = "ja", simplifiedChinese = "zh-Hans"

    func resolved(preferredLanguages: [String] = Locale.preferredLanguages) -> Self {
        guard self == .system else { return self }
        for language in preferredLanguages {
            switch Locale(identifier: language).languageCode {
            case "en": return .english
            case "ja": return .japanese
            case "zh": return .simplifiedChinese
            default: continue
            }
        }
        return .english
    }

    var locale: Locale { Locale(identifier: resolved().rawValue) }

    static func text(_ key: String) -> String {
        let stored = UserDefaults.standard.string(forKey: storageKey)
        let language = (Self(rawValue: stored ?? "") ?? .system).resolved().rawValue
        let bundle = Bundle.main.url(forResource: language, withExtension: "lproj").flatMap(Bundle.init(url:))
        return bundle?.localizedString(forKey: key, value: key, table: nil) ?? key
    }
}
