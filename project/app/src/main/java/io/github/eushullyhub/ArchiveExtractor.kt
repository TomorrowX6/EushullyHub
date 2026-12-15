package io.github.eushullyhub

import android.content.Context
import android.net.Uri
import android.os.StatFs
import android.provider.OpenableColumns
import android.util.Log
import java.io.File
import java.io.FileInputStream
import java.io.FileOutputStream
import java.io.IOException
import java.nio.ByteBuffer
import java.nio.charset.Charset
import java.nio.charset.CodingErrorAction
import java.util.Locale

object ArchiveExtractor {
    private const val TAG = "ArchiveExtractor"
    private const val STAGE_SPACE_MARGIN_BYTES = 32L * 1024L * 1024L
    private const val STAGE_COPY_BUFFER_BYTES = 256 * 1024
    private const val STAGE_SPACE_CHECK_INTERVAL_BYTES = 16L * 1024L * 1024L
    private val GBK: Charset by lazy { Charset.forName("GBK") }
    private val SJIS: Charset by lazy { Charset.forName("Shift_JIS") }

    @Volatile
    private var loaded = false

    @Synchronized
    fun ensureLoaded() {
        if (loaded) return
        System.loadLibrary("archive_jni")
        loaded = true
    }

    interface NativeCallback {
        fun onEntry(rawPath: ByteArray, entrySize: Long): String?
        fun onProgress(totalBytesWritten: Long)
    }

    @JvmStatic
    private external fun nativeIsFdSeekable(fd: Int): Boolean

    @JvmStatic
    private external fun nativeExtractFd(fd: Int, callback: NativeCallback): Int

    data class ExtractResult(
        val filesExtracted: Int,
        val bytesWritten: Long,
        val passwordProtected: Boolean = false
    )

    private fun countGbkPairs(raw: ByteArray): Pair<Int, Int> {
        var totalPairs = 0
        var extendedPairs = 0
        var i = 0
        val n = raw.size
        while (i < n) {
            val b = raw[i].toInt() and 0xFF
            if (b < 0x80) {
                i++
            } else if (b in 0x81..0xFE && i + 1 < n) {
                val b2 = raw[i + 1].toInt() and 0xFF
                if (b2 in 0x40..0xFE && b2 != 0x7F) {
                    totalPairs++
                    if (b <= 0xA0 || b2 <= 0xA0) {
                        extendedPairs++
                    }
                    i += 2
                } else {
                    i++
                }
            } else {
                i++
            }
        }
        return totalPairs to extendedPairs
    }

    fun decodeBestCjkText(raw: ByteArray, preferGbkOnTie: Boolean = true): String {
        return try {
            Charsets.UTF_8.newDecoder()
                .onMalformedInput(CodingErrorAction.REPORT)
                .onUnmappableCharacter(CodingErrorAction.REPORT)
                .decode(ByteBuffer.wrap(raw)).toString()
        } catch (_: Exception) {
            val gbk = String(raw, GBK)
            val sjis = String(raw, SJIS)
            val gbkReplacement = gbk.count { it == '\uFFFD' }
            val sjisReplacement = sjis.count { it == '\uFFFD' }
            if (sjisReplacement < gbkReplacement) return sjis
            if (gbkReplacement < sjisReplacement) return gbk
            if (sjisReplacement == 0) {
                val (totalGbkPairs, extGbkPairs) = countGbkPairs(raw)
                val sjisKana = sjis.count { it in '\u3040'..'\u30FF' }
                val gbkKana = gbk.count { it in '\u3040'..'\u30FF' }
                val sjisHalfKana = sjis.count { it in '\uFF61'..'\uFF9F' }
                if (sjisKana > gbkKana) return sjis
                if (sjisHalfKana > 0 && extGbkPairs > 0) return sjis
                if (totalGbkPairs > 0 && extGbkPairs == totalGbkPairs && sjisHalfKana == 0) return sjis
            }
            if (preferGbkOnTie) gbk else sjis
        }
    }

    fun decodePath(raw: ByteArray): String = decodeBestCjkText(raw, preferGbkOnTie = true)

    internal fun saturatingAddBytes(a: Long, b: Long): Long {
        val ca = a.coerceAtLeast(0L)
        val cb = b.coerceAtLeast(0L)
        return if (ca > Long.MAX_VALUE - cb) Long.MAX_VALUE else ca + cb
    }

    fun sanitizeRelPath(path: String): String? {
        val norm = path.replace('\\', '/').trimStart('/')
        if (norm.isEmpty() || norm.endsWith("/")) return null
        val parts = norm.split('/').filter { it.isNotEmpty() && it != "." }
        if (parts.isEmpty() || parts.any { it == ".." }) return null
        return parts.joinToString("/")
    }

    /**
     * Resolves relative paths case-insensitively beneath [rootDir] on case-sensitive Android
     * filesystems (ext4/F2FS), reusing existing directory/file casing without mutating or deleting
     * existing files. Callers that replace case-colliding siblings use [findCaseVariants] to back up
     * every existing variant first.
     */
    class CaseInsensitivePathResolver(rootDir: File) {
        val canonRoot: File = rootDir.canonicalFile
        private val canonPrefix: String = canonRoot.path + File.separator

        private class DirEntryIndex(
            val preferred: HashMap<String, File> = HashMap(),
            val variants: HashMap<String, MutableList<File>> = HashMap()
        )

        private val dirIndex = HashMap<String, DirEntryIndex>()

        private fun indexDirEntry(dir: File): DirEntryIndex {
            val key = dir.canonicalPath
            return dirIndex.getOrPut(key) {
                val entry = DirEntryIndex()
                if (dir.isDirectory) {
                    dir.listFiles()?.forEach { child ->
                        val low = child.name.lowercase(Locale.ROOT)
                        entry.variants.getOrPut(low) { ArrayList(1) }.add(child)
                        val prev = entry.preferred[low]
                        val preferChild = when {
                            prev == null -> true
                            !prev.isDirectory && child.isDirectory -> true
                            prev.isDirectory && !child.isDirectory -> false
                            child.name == low && prev.name != low -> true
                            prev.name == low && child.name != low -> false
                            else -> child.name < prev.name
                        }
                        if (preferChild) {
                            entry.preferred[low] = child
                        }
                    }
                }
                entry
            }
        }

        private fun indexDir(dir: File): MutableMap<String, File> = indexDirEntry(dir).preferred

        private fun resolveDirSegments(segments: List<String>, createDirs: Boolean): File? {
            var cur = canonRoot
            for (seg in segments) {
                val entry = indexDirEntry(cur)
                val map = entry.preferred
                val low = seg.lowercase(Locale.ROOT)
                val match = map[low]
                cur = when {
                    match != null && (match.isDirectory || !match.exists()) -> {
                        if (createDirs && !match.isDirectory) {
                            match.mkdirs()
                            val list = entry.variants.getOrPut(low) { ArrayList(1) }
                            if (list.none { it.name == match.name }) list.add(match)
                        }
                        match
                    }
                    match != null -> return null
                    else -> {
                        val next = File(cur, seg)
                        if (createDirs) {
                            next.mkdirs()
                            entry.variants.getOrPut(low) { ArrayList(1) }.add(next)
                        }
                        map[low] = next
                        next
                    }
                }
            }
            val canonCur = cur.canonicalFile
            if (canonCur != canonRoot && !canonCur.path.startsWith(canonPrefix)) return null
            return cur
        }

        fun resolveDir(rawRelPath: String, createDirs: Boolean = true): File? {
            val norm = rawRelPath.replace('\\', '/').trim('/')
            if (norm.isEmpty()) return canonRoot
            val parts = norm.split('/').filter { it.isNotEmpty() && it != "." }
            if (parts.isEmpty() || parts.any { it == ".." }) return null
            return resolveDirSegments(parts, createDirs)
        }

        fun resolveFile(
            rawRelPath: String,
            createParentDirs: Boolean = true
        ): File? {
            val sanitized = sanitizeRelPath(rawRelPath) ?: return null
            val parts = sanitized.split('/')
            val parent = resolveDirSegments(parts.dropLast(1), createParentDirs) ?: return null
            val leaf = parts.last()
            val lowLeaf = leaf.lowercase(Locale.ROOT)
            val map = indexDir(parent)
            val existing = map[lowLeaf]

            val target = when {
                existing != null && existing.isDirectory -> return null
                existing != null -> existing
                else -> {
                    val created = File(parent, leaf)
                    map[lowLeaf] = created
                    created
                }
            }

            val canonTarget = target.canonicalFile
            if (!canonTarget.path.startsWith(canonPrefix)) return null
            return target
        }

        fun findCaseVariants(rawRelPath: String): List<File> {
            val sanitized = sanitizeRelPath(rawRelPath) ?: return emptyList()
            val parts = sanitized.split('/')
            var currentDirs = listOf(canonRoot)
            for (seg in parts.dropLast(1)) {
                val lowSeg = seg.lowercase(Locale.ROOT)
                val nextDirs = ArrayList<File>()
                val seenDirPaths = HashSet<String>()
                for (dir in currentDirs) {
                    val children = indexDirEntry(dir).variants[lowSeg] ?: continue
                    for (child in children) {
                        if (child.isDirectory) {
                            val canon = child.canonicalFile
                            if (canon.path.startsWith(canonPrefix) && seenDirPaths.add(canon.path)) {
                                nextDirs.add(canon)
                            }
                        }
                    }
                }
                if (nextDirs.isEmpty()) return emptyList()
                currentDirs = nextDirs
            }
            val leaf = parts.last()
            val lowLeaf = leaf.lowercase(Locale.ROOT)
            val matches = ArrayList<File>()
            val seenFilePaths = HashSet<String>()
            for (dir in currentDirs) {
                val children = indexDirEntry(dir).variants[lowLeaf] ?: continue
                for (child in children) {
                    if (child.isFile) {
                        val canon = child.canonicalFile
                        if (canon.path.startsWith(canonPrefix) && seenFilePaths.add(canon.path)) {
                            matches.add(canon)
                        }
                    }
                }
            }
            matches.sortWith(
                compareBy<File> {
                    val rel = it.relativeTo(canonRoot).path.replace('\\', '/')
                    if (rel == sanitized) 0 else if (it.name == leaf) 1 else 2
                }.thenBy { it.path }
            )
            return matches
        }

        fun findExistingFile(rawRelPath: String): File? {
            val sanitized = sanitizeRelPath(rawRelPath) ?: return null
            val parts = sanitized.split('/')
            var cur = canonRoot
            for (seg in parts.dropLast(1)) {
                val match = indexDir(cur)[seg.lowercase(Locale.ROOT)] ?: return null
                if (!match.isDirectory) return null
                cur = match
            }
            val leaf = parts.last().lowercase(Locale.ROOT)
            val match = indexDir(cur)[leaf] ?: return null
            if (!match.isFile) return null
            val canonMatch = match.canonicalFile
            if (!canonMatch.path.startsWith(canonPrefix)) return null
            return match
        }
    }

    fun querySafDisplayName(context: Context, uri: Uri): String? {
        return runCatching {
            context.contentResolver.query(
                uri,
                arrayOf(OpenableColumns.DISPLAY_NAME),
                null,
                null,
                null
            )?.use { cursor ->
                val idx = cursor.getColumnIndex(OpenableColumns.DISPLAY_NAME)
                if (idx >= 0 && cursor.moveToFirst() && !cursor.isNull(idx)) {
                    cursor.getString(idx)
                } else null
            }
        }.getOrNull()
    }

    fun querySafSizeBytes(context: Context, uri: Uri): Long {
        return runCatching {
            context.contentResolver.query(
                uri,
                arrayOf(OpenableColumns.SIZE),
                null,
                null,
                null
            )?.use { cursor ->
                val sizeIdx = cursor.getColumnIndex(OpenableColumns.SIZE)
                if (sizeIdx >= 0 && cursor.moveToFirst() && !cursor.isNull(sizeIdx)) {
                    cursor.getLong(sizeIdx)
                } else {
                    -1L
                }
            } ?: -1L
        }.getOrDefault(-1L)
    }

    fun extractUriToDirectory(
        context: Context,
        uri: Uri,
        destDir: File,
        onProgress: ((Long, Int) -> Unit)? = null,
        isCancelled: () -> Boolean = { false },
        spaceMarginBytes: Long = STAGE_SPACE_MARGIN_BYTES
    ): ExtractResult {
        ensureLoaded()
        if (isCancelled()) throw InstallCancelledException()
        destDir.mkdirs()
        val lctx = AppSettings.wrapThemeContext(context)

        // Stage seekable copy if the content FD isn't seekable (required by RAR5/7z/ZIP)
        var tempFile: File? = null
        val pfd = context.contentResolver.openFileDescriptor(uri, "r")
            ?: throw IOException("Cannot open selected archive")
        try {
            val fd = pfd.fd
            val safSize = querySafSizeBytes(context, uri).takeIf { it > 0L }
                ?: pfd.statSize.takeIf { it > 0L }
                ?: -1L
            val useFd: Int
            var stagedPfd: android.os.ParcelFileDescriptor? = null
            if (nativeIsFdSeekable(fd)) {
                // Pre-flight disk space check on extraction destination for seekable SAF FDs too.
                val requiredDest = if (safSize > 0L) safSize + spaceMarginBytes else spaceMarginBytes
                if (StatFs(destDir.absolutePath).availableBytes < requiredDest) {
                    throw IOException(lctx.getString(R.string.import_no_space))
                }
                useFd = fd
            } else {
                val cacheDir = AppStorage.cacheDir(context)
                val availBefore = StatFs(cacheDir.absolutePath).availableBytes
                val requiredBefore = if (safSize > 0L) safSize + spaceMarginBytes else spaceMarginBytes
                if (availBefore < requiredBefore) {
                    throw IOException(lctx.getString(R.string.import_no_space))
                }
                val stagedFile = File(cacheDir, "import_${System.currentTimeMillis()}.bin")
                tempFile = stagedFile
                val buf = ByteArray(STAGE_COPY_BUFFER_BYTES)
                var stagedBytes = 0L
                var lastSpaceCheck = 0L
                FileInputStream(pfd.fileDescriptor).use { input ->
                    FileOutputStream(stagedFile).use { output ->
                        while (true) {
                            if (isCancelled()) throw InstallCancelledException()
                            val n = input.read(buf)
                            if (n < 0) break
                            output.write(buf, 0, n)
                            stagedBytes += n
                            if (stagedBytes - lastSpaceCheck >= STAGE_SPACE_CHECK_INTERVAL_BYTES) {
                                lastSpaceCheck = stagedBytes
                                if (StatFs(cacheDir.absolutePath).availableBytes < spaceMarginBytes) {
                                    throw IOException(lctx.getString(R.string.import_no_space))
                                }
                            }
                        }
                    }
                }
                if (isCancelled()) throw InstallCancelledException()
                val requiredDest = stagedBytes + spaceMarginBytes
                if (StatFs(destDir.absolutePath).availableBytes < requiredDest) {
                    throw IOException(lctx.getString(R.string.import_no_space))
                }
                stagedPfd = android.os.ParcelFileDescriptor.open(stagedFile, android.os.ParcelFileDescriptor.MODE_READ_ONLY)
                useFd = stagedPfd.fd
            }
            try {
                if (isCancelled()) throw InstallCancelledException()
                return extractSeekableFd(lctx, useFd, destDir, onProgress, isCancelled, spaceMarginBytes)
            } finally {
                stagedPfd?.close()
            }
        } finally {
            pfd.close()
            tempFile?.delete()
        }
    }

    private fun extractSeekableFd(
        lctx: Context,
        fd: Int,
        destDir: File,
        onProgress: ((Long, Int) -> Unit)?,
        isCancelled: () -> Boolean,
        spaceMarginBytes: Long = STAGE_SPACE_MARGIN_BYTES
    ): ExtractResult {
        var count = 0
        var written = 0L
        var lastSpaceCheck = 0L
        val resolver = CaseInsensitivePathResolver(destDir)
        val rc = try {
            nativeExtractFd(fd, object : NativeCallback {
                override fun onEntry(rawPath: ByteArray, entrySize: Long): String? {
                    if (isCancelled()) throw InstallCancelledException()
                    val decoded = decodePath(rawPath)
                    val rel = sanitizeRelPath(decoded) ?: return null
                    val outFile = resolver.resolveFile(
                        rawRelPath = rel,
                        createParentDirs = true
                    ) ?: return null
                    count++
                    return outFile.absolutePath
                }

                override fun onProgress(totalBytesWritten: Long) {
                    if (isCancelled()) throw InstallCancelledException()
                    written = totalBytesWritten
                    if (totalBytesWritten - lastSpaceCheck >= STAGE_SPACE_CHECK_INTERVAL_BYTES) {
                        lastSpaceCheck = totalBytesWritten
                        if (StatFs(destDir.absolutePath).availableBytes < spaceMarginBytes) {
                            throw IOException(lctx.getString(R.string.import_no_space))
                        }
                    }
                    onProgress?.invoke(totalBytesWritten, count)
                }
            })
        } catch (e: IOException) {
            if (e.message?.startsWith("ENCRYPTED:") == true) {
                Log.i(TAG, "Archive is password-protected: ${e.message}")
                return ExtractResult(count, written, passwordProtected = true)
            }
            throw e
        }
        Log.i(TAG, "nativeExtractFd rc=$rc files=$count bytes=$written")
        if (rc < 0) {
            throw IOException("libarchive error code $rc")
        }
        return ExtractResult(count, written, passwordProtected = false)
    }
}
