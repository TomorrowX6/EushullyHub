import Foundation

struct HubCatalogGame: Decodable, Identifiable {
    let id: String
    let titleZh: String
    let titleJa: String
    let titleEn: String
    let engineBuild: String
    let catalogTitle: String
    let year: Int
    let artwork: String
    let supportsOnlineBaseInstall: Bool
    let hasOnlineChinesePack: Bool
    let hasChinese: Bool
    let modifierPresets: [ModifierPreset]
    let characterModifier: CharacterModifierSpec?

    static let entries: [Self] = {
        guard let url = Bundle.main.url(forResource: "catalog", withExtension: "json", subdirectory: "Catalog"),
              let data = try? Data(contentsOf: url) else { return [] }
        return (try? JSONDecoder().decode([Self].self, from: data)) ?? []
    }()

    static let byID = Dictionary(uniqueKeysWithValues: entries.map { ($0.id, $0) })
    static let order = Dictionary(uniqueKeysWithValues: entries.enumerated().map { ($0.element.id, $0.offset) })

    func title(for locale: Locale) -> String {
        switch locale.languageCode {
        case "zh": return titleZh
        case "ja": return titleJa
        default: return titleEn
        }
    }

    var artworkURL: URL? {
        Bundle.main.url(forResource: artwork, withExtension: nil, subdirectory: "Catalog")
    }
}

enum HubGameSort: String, CaseIterable {
    case catalog, title, release
}

enum HubLibraryEntry: Identifiable {
    case installed(InstalledGame)
    case catalogued(HubCatalogGame)

    var id: String {
        switch self {
        case .installed(let game): return "installed:" + game.id
        case .catalogued(let game): return "catalog:" + game.id
        }
    }

    var isInstalled: Bool {
        if case .installed = self { return true }
        return false
    }

    var catalog: HubCatalogGame? {
        switch self {
        case .installed(let game): return game.catalog
        case .catalogued(let game): return game
        }
    }

    func title(for locale: Locale) -> String {
        switch self {
        case .installed(let game): return game.title(for: locale)
        case .catalogued(let game): return game.title(for: locale)
        }
    }

    func searchTerms(for locale: Locale) -> [String] {
        var terms = [title(for: locale)]
        if case .installed(let game) = self { terms += [game.id, game.profile.CatalogTitle] }
        if let catalog { terms += [catalog.id, catalog.titleEn, catalog.titleJa, catalog.titleZh, catalog.catalogTitle] }
        return terms
    }
}
