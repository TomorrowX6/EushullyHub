package io.github.eushullyhub

import android.content.Context

enum class ItemStorageMode {
    /** Direct 1D array: G[stockBase + id] */
    DIRECT_1D,
    /** Faction-indexed 2D array: G[stockBase + faction * factionStride + id] */
    FACTION_2D,
    /** Fixed 7-resource faction table (Sankai): G[stockBase + faction * 7 + k] */
    RESOURCES_7,
    /** Slot-based warehouse (Tayuuta): 500 slots storing (itemId, rank=5, flags=0, durability) */
    SLOT_WAREHOUSE,
    /** Card unlock + deck slots (Kuutei): G[unlockBase + faction * 1000 + id] + deck slots */
    CARD_DECK_UNLOCK
}

enum class ItemBucket {
    MATERIAL,
    CONSUMABLE,
    EQUIPMENT,
    KEY,
    OTHER,
    EXCLUDE
}

data class FixedResourceEntry(
    val id: Int,
    val nameZh: String,
    val nameJa: String,
    val nameEn: String
) {
    fun name(context: Context): String = when (AppSettings.resolveLocale(context).language) {
        "zh" -> nameZh
        "ja" -> nameJa
        else -> nameEn
    }
}

data class ItemBankSpec(
    val id: String,
    val labelZh: String,
    val labelJa: String,
    val labelEn: String,
    val storageMode: ItemStorageMode,
    val stockBase: Int,
    val stockCap: Int,
    val minId: Int,
    val maxId: Int,
    val nameBase: Int = -1,
    val nameStride: Int = 1,
    val nameOffset: Int = 0,
    val catBase: Int = -1,
    val auxBase: Int = -1,
    val aux2Base: Int = -1,
    val obtainedBase: Int = -1,
    val bookBase: Int = -1,
    val factionAddr: Int = -1,
    val factionStride: Int = 0,
    val defaultFaction: Int = 1,
    // Slot-warehouse extra addresses (Tayuuta)
    val slotCount: Int = 0,
    val slotRankBase: Int = -1,
    val slotFlagBase: Int = -1,
    val slotDurBase: Int = -1,
    val defaultDurBase: Int = -1,
    // Card-deck extra addresses (Kuutei)
    val weaponDeckBase: Int = -1,
    val actionDeckBase: Int = -1,
    val deckSlotCount: Int = 0,
    // Fixed resource names (Sankai)
    val fixedEntries: List<FixedResourceEntry> = emptyList(),
    // Classifier & per-item cap override
    val classify: (id: Int, cat: Int, aux: Int, aux2: Int) -> ItemBucket,
    val capForItem: (id: Int, cat: Int, aux: Int, aux2: Int) -> Int = { _, _, _, _ -> stockCap }
) {
    fun label(context: Context): String = when (AppSettings.resolveLocale(context).language) {
        "zh" -> labelZh
        "ja" -> labelJa
        else -> labelEn
    }
}

data class GameItemModifierSpec(
    val gameId: String,
    val banks: List<ItemBankSpec>
)

/**
 * Bytecode-verified item / material / inventory modifier catalog covering all 19 inventory-bearing
 * Eushully games (the remaining 4 pure VN titles are served by the built-in Global Variable Scanner).
 *
 * Live item names and categories are read directly from the running VM's ScriptMemory string/int
 * banks (populated by ITINIT.BIN / SKINIT.BIN / CDINIT.BIN + Append DLCs), so both Japanese and
 * Chinese patch names appear automatically without shipping hardcoded name tables.
 */
object ItemModifierCatalog {
    val SPECS: List<GameItemModifierSpec> = listOf(
        // 1. 战女神ZERO (bg0)
        GameItemModifierSpec(
            gameId = "bg0",
            banks = listOf(
                ItemBankSpec(
                    id = "items",
                    labelZh = "道具与材料",
                    labelJa = "アイテム・素材",
                    labelEn = "Items & Materials",
                    storageMode = ItemStorageMode.DIRECT_1D,
                    stockBase = 0x8632A,
                    stockCap = 999,
                    minId = 1,
                    maxId = 9998,
                    nameBase = 0x2E70,
                    catBase = 0x12CABD,
                    auxBase = 0x12F1CD, // item_classes
                    obtainedBase = 0x88A3A,
                    classify = { id, _, cls, _ ->
                        when {
                            id == 9999 || cls <= 0 || cls > 20 -> ItemBucket.EXCLUDE
                            cls == 1 -> ItemBucket.KEY
                            cls == 3 -> ItemBucket.MATERIAL
                            cls == 2 -> ItemBucket.CONSUMABLE
                            cls in 4..10 -> ItemBucket.EQUIPMENT
                            else -> ItemBucket.OTHER
                        }
                    },
                    capForItem = { _, _, cls, _ -> if (cls == 1) 1 else 999 }
                )
            )
        ),

        // 2. 战女神VERITA (verita)
        GameItemModifierSpec(
            gameId = "verita",
            banks = listOf(
                ItemBankSpec(
                    id = "items",
                    labelZh = "材料与道具",
                    labelJa = "素材・アイテム",
                    labelEn = "Materials & Items",
                    storageMode = ItemStorageMode.DIRECT_1D,
                    stockBase = 0x10CB17,
                    stockCap = 999,
                    minId = 1,
                    maxId = 9998,
                    nameBase = 0x2F78,
                    catBase = 0x642D59,
                    auxBase = 0x645469, // item_classes
                    obtainedBase = 0x10F227,
                    classify = { _, cat, cls, _ ->
                        when {
                            cls <= 0 || cls > 20 -> ItemBucket.EXCLUDE
                            cls == 1 -> ItemBucket.KEY
                            cls == 3 && cat in setOf(30, 34, 35) -> ItemBucket.MATERIAL
                            cls == 2 || (cls == 3 && cat in setOf(29, 31, 33)) -> ItemBucket.CONSUMABLE
                            cls in 4..13 -> ItemBucket.EQUIPMENT
                            else -> ItemBucket.OTHER
                        }
                    },
                    capForItem = { _, _, cls, _ -> if (cls == 1) 1 else 999 }
                )
            )
        ),

        // 3. 姬狩 Dungeon Meister (himegari)
        GameItemModifierSpec(
            gameId = "himegari",
            banks = listOf(
                ItemBankSpec(
                    id = "items",
                    labelZh = "材料与道具",
                    labelJa = "素材・アイテム",
                    labelEn = "Materials & Items",
                    storageMode = ItemStorageMode.DIRECT_1D,
                    stockBase = 0x3306,
                    stockCap = 99,
                    minId = 1,
                    maxId = 999,
                    nameBase = 0x1BD2,
                    catBase = 0x8D049,
                    obtainedBase = 0x36EE,
                    classify = { _, cat, _, _ ->
                        when (cat) {
                            0 -> ItemBucket.EXCLUDE
                            1 -> ItemBucket.KEY
                            4, 8, 9 -> ItemBucket.MATERIAL
                            2, 23 -> ItemBucket.CONSUMABLE
                            in 10..22 -> ItemBucket.EQUIPMENT
                            else -> ItemBucket.OTHER
                        }
                    },
                    capForItem = { _, cat, _, _ -> if (cat == 1) 1 else 99 }
                )
            )
        ),

        // 4. 神采炼金名匠 (kamidori)
        GameItemModifierSpec(
            gameId = "kamidori",
            banks = listOf(
                ItemBankSpec(
                    id = "items",
                    labelZh = "素材与道具",
                    labelJa = "素材・アイテム",
                    labelEn = "Materials & Items",
                    storageMode = ItemStorageMode.DIRECT_1D,
                    stockBase = 0x7EA4F,
                    stockCap = 999,
                    minId = 1,
                    maxId = 1999,
                    nameBase = 0x4228,
                    catBase = 0x2DD428,
                    obtainedBase = 0x7F9EF,
                    classify = { _, cat, _, _ ->
                        when (cat) {
                            0 -> ItemBucket.EXCLUDE
                            1 -> ItemBucket.KEY
                            6, 8, 9 -> ItemBucket.MATERIAL
                            4, 5 -> ItemBucket.CONSUMABLE
                            2, 3, 7, in 10..25 -> ItemBucket.EQUIPMENT
                            else -> ItemBucket.OTHER
                        }
                    },
                    capForItem = { _, cat, _, _ -> if (cat == 1) 1 else 999 }
                )
            )
        ),

        // 5. 创刻的动脉 (arterial)
        GameItemModifierSpec(
            gameId = "arterial",
            banks = listOf(
                ItemBankSpec(
                    id = "items",
                    labelZh = "素材与道具",
                    labelJa = "素材・アイテム",
                    labelEn = "Materials & Items",
                    storageMode = ItemStorageMode.DIRECT_1D,
                    stockBase = 0x3F90,
                    stockCap = 99,
                    minId = 1,
                    maxId = 1999,
                    nameBase = 0xFEC8,
                    catBase = 0x32073A,
                    obtainedBase = 0x4760,
                    classify = { _, cat, _, _ ->
                        when (cat) {
                            0 -> ItemBucket.EXCLUDE
                            1 -> ItemBucket.KEY
                            3, 4 -> ItemBucket.MATERIAL
                            2 -> ItemBucket.CONSUMABLE
                            5 -> ItemBucket.EQUIPMENT
                            else -> ItemBucket.OTHER
                        }
                    },
                    capForItem = { _, cat, _, _ -> if (cat == 1) 1 else 99 }
                ),
                ItemBankSpec(
                    id = "cards",
                    labelZh = "卡牌",
                    labelJa = "カード",
                    labelEn = "Cards",
                    storageMode = ItemStorageMode.DIRECT_1D,
                    stockBase = 0x4F30,
                    stockCap = 99,
                    minId = 1,
                    maxId = 5999,
                    nameBase = 0x7D7C,
                    catBase = 0x2B79DF, // rarity 1..5
                    obtainedBase = 0x66A0,
                    classify = { _, rarity, _, _ ->
                        if (rarity in 1..5) ItemBucket.MATERIAL else ItemBucket.EXCLUDE
                    }
                )
            )
        ),

        // 6. 魔导巧壳 (koukaku)
        GameItemModifierSpec(
            gameId = "koukaku",
            banks = listOf(
                ItemBankSpec(
                    id = "items",
                    labelZh = "势力素材与装备",
                    labelJa = "勢力素材・装備",
                    labelEn = "Nation Materials & Gear",
                    storageMode = ItemStorageMode.FACTION_2D,
                    stockBase = 0x17DAA,
                    stockCap = 999,
                    minId = 1,
                    maxId = 1999,
                    nameBase = 0x5D76,
                    catBase = 0x25A77D,
                    obtainedBase = 0x1A0FEA,
                    factionAddr = 0x639F,
                    factionStride = 2000,
                    defaultFaction = 1,
                    classify = { _, cat, _, _ ->
                        when (cat) {
                            0, in 36..999 -> ItemBucket.EXCLUDE
                            1 -> ItemBucket.KEY
                            in 4..9 -> ItemBucket.MATERIAL
                            in 11..35 -> ItemBucket.EQUIPMENT
                            else -> ItemBucket.OTHER
                        }
                    },
                    capForItem = { _, cat, _, _ -> if (cat == 1) 1 else 999 }
                ),
                ItemBankSpec(
                    id = "parts",
                    labelZh = "魔导部件与宝石",
                    labelJa = "魔導パーツ・宝石",
                    labelEn = "Parts & Gems",
                    storageMode = ItemStorageMode.DIRECT_1D,
                    stockBase = 0x16CBB,
                    stockCap = 999,
                    minId = 1,
                    maxId = 999,
                    nameBase = 0x74E6,
                    catBase = 0x26A054,
                    obtainedBase = 0x1A17BA,
                    classify = { _, cat, _, _ ->
                        when (cat) {
                            0 -> ItemBucket.EXCLUDE
                            51 -> ItemBucket.KEY // Costumes (cap 1)
                            57 -> ItemBucket.MATERIAL
                            in 52..56 -> ItemBucket.EQUIPMENT
                            else -> ItemBucket.OTHER
                        }
                    },
                    capForItem = { _, cat, _, _ -> if (cat == 51) 1 else 999 }
                )
            )
        ),

        // 7. 天秤的 La DEA (ladea)
        GameItemModifierSpec(
            gameId = "ladea",
            banks = listOf(
                ItemBankSpec(
                    id = "items",
                    labelZh = "素材与道具",
                    labelJa = "素材・アイテム",
                    labelEn = "Materials & Items",
                    storageMode = ItemStorageMode.DIRECT_1D,
                    stockBase = 0x770A,
                    stockCap = 999,
                    minId = 1,
                    maxId = 19999,
                    nameBase = 0x111FC,
                    catBase = 0x34AA77,
                    obtainedBase = 0x1134A,
                    classify = { _, cat, _, _ ->
                        when (cat) {
                            0, in 19..999 -> ItemBucket.EXCLUDE
                            1 -> ItemBucket.KEY
                            4, 10 -> ItemBucket.MATERIAL
                            2, 3, 5 -> ItemBucket.CONSUMABLE
                            in 6..9 -> ItemBucket.EQUIPMENT
                            else -> ItemBucket.OTHER
                        }
                    },
                    capForItem = { _, cat, _, _ -> if (cat == 1) 1 else 999 }
                )
            )
        ),

        // 8. 神之狂想曲 (rhapsody)
        GameItemModifierSpec(
            gameId = "rhapsody",
            banks = listOf(
                ItemBankSpec(
                    id = "medals",
                    labelZh = "道具与技能勋章",
                    labelJa = "アイテム・スキルメダル",
                    labelEn = "Items & Skill Medals",
                    storageMode = ItemStorageMode.DIRECT_1D,
                    stockBase = 0xA21E7,
                    stockCap = 99,
                    minId = 1,
                    maxId = 3999,
                    nameBase = 0x18DA9,
                    catBase = 0x1F499C,
                    auxBase = 0x1F39FC,  // enemy_flags
                    aux2Base = 0x1FA75C, // unique_flags
                    obtainedBase = 0xA6F30,
                    bookBase = 0xAB580,
                    classify = { _, cat, enemyFlag, _ ->
                        when {
                            enemyFlag != 0 || cat == 0 || cat == 7 -> ItemBucket.EXCLUDE
                            cat == 2 -> ItemBucket.MATERIAL
                            cat == 1 -> ItemBucket.EQUIPMENT
                            cat in 3..5 -> ItemBucket.CONSUMABLE
                            else -> ItemBucket.OTHER
                        }
                    },
                    capForItem = { _, _, _, uniqueFlag -> if (uniqueFlag == 1) 1 else 99 }
                )
            )
        ),

        // 9. 珊海王的圆环 (sankai)
        GameItemModifierSpec(
            gameId = "sankai",
            banks = listOf(
                ItemBankSpec(
                    id = "resources",
                    labelZh = "势力战略资源 (7种素材)",
                    labelJa = "勢力戦略資源 (7種素材)",
                    labelEn = "Strategic Materials (7 Resources)",
                    storageMode = ItemStorageMode.RESOURCES_7,
                    stockBase = 0x1FF08C,
                    stockCap = 999999,
                    minId = 0,
                    maxId = 6,
                    factionAddr = 0xB19A,
                    factionStride = 7,
                    defaultFaction = 1,
                    fixedEntries = listOf(
                        FixedResourceEntry(0, "矿物", "鉱物", "Minerals"),
                        FixedResourceEntry(1, "植物", "植物", "Plants"),
                        FixedResourceEntry(2, "财宝", "財宝", "Treasure"),
                        FixedResourceEntry(3, "家畜", "家畜", "Livestock"),
                        FixedResourceEntry(4, "魔品", "魔品", "Arcane Goods"),
                        FixedResourceEntry(5, "木材", "木材", "Timber"),
                        FixedResourceEntry(6, "水源", "水", "Water")
                    ),
                    classify = { _, _, _, _ -> ItemBucket.MATERIAL }
                ),
                ItemBankSpec(
                    id = "items",
                    labelZh = "势力装备与计略卡",
                    labelJa = "勢力装備・計略カード",
                    labelEn = "Force Gear & Ruse Cards",
                    storageMode = ItemStorageMode.FACTION_2D,
                    stockBase = 0x2F36B4,
                    stockCap = 999,
                    minId = 1,
                    maxId = 999,
                    nameBase = 0x15AAF,
                    catBase = 0x510973,
                    factionAddr = 0xB19A,
                    factionStride = 1000,
                    defaultFaction = 1,
                    classify = { _, cat, _, _ ->
                        when (cat) {
                            1 -> ItemBucket.KEY
                            2 -> ItemBucket.EQUIPMENT
                            3 -> ItemBucket.CONSUMABLE
                            else -> ItemBucket.EXCLUDE
                        }
                    },
                    capForItem = { _, cat, _, _ -> if (cat == 1) 1 else 999 }
                )
            )
        ),

        // 10. 天结神缘 (amayui)
        GameItemModifierSpec(
            gameId = "amayui",
            banks = listOf(
                ItemBankSpec(
                    id = "items",
                    labelZh = "材料与道具",
                    labelJa = "素材・アイテム",
                    labelEn = "Materials & Items",
                    storageMode = ItemStorageMode.DIRECT_1D,
                    stockBase = 0x8CEBB,
                    stockCap = 99,
                    minId = 1,
                    maxId = 3999,
                    nameBase = 0x18E40,
                    catBase = 0x55A685,
                    obtainedBase = 0x8DE5B,
                    classify = { _, cat, _, _ ->
                        when (cat) {
                            0 -> ItemBucket.EXCLUDE
                            1 -> ItemBucket.KEY
                            4, 5, 6 -> ItemBucket.MATERIAL
                            2, 3, 7 -> ItemBucket.CONSUMABLE
                            in 8..26 -> ItemBucket.EQUIPMENT
                            else -> ItemBucket.OTHER
                        }
                    },
                    capForItem = { _, cat, _, _ -> if (cat == 1) 1 else 99 }
                ),
                ItemBankSpec(
                    id = "facilities",
                    labelZh = "城塞设施",
                    labelJa = "城塞施設",
                    labelEn = "Castle Facilities",
                    storageMode = ItemStorageMode.DIRECT_1D,
                    stockBase = 0xA3140,
                    stockCap = 99,
                    minId = 1,
                    maxId = 299,
                    nameBase = 0x1F5BA,
                    classify = { _, _, _, _ -> ItemBucket.MATERIAL }
                )
            )
        ),

        // 11. 封缄之都古拉塞斯塔 (fukan)
        GameItemModifierSpec(
            gameId = "fukan",
            banks = listOf(
                ItemBankSpec(
                    id = "items",
                    labelZh = "材料、消耗品与绘札",
                    labelJa = "素材・消費・絵札",
                    labelEn = "Materials, Consumables & Cards",
                    storageMode = ItemStorageMode.DIRECT_1D,
                    stockBase = 0x11BF3D,
                    stockCap = 999,
                    minId = 1,
                    maxId = 3999,
                    nameBase = 0x44E4B,
                    catBase = 0x86081D,
                    auxBase = 0x85F87D, // major_type (ONLY major==1 is stored in stockBase!)
                    obtainedBase = 0x11CEDD,
                    bookBase = 0xDD1B3,
                    classify = { _, cat, major, _ ->
                        when {
                            major != 1 || cat == 0 -> ItemBucket.EXCLUDE
                            cat == 1 -> ItemBucket.KEY
                            cat in setOf(2, 3, 4) -> ItemBucket.MATERIAL
                            cat in 6..18 -> ItemBucket.CONSUMABLE
                            else -> ItemBucket.OTHER
                        }
                    },
                    capForItem = { _, cat, _, _ -> if (cat == 1) 1 else 999 }
                )
            )
        ),

        // 12. 天冥的征服者 (tenmei)
        GameItemModifierSpec(
            gameId = "tenmei",
            banks = listOf(
                ItemBankSpec(
                    id = "items",
                    labelZh = "材料与道具",
                    labelJa = "素材・アイテム",
                    labelEn = "Materials & Items",
                    storageMode = ItemStorageMode.DIRECT_1D,
                    stockBase = 0xB2BD6,
                    stockCap = 999,
                    minId = 1,
                    maxId = 3999,
                    nameBase = 0x141D0,
                    catBase = 0x18C534,
                    auxBase = 0x18B594, // major_type
                    obtainedBase = 0xB3B76,
                    bookBase = 0xAD195,
                    classify = { _, cat, major, _ ->
                        when {
                            major <= 0 || cat <= 0 -> ItemBucket.EXCLUDE
                            major == 1 && cat == 1 -> ItemBucket.KEY
                            major == 1 && cat in setOf(4, 5) -> ItemBucket.MATERIAL
                            major == 1 && cat in setOf(2, 3, 6) -> ItemBucket.CONSUMABLE
                            major in 2..4 -> ItemBucket.EQUIPMENT
                            else -> ItemBucket.OTHER
                        }
                    },
                    capForItem = { _, cat, major, _ -> if (major == 1 && cat == 1) 1 else 999 }
                )
            )
        ),

        // 13. 天结迷宫大师 (labyrinth)
        GameItemModifierSpec(
            gameId = "labyrinth",
            banks = listOf(
                ItemBankSpec(
                    id = "items",
                    labelZh = "材料与道具",
                    labelJa = "素材・アイテム",
                    labelEn = "Materials & Items",
                    storageMode = ItemStorageMode.DIRECT_1D,
                    stockBase = 0x9B5A4,
                    stockCap = 99,
                    minId = 1,
                    maxId = 4999,
                    nameBase = 0x18781,
                    catBase = 0x4093EA,
                    obtainedBase = 0x9C92C,
                    bookBase = 0x7EA7A,
                    classify = { _, cat, _, _ ->
                        when (cat) {
                            0 -> ItemBucket.EXCLUDE
                            1 -> ItemBucket.KEY
                            4, 5, 6 -> ItemBucket.MATERIAL
                            2, 3 -> ItemBucket.CONSUMABLE
                            in 7..27 -> ItemBucket.EQUIPMENT
                            else -> ItemBucket.OTHER
                        }
                    },
                    capForItem = { _, cat, _, _ -> if (cat == 1) 1 else 99 }
                )
            )
        ),

        // 13b. 万千定数孤注破晓之刻 (hyakusen)
        GameItemModifierSpec(
            gameId = "hyakusen",
            banks = listOf(
                ItemBankSpec(
                    id = "items",
                    labelZh = "材料、道具与装备",
                    labelJa = "素材・アイテム・装備",
                    labelEn = "Materials, Items & Gear",
                    storageMode = ItemStorageMode.DIRECT_1D,
                    stockBase = 0x163C63,
                    stockCap = 99,
                    minId = 1,
                    maxId = 1998,
                    nameBase = 0x4006B,
                    catBase = 0x6D9E0D,
                    auxBase = 0x6D6375,  // displayable flag (0 = dummy / bare weapon template)
                    aux2Base = 0x6D8A85, // major category (1=Key, 2=Consumable, 3=Material, 4..7=Gear, 8..9=Skills)
                    obtainedBase = 0x164433,
                    bookBase = 0x10E5C5,
                    classify = { _, cat, dispFlag, major ->
                        when {
                            dispFlag == 0 || cat < 1 || cat > 20 || major < 1 || major > 7 -> ItemBucket.EXCLUDE
                            major == 1 -> ItemBucket.KEY
                            major == 3 -> ItemBucket.MATERIAL
                            major == 2 -> ItemBucket.CONSUMABLE
                            major in 4..7 -> ItemBucket.EQUIPMENT
                            else -> ItemBucket.OTHER
                        }
                    },
                    capForItem = { _, cat, _, major -> if (cat == 1 || major == 1) 1 else 99 }
                )
            )
        ),

        // 14. 深山间溪回荡之歌 (tayuuta) — Slot-based 500-slot warehouse
        GameItemModifierSpec(
            gameId = "tayuuta",
            banks = listOf(
                ItemBankSpec(
                    id = "warehouse",
                    labelZh = "仓库材料与道具 (Rank 5)",
                    labelJa = "倉庫素材・アイテム (Rank 5)",
                    labelEn = "Warehouse Items (Rank 5)",
                    storageMode = ItemStorageMode.SLOT_WAREHOUSE,
                    stockBase = 0x5F5F4, // warehouse itemId[0..499]
                    stockCap = 10,       // max copies added per item to avoid filling all 500 slots
                    minId = 1,
                    maxId = 999,
                    nameBase = 0x12DC,
                    nameStride = 6,
                    nameOffset = 1,
                    catBase = 0x8D8AF,
                    obtainedBase = 0x79A7D,
                    slotCount = 500,
                    slotRankBase = 0x5F7E8,
                    slotFlagBase = 0x5F9DC,
                    slotDurBase = 0x77A94,
                    defaultDurBase = 0x125E2F,
                    classify = { _, cat, _, _ ->
                        when (cat) {
                            1 -> ItemBucket.MATERIAL
                            in 3..10 -> ItemBucket.EQUIPMENT
                            else -> ItemBucket.EXCLUDE
                        }
                    }
                )
            )
        ),

        // 15. 魔法会拯救世界！ (mahou)
        GameItemModifierSpec(
            gameId = "mahou",
            banks = listOf(
                ItemBankSpec(
                    id = "items",
                    labelZh = "道具与装备",
                    labelJa = "アイテム・装備",
                    labelEn = "Items & Equipment",
                    storageMode = ItemStorageMode.DIRECT_1D,
                    stockBase = 0xBB9,
                    stockCap = 9,
                    minId = 1,
                    maxId = 24,
                    nameBase = 0x98,
                    catBase = 0x9641,
                    obtainedBase = 0xC1D,
                    classify = { id, cat, _, _ ->
                        when {
                            id == 1 -> ItemBucket.KEY
                            cat == 2 -> ItemBucket.MATERIAL
                            cat == 1 -> ItemBucket.CONSUMABLE
                            cat == 3 -> ItemBucket.EQUIPMENT
                            else -> ItemBucket.OTHER
                        }
                    },
                    capForItem = { id, cat, _, _ -> if (id == 1 || cat == 3) 1 else 9 }
                )
            )
        ),

        // 16. 冥色隶姬 (meishoku)
        GameItemModifierSpec(
            gameId = "meishoku",
            banks = listOf(
                ItemBankSpec(
                    id = "items",
                    labelZh = "宝珠、唤石与纹章",
                    labelJa = "宝珠・喚石・紋章",
                    labelEn = "Orbs, Stones & Emblems",
                    storageMode = ItemStorageMode.FACTION_2D,
                    stockBase = 0xF472,
                    stockCap = 99,
                    minId = 1,
                    maxId = 90,
                    nameBase = 0x177C,
                    catBase = 0x31554,
                    factionAddr = 0x10002,
                    factionStride = 91,
                    defaultFaction = 1,
                    classify = { _, cat, _, _ ->
                        when (cat) {
                            3, 4, 5 -> ItemBucket.MATERIAL
                            1 -> ItemBucket.EQUIPMENT
                            else -> ItemBucket.OTHER
                        }
                    }
                )
            )
        ),

        // 17. 空帝战骑 (kuutei) — Card Unlock + Deck Slots
        GameItemModifierSpec(
            gameId = "kuutei",
            banks = listOf(
                ItemBankSpec(
                    id = "cards",
                    labelZh = "卡牌图鉴与商店解锁",
                    labelJa = "カード解放・デッキ追加",
                    labelEn = "Cards Unlock & Deck",
                    storageMode = ItemStorageMode.CARD_DECK_UNLOCK,
                    stockBase = 0x5470, // G[0x5470 + faction * 1000 + cardId]
                    stockCap = 1,
                    minId = 1,
                    maxId = 952,
                    nameBase = 0x36C,
                    catBase = 0x284CF,
                    factionAddr = 0x4203,
                    factionStride = 1000,
                    defaultFaction = 1,
                    weaponDeckBase = 0x3D53,
                    actionDeckBase = 0x3EE3,
                    deckSlotCount = 100,
                    classify = { _, cat, _, _ ->
                        when (cat) {
                            0, 6, 8 -> ItemBucket.EXCLUDE
                            4 -> ItemBucket.KEY
                            1, 5 -> ItemBucket.MATERIAL
                            3 -> ItemBucket.CONSUMABLE
                            2, 7 -> ItemBucket.EQUIPMENT
                            else -> ItemBucket.OTHER
                        }
                    }
                )
            )
        ),

        // 18. 幻燐的姬将军2 (genrin2)
        GameItemModifierSpec(
            gameId = "genrin2",
            banks = listOf(
                ItemBankSpec(
                    id = "items",
                    labelZh = "合成素材与道具",
                    labelJa = "合成素材・アイテム",
                    labelEn = "Materials & Items",
                    storageMode = ItemStorageMode.DIRECT_1D,
                    stockBase = 0x2009E,
                    stockCap = 99,
                    minId = 100,
                    maxId = 499,
                    nameBase = 0x6FF,
                    catBase = 0x26FA5,
                    obtainedBase = 0x46B0,
                    bookBase = 0x1C5DF,
                    classify = { id, cat, _, _ ->
                        when {
                            id < 100 || id >= 500 -> ItemBucket.EXCLUDE
                            cat in setOf(4, 5, 6, 7, 8) -> ItemBucket.MATERIAL
                            cat in setOf(1, 2) -> ItemBucket.CONSUMABLE
                            cat in 9..21 -> ItemBucket.EQUIPMENT
                            else -> ItemBucket.OTHER
                        }
                    }
                )
            )
        ),

        // 19. 战女神2 (bg2)
        GameItemModifierSpec(
            gameId = "bg2",
            banks = listOf(
                ItemBankSpec(
                    id = "items",
                    labelZh = "仓库素材与道具",
                    labelJa = "倉庫素材・アイテム",
                    labelEn = "Warehouse Materials & Items",
                    storageMode = ItemStorageMode.DIRECT_1D,
                    stockBase = 0x25B0C,
                    stockCap = 99,
                    minId = 100,
                    maxId = 2999,
                    nameBase = 0x3DD,
                    catBase = 0x3FBC1,
                    obtainedBase = 0x27269,
                    classify = { id, cat, _, _ ->
                        when {
                            id == 1999 || id >= 3000 -> ItemBucket.EXCLUDE
                            id in 300..399 -> ItemBucket.KEY
                            cat in setOf(4, 6, 7) -> ItemBucket.MATERIAL
                            id in 100..199 -> ItemBucket.CONSUMABLE
                            id in 1000..2999 -> ItemBucket.EQUIPMENT
                            else -> ItemBucket.OTHER
                        }
                    },
                    capForItem = { id, _, _, _ -> if (id in 300..399) 1 else 99 }
                )
            )
        )
    )

    private val BY_GAME_ID: Map<String, GameItemModifierSpec> = SPECS.associateBy { it.gameId }

    fun specFor(gameId: String): GameItemModifierSpec? = BY_GAME_ID[gameId]
}
