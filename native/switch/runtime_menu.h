#ifndef EUSHULLY_SWITCH_RUNTIME_MENU_H
#define EUSHULLY_SWITCH_RUNTIME_MENU_H

#include "controller_profile.h"
#include "modifiers.h"
#include "preferences.h"

#include <SDL.h>
#include <SDL_ttf.h>
#include <switch.h>

typedef enum { IN_GAME, GAME_MENU, REMAP_MENU, EXIT_PROMPT, MODIFIER_MENU, AUDIO_MENU } SwitchMenuPage;
typedef enum {
    MOD_MODE_PRESETS = 0,
    MOD_MODE_PARTY = 1,
    MOD_MODE_ITEMS = 2,
    MOD_MODE_SCANNER = 3,
} SwitchModifierMode;

typedef struct SwitchLiveItem SwitchLiveItem;

typedef struct {
    SwitchProfile profile;
    SwitchMenuPage page;
    const char *game;
    TTF_Font *font;
    TTF_Font *small_font;
    int focus, speed, binding_delta;
    u64 pending_shoulder, shoulder_deadline;
    int shoulder_x, shoulder_y;
    int language;
    SwitchColors colors;
    bool latched_skip, wait_release, write_failed, fps_overlay;
    const SwitchPreset *presets;
    int preset_count, quick, address;
    const SwitchCharacterSpec *char_spec;
    int char_index; // -1 = presets mode, 0..character_count-1 = party character mode
    int64_t value;
    int64_t char_level;
    bool live_enabled, skip_enabled, value_known, char_level_known;
    const char *status;
    SwitchModifierMode mod_mode;
    const SwitchGameItemSpec *item_spec;
    bool item_spec_resolved;
    int item_bank_index;
    int item_filter; // 0=Materials, 1=Consumables, 2=Equipment, 3=All
    int item_faction;
    int item_used_slots;
    SwitchLiveItem *live_items;
    int live_item_count;
    int live_item_cap;
    int *filtered_indices;
    int filtered_count;
    int filtered_cap;
    int scan_action;
    int64_t scan_target;
    int scan_limit;
    int scan_total;
    int scan_shown;
    bool scan_active;
    bool scan_has_target;
    int *scan_addrs;
    int64_t *scan_vals;
    char status_buf[128];
    SwitchMenuPage anim_page;
    SwitchModifierMode anim_mod_mode;
    int anim_mod_page;
    float anim_enter;
    float anim_focus_y;
    bool anim_focus_valid;
    bool anim_active;
    Uint64 anim_last_ms;
    int audio_vol[SWITCH_AUDIO_BUSES];
    bool audio_muted[SWITCH_AUDIO_BUSES];
    bool audio_loaded;
    bool shot_pending;
    char toast_msg[128];
    bool toast_error;
    Uint64 toast_until_ms;
} SwitchMenu;

u64 switch_bound_button(const SwitchMenu *menu, PadAction action);
void switch_menu_open(SwitchMenu *menu);
bool switch_menu_input(SwitchMenu *menu, u64 down, u64 held);
bool switch_menu_is_animating(const SwitchMenu *menu);
void switch_menu_draw(SwitchMenu *menu, SDL_Renderer *renderer, SDL_Surface *surface);
void switch_menu_close(SwitchMenu *menu);

#endif
