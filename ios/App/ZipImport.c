#define _XOPEN_SOURCE 700
#include "ZipImport.h"

#include <archive.h>
#include <archive_entry.h>
#include <limits.h>
#include <stdio.h>
#include <stdlib.h>
#include <string.h>

static int safe_path(const char *path)
{
    if (!path || !path[0] || path[0] == '/' || strchr(path, '\\')) return 0;
    while (*path) {
        size_t length = strcspn(path, "/");
        if (length == 2 && path[0] == '.' && path[1] == '.') return 0;
        path += length;
        if (*path == '/') path++;
    }
    return 1;
}

static int extract(const char *source, const char *destination, const char *password,
                   int zip_only, char *error, int error_capacity)
{
    char resolved[PATH_MAX];
    if (!realpath(destination, resolved)) {
        if (error_capacity > 0)
            snprintf(error, (size_t)error_capacity, "Could not resolve the extraction directory");
        return -1;
    }
    struct archive *reader = archive_read_new();
    struct archive *writer = archive_write_disk_new();
    const char *message = "Could not allocate archive reader";
    int result = -1;
    if (!reader || !writer) goto done;
    archive_read_support_format_zip(reader);
    if (!zip_only) {
        archive_read_support_format_rar(reader);
        archive_read_support_format_rar5(reader);
        archive_read_support_format_7zip(reader);
        archive_read_support_format_tar(reader);
        archive_read_support_filter_gzip(reader);
        archive_read_support_filter_xz(reader);
    }
    if (password && *password) archive_read_add_passphrase(reader, password);
    archive_write_disk_set_options(writer, ARCHIVE_EXTRACT_SECURE_SYMLINKS |
        ARCHIVE_EXTRACT_SECURE_NODOTDOT | ARCHIVE_EXTRACT_NO_OVERWRITE);
    if (archive_read_open_filename(reader, source, 64 * 1024) != ARCHIVE_OK) {
        message = archive_error_string(reader);
        goto done;
    }

    for (;;) {
        struct archive_entry *entry;
        int status = archive_read_next_header(reader, &entry);
        if (status == ARCHIVE_EOF) break;
        if (status != ARCHIVE_OK) {
            message = archive_error_string(reader);
            goto done;
        }
        const char *name = archive_entry_pathname(entry);
        int type = archive_entry_filetype(entry);
        if (!safe_path(name) || (type != AE_IFREG && type != AE_IFDIR) ||
                archive_entry_symlink(entry) || archive_entry_hardlink(entry)) {
            message = "Archive contains an unsafe path or unsupported entry";
            goto done;
        }
        char path[PATH_MAX];
        int length = snprintf(path, sizeof(path), "%s/%s", resolved, name);
        if (length < 0 || length >= (int)sizeof(path)) {
            message = "Archive entry path is too long";
            goto done;
        }
        archive_entry_set_pathname(entry, path);
        archive_entry_set_perm(entry, type == AE_IFDIR ? 0700 : 0600);
        if (archive_write_header(writer, entry) != ARCHIVE_OK) {
            message = archive_error_string(writer);
            goto done;
        }
        if (type == AE_IFREG) {
            const void *buffer;
            size_t size;
            la_int64_t offset;
            while ((status = archive_read_data_block(reader, &buffer, &size, &offset)) == ARCHIVE_OK) {
                if (archive_write_data_block(writer, buffer, size, offset) != ARCHIVE_OK) {
                    message = archive_error_string(writer);
                    goto done;
                }
            }
            if (status != ARCHIVE_EOF) {
                message = archive_error_string(reader);
                if (archive_entry_is_encrypted(entry)) result = -2;
                goto done;
            }
        }
        if (archive_write_finish_entry(writer) != ARCHIVE_OK) {
            message = archive_error_string(writer);
            goto done;
        }
    }
    result = 0;
done:
    if (result != 0 && error_capacity > 0)
        snprintf(error, (size_t)error_capacity, "%s", message ? message : "Could not extract archive");
    if (writer) archive_write_free(writer);
    if (reader) archive_read_free(reader);
    return result;
}

int eushully_extract_zip(const char *source, const char *destination, char *error, int error_capacity)
{
    return extract(source, destination, NULL, 1, error, error_capacity);
}

int eushully_extract_archive(const char *source, const char *destination, const char *password,
                            char *error, int error_capacity)
{
    return extract(source, destination, password, 0, error, error_capacity);
}
