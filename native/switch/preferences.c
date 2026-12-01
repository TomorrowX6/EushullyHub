#define _POSIX_C_SOURCE 200809L
#include "preferences.h"

#include <errno.h>
#include <limits.h>
#include <stdio.h>
#include <stdlib.h>
#include <string.h>
#include <sys/stat.h>
#include <unistd.h>

static int valid_codepage(int codepage)
{
    return codepage == 0 || codepage == 932 || codepage == 936;
}

static int make_dir(const char *path)
{
    struct stat info;
    return mkdir(path, 0755) == 0 ||
        (errno == EEXIST && stat(path, &info) == 0 && S_ISDIR(info.st_mode));
}

static int preference_dir(char dir[PATH_MAX], const char *root, const char *game, int create)
{
    if (game && (!*game || !strcmp(game, ".") || !strcmp(game, "..") || strchr(game, '/')))
        return 0;
    int length = snprintf(dir, PATH_MAX, "%s/preferences", root);
    if (length < 0 || length >= PATH_MAX || (create && !make_dir(dir)))
        return 0;
    if (!game)
        return 1;
    int total = snprintf(dir + length, PATH_MAX - length, "/games");
    if (total < 0 || total >= PATH_MAX - length || (create && !make_dir(dir)))
        return 0;
    length += total;
    total = snprintf(dir + length, PATH_MAX - length, "/%s", game);
    return total >= 0 && total < PATH_MAX - length && (!create || make_dir(dir));
}

static int preference_path(char path[PATH_MAX], const char *dir, const char *name)
{
    int length = snprintf(path, PATH_MAX, "%s/%s", dir, name);
    return length >= 0 && length < PATH_MAX;
}

static int read_value(const char *path, int *value)
{
    FILE *file = fopen(path, "r");
    if (!file)
        return 0;
    char bytes[32], expected[32];
    size_t count = fread(bytes, 1, sizeof(bytes) - 1, file);
    bytes[count] = 0;
    char *end;
    errno = 0;
    long parsed = strtol(bytes, &end, 10);
    int ok = !ferror(file) && errno == 0 && parsed >= 0 && parsed <= INT_MAX &&
        end > bytes && *end == '\n' && end + 1 == bytes + count;
    fclose(file);
    if (ok) {
        snprintf(expected, sizeof(expected), "%d\n", (int)parsed);
        if (strcmp(bytes, expected) != 0)
            return 0;
        *value = (int)parsed;
    }
    return ok;
}

static int preference_files(const char *root, const char *game, const char *key, int create,
                            char path[PATH_MAX], char old[PATH_MAX], char *next)
{
    char dir[PATH_MAX], temp[64];
    size_t len = strlen(key);
    if (!len || len > sizeof(temp) - sizeof(".new") ||
        strspn(key, "abcdefghijklmnopqrstuvwxyz-") != len || !preference_dir(dir, root, game, create))
        return 0;
    if (next) {
        snprintf(temp, sizeof(temp), "%s.new", key);
        if (!preference_path(next, dir, temp))
            return 0;
    }
    snprintf(temp, sizeof(temp), "%s.old", key);
    return preference_path(old, dir, temp) && preference_path(path, dir, key);
}

int switch_pref_read(const char *root, const char *game, const char *key, int *value)
{
    char path[PATH_MAX], old[PATH_MAX];
    return preference_files(root, game, key, 0, path, old, NULL) &&
        (read_value(path, value) || read_value(old, value));
}

int switch_get_encoding(const char *root, const char *game)
{
    int codepage;
    if (switch_pref_read(root, game, "encoding", &codepage) && valid_codepage(codepage))
        return codepage;
    return game ? switch_get_encoding(root, NULL) : 0;
}

int switch_pref_write(const char *root, const char *game, const char *key, int value)
{
    char path[PATH_MAX], next[PATH_MAX], old[PATH_MAX];
    if (value < 0 || !preference_files(root, game, key, 1, path, old, next))
        return 0;
    FILE *file = fopen(next, "w");
    if (!file)
        return 0;
    int written = fprintf(file, "%d\n", value);
    int closed = fclose(file);
    int ok = written > 0 && closed == 0;
    struct stat info;
    if (ok) {
        if (stat(path, &info) == 0)
            ok = S_ISREG(info.st_mode) && (unlink(old) == 0 || errno == ENOENT) && rename(path, old) == 0;
        else
            ok = errno == ENOENT;
    }
    if (ok) {
        ok = rename(next, path) == 0;
        if (ok)
            unlink(old);
        else
            rename(old, path);
    }
    if (!ok)
        unlink(next);
    return ok;
}

int switch_set_encoding(const char *root, const char *game, int codepage)
{
    return valid_codepage(codepage) && switch_pref_write(root, game, "encoding", codepage);
}
