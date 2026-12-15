package io.github.eushullyhub

import android.content.Context
import android.net.Uri
import android.os.StatFs
import android.os.SystemClock
import java.io.File
import java.io.FileInputStream
import java.io.IOException
import java.nio.ByteBuffer
import java.nio.channels.FileChannel
import java.util.Locale

/**
 * Pure-Kotlin ISO9660 / Joliet / MDF / raw Mode1 & Mode2 BIN+CUE disc image extractor
 * for EushullyHub (zero native mounting required).
 */
object Iso9660Extractor {
    class InsufficientSpaceException : IOException("Not enough free storage space")

    private const val SECTOR_DATA_SIZE = 2048
    private const val STREAM_BUF_SECTORS = 256 // 512 KiB per read batch
    private const val MIN_FREE_HEADROOM_BYTES = 16L * 1024L * 1024L
    private const val MAX_DIR_DEPTH = 32
    private const val MAX_ENTRIES = 100_000
    private const val MAX_DIR_EXTENT_BYTES = 32L * 1024L * 1024L

    private data class SectorLayout(val stride: Int, val dataOffset: Int)

    private data class DirWalkTask(
        val prefix: String,
        val lba: Long,
        val size: Long,
        val depth: Int
    )

    private data class DirEntry(
        val name: String,
        val isDir: Boolean,
        val extents: MutableList<Pair<Long, Long>>,
        var lastWasMultiExtent: Boolean
    )

    private data class FileExtractTask(
        val relPath: String,
        val target: File,
        val extents: List<Pair<Long, Long>>,
        val totalSize: Long
    )

    private val CANDIDATE_LAYOUTS = listOf(
        SectorLayout(2048, 0),
        SectorLayout(2336, 8),
        SectorLayout(2352, 16),
        SectorLayout(2352, 24),
        SectorLayout(2448, 16),
        SectorLayout(2448, 24)
    )

    private val SKIP_PATTERNS = setOf(".ds_store", "thumbs.db", "desktop.ini")

    fun defaultShouldSkip(relPath: String): Boolean {
        val low = relPath.lowercase(Locale.ROOT)
        val leaf = low.substringAfterLast('/')
        if (leaf in SKIP_PATTERNS) return true
        if (low.startsWith("__macosx/") || low == "__macosx") return true
        return false
    }

    fun isDiscImageName(fileName: String?): Boolean {
        if (fileName.isNullOrBlank()) return false
        var lower = fileName.lowercase(Locale.ROOT)
        if (lower.endsWith(".iso") || lower.endsWith(".mdf") || lower.endsWith(".bin") || lower.endsWith(".img")) {
            return true
        }
        var strippedTemp = false
        while (lower.endsWith(".part") || lower.endsWith(".tmp")) {
            lower = lower.substringBeforeLast('.')
            strippedTemp = true
        }
        if (!strippedTemp) return false
        return lower.endsWith(".iso") || lower.endsWith(".mdf") || lower.endsWith(".bin") || lower.endsWith(".img")
    }

    fun isIsoOrMdfFile(file: File): Boolean {
        if (!file.isFile) return false
        return try {
            FileInputStream(file).use { fis -> isIsoOrMdfChannel(fis.channel) }
        } catch (_: Throwable) {
            false
        }
    }

    fun isIsoOrMdfChannel(ch: FileChannel): Boolean {
        return try {
            openRootDescriptor(ch) != null
        } catch (_: Throwable) {
            false
        }
    }

    fun isIsoOrMdfUri(context: Context, uri: Uri): Boolean {
        val byChannel = try {
            context.contentResolver.openFileDescriptor(uri, "r")?.use { pfd ->
                FileInputStream(pfd.fileDescriptor).use { fis ->
                    val ch = fis.channel
                    if (ch.size() >= 16L * SECTOR_DATA_SIZE + 8L) {
                        isIsoOrMdfChannel(ch)
                    } else null
                }
            }
        } catch (_: Throwable) {
            null
        }
        if (byChannel != null) return byChannel

        // Sequential stream fallback for non-seekable SAF providers (pipes/network/MTP).
        return try {
            val maxProbeEnd = CANDIDATE_LAYOUTS.maxOf { 16 * it.stride + it.dataOffset + 8 }
            val probe = ByteArray(maxProbeEnd)
            var total = 0
            context.contentResolver.openInputStream(uri)?.use { input ->
                while (total < maxProbeEnd) {
                    val n = input.read(probe, total, maxProbeEnd - total)
                    if (n < 0) break
                    total += n
                }
            } ?: return false
            CANDIDATE_LAYOUTS.any { cand ->
                val pos = 16 * cand.stride + cand.dataOffset
                pos + 8 <= total &&
                    probe[pos + 1] == 'C'.code.toByte() &&
                    probe[pos + 2] == 'D'.code.toByte() &&
                    probe[pos + 3] == '0'.code.toByte() &&
                    probe[pos + 4] == '0'.code.toByte() &&
                    probe[pos + 5] == '1'.code.toByte()
            }
        } catch (_: Throwable) {
            false
        }
    }

    internal fun addBytesChecked(acc: Long, delta: Long): Long {
        if (delta < 0L) throw IOException("Negative file size in disc image: $delta")
        return try {
            Math.addExact(acc, delta)
        } catch (_: ArithmeticException) {
            throw IOException("Total extracted size overflows 64-bit integer")
        }
    }

    internal fun resolveSafeExtractTarget(outCanonical: File, rel: String, isDir: Boolean): File {
        val rootPrefix = outCanonical.path.let { if (it.endsWith(File.separator)) it else it + File.separator }
        val dest = File(outCanonical, rel).canonicalFile
        val valid = if (isDir) {
            dest.path.startsWith(rootPrefix) || dest == outCanonical
        } else {
            dest.path.startsWith(rootPrefix)
        }
        if (!valid) {
            throw IOException("Illegal path in disc image: $rel")
        }
        return dest
    }

    internal fun isNoSpaceException(t: Throwable?): Boolean {
        var cur = t
        var depth = 0
        while (cur != null && depth < 16) {
            val node = cur
            val errnoMatches = runCatching {
                node is android.system.ErrnoException && (
                    node.errno == android.system.OsConstants.ENOSPC ||
                        node.errno == android.system.OsConstants.EDQUOT
                    )
            }.getOrDefault(false)
            if (errnoMatches) return true
            val msg = node.message
            if (msg != null && (
                    msg.contains("ENOSPC", ignoreCase = true) ||
                        msg.contains("No space left on device", ignoreCase = true) ||
                        msg.contains("EDQUOT", ignoreCase = true) ||
                        msg.contains("Disk quota exceeded", ignoreCase = true)
                    )
            ) {
                return true
            }
            cur = node.cause
            depth++
        }
        return false
    }

    fun extractFileToDirectory(
        isoFile: File,
        outDir: File,
        shouldSkip: (String) -> Boolean = { defaultShouldSkip(it) },
        checkCancelled: (() -> Unit)? = null,
        onProgress: ((doneBytes: Long, filesExtracted: Int) -> Unit)? = null
    ): Int {
        if (!isoFile.isFile) throw IOException("Disc image file not found: ${isoFile.name}")
        FileInputStream(isoFile).use { fis ->
            return extractChannelToDirectory(
                ch = fis.channel,
                outDir = outDir,
                shouldSkip = shouldSkip,
                checkCancelled = checkCancelled,
                onProgress = onProgress
            )
        }
    }

    fun extractUriToDirectory(
        context: Context,
        uri: Uri,
        outDir: File,
        tempScratchParent: File = AppStorage.cacheDir(context),
        shouldSkip: (String) -> Boolean = { defaultShouldSkip(it) },
        checkCancelled: (() -> Unit)? = null,
        onProgress: ((doneBytes: Long, filesExtracted: Int) -> Unit)? = null
    ): Int {
        val pfd = try {
            context.contentResolver.openFileDescriptor(uri, "r")
        } catch (_: Throwable) {
            null
        }
        if (pfd != null) {
            pfd.use {
                FileInputStream(it.fileDescriptor).use { fis ->
                    val ch = fis.channel
                    val seekable = try {
                        ch.size() >= 18L * SECTOR_DATA_SIZE && run {
                            ch.position(16L * SECTOR_DATA_SIZE)
                            true
                        }
                    } catch (_: Throwable) {
                        false
                    }
                    if (seekable) {
                        return extractChannelToDirectory(
                            ch = ch,
                            outDir = outDir,
                            shouldSkip = shouldSkip,
                            checkCancelled = checkCancelled,
                            onProgress = onProgress
                        )
                    }
                }
            }
        }

        tempScratchParent.mkdirs()
        val safSize = ArchiveExtractor.querySafSizeBytes(context, uri)
        val availBefore = try {
            StatFs(tempScratchParent.absolutePath).availableBytes
        } catch (_: Throwable) {
            Long.MAX_VALUE
        }
        val requiredTemp = if (safSize > 0L) {
            ArchiveExtractor.saturatingAddBytes(safSize.coerceAtMost(Long.MAX_VALUE / 2L), MIN_FREE_HEADROOM_BYTES)
        } else {
            MIN_FREE_HEADROOM_BYTES
        }
        if (availBefore < requiredTemp) {
            throw InsufficientSpaceException()
        }

        val tempIso = File(tempScratchParent, ".tmp_disc_${System.nanoTime()}.iso")
        try {
            val input = context.contentResolver.openInputStream(uri)
                ?: throw IOException("Cannot open disc image URI")
            try {
                input.use { src ->
                    tempIso.outputStream().buffered(256 * 1024).use { dst ->
                        val buf = ByteArray(256 * 1024)
                        var copied = 0L
                        var lastSpaceCheck = 0L
                        var lastTick = 0L
                        while (true) {
                            checkCancelled?.invoke()
                            val n = src.read(buf)
                            if (n < 0) break
                            dst.write(buf, 0, n)
                            copied += n
                            if (copied - lastSpaceCheck >= 16L * 1024L * 1024L) {
                                lastSpaceCheck = copied
                                val availNow = try {
                                    StatFs(tempScratchParent.absolutePath).availableBytes
                                } catch (_: Throwable) {
                                    Long.MAX_VALUE
                                }
                                if (availNow < MIN_FREE_HEADROOM_BYTES) {
                                    throw InsufficientSpaceException()
                                }
                            }
                            val now = monotonicTimeMs()
                            if (onProgress != null && now - lastTick >= 200) {
                                onProgress(copied, 0)
                                lastTick = now
                            }
                        }
                    }
                }
            } catch (e: IOException) {
                if (isNoSpaceException(e)) {
                    throw InsufficientSpaceException()
                }
                throw e
            }
            return extractFileToDirectory(
                isoFile = tempIso,
                outDir = outDir,
                shouldSkip = shouldSkip,
                checkCancelled = checkCancelled,
                onProgress = onProgress
            )
        } finally {
            tempIso.delete()
        }
    }

    private data class RootDescriptor(
        val layout: SectorLayout,
        val rootLba: Long,
        val rootSize: Long,
        val joliet: Boolean
    )

    private fun monotonicTimeMs(): Long = try {
        SystemClock.elapsedRealtime()
    } catch (_: Throwable) {
        System.nanoTime() / 1_000_000L
    }

    private fun openRootDescriptor(ch: FileChannel): RootDescriptor? {
        val fileSize = ch.size()
        val layout = CANDIDATE_LAYOUTS.firstOrNull { cand ->
            val probePos = 16L * cand.stride + cand.dataOffset
            if (probePos + 8 > fileSize) return@firstOrNull false
            val hdr = readExact(ch, probePos, 8) ?: return@firstOrNull false
            hdr[1] == 'C'.code.toByte() &&
                hdr[2] == 'D'.code.toByte() &&
                hdr[3] == '0'.code.toByte() &&
                hdr[4] == '0'.code.toByte() &&
                hdr[5] == '1'.code.toByte()
        } ?: return null

        var pvdLba = -1L
        var pvdSize = 0L
        var svdLba = -1L
        var svdSize = 0L

        for (sec in 16..64) {
            val secData = readLogicalSectors(ch, layout, sec.toLong(), SECTOR_DATA_SIZE) ?: break
            if (secData[1] != 'C'.code.toByte() ||
                secData[2] != 'D'.code.toByte() ||
                secData[3] != '0'.code.toByte() ||
                secData[4] != '0'.code.toByte() ||
                secData[5] != '1'.code.toByte()
            ) {
                break
            }
            val type = secData[0].toInt() and 0xFF
            if (type == 255) break
            if (type == 1) {
                pvdLba = le32u(secData, 158)
                pvdSize = le32u(secData, 166)
            } else if (type == 2) {
                val e0 = secData[88].toInt() and 0xFF
                val e1 = secData[89].toInt() and 0xFF
                val e2 = secData[90].toInt() and 0xFF
                if (e0 == 0x25 && e1 == 0x2F && (e2 == 0x40 || e2 == 0x43 || e2 == 0x45)) {
                    svdLba = le32u(secData, 158)
                    svdSize = le32u(secData, 166)
                }
            }
        }

        return when {
            svdLba >= 0 && svdSize > 0 -> RootDescriptor(layout, svdLba, svdSize, true)
            pvdLba >= 0 && pvdSize > 0 -> RootDescriptor(layout, pvdLba, pvdSize, false)
            else -> null
        }
    }

    fun extractChannelToDirectory(
        ch: FileChannel,
        outDir: File,
        shouldSkip: (String) -> Boolean,
        checkCancelled: (() -> Unit)? = null,
        onProgress: ((doneBytes: Long, filesExtracted: Int) -> Unit)? = null
    ): Int {
        val desc = openRootDescriptor(ch)
            ?: throw IOException("Unsupported or invalid ISO9660/MDF/BIN disc image")
        if (!outDir.exists() && !outDir.mkdirs()) {
            throw IOException("Cannot create output directory: ${outDir.path}")
        }
        val outCanonical = outDir.canonicalFile
        val pathResolver = ArchiveExtractor.CaseInsensitivePathResolver(outCanonical)

        val channelSize = ch.size()
        val tasks = mutableListOf<FileExtractTask>()
        val dirQueue = ArrayDeque<DirWalkTask>()
        val visited = HashSet<Long>()
        val seenDirs = HashSet<String>()
        val seenFiles = HashSet<String>()
        dirQueue.add(DirWalkTask("", desc.rootLba, desc.rootSize, 0))
        var totalBytes = 0L
        var totalEntries = 0

        while (dirQueue.isNotEmpty()) {
            checkCancelled?.invoke()
            val (prefix, dlba, dsize, depth) = dirQueue.removeFirst()
            if (!visited.add(dlba)) throw IOException("Cyclic or repeated ISO directory extent: $dlba")
            if (dsize <= 0L || dsize > channelSize || dsize > MAX_DIR_EXTENT_BYTES) {
                throw IOException("Invalid ISO directory extent size: $dsize")
            }
            val rawDir = readExtentBytes(ch, desc.layout, dlba, dsize)
            val entries = parseDirectory(rawDir, desc.joliet)
            for (e in entries) {
                checkCancelled?.invoke()
                if (++totalEntries > MAX_ENTRIES) {
                    throw IOException("ISO image exceeds maximum entry count ($MAX_ENTRIES)")
                }
                val rel = if (prefix.isEmpty()) e.name else "$prefix/${e.name}"
                if (shouldSkip(rel)) continue
                if (e.isDir) {
                    val dest = pathResolver.resolveDir(rel, createDirs = true)
                        ?: throw IOException("File/directory path collision in disc image: $rel")
                    val destKey = dest.path.lowercase(Locale.ROOT)
                    if (destKey in seenFiles || dest.isFile) {
                        throw IOException("File/directory path collision in disc image: $rel")
                    }
                    seenDirs.add(destKey)
                    if (e.extents.isNotEmpty()) {
                        if (depth >= MAX_DIR_DEPTH) {
                            throw IOException("ISO directory nesting exceeds maximum depth ($MAX_DIR_DEPTH)")
                        }
                        val (clba, csize) = e.extents[0]
                        dirQueue.add(DirWalkTask(rel, clba, csize, depth + 1))
                    }
                } else {
                    val dest = pathResolver.resolveFile(rel, createParentDirs = true)
                        ?: throw IOException("File/directory path collision in disc image: $rel")
                    val destKey = dest.path.lowercase(Locale.ROOT)
                    if (destKey in seenDirs) {
                        throw IOException("File/directory path collision in disc image: $rel")
                    }
                    seenFiles.add(destKey)
                    var fileSize = 0L
                    for (ext in e.extents) {
                        fileSize = addBytesChecked(fileSize, ext.second)
                    }
                    totalBytes = addBytesChecked(totalBytes, fileSize)
                    tasks.add(FileExtractTask(rel, dest, e.extents, fileSize))
                }
            }
        }

        if (totalBytes > 0L) {
            val avail = try {
                StatFs(outCanonical.path).availableBytes - MIN_FREE_HEADROOM_BYTES
            } catch (_: Throwable) {
                Long.MAX_VALUE
            }
            if (totalBytes > avail) {
                throw InsufficientSpaceException()
            }
        }

        val ioBuf = ByteArray(STREAM_BUF_SECTORS * SECTOR_DATA_SIZE)
        val rawStrideBuf = if (desc.layout.stride != SECTOR_DATA_SIZE || desc.layout.dataOffset != 0) {
            ByteArray(STREAM_BUF_SECTORS * desc.layout.stride)
        } else {
            null
        }
        var doneBytes = 0L
        var filesDone = 0
        var lastTick = 0L

        for (task in tasks) {
            checkCancelled?.invoke()
            task.target.parentFile?.let { p ->
                if (p.exists() && !p.isDirectory) {
                    throw IOException("File/directory collision at parent of ${task.relPath}")
                }
                if (!p.exists() && !p.mkdirs()) {
                    throw IOException("Cannot create parent directory for ${task.relPath}")
                }
            }
            if (task.target.isDirectory) {
                throw IOException("File/directory collision at ${task.relPath}")
            }
            try {
                task.target.outputStream().buffered(256 * 1024).use { out ->
                    for ((extLba, extLen) in task.extents) {
                        var remaining = extLen
                        var curLba = extLba
                        while (remaining > 0L) {
                            checkCancelled?.invoke()
                            if (rawStrideBuf == null) {
                                val chunk = minOf(remaining, ioBuf.size.toLong()).toInt()
                                val sectorsUsed = ((chunk + SECTOR_DATA_SIZE - 1) / SECTOR_DATA_SIZE).toLong()
                                readFullyAt(ch, curLba * SECTOR_DATA_SIZE, ioBuf, chunk)
                                out.write(ioBuf, 0, chunk)
                                curLba += sectorsUsed
                                remaining -= chunk
                                doneBytes += chunk
                            } else {
                                val sectors = minOf(
                                    ((remaining + SECTOR_DATA_SIZE - 1) / SECTOR_DATA_SIZE),
                                    STREAM_BUF_SECTORS.toLong()
                                ).toInt()
                                val batchStartOff = curLba * desc.layout.stride + desc.layout.dataOffset
                                val lastSectorBytes = minOf(
                                    remaining - (sectors - 1).toLong() * SECTOR_DATA_SIZE,
                                    SECTOR_DATA_SIZE.toLong()
                                ).toInt()
                                val rawBytesNeeded = (sectors - 1) * desc.layout.stride + lastSectorBytes
                                readFullyAt(ch, batchStartOff, rawStrideBuf, rawBytesNeeded)
                                var srcOff = 0
                                var dstOff = 0
                                for (s in 0 until sectors) {
                                    val toCopy = minOf(remaining, SECTOR_DATA_SIZE.toLong()).toInt()
                                    System.arraycopy(rawStrideBuf, srcOff, ioBuf, dstOff, toCopy)
                                    srcOff += desc.layout.stride
                                    dstOff += toCopy
                                    remaining -= toCopy
                                }
                                out.write(ioBuf, 0, dstOff)
                                doneBytes += dstOff
                                curLba += sectors
                            }
                            if (onProgress != null) {
                                val now = monotonicTimeMs()
                                if (now - lastTick >= 150) {
                                    onProgress(doneBytes, filesDone)
                                    lastTick = now
                                }
                            }
                        }
                    }
                }
                filesDone++
            } catch (e: IOException) {
                runCatching { task.target.delete() }
                if (isNoSpaceException(e)) {
                    throw InsufficientSpaceException()
                }
                throw e
            }
        }
        onProgress?.invoke(doneBytes, filesDone)
        return tasks.size
    }

    private fun parseDirectory(buf: ByteArray, joliet: Boolean): List<DirEntry> {
        val result = mutableListOf<DirEntry>()
        var pos = 0
        while (pos + 33 <= buf.size) {
            val recLen = buf[pos].toInt() and 0xFF
            if (recLen == 0) {
                pos = ((pos / SECTOR_DATA_SIZE) + 1) * SECTOR_DATA_SIZE
                continue
            }
            if (recLen < 33) break
            if (pos + recLen > buf.size) break
            val lba = le32u(buf, pos + 2)
            val dataLen = le32u(buf, pos + 10)
            val flags = buf[pos + 25].toInt() and 0xFF
            val isDir = (flags and 0x02) != 0
            val multiExtent = (flags and 0x80) != 0
            val idLen = buf[pos + 32].toInt() and 0xFF
            if (idLen > 0 && pos + 33 + idLen <= pos + recLen) {
                val idBytes = buf.copyOfRange(pos + 33, pos + 33 + idLen)
                val isSelfOrParent = idLen == 1 && (idBytes[0] == 0.toByte() || idBytes[0] == 1.toByte())
                if (!isSelfOrParent) {
                    val name = sanitizeName(decodeIsoName(idBytes, joliet))
                    if (name != null) {
                        val last = result.lastOrNull()
                        if (!isDir && last != null && !last.isDir && last.lastWasMultiExtent && last.name == name) {
                            last.extents.add(lba to dataLen)
                            last.lastWasMultiExtent = multiExtent
                        } else {
                            result.add(
                                DirEntry(
                                    name = name,
                                    isDir = isDir,
                                    extents = mutableListOf(lba to dataLen),
                                    lastWasMultiExtent = multiExtent
                                )
                            )
                        }
                    }
                }
            }
            pos += recLen
        }
        return result
    }

    private fun decodeIsoName(bytes: ByteArray, joliet: Boolean): String {
        val raw = if (joliet) {
            String(bytes, Charsets.UTF_16BE).trimEnd('\u0000')
        } else {
            ArchiveExtractor.decodeBestCjkText(bytes, preferGbkOnTie = false)
        }
        val semi = raw.lastIndexOf(';')
        val stripped = if (semi > 0 && raw.substring(semi + 1).all { it in '0'..'9' }) {
            raw.substring(0, semi)
        } else {
            raw
        }
        return if (!joliet) stripped.trimEnd('.') else stripped
    }

    private fun sanitizeName(name: String): String? {
        val trimmed = name.trimEnd('\u0000')
        if (trimmed.isEmpty() || trimmed == "." || trimmed == "..") return null
        if ('/' in trimmed || '\\' in trimmed || '\u0000' in trimmed) return null
        return trimmed
    }

    private fun readExtentBytes(ch: FileChannel, layout: SectorLayout, lba: Long, len: Long): ByteArray {
        val safeLen = len.coerceAtMost(32L * 1024 * 1024).toInt()
        if (safeLen <= 0) return ByteArray(0)
        val out = ByteArray(safeLen)
        if (layout.stride == SECTOR_DATA_SIZE && layout.dataOffset == 0) {
            readFullyAt(ch, lba * SECTOR_DATA_SIZE, out, safeLen)
            return out
        }
        val totalSectors = (safeLen + SECTOR_DATA_SIZE - 1) / SECTOR_DATA_SIZE
        val batchCap = minOf(totalSectors, STREAM_BUF_SECTORS)
        val rawBuf = ByteArray(batchCap * layout.stride)
        var remaining = safeLen
        var curLba = lba
        var dstOff = 0
        while (remaining > 0) {
            val sectors = minOf((remaining + SECTOR_DATA_SIZE - 1) / SECTOR_DATA_SIZE, batchCap)
            val batchStartOff = curLba * layout.stride + layout.dataOffset
            val lastSectorBytes = minOf(remaining - (sectors - 1) * SECTOR_DATA_SIZE, SECTOR_DATA_SIZE)
            val rawBytesNeeded = (sectors - 1) * layout.stride + lastSectorBytes
            readFullyAt(ch, batchStartOff, rawBuf, rawBytesNeeded)
            var srcOff = 0
            for (s in 0 until sectors) {
                val n = minOf(remaining, SECTOR_DATA_SIZE)
                System.arraycopy(rawBuf, srcOff, out, dstOff, n)
                srcOff += layout.stride
                dstOff += n
                remaining -= n
            }
            curLba += sectors
        }
        return out
    }

    private fun readLogicalSectors(ch: FileChannel, layout: SectorLayout, lba: Long, len: Int): ByteArray? {
        val off = lba * layout.stride + layout.dataOffset
        if (off + len > ch.size()) return null
        return readExact(ch, off, len)
    }

    private fun readExact(ch: FileChannel, offset: Long, len: Int): ByteArray? {
        if (offset < 0 || offset + len > ch.size()) return null
        val buf = ByteArray(len)
        readFullyAt(ch, offset, buf, len)
        return buf
    }

    private fun readFullyAt(ch: FileChannel, offset: Long, dst: ByteArray, len: Int) {
        val bb = ByteBuffer.wrap(dst, 0, len)
        var pos = offset
        while (bb.hasRemaining()) {
            val n = ch.read(bb, pos)
            if (n < 0) throw IOException("Unexpected EOF while reading disc image at $pos")
            pos += n
        }
    }

    private fun le32u(b: ByteArray, off: Int): Long {
        return (b[off].toLong() and 0xFFL) or
            ((b[off + 1].toLong() and 0xFFL) shl 8) or
            ((b[off + 2].toLong() and 0xFFL) shl 16) or
            ((b[off + 3].toLong() and 0xFFL) shl 24)
    }
}
