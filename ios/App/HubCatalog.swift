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
    let itemModifier: GameItemModifierSpec?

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

    var favoriteKey: String {
        switch self {
        case .installed(let game):
            return HubFavorites.key(catalog: game.catalog, game: game)
        case .catalogued(let game):
            return HubFavorites.key(catalog: game, game: nil)
        }
    }
}

enum HubFavorites {
    static let idsStorageKey = "hub.favoriteGameIDs"

    private static func isBlank(_ value: String) -> Bool {
        value.trimmingCharacters(in: .whitespacesAndNewlines).isEmpty
    }

    static func key(catalog: HubCatalogGame?, game: InstalledGame?) -> String {
        if let catalog { return "catalog:" + catalog.id }
        if let game { return "local:" + game.id }
        return ""
    }

    static func decode(_ raw: String) -> Set<String> {
        guard !raw.isEmpty,
              let data = raw.data(using: .utf8),
              let array = try? JSONDecoder().decode([String].self, from: data) else {
            return []
        }
        return Set(array.filter { !isBlank($0) })
    }

    static func encode(_ ids: Set<String>) -> String {
        let sorted = ids.filter { !isBlank($0) }.sorted()
        guard !sorted.isEmpty,
              let data = try? JSONEncoder().encode(sorted),
              let text = String(data: data, encoding: .utf8) else {
            return ""
        }
        return text
    }

    static func contains(_ key: String, in raw: String) -> Bool {
        guard !isBlank(key) else { return false }
        return decode(raw).contains(key)
    }

    static func toggled(_ key: String, in raw: String) -> String {
        guard !isBlank(key) else { return raw }
        var ids = decode(raw)
        if ids.contains(key) {
            ids.remove(key)
        } else {
            ids.insert(key)
        }
        return encode(ids)
    }

    static func partition(_ entries: [HubLibraryEntry], rawIDs: String)
        -> (favorites: [HubLibraryEntry], others: [HubLibraryEntry])
    {
        let ids = decode(rawIDs)
        guard !ids.isEmpty else { return ([], entries) }
        var favorites: [HubLibraryEntry] = []
        var others: [HubLibraryEntry] = []
        for entry in entries {
            if ids.contains(entry.favoriteKey) {
                favorites.append(entry)
            } else {
                others.append(entry)
            }
        }
        return (favorites, others)
    }
}
