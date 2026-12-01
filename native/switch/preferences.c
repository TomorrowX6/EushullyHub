#define _POSIX_C_SOURCE 200809L
#include "preferences.h"

#include <errno.h>
#include <limits.h>
#include <stdio.h>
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

static int read_encoding(const char *path)
{
    FILE *file = fopen(path, "r");
    if (!file)
        return -1;
    char bytes[8];
    size_t count = fread(bytes, 1, sizeof(bytes), file);
    fclose(file);
    if (count == 2 && !memcmp(bytes, "0\n", 2))
        return 0;
    if (count == 4 && !memcmp(bytes, "932\n", 4))
        return 932;
    if (count == 4 && !memcmp(bytes, "936\n", 4))
        return 936;
    return -1;
}

int switch_get_encoding(const char *root, const char *game)
{
    char dir[PATH_MAX], path[PATH_MAX];
    if (preference_dir(dir, root, game, 0) && preference_path(path, dir, "encoding")) {
        int codepage = read_encoding(path);
        if (codepage < 0 && preference_path(path, dir, "encoding.old"))
            codepage = read_encoding(path);
        if (codepage >= 0)
            return codepage;
    }
    return game ? switch_get_encoding(root, NULL) : 0;
}

int switch_set_encoding(const char *root, const char *game, int codepage)
{
    char dir[PATH_MAX], path[PATH_MAX], next[PATH_MAX], old[PATH_MAX];
    if (!valid_codepage(codepage) || !preference_dir(dir, root, game, 1) ||
        !preference_path(path, dir, "encoding") || !preference_path(next, dir, "encoding.new") ||
        !preference_path(old, dir, "encoding.old"))
        return 0;
    FILE *file = fopen(next, "w");
    if (!file)
        return 0;
    int written = fprintf(file, "%d\n", codepage);
    int closed = fclose(file);
    int ok = written > 0 && closed == 0;
    struct stat info;
    if (ok && stat(path, &info) == 0) {
        ok = (unlink(old) == 0 || errno == ENOENT) && rename(path, old) == 0;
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
