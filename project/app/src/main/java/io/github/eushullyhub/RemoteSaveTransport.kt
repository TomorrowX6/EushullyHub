package io.github.eushullyhub

import java.io.Closeable
import java.io.IOException
import java.util.concurrent.atomic.AtomicBoolean
import java.util.concurrent.atomic.AtomicLong

internal interface RemoteSaveTransport : Closeable {
    fun testConnection(remoteRootPath: String = "")
    fun ensureDirectory(relativeDirPath: String)
    fun listDirectory(relativeDirPath: String, parentRelPath: String = ""): List<WebDavEntry>?
    fun download(relativeFilePath: String, expected: WebDavEntry? = null): ByteArray
    fun upload(
        relativeFilePath: String,
        data: ByteArray,
        expectedEtag: String? = null,
        createOnly: Boolean = false
    ): Pair<String?, String?>
    fun cancel()
    override fun close() {}
}

internal class WebDavTransportAdapter(
    private val client: WebDavClient
) : RemoteSaveTransport {
    override fun testConnection(remoteRootPath: String) = client.testConnection(remoteRootPath)
    override fun ensureDirectory(relativeDirPath: String) = client.ensureDirectory(relativeDirPath)
    override fun listDirectory(relativeDirPath: String, parentRelPath: String): List<WebDavEntry>? =
        client.listDirectory(relativeDirPath, parentRelPath)
    override fun download(relativeFilePath: String, expected: WebDavEntry?): ByteArray =
        client.download(relativeFilePath)
    override fun upload(
        relativeFilePath: String,
        data: ByteArray,
        expectedEtag: String?,
        createOnly: Boolean
    ): Pair<String?, String?> = client.upload(relativeFilePath, data, expectedEtag, createOnly)
    override fun cancel() = client.cancel()
}

internal object NativeSyncClient {
    private const val ERR_AUTH = -3
    private const val ERR_CONFLICT = -4

    @Volatile
    private var loadAttempted = false

    @Volatile
    private var loaded = false

    @Volatile
    private var loadError: Throwable? = null

    fun isAvailable(): Boolean {
        ensureLoaded()
        return loaded
    }

    private fun ensureLoaded() {
        if (loadAttempted) return
        synchronized(this) {
            if (loadAttempted) return
            loadAttempted = true
            try {
                System.loadLibrary("sync_jni")
                loaded = true
            } catch (t: Throwable) {
                loaded = false
                loadError = t
            }
        }
    }

    private fun requireLoaded() {
        ensureLoaded()
        if (!loaded) {
            throw IOException(
                "Native sync transport library (libsync_jni.so) is unavailable: ${loadError?.message ?: "not loaded"}"
            )
        }
    }

    fun normalizeUrlOrNull(protocolCode: Int, rawUrl: String): String? {
        if (!isAvailable()) return null
        return nativeNormalizeUrl(protocolCode, rawUrl)
    }

    fun mapNativeError(encoded: String?): IOException {
        val raw = encoded?.trim().orEmpty()
        val colon = raw.indexOf(':')
        val code = if (colon > 0) raw.substring(0, colon).toIntOrNull() else null
        val msg = if (colon > 0 && colon + 1 < raw.length) raw.substring(colon + 1) else raw.ifEmpty { "Sync operation failed" }
        return when (code) {
            ERR_AUTH -> WebDavHttpException(401, msg)
            ERR_CONFLICT -> WebDavHttpException(412, msg)
            else -> IOException(msg)
        }
    }

    fun testConnection(config: WebDavConfig, timeoutMs: Int = 15_000) {
        requireLoaded()
        val err = nativeTestConnection(
            config.protocol.nativeCode,
            config.normalizedServerUrl(),
            config.username.trim(),
            config.password,
            config.normalizedRemotePath(),
            config.smbDomain.trim(),
            config.sshPrivateKey,
            config.tlsInsecure,
            timeoutMs
        )
        if (err != null) throw mapNativeError(err)
    }

    fun openSession(config: WebDavConfig, timeoutMs: Int = 15_000): Long {
        requireLoaded()
        val errOut = arrayOfNulls<String>(1)
        val handle = nativeOpenSession(
            config.protocol.nativeCode,
            config.normalizedServerUrl(),
            config.username.trim(),
            config.password,
            config.normalizedRemotePath(),
            config.smbDomain.trim(),
            config.sshPrivateKey,
            config.tlsInsecure,
            timeoutMs,
            errOut
        )
        if (handle == 0L) {
            throw mapNativeError(errOut[0])
        }
        return handle
    }

    fun cancelSession(handle: Long) {
        if (handle != 0L && loaded) nativeCancelSession(handle)
    }

    fun closeSession(handle: Long) {
        if (handle != 0L && loaded) nativeCloseSession(handle)
    }

    fun ensureDir(handle: Long, relDir: String) {
        val err = nativeEnsureDir(handle, relDir)
        if (err != null) throw mapNativeError(err)
    }

    fun listDir(handle: Long, relDir: String, parentRel: String): List<WebDavEntry>? {
        val errOut = arrayOfNulls<String>(1)
        val raw = nativeListDir(handle, relDir, parentRel, errOut)
        if (errOut[0] != null) throw mapNativeError(errOut[0])
        if (raw == null) return null
        val out = ArrayList<WebDavEntry>(raw.size / 6)
        var i = 0
        while (i + 5 < raw.size) {
            val name = raw[i].orEmpty()
            val relPath = raw[i + 1].orEmpty()
            val isDir = raw[i + 2] == "1"
            val size = raw[i + 3]?.toLongOrNull() ?: -1L
            val metaTag = raw[i + 4]?.takeIf { it.isNotEmpty() }
            val mtime = raw[i + 5]?.takeIf { it.isNotEmpty() }
            out.add(
                WebDavEntry(
                    name = name,
                    relativePath = relPath,
                    isDirectory = isDir,
                    size = size,
                    etag = metaTag,
                    lastModified = mtime
                )
            )
            i += 6
        }
        return out
    }

    fun download(handle: Long, relPath: String): ByteArray {
        val errOut = arrayOfNulls<String>(1)
        val bytes = nativeDownload(handle, relPath, errOut)
        if (errOut[0] != null || bytes == null) throw mapNativeError(errOut[0])
        return bytes
    }

    fun upload(
        handle: Long,
        relPath: String,
        data: ByteArray,
        expectedMetaTag: String?,
        createOnly: Boolean
    ): Pair<String?, String?> {
        val outMeta = arrayOfNulls<String>(2)
        val errOut = arrayOfNulls<String>(1)
        val rc = nativeUpload(handle, relPath, data, expectedMetaTag, createOnly, outMeta, errOut)
        if (rc != 0) throw mapNativeError(errOut[0] ?: "$rc:Upload failed")
        val metaTag = outMeta[0]?.takeIf { it.isNotEmpty() }
        val mtime = outMeta[1]?.takeIf { it.isNotEmpty() }
        return Pair(metaTag, mtime)
    }

    @JvmStatic private external fun nativeIsProtocolSupported(protocol: Int): Boolean
    @JvmStatic private external fun nativeNormalizeUrl(protocol: Int, rawUrl: String): String?
    @JvmStatic private external fun nativeTestConnection(
        protocol: Int,
        serverUrl: String,
        username: String,
        password: String,
        remotePath: String,
        smbDomain: String,
        sshKey: String,
        tlsInsecure: Boolean,
        timeoutMs: Int
    ): String?
    @JvmStatic private external fun nativeOpenSession(
        protocol: Int,
        serverUrl: String,
        username: String,
        password: String,
        remotePath: String,
        smbDomain: String,
        sshKey: String,
        tlsInsecure: Boolean,
        timeoutMs: Int,
        errOut: Array<String?>
    ): Long
    @JvmStatic private external fun nativeCancelSession(handle: Long)
    @JvmStatic private external fun nativeCloseSession(handle: Long)
    @JvmStatic private external fun nativeEnsureDir(handle: Long, relDir: String): String?
    @JvmStatic private external fun nativeListDir(
        handle: Long,
        relDir: String,
        parentRel: String,
        errOut: Array<String?>
    ): Array<String?>?
    @JvmStatic private external fun nativeDownload(
        handle: Long,
        relPath: String,
        errOut: Array<String?>
    ): ByteArray?
    @JvmStatic private external fun nativeUpload(
        handle: Long,
        relPath: String,
        data: ByteArray,
        expectedMetaTag: String?,
        createOnly: Boolean,
        outMeta: Array<String?>,
        errOut: Array<String?>
    ): Int
    @JvmStatic private external fun nativeDelete(handle: Long, relPath: String): String?
}

internal class NativeSyncTransport(
    private val config: WebDavConfig,
    private val timeoutMs: Int = 15_000
) : RemoteSaveTransport {
    private val handleRef = AtomicLong(0L)
    private val cancelled = AtomicBoolean(false)

    private fun requireSession(): Long {
        if (cancelled.get()) throw IOException("Sync cancelled")
        val existing = handleRef.get()
        if (existing != 0L) return existing
        synchronized(this) {
            if (cancelled.get()) throw IOException("Sync cancelled")
            val cur = handleRef.get()
            if (cur != 0L) return cur
            val opened = NativeSyncClient.openSession(config, timeoutMs)
            handleRef.set(opened)
            if (cancelled.get()) {
                NativeSyncClient.cancelSession(opened)
                throw IOException("Sync cancelled")
            }
            return opened
        }
    }

    override fun testConnection(remoteRootPath: String) {
        if (cancelled.get()) throw IOException("Sync cancelled")
        val effective = if (remoteRootPath.isNotBlank()) config.copy(remotePath = remoteRootPath) else config
        NativeSyncClient.testConnection(effective, timeoutMs)
    }

    override fun ensureDirectory(relativeDirPath: String) {
        val h = requireSession()
        NativeSyncClient.ensureDir(h, relativeDirPath.trim('/'))
    }

    override fun listDirectory(relativeDirPath: String, parentRelPath: String): List<WebDavEntry>? {
        val h = requireSession()
        return NativeSyncClient.listDir(h, relativeDirPath.trim('/'), parentRelPath.trim('/'))
    }

    override fun download(relativeFilePath: String, expected: WebDavEntry?): ByteArray {
        val h = requireSession()
        val bytes = NativeSyncClient.download(h, relativeFilePath.trim('/'))
        if (expected != null && expected.size >= 0L && bytes.size.toLong() != expected.size) {
            throw IOException("Download $relativeFilePath returned ${bytes.size} bytes, expected ${expected.size}")
        }
        return bytes
    }

    override fun upload(
        relativeFilePath: String,
        data: ByteArray,
        expectedEtag: String?,
        createOnly: Boolean
    ): Pair<String?, String?> {
        val h = requireSession()
        return NativeSyncClient.upload(h, relativeFilePath.trim('/'), data, expectedEtag, createOnly)
    }

    override fun cancel() {
        cancelled.set(true)
        val h = handleRef.get()
        if (h != 0L) {
            NativeSyncClient.cancelSession(h)
        }
    }

    override fun close() {
        val h = handleRef.getAndSet(0L)
        if (h != 0L) {
            NativeSyncClient.closeSession(h)
        }
    }
}
