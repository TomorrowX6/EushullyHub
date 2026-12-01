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
    int32_t result = __real_SystemNative_Rename(source, destination);
    if (result == 0 || errno != EEXIST)
        return result;

    // libnx refuses to rename over an existing file. Keep the old data until
    // the replacement succeeds; both moves stay on the same SD filesystem.
    struct stat source_info, destination_info;
    if (lstat(source, &source_info) != 0 || lstat(destination, &destination_info) != 0 ||
        !S_ISREG(source_info.st_mode) || !S_ISREG(destination_info.st_mode)) {
        errno = EEXIST;
        return -1;
    }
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
