#include "runtime_menu.h"
#include "locale.h"
#include "preferences.h"
#include "switch_host.h"
#include "ome_abi.h"

#include <stdio.h>
#include <errno.h>
#include <inttypes.h>
#include <limits.h>
#include <stdlib.h>
#include <string.h>

enum { RESUME, SPEED, SKIP, REMAP, RETURN_TO_TITLE, EXIT, LIVE, MENU_ROWS };

static const char *const options[MENU_ROWS] = {
    "Resume", "Game speed", "Ctrl skip", "Remap controller", "Return to title", "Return to library", "Live modifiers",
};
static const u64 masks[PAD_BUTTONS] = {
    HidNpadButton_A, HidNpadButton_B, HidNpadButton_X, HidNpadButton_Y, HidNpadButton_L, HidNpadButton_R,
    HidNpadButton_ZL, HidNpadButton_ZR, HidNpadButton_StickL, HidNpadButton_StickR, HidNpadButton_Minus,
};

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
}

static void resume(SwitchMenu *menu)
{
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

static int modifier_row_count(const SwitchMenu *menu)
{
    if (menu->char_spec && menu->char_index >= 0)
        return menu->char_spec->stat_count;
    return visible_preset_count(menu) + 1;
}

static int modifier_address(const SwitchMenu *menu, int row)
{
    if (menu->char_spec && menu->char_index >= 0) {
        const SwitchCharacter *ch = &menu->char_spec->characters[menu->char_index];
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
    if (menu->char_spec && menu->char_index >= 0 && menu->char_spec->level_base) {
        const SwitchCharacter *ch = &menu->char_spec->characters[menu->char_index];
        int64_t lv = 0;
        if (ome_read_global_int(menu->char_spec->level_base + ch->id, &lv) == 0 && lv > 0) {
            menu->char_level = lv;
            menu->char_level_known = true;
        }
    }
}

static void read_variable(SwitchMenu *menu)
{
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

static void modifier_input(SwitchMenu *menu, u64 down, int delta, bool confirm, int old_focus)
{
    if (menu->char_spec && menu->char_spec->character_count > 0 &&
        (down & (HidNpadButton_L | HidNpadButton_R))) {
        int step = (down & HidNpadButton_R) ? 1 : -1;
        int total_modes = menu->char_spec->character_count + 1; // -1 (presets) + 0..N-1 (party)
        int cur = menu->char_index + 1;
        cur = (cur + step + total_modes) % total_modes;
        menu->char_index = cur - 1;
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
    if (menu->char_spec && menu->char_index >= 0) {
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
    if (menu->wait_release) {
        if (!held)
            menu->wait_release = false;
        return false;
    }
    if (down & HidNpadButton_B) {
        if (menu->page == REMAP_MENU || menu->page == EXIT_PROMPT || menu->page == MODIFIER_MENU) {
            menu->binding_delta = 0;
            menu->focus = menu->page == REMAP_MENU ? REMAP : menu->page == MODIFIER_MENU ? LIVE : EXIT;
            menu->page = GAME_MENU;
        } else
            resume(menu);
        return false;
    }
    int delta = down & HidNpadButton_AnyRight ? 1 : down & HidNpadButton_AnyLeft ? -1 : 0;
    if (menu->page == EXIT_PROMPT)
        return (down & HidNpadButton_A) != 0;
    int count = menu->page == REMAP_MENU ? PAD_ACTIONS : menu->page == MODIFIER_MENU ? modifier_row_count(menu) : MENU_ROWS;
    int old_focus = menu->focus;
    if ((down & HidNpadButton_AnyDown) && menu->focus + 1 < count)
        ++menu->focus;
    if ((down & HidNpadButton_AnyUp) && menu->focus > 0)
        --menu->focus;
    bool confirm = (down & HidNpadButton_A) != 0;
    if (menu->page == MODIFIER_MENU) {
        modifier_input(menu, down, delta, confirm, old_focus);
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
        if (delta || confirm) {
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
            menu->focus = menu->quick = 0;
            menu->char_index = -1;
            menu->page = MODIFIER_MENU;
            read_char_level(menu);
            read_variable(menu);
        }
        break;
    }
    return false;
}

static SDL_Color rgba(unsigned color)
{
    return (SDL_Color){color >> 16, color >> 8, color, 255};
}

static void rectangle(SDL_Renderer *renderer, SDL_Rect area, unsigned color, Uint8 alpha)
{
    SDL_Color c = rgba(color);
    SDL_SetRenderDrawColor(renderer, c.r, c.g, c.b, alpha);
    SDL_RenderFillRect(renderer, &area);
}

static void label(SDL_Renderer *renderer, const SwitchMenu *menu, const char *value, int x, int y, SDL_Color color)
{
    if (!menu->font)
        return;
    SDL_Surface *text = TTF_RenderUTF8_Blended(menu->font, switch_tr(menu->language, value), color);
    if (!text)
        return;
    SDL_Texture *texture = SDL_CreateTextureFromSurface(renderer, text);
    if (texture) {
        SDL_Rect target = {x, y, text->w, text->h};
        SDL_RenderCopy(renderer, texture, NULL, &target);
        SDL_DestroyTexture(texture);
    }
    SDL_FreeSurface(text);
}

void switch_menu_draw(SwitchMenu *menu, SDL_Renderer *renderer)
{
    if (!menu->font) {
        if (TTF_Init() != 0)
            return;
        menu->font = TTF_OpenFont(EUSHULLY_FONTS "/NotoSansCJK-Regular.ttc", 24);
        if (!menu->font) {
            TTF_Quit();
            return;
        }
        menu->colors = switch_colors(switch_pref_choice(EUSHULLY_SD_ROOT, "theme", SWITCH_THEMES),
                                     switch_pref_choice(EUSHULLY_SD_ROOT, "palette", SWITCH_PALETTES));
    }
    SDL_SetRenderDrawBlendMode(renderer, SDL_BLENDMODE_BLEND);
    rectangle(renderer, (SDL_Rect){0, 0, SWITCH_VIDEO_WIDTH, SWITCH_VIDEO_HEIGHT}, 0x080c15, 167);
    SDL_SetRenderDrawBlendMode(renderer, SDL_BLENDMODE_NONE);
    rectangle(renderer, (SDL_Rect){290, 108, 700, 504}, menu->colors.outline, 255);
    rectangle(renderer, (SDL_Rect){292, 110, 696, 500}, menu->colors.surface, 255);
    const SDL_Color ink = rgba(menu->colors.ink), accent = rgba(menu->colors.accent);
    const char *heading = menu->page == REMAP_MENU ? "Controller profile" :
        menu->page == MODIFIER_MENU ? "Live modifiers" :
        menu->page == EXIT_PROMPT ? "Return to the library?" : "In-game menu";
    label(renderer, menu, heading, 325, 130, accent);
    if (menu->page == MODIFIER_MENU) {
        if (menu->char_spec && menu->char_spec->character_count > 0) {
            char tab[96];
            if (menu->char_index >= 0) {
                const SwitchCharacter *ch = &menu->char_spec->characters[menu->char_index];
                const char *cname = menu->language == UI_JA ? ch->ja : menu->language == UI_ZH ? ch->zh : ch->en;
                if (menu->char_level_known && menu->char_level > 0)
                    snprintf(tab, sizeof(tab), "L/R: %s Lv.%" PRId64 " (%d/%d)", cname, menu->char_level, menu->char_index + 1, menu->char_spec->character_count);
                else
                    snprintf(tab, sizeof(tab), "L/R: %s (%d/%d)", cname, menu->char_index + 1, menu->char_spec->character_count);
            } else {
                snprintf(tab, sizeof(tab), "%s", switch_tr(menu->language, "L / R  Switch party character"));
            }
            label(renderer, menu, tab, 540, 130, ink);
        }
        int row_count = modifier_row_count(menu);
        int first = menu->focus / 5 * 5;
        for (int i = first; i < first + 5 && i < row_count; ++i) {
            int y = 183 + (i - first) * 51;
            if (i == menu->focus)
                rectangle(renderer, (SDL_Rect){315, y, 650, 45}, menu->colors.selected, 255);
            const char *row_label;
            if (menu->char_spec && menu->char_index >= 0) {
                const SwitchCharStat *st = &menu->char_spec->stats[i];
                row_label = menu->language == UI_JA ? st->ja : menu->language == UI_ZH ? st->zh : st->en;
            } else {
                const SwitchPreset *preset = i ? visible_preset_at(menu, i - 1) : NULL;
                row_label = !preset ? "Custom global integer" :
                    menu->language == UI_JA ? preset->ja : menu->language == UI_ZH ? preset->zh : preset->en;
            }
            label(renderer, menu, row_label, 335, y + 5, ink);
            char address[24];
            snprintf(address, sizeof(address), "0x%X", (unsigned)modifier_address(menu, i));
            label(renderer, menu, address, 805, y + 5, accent);
        }
        char value[160], number[40];
        snprintf(number, sizeof(number), "%" PRId64, menu->value);
        if (menu->value_known)
            snprintf(value, sizeof(value), switch_tr(menu->language, "Current: %s"), number);
        else
            snprintf(value, sizeof(value), "%s", switch_tr(menu->language, "Current: unavailable"));
        if ((menu->char_spec && menu->char_index >= 0) || menu->focus) {
            const SwitchPreset *preset = (menu->char_spec && menu->char_index >= 0)
                ? NULL
                : visible_preset_at(menu, menu->focus - 1);
            if ((menu->char_spec && menu->char_index >= 0) || preset) {
                size_t used = strlen(value);
                int64_t qv = (menu->char_spec && menu->char_index >= 0)
                    ? menu->char_spec->stats[menu->focus].values[menu->quick]
                    : preset->values[menu->quick];
                snprintf(number, sizeof(number), "%" PRId64, qv);
                snprintf(value + used, sizeof(value) - used, switch_tr(menu->language, "    /    Quick value: %s"), number);
            }
        }
        label(renderer, menu, value, 325, 457, accent);
        if (menu->status)
            label(renderer, menu, menu->status, 325, 500, ink);
    } else if (menu->page != EXIT_PROMPT) {
        const int count = menu->page == REMAP_MENU ? PAD_ACTIONS : MENU_ROWS;
        for (int i = 0; i < count; ++i) {
            int y = 180 + i * (menu->page == GAME_MENU ? 50 : 57);
            if (i == menu->focus)
                rectangle(renderer, (SDL_Rect){315, y, 650, 44}, menu->colors.selected, 255);
            label(renderer, menu, menu->page == REMAP_MENU ? switch_pad_actions[i] : options[i], 335, y + 8, ink);
            const char *value = NULL;
            char speed[16];
            if (menu->page == REMAP_MENU)
                value = switch_pad_buttons[i == menu->focus ?
                    switch_profile_candidate(menu->profile, i, menu->binding_delta) : menu->profile.button[i]];
            else if (i == SPEED) {
                snprintf(speed, sizeof(speed), "%d%%", menu->speed);
                value = speed;
            } else if (i == SKIP)
                value = !menu->skip_enabled ? "Disabled" : menu->latched_skip ? "On" : "Off";
            else if (i == LIVE && !menu->live_enabled)
                value = "Disabled";
            if (value)
                label(renderer, menu, value, 696, y + 8, accent);
        }
    }
    const char *footer = menu->page == EXIT_PROMPT ? "A  Confirm     B  Cancel" :
        menu->page == MODIFIER_MENU ? (((menu->char_spec && menu->char_index >= 0) || menu->focus)
                                   ? "← / →  Quick value   A  Apply   Y  Read   B  Back" :
                                   "X  Address   A  Write value   Y  Read   B  Back") :
        menu->page == REMAP_MENU ? (menu->write_failed ? "Could not save profile. Check the SD card." :
                                  "Left / Right  Change     A  Confirm     B  Back") :
        menu->write_failed ? "Could not save default speed." : "A  Select     Left / Right  Adjust     B  Resume";
    label(renderer, menu, footer, 325, 553, accent);
}

void switch_menu_close(SwitchMenu *menu)
{
    if (menu->font) {
        TTF_CloseFont(menu->font);
        menu->font = NULL;
        TTF_Quit();
    }
}
