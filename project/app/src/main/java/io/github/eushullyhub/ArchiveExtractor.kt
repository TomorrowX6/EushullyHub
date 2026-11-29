package io.github.eushullyhub

import android.content.Context
import android.net.Uri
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

    fun extractUriToDirectory(
        context: Context,
        uri: Uri,
        destDir: File,
        onProgress: ((Long, Int) -> Unit)? = null
    ): ExtractResult {
        ensureLoaded()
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
                tempFile = File(AppStorage.cacheDir(context), "import_${System.currentTimeMillis()}.bin")
                FileInputStream(pfd.fileDescriptor).use { input ->
                    FileOutputStream(tempFile).use { output ->
                        input.copyTo(output, 256 * 1024)
                    }
                }
                stagedPfd = android.os.ParcelFileDescriptor.open(tempFile, android.os.ParcelFileDescriptor.MODE_READ_ONLY)
                useFd = stagedPfd.fd
            }
            try {
                return extractSeekableFd(useFd, destDir, onProgress)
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
        onProgress: ((Long, Int) -> Unit)?
    ): ExtractResult {
        var count = 0
        var written = 0L
        val rc = nativeExtractFd(fd, object : NativeCallback {
            override fun onEntry(rawPath: ByteArray, entrySize: Long): String? {
                val decoded = decodePath(rawPath)
                val rel = sanitizeRelPath(decoded) ?: return null
                val outFile = File(destDir, rel)
                outFile.parentFile?.mkdirs()
                count++
                return outFile.absolutePath
            }

            override fun onProgress(totalBytesWritten: Long) {
                written = totalBytesWritten
                onProgress?.invoke(totalBytesWritten, count)
            }
        })
        Log.i(TAG, "nativeExtractFd rc=$rc files=$count bytes=$written")
        if (rc != 0) {
            if (count == 0 || written == 0L) {
                return ExtractResult(count, written, passwordProtected = true)
            }
            throw IOException("libarchive error code $rc")
        }
        return ExtractResult(count, written, passwordProtected = false)
    }
}
