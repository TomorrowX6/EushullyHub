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

const SwitchCharacterSpec *switch_character_spec(const char *id)
{
    if (!id || !*id)
        return NULL;
    for (size_t i = 0; i < sizeof(char_specs) / sizeof(*char_specs); ++i) {
        if (!strcmp(id, char_specs[i].id))
            return &char_specs[i];
    }
    return NULL;
}

const SwitchGameItemSpec *switch_item_spec(const char *id)
{
    if (!id || !*id)
        return NULL;
    for (size_t i = 0; i < sizeof(item_specs) / sizeof(*item_specs); ++i) {
        if (!strcmp(id, item_specs[i].id))
            return &item_specs[i];
    }
    return NULL;
}

static bool clause_matches(const SwitchItemClause *clause, int id, int64_t cat, int64_t aux, int64_t aux2)
{
    for (uint8_t j = 0; j < clause->atom_count; ++j) {
        const SwitchItemAtom *atom = &clause->atoms[j];
        int64_t v = atom->field == SWITCH_FIELD_ID ? (int64_t)id
                  : atom->field == SWITCH_FIELD_CAT ? cat
                  : atom->field == SWITCH_FIELD_AUX ? aux : aux2;
        bool inside = v >= (int64_t)atom->lo && v <= (int64_t)atom->hi;
        if (atom->neg ? inside : !inside)
            return false;
    }
    return true;
}

SwitchItemBucket switch_item_classify(const SwitchItemBankSpec *bank, int id, int64_t cat, int64_t aux, int64_t aux2)
{
    if (!bank)
        return SWITCH_BUCKET_EXCLUDE;
    for (int i = 0; i < bank->classify_count; ++i) {
        if (clause_matches(&bank->classify_clauses[i], id, cat, aux, aux2))
            return (SwitchItemBucket)bank->classify_clauses[i].result;
    }
    return bank->default_bucket;
}

int switch_item_cap(const SwitchItemBankSpec *bank, int id, int64_t cat, int64_t aux, int64_t aux2)
{
    if (!bank)
        return 0;
    for (int i = 0; i < bank->cap_count; ++i) {
        if (clause_matches(&bank->cap_clauses[i], id, cat, aux, aux2))
            return bank->cap_clauses[i].cap_value;
    }
    return bank->stock_cap;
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
