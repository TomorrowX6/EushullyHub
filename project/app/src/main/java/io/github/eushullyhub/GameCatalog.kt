package io.github.eushullyhub

import android.app.ActivityManager
import android.content.Context
import java.util.Locale

data class ModifierPreset(
    val labelZh: String,
    val labelJa: String,
    val labelEn: String,
    val address: Int,
    val scale: Int = 1,
    val quickValues: LongArray = longArrayOf(9999, 50000, 99999)
) {
    fun label(context: Context): String {
        return when (AppSettings.resolveLocale(context).language) {
            "zh" -> labelZh
            "ja" -> labelJa
            else -> labelEn
        }
    }
}

data class GameDescriptor(
    val id: String,
    val titleZh: String,
    val titleJa: String,
    val titleEn: String,
    val engineBuild: String,
    val catalogRevision: String,
    val catalogTitle: String,
    val iconRes: Int = 0,
    val accentColor: Int,
    val iconFrameColor: Int,
    val monogram: String,
    val releaseYear: Int = 2008,
    val supportsOnlineBaseInstall: Boolean = false,
    val hasOnlineChinesePack: Boolean = false,
    val hasChinese: Boolean = false,
    val modifierPresets: List<ModifierPreset> = emptyList()
) {
    fun localizedTitle(context: Context): String {
        return when (AppSettings.resolveLocale(context).language) {
            "zh" -> titleZh
            "ja" -> titleJa
            else -> titleEn
        }
    }
}

object GameCatalog {
    const val GITHUB_URL = "https://github.com/TomorrowX6/EushullyHub"
    const val ID_BG0 = "bg0"

    val GAMES: List<GameDescriptor> = listOf(
        GameDescriptor(
            id = ID_BG0,
            titleZh = "战女神ZERO",
            titleJa = "戦女神ZERO",
            titleEn = "Ikusa Megami ZERO",
            engineBuild = "AGE 4.15D",
            catalogRevision = "S4IC415",
            catalogTitle = "戦女神ZERO",
            iconRes = R.drawable.ic_game_bg0,
            accentColor = 0xFF3F5BE8.toInt(),
            iconFrameColor = 0xFF19245A.toInt(),
            monogram = "战0",
            releaseYear = 2008,
            supportsOnlineBaseInstall = true,
            hasOnlineChinesePack = true,
            hasChinese = true,
            modifierPresets = listOf(
                ModifierPreset("赛利卡 最大HP (×100)", "セリカ 最大HP (×100)", "Celica Max HP (x100)", 0x8B48F, 100, longArrayOf(50000, 200000, 999900)),
                ModifierPreset("赛利卡 最大MP (×100)", "セリカ 最大MP (×100)", "Celica Max MP (x100)", 0x8B557, 100, longArrayOf(50000, 200000, 999900)),
                ModifierPreset("赛利卡 最大TP (×100)", "セリカ 最大TP (×100)", "Celica Max TP (x100)", 0x8B61F, 100, longArrayOf(20000, 100000, 999900)),
                ModifierPreset("赛利卡 攻击力 (×100)", "セリカ 攻撃力 (×100)", "Celica ATK (x100)", 0x8B683, 100, longArrayOf(20000, 50000, 99999)),
                ModifierPreset("赛利卡 防御力 (×100)", "セリカ 防御力 (×100)", "Celica DEF (x100)", 0x8B6E7, 100, longArrayOf(20000, 50000, 99999))
            )
        ),
        GameDescriptor(
            id = "verita",
            titleZh = "战女神VERITA",
            titleJa = "戦女神VERITA",
            titleEn = "Ikusa Megami VERITA",
            engineBuild = "AGE 4.24N",
            catalogRevision = "S4IC424",
            catalogTitle = "戦女神VERITA",
            iconRes = R.drawable.ic_game_verita,
            accentColor = 0xFFD9466E.toInt(),
            iconFrameColor = 0xFF56192C.toInt(),
            monogram = "战V",
            releaseYear = 2010,
            supportsOnlineBaseInstall = true,
            hasOnlineChinesePack = true,
            hasChinese = true,
            modifierPresets = listOf(
                ModifierPreset("赛利卡队 金钱", "セリカ隊 所持金", "Celica Party Gold", 0x118F0D, 1, longArrayOf(100000, 1000000, 9999999)),
                ModifierPreset("李维队 金钱", "リウイ隊 所持金", "Liwei Party Gold", 0x118F0E, 1, longArrayOf(100000, 1000000, 9999999)),
                ModifierPreset("赛利卡 经验值", "セリカ 経験値", "Celica EXP", 0x119747, 1, longArrayOf(50000, 500000, 9999999)),
                ModifierPreset("李维 经验值", "リウイ 経験値", "Liwei EXP", 0x119751, 1, longArrayOf(50000, 500000, 9999999)),
                ModifierPreset("赛利卡 最大HP (×100)", "セリカ 最大HP (×100)", "Celica Max HP (x100)", 0x119873, 100, longArrayOf(50000, 200000, 999900)),
                ModifierPreset("赛利卡 攻击力 (×100)", "セリカ 攻撃力 (×100)", "Celica ATK (x100)", 0x119A67, 100, longArrayOf(20000, 50000, 99999))
            )
        ),
        GameDescriptor(
            id = "himegari",
            titleZh = "姬狩 Dungeon Meister",
            titleJa = "姫狩りダンジョンマイスター",
            titleEn = "Himegari Dungeon Meister",
            engineBuild = "AGE 4.24J",
            catalogRevision = "S4IC422",
            catalogTitle = "姫狩りダンジョンマイスター",
            iconRes = R.drawable.ic_game_himegari,
            accentColor = 0xFF8B3CE0.toInt(),
            iconFrameColor = 0xFF39185D.toInt(),
            monogram = "姬狩",
            releaseYear = 2009,
            supportsOnlineBaseInstall = true,
            hasOnlineChinesePack = true,
            hasChinese = true,
            modifierPresets = listOf(
                ModifierPreset("持有魔力 / 资金 (SP)", "所持魔力 (SP)", "Spendable Magic (SP)", 0x671B, 1, longArrayOf(50000, 200000, 999999)),
                ModifierPreset("莉莉 成长值", "リリィ 育成度", "Lily Training", 0x6724, 1, longArrayOf(50, 100, 255)),
                ModifierPreset("战斗当前魔力", "戦闘中 現在魔力", "Battle Spirit", 0x20530, 1, longArrayOf(500, 2000, 9999)),
                ModifierPreset("槽位0 单位等级", "スロット0 Lv", "Slot 0 Level", 0x6930, 1, longArrayOf(30, 60, 99)),
                ModifierPreset("槽位0 最大HP", "スロット0 最大HP", "Slot 0 Max HP", 0x6A03, 1, longArrayOf(999, 5000, 9999)),
                ModifierPreset("槽位0 物理攻击", "スロット0 攻撃力", "Slot 0 ATK", 0x69FA, 1, longArrayOf(200, 500, 999))
            )
        ),
        GameDescriptor(
            id = "kamidori",
            titleZh = "神采炼金名匠",
            titleJa = "神採りアルケミーマイスター",
            titleEn = "Kamidori Alchemy Meister",
            engineBuild = "AGE 4.33G",
            catalogRevision = "S4IC433",
            catalogTitle = "神採りアルケミーマイスター",
            iconRes = R.drawable.ic_game_kamidori,
            accentColor = 0xFF0284C7.toInt(),
            iconFrameColor = 0xFF0C3B59.toInt(),
            monogram = "神采",
            releaseYear = 2011,
            supportsOnlineBaseInstall = true,
            hasOnlineChinesePack = true,
            hasChinese = true,
            modifierPresets = listOf(
                ModifierPreset("所持金 (Gold)", "所持金", "Gold", 0x7EA39, 1, longArrayOf(100000, 1000000, 9999999)),
                ModifierPreset("工匠等级", "工房ランク", "Craftsman Rank", 0x7EA49, 1, longArrayOf(5, 10, 20)),
                ModifierPreset("合成等级 (最高6)", "合成ランク", "Alchemy Rank", 0x7EA4A, 1, longArrayOf(3, 5, 6)),
                ModifierPreset("工房知识", "工房の知識", "Studio Knowledge", 0x13F873, 1, longArrayOf(100, 500, 999)),
                ModifierPreset("工房品味", "工房のセンス", "Studio Sense", 0x13F876, 1, longArrayOf(100, 500, 999)),
                ModifierPreset("威尔 等级", "ウィル Lv", "Wil Level", 0x6432E, 1, longArrayOf(30, 60, 99))
            )
        ),
        GameDescriptor(
            id = "arterial",
            titleZh = "创刻的动脉",
            titleJa = "創刻のアテリアル",
            titleEn = "Soukoku no Arterial",
            engineBuild = "AGE 4.38D",
            catalogRevision = "S4IC438",
            catalogTitle = "創刻のアテリアル",
            iconRes = R.drawable.ic_game_arterial,
            accentColor = 0xFFD97706.toInt(),
            iconFrameColor = 0xFF583008.toInt(),
            monogram = "创刻",
            releaseYear = 2012,
            supportsOnlineBaseInstall = true,
            hasOnlineChinesePack = true,
            hasChinese = true,
            modifierPresets = listOf(
                ModifierPreset("所持金", "所持金", "Money", 0x3AD7, 1, longArrayOf(10000, 50000, 99999)),
                ModifierPreset("炼成点数 (ランクP)", "ランクP", "Alchemy Points", 0x3AD8, 1, longArrayOf(10000, 50000, 99999)),
                ModifierPreset("玩家等级 (ランク)", "ランク", "Player Rank", 0x3AD9, 1, longArrayOf(30, 60, 99)),
                ModifierPreset("主角经验值", "主人公 経験値", "Protagonist EXP", 0x3C0D, 1, longArrayOf(1000, 5000, 9999))
            )
        ),
        GameDescriptor(
            id = "koukaku",
            titleZh = "魔导巧壳",
            titleJa = "魔導巧殻",
            titleEn = "Madou Koukaku",
            engineBuild = "AGE 4.43B",
            catalogRevision = "S4IC443",
            catalogTitle = "魔導巧殻",
            iconRes = R.drawable.ic_game_koukaku,
            accentColor = 0xFF059669.toInt(),
            iconFrameColor = 0xFF0B4130.toInt(),
            monogram = "魔导",
            releaseYear = 2013,
            supportsOnlineBaseInstall = true,
            hasOnlineChinesePack = false,
            hasChinese = false,
            modifierPresets = listOf(
                ModifierPreset("自国资金 (势力1)", "自国資金 (勢力1)", "Nation 1 Funds", 0x17121, 1, longArrayOf(50000, 200000, 999999)),
                ModifierPreset("自国兵粮 (势力1)", "自国兵糧 (勢力1)", "Nation 1 Provisions", 0x1713F, 1, longArrayOf(50000, 200000, 999999)),
                ModifierPreset("当前周数 / 回合", "現在ターン(週)", "Current Week", 0x170A4, 1, longArrayOf(1, 10, 50)),
                ModifierPreset("角色1 等级", "キャラ1 Lv", "Char 1 Level", 0xF46C, 1, longArrayOf(30, 60, 99)),
                ModifierPreset("角色1 经验值 (0-99)", "キャラ1 経験値", "Char 1 EXP", 0xF854, 1, longArrayOf(50, 90, 99))
            )
        ),
        GameDescriptor(
            id = "ladea",
            titleZh = "天秤的 La DEA",
            titleJa = "天秤のLa DEA。",
            titleEn = "Tenbin no La DEA",
            engineBuild = "AGE 4.45D",
            catalogRevision = "S4IC445",
            catalogTitle = "天秤のLa DEA。",
            iconRes = R.drawable.ic_game_ladea,
            accentColor = 0xFF4F46E5.toInt(),
            iconFrameColor = 0xFF231F63.toInt(),
            monogram = "天秤",
            releaseYear = 2014,
            supportsOnlineBaseInstall = true,
            hasOnlineChinesePack = true,
            hasChinese = true,
            modifierPresets = listOf(
                ModifierPreset("所持金 (西林)", "所持金 (シリン)", "Gold", 0x7254, 1, longArrayOf(100000, 1000000, 9999999)),
                ModifierPreset("解放点数", "解放ポイント", "Unlock Points", 0x1FDAB, 1, longArrayOf(100, 500, 999)),
                ModifierPreset("女神化槽", "女神化ゲージ", "Goddess Gauge", 0x7250, 1, longArrayOf(200, 400, 999)),
                ModifierPreset("赛利卡 等级", "セリカ Lv", "Celica Level", 0x20791, 1, longArrayOf(30, 60, 99)),
                ModifierPreset("赛利卡 经验值", "セリカ 経験値", "Celica EXP", 0x207F5, 1, longArrayOf(50000, 200000, 999999)),
                ModifierPreset("赛利卡 永久HP加成", "セリカ 最大HP補正", "Celica HP Bonus", 0x20C52, 1, longArrayOf(500, 2000, 9999)),
                ModifierPreset("赛利卡 永久物攻加成", "セリカ 物攻補正", "Celica ATK Bonus", 0x20C55, 1, longArrayOf(200, 500, 999))
            )
        ),
        GameDescriptor(
            id = "rhapsody",
            titleZh = "神之狂想曲",
            titleJa = "神のラプソディ",
            titleEn = "Kami no Rhapsody",
            engineBuild = "AGE 4.46E",
            catalogRevision = "S4IC446",
            catalogTitle = "神のラプソディ",
            iconRes = R.drawable.ic_game_rhapsody,
            accentColor = 0xFFDB2777.toInt(),
            iconFrameColor = 0xFF5A1436.toInt(),
            monogram = "狂想",
            releaseYear = 2015,
            supportsOnlineBaseInstall = true,
            hasOnlineChinesePack = true,
            hasChinese = true,
            modifierPresets = listOf(
                ModifierPreset("艾璐巴拉多 攻击盘面点", "エルバラード 攻撃盤面P", "Elbalado ATK Board Pts", 0xA4A7C, 1, longArrayOf(100, 500, 999)),
                ModifierPreset("艾璐巴拉多 魔力盘面点", "エルバラード 魔力盤面P", "Elbalado MAG Board Pts", 0xA4A7D, 1, longArrayOf(100, 500, 999)),
                ModifierPreset("艾璐巴拉多 锻炼HP", "エルバラード 鍛錬HP", "Elbalado Training HP", 0xA6DA3, 1, longArrayOf(200, 500, 999)),
                ModifierPreset("艾璐巴拉多 锻炼攻击 (×3)", "エルバラード 鍛錬攻撃 (×3)", "Elbalado Training ATK (x3)", 0xA6DA4, 3, longArrayOf(300, 900, 2997)),
                ModifierPreset("我方战斗神力", "味方神力", "Battle God Power", 0x9A201, 1, longArrayOf(20, 40))
            )
        ),
        GameDescriptor(
            id = "sankai",
            titleZh = "珊海王的圆环",
            titleJa = "珊海王の円環",
            titleEn = "Sankaiou no Yubiwa",
            engineBuild = "AGE 4.48I",
            catalogRevision = "S4IC448",
            catalogTitle = "珊海王の円環",
            iconRes = R.drawable.ic_game_sankai,
            accentColor = 0xFF0D9488.toInt(),
            iconFrameColor = 0xFF0D3E3A.toInt(),
            monogram = "珊海",
            releaseYear = 2016,
            supportsOnlineBaseInstall = true,
            hasOnlineChinesePack = false,
            hasChinese = false,
            modifierPresets = listOf(
                ModifierPreset("阿里茨 矿物", "アリツ 鉱物", "Aritz Mineral", 0x1FF093, 1, longArrayOf(99999, 500000, 999999)),
                ModifierPreset("阿里茨 植物", "アリツ 植物", "Aritz Plant", 0x1FF094, 1, longArrayOf(99999, 500000, 999999)),
                ModifierPreset("阿里茨 财宝", "アリツ 財宝", "Aritz Treasure", 0x1FF095, 1, longArrayOf(99999, 500000, 999999)),
                ModifierPreset("阿里茨 家畜", "アリツ 家畜", "Aritz Livestock", 0x1FF096, 1, longArrayOf(99999, 500000, 999999)),
                ModifierPreset("阿里茨 魔品", "アリツ 魔品", "Aritz Magic Goods", 0x1FF097, 1, longArrayOf(99999, 500000, 999999)),
                ModifierPreset("阿里茨 木材", "アリツ 木材", "Aritz Timber", 0x1FF098, 1, longArrayOf(99999, 500000, 999999)),
                ModifierPreset("阿里茨 水", "アリツ 水", "Aritz Water", 0x1FF099, 1, longArrayOf(99999, 500000, 999999)),
                ModifierPreset("阿里茨 支配力", "アリツ 支配力", "Aritz Dominion", 0x30BD55, 1, longArrayOf(500, 999, 9999)),
                ModifierPreset("当前回合数", "現在ターン数", "Map Turn", 0xB19F, 1, longArrayOf(1, 10, 50))
            )
        ),
        GameDescriptor(
            id = "amayui",
            titleZh = "天结神缘",
            titleJa = "天結いキャッスルマイスター",
            titleEn = "Amayui Castle Meister",
            engineBuild = "AGE 4.60B",
            catalogRevision = "S4IC450",
            catalogTitle = "天結いキャッスルマイスター",
            iconRes = R.drawable.ic_game_amayui,
            accentColor = 0xFFEC4899.toInt(),
            iconFrameColor = 0xFF5C163B.toInt(),
            monogram = "天结",
            releaseYear = 2017,
            supportsOnlineBaseInstall = true,
            hasOnlineChinesePack = true,
            hasChinese = true,
            modifierPresets = listOf(
                ModifierPreset("所持金 (基弗鲁)", "所持金 (ギフル)", "Money", 0x8CA65, 1, longArrayOf(100000, 1000000, 9999999)),
                ModifierPreset("女神力点数 (格付けP)", "格付けP", "Degree Points", 0xA40E0, 1, longArrayOf(1000, 5000, 99999)),
                ModifierPreset("女神等级 (1-16)", "女神格付け (1-16)", "Goddess Degree", 0xA40E1, 1, longArrayOf(5, 10, 16)),
                ModifierPreset("阿瓦罗 等级", "アヴァロ Lv", "Avallo Level", 0x7254D, 1, longArrayOf(30, 60, 99)),
                ModifierPreset("阿瓦罗 经验值", "アヴァロ 経験値", "Avallo EXP", 0x725B1, 1, longArrayOf(50000, 200000, 999999)),
                ModifierPreset("阿瓦罗 最大HP", "アヴァロ 最大HP", "Avallo Max HP", 0x7294B, 1, longArrayOf(500, 2000, 9999)),
                ModifierPreset("阿瓦罗 物理攻击", "アヴァロ 物理攻撃", "Avallo Phys ATK", 0x72943, 1, longArrayOf(200, 500, 999)),
                ModifierPreset("菲娅 等级", "フィア Lv", "Fia Level", 0x7254E, 1, longArrayOf(30, 60, 99))
            )
        ),
        GameDescriptor(
            id = "verita-gaiden",
            titleZh = "战女神VERITA 外传",
            titleJa = "戦女神VERITA外伝",
            titleEn = "Ikusa Megami VERITA Gaiden",
            engineBuild = "AGE 4.24N",
            catalogRevision = "S4IC424",
            catalogTitle = "戦女神VERITA外伝",
            iconRes = R.drawable.ic_game_verita_gaiden,
            accentColor = 0xFFE11D48.toInt(),
            iconFrameColor = 0xFF561325.toInt(),
            monogram = "战外",
            releaseYear = 2011,
            supportsOnlineBaseInstall = true,
            hasOnlineChinesePack = true,
            hasChinese = true
        ),
        GameDescriptor(
            id = "fukan",
            titleZh = "封缄之都古拉塞斯塔",
            titleJa = "封緘のグラセスタ",
            titleEn = "Fukan no Gracesta",
            engineBuild = "AGE 4.72",
            catalogRevision = "S4IC472",
            catalogTitle = "封緘のグラセスタ",
            iconRes = R.drawable.ic_game_fukan,
            accentColor = 0xFF7C3AED.toInt(),
            iconFrameColor = 0xFF2E1065.toInt(),
            monogram = "封缄",
            releaseYear = 2018,
            supportsOnlineBaseInstall = true,
            hasOnlineChinesePack = true,
            hasChinese = true
        ),
        GameDescriptor(
            id = "tenmei",
            titleZh = "天冥的征服者",
            titleJa = "天冥のコンキスタ",
            titleEn = "Tenmei no Conquista",
            engineBuild = "AGE 4.82J",
            catalogRevision = "S4IC482",
            catalogTitle = "天冥のコンキスタ",
            iconRes = R.drawable.ic_game_tenmei,
            accentColor = 0xFF2563EB.toInt(),
            iconFrameColor = 0xFF172554.toInt(),
            monogram = "天冥",
            releaseYear = 2020,
            supportsOnlineBaseInstall = true,
            hasOnlineChinesePack = false,
            hasChinese = false
        ),
        GameDescriptor(
            id = "labyrinth",
            titleZh = "天结迷宫大师",
            titleJa = "天結いラビリンスマイスター",
            titleEn = "Amayui Labyrinth Meister",
            engineBuild = "AGE 4.85S",
            catalogRevision = "S4IC485",
            catalogTitle = "天結いラビリンスマイスター",
            iconRes = R.drawable.ic_game_labyrinth,
            accentColor = 0xFFF43F5E.toInt(),
            iconFrameColor = 0xFF4C0519.toInt(),
            monogram = "迷宫",
            releaseYear = 2021,
            supportsOnlineBaseInstall = true,
            hasOnlineChinesePack = false,
            hasChinese = false,
            modifierPresets = listOf(
                ModifierPreset("所持金", "所持金", "Gold", 0x80637, 1, longArrayOf(100000, 1000000, 9999999)),
                ModifierPreset("玄磨点数", "玄磨ポイント", "Genma Points", 0x80E6C, 1, longArrayOf(500, 2000, 9999)),
                ModifierPreset("当前回合数", "現在ターン数", "Current Turn", 0xF092, 1, longArrayOf(1, 10, 50)),
                ModifierPreset("周回数", "周回数", "Playthrough Count", 0xE86E, 1, longArrayOf(1, 2, 5))
            )
        ),
        GameDescriptor(
            id = "eien",
            titleZh = "永焰的战姬",
            titleJa = "永焔の戦姫",
            titleEn = "Eien no Senki",
            engineBuild = "AGE 4.24N",
            catalogRevision = "S4IC424",
            catalogTitle = "永焔の戦姫",
            iconRes = R.drawable.ic_game_eien,
            accentColor = 0xFFEA580C.toInt(),
            iconFrameColor = 0xFF431407.toInt(),
            monogram = "永焰",
            releaseYear = 2010,
            supportsOnlineBaseInstall = true,
            hasOnlineChinesePack = false,
            hasChinese = false
        ),
        GameDescriptor(
            id = "soukai2",
            titleZh = "苍海的女武神",
            titleJa = "蒼海のヴァルキュリア",
            titleEn = "Soukai no Valkyrie",
            engineBuild = "AGE 4.24J",
            catalogRevision = "S4IC424",
            catalogTitle = "蒼海のヴァルキュリア",
            iconRes = R.drawable.ic_game_soukai2,
            accentColor = 0xFF0284C7.toInt(),
            iconFrameColor = 0xFF082F49.toInt(),
            monogram = "苍海2",
            releaseYear = 2009,
            supportsOnlineBaseInstall = true,
            hasOnlineChinesePack = false,
            hasChinese = false
        ),
        GameDescriptor(
            id = "soukai1",
            titleZh = "苍海的皇女们",
            titleJa = "蒼海の皇女たち",
            titleEn = "Soukai no Oujo-tachi",
            engineBuild = "AGE 4.13C",
            catalogRevision = "S4IC413",
            catalogTitle = "蒼海の皇女たち",
            iconRes = R.drawable.ic_game_soukai1,
            accentColor = 0xFF0891B2.toInt(),
            iconFrameColor = 0xFF164E63.toInt(),
            monogram = "苍海1",
            releaseYear = 2008,
            supportsOnlineBaseInstall = true,
            hasOnlineChinesePack = false,
            hasChinese = false
        ),
        GameDescriptor(
            id = "tayuuta",
            titleZh = "深山间溪回荡之歌",
            titleJa = "峰深き瀬にたゆたう唄",
            titleEn = "Mine Fukaki Se ni Tayutau Uta",
            engineBuild = "AGE 3.32I",
            catalogRevision = "S3IC324",
            catalogTitle = "峰深き瀬にたゆたう唄",
            iconRes = R.drawable.ic_game_tayuuta,
            accentColor = 0xFF16A34A.toInt(),
            iconFrameColor = 0xFF052E16.toInt(),
            monogram = "峰深",
            releaseYear = 2006,
            supportsOnlineBaseInstall = true,
            hasOnlineChinesePack = true,
            hasChinese = true
        ),
        GameDescriptor(
            id = "mahou",
            titleZh = "魔法会拯救世界！",
            titleJa = "魔法が世界を救います！",
            titleEn = "Mahou ga Sekai wo Sukuimasu!",
            engineBuild = "AGE 3.32A",
            catalogRevision = "S3IC324",
            catalogTitle = "魔法が世界を救います！",
            iconRes = R.drawable.ic_game_mahou,
            accentColor = 0xFFC026D3.toInt(),
            iconFrameColor = 0xFF4A044E.toInt(),
            monogram = "魔法",
            releaseYear = 2006,
            supportsOnlineBaseInstall = true,
            hasOnlineChinesePack = false,
            hasChinese = false
        ),
        GameDescriptor(
            id = "meishoku",
            titleZh = "冥色隶姬",
            titleJa = "冥色の隷姫",
            titleEn = "Meishoku no Reiki",
            engineBuild = "AGE 3.30D",
            catalogRevision = "S3IC324",
            catalogTitle = "冥色の隷姫",
            iconRes = R.drawable.ic_game_meishoku,
            accentColor = 0xFF9333EA.toInt(),
            iconFrameColor = 0xFF3B0764.toInt(),
            monogram = "冥色",
            releaseYear = 2005,
            supportsOnlineBaseInstall = true,
            hasOnlineChinesePack = true,
            hasChinese = true
        ),
        GameDescriptor(
            id = "kuutei",
            titleZh = "空帝战骑",
            titleJa = "空帝戦騎",
            titleEn = "Kuutei Senki",
            engineBuild = "AGE 3.21F",
            catalogRevision = "S3IC321",
            catalogTitle = "空帝戦騎",
            iconRes = R.drawable.ic_game_kuutei,
            accentColor = 0xFF0EA5E9.toInt(),
            iconFrameColor = 0xFF0C4A6E.toInt(),
            monogram = "空帝",
            releaseYear = 2004,
            supportsOnlineBaseInstall = true,
            hasOnlineChinesePack = true,
            hasChinese = true
        ),
        GameDescriptor(
            id = "genrin2",
            titleZh = "幻燐的姬将军2",
            titleJa = "幻燐の姫将軍2",
            titleEn = "Genrin no Hime Shogun II",
            engineBuild = "AGE 3.09H",
            catalogRevision = "S3IC309",
            catalogTitle = "幻燐の姫将軍2",
            iconRes = R.drawable.ic_game_genrin2,
            accentColor = 0xFFB91C1C.toInt(),
            iconFrameColor = 0xFF450A0A.toInt(),
            monogram = "幻燐2",
            releaseYear = 2003,
            supportsOnlineBaseInstall = true,
            hasOnlineChinesePack = false,
            hasChinese = false
        ),
        GameDescriptor(
            id = "bg2",
            titleZh = "战女神2",
            titleJa = "戦女神2",
            titleEn = "Ikusa Megami 2",
            engineBuild = "AGE 3.37C",
            catalogRevision = "S3IC288",
            catalogTitle = "戦女神2",
            iconRes = R.drawable.ic_game_bg2,
            accentColor = 0xFF1D4ED8.toInt(),
            iconFrameColor = 0xFF1E3A8A.toInt(),
            monogram = "战2",
            releaseYear = 2002,
            supportsOnlineBaseInstall = true,
            hasOnlineChinesePack = true,
            hasChinese = true
        )
    )

    private val byId = GAMES.associateBy { it.id }

    fun findById(id: String?): GameDescriptor? = if (id.isNullOrBlank()) null else byId[id]

    fun isBuiltInGameId(id: String?): Boolean = findById(id) != null

    fun hasChineseTranslation(context: Context, game: InstalledGame): Boolean {
        return if (game.isInstalled) {
            game.hasMaiPatch || game.effectiveCodePage(context) == 936
        } else {
            game.descriptor.hasChinese || game.descriptor.hasOnlineChinesePack
        }
    }

    fun descriptorFor(context: Context, id: String?): GameDescriptor {
        findById(id)?.let { return it }
        if (!id.isNullOrBlank()) {
            GameList.findInstalledById(context, id)?.descriptor?.let { return it }
        }
        return GAMES.first()
    }

    fun findByCatalog(revision: String, title: String): GameDescriptor? {
        val normRev = revision.trim().uppercase(Locale.ROOT)
        val normTitle = title.trim().replace('\uFA19', '神')
        val revMatches = GAMES.filter { it.catalogRevision.equals(normRev, ignoreCase = true) }
        revMatches.firstOrNull {
            normTitle.equals(it.catalogTitle.replace('\uFA19', '神'), ignoreCase = true)
        }?.let { return it }
        revMatches.sortedByDescending { it.catalogTitle.length }.firstOrNull {
            normTitle.contains(it.catalogTitle.replace('\uFA19', '神'), ignoreCase = true)
        }?.let { return it }
        return revMatches.singleOrNull()
    }

    fun isGameProcessRunning(context: Context): Boolean {
        return try {
            val am = context.getSystemService(Context.ACTIVITY_SERVICE) as? ActivityManager ?: return false
            val target = "${context.packageName}:game"
            am.runningAppProcesses?.any { it.processName == target } == true
        } catch (_: Throwable) {
            false
        }
    }
}
