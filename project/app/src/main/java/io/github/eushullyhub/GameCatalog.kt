package io.github.eushullyhub

import android.app.Activity
import android.app.ActivityManager
import android.app.AlertDialog
import android.content.ActivityNotFoundException
import android.content.Context
import android.content.Intent
import android.widget.Toast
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
                ModifierPreset("所持金", "所持金", "Gold", 0x8B159, 1, longArrayOf(100000, 1000000, 9999999)),
                ModifierPreset("赛利卡 经验值", "セリカ 経験値", "Celica EXP", 0x8B363, 1, longArrayOf(50000, 500000, 9999999)),
                ModifierPreset("赛利卡 等级", "セリカ Lv", "Celica Level", 0x8B2FF, 1, longArrayOf(30, 60, 99)),
                ModifierPreset("赛利卡 最大HP (×100)", "セリカ 最大HP (×100)", "Celica Max HP (x100)", 0x8B48F, 100, longArrayOf(50000, 200000, 999900)),
                ModifierPreset("赛利卡 最大MP (×100)", "セリカ 最大MP (×100)", "Celica Max MP (x100)", 0x8B557, 100, longArrayOf(50000, 200000, 999900)),
                ModifierPreset("赛利卡 最大TP (×100)", "セリカ 最大TP (×100)", "Celica Max TP (x100)", 0x8B61F, 100, longArrayOf(20000, 100000, 999900)),
                ModifierPreset("赛利卡 攻击力 (×100)", "セリカ 攻撃力 (×100)", "Celica ATK (x100)", 0x8B683, 100, longArrayOf(20000, 50000, 99900)),
                ModifierPreset("赛利卡 防御力 (×100)", "セリカ 防御力 (×100)", "Celica DEF (x100)", 0x8B6E7, 100, longArrayOf(20000, 50000, 99900)),
                ModifierPreset("赛利卡 魔法攻击 (×100)", "セリカ 魔法攻撃 (×100)", "Celica MATK (x100)", 0x8B74B, 100, longArrayOf(20000, 50000, 99900)),
                ModifierPreset("赛利卡 魔法防御 (×100)", "セリカ 魔法防御 (×100)", "Celica MDEF (x100)", 0x8B7AF, 100, longArrayOf(20000, 50000, 99900))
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
                ModifierPreset("赛利卡 等级", "セリカ Lv", "Celica Level", 0x1196E3, 1, longArrayOf(50, 150, 350)),
                ModifierPreset("李维 等级", "リウイ Lv", "Liwei Level", 0x1196ED, 1, longArrayOf(50, 150, 350)),
                ModifierPreset("赛利卡 最大HP (×100)", "セリカ 最大HP (×100)", "Celica Max HP (x100)", 0x119873, 100, longArrayOf(50000, 200000, 999900)),
                ModifierPreset("赛利卡 攻击力 (×100)", "セリカ 攻撃力 (×100)", "Celica ATK (x100)", 0x119A67, 100, longArrayOf(20000, 50000, 99900)),
                ModifierPreset("赛利卡 防御力 (×100)", "セリカ 防御力 (×100)", "Celica DEF (x100)", 0x119ACB, 100, longArrayOf(20000, 50000, 99900)),
                ModifierPreset("战略模式 功绩点", "戦略モード 戦功P", "War Points", 0x26637E, 1, longArrayOf(5000, 10000, 20000))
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
                ModifierPreset("持有魔力 / 资金 (SP)", "所持魔力 (SP)", "Spendable Magic (SP)", 0x671B, 1, longArrayOf(100, 500, 999)),
                ModifierPreset("莉莉 成长值", "リリィ 育成度", "Lily Training", 0x6724, 1, longArrayOf(30, 60, 99)),
                ModifierPreset("当前精气", "現在精気", "Current Spirit", 0x20530, 1, longArrayOf(200, 500, 999)),
                ModifierPreset("最大精气上限", "最大精気", "Max Spirit", 0x20534, 1, longArrayOf(200, 500, 999)),
                ModifierPreset("炼金设施等级 (0-6)", "錬金Lv (0-6)", "Alchemy Level (0-6)", 0x671D, 1, longArrayOf(2, 4, 6)),
                ModifierPreset("艾米尔 等级", "エミル Lv", "Emil Level", 0x6931, 1, longArrayOf(30, 60, 99)),
                ModifierPreset("艾米尔 最大HP", "エミル 最大HP", "Emil Max HP", 0x6A11, 1, longArrayOf(999, 5000, 9999)),
                ModifierPreset("艾米尔 物理攻击", "エミル 物理攻撃", "Emil Phys ATK", 0x6A08, 1, longArrayOf(200, 500, 999)),
                ModifierPreset("艾米尔 物理防御", "エミル 物理防御", "Emil Phys DEF", 0x6A09, 1, longArrayOf(200, 500, 999)),
                ModifierPreset("迷宫当前回合", "ステージ経過ターン", "Stage Turn", 0x204F4, 1, longArrayOf(1, 5, 10))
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
                ModifierPreset("工房评价", "工房評価", "Studio Reputation", 0x7EA3A, 1, longArrayOf(1000, 10000, 99999)),
                ModifierPreset("出击成本上限", "出撃コスト上限", "Party Cost Cap", 0x7EA3B, 1, longArrayOf(100, 300, 999)),
                ModifierPreset("工匠等级", "工房ランク", "Craftsman Rank", 0x7EA49, 1, longArrayOf(5, 10, 20)),
                ModifierPreset("合成等级 (最高6)", "合成ランク (最大6)", "Alchemy Rank (Max 6)", 0x7EA4A, 1, longArrayOf(3, 5, 6)),
                ModifierPreset("远征经过日数", "遠征経過日数", "Expedition Days", 0x3697, 1, longArrayOf(0, 1, 10)),
                ModifierPreset("威尔 等级", "ウィル Lv", "Wil Level", 0x6432E, 1, longArrayOf(30, 60, 99)),
                ModifierPreset("威尔 最大HP", "ウィル 最大HP", "Wil Max HP", 0x6472D, 1, longArrayOf(500, 2000, 9999)),
                ModifierPreset("威尔 物理攻击", "ウィル 物理攻撃", "Wil Phys ATK", 0x64725, 1, longArrayOf(200, 500, 999)),
                ModifierPreset("威尔 物理防御", "ウィル 物理防御", "Wil Phys DEF", 0x64726, 1, longArrayOf(200, 500, 999))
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
                ModifierPreset("秀哉 等级", "秀哉 Lv", "Shuya Level", 0x3BA9, 1, longArrayOf(9, 20, 35)),
                ModifierPreset("秀哉 经验值", "秀哉 経験値", "Shuya EXP", 0x3C0D, 1, longArrayOf(1000, 5000, 9999)),
                ModifierPreset("秀哉 奥义等级 (1-9)", "秀哉 奥義Lv (1-9)", "Shuya Ultimate Lv (1-9)", 0x3C71, 1, longArrayOf(3, 6, 9)),
                ModifierPreset("美来 等级", "美來 Lv", "Mirai Level", 0x3BAA, 1, longArrayOf(9, 20, 35)),
                ModifierPreset("美来 经验值", "美來 経験値", "Mirai EXP", 0x3C0E, 1, longArrayOf(1000, 5000, 9999)),
                ModifierPreset("当前天数", "経過日数", "Current Day", 0x987B, 1, longArrayOf(1, 10, 30))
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
            hasOnlineChinesePack = true,
            hasChinese = true,
            modifierPresets = listOf(
                ModifierPreset("自国资金 (势力1)", "自国資金 (勢力1)", "Nation 1 Funds", 0x17121, 1, longArrayOf(50000, 200000, 999999)),
                ModifierPreset("自国兵粮 (势力1)", "自国兵糧 (勢力1)", "Nation 1 Provisions", 0x1713F, 1, longArrayOf(50000, 200000, 999999)),
                ModifierPreset("当前周数 / 回合", "現在ターン(週)", "Current Week", 0x170A4, 1, longArrayOf(1, 10, 50)),
                ModifierPreset("维斯海特 等级", "ヴァイスハイト Lv", "Weissheit Level", 0xF46C, 1, longArrayOf(20, 40, 50)),
                ModifierPreset("维斯海特 经验值 (0-99)", "ヴァイスハイト 経験値", "Weissheit EXP (0-99)", 0xF854, 1, longArrayOf(50, 90, 99)),
                ModifierPreset("维斯海特 最大HP", "ヴァイスハイト HP", "Weissheit HP", 0x1002F, 1, longArrayOf(500, 2000, 9999)),
                ModifierPreset("维斯海特 物理攻击", "ヴァイスハイト 物理攻撃", "Weissheit Phys ATK", 0x10030, 1, longArrayOf(200, 500, 999)),
                ModifierPreset("维斯海特 物理防御", "ヴァイスハイト 物理防御", "Weissheit Phys DEF", 0x10031, 1, longArrayOf(200, 500, 999)),
                ModifierPreset("维斯海特 魔法攻击", "ヴァイスハイト 魔法攻撃", "Weissheit Mag ATK", 0x10032, 1, longArrayOf(200, 500, 999)),
                ModifierPreset("维斯海特 政治力", "ヴァイスハイト 政治", "Weissheit Politics", 0x10038, 1, longArrayOf(100, 300, 999))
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
                ModifierPreset("女神化槽上限", "女神化ゲージ上限", "Max Goddess Gauge", 0x7251, 1, longArrayOf(400, 600, 999)),
                ModifierPreset("赛利卡 等级", "セリカ Lv", "Celica Level", 0x20791, 1, longArrayOf(30, 60, 99)),
                ModifierPreset("赛利卡 经验值", "セリカ 経験値", "Celica EXP", 0x207F5, 1, longArrayOf(50000, 200000, 999999)),
                ModifierPreset("赛利卡 永久HP加成", "セリカ 最大HP補正", "Celica HP Bonus", 0x20C52, 1, longArrayOf(500, 2000, 9999)),
                ModifierPreset("赛利卡 永久MP加成", "セリカ 最大MP補正", "Celica MP Bonus", 0x20C53, 1, longArrayOf(500, 2000, 9999)),
                ModifierPreset("赛利卡 永久物攻加成", "セリカ 物攻補正", "Celica Phys ATK Bonus", 0x20C55, 1, longArrayOf(200, 500, 999)),
                ModifierPreset("赛利卡 永久物防加成", "セリカ 物防補正", "Celica Phys DEF Bonus", 0x20C56, 1, longArrayOf(200, 500, 999))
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
                ModifierPreset("艾璐巴拉多 命中盘面点", "エルバラード 命中盤面P", "Elbalado HIT Board Pts", 0xA4A7E, 1, longArrayOf(100, 500, 999)),
                ModifierPreset("艾璐巴拉多 回避盘面点", "エルバラード 回避盤面P", "Elbalado EVA Board Pts", 0xA4A7F, 1, longArrayOf(100, 500, 999)),
                ModifierPreset("艾璐巴拉多 锻炼HP", "エルバラード 鍛錬HP", "Elbalado Training HP", 0xA6DA3, 1, longArrayOf(200, 500, 999)),
                ModifierPreset("艾璐巴拉多 锻炼攻击 (×3)", "エルバラード 鍛錬攻撃 (×3)", "Elbalado Training ATK (x3)", 0xA6DA4, 3, longArrayOf(300, 900, 2997)),
                ModifierPreset("艾璐巴拉多 锻炼魔力 (×3)", "エルバラード 鍛錬魔力 (×3)", "Elbalado Training MAG (x3)", 0xA6DA5, 3, longArrayOf(300, 900, 2997)),
                ModifierPreset("艾璐巴拉多 击破数", "エルバラード 撃破数", "Elbalado Kill Count", 0xA6D3D, 1, longArrayOf(50, 150, 500)),
                ModifierPreset("我方战斗神力", "味方神力", "Battle God Power", 0x9A201, 1, longArrayOf(20, 40)),
                ModifierPreset("战斗当前回合", "戦闘ターン", "Battle Turn", 0x96943, 1, longArrayOf(1, 5, 10))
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
                ModifierPreset("阿里茨 支配力上限", "アリツ 支配力上限", "Aritz Dominion Cap", 0x30BDB9, 1, longArrayOf(500, 999, 9999)),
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
                ModifierPreset("女神力点数 (格付けP)", "格付けP", "Degree Points", 0xA40E0, 1, longArrayOf(5000, 30000, 99000)),
                ModifierPreset("女神等级 (1-16)", "女神格付け (1-16)", "Goddess Degree (1-16)", 0xA40E1, 1, longArrayOf(5, 10, 16)),
                ModifierPreset("阿瓦罗 等级", "アヴァロ Lv", "Avallo Level", 0x7254D, 1, longArrayOf(30, 60, 99)),
                ModifierPreset("阿瓦罗 经验值 (0-99)", "アヴァロ 経験値 (0-99)", "Avallo EXP (0-99)", 0x725B1, 1, longArrayOf(50, 90, 99)),
                ModifierPreset("阿瓦罗 最大HP", "アヴァロ 最大HP", "Avallo Max HP", 0x7294B, 1, longArrayOf(500, 2000, 9999)),
                ModifierPreset("阿瓦罗 物理攻击", "アヴァロ 物理攻撃", "Avallo Phys ATK", 0x72943, 1, longArrayOf(200, 500, 999)),
                ModifierPreset("阿瓦罗 物理防御", "アヴァロ 物理防御", "Avallo Phys DEF", 0x72944, 1, longArrayOf(200, 500, 999)),
                ModifierPreset("菲娅 等级", "フィア Lv", "Fia Level", 0x7254E, 1, longArrayOf(30, 60, 99)),
                ModifierPreset("菲娅 魔法攻击", "フィア 魔法攻撃", "Fia Mag ATK", 0x72952, 1, longArrayOf(200, 500, 999))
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
            hasChinese = true,
            modifierPresets = listOf(
                ModifierPreset("所持金 (GP)", "所持金 (GP)", "Gold (GP)", 0xE5049, 1, longArrayOf(100000, 1000000, 9999999)),
                ModifierPreset("魔王石", "魔王石", "Demon King Stones", 0xE5C0A, 1, longArrayOf(100, 500, 9999)),
                ModifierPreset("杰达尔 等级", "ジェダル Lv", "Jedal Level", 0x11DEE2, 1, longArrayOf(30, 50, 99)),
                ModifierPreset("杰达尔 经验值", "ジェダル 経験値", "Jedal EXP", 0x11DF46, 1, longArrayOf(50000, 200000, 999999)),
                ModifierPreset("杰达尔 最大HP", "ジェダル 最大HP", "Jedal Max HP", 0xBD38D, 1, longArrayOf(300, 500, 999)),
                ModifierPreset("杰达尔 物理攻击", "ジェダル 物理攻撃", "Jedal Phys ATK", 0xBD38E, 1, longArrayOf(200, 500, 999)),
                ModifierPreset("杰达尔 物理防御", "ジェダル 物理防御", "Jedal Phys DEF", 0xBD38F, 1, longArrayOf(200, 500, 999)),
                ModifierPreset("杰达尔 魔法攻击", "ジェダル 魔法攻撃", "Jedal Mag ATK", 0xBD390, 1, longArrayOf(200, 500, 999)),
                ModifierPreset("杰达尔 魔法防御", "ジェダル 魔法防御", "Jedal Mag DEF", 0xBD391, 1, longArrayOf(200, 500, 999)),
                ModifierPreset("杰达尔 命中", "ジェダル 命中", "Jedal HIT", 0xBD392, 1, longArrayOf(200, 500, 999)),
                ModifierPreset("杰达尔 回避", "ジェダル 回避", "Jedal EVA", 0xBD393, 1, longArrayOf(200, 500, 999))
            )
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
            hasChinese = false,
            modifierPresets = listOf(
                ModifierPreset("仪式点数", "儀式ポイント", "Ritual Points", 0xB27EC, 1, longArrayOf(50000, 200000, 999999)),
                ModifierPreset("克劳斯 等级", "クラウス Lv", "Klaus Level", 0xBC87D, 1, longArrayOf(30, 60, 99)),
                ModifierPreset("克劳斯 经验值", "クラウス 経験値", "Klaus EXP", 0xBCC65, 1, longArrayOf(50000, 200000, 999999)),
                ModifierPreset("克劳斯 最大HP (×100)", "クラウス 最大HP (×100)", "Klaus Max HP (x100)", 0xBD04D, 100, longArrayOf(30000, 50000, 99900)),
                ModifierPreset("克劳斯 最大SP (×100)", "クラウス 最大SP (×100)", "Klaus Max SP (x100)", 0xBD435, 100, longArrayOf(10000, 30000, 99900)),
                ModifierPreset("克劳斯 腕力 (×100)", "クラウス 腕力 (×100)", "Klaus STR (x100)", 0xBD823, 100, longArrayOf(10000, 30000, 99900)),
                ModifierPreset("克劳斯 魔力 (×100)", "クラウス 魔力 (×100)", "Klaus MAG (x100)", 0xBD824, 100, longArrayOf(10000, 30000, 99900)),
                ModifierPreset("克劳斯 防御 (×100)", "クラウス 防御 (×100)", "Klaus DEF (x100)", 0xBD828, 100, longArrayOf(10000, 30000, 99900)),
                ModifierPreset("赫尔米娜 等级", "ヘルミィナ Lv", "Hermina Level", 0xBC87E, 1, longArrayOf(30, 60, 99))
            )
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
            hasOnlineChinesePack = true,
            hasChinese = true,
            modifierPresets = listOf(
                ModifierPreset("所持金", "所持金", "Gold", 0x80637, 1, longArrayOf(100000, 1000000, 9999999)),
                ModifierPreset("玄磨点数", "玄磨ポイント", "Genma Points", 0x80E6C, 1, longArrayOf(500, 2000, 9999)),
                ModifierPreset("当前回合数", "現在ターン数", "Current Turn", 0xF092, 1, longArrayOf(1, 10, 50)),
                ModifierPreset("周回数", "周回数", "Playthrough Count", 0xE86E, 1, longArrayOf(1, 2, 5)),
                ModifierPreset("阿瓦罗 等级", "アヴァロ Lv", "Avallo Level", 0x81BE1, 1, longArrayOf(30, 60, 99)),
                ModifierPreset("阿瓦罗 经验值", "アヴァロ 経験値", "Avallo EXP", 0x81C45, 1, longArrayOf(50000, 200000, 999999)),
                ModifierPreset("阿瓦罗 最大HP", "アヴァロ 最大HP", "Avallo Max HP", 0x81FDD, 1, longArrayOf(500, 2000, 9999)),
                ModifierPreset("阿瓦罗 物理攻击", "アヴァロ 物理攻撃", "Avallo Phys ATK", 0x81FD6, 1, longArrayOf(200, 500, 999)),
                ModifierPreset("菲娅 等级", "フィア Lv", "Fia Level", 0x81BE2, 1, longArrayOf(30, 60, 99))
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
            hasOnlineChinesePack = true,
            hasChinese = true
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
            hasChinese = false,
            modifierPresets = listOf(
                ModifierPreset("斯蒂娅 好感度", "スティア 好感度", "Stia Affection", 0x1030, 1, longArrayOf(10, 50, 99)),
                ModifierPreset("莉诺 好感度", "リノ 好感度", "Lino Affection", 0x1031, 1, longArrayOf(10, 50, 99)),
                ModifierPreset("萨菲娜 好感度", "サフィーヌ 好感度", "Saphine Affection", 0x1034, 1, longArrayOf(10, 50, 99)),
                ModifierPreset("梅莉卡 好感度", "メリーカ 好感度", "Merika Affection", 0x1037, 1, longArrayOf(10, 50, 99)),
                ModifierPreset("拉妮 好感度", "ラーニ 好感度", "Rani Affection", 0x103A, 1, longArrayOf(10, 50, 99)),
                ModifierPreset("乌尔莉凯 好感度", "ウルリケ 好感度", "Ulrike Affection", 0x103B, 1, longArrayOf(10, 50, 99))
            )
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
            hasChinese = true,
            modifierPresets = listOf(
                ModifierPreset("所持金 (布罗尔)", "所持金 (ブロール)", "Gold (Brol)", 0x5F3D2, 1, longArrayOf(50000, 200000, 999999)),
                ModifierPreset("菲诺 等级", "フィーノ Lv", "Fino Level", 0x5F4D4, 1, longArrayOf(30, 60, 99)),
                ModifierPreset("菲诺 经验值", "フィーノ 経験値", "Fino EXP", 0x5F3D8, 1, longArrayOf(50000, 200000, 999999)),
                ModifierPreset("菲诺 最大HP (×10)", "フィーノ 最大HP (×10)", "Fino Max HP (x10)", 0x5F4E0, 10, longArrayOf(5000, 20000, 99990)),
                ModifierPreset("菲诺 最大MP (×10)", "フィーノ 最大MP (×10)", "Fino Max MP (x10)", 0x5F4EC, 10, longArrayOf(1000, 5000, 9990)),
                ModifierPreset("菲诺 最大SP (×10)", "フィーノ 最大SP (×10)", "Fino Max SP (x10)", 0x5F4F8, 10, longArrayOf(1000, 5000, 9990)),
                ModifierPreset("菲诺 物理攻击 (×10)", "フィーノ 物理攻撃 (×10)", "Fino Phys ATK (x10)", 0x5F501, 10, longArrayOf(2000, 5000, 9990)),
                ModifierPreset("菲诺 物理防御 (×10)", "フィーノ 物理防御 (×10)", "Fino Phys DEF (x10)", 0x5F519, 10, longArrayOf(2000, 5000, 9990)),
                ModifierPreset("塞菲莉亚 等级", "セフィリア Lv", "Sefiria Level", 0x5F4D5, 1, longArrayOf(30, 60, 99))
            )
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
            hasChinese = false,
            modifierPresets = listOf(
                ModifierPreset("红莲之光彩 (1-20)", "紅蓮の光彩 (1-20)", "Crimson Radiance (1-20)", 0xB4D, 1, longArrayOf(10, 15, 20)),
                ModifierPreset("翡翠之光彩 (1-20)", "翡翠の光彩 (1-20)", "Jade Radiance (1-20)", 0xB4E, 1, longArrayOf(10, 15, 20)),
                ModifierPreset("紺碧之光彩 (1-20)", "紺碧の光彩 (1-20)", "Azure Radiance (1-20)", 0xB4F, 1, longArrayOf(10, 15, 20))
            )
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
            hasChinese = true,
            modifierPresets = listOf(
                ModifierPreset("自国军资金 (势力1)", "自国軍資金 (勢力1)", "Nation 1 Funds", 0xD097, 1, longArrayOf(50000, 200000, 999999)),
                ModifierPreset("自国魔力 (势力1)", "自国魔力 (勢力1)", "Nation 1 Mana", 0xD127, 1, longArrayOf(5000, 20000, 99999)),
                ModifierPreset("自国支配力 (势力1)", "自国支配力 (勢力1)", "Nation 1 Dominion", 0xD0A9, 1, longArrayOf(500, 2000, 9999)),
                ModifierPreset("自国总人口 (势力1)", "自国総人口 (勢力1)", "Nation 1 Population", 0xD0CD, 1, longArrayOf(50000, 200000, 999999)),
                ModifierPreset("自国总收入 (势力1)", "自国総収入 (勢力1)", "Nation 1 Income", 0xD0DF, 1, longArrayOf(10000, 50000, 200000)),
                ModifierPreset("经过周数 (0起)", "経過週数 (0起算)", "Elapsed Weeks (0-based)", 0xDA8, 1, longArrayOf(0, 10, 50))
            )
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
            hasChinese = true,
            modifierPresets = listOf(
                ModifierPreset("自军资金 (第一势力)", "自軍資金 (第一勢力)", "Faction 1 Funds", 0x4204, 1, longArrayOf(50000, 200000, 999999)),
                ModifierPreset("旗舰 耐久力", "旗艦 耐久力", "Flagship Durability", 0x3C83, 1, longArrayOf(500, 2000, 9999)),
                ModifierPreset("旗舰 对空炮击", "旗艦 対空砲撃", "Flagship Anti-Air ATK", 0x3C87, 1, longArrayOf(100, 300, 999)),
                ModifierPreset("旗舰 水平炮击", "旗艦 水平砲撃", "Flagship Horizontal ATK", 0x3C8B, 1, longArrayOf(100, 300, 999)),
                ModifierPreset("旗舰 对地炮击", "旗艦 対地砲撃", "Flagship Anti-Ground ATK", 0x3C8F, 1, longArrayOf(100, 300, 999)),
                ModifierPreset("旗舰 水平装甲", "旗艦 水平装甲", "Flagship Horizontal DEF", 0x3C9F, 1, longArrayOf(100, 300, 999)),
                ModifierPreset("旗舰 加护", "旗艦 加護", "Flagship Blessing", 0x3CA7, 1, longArrayOf(100, 300, 999))
            )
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
            hasChinese = false,
            modifierPresets = listOf(
                ModifierPreset("军资金 (迪尔)", "軍資金 (ディル)", "Military Funds (Dil)", 0x1E9FA, 1, longArrayOf(100000, 1000000, 9999999)),
                ModifierPreset("经过周数 (0起)", "経過週数 (0起算)", "Elapsed Weeks (0-based)", 0x4455, 1, longArrayOf(0, 10, 50)),
                ModifierPreset("制压等级", "制圧レベル", "Domination Level", 0x75B, 1, longArrayOf(1, 3, 5)),
                ModifierPreset("李维 等级", "リウイ Lv", "Liwei Level", 0x1EA87, 1, longArrayOf(30, 60, 99)),
                ModifierPreset("李维 经验值", "リウイ 経験値", "Liwei EXP", 0x1EAEB, 1, longArrayOf(50000, 200000, 999999)),
                ModifierPreset("李维 最大HP", "リウイ 最大HP", "Liwei Max HP", 0x1EBB3, 1, longArrayOf(200, 500, 999)),
                ModifierPreset("李维 最大MP", "リウイ 最大MP", "Liwei Max MP", 0x1EC7B, 1, longArrayOf(100, 300, 999)),
                ModifierPreset("李维 攻击力 (×100)", "リウイ 攻撃力 (×100)", "Liwei ATK (x100)", 0x1EDA7, 100, longArrayOf(10000, 30000, 99900)),
                ModifierPreset("李维 防御力 (×100)", "リウイ 防御力 (×100)", "Liwei DEF (x100)", 0x1EE0B, 100, longArrayOf(10000, 30000, 99900))
            )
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
            hasChinese = true,
            modifierPresets = listOf(
                ModifierPreset("所持金", "所持金", "Gold", 0x1F530, 1, longArrayOf(50000, 200000, 999999)),
                ModifierPreset("赛利卡 经验值", "セリカ 経験値", "Celica EXP", 0x1F761, 1, longArrayOf(50000, 200000, 999999)),
                ModifierPreset("赛利卡 筋力 (STR)", "セリカ 筋力 (STR)", "Celica STR", 0x1F56D, 1, longArrayOf(200, 500, 999)),
                ModifierPreset("赛利卡 体力 (VIT)", "セリカ 体力 (VIT)", "Celica VIT", 0x1F581, 1, longArrayOf(200, 500, 999)),
                ModifierPreset("赛利卡 俊敏 (AGI)", "セリカ 俊敏 (AGI)", "Celica AGI", 0x1F595, 1, longArrayOf(200, 500, 999)),
                ModifierPreset("赛利卡 器用 (DEX)", "セリカ 器用 (DEX)", "Celica DEX", 0x1F5A9, 1, longArrayOf(200, 500, 999)),
                ModifierPreset("赛利卡 魔力 (MAG)", "セリカ 魔力 (MAG)", "Celica MAG", 0x1F5BD, 1, longArrayOf(200, 500, 999)),
                ModifierPreset("赛利卡 精神 (MND)", "セリカ 精神 (MND)", "Celica MND", 0x1F5D1, 1, longArrayOf(200, 500, 999))
            )
        )
    )

    private val byId = GAMES.associateBy { it.id }

    fun findById(id: String?): GameDescriptor? = if (id.isNullOrBlank()) null else byId[id]

    fun isBuiltInGameId(id: String?): Boolean = findById(id) != null

    fun hasChineseTranslation(context: Context, game: InstalledGame): Boolean {
        return if (game.isInstalled) {
            val cp = game.effectiveCodePage(context)
            game.hasMaiPatch || cp == 936 || (cp == 0 && game.hasChinesePatchHint)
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
        revMatches.firstOrNull {
            normTitle.equals(it.titleZh, ignoreCase = true)
        }?.let { return it }
        revMatches.sortedByDescending { it.titleZh.length }.firstOrNull {
            normTitle.contains(it.titleZh, ignoreCase = true)
        }?.let { return it }
        return revMatches.singleOrNull()
    }

    /** Shows the standard local-game import chooser for an archive/image or a folder (AliceHub style). */
    fun showLocalGameImportDialog(
        activity: Activity,
        titleRes: Int,
        archiveReqCode: Int,
        dirReqCode: Int,
        accentColor: Int
    ): AlertDialog {
        val options = arrayOf(
            activity.getString(R.string.import_option_archive),
            activity.getString(R.string.import_option_folder)
        )
        val dlg = AlertDialog.Builder(activity)
            .setTitle(titleRes)
            .setItems(options) { _, which ->
                when (which) {
                    0 -> {
                        val intent = Intent(Intent.ACTION_OPEN_DOCUMENT).apply {
                            addCategory(Intent.CATEGORY_OPENABLE)
                            type = "*/*"
                            addFlags(Intent.FLAG_GRANT_READ_URI_PERMISSION)
                        }
                        try {
                            @Suppress("DEPRECATION")
                            activity.startActivityForResult(intent, archiveReqCode)
                        } catch (_: ActivityNotFoundException) {
                            Toast.makeText(activity, R.string.picker_unavailable, Toast.LENGTH_SHORT).show()
                        }
                    }
                    1 -> {
                        val intent = Intent(Intent.ACTION_OPEN_DOCUMENT_TREE).apply {
                            addFlags(Intent.FLAG_GRANT_READ_URI_PERMISSION)
                        }
                        try {
                            @Suppress("DEPRECATION")
                            activity.startActivityForResult(intent, dirReqCode)
                        } catch (_: ActivityNotFoundException) {
                            Toast.makeText(activity, R.string.picker_unavailable, Toast.LENGTH_SHORT).show()
                        }
                    }
                }
            }
            .setNegativeButton(R.string.cancel, null)
            .show()
        UiKit.tintAlertDialog(dlg, accentColor)
        return dlg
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

    fun killGameProcess(context: Context): Boolean {
        return try {
            val am = context.getSystemService(Context.ACTIVITY_SERVICE) as? ActivityManager ?: return false
            val target = "${context.packageName}:game"
            val myPid = android.os.Process.myPid()
            var killed = false
            am.runningAppProcesses?.forEach { proc ->
                if (proc.processName == target && proc.pid != myPid) {
                    android.os.Process.killProcess(proc.pid)
                    killed = true
                }
            }
            killed
        } catch (_: Throwable) {
            false
        }
    }
}
