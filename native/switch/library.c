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
        int system = !strcasecmp(entry->d_name, "SYS5INI.BIN") ? 5 :
                     !strcasecmp(entry->d_name, "SYS4INI.BIN") ? 4 :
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
    int title = strcasecmp(left->display_title ? left->display_title : left->name,
                           right->display_title ? right->display_title : right->name);
    return title ? title : strcmp(left->name, right->name);
}

static int find_path(const char *root, const char *name, char path[PATH_MAX], struct stat *info)
{
    DIR *dir = opendir(root);
    if (!dir)
        return 0;
    struct dirent *entry;
    int found = 0;
    while ((entry = readdir(dir))) {
        if (strcasecmp(entry->d_name, name))
            continue;
        int length = snprintf(path, PATH_MAX, "%s/%s", root, entry->d_name);
        found = length > 0 && length < PATH_MAX && stat(path, info) == 0;
        break;
    }
    closedir(dir);
    return found;
}

int switch_has_translation(const char *game_root, int codepage)
{
    char mai[PATH_MAX], path[PATH_MAX];
    struct stat info;
    if (codepage == 936)
        return 1;
    if (find_path(game_root, "mai", mai, &info) && S_ISDIR(info.st_mode) &&
        ((find_path(mai, "sc", path, &info) && S_ISDIR(info.st_mode)) ||
         (find_path(mai, "word.mai", path, &info) && S_ISREG(info.st_mode) && info.st_size >= 65536)))
        return 1;
    return (codepage == 0 || codepage == 65001) && find_path(game_root, "cn_patch.marker", path, &info) && S_ISREG(info.st_mode);
}

void switch_mark_duplicate_titles(SwitchGame *games, size_t count)
{
    for (size_t i = 0; i < count; ++i)
        games[i].duplicate_title = 0;
    for (size_t i = 0; i < count; ++i)
        for (size_t j = i + 1; j < count; ++j) {
            const char *left = games[i].display_title ? games[i].display_title : games[i].name;
            const char *right = games[j].display_title ? games[j].display_title : games[j].name;
            if (!strcasecmp(left, right))
                games[i].duplicate_title = games[j].duplicate_title = 1;
        }
}

static int compare_catalog(const void *a, const void *b)
{
    const SwitchGame *left = a, *right = b;
    if (left->catalog_order && !right->catalog_order)
        return -1;
    if (!left->catalog_order && right->catalog_order)
        return 1;
    if (left->translated != right->translated)
        return right->translated - left->translated;
    return left->catalog_order != right->catalog_order ? left->catalog_order - right->catalog_order : compare_games(a, b);
}

static int compare_release(const void *a, const void *b)
{
    const SwitchGame *left = a, *right = b;
    if (left->release_year != right->release_year)
        return right->release_year - left->release_year;
    if (left->catalog_order != right->catalog_order)
        return (right->catalog_order == 0) ? -1 : (left->catalog_order == 0) ? 1 :
            left->catalog_order - right->catalog_order;
    return compare_games(a, b);
}

void switch_sort_library(SwitchGame *games, size_t count, SwitchSort sort)
{
    if (count > 1)
        qsort(games, count, sizeof(*games), sort == SWITCH_SORT_RELEASE ? compare_release :
              sort == SWITCH_SORT_CATALOG ? compare_catalog : compare_games);
}

static int contains(const char *value, const char *query, size_t length)
{
    if (value)
        for (const char *p = value; *p; ++p)
            if (!strncasecmp(p, query, length))
                return 1;
    return 0;
}

static size_t whitespace_length(const char *text)
{
    static const char *const spaces[] = {
        "\xc2\x85", "\xc2\xa0", "\xe1\x9a\x80", "\xe2\x80\x80", "\xe2\x80\x81",
        "\xe2\x80\x82", "\xe2\x80\x83", "\xe2\x80\x84", "\xe2\x80\x85", "\xe2\x80\x86",
        "\xe2\x80\x87", "\xe2\x80\x88", "\xe2\x80\x89", "\xe2\x80\x8a", "\xe2\x80\xa8",
        "\xe2\x80\xa9", "\xe2\x80\xaf", "\xe2\x81\x9f", "\xe3\x80\x80",
    };
    if (*text && strchr(" \t\r\n\v\f\x1c\x1d\x1e\x1f", *text))
        return 1;
    for (size_t i = 0; i < sizeof(spaces) / sizeof(*spaces); ++i) {
        size_t length = strlen(spaces[i]);
        if (!strncmp(text, spaces[i], length))
            return length;
    }
    return 0;
}

size_t switch_filter_library(SwitchGame *games, size_t count, const char *query)
{
    size_t space;
    while ((space = whitespace_length(query)))
        query += space;
    size_t length = 0;
    for (const char *p = query; *p;) {
        space = whitespace_length(p);
        if (space)
            p += space;
        else
            length = ++p - query;
    }
    if (!length)
        return count;
    size_t matches = 0;
    for (size_t i = 0; i < count; ++i) {
        const SwitchGame *game = &games[i];
        if (contains(game->name, query, length) || contains(game->catalog_id, query, length) ||
            contains(game->titles[0], query, length) || contains(game->titles[1], query, length) ||
            contains(game->titles[2], query, length)) {
            if (matches != i)
                games[matches] = games[i];
            ++matches;
        }
    }
    return matches;
}

size_t switch_filter_tab_library(SwitchGame *games, size_t count, SwitchFilterTab tab)
{
    if (tab == SWITCH_FILTER_ALL)
        return count;
    size_t matches = 0;
    for (size_t i = 0; i < count; ++i) {
        int keep = 0;
        if (tab == SWITCH_FILTER_FAVORITES)
            keep = games[i].favorite != 0;
        else if (tab == SWITCH_FILTER_INSTALLED)
            keep = games[i].system > 0;
        if (keep) {
            if (matches != i)
                games[matches] = games[i];
            ++matches;
        }
    }
    return matches;
}

size_t switch_search_library(SwitchGame *results, SwitchGame *library, size_t count, const char *query,
                             SwitchSort sort, int (*detect_translation)(const char *))
{
    for (size_t i = 0; i < count; ++i) {
        results[i] = library[i];
        results[i].source_index = i;
    }
    size_t matches = switch_filter_library(results, count, query);
    if (sort == SWITCH_SORT_CATALOG)
        for (size_t i = 0; i < matches; ++i) {
            SwitchGame *game = &library[results[i].source_index];
            if (!game->translation_cached) {
                game->translated = detect_translation(game->name);
                game->translation_cached = 1;
            }
            results[i].translated = game->translated;
        }
    switch_sort_library(results, matches, sort);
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
        *game = (SwitchGame){.system = system};
        memcpy(game->name, entry->d_name, name_length + 1);
    }
    closedir(dir);
    switch_sort_library(*games, *count, SWITCH_SORT_NAME);
    return 0;

failure:
    closedir(dir);
    free(*games);
    *games = NULL;
    *count = 0;
    return -1;
}
