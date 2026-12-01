#include "modifiers.h"
#include "preferences.h"

#include <string.h>

#define EUSHULLY_CATALOG_PRESETS
#include "online_catalog.h"

const SwitchPreset *switch_presets(const char *id, int *count)
{
    *count = 0;
    if (!id || !*id)
        return NULL;
    const SwitchPreset *first = NULL;
    for (size_t i = 0; i < sizeof(presets) / sizeof(*presets); ++i) {
        if (!strcmp(id, presets[i].id)) {
            if (!first)
                first = &presets[i];
            ++*count;
        } else if (first)
            break;
    }
    return first;
}

int switch_modifier_speed(const char *root, const char *game)
{
    int speed;
    if (switch_pref_read(root, game, "speed", &speed) && speed >= 50 && speed <= 800)
        return speed;
    return 100;
}

bool switch_modifier_enabled(const char *root, const char *key)
{
    int value;
    return !switch_pref_read(root, NULL, key, &value) || value != 0;
}
