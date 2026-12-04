#ifndef EUSHULLY_SWITCH_RUNTIME_MENU_H
#define EUSHULLY_SWITCH_RUNTIME_MENU_H

#include "controller_profile.h"
#include "modifiers.h"
#include "preferences.h"

#include <SDL.h>
#include <SDL_ttf.h>
#include <switch.h>

typedef enum { IN_GAME, GAME_MENU, REMAP_MENU, EXIT_PROMPT, MODIFIER_MENU } SwitchMenuPage;
typedef struct {
    SwitchProfile profile;
    SwitchMenuPage page;
    const char *game;
    TTF_Font *font;
    int focus, speed, binding_delta;
    u64 pending_shoulder, shoulder_deadline;
    int shoulder_x, shoulder_y;
    int language;
    SwitchColors colors;
    bool latched_skip, wait_release, write_failed;
    const SwitchPreset *presets;
    int preset_count, quick, address;
    const SwitchCharacterSpec *char_spec;
    int char_index; // -1 = presets mode, 0..character_count-1 = party character mode
    int64_t value;
    int64_t char_level;
    bool live_enabled, skip_enabled, value_known, char_level_known;
    const char *status;
} SwitchMenu;

u64 switch_bound_button(const SwitchMenu *menu, PadAction action);
void switch_menu_open(SwitchMenu *menu);
bool switch_menu_input(SwitchMenu *menu, u64 down, u64 held);
void switch_menu_draw(SwitchMenu *menu, SDL_Renderer *renderer);
void switch_menu_close(SwitchMenu *menu);

#endif
