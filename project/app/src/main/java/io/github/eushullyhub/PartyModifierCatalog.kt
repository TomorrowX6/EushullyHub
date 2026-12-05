package io.github.eushullyhub

import android.content.Context

data class CharacterEntry(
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

data class CharacterStatTemplate(
    val labelZh: String,
    val labelJa: String,
    val labelEn: String,
    val baseAddress: Int,
    val stride: Int,
    val scale: Int,
    val quickValues: LongArray
) {
    fun addressFor(charId: Int): Int = baseAddress + charId * stride

    fun label(context: Context): String = when (AppSettings.resolveLocale(context).language) {
        "zh" -> labelZh
        "ja" -> labelJa
        else -> labelEn
    }
}

data class CharacterModifierSpec(
    val gameId: String,
    val minCharId: Int,
    val maxCharId: Int,
    val levelBase: Int,
    val flagBase: Int,
    val activeMask: Int,
    val activeValue: Int,
    val recruitedMask: Int,
    val characters: List<CharacterEntry>,
    val stats: List<CharacterStatTemplate>
) {
    fun coversAddress(address: Int): Boolean {
        for (stat in stats) {
            val delta = address - stat.baseAddress
            if (stat.stride <= 0 || delta % stat.stride != 0) continue
            val charId = delta / stat.stride
            if (charId in minCharId..maxCharId) return true
        }
        return false
    }
}

object PartyModifierCatalog {
    val SPECS: List<CharacterModifierSpec> = listOf(
        CharacterModifierSpec(
            gameId = "fukan",
            minCharId = 1,
            maxCharId = 99,
            levelBase = 0x11DEE1,
            flagBase = 0x11DE7D,
            activeMask = 0x30001,
            activeValue = 0x10001,
            recruitedMask = 0x1,
            characters = listOf(
                CharacterEntry(1, "杰达尔", "ジェダル", "Jedal"),
                CharacterEntry(20, "莉莉卡", "リリカ", "Lirika"),
                CharacterEntry(3, "尤特雷", "ユトレ", "Yutore"),
                CharacterEntry(4, "达尔菲娅", "ダルフィア", "Dalfia"),
                CharacterEntry(5, "夕凪", "ユナギ", "Yunagi"),
                CharacterEntry(6, "艾克塞尔", "エクセル", "Exel"),
                CharacterEntry(7, "尤莉莎", "ユリーシャ", "Yulisha"),
                CharacterEntry(8, "米库莉", "ミクリ", "Mikuri"),
                CharacterEntry(21, "伊乌赛特", "イウセト", "Iuseto"),
                CharacterEntry(9, "阿古娜", "アグナ", "Agna"),
                CharacterEntry(10, "佩洛", "ペイロ", "Peiro"),
                CharacterEntry(11, "罗莎琳德", "ロザリンド", "Rosalind"),
                CharacterEntry(12, "萨尔德涅", "ザルドネ", "Zaldone"),
                CharacterEntry(13, "弗露蕾蒂", "フルーレティ", "Fleurety"),
                CharacterEntry(14, "黑E社娘", "黒エウシュリーちゃん", "Kuro Eushully-chan"),
                CharacterEntry(15, "艾莉萨丝蕾因", "エリザスレイン", "Elizasrein"),
                CharacterEntry(16, "米库修安娜", "ミクシュアナ", "Mikshuana"),
                CharacterEntry(17, "梅蒂萨娜", "メティサーナ", "Metisana"),
                CharacterEntry(18, "梅洛迪安娜", "メロディアーナ", "Melodiana"),
                CharacterEntry(19, "菲娅", "フィア", "Fia"),
                CharacterEntry(22, "赛利卡", "セリカ", "Celica"),
                CharacterEntry(23, "索妮娅", "ソーニャ", "Sonia"),
                CharacterEntry(24, "希尔菲艾塔", "シルフィエッタ", "Silphietta"),
                CharacterEntry(25, "菲米琳丝", "フェミリンス", "Femirins"),
                CharacterEntry(26, "莉莉", "リリィ", "Lily"),
                CharacterEntry(27, "希尔菲亚", "シルフィア", "Sylphia"),
                CharacterEntry(28, "莉赛露", "リセル", "Risell"),
                CharacterEntry(29, "李维", "リウイ", "Liwei"),
                CharacterEntry(38, "谢莉艾拉", "シェリエラ", "Sheriela"),
                CharacterEntry(39, "玛奥", "マオ", "Mao"),
                CharacterEntry(42, "路易丝", "ルイズ・プロア", "Louise"),
                CharacterEntry(43, "塔尔沃", "タルヴォ", "Tarvo"),
                CharacterEntry(53, "凯滕", "ケテン", "Keten"),
                CharacterEntry(59, "莉莉卡(素体)", "リリカ(素体)", "Lirika (Base)")
            ),
            stats = listOf(
                CharacterStatTemplate("等级", "Lv", "Level", 0x11DEE1, 1, 1, longArrayOf(30, 50, 99)),
                CharacterStatTemplate("经验值", "経験値", "EXP", 0x11DF45, 1, 1, longArrayOf(50000, 200000, 999999)),
                CharacterStatTemplate("最大HP", "最大HP", "Max HP", 0xBD386, 7, 1, longArrayOf(300, 500, 999)),
                CharacterStatTemplate("物理攻击", "物理攻撃", "Phys ATK", 0xBD387, 7, 1, longArrayOf(200, 500, 999)),
                CharacterStatTemplate("物理防御", "物理防御", "Phys DEF", 0xBD388, 7, 1, longArrayOf(200, 500, 999)),
                CharacterStatTemplate("魔法攻击", "魔法攻撃", "Mag ATK", 0xBD389, 7, 1, longArrayOf(200, 500, 999)),
                CharacterStatTemplate("魔法防御", "魔法防御", "Mag DEF", 0xBD38A, 7, 1, longArrayOf(200, 500, 999)),
                CharacterStatTemplate("命中", "命中", "HIT", 0xBD38B, 7, 1, longArrayOf(200, 500, 999)),
                CharacterStatTemplate("回避", "回避", "EVA", 0xBD38C, 7, 1, longArrayOf(200, 500, 999))
            )
        ),
        CharacterModifierSpec(
            gameId = "bg0",
            minCharId = 1,
            maxCharId = 99,
            levelBase = 0x8B2FE,
            flagBase = 0x0,
            activeMask = 0x0,
            activeValue = 0x0,
            recruitedMask = 0x0,
            characters = listOf(
                CharacterEntry(1, "赛利卡", "セリカ", "Celica"),
                CharacterEntry(2, "赛提亚", "サティア", "Satia"),
                CharacterEntry(4, "卡雅", "カヤ", "Kaya"),
                CharacterEntry(6, "莎玛拉", "シャマーラ", "Shamara"),
                CharacterEntry(7, "蕾克修米", "レクシュミ", "Lekshmi"),
                CharacterEntry(9, "海谢拉", "ハイシェラ", "Haishela")
            ),
            stats = listOf(
                CharacterStatTemplate("等级", "Lv", "Level", 0x8B2FE, 1, 1, longArrayOf(30, 60, 99)),
                CharacterStatTemplate("经验值", "経験値", "EXP", 0x8B362, 1, 1, longArrayOf(50000, 500000, 999999)),
                CharacterStatTemplate("最大HP (×100)", "最大HP (×100)", "Max HP (x100)", 0x8B48E, 1, 100, longArrayOf(50000, 200000, 999900)),
                CharacterStatTemplate("最大MP (×100)", "最大MP (×100)", "Max MP (x100)", 0x8B556, 1, 100, longArrayOf(50000, 200000, 999900)),
                CharacterStatTemplate("最大TP (×100)", "最大TP (×100)", "Max TP (x100)", 0x8B61E, 1, 100, longArrayOf(20000, 100000, 999900)),
                CharacterStatTemplate("攻击力 (×100)", "攻撃力 (×100)", "ATK (x100)", 0x8B682, 1, 100, longArrayOf(20000, 50000, 99900)),
                CharacterStatTemplate("防御力 (×100)", "防御力 (×100)", "DEF (x100)", 0x8B6E6, 1, 100, longArrayOf(20000, 50000, 99900)),
                CharacterStatTemplate("魔法攻击 (×100)", "魔法攻撃 (×100)", "MATK (x100)", 0x8B74A, 1, 100, longArrayOf(20000, 50000, 99900)),
                CharacterStatTemplate("魔法防御 (×100)", "魔法防御 (×100)", "MDEF (x100)", 0x8B7AE, 1, 100, longArrayOf(20000, 50000, 99900)),
                CharacterStatTemplate("攻击次数 (×100)", "攻撃回数 (×100)", "Attack Count (x100)", 0x8B812, 1, 100, longArrayOf(5000, 15000, 50000)),
                CharacterStatTemplate("物理速度 (×100)", "物理速度 (×100)", "Phys Speed (x100)", 0x8B9A2, 1, 100, longArrayOf(10000, 30000, 99900)),
                CharacterStatTemplate("魔法速度 (×100)", "魔法速度 (×100)", "Mag Speed (x100)", 0x8BA06, 1, 100, longArrayOf(10000, 30000, 99900)),
                CharacterStatTemplate("幸运 (×100)", "幸運 (×100)", "Luck (x100)", 0x8BA6A, 1, 100, longArrayOf(10000, 30000, 99900))
            )
        ),
        CharacterModifierSpec(
            gameId = "verita",
            minCharId = 1,
            maxCharId = 99,
            levelBase = 0x1196E2,
            flagBase = 0x0,
            activeMask = 0x0,
            activeValue = 0x0,
            recruitedMask = 0x0,
            characters = listOf(
                CharacterEntry(1, "赛利卡", "セリカ", "Celica"),
                CharacterEntry(2, "艾克莉亚", "エクリア", "Eclia"),
                CharacterEntry(3, "露娜=克莉亚", "ルナ＝クリア", "Luna=Clear"),
                CharacterEntry(11, "李维", "リウイ", "Liwei"),
                CharacterEntry(12, "卡莉安", "カーリアン", "Carian"),
                CharacterEntry(19, "莉菲亚", "リフィア", "Liffia")
            ),
            stats = listOf(
                CharacterStatTemplate("等级", "Lv", "Level", 0x1196E2, 1, 1, longArrayOf(50, 150, 350)),
                CharacterStatTemplate("经验值", "経験値", "EXP", 0x119746, 1, 1, longArrayOf(50000, 500000, 999999)),
                CharacterStatTemplate("最大HP (×100)", "最大HP (×100)", "Max HP (x100)", 0x119872, 1, 100, longArrayOf(50000, 200000, 999900)),
                CharacterStatTemplate("最大MP (×100)", "最大MP (×100)", "Max MP (x100)", 0x11993A, 1, 100, longArrayOf(50000, 200000, 999900)),
                CharacterStatTemplate("最大TP (×100)", "最大TP (×100)", "Max TP (x100)", 0x119A02, 1, 100, longArrayOf(20000, 100000, 999900)),
                CharacterStatTemplate("攻击力 (×100)", "攻撃力 (×100)", "ATK (x100)", 0x119A66, 1, 100, longArrayOf(20000, 50000, 99900)),
                CharacterStatTemplate("防御力 (×100)", "防御力 (×100)", "DEF (x100)", 0x119ACA, 1, 100, longArrayOf(20000, 50000, 99900)),
                CharacterStatTemplate("魔法攻击 (×100)", "魔法攻撃 (×100)", "MATK (x100)", 0x119B2E, 1, 100, longArrayOf(20000, 50000, 99900)),
                CharacterStatTemplate("魔法防御 (×100)", "魔法防御 (×100)", "MDEF (x100)", 0x119B92, 1, 100, longArrayOf(20000, 50000, 99900)),
                CharacterStatTemplate("物理速度 (×100)", "物理速度 (×100)", "Phys Speed (x100)", 0x119D86, 1, 100, longArrayOf(20000, 50000, 99900)),
                CharacterStatTemplate("幸运 (×100)", "幸運 (×100)", "Luck (x100)", 0x119E4E, 1, 100, longArrayOf(20000, 50000, 99900))
            )
        ),
        CharacterModifierSpec(
            gameId = "himegari",
            minCharId = 1,
            maxCharId = 99,
            levelBase = 0x6930,
            flagBase = 0x0,
            activeMask = 0x0,
            activeValue = 0x0,
            recruitedMask = 0x0,
            characters = listOf(
                CharacterEntry(1, "艾米尔", "エミル", "Emil"),
                CharacterEntry(2, "莉莉(幼少)", "リリィ(幼少)", "Lily (Child)"),
                CharacterEntry(3, "莉莉(少女)", "リリィ(少女)", "Lily (Girl)"),
                CharacterEntry(4, "莉莉(成女)", "リリィ(成女)", "Lily (Adult)"),
                CharacterEntry(5, "希尔菲努", "シルフィーヌ", "Sylphine"),
                CharacterEntry(12, "艾丝特尔", "エステル", "Estelle")
            ),
            stats = listOf(
                CharacterStatTemplate("等级", "Lv", "Level", 0x6930, 1, 1, longArrayOf(30, 60, 99)),
                CharacterStatTemplate("经验值 (0-99)", "経験値 (0-99)", "EXP (0-99)", 0x6994, 1, 1, longArrayOf(50, 90, 99)),
                CharacterStatTemplate("最大HP", "最大HP", "Max HP", 0x6A03, 14, 1, longArrayOf(300, 600, 999)),
                CharacterStatTemplate("最大SP", "最大SP", "Max SP", 0x6A04, 14, 1, longArrayOf(50, 80, 100)),
                CharacterStatTemplate("物理攻击", "物理攻撃", "Phys ATK", 0x69FA, 14, 1, longArrayOf(100, 150, 199)),
                CharacterStatTemplate("物理防御", "物理防御", "Phys DEF", 0x69FB, 14, 1, longArrayOf(100, 150, 199)),
                CharacterStatTemplate("魔法攻击", "魔法攻撃", "Mag ATK", 0x69FC, 14, 1, longArrayOf(100, 150, 199)),
                CharacterStatTemplate("魔法防御", "魔法防御", "Mag DEF", 0x69FD, 14, 1, longArrayOf(100, 150, 199)),
                CharacterStatTemplate("速度", "速度", "Speed", 0x69FE, 14, 1, longArrayOf(100, 150, 199)),
                CharacterStatTemplate("捕获力", "捕獲力", "Capture Power", 0x6A01, 14, 1, longArrayOf(100, 150, 199)),
                CharacterStatTemplate("移动力", "移動力", "Move", 0x6A02, 14, 1, longArrayOf(6, 10, 15))
            )
        ),
        CharacterModifierSpec(
            gameId = "kamidori",
            minCharId = 1,
            maxCharId = 99,
            levelBase = 0x6432D,
            flagBase = 0x0,
            activeMask = 0x0,
            activeValue = 0x0,
            recruitedMask = 0x0,
            characters = listOf(
                CharacterEntry(1, "威尔", "ウィル", "Wil"),
                CharacterEntry(2, "尤艾拉", "ユエラ", "Yuela"),
                CharacterEntry(3, "艾米莉塔", "エミリッタ", "Emelita"),
                CharacterEntry(4, "赛拉维", "セラヴァルウィ", "Serawi")
            ),
            stats = listOf(
                CharacterStatTemplate("等级", "Lv", "Level", 0x6432D, 1, 1, longArrayOf(30, 60, 99)),
                CharacterStatTemplate("经验值 (0-99)", "経験値 (0-99)", "EXP (0-99)", 0x64391, 1, 1, longArrayOf(50, 90, 99)),
                CharacterStatTemplate("最大HP", "最大HP", "Max HP", 0x6471F, 14, 1, longArrayOf(200, 350, 500)),
                CharacterStatTemplate("最大SP", "最大SP", "Max SP", 0x64720, 14, 1, longArrayOf(50, 80, 100)),
                CharacterStatTemplate("物理攻击", "物理攻撃", "Phys ATK", 0x64717, 14, 1, longArrayOf(100, 150, 200)),
                CharacterStatTemplate("物理防御", "物理防御", "Phys DEF", 0x64718, 14, 1, longArrayOf(100, 150, 200)),
                CharacterStatTemplate("魔法攻击", "魔法攻撃", "Mag ATK", 0x64719, 14, 1, longArrayOf(100, 150, 200)),
                CharacterStatTemplate("魔法防御", "魔法防御", "Mag DEF", 0x6471A, 14, 1, longArrayOf(100, 150, 200)),
                CharacterStatTemplate("敏捷", "敏捷", "AGI", 0x6471B, 14, 1, longArrayOf(100, 150, 200)),
                CharacterStatTemplate("移动力", "移動力", "Move", 0x6471D, 14, 1, longArrayOf(6, 10, 15))
            )
        ),
        CharacterModifierSpec(
            gameId = "arterial",
            minCharId = 1,
            maxCharId = 99,
            levelBase = 0x3BA8,
            flagBase = 0x0,
            activeMask = 0x0,
            activeValue = 0x0,
            recruitedMask = 0x0,
            characters = listOf(
                CharacterEntry(1, "秀哉", "秀哉", "Shuya"),
                CharacterEntry(2, "美来", "美來", "Mirai"),
                CharacterEntry(3, "杏里咲", "杏里咲", "Anrisa"),
                CharacterEntry(4, "夏妮露", "シャネル", "Chanel"),
                CharacterEntry(5, "圆香", "まどか", "Madoka"),
                CharacterEntry(8, "沙夜音", "沙夜音", "Sayone"),
                CharacterEntry(52, "梅西夏", "メヒーシャ", "Mehisha"),
                CharacterEntry(63, "莉塔娜", "リターナ", "Ritana")
            ),
            stats = listOf(
                CharacterStatTemplate("等级", "Lv", "Level", 0x3BA8, 1, 1, longArrayOf(9, 20, 35)),
                CharacterStatTemplate("经验值", "経験値", "EXP", 0x3C0C, 1, 1, longArrayOf(1000, 5000, 9999)),
                CharacterStatTemplate("奥义等级 (1-9)", "奥義Lv (1-9)", "Ultimate Lv (1-9)", 0x3C70, 1, 1, longArrayOf(3, 6, 9))
            )
        ),
        CharacterModifierSpec(
            gameId = "koukaku",
            minCharId = 1,
            maxCharId = 999,
            levelBase = 0xF46B,
            flagBase = 0x0,
            activeMask = 0x0,
            activeValue = 0x0,
            recruitedMask = 0x0,
            characters = listOf(
                CharacterEntry(1, "维斯海特", "ヴァイスハイト", "Weissheit"),
                CharacterEntry(2, "莉赛露", "リセル", "Risell"),
                CharacterEntry(3, "阿尔", "アル", "Al"),
                CharacterEntry(4, "艾菲利亚", "エイフェリア", "Eiferia"),
                CharacterEntry(5, "琉恩", "リューン", "Ryune"),
                CharacterEntry(6, "奥尔凡", "オルファン", "Orphan"),
                CharacterEntry(7, "娜芙卡", "ナフカ", "Nafuka"),
                CharacterEntry(8, "加尔穆斯", "ガルムス", "Garmus"),
                CharacterEntry(9, "贝尔", "ベル", "Bell"),
                CharacterEntry(10, "吉尔塔尼亚", "ジルタニア", "Ziltania"),
                CharacterEntry(11, "丘兰德罗斯", "ギュランドロス", "Gyulandros"),
                CharacterEntry(12, "露伊涅", "ルイーネ", "Luine"),
                CharacterEntry(13, "艾尔米娜", "エルミナ", "Elmina")
            ),
            stats = listOf(
                CharacterStatTemplate("等级", "Lv", "Level", 0xF46B, 1, 1, longArrayOf(20, 50, 99)),
                CharacterStatTemplate("经验值 (0-99)", "経験値 (0-99)", "EXP (0-99)", 0xF853, 1, 1, longArrayOf(50, 90, 99)),
                CharacterStatTemplate("支配力 (0-1000)", "支配力 (0-1000)", "Dominion (0-1000)", 0x10023, 11, 1, longArrayOf(300, 600, 1000)),
                CharacterStatTemplate("最大HP (0-1000)", "HP (0-1000)", "HP (0-1000)", 0x10024, 11, 1, longArrayOf(300, 600, 1000)),
                CharacterStatTemplate("物理攻击 (0-100)", "物理攻撃 (0-100)", "Phys ATK (0-100)", 0x10025, 11, 1, longArrayOf(50, 80, 100)),
                CharacterStatTemplate("物理防御 (0-100)", "物理防御 (0-100)", "Phys DEF (0-100)", 0x10026, 11, 1, longArrayOf(50, 80, 100)),
                CharacterStatTemplate("魔法攻击 (0-100)", "魔法攻撃 (0-100)", "Mag ATK (0-100)", 0x10027, 11, 1, longArrayOf(50, 80, 100)),
                CharacterStatTemplate("魔法防御 (0-100)", "魔法防御 (0-100)", "Mag DEF (0-100)", 0x10028, 11, 1, longArrayOf(50, 80, 100)),
                CharacterStatTemplate("移动速度 (0-100)", "移動速度 (0-100)", "Move SPD (0-100)", 0x10029, 11, 1, longArrayOf(50, 80, 100)),
                CharacterStatTemplate("物理速度 (0-100)", "物理速度 (0-100)", "Phys SPD (0-100)", 0x1002A, 11, 1, longArrayOf(50, 80, 100)),
                CharacterStatTemplate("魔法速度 (0-100)", "魔法速度 (0-100)", "Mag SPD (0-100)", 0x1002B, 11, 1, longArrayOf(50, 80, 100)),
                CharacterStatTemplate("政治力 (0-100)", "政治 (0-100)", "Politics (0-100)", 0x1002D, 11, 1, longArrayOf(50, 80, 100))
            )
        ),
        CharacterModifierSpec(
            gameId = "ladea",
            minCharId = 1,
            maxCharId = 99,
            levelBase = 0x20790,
            flagBase = 0x0,
            activeMask = 0x0,
            activeValue = 0x0,
            recruitedMask = 0x0,
            characters = listOf(
                CharacterEntry(1, "赛利卡", "セリカ", "Celica"),
                CharacterEntry(3, "修莉", "シュリ", "Shuri"),
                CharacterEntry(5, "洛卡", "ロカ", "Roka"),
                CharacterEntry(23, "卡乌拉", "カウラ", "Kaura"),
                CharacterEntry(31, "蕾维亚", "レヴィア", "Levia"),
                CharacterEntry(32, "蕾芬", "レフィン", "Lefin"),
                CharacterEntry(40, "阿比鲁斯", "アビルース", "Abirus")
            ),
            stats = listOf(
                CharacterStatTemplate("等级", "Lv", "Level", 0x20790, 1, 1, longArrayOf(30, 60, 99)),
                CharacterStatTemplate("经验值", "経験値", "EXP", 0x207F4, 1, 1, longArrayOf(50000, 200000, 999999)),
                CharacterStatTemplate("当前HP", "現在HP", "Current HP", 0x20920, 1, 1, longArrayOf(999, 5000, 9999)),
                CharacterStatTemplate("当前MP", "現在MP", "Current MP", 0x209E8, 1, 1, longArrayOf(200, 500, 999)),
                CharacterStatTemplate("当前TP", "現在TP", "Current TP", 0x20AB0, 1, 1, longArrayOf(200, 500, 999)),
                CharacterStatTemplate("永久HP加成", "最大HP補正", "HP Bonus", 0x20C40, 18, 1, longArrayOf(500, 2000, 9999)),
                CharacterStatTemplate("永久MP加成 (上限999)", "最大MP補正", "MP Bonus", 0x20C41, 18, 1, longArrayOf(200, 500, 999)),
                CharacterStatTemplate("永久TP加成 (上限999)", "最大TP補正", "TP Bonus", 0x20C42, 18, 1, longArrayOf(200, 500, 999)),
                CharacterStatTemplate("永久物攻加成", "物攻補正", "Phys ATK Bonus", 0x20C43, 18, 1, longArrayOf(200, 500, 999)),
                CharacterStatTemplate("永久物防加成", "物防補正", "Phys DEF Bonus", 0x20C44, 18, 1, longArrayOf(200, 500, 999)),
                CharacterStatTemplate("永久魔攻加成", "魔攻補正", "Mag ATK Bonus", 0x20C47, 18, 1, longArrayOf(200, 500, 999)),
                CharacterStatTemplate("永久魔防加成", "魔防補正", "Mag DEF Bonus", 0x20C48, 18, 1, longArrayOf(200, 500, 999)),
                CharacterStatTemplate("物理速度加成 (0-99)", "物理速度補正", "Phys SPD Bonus", 0x20C4B, 18, 1, longArrayOf(30, 60, 99)),
                CharacterStatTemplate("精神速度加成 (0-99)", "精神速度補正", "Mental SPD Bonus", 0x20C4C, 18, 1, longArrayOf(30, 60, 99)),
                CharacterStatTemplate("凭依容量加成", "憑依容量補正", "Possession Cap Bonus", 0x20C4E, 18, 1, longArrayOf(50, 200, 999))
            )
        ),
        CharacterModifierSpec(
            gameId = "rhapsody",
            minCharId = 1,
            maxCharId = 99,
            levelBase = 0xA6CD8,
            flagBase = 0x0,
            activeMask = 0x0,
            activeValue = 0x0,
            recruitedMask = 0x0,
            characters = listOf(
                CharacterEntry(1, "艾璐巴拉多", "エルバラード", "Elbalado"),
                CharacterEntry(2, "拉维莉叶", "ラヴィリエ", "Ravirier"),
                CharacterEntry(3, "米丝特莉亚", "ミストリア", "Mystria"),
                CharacterEntry(11, "涅科露", "ネコル", "Necol"),
                CharacterEntry(12, "弗尔尼斯盖因", "フォルニスゲイン", "Fornisgain"),
                CharacterEntry(13, "莉谢", "リーシェ", "Lieshe"),
                CharacterEntry(14, "帕特拉", "パトラ", "Patra"),
                CharacterEntry(15, "古·兰迪奥", "グ・ランディオ", "Gu Landio"),
                CharacterEntry(16, "卡蕾玛", "カレマ", "Karema"),
                CharacterEntry(17, "纺", "ツムギ", "Tsumugi"),
                CharacterEntry(18, "格拉莉莎", "グラリッサ", "Glarissa"),
                CharacterEntry(19, "阿杜尔克菲尔", "アドゥルクフェル", "Adulkfer"),
                CharacterEntry(20, "普莉切诺", "プリチェノ", "Priceno"),
                CharacterEntry(21, "阿拉尔甘多", "アラルガンド", "Alargando"),
                CharacterEntry(22, "诺艾莉亚", "ノエリア", "Noelia"),
                CharacterEntry(29, "莉奥", "リヲ", "Riw"),
                CharacterEntry(30, "露特莉切", "ルトリーチェ", "Lutrice"),
                CharacterEntry(31, "奥斯蒂纳德", "オスティナード", "Ostinato"),
                CharacterEntry(32, "斯皮莉", "スピリ", "Spiri"),
                CharacterEntry(39, "E社娘", "エウシュリーちゃん", "Eushully-chan"),
                CharacterEntry(40, "黑E社娘", "Ｂエウシュリーちゃん", "B Eushully-chan")
            ),
            stats = listOf(
                CharacterStatTemplate("攻击盘面点", "攻撃盤面P", "ATK Board Pts", 0xA4A78, 4, 1, longArrayOf(100, 500, 999)),
                CharacterStatTemplate("魔力盘面点", "魔力盤面P", "MAG Board Pts", 0xA4A79, 4, 1, longArrayOf(100, 500, 999)),
                CharacterStatTemplate("命中盘面点", "命中盤面P", "HIT Board Pts", 0xA4A7A, 4, 1, longArrayOf(100, 500, 999)),
                CharacterStatTemplate("回避盘面点", "回避盤面P", "EVA Board Pts", 0xA4A7B, 4, 1, longArrayOf(100, 500, 999)),
                CharacterStatTemplate("锻炼HP", "鍛錬HP", "Training HP", 0xA6DA0, 3, 1, longArrayOf(200, 500, 999)),
                CharacterStatTemplate("锻炼攻击 (×3)", "鍛錬攻撃 (×3)", "Training ATK (x3)", 0xA6DA1, 3, 3, longArrayOf(150, 450, 999)),
                CharacterStatTemplate("锻炼魔力 (×3)", "鍛錬魔力 (×3)", "Training MAG (x3)", 0xA6DA2, 3, 3, longArrayOf(150, 450, 999)),
                CharacterStatTemplate("击破数", "撃破数", "Kill Count", 0xA6D3C, 1, 1, longArrayOf(50, 200, 999))
            )
        ),
        CharacterModifierSpec(
            gameId = "amayui",
            minCharId = 1,
            maxCharId = 99,
            levelBase = 0x7254C,
            flagBase = 0x0,
            activeMask = 0x0,
            activeValue = 0x0,
            recruitedMask = 0x0,
            characters = listOf(
                CharacterEntry(1, "阿瓦罗", "アヴァロ", "Avallo"),
                CharacterEntry(2, "菲娅", "フィア", "Fia"),
                CharacterEntry(3, "伊欧露", "イオル", "Ior"),
                CharacterEntry(4, "米凯尤", "ミケユ", "Mikeyu"),
                CharacterEntry(5, "基斯尼尔", "キスニル", "Kisnir"),
                CharacterEntry(7, "罗兹琳涅", "ロズリーヌ", "Roseline")
            ),
            stats = listOf(
                CharacterStatTemplate("等级", "Lv", "Level", 0x7254C, 1, 1, longArrayOf(30, 60, 99)),
                CharacterStatTemplate("经验值 (0-99)", "経験値 (0-99)", "EXP (0-99)", 0x725B0, 1, 1, longArrayOf(50, 90, 99)),
                CharacterStatTemplate("最大HP", "最大HP", "Max HP", 0x7293E, 13, 1, longArrayOf(300, 600, 999)),
                CharacterStatTemplate("最大SP", "最大SP", "Max SP", 0x7293F, 13, 1, longArrayOf(50, 100, 200)),
                CharacterStatTemplate("物理攻击", "物理攻撃", "Phys ATK", 0x72936, 13, 1, longArrayOf(100, 150, 200)),
                CharacterStatTemplate("物理防御", "物理防御", "Phys DEF", 0x72937, 13, 1, longArrayOf(100, 150, 200)),
                CharacterStatTemplate("魔法攻击", "魔法攻撃", "Mag ATK", 0x72938, 13, 1, longArrayOf(100, 150, 200)),
                CharacterStatTemplate("魔法防御", "魔法防御", "Mag DEF", 0x72939, 13, 1, longArrayOf(100, 150, 200)),
                CharacterStatTemplate("敏捷", "敏捷", "AGI", 0x7293A, 13, 1, longArrayOf(100, 150, 200)),
                CharacterStatTemplate("移动力", "移動力", "Move", 0x7293C, 13, 1, longArrayOf(6, 10, 15))
            )
        ),
        CharacterModifierSpec(
            gameId = "tenmei",
            minCharId = 1,
            maxCharId = 99,
            levelBase = 0xBC87C,
            flagBase = 0x0,
            activeMask = 0x0,
            activeValue = 0x0,
            recruitedMask = 0x0,
            characters = listOf(
                CharacterEntry(1, "克劳斯", "クラウス", "Klaus"),
                CharacterEntry(2, "赫尔米娜", "ヘルミィナ", "Hermina"),
                CharacterEntry(3, "尤莉安娜", "ユリアーナ", "Juliana"),
                CharacterEntry(4, "蕾吉妮亚", "レジーニア", "Reginia"),
                CharacterEntry(5, "露西艾尔", "ルシエル", "Luciel"),
                CharacterEntry(6, "梅维斯蕾因", "メイヴィスレイン", "Mavisrain"),
                CharacterEntry(7, "赛露玖", "セルージュ", "Seluge"),
                CharacterEntry(8, "梅兹", "メイズ", "Maze"),
                CharacterEntry(9, "艾尔薇尔", "エルヴィール", "Elvire"),
                CharacterEntry(10, "贝阿特丽丝", "ベアトリース", "Beatrice")
            ),
            stats = listOf(
                CharacterStatTemplate("等级", "Lv", "Level", 0xBC87C, 1, 1, longArrayOf(30, 60, 99)),
                CharacterStatTemplate("经验值 (0-99)", "経験値 (0-99)", "EXP (0-99)", 0xBCC64, 1, 1, longArrayOf(50, 90, 99)),
                CharacterStatTemplate("最大HP (×100)", "最大HP (×100)", "Max HP (x100)", 0xBD04C, 1, 100, longArrayOf(10000, 15000, 20000)),
                CharacterStatTemplate("最大SP (×100)", "最大SP (×100)", "Max SP (x100)", 0xBD434, 1, 100, longArrayOf(5000, 8000, 10000)),
                CharacterStatTemplate("腕力 (×100)", "腕力 (×100)", "STR (x100)", 0xBD81C, 7, 100, longArrayOf(3000, 6000, 9900)),
                CharacterStatTemplate("魔力 (×100)", "魔力 (×100)", "MAG (x100)", 0xBD81D, 7, 100, longArrayOf(3000, 6000, 9900)),
                CharacterStatTemplate("敏捷 (×100)", "敏捷 (×100)", "AGI (x100)", 0xBD81E, 7, 100, longArrayOf(3000, 6000, 9900)),
                CharacterStatTemplate("技巧 (×100)", "技巧 (×100)", "DEX (x100)", 0xBD81F, 7, 100, longArrayOf(3000, 6000, 9900)),
                CharacterStatTemplate("幸运 (×100)", "幸運 (×100)", "LUK (x100)", 0xBD820, 7, 100, longArrayOf(3000, 6000, 9900)),
                CharacterStatTemplate("防御 (×100)", "防御 (×100)", "DEF (x100)", 0xBD821, 7, 100, longArrayOf(3000, 6000, 9900)),
                CharacterStatTemplate("魔防 (×100)", "魔防 (×100)", "RES (x100)", 0xBD822, 7, 100, longArrayOf(3000, 6000, 9900))
            )
        ),
        CharacterModifierSpec(
            gameId = "labyrinth",
            minCharId = 1,
            maxCharId = 99,
            levelBase = 0x81BE0,
            flagBase = 0x0,
            activeMask = 0x0,
            activeValue = 0x0,
            recruitedMask = 0x0,
            characters = listOf(
                CharacterEntry(1, "阿瓦罗", "アヴァロ", "Avallo"),
                CharacterEntry(2, "菲娅", "フィア", "Fia"),
                CharacterEntry(3, "伊欧露", "イオル", "Ior"),
                CharacterEntry(4, "米凯尤", "ミケユ", "Mikeyu"),
                CharacterEntry(5, "基斯尼尔", "キスニル", "Kisnir"),
                CharacterEntry(13, "库娜", "クーナ", "Kuuna"),
                CharacterEntry(14, "安贝尔", "アンベル", "Amber"),
                CharacterEntry(15, "莉露", "リル", "Lil"),
                CharacterEntry(18, "露切", "ルーチェ", "Luce")
            ),
            stats = listOf(
                CharacterStatTemplate("等级", "Lv", "Level", 0x81BE0, 1, 1, longArrayOf(30, 60, 99)),
                CharacterStatTemplate("经验值 (0-99)", "経験値 (0-99)", "EXP (0-99)", 0x81C44, 1, 1, longArrayOf(50, 90, 99)),
                CharacterStatTemplate("最大HP", "最大HP", "Max HP", 0x81FD1, 12, 1, longArrayOf(300, 600, 999)),
                CharacterStatTemplate("最大SP", "最大SP", "Max SP", 0x81FD2, 12, 1, longArrayOf(50, 100, 200)),
                CharacterStatTemplate("物理攻击", "物理攻撃", "Phys ATK", 0x81FCA, 12, 1, longArrayOf(100, 150, 200)),
                CharacterStatTemplate("物理防御", "物理防御", "Phys DEF", 0x81FCB, 12, 1, longArrayOf(100, 150, 200)),
                CharacterStatTemplate("魔法攻击", "魔法攻撃", "Mag ATK", 0x81FCC, 12, 1, longArrayOf(100, 150, 200)),
                CharacterStatTemplate("魔法防御", "魔法防御", "Mag DEF", 0x81FCD, 12, 1, longArrayOf(100, 150, 200)),
                CharacterStatTemplate("敏捷", "敏捷", "AGI", 0x81FCE, 12, 1, longArrayOf(100, 150, 200)),
                CharacterStatTemplate("移动力", "移動力", "Move", 0x81FD0, 12, 1, longArrayOf(6, 10, 15))
            )
        ),
        CharacterModifierSpec(
            gameId = "hyakusen",
            minCharId = 1,
            maxCharId = 99,
            levelBase = 0x12EF13,
            flagBase = 0x12EEAF,
            activeMask = 0x30002,
            activeValue = 0x10002,
            recruitedMask = 0x2,
            characters = listOf(
                CharacterEntry(1, "马克", "マルク", "Mark"),
                CharacterEntry(2, "苏菲亚", "ソフィア", "Sophia"),
                CharacterEntry(3, "瑞理", "ルイリ", "Ruiri"),
                CharacterEntry(4, "罗兰", "ロラン", "Rolan"),
                CharacterEntry(5, "夏洛特", "シャルロット", "Charlotte"),
                CharacterEntry(6, "雅尔维娜", "アルヴィナ", "Alvina"),
                CharacterEntry(7, "艾尔梅斯", "エルネス", "Elness"),
                CharacterEntry(8, "鲁迪斯提格", "ルーデンステルグ", "Rudenstelg"),
                CharacterEntry(9, "瑟莉丝特拉维", "セレストラヴィ", "Celestelavie"),
                CharacterEntry(10, "维拉", "ヴェラ", "Vera"),
                CharacterEntry(16, "E社娘", "エウシュリーちゃん", "Eushully-chan"),
                CharacterEntry(17, "艾瑟莉亚", "アセリア", "Aetheria"),
                CharacterEntry(21, "赛拉瓦尔薇", "セラヴァルウィ", "Serawi")
            ),
            stats = listOf(
                CharacterStatTemplate("等级 (1-99)", "Lv (1-99)", "Level (1-99)", 0x12EF13, 1, 1, longArrayOf(30, 60, 99)),
                CharacterStatTemplate("经验值", "経験値", "EXP", 0x12EF77, 1, 1, longArrayOf(50000, 200000, 490000)),
                CharacterStatTemplate("信赖值 (0-999)", "信頼値 (0-999)", "Trust (0-999)", 0x14A55B, 1, 1, longArrayOf(100, 500, 999)),
                CharacterStatTemplate("当前HP (即时)", "現在HP", "Current HP", 0x12BB83, 1, 1, longArrayOf(1000, 5000, 9999)),
                CharacterStatTemplate("当前SP (即时)", "現在SP", "Current SP", 0x12BC4B, 1, 1, longArrayOf(30, 60, 99)),
                CharacterStatTemplate("永久HP加成 (换装同步)", "最大HP補正", "Perm Max HP Bonus", 0x12F0A3, 12, 1, longArrayOf(500, 2000, 5000)),
                CharacterStatTemplate("永久SP加成", "最大SP補正", "Perm Max SP Bonus", 0x12F0A4, 12, 1, longArrayOf(20, 50, 99)),
                CharacterStatTemplate("永久物攻加成", "物攻補正", "Perm Phys ATK Bonus", 0x12F0A7, 12, 1, longArrayOf(100, 300, 800)),
                CharacterStatTemplate("永久物防加成", "物防補正", "Perm Phys DEF Bonus", 0x12F0A8, 12, 1, longArrayOf(100, 300, 800)),
                CharacterStatTemplate("永久魔攻加成", "魔攻補正", "Perm Mag ATK Bonus", 0x12F0A9, 12, 1, longArrayOf(100, 300, 800)),
                CharacterStatTemplate("永久魔防加成", "魔防補正", "Perm Mag DEF Bonus", 0x12F0AA, 12, 1, longArrayOf(100, 300, 800)),
                CharacterStatTemplate("永久敏捷加成", "敏捷補正", "Perm AGI Bonus", 0x12F0AD, 12, 1, longArrayOf(20, 50, 99)),
                CharacterStatTemplate("永久咏唱加成", "詠唱補正", "Perm Cast SPD Bonus", 0x12F0AE, 12, 1, longArrayOf(20, 50, 99)),
                CharacterStatTemplate("永久命中加成", "命中補正", "Perm HIT Bonus", 0x12F0A5, 12, 1, longArrayOf(100, 300, 800)),
                CharacterStatTemplate("永久回避加成", "回避補正", "Perm EVA Bonus", 0x12F0A6, 12, 1, longArrayOf(100, 300, 800)),
                CharacterStatTemplate("永久幸运加成", "運補正", "Perm LUK Bonus", 0x12F0AB, 12, 1, longArrayOf(20, 50, 99)),
                CharacterStatTemplate("永久暴击加成", "痛打補正", "Perm CRIT Bonus", 0x12F0AC, 12, 1, longArrayOf(50, 100, 300))
            )
        ),
        CharacterModifierSpec(
            gameId = "tayuuta",
            minCharId = 1,
            maxCharId = 5,
            levelBase = 0x5F4D3,
            flagBase = 0x0,
            activeMask = 0x0,
            activeValue = 0x0,
            recruitedMask = 0x0,
            characters = listOf(
                CharacterEntry(1, "菲诺", "フィーノ", "Fino"),
                CharacterEntry(2, "塞菲莉亚", "セフィリア", "Sefiria"),
                CharacterEntry(3, "缪莉", "ミュリ", "Myuri")
            ),
            stats = listOf(
                CharacterStatTemplate("等级", "Lv", "Level", 0x5F4D3, 1, 1, longArrayOf(30, 60, 99)),
                CharacterStatTemplate("经验值", "経験値", "EXP", 0x5F3D7, 1, 1, longArrayOf(50000, 200000, 999999)),
                CharacterStatTemplate("最大HP (×10)", "最大HP (×10)", "Max HP (x10)", 0x5F4DF, 1, 10, longArrayOf(5000, 20000, 99990)),
                CharacterStatTemplate("最大MP (×10)", "最大MP (×10)", "Max MP (x10)", 0x5F4EB, 1, 10, longArrayOf(1000, 5000, 9990)),
                CharacterStatTemplate("最大SP (×10)", "最大SP (×10)", "Max SP (x10)", 0x5F4F7, 1, 10, longArrayOf(1000, 5000, 9990)),
                CharacterStatTemplate("物理攻击 (×10)", "物理攻撃 (×10)", "Phys ATK (x10)", 0x5F52D, 4, 10, longArrayOf(2000, 5000, 9990)),
                CharacterStatTemplate("魔法攻击 (×10)", "魔法攻撃 (×10)", "Mag ATK (x10)", 0x5F52E, 4, 10, longArrayOf(2000, 5000, 9990)),
                CharacterStatTemplate("物理防御 (×10)", "物理防御 (×10)", "Phys DEF (x10)", 0x5F545, 4, 10, longArrayOf(2000, 5000, 9990)),
                CharacterStatTemplate("魔法防御 (×10)", "魔法防御 (×10)", "Mag DEF (x10)", 0x5F546, 4, 10, longArrayOf(2000, 5000, 9990)),
                CharacterStatTemplate("物理命中 (×10)", "物理命中 (×10)", "Phys HIT (x10)", 0x5F4FD, 4, 10, longArrayOf(2000, 5000, 9990)),
                CharacterStatTemplate("物理回避 (×10)", "物理回避 (×10)", "Phys EVA (x10)", 0x5F515, 4, 10, longArrayOf(2000, 5000, 9990)),
                CharacterStatTemplate("负重上限 (×10)", "積載量 (×10)", "Carry Weight (x10)", 0x5F55D, 1, 10, longArrayOf(500, 1000, 9990))
            )
        ),
        CharacterModifierSpec(
            gameId = "genrin2",
            minCharId = 0,
            maxCharId = 99,
            levelBase = 0x1EA87,
            flagBase = 0x0,
            activeMask = 0x0,
            activeValue = 0x0,
            recruitedMask = 0x0,
            characters = listOf(
                CharacterEntry(0, "李维", "リウイ", "Liwei"),
                CharacterEntry(1, "伊莉娜", "イリーナ", "Irina"),
                CharacterEntry(2, "法米西露丝", "ファーミシルス", "Farmishils"),
                CharacterEntry(3, "卡莉安", "カーリアン", "Karian"),
                CharacterEntry(4, "蒂娜", "ティナ", "Tina"),
                CharacterEntry(6, "莉丝蒂", "リスティ", "Risty"),
                CharacterEntry(79, "艾克莉亚", "エクリア", "Eclia")
            ),
            stats = listOf(
                CharacterStatTemplate("等级 (1-50)", "Lv (1-50)", "Level (1-50)", 0x1EA87, 1, 1, longArrayOf(20, 35, 50)),
                CharacterStatTemplate("经验值 (0-99)", "経験値 (0-99)", "EXP (0-99)", 0x1F063, 1, 1, longArrayOf(50, 90, 99)),
                CharacterStatTemplate("忠诚度 (0-99)", "忠誠度 (0-99)", "Loyalty (0-99)", 0x1EAEB, 1, 1, longArrayOf(50, 80, 99)),
                CharacterStatTemplate("最大HP", "最大HP", "Max HP", 0x1EBB3, 1, 1, longArrayOf(200, 500, 999)),
                CharacterStatTemplate("最大MP (0-99)", "最大MP (0-99)", "Max MP (0-99)", 0x1EC7B, 1, 1, longArrayOf(30, 60, 99)),
                CharacterStatTemplate("最大SP (0-99)", "最大SP (0-99)", "Max SP (0-99)", 0x1ED43, 1, 1, longArrayOf(30, 60, 99)),
                CharacterStatTemplate("物理攻击 (×100)", "物理攻撃 (×100)", "Phys ATK (x100)", 0x1EDA7, 1, 100, longArrayOf(3000, 5000, 9900)),
                CharacterStatTemplate("物理防御 (×100)", "物理防御 (×100)", "Phys DEF (x100)", 0x1EE0B, 1, 100, longArrayOf(3000, 5000, 9900)),
                CharacterStatTemplate("魔法攻击 (×100)", "魔法攻撃 (×100)", "Mag ATK (x100)", 0x1EE6F, 1, 100, longArrayOf(3000, 5000, 9900)),
                CharacterStatTemplate("魔法防御 (×100)", "魔法防御 (×100)", "Mag DEF (x100)", 0x1EED3, 1, 100, longArrayOf(3000, 5000, 9900)),
                CharacterStatTemplate("敏捷性 (×100)", "敏捷性 (×100)", "AGI (x100)", 0x1EF37, 1, 100, longArrayOf(3000, 5000, 9900)),
                CharacterStatTemplate("幸运 (×100)", "運 (×100)", "LUK (x100)", 0x1EF9B, 1, 100, longArrayOf(3000, 5000, 9900)),
                CharacterStatTemplate("移动力", "移動力", "Movement", 0x1F76B, 1, 1, longArrayOf(8, 12, 15))
            )
        ),
        CharacterModifierSpec(
            gameId = "bg2",
            minCharId = 0,
            maxCharId = 19,
            levelBase = 0x1F5F9,
            flagBase = 0x0,
            activeMask = 0x0,
            activeValue = 0x0,
            recruitedMask = 0x0,
            characters = listOf(
                CharacterEntry(0, "赛利卡", "セリカ", "Celica"),
                CharacterEntry(1, "艾克莉亚", "エクリア", "Eclia"),
                CharacterEntry(2, "玛丽娜", "マリーニャ", "Marinya"),
                CharacterEntry(3, "修莉", "シュリ", "Shuri"),
                CharacterEntry(4, "萨莉亚", "サリア", "Saria"),
                CharacterEntry(5, "蕾维亚", "レヴィア", "Levia"),
                CharacterEntry(6, "洛卡", "ロカ", "Loka")
            ),
            stats = listOf(
                CharacterStatTemplate("经验值", "経験値", "EXP", 0x1F761, 1, 1, longArrayOf(50000, 200000, 999999)),
                CharacterStatTemplate("筋力 (STR)", "筋力 (STR)", "STR", 0x1F56D, 1, 1, longArrayOf(200, 500, 999)),
                CharacterStatTemplate("体力 (VIT)", "体力 (VIT)", "VIT", 0x1F581, 1, 1, longArrayOf(200, 500, 999)),
                CharacterStatTemplate("敏捷 (AGI)", "敏捷性 (AGI)", "AGI", 0x1F595, 1, 1, longArrayOf(200, 500, 999)),
                CharacterStatTemplate("器用 (DEX)", "器用度 (DEX)", "DEX", 0x1F5A9, 1, 1, longArrayOf(200, 500, 999)),
                CharacterStatTemplate("知性/魔力 (INT)", "知性 (INT)", "INT/MAG", 0x1F5BD, 1, 1, longArrayOf(200, 500, 999)),
                CharacterStatTemplate("精神 (MND)", "精神力 (MND)", "MND", 0x1F5D1, 1, 1, longArrayOf(200, 500, 999)),
                CharacterStatTemplate("魅力 (CHA)", "魅力 (CHA)", "CHA", 0x1F5E5, 1, 1, longArrayOf(200, 500, 999)),
                CharacterStatTemplate("最大HP倍率 (10=1x)", "最大HP倍率 (10=1x)", "Max HP Mult (10=1x)", 0x1F775, 1, 1, longArrayOf(20, 50, 100)),
                CharacterStatTemplate("当前HP", "現在HP", "Cur HP", 0x1F60D, 1, 1, longArrayOf(1000, 5000, 9999)),
                CharacterStatTemplate("当前MP", "現在MP", "Cur MP", 0x1F635, 1, 1, longArrayOf(200, 500, 999)),
                CharacterStatTemplate("当前SP", "現在SP", "Cur SP", 0x1F65D, 1, 1, longArrayOf(200, 500, 999))
            )
        )
    )

    private val byGameId = SPECS.associateBy { it.gameId }

    fun findByGameId(gameId: String?): CharacterModifierSpec? =
        if (gameId.isNullOrBlank()) null else byGameId[gameId]
}
