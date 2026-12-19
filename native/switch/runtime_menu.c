#include "runtime_menu.h"
#include "audio_mixer.h"
#include "locale.h"
#include "preferences.h"
#include "switch_host.h"
#include "switch_ui.h"
#include "ome_abi.h"

#include <errno.h>
#include <inttypes.h>
#include <limits.h>
#include <stdio.h>
#include <stdlib.h>
#include <string.h>
#include <sys/stat.h>
#include <time.h>

enum { RESUME, SPEED, SKIP, AUDIO_MIXER, SCREENSHOT, FPS_HUD, REMAP, RETURN_TO_TITLE, EXIT, LIVE, MENU_ROWS };
enum { ITEM_FILTER_MATERIALS = 0, ITEM_FILTER_CONSUMABLES = 1, ITEM_FILTER_EQUIPMENT = 2, ITEM_FILTER_ALL = 3, ITEM_FILTER_COUNT = 4 };
enum {
    SCAN_ACT_NEXT_EXACT = 0,
    SCAN_ACT_INCREASED = 1,
    SCAN_ACT_DECREASED = 2,
    SCAN_ACT_CHANGED = 3,
    SCAN_ACT_UNCHANGED = 4,
    SCAN_ACT_REFRESH = 5,
    SCAN_ACT_FIRST_EXACT = 6,
    SCAN_ACT_RESET = 7,
    SCAN_ACT_COUNT = 8,
};

#define SWITCH_ITEM_JSON_CAP (1024 * 1024)
#define SWITCH_BATCH_CHUNK 16384
#define SWITCH_SCAN_MAX_RESULTS 200
#define SWITCH_MOD_ROWS_PER_PAGE 6

struct SwitchLiveItem {
    int id;
    int64_t stock;
    int64_t cat;
    int64_t aux;
    int64_t aux2;
    int cap;
    uint8_t bucket;
    char name[80];
};

static const char *const options[MENU_ROWS] = {
    "Resume", "Game speed", "Ctrl skip", "Audio mixer", "Take screenshot",
    "FPS overlay", "Remap controller", "Return to title", "Return to library", "Live modifiers",
};
static const char *const audio_bus_names[SWITCH_AUDIO_BUSES] = {
    "Master", "BGM", "SE", "Voice",
};
static const u64 masks[PAD_BUTTONS] = {
    HidNpadButton_A, HidNpadButton_B, HidNpadButton_X, HidNpadButton_Y, HidNpadButton_L, HidNpadButton_R,
    HidNpadButton_ZL, HidNpadButton_ZR, HidNpadButton_StickL, HidNpadButton_StickR, HidNpadButton_Minus,
};
static const char *const filter_names[ITEM_FILTER_COUNT] = {
    "Materials", "Consumables", "Equipment", "All",
};
static const char *const scan_action_names[SCAN_ACT_COUNT] = {
    "Next Exact", "Increased", "Decreased", "Changed", "Unchanged", "Refresh", "First Exact", "Reset",
};

static void free_live_items(SwitchMenu *menu)
{
    free(menu->live_items);
    menu->live_items = NULL;
    menu->live_item_count = 0;
    menu->live_item_cap = 0;
    free(menu->filtered_indices);
    menu->filtered_indices = NULL;
    menu->filtered_count = 0;
    menu->filtered_cap = 0;
    menu->item_used_slots = 0;
}

static void free_scanner_buffers(SwitchMenu *menu)
{
    free(menu->scan_addrs);
    free(menu->scan_vals);
    menu->scan_addrs = NULL;
    menu->scan_vals = NULL;
    menu->scan_shown = 0;
}

u64 switch_bound_button(const SwitchMenu *menu, PadAction action)
{
    return masks[menu->profile.button[action]];
}

void switch_menu_open(SwitchMenu *menu)
{
    menu->page = GAME_MENU;
    menu->focus = 0;
    menu->wait_release = true;
    menu->write_failed = false;
    menu->anim_page = GAME_MENU;
    menu->anim_enter = 0.0f;
    menu->anim_focus_valid = false;
    menu->anim_active = true;
    menu->anim_last_ms = SDL_GetTicks64();
}

bool switch_menu_is_animating(const SwitchMenu *menu)
{
    if (!menu || menu->page == IN_GAME)
        return false;
    if (menu->anim_active || menu->shot_pending)
        return true;
    return menu->toast_msg[0] && SDL_GetTicks64() < menu->toast_until_ms;
}

static void show_toast(SwitchMenu *menu, const char *msg, bool is_error)
{
    snprintf(menu->toast_msg, sizeof(menu->toast_msg), "%s", msg ? msg : "");
    menu->toast_error = is_error;
    menu->toast_until_ms = SDL_GetTicks64() + 2600u;
    menu->anim_active = true;
}

static void poll_screenshot_toast(SwitchMenu *menu)
{
    if (!menu->shot_pending)
        return;
    int res = eushully_poll_screenshot_result();
    if (res > 0) {
        menu->shot_pending = false;
        show_toast(menu, "Screenshot saved", false);
    } else if (res < 0) {
        menu->shot_pending = false;
        show_toast(menu, "Could not save screenshot", true);
    }
}

static void load_audio_mixer(SwitchMenu *menu)
{
    for (int bus = 0; bus < SWITCH_AUDIO_BUSES; ++bus) {
        menu->audio_vol[bus] = switch_get_audio_volume(EUSHULLY_SD_ROOT, bus);
        menu->audio_muted[bus] = switch_get_audio_muted(EUSHULLY_SD_ROOT, bus) != 0;
    }
    menu->audio_loaded = true;
}

static void trigger_screenshot(SwitchMenu *menu)
{
    if (menu->shot_pending)
        return;
    const char *shots_dir = EUSHULLY_SD_ROOT "/screenshots";
    struct stat st;
    if (mkdir(shots_dir, 0755) != 0 && !(errno == EEXIST && stat(shots_dir, &st) == 0 && S_ISDIR(st.st_mode))) {
        show_toast(menu, "Could not save screenshot", true);
        return;
    }
    char safe_game[64];
    size_t slen = 0;
    const char *src = (menu->game && *menu->game) ? menu->game : "game";
    for (const char *p = src; *p && slen + 1 < sizeof(safe_game); ++p) {
        unsigned char c = (unsigned char)*p;
        if (c < 0x20 || c == '/' || c == '\\' || c == ':' || c == '*' || c == '?' || c == '"' || c == '<' || c == '>' || c == '|')
            safe_game[slen++] = '_';
        else
            safe_game[slen++] = (char)c;
    }
    safe_game[slen] = '\0';
    if (!safe_game[0] || strcmp(safe_game, ".") == 0 || strcmp(safe_game, "..") == 0)
        snprintf(safe_game, sizeof(safe_game), "game");

    static unsigned shot_seq = 0;
    ++shot_seq;
    time_t now = time(NULL);
    struct tm tm_buf;
    struct tm *tm_ptr = gmtime_r(&now, &tm_buf);
    char stamp[80];
    if (tm_ptr)
        snprintf(stamp, sizeof(stamp), "%04d%02d%02d_%02d%02d%02d_%02u",
                 tm_ptr->tm_year + 1900, tm_ptr->tm_mon + 1, tm_ptr->tm_mday,
                 tm_ptr->tm_hour, tm_ptr->tm_min, tm_ptr->tm_sec, shot_seq % 100u);
    else
        snprintf(stamp, sizeof(stamp), "%lld_%02u", (long long)now, shot_seq % 100u);

    char path[PATH_MAX];
    int n = snprintf(path, sizeof(path), "%s/%s_%s.png", shots_dir, safe_game, stamp);
    if (n <= 0 || (size_t)n >= sizeof(path) || eushully_request_screenshot(path) != 0) {
        show_toast(menu, "Could not save screenshot", true);
        return;
    }
    menu->shot_pending = true;
    show_toast(menu, "Saving screenshot…", false);
}

static void resume(SwitchMenu *menu)
{
    free_live_items(menu);
    menu->page = IN_GAME;
    menu->wait_release = true;
}

static bool prompt_integer(int language, const char *guide, int64_t initial, bool address, int64_t *result)
{
    char text[40], input[40];
    snprintf(text, sizeof(text), "%" PRId64, initial);
    SwkbdConfig config;
    if (R_FAILED(swkbdCreate(&config, 0)))
        return false;
    swkbdConfigMakePresetDefault(&config);
    swkbdConfigSetGuideText(&config, switch_tr(language, guide));
    swkbdConfigSetOkButtonText(&config, switch_tr(language, "Confirm"));
    swkbdConfigSetInitialText(&config, text);
    swkbdConfigSetStringLenMax(&config, sizeof(input) - 1);
    Result shown = swkbdShow(&config, input, sizeof(input));
    swkbdClose(&config);
    if (R_FAILED(shown))
        return false;
    char *end;
    errno = 0;
    int base = address && input[0] == '0' && (input[1] == 'x' || input[1] == 'X') ? 16 : 10;
    int64_t number = strtoll(input, &end, base);
    if (errno || end == input || *end || (address ? (number < 0 || number > INT_MAX) :
        (number < INT32_MIN || number > INT32_MAX)))
        return false;
    *result = number;
    return true;
}

static bool batch_read_ints(const int *addrs, int count, int64_t *out_vals)
{
    int offset = 0;
    while (offset < count) {
        int chunk = count - offset;
        if (chunk > SWITCH_BATCH_CHUNK)
            chunk = SWITCH_BATCH_CHUNK;
        if (ome_read_global_int_batch(addrs + offset, chunk, out_vals + offset) != chunk)
            return false;
        offset += chunk;
    }
    return true;
}

static bool batch_write_ints(const int *addrs, const int64_t *vals, int count)
{
    int offset = 0;
    while (offset < count) {
        int chunk = count - offset;
        if (chunk > SWITCH_BATCH_CHUNK)
            chunk = SWITCH_BATCH_CHUNK;
        if (ome_write_global_int_batch(addrs + offset, vals + offset, chunk) < 0)
            return false;
        offset += chunk;
    }
    return true;
}

static void resolve_item_spec(SwitchMenu *menu)
{
    if (menu->item_spec_resolved)
        return;
    menu->item_spec_resolved = true;
    const char *id = NULL;
    if (menu->presets && menu->preset_count > 0 && menu->presets[0].id && *menu->presets[0].id)
        id = menu->presets[0].id;
    else if (menu->char_spec && menu->char_spec->id && *menu->char_spec->id)
        id = menu->char_spec->id;
    char probed_id[64] = {0};
    if (!id && menu->game && *menu->game) {
        char path[512];
        int len = snprintf(path, sizeof(path), EUSHULLY_GAMES "/%s", menu->game);
        if (len > 0 && (size_t)len < sizeof(path)) {
            switch_modifier_profile(path, probed_id, (int)sizeof(probed_id));
            if (probed_id[0])
                id = probed_id;
        }
    }
    menu->item_spec = id ? switch_item_spec(id) : NULL;
}

static const SwitchItemBankSpec *current_item_bank(const SwitchMenu *menu)
{
    if (!menu->item_spec || menu->item_spec->bank_count <= 0)
        return NULL;
    int idx = menu->item_bank_index;
    if (idx < 0 || idx >= menu->item_spec->bank_count)
        idx = 0;
    return &menu->item_spec->banks[idx];
}

static bool has_party_tab(const SwitchMenu *menu)
{
    return menu->char_spec && menu->char_spec->character_count > 0;
}

static bool has_items_tab(const SwitchMenu *menu)
{
    return menu->item_spec && menu->item_spec->bank_count > 0;
}

static int available_tabs(const SwitchMenu *menu, SwitchModifierMode out[4])
{
    int n = 0;
    out[n++] = MOD_MODE_PRESETS;
    if (has_party_tab(menu))
        out[n++] = MOD_MODE_PARTY;
    if (has_items_tab(menu))
        out[n++] = MOD_MODE_ITEMS;
    out[n++] = MOD_MODE_SCANNER;
    return n;
}

static bool char_spec_covers_address(const SwitchCharacterSpec *spec, int address)
{
    if (!spec)
        return false;
    for (int i = 0; i < spec->stat_count; ++i) {
        const SwitchCharStat *st = &spec->stats[i];
        if (st->stride <= 0)
            continue;
        int delta = address - st->base_address;
        if (delta % st->stride != 0)
            continue;
        int char_id = delta / st->stride;
        if (char_id >= spec->min_char_id && char_id <= spec->max_char_id)
            return true;
    }
    return false;
}

static int visible_preset_count(const SwitchMenu *menu)
{
    int count = 0;
    for (int i = 0; i < menu->preset_count; ++i) {
        if (!char_spec_covers_address(menu->char_spec, menu->presets[i].address))
            ++count;
    }
    return count;
}

static const SwitchPreset *visible_preset_at(const SwitchMenu *menu, int index)
{
    if (index < 0)
        return NULL;
    int seen = 0;
    for (int i = 0; i < menu->preset_count; ++i) {
        if (!char_spec_covers_address(menu->char_spec, menu->presets[i].address)) {
            if (seen == index)
                return &menu->presets[i];
            ++seen;
        }
    }
    return NULL;
}

static int count_bucket(const SwitchMenu *menu, SwitchItemBucket bucket)
{
    int n = 0;
    for (int i = 0; i < menu->live_item_count; ++i) {
        if ((SwitchItemBucket)menu->live_items[i].bucket == bucket)
            ++n;
    }
    return n;
}

static int item_bulk_row_count(const SwitchMenu *menu, int *out_mat_row, int *out_cons_row)
{
    int mat_row = -1, cons_row = -1;
    int rows = 0;
    if (count_bucket(menu, SWITCH_BUCKET_MATERIAL) > 0)
        mat_row = rows++;
    if (count_bucket(menu, SWITCH_BUCKET_CONSUMABLE) > 0)
        cons_row = rows++;
    if (out_mat_row)
        *out_mat_row = mat_row;
    if (out_cons_row)
        *out_cons_row = cons_row;
    return rows;
}

static int modifier_row_count(const SwitchMenu *menu)
{
    switch (menu->mod_mode) {
    case MOD_MODE_PARTY:
        return has_party_tab(menu) ? menu->char_spec->stat_count : 0;
    case MOD_MODE_ITEMS:
        return item_bulk_row_count(menu, NULL, NULL) + menu->filtered_count;
    case MOD_MODE_SCANNER:
        return 1 + menu->scan_shown;
    case MOD_MODE_PRESETS:
    default:
        return visible_preset_count(menu) + 1;
    }
}

static int modifier_address(const SwitchMenu *menu, int row)
{
    if (menu->mod_mode == MOD_MODE_PARTY && has_party_tab(menu)) {
        int cidx = menu->char_index >= 0 && menu->char_index < menu->char_spec->character_count ? menu->char_index : 0;
        const SwitchCharacter *ch = &menu->char_spec->characters[cidx];
        const SwitchCharStat *st = &menu->char_spec->stats[row];
        return st->base_address + ch->id * st->stride;
    }
    const SwitchPreset *preset = row ? visible_preset_at(menu, row - 1) : NULL;
    return preset ? preset->address : menu->address;
}

static void read_char_level(SwitchMenu *menu)
{
    menu->char_level = 0;
    menu->char_level_known = false;
    if (menu->mod_mode == MOD_MODE_PARTY && has_party_tab(menu) && menu->char_spec->level_base) {
        int cidx = menu->char_index >= 0 && menu->char_index < menu->char_spec->character_count ? menu->char_index : 0;
        const SwitchCharacter *ch = &menu->char_spec->characters[cidx];
        int64_t lv = 0;
        if (ome_read_global_int(menu->char_spec->level_base + ch->id, &lv) == 0 && lv > 0) {
            menu->char_level = lv;
            menu->char_level_known = true;
        }
    }
}

static void read_variable(SwitchMenu *menu)
{
    if (menu->mod_mode != MOD_MODE_PRESETS && menu->mod_mode != MOD_MODE_PARTY)
        return;
    int address = modifier_address(menu, menu->focus);
    menu->value_known = ome_read_global_int(address, &menu->value) == 0;
    menu->status = menu->value_known ? NULL : "Value unavailable at this address";
}

static void write_variable(SwitchMenu *menu, int address, int64_t value)
{
    if (ome_write_global_int(address, value) == 0) {
        int64_t read_back = value;
        menu->value = ome_read_global_int(address, &read_back) == 0 ? read_back : value;
        menu->value_known = true;
        menu->status = "Value updated";
        read_char_level(menu);
    } else
        menu->status = "Could not write this variable";
}

static bool append_live_item(SwitchMenu *menu, const SwitchLiveItem *item)
{
    if (menu->live_item_count >= menu->live_item_cap) {
        int next_cap = menu->live_item_cap ? menu->live_item_cap * 2 : 256;
        SwitchLiveItem *grown = realloc(menu->live_items, (size_t)next_cap * sizeof(*grown));
        if (!grown)
            return false;
        menu->live_items = grown;
        menu->live_item_cap = next_cap;
    }
    menu->live_items[menu->live_item_count++] = *item;
    return true;
}

static void utf8_copy_safe(char *dst, size_t dst_cap, const char *src)
{
    if (!dst || dst_cap == 0)
        return;
    if (!src) {
        dst[0] = '\0';
        return;
    }
    size_t out = 0;
    const unsigned char *p = (const unsigned char *)src;
    while (*p && out + 1 < dst_cap) {
        size_t seq = 1;
        if ((*p & 0xE0) == 0xC0) seq = 2;
        else if ((*p & 0xF0) == 0xE0) seq = 3;
        else if ((*p & 0xF8) == 0xF0) seq = 4;
        size_t avail = 1;
        while (avail < seq && p[avail])
            ++avail;
        if (avail < seq || out + seq >= dst_cap)
            break;
        for (size_t k = 0; k < seq; ++k)
            dst[out++] = (char)p[k];
        p += seq;
    }
    dst[out] = '\0';
}

static int hex_val(char c)
{
    if (c >= '0' && c <= '9') return c - '0';
    if (c >= 'a' && c <= 'f') return c - 'a' + 10;
    if (c >= 'A' && c <= 'F') return c - 'A' + 10;
    return -1;
}

static void append_utf8_cp(char *dst, size_t dst_cap, size_t *out, uint32_t cp)
{
    if (cp < 0x20)
        cp = ' ';
    if (cp < 0x80) {
        if (*out + 1 < dst_cap) dst[(*out)++] = (char)cp;
    } else if (cp < 0x800) {
        if (*out + 2 < dst_cap) {
            dst[(*out)++] = (char)(0xC0 | (cp >> 6));
            dst[(*out)++] = (char)(0x80 | (cp & 0x3F));
        }
    } else if (cp < 0x10000) {
        if (*out + 3 < dst_cap) {
            dst[(*out)++] = (char)(0xE0 | (cp >> 12));
            dst[(*out)++] = (char)(0x80 | ((cp >> 6) & 0x3F));
            dst[(*out)++] = (char)(0x80 | (cp & 0x3F));
        }
    } else if (cp <= 0x10FFFF) {
        if (*out + 4 < dst_cap) {
            dst[(*out)++] = (char)(0xF0 | (cp >> 18));
            dst[(*out)++] = (char)(0x80 | ((cp >> 12) & 0x3F));
            dst[(*out)++] = (char)(0x80 | ((cp >> 6) & 0x3F));
            dst[(*out)++] = (char)(0x80 | (cp & 0x3F));
        }
    }
}

static const char *skip_ws(const char *p)
{
    while (*p == ' ' || *p == '\t' || *p == '\n' || *p == '\r')
        ++p;
    return p;
}

static bool parse_json_int64(const char **pp, int64_t *out)
{
    const char *p = skip_ws(*pp);
    char *end = NULL;
    errno = 0;
    long long v = strtoll(p, &end, 10);
    if (errno || end == p)
        return false;
    *out = (int64_t)v;
    *pp = end;
    return true;
}

static bool parse_json_string(const char **pp, char *dst, size_t dst_cap)
{
    if (!pp || !*pp || !dst || dst_cap == 0)
        return false;
    const char *p = skip_ws(*pp);
    if (*p != '"')
        return false;
    ++p;
    size_t out = 0;
    while (*p && *p != '"') {
        if (*p == '\\') {
            ++p;
            if (!*p)
                return false;
            switch (*p) {
            case '"': append_utf8_cp(dst, dst_cap, &out, '"'); ++p; break;
            case '\\': append_utf8_cp(dst, dst_cap, &out, '\\'); ++p; break;
            case '/': append_utf8_cp(dst, dst_cap, &out, '/'); ++p; break;
            case 'b': case 'f': case 'n': case 'r': case 't':
                append_utf8_cp(dst, dst_cap, &out, ' ');
                ++p;
                break;
            case 'u': {
                if (!p[1] || !p[2] || !p[3] || !p[4])
                    return false;
                int h0 = hex_val(p[1]), h1 = hex_val(p[2]), h2 = hex_val(p[3]), h3 = hex_val(p[4]);
                if (h0 < 0 || h1 < 0 || h2 < 0 || h3 < 0)
                    return false;
                uint32_t cp = (uint32_t)((h0 << 12) | (h1 << 8) | (h2 << 4) | h3);
                p += 5;
                if (cp >= 0xD800 && cp <= 0xDBFF && p[0] == '\\' && p[1] == 'u') {
                    if (p[2] && p[3] && p[4] && p[5]) {
                        int l0 = hex_val(p[2]), l1 = hex_val(p[3]), l2 = hex_val(p[4]), l3 = hex_val(p[5]);
                        if (l0 >= 0 && l1 >= 0 && l2 >= 0 && l3 >= 0) {
                            uint32_t low = (uint32_t)((l0 << 12) | (l1 << 8) | (l2 << 4) | l3);
                            if (low >= 0xDC00 && low <= 0xDFFF) {
                                cp = 0x10000u + (((cp - 0xD800u) << 10) | (low - 0xDC00u));
                                p += 6;
                            }
                        }
                    }
                }
                append_utf8_cp(dst, dst_cap, &out, cp);
                break;
            }
            default:
                append_utf8_cp(dst, dst_cap, &out, (unsigned char)*p);
                ++p;
                break;
            }
        } else {
            unsigned char b = (unsigned char)*p;
            size_t seq = 1;
            if ((b & 0xE0) == 0xC0) seq = 2;
            else if ((b & 0xF0) == 0xE0) seq = 3;
            else if ((b & 0xF8) == 0xF0) seq = 4;
            bool full = true;
            for (size_t k = 1; k < seq; ++k) {
                if (!p[k] || p[k] == '"') {
                    full = false;
                    break;
                }
            }
            if (!full)
                seq = 1;
            if (out + seq < dst_cap) {
                for (size_t k = 0; k < seq; ++k)
                    dst[out++] = p[k];
            }
            p += seq;
        }
    }
    if (*p != '"')
        return false;
    dst[out] = '\0';
    *pp = p + 1;
    return true;
}

static bool parse_items_json(SwitchMenu *menu, const SwitchItemBankSpec *bank, const char *json)
{
    const char *p = skip_ws(json);
    if (*p != '[')
        return false;
    ++p;
    for (;;) {
        p = skip_ws(p);
        if (*p == ']')
            return true;
        if (*p != '[')
            return false;
        ++p;
        SwitchLiveItem item;
        memset(&item, 0, sizeof(item));
        int64_t id64 = 0;
        if (!parse_json_int64(&p, &id64)) return false;
        p = skip_ws(p); if (*p != ',') return false; ++p;
        if (!parse_json_string(&p, item.name, sizeof(item.name))) return false;
        p = skip_ws(p); if (*p != ',') return false; ++p;
        if (!parse_json_int64(&p, &item.cat)) return false;
        p = skip_ws(p); if (*p != ',') return false; ++p;
        if (!parse_json_int64(&p, &item.aux)) return false;
        p = skip_ws(p); if (*p != ',') return false; ++p;
        if (!parse_json_int64(&p, &item.aux2)) return false;
        p = skip_ws(p); if (*p != ',') return false; ++p;
        if (!parse_json_int64(&p, &item.stock)) return false;
        p = skip_ws(p); if (*p != ']') return false; ++p;

        item.id = (int)id64;
        SwitchItemBucket bucket = switch_item_classify(bank, item.id, item.cat, item.aux, item.aux2);
        if (bucket != SWITCH_BUCKET_EXCLUDE) {
            item.bucket = (uint8_t)bucket;
            item.cap = switch_item_cap(bank, item.id, item.cat, item.aux, item.aux2);
            if (!append_live_item(menu, &item))
                return false;
        }

        p = skip_ws(p);
        if (*p == ',') {
            ++p;
            continue;
        }
        if (*p == ']')
            return true;
        return false;
    }
}

static void rebuild_filtered_items(SwitchMenu *menu, bool auto_pick_filter)
{
    if (auto_pick_filter) {
        if (count_bucket(menu, SWITCH_BUCKET_MATERIAL) > 0)
            menu->item_filter = ITEM_FILTER_MATERIALS;
        else if (count_bucket(menu, SWITCH_BUCKET_CONSUMABLE) > 0)
            menu->item_filter = ITEM_FILTER_CONSUMABLES;
        else
            menu->item_filter = ITEM_FILTER_ALL;
    }
    menu->filtered_count = 0;
    if (menu->live_item_count <= 0)
        return;
    if (menu->filtered_cap < menu->live_item_count) {
        int *grown = realloc(menu->filtered_indices, (size_t)menu->live_item_count * sizeof(*grown));
        if (!grown)
            return;
        menu->filtered_indices = grown;
        menu->filtered_cap = menu->live_item_count;
    }
    for (int i = 0; i < menu->live_item_count; ++i) {
        SwitchItemBucket b = (SwitchItemBucket)menu->live_items[i].bucket;
        bool match = false;
        switch (menu->item_filter) {
        case ITEM_FILTER_MATERIALS: match = (b == SWITCH_BUCKET_MATERIAL); break;
        case ITEM_FILTER_CONSUMABLES: match = (b == SWITCH_BUCKET_CONSUMABLE); break;
        case ITEM_FILTER_EQUIPMENT: match = (b == SWITCH_BUCKET_EQUIPMENT); break;
        case ITEM_FILTER_ALL:
        default:
            match = (b != SWITCH_BUCKET_EXCLUDE);
            break;
        }
        if (match)
            menu->filtered_indices[menu->filtered_count++] = i;
    }
    int total = modifier_row_count(menu);
    if (total <= 0)
        menu->focus = 0;
    else if (menu->focus >= total)
        menu->focus = total - 1;
}

static int resolve_faction(const SwitchItemBankSpec *bank)
{
    if (bank->faction_addr >= 0) {
        int64_t val = 0;
        if (ome_read_global_int(bank->faction_addr, &val) == 0 && val >= 1 && val <= 64)
            return (int)val;
    }
    return bank->default_faction;
}

static bool load_item_bank(SwitchMenu *menu, bool auto_pick_filter)
{
    free_live_items(menu);
    const SwitchItemBankSpec *bank = current_item_bank(menu);
    if (!bank)
        return false;
    menu->item_faction = resolve_faction(bank);

    if (bank->storage_mode == SWITCH_ITEM_RESOURCES_7) {
        int n = bank->fixed_count;
        if (n <= 0)
            return true;
        int *addrs = malloc((size_t)n * sizeof(*addrs));
        int64_t *vals = malloc((size_t)n * sizeof(*vals));
        if (!addrs || !vals) {
            free(addrs);
            free(vals);
            menu->status = "Out of memory";
            return false;
        }
        int base = bank->stock_base + menu->item_faction * bank->faction_stride;
        for (int i = 0; i < n; ++i)
            addrs[i] = base + bank->fixed_entries[i].id;
        bool ok = batch_read_ints(addrs, n, vals);
        if (ok) {
            for (int i = 0; i < n; ++i) {
                SwitchLiveItem item;
                memset(&item, 0, sizeof(item));
                item.id = bank->fixed_entries[i].id;
                item.stock = vals[i];
                item.cap = bank->stock_cap;
                item.bucket = SWITCH_BUCKET_MATERIAL;
                const char *nm = menu->language == UI_JA ? bank->fixed_entries[i].ja
                               : menu->language == UI_ZH ? bank->fixed_entries[i].zh
                               : bank->fixed_entries[i].en;
                utf8_copy_safe(item.name, sizeof(item.name), nm);
                if (!append_live_item(menu, &item)) {
                    ok = false;
                    break;
                }
            }
        }
        free(addrs);
        free(vals);
        if (!ok) {
            menu->status = "Could not load items";
            return false;
        }
        rebuild_filtered_items(menu, auto_pick_filter);
        return true;
    }

    int effective_stock_base = -1;
    if (bank->storage_mode == SWITCH_ITEM_DIRECT_1D)
        effective_stock_base = bank->stock_base;
    else if (bank->storage_mode == SWITCH_ITEM_FACTION_2D || bank->storage_mode == SWITCH_ITEM_CARD_DECK_UNLOCK)
        effective_stock_base = bank->stock_base + menu->item_faction * bank->faction_stride;

    char *json = malloc(SWITCH_ITEM_JSON_CAP);
    if (!json) {
        menu->status = "Out of memory";
        return false;
    }
    json[0] = '\0';
    int written = ome_query_items_json(
        bank->name_base, bank->name_stride, bank->name_offset,
        effective_stock_base, bank->cat_base, bank->aux_base, bank->aux2_base,
        bank->min_id, bank->max_id, json, SWITCH_ITEM_JSON_CAP
    );
    bool ok = false;
    if (written >= 0 && written < SWITCH_ITEM_JSON_CAP) {
        json[written] = '\0';
        ok = parse_items_json(menu, bank, json);
    }
    free(json);
    if (!ok) {
        free_live_items(menu);
        menu->status = "Could not load items";
        return false;
    }

    if (bank->storage_mode == SWITCH_ITEM_SLOT_WAREHOUSE && bank->slot_count > 0) {
        int sc = bank->slot_count;
        int *addrs = malloc((size_t)sc * sizeof(*addrs));
        int64_t *vals = malloc((size_t)sc * sizeof(*vals));
        if (!addrs || !vals) {
            free(addrs);
            free(vals);
            free_live_items(menu);
            menu->status = "Out of memory";
            return false;
        }
        for (int s = 0; s < sc; ++s)
            addrs[s] = bank->stock_base + s;
        ok = batch_read_ints(addrs, sc, vals);
        if (ok) {
            int used = 0;
            for (int i = 0; i < menu->live_item_count; ++i)
                menu->live_items[i].stock = 0;
            for (int s = 0; s < sc; ++s) {
                if (vals[s] > 0) {
                    ++used;
                    int wid = (int)vals[s];
                    for (int i = 0; i < menu->live_item_count; ++i) {
                        if (menu->live_items[i].id == wid) {
                            menu->live_items[i].stock++;
                            break;
                        }
                    }
                }
            }
            menu->item_used_slots = used;
        }
        free(addrs);
        free(vals);
        if (!ok) {
            free_live_items(menu);
            menu->status = "Could not load items";
            return false;
        }
    }

    rebuild_filtered_items(menu, auto_pick_filter);
    return true;
}

static int64_t read_default_durability(const SwitchItemBankSpec *bank, int item_id)
{
    if (bank->default_dur_base < 0)
        return 0;
    int64_t dur = 0;
    if (ome_read_global_int(bank->default_dur_base + item_id * bank->name_stride + 5, &dur) == 0 && dur > 0)
        return dur;
    if (ome_read_global_int(bank->default_dur_base + item_id * bank->name_stride + bank->name_offset, &dur) == 0 && dur > 0)
        return dur;
    return 0;
}

static bool write_single_item(SwitchMenu *menu, const SwitchItemBankSpec *bank, const SwitchLiveItem *item, int64_t target)
{
    int64_t clamped = target < 0 ? 0 : (target > item->cap ? item->cap : target);
    if (bank->storage_mode == SWITCH_ITEM_DIRECT_1D ||
        bank->storage_mode == SWITCH_ITEM_FACTION_2D ||
        bank->storage_mode == SWITCH_ITEM_RESOURCES_7) {
        int base = bank->storage_mode == SWITCH_ITEM_DIRECT_1D
            ? bank->stock_base
            : bank->stock_base + menu->item_faction * bank->faction_stride;
        int addrs[3];
        int64_t vals[3];
        int n = 0;
        addrs[n] = base + item->id; vals[n++] = clamped;
        if (clamped > 0) {
            if (bank->obtained_base >= 0) { addrs[n] = bank->obtained_base + item->id; vals[n++] = 1; }
            if (bank->book_base >= 0) { addrs[n] = bank->book_base + item->id; vals[n++] = 1; }
        }
        return batch_write_ints(addrs, vals, n);
    }

    if (bank->storage_mode == SWITCH_ITEM_CARD_DECK_UNLOCK) {
        int base = bank->stock_base + menu->item_faction * bank->faction_stride;
        int64_t unlock_val = clamped > 0 ? 1 : 0;
        int addrs[2];
        int64_t vals[2];
        int n = 0;
        addrs[n] = base + item->id; vals[n++] = unlock_val;
        if (unlock_val > 0 && bank->deck_slot_count > 0) {
            int deck_base = (item->cat == 2 || item->cat == 7) ? bank->weapon_deck_base : bank->action_deck_base;
            if (deck_base >= 0) {
                int dc = bank->deck_slot_count;
                int *daddrs = malloc((size_t)dc * sizeof(*daddrs));
                int64_t *dvals = malloc((size_t)dc * sizeof(*dvals));
                if (daddrs && dvals) {
                    for (int i = 0; i < dc; ++i)
                        daddrs[i] = deck_base + i;
                    if (batch_read_ints(daddrs, dc, dvals)) {
                        bool exists = false;
                        int empty_idx = -1;
                        for (int i = 0; i < dc; ++i) {
                            if (dvals[i] == item->id) { exists = true; break; }
                            if (dvals[i] == 0 && empty_idx < 0) empty_idx = i;
                        }
                        if (!exists && empty_idx >= 0) {
                            addrs[n] = deck_base + empty_idx;
                            vals[n++] = item->id;
                        }
                    }
                }
                free(daddrs);
                free(dvals);
            }
        }
        return batch_write_ints(addrs, vals, n);
    }

    if (bank->storage_mode == SWITCH_ITEM_SLOT_WAREHOUSE && bank->slot_count > 0) {
        int sc = bank->slot_count;
        int *slot_addrs = malloc((size_t)sc * sizeof(*slot_addrs));
        int64_t *slot_vals = malloc((size_t)sc * sizeof(*slot_vals));
        int *match_idx = malloc((size_t)sc * sizeof(*match_idx));
        int *empty_idx = malloc((size_t)sc * sizeof(*empty_idx));
        if (!slot_addrs || !slot_vals || !match_idx || !empty_idx) {
            free(slot_addrs); free(slot_vals); free(match_idx); free(empty_idx);
            return false;
        }
        for (int s = 0; s < sc; ++s)
            slot_addrs[s] = bank->stock_base + s;
        bool ok = batch_read_ints(slot_addrs, sc, slot_vals);
        int match_n = 0, empty_n = 0;
        if (ok) {
            for (int s = 0; s < sc; ++s) {
                if (slot_vals[s] == item->id) match_idx[match_n++] = s;
                else if (slot_vals[s] == 0) empty_idx[empty_n++] = s;
            }
        }
        int delta = (int)clamped - match_n;
        if (ok && delta != 0) {
            int ops = (delta > 0 ? (delta < empty_n ? delta : empty_n) : (-delta < match_n ? -delta : match_n));
            int max_writes = ops * 4 + 1;
            int *waddrs = malloc((size_t)max_writes * sizeof(*waddrs));
            int64_t *wvals = malloc((size_t)max_writes * sizeof(*wvals));
            if (!waddrs || !wvals) {
                free(waddrs); free(wvals);
                ok = false;
            } else {
                int wn = 0;
                if (delta > 0) {
                    int64_t dur = read_default_durability(bank, item->id);
                    for (int k = 0; k < ops; ++k) {
                        int s = empty_idx[k];
                        waddrs[wn] = bank->stock_base + s; wvals[wn++] = item->id;
                        if (bank->slot_rank_base >= 0) { waddrs[wn] = bank->slot_rank_base + s; wvals[wn++] = 5; }
                        if (bank->slot_flag_base >= 0) { waddrs[wn] = bank->slot_flag_base + s; wvals[wn++] = 0; }
                        if (bank->slot_dur_base >= 0) { waddrs[wn] = bank->slot_dur_base + s; wvals[wn++] = dur; }
                    }
                    if (ops > 0 && bank->obtained_base >= 0) {
                        waddrs[wn] = bank->obtained_base + item->id;
                        wvals[wn++] = 1;
                    }
                } else {
                    for (int k = 0; k < ops; ++k) {
                        int s = match_idx[match_n - 1 - k];
                        waddrs[wn] = bank->stock_base + s; wvals[wn++] = 0;
                        if (bank->slot_rank_base >= 0) { waddrs[wn] = bank->slot_rank_base + s; wvals[wn++] = 0; }
                        if (bank->slot_flag_base >= 0) { waddrs[wn] = bank->slot_flag_base + s; wvals[wn++] = 0; }
                        if (bank->slot_dur_base >= 0) { waddrs[wn] = bank->slot_dur_base + s; wvals[wn++] = 0; }
                    }
                }
                ok = batch_write_ints(waddrs, wvals, wn);
                free(waddrs);
                free(wvals);
            }
        }
        free(slot_addrs); free(slot_vals); free(match_idx); free(empty_idx);
        return ok;
    }

    return false;
}

static bool bulk_max_items(SwitchMenu *menu, const SwitchItemBankSpec *bank, SwitchItemBucket target_bucket, int *out_count)
{
    *out_count = 0;
    if (target_bucket == SWITCH_BUCKET_KEY || target_bucket == SWITCH_BUCKET_EXCLUDE)
        return true;

    int target_n = count_bucket(menu, target_bucket);
    if (target_n <= 0)
        return true;

    if (bank->storage_mode == SWITCH_ITEM_DIRECT_1D ||
        bank->storage_mode == SWITCH_ITEM_FACTION_2D ||
        bank->storage_mode == SWITCH_ITEM_RESOURCES_7) {
        int base = bank->storage_mode == SWITCH_ITEM_DIRECT_1D
            ? bank->stock_base
            : bank->stock_base + menu->item_faction * bank->faction_stride;
        int max_writes = target_n * 3;
        int *addrs = malloc((size_t)max_writes * sizeof(*addrs));
        int64_t *vals = malloc((size_t)max_writes * sizeof(*vals));
        if (!addrs || !vals) {
            free(addrs); free(vals);
            return false;
        }
        int wn = 0;
        for (int i = 0; i < menu->live_item_count; ++i) {
            const SwitchLiveItem *it = &menu->live_items[i];
            if ((SwitchItemBucket)it->bucket != target_bucket)
                continue;
            addrs[wn] = base + it->id; vals[wn++] = it->cap;
            if (bank->obtained_base >= 0) { addrs[wn] = bank->obtained_base + it->id; vals[wn++] = 1; }
            if (bank->book_base >= 0) { addrs[wn] = bank->book_base + it->id; vals[wn++] = 1; }
        }
        bool ok = batch_write_ints(addrs, vals, wn);
        free(addrs); free(vals);
        if (ok) *out_count = target_n;
        return ok;
    }

    if (bank->storage_mode == SWITCH_ITEM_CARD_DECK_UNLOCK) {
        int base = bank->stock_base + menu->item_faction * bank->faction_stride;
        int *addrs = malloc((size_t)target_n * sizeof(*addrs));
        int64_t *vals = malloc((size_t)target_n * sizeof(*vals));
        if (!addrs || !vals) {
            free(addrs); free(vals);
            return false;
        }
        int wn = 0;
        for (int i = 0; i < menu->live_item_count; ++i) {
            const SwitchLiveItem *it = &menu->live_items[i];
            if ((SwitchItemBucket)it->bucket != target_bucket)
                continue;
            addrs[wn] = base + it->id; vals[wn++] = 1;
        }
        bool ok = batch_write_ints(addrs, vals, wn);
        free(addrs); free(vals);
        if (ok) *out_count = target_n;
        return ok;
    }

    if (bank->storage_mode == SWITCH_ITEM_SLOT_WAREHOUSE && bank->slot_count > 0) {
        int sc = bank->slot_count;
        int *slot_addrs = malloc((size_t)sc * sizeof(*slot_addrs));
        int64_t *slot_vals = malloc((size_t)sc * sizeof(*slot_vals));
        int *empty_idx = malloc((size_t)sc * sizeof(*empty_idx));
        int *t_idx = malloc((size_t)target_n * sizeof(*t_idx));
        int *t_counts = calloc((size_t)target_n, sizeof(*t_counts));
        int64_t *t_durs = calloc((size_t)target_n, sizeof(*t_durs));
        uint8_t *t_touched = calloc((size_t)target_n, sizeof(*t_touched));
        if (!slot_addrs || !slot_vals || !empty_idx || !t_idx || !t_counts || !t_durs || !t_touched) {
            free(slot_addrs); free(slot_vals); free(empty_idx); free(t_idx); free(t_counts); free(t_durs); free(t_touched);
            return false;
        }
        int tn = 0;
        for (int i = 0; i < menu->live_item_count; ++i) {
            if ((SwitchItemBucket)menu->live_items[i].bucket == target_bucket)
                t_idx[tn++] = i;
        }
        for (int s = 0; s < sc; ++s)
            slot_addrs[s] = bank->stock_base + s;
        bool ok = batch_read_ints(slot_addrs, sc, slot_vals);
        int empty_n = 0;
        if (ok) {
            for (int s = 0; s < sc; ++s) {
                if (slot_vals[s] == 0) {
                    empty_idx[empty_n++] = s;
                } else {
                    int wid = (int)slot_vals[s];
                    for (int k = 0; k < tn; ++k) {
                        if (menu->live_items[t_idx[k]].id == wid) {
                            t_counts[k]++;
                            break;
                        }
                    }
                }
            }
            if (bank->default_dur_base >= 0) {
                int *daddrs = malloc((size_t)tn * sizeof(*daddrs));
                int64_t *dvals5 = malloc((size_t)tn * sizeof(*dvals5));
                int64_t *dvals1 = malloc((size_t)tn * sizeof(*dvals1));
                if (daddrs && dvals5 && dvals1) {
                    for (int k = 0; k < tn; ++k)
                        daddrs[k] = bank->default_dur_base + menu->live_items[t_idx[k]].id * bank->name_stride + 5;
                    bool ok5 = batch_read_ints(daddrs, tn, dvals5);
                    for (int k = 0; k < tn; ++k)
                        daddrs[k] = bank->default_dur_base + menu->live_items[t_idx[k]].id * bank->name_stride + bank->name_offset;
                    bool ok1 = batch_read_ints(daddrs, tn, dvals1);
                    for (int k = 0; k < tn; ++k) {
                        int64_t v5 = ok5 ? dvals5[k] : 0;
                        int64_t v1 = ok1 ? dvals1[k] : 0;
                        t_durs[k] = v5 > 0 ? v5 : (v1 > 0 ? v1 : 0);
                    }
                }
                free(daddrs); free(dvals5); free(dvals1);
            }
            int max_writes = empty_n * 4 + tn;
            int *waddrs = max_writes > 0 ? malloc((size_t)max_writes * sizeof(*waddrs)) : NULL;
            int64_t *wvals = max_writes > 0 ? malloc((size_t)max_writes * sizeof(*wvals)) : NULL;
            if (max_writes > 0 && (!waddrs || !wvals)) {
                free(waddrs); free(wvals);
                ok = false;
            } else {
                int wn = 0, epos = 0;
                int max_pass = bank->stock_cap > 0 ? bank->stock_cap : 1;
                for (int level = 1; level <= max_pass && epos < empty_n; ++level) {
                    for (int k = 0; k < tn && epos < empty_n; ++k) {
                        const SwitchLiveItem *it = &menu->live_items[t_idx[k]];
                        int desired = level < it->cap ? level : it->cap;
                        if (t_counts[k] < desired) {
                            int s = empty_idx[epos++];
                            t_counts[k]++;
                            t_touched[k] = 1;
                            waddrs[wn] = bank->stock_base + s; wvals[wn++] = it->id;
                            if (bank->slot_rank_base >= 0) { waddrs[wn] = bank->slot_rank_base + s; wvals[wn++] = 5; }
                            if (bank->slot_flag_base >= 0) { waddrs[wn] = bank->slot_flag_base + s; wvals[wn++] = 0; }
                            if (bank->slot_dur_base >= 0) { waddrs[wn] = bank->slot_dur_base + s; wvals[wn++] = t_durs[k]; }
                        }
                    }
                }
                int touched_n = 0;
                for (int k = 0; k < tn; ++k) {
                    if (t_touched[k]) {
                        ++touched_n;
                        if (bank->obtained_base >= 0) {
                            waddrs[wn] = bank->obtained_base + menu->live_items[t_idx[k]].id;
                            wvals[wn++] = 1;
                        }
                    }
                }
                if (wn > 0)
                    ok = batch_write_ints(waddrs, wvals, wn);
                if (ok)
                    *out_count = touched_n;
                free(waddrs); free(wvals);
            }
        }
        free(slot_addrs); free(slot_vals); free(empty_idx); free(t_idx); free(t_counts); free(t_durs); free(t_touched);
        return ok;
    }

    return false;
}

static bool ensure_scanner_buffers(SwitchMenu *menu)
{
    if (!menu->scan_addrs)
        menu->scan_addrs = malloc(SWITCH_SCAN_MAX_RESULTS * sizeof(*menu->scan_addrs));
    if (!menu->scan_vals)
        menu->scan_vals = malloc(SWITCH_SCAN_MAX_RESULTS * sizeof(*menu->scan_vals));
    return menu->scan_addrs && menu->scan_vals;
}

static void run_scanner_mode(SwitchMenu *menu, int ome_mode, int64_t target)
{
    if (!ensure_scanner_buffers(menu)) {
        menu->status = "Out of memory";
        return;
    }
    if (menu->scan_limit <= 0)
        menu->scan_limit = ome_get_saved_int_limit();
    int total = ome_scan_global_ints(ome_mode, target, menu->scan_limit, menu->scan_addrs, menu->scan_vals, SWITCH_SCAN_MAX_RESULTS);
    if (total < 0) {
        menu->status = "Scan failed";
        return;
    }
    if (ome_mode == OME_SCAN_RESET) {
        menu->scan_active = false;
        menu->scan_total = 0;
        menu->scan_shown = 0;
        menu->scan_action = SCAN_ACT_FIRST_EXACT;
        menu->focus = 0;
        menu->status = "Scan reset";
        return;
    }
    menu->scan_active = true;
    menu->scan_total = total;
    menu->scan_shown = total > SWITCH_SCAN_MAX_RESULTS ? SWITCH_SCAN_MAX_RESULTS : total;
    if (menu->focus > menu->scan_shown)
        menu->focus = menu->scan_shown;
    snprintf(menu->status_buf, sizeof(menu->status_buf), switch_tr(menu->language, "Matches: %d"), total);
    menu->status = menu->status_buf;
}

static void enter_modifier_mode(SwitchMenu *menu, SwitchModifierMode mode)
{
    if (menu->mod_mode == MOD_MODE_ITEMS && mode != MOD_MODE_ITEMS)
        free_live_items(menu);
    menu->mod_mode = mode;
    menu->focus = 0;
    menu->quick = 0;
    menu->status = NULL;
    if (mode == MOD_MODE_PRESETS) {
        menu->char_index = -1;
        read_variable(menu);
    } else if (mode == MOD_MODE_PARTY) {
        if (menu->char_index < 0 || !has_party_tab(menu) || menu->char_index >= menu->char_spec->character_count)
            menu->char_index = 0;
        read_char_level(menu);
        read_variable(menu);
    } else if (mode == MOD_MODE_ITEMS) {
        load_item_bank(menu, true);
    } else if (mode == MOD_MODE_SCANNER) {
        if (ensure_scanner_buffers(menu)) {
            menu->scan_limit = ome_get_saved_int_limit();
            int total = ome_scan_global_ints(OME_SCAN_REFRESH, 0, menu->scan_limit, menu->scan_addrs, menu->scan_vals, SWITCH_SCAN_MAX_RESULTS);
            if (total > 0) {
                menu->scan_active = true;
                menu->scan_total = total;
                menu->scan_shown = total > SWITCH_SCAN_MAX_RESULTS ? SWITCH_SCAN_MAX_RESULTS : total;
                if (menu->scan_action == SCAN_ACT_FIRST_EXACT)
                    menu->scan_action = SCAN_ACT_NEXT_EXACT;
            } else {
                menu->scan_active = false;
                menu->scan_total = 0;
                menu->scan_shown = 0;
                menu->scan_action = SCAN_ACT_FIRST_EXACT;
            }
        }
    }
}

static void modifier_items_input(SwitchMenu *menu, u64 down, int delta, bool confirm)
{
    const SwitchItemBankSpec *bank = current_item_bank(menu);
    if (!bank)
        return;

    if (down & HidNpadButton_ZR) {
        menu->item_filter = (menu->item_filter + 1) % ITEM_FILTER_COUNT;
        menu->focus = 0;
        rebuild_filtered_items(menu, false);
        menu->status = NULL;
        return;
    }
    if (down & HidNpadButton_ZL) {
        if (menu->item_spec->bank_count > 1) {
            menu->item_bank_index = (menu->item_bank_index + 1) % menu->item_spec->bank_count;
            menu->focus = 0;
            menu->status = NULL;
            load_item_bank(menu, true);
        } else {
            menu->item_filter = (menu->item_filter + ITEM_FILTER_COUNT - 1) % ITEM_FILTER_COUNT;
            menu->focus = 0;
            rebuild_filtered_items(menu, false);
            menu->status = NULL;
        }
        return;
    }

    int mat_row = -1, cons_row = -1;
    int bulk_rows = item_bulk_row_count(menu, &mat_row, &cons_row);

    if (menu->focus == mat_row || menu->focus == cons_row) {
        if (confirm) {
            SwitchItemBucket target = (menu->focus == mat_row) ? SWITCH_BUCKET_MATERIAL : SWITCH_BUCKET_CONSUMABLE;
            int updated = 0;
            if (bulk_max_items(menu, bank, target, &updated)) {
                int saved_focus = menu->focus;
                load_item_bank(menu, false);
                int total = modifier_row_count(menu);
                menu->focus = saved_focus < total ? saved_focus : (total > 0 ? total - 1 : 0);
                snprintf(menu->status_buf, sizeof(menu->status_buf), switch_tr(menu->language, "Updated %d items"), updated);
                menu->status = menu->status_buf;
            } else {
                menu->status = "Could not write this variable";
            }
        }
        return;
    }

    int fidx = menu->focus - bulk_rows;
    if (fidx < 0 || fidx >= menu->filtered_count)
        return;
    const SwitchLiveItem *item = &menu->live_items[menu->filtered_indices[fidx]];
    bool is_card = bank->storage_mode == SWITCH_ITEM_CARD_DECK_UNLOCK;
    int64_t step = is_card ? 1 : (item->cap <= 10 ? 1 : 10);
    bool do_write = false;
    int64_t next_val = item->stock;

    if (delta != 0) {
        next_val = is_card ? (delta > 0 ? 1 : 0) : item->stock + delta * step;
        do_write = true;
    } else if (confirm) {
        next_val = is_card ? (item->stock > 0 ? 0 : 1) : item->stock + step;
        do_write = true;
    } else if (down & HidNpadButton_Y) {
        next_val = item->cap;
        do_write = true;
    } else if (down & HidNpadButton_X) {
        int64_t entered = 0;
        if (prompt_integer(menu->language, "New item count", item->stock, false, &entered)) {
            next_val = entered;
            do_write = true;
        }
    }

    if (do_write) {
        int64_t clamped = next_val < 0 ? 0 : (next_val > item->cap ? item->cap : next_val);
        if (write_single_item(menu, bank, item, clamped)) {
            int saved_focus = menu->focus;
            load_item_bank(menu, false);
            int total = modifier_row_count(menu);
            menu->focus = saved_focus < total ? saved_focus : (total > 0 ? total - 1 : 0);
            char num[32];
            snprintf(num, sizeof(num), "%" PRId64, clamped);
            snprintf(menu->status_buf, sizeof(menu->status_buf), switch_tr(menu->language, "Item set to %s"), num);
            menu->status = menu->status_buf;
        } else {
            menu->status = "Could not write this variable";
        }
    }
}

static void modifier_scanner_input(SwitchMenu *menu, u64 down, int delta, bool confirm)
{
    if (down & HidNpadButton_X) {
        int64_t entered = 0;
        if (prompt_integer(menu->language, "Target integer value", menu->scan_has_target ? menu->scan_target : 0, false, &entered)) {
            menu->scan_target = entered;
            menu->scan_has_target = true;
            if (!menu->scan_active || menu->scan_total == 0) {
                run_scanner_mode(menu, OME_SCAN_FIRST_EXACT, entered);
                if (menu->scan_active)
                    menu->scan_action = SCAN_ACT_NEXT_EXACT;
            } else {
                run_scanner_mode(menu, OME_SCAN_NEXT_EXACT, entered);
            }
        }
        return;
    }
    if (down & HidNpadButton_Y) {
        if (menu->scan_active)
            run_scanner_mode(menu, OME_SCAN_REFRESH, 0);
        return;
    }
    if (menu->focus == 0) {
        if (delta != 0 && menu->scan_active)
            menu->scan_action = (menu->scan_action + delta + SCAN_ACT_COUNT) % SCAN_ACT_COUNT;
        if (confirm) {
            if (!menu->scan_active || menu->scan_action == SCAN_ACT_FIRST_EXACT) {
                if (!menu->scan_has_target) {
                    int64_t entered = 0;
                    if (!prompt_integer(menu->language, "Target integer value", 0, false, &entered))
                        return;
                    menu->scan_target = entered;
                    menu->scan_has_target = true;
                }
                run_scanner_mode(menu, OME_SCAN_FIRST_EXACT, menu->scan_target);
                if (menu->scan_active)
                    menu->scan_action = SCAN_ACT_NEXT_EXACT;
            } else if (menu->scan_action == SCAN_ACT_NEXT_EXACT) {
                if (!menu->scan_has_target) {
                    int64_t entered = 0;
                    if (!prompt_integer(menu->language, "Target integer value", 0, false, &entered))
                        return;
                    menu->scan_target = entered;
                    menu->scan_has_target = true;
                }
                run_scanner_mode(menu, OME_SCAN_NEXT_EXACT, menu->scan_target);
            } else if (menu->scan_action == SCAN_ACT_INCREASED) {
                run_scanner_mode(menu, OME_SCAN_NEXT_INCREASED, 0);
            } else if (menu->scan_action == SCAN_ACT_DECREASED) {
                run_scanner_mode(menu, OME_SCAN_NEXT_DECREASED, 0);
            } else if (menu->scan_action == SCAN_ACT_CHANGED) {
                run_scanner_mode(menu, OME_SCAN_NEXT_CHANGED, 0);
            } else if (menu->scan_action == SCAN_ACT_UNCHANGED) {
                run_scanner_mode(menu, OME_SCAN_NEXT_UNCHANGED, 0);
            } else if (menu->scan_action == SCAN_ACT_REFRESH) {
                run_scanner_mode(menu, OME_SCAN_REFRESH, 0);
            } else if (menu->scan_action == SCAN_ACT_RESET) {
                run_scanner_mode(menu, OME_SCAN_RESET, 0);
            }
        }
        return;
    }

    int idx = menu->focus - 1;
    if (confirm && idx >= 0 && idx < menu->scan_shown && menu->scan_addrs && menu->scan_vals) {
        int64_t entered = 0;
        if (prompt_integer(menu->language, "New signed integer value", menu->scan_vals[idx], false, &entered)) {
            int addr = menu->scan_addrs[idx];
            if (ome_write_global_int(addr, entered) == 0) {
                run_scanner_mode(menu, OME_SCAN_REFRESH, 0);
                char num[32];
                snprintf(num, sizeof(num), "%" PRId64, entered);
                snprintf(menu->status_buf, sizeof(menu->status_buf), "0x%X = %s", (unsigned)addr, num);
                menu->status = menu->status_buf;
            } else {
                menu->status = "Could not write this variable";
            }
        }
    }
}

static void modifier_input(SwitchMenu *menu, u64 down, int delta, bool confirm, int old_focus)
{
    if (down & (HidNpadButton_L | HidNpadButton_R)) {
        SwitchModifierMode tabs[4];
        int tab_count = available_tabs(menu, tabs);
        int cur = 0;
        for (int i = 0; i < tab_count; ++i) {
            if (tabs[i] == menu->mod_mode) {
                cur = i;
                break;
            }
        }
        int step = (down & HidNpadButton_R) ? 1 : -1;
        cur = (cur + step + tab_count) % tab_count;
        enter_modifier_mode(menu, tabs[cur]);
        return;
    }

    if (menu->mod_mode == MOD_MODE_ITEMS) {
        modifier_items_input(menu, down, delta, confirm);
        return;
    }
    if (menu->mod_mode == MOD_MODE_SCANNER) {
        modifier_scanner_input(menu, down, delta, confirm);
        return;
    }

    if (menu->mod_mode == MOD_MODE_PARTY && has_party_tab(menu) &&
        (down & (HidNpadButton_ZL | HidNpadButton_ZR))) {
        int step = (down & HidNpadButton_ZR) ? 1 : -1;
        int n = menu->char_spec->character_count;
        int cur = menu->char_index >= 0 ? menu->char_index : 0;
        menu->char_index = (cur + step + n) % n;
        menu->focus = 0;
        menu->quick = 0;
        read_char_level(menu);
        read_variable(menu);
        return;
    }

    if (menu->focus != old_focus) {
        menu->quick = 0;
        read_variable(menu);
    }
    if (menu->mod_mode == MOD_MODE_PARTY && has_party_tab(menu)) {
        const SwitchCharStat *st = &menu->char_spec->stats[menu->focus];
        if (delta)
            menu->quick = (menu->quick + delta + st->value_count) % st->value_count;
        if (confirm)
            write_variable(menu, modifier_address(menu, menu->focus), st->values[menu->quick]);
    } else if (menu->focus) {
        const SwitchPreset *preset = visible_preset_at(menu, menu->focus - 1);
        if (preset) {
            if (delta)
                menu->quick = (menu->quick + delta + preset->value_count) % preset->value_count;
            if (confirm)
                write_variable(menu, preset->address, preset->values[menu->quick]);
        }
    } else {
        if (down & HidNpadButton_X) {
            int64_t address;
            if (prompt_integer(menu->language, "Global integer address (decimal or 0x hex)", menu->address, true, &address)) {
                menu->address = (int)address;
                read_variable(menu);
            }
        } else if (confirm) {
            int64_t value;
            if (prompt_integer(menu->language, "New signed integer value", menu->value_known ? menu->value : 0, false, &value))
                write_variable(menu, menu->address, value);
        }
    }
    if (down & HidNpadButton_Y) {
        read_char_level(menu);
        read_variable(menu);
    }
}

bool switch_menu_input(SwitchMenu *menu, u64 down, u64 held)
{
    poll_screenshot_toast(menu);
    if (menu->wait_release) {
        if (!held)
            menu->wait_release = false;
        return false;
    }
    if (down & (HidNpadButton_B | HidNpadButton_Plus)) {
        if ((down & HidNpadButton_Plus) && menu->page == GAME_MENU) {
            resume(menu);
            return false;
        }
        if (down & HidNpadButton_B) {
            if (menu->page == REMAP_MENU || menu->page == EXIT_PROMPT ||
                menu->page == MODIFIER_MENU || menu->page == AUDIO_MENU) {
                if (menu->page == MODIFIER_MENU)
                    free_live_items(menu);
                menu->binding_delta = 0;
                menu->focus = menu->page == REMAP_MENU ? REMAP :
                              menu->page == MODIFIER_MENU ? LIVE :
                              menu->page == AUDIO_MENU ? AUDIO_MIXER : EXIT;
                menu->page = GAME_MENU;
            } else
                resume(menu);
            return false;
        }
    }
    int delta = down & HidNpadButton_AnyRight ? 1 : down & HidNpadButton_AnyLeft ? -1 : 0;
    if (menu->page == EXIT_PROMPT)
        return (down & HidNpadButton_A) != 0;
    int count = menu->page == REMAP_MENU ? PAD_ACTIONS :
                menu->page == MODIFIER_MENU ? modifier_row_count(menu) :
                menu->page == AUDIO_MENU ? SWITCH_AUDIO_BUSES : MENU_ROWS;
    int old_focus = menu->focus;
    if (count > 0) {
        if (down & HidNpadButton_AnyDown)
            menu->focus = (menu->focus + 1) % count;
        if (down & HidNpadButton_AnyUp)
            menu->focus = (menu->focus + count - 1) % count;
    }
    bool confirm = (down & HidNpadButton_A) != 0;
    if (menu->page == MODIFIER_MENU) {
        modifier_input(menu, down, delta, confirm, old_focus);
        return false;
    }
    if (menu->page == AUDIO_MENU) {
        int bus = SDL_clamp(menu->focus, 0, SWITCH_AUDIO_BUSES - 1);
        if (!menu->audio_loaded)
            load_audio_mixer(menu);
        if (delta != 0) {
            int next = SDL_clamp(menu->audio_vol[bus] + delta * 5, 0, 100);
            menu->audio_vol[bus] = next;
            eushully_audio_set_user_bus_volume(bus, (float)next / 100.0f);
            menu->write_failed = !switch_set_audio_volume(EUSHULLY_SD_ROOT, bus, next);
        } else if (confirm || (down & HidNpadButton_Y)) {
            bool next_muted = !menu->audio_muted[bus];
            menu->audio_muted[bus] = next_muted;
            eushully_audio_set_user_bus_muted(bus, next_muted ? 1 : 0);
            menu->write_failed = !switch_set_audio_muted(EUSHULLY_SD_ROOT, bus, next_muted ? 1 : 0);
        } else if (down & HidNpadButton_X) {
            menu->audio_vol[bus] = 100;
            menu->audio_muted[bus] = false;
            eushully_audio_set_user_bus_volume(bus, 1.0f);
            eushully_audio_set_user_bus_muted(bus, 0);
            bool ok_v = switch_set_audio_volume(EUSHULLY_SD_ROOT, bus, 100) != 0;
            bool ok_m = switch_set_audio_muted(EUSHULLY_SD_ROOT, bus, 0) != 0;
            menu->write_failed = !(ok_v && ok_m);
        }
        return false;
    }
    if (menu->page == REMAP_MENU) {
        if (old_focus != menu->focus)
            menu->binding_delta = 0;
        menu->binding_delta = (menu->binding_delta + delta + PAD_BUTTONS) % PAD_BUTTONS;
        if (confirm && menu->binding_delta) {
            SwitchProfile next = menu->profile;
            switch_profile_bind(&next, menu->focus, switch_profile_candidate(menu->profile, menu->focus, menu->binding_delta));
            menu->write_failed = !switch_profile_save(EUSHULLY_SD_ROOT, menu->game, next);
            if (!menu->write_failed) {
                menu->profile = next;
                menu->binding_delta = 0;
            }
        }
        return false;
    }
    switch (menu->focus) {
    case RESUME: if (confirm) resume(menu); break;
    case SPEED:
        if (down & HidNpadButton_X) {
            menu->speed = 100;
            ome_set_speed(1.0f);
            menu->write_failed = !switch_pref_write(EUSHULLY_SD_ROOT, menu->game, "speed", menu->speed);
        } else if (delta || confirm) {
            menu->speed = SDL_clamp(menu->speed + 25 * (delta ? delta : 1), 50, 800);
            ome_set_speed(menu->speed / 100.0f);
            menu->write_failed = !switch_pref_write(EUSHULLY_SD_ROOT, menu->game, "speed", menu->speed);
        }
        break;
    case SKIP:
        if (confirm && menu->skip_enabled) {
            menu->latched_skip = !menu->latched_skip;
            ome_set_ctrl_skip(menu->latched_skip);
        }
        break;
    case AUDIO_MIXER:
        if (confirm) {
            load_audio_mixer(menu);
            menu->focus = 0;
            menu->page = AUDIO_MENU;
            menu->write_failed = false;
        }
        break;
    case SCREENSHOT:
        if (confirm)
            trigger_screenshot(menu);
        break;
    case FPS_HUD:
        if (confirm || delta) {
            menu->fps_overlay = !menu->fps_overlay;
            (void)switch_pref_write(EUSHULLY_SD_ROOT, NULL, "fps-overlay", menu->fps_overlay ? 1 : 0);
        }
        break;
    case REMAP:
        if (confirm) {
            menu->focus = 0;
            menu->page = REMAP_MENU;
            menu->write_failed = false;
        }
        break;
    case RETURN_TO_TITLE:
        if (confirm) {
            ome_request_return_to_title();
            resume(menu);
        }
        break;
    case EXIT: if (confirm) menu->page = EXIT_PROMPT; break;
    case LIVE:
        if (confirm && menu->live_enabled) {
            resolve_item_spec(menu);
            menu->page = MODIFIER_MENU;
            enter_modifier_mode(menu, MOD_MODE_PRESETS);
        }
        break;
    }
    return false;
}

static SDL_Color rgba(unsigned color)
{
    return (SDL_Color){color >> 16, color >> 8, color, 255};
}

enum { MENU_TEXT_CACHE = 64 };
typedef struct {
    SDL_Renderer *renderer;
    TTF_Font *font;
    SDL_Texture *texture;
    uint32_t rgba_key;
    int w, h;
    uint64_t stamp;
    char text[160];
} MenuTextSlot;

static MenuTextSlot g_menu_text_cache[MENU_TEXT_CACHE];
static uint64_t g_menu_text_clock;

static void clear_menu_text_cache(void)
{
    for (int i = 0; i < MENU_TEXT_CACHE; i++) {
        if (g_menu_text_cache[i].texture) {
            SDL_DestroyTexture(g_menu_text_cache[i].texture);
            g_menu_text_cache[i].texture = NULL;
        }
        g_menu_text_cache[i].renderer = NULL;
        g_menu_text_cache[i].font = NULL;
        g_menu_text_cache[i].text[0] = '\0';
    }
}

static void label_font_clipped(SDL_Renderer *renderer, TTF_Font *font, int language,
                               const char *value, int x, int y, int max_w, SDL_Color color)
{
    if (!font || !value || !*value)
        return;
    const char *tr = switch_tr(language, value);
    size_t len = strlen(tr);
    uint32_t ckey = ((uint32_t)color.r << 16) | ((uint32_t)color.g << 8) | (uint32_t)color.b;
    if (len < sizeof(g_menu_text_cache[0].text)) {
        int victim = 0;
        uint64_t oldest = UINT64_MAX;
        for (int i = 0; i < MENU_TEXT_CACHE; i++) {
            MenuTextSlot *s = &g_menu_text_cache[i];
            if (s->texture && s->renderer == renderer && s->font == font &&
                s->rgba_key == ckey && strcmp(s->text, tr) == 0) {
                s->stamp = ++g_menu_text_clock;
                int w = (max_w > 0 && s->w > max_w) ? max_w : s->w;
                SDL_Rect src = {0, 0, w, s->h};
                SDL_Rect target = {x, y, w, s->h};
                SDL_RenderCopy(renderer, s->texture, &src, &target);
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
        SDL_Surface *text = TTF_RenderUTF8_Blended(font, tr, color);
        if (!text)
            return;
        SDL_Texture *texture = SDL_CreateTextureFromSurface(renderer, text);
        int tw = text->w, th = text->h;
        SDL_FreeSurface(text);
        if (!texture)
            return;
        MenuTextSlot *dst = &g_menu_text_cache[victim];
        if (dst->texture)
            SDL_DestroyTexture(dst->texture);
        dst->renderer = renderer;
        dst->font = font;
        dst->texture = texture;
        dst->rgba_key = ckey;
        dst->w = tw;
        dst->h = th;
        dst->stamp = ++g_menu_text_clock;
        memcpy(dst->text, tr, len + 1);
        int w = (max_w > 0 && tw > max_w) ? max_w : tw;
        SDL_Rect src = {0, 0, w, th};
        SDL_Rect target = {x, y, w, th};
        SDL_RenderCopy(renderer, texture, &src, &target);
        return;
    }
    SDL_Surface *text = TTF_RenderUTF8_Blended(font, tr, color);
    if (!text)
        return;
    SDL_Texture *texture = SDL_CreateTextureFromSurface(renderer, text);
    if (texture) {
        int w = (max_w > 0 && text->w > max_w) ? max_w : text->w;
        SDL_Rect src = {0, 0, w, text->h};
        SDL_Rect target = {x, y, w, text->h};
        SDL_RenderCopy(renderer, texture, &src, &target);
        SDL_DestroyTexture(texture);
    }
    SDL_FreeSurface(text);
}

static void label_clipped(SDL_Renderer *renderer, const SwitchMenu *menu, const char *value, int x, int y, int max_w, SDL_Color color)
{
    label_font_clipped(renderer, menu->font, menu->language, value, x, y, max_w, color);
}

static void label_small_clipped(SDL_Renderer *renderer, const SwitchMenu *menu, const char *value, int x, int y, int max_w, SDL_Color color)
{
    label_font_clipped(renderer, menu->small_font ? menu->small_font : menu->font, menu->language, value, x, y, max_w, color);
}

static void label_centered(SDL_Renderer *renderer, TTF_Font *font, int language,
                           const char *value, int x, int y, int w, int h, SDL_Color color)
{
    if (!font || !value || !*value)
        return;
    const char *tr = switch_tr(language, value);
    int tw = 0, th = 0;
    TTF_SizeUTF8(font, tr, &tw, &th);
    int tx = tw <= w - 6 ? x + (w - tw) / 2 : x + 4;
    int ty = y + (h - th) / 2;
    label_font_clipped(renderer, font, language, value, tx, ty, w - 6 > 0 ? w - 6 : w, color);
}

static void draw_menu_value_pill(const SwCanvas *c, SDL_Renderer *renderer, const SwitchMenu *menu,
                                 const char *value, int right_edge, int y, int h,
                                 bool focused, bool light, unsigned accent)
{
    if (!value || !*value)
        return;
    TTF_Font *pf = menu->small_font ? menu->small_font : menu->font;
    const char *tr = switch_tr(menu->language, value);
    int tw = 0, th = 0;
    if (pf) TTF_SizeUTF8(pf, tr, &tw, &th);
    int pw = tw + 26;
    if (pw < 56) pw = 56;
    if (pw > 240) pw = 240;
    int px = right_edge - pw;
    int r = h / 2;
    unsigned bg = focused
        ? (light ? sw_lerp_rgb24(0xFFFFFFu, accent, 32u) : 0x161F38u)
        : (light ? 0xEAEFFAu : 0x1C253Bu);
    unsigned bdr = focused ? accent : menu->colors.outline;
    unsigned fg = focused
        ? (light ? accent : 0xFFFFFFu)
        : (light ? menu->colors.muted : 0xAFCDFDu);
    sw_panel_alpha(c, px, y, pw, h, r, bg, 238u);
    sw_stroke_aa(c, px, y, pw, h, r, 1, bdr, focused ? 225u : 155u);
    label_centered(renderer, pf, menu->language, value, px, y, pw, h, rgba(fg));
}

static void draw_menu_glass_rows(const SwCanvas *c, int x, int y0, int w, int row_h, int step,
                                 int count, float anim_focus_y, bool focus_valid, int focus_slot,
                                 bool light, unsigned accent, unsigned outline, unsigned card_a)
{
    unsigned r_top = light ? 0xFFFFFFu : 0x1A2134u;
    unsigned r_bot = light ? 0xF3F6FDu : 0x141928u;
    for (int i = 0; i < count; ++i) {
        int y = y0 + i * step;
        sw_gradient_panel(c, x, y, w, row_h, 12, r_top, r_bot, (card_a * 238u) / 255u);
        sw_stroke_aa(c, x, y, w, row_h, 12, 1, outline, (card_a * (light ? 165u : 150u)) / 255u);
    }
    if (count > 0 && focus_slot >= 0 && focus_slot < count) {
        int fy = focus_valid ? (int)(anim_focus_y + 0.5f) : (y0 + focus_slot * step);
        sw_shadow(c, x, fy, w, row_h, 12, 7, 3, (card_a * (light ? 34u : 110u)) / 255u);
        unsigned f_top = light ? sw_lerp_rgb24(0xFFFFFFu, accent, 32u) : sw_lerp_rgb24(0x253258u, accent, 42u);
        unsigned f_bot = light ? sw_lerp_rgb24(0xECF1FFu, accent, 20u) : sw_lerp_rgb24(0x1C2544u, accent, 20u);
        sw_gradient_panel(c, x, fy, w, row_h, 12, f_top, f_bot, card_a);
        sw_spec_line(c, x + 14, fy + 1, w - 28, 0xFFFFFFu, (card_a * (light ? 210u : 46u)) / 255u);
        sw_panel_alpha(c, x + 5, fy + 7, 4, row_h - 14, 2,
                       sw_lerp_rgb24(accent, 0xFFFFFFu, light ? 0u : 45u), card_a);
        sw_stroke_aa(c, x, fy, w, row_h, 12, 2,
                     sw_lerp_rgb24(accent, SW_UI_PRIMARY, light ? 40u : 125u), (card_a * 240u) / 255u);
    }
}

static const char *tab_title(SwitchModifierMode mode)
{
    switch (mode) {
    case MOD_MODE_PRESETS: return "Presets";
    case MOD_MODE_PARTY: return "Party";
    case MOD_MODE_ITEMS: return "Materials & Items";
    case MOD_MODE_SCANNER: return "Value Scanner";
    default: return "Presets";
    }
}

static void draw_modifier_menu(SwitchMenu *menu, SDL_Renderer *renderer, const SwCanvas *c,
                               float ep, int rise_y, bool light, unsigned accent)
{
    unsigned card_a = (unsigned)(252.0f * ep);
    int px = 144, py = 62 + rise_y, pw = 992, ph = 596;
    SDL_Color ink = rgba(menu->colors.ink);
    SDL_Color muted = rgba(menu->colors.muted);
    SDL_Color acc_c = rgba(accent);
    SDL_Color white_c = rgba(0xFFFFFFu);
    TTF_Font *sf = menu->small_font ? menu->small_font : menu->font;

    sw_shadow(c, px, py, pw, ph, 24, 16, 10, (unsigned)(170.0f * ep));
    sw_gradient_panel(c, px, py, pw, ph, 24,
                      light ? 0xFFFFFFu : 0x1A2135u,
                      light ? 0xEEF2FCu : 0x121725u, card_a);
    int bar_w = sw_lerp_i(220, pw - 48, ep);
    sw_gradient_h_bar(c, px + 24, py + 1, bar_w, 2,
                      accent, SW_UI_PRIMARY, SW_UI_ACCENT_CYAN, card_a);
    sw_stroke_aa(c, px, py, pw, ph, 24, 1, menu->colors.outline, (unsigned)(225.0f * ep));

    /* Capsule Tab Strip (L / R) */
    SwitchModifierMode tabs[4];
    int tab_count = available_tabs(menu, tabs);
    int tx = px + 28;
    int ty = py + 18;
    sw_gradient_panel(c, tx, ty + 2, 54, 32, 16,
                      light ? 0xE6ECF8u : 0x262F48u, light ? 0xD9E2F5u : 0x1B2235u, card_a);
    sw_stroke_aa(c, tx, ty + 2, 54, 32, 16, 1, menu->colors.outline, 180u);
    label_centered(renderer, sf, menu->language, "L/R", tx, ty + 2, 54, 32, acc_c);
    tx += 66;
    for (int i = 0; i < tab_count; ++i) {
        const char *title = switch_tr(menu->language, tab_title(tabs[i]));
        int tw = 0, th = 0;
        if (sf) TTF_SizeUTF8(sf, title, &tw, &th);
        int pill_w = tw + 28;
        bool active_tab = tabs[i] == menu->mod_mode;
        if (active_tab) {
            sw_gradient_panel(c, tx, ty, pill_w, 36, 18,
                              sw_lerp_rgb24(accent, 0xFFFFFFu, light ? 10u : 28u),
                              sw_lerp_rgb24(accent, SW_UI_PRIMARY, 96u), card_a);
            sw_stroke_aa(c, tx, ty, pill_w, 36, 18, 1, 0xDCE4FFu, 175u);
            label_centered(renderer, sf, menu->language, tab_title(tabs[i]), tx, ty, pill_w, 36,
                           light ? white_c : rgba(SW_UI_ON_PRIMARY));
        } else {
            sw_panel_alpha(c, tx, ty, pill_w, 36, 18, light ? 0xEDF2FCu : 0x1E263Cu, 225u);
            sw_stroke_aa(c, tx, ty, pill_w, 36, 18, 1, menu->colors.outline, 150u);
            label_centered(renderer, sf, menu->language, tab_title(tabs[i]), tx, ty, pill_w, 36, ink);
        }
        tx += pill_w + 10;
    }

    /* Recessed Sub-Header Info Bar */
    char sub[192] = {0};
    if (menu->mod_mode == MOD_MODE_PARTY && has_party_tab(menu)) {
        int cidx = menu->char_index >= 0 && menu->char_index < menu->char_spec->character_count ? menu->char_index : 0;
        const SwitchCharacter *ch = &menu->char_spec->characters[cidx];
        const char *cname = menu->language == UI_JA ? ch->ja : menu->language == UI_ZH ? ch->zh : ch->en;
        if (menu->char_level_known && menu->char_level > 0) {
            char lv[32];
            snprintf(lv, sizeof(lv), "%" PRId64, menu->char_level);
            snprintf(sub, sizeof(sub), "ZL/ZR: %s Lv.%s (%d/%d)", cname, lv, cidx + 1, menu->char_spec->character_count);
        } else {
            snprintf(sub, sizeof(sub), "ZL/ZR: %s (%d/%d)", cname, cidx + 1, menu->char_spec->character_count);
        }
    } else if (menu->mod_mode == MOD_MODE_ITEMS) {
        const SwitchItemBankSpec *bank = current_item_bank(menu);
        if (bank) {
            const char *bname = menu->language == UI_JA ? bank->ja : menu->language == UI_ZH ? bank->zh : bank->en;
            const char *fname = switch_tr(menu->language, filter_names[menu->item_filter]);
            if (bank->storage_mode == SWITCH_ITEM_SLOT_WAREHOUSE) {
                snprintf(sub, sizeof(sub), "%s  |  %s (%d)  |  %d/%d",
                         bname, fname, menu->filtered_count, menu->item_used_slots, bank->slot_count);
            } else if (bank->faction_addr >= 0) {
                snprintf(sub, sizeof(sub), "%s  |  %s (%d)  |  #%d",
                         bname, fname, menu->filtered_count, menu->item_faction);
            } else {
                snprintf(sub, sizeof(sub), "%s  |  %s (%d)", bname, fname, menu->filtered_count);
            }
        }
    } else if (menu->mod_mode == MOD_MODE_SCANNER) {
        char tbuf[40];
        if (menu->scan_has_target)
            snprintf(tbuf, sizeof(tbuf), "%" PRId64, menu->scan_target);
        else
            snprintf(tbuf, sizeof(tbuf), "-");
        snprintf(sub, sizeof(sub), switch_tr(menu->language, "Target: %s   |   Matches: %d"), tbuf, menu->scan_total);
    } else {
        snprintf(sub, sizeof(sub), "%s", switch_tr(menu->language, "Live modifiers"));
    }
    sw_panel_alpha(c, px + 28, py + 64, pw - 56, 36, 11, light ? 0xEAEFFBu : 0x101522u, 235u);
    sw_stroke_aa(c, px + 28, py + 64, pw - 56, 36, 11, 1, menu->colors.outline, 130u);
    label_small_clipped(renderer, menu, sub, px + 44, py + 71, pw - 88, acc_c);

    /* Rows (up to 6 visible rows per page) with gliding focus highlight + scrollbar */
    int row_count = modifier_row_count(menu);
    int first = (menu->focus / SWITCH_MOD_ROWS_PER_PAGE) * SWITCH_MOD_ROWS_PER_PAGE;
    int vis_count = row_count - first;
    if (vis_count < 0) vis_count = 0;
    if (vis_count > SWITCH_MOD_ROWS_PER_PAGE) vis_count = SWITCH_MOD_ROWS_PER_PAGE;
    bool has_scroll = row_count > SWITCH_MOD_ROWS_PER_PAGE;
    int row_x = px + 28;
    int row_w = has_scroll ? (pw - 70) : (pw - 56);
    int row_y0 = py + 112;
    int row_step = 50;
    int focus_slot = menu->focus - first;

    draw_menu_glass_rows(c, row_x, row_y0, row_w, 44, row_step, vis_count,
                         menu->anim_focus_y + (float)rise_y, menu->anim_focus_valid, focus_slot,
                         light, accent, menu->colors.outline, card_a);

    if (has_scroll) {
        int total_pages = (row_count + SWITCH_MOD_ROWS_PER_PAGE - 1) / SWITCH_MOD_ROWS_PER_PAGE;
        int cur_page = menu->focus / SWITCH_MOD_ROWS_PER_PAGE;
        int track_h = SWITCH_MOD_ROWS_PER_PAGE * row_step - 6;
        int thumb_h = track_h / total_pages;
        if (thumb_h < 28) thumb_h = 28;
        int thumb_y = row_y0 + (total_pages > 1 ? (cur_page * (track_h - thumb_h)) / (total_pages - 1) : 0);
        sw_panel_alpha(c, px + pw - 30, row_y0, 5, track_h, 2, light ? 0xD2DCEDu : 0x1D2335u, 210u);
        sw_panel_alpha(c, px + pw - 30, thumb_y, 5, thumb_h, 2, sw_lerp_rgb24(accent, SW_UI_PRIMARY, 110u), 245u);
    }

    if (menu->mod_mode == MOD_MODE_PRESETS || menu->mod_mode == MOD_MODE_PARTY) {
        for (int i = first; i < first + vis_count; ++i) {
            int y = row_y0 + (i - first) * row_step;
            bool foc = (i == menu->focus);
            const char *row_label;
            if (menu->mod_mode == MOD_MODE_PARTY && has_party_tab(menu)) {
                const SwitchCharStat *st = &menu->char_spec->stats[i];
                row_label = menu->language == UI_JA ? st->ja : menu->language == UI_ZH ? st->zh : st->en;
            } else {
                const SwitchPreset *preset = i ? visible_preset_at(menu, i - 1) : NULL;
                row_label = !preset ? "Custom global integer" :
                    menu->language == UI_JA ? preset->ja : menu->language == UI_ZH ? preset->zh : preset->en;
            }
            label_clipped(renderer, menu, row_label, row_x + 20, y + 6, row_w - 220, (foc && !light) ? white_c : ink);
            char address[24];
            snprintf(address, sizeof(address), "0x%X", (unsigned)modifier_address(menu, i));
            draw_menu_value_pill(c, renderer, menu, address, row_x + row_w - 14, y + 8, 28, foc, light, accent);
        }

        char value[160], number[40];
        snprintf(number, sizeof(number), "%" PRId64, menu->value);
        if (menu->value_known)
            snprintf(value, sizeof(value), switch_tr(menu->language, "Current: %s"), number);
        else
            snprintf(value, sizeof(value), "%s", switch_tr(menu->language, "Current: unavailable"));
        if (menu->mod_mode == MOD_MODE_PARTY || menu->focus) {
            const SwitchPreset *preset = menu->mod_mode == MOD_MODE_PARTY ? NULL : visible_preset_at(menu, menu->focus - 1);
            if ((menu->mod_mode == MOD_MODE_PARTY && has_party_tab(menu)) || preset) {
                size_t used = strlen(value);
                int64_t qv = menu->mod_mode == MOD_MODE_PARTY
                    ? menu->char_spec->stats[menu->focus].values[menu->quick]
                    : preset->values[menu->quick];
                snprintf(number, sizeof(number), "%" PRId64, qv);
                snprintf(value + used, sizeof(value) - used, switch_tr(menu->language, "    /    Quick value: %s"), number);
            }
        }
        sw_panel_alpha(c, px + 28, py + 422, pw - 56, 40, 12, light ? 0xEAEFFBu : 0x101522u, 235u);
        label_small_clipped(renderer, menu, value, px + 44, py + 430, pw - 88, acc_c);
        if (menu->status)
            label_small_clipped(renderer, menu, menu->status, px + 44, py + 472, pw - 88, ink);

        const char *footer = (menu->mod_mode == MOD_MODE_PARTY)
            ? "ZL/ZR  Character   ← / →  Quick value   A  Apply   Y  Read   B  Back"
            : (menu->focus ? "← / →  Quick value   A  Apply   Y  Read   B  Back"
                           : "X  Address   A  Write value   Y  Read   B  Back");
        sw_spec_line(c, px + 24, py + ph - 54, pw - 48, light ? menu->colors.outline : 0xFFFFFFu, light ? 120u : 28u);
        label_small_clipped(renderer, menu, footer, px + 36, py + ph - 40, pw - 72, muted);
        return;
    }

    if (menu->mod_mode == MOD_MODE_ITEMS) {
        const SwitchItemBankSpec *bank = current_item_bank(menu);
        int mat_row = -1, cons_row = -1;
        int bulk_rows = item_bulk_row_count(menu, &mat_row, &cons_row);
        if (row_count == 0) {
            label_clipped(renderer, menu, "No items found", row_x + 20, row_y0 + 10, row_w - 40, muted);
        } else {
            for (int i = first; i < first + vis_count; ++i) {
                int y = row_y0 + (i - first) * row_step;
                bool foc = (i == menu->focus);
                if (i == mat_row) {
                    label_clipped(renderer, menu, "All Materials Max", row_x + 20, y + 6, row_w - 160, acc_c);
                    draw_menu_value_pill(c, renderer, menu, "[A]", row_x + row_w - 14, y + 8, 28, foc, light, accent);
                } else if (i == cons_row) {
                    label_clipped(renderer, menu, "All Consumables Max", row_x + 20, y + 6, row_w - 160, acc_c);
                    draw_menu_value_pill(c, renderer, menu, "[A]", row_x + row_w - 14, y + 8, 28, foc, light, accent);
                } else {
                    int fidx = i - bulk_rows;
                    if (fidx >= 0 && fidx < menu->filtered_count) {
                        const SwitchLiveItem *it = &menu->live_items[menu->filtered_indices[fidx]];
                        char left[112];
                        snprintf(left, sizeof(left), "#%d  %s", it->id, it->name);
                        label_clipped(renderer, menu, left, row_x + 20, y + 6, row_w - 230, (foc && !light) ? white_c : ink);
                        char right[40];
                        if (bank && bank->storage_mode == SWITCH_ITEM_CARD_DECK_UNLOCK) {
                            snprintf(right, sizeof(right), "%s",
                                     switch_tr(menu->language, it->stock > 0 ? "Unlocked" : "Locked"));
                        } else {
                            snprintf(right, sizeof(right), "x%" PRId64 " / %d", it->stock, it->cap);
                        }
                        draw_menu_value_pill(c, renderer, menu, right, row_x + row_w - 14, y + 8, 28,
                                             foc || it->stock > 0, light, accent);
                    }
                }
            }
        }
        char page_info[96];
        int total_pages = row_count > 0 ? (row_count + SWITCH_MOD_ROWS_PER_PAGE - 1) / SWITCH_MOD_ROWS_PER_PAGE : 1;
        int cur_page = menu->focus / SWITCH_MOD_ROWS_PER_PAGE + 1;
        snprintf(page_info, sizeof(page_info), switch_tr(menu->language, "Page %d / %d"), cur_page, total_pages);
        sw_panel_alpha(c, px + 28, py + 422, pw - 56, 40, 12, light ? 0xEAEFFBu : 0x101522u, 235u);
        label_small_clipped(renderer, menu, page_info, px + 44, py + 430, pw - 88, acc_c);
        if (menu->status)
            label_small_clipped(renderer, menu, menu->status, px + 44, py + 472, pw - 88, ink);

        const char *footer = (menu->item_spec && menu->item_spec->bank_count > 1)
            ? "ZL  Bank   ZR  Filter   ←/→/A  Add   Y  Max   X  Exact   B  Back"
            : "ZR  Filter   ←/→/A  Add   Y  Max   X  Exact   B  Back";
        sw_spec_line(c, px + 24, py + ph - 54, pw - 48, light ? menu->colors.outline : 0xFFFFFFu, light ? 120u : 28u);
        label_small_clipped(renderer, menu, footer, px + 36, py + ph - 40, pw - 72, muted);
        return;
    }

    /* MOD_MODE_SCANNER */
    for (int i = first; i < first + vis_count; ++i) {
        int y = row_y0 + (i - first) * row_step;
        bool foc = (i == menu->focus);
        if (i == 0) {
            const char *act = menu->scan_active
                ? switch_tr(menu->language, scan_action_names[menu->scan_action])
                : switch_tr(menu->language, "First Exact");
            char bar[128];
            snprintf(bar, sizeof(bar), menu->scan_active ? "<  %s  >" : "%s", act);
            label_clipped(renderer, menu, bar, row_x + 20, y + 6, row_w - 160, (foc && !light) ? white_c : acc_c);
            draw_menu_value_pill(c, renderer, menu, "[A]", row_x + row_w - 14, y + 8, 28, foc, light, accent);
        } else {
            int idx = i - 1;
            if (idx >= 0 && idx < menu->scan_shown && menu->scan_addrs && menu->scan_vals) {
                char addr_str[32], val_str[40];
                snprintf(addr_str, sizeof(addr_str), "0x%X", (unsigned)menu->scan_addrs[idx]);
                snprintf(val_str, sizeof(val_str), "= %" PRId64, menu->scan_vals[idx]);
                label_clipped(renderer, menu, addr_str, row_x + 20, y + 6, 360, (foc && !light) ? white_c : ink);
                draw_menu_value_pill(c, renderer, menu, val_str, row_x + row_w - 14, y + 8, 28, foc, light, accent);
            }
        }
    }
    sw_panel_alpha(c, px + 28, py + 422, pw - 56, 40, 12, light ? 0xEAEFFBu : 0x101522u, 235u);
    if (!menu->scan_active) {
        label_small_clipped(renderer, menu, "Press X to enter a target value and start scanning.", px + 44, py + 430, pw - 88, ink);
    } else if (menu->scan_total > menu->scan_shown) {
        char info[96];
        snprintf(info, sizeof(info), switch_tr(menu->language, "Showing first %d of %d matches"), menu->scan_shown, menu->scan_total);
        label_small_clipped(renderer, menu, info, px + 44, py + 430, pw - 88, acc_c);
    }
    if (menu->status)
        label_small_clipped(renderer, menu, menu->status, px + 44, py + 472, pw - 88, ink);
    const char *footer = menu->focus == 0
        ? "X  Input value   ← / →  Mode   A  Scan   Y  Refresh   B  Back"
        : "X  Input value   A  Edit value   Y  Refresh   B  Back";
    sw_spec_line(c, px + 24, py + ph - 54, pw - 48, light ? menu->colors.outline : 0xFFFFFFu, light ? 120u : 28u);
    label_small_clipped(renderer, menu, footer, px + 36, py + ph - 40, pw - 72, muted);
}

void switch_menu_draw(SwitchMenu *menu, SDL_Renderer *renderer, SDL_Surface *surface)
{
    if (!menu->font) {
        if (TTF_Init() != 0)
            return;
        menu->font = TTF_OpenFont(EUSHULLY_FONTS "/NotoSansCJK-Regular.ttc", 23);
        if (!menu->font) {
            TTF_Quit();
            return;
        }
        menu->small_font = TTF_OpenFont(EUSHULLY_FONTS "/NotoSansCJK-Regular.ttc", 17);
        menu->colors = switch_colors(switch_pref_choice(EUSHULLY_SD_ROOT, "theme", SWITCH_THEMES),
                                     switch_pref_choice(EUSHULLY_SD_ROOT, "palette", SWITCH_PALETTES));
    }
    if (!surface || !surface->pixels)
        return;

    poll_screenshot_toast(menu);
    /* Advance smooth entrance (140 ms) & gliding focus highlight (26 ms half-life) */
    Uint64 now_ms = SDL_GetTicks64();
    if (menu->toast_msg[0] && !menu->shot_pending && now_ms >= menu->toast_until_ms)
        menu->toast_msg[0] = '\0';
    Uint64 dt_ms = (menu->anim_last_ms && now_ms >= menu->anim_last_ms) ? (now_ms - menu->anim_last_ms) : 16u;
    if (dt_ms > 64u) dt_ms = 64u;
    menu->anim_last_ms = now_ms;

    int cur_mod_page = menu->focus / SWITCH_MOD_ROWS_PER_PAGE;
    if (menu->page != menu->anim_page ||
        (menu->page == MODIFIER_MENU && menu->mod_mode != menu->anim_mod_mode)) {
        menu->anim_page = menu->page;
        menu->anim_mod_mode = menu->mod_mode;
        menu->anim_mod_page = cur_mod_page;
        menu->anim_enter = 0.0f;
        menu->anim_focus_valid = false;
    } else if (menu->page == MODIFIER_MENU && cur_mod_page != menu->anim_mod_page) {
        menu->anim_mod_page = cur_mod_page;
        menu->anim_focus_valid = false;
    }

    bool animating = false;
    if (menu->anim_enter < 1.0f) {
        menu->anim_enter += (float)dt_ms / 140.0f;
        if (menu->anim_enter >= 1.0f) menu->anim_enter = 1.0f;
        else animating = true;
    }

    float target_fy = 0.0f;
    bool has_rows = (menu->page != EXIT_PROMPT);
    if (menu->page == MODIFIER_MENU) {
        int slot = menu->focus % SWITCH_MOD_ROWS_PER_PAGE;
        target_fy = (float)(62 + 112 + slot * 50);
    } else if (menu->page == GAME_MENU) {
        target_fy = (float)(56 + 88 + menu->focus * 45);
    } else if (menu->page == AUDIO_MENU) {
        target_fy = (float)(84 + 104 + menu->focus * 86);
    } else if (menu->page == REMAP_MENU) {
        target_fy = (float)(84 + 96 + menu->focus * 56);
    }
    if (has_rows) {
        if (!menu->anim_focus_valid) {
            menu->anim_focus_y = target_fy;
            menu->anim_focus_valid = true;
        } else if (sw_step_exp_f(&menu->anim_focus_y, target_fy, dt_ms, 26.0f, 0.35f)) {
            animating = true;
        }
    }
    menu->anim_active = animating;

    float ep = sw_ease_out_cubic(menu->anim_enter);
    int rise_y = sw_lerp_i(12, 0, ep);
    bool light = sw_rgb_is_light(menu->colors.background);
    unsigned accent = menu->colors.accent;
    SDL_Color ink = rgba(menu->colors.ink);
    SDL_Color muted = rgba(menu->colors.muted);
    SDL_Color white_c = rgba(0xFFFFFFu);
    TTF_Font *sf = menu->small_font ? menu->small_font : menu->font;

    SDL_RenderFlush(renderer);
    SwCanvas c = { (uint8_t *)surface->pixels, surface->w, surface->h, surface->pitch };

    /* Smoothly dimmed scrim over live gameplay */
    sw_dim_rect(&c, 0, 0, c.w, c.h, (unsigned)(178.0f * ep));

    if (menu->page == MODIFIER_MENU) {
        draw_modifier_menu(menu, renderer, &c, ep, rise_y, light, accent);
        return;
    }

    unsigned card_a = (unsigned)(252.0f * ep);

    if (menu->page == EXIT_PROMPT) {
        int px = 310, py = 212 + rise_y, pw = 660, ph = 296;
        sw_shadow(&c, px, py, pw, ph, 24, 16, 10, (unsigned)(180.0f * ep));
        sw_gradient_panel(&c, px, py, pw, ph, 24,
                          light ? 0xFFFFFFu : 0x1E2538u,
                          light ? 0xEEF2FCu : 0x141926u, card_a);
        int bar_w = sw_lerp_i(180, pw - 48, ep);
        sw_gradient_h_bar(&c, px + 24, py + 1, bar_w, 2,
                          0xFF6B7Cu, 0xE05666u, SW_UI_WARN, card_a);
        sw_stroke_aa(&c, px, py, pw, ph, 24, 1, 0xE06C75u, (unsigned)(210.0f * ep));

        /* Warning icon badge */
        sw_panel_alpha(&c, px + 36, py + 36, 46, 46, 14,
                       light ? 0xFEE2E2u : 0x3D1E26u, card_a);
        sw_stroke_aa(&c, px + 36, py + 36, 46, 46, 14, 1, 0xFF6B7Cu, 220u);
        label_centered(renderer, menu->font, menu->language, "!", px + 36, py + 36, 46, 46, rgba(0xFF8A80u));

        label_small_clipped(renderer, menu, "EUSHULLYHUB", px + 98, py + 34, 300, muted);
        label_clipped(renderer, menu, "Return to the library?", px + 98, py + 58, 520,
                      light ? ink : white_c);

        /* Elevated Confirm / Cancel pill buttons */
        int by = py + 196;
        sw_shadow(&c, px + 36, by, 280, 48, 24, 6, 3, (unsigned)(105.0f * ep));
        sw_gradient_panel(&c, px + 36, by, 280, 48, 24,
                          0xE55B6Cu, 0xB83244u, card_a);
        sw_stroke_aa(&c, px + 36, by, 280, 48, 24, 1, 0xFF9AA6u, 185u);
        label_centered(renderer, menu->font, menu->language, "A   Confirm", px + 36, by, 280, 48, white_c);

        sw_gradient_panel(&c, px + 344, by, 280, 48, 24,
                          light ? 0xFFFFFFu : 0x262F46u, light ? 0xE7EDF9u : 0x1B2235u, card_a);
        sw_stroke_aa(&c, px + 344, by, 280, 48, 24, 1, menu->colors.outline, 195u);
        label_centered(renderer, menu->font, menu->language, "B   Cancel", px + 344, by, 280, 48, ink);
        return;
    }

    if (menu->page == AUDIO_MENU) {
        if (!menu->audio_loaded)
            load_audio_mixer(menu);
        int px = 272, py = 84 + rise_y, pw = 736, ph = 552;
        sw_shadow(&c, px, py, pw, ph, 24, 16, 10, (unsigned)(175.0f * ep));
        sw_gradient_panel(&c, px, py, pw, ph, 24,
                          light ? 0xFFFFFFu : 0x1A2135u,
                          light ? 0xEEF2FCu : 0x121725u, card_a);
        int bar_w = sw_lerp_i(180, pw - 48, ep);
        sw_gradient_h_bar(&c, px + 24, py + 1, bar_w, 2,
                          accent, SW_UI_PRIMARY, SW_UI_ACCENT_CYAN, card_a);
        sw_stroke_aa(&c, px, py, pw, ph, 24, 1, menu->colors.outline, (unsigned)(225.0f * ep));

        sw_panel_alpha(&c, px + 32, py + 22, 4, 14, 2, accent, card_a);
        label_small_clipped(renderer, menu, "EUSHULLYHUB", px + 44, py + 19, 260, muted);
        label_clipped(renderer, menu, "Audio mixer", px + 32, py + 44, 460, light ? ink : white_c);
        if (menu->game && *menu->game)
            draw_menu_value_pill(&c, renderer, menu, menu->game, px + pw - 32, py + 32, 30, false, light, accent);

        const int row_y0 = py + 104;
        const int row_step = 86;
        const int row_h = 74;
        const int row_x = px + 28;
        const int row_w = pw - 56;
        draw_menu_glass_rows(&c, row_x, row_y0, row_w, row_h, row_step, SWITCH_AUDIO_BUSES,
                             menu->anim_focus_y + (float)rise_y, menu->anim_focus_valid, menu->focus,
                             light, accent, menu->colors.outline, card_a);

        for (int bus = 0; bus < SWITCH_AUDIO_BUSES; ++bus) {
            int y = row_y0 + bus * row_step;
            bool foc = (bus == menu->focus);
            bool is_muted = menu->audio_muted[bus];
            int vol = menu->audio_vol[bus];
            label_clipped(renderer, menu, audio_bus_names[bus], row_x + 20, y + 10, 260,
                          (foc && !light) ? white_c : ink);
            char vbuf[24];
            if (is_muted)
                snprintf(vbuf, sizeof(vbuf), "%s", switch_tr(menu->language, "Muted"));
            else
                snprintf(vbuf, sizeof(vbuf), "%d%%", vol);
            draw_menu_value_pill(&c, renderer, menu, vbuf, row_x + row_w - 14, y + 10, 28,
                                 foc || is_muted, light, is_muted ? SW_UI_WARN : accent);
            sw_progress_bar(&c, row_x + 20, y + 48, row_w - 40, 12,
                            is_muted ? 0 : vol,
                            light ? 0xDFE6F5u : 0x0F1320u,
                            is_muted ? SW_UI_WARN : accent,
                            is_muted ? SW_UI_WARN : SW_UI_ACCENT_CYAN,
                            menu->colors.outline);
        }

        sw_spec_line(&c, px + 24, py + ph - 54, pw - 48, light ? menu->colors.outline : 0xFFFFFFu, light ? 120u : 28u);
        const char *audio_footer = menu->write_failed
            ? "Could not save audio settings."
            : "← / →  Volume     A / Y  Mute     X  Reset     B  Back";
        label_font_clipped(renderer, sf, menu->language, audio_footer, px + 32, py + ph - 40, pw - 64,
                           menu->write_failed ? rgba(SW_UI_WARN) : muted);
        return;
    }

    /* GAME_MENU & REMAP_MENU: Obsidian Frosted Glass Card */
    int px = 272;
    int py = (menu->page == GAME_MENU ? 56 : 84) + rise_y;
    int pw = 736;
    int ph = menu->page == GAME_MENU ? 608 : 552;
    sw_shadow(&c, px, py, pw, ph, 24, 16, 10, (unsigned)(175.0f * ep));
    sw_gradient_panel(&c, px, py, pw, ph, 24,
                      light ? 0xFFFFFFu : 0x1A2135u,
                      light ? 0xEEF2FCu : 0x121725u, card_a);
    int bar_w = sw_lerp_i(180, pw - 48, ep);
    sw_gradient_h_bar(&c, px + 24, py + 1, bar_w, 2,
                      accent, SW_UI_PRIMARY, SW_UI_ACCENT_CYAN, card_a);
    sw_stroke_aa(&c, px, py, pw, ph, 24, 1, menu->colors.outline, (unsigned)(225.0f * ep));

    /* Header eyebrow + title + right badge */
    sw_panel_alpha(&c, px + 32, py + 22, 4, 14, 2, accent, card_a);
    label_small_clipped(renderer, menu, "EUSHULLYHUB", px + 44, py + 19, 260, muted);
    const char *heading = menu->page == REMAP_MENU ? "Controller profile" : "In-game menu";
    label_clipped(renderer, menu, heading, px + 32, py + 44, 460, light ? ink : white_c);
    if (menu->game && *menu->game)
        draw_menu_value_pill(&c, renderer, menu, menu->game, px + pw - 32, py + 32, 30, false, light, accent);

    const int count = menu->page == REMAP_MENU ? PAD_ACTIONS : MENU_ROWS;
    const int row_y0 = py + (menu->page == GAME_MENU ? 88 : 96);
    const int row_step = menu->page == GAME_MENU ? 45 : 56;
    const int row_h = menu->page == GAME_MENU ? 39 : 46;
    const int row_x = px + 28;
    const int row_w = pw - 56;

    draw_menu_glass_rows(&c, row_x, row_y0, row_w, row_h, row_step, count,
                         menu->anim_focus_y + (float)rise_y, menu->anim_focus_valid, menu->focus,
                         light, accent, menu->colors.outline, card_a);

    for (int i = 0; i < count; ++i) {
        int y = row_y0 + i * row_step;
        bool foc = (i == menu->focus);
        const char *row_title = menu->page == REMAP_MENU ? switch_pad_actions[i] : options[i];
        label_clipped(renderer, menu, row_title, row_x + 20, y + (row_h - 28) / 2, row_w - 240,
                      (foc && !light) ? white_c : ink);
        const char *value = NULL;
        char speed[16];
        bool is_submenu = false;
        if (menu->page == REMAP_MENU) {
            value = switch_pad_buttons[foc ?
                switch_profile_candidate(menu->profile, i, menu->binding_delta) : menu->profile.button[i]];
        } else if (i == SPEED) {
            snprintf(speed, sizeof(speed), "%d%%", menu->speed);
            value = speed;
        } else if (i == SKIP) {
            value = !menu->skip_enabled ? "Disabled" : menu->latched_skip ? "On" : "Off";
        } else if (i == SCREENSHOT) {
            value = menu->shot_pending ? "Saving…" : "PNG";
        } else if (i == FPS_HUD) {
            value = menu->fps_overlay ? "On" : "Off";
        } else if (i == LIVE && !menu->live_enabled) {
            value = "Disabled";
        } else if (i == AUDIO_MIXER || i == REMAP || i == LIVE) {
            is_submenu = true;
        }
        if (value) {
            bool active_pill = foc || (menu->page == GAME_MENU &&
                ((i == SKIP && menu->skip_enabled && menu->latched_skip) ||
                 (i == FPS_HUD && menu->fps_overlay)));
            draw_menu_value_pill(&c, renderer, menu, value, row_x + row_w - 14, y + (row_h - 28) / 2, 28,
                                 active_pill, light, accent);
        } else if (is_submenu) {
            label_clipped(renderer, menu, "›", row_x + row_w - 28, y + (row_h - 28) / 2, 24,
                          foc ? rgba(accent) : muted);
        }
    }

    /* Frosted footer hint strip (or screenshot status toast) */
    sw_spec_line(&c, px + 24, py + ph - 54, pw - 48, light ? menu->colors.outline : 0xFFFFFFu, light ? 120u : 28u);
    if (menu->toast_msg[0]) {
        label_font_clipped(renderer, sf, menu->language, menu->toast_msg, px + 32, py + ph - 40, pw - 64,
                           menu->toast_error ? rgba(SW_UI_WARN) : rgba(SW_UI_ACCENT_GREEN));
    } else {
        const char *footer = menu->page == REMAP_MENU
            ? (menu->write_failed ? "Could not save profile. Check the SD card." :
               "Left / Right  Change     A  Confirm     B  Back")
            : (menu->write_failed ? "Could not save default speed." :
               "A  Select     Left / Right  Adjust     B  Resume");
        label_font_clipped(renderer, sf, menu->language, footer, px + 32, py + ph - 40, pw - 64,
                           menu->write_failed ? rgba(SW_UI_WARN) : muted);
    }
}

void switch_menu_close(SwitchMenu *menu)
{
    clear_menu_text_cache();
    free_live_items(menu);
    free_scanner_buffers(menu);
    if (menu->small_font) {
        TTF_CloseFont(menu->small_font);
        menu->small_font = NULL;
    }
    if (menu->font) {
        TTF_CloseFont(menu->font);
        menu->font = NULL;
        TTF_Quit();
    }
}
