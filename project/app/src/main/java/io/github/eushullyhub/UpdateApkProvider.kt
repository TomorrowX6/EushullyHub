package io.github.eushullyhub

import android.content.ContentProvider
import android.content.ContentValues
import android.content.Context
import android.database.Cursor
import android.database.MatrixCursor
import android.net.Uri
import android.os.ParcelFileDescriptor
import android.provider.OpenableColumns
import java.io.File
import java.io.FileNotFoundException

class UpdateApkProvider : ContentProvider() {
    companion object {
        const val UPDATES_DIR_NAME = "app_updates"
        const val APK_MIME_TYPE = "application/vnd.android.package-archive"

        fun authorityFor(packageName: String): String = "$packageName.updateapk"

        fun updatesDir(context: Context): File = File(context.cacheDir, UPDATES_DIR_NAME)

        fun uriFor(context: Context, apkFile: File): Uri = Uri.Builder()
            .scheme("content")
            .authority(authorityFor(context.packageName))
            .appendPath(apkFile.name)
            .build()
    }

    override fun onCreate(): Boolean = true

    @Throws(FileNotFoundException::class)
    fun resolveApkFile(uri: Uri): File {
        val ctx = context ?: throw FileNotFoundException("Provider context unavailable")
        val baseDir = updatesDir(ctx).canonicalFile
        val fileName = uri.lastPathSegment?.trim().orEmpty()
        if (fileName.isEmpty() ||
            fileName.contains('/') ||
            fileName.contains('\\') ||
            fileName.contains("..") ||
            !fileName.endsWith(".apk", ignoreCase = true)
        ) {
            throw FileNotFoundException("Invalid update APK URI")
        }
        val target = File(baseDir, fileName).canonicalFile
        if (target.parentFile != baseDir || !target.isFile) {
            throw FileNotFoundException("Update APK file not found")
        }
        return target
    }

    override fun query(
        uri: Uri,
        projection: Array<out String>?,
        selection: String?,
        selectionArgs: Array<out String>?,
        sortOrder: String?
    ): Cursor {
        val file = resolveApkFile(uri)
        val requested = projection ?: arrayOf(OpenableColumns.DISPLAY_NAME, OpenableColumns.SIZE)
        val cols = ArrayList<String>(requested.size)
        val vals = ArrayList<Any?>(requested.size)
        for (col in requested) {
            when (col) {
                OpenableColumns.DISPLAY_NAME -> {
                    cols.add(OpenableColumns.DISPLAY_NAME)
                    vals.add(file.name)
                }
                OpenableColumns.SIZE -> {
                    cols.add(OpenableColumns.SIZE)
                    vals.add(file.length())
                }
            }
        }
        val cursor = MatrixCursor(cols.toTypedArray(), 1)
        cursor.addRow(vals.toTypedArray())
        return cursor
    }

    override fun getType(uri: Uri): String = APK_MIME_TYPE

    override fun openFile(uri: Uri, mode: String): ParcelFileDescriptor {
        if (mode != "r") {
            throw SecurityException("Read-only update APK provider")
        }
        val file = resolveApkFile(uri)
        return ParcelFileDescriptor.open(file, ParcelFileDescriptor.MODE_READ_ONLY)
    }

    override fun insert(uri: Uri, values: ContentValues?): Uri? =
        throw UnsupportedOperationException()

    override fun delete(uri: Uri, selection: String?, selectionArgs: Array<out String>?): Int =
        throw UnsupportedOperationException()

    override fun update(
        uri: Uri,
        values: ContentValues?,
        selection: String?,
        selectionArgs: Array<out String>?
    ): Int = throw UnsupportedOperationException()
}
