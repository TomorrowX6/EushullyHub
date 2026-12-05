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

typedef enum {
    SWITCH_ITEM_DIRECT_1D = 0,
    SWITCH_ITEM_FACTION_2D = 1,
    SWITCH_ITEM_RESOURCES_7 = 2,
    SWITCH_ITEM_SLOT_WAREHOUSE = 3,
    SWITCH_ITEM_CARD_DECK_UNLOCK = 4,
} SwitchItemStorageMode;

typedef enum {
    SWITCH_BUCKET_MATERIAL = 0,
    SWITCH_BUCKET_CONSUMABLE = 1,
    SWITCH_BUCKET_EQUIPMENT = 2,
    SWITCH_BUCKET_KEY = 3,
    SWITCH_BUCKET_OTHER = 4,
    SWITCH_BUCKET_EXCLUDE = 5,
} SwitchItemBucket;

typedef enum {
    SWITCH_FIELD_ID = 0,
    SWITCH_FIELD_CAT = 1,
    SWITCH_FIELD_AUX = 2,
    SWITCH_FIELD_AUX2 = 3,
} SwitchItemField;

typedef struct {
    uint8_t field;
    uint8_t neg;
    int32_t lo;
    int32_t hi;
} SwitchItemAtom;

typedef struct {
    uint8_t result;
    uint8_t atom_count;
    int32_t cap_value;
    SwitchItemAtom atoms[4];
} SwitchItemClause;

typedef struct {
    int id;
    const char *zh, *ja, *en;
} SwitchFixedResource;

typedef struct {
    const char *id;
    const char *zh, *ja, *en;
    SwitchItemStorageMode storage_mode;
    int stock_base, stock_cap, min_id, max_id;
    int name_base, name_stride, name_offset;
    int cat_base, aux_base, aux2_base;
    int obtained_base, book_base;
    int faction_addr, faction_stride, default_faction;
    int slot_count, slot_rank_base, slot_flag_base, slot_dur_base, default_dur_base;
    int weapon_deck_base, action_deck_base, deck_slot_count;
    const SwitchFixedResource *fixed_entries;
    int fixed_count;
    const SwitchItemClause *classify_clauses;
    int classify_count;
    SwitchItemBucket default_bucket;
    const SwitchItemClause *cap_clauses;
    int cap_count;
} SwitchItemBankSpec;

typedef struct {
    const char *id;
    const SwitchItemBankSpec *banks;
    int bank_count;
} SwitchGameItemSpec;

const SwitchPreset *switch_presets(const char *id, int *count);
const SwitchCharacterSpec *switch_character_spec(const char *id);
const SwitchGameItemSpec *switch_item_spec(const char *id);
SwitchItemBucket switch_item_classify(const SwitchItemBankSpec *bank, int id, int64_t cat, int64_t aux, int64_t aux2);
int switch_item_cap(const SwitchItemBankSpec *bank, int id, int64_t cat, int64_t aux, int64_t aux2);
int switch_modifier_speed(const char *root, const char *game);
bool switch_modifier_enabled(const char *root, const char *key);

#endif
