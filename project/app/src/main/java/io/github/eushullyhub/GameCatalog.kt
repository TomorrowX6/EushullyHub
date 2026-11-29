package io.github.eushullyhub

import android.content.Context
import java.util.Locale

data class ModifierPreset(
    val labelZh: String,
    val labelEn: String,
    val address: Int,
    val scale: Int = 1,
    val quickValues: LongArray = longArrayOf(9999, 50000, 99999)
) {
    fun label(context: Context): String {
        val lang = AppSettings.effectiveLocale(context).language
        return if (lang == "zh") labelZh else labelEn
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
    val accentColor: Int,
    val monogram: String,
    val modifierPresets: List<ModifierPreset> = emptyList()
) {
    fun localizedTitle(context: Context): String {
        return when (AppSettings.effectiveLocale(context).language) {
            "zh" -> titleZh
            "ja" -> titleJa
            else -> titleEn
        }
    }
}

object GameCatalog {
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
            accentColor = 0xFF4A6CF7.toInt(),
            monogram = "战0",
            modifierPresets = listOf(
                ModifierPreset("赛利卡 最大HP (×100)", "Celica Max HP (x100)", 0x8B48F, 100, longArrayOf(50000, 200000, 999900)),
                ModifierPreset("赛利卡 最大MP (×100)", "Celica Max MP (x100)", 0x8B557, 100, longArrayOf(50000, 200000, 999900)),
                ModifierPreset("赛利卡 最大TP (×100)", "Celica Max TP (x100)", 0x8B61F, 100, longArrayOf(20000, 100000, 999900)),
                ModifierPreset("赛利卡 攻击力 (×100)", "Celica ATK (x100)", 0x8B683, 100, longArrayOf(20000, 50000, 99999)),
                ModifierPreset("赛利卡 防御力 (×100)", "Celica DEF (x100)", 0x8B6E7, 100, longArrayOf(20000, 50000, 99999))
            )
        ),
        GameDescriptor(
            id = "verita",
            titleZh = "战女神VERITA",
            titleJa = "戦女神VERITA",
            titleEn = "Ikusa Megami VERITA",
            engineBuild = "AGE 4.24D",
            catalogRevision = "S4IC424",
            catalogTitle = "戦女神VERITA",
            accentColor = 0xFFD9466E.toInt(),
            monogram = "战V"
        ),
        GameDescriptor(
            id = "himegari",
            titleZh = "姬狩 Dungeon Meister",
            titleJa = "姫狩りダンジョンマイスター",
            titleEn = "Himegari Dungeon Meister",
            engineBuild = "AGE 4.22D",
            catalogRevision = "S4IC422",
            catalogTitle = "姫狩りダンジョンマイスター",
            accentColor = 0xFF9333EA.toInt(),
            monogram = "姬狩"
        ),
        GameDescriptor(
            id = "kamidori",
            titleZh = "神采炼金名匠",
            titleJa = "神採りアルケミーマイスター",
            titleEn = "Kamidori Alchemy Meister",
            engineBuild = "AGE 4.33G",
            catalogRevision = "S4IC433",
            catalogTitle = "神採りアルケミーマイスター",
            accentColor = 0xFF0EA5E9.toInt(),
            monogram = "神采"
        ),
        GameDescriptor(
            id = "arterial",
            titleZh = "创刻的动脉",
            titleJa = "創刻のアテリアル",
            titleEn = "Soukoku no Arterial",
            engineBuild = "AGE 4.38D",
            catalogRevision = "S4IC438",
            catalogTitle = "創刻のアテリアル",
            accentColor = 0xFFF59E0B.toInt(),
            monogram = "创刻"
        ),
        GameDescriptor(
            id = "koukaku",
            titleZh = "魔导巧壳",
            titleJa = "魔導巧殻",
            titleEn = "Madou Koukaku",
            engineBuild = "AGE 4.43B",
            catalogRevision = "S4IC443",
            catalogTitle = "魔導巧殻",
            accentColor = 0xFF10B981.toInt(),
            monogram = "魔导"
        ),
        GameDescriptor(
            id = "ladea",
            titleZh = "天秤的 La DEA",
            titleJa = "天秤のLa DEA。",
            titleEn = "Tenbin no La DEA",
            engineBuild = "AGE 4.45D",
            catalogRevision = "S4IC445",
            catalogTitle = "天秤のLa DEA。",
            accentColor = 0xFF6366F1.toInt(),
            monogram = "天秤"
        ),
        GameDescriptor(
            id = "rhapsody",
            titleZh = "神之狂想曲",
            titleJa = "神のラプソディ",
            titleEn = "Kami no Rhapsody",
            engineBuild = "AGE 4.46E",
            catalogRevision = "S4IC446",
            catalogTitle = "神のラプソディ",
            accentColor = 0xFFEC4899.toInt(),
            monogram = "狂想"
        ),
        GameDescriptor(
            id = "sankai",
            titleZh = "珊海王的圆环",
            titleJa = "珊海王の円環",
            titleEn = "Sankaiou no Yubiwa",
            engineBuild = "AGE 4.48I",
            catalogRevision = "S4IC448",
            catalogTitle = "珊海王の円環",
            accentColor = 0xFF14B8A6.toInt(),
            monogram = "珊海"
        )
    )

    private val byId = GAMES.associateBy { it.id }

    fun findById(id: String): GameDescriptor? = byId[id]

    fun findByCatalog(revision: String, title: String): GameDescriptor? {
        val normRev = revision.trim().uppercase(Locale.ROOT)
        val normTitle = title.trim()
        GAMES.firstOrNull {
            it.catalogRevision.equals(normRev, ignoreCase = true) &&
                normTitle.contains(it.catalogTitle, ignoreCase = true)
        }?.let { return it }
        // Fallback by catalog revision (handles Chinese-patched SYS4INI.BIN titles cleanly!)
        val revMatches = GAMES.filter { it.catalogRevision.equals(normRev, ignoreCase = true) }
        return revMatches.singleOrNull()
    }
}
