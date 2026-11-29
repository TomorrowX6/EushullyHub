package io.github.eushullyhub

import android.content.Context
import android.os.StatFs
import android.os.SystemClock
import org.json.JSONObject
import java.io.BufferedInputStream
import java.io.File
import java.io.FileInputStream
import java.io.FileOutputStream
import java.io.IOException
import java.net.HttpURLConnection
import java.net.URL
import java.net.URLEncoder
import java.security.MessageDigest
import java.util.Locale
import java.util.concurrent.atomic.AtomicBoolean
import java.util.zip.ZipInputStream

data class OnlineManifestEntry(
    val path: String,
    val key: String,
    val size: Long,
    val sha256: String,
    val extract: Boolean
)

data class OnlineManifest(
    val gameName: String,
    val baseName: String,
    val totalBytes: Long,
    val files: List<OnlineManifestEntry>
)

data class OnlineInstallProgress(
    val currentFile: String,
    val fileIndex: Int,
    val fileCount: Int,
    val doneBytes: Long,
    val totalBytes: Long,
    val speedBps: Long,
    val phase: String
)

/**
 * AliceHub-compatible Cloudflare R2 online game installer for EushullyHub.
 * Downloads manifest.json from https://eushully.000.moe/<game>/manifest.json,
 * resumes partial downloads via HTTP Range, verifies SHA-256 of every file,
 * and safely extracts zip bundles (e.g. official_patch.zip + mai_cn_patch.zip).
 */
object OnlineInstaller {
    const val CDN_ROOT = "https://eushully.000.moe"
    private const val USER_AGENT = "EushullyHub/1.0 (Android)"
    private val SHA256_REGEX = Regex("^[0-9a-fA-F]{64}$")

    fun cdnUrlForGame(gameId: String): String? = when (gameId.lowercase(Locale.ROOT)) {
        GameCatalog.ID_BG0 -> "$CDN_ROOT/bg0"
        else -> null
    }

    fun fetchManifest(cdnBaseUrl: String): OnlineManifest {
        val url = "${cdnBaseUrl.trimEnd('/')}/manifest.json"
        var lastErr: Exception? = null
        for (attempt in 0 until 3) {
            var conn: HttpURLConnection? = null
            try {
                conn = openConnection(url, readTimeoutMs = 20_000)
                val code = conn.responseCode
                if (code != HttpURLConnection.HTTP_OK) {
                    throw IOException("Manifest HTTP $code")
                }
                val raw = conn.inputStream.bufferedReader(Charsets.UTF_8).use { it.readText() }
                return parseManifest(raw)
            } catch (e: Exception) {
                lastErr = e
                if (attempt < 2) Thread.sleep(1000L * (attempt + 1))
            } finally {
                conn?.disconnect()
            }
        }
        throw IOException("Failed to fetch online manifest: ${lastErr?.message}", lastErr)
    }

    fun parseManifest(raw: String): OnlineManifest {
        val root = JSONObject(raw)
        val gameName = root.optString("gameName", "战女神ZERO")
        val baseName = root.optString("baseName", GameCatalog.ID_BG0)
        val arr = root.getJSONArray("files")
        val list = ArrayList<OnlineManifestEntry>(arr.length())
        var sum = 0L
        for (i in 0 until arr.length()) {
            val obj = arr.getJSONObject(i)
            val path = obj.getString("path").trim()
            val key = obj.getString("key").trim()
            val size = obj.getLong("size")
            val sha = obj.getString("sha256").trim().lowercase(Locale.ROOT)
            val extract = obj.optBoolean("extract", false)
            if (path.isEmpty() || path.startsWith("/") || path.contains("..") || path.contains("\\")) {
                throw IOException("Unsafe manifest path: $path")
            }
            if (key.isEmpty() || key.startsWith("/") || key.contains("..") || key.contains("\\")) {
                throw IOException("Unsafe manifest key: $key")
            }
            if (size < 0L || !SHA256_REGEX.matches(sha)) {
                throw IOException("Invalid manifest entry: $path")
            }
            sum += size
            list.add(OnlineManifestEntry(path, key, size, sha, extract))
        }
        val total = root.optLong("totalBytes", sum).takeIf { it > 0L } ?: sum
        return OnlineManifest(gameName, baseName, total, list)
    }

    fun installGame(
        context: Context,
        gameId: String,
        cancelled: AtomicBoolean,
        onProgress: (OnlineInstallProgress) -> Unit
    ): File {
        val cdnBase = cdnUrlForGame(gameId)
            ?: throw IOException("Online install is not available for $gameId yet")
        val manifest = fetchManifest(cdnBase)
        val gamesDir = AppStorage.gamesDir(context)
        gamesDir.mkdirs()

        // Ensure free space for download + extraction
        val stat = StatFs(gamesDir.absolutePath)
        val needed = manifest.totalBytes + 256L * 1024L * 1024L
        if (stat.availableBytes < needed) {
            val needGb = String.format(Locale.US, "%.2f", needed / (1024.0 * 1024.0 * 1024.0))
            val availGb = String.format(Locale.US, "%.2f", stat.availableBytes / (1024.0 * 1024.0 * 1024.0))
            throw IOException("存储空间不足：需要约 ${needGb} GB，当前可用 ${availGb} GB")
        }

        val staging = File(gamesDir, ".staging_${manifest.baseName}")
        staging.mkdirs()

        var completedBytes = 0L
        val totalBytes = manifest.totalBytes

        for ((idx, entry) in manifest.files.withIndex()) {
            if (cancelled.get()) throw IOException("Cancelled")
            val target = safeChild(staging, entry.path)
            val extractMarker = File(staging, ".extracted_${entry.sha256.take(16)}.ok")

            // Skip already completed & verified files on resume
            if (entry.extract && extractMarker.isFile) {
                completedBytes += entry.size
                onProgress(OnlineInstallProgress(entry.path, idx + 1, manifest.files.size, completedBytes, totalBytes, 0L, "skip"))
                continue
            }
            if (!entry.extract && target.isFile && target.length() == entry.size) {
                onProgress(OnlineInstallProgress(entry.path, idx + 1, manifest.files.size, completedBytes, totalBytes, 0L, "verify"))
                if (sha256Hex(target) == entry.sha256) {
                    completedBytes += entry.size
                    continue
                }
            }

            val partFile = File(target.parentFile, "${target.name}.part")
            target.parentFile?.mkdirs()
            val encodedKey = entry.key.split("/").joinToString("/") {
                URLEncoder.encode(it, "UTF-8").replace("+", "%20")
            }
            val fileUrl = "${cdnBase.trimEnd('/')}/files/$encodedKey"

            downloadWithResume(
                url = fileUrl,
                partFile = partFile,
                expectedSize = entry.size,
                cancelled = cancelled
            ) { fileDone, speedBps ->
                onProgress(
                    OnlineInstallProgress(
                        currentFile = entry.path,
                        fileIndex = idx + 1,
                        fileCount = manifest.files.size,
                        doneBytes = (completedBytes + fileDone).coerceAtMost(totalBytes),
                        totalBytes = totalBytes,
                        speedBps = speedBps,
                        phase = "download"
                    )
                )
            }

            if (cancelled.get()) throw IOException("Cancelled")
            onProgress(
                OnlineInstallProgress(
                    currentFile = entry.path,
                    fileIndex = idx + 1,
                    fileCount = manifest.files.size,
                    doneBytes = (completedBytes + entry.size).coerceAtMost(totalBytes),
                    totalBytes = totalBytes,
                    speedBps = 0L,
                    phase = "verify"
                )
            )
            val actualSha = sha256Hex(partFile)
            if (actualSha != entry.sha256) {
                partFile.delete()
                throw IOException("SHA-256 mismatch for ${entry.path}")
            }

            if (entry.extract) {
                onProgress(
                    OnlineInstallProgress(
                        currentFile = entry.path,
                        fileIndex = idx + 1,
                        fileCount = manifest.files.size,
                        doneBytes = (completedBytes + entry.size).coerceAtMost(totalBytes),
                        totalBytes = totalBytes,
                        speedBps = 0L,
                        phase = "extract"
                    )
                )
                extractZipSafe(partFile, staging, cancelled)
                partFile.delete()
                extractMarker.writeText("ok\n")
            } else {
                if (target.exists()) target.delete()
                if (!partFile.renameTo(target)) {
                    partFile.copyTo(target, overwrite = true)
                    partFile.delete()
                }
            }
            completedBytes += entry.size
        }

        // Remove temporary extract markers
        staging.listFiles()?.forEach { f ->
            if (f.isFile && f.name.startsWith(".extracted_") && f.name.endsWith(".ok")) {
                f.delete()
            }
        }

        val finalDir = File(gamesDir, gameId)
        if (finalDir.exists()) finalDir.deleteRecursively()
        if (!staging.renameTo(finalDir)) {
            throw IOException("Failed to finalize install directory: ${finalDir.absolutePath}")
        }
        return finalDir
    }

    private fun downloadWithResume(
        url: String,
        partFile: File,
        expectedSize: Long,
        cancelled: AtomicBoolean,
        onBytes: (doneInFile: Long, speedBps: Long) -> Unit
    ) {
        var lastErr: Exception? = null
        for (attempt in 0 until 4) {
            if (cancelled.get()) throw IOException("Cancelled")
            var existing = if (partFile.isFile) partFile.length() else 0L
            if (existing > expectedSize) {
                partFile.delete()
                existing = 0L
            }
            if (existing == expectedSize && expectedSize > 0L) {
                onBytes(expectedSize, 0L)
                return
            }

            var conn: HttpURLConnection? = null
            try {
                conn = openConnection(url, readTimeoutMs = 30_000)
                if (existing > 0L) {
                    conn.setRequestProperty("Range", "bytes=$existing-")
                }
                val code = conn.responseCode
                val append: Boolean
                var written: Long
                when (code) {
                    HttpURLConnection.HTTP_PARTIAL -> {
                        append = existing > 0L
                        written = existing
                    }
                    HttpURLConnection.HTTP_OK -> {
                        append = false
                        written = 0L
                    }
                    else -> throw IOException("HTTP $code for $url")
                }

                val startWall = SystemClock.elapsedRealtime()
                val startWritten = written
                var lastReport = 0L
                val buf = ByteArray(128 * 1024)
                BufferedInputStream(conn.inputStream, 128 * 1024).use { input ->
                    FileOutputStream(partFile, append).use { output ->
                        while (true) {
                            if (cancelled.get()) throw IOException("Cancelled")
                            val n = input.read(buf)
                            if (n < 0) break
                            output.write(buf, 0, n)
                            written += n
                            val now = SystemClock.elapsedRealtime()
                            if (now - lastReport >= 250L) {
                                val dtMs = (now - startWall).coerceAtLeast(1L)
                                val bps = ((written - startWritten) * 1000L) / dtMs
                                onBytes(written, bps)
                                lastReport = now
                            }
                        }
                        output.flush()
                    }
                }
                if (written != expectedSize) {
                    throw IOException("Truncated download: got $written / $expectedSize bytes")
                }
                onBytes(written, 0L)
                return
            } catch (e: Exception) {
                if (cancelled.get()) throw IOException("Cancelled")
                lastErr = e
                if (attempt < 3) Thread.sleep(1500L * (attempt + 1))
            } finally {
                conn?.disconnect()
            }
        }
        throw IOException("Download failed for $url: ${lastErr?.message}", lastErr)
    }

    private fun extractZipSafe(zipFile: File, destDir: File, cancelled: AtomicBoolean) {
        val canonRoot = destDir.canonicalPath + File.separator
        val buf = ByteArray(64 * 1024)
        ZipInputStream(BufferedInputStream(FileInputStream(zipFile), 64 * 1024)).use { zis ->
            while (true) {
                if (cancelled.get()) throw IOException("Cancelled")
                val entry = zis.nextEntry ?: break
                val name = entry.name.replace('\\', '/').trimStart('/')
                if (name.isEmpty() || name.contains("..")) {
                    zis.closeEntry()
                    continue
                }
                val outFile = File(destDir, name)
                if (!outFile.canonicalPath.startsWith(canonRoot)) {
                    throw IOException("Zip slip detected: ${entry.name}")
                }
                if (entry.isDirectory) {
                    outFile.mkdirs()
                } else {
                    outFile.parentFile?.mkdirs()
                    FileOutputStream(outFile).use { fos ->
                        while (true) {
                            val n = zis.read(buf)
                            if (n < 0) break
                            fos.write(buf, 0, n)
                        }
                    }
                }
                zis.closeEntry()
            }
        }
    }

    private fun openConnection(url: String, readTimeoutMs: Int): HttpURLConnection {
        val conn = (URL(url).openConnection() as HttpURLConnection)
        conn.instanceFollowRedirects = true
        conn.connectTimeout = 15_000
        conn.readTimeout = readTimeoutMs
        conn.setRequestProperty("User-Agent", USER_AGENT)
        conn.setRequestProperty("Accept-Encoding", "identity")
        return conn
    }

    private fun safeChild(root: File, relPath: String): File {
        val out = File(root, relPath)
        val canonRoot = root.canonicalPath + File.separator
        if (!out.canonicalPath.startsWith(canonRoot)) {
            throw IOException("Path escapes root: $relPath")
        }
        return out
    }

    private fun sha256Hex(file: File): String {
        val md = MessageDigest.getInstance("SHA-256")
        val buf = ByteArray(256 * 1024)
        FileInputStream(file).use { fis ->
            while (true) {
                val n = fis.read(buf)
                if (n < 0) break
                md.update(buf, 0, n)
            }
        }
        val digest = md.digest()
        val sb = StringBuilder(digest.size * 2)
        for (b in digest) sb.append(String.format(Locale.US, "%02x", b))
        return sb.toString()
    }
}
