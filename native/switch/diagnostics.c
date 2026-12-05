#include "diagnostics.h"

#include <dirent.h>
#include <errno.h>
#include <limits.h>
#include <stdio.h>
#include <stdlib.h>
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
    char *child = malloc(PATH_MAX);
    if (!child) {
        closedir(dir);
        return 0;
    }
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
        int length = snprintf(child, PATH_MAX, "%s/%s", path, entry->d_name);
        if (length < 0 || (size_t)length >= PATH_MAX || !walk(child, size, remove, depth + 1))
            ok = 0;
    }
    free(child);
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

int switch_remove_game(const char *root, const char *game)
{
    if (!game || !*game || game[0] == '.' || strpbrk(game, "/\\:"))
        return 0;
    char path[PATH_MAX];
    int length = snprintf(path, sizeof(path), "%s/%s", root, game);
    struct stat info;
    uint64_t unused = 0;
    return length > 0 && (size_t)length < sizeof(path) &&
        !lstat(path, &info) && S_ISDIR(info.st_mode) && walk(path, &unused, 1, 0);
}

static int read_line(FILE *file, char (*line)[161])
{
    if (!fgets(*line, sizeof(*line), file))
        return 0;
    size_t length = strcspn(*line, "\r\n");
    if (length == sizeof(*line) - 1) {
        size_t lead = length - 1;
        while (lead && ((unsigned char)(*line)[lead] & 0xc0) == 0x80)
            --lead;
        unsigned char c = (*line)[lead];
        size_t width = c >= 0xf0 ? 4 : c >= 0xe0 ? 3 : c >= 0xc0 ? 2 : 1;
        if (lead + width > length) {
            if (fseek(file, (long)lead - (long)length, SEEK_CUR))
                return -1;
            length = lead;
        }
    }
    (*line)[length] = '\0';
    return 1;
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
    while (count < capacity && read_line(file, &lines[count]) > 0)
        ++count;
    fclose(file);
    return count;
}

int switch_read_license(const char *path, char (**lines)[161], size_t *count,
                        size_t (*fit)(const char *text, void *context), void *context)
{
    *lines = NULL;
    *count = 0;
    FILE *file = fopen(path, "r");
    if (!file)
        return 0;
    char (*rows)[161] = NULL;
    size_t capacity = 0, used = 0;
    char line[161];
    int result;
    while ((result = read_line(file, &line)) > 0) {
        const char *text = line;
        do {
            if (used == capacity) {
                size_t next = capacity ? capacity * 2 : 128;
                if (next < capacity || next > SIZE_MAX / sizeof(*rows))
                    goto failed;
                void *grown = realloc(rows, next * sizeof(*rows));
                if (!grown)
                    goto failed;
                rows = grown;
                capacity = next;
            }
            size_t length = fit && *text ? fit(text, context) : strlen(text);
            if (!length && *text)
                goto failed;
            memcpy(rows[used], text, length);
            rows[used++][length] = '\0';
            text += length;
        } while (*text);
    }
    if (result < 0 || ferror(file))
        goto failed;
    fclose(file);
    *lines = rows;
    *count = used;
    return 1;
failed:
    fclose(file);
    free(rows);
    return 0;
}
