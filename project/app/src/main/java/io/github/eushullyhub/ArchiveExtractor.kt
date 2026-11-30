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

    fun decodePath(raw: ByteArray): String {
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
            if (sjisReplacement < gbkReplacement) sjis else gbk
        }
    }

    fun sanitizeRelPath(path: String): String? {
        val norm = path.replace('\\', '/').trimStart('/')
        if (norm.isEmpty() || norm.endsWith("/")) return null
        val parts = norm.split('/').filter { it.isNotEmpty() && it != "." }
        if (parts.isEmpty() || parts.any { it == ".." }) return null
        return parts.joinToString("/")
    }

    private fun querySafSizeBytes(context: Context, uri: Uri): Long {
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
        isCancelled: () -> Boolean = { false }
    ): ExtractResult {
        ensureLoaded()
        if (isCancelled()) throw InstallCancelledException()
        destDir.mkdirs()

        // Stage seekable copy if the content FD isn't seekable (required by RAR5/7z/ZIP)
        var tempFile: File? = null
        val pfd = context.contentResolver.openFileDescriptor(uri, "r")
            ?: throw IOException("Cannot open selected archive")
        try {
            val fd = pfd.fd
            val useFd: Int
            var stagedPfd: android.os.ParcelFileDescriptor? = null
            if (nativeIsFdSeekable(fd)) {
                useFd = fd
            } else {
                val lctx = AppSettings.wrapThemeContext(context)
                val cacheDir = AppStorage.cacheDir(context)
                val safSize = querySafSizeBytes(context, uri).takeIf { it > 0L }
                    ?: pfd.statSize.takeIf { it > 0L }
                    ?: -1L
                val availBefore = StatFs(cacheDir.absolutePath).availableBytes
                val requiredBefore = if (safSize > 0L) safSize + STAGE_SPACE_MARGIN_BYTES else STAGE_SPACE_MARGIN_BYTES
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
                                if (StatFs(cacheDir.absolutePath).availableBytes < STAGE_SPACE_MARGIN_BYTES) {
                                    throw IOException(lctx.getString(R.string.import_no_space))
                                }
                            }
                        }
                    }
                }
                if (isCancelled()) throw InstallCancelledException()
                stagedPfd = android.os.ParcelFileDescriptor.open(stagedFile, android.os.ParcelFileDescriptor.MODE_READ_ONLY)
                useFd = stagedPfd.fd
            }
            try {
                if (isCancelled()) throw InstallCancelledException()
                return extractSeekableFd(useFd, destDir, onProgress, isCancelled)
            } finally {
                stagedPfd?.close()
            }
        } finally {
            pfd.close()
            tempFile?.delete()
        }
    }

    private fun extractSeekableFd(
        fd: Int,
        destDir: File,
        onProgress: ((Long, Int) -> Unit)?,
        isCancelled: () -> Boolean
    ): ExtractResult {
        var count = 0
        var written = 0L
        val canonDest = destDir.canonicalPath + File.separator
        val rc = try {
            nativeExtractFd(fd, object : NativeCallback {
                override fun onEntry(rawPath: ByteArray, entrySize: Long): String? {
                    if (isCancelled()) throw InstallCancelledException()
                    val decoded = decodePath(rawPath)
                    val rel = sanitizeRelPath(decoded) ?: return null
                    val outFile = File(destDir, rel)
                    if (!outFile.canonicalPath.startsWith(canonDest)) return null
                    outFile.parentFile?.mkdirs()
                    count++
                    return outFile.absolutePath
                }

                override fun onProgress(totalBytesWritten: Long) {
                    if (isCancelled()) throw InstallCancelledException()
                    written = totalBytesWritten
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
