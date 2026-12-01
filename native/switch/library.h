#ifndef EUSHULLY_SWITCH_LIBRARY_H
#define EUSHULLY_SWITCH_LIBRARY_H

#include <limits.h>
#include <stddef.h>

typedef struct {
    char name[NAME_MAX + 1];
    int system;
} SwitchGame;

// Caller owns the returned array. Returns -1 if directory enumeration fails.
int switch_read_library(const char *root, SwitchGame **games, size_t *count);
size_t switch_filter_library(SwitchGame *games, size_t count, const char *query);

#endif
