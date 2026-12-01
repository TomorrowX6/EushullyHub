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
