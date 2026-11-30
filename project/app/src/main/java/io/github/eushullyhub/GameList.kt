package io.github.eushullyhub

import android.content.Context
import java.io.File
import java.io.RandomAccessFile
import java.nio.charset.Charset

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
        if (pref == 932 || pref == 936) return pref
        if (hasMaiPatch) return 932
        return if (hasChinesePatchHint) 936 else 932
    }
}

object GameList {
    private val CP932: Charset by lazy {
        runCatching { Charset.forName("windows-31j") }.getOrElse { Charset.forName("Shift_JIS") }
    }

    fun readSys4IniHeader(dir: File): Sys4HeaderInfo? {
        val ini = findFileIgnoreCase(dir, "SYS4INI.BIN")
            ?: findFileIgnoreCase(dir, "SYS3INI.BIN")
            ?: return null
        if (!ini.isFile || ini.length() < 264L) return null
        return try {
            val buf = ByteArray(264)
            RandomAccessFile(ini, "r").use { raf ->
                raf.readFully(buf)
            }
            val rev = decodeZeroTerm(buf, 0, 8, Charsets.US_ASCII).trim()
            if (!rev.startsWith("S4IC") && !rev.startsWith("S3IC")) return null
            val title = decodeZeroTerm(buf, 8, 256, CP932).trim()
            Sys4HeaderInfo(rev, title, ini)
        } catch (_: Exception) {
            null
        }
    }

    fun detectMaiPatch(gameRoot: File): Boolean {
        val maiDir = gameRoot.listFiles()?.firstOrNull {
            it.isDirectory && it.name.equals("mai", ignoreCase = true)
        } ?: return false
        val hasWordMai = maiDir.listFiles()?.any {
            it.isFile && it.name.equals("word.mai", ignoreCase = true) && it.length() >= 65536L
        } == true
        val hasSc = maiDir.listFiles()?.any {
            it.isDirectory && it.name.equals("sc", ignoreCase = true)
        } == true
        return hasWordMai || hasSc
    }

    fun detectChinesePatchHint(gameRoot: File): Boolean {
        if (detectMaiPatch(gameRoot)) return true
        val names = gameRoot.list()?.map { it.lowercase() }?.toSet() ?: return false
        if ("jprun.dll" in names || "winhook.dll" in names || "cn_patch.marker" in names || "age_cn.exe" in names || "age_chs.exe" in names || "maihh.dll" in names) return true
        if (names.any { it.contains("汉化") || it.contains("chs") || it.contains("_cn.") }) return true
        return false
    }

    fun findSys4GameRoot(dir: File, maxDepth: Int = 3): Pair<File, Sys4HeaderInfo>? {
        if (!dir.isDirectory) return null
        readSys4IniHeader(dir)?.let { return dir to it }
        if (maxDepth <= 0) return null
        val children = dir.listFiles()?.filter { it.isDirectory }?.sortedBy { it.name } ?: return null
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
            gamesDir.listFiles()?.filter { it.isDirectory && !it.name.startsWith(".") }?.sortedBy { it.name }?.forEach { folder ->
                val found = findSys4GameRoot(folder, maxDepth = 3) ?: return@forEach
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
                        customEntries += InstalledGame(
                            customDesc, root, header,
                            detectChinesePatchHint(root),
                            detectMaiPatch(root)
                        )
                    }
                }
            }
        }

        val builtIn = GameCatalog.GAMES.map { desc ->
            val found = detectedById[desc.id]
            InstalledGame(
                descriptor = desc,
                gameRoot = found?.first,
                header = found?.second,
                hasChinesePatchHint = found?.first?.let { detectChinesePatchHint(it) } ?: false,
                hasMaiPatch = found?.first?.let { detectMaiPatch(it) } ?: false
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
            GameSortMode.INSTALLED -> all.sortedWith(
                compareByDescending<InstalledGame> { it.isInstalled }
                    .thenBy { catalogIndex(it) }
            )
            GameSortMode.CATALOG -> all.sortedWith(
                compareByDescending<InstalledGame> { it.isInstalled }
                    .thenBy { catalogIndex(it) }
            )
        }
    }

    private fun catalogIndex(game: InstalledGame): Int {
        val idx = GameCatalog.GAMES.indexOfFirst { it.id == game.descriptor.id }
        return if (idx < 0) 999 else idx
    }

    fun findInstalledById(context: Context, id: String): InstalledGame? =
        scanAll(context, GameSortMode.CATALOG).firstOrNull { it.descriptor.id == id }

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

    private fun findFileIgnoreCase(dir: File, name: String): File? =
        dir.listFiles()?.firstOrNull { it.isFile && it.name.equals(name, ignoreCase = true) }

    private fun decodeZeroTerm(buf: ByteArray, offset: Int, maxLen: Int, cs: Charset): String {
        var len = 0
        while (len < maxLen && buf[offset + len].toInt() != 0) len++
        return String(buf, offset, len, cs)
    }
}
