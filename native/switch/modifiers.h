#ifndef EUSHULLY_SWITCH_MODIFIERS_H
#define EUSHULLY_SWITCH_MODIFIERS_H

#include <stdbool.h>
#include <stdint.h>

#define SWITCH_LIVE_MODIFIER "live-modifier"
#define SWITCH_CTRL_SKIP "ctrl-skip"

typedef struct {
    const char *id, *zh, *ja, *en;
    int address, value_count;
    int64_t values[3];
} SwitchPreset;

typedef struct {
    int id;
    const char *zh, *ja, *en;
} SwitchCharacter;

typedef struct {
    const char *zh, *ja, *en;
    int base_address, stride, value_count;
    int64_t values[3];
} SwitchCharStat;

typedef struct {
    const char *id;
    int min_char_id, max_char_id, level_base, flag_base;
    int active_mask, active_value, recruited_mask;
    const SwitchCharacter *characters;
    int character_count;
    const SwitchCharStat *stats;
    int stat_count;
} SwitchCharacterSpec;

const SwitchPreset *switch_presets(const char *id, int *count);
const SwitchCharacterSpec *switch_character_spec(const char *id);
int switch_modifier_speed(const char *root, const char *game);
bool switch_modifier_enabled(const char *root, const char *key);

#endif
