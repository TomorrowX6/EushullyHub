#define _XOPEN_SOURCE 700
#ifdef __APPLE__
#define _DARWIN_C_SOURCE
#endif
#include "ZipImport.h"

#include <archive.h>
#include <archive_entry.h>
#include <ctype.h>
#include <errno.h>
#include <fcntl.h>
#include <iconv.h>
#include <limits.h>
#include <locale.h>
#ifdef __APPLE__
#include <xlocale.h>
#endif
#include <stdio.h>
#include <stdlib.h>
#include <string.h>
#include <sys/stat.h>
#include <sys/statvfs.h>
#include <unistd.h>

static int normalize_safe_path(const char *path, char *out, size_t cap)
{
    if (!path || !path[0] || !out || cap == 0) return 0;
    size_t len = 0;
    for (const char *p = path; *p; ++p) {
        if (len + 1 >= cap) return 0;
        out[len++] = (*p == '\\') ? '/' : *p;
    }
    out[len] = '\0';
    if (out[0] == '/' || (len >= 2 && out[1] == ':')) return 0;
    const char *cursor = out;
    while (*cursor) {
        size_t length = strcspn(cursor, "/");
        if (length == 2 && cursor[0] == '.' && cursor[1] == '.') return 0;
        cursor += length;
        if (*cursor == '/') cursor++;
    }
    return 1;
}

static int contains_ci(const char *haystack, const char *needle)
{
    if (!haystack || !needle || !*needle) return 0;
    size_t nlen = strlen(needle);
    for (const char *p = haystack; *p; ++p) {
        size_t i = 0;
        while (i < nlen && p[i] && tolower((unsigned char)p[i]) == tolower((unsigned char)needle[i])) {
            ++i;
        }
        if (i == nlen) return 1;
    }
    return 0;
}

static int is_passphrase_error(const char *msg)
{
    return contains_ci(msg, "passphrase") || contains_ci(msg, "password") || contains_ci(msg, "encrypted");
}

typedef struct {
    locale_t utf8;
    locale_t previous;
} Utf8LocaleGuard;

static Utf8LocaleGuard enter_utf8_ctype_locale(void)
{
    static const char *const candidates[] = { "UTF-8", "C.UTF-8", "en_US.UTF-8" };
    Utf8LocaleGuard guard = { (locale_t)0, (locale_t)0 };
    for (size_t i = 0; i < sizeof(candidates) / sizeof(candidates[0]); ++i) {
        locale_t loc = newlocale(LC_CTYPE_MASK, candidates[i], (locale_t)0);
        if (loc != (locale_t)0) {
            locale_t previous = uselocale(loc);
            if (previous != (locale_t)0) {
                guard.utf8 = loc;
                guard.previous = previous;
                break;
            }
            freelocale(loc);
        }
    }
    return guard;
}

static void leave_utf8_ctype_locale(Utf8LocaleGuard *guard)
{
    if (!guard || guard->utf8 == (locale_t)0) return;
    if (guard->previous != (locale_t)0) {
        uselocale(guard->previous);
    }
    freelocale(guard->utf8);
    guard->utf8 = (locale_t)0;
    guard->previous = (locale_t)0;
}

static int is_valid_utf8(const char *s)
{
    if (!s) return 0;
    const unsigned char *p = (const unsigned char *)s;
    while (*p) {
        if (*p < 0x80) {
            p++;
        } else if ((*p & 0xE0) == 0xC0) {
            if ((p[1] & 0xC0) != 0x80) return 0;
            unsigned cp = ((unsigned)(p[0] & 0x1F) << 6) | (unsigned)(p[1] & 0x3F);
            if (cp < 0x80) return 0;
            p += 2;
        } else if ((*p & 0xF0) == 0xE0) {
            if ((p[1] & 0xC0) != 0x80 || (p[2] & 0xC0) != 0x80) return 0;
            unsigned cp = ((unsigned)(p[0] & 0x0F) << 12) | ((unsigned)(p[1] & 0x3F) << 6) | (unsigned)(p[2] & 0x3F);
            if (cp < 0x800 || (cp >= 0xD800 && cp <= 0xDFFF)) return 0;
            p += 3;
        } else if ((*p & 0xF8) == 0xF0) {
            if ((p[1] & 0xC0) != 0x80 || (p[2] & 0xC0) != 0x80 || (p[3] & 0xC0) != 0x80) return 0;
            unsigned cp = ((unsigned)(p[0] & 0x07) << 18) | ((unsigned)(p[1] & 0x3F) << 12) |
                          ((unsigned)(p[2] & 0x3F) << 6) | (unsigned)(p[3] & 0x3F);
            if (cp < 0x10000 || cp > 0x10FFFF) return 0;
            p += 4;
        } else {
            return 0;
        }
    }
    return 1;
}

static int try_iconv_strict(const char *from_enc, const char *src, char *out, size_t cap)
{
    if (!from_enc || !src || !out || cap < 2) return 0;
    iconv_t cd = iconv_open("UTF-8", from_enc);
    if (cd == (iconv_t)-1) return 0;
    char *inptr = (char *)src;
    size_t inleft = strlen(src);
    char *outptr = out;
    size_t outleft = cap - 1;
    size_t rc = iconv(cd, &inptr, &inleft, &outptr, &outleft);
    iconv_close(cd);
    if (rc == (size_t)-1 || inleft != 0) return 0;
    *outptr = '\0';
    return is_valid_utf8(out);
}

static int utf8_has_kana(const char *s)
{
    const unsigned char *p = (const unsigned char *)s;
    while (*p) {
        if (p[0] == 0xE3 && (p[1] == 0x81 || p[1] == 0x82 || p[1] == 0x83)) return 1;
        p++;
    }
    return 0;
}

static const char *decode_entry_pathname(struct archive_entry *entry, char *decoded, size_t cap)
{
    const char *utf8 = archive_entry_pathname_utf8(entry);
    if (utf8 && utf8[0] && is_valid_utf8(utf8)) {
        return utf8;
    }
    const char *raw = archive_entry_pathname(entry);
    if (!raw || !raw[0]) {
        return NULL;
    }
    if (is_valid_utf8(raw)) {
        return raw;
    }
    char cp932[PATH_MAX];
    char gb[PATH_MAX];
    int ok_sjis = try_iconv_strict("CP932", raw, cp932, sizeof(cp932)) ||
                  try_iconv_strict("SHIFT_JIS", raw, cp932, sizeof(cp932));
    int ok_gb = try_iconv_strict("GB18030", raw, gb, sizeof(gb)) ||
                try_iconv_strict("GBK", raw, gb, sizeof(gb));
    const char *chosen = NULL;
    if (ok_sjis && ok_gb) {
        chosen = utf8_has_kana(cp932) ? cp932 : gb;
    } else if (ok_sjis) {
        chosen = cp932;
    } else if (ok_gb) {
        chosen = gb;
    }
    if (!chosen) return NULL;
    size_t clen = strlen(chosen);
    if (clen >= cap) return NULL;
    memcpy(decoded, chosen, clen + 1);
    return decoded;
}

static int extract(const char *source, const char *destination, const char *password,
                   int zip_only, uint64_t max_bytes, EushullyExtractCancelled cancelled,
                   char *error, int error_capacity)
{
    char resolved[PATH_MAX];
    if (!realpath(destination, resolved)) {
        if (error_capacity > 0)
            snprintf(error, (size_t)error_capacity, "Could not resolve the extraction directory");
        return -1;
    }
    struct statvfs volume;
    if (statvfs(resolved, &volume) != 0) {
        if (error_capacity > 0)
            snprintf(error, (size_t)error_capacity, "Could not check available storage");
        return -1;
    }
    const uint64_t reserve = 64 * 1024 * 1024;
    uint64_t blocks = volume.f_bavail;
    uint64_t block_size = volume.f_frsize ? volume.f_frsize : volume.f_bsize;
    uint64_t available = block_size && blocks > UINT64_MAX / block_size ? UINT64_MAX : blocks * block_size;
    available = available > reserve ? available - reserve : 0;
    if (max_bytes > available) max_bytes = available;

    Utf8LocaleGuard locale_guard = enter_utf8_ctype_locale();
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
    const int base_extract_flags = ARCHIVE_EXTRACT_SECURE_SYMLINKS | ARCHIVE_EXTRACT_SECURE_NODOTDOT;
    archive_write_disk_set_options(writer, base_extract_flags | ARCHIVE_EXTRACT_NO_OVERWRITE);
    if (archive_read_open_filename(reader, source, 64 * 1024) != ARCHIVE_OK) {
        message = archive_error_string(reader);
        if (is_passphrase_error(message)) {
            result = -2;
        }
        goto done;
    }

    unsigned entries = 0;
    for (;;) {
        if (cancelled && cancelled()) goto cancelled;
        struct archive_entry *entry;
        int status = archive_read_next_header(reader, &entry);
        if (status == ARCHIVE_EOF) break;
        if (status < ARCHIVE_WARN) {
            message = archive_error_string(reader);
            if ((archive_format(reader) != 0 && archive_read_has_encrypted_entries(reader) > 0) ||
                    is_passphrase_error(message)) {
                result = -2;
            }
            goto done;
        }
        if (++entries > 1000000) {
            message = "Archive contains too many entries";
            goto done;
        }
        char decoded_name[PATH_MAX];
        const char *name = decode_entry_pathname(entry, decoded_name, sizeof(decoded_name));
        int type = archive_entry_filetype(entry);
        char normalized[PATH_MAX];
        if (!normalize_safe_path(name, normalized, sizeof(normalized)) || (type != AE_IFREG && type != AE_IFDIR) ||
                archive_entry_symlink(entry) || archive_entry_hardlink(entry)) {
            message = "Archive contains an unsafe path or unsupported entry";
            goto done;
        }
        char path[PATH_MAX];
        int length = snprintf(path, sizeof(path), "%s/%s", resolved, normalized);
        if (length < 0 || length >= (int)sizeof(path)) {
            message = "Archive entry path is too long";
            goto done;
        }
        archive_entry_set_pathname(entry, path);
        archive_entry_set_perm(entry, type == AE_IFDIR ? 0700 : 0600);
        la_int64_t declared_size = archive_entry_size(entry);
        uint64_t extent = 0;
        if (type == AE_IFREG && declared_size > 0) {
            extent = (uint64_t)declared_size;
            if (extent > max_bytes) goto storage_limit;
        }
        archive_write_disk_set_options(writer, type == AE_IFDIR ? base_extract_flags : (base_extract_flags | ARCHIVE_EXTRACT_NO_OVERWRITE));
        if (archive_write_header(writer, entry) != ARCHIVE_OK) {
            if (archive_errno(writer) == ENOSPC) goto storage_limit;
            message = archive_error_string(writer);
            goto done;
        }
        if (type == AE_IFREG) {
            const void *buffer;
            size_t size;
            la_int64_t offset;
            for (;;) {
                if (cancelled && cancelled()) goto cancelled;
                status = archive_read_data_block(reader, &buffer, &size, &offset);
                if (status != ARCHIVE_OK) break;
                if (offset < 0 || (uint64_t)offset > max_bytes || size > max_bytes - (uint64_t)offset)
                    goto storage_limit;
                uint64_t end = (uint64_t)offset + size;
                if (end > extent) extent = end;
                if (archive_write_data_block(writer, buffer, size, offset) != ARCHIVE_OK) {
                    if (archive_errno(writer) == ENOSPC) goto storage_limit;
                    message = archive_error_string(writer);
                    goto done;
                }
            }
            if (status != ARCHIVE_EOF) {
                message = archive_error_string(reader);
                if (archive_entry_is_encrypted(entry) ||
                        (archive_format(reader) != 0 && archive_read_has_encrypted_entries(reader) > 0) ||
                        is_passphrase_error(message)) {
                    result = -2;
                }
                goto done;
            }
        }
        if (archive_write_finish_entry(writer) != ARCHIVE_OK) {
            if (archive_errno(writer) == ENOSPC) goto storage_limit;
            message = archive_error_string(writer);
            goto done;
        }
        max_bytes -= extent;
    }
    result = 0;
    goto done;
storage_limit:
    message = "Not enough free storage space.";
    result = -3;
    goto done;
cancelled:
    message = "Archive extraction cancelled";
    result = -4;
done:
    if (result != 0 && error_capacity > 0)
        snprintf(error, (size_t)error_capacity, "%s", message ? message : "Could not extract archive");
    if (writer) archive_write_free(writer);
    if (reader) archive_read_free(reader);
    leave_utf8_ctype_locale(&locale_guard);
    return result;
}

int eushully_extract_zip(const char *source, const char *destination, char *error, int error_capacity)
{
    return eushully_extract_zip_bounded(source, destination, UINT64_MAX, NULL, error, error_capacity);
}

int eushully_extract_zip_bounded(const char *source, const char *destination, uint64_t max_bytes,
                                EushullyExtractCancelled cancelled, char *error, int error_capacity)
{
    return extract(source, destination, NULL, 1, max_bytes, cancelled, error, error_capacity);
}

int eushully_extract_archive(const char *source, const char *destination, const char *password,
                            char *error, int error_capacity)
{
    return extract(source, destination, password, 0, UINT64_MAX, NULL, error, error_capacity);
}

void *eushully_zip_open(const char *destination)
{
    Utf8LocaleGuard locale_guard = enter_utf8_ctype_locale();
    struct archive *writer = archive_write_new();
    if (!writer) {
        leave_utf8_ctype_locale(&locale_guard);
        return NULL;
    }
    if (archive_write_set_format_zip(writer) == ARCHIVE_OK &&
        archive_write_open_filename(writer, destination) == ARCHIVE_OK) {
        leave_utf8_ctype_locale(&locale_guard);
        return writer;
    }
    archive_write_free(writer);
    leave_utf8_ctype_locale(&locale_guard);
    return NULL;
}

int eushully_zip_add(void *zip, const char *source, const char *name)
{
    char normalized[PATH_MAX];
    if (!normalize_safe_path(name, normalized, sizeof(normalized))) return -1;
    int fd = open(source, O_RDONLY | O_NOFOLLOW | O_NONBLOCK);
    if (fd < 0) return -1;
    Utf8LocaleGuard locale_guard = enter_utf8_ctype_locale();
    int result = -1;
    struct archive_entry *entry = NULL;
    struct stat info;
    if (fstat(fd, &info) != 0 || !S_ISREG(info.st_mode)) goto done;
    entry = archive_entry_new();
    if (!entry) goto done;
    archive_entry_set_pathname(entry, normalized);
    archive_entry_set_filetype(entry, AE_IFREG);
    archive_entry_set_perm(entry, 0600);
    archive_entry_set_size(entry, info.st_size);
    if (archive_write_header(zip, entry) != ARCHIVE_OK) goto done;
    char buffer[65536];
    off_t remaining = info.st_size;
    while (remaining > 0) {
        size_t count = remaining > (off_t)sizeof(buffer) ? sizeof(buffer) : (size_t)remaining;
        ssize_t size = read(fd, buffer, count);
        if (size <= 0 || archive_write_data(zip, buffer, (size_t)size) != size) goto done;
        remaining -= size;
    }
    result = archive_write_finish_entry(zip) == ARCHIVE_OK ? 0 : -1;
done:
    if (entry) archive_entry_free(entry);
    leave_utf8_ctype_locale(&locale_guard);
    close(fd);
    return result;
}

int eushully_zip_close(void *zip)
{
    Utf8LocaleGuard locale_guard = enter_utf8_ctype_locale();
    int status = archive_write_close(zip);
    int freed = archive_write_free(zip);
    leave_utf8_ctype_locale(&locale_guard);
    return status == ARCHIVE_OK && freed == ARCHIVE_OK ? 0 : -1;
}
