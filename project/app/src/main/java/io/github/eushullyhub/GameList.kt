package io.github.eushullyhub

import android.content.Context
import java.io.File
import java.io.RandomAccessFile
import java.nio.charset.Charset
import java.util.Locale

data class Sys4HeaderInfo(
    val revision: String,
    val title: String,
    val sys4IniFile: File
)

data class InstalledGame(
    val descriptor: GameDescriptor,
    val gameRoot: File?,
    val header: Sys4HeaderInfo?,
    val hasChinesePatchHint: Boolean,
    val hasMaiPatch: Boolean = false
) {
    val isInstalled: Boolean get() = gameRoot != null && header != null

    fun effectiveCodePage(context: Context): Int {
        val pref = AppSettings.getGameCodePage(context, descriptor.id)
        if (pref == 932 || pref == 936 || pref == 65001) return pref
        if (hasMaiPatch) return 932
        return 0
    }
}

object GameList {
    private val CP932: Charset by lazy {
        runCatching { Charset.forName("windows-31j") }.getOrElse { Charset.forName("Shift_JIS") }
    }
    private val GBK: Charset by lazy {
        runCatching { Charset.forName("GBK") }.getOrElse { Charsets.UTF_8 }
    }

    private val NON_ROOT_SUBDIRS = setOf(
        "mai", "savedata", "directx", "redist", "__macosx",
        "movie", "bgm", "se", "voice", ".eushullyhub_backup", ".git"
    )

    private data class EncodingScore(
        var gb2312L1: Int = 0,
        var gb2312L2: Int = 0,
        var gb2312Punct: Int = 0,
        var gbkExt: Int = 0,
        var gbkInvalid: Int = 0,
        var sjisKana: Int = 0,
        var sjisKanji: Int = 0,
        var sjisHalfKana: Int = 0,
        var sjisInvalid: Int = 0,
        var utf8Cjk: Int = 0,
        var utf8Kana: Int = 0,
        var utf8Punct: Int = 0,
        var utf8Invalid: Int = 0
    )

    fun parseSys4IniHeaderBytes(buf: ByteArray): Pair<String, String>? {
        if (buf.size < 264) return null
        val isSys5 = buf.size >= 480 &&
            buf[0] == 'S'.code.toByte() && buf[1].toInt() == 0 &&
            buf[2] == '5'.code.toByte() && buf[3].toInt() == 0 &&
            buf[4] == 'I'.code.toByte() && buf[5].toInt() == 0 &&
            (buf[6] == 'C'.code.toByte() || buf[6] == 'N'.code.toByte()) && buf[7].toInt() == 0
        if (isSys5) {
            val rev = decodeZeroTermUtf16Le(buf, 0, 16).trim()
            val title = decodeZeroTermUtf16Le(buf, 16, 0x1D0).trim()
            return rev to title
        }
        val rev = decodeZeroTerm(buf, 0, 8, Charsets.US_ASCII).trim()
        if (!rev.startsWith("S4IC") && !rev.startsWith("S3IC")) return null
        var titleLen = 0
        while (titleLen < 256 && buf[8 + titleLen].toInt() != 0) titleLen++
        val titleCs = if (titleLen >= 4) {
            val score = EncodingScore()
            if (scoreTextRun(buf, 8, 8 + titleLen, score)) {
                when {
                    score.utf8Invalid == 0 && score.utf8Cjk >= 2 && score.utf8Cjk > score.utf8Kana * 4 -> Charsets.UTF_8
                    score.gbkInvalid == 0 &&
                        score.sjisKana == 0 &&
                        score.gb2312L1 >= 2 &&
                        (score.gbkExt == 0 || score.sjisInvalid > 0 || score.sjisHalfKana >= 2) -> GBK
                    else -> CP932
                }
            } else CP932
        } else CP932
        val title = String(buf, 8, titleLen, titleCs).trim()
        return rev to title
    }

    private fun findSys4IniFile(dir: File): File? {
        File(dir, "SYS5INI.BIN").let { if (it.isFile) return it }
        File(dir, "sys5ini.bin").let { if (it.isFile) return it }
        File(dir, "SYS4INI.BIN").let { if (it.isFile) return it }
        File(dir, "sys4ini.bin").let { if (it.isFile) return it }
        File(dir, "SYS3INI.BIN").let { if (it.isFile) return it }
        File(dir, "sys3ini.bin").let { if (it.isFile) return it }
        val names = dir.list() ?: return null
        var sys4Match: String? = null
        var sys3Match: String? = null
        for (n in names) {
            if (n.equals("SYS5INI.BIN", ignoreCase = true)) {
                val f = File(dir, n)
                if (f.isFile) return f
            } else if (sys4Match == null && n.equals("SYS4INI.BIN", ignoreCase = true)) {
                sys4Match = n
            } else if (sys3Match == null && n.equals("SYS3INI.BIN", ignoreCase = true)) {
                sys3Match = n
            }
        }
        return (sys4Match ?: sys3Match)?.let { File(dir, it) }?.takeIf { it.isFile }
    }

    fun readSys4IniHeader(dir: File): Sys4HeaderInfo? {
        val ini = findSys4IniFile(dir) ?: return null
        val fileLen = ini.length()
        if (fileLen < 264L) return null
        return try {
            val readLen = minOf(480L, fileLen).toInt()
            val buf = ByteArray(readLen)
            RandomAccessFile(ini, "r").use { raf ->
                raf.readFully(buf)
            }
            val (rev, title) = parseSys4IniHeaderBytes(buf) ?: return null
            Sys4HeaderInfo(rev, title, ini)
        } catch (_: Exception) {
            null
        }
    }

    fun detectMaiPatch(gameRoot: File): Boolean {
        val maiDir = File(gameRoot, "mai").takeIf { it.isDirectory }
            ?: File(gameRoot, "MAI").takeIf { it.isDirectory }
            ?: gameRoot.listFiles()?.firstOrNull {
                it.isDirectory && it.name.equals("mai", ignoreCase = true)
            } ?: return false
        val directWord = File(maiDir, "word.mai")
        if (directWord.isFile && directWord.length() >= 65536L) return true
        if (File(maiDir, "sc").isDirectory) return true
        val entries = maiDir.listFiles() ?: return false
        for (entry in entries) {
            if (entry.isFile && entry.name.equals("word.mai", ignoreCase = true) && entry.length() >= 65536L) {
                return true
            }
            if (entry.isDirectory && entry.name.equals("sc", ignoreCase = true)) {
                return true
            }
        }
        return false
    }

    fun detectChinesePatchHint(gameRoot: File, hasMai: Boolean = detectMaiPatch(gameRoot)): Boolean {
        if (hasMai) return true
        if (File(gameRoot, "cn_patch.marker").isFile) return true
        return sampleLooksGbk(gameRoot)
    }

    /**
     * Inspects actual bytes of SYS4INI.BIN/SYS3INI.BIN title and loose AGE script `.BIN` files
     * to detect genuine GBK Chinese patches without false positives on Japanese CP932 games.
     */
    fun sampleLooksGbk(gameRoot: File): Boolean {
        if (!gameRoot.isDirectory) return false

        // 1. Check SYS5INI.BIN / SYS4INI.BIN / SYS3INI.BIN title bytes
        val ini = findSys4IniFile(gameRoot)
        if (ini != null && ini.length() >= 264L) {
            val sys5Chinese = runCatching {
                val readLen = minOf(480L, ini.length()).toInt()
                val buf = ByteArray(readLen)
                RandomAccessFile(ini, "r").use { it.readFully(buf) }
                val parsed = parseSys4IniHeaderBytes(buf) ?: return@runCatching null
                if (parsed.first.startsWith("S5")) {
                    val title = parsed.second
                    var cjk = 0
                    var kana = 0
                    for (ch in title) {
                        val cp = ch.code
                        if (cp in 0x4E00..0x9FFF || cp in 0x3400..0x4DBF) cjk++
                        else if (cp in 0x3040..0x30FF) kana++
                    }
                    return@runCatching cjk >= 2 && kana == 0
                }
                var len = 0
                while (len < 256 && buf[8 + len].toInt() != 0) len++
                if (len < 4) return@runCatching false
                val score = EncodingScore().also { scoreTextRun(buf, 8, 8 + len, it) }
                val titleUtf8Cn = score.utf8Invalid == 0 &&
                    score.utf8Cjk >= 2 &&
                    score.utf8Cjk > score.utf8Kana * 4
                val titleGbkCn = score.gbkInvalid == 0 &&
                    score.sjisKana == 0 &&
                    score.gb2312L1 >= 2 &&
                    (score.gbkExt == 0 || score.sjisInvalid > 0 || score.sjisHalfKana >= 2)
                titleUtf8Cn || titleGbkCn
            }.getOrNull()
            if (sys5Chinese == true) return true
        }

        // 2. Sample up to 3 loose AGE script `.BIN` files (magic SYS4/SYS3, inline strings XOR 0xFF)
        val binCandidates = gameRoot.listFiles()
            ?.filter { f ->
                if (!f.isFile) return@filter false
                val low = f.name.lowercase(Locale.ROOT)
                low.endsWith(".bin") &&
                    low != "sys5ini.bin" &&
                    low != "sys5rk.bin" &&
                    low != "sys5ab.bin" &&
                    low != "sys4ini.bin" &&
                    low != "sys3ini.bin" &&
                    low != "sys4rk.bin" &&
                    f.length() in 64L..(8L * 1024L * 1024L)
            }
            ?.sortedByDescending { it.length() }
            ?.take(3)
            .orEmpty()

        if (binCandidates.isEmpty()) return false

        val scriptScore = EncodingScore()
        for (binFile in binCandidates) {
            runCatching {
                RandomAccessFile(binFile, "r").use { raf ->
                    val magic = ByteArray(4)
                    raf.readFully(magic)
                    val isSys = magic[0] == 'S'.code.toByte() &&
                        magic[1] == 'Y'.code.toByte() &&
                        magic[2] == 'S'.code.toByte() &&
                        (magic[3] == '4'.code.toByte() || magic[3] == '3'.code.toByte())
                    if (!isSys) return@runCatching
                    val fileLen = raf.length()
                    val bodyStart = 0x3CL
                    if (fileLen <= bodyStart + 16L) return@runCatching
                    val sampleStart = maxOf(bodyStart, fileLen - 65536L)
                    val sampleLen = (fileLen - sampleStart).toInt()
                    val data = ByteArray(sampleLen)
                    raf.seek(sampleStart)
                    raf.readFully(data)
                    for (i in data.indices) {
                        data[i] = (data[i].toInt() xor 0xFF).toByte()
                    }
                    var runStart = -1
                    for (i in 0..data.size) {
                        val isZero = i == data.size || data[i].toInt() == 0
                        if (!isZero) {
                            if (runStart < 0) runStart = i
                        } else if (runStart >= 0) {
                            if (i - runStart >= 6) {
                                scoreTextRun(data, runStart, i, scriptScore)
                            }
                            runStart = -1
                        }
                    }
                }
            }
        }

        val gbCommon = scriptScore.gb2312L1 + scriptScore.gb2312Punct
        val gbTotal = gbCommon + scriptScore.gb2312L2 + scriptScore.gbkExt
        val looksGbk = scriptScore.gb2312L1 >= 12 &&
            scriptScore.gb2312L1 > scriptScore.sjisKana * 6 &&
            gbCommon > scriptScore.gbkExt &&
            scriptScore.gbkInvalid * 20 <= gbTotal &&
            scriptScore.sjisHalfKana > scriptScore.sjisKanji * 2

        val utf8Total = scriptScore.utf8Cjk + scriptScore.utf8Punct + scriptScore.utf8Kana
        val looksUtf8Cn = scriptScore.utf8Cjk >= 12 &&
            scriptScore.utf8Cjk > scriptScore.utf8Kana * 4 &&
            scriptScore.utf8Invalid * 20 <= utf8Total

        return looksGbk || looksUtf8Cn
    }

    private fun scoreTextRun(buf: ByteArray, start: Int, end: Int, out: EncodingScore): Boolean {
        var highBytes = 0
        for (i in start until end) {
            val b = buf[i].toInt() and 0xFF
            if (b < 0x20 && b != 0x09 && b != 0x0A && b != 0x0D) return false
            if (b == 0x7F) return false
            if (b >= 0x80) highBytes++
        }
        if (highBytes < 4) return false

        var gbL1 = 0
        var gbL2 = 0
        var gbPunct = 0
        var gbkExt = 0
        var gbkInv = 0
        var i = start
        while (i < end) {
            val b0 = buf[i].toInt() and 0xFF
            if (b0 < 0x80) {
                i++
            } else if (b0 in 0x81..0xFE && i + 1 < end) {
                val b1 = buf[i + 1].toInt() and 0xFF
                if (b1 in 0x40..0xFE && b1 != 0x7F) {
                    when {
                        b0 in 0xB0..0xD7 && b1 in 0xA1..0xFE && !(b0 == 0xD7 && b1 >= 0xFA) -> gbL1++
                        b0 in 0xD8..0xF7 && b1 in 0xA1..0xFE -> gbL2++
                        b0 in 0xA1..0xA9 && b1 in 0xA1..0xFE -> gbPunct++
                        else -> gbkExt++
                    }
                    i += 2
                } else {
                    gbkInv++
                    i++
                }
            } else {
                gbkInv++
                i++
            }
        }

        var sjKana = 0
        var sjKanji = 0
        var sjHalf = 0
        var sjInv = 0
        i = start
        while (i < end) {
            val b0 = buf[i].toInt() and 0xFF
            if (b0 < 0x80) {
                i++
            } else if (b0 in 0xA1..0xDF) {
                sjHalf++
                i++
            } else if ((b0 in 0x81..0x9F || b0 in 0xE0..0xFC) && i + 1 < end) {
                val b1 = buf[i + 1].toInt() and 0xFF
                if (b1 in 0x40..0xFC && b1 != 0x7F) {
                    when {
                        b0 == 0x82 && b1 in 0x9F..0xF1 -> sjKana++
                        b0 == 0x83 && b1 in 0x40..0x96 -> sjKana++
                        b0 in 0x88..0x9F || b0 in 0xE0..0xEA -> sjKanji++
                    }
                    i += 2
                } else {
                    sjInv++
                    i++
                }
            } else {
                sjInv++
                i++
            }
        }

        var u8Cjk = 0
        var u8Kana = 0
        var u8Punct = 0
        var u8Inv = 0
        i = start
        while (i < end) {
            val b0 = buf[i].toInt() and 0xFF
            if (b0 < 0x80) {
                i++
            } else if (b0 in 0xC2..0xDF && i + 1 < end) {
                val b1 = buf[i + 1].toInt() and 0xFF
                if ((b1 and 0xC0) == 0x80) {
                    i += 2
                } else {
                    u8Inv++
                    i++
                }
            } else if (b0 in 0xE0..0xEF && i + 2 < end) {
                val b1 = buf[i + 1].toInt() and 0xFF
                val b2 = buf[i + 2].toInt() and 0xFF
                val validCont = (b1 and 0xC0) == 0x80 && (b2 and 0xC0) == 0x80
                val overlong = b0 == 0xE0 && b1 < 0xA0
                val surrogate = b0 == 0xED && b1 >= 0xA0
                if (validCont && !overlong && !surrogate) {
                    val cp = ((b0 and 0x0F) shl 12) or ((b1 and 0x3F) shl 6) or (b2 and 0x3F)
                    when {
                        cp in 0x4E00..0x9FFF || cp in 0x3400..0x4DBF || cp in 0xF900..0xFAFF -> u8Cjk++
                        cp in 0x3040..0x30FF || cp in 0xFF61..0xFF9F -> u8Kana++
                        cp in 0x3000..0x303F || cp in 0xFF01..0xFF60 || cp in 0x2010..0x203F || cp in 0xFE30..0xFE4F -> u8Punct++
                    }
                    i += 3
                } else {
                    u8Inv++
                    i++
                }
            } else if (b0 in 0xF0..0xF4 && i + 3 < end) {
                val b1 = buf[i + 1].toInt() and 0xFF
                val b2 = buf[i + 2].toInt() and 0xFF
                val b3 = buf[i + 3].toInt() and 0xFF
                val validCont = (b1 and 0xC0) == 0x80 && (b2 and 0xC0) == 0x80 && (b3 and 0xC0) == 0x80
                val overlong = b0 == 0xF0 && b1 < 0x90
                val tooHigh = b0 == 0xF4 && b1 >= 0x90
                if (validCont && !overlong && !tooHigh) {
                    val cp = ((b0 and 0x07) shl 18) or ((b1 and 0x3F) shl 12) or ((b2 and 0x3F) shl 6) or (b3 and 0x3F)
                    if (cp in 0x20000..0x2FA1F) u8Cjk++
                    i += 4
                } else {
                    u8Inv++
                    i++
                }
            } else {
                u8Inv++
                i++
            }
        }

        if (gbkInv > 0 && sjInv > 0 && u8Inv > 0) return false
        if (gbkInv == 0 || sjInv == 0) {
            out.gb2312L1 += gbL1
            out.gb2312L2 += gbL2
            out.gb2312Punct += gbPunct
            out.gbkExt += gbkExt
            out.gbkInvalid += gbkInv
            out.sjisKana += sjKana
            out.sjisKanji += sjKanji
            out.sjisHalfKana += sjHalf
            out.sjisInvalid += sjInv
        }
        out.utf8Cjk += u8Cjk
        out.utf8Kana += u8Kana
        out.utf8Punct += u8Punct
        out.utf8Invalid += u8Inv
        return true
    }

    fun findSys4GameRoot(dir: File, maxDepth: Int = 3): Pair<File, Sys4HeaderInfo>? {
        if (!dir.isDirectory) return null
        readSys4IniHeader(dir)?.let { return dir to it }
        if (maxDepth <= 0) return null
        val children = dir.listFiles()
            ?.filter { child ->
                child.isDirectory &&
                    !child.name.startsWith(".") &&
                    child.name.lowercase(Locale.ROOT) !in NON_ROOT_SUBDIRS
            }
            ?.sortedBy { it.name }
            ?: return null
        for (child in children) {
            findSys4GameRoot(child, maxDepth - 1)?.let { return it }
        }
        return null
    }

    fun scanAll(context: Context, sortMode: GameSortMode = AppSettings.getGameSortMode(context)): List<InstalledGame> {
        val detectedById = mutableMapOf<String, Pair<File, Sys4HeaderInfo>>()
        val customEntries = mutableListOf<InstalledGame>()
        val seenCustomIds = HashSet<String>()

        for (gamesDir in AppStorage.gameRoots(context)) {
            val folders = gamesDir.listFiles()
                ?.filter { it.isDirectory && !it.name.startsWith(".") }
                ?.sortedWith(compareByDescending<File> { GameCatalog.isBuiltInGameId(it.name) }.thenBy { it.name })
                ?: continue
            for (folder in folders) {
                val found = findSys4GameRoot(folder, maxDepth = 3) ?: continue
                val (root, header) = found
                val desc = GameCatalog.findByCatalog(header.revision, header.title)
                    ?: GameCatalog.findById(folder.name)
                if (desc != null) {
                    detectedById.putIfAbsent(desc.id, root to header)
                } else {
                    val customId = "custom_" + folder.name.lowercase().replace(Regex("[^a-z0-9_]"), "_")
                    if (seenCustomIds.add(customId)) {
                        val customDesc = GameDescriptor(
                            id = customId,
                            titleZh = header.title.ifBlank { folder.name },
                            titleJa = header.title.ifBlank { folder.name },
                            titleEn = header.title.ifBlank { folder.name },
                            engineBuild = header.revision,
                            catalogRevision = header.revision,
                            catalogTitle = header.title,
                            accentColor = 0xFF64748B.toInt(),
                            iconFrameColor = 0xFF283244.toInt(),
                            monogram = "AGE"
                        )
                        val hasMai = detectMaiPatch(root)
                        val hasCn = detectChinesePatchHint(root, hasMai)
                        customEntries += InstalledGame(customDesc, root, header, hasCn, hasMai)
                    }
                }
            }
        }

        val builtIn = GameCatalog.GAMES.map { desc ->
            val found = detectedById[desc.id]
            val root = found?.first
            val hasMai = root?.let { detectMaiPatch(it) } ?: false
            val hasCn = root?.let { detectChinesePatchHint(it, hasMai) } ?: false
            InstalledGame(
                descriptor = desc,
                gameRoot = root,
                header = found?.second,
                hasChinesePatchHint = hasCn,
                hasMaiPatch = hasMai
            )
        }

        val all = builtIn + customEntries
        return when (sortMode) {
            GameSortMode.NAME -> all.sortedWith(
                compareBy<InstalledGame> { it.descriptor.localizedTitle(context).lowercase() }
            )
            GameSortMode.RELEASE_DATE -> all.sortedWith(
                compareByDescending<InstalledGame> { it.descriptor.releaseYear }
                    .thenBy { catalogIndex(it) }
            )
            GameSortMode.CATALOG -> all.sortedWith(
                compareByDescending<InstalledGame> { it.isInstalled }
                    .thenByDescending { GameCatalog.hasChineseTranslation(context, it) }
                    .thenBy { catalogIndex(it) }
            )
        }
    }

    private fun catalogIndex(game: InstalledGame): Int {
        val idx = GameCatalog.GAMES.indexOfFirst { it.id == game.descriptor.id }
        return if (idx < 0) 999 else idx
    }

    fun findInstalledById(context: Context, id: String): InstalledGame? {
        if (id.isBlank()) return null
        val builtInDesc = GameCatalog.findById(id)
        if (builtInDesc != null) {
            // Preserve the exact same precedence as scanAll(): public root before private root,
            // and within each root check the exact ID-named directory first, then remaining folders sorted by name.
            for (gamesDir in AppStorage.gameRoots(context)) {
                val exactDir = File(gamesDir, id)
                if (exactDir.isDirectory) {
                    val found = findSys4GameRoot(exactDir, maxDepth = 3)
                    if (found != null) {
                        val (root, header) = found
                        val matched = GameCatalog.findByCatalog(header.revision, header.title)
                            ?: GameCatalog.findById(exactDir.name)
                        if (matched?.id == id) {
                            val hasMai = detectMaiPatch(root)
                            val hasCn = detectChinesePatchHint(root, hasMai)
                            return InstalledGame(builtInDesc, root, header, hasCn, hasMai)
                        }
                    }
                }
                val others = gamesDir.listFiles()
                    ?.filter { it.isDirectory && !it.name.startsWith(".") && it.name != id }
                    ?.sortedWith(compareByDescending<File> { GameCatalog.isBuiltInGameId(it.name) }.thenBy { it.name })
                    ?: continue
                for (folder in others) {
                    val found = findSys4GameRoot(folder, maxDepth = 3) ?: continue
                    val (root, header) = found
                    val matched = GameCatalog.findByCatalog(header.revision, header.title)
                        ?: GameCatalog.findById(folder.name)
                    if (matched?.id == id) {
                        val hasMai = detectMaiPatch(root)
                        val hasCn = detectChinesePatchHint(root, hasMai)
                        return InstalledGame(builtInDesc, root, header, hasCn, hasMai)
                    }
                }
            }
            return InstalledGame(builtInDesc, null, null, false, false)
        }
        return scanAll(context, GameSortMode.CATALOG).firstOrNull { it.descriptor.id == id }
    }

    fun deleteGame(context: Context, game: InstalledGame): Boolean {
        val root = game.gameRoot ?: return false
        for (gamesDir in AppStorage.gameRoots(context)) {
            val canonGames = gamesDir.canonicalFile
            var target = root.canonicalFile
            while (target.parentFile != null && target.parentFile != canonGames) {
                target = target.parentFile!!
            }
            if (target.parentFile == canonGames) {
                return target.deleteRecursively()
            }
        }
        return root.deleteRecursively()
    }

    private fun decodeZeroTerm(buf: ByteArray, offset: Int, maxLen: Int, cs: Charset): String {
        var len = 0
        while (len < maxLen && buf[offset + len].toInt() != 0) len++
        return String(buf, offset, len, cs)
    }

    private fun decodeZeroTermUtf16Le(buf: ByteArray, offset: Int, maxLen: Int): String {
        var len = 0
        while (len + 1 < maxLen && !(buf[offset + len].toInt() == 0 && buf[offset + len + 1].toInt() == 0)) {
            len += 2
        }
        return String(buf, offset, len, Charsets.UTF_16LE)
    }
}
