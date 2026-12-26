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
#include "switch_ui.h"
#include "webdav_sync.h"

#include <SDL.h>
#include <SDL_ttf.h>
#include <dirent.h>
#include <stdatomic.h>
#include <stdbool.h>
#include <stdio.h>
#include <stdlib.h>
#include <string.h>
#include <sys/stat.h>
#include <sys/statvfs.h>
#include <switch.h>

enum { COLUMNS = 4, ROWS = 5, ART_CACHE = 32, TEXT_CACHE = 96 };
typedef enum { LIBRARY, DETAILS, SETTINGS, CONTROLS, SAVES, IMPORTS, PATCHES, TERMS, CATALOG, ONLINE_GAME, MODIFIERS,
    PRESETS, USAGE, DIAGNOSTICS, LOGS, ABOUT_PAGE, LICENSES, DOCUMENT, WEBDAV } Screen;
typedef enum { PLAY, GAME_FAVORITE, ENCODING, GAME_FOLDER, GAME_SAVES, GAME_CLOUD_SYNC, GAME_CONTROLS, GAME_PATCHES,
    GAME_MODIFIERS, GAME_UNINSTALL, GAME_ACTIONS } GameAction;
typedef enum { RESCAN, DEFAULT_ENCODING, STORAGE, WEBDAV_SETTINGS, DIAGNOSTIC_SETTINGS, ABOUT, GLOBAL_CONTROLS, ONLINE_ACCESS,
    LANGUAGE, LIBRARY_SORT, THEME, PALETTE, UPDATE_CHECK, DOWNLOAD_CONCURRENCY, SETTINGS_ACTIONS } SettingsAction;
typedef enum { WEBDAV_ENABLE, WEBDAV_AUTO_SYNC, WEBDAV_URL, WEBDAV_USER, WEBDAV_PASS, WEBDAV_REMOTE_DIR,
    WEBDAV_TEST, WEBDAV_ROWS } WebDavRow;
enum { ONLINE_GAMES = sizeof(online_games) / sizeof(*online_games), TERMS_PAGE = 12, LOG_LINES = 1024,
    DOCUMENT_PAGE = 12, DOCUMENT_WIDTH = 1138, MAX_DOCUMENTS = 128, CONFIRM_CACHE = 100, CONFIRM_UNINSTALL, CONFIRM_UPDATE,
    CONFIRM_UNINSTALL_WITHOUT_LINK, CONFIRM_WEBDAV_SYNC };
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
    SDL_Surface *surface;
    SDL_Surface *present_surface;
    SwCanvas canvas;
    TTF_Font *large, *normal, *small, *tiny;
    int language;
    SwitchColors colors;
    bool light_theme;
    unsigned current_accent;
    unsigned target_accent;
    uint8_t *bg_cache;
    bool bg_cache_valid;
    unsigned bg_cache_accent;
    bool bg_cache_light;
    uint8_t *prev_frame;
    bool prev_frame_ready;
    bool trans_active;
    Uint64 trans_start_ms;
    int trans_duration_ms;
    int trans_dir;
    Screen prev_screen;
    size_t prev_grid_page;
    size_t prev_list_page;
    float card_lift[COLUMNS];
    float online_glow;
    float list_focus_y;
    bool list_focus_valid;
    bool notice_was_open;
    Uint64 notice_anim_start_ms;
    uint64_t art_clock;
    uint64_t text_clock;
    bool art_loaded_this_frame;
    bool art_pending;
    struct {
        SDL_Surface *surface;
        unsigned accent;
        bool has_accent;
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
    SwitchFilterTab filter_tab;
    SwitchWebDavConfig webdav;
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
static const char *const filter_tab_names[SWITCH_FILTER_COUNT] = {"All", "Favorites", "Installed"};
static Framebuffer framebuffer;
static Mutex framebuffer_mutex = 0;
static int video_fb_w = SWITCH_VIDEO_WIDTH;
static int video_fb_h = SWITCH_VIDEO_HEIGHT;
static atomic_int video_mode_dirty = 0;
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

static int measure_text_w(TTF_Font *font, const char *str)
{
    int w = 0, h = 0;
    if (!font || !str || !*str)
        return 0;
    TTF_SizeUTF8(font, str, &w, &h);
    return w;
}

static void text_view_centered(View *v, TTF_Font *font, const char *str,
                               int x, int y, int w, int h, unsigned color)
{
    if (!v || !font || !str || !*str)
        return;
    int tw = 0, th = 0;
    TTF_SizeUTF8(font, str, &tw, &th);
    int tx = tw <= w - 4 ? x + (w - tw) / 2 : x + 4;
    int ty = y + (h - th) / 2;
    text_view(v, font, str, tx, ty, w - 4 > 0 ? w - 4 : w, color);
}

static unsigned engine_accent_color(int system, bool light_theme)
{
    if (system == 5)
        return light_theme ? 0x0284C7u : SW_UI_ACCENT_CYAN;
    if (system == 3)
        return light_theme ? 0xD97706u : SW_UI_ACCENT_AMBER;
    return light_theme ? 0xBE185Du : SW_UI_ACCENT_ROSE;
}

static void engine_pill_palette(int system, bool light_theme, unsigned *bg, unsigned *border, unsigned *fg)
{
    if (system == 5) {
        *bg = light_theme ? 0xDFF4FFu : 0x152B3Bu;
        *border = light_theme ? 0x0284C7u : SW_UI_ACCENT_CYAN;
        *fg = light_theme ? 0x0369A1u : 0x8AD8FFu;
    } else if (system == 3) {
        *bg = light_theme ? 0xFEF3C7u : 0x332714u;
        *border = light_theme ? 0xD97706u : SW_UI_ACCENT_AMBER;
        *fg = light_theme ? 0x92400Eu : 0xFFD479u;
    } else {
        *bg = light_theme ? 0xFCE7F3u : 0x34192Bu;
        *border = light_theme ? 0xBE185Du : SW_UI_ACCENT_ROSE;
        *fg = light_theme ? 0x9D174Du : 0xFF9AC2u;
    }
}

static int draw_pill(View *v, int x, int y, int h, TTF_Font *font,
                     unsigned bg, unsigned border, unsigned fg, const char *str)
{
    int tw = measure_text_w(font, str);
    int w = tw + 22;
    if (w < h) w = h;
    int r = h / 2;
    sw_panel_alpha(&v->canvas, x, y, w, h, r, bg, 238u);
    if (border)
        sw_stroke_aa(&v->canvas, x, y, w, h, r, 1, border, 175u);
    text_view_centered(v, font, str, x, y, w, h, fg);
    return w;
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

/* Tactile 3D keycap + label hint in the footer bar (AliceHub picker_hint style). */
static void hint_styled(View *v, const char *button, const char *action, int x, int width, bool primary)
{
    const char *tr_btn = switch_tr(v->language, button);
    const char *tr_act = switch_tr(v->language, action);
    int key_w = measure_text_w(v->tiny, tr_btn);
    int cap_w = key_w > 18 ? key_w + 20 : 36;
    int cap_h = 34;
    int cy = 656;
    int r = cap_h / 2;

    /* 2px tactile bottom rim */
    sw_panel_alpha(&v->canvas, x, cy + 2, cap_w, cap_h, r,
                   v->light_theme ? 0x94A3B8u : 0x05060Au, v->light_theme ? 120u : 185u);
    if (primary) {
        unsigned top = sw_lerp_rgb24(v->current_accent, 0xFFFFFFu, 52u);
        unsigned bot = sw_lerp_rgb24(v->current_accent, SW_UI_PRIMARY, 96u);
        sw_gradient_panel(&v->canvas, x, cy, cap_w, cap_h, r, top, bot, 255u);
        sw_stroke_aa(&v->canvas, x, cy, cap_w, cap_h, r, 1, 0xDCE4FFu, 170u);
        text_view_centered(v, v->tiny, tr_btn, x, cy, cap_w, cap_h,
                           v->light_theme ? 0xFFFFFFu : SW_UI_ON_PRIMARY);
        text_view(v, v->small, tr_act, x + cap_w + 10, cy + 4, width, v->colors.ink);
    } else {
        unsigned top = v->light_theme ? 0xFFFFFFu : 0x2A3248u;
        unsigned bot = v->light_theme ? 0xE5ECF8u : 0x1E2436u;
        unsigned bdr = v->light_theme ? 0xB8C4DCu : 0x4A5676u;
        sw_gradient_panel(&v->canvas, x, cy, cap_w, cap_h, r, top, bot, 255u);
        sw_stroke_aa(&v->canvas, x, cy, cap_w, cap_h, r, 1, bdr, 160u);
        text_view_centered(v, v->tiny, tr_btn, x, cy, cap_w, cap_h, v->colors.ink);
        text_view(v, v->small, tr_act, x + cap_w + 10, cy + 4, width, v->colors.muted);
    }
}

static void hint(View *v, const char *button, const char *action, int x, int width)
{
    hint_styled(v, button, action, x, width, strcmp(button, "A") == 0);
}

static void heading(View *v, const char *title, const char *subtitle)
{
    unsigned accent = v->current_accent;
    sw_panel_alpha(&v->canvas, 64, 128, 4, 18, 2, accent, 255u);
    unsigned sub_col = v->light_theme ? accent : sw_lerp_rgb24(accent, v->colors.ink, 90u);
    label(v, v->small, subtitle, 78, 124, 1138, sub_col);
    label(v, v->large, title, 64, 152, 1152, v->colors.ink);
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

static int find_or_load_artwork(View *v, const SwitchGame *game, unsigned revision)
{
    enum { WIDTH = 252, HEIGHT = 200 };
    int slot = -1;
    int victim = 0;
    uint64_t oldest = UINT64_MAX;
    for (int i = 0; i < ART_CACHE; i++) {
        if (v->art[i].loaded && v->art[i].revision == revision && strcmp(v->art[i].name, game->name) == 0) {
            slot = i;
            break;
        }
        if (!v->art[i].loaded || v->art[i].revision != revision) {
            victim = i;
            oldest = 0;
        } else if (oldest != 0 && v->art[i].stamp < oldest) {
            oldest = v->art[i].stamp;
            victim = i;
        }
    }
    if (slot < 0) {
        /* Keep screen/page transition frames I/O free and bound SD artwork
         * decodes to at most one uncached cover per frame. */
        if (v->art_loaded_this_frame || v->trans_active) {
            v->art_pending = true;
            return -1;
        }
        v->art_loaded_this_frame = true;
        slot = victim;
        if (v->art[slot].surface) {
            SDL_FreeSurface(v->art[slot].surface);
            v->art[slot].surface = NULL;
        }
        v->art[slot].loaded = true;
        v->art[slot].has_accent = false;
        v->art[slot].accent = engine_accent_color(game->system, v->light_theme);
        v->art[slot].revision = revision;
        strcpy(v->art[slot].name, game->name);
        char path[PATH_MAX];
        snprintf(path, sizeof(path), EUSHULLY_GAMES "/%s", game->name);
        SDL_Surface *art = switch_load_artwork(path, EUSHULLY_SD_ROOT "/artwork", game->catalog_id);
        if (art) {
            SwitchCrop crop = switch_artwork_crop(art->w, art->h, WIDTH, HEIGHT);
            SDL_Rect src = {crop.x, crop.y, crop.w, crop.h};
            SDL_Surface *scaled = SDL_CreateRGBSurfaceWithFormat(0, WIDTH, HEIGHT, 32, SDL_PIXELFORMAT_RGBA32);
            if (scaled) {
                SDL_FillRect(scaled, NULL, SDL_MapRGBA(scaled->format, v->colors.surface >> 16,
                    v->colors.surface >> 8, v->colors.surface, 255));
                SDL_Surface *source = art->format->palette ? SDL_ConvertSurfaceFormat(art, SDL_PIXELFORMAT_RGBA32, 0) : art;
                if (source && SDL_BlitScaled(source, &src, scaled, NULL) == 0) {
                    v->art[slot].surface = scaled;
                    v->art[slot].accent = sw_extract_cover_accent_rgba32(
                        (const uint8_t *)scaled->pixels, scaled->w, scaled->h, scaled->pitch,
                        engine_accent_color(game->system, v->light_theme), v->light_theme);
                    v->art[slot].has_accent = true;
                    scaled = NULL;
                }
                if (source && source != art)
                    SDL_FreeSurface(source);
                if (scaled)
                    SDL_FreeSurface(scaled);
            }
            SDL_FreeSurface(art);
        }
    }
    v->art[slot].stamp = ++v->art_clock;
    return slot;
}

static unsigned lookup_game_accent(const View *v, const SwitchGame *game, unsigned revision)
{
    if (!game)
        return v->colors.accent;
    for (int i = 0; i < ART_CACHE; i++) {
        if (v->art[i].loaded && v->art[i].revision == revision &&
            v->art[i].has_accent && strcmp(v->art[i].name, game->name) == 0)
            return v->art[i].accent;
    }
    return engine_accent_color(game->system, v->light_theme);
}

static bool draw_artwork(View *v, const SwitchGame *game, unsigned revision, int x, int y, unsigned *out_accent)
{
    enum { WIDTH = 252, HEIGHT = 200 };
    int slot = find_or_load_artwork(v, game, revision);
    if (slot < 0) {
        if (out_accent)
            *out_accent = engine_accent_color(game->system, v->light_theme);
        return false;
    }
    if (out_accent)
        *out_accent = v->art[slot].accent;
    SDL_Surface *surf = v->art[slot].surface;
    if (!surf || !surf->pixels)
        return false;
    sw_blit_rounded_rgba(&v->canvas, x, y, WIDTH, HEIGHT, 16, (const uint8_t *)surf->pixels, surf->pitch);
    return true;
}

static void draw_library(View *v, const Hub *hub)
{
    bool light = v->light_theme;
    unsigned accent = v->current_accent;
    char subtitle[sizeof(query) + 96];
    const char *sort = switch_tr(v->language, sort_names[hub->sort]);
    if (*query)
        snprintf(subtitle, sizeof(subtitle), switch_tr(v->language, "SEARCH: %s  /  SORT: %s"), query, sort);
    else
        snprintf(subtitle, sizeof(subtitle), switch_tr(v->language, "AGE SYS3 & SYS4  /  SORT: %s"), sort);

    /* Elevated Online Catalog glass banner with smooth lift & luminous rail */
    float og = v->online_glow;
    int lift_b = sw_lerp_i(0, 3, og);
    int by = 118 - lift_b;
    if (og > 0.02f) {
        sw_shadow(&v->canvas, 64, by, 1152, 58, 16, 8, 5, (unsigned)(120.0f * og));
    } else {
        sw_shadow(&v->canvas, 64, by, 1152, 58, 16, 4, 3, light ? 28u : 60u);
    }
    unsigned b_top = light
        ? sw_lerp_rgb24(0xFFFFFFu, sw_lerp_rgb24(0xEEF3FFu, accent, 38u), (unsigned)(og * 255.0f))
        : sw_lerp_rgb24(0x191F30u, sw_lerp_rgb24(0x212B4Au, accent, 42u), (unsigned)(og * 255.0f));
    unsigned b_bot = light
        ? sw_lerp_rgb24(0xF3F6FDu, sw_lerp_rgb24(0xE2EAFFu, accent, 24u), (unsigned)(og * 255.0f))
        : sw_lerp_rgb24(0x141826u, sw_lerp_rgb24(0x18203Au, accent, 22u), (unsigned)(og * 255.0f));
    sw_gradient_panel(&v->canvas, 64, by, 1152, 58, 16, b_top, b_bot, 248u);
    sw_spec_line(&v->canvas, 80, by + 1, 1120, 0xFFFFFFu, light ? 180u : (unsigned)(24.0f + 22.0f * og));
    if (og > 0.05f) {
        sw_panel_alpha(&v->canvas, 69, by + 10, 4, 38, 2,
                       sw_lerp_rgb24(accent, 0xFFFFFFu, light ? 0u : 45u), (unsigned)(255.0f * og));
        sw_stroke_aa(&v->canvas, 64, by, 1152, 58, 16, 2,
                     sw_lerp_rgb24(SW_UI_PRIMARY, accent, 110u), (unsigned)(245.0f * og));
    } else {
        sw_stroke_aa(&v->canvas, 64, by, 1152, 58, 16, 1, v->colors.outline, light ? 180u : 175u);
    }
    label(v, v->normal, "Online catalog", 88, by + 12, 740,
          (!light && hub->online_focus) ? 0xFFFFFFu : v->colors.ink);
    const char *browse_txt = switch_tr(v->language, "Browse the catalog  ›");
    int bw = measure_text_w(v->tiny, browse_txt) + 28;
    int bx = 1216 - 16 - bw;
    unsigned pill_bg = hub->online_focus
        ? (light ? accent : sw_lerp_rgb24(0x1E2948u, accent, 70u))
        : (light ? 0xE8EEFBu : 0x1D253Bu);
    unsigned pill_bdr = hub->online_focus ? accent : v->colors.outline;
    unsigned pill_fg = (hub->online_focus && light) ? 0xFFFFFFu : (light ? accent : (hub->online_focus ? 0xFFFFFFu : accent));
    sw_panel_alpha(&v->canvas, bx, by + 12, bw, 34, 17, pill_bg, 245u);
    sw_stroke_aa(&v->canvas, bx, by + 12, bw, 34, 17, 1, pill_bdr, 185u);
    text_view_centered(v, v->tiny, browse_txt, bx, by + 12, bw, 34, pill_fg);

    /* Section title + filter tabs (All / Favorites / Installed) + right count pill */
    label(v, v->large, "Your games", 64, 184, 240, v->colors.ink);
    int tab_x = 310;
    int tab_y = 192;
    /* ZL/ZR indicator pill */
    sw_panel_alpha(&v->canvas, tab_x, tab_y + 2, 64, 28, 14,
                   light ? 0xE6ECF8u : 0x222A40u, 235u);
    sw_stroke_aa(&v->canvas, tab_x, tab_y + 2, 64, 28, 14, 1, v->colors.outline, 165u);
    text_view_centered(v, v->tiny, "ZL/ZR", tab_x, tab_y + 2, 64, 28, v->colors.muted);
    tab_x += 74;
    for (int t = 0; t < SWITCH_FILTER_COUNT; ++t) {
        const char *tlabel = switch_tr(v->language, filter_tab_names[t]);
        bool active_tab = ((int)hub->filter_tab == t);
        int tw = measure_text_w(v->tiny, tlabel) + 26;
        if (tw < 66) tw = 66;
        if (active_tab) {
            sw_gradient_panel(&v->canvas, tab_x, tab_y, tw, 32, 16,
                              sw_lerp_rgb24(accent, 0xFFFFFFu, light ? 12u : 28u),
                              sw_lerp_rgb24(accent, SW_UI_PRIMARY, 96u), 250u);
            sw_stroke_aa(&v->canvas, tab_x, tab_y, tw, 32, 16, 1, 0xDCE4FFu, 175u);
            text_view_centered(v, v->tiny, tlabel, tab_x, tab_y, tw, 32,
                               light ? 0xFFFFFFu : SW_UI_ON_PRIMARY);
        } else {
            sw_panel_alpha(&v->canvas, tab_x, tab_y, tw, 32, 16, light ? 0xFFFFFFu : 0x1A2033u, 225u);
            sw_stroke_aa(&v->canvas, tab_x, tab_y, tw, 32, 16, 1, v->colors.outline, 155u);
            text_view_centered(v, v->tiny, tlabel, tab_x, tab_y, tw, 32, v->colors.muted);
        }
        tab_x += tw + 10;
    }
    if (tab_x + 120 < 1120)
        text_view(v, v->tiny, subtitle, tab_x + 8, 200, 1110 - (tab_x + 8), v->colors.muted);

    if (!hub->count) {
        unsigned e_top = light ? 0xFFFFFFu : 0x1D2335u;
        unsigned e_bot = light ? 0xEEF2FBu : 0x151926u;
        sw_shadow(&v->canvas, 64, 246, 1152, 330, 22, 8, 5, light ? 36u : 95u);
        sw_gradient_panel(&v->canvas, 64, 246, 1152, 330, 22, e_top, e_bot, 250u);
        sw_spec_line(&v->canvas, 86, 247, 1108, 0xFFFFFFu, light ? 200u : 28u);
        sw_stroke_aa(&v->canvas, 64, 246, 1152, 330, 22, 1, v->colors.outline, 195u);
        /* Icon badge */
        sw_gradient_panel(&v->canvas, 598, 286, 84, 84, 24,
                          light ? 0xEEF2FFu : 0x242D4Bu, light ? 0xDFE6FAu : 0x181F36u, 255u);
        sw_stroke_aa(&v->canvas, 598, 286, 84, 84, 24, 2, accent, 200u);
        text_view_centered(v, v->large, "E", 598, 286, 84, 84, accent);
        const char *empty_title = switch_tr(v->language, hub->read_error ? "Could not read the library." :
                                            hub->filter_tab == SWITCH_FILTER_FAVORITES ? "No favorite games" :
                                            *query ? "No matching games" : "No games to show");
        text_view_centered(v, v->normal, empty_title, 140, 388, 1000, 38, v->colors.ink);
        char guidance[256];
        snprintf(guidance, sizeof(guidance), switch_tr(v->language, "Copy an extracted game folder to %s"), EUSHULLY_GAMES);
        const char *guide_txt = hub->filter_tab == SWITCH_FILTER_FAVORITES
            ? switch_tr(v->language, "Open a game and press Y to add it to Favorites, or press ZL/ZR to switch tabs.")
            : *query ? switch_tr(v->language, "Press X to edit your search or B to clear it.") : guidance;
        sw_panel_alpha(&v->canvas, 240, 444, 800, 48, 16, light ? 0xE6ECF8u : 0x101420u, 245u);
        sw_stroke_aa(&v->canvas, 240, 444, 800, 48, 16, 1, v->colors.outline, 145u);
        text_view_centered(v, v->small, guide_txt, 252, 444, 776, 48, v->colors.muted);
        return;
    }

    char position[64];
    snprintf(position, sizeof(position), switch_tr(v->language, "%zu of %zu"), hub->selected + 1, hub->count);
    int pw = measure_text_w(v->tiny, position) + 26;
    if (pw < 74) pw = 74;
    sw_panel_alpha(&v->canvas, 1216 - pw, 195, pw, 30, 15, light ? 0xFFFFFFu : 0x1A2033u, 235u);
    sw_stroke_aa(&v->canvas, 1216 - pw, 195, pw, 30, 15, 1, v->colors.outline, 175u);
    text_view_centered(v, v->tiny, position, 1216 - pw, 195, pw, 30, v->colors.muted);

    size_t first = hub->selected / COLUMNS * COLUMNS;
    for (size_t i = first; i < hub->count && i < first + COLUMNS; ++i) {
        const SwitchGame *game = &hub->games[i];
        size_t slot = i - first;
        int x = 64 + (int)slot * 292;
        bool active = i == hub->selected && !hub->online_focus;
        float lift_t = v->card_lift[slot];
        int lift_px = sw_lerp_i(0, 10, lift_t);
        int y = 248 - lift_px;

        unsigned card_accent = lookup_game_accent(v, game, hub->revision);
        /* Multi-layer elevation shadow */
        if (lift_t > 0.02f) {
            sw_shadow(&v->canvas, x, y, 276, 330, 22, 12, 8 + lift_px / 2,
                      (unsigned)((light ? 32.0f : 55.0f) + (light ? 55.0f : 145.0f) * lift_t));
            /* Outer luminous halo glow */
            sw_stroke_aa(&v->canvas, x - 3, y - 3, 282, 336, 25, 3, card_accent,
                         (unsigned)((light ? 54.0f : 76.0f) * lift_t));
        } else {
            sw_shadow(&v->canvas, x, y, 276, 330, 22, 5, 4, light ? 26u : 68u);
        }

        unsigned c_top = light
            ? sw_lerp_rgb24(0xFFFFFFu, sw_lerp_rgb24(0xFFFFFFu, card_accent, 22u), (unsigned)(lift_t * 255.0f))
            : sw_lerp_rgb24(0x1B2030u, sw_lerp_rgb24(0x232C4Au, card_accent, 36u), (unsigned)(lift_t * 255.0f));
        unsigned c_bot = light
            ? sw_lerp_rgb24(0xF1F5FCu, sw_lerp_rgb24(0xE8EEFAu, card_accent, 18u), (unsigned)(lift_t * 255.0f))
            : sw_lerp_rgb24(0x141824u, sw_lerp_rgb24(0x181F36u, card_accent, 20u), (unsigned)(lift_t * 255.0f));
        sw_gradient_panel(&v->canvas, x, y, 276, 330, 22, c_top, c_bot, 252u);
        sw_spec_line(&v->canvas, x + 22, y + 1, 232, 0xFFFFFFu,
                     light ? 220u : (unsigned)(26.0f + 40.0f * lift_t));
        if (lift_t > 0.05f) {
            sw_stroke_aa(&v->canvas, x, y, 276, 330, 22, 2,
                         sw_lerp_rgb24(card_accent, 0xFFFFFFu, light ? 0u : 42u),
                         (unsigned)(170.0f + 85.0f * lift_t));
        } else {
            sw_stroke_aa(&v->canvas, x, y, 276, 330, 22, 1, v->colors.outline, light ? 185u : 170u);
        }

        unsigned loaded_accent = card_accent;
        if (!draw_artwork(v, game, hub->revision, x + 12, y + 12, &loaded_accent)) {
            sw_cover_placeholder(&v->canvas, x + 12, y + 12, 252, 200, 16, game->name);
            text_view_centered(v, v->large, game->system == 5 ? "SYS5" : game->system == 4 ? "SYS4" : "SYS3",
                               x + 12, y + 12, 252, 200, 0xFFFFFFu);
        }
        /* Crisp 1px cover rim */
        sw_stroke_aa(&v->canvas, x + 12, y + 12, 252, 200, 16, 1,
                     active ? 0xFFFFFFu : v->colors.outline, active ? (light ? 160u : 52u) : 110u);
        if (game->favorite) {
            sw_panel_alpha(&v->canvas, x + 226, y + 20, 30, 30, 15, 0x141824u, 215u);
            sw_stroke_aa(&v->canvas, x + 226, y + 20, 30, 30, 15, 1, SW_UI_ACCENT_AMBER, 235u);
            text_view_centered(v, v->tiny, "★", x + 226, y + 20, 30, 30, SW_UI_ACCENT_AMBER);
        }

        text_view(v, v->normal, game->display_title ? game->display_title : game->name,
                  x + 16, y + 222, 244, (active && !light) ? 0xFFFFFFu : v->colors.ink);
        if (game->duplicate_title)
            text_view(v, v->tiny, game->name, x + 16, y + 256, 244, v->colors.muted);

        /* Color-coded engine pill + Installed indicator */
        unsigned p_bg, p_bdr, p_fg;
        engine_pill_palette(game->system, light, &p_bg, &p_bdr, &p_fg);
        int pill_y = game->duplicate_title ? y + 286 : y + 278;
        int ew = draw_pill(v, x + 16, pill_y, 26, v->tiny, p_bg, p_bdr, p_fg, system_name(game));
        /* Live green status dot + Installed text */
        int sx = x + 16 + ew + 10;
        if (sx + 16 < x + 260) {
            sw_panel_alpha(&v->canvas, sx, pill_y + 9, 8, 8, 4, SW_UI_ACCENT_GREEN, 235u);
            text_view(v, v->tiny, switch_tr(v->language, "Installed"),
                      sx + 13, pill_y + 3, x + 260 - (sx + 13), v->colors.muted);
        }
    }

    /* Centered page indicator dots (AliceHub style) */
    size_t page_count = (hub->count + COLUMNS - 1) / COLUMNS;
    if (page_count > 1) {
        size_t cur_page = hub->selected / COLUMNS;
        size_t max_dots = page_count > 12 ? 12 : page_count;
        size_t active_dot = page_count <= 12 ? cur_page : (cur_page * (max_dots - 1)) / (page_count - 1);
        int total_w = (int)((max_dots - 1) * 8 + 26 + (max_dots - 1) * 10);
        int dx = (SWITCH_VIDEO_WIDTH - total_w) / 2;
        for (size_t d = 0; d < max_dots; ++d) {
            bool is_cur = (d == active_dot);
            int dw = is_cur ? 26 : 8;
            sw_panel_alpha(&v->canvas, dx, 598, dw, 8, 4,
                           is_cur ? accent : v->colors.outline, is_cur ? 255u : 170u);
            dx += dw + 10;
        }
    }
}

typedef struct {
    char title[NAME_MAX + 32];
    char value[96];
    size_t index;
} ListRowItem;

typedef struct {
    ListRowItem visible[ROWS];
    int visible_count;
    size_t total_count;
    size_t focus;
    bool active;
} ListUi;

static ListUi g_list_ui;

static void list_begin(size_t focus)
{
    memset(g_list_ui.visible, 0, sizeof(g_list_ui.visible));
    g_list_ui.visible_count = 0;
    g_list_ui.total_count = 0;
    g_list_ui.focus = focus;
    g_list_ui.active = true;
}

static void row(View *v, size_t index, size_t focus, const char *title, const char *value)
{
    (void)v;
    if (!g_list_ui.active)
        list_begin(focus);
    if (index + 1 > g_list_ui.total_count)
        g_list_ui.total_count = index + 1;
    if (index / ROWS != focus / ROWS)
        return;
    int slot = (int)(index % ROWS);
    if (slot >= 0 && slot < ROWS) {
        if (title)
            snprintf(g_list_ui.visible[slot].title, sizeof(g_list_ui.visible[slot].title), "%s", title);
        else
            g_list_ui.visible[slot].title[0] = '\0';
        if (value)
            snprintf(g_list_ui.visible[slot].value, sizeof(g_list_ui.visible[slot].value), "%s", value);
        else
            g_list_ui.visible[slot].value[0] = '\0';
        g_list_ui.visible[slot].index = index;
        if (slot + 1 > g_list_ui.visible_count)
            g_list_ui.visible_count = slot + 1;
    }
}

static void list_flush(View *v)
{
    if (!g_list_ui.active)
        return;
    g_list_ui.active = false;
    if (g_list_ui.visible_count <= 0)
        return;

    bool light = v->light_theme;
    unsigned accent = v->current_accent;
    bool has_scroll = g_list_ui.total_count > ROWS;
    int row_w = has_scroll ? 1134 : 1152;
    int active_slot = (int)(g_list_ui.focus % ROWS);
    if (active_slot >= g_list_ui.visible_count)
        active_slot = 0;

    /* Pass 1: Resting glass rows */
    unsigned r_top = light ? 0xFFFFFFu : 0x191F30u;
    unsigned r_bot = light ? 0xF3F6FDu : 0x141826u;
    for (int s = 0; s < g_list_ui.visible_count; ++s) {
        int y = 236 + s * 70;
        sw_gradient_panel(&v->canvas, 64, y, row_w, 60, 15, r_top, r_bot, 240u);
        sw_stroke_aa(&v->canvas, 64, y, row_w, 60, 15, 1, v->colors.outline, light ? 165u : 145u);
    }

    /* Pass 2: Single smoothly gliding elevated focus card */
    int target_fy = 236 + active_slot * 70;
    int fy = v->list_focus_valid ? (int)(v->list_focus_y + 0.5f) : target_fy;
    sw_shadow(&v->canvas, 64, fy, row_w, 60, 15, 8, 4, light ? 36u : 115u);
    unsigned f_top = light ? sw_lerp_rgb24(0xFFFFFFu, accent, 30u) : sw_lerp_rgb24(0x232E52u, accent, 38u);
    unsigned f_bot = light ? sw_lerp_rgb24(0xEDF2FFu, accent, 20u) : sw_lerp_rgb24(0x1B2340u, accent, 20u);
    sw_gradient_panel(&v->canvas, 64, fy, row_w, 60, 15, f_top, f_bot, 252u);
    sw_spec_line(&v->canvas, 80, fy + 1, row_w - 32, 0xFFFFFFu, light ? 210u : 46u);
    sw_panel_alpha(&v->canvas, 69, fy + 11, 4, 38, 2,
                   sw_lerp_rgb24(accent, 0xFFFFFFu, light ? 0u : 45u), 255u);
    sw_stroke_aa(&v->canvas, 64, fy, row_w, 60, 15, 2,
                 sw_lerp_rgb24(accent, SW_UI_PRIMARY, light ? 40u : 120u), 235u);

    /* Pass 3: Crisp titles, right-aligned capsule value badges & focus chevron */
    for (int s = 0; s < g_list_ui.visible_count; ++s) {
        int y = 236 + s * 70;
        bool is_focus = (g_list_ui.visible[s].index == g_list_ui.focus);
        const char *title = g_list_ui.visible[s].title;
        const char *value = g_list_ui.visible[s].value;
        int right_edge = 64 + row_w - (is_focus ? 38 : 20);
        int title_max = row_w - 60;
        if (value[0] != '\0') {
            const char *tr_val = switch_tr(v->language, value);
            int vw = measure_text_w(v->tiny, tr_val);
            int pill_w = vw + 26;
            if (pill_w < 56) pill_w = 56;
            if (pill_w > 340) pill_w = 340;
            int px = right_edge - pill_w;
            unsigned vp_bg = is_focus
                ? (light ? sw_lerp_rgb24(0xFFFFFFu, accent, 28u) : 0x161E36u)
                : (light ? 0xEBF0FAu : 0x1C243Au);
            unsigned vp_bdr = is_focus ? accent : v->colors.outline;
            unsigned vp_fg = is_focus
                ? (light ? accent : 0xFFFFFFu)
                : (light ? v->colors.muted : 0xAFCDFDu);
            sw_panel_alpha(&v->canvas, px, y + 14, pill_w, 32, 16, vp_bg, 238u);
            sw_stroke_aa(&v->canvas, px, y + 14, pill_w, 32, 16, 1, vp_bdr, is_focus ? 220u : 150u);
            text_view_centered(v, v->tiny, tr_val, px, y + 14, pill_w, 32, vp_fg);
            title_max = px - 92 - 16;
            if (title_max < 160) title_max = 160;
        }
        if (title[0] != '\0')
            label(v, v->normal, title, 90, y + 12, title_max,
                  (is_focus && !light) ? 0xFFFFFFu : v->colors.ink);
        if (is_focus)
            text_view(v, v->normal, "›", 64 + row_w - 28, y + 11, 22, accent);
    }

    /* Pass 4: Sleek right-edge scrollbar when multi-page */
    if (has_scroll) {
        size_t total_pages = (g_list_ui.total_count + ROWS - 1) / ROWS;
        size_t cur_page = g_list_ui.focus / ROWS;
        int track_h = 340;
        int thumb_h = (int)(track_h / total_pages);
        if (thumb_h < 34) thumb_h = 34;
        if (thumb_h > track_h) thumb_h = track_h;
        int thumb_y = 236 + (total_pages > 1 ? (int)((cur_page * (size_t)(track_h - thumb_h)) / (total_pages - 1)) : 0);
        sw_panel_alpha(&v->canvas, 1208, 236, 6, track_h, 3,
                       light ? 0xD2DCEDu : 0x1D2335u, 220u);
        sw_panel_alpha(&v->canvas, 1208, thumb_y, 6, thumb_h, 3,
                       sw_lerp_rgb24(accent, SW_UI_PRIMARY, 110u), 245u);
    }
}

static const char *screen_breadcrumb(const Hub *hub)
{
    switch (hub->screen) {
    case DETAILS: return (hub->selected < hub->count)
        ? (hub->games[hub->selected].display_title ? hub->games[hub->selected].display_title : hub->games[hub->selected].name)
        : NULL;
    case SETTINGS: return "Settings";
    case CONTROLS: return "Controller profile";
    case SAVES: return "Save manager";
    case IMPORTS: return "Import local game";
    case PATCHES: return "Patches and translations";
    case TERMS: return "Disclaimer and terms of use";
    case CATALOG: return "Online catalog";
    case ONLINE_GAME: return "Online catalog";
    case MODIFIERS: return "Modifiers";
    case PRESETS: return "Modifier presets";
    case USAGE: return "Storage and cache";
    case WEBDAV: return "WebDAV cloud saves";
    case DIAGNOSTICS: return "Logs and diagnostics";
    case ABOUT_PAGE: return "About EushullyHub";
    case LOGS: return "Logs and diagnostics";
    case LICENSES: return "Open-source licenses";
    case DOCUMENT: return hub->document_parent == LOGS ? "Logs and diagnostics" : "Open-source licenses";
    default: return NULL;
    }
}

static const char *list_entry(const char *name, size_t index)
{
    while (index--)
        name += strlen(name) + 1;
    return name;
}

static void draw_hub_chrome(View *v, const Hub *hub)
{
    bool light = v->light_theme;
    unsigned accent = v->current_accent;
    unsigned bg_top = light ? SW_UI_BG_TOP_LIGHT : SW_UI_BG_TOP_DARK;
    unsigned bg_bot = light ? SW_UI_BG_BOT_LIGHT : SW_UI_BG_BOT_DARK;
    unsigned orb_r = light ? 0x93C5FDu : SW_UI_ACCENT_CYAN;

    /* Layer 0: Cached ambient aurora backdrop */
    if (v->bg_cache) {
        if (!v->bg_cache_valid || v->bg_cache_accent != accent || v->bg_cache_light != light) {
            sw_ambient_bg(v->bg_cache, SWITCH_VIDEO_WIDTH, SWITCH_VIDEO_HEIGHT,
                          SWITCH_VIDEO_WIDTH * 4, bg_top, bg_bot, accent, orb_r, light);
            v->bg_cache_valid = true;
            v->bg_cache_accent = accent;
            v->bg_cache_light = light;
        }
        for (int y = 0; y < SWITCH_VIDEO_HEIGHT; ++y)
            memcpy(v->canvas.pixels + (size_t)y * (size_t)v->canvas.stride,
                   v->bg_cache + (size_t)y * SWITCH_VIDEO_WIDTH * 4u,
                   SWITCH_VIDEO_WIDTH * 4u);
    } else {
        sw_ambient_bg(v->canvas.pixels, v->canvas.w, v->canvas.h, v->canvas.stride,
                      bg_top, bg_bot, accent, orb_r, light);
    }

    /* Layer 1: Frosted top header bar + 2px tri-tone luminous hairline */
    sw_gradient_panel(&v->canvas, 0, 0, SWITCH_VIDEO_WIDTH, 95, 0,
                      light ? 0xFFFFFFu : 0x161B2Bu, light ? 0xF3F6FDu : 0x101420u,
                      light ? 240u : 235u);
    sw_gradient_h_bar(&v->canvas, 0, 95, SWITCH_VIDEO_WIDTH, 2,
                      accent, SW_UI_PRIMARY, SW_UI_ACCENT_CYAN, 255u);

    /* Brand emblem (54x54, shadow + luminous gradient + white specular rim) */
    sw_shadow(&v->canvas, 64, 21, 54, 54, 15, 4, 2, light ? 42u : 95u);
    sw_gradient_panel(&v->canvas, 64, 21, 54, 54, 15,
                      sw_lerp_rgb24(accent, 0xFFFFFFu, light ? 18u : 32u),
                      sw_lerp_rgb24(accent, SW_UI_PRIMARY, 110u), 255u);
    sw_stroke_aa(&v->canvas, 64, 21, 54, 54, 15, 1, 0xFFFFFFu, light ? 160u : 68u);
    text_view_centered(v, v->normal, "E", 64, 21, 54, 54, light ? 0xFFFFFFu : SW_UI_ON_PRIMARY);
    label(v, v->large, "EushullyHub", 134, 20, 320, v->colors.ink);

    /* Navigation breadcrumb when on sub-screens */
    const char *crumb = screen_breadcrumb(hub);
    if (crumb && *crumb) {
        int brand_w = measure_text_w(v->large, "EushullyHub");
        int cx = 134 + brand_w + 20;
        sw_panel_alpha(&v->canvas, cx, 36, 2, 24, 1, v->colors.outline, 210u);
        label(v, v->small, crumb, cx + 16, 36, 980 - (cx + 16), v->colors.muted);
    }

    /* Platform capsule badge right-aligned to x=1216 */
    const char *plat = "Nintendo Switch";
    int plat_w = measure_text_w(v->tiny, plat) + 34;
    if (plat_w < 164) plat_w = 164;
    int px = 1216 - plat_w;
    sw_gradient_panel(&v->canvas, px, 29, plat_w, 38, 19,
                      light ? 0xFFFFFFu : 0x242D4Bu, light ? 0xE9EFFCu : 0x1A223Bu, 245u);
    sw_stroke_aa(&v->canvas, px, 29, plat_w, 38, 19, 1,
                 sw_lerp_rgb24(accent, SW_UI_PRIMARY, 130u), 175u);
    text_view_centered(v, v->tiny, plat, px, 29, plat_w, 38, light ? accent : SW_UI_PRIMARY);

    /* Frosted bottom footer bar + 1px specular top divider */
    sw_spec_line(&v->canvas, 0, 628, SWITCH_VIDEO_WIDTH,
                 light ? v->colors.outline : 0xFFFFFFu, light ? 130u : 28u);
    sw_gradient_panel(&v->canvas, 0, 629, SWITCH_VIDEO_WIDTH, 91, 0,
                      light ? 0xF7F9FFu : 0x131724u, light ? 0xE9EEF9u : 0x0D1018u, 255u);
}

static void draw_hub(View *v, const Hub *hub, SwitchPickerNotice notice, Uint64 now_ms)
{
    draw_hub_chrome(v, hub);
    g_list_ui.active = false;
    if (hub->screen != LIBRARY && hub->screen != TERMS && hub->screen != DOCUMENT)
        list_begin(hub->focus);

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
        row(v, GAME_FAVORITE, hub->focus, "Favorite", game->favorite ? "Favorited ★" : "Off");
        row(v, ENCODING, hub->focus, "Text encoding", encoding_name(hub->encoding));
        row(v, GAME_FOLDER, hub->focus, "Game folder", "SD card");
        row(v, GAME_SAVES, hub->focus, "Save manager", "SD card");
        row(v, GAME_CLOUD_SYNC, hub->focus, "Cloud sync (WebDAV)", hub->webdav.enabled ? "Ready" : "Disabled");
        row(v, GAME_CONTROLS, hub->focus, "Controller profile", "Per game");
        row(v, GAME_PATCHES, hub->focus, "Patches and translations", "SD card");
        row(v, GAME_MODIFIERS, hub->focus, "Modifiers", NULL);
        row(v, GAME_UNINSTALL, hub->focus, "Delete base game", NULL);
        hint(v, "L", "Previous page", 64, 173);
        hint(v, "R", "Next page", 296, 150);
        hint(v, "Y", game->favorite ? "Unfavorite" : "Favorite", 520, 165);
        hint(v, "A", hub->focus == PLAY ? "Start" : (hub->focus == ENCODING || hub->focus == GAME_FAVORITE) ? "Change" : "Open", 900, 142);
        hint(v, "B", "Back", 1094, 116);
        break;
    }
    case SETTINGS: {
        heading(v, "Settings", "GLOBAL  /  EUSHULLYHUB");
        row(v, RESCAN, hub->focus, "Rescan game folders", "SD card");
        row(v, DEFAULT_ENCODING, hub->focus, "Default text encoding", encoding_name(hub->default_encoding));
        row(v, STORAGE, hub->focus, "Storage", "SD card");
        row(v, WEBDAV_SETTINGS, hub->focus, "WebDAV cloud saves", hub->webdav.enabled ? "Enabled" : "Disabled");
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
    case WEBDAV: {
        heading(v, "WebDAV cloud saves", "GLOBAL  /  WEBDAV.INI");
        row(v, WEBDAV_ENABLE, hub->focus, "Enable WebDAV sync", hub->webdav.enabled ? "On" : "Off");
        row(v, WEBDAV_AUTO_SYNC, hub->focus, "Auto-sync on launch and exit", hub->webdav.auto_sync ? "On" : "Off");
        row(v, WEBDAV_URL, hub->focus, "Server URL", hub->webdav.url[0] ? hub->webdav.url : "Not set");
        row(v, WEBDAV_USER, hub->focus, "Username", hub->webdav.username[0] ? hub->webdav.username : "Not set");
        row(v, WEBDAV_PASS, hub->focus, "Password", hub->webdav.password[0] ? "Configured" : "Not set");
        row(v, WEBDAV_REMOTE_DIR, hub->focus, "Remote folder",
            hub->webdav.remote_dir[0] ? hub->webdav.remote_dir : "/EushullyHub/Saves");
        row(v, WEBDAV_TEST, hub->focus, "Test connection", NULL);
        hint(v, "L", "Previous page", 64, 173);
        hint(v, "R", "Next page", 296, 150);
        hint(v, "A", hub->focus == WEBDAV_TEST ? "Test" : "Edit", 900, 142);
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
        row(v, 3, hub->focus, "Cloud sync (WebDAV)", hub->webdav.enabled ? "Ready" : "Disabled");
        const char *name = hub->save_files;
        for (size_t i = 0; i < hub->save_count; ++i) {
            row(v, i + 4, hub->focus, name, "Save file");
            name += strlen(name) + 1;
        }
        hint(v, "L", "Previous page", 64, 173);
        hint(v, "R", "Next page", 296, 150);
        hint(v, "A", hub->focus < 4 ? "Select" : "Delete", 900, 142);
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
            list_flush(v);
            label(v, v->small, "Copy a folder or ZIP to /switch/eushullyhub/imports/", 88, 321, 1100, v->colors.muted);
        } else {
            g_list_ui.total_count = hub->import_count;
            list_flush(v);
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
        sw_shadow(&v->canvas, 64, 218, 1152, 392, 18, 6, 4, v->light_theme ? 28u : 80u);
        sw_gradient_panel(&v->canvas, 64, 218, 1152, 392, 18,
                          v->light_theme ? 0xFFFFFFu : 0x191F30u,
                          v->light_theme ? 0xF1F5FCu : 0x131724u, 245u);
        sw_stroke_aa(&v->canvas, 64, 218, 1152, 392, 18, 1, v->colors.outline, 175u);
        const char *const *lines = terms_lines(v->language);
        size_t first = hub->focus * TERMS_PAGE;
        for (size_t i = first; i < first + TERMS_PAGE && lines[i]; ++i)
            label(v, v->small, lines[i], 88, 232 + (i - first) * 31, 1100, v->colors.ink);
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
        sw_shadow(&v->canvas, 64, 214, 1152, 400, 18, 6, 4, v->light_theme ? 28u : 80u);
        sw_gradient_panel(&v->canvas, 64, 214, 1152, 400, 18,
                          v->light_theme ? 0xFFFFFFu : 0x191F30u,
                          v->light_theme ? 0xF1F5FCu : 0x131724u, 245u);
        sw_stroke_aa(&v->canvas, 64, 214, 1152, 400, 18, 1, v->colors.outline, 175u);
        size_t start = hub->focus * DOCUMENT_PAGE;
        for (size_t i = start; i < start + DOCUMENT_PAGE && i < hub->line_count; i++)
            if (hub->lines[i][0])
                text_view(v, v->small, hub->lines[i], 82, 224 + (i - start) * 31, DOCUMENT_WIDTH - 24, v->colors.ink);
        if (!hub->line_count)
            label(v, v->small, "No readable text", 88, 240, 1100, v->colors.muted);
        hint(v, "L", "Previous page", 64, 173);
        hint(v, "R", "Next page", 296, 150);
        hint(v, "B", "Back", 1094, 116);
        break;
    }
    }
    list_flush(v);
    if (notice.title) {
        SDL_RenderFlush(v->renderer);
        float dt = 1.0f;
        if (now_ms >= v->notice_anim_start_ms) {
            Uint64 elapsed = now_ms - v->notice_anim_start_ms;
            if (elapsed < 190u)
                dt = sw_ease_out_cubic((float)elapsed / 190.0f);
        }
        unsigned scrim_a = (unsigned)(165.0f * dt);
        unsigned card_a = (unsigned)(252.0f * dt);
        int dy = 230 + sw_lerp_i(18, 0, dt);
        bool light = v->light_theme;
        unsigned accent = v->current_accent;
        bool is_confirm = (hub->pending_action || hub->pending_online) != 0;

        sw_dim_rect(&v->canvas, 0, 0, SWITCH_VIDEO_WIDTH, SWITCH_VIDEO_HEIGHT, scrim_a);
        sw_shadow(&v->canvas, 216, dy, 848, 256, 24, 16, 10, (unsigned)(170.0f * dt));
        sw_gradient_panel(&v->canvas, 216, dy, 848, 256, 24,
                          light ? 0xFFFFFFu : 0x1E2538u,
                          light ? 0xEEF2FCu : 0x151A28u, card_a);
        sw_gradient_h_bar(&v->canvas, 240, dy + 1, 800, 2,
                          is_confirm ? SW_UI_WARN : accent, SW_UI_PRIMARY, SW_UI_ACCENT_CYAN, card_a);
        sw_stroke_aa(&v->canvas, 216, dy, 848, 256, 24, 1, v->colors.outline, (unsigned)(225.0f * dt));

        /* Subtle alert/info icon badge */
        unsigned badge_col = is_confirm ? SW_UI_WARN : accent;
        sw_panel_alpha(&v->canvas, 256, dy + 28, 42, 42, 13,
                       light ? sw_lerp_rgb24(0xFFFFFFu, badge_col, 42u) : sw_lerp_rgb24(0x161B2Cu, badge_col, 55u), card_a);
        sw_stroke_aa(&v->canvas, 256, dy + 28, 42, 42, 13, 1, badge_col, (unsigned)(210.0f * dt));
        text_view_centered(v, v->normal, is_confirm ? "!" : "i", 256, dy + 28, 42, 42, badge_col);

        dialog_label(v, v->normal, notice.title, (SDL_Rect){312, dy + 32, 716, 48},
                     is_confirm ? (light ? 0xB45309u : SW_UI_WARN) : v->colors.ink);
        if (notice.detail)
            dialog_label(v, v->small, notice.detail, (SDL_Rect){256, dy + 92, 768, 70}, v->colors.muted);

        /* Primary CTA pill button */
        int btn_y = dy + 178;
        sw_shadow(&v->canvas, 256, btn_y, 184, 46, 23, 6, 3, (unsigned)(95.0f * dt));
        sw_gradient_panel(&v->canvas, 256, btn_y, 184, 46, 23,
                          sw_lerp_rgb24(accent, 0xFFFFFFu, light ? 12u : 48u),
                          sw_lerp_rgb24(accent, SW_UI_PRIMARY, 100u), card_a);
        sw_stroke_aa(&v->canvas, 256, btn_y, 184, 46, 23, 1, 0xDCE4FFu, (unsigned)(170.0f * dt));
        text_view_centered(v, v->small,
                           switch_tr(v->language, is_confirm ? "A   Confirm" : "A   Dismiss"),
                           256, btn_y, 184, 46, light ? 0xFFFFFFu : SW_UI_ON_PRIMARY);
        if (is_confirm) {
            sw_gradient_panel(&v->canvas, 456, btn_y, 168, 46, 23,
                              light ? 0xFFFFFFu : 0x262F46u, light ? 0xE7EDF9u : 0x1B2235u, card_a);
            sw_stroke_aa(&v->canvas, 456, btn_y, 168, 46, 23, 1, v->colors.outline, (unsigned)(195.0f * dt));
            text_view_centered(v, v->small, switch_tr(v->language, "B   Cancel"),
                               456, btn_y, 168, 46, v->colors.ink);
        }
    }
    SDL_RenderPresent(v->renderer);
}

static void query_target_video_size(int *out_w, int *out_h)
{
    if (appletGetOperationMode() == AppletOperationMode_Console) {
        *out_w = 1920;
        *out_h = 1080;
    } else {
        *out_w = SWITCH_VIDEO_WIDTH;
        *out_h = SWITCH_VIDEO_HEIGHT;
    }
}

static int create_framebuffer_locked(int target_w, int target_h)
{
    NWindow *window = nwindowGetDefault();
    if (!window)
        return 0;
    if (framebuffer.has_init)
        framebufferClose(&framebuffer);
    switch_raster_present_reset_letterbox_cache();
    (void)nwindowSetDimensions(window, (u32)target_w, (u32)target_h);
    (void)nwindowSetCrop(window, 0, 0, target_w, target_h);
    if (R_FAILED(framebufferCreate(&framebuffer, window, (u32)target_w, (u32)target_h,
                                   PIXEL_FORMAT_RGBA_8888, 3)) ||
        R_FAILED(framebufferMakeLinear(&framebuffer))) {
        switch_raster_present_reset_letterbox_cache();
        if (framebuffer.has_init)
            framebufferClose(&framebuffer);
        return 0;
    }
    video_fb_w = target_w;
    video_fb_h = target_h;
    return 1;
}

void eushully_switch_video_mark_mode_dirty(void)
{
    atomic_store_explicit(&video_mode_dirty, 1, memory_order_release);
}

void eushully_switch_video_get_size(int *out_w, int *out_h)
{
    mutexLock(&framebuffer_mutex);
    int w = video_fb_w;
    int h = video_fb_h;
    mutexUnlock(&framebuffer_mutex);
    if (out_w) *out_w = w;
    if (out_h) *out_h = h;
}

int eushully_switch_video_sync_mode(void)
{
    int dirty = atomic_exchange_explicit(&video_mode_dirty, 0, memory_order_acq_rel);
    int target_w = SWITCH_VIDEO_WIDTH, target_h = SWITCH_VIDEO_HEIGHT;
    query_target_video_size(&target_w, &target_h);
    mutexLock(&framebuffer_mutex);
    if (!framebuffer.has_init) {
        mutexUnlock(&framebuffer_mutex);
        return 0;
    }
    if (video_fb_w == target_w && video_fb_h == target_h) {
        if (dirty)
            switch_raster_present_reset_letterbox_cache();
        mutexUnlock(&framebuffer_mutex);
        return 0;
    }
    int prev_w = video_fb_w, prev_h = video_fb_h;
    if (!create_framebuffer_locked(target_w, target_h)) {
        (void)create_framebuffer_locked(prev_w, prev_h);
        mutexUnlock(&framebuffer_mutex);
        return 0;
    }
    mutexUnlock(&framebuffer_mutex);
    return 1;
}

SDL_Surface *eushully_switch_video_surface(void)
{
    int target_w = SWITCH_VIDEO_WIDTH, target_h = SWITCH_VIDEO_HEIGHT;
    query_target_video_size(&target_w, &target_h);
    atomic_store_explicit(&video_mode_dirty, 0, memory_order_release);
    mutexLock(&framebuffer_mutex);
    if (!framebuffer.has_init || video_fb_w != target_w || video_fb_h != target_h) {
        if (!create_framebuffer_locked(target_w, target_h)) {
            if ((target_w != SWITCH_VIDEO_WIDTH || target_h != SWITCH_VIDEO_HEIGHT) &&
                create_framebuffer_locked(SWITCH_VIDEO_WIDTH, SWITCH_VIDEO_HEIGHT)) {
                /* Fallback to 720p framebuffer succeeded. */
            } else {
                mutexUnlock(&framebuffer_mutex);
                SDL_SetError("Could not open the Switch framebuffer");
                return NULL;
            }
        }
    }
    mutexUnlock(&framebuffer_mutex);
    return SDL_CreateRGBSurfaceWithFormat(0, SWITCH_VIDEO_WIDTH, SWITCH_VIDEO_HEIGHT,
                                          32, SDL_PIXELFORMAT_RGBA32);
}

void eushully_switch_video_close(void)
{
    mutexLock(&framebuffer_mutex);
    switch_raster_present_reset_letterbox_cache();
    if (framebuffer.has_init) framebufferClose(&framebuffer);
    video_fb_w = SWITCH_VIDEO_WIDTH;
    video_fb_h = SWITCH_VIDEO_HEIGHT;
    mutexUnlock(&framebuffer_mutex);
}

void eushully_switch_video_present(const SDL_Surface *surface)
{
    if (!surface || !surface->pixels)
        return;
    if (surface->w <= 0 || surface->h <= 0 || surface->pitch <= 0)
        return;
    mutexLock(&framebuffer_mutex);
    if (!framebuffer.has_init) {
        mutexUnlock(&framebuffer_mutex);
        return;
    }
    switch_raster_present_reset_letterbox_cache();
    u32 stride = 0;
    uint8_t *pixels = framebufferBegin(&framebuffer, &stride);
    if (!pixels) {
        mutexUnlock(&framebuffer_mutex);
        return;
    }
    if (video_fb_w == surface->w && video_fb_h == surface->h) {
        size_t row_bytes = (size_t)surface->w * sizeof(uint32_t);
        if ((size_t)surface->pitch < row_bytes)
            row_bytes = (size_t)surface->pitch;
        if ((size_t)stride < row_bytes)
            row_bytes = (size_t)stride;
        int rows = SDL_min(surface->h, video_fb_h);
        for (int y = 0; y < rows; y++)
            memcpy(pixels + (size_t)y * stride,
                   (const uint8_t *)surface->pixels + (size_t)y * (size_t)surface->pitch,
                   row_bytes);
    } else if (surface->pitch == surface->w * 4) {
        switch_raster_present_rgba(pixels, video_fb_w, video_fb_h, (int)stride,
                                   (const uint8_t *)surface->pixels, surface->w, surface->h,
                                   0, 0, video_fb_w, video_fb_h, 0, 0, 0);
    } else {
        size_t packed_row = (size_t)surface->w * 4u;
        uint8_t *packed = (uint8_t *)malloc(packed_row * (size_t)surface->h);
        if (packed) {
            for (int y = 0; y < surface->h; y++)
                memcpy(packed + (size_t)y * packed_row,
                       (const uint8_t *)surface->pixels + (size_t)y * (size_t)surface->pitch,
                       packed_row);
            switch_raster_present_rgba(pixels, video_fb_w, video_fb_h, (int)stride,
                                       packed, surface->w, surface->h,
                                       0, 0, video_fb_w, video_fb_h, 0, 0, 0);
            free(packed);
        }
    }
    framebufferEnd(&framebuffer);
    mutexUnlock(&framebuffer_mutex);
}

void eushully_switch_video_present_rgba(const uint8_t *src_pixels, int src_w, int src_h,
                                        int vp_x, int vp_y, int vp_w, int vp_h,
                                        int cursor_visible, int pointer_x, int pointer_y,
                                        const char *hud_text)
{
    if (!src_pixels || src_w <= 0 || src_h <= 0)
        return;
    mutexLock(&framebuffer_mutex);
    if (!framebuffer.has_init) {
        mutexUnlock(&framebuffer_mutex);
        return;
    }
    u32 stride = 0;
    uint8_t *pixels = framebufferBegin(&framebuffer, &stride);
    if (!pixels) {
        mutexUnlock(&framebuffer_mutex);
        return;
    }
    int fb_w = video_fb_w;
    int fb_h = video_fb_h;
    switch_raster_present_rgba(pixels, fb_w, fb_h, (int)stride,
                               src_pixels, src_w, src_h, vp_x, vp_y, vp_w, vp_h,
                               cursor_visible, pointer_x, pointer_y);
    if (hud_text && *hud_text) {
        switch_raster_draw_hud_text(pixels, fb_w, fb_h, (int)stride,
                                    12, 12, hud_text);
        int hud_len = (int)strlen(hud_text);
        if (hud_len > 80) hud_len = 80;
        int hud_w = hud_len * 6 * 2 + 16;
        int hud_h = 7 * 2 + 12;
        if (12 < vp_x || 12 + hud_w > vp_x + vp_w ||
            12 < vp_y || 12 + hud_h > vp_y + vp_h) {
            switch_raster_present_invalidate_letterbox(pixels);
        }
    }
    framebufferEnd(&framebuffer);
    mutexUnlock(&framebuffer_mutex);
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
    hub->count = switch_filter_tab_library(hub->games, hub->count, hub->filter_tab);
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
    for (size_t i = 0; i < hub->library_count; ++i) {
        identify_game(&hub->library[i]);
        hub->library[i].favorite = switch_is_favorite(EUSHULLY_SD_ROOT, hub->library[i].name);
    }
    refresh(hub);
}

static bool toggle_favorite(Hub *hub)
{
    if (!hub || hub->selected >= hub->count)
        return false;
    SwitchGame *game = &hub->games[hub->selected];
    int next = game->favorite ? 0 : 1;
    if (!switch_set_favorite(EUSHULLY_SD_ROOT, game->name, next))
        return false;
    game->favorite = next;
    if (game->source_index < hub->library_count)
        hub->library[game->source_index].favorite = next;
    return true;
}

static bool prompt_text_input(PadState *pad, int language, const char *header,
                              const char *initial, char *out, size_t cap)
{
    SwkbdConfig keyboard;
    if (R_FAILED(swkbdCreate(&keyboard, 0)))
        return false;
    swkbdConfigMakePresetDefault(&keyboard);
    swkbdConfigSetType(&keyboard, SwkbdType_Normal);
    swkbdConfigSetHeaderText(&keyboard, switch_tr(language, header));
    swkbdConfigSetOkButtonText(&keyboard, switch_tr(language, "Confirm"));
    swkbdConfigSetInitialText(&keyboard, initial ? initial : "");
    swkbdConfigSetStringLenMax(&keyboard, cap > 1 ? (u32)(cap - 1) : 1u);
    char value[512] = {0};
    size_t max_in = cap < sizeof(value) ? cap : sizeof(value);
    Result result = swkbdShow(&keyboard, value, max_in);
    swkbdClose(&keyboard);
    padUpdate(pad);
    if (R_SUCCEEDED(result)) {
        snprintf(out, cap, "%s", value);
        return true;
    }
    return false;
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
    const char *name = action == SAVE_DELETE ? list_entry(hub->save_files, hub->focus - 4) : NULL;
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
    if (hub->focus >= hub->save_count + 4)
        hub->focus = hub->save_count + 3;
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
    draw_hub(v, progress_ui.hub, (SwitchPickerNotice){0}, SDL_GetTicks64());
    SDL_RenderFlush(v->renderer);
    bool light = v->light_theme;
    unsigned accent = v->current_accent;
    sw_dim_rect(&v->canvas, 0, 0, SWITCH_VIDEO_WIDTH, SWITCH_VIDEO_HEIGHT, 165u);
    sw_shadow(&v->canvas, 216, 230, 848, 256, 24, 16, 10, 170u);
    sw_gradient_panel(&v->canvas, 216, 230, 848, 256, 24,
                      light ? 0xFFFFFFu : 0x1E2538u,
                      light ? 0xEEF2FCu : 0x151A28u, 252u);
    sw_gradient_h_bar(&v->canvas, 240, 231, 800, 2,
                      accent, SW_UI_PRIMARY, SW_UI_ACCENT_CYAN, 255u);
    sw_stroke_aa(&v->canvas, 216, 230, 848, 256, 24, 1, v->colors.outline, 225u);
    label(v, v->normal, update ? "Checking for updates…" : online ? "Online install" : "Importing local game",
          256, 260, 768, v->colors.ink);
    if (applying_translation) {
        label(v, v->small, online_labels[phase], 256, 318, 768, v->colors.muted);
    } else if (!update) {
        label(v, v->small, detail, 256, 318, 768, v->colors.muted);
        sw_progress_bar(&v->canvas, 256, 366, 768, 14, percent,
                        light ? 0xE2E8F5u : 0x0F1320u,
                        accent, SW_UI_ACCENT_CYAN, v->colors.outline);
    }
    if (!applying_translation) {
        sw_gradient_panel(&v->canvas, 256, 408, 168, 44, 22,
                          light ? 0xFFFFFFu : 0x262F46u, light ? 0xE7EDF9u : 0x1B2235u, 250u);
        sw_stroke_aa(&v->canvas, 256, 408, 168, 44, 22, 1, v->colors.outline, 195u);
        text_view_centered(v, v->small, switch_tr(v->language, online ? "B   Pause" : "B   Cancel"),
                           256, 408, 168, 44, v->colors.ink);
    }
    SDL_RenderPresent(v->renderer);
    eushully_switch_video_present(progress_ui.surface);
    return 0;
}

static int import_progress(int phase, int percent) { return show_progress(phase, percent, false, false); }
static int online_progress(int phase, int percent) { return show_progress(phase, percent, true, false); }
static int update_progress(int phase, int percent) { return show_progress(phase, percent, false, true); }

static SwitchPickerNotice run_webdav_sync(Hub *hub, char *detail, int cap)
{
    progress_ui.phase = -1;
    *detail = 0;
    const SwitchGame *game = &hub->games[hub->selected];
    const char *remote_id = (game->catalog_id && *game->catalog_id) ? game->catalog_id : game->name;
    int rc = switch_webdav_sync_game(EUSHULLY_SD_ROOT, game->name, remote_id, update_progress, detail, cap);
    if (hub->screen == SAVES)
        (void)load_list(&hub->save_files, &hub->save_count, game->name, detail, cap);
    if (rc == -2)
        return (SwitchPickerNotice){"WebDAV sync canceled", NULL};
    if (rc != 0)
        return (SwitchPickerNotice){"WebDAV sync failed", detail[0] ? detail : NULL};
    return (SwitchPickerNotice){"WebDAV sync complete", detail[0] ? detail : NULL};
}

static SwitchPickerNotice run_webdav_test(const Hub *hub, char *detail, int cap)
{
    progress_ui.phase = -1;
    *detail = 0;
    int rc = switch_webdav_test_connection(&hub->webdav, update_progress, detail, cap);
    if (rc == -2)
        return (SwitchPickerNotice){"WebDAV test canceled", NULL};
    if (rc != 0)
        return (SwitchPickerNotice){"WebDAV connection failed", detail[0] ? detail : NULL};
    return (SwitchPickerNotice){"WebDAV connection succeeded", detail[0] ? detail : NULL};
}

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

static int screen_depth(Screen s)
{
    switch (s) {
    case LIBRARY: return 0;
    case DETAILS:
    case SETTINGS:
    case IMPORTS:
    case TERMS:
    case CATALOG: return 1;
    case CONTROLS:
    case SAVES:
    case PATCHES:
    case MODIFIERS:
    case ONLINE_GAME:
    case USAGE:
    case WEBDAV:
    case DIAGNOSTICS:
    case ABOUT_PAGE: return 2;
    case PRESETS:
    case LOGS:
    case LICENSES: return 3;
    case DOCUMENT: return 4;
    default: return 1;
    }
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
    (void)switch_webdav_config_load(EUSHULLY_SD_ROOT, &hub.webdav);
    rescan(&hub);
    SDL_SetMainReady();
    if (SDL_Init(0) < 0)
        goto done;
    if (TTF_Init() < 0)
        goto quit_sdl;
    SDL_Surface *surface = eushully_switch_video_surface();
    SwitchColors init_colors = switch_colors(hub.theme, hub.palette);
    View view = {
        .renderer = surface ? SDL_CreateSoftwareRenderer(surface) : NULL,
        .surface = surface,
        .present_surface = surface ? SDL_CreateRGBSurfaceWithFormat(
            0, SWITCH_VIDEO_WIDTH, SWITCH_VIDEO_HEIGHT, 32, SDL_PIXELFORMAT_RGBA32) : NULL,
        .large = TTF_OpenFont(EUSHULLY_FONTS "/NotoSansCJK-Regular.ttc", 38),
        .normal = TTF_OpenFont(EUSHULLY_FONTS "/NotoSansCJK-Regular.ttc", 25),
        .small = TTF_OpenFont(EUSHULLY_FONTS "/NotoSansCJK-Regular.ttc", 20),
        .tiny = TTF_OpenFont(EUSHULLY_FONTS "/NotoSansCJK-Regular.ttc", 16),
        .language = hub.language,
        .colors = init_colors,
        .light_theme = sw_rgb_is_light(init_colors.background),
        .current_accent = init_colors.accent,
        .target_accent = init_colors.accent,
        .prev_screen = LIBRARY,
        .prev_grid_page = hub.selected / COLUMNS,
        .online_glow = hub.online_focus ? 1.0f : 0.0f,
    };
    if (surface)
        view.canvas = (SwCanvas){ (uint8_t *)surface->pixels, surface->w, surface->h, surface->pitch };
    view.bg_cache = malloc((size_t)SWITCH_VIDEO_WIDTH * SWITCH_VIDEO_HEIGHT * 4u);
    view.prev_frame = surface ? malloc((size_t)surface->pitch * (size_t)surface->h) : NULL;
    if (!view.renderer || !view.large || !view.normal || !view.small || !view.tiny)
        goto quit_ui;
    if (!hub.online_focus && hub.count)
        view.card_lift[hub.selected % COLUMNS] = 1.0f;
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
    Uint64 last_anim_ms = SDL_GetTicks64();
    progress_ui.view = &view;
    progress_ui.surface = surface;
    progress_ui.hub = &hub;
    progress_ui.pad = &pad;
    int redraw = 1;
    while (eushully_switch_main_loop()) {
        if (eushully_switch_video_sync_mode())
            redraw = 1;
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
                    if (ty >= 400 && ty <= 460 && tx >= 250 && tx <= 445)
                        pressed |= HidNpadButton_A;
                    else if ((hub.pending_action || hub.pending_online) &&
                             ty >= 400 && ty <= 460 && tx >= 450 && tx <= 630)
                        pressed |= HidNpadButton_B;
                    else if (tx < 216 || tx > 1064 || ty < 230 || ty > 486)
                        pressed |= HidNpadButton_B;
                } else if (ty >= 634) {
                    if (hub.screen == LIBRARY) {
                        if (tx >= 54 && tx < 300) pressed |= HidNpadButton_Plus;
                        else if (tx >= 415 && tx < 570) pressed |= HidNpadButton_Minus;
                        else if (tx >= 570 && tx < 727) pressed |= HidNpadButton_Y;
                        else if (tx >= 727 && tx < 890) pressed |= HidNpadButton_X;
                        else if (tx >= 890 && tx < 1075 && (hub.online_focus || hub.count)) pressed |= HidNpadButton_A;
                        else if (tx >= 1075) pressed |= HidNpadButton_B;
                    } else if (hub.screen == CONTROLS) {
                        if (tx >= 54 && tx < 340) pressed |= HidNpadButton_AnyRight;
                        else if (tx >= 890 && tx < 1075) pressed |= HidNpadButton_A;
                        else if (tx >= 1075) pressed |= HidNpadButton_B;
                    } else if (hub.screen == MODIFIERS) {
                        if (tx >= 54 && tx < 305) pressed |= HidNpadButton_AnyRight;
                        else if (tx >= 305 && tx < 540) pressed |= HidNpadButton_X;
                        else if (tx >= 890 && tx < 1075) pressed |= HidNpadButton_A;
                        else if (tx >= 1075) pressed |= HidNpadButton_B;
                    } else if (hub.screen == TERMS) {
                        if (tx >= 54 && tx < 275) pressed |= HidNpadButton_L;
                        else if (tx >= 285 && tx < 500) pressed |= HidNpadButton_R;
                        else if (tx >= 845 && tx < 1075) pressed |= HidNpadButton_A;
                        else if (tx >= 1075) pressed |= HidNpadButton_B;
                    } else {
                        if (tx >= 54 && tx < 275) pressed |= HidNpadButton_L;
                        else if (tx >= 285 && tx < 500) pressed |= HidNpadButton_R;
                        else if (tx >= 890 && tx < 1075) pressed |= HidNpadButton_A;
                        else if (tx >= 1075) pressed |= HidNpadButton_B;
                    }
                } else if (hub.screen == LIBRARY) {
                    if (tx >= 64 && tx <= 1216 && ty >= 114 && ty <= 180) {
                        hub.online_focus = true;
                        pressed |= HidNpadButton_A;
                    } else if (ty >= 186 && ty <= 228 && tx >= 384 && tx <= 820) {
                        int tab_x = 384;
                        for (int t = 0; t < SWITCH_FILTER_COUNT; ++t) {
                            const char *tlabel = switch_tr(view.language, filter_tab_names[t]);
                            int tw = measure_text_w(view.tiny, tlabel) + 26;
                            if (tw < 66) tw = 66;
                            if (tx >= tab_x && tx <= tab_x + tw) {
                                if ((int)hub.filter_tab != t) {
                                    hub.filter_tab = (SwitchFilterTab)t;
                                    refresh(&hub);
                                    hub.online_focus = !hub.count;
                                    redraw = 1;
                                }
                                break;
                            }
                            tab_x += tw + 10;
                        }
                    } else if (hub.count && ty >= 236 && ty <= 582) {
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
                } else if (tx >= 64 && tx <= 1216 && ty >= 236 && ty < 236 + ROWS * 70) {
                    int rel = (ty - 236) / 70;
                    int in_row = (ty - 236) % 70;
                    if (rel >= 0 && rel < ROWS && in_row <= 60) {
                        size_t count = hub.screen == DETAILS ? GAME_ACTIONS : hub.screen == CONTROLS ? PAD_ACTIONS :
                            hub.screen == SAVES ? hub.save_count + 4 : hub.screen == IMPORTS ? hub.import_count :
                            hub.screen == PATCHES ? 2 : hub.screen == CATALOG ? ONLINE_GAMES :
                            hub.screen == ONLINE_GAME ? 3 : hub.screen == MODIFIERS ? 4 :
                            hub.screen == PRESETS ? (size_t)(hub.preset_count > 0 ? hub.preset_count : 0) : hub.screen == USAGE ? 5 :
                            hub.screen == WEBDAV ? WEBDAV_ROWS :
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
                    } else if (hub.pending_action == CONFIRM_WEBDAV_SYNC && confirm) {
                        notice = run_webdav_sync(&hub, detail, sizeof(detail));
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
                } else if (hub.screen == USAGE || hub.screen == WEBDAV || hub.screen == DIAGNOSTICS || hub.screen == ABOUT_PAGE) {
                    hub.focus = hub.screen == USAGE ? STORAGE :
                                hub.screen == WEBDAV ? WEBDAV_SETTINGS :
                                hub.screen == DIAGNOSTICS ? DIAGNOSTIC_SETTINGS : ABOUT;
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
                } else if (pressed & (HidNpadButton_ZL | HidNpadButton_ZR)) {
                    int dir = (pressed & HidNpadButton_ZR) ? 1 : -1;
                    hub.filter_tab = (SwitchFilterTab)(((int)hub.filter_tab + dir + SWITCH_FILTER_COUNT) % SWITCH_FILTER_COUNT);
                    refresh(&hub);
                    hub.online_focus = !hub.count;
                } else if ((pressed & HidNpadButton_StickR) && !hub.online_focus && hub.count) {
                    if (!toggle_favorite(&hub))
                        notice = (SwitchPickerNotice){"Could not save favorite", "Check that the SD card is writable."};
                    else if (hub.filter_tab == SWITCH_FILTER_FAVORITES) {
                        refresh_selection(&hub);
                        hub.online_focus = !hub.count;
                    }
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
            } else if (hub.screen == DETAILS && (pressed & HidNpadButton_Y)) {
                if (!toggle_favorite(&hub))
                    notice = (SwitchPickerNotice){"Could not save favorite", "Check that the SD card is writable."};
            } else if (hub.screen == CONTROLS && (pressed & (HidNpadButton_AnyLeft | HidNpadButton_AnyRight))) {
                hub.binding_delta = (hub.binding_delta + (pressed & HidNpadButton_AnyRight ? 1 : PAD_BUTTONS - 1)) % PAD_BUTTONS;
            } else if (pressed & (HidNpadButton_AnyUp | HidNpadButton_AnyDown | HidNpadButton_L | HidNpadButton_R)) {
                size_t count = hub.screen == DETAILS ? GAME_ACTIONS : hub.screen == CONTROLS ? PAD_ACTIONS :
                    hub.screen == SAVES ? hub.save_count + 4 : hub.screen == IMPORTS ? hub.import_count :
                    hub.screen == PATCHES ? 2 : hub.screen == CATALOG ? ONLINE_GAMES :
                    hub.screen == ONLINE_GAME ? 3 : hub.screen == TERMS ? terms_pages(view.language) :
                    hub.screen == MODIFIERS ? 4 : hub.screen == PRESETS ? (size_t)(hub.preset_count > 0 ? hub.preset_count : 0) :
                    hub.screen == USAGE ? 5 : hub.screen == WEBDAV ? WEBDAV_ROWS :
                    hub.screen == DIAGNOSTICS || hub.screen == ABOUT_PAGE ? 2 :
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
                } else if (hub.screen == WEBDAV) {
                    if (hub.focus == WEBDAV_ENABLE) {
                        hub.webdav.enabled = !hub.webdav.enabled;
                        if (!switch_webdav_config_save(EUSHULLY_SD_ROOT, &hub.webdav))
                            notice = (SwitchPickerNotice){"Could not save WebDAV settings", "Check that the SD card is writable."};
                    } else if (hub.focus == WEBDAV_AUTO_SYNC) {
                        hub.webdav.auto_sync = !hub.webdav.auto_sync;
                        if (!switch_webdav_config_save(EUSHULLY_SD_ROOT, &hub.webdav))
                            notice = (SwitchPickerNotice){"Could not save WebDAV settings", "Check that the SD card is writable."};
                    } else if (hub.focus == WEBDAV_URL) {
                        if (prompt_text_input(&pad, view.language, "WebDAV server URL", hub.webdav.url,
                                              hub.webdav.url, sizeof(hub.webdav.url))) {
                            hub.webdav.protocol = switch_sync_protocol_from_url(hub.webdav.url);
                            if (hub.webdav.protocol == SWITCH_SYNC_WEBDAV) {
                                char norm[sizeof(hub.webdav.url)];
                                if (switch_webdav_normalize_url(hub.webdav.url, norm, sizeof(norm)))
                                    snprintf(hub.webdav.url, sizeof(hub.webdav.url), "%s", norm);
                            }
                            if (!switch_webdav_config_save(EUSHULLY_SD_ROOT, &hub.webdav))
                                notice = (SwitchPickerNotice){"Could not save WebDAV settings", "Check that the SD card is writable."};
                        }
                    } else if (hub.focus == WEBDAV_USER) {
                        if (prompt_text_input(&pad, view.language, "WebDAV username", hub.webdav.username,
                                              hub.webdav.username, sizeof(hub.webdav.username))) {
                            if (!switch_webdav_config_save(EUSHULLY_SD_ROOT, &hub.webdav))
                                notice = (SwitchPickerNotice){"Could not save WebDAV settings", "Check that the SD card is writable."};
                        }
                    } else if (hub.focus == WEBDAV_PASS) {
                        if (prompt_text_input(&pad, view.language, "WebDAV password", hub.webdav.password,
                                              hub.webdav.password, sizeof(hub.webdav.password))) {
                            if (!switch_webdav_config_save(EUSHULLY_SD_ROOT, &hub.webdav))
                                notice = (SwitchPickerNotice){"Could not save WebDAV settings", "Check that the SD card is writable."};
                        }
                    } else if (hub.focus == WEBDAV_REMOTE_DIR) {
                        if (prompt_text_input(&pad, view.language, "WebDAV remote folder", hub.webdav.remote_dir,
                                              hub.webdav.remote_dir, sizeof(hub.webdav.remote_dir))) {
                            char norm[sizeof(hub.webdav.remote_dir)];
                            if (switch_webdav_normalize_remote_dir(hub.webdav.remote_dir, norm, sizeof(norm)) && norm[0])
                                snprintf(hub.webdav.remote_dir, sizeof(hub.webdav.remote_dir), "%s", norm);
                            if (!switch_webdav_config_save(EUSHULLY_SD_ROOT, &hub.webdav))
                                notice = (SwitchPickerNotice){"Could not save WebDAV settings", "Check that the SD card is writable."};
                        }
                    } else if (hub.focus == WEBDAV_TEST) {
                        notice = run_webdav_test(&hub, detail, sizeof(detail));
                    }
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
                    } else if (hub.focus == 3) {
                        if (!hub.webdav.enabled || !switch_sync_protocol_supported(hub.webdav.protocol) ||
                            !switch_webdav_validate_url(hub.webdav.url)) {
                            notice = (SwitchPickerNotice){"WebDAV cloud saves", "Configure and enable WebDAV in Settings first."};
                        } else {
                            hub.pending_action = CONFIRM_WEBDAV_SYNC;
                            notice = (SwitchPickerNotice){"Sync saves with WebDAV?", "Conflicts are kept as .conflict backup files."};
                        }
                    } else {
                        hub.pending_action = SAVE_DELETE;
                        notice = (SwitchPickerNotice){"Delete this save?", list_entry(hub.save_files, hub.focus - 4)};
                    }
                } else if (hub.screen == DETAILS) {
                    const SwitchGame *game = &hub.games[hub.selected];
                    if (hub.focus == PLAY && strlen(game->name) < (size_t)name_cap) {
                        strcpy(name, game->name);
                        *codepage = hub.encoding;
                        result = 1;
                        break;
                    } else if (hub.focus == GAME_FAVORITE) {
                        if (!toggle_favorite(&hub))
                            notice = (SwitchPickerNotice){"Could not save favorite", "Check that the SD card is writable."};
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
                    } else if (hub.focus == GAME_CLOUD_SYNC) {
                        if (!hub.webdav.enabled || !switch_sync_protocol_supported(hub.webdav.protocol) ||
                            !switch_webdav_validate_url(hub.webdav.url)) {
                            notice = (SwitchPickerNotice){"WebDAV cloud saves", "Configure and enable WebDAV in Settings first."};
                        } else {
                            hub.pending_action = CONFIRM_WEBDAV_SYNC;
                            notice = (SwitchPickerNotice){"Sync saves with WebDAV?", "Conflicts are kept as .conflict backup files."};
                        }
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
                    case WEBDAV_SETTINGS:
                        (void)switch_webdav_config_load(EUSHULLY_SD_ROOT, &hub.webdav);
                        hub.screen = WEBDAV;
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
                            view.light_theme = sw_rgb_is_light(view.colors.background);
                            view.bg_cache_valid = false;
                            view.target_accent = view.colors.accent;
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
        /* Detect screen push/pop and grid/list page turns BEFORE drawing so prev_frame captures old screen! */
        size_t cur_grid_page = hub.selected / COLUMNS;
        size_t cur_list_page = hub.focus / ROWS;
        if (view.prev_frame_ready && view.prev_frame && view.present_surface) {
            int tdir = 0, tdur = 0;
            if (hub.screen != view.prev_screen) {
                tdir = screen_depth(hub.screen) < screen_depth(view.prev_screen) ? -1 : 1;
                tdur = 210;
            } else if (hub.screen == LIBRARY && cur_grid_page != view.prev_grid_page) {
                tdir = cur_grid_page > view.prev_grid_page ? 1 : -1;
                tdur = 185;
            } else if (hub.screen != LIBRARY && hub.screen != TERMS && hub.screen != DOCUMENT &&
                       cur_list_page != view.prev_list_page) {
                tdir = cur_list_page > view.prev_list_page ? 1 : -1;
                tdur = 170;
            }
            if (tdur > 0) {
                memcpy(view.prev_frame, surface->pixels, (size_t)surface->pitch * (size_t)surface->h);
                view.trans_active = true;
                view.trans_start_ms = now_ms;
                view.trans_duration_ms = tdur;
                view.trans_dir = tdir;
                view.list_focus_valid = false;
                memset(view.card_lift, 0, sizeof(view.card_lift));
                redraw = 1;
            }
        }
        view.prev_screen = hub.screen;
        view.prev_grid_page = cur_grid_page;
        view.prev_list_page = cur_list_page;

        if (notice.title && !view.notice_was_open) {
            view.notice_anim_start_ms = now_ms;
            redraw = 1;
        }
        view.notice_was_open = notice.title != NULL;

        /* Update target accent from focused game's cover art on game-centric screens */
        if ((hub.screen == LIBRARY && !hub.online_focus && hub.count > 0 && hub.selected < hub.count) ||
            ((hub.screen == DETAILS || hub.screen == SAVES || hub.screen == PATCHES ||
              hub.screen == MODIFIERS || hub.screen == PRESETS) && hub.count > 0 && hub.selected < hub.count)) {
            view.target_accent = lookup_game_accent(&view, &hub.games[hub.selected], hub.revision);
        } else {
            view.target_accent = view.colors.accent;
        }

        Uint64 anim_now = SDL_GetTicks64();
        Uint64 dt_ms = anim_now >= last_anim_ms ? (anim_now - last_anim_ms) : 16u;
        if (dt_ms > 100u) dt_ms = 100u;
        last_anim_ms = anim_now;

        bool animating = false;
        if (sw_step_rgb24(&view.current_accent, view.target_accent, dt_ms))
            animating = true;
        if (hub.screen == LIBRARY) {
            if (sw_step_exp_f(&view.online_glow, hub.online_focus ? 1.0f : 0.0f, dt_ms, 38.0f, 0.015f))
                animating = true;
            size_t active_col = (!hub.online_focus && hub.count > 0) ? (hub.selected % COLUMNS) : COLUMNS;
            for (size_t c = 0; c < COLUMNS; ++c) {
                float tgt = (c == active_col) ? 1.0f : 0.0f;
                if (sw_step_exp_f(&view.card_lift[c], tgt, dt_ms, 40.0f, 0.015f))
                    animating = true;
            }
        } else if (hub.screen != TERMS && hub.screen != DOCUMENT) {
            float target_y = (float)(236 + (int)(hub.focus % ROWS) * 70);
            if (!view.list_focus_valid) {
                view.list_focus_y = target_y;
                view.list_focus_valid = true;
            } else if (sw_step_exp_f(&view.list_focus_y, target_y, dt_ms, 34.0f, 0.4f)) {
                animating = true;
            }
        }
        if (notice.title && anim_now >= view.notice_anim_start_ms && (anim_now - view.notice_anim_start_ms) < 190u)
            animating = true;
        if (view.trans_active && anim_now >= view.trans_start_ms + (Uint64)view.trans_duration_ms)
            view.trans_active = false;
        if (view.trans_active)
            animating = true;

        if (redraw || animating || view.art_pending) {
            view.art_loaded_this_frame = view.trans_active;
            view.art_pending = false;
            draw_hub(&view, &hub, notice, anim_now);
            view.prev_frame_ready = true;
            /* Refresh target accent immediately after newly-loaded artwork updates cover accent */
            if (hub.screen == LIBRARY && !hub.online_focus && hub.count > 0 && hub.selected < hub.count) {
                unsigned post_accent = lookup_game_accent(&view, &hub.games[hub.selected], hub.revision);
                if (post_accent != view.target_accent) {
                    view.target_accent = post_accent;
                    animating = true;
                }
            }
            if (view.trans_active && view.prev_frame && view.present_surface) {
                Uint64 comp_ms = SDL_GetTicks64();
                float prog = comp_ms >= view.trans_start_ms
                    ? (float)(comp_ms - view.trans_start_ms) / (float)view.trans_duration_ms
                    : 0.0f;
                if (prog >= 1.0f) {
                    view.trans_active = false;
                    eushully_switch_video_present(surface);
                } else {
                    sw_compose_slide_fade_rgba32(
                        (uint8_t *)view.present_surface->pixels, view.present_surface->pitch,
                        view.prev_frame, (const uint8_t *)surface->pixels, surface->pitch,
                        SWITCH_VIDEO_WIDTH, SWITCH_VIDEO_HEIGHT, 97, 628, prog, view.trans_dir);
                    eushully_switch_video_present(view.present_surface);
                }
            } else {
                eushully_switch_video_present(surface);
            }
            redraw = (animating || view.art_pending) ? 1 : 0;
        } else {
            SDL_Delay(16);
        }
    }
quit_ui:
    free(view.bg_cache);
    free(view.prev_frame);
    if (view.present_surface) SDL_FreeSurface(view.present_surface);
    for (size_t i = 0; i < ART_CACHE; i++)
        if (view.art[i].surface)
            SDL_FreeSurface(view.art[i].surface);
    for (size_t i = 0; i < TEXT_CACHE; i++)
        if (view.text_cache[i].texture)
            SDL_DestroyTexture(view.text_cache[i].texture);
    if (view.renderer) SDL_DestroyRenderer(view.renderer);
    if (surface) SDL_FreeSurface(surface);
    if (view.large) TTF_CloseFont(view.large);
    if (view.normal) TTF_CloseFont(view.normal);
    if (view.small) TTF_CloseFont(view.small);
    if (view.tiny) TTF_CloseFont(view.tiny);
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
