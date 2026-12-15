package io.github.eushullyhub

import android.content.ContentResolver
import android.content.Context
import android.net.Uri
import android.provider.OpenableColumns
import java.io.File
import java.io.IOException
import java.util.Locale

/**
 * Per-game font selection plus the shared font library that lives next to the
 * `games` and `saves` directories (`<storage>/fonts`).
 *
 * The selected file name is persisted per game key; the file itself stays in the
 * shared library so the same font can be reused by multiple games.
 */
object GameFontSettings {
    private const val PREFS_NAME = "eushullyhub_settings"
    private const val KEY_PREFIX = "hub_game_font_"
    private const val IMPORT_TMP_PREFIX = ".font_import_"
    private const val ACTIVE_FONT_DIR_NAME = "active_font"
    private const val ACTIVE_SANS_NAME = "NotoSansCJK-Regular.ttc"
    private const val ACTIVE_SERIF_NAME = "NotoSerifCJK-Regular.ttc"
    private const val ACTIVE_MARKER_NAME = ".source_meta"
    const val FONTS_DIR_NAME = "fonts"

    /** Extensions FreeType can open from a plain file path. */
    private val SUPPORTED_EXTENSIONS = setOf("ttf", "otf", "ttc", "otc")

    /** Key used to store one game's selection: the game directory name or game ID. */
    fun gameKey(gameDir: File?): String? = gameDir?.name?.takeIf { it.isNotBlank() }

    /** Non-empty marker persisted for the running `:game` process so relaunch detection distinguishes default from absent. */
    fun runningMarkerValue(fontPath: String?): String =
        fontPath?.trim()?.takeIf { it.isNotEmpty() } ?: "default"

    fun isSupportedFontName(fileName: String?): Boolean {
        val name = fileName?.trim().orEmpty()
        val dot = name.lastIndexOf('.')
        if (dot <= 0 || dot == name.length - 1) return false
        return name.substring(dot + 1).lowercase(Locale.ROOT) in SUPPORTED_EXTENSIONS
    }

    /**
     * Returns a safe library file name for [rawName], or null when the name is not a
     * supported font file. Path separators, control characters and the characters
     * FAT/exFAT rejects are stripped so imported files stay portable.
     */
    fun sanitizeFontFileName(rawName: String?): String? {
        val base = rawName?.trim()
            ?.replace('\\', '/')
            ?.substringAfterLast('/')
            ?.trim()
            .orEmpty()
        if (base.isEmpty()) return null
        val cleaned = base.filter { it.code >= 0x20 && it !in "\\/:*?\"<>|" }.trim()
        if (cleaned.isEmpty() || cleaned.startsWith(".")) return null
        if (!isSupportedFontName(cleaned)) return null
        if (cleaned.length > 120) return null
        return cleaned
    }

    private fun prefs(context: Context) =
        context.getSharedPreferences(PREFS_NAME, Context.MODE_PRIVATE)

    fun getSelectedFontName(context: Context, gameKey: String?): String? {
        if (gameKey.isNullOrBlank()) return null
        val saved = try {
            prefs(context).getString(KEY_PREFIX + gameKey, null)
        } catch (_: ClassCastException) {
            null
        } ?: return null
        return sanitizeFontFileName(saved)
    }

    fun setSelectedFont(context: Context, gameKey: String?, fileName: String?) {
        if (gameKey.isNullOrBlank()) return
        val clean = fileName?.let { sanitizeFontFileName(it) }
        val editor = prefs(context).edit()
        if (clean == null) {
            editor.remove(KEY_PREFIX + gameKey)
        } else {
            editor.putString(KEY_PREFIX + gameKey, clean)
        }
        editor.apply()
    }

    /**
     * The font library directory living beside `games`/`saves` under the active storage root.
     */
    fun fontsRoot(context: Context): File = AppStorage.fontsDir(context)

    fun listFonts(context: Context): List<File> {
        val root = fontsRoot(context)
        val files = root.listFiles() ?: return emptyList()
        return files
            .filter { it.isFile && isSupportedFontName(it.name) }
            .sortedWith(compareBy(String.CASE_INSENSITIVE_ORDER) { it.name })
    }

    /** The font file selected for [gameKey], or null when the default font is used. */
    fun resolveFont(context: Context, gameKey: String?): File? {
        val name = getSelectedFontName(context, gameKey) ?: return null
        val file = File(fontsRoot(context), name)
        return file.takeIf { it.isFile && isSupportedFontName(it.name) }
    }

    /** Absolute path of the selected font file for a game directory, if any. */
    fun resolveFontPath(context: Context, gameDir: File?): String? =
        resolveFont(context, gameKey(gameDir))?.absolutePath

    /** Resolves selected custom font path for [gameId], falling back to [gameDir] name if needed. */
    fun resolveEffectiveFontPath(context: Context, gameId: String?, gameDir: File? = null): String? {
        resolveFont(context, gameId)?.let { return it.absolutePath }
        val dirKey = gameKey(gameDir)
        if (!dirKey.isNullOrBlank() && dirKey != gameId) {
            resolveFont(context, dirKey)?.let { return it.absolutePath }
        }
        return null
    }

    /**
     * Stages a user-selected custom font into `<cacheDir>/active_font` as both
     * `NotoSansCJK-Regular.ttc` and `NotoSerifCJK-Regular.ttc` so `eushully_sdl`'s
     * FreeType probe loads the custom font for all sans/serif slots when `active_font`
     * is prepended to `--font-dir`. Clears stale staged files when reverting to default.
     */
    fun prepareEngineFontDirArg(context: Context, customFontPath: String?, baseFontDir: String): String {
        val activeDir = File(context.cacheDir, ACTIVE_FONT_DIR_NAME)
        val sansTarget = File(activeDir, ACTIVE_SANS_NAME)
        val serifTarget = File(activeDir, ACTIVE_SERIF_NAME)
        val markerFile = File(activeDir, ACTIVE_MARKER_NAME)

        val src = customFontPath?.trim()?.takeIf { it.isNotEmpty() }?.let { File(it) }
        if (src == null || !src.isFile || !src.canRead() || src.length() <= 0L) {
            clearStagedActiveFonts(activeDir, sansTarget, serifTarget, markerFile)
            return baseFontDir
        }

        val sig = "${src.absolutePath}|${src.length()}|${src.lastModified()}"
        return try {
            if (!activeDir.isDirectory && !activeDir.mkdirs()) {
                return baseFontDir
            }
            val alreadyStaged = sansTarget.isFile && serifTarget.isFile &&
                sansTarget.length() == src.length() &&
                serifTarget.length() == src.length() &&
                markerFile.isFile &&
                runCatching { markerFile.readText(Charsets.UTF_8) == sig }.getOrDefault(false)
            if (!alreadyStaged) {
                copyAtomically(src, sansTarget)
                copyAtomically(src, serifTarget)
                runCatching { markerFile.writeText(sig, Charsets.UTF_8) }
            }
            if (baseFontDir.isBlank()) {
                activeDir.absolutePath
            } else {
                "${activeDir.absolutePath}:$baseFontDir"
            }
        } catch (_: Throwable) {
            clearStagedActiveFonts(activeDir, sansTarget, serifTarget, markerFile)
            baseFontDir
        }
    }

    private fun clearStagedActiveFonts(
        activeDir: File,
        sansTarget: File,
        serifTarget: File,
        markerFile: File
    ) {
        if (!activeDir.exists()) return
        runCatching { sansTarget.delete() }
        runCatching { serifTarget.delete() }
        runCatching { markerFile.delete() }
    }

    private fun copyAtomically(src: File, dst: File) {
        val tmp = File(dst.parentFile, ".${dst.name}.${System.nanoTime()}.tmp")
        try {
            src.inputStream().buffered(64 * 1024).use { input ->
                tmp.outputStream().buffered(64 * 1024).use { output ->
                    input.copyTo(output, 64 * 1024)
                }
            }
            if (dst.exists()) dst.delete()
            if (!tmp.renameTo(dst)) {
                tmp.copyTo(dst, overwrite = true)
            }
        } finally {
            if (tmp.exists()) {
                runCatching { tmp.delete() }
            }
        }
    }

    /**
     * Copies the font picked through the storage access framework into the library.
     * Returns the imported (or already present) file.
     *
     * @throws IOException when the document cannot be read or written.
     * @throws IllegalArgumentException when the picked file is not a supported font.
     */
    fun importFont(context: Context, uri: Uri): File {
        val displayName = queryDisplayName(context, uri)
        val safeName = sanitizeFontFileName(displayName)
            ?: throw IllegalArgumentException(context.getString(R.string.font_import_unsupported))
        val root = fontsRoot(context)
        if (!root.isDirectory && !root.mkdirs()) {
            throw IOException("Cannot create font directory")
        }
        val temp = File(root, IMPORT_TMP_PREFIX + System.nanoTime() + ".tmp")
        try {
            val stream = context.contentResolver.openInputStream(uri)
                ?: throw IOException("Cannot open the selected font")
            stream.use { input ->
                temp.outputStream().use { output -> input.copyTo(output, 64 * 1024) }
            }
            if (temp.length() <= 0L) {
                throw IOException("The selected font file is empty")
            }
            val existing = File(root, safeName)
            if (existing.isFile && filesHaveSameContent(existing, temp)) {
                return existing
            }
            val target = if (existing.exists()) nextAvailableTarget(root, safeName) else existing
            if (!temp.renameTo(target)) {
                temp.copyTo(target, overwrite = false)
            }
            return target
        } finally {
            if (temp.exists()) {
                temp.delete()
            }
        }
    }

    private fun filesHaveSameContent(first: File, second: File): Boolean {
        if (first.length() != second.length()) return false
        first.inputStream().buffered().use { a ->
            second.inputStream().buffered().use { b ->
                val bufA = ByteArray(64 * 1024)
                val bufB = ByteArray(64 * 1024)
                while (true) {
                    val nA = readChunk(a, bufA)
                    val nB = readChunk(b, bufB)
                    if (nA != nB) return false
                    if (nA == 0) return true
                    for (i in 0 until nA) {
                        if (bufA[i] != bufB[i]) return false
                    }
                }
            }
        }
    }

    private fun readChunk(input: java.io.InputStream, buf: ByteArray): Int {
        var total = 0
        while (total < buf.size) {
            val n = input.read(buf, total, buf.size - total)
            if (n < 0) break
            total += n
        }
        return total
    }

    private fun nextAvailableTarget(root: File, name: String): File {
        val dot = name.lastIndexOf('.')
        val base = if (dot > 0) name.substring(0, dot) else name
        val ext = if (dot > 0) name.substring(dot) else ""
        for (index in 1..999) {
            val candidate = File(root, "$base ($index)$ext")
            if (!candidate.exists()) return candidate
        }
        throw IOException("Too many fonts with the same name")
    }

    /** Deletes a library font. Only files directly inside the font library are accepted. */
    fun deleteFont(context: Context, file: File): Boolean {
        val root = try {
            fontsRoot(context).canonicalFile
        } catch (_: IOException) {
            return false
        }
        val target = try {
            file.canonicalFile
        } catch (_: IOException) {
            return false
        }
        if (target.parentFile != root || !isSupportedFontName(target.name)) return false
        return target.delete()
    }

    private fun queryDisplayName(context: Context, uri: Uri): String? {
        if (uri.scheme == ContentResolver.SCHEME_FILE) {
            return uri.lastPathSegment
        }
        val queried = try {
            context.contentResolver.query(
                uri, arrayOf(OpenableColumns.DISPLAY_NAME), null, null, null
            )?.use { cursor ->
                if (cursor.moveToFirst() && cursor.columnCount > 0) {
                    cursor.getString(0)?.takeIf { it.isNotBlank() }
                } else {
                    null
                }
            }
        } catch (_: Throwable) {
            null
        }
        return queried ?: uri.lastPathSegment?.substringAfterLast(':')?.takeIf { it.isNotBlank() }
    }
}
