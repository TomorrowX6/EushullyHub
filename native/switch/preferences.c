#define _POSIX_C_SOURCE 200809L
#include "preferences.h"

#include <errno.h>
#include <limits.h>
#include <stdio.h>
#include <stdlib.h>
#include <string.h>
#include <sys/stat.h>
#include <unistd.h>

#ifdef __SWITCH__
#include <switch.h>
#endif

const char *const switch_theme_names[SWITCH_THEMES] = {"System", "Light", "Dark"};
const char *const switch_palette_names[SWITCH_PALETTES] = {"Indigo", "Sakura", "Ocean", "Forest", "Amber", "Violet"};

int switch_pref_choice(const char *root, const char *key, int count)
{
    int value;
    return switch_pref_read(root, NULL, key, &value) && value >= 0 && value < count ? value : 0;
}

int switch_download_concurrency(const char *root)
{
    int value;
    if (!switch_pref_read(root, NULL, "download-concurrency", &value))
        return SWITCH_DOWNLOAD_DEFAULT;
    return value < SWITCH_DOWNLOAD_MIN ? SWITCH_DOWNLOAD_MIN :
        value > SWITCH_DOWNLOAD_MAX ? SWITCH_DOWNLOAD_MAX : value;
}

SwitchColors switch_colors(int theme, int palette)
{
    static const unsigned accents[][4] = {
        {0xacc4ff, 0x263558, 0x24448d, 0xe0e8ff},
        {0xffb5cb, 0x58263e, 0x8b2951, 0xffe1ea},
        {0x9be7ff, 0x1f4358, 0x14546f, 0xd9f5ff},
        {0xb4e9b4, 0x274b37, 0x255732, 0xd8f4dd},
        {0xffd591, 0x503b24, 0x744807, 0xffeacb},
        {0xd9baff, 0x42305c, 0x603a83, 0xeee0ff},
    };
    if ((unsigned)palette >= SWITCH_PALETTES)
        palette = 0;
#ifdef __SWITCH__
    if (theme == SWITCH_THEME_SYSTEM && R_SUCCEEDED(setsysInitialize())) {
        ColorSetId mode;
        if (R_SUCCEEDED(setsysGetColorSetId(&mode)) && mode == ColorSetId_Light)
            theme = SWITCH_THEME_LIGHT;
        setsysExit();
    }
#endif
    return theme == SWITCH_THEME_LIGHT
        ? (SwitchColors){0x202539, 0x44506a, accents[palette][2], 0xf5f7ff, 0xa1adc7, accents[palette][3], 0xe9edf8}
        : (SwitchColors){0xf0f1f8, 0xafb7cf, accents[palette][0], 0x181d2b, 0x373f55, accents[palette][1], 0x171c2e};
}

static int valid_codepage(int codepage)
{
    return codepage == 0 || codepage == 932 || codepage == 936 || codepage == 65001;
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
