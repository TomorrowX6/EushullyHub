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

const SwitchPreset *switch_presets(const char *id, int *count);
int switch_modifier_speed(const char *root, const char *game);
bool switch_modifier_enabled(const char *root, const char *key);

#endif
