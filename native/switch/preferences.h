#ifndef EUSHULLY_SWITCH_PREFERENCES_H
#define EUSHULLY_SWITCH_PREFERENCES_H

enum { SWITCH_THEME_SYSTEM, SWITCH_THEME_LIGHT, SWITCH_THEME_DARK, SWITCH_THEMES };
enum { SWITCH_PALETTES = 6 };
enum { SWITCH_DOWNLOAD_MIN = 1, SWITCH_DOWNLOAD_MAX = 16, SWITCH_DOWNLOAD_DEFAULT = 8 };
enum {
    SWITCH_AUDIO_BUS_MASTER = 0,
    SWITCH_AUDIO_BUS_BGM = 1,
    SWITCH_AUDIO_BUS_SE = 2,
    SWITCH_AUDIO_BUS_VOICE = 3,
    SWITCH_AUDIO_BUSES = 4
};
typedef struct {
    unsigned ink, muted, accent, surface, outline, selected, background;
} SwitchColors;

extern const char *const switch_theme_names[SWITCH_THEMES], *const switch_palette_names[SWITCH_PALETTES];
SwitchColors switch_colors(int theme, int palette);
int switch_pref_choice(const char *root, const char *key, int count);
int switch_download_concurrency(const char *root);

int switch_get_encoding(const char *root, const char *game);
int switch_set_encoding(const char *root, const char *game, int codepage);
int switch_is_favorite(const char *root, const char *game);
int switch_set_favorite(const char *root, const char *game, int favorite);
int switch_get_audio_volume(const char *root, int bus);
int switch_set_audio_volume(const char *root, int bus, int percent);
int switch_get_audio_muted(const char *root, int bus);
int switch_set_audio_muted(const char *root, int bus, int muted);
int switch_pref_read(const char *root, const char *game, const char *key, int *value);
int switch_pref_write(const char *root, const char *game, const char *key, int value);

#endif
