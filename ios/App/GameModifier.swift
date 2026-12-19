import SwiftUI

struct ModifierPreset: Decodable, Identifiable {
    let labelZh: String
    let labelJa: String
    let labelEn: String
    let address: Int32
    let scale: Int
    let quickValues: [Int64]

    var id: Int32 { address }
    var displayAddress: String { "0x" + String(address, radix: 16, uppercase: true) }

    func label(_ locale: Locale) -> String {
        switch locale.languageCode {
        case "zh": return labelZh
        case "ja": return labelJa
        default: return labelEn
        }
    }
}

enum GameOptions {
    static func speedKey(_ game: String) -> String { "hub.game.speed." + game }
    static func encodingKey(_ game: String) -> String { "hub.game.encoding." + game }

    static func speed(_ game: String) -> Double {
        let stored = UserDefaults.standard.object(forKey: speedKey(game)) as? Double
        let global = UserDefaults.standard.object(forKey: "speed") as? Double
        return max(0.5, min(8, stored ?? global ?? 1))
    }

    static func encoding(_ game: String) -> Int {
        let stored = UserDefaults.standard.object(forKey: encodingKey(game)) as? Int
        return stored ?? UserDefaults.standard.integer(forKey: "codepage")
    }
}

struct CharacterEntry: Decodable, Identifiable {
    let id: Int
    let nameZh: String
    let nameJa: String
    let nameEn: String

    func name(_ locale: Locale) -> String {
        switch locale.languageCode {
        case "zh": return nameZh
        case "ja": return nameJa
        default: return nameEn
        }
    }
}

struct CharacterStatTemplate: Decodable, Identifiable {
    let labelZh: String
    let labelJa: String
    let labelEn: String
    let baseAddress: Int32
    let stride: Int32
    let scale: Int
    let quickValues: [Int64]

    var id: Int32 { baseAddress }

    func address(for charId: Int) -> Int32 {
        baseAddress + Int32(charId) * stride
    }

    func displayAddress(for charId: Int) -> String {
        "0x" + String(address(for: charId), radix: 16, uppercase: true)
    }

    func label(_ locale: Locale) -> String {
        switch locale.languageCode {
        case "zh": return labelZh
        case "ja": return labelJa
        default: return labelEn
        }
    }
}

struct CharacterModifierSpec: Decodable {
    let minCharId: Int
    let maxCharId: Int
    let levelBase: Int32
    let flagBase: Int32
    let activeMask: Int64
    let activeValue: Int64
    let recruitedMask: Int64
    let characters: [CharacterEntry]
    let stats: [CharacterStatTemplate]

    func coversAddress(_ address: Int32) -> Bool {
        for stat in stats where stat.stride > 0 {
            let delta = address - stat.baseAddress
            if delta % stat.stride == 0 {
                let cid = Int(delta / stat.stride)
                if cid >= minCharId && cid <= maxCharId { return true }
            }
        }
        return false
    }
}

enum ItemStorageMode: String, Decodable {
    case direct1D = "DIRECT_1D"
    case faction2D = "FACTION_2D"
    case resources7 = "RESOURCES_7"
    case slotWarehouse = "SLOT_WAREHOUSE"
    case cardDeckUnlock = "CARD_DECK_UNLOCK"
}

enum ItemBucket: String, Decodable {
    case material
    case consumable
    case equipment
    case key
    case other
    case exclude
}

enum ItemRuleField: String, Decodable {
    case id
    case cat
    case aux
    case aux2
}

struct ItemPredicateAtom: Decodable {
    let field: ItemRuleField
    let lo: Int64
    let hi: Int64
    let neg: Bool

    func matches(id: Int, cat: Int64, aux: Int64, aux2: Int64) -> Bool {
        let value: Int64
        switch field {
        case .id: value = Int64(id)
        case .cat: value = cat
        case .aux: value = aux
        case .aux2: value = aux2
        }
        let inside = value >= lo && value <= hi
        return neg ? !inside : inside
    }
}

struct ItemClassifyClause: Decodable {
    let bucket: ItemBucket
    let atoms: [ItemPredicateAtom]
}

struct ItemCapClause: Decodable {
    let cap: Int
    let atoms: [ItemPredicateAtom]
}

struct FixedResourceEntry: Decodable, Identifiable {
    let id: Int
    let nameZh: String
    let nameJa: String
    let nameEn: String

    func name(_ locale: Locale) -> String {
        switch locale.languageCode {
        case "zh": return nameZh
        case "ja": return nameJa
        default: return nameEn
        }
    }
}

struct ItemBankSpec: Decodable, Identifiable {
    let id: String
    let labelZh: String
    let labelJa: String
    let labelEn: String
    let storageMode: ItemStorageMode
    let stockBase: Int32
    let stockCap: Int
    let minId: Int32
    let maxId: Int32
    let nameBase: Int32
    let nameStride: Int32
    let nameOffset: Int32
    let catBase: Int32
    let auxBase: Int32
    let aux2Base: Int32
    let obtainedBase: Int32
    let bookBase: Int32
    let factionAddr: Int32
    let factionStride: Int32
    let defaultFaction: Int32
    let slotCount: Int32
    let slotRankBase: Int32
    let slotFlagBase: Int32
    let slotDurBase: Int32
    let defaultDurBase: Int32
    let weaponDeckBase: Int32
    let actionDeckBase: Int32
    let deckSlotCount: Int32
    let fixedEntries: [FixedResourceEntry]
    let classifyClauses: [ItemClassifyClause]
    let defaultBucket: ItemBucket
    let capClauses: [ItemCapClause]

    func label(_ locale: Locale) -> String {
        switch locale.languageCode {
        case "zh": return labelZh
        case "ja": return labelJa
        default: return labelEn
        }
    }

    func classify(id: Int, cat: Int64, aux: Int64, aux2: Int64) -> ItemBucket {
        for clause in classifyClauses {
            if clause.atoms.allSatisfy({ $0.matches(id: id, cat: cat, aux: aux, aux2: aux2) }) {
                return clause.bucket
            }
        }
        return defaultBucket
    }

    func capForItem(id: Int, cat: Int64, aux: Int64, aux2: Int64) -> Int {
        for clause in capClauses {
            if clause.atoms.allSatisfy({ $0.matches(id: id, cat: cat, aux: aux, aux2: aux2) }) {
                return clause.cap
            }
        }
        return stockCap
    }
}

struct GameItemModifierSpec: Decodable {
    let gameId: String
    let banks: [ItemBankSpec]
}

struct LiveItemRow: Identifiable, Hashable {
    let id: Int
    let name: String
    let cat: Int64
    let aux: Int64
    let aux2: Int64
    let bucket: ItemBucket
    let cap: Int
    var stock: Int64
}

enum ItemModifierEngine {
    private static let batchChunkSize = 16384
    private static let queryJsonCapacity = 1024 * 1024

    static func batchRead(addrs: [Int32]) -> [Int64]? {
        if addrs.isEmpty { return [] }
        var result: [Int64] = []
        result.reserveCapacity(addrs.count)
        var offset = 0
        while offset < addrs.count {
            let end = min(offset + batchChunkSize, addrs.count)
            let aSlice = Array(addrs[offset..<end])
            var outVals = [Int64](repeating: 0, count: aSlice.count)
            let readCount = aSlice.withUnsafeBufferPointer { aPtr in
                outVals.withUnsafeMutableBufferPointer { vPtr in
                    ome_read_global_int_batch(aPtr.baseAddress, Int32(aSlice.count), vPtr.baseAddress)
                }
            }
            guard readCount == Int32(aSlice.count) else { return nil }
            result.append(contentsOf: outVals)
            offset = end
        }
        return result
    }

    static func batchWrite(addrs: [Int32], vals: [Int64]) -> Bool {
        guard addrs.count == vals.count else { return false }
        if addrs.isEmpty { return true }
        var offset = 0
        while offset < addrs.count {
            let end = min(offset + batchChunkSize, addrs.count)
            let aSlice = Array(addrs[offset..<end])
            let vSlice = Array(vals[offset..<end])
            let written = aSlice.withUnsafeBufferPointer { aPtr in
                vSlice.withUnsafeBufferPointer { vPtr in
                    ome_write_global_int_batch(aPtr.baseAddress, vPtr.baseAddress, Int32(aSlice.count))
                }
            }
            if written < 0 { return false }
            offset = end
        }
        return true
    }

    static func resolveFaction(for bank: ItemBankSpec) -> Int32 {
        guard bank.factionAddr >= 0 else { return bank.defaultFaction }
        var val: Int64 = 0
        if ome_read_global_int(bank.factionAddr, &val) == 0, val >= 1, val <= 64 {
            return Int32(val)
        }
        return bank.defaultFaction
    }

    private static func queryRawItems(bank: ItemBankSpec, effectiveStockBase: Int32) -> [LiveItemRow]? {
        var buffer = [CChar](repeating: 0, count: queryJsonCapacity)
        let written = buffer.withUnsafeMutableBufferPointer { ptr -> Int32 in
            ome_query_items_json(
                bank.nameBase, bank.nameStride, bank.nameOffset,
                effectiveStockBase, bank.catBase, bank.auxBase, bank.aux2Base,
                bank.minId, bank.maxId, ptr.baseAddress, Int32(queryJsonCapacity)
            )
        }
        guard written >= 0 else { return nil }
        let data = buffer.withUnsafeBytes { raw -> Data in
            Data(raw.prefix(min(Int(written), raw.count)))
        }
        guard let rows = (try? JSONSerialization.jsonObject(with: data)) as? [[Any]] else {
            return nil
        }
        var items: [LiveItemRow] = []
        items.reserveCapacity(rows.count)
        for row in rows where row.count >= 6 {
            guard let id = (row[0] as? NSNumber)?.intValue,
                  let name = row[1] as? String,
                  let cat = (row[2] as? NSNumber)?.int64Value,
                  let aux = (row[3] as? NSNumber)?.int64Value,
                  let aux2 = (row[4] as? NSNumber)?.int64Value,
                  let stock = (row[5] as? NSNumber)?.int64Value else { continue }
            let bucket = bank.classify(id: id, cat: cat, aux: aux, aux2: aux2)
            if bucket == .exclude { continue }
            let cap = bank.capForItem(id: id, cat: cat, aux: aux, aux2: aux2)
            items.append(LiveItemRow(
                id: id, name: name, cat: cat, aux: aux, aux2: aux2,
                bucket: bucket, cap: cap, stock: stock
            ))
        }
        return items
    }

    static func loadItems(bank: ItemBankSpec, locale: Locale) -> (items: [LiveItemRow], faction: Int32, usedSlots: Int)? {
        let faction = resolveFaction(for: bank)
        switch bank.storageMode {
        case .resources7:
            let base = bank.stockBase + faction * bank.factionStride
            let addrs = bank.fixedEntries.map { base + Int32($0.id) }
            guard let vals = batchRead(addrs: addrs) else { return nil }
            let items = zip(bank.fixedEntries, vals).map { entry, stock in
                LiveItemRow(
                    id: entry.id, name: entry.name(locale),
                    cat: 0, aux: 0, aux2: 0,
                    bucket: .material, cap: bank.stockCap, stock: stock
                )
            }
            return (items, faction, 0)

        case .slotWarehouse:
            guard var items = queryRawItems(bank: bank, effectiveStockBase: -1) else { return nil }
            let slotCount = Int(max(0, bank.slotCount))
            let slotAddrs = (0..<slotCount).map { bank.stockBase + Int32($0) }
            guard let slotVals = batchRead(addrs: slotAddrs) else { return nil }
            var counts: [Int: Int64] = [:]
            var used = 0
            for v in slotVals where v > 0 {
                used += 1
                counts[Int(v), default: 0] += 1
            }
            for i in items.indices {
                items[i].stock = counts[items[i].id] ?? 0
            }
            return (items, faction, used)

        case .direct1D:
            guard let items = queryRawItems(bank: bank, effectiveStockBase: bank.stockBase) else { return nil }
            return (items, faction, 0)

        case .faction2D, .cardDeckUnlock:
            let base = bank.stockBase + faction * bank.factionStride
            guard let items = queryRawItems(bank: bank, effectiveStockBase: base) else { return nil }
            return (items, faction, 0)
        }
    }

    private static func readDefaultDurability(bank: ItemBankSpec, itemId: Int) -> Int64 {
        guard bank.defaultDurBase >= 0 else { return 0 }
        var dur: Int64 = 0
        let rank5Addr = bank.defaultDurBase + Int32(itemId) * bank.nameStride + 5
        if ome_read_global_int(rank5Addr, &dur) == 0, dur > 0 { return dur }
        let baseAddr = bank.defaultDurBase + Int32(itemId) * bank.nameStride + bank.nameOffset
        if ome_read_global_int(baseAddr, &dur) == 0, dur > 0 { return dur }
        return 0
    }

    static func setItemCount(bank: ItemBankSpec, faction: Int32, item: LiveItemRow, targetCount: Int64) -> Bool {
        let clamped = max(0, min(Int64(item.cap), targetCount))
        switch bank.storageMode {
        case .direct1D, .faction2D, .resources7:
            let base = bank.storageMode == .direct1D ? bank.stockBase : bank.stockBase + faction * bank.factionStride
            var addrs: [Int32] = [base + Int32(item.id)]
            var vals: [Int64] = [clamped]
            if clamped > 0 {
                if bank.obtainedBase >= 0 {
                    addrs.append(bank.obtainedBase + Int32(item.id))
                    vals.append(1)
                }
                if bank.bookBase >= 0 {
                    addrs.append(bank.bookBase + Int32(item.id))
                    vals.append(1)
                }
            }
            return batchWrite(addrs: addrs, vals: vals)

        case .cardDeckUnlock:
            let base = bank.stockBase + faction * bank.factionStride
            let unlockVal: Int64 = clamped > 0 ? 1 : 0
            var addrs: [Int32] = [base + Int32(item.id)]
            var vals: [Int64] = [unlockVal]
            if unlockVal > 0, bank.deckSlotCount > 0 {
                let deckBase = (item.cat == 2 || item.cat == 7) ? bank.weaponDeckBase : bank.actionDeckBase
                if deckBase >= 0 {
                    let count = Int(bank.deckSlotCount)
                    let deckAddrs = (0..<count).map { deckBase + Int32($0) }
                    if let deckVals = batchRead(addrs: deckAddrs),
                       !deckVals.contains(Int64(item.id)),
                       let emptyIdx = deckVals.firstIndex(of: 0) {
                        addrs.append(deckBase + Int32(emptyIdx))
                        vals.append(Int64(item.id))
                    }
                }
            }
            return batchWrite(addrs: addrs, vals: vals)

        case .slotWarehouse:
            let slotCount = Int(max(0, bank.slotCount))
            let slotAddrs = (0..<slotCount).map { bank.stockBase + Int32($0) }
            guard let slotVals = batchRead(addrs: slotAddrs) else { return false }
            var matching: [Int] = []
            var empty: [Int] = []
            for (idx, v) in slotVals.enumerated() {
                if Int(v) == item.id {
                    matching.append(idx)
                } else if v == 0 {
                    empty.append(idx)
                }
            }
            let delta = Int(clamped) - matching.count
            if delta == 0 { return true }
            var addrs: [Int32] = []
            var vals: [Int64] = []
            if delta > 0 {
                let toAdd = min(delta, empty.count)
                let dur = readDefaultDurability(bank: bank, itemId: item.id)
                for s in empty.prefix(toAdd) {
                    let slot = Int32(s)
                    addrs.append(bank.stockBase + slot); vals.append(Int64(item.id))
                    if bank.slotRankBase >= 0 { addrs.append(bank.slotRankBase + slot); vals.append(5) }
                    if bank.slotFlagBase >= 0 { addrs.append(bank.slotFlagBase + slot); vals.append(0) }
                    if bank.slotDurBase >= 0 { addrs.append(bank.slotDurBase + slot); vals.append(dur) }
                }
                if toAdd > 0, bank.obtainedBase >= 0 {
                    addrs.append(bank.obtainedBase + Int32(item.id))
                    vals.append(1)
                }
            } else {
                let toRemove = min(-delta, matching.count)
                for s in matching.suffix(toRemove).reversed() {
                    let slot = Int32(s)
                    addrs.append(bank.stockBase + slot); vals.append(0)
                    if bank.slotRankBase >= 0 { addrs.append(bank.slotRankBase + slot); vals.append(0) }
                    if bank.slotFlagBase >= 0 { addrs.append(bank.slotFlagBase + slot); vals.append(0) }
                    if bank.slotDurBase >= 0 { addrs.append(bank.slotDurBase + slot); vals.append(0) }
                }
            }
            return batchWrite(addrs: addrs, vals: vals)
        }
    }

    static func bulkMax(bank: ItemBankSpec, faction: Int32, items: [LiveItemRow], bucket: ItemBucket) -> (ok: Bool, count: Int) {
        let targets = items.filter { $0.bucket == bucket && $0.bucket != .key && $0.bucket != .exclude }
        if targets.isEmpty { return (true, 0) }
        switch bank.storageMode {
        case .direct1D, .faction2D, .resources7:
            let base = bank.storageMode == .direct1D ? bank.stockBase : bank.stockBase + faction * bank.factionStride
            var addrs: [Int32] = []
            var vals: [Int64] = []
            addrs.reserveCapacity(targets.count * 3)
            vals.reserveCapacity(targets.count * 3)
            for item in targets {
                addrs.append(base + Int32(item.id))
                vals.append(Int64(item.cap))
                if bank.obtainedBase >= 0 {
                    addrs.append(bank.obtainedBase + Int32(item.id))
                    vals.append(1)
                }
                if bank.bookBase >= 0 {
                    addrs.append(bank.bookBase + Int32(item.id))
                    vals.append(1)
                }
            }
            return (batchWrite(addrs: addrs, vals: vals), targets.count)

        case .cardDeckUnlock:
            let base = bank.stockBase + faction * bank.factionStride
            let addrs = targets.map { base + Int32($0.id) }
            let vals = [Int64](repeating: 1, count: targets.count)
            return (batchWrite(addrs: addrs, vals: vals), targets.count)

        case .slotWarehouse:
            let slotCount = Int(max(0, bank.slotCount))
            let slotAddrs = (0..<slotCount).map { bank.stockBase + Int32($0) }
            guard let slotVals = batchRead(addrs: slotAddrs) else { return (false, 0) }
            var counts: [Int: Int] = [:]
            var empty: [Int] = []
            for (idx, v) in slotVals.enumerated() {
                if v > 0 {
                    counts[Int(v), default: 0] += 1
                } else {
                    empty.append(idx)
                }
            }
            var durs: [Int: Int64] = [:]
            if bank.defaultDurBase >= 0 {
                let r5Addrs = targets.map { bank.defaultDurBase + Int32($0.id) * bank.nameStride + 5 }
                let r1Addrs = targets.map { bank.defaultDurBase + Int32($0.id) * bank.nameStride + bank.nameOffset }
                let r5Vals = batchRead(addrs: r5Addrs) ?? []
                let r1Vals = batchRead(addrs: r1Addrs) ?? []
                for (i, item) in targets.enumerated() {
                    let v5 = i < r5Vals.count ? r5Vals[i] : 0
                    let v1 = i < r1Vals.count ? r1Vals[i] : 0
                    durs[item.id] = v5 > 0 ? v5 : (v1 > 0 ? v1 : 0)
                }
            }
            var addrs: [Int32] = []
            var vals: [Int64] = []
            var emptyPos = 0
            var touched: Set<Int> = []
            let maxPass = max(1, bank.stockCap)
            for level in 1...maxPass {
                if emptyPos >= empty.count { break }
                for item in targets {
                    if emptyPos >= empty.count { break }
                    let desired = min(level, item.cap)
                    let cur = counts[item.id] ?? 0
                    if cur < desired {
                        let slot = Int32(empty[emptyPos])
                        emptyPos += 1
                        counts[item.id] = cur + 1
                        touched.insert(item.id)
                        addrs.append(bank.stockBase + slot); vals.append(Int64(item.id))
                        if bank.slotRankBase >= 0 { addrs.append(bank.slotRankBase + slot); vals.append(5) }
                        if bank.slotFlagBase >= 0 { addrs.append(bank.slotFlagBase + slot); vals.append(0) }
                        if bank.slotDurBase >= 0 { addrs.append(bank.slotDurBase + slot); vals.append(durs[item.id] ?? 0) }
                    }
                }
            }
            if bank.obtainedBase >= 0 {
                for id in touched {
                    addrs.append(bank.obtainedBase + Int32(id))
                    vals.append(1)
                }
            }
            return (batchWrite(addrs: addrs, vals: vals), touched.count)
        }
    }
}

struct GameModifierView: View {
    @Environment(\.locale) private var locale
    let game: InstalledGame
    var live = false
    @State private var speed = 1.0
    @State private var encoding = 0
    @State private var address = ""
    @State private var input = ""
    @State private var values: [Int32: Int64] = [:]
    @State private var selectedCharId: Int = 1
    @State private var charLevels: [Int: Int64] = [:]
    @State private var activeCharIds: Set<Int> = []
    @State private var recruitedCharIds: Set<Int> = []
    @State private var busy = false
    @State private var failed = false

    private var charSpec: CharacterModifierSpec? { game.catalog?.characterModifier }
    private var itemSpec: GameItemModifierSpec? { game.catalog?.itemModifier }
    private var presets: [ModifierPreset] {
        let all = game.catalog?.modifierPresets ?? []
        guard let charSpec else { return all }
        return all.filter { !charSpec.coversAddress($0.address) }
    }

    private func sortedCharacters(_ spec: CharacterModifierSpec) -> [CharacterEntry] {
        spec.characters.enumerated().sorted { lhs, rhs in
            let lRank = activeCharIds.contains(lhs.element.id) ? 0
                : recruitedCharIds.contains(lhs.element.id) ? 1
                : (charLevels[lhs.element.id] ?? 0) > 0 ? 2 : 3
            let rRank = activeCharIds.contains(rhs.element.id) ? 0
                : recruitedCharIds.contains(rhs.element.id) ? 1
                : (charLevels[rhs.element.id] ?? 0) > 0 ? 2 : 3
            return lRank != rRank ? lRank < rRank : lhs.offset < rhs.offset
        }.map(\.element)
    }

    private func characterBadge(_ entry: CharacterEntry) -> String {
        var parts = [entry.name(locale)]
        if activeCharIds.contains(entry.id) {
            parts.append("★")
        }
        if let lv = charLevels[entry.id], lv > 0 {
            parts.append("Lv.\(lv)")
        }
        parts.append("(#\(entry.id))")
        return parts.joined(separator: " ")
    }

    var body: some View {
        Form {
            Section("Game speed") {
                Text(speed.formatted(.number.precision(.fractionLength(0...2))) + "×")
                Slider(value: Binding(get: { speed }, set: { value in
                    guard value != speed else { return }
                    speed = value
                    UserDefaults.standard.set(value, forKey: GameOptions.speedKey(game.id))
                    if live { ome_set_speed(Float(value)) }
                }), in: 0.5...8, step: 0.05)
            }
            if live {
                Section("Inventory & Value Scanner") {
                    if let itemSpec, !itemSpec.banks.isEmpty {
                        NavigationLink {
                            ItemModifierView(spec: itemSpec)
                        } label: {
                            Label("Materials & Items", systemImage: "shippingbox")
                        }
                    }
                    NavigationLink {
                        ValueScannerView()
                    } label: {
                        Label("Value Scanner", systemImage: "magnifyingglass")
                    }
                }
            }
            if !live {
                Picker("Text encoding", selection: Binding(get: { encoding }, set: { value in
                    guard value != encoding else { return }
                    encoding = value
                    UserDefaults.standard.set(value, forKey: GameOptions.encodingKey(game.id))
                })) {
                    Text("Automatic").tag(0)
                    Text("Japanese (CP932)").tag(932)
                    Text("Simplified Chinese (CP936)").tag(936)
                    Text("UTF-8").tag(65001)
                }
                Text("Open the game menu while playing to read or change values.")
                    .foregroundColor(.secondary)
                Section("Live tools available in-game") {
                    if let itemSpec, !itemSpec.banks.isEmpty {
                        VStack(alignment: .leading, spacing: 4) {
                            Label("Materials & Items", systemImage: "shippingbox")
                                .font(.subheadline.weight(.medium))
                            Text(itemSpec.banks.map { $0.label(locale) }.joined(separator: " · "))
                                .font(.caption)
                                .foregroundColor(.secondary)
                        }
                    }
                    VStack(alignment: .leading, spacing: 4) {
                        Label("Value Scanner", systemImage: "magnifyingglass")
                            .font(.subheadline.weight(.medium))
                        Text("Search and edit any live global variable while playing.")
                            .font(.caption)
                            .foregroundColor(.secondary)
                    }
                }
            }
            if !presets.isEmpty {
                Section("Modifier presets") {
                    ForEach(presets) { preset in
                        VStack(alignment: .leading, spacing: 6) {
                            Text(preset.label(locale))
                            Text(preset.displayAddress + (values[preset.address].map { " = \($0)" } ?? ""))
                                .font(.caption.monospaced()).foregroundColor(.secondary)
                            if live {
                                ScrollView(.horizontal, showsIndicators: false) {
                                    HStack {
                                        Button("Read") { access(preset.address) { values[preset.address] = $0 } }
                                        ForEach(preset.quickValues, id: \.self) { value in
                                            Button(value.formatted()) {
                                                access(preset.address, write: value) { values[preset.address] = $0 }
                                            }
                                        }
                                    }.buttonStyle(.bordered)
                                }
                            } else {
                                Text(preset.quickValues.map { $0.formatted() }.joined(separator: " · "))
                                    .foregroundColor(.secondary)
                            }
                        }
                    }
                }
            }
            if let charSpec {
                Section("Party & characters") {
                    Picker("Character", selection: $selectedCharId) {
                        ForEach(sortedCharacters(charSpec)) { entry in
                            Text(characterBadge(entry)).tag(entry.id)
                        }
                        if !charSpec.characters.contains(where: { $0.id == selectedCharId }) {
                            Text("#\(selectedCharId)").tag(selectedCharId)
                        }
                    }
                    Stepper("Character ID: #\(selectedCharId)", value: $selectedCharId, in: charSpec.minCharId...charSpec.maxCharId)
                        .font(.caption)
                    ForEach(charSpec.stats) { stat in
                        let targetAddr = stat.address(for: selectedCharId)
                        VStack(alignment: .leading, spacing: 6) {
                            Text(stat.label(locale))
                            Text(stat.displayAddress(for: selectedCharId) + (values[targetAddr].map { " = \($0)" } ?? ""))
                                .font(.caption.monospaced()).foregroundColor(.secondary)
                            if live {
                                ScrollView(.horizontal, showsIndicators: false) {
                                    HStack {
                                        Button("Read") { access(targetAddr) { values[targetAddr] = $0 } }
                                        ForEach(stat.quickValues, id: \.self) { value in
                                            Button(value.formatted()) {
                                                access(targetAddr, write: value) { values[targetAddr] = $0 }
                                            }
                                        }
                                    }.buttonStyle(.bordered)
                                }
                            } else {
                                Text(stat.quickValues.map { $0.formatted() }.joined(separator: " · "))
                                    .foregroundColor(.secondary)
                            }
                        }
                    }
                }
            }
            if live {
                Section("Custom global variable") {
                    TextField("Address (hex or decimal)", text: $address).autocapitalization(.none)
                    TextField("Value (integer)", text: $input).keyboardType(.numbersAndPunctuation)
                    HStack {
                        Button("Read") {
                            guard let parsed = parsedAddress else { failed = true; return }
                            access(parsed) { input = String($0); values[parsed] = $0 }
                        }
                        Button("Write") {
                            guard let parsed = parsedAddress,
                                  let value = Int64(input.trimmingCharacters(in: .whitespacesAndNewlines))
                            else { failed = true; return }
                            access(parsed, write: value) { values[parsed] = $0 }
                        }
                    }.buttonStyle(.bordered)
                }
            }
        }
        .disabled(busy)
        .navigationTitle("Modifier")
        .onAppear {
            speed = GameOptions.speed(game.id)
            encoding = GameOptions.encoding(game.id)
            if let charSpec {
                selectedCharId = charSpec.characters.first?.id ?? charSpec.minCharId
                if live { refreshPartyState(charSpec) }
            }
        }
        .onChange(of: selectedCharId) { newId in
            if live, let charSpec { refreshCharacterStats(charSpec, charId: newId) }
        }
        .alert("Operation failed", isPresented: $failed) { Button("OK", role: .cancel) {} }
    }

    private var parsedAddress: Int32? {
        let clean = address.trimmingCharacters(in: .whitespacesAndNewlines)
        return clean.lowercased().hasPrefix("0x") ? Int32(clean.dropFirst(2), radix: 16) : Int32(clean)
    }

    private func refreshPartyState(_ spec: CharacterModifierSpec) {
        let charIds = spec.characters.map(\.id)
        let statBases = spec.stats.map { ($0.baseAddress, $0.stride) }
        let globalAddrs = presets.map(\.address)
        Task { @MainActor in
            let scanned = await Task.detached(priority: .userInitiated) { () -> ([Int: Int64], Set<Int>, Set<Int>, [Int32: Int64]) in
                var levels: [Int: Int64] = [:]
                var active: Set<Int> = []
                var recruited: Set<Int> = []
                var refreshed: [Int32: Int64] = [:]
                for cid in charIds {
                    if spec.flagBase != 0 {
                        var flags: Int64 = 0
                        if ome_read_global_int(spec.flagBase + Int32(cid), &flags) == 0 {
                            if spec.activeMask != 0 && (flags & spec.activeMask) == spec.activeValue {
                                active.insert(cid)
                            }
                            if spec.recruitedMask != 0 && (flags & spec.recruitedMask) != 0 {
                                recruited.insert(cid)
                            }
                        }
                    }
                    if spec.levelBase != 0 {
                        var lv: Int64 = 0
                        if ome_read_global_int(spec.levelBase + Int32(cid), &lv) == 0, lv > 0 {
                            levels[cid] = lv
                        }
                    }
                }
                for addr in globalAddrs {
                    var current: Int64 = 0
                    if ome_read_global_int(addr, &current) == 0 {
                        refreshed[addr] = current
                    }
                }
                let firstChar = charIds.first(where: { active.contains($0) })
                    ?? charIds.first(where: { recruited.contains($0) })
                    ?? charIds.first ?? spec.minCharId
                for (base, stride) in statBases {
                    let addr = base + Int32(firstChar) * stride
                    var current: Int64 = 0
                    if ome_read_global_int(addr, &current) == 0 {
                        refreshed[addr] = current
                    }
                }
                return (levels, active, recruited, refreshed)
            }.value
            charLevels = scanned.0
            activeCharIds = scanned.1
            recruitedCharIds = scanned.2
            for (addr, current) in scanned.3 { values[addr] = current }
            if let first = sortedCharacters(spec).first {
                selectedCharId = first.id
            }
        }
    }

    private func refreshCharacterStats(_ spec: CharacterModifierSpec, charId: Int) {
        let statAddrs = spec.stats.map { $0.address(for: charId) }
        Task { @MainActor in
            let refreshed = await Task.detached(priority: .userInitiated) { () -> [Int32: Int64] in
                var out: [Int32: Int64] = [:]
                for addr in statAddrs {
                    var current: Int64 = 0
                    if ome_read_global_int(addr, &current) == 0 {
                        out[addr] = current
                    }
                }
                return out
            }.value
            for (addr, current) in refreshed { values[addr] = current }
        }
    }

    private func access(_ address: Int32, write: Int64? = nil, result: @escaping (Int64) -> Void) {
        guard !busy else { return }
        busy = true
        var refreshAddresses = write != nil ? presets.map(\.address) : []
        if write != nil, let charSpec {
            refreshAddresses.append(contentsOf: charSpec.stats.map { $0.address(for: selectedCharId) })
        }
        let cid = selectedCharId
        let lvAddr = charSpec.map { $0.levelBase != 0 ? $0.levelBase + Int32(cid) : 0 } ?? 0
        Task { @MainActor in
            let outcome = await Task.detached(priority: .userInitiated) { () -> (Int64, [Int32: Int64], Int64?)? in
                if let write {
                    guard ome_write_global_int(address, write) == 0 else { return nil }
                    var refreshed: [Int32: Int64] = [:]
                    for presetAddress in refreshAddresses {
                        var current: Int64 = 0
                        if ome_read_global_int(presetAddress, &current) == 0 {
                            refreshed[presetAddress] = current
                        }
                    }
                    var readBack: Int64 = write
                    if let cached = refreshed[address] {
                        readBack = cached
                    } else if ome_read_global_int(address, &readBack) != 0 {
                        readBack = write
                    }
                    var updatedLv: Int64? = nil
                    if lvAddr != 0 {
                        if let cachedLv = refreshed[lvAddr], cachedLv > 0 {
                            updatedLv = cachedLv
                        } else {
                            var lvVal: Int64 = 0
                            if ome_read_global_int(lvAddr, &lvVal) == 0, lvVal > 0 {
                                updatedLv = lvVal
                            }
                        }
                    }
                    return (readBack, refreshed, updatedLv)
                }
                var value: Int64 = 0
                return ome_read_global_int(address, &value) == 0 ? (value, [:], nil) : nil
            }.value
            busy = false
            if let (value, refreshed, updatedLv) = outcome {
                for (presetAddress, current) in refreshed {
                    values[presetAddress] = current
                }
                if let updatedLv {
                    charLevels[cid] = updatedLv
                }
                result(value)
            } else {
                failed = true
            }
        }
    }
}

private enum ItemFilterTab: String, CaseIterable, Identifiable {
    case material
    case consumable
    case equipment
    case all

    var id: String { rawValue }

    var title: LocalizedStringKey {
        switch self {
        case .material: return "Materials"
        case .consumable: return "Consumables"
        case .equipment: return "Equipment"
        case .all: return "All"
        }
    }
}

struct ItemModifierView: View {
    @Environment(\.locale) private var locale
    let spec: GameItemModifierSpec

    @State private var selectedBankIndex = 0
    @State private var selectedFilter: ItemFilterTab = .material
    @State private var searchText = ""
    @State private var items: [LiveItemRow] = []
    @State private var faction: Int32 = 1
    @State private var usedSlots = 0
    @State private var loading = false
    @State private var loadGeneration = 0
    @State private var busy = false
    @State private var statusMessage: String?
    @State private var failed = false
    @State private var editingItem: LiveItemRow?
    @State private var editCountText = ""

    private var currentBank: ItemBankSpec {
        spec.banks[min(max(0, selectedBankIndex), spec.banks.count - 1)]
    }

    private var materialCount: Int {
        items.filter { $0.bucket == .material }.count
    }

    private var consumableCount: Int {
        items.filter { $0.bucket == .consumable }.count
    }

    private var filteredItems: [LiveItemRow] {
        let query = searchText.trimmingCharacters(in: .whitespacesAndNewlines)
        return items.filter { item in
            let bucketMatch: Bool
            switch selectedFilter {
            case .material: bucketMatch = item.bucket == .material
            case .consumable: bucketMatch = item.bucket == .consumable
            case .equipment: bucketMatch = item.bucket == .equipment
            case .all: bucketMatch = item.bucket != .exclude
            }
            guard bucketMatch else { return false }
            if query.isEmpty { return true }
            if item.name.localizedCaseInsensitiveContains(query) { return true }
            return String(item.id).contains(query)
        }
    }

    private func bucketBadge(_ bucket: ItemBucket) -> LocalizedStringKey? {
        switch bucket {
        case .material: return "Materials"
        case .consumable: return "Consumables"
        case .equipment: return "Equipment"
        case .key: return "Key Item"
        case .other, .exclude: return nil
        }
    }

    var body: some View {
        Form {
            if spec.banks.count > 1 {
                Section("Item Bank") {
                    Picker("Item Bank", selection: $selectedBankIndex) {
                        ForEach(Array(spec.banks.enumerated()), id: \.offset) { idx, bank in
                            Text(bank.label(locale)).tag(idx)
                        }
                    }
                    .pickerStyle(.segmented)
                }
            }

            Section {
                Picker("Category", selection: $selectedFilter) {
                    ForEach(ItemFilterTab.allCases) { tab in
                        Text(tab.title).tag(tab)
                    }
                }
                .pickerStyle(.segmented)

                HStack {
                    Button("All Materials Max") {
                        runBulkMax(.material)
                    }
                    .buttonStyle(.borderedProminent)
                    .disabled(busy || loading || materialCount == 0)

                    if consumableCount > 0 {
                        Button("All Consumables Max") {
                            runBulkMax(.consumable)
                        }
                        .buttonStyle(.bordered)
                        .disabled(busy || loading)
                    }
                }

                if currentBank.storageMode == .slotWarehouse {
                    Text("\(HubLanguage.text("Warehouse slots")): \(usedSlots) / \(currentBank.slotCount)")
                        .font(.caption)
                        .foregroundColor(.secondary)
                } else if currentBank.factionAddr >= 0 {
                    Text("\(HubLanguage.text("Active faction")): #\(faction)")
                        .font(.caption)
                        .foregroundColor(.secondary)
                }

                if let statusMessage {
                    Text(statusMessage)
                        .font(.caption)
                        .foregroundColor(.secondary)
                }
            } header: {
                Text(currentBank.label(locale))
            }

            Section {
                HStack {
                    Image(systemName: "magnifyingglass")
                        .foregroundColor(.secondary)
                    TextField("Search items", text: $searchText)
                        .autocapitalization(.none)
                        .disableAutocorrection(true)
                    if !searchText.isEmpty {
                        Button {
                            searchText = ""
                        } label: {
                            Image(systemName: "xmark.circle.fill")
                                .foregroundColor(.secondary)
                        }
                        .buttonStyle(.plain)
                    }
                }
            }

            Section {
                if loading && items.isEmpty {
                    HStack {
                        ProgressView()
                        Text("Loading items…")
                            .foregroundColor(.secondary)
                    }
                } else if filteredItems.isEmpty {
                    Text("No items found")
                        .foregroundColor(.secondary)
                } else {
                    ForEach(filteredItems) { item in
                        itemRow(item)
                    }
                }
            } header: {
                Text("\(HubLanguage.text("Items")) (\(filteredItems.count))")
            }
        }
        .disabled(busy)
        .navigationTitle("Materials & Items")
        .toolbar {
            ToolbarItem(placement: .navigationBarTrailing) {
                Button {
                    reloadItems(autoPickFilter: false)
                } label: {
                    Image(systemName: "arrow.clockwise")
                }
                .disabled(busy || loading)
            }
        }
        .onAppear {
            reloadItems(autoPickFilter: true)
        }
        .onChange(of: selectedBankIndex) { _ in
            items = []
            usedSlots = 0
            editingItem = nil
            searchText = ""
            statusMessage = nil
            reloadItems(autoPickFilter: true)
        }
        .sheet(item: $editingItem) { item in
            NavigationView {
                Form {
                    Section {
                        Text("#\(item.id) · \(HubLanguage.text("Max")): \(item.cap)")
                            .font(.caption.monospaced())
                            .foregroundColor(.secondary)
                        TextField("Count", text: $editCountText)
                            .keyboardType(.numberPad)
                        HStack {
                            Button("0") { editCountText = "0" }
                            Button("\(HubLanguage.text("Max")) (\(item.cap))") { editCountText = String(item.cap) }
                        }
                        .buttonStyle(.bordered)
                    } header: {
                        Text(verbatim: item.name)
                    }
                }
                .navigationTitle("Edit Count")
                .toolbar {
                    ToolbarItem(placement: .cancellationAction) {
                        Button("Cancel") { editingItem = nil }
                    }
                    ToolbarItem(placement: .confirmationAction) {
                        Button("Apply") {
                            let clean = editCountText.trimmingCharacters(in: .whitespacesAndNewlines)
                            editingItem = nil
                            if let parsed = Int64(clean) {
                                applySingleCount(item, count: parsed)
                            } else {
                                failed = true
                            }
                        }
                        .disabled(busy || loading || Int64(editCountText.trimmingCharacters(in: .whitespacesAndNewlines)) == nil)
                    }
                }
            }
            .navigationViewStyle(.stack)
            .modifier(HubAppearanceModifier())
        }
        .alert("Operation failed", isPresented: $failed) { Button("OK", role: .cancel) {} }
    }

    @ViewBuilder
    private func itemRow(_ item: LiveItemRow) -> some View {
        let isCardUnlock = currentBank.storageMode == .cardDeckUnlock
        let step: Int64 = item.cap <= 10 ? 1 : 10
        VStack(alignment: .leading, spacing: 6) {
            HStack(alignment: .firstTextBaseline) {
                Text(item.name)
                    .font(.body)
                Spacer()
                if isCardUnlock {
                    Text(item.stock > 0 ? LocalizedStringKey("Unlocked") : LocalizedStringKey("Locked"))
                        .font(.subheadline.monospaced())
                        .foregroundColor(item.stock > 0 ? .accentColor : .secondary)
                } else {
                    Text("×\(item.stock)")
                        .font(.subheadline.monospaced())
                        .foregroundColor(item.stock > 0 ? .accentColor : .secondary)
                }
            }
            HStack(spacing: 6) {
                Text("#\(item.id)")
                    .font(.caption.monospaced())
                    .foregroundColor(.secondary)
                if selectedFilter == .all, let badge = bucketBadge(item.bucket) {
                    Text(badge)
                        .font(.caption2)
                        .foregroundColor(.secondary)
                }
                Spacer()
                if isCardUnlock {
                    Button(item.stock > 0 ? LocalizedStringKey("Lock") : LocalizedStringKey("Unlock")) {
                        applySingleCount(item, count: item.stock > 0 ? 0 : 1)
                    }
                    .buttonStyle(.bordered)
                    .disabled(busy || loading)
                } else {
                    HStack(spacing: 6) {
                        Button("+\(step)") {
                            applySingleCount(item, count: min(Int64(item.cap), item.stock + step))
                        }
                        .buttonStyle(.bordered)
                        Button("Max") {
                            applySingleCount(item, count: Int64(item.cap))
                        }
                        .buttonStyle(.bordered)
                        Button("Edit") {
                            editCountText = String(item.stock)
                            editingItem = item
                        }
                        .buttonStyle(.bordered)
                    }
                    .disabled(busy || loading)
                }
            }
        }
        .padding(.vertical, 2)
    }

    private func reloadItems(autoPickFilter: Bool) {
        loadGeneration += 1
        let generation = loadGeneration
        let bank = currentBank
        let currentLocale = locale
        loading = true
        Task { @MainActor in
            let loaded = await Task.detached(priority: .userInitiated) {
                ItemModifierEngine.loadItems(bank: bank, locale: currentLocale)
            }.value
            guard generation == loadGeneration else { return }
            loading = false
            if let loaded {
                items = loaded.items
                faction = loaded.faction
                usedSlots = loaded.usedSlots
                if autoPickFilter {
                    if loaded.items.contains(where: { $0.bucket == .material }) {
                        selectedFilter = .material
                    } else if loaded.items.contains(where: { $0.bucket == .consumable }) {
                        selectedFilter = .consumable
                    } else {
                        selectedFilter = .all
                    }
                }
            } else {
                failed = true
            }
        }
    }

    private func applySingleCount(_ item: LiveItemRow, count: Int64) {
        guard !busy, !loading else { return }
        let generation = loadGeneration
        let bank = currentBank
        let activeFaction = faction
        let currentLocale = locale
        busy = true
        Task { @MainActor in
            let outcome = await Task.detached(priority: .userInitiated) { () -> (Bool, (items: [LiveItemRow], faction: Int32, usedSlots: Int)?) in
                let ok = ItemModifierEngine.setItemCount(bank: bank, faction: activeFaction, item: item, targetCount: count)
                let refreshed = ok ? ItemModifierEngine.loadItems(bank: bank, locale: currentLocale) : nil
                return (ok, refreshed)
            }.value
            busy = false
            guard generation == loadGeneration else { return }
            if outcome.0 {
                if let refreshed = outcome.1 {
                    items = refreshed.items
                    faction = refreshed.faction
                    usedSlots = refreshed.usedSlots
                }
                statusMessage = "\(item.name): \(max(0, min(Int64(item.cap), count)))"
            } else {
                failed = true
            }
        }
    }

    private func runBulkMax(_ bucket: ItemBucket) {
        guard !busy, !loading else { return }
        let generation = loadGeneration
        let bank = currentBank
        let activeFaction = faction
        let snapshot = items
        let currentLocale = locale
        busy = true
        Task { @MainActor in
            let outcome = await Task.detached(priority: .userInitiated) { () -> (Bool, Int, (items: [LiveItemRow], faction: Int32, usedSlots: Int)?) in
                let res = ItemModifierEngine.bulkMax(bank: bank, faction: activeFaction, items: snapshot, bucket: bucket)
                let refreshed = res.ok ? ItemModifierEngine.loadItems(bank: bank, locale: currentLocale) : nil
                return (res.ok, res.count, refreshed)
            }.value
            busy = false
            guard generation == loadGeneration else { return }
            if outcome.0 {
                if let refreshed = outcome.2 {
                    items = refreshed.items
                    faction = refreshed.faction
                    usedSlots = refreshed.usedSlots
                }
                statusMessage = "\(HubLanguage.text("Updated items")): \(outcome.1)"
            } else {
                failed = true
            }
        }
    }
}

private struct ScanMatchRow: Identifiable, Hashable {
    let id: Int32
    let value: Int64

    var displayAddress: String {
        "0x" + String(id, radix: 16, uppercase: true)
    }
}

struct ValueScannerView: View {
    private static let maxDisplayedResults: Int32 = 200

    @State private var targetInput = ""
    @State private var savedLimit: Int32 = 0
    @State private var hasScanned = false
    @State private var totalMatches = 0
    @State private var results: [ScanMatchRow] = []
    @State private var busy = false
    @State private var statusMessage: String?
    @State private var failed = false
    @State private var editingMatch: ScanMatchRow?
    @State private var editValueText = ""

    private var parsedTarget: Int64? {
        Int64(targetInput.trimmingCharacters(in: .whitespacesAndNewlines))
    }

    var body: some View {
        Form {
            Section("Scan target") {
                TextField("Target value (integer)", text: $targetInput)
                    .keyboardType(.numbersAndPunctuation)
                if savedLimit > 0 {
                    Text("\(HubLanguage.text("Scan limit")): 0x\(String(savedLimit, radix: 16, uppercase: true))")
                        .font(.caption.monospaced())
                        .foregroundColor(.secondary)
                }
                HStack {
                    Button("First Exact") {
                        guard let target = parsedTarget else { failed = true; return }
                        runScan(mode: Int32(OME_SCAN_FIRST_EXACT), target: target)
                    }
                    .buttonStyle(.borderedProminent)
                    .disabled(busy || parsedTarget == nil)

                    Button("Next Exact") {
                        guard let target = parsedTarget else { failed = true; return }
                        runScan(mode: Int32(OME_SCAN_NEXT_EXACT), target: target)
                    }
                    .buttonStyle(.bordered)
                    .disabled(busy || !hasScanned || parsedTarget == nil)
                }
                if hasScanned {
                    ScrollView(.horizontal, showsIndicators: false) {
                        HStack {
                            Button("Increased") { runScan(mode: Int32(OME_SCAN_NEXT_INCREASED), target: 0) }
                            Button("Decreased") { runScan(mode: Int32(OME_SCAN_NEXT_DECREASED), target: 0) }
                            Button("Changed") { runScan(mode: Int32(OME_SCAN_NEXT_CHANGED), target: 0) }
                            Button("Unchanged") { runScan(mode: Int32(OME_SCAN_NEXT_UNCHANGED), target: 0) }
                        }
                        .buttonStyle(.bordered)
                    }
                    HStack {
                        Button("Refresh") {
                            runScan(mode: Int32(OME_SCAN_REFRESH), target: 0)
                        }
                        .buttonStyle(.bordered)
                        Button("Reset", role: .destructive) {
                            runScan(mode: Int32(OME_SCAN_RESET), target: 0)
                        }
                        .buttonStyle(.bordered)
                    }
                }
                if let statusMessage {
                    Text(statusMessage)
                        .font(.caption)
                        .foregroundColor(.secondary)
                }
            }

            Section {
                if !hasScanned {
                    Text("Enter a value and tap First Exact to start scanning.")
                        .foregroundColor(.secondary)
                } else if results.isEmpty {
                    Text("No matching variables")
                        .foregroundColor(.secondary)
                } else {
                    if totalMatches > results.count {
                        Text("\(HubLanguage.text("Showing first")) \(results.count) / \(totalMatches)")
                            .font(.caption)
                            .foregroundColor(.secondary)
                    }
                    ForEach(results) { match in
                        Button {
                            editValueText = String(match.value)
                            editingMatch = match
                        } label: {
                            HStack {
                                Text(match.displayAddress)
                                    .font(.body.monospaced())
                                    .foregroundColor(.primary)
                                Spacer()
                                Text("= \(match.value)")
                                    .font(.body.monospaced())
                                    .foregroundColor(.accentColor)
                            }
                        }
                    }
                }
            } header: {
                Text("\(HubLanguage.text("Matches")) (\(totalMatches))")
            }
        }
        .disabled(busy)
        .navigationTitle("Value Scanner")
        .onAppear {
            loadInitialState()
        }
        .sheet(item: $editingMatch) { match in
            NavigationView {
                Form {
                    Section {
                        TextField("Value (integer)", text: $editValueText)
                            .keyboardType(.numbersAndPunctuation)
                    } header: {
                        Text(verbatim: match.displayAddress)
                    }
                }
                .navigationTitle("Write")
                .toolbar {
                    ToolbarItem(placement: .cancellationAction) {
                        Button("Cancel") { editingMatch = nil }
                    }
                    ToolbarItem(placement: .confirmationAction) {
                        Button("Write") {
                            let clean = editValueText.trimmingCharacters(in: .whitespacesAndNewlines)
                            let addr = match.id
                            editingMatch = nil
                            if let parsed = Int64(clean) {
                                writeMatch(addr: addr, value: parsed)
                            } else {
                                failed = true
                            }
                        }
                        .disabled(Int64(editValueText.trimmingCharacters(in: .whitespacesAndNewlines)) == nil)
                    }
                }
            }
            .navigationViewStyle(.stack)
            .modifier(HubAppearanceModifier())
        }
        .alert("Operation failed", isPresented: $failed) { Button("OK", role: .cancel) {} }
    }

    private func loadInitialState() {
        Task { @MainActor in
            let state = await Task.detached(priority: .userInitiated) { () -> (Int32, Int32, [ScanMatchRow]) in
                let limit = ome_get_saved_int_limit()
                let cap = ValueScannerView.maxDisplayedResults
                var addrs = [Int32](repeating: 0, count: Int(cap))
                var vals = [Int64](repeating: 0, count: Int(cap))
                let total = addrs.withUnsafeMutableBufferPointer { aPtr in
                    vals.withUnsafeMutableBufferPointer { vPtr in
                        ome_scan_global_ints(Int32(OME_SCAN_REFRESH), 0, limit, aPtr.baseAddress, vPtr.baseAddress, cap)
                    }
                }
                if total > 0 {
                    let count = min(Int(total), Int(cap))
                    let rows = (0..<count).map { ScanMatchRow(id: addrs[$0], value: vals[$0]) }
                    return (limit, total, rows)
                }
                return (limit, 0, [])
            }.value
            savedLimit = state.0
            if state.1 > 0 {
                hasScanned = true
                totalMatches = Int(state.1)
                results = state.2
            }
        }
    }

    private func runScan(mode: Int32, target: Int64) {
        guard !busy else { return }
        busy = true
        let limit = savedLimit
        Task { @MainActor in
            let outcome = await Task.detached(priority: .userInitiated) { () -> (Int32, [ScanMatchRow]) in
                let cap = ValueScannerView.maxDisplayedResults
                var addrs = [Int32](repeating: 0, count: Int(cap))
                var vals = [Int64](repeating: 0, count: Int(cap))
                let total = addrs.withUnsafeMutableBufferPointer { aPtr in
                    vals.withUnsafeMutableBufferPointer { vPtr in
                        ome_scan_global_ints(mode, target, limit, aPtr.baseAddress, vPtr.baseAddress, cap)
                    }
                }
                guard total >= 0 else { return (-1, []) }
                let count = min(Int(total), Int(cap))
                let rows = (0..<count).map { ScanMatchRow(id: addrs[$0], value: vals[$0]) }
                return (total, rows)
            }.value
            busy = false
            if outcome.0 < 0 {
                failed = true
                return
            }
            if mode == Int32(OME_SCAN_RESET) {
                hasScanned = false
                totalMatches = 0
                results = []
                statusMessage = HubLanguage.text("Scan reset")
            } else {
                hasScanned = true
                totalMatches = Int(outcome.0)
                results = outcome.1
                statusMessage = "\(HubLanguage.text("Matches")): \(outcome.0)"
            }
        }
    }

    private func writeMatch(addr: Int32, value: Int64) {
        guard !busy else { return }
        busy = true
        let limit = savedLimit
        Task { @MainActor in
            let outcome = await Task.detached(priority: .userInitiated) { () -> (Bool, Int32, [ScanMatchRow]) in
                guard ome_write_global_int(addr, value) == 0 else { return (false, -1, []) }
                let cap = ValueScannerView.maxDisplayedResults
                var addrs = [Int32](repeating: 0, count: Int(cap))
                var vals = [Int64](repeating: 0, count: Int(cap))
                let total = addrs.withUnsafeMutableBufferPointer { aPtr in
                    vals.withUnsafeMutableBufferPointer { vPtr in
                        ome_scan_global_ints(Int32(OME_SCAN_REFRESH), 0, limit, aPtr.baseAddress, vPtr.baseAddress, cap)
                    }
                }
                let count = total > 0 ? min(Int(total), Int(cap)) : 0
                let rows = (0..<count).map { ScanMatchRow(id: addrs[$0], value: vals[$0]) }
                return (true, total, rows)
            }.value
            busy = false
            if outcome.0 {
                if outcome.1 >= 0 {
                    totalMatches = Int(outcome.1)
                    results = outcome.2
                }
                statusMessage = "0x\(String(addr, radix: 16, uppercase: true)) = \(value)"
            } else {
                failed = true
            }
        }
    }
}

struct RuntimeGameMenu: View {
    let game: InstalledGame
    let runtime: RuntimeGamepad
    let skipEnabled: Bool
    let touchEnabled: Bool
    @State private var keepScreenOn = HubScreenAwake.isEnabled

    var body: some View {
        NavigationView {
            Form {
                Section {
                    NavigationLink {
                        GameModifierView(game: game, live: true)
                    } label: { Label("Modifier", systemImage: "slider.horizontal.3") }
                    NavigationLink {
                        GamepadSettingsView(gameID: game.id) { runtime.editedProfile() }
                    } label: { Label("Gamepad and touch controls", systemImage: "gamecontroller") }
                    Toggle("Keep screen awake", isOn: $keepScreenOn)
                        .onChange(of: keepScreenOn) { enabled in
                            HubScreenAwake.apply(enabled)
                        }
                }
                RuntimeAudioMixerSection()
                Section {
                    Button {
                        runtime.dismissMenu { runtime.toggleSkip() }
                    } label: {
                        Label("Ctrl skip", systemImage: skipEnabled ? "checkmark.circle.fill" : "circle")
                    }
                    Button(touchEnabled ? LocalizedStringKey("Hide touch controls") : "Show touch controls") {
                        runtime.dismissMenu { runtime.toggleTouchControls() }
                    }
                    Button("Right click") { runtime.dismissMenu { runtime.rightClick() } }
                    Button("Screenshot") { runtime.dismissMenu { runtime.screenshot() } }
                    Button("Return to title") { runtime.dismissMenu { ome_request_return_to_title() } }
                    Button("Exit game", role: .destructive) { runtime.dismissMenu { eushully_ios_exit_game() } }
                }
            }
            .navigationTitle("Game menu")
            .toolbar { ToolbarItem(placement: .confirmationAction) { Button("Done") { runtime.dismissMenu() } } }
        }
        .navigationViewStyle(.stack)
        .modifier(HubAppearanceModifier())
    }
}
