#if !defined(_POSIX_C_SOURCE) && !defined(_GNU_SOURCE) && !defined(_DEFAULT_SOURCE) && !defined(__NEWLIB__)
#define _POSIX_C_SOURCE 200809L
#endif

#include <errno.h>
#include <limits.h>
#include <stdatomic.h>
#include <stdint.h>
#include <stdio.h>
#include <string.h>
#include <sys/stat.h>
#include <unistd.h>

int32_t __real_SystemNative_Rename(const char *source, const char *destination);
static atomic_uint backup_id;

int32_t __wrap_SystemNative_Rename(const char *source, const char *destination)
{
    // libnx refuses to rename over an existing file. Keep the old data until
    // the replacement succeeds; both moves stay on the same SD filesystem.
    struct stat source_info, destination_info;
    if (lstat(source, &source_info) != 0 || lstat(destination, &destination_info) != 0 ||
        !S_ISREG(source_info.st_mode) || !S_ISREG(destination_info.st_mode))
        return __real_SystemNative_Rename(source, destination);
    if (strcmp(source, destination) == 0)
        return 0;

    const char *separator = strrchr(destination, '/');
    if (!separator)
        separator = strchr(destination, ':');
    int parent_length = separator ? separator - destination + 1 : 0;
    char backup_dir[PATH_MAX], backup[PATH_MAX];
    int dir_length;
    do {
        unsigned id = atomic_fetch_add_explicit(&backup_id, 1, memory_order_relaxed);
        dir_length = snprintf(backup_dir, sizeof(backup_dir), "%.*s.eushully-rename.%08x",
                              parent_length, destination, id);
        if (dir_length < 0 || dir_length + sizeof("/old") > sizeof(backup_dir)) {
            errno = ENAMETOOLONG;
            return -1;
        }
        if (mkdir(backup_dir, 0700) == 0)
            break;
        if (errno != EEXIST)
            return -1;
    } while (1);
    snprintf(backup, sizeof(backup), "%.*s/old", dir_length, backup_dir);

    int error = 0;
    if (__real_SystemNative_Rename(destination, backup) != 0) {
        error = errno;
    } else if (__real_SystemNative_Rename(source, destination) != 0) {
        error = errno;
        // Leave the backup in place if the SD card cannot accept the rollback.
        __real_SystemNative_Rename(backup, destination);
    } else {
        unlink(backup);
    }
    rmdir(backup_dir);
    if (error) {
        errno = error;
        return -1;
    }
    return 0;
}

int32_t __wrap_SystemNative_CopyFile(intptr_t sourceFd, intptr_t destinationFd, int64_t sourceLength)
{
    // libnx fsdev_fchmod returns ENOSYS, which makes dotnet_runtime's PAL
    // SystemNative_CopyFile fail File.Copy on Switch SD storage. Copy raw
    // bytes with read/write only; never call fchmod, futimens, or futimes.
    int in_fd = (int)sourceFd;
    int out_fd = (int)destinationFd;
    (void)sourceLength;

    uint8_t buf[16384];
    for (;;) {
        ssize_t n;
        do {
            n = read(in_fd, buf, sizeof(buf));
        } while (n < 0 && errno == EINTR);
        if (n == 0)
            return 0;
        if (n < 0)
            return -1;

        const uint8_t *p = buf;
        size_t rem = (size_t)n;
        while (rem > 0) {
            ssize_t w;
            do {
                w = write(out_fd, p, rem);
            } while (w < 0 && errno == EINTR);
            if (w <= 0) {
                if (w == 0)
                    errno = EIO;
                return -1;
            }
            p += (size_t)w;
            rem -= (size_t)w;
        }
    }
}
