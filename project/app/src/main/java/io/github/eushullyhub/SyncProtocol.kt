package io.github.eushullyhub

import java.util.Locale

enum class SyncProtocol(
    val id: String,
    val nativeCode: Int,
    val displayName: String,
    val defaultScheme: String,
    val supportsAuth: Boolean,
    val supportsSmbDomain: Boolean,
    val supportsSshKey: Boolean,
    val supportsTlsInsecure: Boolean
) {
    WEBDAV(
        id = "webdav",
        nativeCode = 0,
        displayName = "WebDAV",
        defaultScheme = "https",
        supportsAuth = true,
        supportsSmbDomain = false,
        supportsSshKey = false,
        supportsTlsInsecure = false
    ),
    SMB(
        id = "smb",
        nativeCode = 1,
        displayName = "SMB",
        defaultScheme = "smb",
        supportsAuth = true,
        supportsSmbDomain = true,
        supportsSshKey = false,
        supportsTlsInsecure = false
    ),
    SFTP(
        id = "sftp",
        nativeCode = 2,
        displayName = "SFTP",
        defaultScheme = "sftp",
        supportsAuth = true,
        supportsSmbDomain = false,
        supportsSshKey = true,
        supportsTlsInsecure = false
    ),
    FTP(
        id = "ftp",
        nativeCode = 3,
        displayName = "FTP",
        defaultScheme = "ftp",
        supportsAuth = true,
        supportsSmbDomain = false,
        supportsSshKey = false,
        supportsTlsInsecure = true
    ),
    NFS(
        id = "nfs",
        nativeCode = 4,
        displayName = "NFS",
        defaultScheme = "nfs",
        supportsAuth = false,
        supportsSmbDomain = false,
        supportsSshKey = false,
        supportsTlsInsecure = false
    );

    fun normalizeServerUrl(raw: String): String {
        val trimmed = raw.trim()
        if (trimmed.isEmpty()) return ""
        if (this == WEBDAV) {
            return WebDavClient.normalizeServerUrl(trimmed)
        }
        val nativeNorm = NativeSyncClient.normalizeUrlOrNull(nativeCode, trimmed)
        if (nativeNorm != null) return nativeNorm
        // Fallback when running under JVM unit tests without libsync_jni.so
        if (trimmed.indexOf('\r') >= 0 || trimmed.indexOf('\n') >= 0 ||
            trimmed.indexOf('?') >= 0 || trimmed.indexOf('#') >= 0
        ) {
            return trimmed
        }
        val withScheme = if (trimmed.contains("://")) trimmed else "$defaultScheme://$trimmed"
        return withScheme.trimEnd('/')
    }

    companion object {
        @JvmField
        val UI_ORDER: List<SyncProtocol> = listOf(SMB, SFTP, WEBDAV, FTP, NFS)

        @JvmStatic
        fun fromId(raw: String?): SyncProtocol {
            val clean = raw?.trim()?.lowercase(Locale.ROOT).orEmpty()
            return when (clean) {
                "smb", "smb2", "smb3" -> SMB
                "sftp", "ssh" -> SFTP
                "ftp", "ftps", "ftpes" -> FTP
                "nfs", "nfs3", "nfs4" -> NFS
                else -> WEBDAV
            }
        }

        @JvmStatic
        fun fromUrl(url: String?): SyncProtocol {
            val lower = url?.trim()?.lowercase(Locale.ROOT).orEmpty()
            return when {
                lower.startsWith("smb://") -> SMB
                lower.startsWith("sftp://") -> SFTP
                lower.startsWith("ftp://") || lower.startsWith("ftps://") || lower.startsWith("ftpes://") -> FTP
                lower.startsWith("nfs://") -> NFS
                else -> WEBDAV
            }
        }
    }
}
