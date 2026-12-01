#define _POSIX_C_SOURCE 200809L
#include "library.h"

#include <dirent.h>
#include <errno.h>
#include <stdio.h>
#include <stdlib.h>
#include <string.h>
#include <strings.h>
#include <sys/stat.h>

static int game_system(const char *path)
{
    DIR *dir = opendir(path);
    if (!dir)
        return 0;
    int found = 0;
    struct dirent *entry;
    while ((entry = readdir(dir))) {
        if (!strcasecmp(entry->d_name, ".eushully-installing")) {
            found = 0;
            break;
        }
        int system = !strcasecmp(entry->d_name, "SYS4INI.BIN") ? 4 :
                     !strcasecmp(entry->d_name, "SYS3INI.BIN") ? 3 : 0;
        if (system <= found)
            continue;
        char file[PATH_MAX];
        struct stat info;
        int length = snprintf(file, sizeof(file), "%s/%s", path, entry->d_name);
        if (length > 0 && (size_t)length < sizeof(file) &&
            stat(file, &info) == 0 && S_ISREG(info.st_mode))
            found = system;
    }
    closedir(dir);
    return found;
}

static int compare_games(const void *a, const void *b)
{
    const SwitchGame *left = a, *right = b;
    return strcmp(left->name, right->name);
}

size_t switch_filter_library(SwitchGame *games, size_t count, const char *query)
{
    const size_t length = strlen(query);
    if (!length)
        return count;
    size_t matches = 0;
    for (size_t i = 0; i < count; ++i) {
        for (const char *p = games[i].name; *p; ++p) {
            if (!strncasecmp(p, query, length)) {
                if (matches != i)
                    games[matches] = games[i];
                ++matches;
                break;
            }
        }
    }
    return matches;
}

int switch_read_library(const char *root, SwitchGame **games, size_t *count)
{
    *games = NULL;
    *count = 0;
    DIR *dir = opendir(root);
    if (!dir)
        return -1;
    size_t capacity = 0;
    for (;;) {
        errno = 0;
        struct dirent *entry = readdir(dir);
        if (!entry) {
            if (errno)
                goto failure;
            break;
        }
        if (!strcmp(entry->d_name, ".") || !strcmp(entry->d_name, ".."))
            continue;
        char path[PATH_MAX];
        int length = snprintf(path, sizeof(path), "%s/%s", root, entry->d_name);
        size_t name_length = strlen(entry->d_name);
        if (length <= 0 || (size_t)length >= sizeof(path) || name_length > NAME_MAX)
            continue;
        int system = game_system(path);
        if (!system)
            continue;
        if (*count == capacity) {
            capacity = capacity ? capacity * 2 : 16;
            SwitchGame *expanded = realloc(*games, capacity * sizeof(**games));
            if (!expanded)
                goto failure;
            *games = expanded;
        }
        SwitchGame *game = &(*games)[(*count)++];
        memcpy(game->name, entry->d_name, name_length + 1);
        game->system = system;
    }
    closedir(dir);
    if (*count > 1)
        qsort(*games, *count, sizeof(**games), compare_games);
    return 0;

failure:
    closedir(dir);
    free(*games);
    *games = NULL;
    *count = 0;
    return -1;
}
