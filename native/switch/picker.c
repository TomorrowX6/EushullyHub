#include "artwork.h"
#include "artwork_crop.h"
#include "controller_profile.h"
#include "diagnostics.h"
#include "library.h"
#include "locale.h"
#include "modifiers.h"
#include "online_catalog.h"
#include "preferences.h"
#include "switch_host.h"
#include "switch_raster.h"

#include <SDL.h>
#include <SDL_ttf.h>
#include <dirent.h>
#include <stdbool.h>
#include <stdio.h>
#include <stdlib.h>
#include <string.h>
#include <sys/stat.h>
#include <sys/statvfs.h>
#include <switch.h>

enum { COLUMNS = 4, ROWS = 5, ART_CACHE = 16, TEXT_CACHE = 64 };
typedef enum { LIBRARY, DETAILS, SETTINGS, CONTROLS, SAVES, IMPORTS, PATCHES, TERMS, CATALOG, ONLINE_GAME, MODIFIERS,
    PRESETS, USAGE, DIAGNOSTICS, LOGS, ABOUT_PAGE, LICENSES, DOCUMENT } Screen;
typedef enum { PLAY, ENCODING, GAME_FOLDER, GAME_SAVES, GAME_CONTROLS, GAME_PATCHES, GAME_MODIFIERS,
    GAME_UNINSTALL, GAME_ACTIONS } GameAction;
typedef enum { RESCAN, DEFAULT_ENCODING, STORAGE, DIAGNOSTIC_SETTINGS, ABOUT, GLOBAL_CONTROLS, ONLINE_ACCESS,
    LANGUAGE, LIBRARY_SORT, THEME, PALETTE, UPDATE_CHECK, DOWNLOAD_CONCURRENCY, SETTINGS_ACTIONS } SettingsAction;
enum { ONLINE_GAMES = sizeof(online_games) / sizeof(*online_games), TERMS_PAGE = 12, LOG_LINES = 1024,
    DOCUMENT_PAGE = 12, DOCUMENT_WIDTH = 1138, MAX_DOCUMENTS = 128, CONFIRM_CACHE = 100, CONFIRM_UNINSTALL, CONFIRM_UPDATE,
    CONFIRM_UNINSTALL_WITHOUT_LINK };
typedef struct {
    SDL_Texture *texture;
    TTF_Font *font;
    unsigned color;
    int w, h;
    uint64_t stamp;
    char text[192];
} TextCacheSlot;
typedef struct {
    SDL_Renderer *renderer;
    TTF_Font *large, *normal, *small;
    int language;
    SwitchColors colors;
    uint64_t art_clock;
    uint64_t text_clock;
    struct {
        SDL_Texture *texture;
        unsigned revision;
        bool loaded;
        uint64_t stamp;
        char name[NAME_MAX + 1];
    } art[ART_CACHE];
    TextCacheSlot text_cache[TEXT_CACHE];
} View;
typedef struct {
    char path[PATH_MAX];
    char label[NAME_MAX + 30];
    const char *subtitle;
} Document;
typedef struct {
    SwitchGame *games, *library;
    size_t count, library_count, selected, focus;
    Screen screen, controls_parent;
    SwitchProfile profile;
    int binding_delta;
    char *save_files;
    size_t save_count;
    char *import_files;
    size_t import_count;
    int pending_action, patch_status;
    int read_error, encoding, default_encoding;
    int online_consent, pending_online;
    bool online_focus;
    SwitchSort sort;
    int language;
    int theme, palette, download_concurrency;
    size_t catalog_selected;
    const SwitchPreset *presets;
    int preset_count, modifier_speed, live_enabled, skip_enabled;
    char usage[4][48];
    Document *documents;
    size_t document_count, document_selection, line_count;
    char (*lines)[161];
    Screen document_parent;
    unsigned revision;
} Hub;

static const char *const codepage_names[] = {"Auto", "Japanese / CP932", "Chinese / CP936", "UTF-8"};
static const char *const sort_names[] = {"Name", "Catalog order", "Release date"};
static Framebuffer framebuffer;
enum { SEARCH_CHARACTERS = 64 };
static char query[SEARCH_CHARACTERS * 4 + 1], returned_game[NAME_MAX + 1];

static const char *const *terms_lines(int language)
{
    return language == UI_JA ? online_terms_ja : language == UI_ZH ? online_terms_zh : online_terms_en;
}

static size_t terms_pages(int language)
{
    const char *const *lines = terms_lines(language);
    size_t count = 0;
    while (lines[count])
        ++count;
    return (count + TERMS_PAGE - 1) / TERMS_PAGE;
}

static void text_view(View *v, TTF_Font *font, const char *label,
                      int x, int y, int max_width, unsigned color)
{
    if (!v || !v->renderer || !font || !label || !*label)
        return;
    size_t len = strlen(label);
    if (len < sizeof(v->text_cache[0].text)) {
        int victim = 0;
        uint64_t oldest = UINT64_MAX;
        for (int i = 0; i < TEXT_CACHE; i++) {
            TextCacheSlot *s = &v->text_cache[i];
            if (s->texture && s->font == font && s->color == color && strcmp(s->text, label) == 0) {
                s->stamp = ++v->text_clock;
                int width = SDL_min(s->w, max_width);
                SDL_Rect src = {0, 0, width, s->h};
                SDL_Rect dst = {x, y, width, s->h};
                SDL_RenderCopy(v->renderer, s->texture, &src, &dst);
                return;
            }
            if (!s->texture) {
                victim = i;
                oldest = 0;
            } else if (s->stamp < oldest) {
                oldest = s->stamp;
                victim = i;
            }
        }
        SDL_Color rgba = {color >> 16, color >> 8, color, 255};
        SDL_Surface *surface = TTF_RenderUTF8_Blended(font, label, rgba);
        if (!surface)
            return;
        SDL_Texture *texture = SDL_CreateTextureFromSurface(v->renderer, surface);
        int sw = surface->w, sh = surface->h;
        SDL_FreeSurface(surface);
        if (!texture)
            return;
        TextCacheSlot *dst_slot = &v->text_cache[victim];
        if (dst_slot->texture)
            SDL_DestroyTexture(dst_slot->texture);
        dst_slot->texture = texture;
        dst_slot->font = font;
        dst_slot->color = color;
        dst_slot->w = sw;
        dst_slot->h = sh;
        dst_slot->stamp = ++v->text_clock;
        memcpy(dst_slot->text, label, len + 1);
        int width = SDL_min(sw, max_width);
        SDL_Rect src = {0, 0, width, sh};
        SDL_Rect dst = {x, y, width, sh};
        SDL_RenderCopy(v->renderer, texture, &src, &dst);
        return;
    }
    SDL_Color rgba = {color >> 16, color >> 8, color, 255};
    SDL_Surface *surface = TTF_RenderUTF8_Blended(font, label, rgba);
    if (!surface)
        return;
    SDL_Texture *texture = SDL_CreateTextureFromSurface(v->renderer, surface);
    if (texture) {
        int width = SDL_min(surface->w, max_width);
        SDL_Rect src = {0, 0, width, surface->h};
        SDL_Rect dst = {x, y, width, surface->h};
        SDL_RenderCopy(v->renderer, texture, &src, &dst);
        SDL_DestroyTexture(texture);
    }
    SDL_FreeSurface(surface);
}

static void panel(View *v, int x, int y, int w, int h, int radius, unsigned color)
{
    SDL_SetRenderDrawColor(v->renderer, color >> 16, color >> 8, color, 255);
    SDL_Rect body = {x, y + radius, w, h - 2 * radius};
    SDL_RenderFillRect(v->renderer, &body);
    for (int yy = 0; yy < radius; ++yy) {
        int dy = radius - yy - 1, dx = radius;
        while (dx * dx + dy * dy > radius * radius)
            --dx;
        int inset = radius - dx;
        SDL_RenderDrawLine(v->renderer, x + inset, y + yy, x + w - inset - 1, y + yy);
        SDL_RenderDrawLine(v->renderer, x + inset, y + h - yy - 1, x + w - inset - 1, y + h - yy - 1);
    }
}

static void label(View *v, TTF_Font *font, const char *value, int x, int y, int width, unsigned color)
{
    text_view(v, font, switch_tr(v->language, value), x, y, width, color);
}

static void dialog_label(View *v, TTF_Font *font, const char *value, SDL_Rect bounds, unsigned color)
{
    SDL_Color rgba = {color >> 16, color >> 8, color, 255};
    SDL_Surface *surface = TTF_RenderUTF8_Blended_Wrapped(font, switch_tr(v->language, value), rgba, bounds.w);
    if (!surface)
        return;
    SDL_Texture *texture = SDL_CreateTextureFromSurface(v->renderer, surface);
    if (texture) {
        float scale = SDL_min(1.0f, SDL_min((float)bounds.w / surface->w, (float)bounds.h / surface->h));
        SDL_Rect dst = {bounds.x, bounds.y, (int)(surface->w * scale), (int)(surface->h * scale)};
        SDL_RenderCopy(v->renderer, texture, NULL, &dst);
        SDL_DestroyTexture(texture);
    }
    SDL_FreeSurface(surface);
}

static size_t fit_document_text(const char *text, void *font)
{
    int width, chars;
    if (TTF_MeasureUTF8(font, text, DOCUMENT_WIDTH, &width, &chars) < 0)
        return 0;
    const char *end = text;
    while (*end && chars-- > 0) {
        do {
            ++end;
        } while (((unsigned char)*end & 0xc0) == 0x80);
    }
    return end - text;
}

static void hint(View *v, const char *button, const char *action, int x, int width)
{
    panel(v, x, 651, 38, 38, 19, v->colors.selected);
    label(v, v->small, button, x + 12, 655, 27, v->colors.accent);
    label(v, v->small, action, x + 49, 655, width, v->colors.ink);
}

static void heading(View *v, const char *title, const char *subtitle)
{
    label(v, v->small, subtitle, 64, 125, 1152, v->colors.accent);
    label(v, v->large, title, 64, 153, 1152, v->colors.ink);
}

static const char *system_name(const SwitchGame *game)
{
    return game->system == 5 ? "AGE SYS5" : game->system == 4 ? "AGE SYS4" : "AGE SYS3";
}

static const char *encoding_name(int codepage)
{
    return codepage_names[codepage == 932 ? 1 : codepage == 936 ? 2 : codepage == 65001 ? 3 : 0];
}

static bool change_encoding(const char *game, int *current)
{
    int codepage = *current == 0 ? 932 : *current == 932 ? 936 : *current == 936 ? 65001 : 0;
    if (!switch_set_encoding(EUSHULLY_SD_ROOT, game, codepage))
        return false;
    *current = codepage;
    return true;
}

static bool draw_artwork(View *v, const SwitchGame *game, unsigned revision, int x, int y)
{
    enum { WIDTH = 252, HEIGHT = 216 };
    int slot = -1;
    int victim = 0;
    uint64_t oldest = UINT64_MAX;
    for (int i = 0; i < ART_CACHE; i++) {
        if (v->art[i].loaded && v->art[i].revision == revision && strcmp(v->art[i].name, game->name) == 0) {
            slot = i;
            break;
        }
        if (!v->art[i].loaded) {
            victim = i;
            oldest = 0;
        } else if (v->art[i].stamp < oldest) {
            oldest = v->art[i].stamp;
            victim = i;
        }
    }
    if (slot < 0) {
        slot = victim;
        if (v->art[slot].texture)
            SDL_DestroyTexture(v->art[slot].texture);
        v->art[slot].loaded = true;
        v->art[slot].revision = revision;
        strcpy(v->art[slot].name, game->name);
        char path[PATH_MAX];
        snprintf(path, sizeof(path), EUSHULLY_GAMES "/%s", game->name);
        SDL_Surface *art = switch_load_artwork(path, EUSHULLY_SD_ROOT "/artwork", game->catalog_id);
        v->art[slot].texture = NULL;
        if (art) {
            SwitchCrop crop = switch_artwork_crop(art->w, art->h, WIDTH, HEIGHT);
            SDL_Rect src = {crop.x, crop.y, crop.w, crop.h};
            SDL_Surface *scaled = SDL_CreateRGBSurfaceWithFormat(0, WIDTH, HEIGHT, 32, SDL_PIXELFORMAT_RGBA32);
            if (scaled) {
                SDL_FillRect(scaled, NULL, SDL_MapRGBA(scaled->format, v->colors.surface >> 16,
                    v->colors.surface >> 8, v->colors.surface, 255));
                SDL_Surface *source = art->format->palette ? SDL_ConvertSurfaceFormat(art, SDL_PIXELFORMAT_RGBA32, 0) : art;
                if (source && SDL_BlitScaled(source, &src, scaled, NULL) == 0)
                    v->art[slot].texture = SDL_CreateTextureFromSurface(v->renderer, scaled);
                if (source && source != art)
                    SDL_FreeSurface(source);
                SDL_FreeSurface(scaled);
            }
            SDL_FreeSurface(art);
        }
    }
    v->art[slot].stamp = ++v->art_clock;
    if (!v->art[slot].texture)
        return false;
    SDL_Rect dest = {x, y, WIDTH, HEIGHT};
    return SDL_RenderCopy(v->renderer, v->art[slot].texture, NULL, &dest) == 0;
}

static void draw_library(View *v, const Hub *hub)
{
    char subtitle[sizeof(query) + 96];
    const char *sort = switch_tr(v->language, sort_names[hub->sort]);
    if (*query)
        snprintf(subtitle, sizeof(subtitle), switch_tr(v->language, "SEARCH: %s  /  SORT: %s"), query, sort);
    else
        snprintf(subtitle, sizeof(subtitle), switch_tr(v->language, "AGE SYS3 & SYS4  /  SORT: %s"), sort);
    panel(v, 64, 122, 1152, 58, 14, hub->online_focus ? v->colors.accent : v->colors.outline);
    panel(v, 66, 124, 1148, 54, 12, hub->online_focus ? v->colors.selected : v->colors.surface);
    label(v, v->normal, "Online catalog", 88, 132, 760, v->colors.ink);
    label(v, v->small, "Browse the catalog  ›", 952, 137, 244, v->colors.accent);
    label(v, v->large, "Your games", 64, 188, 310, v->colors.ink);
    label(v, v->small, subtitle, 382, 199, 658, v->colors.accent);
    if (!hub->count) {
        panel(v, 64, 242, 1152, 334, 22, v->colors.surface);
        label(v, v->large, hub->read_error ? "Could not read the library." :
              *query ? "No matching games" : "No games to show", 322, 320, 830, v->colors.ink);
        char guidance[256];
        snprintf(guidance, sizeof(guidance), switch_tr(v->language, "Copy an extracted game folder to %s"), EUSHULLY_GAMES);
        label(v, v->normal, *query ? "Press X to edit your search or B to clear it." : guidance, 322, 397, 830, v->colors.muted);
        return;
    }
    char position[64];
    snprintf(position, sizeof(position), switch_tr(v->language, "%zu of %zu"), hub->selected + 1, hub->count);
    label(v, v->small, position, 1070, 196, 146, v->colors.muted);
    size_t first = hub->selected / COLUMNS * COLUMNS;
    for (size_t i = first; i < hub->count && i < first + COLUMNS; ++i) {
        const SwitchGame *game = &hub->games[i];
        int x = 64 + (int)(i - first) * 292;
        bool active = i == hub->selected && !hub->online_focus;
        panel(v, x, 242, 276, 334, 22, active ? v->colors.accent : v->colors.outline);
        panel(v, x + 3, 245, 270, 328, 19, active ? v->colors.selected : v->colors.surface);
        if (!draw_artwork(v, game, hub->revision, x + 12, 254)) {
            panel(v, x + 12, 254, 252, 216, 16, v->colors.selected);
            label(v, v->large, game->system == 5 ? "SYS5" : game->system == 4 ? "SYS4" : "SYS3", x + 76, 326, 170, v->colors.accent);
        }
        text_view(v, v->normal, game->display_title ? game->display_title : game->name,
                  x + 17, 484, 242, v->colors.ink);
        if (game->duplicate_title)
            text_view(v, v->small, game->name, x + 17, 511, 242, v->colors.muted);
        char status[80];
        snprintf(status, sizeof(status), "%s  /  %s", system_name(game), switch_tr(v->language, "Installed"));
        text_view(v, v->small, status, x + 17, 537, 242, v->colors.muted);
    }
}

static void row(View *v, size_t index, size_t focus, const char *title, const char *value)
{
    if (index / ROWS != focus / ROWS)
        return;
    int y = 239 + (int)(index % ROWS) * 70;
    panel(v, 64, y, 1152, 60, 14, index == focus ? v->colors.selected : v->colors.surface);
    label(v, v->normal, title, 88, y + 11, 760, v->colors.ink);
    if (value)
        label(v, v->small, value, 870, y + 15, 316, v->colors.muted);
}

static const char *list_entry(const char *name, size_t index)
{
    while (index--)
        name += strlen(name) + 1;
    return name;
}

static void draw_hub(View *v, const Hub *hub, SwitchPickerNotice notice)
{
    for (int y = 106; y < 628; ) {
        unsigned fade = (unsigned)y * 9 / SWITCH_VIDEO_HEIGHT;
        int next_y = (int)(((fade + 1) * SWITCH_VIDEO_HEIGHT + 8) / 9);
        if (next_y <= y) next_y = y + 1;
        if (next_y > 628) next_y = 628;
        panel(v, 0, y, SWITCH_VIDEO_WIDTH, next_y - y, 0, v->colors.background - fade * 0x010102);
        y = next_y;
    }
    panel(v, 0, 0, SWITCH_VIDEO_WIDTH, 106, 0, v->colors.surface);
    panel(v, 64, 24, 58, 58, 16, v->colors.selected);
    label(v, v->normal, "E", 82, 33, 40, v->colors.accent);
    label(v, v->large, "EushullyHub", 141, 20, 800, v->colors.ink);
    panel(v, 1028, 32, 188, 42, 21, v->colors.selected);
    label(v, v->small, "Nintendo Switch", 1048, 37, 150, v->colors.accent);
    panel(v, 0, 628, SWITCH_VIDEO_WIDTH, 1, 0, v->colors.outline);
    panel(v, 0, 629, SWITCH_VIDEO_WIDTH, 91, 0, v->colors.surface);
    switch (hub->screen) {
    case LIBRARY:
        draw_library(v, hub);
        hint(v, "+", "Online catalog", 64, 205);
        hint(v, "-", "Import", 425, 132);
        hint(v, "Y", "Settings", 580, 130);
        hint(v, "X", "Search", 737, 145);
        if (hub->online_focus || hub->count) hint(v, "A", hub->online_focus ? "Open" : "Details", 900, 142);
        hint(v, "B", *query ? "Clear" : "Exit", 1094, 116);
        break;
    case DETAILS: {
        const SwitchGame *game = &hub->games[hub->selected];
        heading(v, game->display_title ? game->display_title : game->name,
                game->duplicate_title ? game->name :
                game->system == 5 ? "AGE SYS5  /  LOCAL GAME" :
                game->system == 4 ? "AGE SYS4  /  LOCAL GAME" : "AGE SYS3  /  LOCAL GAME");
        row(v, PLAY, hub->focus, "Start game", NULL);
        row(v, ENCODING, hub->focus, "Text encoding", encoding_name(hub->encoding));
        row(v, GAME_FOLDER, hub->focus, "Game folder", "SD card");
        row(v, GAME_SAVES, hub->focus, "Save manager", "SD card");
        row(v, GAME_CONTROLS, hub->focus, "Controller profile", "Per game");
        row(v, GAME_PATCHES, hub->focus, "Patches and translations", "SD card");
        row(v, GAME_MODIFIERS, hub->focus, "Modifiers", NULL);
        row(v, GAME_UNINSTALL, hub->focus, "Delete base game", NULL);
        hint(v, "L", "Previous page", 64, 173);
        hint(v, "R", "Next page", 296, 150);
        hint(v, "A", hub->focus == PLAY ? "Start" : hub->focus == ENCODING ? "Change" : "Open", 900, 142);
        hint(v, "B", "Back", 1094, 116);
        break;
    }
    case SETTINGS: {
        heading(v, "Settings", "GLOBAL  /  EUSHULLYHUB");
        row(v, RESCAN, hub->focus, "Rescan game folders", "SD card");
        row(v, DEFAULT_ENCODING, hub->focus, "Default text encoding", encoding_name(hub->default_encoding));
        row(v, STORAGE, hub->focus, "Storage", "SD card");
        row(v, DIAGNOSTIC_SETTINGS, hub->focus, "Logs and diagnostics", NULL);
        row(v, ABOUT, hub->focus, "About EushullyHub", NULL);
        row(v, GLOBAL_CONTROLS, hub->focus, "Controller profiles", "Global");
        row(v, ONLINE_ACCESS, hub->focus, "Online access", hub->online_consent ? "Enabled" : "Disabled");
        static const char *const languages[] = {"English", "日本語", "简体中文"};
        row(v, LANGUAGE, hub->focus, "Language", languages[v->language]);
        row(v, LIBRARY_SORT, hub->focus, "Sort games", sort_names[hub->sort]);
        row(v, THEME, hub->focus, "Theme", switch_theme_names[hub->theme]);
        row(v, PALETTE, hub->focus, "Color palette", switch_palette_names[hub->palette]);
        row(v, UPDATE_CHECK, hub->focus, "Check for updates", hub->online_consent ? NULL : "Disabled");
        char concurrency[16];
        snprintf(concurrency, sizeof(concurrency), "%d", hub->download_concurrency);
        row(v, DOWNLOAD_CONCURRENCY, hub->focus, "Download concurrency", concurrency);
        hint(v, "L", "Previous page", 64, 173);
        hint(v, "R", "Next page", 296, 150);
        hint(v, "A", "Select", 900, 142);
        hint(v, "B", "Back", 1094, 116);
        break;
    }
    case CONTROLS:
        heading(v, "Controller profile", hub->controls_parent == DETAILS ? hub->games[hub->selected].name : "GLOBAL  /  EUSHULLYHUB");
        for (size_t i = 0; i < PAD_ACTIONS; ++i)
            row(v, i, hub->focus, switch_pad_actions[i], switch_pad_buttons[i == hub->focus ?
                switch_profile_candidate(hub->profile, i, hub->binding_delta) : hub->profile.button[i]]);
        hint(v, "↔", "Change", 64, 230);
        hint(v, "A", "Confirm", 900, 142);
        hint(v, "B", "Back", 1094, 116);
        break;
    case SAVES: {
        const char *game = hub->games[hub->selected].name;
        char subtitle[NAME_MAX + 96];
        snprintf(subtitle, sizeof(subtitle), switch_tr(v->language, "%s  /  %zu save files"), game, hub->save_count);
        heading(v, "Save manager", subtitle);
        row(v, 0, hub->focus, "Export saves to ZIP", "export.zip");
        row(v, 1, hub->focus, "Import saves from ZIP", "import.zip");
        row(v, 2, hub->focus, "Restore last backup", "backup.zip");
        const char *name = hub->save_files;
        for (size_t i = 0; i < hub->save_count; ++i) {
            row(v, i + 3, hub->focus, name, "Save file");
            name += strlen(name) + 1;
        }
        hint(v, "L", "Previous page", 64, 173);
        hint(v, "R", "Next page", 296, 150);
        hint(v, "A", hub->focus < 3 ? "Select" : "Delete", 900, 142);
        hint(v, "B", "Back", 1094, 116);
        break;
    }
    case IMPORTS: {
        heading(v, "Import local game", "FOLDER OR ZIP  /  SD CARD");
        const char *name = hub->import_files;
        for (size_t i = 0; i < hub->import_count; ++i) {
            size_t length = strlen(name);
            if (i / ROWS == hub->focus / ROWS) {
                char path[PATH_MAX];
                struct stat info;
                snprintf(path, sizeof(path), EUSHULLY_SD_ROOT "/imports/%s", name);
                row(v, i, hub->focus, name, stat(path, &info) == 0 && S_ISDIR(info.st_mode) ? "Folder" : "ZIP");
            }
            name += length + 1;
        }
        if (hub->import_count == 0) {
            row(v, 0, 0, "No folders or ZIPs to import", NULL);
            label(v, v->small, "Copy a folder or ZIP to /switch/eushullyhub/imports/", 88, 321, 1100, v->colors.muted);
        } else {
            hint(v, "L", "Previous page", 64, 173);
            hint(v, "R", "Next page", 296, 150);
            hint(v, "A", "Import", 900, 142);
        }
        hint(v, "B", "Back", 1094, 116);
        break;
    }
    case PATCHES:
        heading(v, "Patches and translations", hub->games[hub->selected].name);
        row(v, 0, hub->focus, "Apply patch.zip", hub->patch_status & PATCH_HAS_BACKUP ? "Restore first" :
            hub->patch_status & PATCH_HAS_ZIP ? "Ready" : "No ZIP found");
        row(v, 1, hub->focus, "Restore original files", hub->patch_status & PATCH_HAS_BACKUP ? "Backup available" : "No backup");
        hint(v, "A", "Select", 900, 142);
        hint(v, "B", "Back", 1094, 116);
        break;
    case TERMS: {
        char page[48];
        size_t pages = terms_pages(v->language);
        snprintf(page, sizeof(page), "%zu / %zu", hub->focus + 1, pages);
        heading(v, "Disclaimer and terms of use", page);
        const char *const *lines = terms_lines(v->language);
        size_t first = hub->focus * TERMS_PAGE;
        for (size_t i = first; i < first + TERMS_PAGE && lines[i]; ++i)
            label(v, v->small, lines[i], 88, 233 + (i - first) * 31, 1100, v->colors.ink);
        hint(v, "L", "Previous page", 64, 173);
        hint(v, "R", "Next page", 296, 150);
        if (hub->focus + 1 == pages) hint(v, "A", "Read & agree", 850, 205);
        hint(v, "B", "Decline", 1094, 116);
        break;
    }
    case CATALOG:
        heading(v, "Online catalog", "EUSHULLYHUB  /  MANUAL DOWNLOADS");
        for (size_t i = 0; i < ONLINE_GAMES; ++i)
            row(v, i, hub->focus, v->language == UI_JA ? online_games[i].ja :
                v->language == UI_ZH ? online_games[i].zh : online_games[i].en, online_games[i].id);
        hint(v, "L", "Previous page", 64, 173);
        hint(v, "R", "Next page", 296, 150);
        hint(v, "A", "Details", 900, 142);
        hint(v, "B", "Back", 1094, 116);
        break;
    case ONLINE_GAME:
        heading(v, v->language == UI_JA ? online_games[hub->catalog_selected].ja :
            v->language == UI_ZH ? online_games[hub->catalog_selected].zh : online_games[hub->catalog_selected].en,
            online_games[hub->catalog_selected].id);
        row(v, 0, hub->focus, "Check base download size", NULL);
        row(v, 1, hub->focus, "Download or resume base game", NULL);
        row(v, 2, hub->focus, "Download Chinese translation", "Requires base game");
        hint(v, "A", "Select", 900, 142);
        hint(v, "B", "Back", 1094, 116);
        break;
    case MODIFIERS: {
        char speed[16];
        snprintf(speed, sizeof(speed), "%d%%", hub->modifier_speed);
        heading(v, "Modifiers", hub->games[hub->selected].name);
        row(v, 0, hub->focus, "Default game speed", speed);
        row(v, 1, hub->focus, "Live modifier controls", hub->live_enabled ? "On (global)" : "Off (global)");
        row(v, 2, hub->focus, "Ctrl skip controls", hub->skip_enabled ? "On (global)" : "Off (global)");
        row(v, 3, hub->focus, "Browse game presets", hub->preset_count ? NULL : "No matched presets");
        hint(v, "← / →", "Adjust speed", 64, 215);
        hint(v, "X", "Reset speed", 315, 176);
        hint(v, "A", "Select", 900, 142);
        hint(v, "B", "Back", 1094, 116);
        break;
    }
    case PRESETS:
        heading(v, "Modifier presets", "EDIT LIVE FROM THE IN-GAME MENU");
        for (int i = 0; i < hub->preset_count; i++) {
            char address[24];
            snprintf(address, sizeof(address), "0x%X", (unsigned)hub->presets[i].address);
            row(v, i, hub->focus, v->language == UI_JA ? hub->presets[i].ja :
                v->language == UI_ZH ? hub->presets[i].zh : hub->presets[i].en, address);
        }
        if (!hub->preset_count)
            row(v, 0, 0, "No presets match this game", "Custom edits available in-game");
        hint(v, "L", "Previous page", 64, 173);
        hint(v, "R", "Next page", 296, 150);
        hint(v, "B", "Back", 1094, 116);
        break;
    case USAGE:
        heading(v, "Storage and cache", EUSHULLY_SD_ROOT);
        row(v, 0, hub->focus, "Installed games", hub->usage[0]);
        row(v, 1, hub->focus, "Game saves", hub->usage[1]);
        row(v, 2, hub->focus, "Online download cache", hub->usage[2]);
        row(v, 3, hub->focus, "SD card free space", hub->usage[3]);
        row(v, 4, hub->focus, "Clear download cache", NULL);
        hint(v, "A", "Select", 900, 142);
        hint(v, "B", "Back", 1094, 116);
        break;
    case DIAGNOSTICS:
        heading(v, "Logs and diagnostics", EUSHULLY_SD_ROOT);
        row(v, 0, hub->focus, "Engine self-test", "Diagnostics");
        row(v, 1, hub->focus, "Open logs", "SD card");
        hint(v, "A", "Select", 900, 142);
        hint(v, "B", "Back", 1094, 116);
        break;
    case ABOUT_PAGE:
        heading(v, "About EushullyHub", "AGE SYS3 & SYS4  /  Nintendo Switch");
        row(v, 0, hub->focus, "Project and source", NULL);
        row(v, 1, hub->focus, "Open-source licenses", NULL);
        hint(v, "A", "Open", 900, 142);
        hint(v, "B", "Back", 1094, 116);
        break;
    case LOGS:
    case LICENSES:
        heading(v, hub->screen == LOGS ? "Logs and diagnostics" : "Open-source licenses", EUSHULLY_SD_ROOT);
        for (size_t i = 0; i < hub->document_count; ++i)
            row(v, i, hub->focus, hub->documents[i].label, hub->documents[i].subtitle);
        if (!hub->document_count)
            row(v, 0, 0, hub->screen == LOGS ? "No logs available" : "No license files available", NULL);
        hint(v, "L", "Previous page", 64, 173);
        hint(v, "R", "Next page", 296, 150);
        if (hub->document_count)
            hint(v, "A", "Open", 900, 142);
        hint(v, "B", "Back", 1094, 116);
        break;
    case DOCUMENT: {
        const Document *document = &hub->documents[hub->document_selection];
        char page[48];
        snprintf(page, sizeof(page), "%zu / %zu", hub->focus + 1,
            hub->line_count ? (hub->line_count + DOCUMENT_PAGE - 1) / DOCUMENT_PAGE : 1);
        heading(v, document->label, page);
        size_t start = hub->focus * DOCUMENT_PAGE;
        for (size_t i = start; i < start + DOCUMENT_PAGE && i < hub->line_count; i++)
            if (hub->lines[i][0])
                text_view(v, v->small, hub->lines[i], 70, 220 + (i - start) * 32, DOCUMENT_WIDTH, v->colors.ink);
        if (!hub->line_count)
            label(v, v->small, "No readable text", 88, 240, 1100, v->colors.muted);
        hint(v, "L", "Previous page", 64, 173);
        hint(v, "R", "Next page", 296, 150);
        hint(v, "B", "Back", 1094, 116);
        break;
    }
    }
    if (notice.title) {
        SDL_SetRenderDrawBlendMode(v->renderer, SDL_BLENDMODE_BLEND);
        SDL_SetRenderDrawColor(v->renderer, 0, 0, 0, 130);
        SDL_Rect shade = {0, 106, SWITCH_VIDEO_WIDTH, 522};
        SDL_RenderFillRect(v->renderer, &shade);
        SDL_SetRenderDrawBlendMode(v->renderer, SDL_BLENDMODE_NONE);
        panel(v, 222, 242, 836, 240, 22, v->colors.outline);
        panel(v, 224, 244, 832, 236, 20, v->colors.selected);
        dialog_label(v, v->normal, notice.title, (SDL_Rect){260, 270, 760, 54}, v->colors.ink);
        if (notice.detail)
            dialog_label(v, v->small, notice.detail, (SDL_Rect){260, 328, 760, 65}, v->colors.muted);
        panel(v, 260, 401, 164, 45, 16, v->colors.accent);
        label(v, v->small, (hub->pending_action || hub->pending_online) ? "A   Confirm" : "A   Dismiss", 278, 407, 145, v->colors.surface);
        if (hub->pending_action || hub->pending_online)
            label(v, v->small, "B   Cancel", 455, 407, 145, v->colors.ink);
    }
    SDL_RenderPresent(v->renderer);
}

SDL_Surface *eushully_switch_video_surface(void)
{
    if (!framebuffer.has_init) {
        NWindow *window = nwindowGetDefault();
        if (R_FAILED(framebufferCreate(&framebuffer, window, SWITCH_VIDEO_WIDTH, SWITCH_VIDEO_HEIGHT,
                                       PIXEL_FORMAT_RGBA_8888, 3)) ||
            R_FAILED(framebufferMakeLinear(&framebuffer))) {
            eushully_switch_video_close();
            SDL_SetError("Could not open the Switch framebuffer");
            return NULL;
        }
    }
    return SDL_CreateRGBSurfaceWithFormat(0, SWITCH_VIDEO_WIDTH, SWITCH_VIDEO_HEIGHT,
                                          32, SDL_PIXELFORMAT_RGBA32);
}

void eushully_switch_video_close(void)
{
    switch_raster_present_reset_letterbox_cache();
    if (framebuffer.has_init) framebufferClose(&framebuffer);
}

void eushully_switch_video_present(const SDL_Surface *surface)
{
    if (!surface || !surface->pixels || !framebuffer.has_init)
        return;
    if (surface->w <= 0 || surface->h <= 0 || surface->pitch <= 0)
        return;
    switch_raster_present_reset_letterbox_cache();
    u32 stride = 0;
    uint8_t *pixels = framebufferBegin(&framebuffer, &stride);
    if (!pixels)
        return;
    size_t row_bytes = (size_t)surface->w * sizeof(uint32_t);
    if ((size_t)surface->pitch < row_bytes)
        row_bytes = (size_t)surface->pitch;
    if ((size_t)stride < row_bytes)
        row_bytes = (size_t)stride;
    int rows = SDL_min(surface->h, SWITCH_VIDEO_HEIGHT);
    for (int y = 0; y < rows; y++)
        memcpy(pixels + (size_t)y * stride,
               (const uint8_t *)surface->pixels + (size_t)y * (size_t)surface->pitch,
               row_bytes);
    framebufferEnd(&framebuffer);
}

void eushully_switch_video_present_rgba(const uint8_t *src_pixels, int src_w, int src_h,
                                        int vp_x, int vp_y, int vp_w, int vp_h,
                                        int cursor_visible, int pointer_x, int pointer_y,
                                        const char *hud_text)
{
    if (!src_pixels || !framebuffer.has_init || src_w <= 0 || src_h <= 0)
        return;
    u32 stride = 0;
    uint8_t *pixels = framebufferBegin(&framebuffer, &stride);
    if (!pixels)
        return;
    switch_raster_present_rgba(pixels, SWITCH_VIDEO_WIDTH, SWITCH_VIDEO_HEIGHT, (int)stride,
                               src_pixels, src_w, src_h, vp_x, vp_y, vp_w, vp_h,
                               cursor_visible, pointer_x, pointer_y);
    if (hud_text && *hud_text) {
        switch_raster_draw_hud_text(pixels, SWITCH_VIDEO_WIDTH, SWITCH_VIDEO_HEIGHT, (int)stride,
                                    12, 12, hud_text);
    }
    framebufferEnd(&framebuffer);
}

static int detect_translation(const char *name)
{
    char path[PATH_MAX];
    snprintf(path, sizeof(path), EUSHULLY_GAMES "/%s", name);
    int encoding = switch_get_encoding(EUSHULLY_SD_ROOT, name);
    if (switch_has_translation(path, encoding))
        return 1;
    if (encoding == 0) {
        int detected = switch_detect_codepage(path);
        return detected == 936 || detected == 65001;
    }
    return 0;
}

static void identify_game(SwitchGame *game)
{
    char path[PATH_MAX], id[64] = {0};
    snprintf(path, sizeof(path), EUSHULLY_GAMES "/%s", game->name);
    switch_modifier_profile(path, id, sizeof(id));
    game->catalog_order = game->release_year = 0;
    game->catalog_id = NULL;
    memset(game->titles, 0, sizeof(game->titles));
    game->translation_cached = 0;
    for (size_t j = 0; j < SDL_arraysize(catalog_order); ++j)
        if (!strcmp(id, catalog_order[j].id)) {
            game->catalog_order = (int)j + 1;
            game->release_year = catalog_order[j].year;
            game->catalog_id = catalog_order[j].id;
            memcpy(game->titles, catalog_order[j].titles, sizeof(game->titles));
            break;
        }
}

static void refresh(Hub *hub)
{
    ++hub->revision;
    for (size_t i = 0; i < hub->library_count; ++i)
        hub->library[i].display_title = hub->library[i].titles[hub->language];
    switch_mark_duplicate_titles(hub->library, hub->library_count);
    hub->count = switch_search_library(hub->games, hub->library, hub->library_count, query, hub->sort, detect_translation);
    hub->selected = 0;
    if (!hub->count)
        hub->online_focus = true;
    if (*returned_game)
        for (size_t i = 0; i < hub->count; ++i)
            if (!strcmp(hub->games[i].name, returned_game)) {
                hub->selected = i;
                break;
            }
}

static void rescan(Hub *hub)
{
    free(hub->library);
    free(hub->games);
    hub->games = NULL;
    hub->read_error = switch_read_library(EUSHULLY_GAMES, &hub->library, &hub->library_count);
    if (hub->library_count) {
        hub->games = malloc(hub->library_count * sizeof(*hub->games));
        if (!hub->games) {
            free(hub->library);
            hub->library = NULL;
            hub->library_count = 0;
            hub->read_error = -1;
        }
    }
    for (size_t i = 0; i < hub->library_count; ++i)
        identify_game(&hub->library[i]);
    refresh(hub);
}

static void refresh_selection(Hub *hub)
{
    char selected[NAME_MAX + 1] = {0};
    if (hub->selected < hub->count)
        strcpy(selected, hub->games[hub->selected].name);
    refresh(hub);
    for (size_t i = 0; i < hub->count; ++i)
        if (!strcmp(hub->games[i].name, selected)) {
            hub->selected = i;
            break;
        }
}

static void search(Hub *hub, PadState *pad, int language)
{
    SwkbdConfig keyboard;
    if (R_FAILED(swkbdCreate(&keyboard, 0)))
        return;
    swkbdConfigMakePresetDefault(&keyboard);
    swkbdConfigSetType(&keyboard, SwkbdType_Normal);
    swkbdConfigSetHeaderText(&keyboard, switch_tr(language, "Search your games"));
    swkbdConfigSetOkButtonText(&keyboard, switch_tr(language, "Confirm"));
    swkbdConfigSetInitialText(&keyboard, query);
    swkbdConfigSetStringLenMax(&keyboard, SEARCH_CHARACTERS);
    char value[sizeof(query)] = {0};
    Result result = swkbdShow(&keyboard, value, sizeof(value));
    swkbdClose(&keyboard);
    padUpdate(pad);
    if (R_SUCCEEDED(result)) {
        snprintf(query, sizeof(query), "%s", value);
        *returned_game = 0;
        refresh(hub);
        hub->online_focus = !hub->count;
    }
}

static void move_selection(size_t *focus, size_t count, size_t step, bool forward)
{
    if (count)
        *focus = forward ? SDL_min(*focus + step, count - 1) : (*focus < step ? 0 : *focus - step);
}

static void measure_usage(Hub *hub)
{
    static const char *const paths[] = {EUSHULLY_GAMES, EUSHULLY_SAVES, EUSHULLY_SD_ROOT "/downloads"};
    for (size_t i = 0; i < sizeof(paths) / sizeof(*paths); ++i) {
        uint64_t bytes;
        if (switch_folder_size(paths[i], &bytes))
            snprintf(hub->usage[i], sizeof(hub->usage[i]), "%.2f MiB", bytes / 1048576.0);
        else
            strcpy(hub->usage[i], "Unavailable");
    }
    struct statvfs info;
    if (!statvfs(EUSHULLY_SD_ROOT, &info))
        snprintf(hub->usage[3], sizeof(hub->usage[3]), "%.2f GiB", (double)info.f_bavail * info.f_frsize / 1073741824.0);
    else
        strcpy(hub->usage[3], "Unavailable");
}

static void add_document(Hub *hub, const char *dir, const char *name, const char *label, const char *subtitle)
{
    if (!hub->documents || hub->document_count == MAX_DOCUMENTS)
        return;
    Document *document = &hub->documents[hub->document_count];
    int length = snprintf(document->path, sizeof(document->path), "%s/%s", dir, name);
    struct stat info;
    if (length < 0 || (size_t)length >= sizeof(document->path) ||
        lstat(document->path, &info) || !S_ISREG(info.st_mode))
        return;
    snprintf(document->label, sizeof(document->label), "%s", label);
    document->subtitle = subtitle;
    ++hub->document_count;
}

static int compare_documents(const void *a, const void *b)
{
    return strcmp(((const Document *)a)->label, ((const Document *)b)->label);
}

static void list_documents(Hub *hub, bool logs)
{
    if (!hub->documents)
        hub->documents = calloc(MAX_DOCUMENTS, sizeof(*hub->documents));
    hub->document_count = 0;
    const char *folder = logs ? EUSHULLY_SAVES : EUSHULLY_SD_ROOT "/licenses";
    if (logs)
        add_document(hub, EUSHULLY_SD_ROOT, "selftest.log", "Self-test log", NULL);
    DIR *dir = opendir(folder);
    if (dir) {
        struct dirent *entry;
        while ((entry = readdir(dir)) != NULL) {
            if (entry->d_name[0] == '.')
                continue;
            if (!logs)
                add_document(hub, folder, entry->d_name, entry->d_name, NULL);
            else {
                char game[PATH_MAX];
                int length = snprintf(game, sizeof(game), "%s/%s", folder, entry->d_name);
                struct stat info;
                if (length > 0 && (size_t)length < sizeof(game) && !lstat(game, &info) && S_ISDIR(info.st_mode)) {
                    add_document(hub, game, "crash.log", entry->d_name, "Latest crash report");
                    add_document(hub, game, "crash_history.log", entry->d_name, "Crash history");
                }
            }
        }
        closedir(dir);
    }
    if (hub->document_count > 1)
        qsort(hub->documents, hub->document_count, sizeof(*hub->documents), compare_documents);
    hub->screen = logs ? LOGS : LICENSES;
    hub->focus = 0;
}

static void open_controls(Hub *hub)
{
    hub->controls_parent = hub->screen;
    hub->profile = switch_profile_load(EUSHULLY_SD_ROOT, hub->screen == DETAILS ? hub->games[hub->selected].name : NULL);
    hub->screen = CONTROLS;
    hub->focus = 0;
}

static int read_list(const char *game, char *out, int cap)
{
    return game ? switch_save_action(SAVE_LIST, game, NULL, out, cap) : switch_import_action(NULL, out, cap, NULL);
}

static bool load_list(char **files, size_t *count, const char *game, char *error, int cap)
{
    free(*files);
    *files = NULL;
    *count = 0;
    int size = read_list(game, error, cap);
    if (size < 0)
        return false;
    if (!size)
        return true;
    *files = malloc((size_t)size + 1);
    if (!*files) {
        snprintf(error, cap, "Not enough memory to list files.");
        return false;
    }
    if (size < cap)
        memcpy(*files, error, (size_t)size + 1);
    else if (read_list(game, *files, size + 1) != size) {
        snprintf(error, cap, "The files changed while reading the folder.");
        return false;
    }
    *count = 1;
    for (char *p = *files; p < *files + size; ++p) {
        if (*p == '\n') {
            *p = 0;
            ++*count;
        }
    }
    return true;
}

static SwitchPickerNotice run_save_action(Hub *hub, int action, char *detail, int cap)
{
    const char *game = hub->games[hub->selected].name;
    const char *name = action == SAVE_DELETE ? list_entry(hub->save_files, hub->focus - 3) : NULL;
    *detail = 0;
    if (switch_save_action(action, game, name, detail, cap) < 0)
        return (SwitchPickerNotice){"Save operation failed", detail};
    if (action == SAVE_EXPORT) {
        snprintf(detail, cap, "sdmc:" EUSHULLY_SAVE_ZIPS "/%s/export.zip", game);
        return (SwitchPickerNotice){"Saves exported", detail};
    }
    if (!load_list(&hub->save_files, &hub->save_count, game, detail, cap)) {
        hub->focus = 0;
        return (SwitchPickerNotice){"Saved changes, but could not reload the list", detail};
    }
    if (hub->focus >= hub->save_count + 3)
        hub->focus = hub->save_count + 2;
    return (SwitchPickerNotice){action == SAVE_DELETE ? "Save deleted" :
                                action == SAVE_IMPORT ? "Saves imported" : "Backup restored",
                                "The previous state is kept in backup.zip."};
}

static SwitchPickerNotice run_patch_action(Hub *hub, int action, char *detail, int cap)
{
    const char *game = hub->games[hub->selected].name;
    *detail = 0;
    int result = switch_patch_action(action, game, detail, cap);
    identify_game(&hub->library[hub->games[hub->selected].source_index]);
    int status = switch_patch_action(PATCH_STATUS, game, NULL, 0);
    if (status >= 0)
        hub->patch_status = status;
    if (result < 0)
        return (SwitchPickerNotice){"Patch operation failed", detail};
    return action == PATCH_APPLY
        ? (SwitchPickerNotice){"Patch applied", "Original files were backed up before applying the patch."}
        : (SwitchPickerNotice){"Original files restored", "Files added by the patch were removed."};
}

static struct {
    View *view;
    SDL_Surface *surface;
    Hub *hub;
    PadState *pad;
    int phase, percent;
} progress_ui;

static int show_progress(int phase, int percent, bool online, bool update)
{
    bool applying_translation = online && phase == 4;
    padUpdate(progress_ui.pad);
    if (!applying_translation && (!eushully_switch_main_loop() || (padGetButtonsDown(progress_ui.pad) & HidNpadButton_B)))
        return 1;
    if (phase == progress_ui.phase && percent == progress_ui.percent)
        return 0;
    progress_ui.phase = phase;
    progress_ui.percent = percent;
    static const char *const import_labels[] = {"Staging game files", "Validating AGE game", "Installing game"};
    static const char *const online_labels[] = {"Requesting manifest", "Downloading files", "Verifying SHA-256", "Installing files", "Applying translation…"};
    char detail[96];
    View *v = progress_ui.view;
    if (!update && !applying_translation)
        snprintf(detail, sizeof(detail), "%s  /  %d%%",
                 switch_tr(v->language, online ? online_labels[phase] : import_labels[phase]), percent);
    draw_hub(v, progress_ui.hub, (SwitchPickerNotice){0});
    panel(v, 224, 244, 832, 236, 20, v->colors.selected);
    label(v, v->normal, update ? "Checking for updates…" : online ? "Online install" : "Importing local game", 260, 265, 760, v->colors.ink);
    if (applying_translation)
        label(v, v->small, online_labels[phase], 260, 325, 760, v->colors.muted);
    else if (!update) {
        label(v, v->small, detail, 260, 325, 760, v->colors.muted);
        panel(v, 260, 370, 758, 8, 4, v->colors.surface);
        if (percent)
            panel(v, 260, 370, 758 * percent / 100, 8, 4, v->colors.accent);
    }
    if (!applying_translation)
        label(v, v->small, online ? "B   Pause" : "B   Cancel", 260, 405, 160, v->colors.ink);
    SDL_RenderPresent(v->renderer);
    eushully_switch_video_present(progress_ui.surface);
    return 0;
}

static int import_progress(int phase, int percent) { return show_progress(phase, percent, false, false); }
static int online_progress(int phase, int percent) { return show_progress(phase, percent, true, false); }
static int update_progress(int phase, int percent) { return show_progress(phase, percent, false, true); }

static SwitchPickerNotice run_update(char *detail, int cap)
{
    progress_ui.phase = -1;
    char run_id[24] = {0};
    int status = switch_update_check(run_id, sizeof(run_id), update_progress);
    if (status < 0)
        return (SwitchPickerNotice){status == -2 ? "Update check canceled" : "Could not check for updates", NULL};
    if (status == 0)
        return (SwitchPickerNotice){*run_id ? "No update available" : "No Switch packages found", NULL};
    snprintf(detail, cap, "github.com/TomorrowX6/EushullyHub/actions/runs/%s", run_id);
    return (SwitchPickerNotice){status == 1 ? "Switch update available" : "Latest Switch package differs from this build", detail};
}

static SwitchPickerNotice run_online(Hub *hub, int action, char *detail, int cap)
{
    progress_ui.phase = -1;
    *detail = 0;
    int status = switch_online_action(action, online_games[hub->catalog_selected].id, detail, cap, online_progress);
    if (status < 0) {
        if (action == 2 && progress_ui.phase == 4)
            rescan(hub);
        return (SwitchPickerNotice){"Online action did not finish", detail};
    }
    if (action == 0) {
        long long bytes;
        int files;
        if (sscanf(detail, "%lld %d", &bytes, &files) != 2)
            return (SwitchPickerNotice){"Online action did not finish", "The file contains invalid data."};
        snprintf(detail, cap, switch_tr(progress_ui.view->language, "%.1f MiB  /  %d files"), bytes / 1048576.0, files);
        return (SwitchPickerNotice){"Base download size", detail};
    }
    if (action == 1) {
        snprintf(returned_game, sizeof(returned_game), "%.*s", NAME_MAX, detail);
        *query = 0;
        rescan(hub);
        hub->online_focus = !hub->count;
        hub->screen = LIBRARY;
    } else {
        for (size_t i = 0; i < hub->library_count; ++i)
            if (!strcmp(hub->library[i].name, detail)) {
                identify_game(&hub->library[i]);
                break;
            }
        refresh_selection(hub);
    }
    return (SwitchPickerNotice){action == 1 ? "Game installed" : "Translation installed", detail};
}

int eushully_switch_pick_game(char *name, int name_cap, int *codepage, SwitchPickerNotice notice)
{
    Hub hub = {0};
    int result = -1;
    char detail[PATH_MAX];
    hub.default_encoding = switch_get_encoding(EUSHULLY_SD_ROOT, NULL);
    switch_pref_read(EUSHULLY_SD_ROOT, NULL, EUSHULLY_ONLINE_TERMS, &hub.online_consent);
    hub.online_consent = hub.online_consent == EUSHULLY_ONLINE_TERMS_VERSION;
    int sort = SWITCH_SORT_NAME;
    if (switch_pref_read(EUSHULLY_SD_ROOT, NULL, "library-sort", &sort) && (unsigned)sort < SWITCH_SORT_COUNT)
        hub.sort = sort;
    hub.online_focus = !*returned_game;
    hub.language = switch_language(EUSHULLY_SD_ROOT);
    hub.theme = switch_pref_choice(EUSHULLY_SD_ROOT, "theme", SWITCH_THEMES);
    hub.palette = switch_pref_choice(EUSHULLY_SD_ROOT, "palette", SWITCH_PALETTES);
    hub.download_concurrency = switch_download_concurrency(EUSHULLY_SD_ROOT);
    rescan(&hub);
    SDL_SetMainReady();
    if (SDL_Init(0) < 0)
        goto done;
    if (TTF_Init() < 0)
        goto quit_sdl;
    SDL_Surface *surface = eushully_switch_video_surface();
    View view = {
        .renderer = surface ? SDL_CreateSoftwareRenderer(surface) : NULL,
        .large = TTF_OpenFont(EUSHULLY_FONTS "/NotoSansCJK-Regular.ttc", 40),
        .normal = TTF_OpenFont(EUSHULLY_FONTS "/NotoSansCJK-Regular.ttc", 26),
        .small = TTF_OpenFont(EUSHULLY_FONTS "/NotoSansCJK-Regular.ttc", 20),
        .language = hub.language,
        .colors = switch_colors(hub.theme, hub.palette),
    };
    if (!view.renderer || !view.large || !view.normal || !view.small)
        goto quit_ui;
    result = 0;

    PadState pad;
    padConfigureInput(8, HidNpadStyleSet_NpadStandard);
    padInitializeAny(&pad);
    padUpdate(&pad); // Ignore the buttons held while returning from the game.
    hidInitializeTouchScreen();
    HidTouchScreenState prev_touch = {0};
    hidGetTouchScreenStates(&prev_touch, 1);
    u64 repeat_mask = HidNpadButton_AnyUp | HidNpadButton_AnyDown |
                      HidNpadButton_AnyLeft | HidNpadButton_AnyRight |
                      HidNpadButton_L | HidNpadButton_R;
    u64 repeat_dir = 0;
    Uint64 repeat_next_ms = 0;
    progress_ui.view = &view;
    progress_ui.surface = surface;
    progress_ui.hub = &hub;
    progress_ui.pad = &pad;
    int redraw = 1;
    while (eushully_switch_main_loop()) {
        padUpdate(&pad);
        Uint64 now_ms = SDL_GetTicks64();
        u64 pressed = padGetButtonsDown(&pad);
        u64 held_dirs = padGetButtons(&pad) & repeat_mask;
        if (pressed & repeat_mask) {
            repeat_dir = pressed & repeat_mask;
            repeat_next_ms = now_ms + 300;
        } else if (repeat_dir && (held_dirs & repeat_dir)) {
            if (now_ms >= repeat_next_ms) {
                pressed |= (held_dirs & repeat_dir);
                repeat_next_ms = now_ms + 75;
            }
        } else {
            repeat_dir = 0;
        }

        // Handheld touchscreen tap navigation (single-finger tap on release).
        HidTouchScreenState cur_touch = {0};
        if (hidGetTouchScreenStates(&cur_touch, 1)) {
            if (prev_touch.count == 1 && cur_touch.count == 0) {
                int tx = (int)prev_touch.touches[0].x;
                int ty = (int)prev_touch.touches[0].y;
                if (notice.title) {
                    if (ty >= 395 && ty <= 455 && tx >= 250 && tx <= 430)
                        pressed |= HidNpadButton_A;
                    else if ((hub.pending_action || hub.pending_online) &&
                             ty >= 395 && ty <= 455 && tx >= 440 && tx <= 620)
                        pressed |= HidNpadButton_B;
                    else if (tx < 222 || tx > 1058 || ty < 242 || ty > 482)
                        pressed |= HidNpadButton_B;
                } else if (ty >= 634) {
                    if (hub.screen == LIBRARY) {
                        if (tx >= 54 && tx < 300) pressed |= HidNpadButton_Plus;
                        else if (tx >= 415 && tx < 570) pressed |= HidNpadButton_Minus;
                        else if (tx >= 570 && tx < 727) pressed |= HidNpadButton_Y;
                        else if (tx >= 727 && tx < 890) pressed |= HidNpadButton_X;
                        else if (tx >= 890 && tx < 1075 && (hub.online_focus || hub.count)) pressed |= HidNpadButton_A;
                        else if (tx >= 1075) pressed |= HidNpadButton_B;
                    } else {
                        if (tx >= 54 && tx < 275) pressed |= HidNpadButton_L;
                        else if (tx >= 285 && tx < 500) pressed |= HidNpadButton_R;
                        else if (tx >= 890 && tx < 1075) pressed |= HidNpadButton_A;
                        else if (tx >= 1075) pressed |= HidNpadButton_B;
                    }
                } else if (hub.screen == LIBRARY) {
                    if (tx >= 64 && tx <= 1216 && ty >= 122 && ty <= 180) {
                        hub.online_focus = true;
                        pressed |= HidNpadButton_A;
                    } else if (hub.count && ty >= 242 && ty <= 576) {
                        for (size_t col = 0; col < COLUMNS; ++col) {
                            int cx = 64 + (int)col * 292;
                            if (tx >= cx && tx <= cx + 276) {
                                size_t idx = (hub.selected / COLUMNS) * COLUMNS + col;
                                if (idx < hub.count) {
                                    if (!hub.online_focus && hub.selected == idx) {
                                        pressed |= HidNpadButton_A;
                                    } else {
                                        hub.online_focus = false;
                                        hub.selected = idx;
                                        redraw = 1;
                                    }
                                }
                                break;
                            }
                        }
                    }
                } else if (tx >= 64 && tx <= 1216 && ty >= 239 && ty < 239 + ROWS * 70) {
                    int rel = (ty - 239) / 70;
                    int in_row = (ty - 239) % 70;
                    if (rel >= 0 && rel < ROWS && in_row <= 60) {
                        size_t count = hub.screen == DETAILS ? GAME_ACTIONS : hub.screen == CONTROLS ? PAD_ACTIONS :
                            hub.screen == SAVES ? hub.save_count + 3 : hub.screen == IMPORTS ? hub.import_count :
                            hub.screen == PATCHES ? 2 : hub.screen == CATALOG ? ONLINE_GAMES :
                            hub.screen == ONLINE_GAME ? 3 : hub.screen == MODIFIERS ? 4 :
                            hub.screen == PRESETS ? hub.preset_count : hub.screen == USAGE ? 5 :
                            (hub.screen == DIAGNOSTICS || hub.screen == ABOUT_PAGE) ? 2 :
                            (hub.screen == LOGS || hub.screen == LICENSES) ? hub.document_count :
                            hub.screen == SETTINGS ? SETTINGS_ACTIONS : 0;
                        size_t target = (hub.focus / ROWS) * ROWS + (size_t)rel;
                        if (target < count) {
                            if (hub.focus == target) {
                                pressed |= HidNpadButton_A;
                            } else {
                                if (hub.screen == CONTROLS)
                                    hub.binding_delta = 0;
                                hub.focus = target;
                                redraw = 1;
                            }
                        }
                    }
                }
            }
            prev_touch = cur_touch;
        }
        if (pressed) {
            redraw = 1;
            if (notice.title) {
                if (pressed & (HidNpadButton_A | HidNpadButton_B)) {
                    notice = (SwitchPickerNotice){0};
                    int next_action = 0;
                    int confirm = (pressed & HidNpadButton_A) && !(pressed & HidNpadButton_B);
                    if (hub.pending_online && confirm)
                        notice = run_online(&hub, hub.pending_online, detail, sizeof(detail));
                    else if (hub.pending_action == CONFIRM_CACHE && confirm) {
                        bool cleared = switch_clear_downloads(EUSHULLY_SD_ROOT);
                        measure_usage(&hub);
                        notice = (SwitchPickerNotice){cleared ? "Download cache cleared" : "Could not clear download cache", NULL};
                    } else if ((hub.pending_action == CONFIRM_UNINSTALL ||
                                hub.pending_action == CONFIRM_UNINSTALL_WITHOUT_LINK) && confirm) {
                        const SwitchGame *game = &hub.games[hub.selected];
                        *detail = 0;
                        if (hub.pending_action == CONFIRM_UNINSTALL && game->catalog_id &&
                            switch_remember_save_folder(game->name, game->catalog_id, detail, sizeof(detail)) < 0) {
                            next_action = CONFIRM_UNINSTALL_WITHOUT_LINK;
                            notice = (SwitchPickerNotice){"Delete without linking saves?",
                                "Saves will stay on the SD card. You may need to move them after reinstalling."};
                        } else {
                            bool removed = switch_remove_game(EUSHULLY_GAMES, game->name);
                            if (removed)
                                *returned_game = 0;
                            rescan(&hub);
                            hub.screen = LIBRARY;
                            notice = (SwitchPickerNotice){removed ? "Base game deleted" : "Could not delete the base game", NULL};
                        }
                    } else if (hub.pending_action == CONFIRM_UPDATE && confirm) {
                        notice = run_update(detail, sizeof(detail));
                    } else if (hub.pending_action && confirm)
                        notice = hub.screen == PATCHES ? run_patch_action(&hub, hub.pending_action, detail, sizeof(detail)) :
                            run_save_action(&hub, hub.pending_action, detail, sizeof(detail));
                    hub.pending_action = next_action;
                    hub.pending_online = 0;
                }
            } else if (pressed & HidNpadButton_B) {
                if (hub.screen == DOCUMENT) {
                    hub.screen = hub.document_parent;
                    hub.focus = hub.document_selection;
                } else if (hub.screen == LICENSES || hub.screen == LOGS) {
                    hub.screen = hub.screen == LICENSES ? ABOUT_PAGE : DIAGNOSTICS;
                    hub.focus = 1;
                } else if (hub.screen == USAGE || hub.screen == DIAGNOSTICS || hub.screen == ABOUT_PAGE) {
                    hub.focus = hub.screen == USAGE ? STORAGE : hub.screen == DIAGNOSTICS ? DIAGNOSTIC_SETTINGS : ABOUT;
                    hub.screen = SETTINGS;
                } else if (hub.screen == PRESETS) {
                    hub.screen = MODIFIERS;
                    hub.focus = 3;
                } else if (hub.screen == MODIFIERS) {
                    hub.screen = DETAILS;
                    hub.focus = GAME_MODIFIERS;
                } else if (hub.screen == ONLINE_GAME) {
                    hub.screen = CATALOG;
                    hub.focus = hub.catalog_selected;
                } else if (hub.screen == CONTROLS) {
                    hub.binding_delta = 0;
                    hub.screen = hub.controls_parent;
                    hub.focus = hub.screen == DETAILS ? GAME_CONTROLS : GLOBAL_CONTROLS;
                } else if (hub.screen == SAVES) {
                    hub.screen = DETAILS;
                    hub.focus = GAME_SAVES;
                } else if (hub.screen == PATCHES) {
                    hub.screen = DETAILS;
                    hub.focus = GAME_PATCHES;
                } else if (hub.screen != LIBRARY) {
                    if (hub.screen == DETAILS || hub.screen == SETTINGS)
                        refresh_selection(&hub);
                    hub.screen = LIBRARY;
                } else if (*query) {
                    *query = 0;
                    refresh(&hub);
                } else
                    break;
            } else if (hub.screen == LIBRARY) {
                if (pressed & HidNpadButton_Plus || (hub.online_focus && (pressed & HidNpadButton_A))) {
                    hub.screen = hub.online_consent ? CATALOG : TERMS;
                    hub.focus = 0;
                } else if (pressed & HidNpadButton_Minus) {
                    if (load_list(&hub.import_files, &hub.import_count, NULL, detail, sizeof(detail))) {
                        hub.screen = IMPORTS;
                        hub.focus = 0;
                    } else
                        notice = (SwitchPickerNotice){"Could not open the import folder", detail};
                } else if (pressed & HidNpadButton_Y) {
                    hub.screen = SETTINGS;
                    hub.focus = 0;
                } else if (pressed & HidNpadButton_X) {
                    search(&hub, &pad, view.language);
                } else if ((pressed & HidNpadButton_A) && hub.count) {
                    hub.screen = DETAILS;
                    hub.focus = 0;
                    snprintf(returned_game, sizeof(returned_game), "%s", hub.games[hub.selected].name);
                    hub.encoding = switch_get_encoding(EUSHULLY_SD_ROOT, returned_game);
                } else if (hub.online_focus && (pressed & (HidNpadButton_AnyDown | HidNpadButton_R))) {
                    hub.online_focus = !hub.count;
                } else if (!hub.online_focus && (pressed & HidNpadButton_AnyUp) && hub.selected < COLUMNS) {
                    hub.online_focus = true;
                    hub.selected = 0;
                } else if (!hub.online_focus && (pressed & (HidNpadButton_AnyLeft | HidNpadButton_AnyRight))) {
                    move_selection(&hub.selected, hub.count, 1, pressed & HidNpadButton_AnyRight);
                } else if (!hub.online_focus && (pressed & (HidNpadButton_L | HidNpadButton_R | HidNpadButton_AnyUp | HidNpadButton_AnyDown))) {
                    move_selection(&hub.selected, hub.count, COLUMNS, pressed & (HidNpadButton_R | HidNpadButton_AnyDown));
                }
            } else if (hub.screen == CONTROLS && (pressed & (HidNpadButton_AnyLeft | HidNpadButton_AnyRight))) {
                hub.binding_delta = (hub.binding_delta + (pressed & HidNpadButton_AnyRight ? 1 : PAD_BUTTONS - 1)) % PAD_BUTTONS;
            } else if (pressed & (HidNpadButton_AnyUp | HidNpadButton_AnyDown | HidNpadButton_L | HidNpadButton_R)) {
                size_t count = hub.screen == DETAILS ? GAME_ACTIONS : hub.screen == CONTROLS ? PAD_ACTIONS :
                    hub.screen == SAVES ? hub.save_count + 3 : hub.screen == IMPORTS ? hub.import_count :
                    hub.screen == PATCHES ? 2 : hub.screen == CATALOG ? ONLINE_GAMES :
                    hub.screen == ONLINE_GAME ? 3 : hub.screen == TERMS ? terms_pages(view.language) :
                    hub.screen == MODIFIERS ? 4 : hub.screen == PRESETS ? hub.preset_count :
                    hub.screen == USAGE ? 5 : hub.screen == DIAGNOSTICS || hub.screen == ABOUT_PAGE ? 2 :
                    hub.screen == LOGS || hub.screen == LICENSES ? hub.document_count :
                    hub.screen == DOCUMENT ? (hub.line_count + DOCUMENT_PAGE - 1) / DOCUMENT_PAGE : SETTINGS_ACTIONS;
                size_t step = hub.screen != TERMS && hub.screen != DOCUMENT &&
                    (pressed & (HidNpadButton_L | HidNpadButton_R)) ? ROWS : 1;
                size_t old_focus = hub.focus;
                move_selection(&hub.focus, count, step, pressed & (HidNpadButton_AnyDown | HidNpadButton_R));
                if (hub.screen == CONTROLS && hub.focus != old_focus)
                    hub.binding_delta = 0;
            } else if (hub.screen == MODIFIERS) {
                if (hub.focus == 0 && (pressed & (HidNpadButton_A | HidNpadButton_X | HidNpadButton_AnyLeft | HidNpadButton_AnyRight))) {
                    int next = pressed & HidNpadButton_X ? 100 :
                        SDL_clamp(hub.modifier_speed + (pressed & HidNpadButton_AnyLeft ? -25 : 25), 50, 800);
                    if (switch_pref_write(EUSHULLY_SD_ROOT, hub.games[hub.selected].name, "speed", next))
                        hub.modifier_speed = next;
                    else
                        notice = (SwitchPickerNotice){"Could not save default speed", NULL};
                } else if ((pressed & HidNpadButton_A) && (hub.focus == 1 || hub.focus == 2)) {
                    int *value = hub.focus == 1 ? &hub.live_enabled : &hub.skip_enabled;
                    if (switch_pref_write(EUSHULLY_SD_ROOT, NULL, hub.focus == 1 ? SWITCH_LIVE_MODIFIER : SWITCH_CTRL_SKIP, !*value))
                        *value = !*value;
                    else
                        notice = (SwitchPickerNotice){"Could not save modifier settings", NULL};
                } else if ((pressed & HidNpadButton_A) && hub.focus == 3) {
                    hub.screen = PRESETS;
                    hub.focus = 0;
                }
            } else if (hub.screen != PRESETS && (pressed & HidNpadButton_A)) {
                if (hub.screen == USAGE) {
                    if (hub.focus == 4) {
                        hub.pending_action = CONFIRM_CACHE;
                        notice = (SwitchPickerNotice){"Clear download cache?", "Incomplete downloads will not resume."};
                    }
                } else if (hub.screen == DIAGNOSTICS) {
                    if (hub.focus == 0) {
                        result = 2;
                        break;
                    }
                    list_documents(&hub, true);
                } else if (hub.screen == ABOUT_PAGE) {
                    if (hub.focus == 0)
                        notice = (SwitchPickerNotice){"Project and source", "github.com/TomorrowX6/EushullyHub"};
                    else
                        list_documents(&hub, false);
                } else if (hub.screen == LOGS || hub.screen == LICENSES) {
                    if (hub.focus < hub.document_count) {
                        bool logs = hub.screen == LOGS;
                        const char *path = hub.documents[hub.focus].path;
                        free(hub.lines);
                        hub.lines = NULL;
                        bool opened;
                        if (logs) {
                            hub.lines = calloc(LOG_LINES, sizeof(*hub.lines));
                            opened = hub.lines != NULL;
                            if (opened)
                                hub.line_count = switch_read_document(path, hub.lines, LOG_LINES, 1);
                        } else {
                            opened = switch_read_license(path, &hub.lines, &hub.line_count, fit_document_text, view.small);
                        }
                        if (opened) {
                            hub.document_selection = hub.focus;
                            hub.document_parent = hub.screen;
                            hub.focus = logs && hub.line_count ? (hub.line_count - 1) / DOCUMENT_PAGE : 0;
                            hub.screen = DOCUMENT;
                        } else
                            notice = (SwitchPickerNotice){"Could not open the document", NULL};
                    }
                } else if (hub.screen == TERMS) {
                    if (hub.focus + 1 == terms_pages(view.language)) {
                        if (switch_pref_write(EUSHULLY_SD_ROOT, NULL, EUSHULLY_ONLINE_TERMS, EUSHULLY_ONLINE_TERMS_VERSION)) {
                            hub.online_consent = 1;
                            hub.screen = CATALOG;
                            hub.focus = 0;
                        } else
                            notice = (SwitchPickerNotice){"Could not save online consent", "Check that the SD card is writable."};
                    }
                } else if (hub.screen == CATALOG) {
                    hub.catalog_selected = hub.focus;
                    hub.screen = ONLINE_GAME;
                    hub.focus = 0;
                } else if (hub.screen == ONLINE_GAME) {
                    if (hub.focus == 0)
                        notice = run_online(&hub, 0, detail, sizeof(detail));
                    else {
                        hub.pending_online = hub.focus;
                        notice = (SwitchPickerNotice){hub.focus == 1 ? "Download the base game?" : "Download and apply this translation?",
                            "Partial downloads are kept on the SD card for resume."};
                    }
                } else if (hub.screen == CONTROLS && hub.binding_delta) {
                    const char *game = hub.controls_parent == DETAILS ? hub.games[hub.selected].name : NULL;
                    SwitchProfile next = hub.profile;
                    switch_profile_bind(&next, hub.focus, switch_profile_candidate(hub.profile, hub.focus, hub.binding_delta));
                    if (switch_profile_save(EUSHULLY_SD_ROOT, game, next)) {
                        hub.profile = next;
                        hub.binding_delta = 0;
                    } else
                        notice = (SwitchPickerNotice){"Could not save controller profile", "Check that the SD card is writable."};
                } else if (hub.screen == IMPORTS) {
                    if (hub.import_count) {
                        progress_ui.phase = -1;
                        const char *source = list_entry(hub.import_files, hub.focus);
                        *detail = 0;
                        if (switch_import_action(source, detail, sizeof(detail), import_progress) < 0)
                            notice = (SwitchPickerNotice){"Import did not finish", detail};
                        else {
                            snprintf(returned_game, sizeof(returned_game), "%.*s", NAME_MAX, detail);
                            *query = 0;
                            rescan(&hub);
                            hub.online_focus = !hub.count;
                            hub.screen = LIBRARY;
                            notice = (SwitchPickerNotice){"Game imported", detail};
                        }
                    }
                } else if (hub.screen == PATCHES) {
                    if (hub.focus == 0 && (hub.patch_status & PATCH_HAS_BACKUP)) {
                        notice = (SwitchPickerNotice){"Restore the original files first", NULL};
                    } else if (hub.focus == 0 && !(hub.patch_status & PATCH_HAS_ZIP)) {
                        snprintf(detail, sizeof(detail), "sdmc:" EUSHULLY_SD_ROOT "/patches/%s/patch.zip", hub.games[hub.selected].name);
                        notice = (SwitchPickerNotice){"Copy a patch ZIP to this location", detail};
                    } else if (hub.focus == 0) {
                        hub.pending_action = PATCH_APPLY;
                        notice = (SwitchPickerNotice){"Apply this patch?", "Overwritten files will be backed up first."};
                    } else if (hub.patch_status & PATCH_HAS_BACKUP) {
                        hub.pending_action = PATCH_RESTORE;
                        notice = (SwitchPickerNotice){"Restore the original files?", "Files added by the patch will be removed."};
                    } else
                        notice = (SwitchPickerNotice){"No original backup is available", NULL};
                } else if (hub.screen == SAVES) {
                    if (hub.focus == 0)
                        notice = run_save_action(&hub, SAVE_EXPORT, detail, sizeof(detail));
                    else if (hub.focus == 1) {
                        hub.pending_action = SAVE_IMPORT;
                        snprintf(detail, sizeof(detail), "sdmc:" EUSHULLY_SAVE_ZIPS "/%s/import.zip", hub.games[hub.selected].name);
                        notice = (SwitchPickerNotice){"Import and overwrite matching saves?", detail};
                    } else if (hub.focus == 2) {
                        hub.pending_action = SAVE_RESTORE;
                        notice = (SwitchPickerNotice){"Replace current saves with the last backup?", "The current saves will become the new backup."};
                    } else {
                        hub.pending_action = SAVE_DELETE;
                        notice = (SwitchPickerNotice){"Delete this save?", list_entry(hub.save_files, hub.focus - 3)};
                    }
                } else if (hub.screen == DETAILS) {
                    const SwitchGame *game = &hub.games[hub.selected];
                    if (hub.focus == PLAY && strlen(game->name) < (size_t)name_cap) {
                        strcpy(name, game->name);
                        *codepage = hub.encoding;
                        result = 1;
                        break;
                    } else if (hub.focus == ENCODING) {
                        if (!change_encoding(game->name, &hub.encoding))
                            notice = (SwitchPickerNotice){"Could not save text encoding", "Check that the SD card is writable."};
                        else
                            hub.library[game->source_index].translation_cached = 0;
                    } else if (hub.focus == GAME_FOLDER) {
                        snprintf(detail, sizeof(detail), "sdmc:" EUSHULLY_GAMES "/%s", game->name);
                        notice = (SwitchPickerNotice){"Game folder", detail};
                    } else if (hub.focus == GAME_SAVES) {
                        if (load_list(&hub.save_files, &hub.save_count, game->name, detail, sizeof(detail))) {
                            hub.screen = SAVES;
                            hub.focus = 0;
                        } else
                            notice = (SwitchPickerNotice){"Could not list saves", detail};
                    } else if (hub.focus == GAME_CONTROLS)
                        open_controls(&hub);
                    else if (hub.focus == GAME_PATCHES) {
                        int status = switch_patch_action(PATCH_STATUS, game->name, detail, sizeof(detail));
                        if (status < 0)
                            notice = (SwitchPickerNotice){"Could not read patch status", detail};
                        else {
                            hub.patch_status = status;
                            hub.focus = 0;
                            hub.screen = PATCHES;
                        }
                    } else if (hub.focus == GAME_MODIFIERS) {
                        char path[PATH_MAX], id[64] = {0};
                        snprintf(path, sizeof(path), EUSHULLY_GAMES "/%s", game->name);
                        switch_modifier_profile(path, id, sizeof(id));
                        hub.presets = switch_presets(id, &hub.preset_count);
                        hub.modifier_speed = switch_modifier_speed(EUSHULLY_SD_ROOT, game->name);
                        hub.live_enabled = switch_modifier_enabled(EUSHULLY_SD_ROOT, SWITCH_LIVE_MODIFIER);
                        hub.skip_enabled = switch_modifier_enabled(EUSHULLY_SD_ROOT, SWITCH_CTRL_SKIP);
                        hub.screen = MODIFIERS;
                        hub.focus = 0;
                    } else if (hub.focus == GAME_UNINSTALL) {
                        int status = switch_patch_action(PATCH_STATUS, game->name, detail, sizeof(detail));
                        if (status < 0)
                            notice = (SwitchPickerNotice){"Could not read patch status", detail};
                        else if (status & PATCH_HAS_BACKUP)
                            notice = (SwitchPickerNotice){"Restore the original files before deleting this game.", NULL};
                        else {
                            hub.pending_action = CONFIRM_UNINSTALL;
                            snprintf(detail, sizeof(detail), switch_tr(view.language, "Delete %s? Saves will be kept."), game->name);
                            notice = (SwitchPickerNotice){"Delete base game", detail};
                        }
                    }
                } else if (hub.screen == SETTINGS) {
                    switch (hub.focus) {
                    case RESCAN:
                        rescan(&hub);
                        notice = (SwitchPickerNotice){hub.read_error ? "Could not scan the library" : "Game library refreshed", NULL};
                        break;
                    case DEFAULT_ENCODING:
                        if (!change_encoding(NULL, &hub.default_encoding))
                            notice = (SwitchPickerNotice){"Could not save text encoding", "Check that the SD card is writable."};
                        else
                            for (size_t i = 0; i < hub.library_count; ++i)
                                hub.library[i].translation_cached = 0;
                        break;
                    case STORAGE:
                        measure_usage(&hub);
                        hub.screen = USAGE;
                        hub.focus = 0;
                        break;
                    case DIAGNOSTIC_SETTINGS:
                        hub.screen = DIAGNOSTICS;
                        hub.focus = 0;
                        break;
                    case ABOUT:
                        hub.screen = ABOUT_PAGE;
                        hub.focus = 0;
                        break;
                    case GLOBAL_CONTROLS:
                        open_controls(&hub);
                        break;
                    case ONLINE_ACCESS:
                        if (!hub.online_consent) {
                            hub.screen = TERMS;
                            hub.focus = 0;
                        } else if (switch_pref_write(EUSHULLY_SD_ROOT, NULL, EUSHULLY_ONLINE_TERMS, 0)) {
                            hub.online_consent = 0;
                            notice = (SwitchPickerNotice){"Online access disabled", "The catalog will not make network requests."};
                        } else
                            notice = (SwitchPickerNotice){"Could not disable online access", "Check that the SD card is writable."};
                        break;
                    case LANGUAGE: {
                        int language = (view.language + 1) % UI_LANGUAGES;
                        if (switch_set_language(EUSHULLY_SD_ROOT, language)) {
                            view.language = hub.language = language;
                            refresh(&hub);
                        }
                        else
                            notice = (SwitchPickerNotice){"Could not save language preference", NULL};
                        break;
                    }
                    case LIBRARY_SORT: {
                        SwitchSort next = (hub.sort + 1) % SWITCH_SORT_COUNT;
                        if (switch_pref_write(EUSHULLY_SD_ROOT, NULL, "library-sort", next)) {
                            hub.sort = next;
                            refresh(&hub);
                        } else
                            notice = (SwitchPickerNotice){"Could not save library sort", NULL};
                        break;
                    }
                    case THEME:
                    case PALETTE: {
                        bool theme = hub.focus == THEME;
                        int *choice = theme ? &hub.theme : &hub.palette;
                        int next = (*choice + 1) % (theme ? SWITCH_THEMES : SWITCH_PALETTES);
                        if (switch_pref_write(EUSHULLY_SD_ROOT, NULL, theme ? "theme" : "palette", next)) {
                            *choice = next;
                            view.colors = switch_colors(hub.theme, hub.palette);
                            ++hub.revision;
                        } else
                            notice = (SwitchPickerNotice){"Could not save appearance settings", NULL};
                        break;
                    }
                    case UPDATE_CHECK:
                        if (hub.online_consent) {
                            hub.pending_action = CONFIRM_UPDATE;
                            notice = (SwitchPickerNotice){"Check for updates", "This sends a request to GitHub."};
                        } else
                            notice = (SwitchPickerNotice){"Check for updates", "Enable online access in Settings first."};
                        break;
                    case DOWNLOAD_CONCURRENCY: {
                        int next = hub.download_concurrency == SWITCH_DOWNLOAD_MAX ?
                            SWITCH_DOWNLOAD_MIN : hub.download_concurrency + 1;
                        if (switch_pref_write(EUSHULLY_SD_ROOT, NULL, "download-concurrency", next))
                            hub.download_concurrency = next;
                        else
                            notice = (SwitchPickerNotice){"Could not save download concurrency", NULL};
                        break;
                    }
                    }
                    if (result)
                        break;
                }
            }
        }
        if (redraw) {
            draw_hub(&view, &hub, notice);
            eushully_switch_video_present(surface);
            redraw = 0;
        } else {
            SDL_Delay(16);
        }
    }
quit_ui:
    for (size_t i = 0; i < ART_CACHE; i++)
        if (view.art[i].texture)
            SDL_DestroyTexture(view.art[i].texture);
    for (size_t i = 0; i < TEXT_CACHE; i++)
        if (view.text_cache[i].texture)
            SDL_DestroyTexture(view.text_cache[i].texture);
    if (view.renderer) SDL_DestroyRenderer(view.renderer);
    if (surface) SDL_FreeSurface(surface);
    if (view.large) TTF_CloseFont(view.large);
    if (view.normal) TTF_CloseFont(view.normal);
    if (view.small) TTF_CloseFont(view.small);
    TTF_Quit();
quit_sdl:
    SDL_Quit();
done:
    free(hub.lines);
    free(hub.documents);
    free(hub.import_files);
    free(hub.save_files);
    free(hub.library);
    free(hub.games);
    return result;
}
