#ifndef EUSHULLY_SWITCH_DIAGNOSTICS_H
#define EUSHULLY_SWITCH_DIAGNOSTICS_H

#include <stddef.h>
#include <stdint.h>

int switch_folder_size(const char *path, uint64_t *size);
int switch_clear_downloads(const char *root);
int switch_remove_game(const char *root, const char *game);
size_t switch_read_document(const char *path, char (*lines)[161], size_t capacity, int tail);
int switch_read_license(const char *path, char (**lines)[161], size_t *count,
                        size_t (*fit)(const char *text, void *context), void *context);

#endif
