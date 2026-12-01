#ifndef EUSHULLY_SWITCH_PREFERENCES_H
#define EUSHULLY_SWITCH_PREFERENCES_H

int switch_get_encoding(const char *root, const char *game);
int switch_set_encoding(const char *root, const char *game, int codepage);
int switch_pref_read(const char *root, const char *game, const char *key, int *value);
int switch_pref_write(const char *root, const char *game, const char *key, int value);

#endif
