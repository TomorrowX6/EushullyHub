#ifndef EUSHULLY_SWITCH_LIBRARY_H
#define EUSHULLY_SWITCH_LIBRARY_H

#include <limits.h>
#include <stddef.h>

typedef struct {
    char name[NAME_MAX + 1];
    int system;
    int catalog_order, release_year, translated, duplicate_title, favorite;
    const char *catalog_id, *titles[3], *display_title;
    size_t source_index;
    int translation_cached;
} SwitchGame;

typedef enum { SWITCH_SORT_NAME, SWITCH_SORT_CATALOG, SWITCH_SORT_RELEASE, SWITCH_SORT_COUNT } SwitchSort;
typedef enum {
    SWITCH_FILTER_ALL = 0,
    SWITCH_FILTER_FAVORITES = 1,
    SWITCH_FILTER_INSTALLED = 2,
    SWITCH_FILTER_COUNT = 3
} SwitchFilterTab;

// Caller owns the returned array. Returns -1 if directory enumeration fails.
int switch_read_library(const char *root, SwitchGame **games, size_t *count);
size_t switch_filter_library(SwitchGame *games, size_t count, const char *query);
size_t switch_filter_tab_library(SwitchGame *games, size_t count, SwitchFilterTab tab);
size_t switch_search_library(SwitchGame *results, SwitchGame *library, size_t count, const char *query,
                             SwitchSort sort, int (*detect_translation)(const char *));
void switch_sort_library(SwitchGame *games, size_t count, SwitchSort sort);
void switch_mark_duplicate_titles(SwitchGame *games, size_t count);
int switch_has_translation(const char *game_root, int codepage);

#endif
