#include "diagnostics.h"

#include <dirent.h>
#include <errno.h>
#include <limits.h>
#include <stdio.h>
#include <string.h>
#include <sys/stat.h>
#include <unistd.h>

static int walk(const char *path, uint64_t *size, int remove, unsigned depth)
{
    struct stat info;
    if (depth > 64)
        return 0;
    if (lstat(path, &info))
        return errno == ENOENT;
    if (!S_ISDIR(info.st_mode)) {
        if (S_ISREG(info.st_mode))
            *size += info.st_size;
        return !remove || unlink(path) == 0;
    }
    DIR *dir = opendir(path);
    if (!dir)
        return 0;
    int ok = 1;
    for (;;) {
        errno = 0;
        struct dirent *entry = readdir(dir);
        if (!entry) {
            ok &= errno == 0;
            break;
        }
        if (!strcmp(entry->d_name, ".") || !strcmp(entry->d_name, ".."))
            continue;
        char child[PATH_MAX];
        int length = snprintf(child, sizeof(child), "%s/%s", path, entry->d_name);
        if (length < 0 || (size_t)length >= sizeof(child) || !walk(child, size, remove, depth + 1))
            ok = 0;
    }
    closedir(dir);
    return ok && (!remove || rmdir(path) == 0);
}

int switch_folder_size(const char *path, uint64_t *size)
{
    *size = 0;
    return walk(path, size, 0, 0);
}

int switch_clear_downloads(const char *root)
{
    char path[PATH_MAX];
    int length = snprintf(path, sizeof(path), "%s/downloads", root);
    uint64_t unused = 0;
    return length > 0 && (size_t)length < sizeof(path) && walk(path, &unused, 1, 0);
}

size_t switch_read_document(const char *path, char (*lines)[161], size_t capacity, int tail)
{
    FILE *file = fopen(path, "r");
    if (!file || !capacity) {
        if (file)
            fclose(file);
        return 0;
    }
    if (tail && !fseek(file, 0, SEEK_END) && ftell(file) > 65536 && !fseek(file, -65536, SEEK_END)) {
        int c;
        while ((c = fgetc(file)) != EOF && c != '\n') {}
    } else {
        rewind(file);
    }
    size_t count = 0;
    while (count < capacity && fgets(lines[count], sizeof(*lines), file)) {
        size_t length = strcspn(lines[count], "\r\n");
        if (length == sizeof(*lines) - 1) {
            size_t lead = length - 1;
            while (lead && ((unsigned char)lines[count][lead] & 0xc0) == 0x80)
                --lead;
            unsigned char c = lines[count][lead];
            size_t width = c >= 0xf0 ? 4 : c >= 0xe0 ? 3 : c >= 0xc0 ? 2 : 1;
            if (lead + width > length) {
                fseek(file, (long)lead - (long)length, SEEK_CUR);
                length = lead;
            }
        }
        lines[count++][length] = '\0';
    }
    fclose(file);
    return count;
}
