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

enum class EngineSeries(val badgeLabel: String) {
    SYS3("SYS3"),
    SYS4("SYS4"),
    SYS5("SYS5")
}

enum class LauncherHomeFilter(val key: String) {
    ALL("all"),
    FAVORITES("favorites"),
    INSTALLED("installed"),
    SYS5("sys5"),
    SYS4("sys4"),
    SYS3("sys3");

    companion object {
        fun fromKey(raw: String?): LauncherHomeFilter =
            values().firstOrNull { it.key == raw } ?: ALL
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

    fun engineSeries(): EngineSeries? {
        val rev = catalogRevision.trim().uppercase(Locale.ROOT)
        val build = engineBuild.trim().uppercase(Locale.ROOT)
        return when {
            rev.startsWith("S5") || build.startsWith("AGE 5") || build.startsWith("SYS5") -> EngineSeries.SYS5
            rev.startsWith("S4") || build.startsWith("AGE 4") || build.startsWith("SYS4") -> EngineSeries.SYS4
            rev.startsWith("S3") || build.startsWith("AGE 3") || build.startsWith("SYS3") -> EngineSeries.SYS3
            else -> null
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
                ModifierPreset("赛利卡 经验值", "セリカ 経験値", "Celica EXP", 0x8B363, 1, longArrayOf(50000, 500000, 999999)),
                ModifierPreset("赛利卡 等级", "セリカ Lv", "Celica Level", 0x8B2FF, 1, longArrayOf(30, 60, 99)),
                ModifierPreset("赛利卡 最大HP (×100)", "セリカ 最大HP (×100)", "Celica Max HP (x100)", 0x8B48F, 100, longArrayOf(50000, 200000, 999900)),
                ModifierPreset("赛利卡 最大MP (×100)", "セリカ 最大MP (×100)", "Celica Max MP (x100)", 0x8B557, 100, longArrayOf(50000, 200000, 999900)),
                ModifierPreset("赛利卡 最大TP (×100)", "セリカ 最大TP (×100)", "Celica Max TP (x100)", 0x8B61F, 100, longArrayOf(20000, 100000, 999900)),
                ModifierPreset("赛利卡 攻击力 (×100)", "セリカ 攻撃力 (×100)", "Celica ATK (x100)", 0x8B683, 100, longArrayOf(20000, 50000, 99900)),
                ModifierPreset("赛利卡 防御力 (×100)", "セリカ 防御力 (×100)", "Celica DEF (x100)", 0x8B6E7, 100, longArrayOf(20000, 50000, 99900)),
                ModifierPreset("赛利卡 魔法攻击 (×100)", "セリカ 魔法攻撃 (×100)", "Celica MATK (x100)", 0x8B74B, 100, longArrayOf(20000, 50000, 99900)),
                ModifierPreset("赛利卡 魔法防御 (×100)", "セリカ 魔法防御 (×100)", "Celica MDEF (x100)", 0x8B7AF, 100, longArrayOf(20000, 50000, 99900)),
                ModifierPreset("赛利卡 攻击次数 (×100)", "セリカ 攻撃回数 (×100)", "Celica Attack Count (x100)", 0x8B813, 100, longArrayOf(5000, 15000, 50000)),
                ModifierPreset("赛利卡 物理速度 (×100)", "セリカ 物理速度 (×100)", "Celica Phys Speed (x100)", 0x8B9A3, 100, longArrayOf(10000, 30000, 99900)),
                ModifierPreset("赛利卡 魔法速度 (×100)", "セリカ 魔法速度 (×100)", "Celica Mag Speed (x100)", 0x8BA07, 100, longArrayOf(10000, 30000, 99900)),
                ModifierPreset("赛利卡 幸运 (×100)", "セリカ 幸運 (×100)", "Celica Luck (x100)", 0x8BA6B, 100, longArrayOf(10000, 30000, 99900)),
                ModifierPreset("赛提亚 等级", "サティア Lv", "Satia Level", 0x8B300, 1, longArrayOf(30, 60, 99)),
                ModifierPreset("赛提亚 最大HP (×100)", "サティア 最大HP (×100)", "Satia Max HP (x100)", 0x8B490, 100, longArrayOf(50000, 200000, 999900)),
                ModifierPreset("赛提亚 魔法攻击 (×100)", "サティア 魔法攻撃 (×100)", "Satia MATK (x100)", 0x8B74C, 100, longArrayOf(20000, 50000, 99900)),
                ModifierPreset("海谢拉 等级", "ハイシェラ Lv", "Haishela Level", 0x8B307, 1, longArrayOf(30, 60, 99)),
                ModifierPreset("海谢拉 攻击力 (×100)", "ハイシェラ 攻撃力 (×100)", "Haishela ATK (x100)", 0x8B68B, 100, longArrayOf(20000, 50000, 99900)),
                ModifierPreset("海谢拉 魔法攻击 (×100)", "ハイシェラ 魔法攻撃 (×100)", "Haishela MATK (x100)", 0x8B753, 100, longArrayOf(20000, 50000, 99900))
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
                ModifierPreset("赛利卡 经验值", "セリカ 経験値", "Celica EXP", 0x119747, 1, longArrayOf(50000, 500000, 999999)),
                ModifierPreset("李维 经验值", "リウイ 経験値", "Liwei EXP", 0x119751, 1, longArrayOf(50000, 500000, 999999)),
                ModifierPreset("赛利卡 等级", "セリカ Lv", "Celica Level", 0x1196E3, 1, longArrayOf(50, 150, 350)),
                ModifierPreset("李维 等级", "リウイ Lv", "Liwei Level", 0x1196ED, 1, longArrayOf(50, 150, 350)),
                ModifierPreset("赛利卡 最大HP (×100)", "セリカ 最大HP (×100)", "Celica Max HP (x100)", 0x119873, 100, longArrayOf(50000, 200000, 999900)),
                ModifierPreset("赛利卡 最大MP (×100)", "セリカ 最大MP (×100)", "Celica Max MP (x100)", 0x11993B, 100, longArrayOf(50000, 200000, 999900)),
                ModifierPreset("赛利卡 攻击力 (×100)", "セリカ 攻撃力 (×100)", "Celica ATK (x100)", 0x119A67, 100, longArrayOf(20000, 50000, 99900)),
                ModifierPreset("赛利卡 防御力 (×100)", "セリカ 防御力 (×100)", "Celica DEF (x100)", 0x119ACB, 100, longArrayOf(20000, 50000, 99900)),
                ModifierPreset("赛利卡 魔法攻击 (×100)", "セリカ 魔法攻撃 (×100)", "Celica MATK (x100)", 0x119B2F, 100, longArrayOf(20000, 50000, 99900)),
                ModifierPreset("赛利卡 魔法防御 (×100)", "セリカ 魔法防御 (×100)", "Celica MDEF (x100)", 0x119B93, 100, longArrayOf(20000, 50000, 99900)),
                ModifierPreset("赛利卡 物理速度 (×100)", "セリカ 物理速度 (×100)", "Celica Phys Speed (x100)", 0x119D87, 100, longArrayOf(20000, 50000, 99900)),
                ModifierPreset("李维 最大HP (×100)", "リウイ 最大HP (×100)", "Liwei Max HP (x100)", 0x11987D, 100, longArrayOf(50000, 200000, 999900)),
                ModifierPreset("李维 最大MP (×100)", "リウイ 最大MP (×100)", "Liwei Max MP (x100)", 0x119945, 100, longArrayOf(50000, 200000, 999900)),
                ModifierPreset("李维 攻击力 (×100)", "リウイ 攻撃力 (×100)", "Liwei ATK (x100)", 0x119A71, 100, longArrayOf(20000, 50000, 99900)),
                ModifierPreset("李维 防御力 (×100)", "リウイ 防御力 (×100)", "Liwei DEF (x100)", 0x119AD5, 100, longArrayOf(20000, 50000, 99900)),
                ModifierPreset("李维 魔法攻击 (×100)", "リウイ 魔法攻撃 (×100)", "Liwei MATK (x100)", 0x119B39, 100, longArrayOf(20000, 50000, 99900)),
                ModifierPreset("李维 魔法防御 (×100)", "リウイ 魔法防御 (×100)", "Liwei MDEF (x100)", 0x119B9D, 100, longArrayOf(20000, 50000, 99900)),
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
                ModifierPreset("基础最大精气 (永久)", "基本最大精気 (永続)", "Base Max Spirit (Perm)", 0x6719, 1, longArrayOf(300, 600, 999)),
                ModifierPreset("当前精气", "現在精気", "Current Spirit", 0x20530, 1, longArrayOf(200, 500, 999)),
                ModifierPreset("最大精气上限 (本关)", "最大精気 (ステージ)", "Max Spirit (Stage)", 0x20534, 1, longArrayOf(200, 500, 999)),
                ModifierPreset("炼金设施等级 (0-6)", "錬金Lv (0-6)", "Alchemy Level (0-6)", 0x671D, 1, longArrayOf(2, 4, 6)),
                ModifierPreset("艾米尔 等级", "エミル Lv", "Emil Level", 0x6931, 1, longArrayOf(30, 60, 99)),
                ModifierPreset("艾米尔 经验值 (0-99)", "エミル 経験値 (0-99)", "Emil EXP (0-99)", 0x6995, 1, longArrayOf(50, 90, 99)),
                ModifierPreset("艾米尔 最大HP", "エミル 最大HP", "Emil Max HP", 0x6A11, 1, longArrayOf(300, 600, 999)),
                ModifierPreset("艾米尔 物理攻击", "エミル 物理攻撃", "Emil Phys ATK", 0x6A08, 1, longArrayOf(100, 150, 199)),
                ModifierPreset("艾米尔 物理防御", "エミル 物理防御", "Emil Phys DEF", 0x6A09, 1, longArrayOf(100, 150, 199)),
                ModifierPreset("艾米尔 魔法攻击", "エミル 魔法攻撃", "Emil Mag ATK", 0x6A0A, 1, longArrayOf(100, 150, 199)),
                ModifierPreset("艾米尔 魔法防御", "エミル 魔法防御", "Emil Mag DEF", 0x6A0B, 1, longArrayOf(100, 150, 199)),
                ModifierPreset("艾米尔 速度", "エミル 速度", "Emil Speed", 0x6A0C, 1, longArrayOf(100, 150, 199)),
                ModifierPreset("艾米尔 捕获力", "エミル 捕獲力", "Emil Capture Power", 0x6A0F, 1, longArrayOf(100, 150, 199)),
                ModifierPreset("艾米尔 移动力", "エミル 移動力", "Emil Move", 0x6A10, 1, longArrayOf(6, 10, 15)),
                ModifierPreset("莉莉(幼少) 等级", "リリィ(幼少) Lv", "Lily (Child) Level", 0x6932, 1, longArrayOf(30, 60, 99)),
                ModifierPreset("希尔菲努 等级", "シルフィーヌ Lv", "Sylphine Level", 0x6935, 1, longArrayOf(30, 60, 99)),
                ModifierPreset("希尔菲努 物理攻击", "シルフィーヌ 物理攻撃", "Sylphine Phys ATK", 0x6A40, 1, longArrayOf(100, 150, 199)),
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
                ModifierPreset("工匠等级 (0-10)", "工房ランク (0-10)", "Craftsman Rank (0-10)", 0x7EA49, 1, longArrayOf(3, 6, 10)),
                ModifierPreset("合成等级 (最高6)", "合成ランク (最大6)", "Alchemy Rank (Max 6)", 0x7EA4A, 1, longArrayOf(3, 5, 6)),
                ModifierPreset("远征经过日数", "遠征経過日数", "Expedition Days", 0x3697, 1, longArrayOf(0, 1, 10)),
                ModifierPreset("威尔 等级", "ウィル Lv", "Wil Level", 0x6432E, 1, longArrayOf(30, 60, 99)),
                ModifierPreset("威尔 经验值 (0-99)", "ウィル 経験値 (0-99)", "Wil EXP (0-99)", 0x64392, 1, longArrayOf(50, 90, 99)),
                ModifierPreset("威尔 最大HP", "ウィル 最大HP", "Wil Max HP", 0x6472D, 1, longArrayOf(200, 350, 500)),
                ModifierPreset("威尔 最大SP", "ウィル 最大SP", "Wil Max SP", 0x6472E, 1, longArrayOf(50, 80, 100)),
                ModifierPreset("威尔 物理攻击", "ウィル 物理攻撃", "Wil Phys ATK", 0x64725, 1, longArrayOf(100, 150, 200)),
                ModifierPreset("威尔 物理防御", "ウィル 物理防御", "Wil Phys DEF", 0x64726, 1, longArrayOf(100, 150, 200)),
                ModifierPreset("威尔 魔法攻击", "ウィル 魔法攻撃", "Wil Mag ATK", 0x64727, 1, longArrayOf(100, 150, 200)),
                ModifierPreset("威尔 魔法防御", "ウィル 魔法防御", "Wil Mag DEF", 0x64728, 1, longArrayOf(100, 150, 200)),
                ModifierPreset("威尔 敏捷", "ウィル 敏捷", "Wil AGI", 0x64729, 1, longArrayOf(100, 150, 200)),
                ModifierPreset("威尔 移动力", "ウィル 移動力", "Wil Move", 0x6472B, 1, longArrayOf(6, 10, 15)),
                ModifierPreset("尤艾拉 等级", "ユエラ Lv", "Yuela Level", 0x6432F, 1, longArrayOf(30, 60, 99)),
                ModifierPreset("尤艾拉 物理攻击", "ユエラ 物理攻撃", "Yuela Phys ATK", 0x64733, 1, longArrayOf(100, 150, 200)),
                ModifierPreset("艾米莉塔 魔法攻击", "エミリッタ 魔法攻撃", "Emelita Mag ATK", 0x64743, 1, longArrayOf(100, 150, 200)),
                ModifierPreset("赛拉维 魔法攻击", "セラヴァルウィ 魔法攻撃", "Serawi Mag ATK", 0x64751, 1, longArrayOf(100, 150, 200))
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
                ModifierPreset("所持BP (商店货币)", "所持BP", "BP (Shop Currency)", 0x3AD7, 1, longArrayOf(10000, 50000, 99999)),
                ModifierPreset("实绩点数 (决定Rank)", "実績ポイント", "Achievement Points", 0x3AD8, 1, longArrayOf(10000, 50000, 99999)),
                ModifierPreset("玩家等级 (Rank)", "ランク", "Player Rank", 0x3AD9, 1, longArrayOf(30, 60, 99)),
                ModifierPreset("我方领袖当前LP (战斗中)", "味方リーダーLP (戦闘中)", "Battle Player LP", 0x4528D1, 1, longArrayOf(100, 500, 999)),
                ModifierPreset("敌方领袖当前LP (战斗中)", "敵リーダーLP (戦闘中)", "Battle Enemy LP", 0x4528F9, 1, longArrayOf(1, 10, 50)),
                ModifierPreset("我方领袖攻击力 (战斗中)", "味方リーダー攻撃 (戦闘中)", "Battle Leader ATK", 0x45CE25, 1, longArrayOf(50, 200, 999)),
                ModifierPreset("我方领袖支配力 (战斗中, 0-9)", "味方リーダー支配力 (0-9)", "Battle Leader Control (0-9)", 0x45CEC5, 1, longArrayOf(5, 8, 9)),
                ModifierPreset("我方奥义槽 (战斗中, 0-100)", "味方奥義ゲージ (戦闘中)", "Battle Ultimate Gauge (0-100)", 0x46892F, 1, longArrayOf(50, 80, 100)),
                ModifierPreset("常驻奥义槽 (开战初始, 0-100)", "持越奥義ゲージ (0-100)", "Saved Ultimate Gauge (0-100)", 0x97AF, 1, longArrayOf(50, 80, 100)),
                ModifierPreset("秀哉 等级", "秀哉 Lv", "Shuya Level", 0x3BA9, 1, longArrayOf(9, 20, 35)),
                ModifierPreset("秀哉 经验值", "秀哉 経験値", "Shuya EXP", 0x3C0D, 1, longArrayOf(1000, 5000, 9999)),
                ModifierPreset("秀哉 奥义等级 (1-9)", "秀哉 奥義Lv (1-9)", "Shuya Ultimate Lv (1-9)", 0x3C71, 1, longArrayOf(3, 6, 9)),
                ModifierPreset("美来 等级", "美來 Lv", "Mirai Level", 0x3BAA, 1, longArrayOf(9, 20, 35)),
                ModifierPreset("美来 经验值", "美來 経験値", "Mirai EXP", 0x3C0E, 1, longArrayOf(1000, 5000, 9999)),
                ModifierPreset("美来 奥义等级 (1-9)", "美來 奥義Lv (1-9)", "Mirai Ultimate Lv (1-9)", 0x3C72, 1, longArrayOf(3, 6, 9)),
                ModifierPreset("杏里咲 等级", "杏里咲 Lv", "Anrisa Level", 0x3BAB, 1, longArrayOf(9, 20, 35)),
                ModifierPreset("杏里咲 奥义等级 (1-9)", "杏里咲 奥義Lv (1-9)", "Anrisa Ultimate Lv (1-9)", 0x3C73, 1, longArrayOf(3, 6, 9)),
                ModifierPreset("夏妮露 等级", "シャネル Lv", "Chanel Level", 0x3BAC, 1, longArrayOf(9, 20, 35)),
                ModifierPreset("圆香 等级", "まどか Lv", "Madoka Level", 0x3BAD, 1, longArrayOf(9, 20, 35)),
                ModifierPreset("沙夜音 等级", "沙夜音 Lv", "Sayone Level", 0x3BB0, 1, longArrayOf(9, 20, 35)),
                ModifierPreset("梅西夏 等级", "メヒーシャ Lv", "Mehisha Level", 0x3BDC, 1, longArrayOf(9, 20, 35)),
                ModifierPreset("莉塔娜 等级", "リターナ Lv", "Ritana Level", 0x3BE7, 1, longArrayOf(9, 20, 35)),
                ModifierPreset("当前天数", "経過日数", "Current Day", 0x987B, 1, longArrayOf(1, 10, 30)),
                ModifierPreset("当前时段 (0朝-4深夜)", "時間帯 (0朝-4深夜)", "Time of Day (0-4)", 0x987C, 1, longArrayOf(0, 1, 3))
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
                ModifierPreset("魔术研究值 (势力1, 0-1000)", "魔術研究値 (勢力1)", "Nation 1 Magic Tech", 0x1717C, 1, longArrayOf(300, 600, 1000)),
                ModifierPreset("兵器研究值 (势力1, 0-1000)", "兵器研究値 (勢力1)", "Nation 1 Weapon Tech", 0x1717D, 1, longArrayOf(300, 600, 1000)),
                ModifierPreset("当前周数 / 回合", "現在ターン(週)", "Current Week", 0x170A4, 1, longArrayOf(1, 10, 50)),
                ModifierPreset("战斗剩余时间 (×1000)", "戦闘残り時間 (×1000)", "Battle Time Left (x1000)", 0xC07F, 1000, longArrayOf(100000, 300000, 999000)),
                ModifierPreset("维斯海特 等级", "ヴァイスハイト Lv", "Weissheit Level", 0xF46C, 1, longArrayOf(20, 50, 99)),
                ModifierPreset("维斯海特 经验值 (0-99)", "ヴァイスハイト 経験値", "Weissheit EXP (0-99)", 0xF854, 1, longArrayOf(50, 90, 99)),
                ModifierPreset("维斯海特 支配力 (0-1000)", "ヴァイスハイト 支配力", "Weissheit Dominion", 0x1002E, 1, longArrayOf(300, 600, 1000)),
                ModifierPreset("维斯海特 最大HP (0-1000)", "ヴァイスハイト HP", "Weissheit HP", 0x1002F, 1, longArrayOf(300, 600, 1000)),
                ModifierPreset("维斯海特 物理攻击 (0-100)", "ヴァイスハイト 物理攻撃", "Weissheit Phys ATK", 0x10030, 1, longArrayOf(50, 80, 100)),
                ModifierPreset("维斯海特 物理防御 (0-100)", "ヴァイスハイト 物理防御", "Weissheit Phys DEF", 0x10031, 1, longArrayOf(50, 80, 100)),
                ModifierPreset("维斯海特 魔法攻击 (0-100)", "ヴァイスハイト 魔法攻撃", "Weissheit Mag ATK", 0x10032, 1, longArrayOf(50, 80, 100)),
                ModifierPreset("维斯海特 魔法防御 (0-100)", "ヴァイスハイト 魔法防御", "Weissheit Mag DEF", 0x10033, 1, longArrayOf(50, 80, 100)),
                ModifierPreset("维斯海特 移动速度 (0-100)", "ヴァイスハイト 移動速度", "Weissheit Move SPD", 0x10034, 1, longArrayOf(50, 80, 100)),
                ModifierPreset("维斯海特 物理速度 (0-100)", "ヴァイスハイト 物理速度", "Weissheit Phys SPD", 0x10035, 1, longArrayOf(50, 80, 100)),
                ModifierPreset("维斯海特 魔法速度 (0-100)", "ヴァイスハイト 魔法速度", "Weissheit Mag SPD", 0x10036, 1, longArrayOf(50, 80, 100)),
                ModifierPreset("维斯海特 政治力 (0-100)", "ヴァイスハイト 政治", "Weissheit Politics", 0x10038, 1, longArrayOf(50, 80, 100)),
                ModifierPreset("莉赛露 等级", "リセル Lv", "Risell Level", 0xF46D, 1, longArrayOf(20, 50, 99)),
                ModifierPreset("莉赛露 物理攻击 (0-100)", "リセル 物理攻撃", "Risell Phys ATK", 0x1003B, 1, longArrayOf(50, 80, 100)),
                ModifierPreset("阿尔 等级", "アル Lv", "Al Level", 0xF46E, 1, longArrayOf(20, 50, 99)),
                ModifierPreset("阿尔 魔法攻击 (0-100)", "アル 魔法攻撃", "Al Mag ATK", 0x10048, 1, longArrayOf(50, 80, 100))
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
                ModifierPreset("女神化槽 (0-1000)", "女神化ゲージ (0-1000)", "Goddess Gauge (0-1000)", 0x7250, 1, longArrayOf(200, 600, 1000)),
                ModifierPreset("女神化槽上限 (5格=1000)", "女神化ゲージ上限", "Max Goddess Gauge", 0x7251, 1, longArrayOf(600, 800, 1000)),
                ModifierPreset("修莉 疲劳度 (0=可调整女神槽)", "シュリ 疲労度", "Shuri Fatigue", 0x7253, 1, longArrayOf(0, 3, 10)),
                ModifierPreset("赛利卡 等级", "セリカ Lv", "Celica Level", 0x20791, 1, longArrayOf(30, 60, 99)),
                ModifierPreset("赛利卡 经验值", "セリカ 経験値", "Celica EXP", 0x207F5, 1, longArrayOf(50000, 200000, 999999)),
                ModifierPreset("赛利卡 当前HP (即时生效)", "セリカ 現在HP", "Celica Current HP", 0x20921, 1, longArrayOf(999, 5000, 9999)),
                ModifierPreset("赛利卡 当前MP (即时生效)", "セリカ 現在MP", "Celica Current MP", 0x209E9, 1, longArrayOf(200, 500, 999)),
                ModifierPreset("赛利卡 当前TP (即时生效)", "セリカ 現在TP", "Celica Current TP", 0x20AB1, 1, longArrayOf(200, 500, 999)),
                ModifierPreset("赛利卡 永久HP加成 (换装同步)", "セリカ 最大HP補正", "Celica HP Bonus", 0x20C52, 1, longArrayOf(500, 2000, 9999)),
                ModifierPreset("赛利卡 永久MP加成 (上限999)", "セリカ 最大MP補正", "Celica MP Bonus", 0x20C53, 1, longArrayOf(200, 500, 999)),
                ModifierPreset("赛利卡 永久TP加成 (上限999)", "セリカ 最大TP補正", "Celica TP Bonus", 0x20C54, 1, longArrayOf(200, 500, 999)),
                ModifierPreset("赛利卡 永久物攻加成", "セリカ 物攻補正", "Celica Phys ATK Bonus", 0x20C55, 1, longArrayOf(200, 500, 999)),
                ModifierPreset("赛利卡 永久物防加成", "セリカ 物防補正", "Celica Phys DEF Bonus", 0x20C56, 1, longArrayOf(200, 500, 999)),
                ModifierPreset("赛利卡 永久魔攻加成", "セリカ 魔攻補正", "Celica Mag ATK Bonus", 0x20C59, 1, longArrayOf(200, 500, 999)),
                ModifierPreset("赛利卡 永久魔防加成", "セリカ 魔防補正", "Celica Mag DEF Bonus", 0x20C5A, 1, longArrayOf(200, 500, 999)),
                ModifierPreset("赛利卡 物理速度加成 (0-99)", "セリカ 物理速度補正", "Celica Phys SPD Bonus", 0x20C5D, 1, longArrayOf(30, 60, 99)),
                ModifierPreset("赛利卡 精神速度加成 (0-99)", "セリカ 精神速度補正", "Celica Mental SPD Bonus", 0x20C5E, 1, longArrayOf(30, 60, 99)),
                ModifierPreset("赛利卡 凭依容量加成", "セリカ 憑依容量補正", "Celica Possession Cap Bonus", 0x20C60, 1, longArrayOf(50, 200, 999)),
                ModifierPreset("修莉 永久物攻加成", "シュリ 物攻補正", "Shuri Phys ATK Bonus", 0x20C79, 1, longArrayOf(200, 500, 999)),
                ModifierPreset("洛卡 永久物攻加成", "ロカ 物攻補正", "Roka Phys ATK Bonus", 0x20C9D, 1, longArrayOf(200, 500, 999)),
                ModifierPreset("商工会 势力点数 (0-40)", "商工会 勢力P (0-40)", "Guild Influence (0-40)", 0x4D2CD, 1, longArrayOf(10, 20, 40)),
                ModifierPreset("麝香商会 势力点数 (0-40)", "麝香商会 勢力P (0-40)", "Musk Influence (0-40)", 0x4D2CE, 1, longArrayOf(10, 20, 40))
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
                ModifierPreset("全员共有 武器强化点数 (0-999)", "武器強化ポイント (0-999)", "Shared Enhance Points", 0xA49AE, 1, longArrayOf(100, 500, 999)),
                ModifierPreset("我方战斗神力 (0-40)", "味方神力 (0-40)", "Battle Player God Power", 0x9A201, 1, longArrayOf(15, 30, 40)),
                ModifierPreset("我方战斗神力上限 (0-40)", "味方神力上限 (0-40)", "Battle God Power Cap", 0x9A206, 1, longArrayOf(20, 30, 40)),
                ModifierPreset("敌方战斗神力", "敵神力", "Battle Enemy God Power", 0x9A202, 1, longArrayOf(0, 5, 10)),
                ModifierPreset("战斗当前回合", "戦闘ターン", "Battle Turn", 0x96943, 1, longArrayOf(1, 5, 10)),
                ModifierPreset("游戏难度 (0简单/1普通/2困难)", "難易度 (0-2)", "Difficulty (0-2)", 0x4F40, 1, longArrayOf(0, 1, 2)),
                ModifierPreset("艾璐巴拉多 攻击盘面点", "エルバラード 攻撃盤面P", "Elbalado ATK Board Pts", 0xA4A7C, 1, longArrayOf(100, 500, 999)),
                ModifierPreset("艾璐巴拉多 魔力盘面点", "エルバラード 魔力盤面P", "Elbalado MAG Board Pts", 0xA4A7D, 1, longArrayOf(100, 500, 999)),
                ModifierPreset("艾璐巴拉多 命中盘面点", "エルバラード 命中盤面P", "Elbalado HIT Board Pts", 0xA4A7E, 1, longArrayOf(100, 500, 999)),
                ModifierPreset("艾璐巴拉多 回避盘面点", "エルバラード 回避盤面P", "Elbalado EVA Board Pts", 0xA4A7F, 1, longArrayOf(100, 500, 999)),
                ModifierPreset("艾璐巴拉多 锻炼HP", "エルバラード 鍛錬HP", "Elbalado Training HP", 0xA6DA3, 1, longArrayOf(200, 500, 999)),
                ModifierPreset("艾璐巴拉多 锻炼攻击 (×3)", "エルバラード 鍛錬攻撃 (×3)", "Elbalado Training ATK (x3)", 0xA6DA4, 3, longArrayOf(150, 450, 999)),
                ModifierPreset("艾璐巴拉多 锻炼魔力 (×3)", "エルバラード 鍛錬魔力 (×3)", "Elbalado Training MAG (x3)", 0xA6DA5, 3, longArrayOf(150, 450, 999)),
                ModifierPreset("艾璐巴拉多 击破数", "エルバラード 撃破数", "Elbalado Kill Count", 0xA6D3D, 1, longArrayOf(50, 200, 999)),
                ModifierPreset("拉维莉叶 攻击盘面点", "ラヴィリエ 攻撃盤面P", "Ravirier ATK Board Pts", 0xA4A80, 1, longArrayOf(100, 500, 999)),
                ModifierPreset("拉维莉叶 锻炼HP", "ラヴィリエ 鍛錬HP", "Ravirier Training HP", 0xA6DA6, 1, longArrayOf(200, 500, 999)),
                ModifierPreset("拉维莉叶 锻炼攻击 (×3)", "ラヴィリエ 鍛錬攻撃 (×3)", "Ravirier Training ATK (x3)", 0xA6DA7, 3, longArrayOf(150, 450, 999)),
                ModifierPreset("米丝特莉亚 攻击盘面点", "ミストリア 攻撃盤面P", "Mystria ATK Board Pts", 0xA4A84, 1, longArrayOf(100, 500, 999)),
                ModifierPreset("米丝特莉亚 魔力盘面点", "ミストリア 魔力盤面P", "Mystria MAG Board Pts", 0xA4A85, 1, longArrayOf(100, 500, 999)),
                ModifierPreset("米丝特莉亚 锻炼HP", "ミストリア 鍛錬HP", "Mystria Training HP", 0xA6DA9, 1, longArrayOf(200, 500, 999)),
                ModifierPreset("米丝特莉亚 锻炼魔力 (×3)", "ミストリア 鍛錬魔力 (×3)", "Mystria Training MAG (x3)", 0xA6DAB, 3, longArrayOf(150, 450, 999)),
                ModifierPreset("帕特拉 锻炼魔力 (×3)", "パトラ 鍛錬魔力 (×3)", "Patra Training MAG (x3)", 0xA6DCC, 3, longArrayOf(150, 450, 999))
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
                ModifierPreset("阿里茨 支配力 (0-999)", "アリツ 支配力 (0-999)", "Aritz Dominion (0-999)", 0x30BD55, 1, longArrayOf(300, 600, 999)),
                ModifierPreset("阿里茨 支配力上限 (0-999)", "アリツ 支配力上限", "Aritz Dominion Cap", 0x30BDB9, 1, longArrayOf(300, 600, 999)),
                ModifierPreset("阿里茨 势力等级 (1-10)", "アリツ 勢力ランク (1-10)", "Aritz Force Rank (1-10)", 0x1FF029, 1, longArrayOf(3, 6, 10)),
                ModifierPreset("阿里茨 最大军团数 (1-10)", "アリツ 最大軍団数", "Aritz Max Legions", 0x1FF3AD, 1, longArrayOf(6, 8, 10)),
                ModifierPreset("阿里茨 预备部队上限", "アリツ 予備部隊上限", "Aritz Max Reserve Units", 0x318555, 1, longArrayOf(40, 80, 150)),
                ModifierPreset("索妮娅 支配力 (势力2)", "ソーニャ 支配力 (勢力2)", "Sonia Dominion", 0x30BD56, 1, longArrayOf(300, 600, 999)),
                ModifierPreset("当前回合数 (0=第1回合)", "現在ターン数", "Map Turn", 0xB19F, 1, longArrayOf(0, 10, 50)),
                ModifierPreset("我方战斗魔力 (0-10)", "味方戦闘魔力 (0-10)", "Battle Player Magic (0-10)", 0x79E413, 1, longArrayOf(5, 8, 10)),
                ModifierPreset("我方战斗魔力上限 (1-10)", "味方魔力上限 (1-10)", "Battle Max Magic (1-10)", 0x79E410, 1, longArrayOf(6, 8, 10)),
                ModifierPreset("敌方战斗魔力", "敵戦闘魔力", "Battle Enemy Magic", 0x79E414, 1, longArrayOf(0, 2, 5)),
                ModifierPreset("我方炮击充填 (炮击战)", "味方砲撃充填 (砲撃戦)", "Naval Player Cannon Charge", 0x79F0D2, 1, longArrayOf(10000, 19900, 20000)),
                ModifierPreset("敌方炮击充填 (炮击战)", "敵砲撃充填 (砲撃戦)", "Naval Enemy Cannon Charge", 0x79F0D3, 1, longArrayOf(0, 5000, 10000)),
                ModifierPreset("我方1号部队攻击力 (战斗中)", "味方1番部隊攻撃 (戦闘中)", "Battle Unit 1 ATK", 0x7A0AE2, 1, longArrayOf(200, 500, 999)),
                ModifierPreset("我方1号部队防御力 (战斗中)", "味方1番部隊防御 (戦闘中)", "Battle Unit 1 DEF", 0x7A0AE3, 1, longArrayOf(200, 500, 999)),
                ModifierPreset("敌方1号部队当前HP (战斗中)", "敵1番部隊HP (戦闘中)", "Battle Enemy Unit 1 HP", 0x79F48B, 1, longArrayOf(1, 10, 100))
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
                ModifierPreset("阿瓦罗 最大HP", "アヴァロ 最大HP", "Avallo Max HP", 0x7294B, 1, longArrayOf(300, 600, 999)),
                ModifierPreset("阿瓦罗 最大SP", "アヴァロ 最大SP", "Avallo Max SP", 0x7294C, 1, longArrayOf(50, 100, 200)),
                ModifierPreset("阿瓦罗 物理攻击", "アヴァロ 物理攻撃", "Avallo Phys ATK", 0x72943, 1, longArrayOf(100, 150, 200)),
                ModifierPreset("阿瓦罗 物理防御", "アヴァロ 物理防御", "Avallo Phys DEF", 0x72944, 1, longArrayOf(100, 150, 200)),
                ModifierPreset("阿瓦罗 魔法攻击", "アヴァロ 魔法攻撃", "Avallo Mag ATK", 0x72945, 1, longArrayOf(100, 150, 200)),
                ModifierPreset("阿瓦罗 魔法防御", "アヴァロ 魔法防御", "Avallo Mag DEF", 0x72946, 1, longArrayOf(100, 150, 200)),
                ModifierPreset("阿瓦罗 敏捷", "アヴァロ 敏捷", "Avallo AGI", 0x72947, 1, longArrayOf(100, 150, 200)),
                ModifierPreset("阿瓦罗 移动力", "アヴァロ 移動力", "Avallo Move", 0x72949, 1, longArrayOf(6, 10, 15)),
                ModifierPreset("菲娅 等级", "フィア Lv", "Fia Level", 0x7254E, 1, longArrayOf(30, 60, 99)),
                ModifierPreset("菲娅 最大HP", "フィア 最大HP", "Fia Max HP", 0x72958, 1, longArrayOf(300, 600, 999)),
                ModifierPreset("菲娅 物理防御", "フィア 物理防御", "Fia Phys DEF", 0x72951, 1, longArrayOf(100, 150, 200)),
                ModifierPreset("菲娅 魔法攻击", "フィア 魔法攻撃", "Fia Mag ATK", 0x72952, 1, longArrayOf(100, 150, 200)),
                ModifierPreset("菲娅 魔法防御", "フィア 魔法防御", "Fia Mag DEF", 0x72953, 1, longArrayOf(100, 150, 200)),
                ModifierPreset("伊欧露 物理攻击", "イオル 物理攻撃", "Ior Phys ATK", 0x7295D, 1, longArrayOf(100, 150, 200)),
                ModifierPreset("米凯尤 魔法攻击", "ミケユ 魔法攻撃", "Mikeyu Mag ATK", 0x7296C, 1, longArrayOf(100, 150, 200))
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
                ModifierPreset("队伍当前HP", "パーティ現在HP", "Party Current HP", 0xE504D, 1, longArrayOf(1000, 3000, 9999)),
                ModifierPreset("队伍最大HP", "パーティ最大HP", "Party Max HP", 0xE504E, 1, longArrayOf(1000, 3000, 9999)),
                ModifierPreset("杰达尔 等级", "ジェダル Lv", "Jedal Level", 0x11DEE2, 1, longArrayOf(30, 50, 99)),
                ModifierPreset("杰达尔 经验值", "ジェダル 経験値", "Jedal EXP", 0x11DF46, 1, longArrayOf(50000, 200000, 999999)),
                ModifierPreset("杰达尔 最大HP", "ジェダル 最大HP", "Jedal Max HP", 0xBD38D, 1, longArrayOf(300, 500, 999)),
                ModifierPreset("杰达尔 物理攻击", "ジェダル 物理攻撃", "Jedal Phys ATK", 0xBD38E, 1, longArrayOf(200, 500, 999)),
                ModifierPreset("杰达尔 物理防御", "ジェダル 物理防御", "Jedal Phys DEF", 0xBD38F, 1, longArrayOf(200, 500, 999)),
                ModifierPreset("杰达尔 魔法攻击", "ジェダル 魔法攻撃", "Jedal Mag ATK", 0xBD390, 1, longArrayOf(200, 500, 999)),
                ModifierPreset("杰达尔 魔法防御", "ジェダル 魔法防御", "Jedal Mag DEF", 0xBD391, 1, longArrayOf(200, 500, 999)),
                ModifierPreset("杰达尔 命中", "ジェダル 命中", "Jedal HIT", 0xBD392, 1, longArrayOf(200, 500, 999)),
                ModifierPreset("杰达尔 回避", "ジェダル 回避", "Jedal EVA", 0xBD393, 1, longArrayOf(200, 500, 999)),
                ModifierPreset("莉莉卡 等级", "リリカ Lv", "Lirika Level", 0x11DEF5, 1, longArrayOf(30, 50, 99)),
                ModifierPreset("莉莉卡 最大HP", "リリカ 最大HP", "Lirika Max HP", 0xBD412, 1, longArrayOf(300, 500, 999)),
                ModifierPreset("莉莉卡 魔法攻击", "リリカ 魔法攻撃", "Lirika Mag ATK", 0xBD415, 1, longArrayOf(200, 500, 999)),
                ModifierPreset("达尔菲娅 等级", "ダルフィア Lv", "Dalfia Level", 0x11DEE5, 1, longArrayOf(30, 50, 99)),
                ModifierPreset("达尔菲娅 物理攻击", "ダルフィア 物理攻撃", "Dalfia Phys ATK", 0xBD3A3, 1, longArrayOf(200, 500, 999)),
                ModifierPreset("夕凪 物理攻击", "ユナギ 物理攻撃", "Yunagi Phys ATK", 0xBD3AA, 1, longArrayOf(200, 500, 999)),
                ModifierPreset("艾克塞尔 物理攻击", "エクセル 物理攻撃", "Exel Phys ATK", 0xBD3B1, 1, longArrayOf(200, 500, 999)),
                ModifierPreset("尤莉莎 魔法攻击", "ユリーシャ 魔法攻撃", "Yulisha Mag ATK", 0xBD3BA, 1, longArrayOf(200, 500, 999))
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
                ModifierPreset("克劳斯 经验值 (0-99)", "クラウス 経験値 (0-99)", "Klaus EXP (0-99)", 0xBCC65, 1, longArrayOf(50, 90, 99)),
                ModifierPreset("克劳斯 最大HP (×100)", "クラウス 最大HP (×100)", "Klaus Max HP (x100)", 0xBD04D, 100, longArrayOf(10000, 15000, 20000)),
                ModifierPreset("克劳斯 最大SP (×100)", "クラウス 最大SP (×100)", "Klaus Max SP (x100)", 0xBD435, 100, longArrayOf(5000, 8000, 10000)),
                ModifierPreset("克劳斯 腕力 (×100)", "クラウス 腕力 (×100)", "Klaus STR (x100)", 0xBD823, 100, longArrayOf(3000, 6000, 9900)),
                ModifierPreset("克劳斯 魔力 (×100)", "クラウス 魔力 (×100)", "Klaus MAG (x100)", 0xBD824, 100, longArrayOf(3000, 6000, 9900)),
                ModifierPreset("克劳斯 敏捷 (×100)", "クラウス 敏捷 (×100)", "Klaus AGI (x100)", 0xBD825, 100, longArrayOf(3000, 6000, 9900)),
                ModifierPreset("克劳斯 技巧 (×100)", "クラウス 技巧 (×100)", "Klaus DEX (x100)", 0xBD826, 100, longArrayOf(3000, 6000, 9900)),
                ModifierPreset("克劳斯 幸运 (×100)", "クラウス 幸運 (×100)", "Klaus LUK (x100)", 0xBD827, 100, longArrayOf(3000, 6000, 9900)),
                ModifierPreset("克劳斯 防御 (×100)", "クラウス 防御 (×100)", "Klaus DEF (x100)", 0xBD828, 100, longArrayOf(3000, 6000, 9900)),
                ModifierPreset("克劳斯 魔防 (×100)", "クラウス 魔防 (×100)", "Klaus RES (x100)", 0xBD829, 100, longArrayOf(3000, 6000, 9900)),
                ModifierPreset("赫尔米娜 等级", "ヘルミィナ Lv", "Hermina Level", 0xBC87E, 1, longArrayOf(30, 60, 99)),
                ModifierPreset("赫尔米娜 最大HP (×100)", "ヘルミィナ 最大HP (×100)", "Hermina Max HP (x100)", 0xBD04E, 100, longArrayOf(10000, 15000, 20000)),
                ModifierPreset("赫尔米娜 最大SP (×100)", "ヘルミィナ 最大SP (×100)", "Hermina Max SP (x100)", 0xBD436, 100, longArrayOf(5000, 8000, 10000)),
                ModifierPreset("赫尔米娜 腕力 (×100)", "ヘルミィナ 腕力 (×100)", "Hermina STR (x100)", 0xBD82A, 100, longArrayOf(3000, 6000, 9900)),
                ModifierPreset("赫尔米娜 魔力 (×100)", "ヘルミィナ 魔力 (×100)", "Hermina MAG (x100)", 0xBD82B, 100, longArrayOf(3000, 6000, 9900)),
                ModifierPreset("赫尔米娜 防御 (×100)", "ヘルミィナ 防御 (×100)", "Hermina DEF (x100)", 0xBD82F, 100, longArrayOf(3000, 6000, 9900)),
                ModifierPreset("尤莉安娜 等级", "ユリアーナ Lv", "Juliana Level", 0xBC87F, 1, longArrayOf(30, 60, 99))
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
                ModifierPreset("阿瓦罗 经验值 (0-99)", "アヴァロ 経験値 (0-99)", "Avallo EXP (0-99)", 0x81C45, 1, longArrayOf(50, 90, 99)),
                ModifierPreset("阿瓦罗 最大HP", "アヴァロ 最大HP", "Avallo Max HP", 0x81FDD, 1, longArrayOf(300, 600, 999)),
                ModifierPreset("阿瓦罗 最大SP", "アヴァロ 最大SP", "Avallo Max SP", 0x81FDE, 1, longArrayOf(50, 100, 200)),
                ModifierPreset("阿瓦罗 物理攻击", "アヴァロ 物理攻撃", "Avallo Phys ATK", 0x81FD6, 1, longArrayOf(100, 150, 200)),
                ModifierPreset("阿瓦罗 物理防御", "アヴァロ 物理防御", "Avallo Phys DEF", 0x81FD7, 1, longArrayOf(100, 150, 200)),
                ModifierPreset("阿瓦罗 魔法攻击", "アヴァロ 魔法攻撃", "Avallo Mag ATK", 0x81FD8, 1, longArrayOf(100, 150, 200)),
                ModifierPreset("阿瓦罗 魔法防御", "アヴァロ 魔法防御", "Avallo Mag DEF", 0x81FD9, 1, longArrayOf(100, 150, 200)),
                ModifierPreset("阿瓦罗 敏捷", "アヴァロ 敏捷", "Avallo AGI", 0x81FDA, 1, longArrayOf(100, 150, 200)),
                ModifierPreset("阿瓦罗 移动力", "アヴァロ 移動力", "Avallo Move", 0x81FDC, 1, longArrayOf(6, 10, 15)),
                ModifierPreset("菲娅 等级", "フィア Lv", "Fia Level", 0x81BE2, 1, longArrayOf(30, 60, 99)),
                ModifierPreset("菲娅 最大HP", "フィア 最大HP", "Fia Max HP", 0x81FE9, 1, longArrayOf(300, 600, 999)),
                ModifierPreset("菲娅 魔法攻击", "フィア 魔法攻撃", "Fia Mag ATK", 0x81FE4, 1, longArrayOf(100, 150, 200)),
                ModifierPreset("菲娅 魔法防御", "フィア 魔法防御", "Fia Mag DEF", 0x81FE5, 1, longArrayOf(100, 150, 200)),
                ModifierPreset("库娜 魔法攻击", "クーナ 魔法攻撃", "Kuuna Mag ATK", 0x82068, 1, longArrayOf(100, 150, 200))
            )
        ),
        GameDescriptor(
            id = "hyakusen",
            titleZh = "万千定数孤注破晓之刻",
            titleJa = "百千の定にかわたれし剋",
            titleEn = "Wayblazer Dämmerung",
            engineBuild = "AGE 5.02",
            catalogRevision = "S5IC502",
            catalogTitle = "万千定数孤注破晓之刻",
            iconRes = R.drawable.ic_game_hyakusen,
            accentColor = 0xFFD97706.toInt(),
            iconFrameColor = 0xFF451A03.toInt(),
            monogram = "百千",
            releaseYear = 2024,
            supportsOnlineBaseInstall = true,
            hasOnlineChinesePack = false,
            hasChinese = true,
            modifierPresets = listOf(
                ModifierPreset("所持金", "所持金", "Gold", 0x1101B4, 1, longArrayOf(100000, 1000000, 9999999)),
                ModifierPreset("战斗BOOST槽 (0-100)", "戦闘BOOSTゲージ (0-100)", "Battle BOOST (0-100)", 0x10B6E2, 1, longArrayOf(50, 100)),
                ModifierPreset("战斗当前回合", "戦闘ターン", "Battle Turn", 0x30232D, 1, longArrayOf(1, 5, 10)),
                ModifierPreset("游戏难度 (1标准/2困难)", "難易度 (1標準/2高難度)", "Difficulty (1-2)", 0x1136F, 1, longArrayOf(1, 2)),
                ModifierPreset("周回数", "周回数", "Playthrough Count", 0x1136B, 1, longArrayOf(1, 2, 5)),
                ModifierPreset("关闭随机遇敌 (0开/1关)", "ランダムエンカウントOFF (0/1)", "No Random Encounters", 0x17B743, 1, longArrayOf(0, 1)),
                ModifierPreset("店铺累计交易额 (店7)", "累計取引額 (店7)", "Shop 7 Trade Total", 0x17E696, 1, longArrayOf(100000, 500000, 2000000)),
                ModifierPreset("马克 等级", "マルク Lv", "Mark Level", 0x12EF14, 1, longArrayOf(30, 60, 99)),
                ModifierPreset("马克 信赖值 (0-999)", "マルク 信頼値", "Mark Trust", 0x14A55C, 1, longArrayOf(100, 500, 999)),
                ModifierPreset("马克 永久HP加成", "マルク 最大HP補正", "Mark Perm HP Bonus", 0x12F0AF, 1, longArrayOf(500, 2000, 5000)),
                ModifierPreset("马克 永久SP加成", "マルク 最大SP補正", "Mark Perm SP Bonus", 0x12F0B0, 1, longArrayOf(20, 50, 99)),
                ModifierPreset("马克 永久物攻加成", "マルク 物攻補正", "Mark Perm Phys ATK", 0x12F0B3, 1, longArrayOf(100, 300, 800)),
                ModifierPreset("马克 永久物防加成", "マルク 物防補正", "Mark Perm Phys DEF", 0x12F0B4, 1, longArrayOf(100, 300, 800)),
                ModifierPreset("马克 永久魔攻加成", "マルク 魔攻補正", "Mark Perm Mag ATK", 0x12F0B5, 1, longArrayOf(100, 300, 800)),
                ModifierPreset("马克 永久敏捷加成", "マルク 敏捷補正", "Mark Perm AGI", 0x12F0B9, 1, longArrayOf(20, 50, 99)),
                ModifierPreset("苏菲亚 等级", "ソフィア Lv", "Sophia Level", 0x12EF15, 1, longArrayOf(30, 60, 99)),
                ModifierPreset("苏菲亚 永久魔攻加成", "ソフィア 魔攻補正", "Sophia Perm Mag ATK", 0x12F0C1, 1, longArrayOf(100, 300, 800)),
                ModifierPreset("瑞理 等级", "ルイリ Lv", "Ruiri Level", 0x12EF16, 1, longArrayOf(30, 60, 99)),
                ModifierPreset("夏洛特 永久魔攻加成", "シャルロット 魔攻補正", "Charlotte Perm Mag ATK", 0x12F0E5, 1, longArrayOf(100, 300, 800))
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
            hasChinese = false,
            modifierPresets = listOf(
                ModifierPreset("任务优先度 (-乘员/+任务)", "任務優先度 (-乗員/+任務)", "Mission Priority (-Crew/+Mission)", 0x046D, 1, longArrayOf(-5, 0, 5)),
                ModifierPreset("米妮娅姆生存标志 (0死/1活)", "ミニアム生存フラグ (0死/1生)", "Miniam Alive Flag (0/1)", 0x046E, 1, longArrayOf(0, 1)),
                ModifierPreset("艾尔卡H分支 (0无/1有)", "エルカH分岐 (0無/1有)", "Elka H-Scene Flag (0/1)", 0x046F, 1, longArrayOf(0, 1)),
                ModifierPreset("第1章 航线迂回 (0直行/1迂回)", "第1章 針路迂回 (0直進/1迂回)", "Ch.1 Detour Flag (0/1)", 0x0409, 1, longArrayOf(0, 1)),
                ModifierPreset("第2章 外壳强化对话 (0/1)", "第2章 外殻強化会話 (0/1)", "Ch.2 Hull Dialogue Flag (0/1)", 0x040A, 1, longArrayOf(0, 1)),
                ModifierPreset("第3章 夺枪分支 (0/1)", "第3章 銃奪取分岐 (0/1)", "Ch.3 Seize Gun Flag (0/1)", 0x040D, 1, longArrayOf(0, 1)),
                ModifierPreset("第5章 浮上无线电分支 (0/1)", "第5章 浮上・無電分岐 (0/1)", "Ch.5 Surface Radio Flag (0/1)", 0x0471, 1, longArrayOf(0, 1))
            )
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
                ModifierPreset("乌尔莉凯 好感度", "ウルリケ 好感度", "Ulrike Affection", 0x103B, 1, longArrayOf(10, 50, 99)),
                ModifierPreset("船体损伤度 (0=无伤)", "船体損傷度 (0=無傷)", "Hull Damage (0=Full)", 0x1811, 1, longArrayOf(0, 1, 2)),
                ModifierPreset("战斗计时倍率 (0=无限)", "戦闘時間倍率 (0=無限)", "Battle Timer Speed (0=Freeze)", 0x1812, 1, longArrayOf(0, 5, 10)),
                ModifierPreset("作战达成度", "作戦達成度", "Mission Success Score", 0x180D, 1, longArrayOf(5, 10, 20)),
                ModifierPreset("敌军警戒度 (0=未察觉)", "敵警戒度 (0=未察知)", "Enemy Alertness (0=Unseen)", 0x180E, 1, longArrayOf(0, 1, 3)),
                ModifierPreset("潜艇深度 (0-5)", "現在深度 (0-5)", "Submarine Depth (0-5)", 0x180F, 1, longArrayOf(0, 2, 5)),
                ModifierPreset("目标距离 (×500m)", "目標距離 (×500m)", "Target Distance (x500m)", 0x1810, 1, longArrayOf(1, 3, 5)),
                ModifierPreset("战斗回合数", "戦闘経過ターン", "Battle Turn", 0x180C, 1, longArrayOf(0, 1, 5)),
                ModifierPreset("巡逻次数上限 (0=无限)", "見回り回数上限 (0=無限)", "Patrol Limit (0=Unlimited)", 0x1800, 1, longArrayOf(0, 10, 20))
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
                ModifierPreset("队伍当前HP", "PT現在HP", "Party Cur HP", 0x5F1C8, 1, longArrayOf(1000, 5000, 99999)),
                ModifierPreset("队伍精力 (0-99)", "PT疲労回復 (0-99)", "Party Stamina (0-99)", 0x5F1CC, 1, longArrayOf(50, 80, 99)),
                ModifierPreset("队伍饱腹度 (0-99)", "PT満腹度 (0-99)", "Party Satiety (0-99)", 0x5F1CB, 1, longArrayOf(50, 80, 99)),
                ModifierPreset("菲诺 等级", "フィーノ Lv", "Fino Level", 0x5F4D4, 1, longArrayOf(30, 60, 99)),
                ModifierPreset("菲诺 经验值", "フィーノ 経験値", "Fino EXP", 0x5F3D8, 1, longArrayOf(50000, 200000, 999999)),
                ModifierPreset("菲诺 最大HP (×10)", "フィーノ 最大HP (×10)", "Fino Max HP (x10)", 0x5F4E0, 10, longArrayOf(5000, 20000, 99990)),
                ModifierPreset("菲诺 最大MP (×10)", "フィーノ 最大MP (×10)", "Fino Max MP (x10)", 0x5F4EC, 10, longArrayOf(1000, 5000, 9990)),
                ModifierPreset("菲诺 最大SP (×10)", "フィーノ 最大SP (×10)", "Fino Max SP (x10)", 0x5F4F8, 10, longArrayOf(1000, 5000, 9990)),
                ModifierPreset("菲诺 物理攻击 (×10)", "フィーノ 物理攻撃 (×10)", "Fino Phys ATK (x10)", 0x5F531, 10, longArrayOf(2000, 5000, 9990)),
                ModifierPreset("菲诺 魔法攻击 (×10)", "フィーノ 魔法攻撃 (×10)", "Fino Mag ATK (x10)", 0x5F532, 10, longArrayOf(2000, 5000, 9990)),
                ModifierPreset("菲诺 物理防御 (×10)", "フィーノ 物理防御 (×10)", "Fino Phys DEF (x10)", 0x5F549, 10, longArrayOf(2000, 5000, 9990)),
                ModifierPreset("菲诺 魔法防御 (×10)", "フィーノ 魔法防御 (×10)", "Fino Mag DEF (x10)", 0x5F54A, 10, longArrayOf(2000, 5000, 9990)),
                ModifierPreset("菲诺 物理命中 (×10)", "フィーノ 物理命中 (×10)", "Fino Phys HIT (x10)", 0x5F501, 10, longArrayOf(2000, 5000, 9990)),
                ModifierPreset("菲诺 物理回避 (×10)", "フィーノ 物理回避 (×10)", "Fino Phys EVA (x10)", 0x5F519, 10, longArrayOf(2000, 5000, 9990)),
                ModifierPreset("菲诺 负重上限 (×10)", "フィーノ 積載量 (×10)", "Fino Carry Weight (x10)", 0x5F55E, 10, longArrayOf(500, 1000, 9990)),
                ModifierPreset("塞菲莉亚 等级", "セフィリア Lv", "Sefiria Level", 0x5F4D5, 1, longArrayOf(30, 60, 99)),
                ModifierPreset("塞菲莉亚 物理攻击 (×10)", "セフィリア 物理攻撃 (×10)", "Sefiria Phys ATK (x10)", 0x5F535, 10, longArrayOf(2000, 5000, 9990)),
                ModifierPreset("塞菲莉亚 魔法攻击 (×10)", "セフィリア 魔法攻撃 (×10)", "Sefiria Mag ATK (x10)", 0x5F536, 10, longArrayOf(2000, 5000, 9990)),
                ModifierPreset("缪莉 魔法攻击 (×10)", "ミュリ 魔法攻撃 (×10)", "Myuri Mag ATK (x10)", 0x5F53A, 10, longArrayOf(2000, 5000, 9990))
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
                ModifierPreset("紺碧之光彩 (1-20)", "紺碧の光彩 (1-20)", "Azure Radiance (1-20)", 0xB4F, 1, longArrayOf(10, 15, 20)),
                ModifierPreset("芙洛拉 好感度", "フローラ 好感度", "Flora Affection", 0xB55, 1, longArrayOf(30, 50, 99)),
                ModifierPreset("蒂娅 好感度", "ティーア 好感度", "Tia Affection", 0xB56, 1, longArrayOf(30, 50, 99)),
                ModifierPreset("玛丽亚 好感度", "マリア 好感度", "Maria Affection", 0xB57, 1, longArrayOf(30, 50, 99)),
                ModifierPreset("莉卡 好感度", "リカ 好感度", "Rica Affection", 0xB58, 1, longArrayOf(30, 50, 99)),
                ModifierPreset("米茨 好感度", "ミーツ 好感度", "Mitz Affection", 0xB59, 1, longArrayOf(30, 50, 99)),
                ModifierPreset("安洁拉 好感度", "アンジェラ 好感度", "Angela Affection", 0xB5A, 1, longArrayOf(30, 50, 99)),
                ModifierPreset("装备物品ID (21夕月夜/24护符)", "装備アイテムID (21夕月夜/24護符)", "Equipped Item ID (21/24)", 0xBB8, 1, longArrayOf(20, 21, 24)),
                ModifierPreset("二周目跳过战斗开关", "戦闘スキップ許可 (0/1)", "NG+ Battle Skip Flag", 0xC90, 1, longArrayOf(0, 1)),
                ModifierPreset("战斗中 红莲当前值", "戦闘中 紅蓮現在値", "Battle Cur Crimson", 0x1241, 1, longArrayOf(10, 15, 20)),
                ModifierPreset("战斗中 翡翠当前值", "戦闘中 翡翠現在値", "Battle Cur Jade", 0x1242, 1, longArrayOf(10, 15, 20)),
                ModifierPreset("战斗中 紺碧当前值", "戦闘中 紺碧現在値", "Battle Cur Azure", 0x1243, 1, longArrayOf(10, 15, 20))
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
                ModifierPreset("自国魔力 (势力1, 0-100)", "自国魔力 (勢力1, 0-100)", "Nation 1 Mana (0-100)", 0xD127, 1, longArrayOf(50, 80, 100)),
                ModifierPreset("自国支配力 (势力1, 0-100)", "自国支配力 (勢力1, 0-100)", "Nation 1 Dominion (0-100)", 0xD0A9, 1, longArrayOf(30, 60, 100)),
                ModifierPreset("自国永久支配力加成", "自国支配力補正 (勢力1)", "Nation 1 Dominion Bonus", 0xD0BB, 1, longArrayOf(30, 60, 100)),
                ModifierPreset("自国总人口 (势力1)", "自国総人口 (勢力1)", "Nation 1 Population", 0xD0CD, 1, longArrayOf(50000, 200000, 999999)),
                ModifierPreset("自国总收入 (势力1)", "自国総収入 (勢力1)", "Nation 1 Income", 0xD0DF, 1, longArrayOf(10000, 50000, 200000)),
                ModifierPreset("经过周数 (0起)", "経過週数 (0起算)", "Elapsed Weeks (0-based)", 0xDA8, 1, longArrayOf(0, 10, 50)),
                ModifierPreset("当前回合已耗帧数 (0=重置)", "現在経過フレーム (0=リセット)", "Turn Frame Clock (0=Reset)", 0xDA9, 1, longArrayOf(0, 20, 50)),
                ModifierPreset("自国行动消耗帧 (0=无限行动)", "自国行動消費フレーム (0=無限)", "Nation 1 Action Frames (0=Reset)", 0x8645, 1, longArrayOf(0, 10, 50)),
                ModifierPreset("伊格纳托 体力 (0-100)", "イグナート 体力 (0-100)", "Ignato Stamina (0-100)", 0x10AF, 1, longArrayOf(50, 80, 100)),
                ModifierPreset("希尔菲艾塔 体力 (0-100)", "シルフィエッタ 体力 (0-100)", "Silphietta Stamina (0-100)", 0x10B0, 1, longArrayOf(50, 80, 100)),
                ModifierPreset("伊格纳托部队 当前HP", "イグナート部隊 現在HP", "Ignato Squad Cur HP", 0x11FF2, 1, longArrayOf(1000, 5000, 9999)),
                ModifierPreset("伊格纳托部队 最大HP", "イグナート部隊 最大HP", "Ignato Squad Max HP", 0x124A2, 1, longArrayOf(1000, 5000, 9999)),
                ModifierPreset("伊格纳托部队 士气 (0-100)", "イグナート部隊 士気 (0-100)", "Ignato Squad Morale (0-100)", 0x11B42, 1, longArrayOf(50, 80, 100)),
                ModifierPreset("武勋纹章数量 (转职道具)", "武勲の紋章 (クラスチェンジ)", "Valor Emblems (Class Change)", 0xF50C, 1, longArrayOf(10, 50, 99))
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
                ModifierPreset("第二势力资金 (帕蒂)", "第二勢力資金 (パティ)", "Faction 2 Funds (Patty)", 0x4205, 1, longArrayOf(50000, 200000, 999999)),
                ModifierPreset("旗舰 耐久力", "旗艦 耐久力", "Flagship Durability", 0x3C83, 1, longArrayOf(500, 2000, 9999)),
                ModifierPreset("旗舰 对空炮击", "旗艦 対空砲撃", "Flagship Anti-Air ATK", 0x3C87, 1, longArrayOf(100, 300, 999)),
                ModifierPreset("旗舰 水平炮击", "旗艦 水平砲撃", "Flagship Horizontal ATK", 0x3C8B, 1, longArrayOf(100, 300, 999)),
                ModifierPreset("旗舰 对地炮击", "旗艦 対地砲撃", "Flagship Anti-Ground ATK", 0x3C8F, 1, longArrayOf(100, 300, 999)),
                ModifierPreset("旗舰 旋回力", "旗艦 旋回力", "Flagship Turn Rate", 0x3C93, 1, longArrayOf(50, 200, 999)),
                ModifierPreset("旗舰 推进力", "旗艦 推進力", "Flagship Thrust", 0x3C97, 1, longArrayOf(50, 200, 999)),
                ModifierPreset("旗舰 对空装甲", "旗艦 対空装甲", "Flagship Anti-Air DEF", 0x3C9B, 1, longArrayOf(100, 300, 999)),
                ModifierPreset("旗舰 水平装甲", "旗艦 水平装甲", "Flagship Horizontal DEF", 0x3C9F, 1, longArrayOf(100, 300, 999)),
                ModifierPreset("旗舰 对地装甲", "旗艦 対地装甲", "Flagship Anti-Ground DEF", 0x3CA3, 1, longArrayOf(100, 300, 999)),
                ModifierPreset("旗舰 加护", "旗艦 加護", "Flagship Blessing", 0x3CA7, 1, longArrayOf(100, 300, 999)),
                ModifierPreset("旗舰 改造等级上限", "旗艦 改造Lv上限", "Flagship Remodel Cap", 0x3C77, 1, longArrayOf(10, 15, 20)),
                ModifierPreset("出击中 旗舰当前耐久", "出撃中 旗艦現在耐久", "Stage Flagship Cur HP", 0x71BD, 1, longArrayOf(500, 2000, 9999)),
                ModifierPreset("出击中 旗舰最大耐久", "出撃中 旗艦最大耐久", "Stage Flagship Max HP", 0x71B3, 1, longArrayOf(500, 2000, 9999)),
                ModifierPreset("出击中 旗舰持有金", "出撃中 旗艦所持金", "Stage Flagship Cash", 0x683F, 1, longArrayOf(10000, 50000, 200000)),
                ModifierPreset("出击中 旗舰等级", "出撃中 旗艦Lv", "Stage Flagship Level", 0x6821, 1, longArrayOf(10, 20, 50))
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
            hasOnlineChinesePack = true,
            hasChinese = true,
            modifierPresets = listOf(
                ModifierPreset("军资金 (迪尔)", "軍資金 (ディル)", "Military Funds (Dil)", 0x1E9FA, 1, longArrayOf(100000, 1000000, 9999999)),
                ModifierPreset("经过周数 (0起)", "経過週数 (0起算)", "Elapsed Weeks (0-based)", 0x4455, 1, longArrayOf(0, 10, 50)),
                ModifierPreset("强制侵攻剩余周数", "強制侵攻残り週数", "Invasion Countdown Weeks", 0x4456, 1, longArrayOf(10, 30, 99)),
                ModifierPreset("制压等级", "制圧レベル", "Domination Level", 0x75B, 1, longArrayOf(1, 3, 5)),
                ModifierPreset("李维 等级 (1-50)", "リウイ Lv (1-50)", "Liwei Level (1-50)", 0x1EA87, 1, longArrayOf(20, 35, 50)),
                ModifierPreset("李维 经验值 (0-99)", "リウイ 経験値 (0-99)", "Liwei EXP (0-99)", 0x1F063, 1, longArrayOf(50, 90, 99)),
                ModifierPreset("李维 最大HP", "リウイ 最大HP", "Liwei Max HP", 0x1EBB3, 1, longArrayOf(200, 500, 999)),
                ModifierPreset("李维 最大MP (0-99)", "リウイ 最大MP (0-99)", "Liwei Max MP (0-99)", 0x1EC7B, 1, longArrayOf(30, 60, 99)),
                ModifierPreset("李维 最大SP (0-99)", "リウイ 最大SP (0-99)", "Liwei Max SP (0-99)", 0x1ED43, 1, longArrayOf(30, 60, 99)),
                ModifierPreset("李维 物理攻击 (×100)", "リウイ 物理攻撃 (×100)", "Liwei Phys ATK (x100)", 0x1EDA7, 100, longArrayOf(3000, 5000, 9900)),
                ModifierPreset("李维 物理防御 (×100)", "リウイ 物理防御 (×100)", "Liwei Phys DEF (x100)", 0x1EE0B, 100, longArrayOf(3000, 5000, 9900)),
                ModifierPreset("李维 魔法攻击 (×100)", "リウイ 魔法攻撃 (×100)", "Liwei Mag ATK (x100)", 0x1EE6F, 100, longArrayOf(3000, 5000, 9900)),
                ModifierPreset("李维 魔法防御 (×100)", "リウイ 魔法防御 (×100)", "Liwei Mag DEF (x100)", 0x1EED3, 100, longArrayOf(3000, 5000, 9900)),
                ModifierPreset("李维 敏捷性 (×100)", "リウイ 敏捷性 (×100)", "Liwei AGI (x100)", 0x1EF37, 100, longArrayOf(3000, 5000, 9900)),
                ModifierPreset("李维 幸运 (×100)", "リウイ 運 (×100)", "Liwei LUK (x100)", 0x1EF9B, 100, longArrayOf(3000, 5000, 9900)),
                ModifierPreset("李维 移动力", "リウイ 移動力", "Liwei Movement", 0x1F76B, 1, longArrayOf(8, 12, 15)),
                ModifierPreset("伊莉娜 等级 (1-50)", "イリーナ Lv (1-50)", "Irina Level (1-50)", 0x1EA88, 1, longArrayOf(20, 35, 50)),
                ModifierPreset("伊莉娜 忠诚度 (0-99)", "イリーナ 忠誠度 (0-99)", "Irina Loyalty (0-99)", 0x1EAEC, 1, longArrayOf(50, 80, 99)),
                ModifierPreset("卡莉安 忠诚度 (0-99)", "カーリアン 忠誠度 (0-99)", "Karian Loyalty (0-99)", 0x1EAEE, 1, longArrayOf(50, 80, 99))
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
                ModifierPreset("赛利卡 敏捷 (AGI)", "セリカ 敏捷性 (AGI)", "Celica AGI", 0x1F595, 1, longArrayOf(200, 500, 999)),
                ModifierPreset("赛利卡 器用 (DEX)", "セリカ 器用度 (DEX)", "Celica DEX", 0x1F5A9, 1, longArrayOf(200, 500, 999)),
                ModifierPreset("赛利卡 知性/魔力 (INT)", "セリカ 知性 (INT)", "Celica INT/MAG", 0x1F5BD, 1, longArrayOf(200, 500, 999)),
                ModifierPreset("赛利卡 精神 (MND)", "セリカ 精神力 (MND)", "Celica MND", 0x1F5D1, 1, longArrayOf(200, 500, 999)),
                ModifierPreset("赛利卡 魅力 (CHA)", "セリカ 魅力 (CHA)", "Celica CHA", 0x1F5E5, 1, longArrayOf(200, 500, 999)),
                ModifierPreset("赛利卡 最大HP倍率 (10=1x)", "セリカ 最大HP倍率 (10=1x)", "Celica Max HP Mult (10=1x)", 0x1F775, 1, longArrayOf(20, 50, 100)),
                ModifierPreset("赛利卡 当前HP", "セリカ 現在HP", "Celica Cur HP", 0x1F60D, 1, longArrayOf(1000, 5000, 9999)),
                ModifierPreset("赛利卡 当前MP", "セリカ 現在MP", "Celica Cur MP", 0x1F635, 1, longArrayOf(200, 500, 999)),
                ModifierPreset("赛利卡 当前SP", "セリカ 現在SP", "Celica Cur SP", 0x1F65D, 1, longArrayOf(200, 500, 999)),
                ModifierPreset("艾克莉亚 经验值", "エクリア 経験値", "Eclia EXP", 0x1F762, 1, longArrayOf(50000, 200000, 999999)),
                ModifierPreset("艾克莉亚 爱情度", "エクリア 愛情度", "Eclia Affection", 0x25A72, 1, longArrayOf(300, 600, 999)),
                ModifierPreset("玛丽娜 爱情度", "マリーニャ 愛情度", "Marinya Affection", 0x25A73, 1, longArrayOf(300, 600, 999)),
                ModifierPreset("修莉 爱情度", "シュリ 愛情度", "Shuri Affection", 0x25A74, 1, longArrayOf(300, 600, 999)),
                ModifierPreset("萨莉亚 爱情度", "サリア 愛情度", "Saria Affection", 0x25A75, 1, longArrayOf(300, 600, 999)),
                ModifierPreset("蕾维亚 爱情度", "レヴィア 愛情度", "Levia Affection", 0x25A76, 1, longArrayOf(300, 600, 999)),
                ModifierPreset("洛卡 爱情度", "ロカ 愛情度", "Loka Affection", 0x25A77, 1, longArrayOf(300, 600, 999))
            )
        )
    )

    private val byId = GAMES.associateBy { it.id }

    fun findById(id: String?): GameDescriptor? = if (id.isNullOrBlank()) null else byId[id]

    fun isBuiltInGameId(id: String?): Boolean = findById(id) != null

    fun hasChineseTranslation(context: Context, game: InstalledGame): Boolean {
        return if (game.isInstalled) {
            val cp = game.effectiveCodePage(context)
            game.hasMaiPatch || cp == 936 || ((cp == 0 || cp == 65001) && game.hasChinesePatchHint)
        } else {
            game.descriptor.hasChinese || game.descriptor.hasOnlineChinesePack
        }
    }

    fun descriptorFor(context: Context, id: String?): GameDescriptor {
        findById(id)?.let { return it }
        if (!id.isNullOrBlank()) {
            GameList.findCachedDescriptorById(id)?.let { return it }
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
        revMatches.firstOrNull {
            normTitle.equals(it.titleJa, ignoreCase = true) || normTitle.equals(it.titleEn, ignoreCase = true)
        }?.let { return it }
        revMatches.singleOrNull()?.let { return it }
        // Fallback for earlier SYS5 catalog patch levels (e.g. S5IC501 -> hyakusen)
        return GAMES.firstOrNull {
            normTitle.isNotEmpty() && (
                normTitle.equals(it.catalogTitle, ignoreCase = true) ||
                normTitle.equals(it.titleJa, ignoreCase = true) ||
                normTitle.equals(it.titleZh, ignoreCase = true) ||
                normTitle.equals(it.titleEn, ignoreCase = true)
            )
        }
    }

    /** Shows the standard local-game import chooser for an archive/image, folder copy, or direct external path link. */
    fun showLocalGameImportDialog(
        activity: Activity,
        titleRes: Int,
        archiveReqCode: Int,
        dirReqCode: Int,
        accentColor: Int,
        onLinkDirectPath: (() -> Unit)? = null
    ): AlertDialog {
        val options = buildList {
            add(activity.getString(R.string.import_option_archive))
            add(activity.getString(R.string.import_option_folder))
            if (onLinkDirectPath != null) {
                add(activity.getString(R.string.game_opt_link_path))
            }
        }.toTypedArray()
        val dlg = AlertDialog.Builder(activity)
            .setTitle(titleRes)
            .setItems(options) { _, which ->
                if (which == 2 && onLinkDirectPath != null) {
                    onLinkDirectPath()
                    return@setItems
                }
                when (which) {
                    0 -> {
                        if (!DocumentPickerLauncher.launch(activity, archiveReqCode, allowMultiple = false)) {
                            DocumentPickerLauncher.showUnavailable(activity)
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

    const val ACTION_GAME_PROCESS_EXITED = "io.github.eushullyhub.ACTION_GAME_PROCESS_EXITED"

    internal fun removeGameTasks(context: Context) {
        val am = context.getSystemService(Context.ACTIVITY_SERVICE) as? ActivityManager ?: return
        val gameClassName = EushullyActivity::class.java.name
        try {
            for (task in am.appTasks.orEmpty()) {
                val info = try {
                    task.taskInfo
                } catch (_: Throwable) {
                    null
                } ?: continue
                val matchesGameTask =
                    info.baseIntent.component?.className == gameClassName ||
                        info.baseActivity?.className == gameClassName ||
                        info.topActivity?.className == gameClassName
                if (matchesGameTask) {
                    try {
                        task.finishAndRemoveTask()
                    } catch (_: Throwable) {
                    }
                }
            }
        } catch (_: Throwable) {
        }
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
            AppSettings.clearRunningGameIdSync(context)
            removeGameTasks(context)
            killed
        } catch (_: Throwable) {
            false
        }
    }
}
