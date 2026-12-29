#!/usr/bin/env bash
set -euo pipefail

cd -- "$(dirname -- "$0")"
tmp=$(mktemp -d)
trap 'rm -rf -- "$tmp"' EXIT
mkdir -p "$tmp/games/"{Zeta,Alpha,Mixed,Invalid/SYS4INI.BIN} "$tmp/empty"
mkdir -p "$tmp/games/Pending"
touch "$tmp/games/Pending/"{SYS4INI.BIN,.eushully-installing}
touch "$tmp/games/"{Zeta/sys3ini.bin,Alpha/Sys4Ini.Bin,Mixed/SYS3INI.BIN,Mixed/SYS4INI.BIN}
touch "$tmp/games/Not-A-Game"
mkdir -p "$tmp/games/Mixed/MAI/SC"
touch "$tmp/games/Alpha/cn_patch.marker"

python3 - <<'PY'
import json
import re
from pathlib import Path

table = Path("locale.c").read_text().split("translations[][3] = {", 1)[1].split("\n};", 1)[0]
keys = set()
printf = re.compile(r"%(?:%|[.0-9]*z?[sdfu])")
for line in table.splitlines():
    if not line.strip():
        continue
    values = json.loads("[" + line.strip().removesuffix(",")[1:-1] + "]")
    assert len(values) == 3 and all(isinstance(s, str) and s.strip() and "\ufffd" not in s for s in values), line
    en, ja, zh = values
    assert en not in keys, f"Duplicate Switch locale key: {en}"
    assert printf.findall(en) == printf.findall(ja) == printf.findall(zh), line
    keys.add(en)

managed = Path("../Ome.NativeHost")
for path in [*managed.glob("Switch*.cs"), managed / "NativeExports.cs"]:
    for match in re.finditer(r'UserError\(new \w+\("([^"]+)"(.*?)\)\)', path.read_text()):
        en, args = match.groups()
        if args:
            en = args.rsplit('"', 2)[-2]
        assert en in keys, f"{path}: missing Switch locale key: {en}"
print(f"Switch locale coverage: {len(keys)} keys in EN, JA, and ZH.")
PY

python3 gen_catalog.py ../.. "$tmp/online_catalog.h"
"${CC:-cc}" -std=c11 -D_POSIX_C_SOURCE=200809L -Wall -Wextra -Werror -I. -I"$tmp" library.c preferences.c controller_profile.c modifiers.c locale.c -x c - \
    -o "$tmp/test" <<'EOF'
#include "library.h"
#include "artwork_crop.h"
#include "locale.h"
#include "controller_profile.h"
#include "modifiers.h"
#include "preferences.h"
#include <assert.h>
#include <stdio.h>
#include <stdlib.h>
#include <string.h>

static int translation_checks, translated = 1;

static int detect_translation(const char *name)
{
    ++translation_checks;
    return translated && !strcmp(name, "Folder Z");
}

int main(int argc, char **argv)
{
    assert(argc == 4);
    assert(switch_has_translation("missing", 936));
    char path[PATH_MAX];
    snprintf(path, sizeof(path), "%s/Alpha", argv[1]);
    assert(switch_has_translation(path, 0) && !switch_has_translation(path, 932));
    snprintf(path, sizeof(path), "%s/Mixed", argv[1]);
    assert(switch_has_translation(path, 932));
    snprintf(path, sizeof(path), "%s/Zeta", argv[1]);
    assert(!switch_has_translation(path, 0));
    SwitchGame *games;
    size_t count;
    assert(switch_read_library(argv[1], &games, &count) == 0 && count == 3);
    assert(!strcmp(games[0].name, "Alpha") && games[0].system == 4);
    assert(!strcmp(games[1].name, "Mixed") && games[1].system == 4);
    assert(!strcmp(games[2].name, "Zeta") && games[2].system == 3);
    assert(switch_filter_library(games, count, "") == 3);
    assert(switch_filter_library(games, count, "missing") == 0);
    assert(switch_filter_library(games, count, "e") == 2);
    assert(!strcmp(games[0].name, "Mixed") && games[0].system == 4);
    assert(!strcmp(games[1].name, "Zeta") && games[1].system == 3);
    assert(switch_filter_library(games, 2, "IXeD") == 1 && !strcmp(games[0].name, "Mixed"));
    free(games);
    SwitchGame sortable[] = {
        {.name = "Custom"}, {.name = "Older", .catalog_order = 1, .release_year = 2008, .translated = 1},
        {.name = "Newer", .catalog_order = 2, .release_year = 2020},
    };
    switch_sort_library(sortable, 3, SWITCH_SORT_CATALOG);
    assert(!strcmp(sortable[0].name, "Older") && !strcmp(sortable[2].name, "Custom"));
    switch_sort_library(sortable, 3, SWITCH_SORT_RELEASE);
    assert(!strcmp(sortable[0].name, "Newer") && !strcmp(sortable[2].name, "Custom"));
    switch_sort_library(sortable, 3, SWITCH_SORT_NAME);
    assert(!strcmp(sortable[0].name, "Custom"));
    SwitchGame localized[] = {{.name = "Folder", .catalog_id = "bg0",
        .titles = {"Ikusa Megami ZERO", "戦女神ZERO", "战女神ZERO"}}};
    assert(switch_filter_library(localized, 1, "  megami  ") == 1);
    assert(switch_filter_library(localized, 1, "戦女神") == 1);
    assert(switch_filter_library(localized, 1, "　戦女神ZERO　 ") == 1);
    assert(switch_filter_library(localized, 1, "\xc2\xa0" "BG0" "\xe2\x80\xaf") == 1);
    assert(switch_filter_library(localized, 1, "　") == 1);
    assert(switch_filter_library(localized, 1, "战女神") == 1);
    assert(switch_filter_library(localized, 1, "BG0") == 1);
    SwitchGame copies[] = {{.name = "Folder A", .display_title = "戦女神ZERO"},
        {.name = "Folder B", .display_title = "戦女神ZERO"}, {.name = "Other"}};
    switch_mark_duplicate_titles(copies, 3);
    assert(copies[0].duplicate_title && copies[1].duplicate_title && !copies[2].duplicate_title);
    assert(switch_filter_library(copies, 3, "Folder B") == 1 && copies[0].duplicate_title);
    SwitchGame library[] = {{.name = "Folder A", .catalog_order = 1}, {.name = "Folder Z", .catalog_order = 1},
        {.name = "Other", .catalog_order = 2}};
    SwitchGame results[3];
    assert(switch_search_library(results, library, 3, "", SWITCH_SORT_NAME, detect_translation) == 3);
    assert(translation_checks == 0);
    assert(switch_search_library(results, library, 3, "Folder Z", SWITCH_SORT_CATALOG, detect_translation) == 1);
    assert(translation_checks == 1 && results[0].translated && results[0].source_index == 1);
    assert(switch_search_library(results, library, 3, "folder", SWITCH_SORT_CATALOG, detect_translation) == 2);
    assert(translation_checks == 2 && !strcmp(results[0].name, "Folder Z"));
    assert(switch_search_library(results, library, 3, "Folder A", SWITCH_SORT_CATALOG, detect_translation) == 1);
    assert(translation_checks == 2 && !results[0].translated && !library[2].translation_cached);
    library[1].translation_cached = 0;
    translated = 0;
    assert(switch_search_library(results, library, 3, "folder", SWITCH_SORT_CATALOG, detect_translation) == 2);
    assert(translation_checks == 3 && !strcmp(results[0].name, "Folder A"));
    assert(switch_pref_choice(argv[2], "theme", SWITCH_THEMES) == SWITCH_THEME_SYSTEM);
    assert(switch_download_concurrency(argv[2]) == 8);
    assert(switch_pref_write(argv[2], NULL, "download-concurrency", 4));
    assert(switch_download_concurrency(argv[2]) == 4);
    assert(switch_pref_write(argv[2], NULL, "download-concurrency", 30));
    assert(switch_download_concurrency(argv[2]) == 16);
    assert(switch_pref_write(argv[2], NULL, "download-concurrency", 0));
    assert(switch_download_concurrency(argv[2]) == 1);
    assert(switch_pref_write(argv[2], NULL, "theme", SWITCH_THEME_LIGHT));
    assert(switch_pref_choice(argv[2], "theme", SWITCH_THEMES) == SWITCH_THEME_LIGHT);
    assert(switch_pref_write(argv[2], NULL, "palette", SWITCH_PALETTES));
    assert(switch_pref_choice(argv[2], "palette", SWITCH_PALETTES) == 0);
    assert(switch_colors(SWITCH_THEME_LIGHT, 0).ink != switch_colors(SWITCH_THEME_DARK, 0).ink);
    assert(switch_colors(SWITCH_THEME_LIGHT, 0).accent != switch_colors(SWITCH_THEME_LIGHT, 1).accent);
    assert(switch_read_library(argv[2], &games, &count) == 0 && !games && !count);
    assert(switch_read_library(argv[3], &games, &count) == -1 && !games && !count);
    assert(switch_get_encoding(argv[2], NULL) == 0);
    assert(switch_set_encoding(argv[2], NULL, 932));
    assert(switch_get_encoding(argv[2], "Mixed") == 932);
    assert(switch_set_encoding(argv[2], "Mixed", 936));
    assert(switch_get_encoding(argv[2], "Mixed") == 936);
    assert(switch_set_encoding(argv[2], "Mixed", 65001));
    assert(switch_get_encoding(argv[2], "Mixed") == 65001);
    assert(switch_get_encoding(argv[2], "Alpha") == 932);
    assert(switch_set_encoding(argv[2], "Mixed", 0));
    assert(!switch_set_encoding(argv[2], "Mixed", 1252));
    assert(!switch_set_encoding(argv[2], "../invalid", 932));
    assert(switch_get_encoding(argv[2], "Mixed") == 0);
    /* Favorites & Filter Tabs */
    assert(!switch_is_favorite(argv[2], "Mixed"));
    assert(switch_set_favorite(argv[2], "Mixed", 1));
    assert(switch_is_favorite(argv[2], "Mixed") == 1);
    assert(!switch_is_favorite(argv[2], "Alpha"));
    assert(!switch_set_favorite(argv[2], "../bad", 1));
    assert(switch_set_favorite(argv[2], "Mixed", 0));
    assert(!switch_is_favorite(argv[2], "Mixed"));
    {
        SwitchGame tab_games[3] = {
            {.name = "A", .system = 4, .favorite = 1},
            {.name = "B", .system = 3, .favorite = 0},
            {.name = "C", .system = 0, .favorite = 0},
        };
        SwitchGame copy[3];
        memcpy(copy, tab_games, sizeof(tab_games));
        assert(switch_filter_tab_library(copy, 3, SWITCH_FILTER_ALL) == 3);
        memcpy(copy, tab_games, sizeof(tab_games));
        assert(switch_filter_tab_library(copy, 3, SWITCH_FILTER_FAVORITES) == 1 && !strcmp(copy[0].name, "A"));
        memcpy(copy, tab_games, sizeof(tab_games));
        assert(switch_filter_tab_library(copy, 3, SWITCH_FILTER_INSTALLED) == 2 && !strcmp(copy[1].name, "B"));
    }
    /* Audio Mixer Preferences */
    for (int b = 0; b < SWITCH_AUDIO_BUSES; ++b) {
        assert(switch_get_audio_volume(argv[2], b) == 100);
        assert(switch_get_audio_muted(argv[2], b) == 0);
    }
    assert(switch_set_audio_volume(argv[2], SWITCH_AUDIO_BUS_BGM, 65));
    assert(switch_get_audio_volume(argv[2], SWITCH_AUDIO_BUS_BGM) == 65);
    assert(switch_set_audio_volume(argv[2], SWITCH_AUDIO_BUS_SE, 150));
    assert(switch_get_audio_volume(argv[2], SWITCH_AUDIO_BUS_SE) == 100);
    assert(switch_set_audio_volume(argv[2], SWITCH_AUDIO_BUS_VOICE, -10));
    assert(switch_get_audio_volume(argv[2], SWITCH_AUDIO_BUS_VOICE) == 0);
    assert(!switch_set_audio_volume(argv[2], 99, 50));
    assert(switch_set_audio_muted(argv[2], SWITCH_AUDIO_BUS_MASTER, 1));
    assert(switch_get_audio_muted(argv[2], SWITCH_AUDIO_BUS_MASTER) == 1);
    assert(switch_set_audio_muted(argv[2], SWITCH_AUDIO_BUS_MASTER, 0));
    assert(switch_get_audio_muted(argv[2], SWITCH_AUDIO_BUS_MASTER) == 0);
    SwitchProfile profile = switch_profile_load(argv[2], NULL);
    assert(profile.button[PAD_CLICK] == PAD_A && profile.button[PAD_SKIP] == PAD_ZR);
    SwitchProfile preview = profile;
    assert(switch_profile_candidate(preview, PAD_CLICK, 1) == PAD_B);
    switch_profile_bind(&preview, PAD_CLICK, switch_profile_candidate(preview, PAD_CLICK, 2));
    assert(preview.button[PAD_CLICK] == PAD_X && preview.button[PAD_RIGHT_CLICK] == PAD_B);
    switch_profile_bind(&profile, PAD_CLICK, PAD_B);
    assert(profile.button[PAD_CLICK] == PAD_B && profile.button[PAD_RIGHT_CLICK] == PAD_A);
    assert(switch_profile_save(argv[2], NULL, profile));
    assert(switch_profile_load(argv[2], "Mixed").button[PAD_CLICK] == PAD_B);
    switch_profile_bind(&profile, PAD_SKIP, PAD_X);
    assert(switch_profile_save(argv[2], "Mixed", profile));
    assert(switch_profile_load(argv[2], "Mixed").button[PAD_SKIP] == PAD_X);
    assert(switch_profile_load(argv[2], "Alpha").button[PAD_SKIP] == PAD_ZR);
    profile.button[PAD_SKIP] = PAD_B;
    assert(!switch_profile_save(argv[2], "Mixed", profile));
    assert(switch_get_encoding(argv[2], "Alpha") == 932);
    int preset_count;
    const SwitchPreset *presets = switch_presets("bg0", &preset_count);
    assert(preset_count == 20 && presets[0].address == 0x8B159 && presets[0].values[0] == 100000);
    presets = switch_presets("rhapsody", &preset_count);
    int power = 0;
    while (power < preset_count && presets[power].address != 0x9A201)
        ++power;
    assert(power < preset_count && presets[power].value_count == 3);
    assert(presets[power].values[0] == 15 && presets[power].values[1] == 30 && presets[power].values[2] == 40);
    presets = switch_presets("soukai2", &preset_count);
    assert(preset_count == 7 && presets[0].address == 0x046D && presets[0].value_count == 3 && presets[0].values[0] == -5);
    assert(presets[1].address == 0x046E && presets[1].value_count == 2 && presets[1].values[0] == 0 && presets[1].values[1] == 1);
    assert(switch_presets("unknown", &preset_count) == NULL && preset_count == 0);
    const SwitchCharacterSpec *fukan_party = switch_character_spec("fukan");
    assert(fukan_party != NULL && fukan_party->character_count == 34 && fukan_party->stat_count == 9);
    assert(fukan_party->flag_base == 0x11DE7D && fukan_party->stats[2].base_address == 0xBD386 && fukan_party->stats[2].stride == 7);
    assert(switch_character_spec("unknown") == NULL);
    static const char *const item_game_ids[20] = {
        "bg0", "verita", "himegari", "kamidori", "arterial", "koukaku", "ladea", "rhapsody", "sankai",
        "amayui", "fukan", "tenmei", "labyrinth", "hyakusen", "tayuuta", "mahou", "meishoku", "kuutei", "genrin2", "bg2"
    };
    int total_banks = 0;
    for (int i = 0; i < 20; ++i) {
        const SwitchGameItemSpec *sp = switch_item_spec(item_game_ids[i]);
        assert(sp != NULL && sp->bank_count >= 1);
        total_banks += sp->bank_count;
    }
    assert(total_banks == 24);
    const SwitchItemBankSpec *hyakusen_items = &switch_item_spec("hyakusen")->banks[0];
    assert(switch_item_classify(hyakusen_items, 1, 3, 0, 3) == SWITCH_BUCKET_EXCLUDE);
    assert(switch_item_classify(hyakusen_items, 211, 3, 1, 3) == SWITCH_BUCKET_MATERIAL);
    assert(switch_item_classify(hyakusen_items, 1, 1, 1, 1) == SWITCH_BUCKET_KEY && switch_item_cap(hyakusen_items, 1, 1, 1, 1) == 1);
    assert(switch_item_classify(hyakusen_items, 1999, 21, 1, 8) == SWITCH_BUCKET_EXCLUDE);
    assert(switch_item_spec("eien") == NULL && switch_item_spec("soukai1") == NULL && switch_item_spec("soukai2") == NULL && switch_item_spec("verita-gaiden") == NULL);
    const SwitchItemBankSpec *verita_items = &switch_item_spec("verita")->banks[0];
    assert(switch_item_classify(verita_items, 1, 30, 3, 0) == SWITCH_BUCKET_MATERIAL);
    assert(switch_item_classify(verita_items, 1, 31, 3, 0) == SWITCH_BUCKET_CONSUMABLE);
    assert(switch_item_classify(verita_items, 1, 0, 1, 0) == SWITCH_BUCKET_KEY && switch_item_cap(verita_items, 1, 0, 1, 0) == 1);
    const SwitchItemBankSpec *fukan_items = &switch_item_spec("fukan")->banks[0];
    assert(switch_item_classify(fukan_items, 1, 2, 2, 0) == SWITCH_BUCKET_EXCLUDE);
    assert(switch_item_classify(fukan_items, 1, 3, 1, 0) == SWITCH_BUCKET_MATERIAL);
    const SwitchItemBankSpec *rhapsody_medals = &switch_item_spec("rhapsody")->banks[0];
    assert(switch_item_classify(rhapsody_medals, 1, 2, 1, 0) == SWITCH_BUCKET_EXCLUDE);
    assert(switch_item_cap(rhapsody_medals, 1, 2, 0, 1) == 1 && switch_item_cap(rhapsody_medals, 1, 2, 0, 0) == 99);
    const SwitchItemBankSpec *sankai_res = &switch_item_spec("sankai")->banks[0];
    assert(sankai_res->storage_mode == SWITCH_ITEM_RESOURCES_7 && sankai_res->fixed_count == 7);
    const SwitchItemBankSpec *tayuuta_wh = &switch_item_spec("tayuuta")->banks[0];
    assert(tayuuta_wh->storage_mode == SWITCH_ITEM_SLOT_WAREHOUSE && tayuuta_wh->slot_count == 500 && tayuuta_wh->default_dur_base == 0x125E2F);
    const SwitchItemBankSpec *kuutei_cards = &switch_item_spec("kuutei")->banks[0];
    assert(kuutei_cards->storage_mode == SWITCH_ITEM_CARD_DECK_UNLOCK && kuutei_cards->weapon_deck_base == 0x3D53);
    const SwitchItemBankSpec *bg2_items = &switch_item_spec("bg2")->banks[0];
    assert(switch_item_classify(bg2_items, 350, 4, 0, 0) == SWITCH_BUCKET_KEY && switch_item_cap(bg2_items, 350, 4, 0, 0) == 1);
    assert(switch_item_classify(bg2_items, 200, 6, 0, 0) == SWITCH_BUCKET_MATERIAL && switch_item_cap(bg2_items, 200, 6, 0, 0) == 99);
    assert(switch_modifier_speed(argv[2], "Mixed") == 100);
    assert(switch_pref_write(argv[2], "Mixed", "speed", 150));
    assert(switch_modifier_speed(argv[2], "Mixed") == 150 && switch_modifier_speed(argv[2], "Alpha") == 100);
    assert(switch_modifier_enabled(argv[2], SWITCH_CTRL_SKIP));
    assert(switch_pref_write(argv[2], NULL, SWITCH_CTRL_SKIP, 0));
    assert(!switch_modifier_enabled(argv[2], SWITCH_CTRL_SKIP));
    assert(switch_language(argv[2]) == UI_EN);
    assert(switch_set_language(argv[2], UI_JA) && switch_language(argv[2]) == UI_JA);
    assert(!strcmp(switch_tr(UI_JA, "Settings"), "設定"));
    assert(switch_set_language(argv[2], UI_ZH) && switch_language(argv[2]) == UI_ZH);
    assert(!strcmp(switch_tr(UI_ZH, "Settings"), "设置"));
    assert(!switch_set_language(argv[2], UI_LANGUAGES));
    SwitchCrop wide = switch_artwork_crop(600, 200, 252, 216);
    SwitchCrop tall = switch_artwork_crop(200, 600, 252, 216);
    assert(wide.x == 183 && wide.y == 0 && wide.w == 233 && wide.h == 200);
    assert(tall.x == 0 && tall.y == 214 && tall.w == 200 && tall.h == 171);
}
EOF
"$tmp/test" "$tmp/games" "$tmp/empty" "$tmp/missing"

"${CC:-cc}" -std=c11 -D_POSIX_C_SOURCE=200809L -Wall -Wextra -Werror -I. mono_tls_fix.c -x c - \
    -o "$tmp/test_tls" <<'EOF'
#include <assert.h>
#include <stdint.h>
#include <stdio.h>
#include <stdlib.h>

typedef uint32_t Mutex;
typedef int32_t s32;

extern int32_t mono_tls_key_thread;
extern int32_t mono_tls_key_jit_tls;
extern int32_t mono_tls_key_domain;
extern int32_t mono_tls_key_sgen_thread_info;
extern int32_t mono_tls_key_lmf_addr;
extern int32_t mono_tls_offsets[5];
extern void mono_tls_init_gc_keys(void);
extern void mono_tls_init_runtime_keys(void);
extern void *mono_tls_get_thread_extern(void);
extern void *mono_tls_get_jit_tls_extern(void);
extern void *mono_tls_get_domain_extern(void);
extern void *mono_tls_get_sgen_thread_info_extern(void);
extern void *mono_tls_get_lmf_addr_extern(void);
extern int mono_native_tls_alloc(int32_t *key, void *destructor);
extern void mono_native_tls_free(int32_t key);
extern int mono_native_tls_set_value(int32_t key, void *value);
extern void *mono_native_tls_get_value(int32_t key);

static void (*g_slot_dtor)(void *);
static void *g_slot_val;
static int g_alloc_count;

void switch_tls_test_mutex_lock(Mutex *m) { assert(m); ++*m; }
void switch_tls_test_mutex_unlock(Mutex *m) { assert(m && *m > 0); --*m; }
s32 switch_tls_test_alloc(void (*destructor)(void *))
{
    g_slot_dtor = destructor;
    ++g_alloc_count;
    return 0;
}
void *switch_tls_test_get(s32 slot_id) { assert(slot_id == 0); return g_slot_val; }
void switch_tls_test_set(s32 slot_id, void *value) { assert(slot_id == 0); g_slot_val = value; }

static void simulate_thread_exit(void)
{
    void *old = g_slot_val;
    g_slot_val = NULL;
    if (old && g_slot_dtor)
        g_slot_dtor(old);
}

static int32_t g_key_early_sibling;
static int32_t g_key_info;
static int32_t g_key_sibling;
static int g_null_dtor_calls;
static int g_info_dtor_calls;
static void *g_seen_early_sibling_in_dtor;
static void *g_seen_domain_in_dtor;
static void *g_seen_sibling_in_dtor;

static void info_dtor(void *arg)
{
    if (!arg) {
        ++g_null_dtor_calls;
        return;
    }
    ++g_info_dtor_calls;
    // Mirrors Mono's thread_info_key_dtor: re-stores arg while unregistering, reads earlier & later
    // destructor-less sibling TLS keys (including mono_tls_key_domain), then clears to NULL.
    assert(mono_native_tls_set_value(g_key_info, arg));
    assert(mono_native_tls_get_value(g_key_info) == arg);
    g_seen_early_sibling_in_dtor = mono_native_tls_get_value(g_key_early_sibling);
    g_seen_domain_in_dtor = mono_tls_get_domain_extern();
    g_seen_sibling_in_dtor = mono_native_tls_get_value(g_key_sibling);
    assert(mono_native_tls_set_value(g_key_info, NULL));
}

static int g_recycled_dtor_calls;
static void recycled_dtor(void *arg)
{
    (void)arg;
    ++g_recycled_dtor_calls;
}

int main(void)
{
    mono_tls_init_gc_keys();
    mono_tls_init_runtime_keys();
    for (int i = 0; i < 5; ++i)
        assert(mono_tls_offsets[i] == -1);
    assert(g_alloc_count == 1);

    // Allocate an earlier destructor-less sibling BEFORE g_key_info (lower key index)
    // to ensure the destructor pass preserves destructor-less keys until the block is freed.
    assert(mono_native_tls_alloc(&g_key_early_sibling, NULL));
    assert(mono_native_tls_alloc(&g_key_info, (void *)info_dtor));
    assert(mono_native_tls_alloc(&g_key_sibling, NULL));
    assert(g_key_early_sibling < g_key_info && g_key_info < g_key_sibling);

    // Thread 1: never sets g_key_info, only sets another key. Exit must NEVER invoke info_dtor(NULL).
    int marker = 42;
    assert(mono_native_tls_set_value(mono_tls_key_domain, &marker));
    assert(mono_tls_get_domain_extern() == &marker);
    simulate_thread_exit();
    assert(g_null_dtor_calls == 0 && g_info_dtor_calls == 0);
    assert(g_slot_val == NULL);

    // Thread 2: sets g_key_info and then clears it to NULL (like mono_thread_info_detach). Must NOT invoke info_dtor.
    int thread_info = 7;
    assert(mono_native_tls_set_value(g_key_info, &thread_info));
    assert(mono_native_tls_set_value(g_key_info, NULL));
    simulate_thread_exit();
    assert(g_null_dtor_calls == 0 && g_info_dtor_calls == 0);

    // Thread 3: exits while g_key_info is still set. Must invoke info_dtor(&thread_info) with
    // both earlier (mono_tls_key_domain, g_key_early_sibling) and later sibling keys visible.
    int early_sibling = 55;
    int sibling = 99;
    assert(mono_native_tls_set_value(mono_tls_key_domain, &marker));
    assert(mono_native_tls_set_value(g_key_early_sibling, &early_sibling));
    assert(mono_native_tls_set_value(g_key_sibling, &sibling));
    assert(mono_native_tls_set_value(g_key_info, &thread_info));
    simulate_thread_exit();
    assert(g_null_dtor_calls == 0 && g_info_dtor_calls == 1);
    assert(g_seen_domain_in_dtor == &marker);
    assert(g_seen_early_sibling_in_dtor == &early_sibling);
    assert(g_seen_sibling_in_dtor == &sibling);
    assert(g_slot_val == NULL);

    // Thread 4 (SW-05): recycled key slot must NOT return stale value or invoke new destructor on old pointer.
    int32_t k_old = -1, k_new = -1;
    int stale_val = 1234;
    assert(mono_native_tls_alloc(&k_old, NULL));
    assert(mono_native_tls_set_value(k_old, &stale_val));
    assert(mono_native_tls_get_value(k_old) == &stale_val);
    mono_native_tls_free(k_old);
    assert(mono_native_tls_alloc(&k_new, (void *)recycled_dtor));
    assert(k_new == k_old);
    assert(mono_native_tls_get_value(k_new) == NULL);
    simulate_thread_exit();
    assert(g_recycled_dtor_calls == 0);
    mono_native_tls_free(k_new);

    // Same recycled-slot test when thread exits WITHOUT calling get_value first.
    assert(mono_native_tls_alloc(&k_old, NULL));
    assert(mono_native_tls_set_value(k_old, &stale_val));
    mono_native_tls_free(k_old);
    assert(mono_native_tls_alloc(&k_new, (void *)recycled_dtor));
    assert(k_new == k_old);
    simulate_thread_exit();
    assert(g_recycled_dtor_calls == 0);
    mono_native_tls_free(k_new);

    mono_native_tls_free(g_key_early_sibling);
    mono_native_tls_free(g_key_info);
    mono_native_tls_free(g_key_sibling);
    return 0;
}
EOF
"$tmp/test_tls"

PNG_CFLAGS=""
PNG_LIBS=""
if command -v pkg-config >/dev/null 2>&1 && pkg-config --exists libpng; then
    PNG_CFLAGS="-DEUSHULLY_HAVE_LIBPNG=1 $(pkg-config --cflags libpng)"
    PNG_LIBS="$(pkg-config --libs libpng)"
fi

ARCH_CRC_FLAGS=""
if "${CC:-cc}" -std=c11 -march=armv8-a+crc -x c - -o "$tmp/crc_probe" <<<'int main(void){return 0;}' 2>/dev/null; then
    ARCH_CRC_FLAGS="-march=armv8-a+crc"
fi

"${CC:-cc}" -std=c11 -O3 $ARCH_CRC_FLAGS -D_POSIX_C_SOURCE=200809L -Wall -Wextra -Werror -I. $PNG_CFLAGS \
    switch_raster.c switch_codecs.c -x c - -lm $PNG_LIBS \
    -o "$tmp/test_raster" <<'EOF'
#include "switch_raster.h"
#include <assert.h>
#include <math.h>
#include <stdint.h>
#include <stdio.h>
#include <stdlib.h>
#include <string.h>
#include <time.h>

#ifdef EUSHULLY_HAVE_LIBPNG
#include <png.h>
#endif

// Verify exact 64-bit struct layouts match NativeExports.cs Sequential structs (zero implicit padding).
_Static_assert(sizeof(SwitchBlitArgs) == 120, "SwitchBlitArgs size mismatch");
_Static_assert(sizeof(SwitchFillArgs) == 88, "SwitchFillArgs size mismatch");
_Static_assert(sizeof(SwitchPolygonVertex) == 20, "SwitchPolygonVertex size mismatch");
_Static_assert(sizeof(SwitchPolygonArgs) == 72, "SwitchPolygonArgs size mismatch");
_Static_assert(sizeof(SwitchBufferOpArgs) == 48, "SwitchBufferOpArgs size mismatch");
_Static_assert(sizeof(SwitchGlyphArgs) == 96, "SwitchGlyphArgs size mismatch");
_Static_assert(sizeof(SwitchLzssArgs) == 24, "SwitchLzssArgs size mismatch");
_Static_assert(sizeof(SwitchAgfConvertArgs) == 64, "SwitchAgfConvertArgs size mismatch");
_Static_assert(sizeof(SwitchPngDecodeArgs) == 40, "SwitchPngDecodeArgs size mismatch");
_Static_assert(sizeof(SwitchSurfaceOpArgs) == 136, "SwitchSurfaceOpArgs size mismatch");
_Static_assert(sizeof(SwitchLeafArgs) == 136, "SwitchLeafArgs size mismatch");
_Static_assert(sizeof(SwitchNativeAccelTable) == 96, "SwitchNativeAccelTable size mismatch");
_Static_assert(SWITCH_NATIVE_ACCEL_ABI_VERSION == 4, "SWITCH_NATIVE_ACCEL_ABI_VERSION must be 4");
_Static_assert(SWITCH_BUF_REVEAL_RECTS == 8, "SWITCH_BUF_REVEAL_RECTS must be 8");
_Static_assert(SWITCH_BUF_SET_CLIP_RECT == 9, "SWITCH_BUF_SET_CLIP_RECT must be 9");
_Static_assert(SWITCH_SURF_MOSAIC_RECT == 10, "SWITCH_SURF_MOSAIC_RECT must be 10");

// Pin SWITCH_BLEND_* enum values to match C# Ome.Engine.Devices/Model/BlendKind.cs EXACTLY!
_Static_assert(SWITCH_BLEND_OPAQUE == 0, "SWITCH_BLEND_OPAQUE must match BlendKind.Opaque (0)");
_Static_assert(SWITCH_BLEND_ALPHA == 1, "SWITCH_BLEND_ALPHA must match BlendKind.Alpha (1)");
_Static_assert(SWITCH_BLEND_ADDITIVE == 2, "SWITCH_BLEND_ADDITIVE must match BlendKind.Additive (2)");
_Static_assert(SWITCH_BLEND_SUBTRACTIVE == 3, "SWITCH_BLEND_SUBTRACTIVE must match BlendKind.Subtractive (3)");
_Static_assert(SWITCH_BLEND_COPY == 4, "SWITCH_BLEND_COPY must match BlendKind.Copy (4)");
_Static_assert(SWITCH_BLEND_COPY_ALL == 5, "SWITCH_BLEND_COPY_ALL must match BlendKind.CopyAll (5)");

static uint8_t ref_unorm(float v) {
    return v <= 0.0f ? 0u : (v >= 255.0f ? 255u : (uint8_t)(v + 0.5f));
}
static uint8_t ref_frag_unorm(float v) {
    return ref_unorm(floorf(v * (4096.0f / 255.0f)) * (255.0f / 4096.0f));
}
static uint32_t ref_crc32_msb(const uint8_t *d, int len) {
    uint32_t crc = 0xffffffffu;
    for (int i = 0; i < len; i++) {
        crc ^= (uint32_t)d[i] << 24;
        for (int b = 0; b < 8; b++)
            crc = (crc & 0x80000000u) ? ((crc << 1) ^ 0x04c11db7u) : (crc << 1);
    }
    return ~crc;
}
static double now_ms(void) {
    struct timespec ts;
    clock_gettime(CLOCK_MONOTONIC, &ts);
    return (double)ts.tv_sec * 1000.0 + (double)ts.tv_nsec / 1e6;
}

static uint32_t ref_leaf_unit_byte(float v) {
    if (!(v > 0.0f)) return 0u;
    if (v >= 1.0f) return 255u;
    return (uint32_t)(v * 255.0f + 0.5f);
}

static int32_t ref_csharp_lower_leaf(const SwitchLeafArgs *args, SwitchPolygonVertex *out_verts) {
    float hr = args->rot_roll * 0.5f, sr = sinf(hr), cr = cosf(hr);
    float hp = args->rot_pitch * 0.5f, sp = sinf(hp), cp = cosf(hp);
    float hy = args->rot_yaw * 0.5f, sy_q = sinf(hy), cy_q = cosf(hy);
    float qx = cy_q*sp*cr + sy_q*cp*sr;
    float qy = sy_q*cp*cr - cy_q*sp*sr;
    float qz = cy_q*cp*sr - sy_q*sp*cr;
    float qw = cy_q*cp*cr + sy_q*sp*sr;
    float xx = qx*qx, yy = qy*qy, zz = qz*qz;
    float xy = qx*qy, wz = qz*qw, xz = qz*qx, wy = qy*qw, yz = qy*qz, wx = qx*qw;
    float rm[16] = {
        1.0f - 2.0f*(yy + zz), 2.0f*(xy + wz),        2.0f*(xz - wy),        0.0f,
        2.0f*(xy - wz),        1.0f - 2.0f*(zz + xx), 2.0f*(yz + wx),        0.0f,
        2.0f*(xz + wy),        2.0f*(yz - wx),        1.0f - 2.0f*(yy + xx), 0.0f,
        0.0f,                  0.0f,                  0.0f,                  1.0f,
    };
    float w[16] = {
        args->scale*rm[0], args->scale*rm[1], args->scale*rm[2],  0.0f,
        args->scale*rm[4], args->scale*rm[5], args->scale*rm[6],  0.0f,
        args->scale*rm[8], args->scale*rm[9], args->scale*rm[10], 0.0f,
        args->pos_x,       args->pos_y,       args->pos_z,        1.0f,
    };
    float cm[16];
    const float *vp = args->view_proj_m;
    for (int r = 0; r < 4; r++) {
        for (int c = 0; c < 4; c++) {
            cm[r*4 + c] = w[r*4+0]*vp[0+c] + w[r*4+1]*vp[4+c] + w[r*4+2]*vp[8+c] + w[r*4+3]*vp[12+c];
        }
    }
    float inv_scale = (args->scale != 0.0f) ? (1.0f / args->scale) : 0.0f;
    if (!isfinite(inv_scale)) inv_scale = 0.0f;

    int32_t vc = args->vertex_count;
    float *sx = malloc((size_t)vc * sizeof(float));
    float *sy = malloc((size_t)vc * sizeof(float));
    uint8_t *ind = malloc((size_t)vc);
    float *lr = malloc((size_t)vc * sizeof(float));
    float *lg = malloc((size_t)vc * sizeof(float));
    float *lb = malloc((size_t)vc * sizeof(float));
    assert(sx && sy && ind && lr && lg && lb);
    for (int32_t i = 0; i < vc; i++) {
        const float *v = args->vertices + (size_t)i * 6u;
        float cx = v[0]*cm[0] + v[1]*cm[4] + v[2]*cm[8]  + cm[12];
        float cy = v[0]*cm[1] + v[1]*cm[5] + v[2]*cm[9]  + cm[13];
        float cz = v[0]*cm[2] + v[1]*cm[6] + v[2]*cm[10] + cm[14];
        float cw = v[0]*cm[3] + v[1]*cm[7] + v[2]*cm[11] + cm[15];
        ind[i] = (cw > 0.0f && cz >= 0.0f && cz <= cw) ? 1u : 0u;
        if (ind[i]) {
            float x = cx / cw, y = cy / cw;
            sx[i] = (1.0f + x) * args->viewport_w / 2.0f + 0.5f;
            sy[i] = (1.0f - y) * args->viewport_h / 2.0f + 0.5f;
        }
        float tnx = (v[3]*rm[0] + v[4]*rm[4] + v[5]*rm[8])  * inv_scale;
        float tny = (v[3]*rm[1] + v[4]*rm[5] + v[5]*rm[9])  * inv_scale;
        float tnz = (v[3]*rm[2] + v[4]*rm[6] + v[5]*rm[10]) * inv_scale;
        float r = args->amb_r, g = args->amb_g, b = args->amb_b;
        for (int32_t l = 0; l < args->light_count; l++) {
            const float *lp = args->lights + (size_t)l * 6u;
            float lit = tnx*lp[0] + tny*lp[1] + tnz*lp[2];
            if (lit > 0.0f) { r += lp[3]*lit; g += lp[4]*lit; b += lp[5]*lit; }
        }
        lr[i] = r; lg[i] = g; lb[i] = b;
    }
    uint32_t lc = args->leaf_color_argb;
    float tr = ((lc >> 16) & 0xffu) / 255.0f;
    float tg = ((lc >> 8) & 0xffu) / 255.0f;
    float tb = (lc & 0xffu) / 255.0f;
    float ta = (lc >> 24) / 255.0f;
    int32_t emitted = 0;
    for (int32_t t = 0; t < args->triangle_count; t++) {
        int32_t i0 = args->indices[t*3 + 0];
        int32_t i1 = args->indices[t*3 + 1];
        int32_t i2 = args->indices[t*3 + 2];
        if (i0 < 0 || i0 >= vc || i1 < 0 || i1 >= vc || i2 < 0 || i2 >= vc) continue;
        if (!ind[i0] || !ind[i1] || !ind[i2]) continue;
        float x0 = sx[i0], y0 = sy[i0], x1 = sx[i1], y1 = sy[i1], x2 = sx[i2], y2 = sy[i2];
        if ((x1 - x0)*(y2 - y0) - (y1 - y0)*(x2 - x0) <= 0.0f) continue;
        float min_x = fminf(x0, fminf(x1, x2)), max_x = fmaxf(x0, fmaxf(x1, x2));
        float min_y = fminf(y0, fminf(y1, y2)), max_y = fmaxf(y0, fmaxf(y1, y2));
        if (max_x < 0.0f || min_x >= args->viewport_w || max_y < 0.0f || min_y >= args->viewport_h) continue;
        if (ceilf(min_x - 0.5f) > floorf(max_x - 0.5f) || ceilf(min_y - 0.5f) > floorf(max_y - 0.5f)) continue;
        int32_t mi = args->tri_materials ? args->tri_materials[t] : 0;
        if (mi < 0 || mi >= args->material_count) continue;
        if (emitted + 3 > args->out_cap) break;
        const float *m = args->materials + (size_t)mi * 7u;
        uint32_t ahi = ref_leaf_unit_byte(m[3] * args->fade * ta) << 24;
        int32_t idx3[3] = { i0, i1, i2 };
        float xs[3] = { x0, x1, x2 }, ys[3] = { y0, y1, y2 };
        for (int c = 0; c < 3; c++) {
            int32_t vi = idx3[c];
            uint32_t argb = ahi
                | (ref_leaf_unit_byte((m[4] + m[0]*lr[vi]) * tr) << 16)
                | (ref_leaf_unit_byte((m[5] + m[1]*lg[vi]) * tg) << 8)
                |  ref_leaf_unit_byte((m[6] + m[2]*lb[vi]) * tb);
            out_verts[emitted++] = (SwitchPolygonVertex){ xs[c], ys[c], argb, 0.0f, 0.0f };
        }
    }
    free(sx); free(sy); free(ind); free(lr); free(lg); free(lb);
    return emitted;
}

#ifdef EUSHULLY_HAVE_LIBPNG
typedef struct { uint8_t buf[4096]; size_t len; } PngBuf;
static void png_mem_write(png_structp p, png_bytep data, png_size_t len) {
    PngBuf *b = (PngBuf *)png_get_io_ptr(p);
    assert(b->len + len <= sizeof(b->buf));
    memcpy(b->buf + b->len, data, len);
    b->len += len;
}
static void png_mem_flush(png_structp p) { (void)p; }
static void make_test_png(PngBuf *out, int w, int h, int color_type, const uint8_t *rows_data, int row_stride) {
    out->len = 0;
    png_structp p = png_create_write_struct(PNG_LIBPNG_VER_STRING, NULL, NULL, NULL);
    png_infop info = png_create_info_struct(p);
    assert(p && info);
    assert(!setjmp(png_jmpbuf(p)));
    png_set_write_fn(p, out, png_mem_write, png_mem_flush);
    png_set_IHDR(p, info, (png_uint_32)w, (png_uint_32)h, 8, color_type,
                 PNG_INTERLACE_NONE, PNG_COMPRESSION_TYPE_DEFAULT, PNG_FILTER_TYPE_DEFAULT);
    png_write_info(p, info);
    png_bytep rows[16];
    for (int y = 0; y < h; y++) rows[y] = (png_bytep)(rows_data + y * row_stride);
    png_write_image(p, rows);
    png_write_end(p, NULL);
    png_destroy_write_struct(&p, &info);
}
#endif

int main(void)
{
    // 1. Verify color-key baking & buffer ops
    uint8_t ck[16] = {
        0x11, 0x22, 0x33, 0xff,
        0x11, 0x22, 0x34, 0xff,
        0x11, 0x22, 0x33, 0x80,
        0x00, 0x00, 0x00, 0xff,
    };
    SwitchBufferOpArgs bargs = { .dst = ck, .op = SWITCH_BUF_BAKE_COLORKEY, .byte_len = 16, .arg64 = 0x112233 };
    switch_accel_buffer_op(&bargs);
    assert(ck[3] == 0 && ck[7] == 255 && ck[11] == 0 && ck[15] == 255);

    // HAS_NON_OPAQUE_ALPHA + SET_ALPHA_OPAQUE + FILL_U32 + MOSAIC + CRC32
    bargs = (SwitchBufferOpArgs){ .src = ck, .op = SWITCH_BUF_HAS_NON_OPAQUE_ALPHA, .byte_len = 16 };
    assert(switch_accel_buffer_op(&bargs) == 1);
    bargs = (SwitchBufferOpArgs){ .dst = ck, .op = SWITCH_BUF_SET_ALPHA_OPAQUE, .byte_len = 16 };
    switch_accel_buffer_op(&bargs);
    bargs = (SwitchBufferOpArgs){ .src = ck, .op = SWITCH_BUF_HAS_NON_OPAQUE_ALPHA, .byte_len = 16 };
    assert(switch_accel_buffer_op(&bargs) == 0);

    uint8_t fbuf[32];
    bargs = (SwitchBufferOpArgs){ .dst = fbuf, .op = SWITCH_BUF_FILL_U32, .byte_len = 32, .arg0 = (int32_t)0xff996633u };
    switch_accel_buffer_op(&bargs);
    assert(fbuf[0] == 0x33 && fbuf[1] == 0x66 && fbuf[2] == 0x99 && fbuf[3] == 0xff);
    assert(fbuf[28] == 0x33 && fbuf[31] == 0xff);

    uint8_t mos[4 * 4 * 4];
    for (int i = 0; i < 16; i++) { mos[i*4] = (uint8_t)(i*10); mos[i*4+1] = 1; mos[i*4+2] = 2; mos[i*4+3] = 255; }
    bargs = (SwitchBufferOpArgs){ .dst = mos, .op = SWITCH_BUF_MOSAIC, .arg0 = 4, .arg1 = 4, .arg2 = 2 };
    switch_accel_buffer_op(&bargs);
    assert(mos[0] == 0 && mos[4] == 0 && mos[16] == 0 && mos[20] == 0);
    assert(mos[8] == 20 && mos[12] == 20 && mos[24] == 20 && mos[28] == 20);

    const uint8_t crc_in[9] = "123456789";
    bargs = (SwitchBufferOpArgs){ .src = crc_in, .op = SWITCH_BUF_CRC32_REFLECTED, .byte_len = 9 };
    assert((uint32_t)switch_accel_buffer_op(&bargs) == 0xCBF43926u);
    bargs = (SwitchBufferOpArgs){ .src = crc_in, .op = SWITCH_BUF_CRC32_MSB, .byte_len = 9 };
    assert((uint32_t)switch_accel_buffer_op(&bargs) == ref_crc32_msb(crc_in, 9));

    // 2. Verify unmodulated translated blit AND P0-2 white-multiply parity (multiply_tint=1, tint=0xFFFFFF)
    uint8_t dst[16] = { 10, 20, 30, 255,  40, 50, 60, 255,  70, 80, 90, 255,  100, 110, 120, 255 };
    uint8_t dst_mul[16];
    memcpy(dst_mul, dst, sizeof(dst));
    uint8_t src[16] = { 200, 150, 100, 255,  1, 2, 3, 0,  200, 100, 50, 128,  5, 6, 7, 255 };
    SwitchBlitArgs bl = {
        .dst = dst, .src = src, .dst_w = 4, .dst_h = 1, .src_w = 4, .src_h = 1,
        .width = 4, .height = 1, .m_xx = 1, .m_yy = 1, .tint = 0, .opacity = 1.0f,
        .multiply_tint = 0, .blend = SWITCH_BLEND_ALPHA,
    };
    switch_accel_blit_rgba(&bl);
    SwitchBlitArgs bl_white = bl;
    bl_white.dst = dst_mul; bl_white.tint = 0xffffff; bl_white.multiply_tint = 1;
    switch_accel_blit_rgba(&bl_white);
    assert(memcmp(dst, dst_mul, sizeof(dst)) == 0);
    assert(dst[0] == 200 && dst[4] == 40 && dst[12] == 5);
    float a = 128.0f / 255.0f;
    assert(dst[8] == ref_unorm(200.0f * a + 70.0f * (1.0f - a)));

    // Additive & Subtractive NEON span parity (16 pixels to cover NEON + scalar tail)
    uint8_t adst[16 * 4], sdst[16 * 4], asrc[16 * 4];
    for (int i = 0; i < 16; i++) {
        adst[i*4] = 100; adst[i*4+1] = 200; adst[i*4+2] = 50; adst[i*4+3] = 255;
        sdst[i*4] = 100; sdst[i*4+1] = 200; sdst[i*4+2] = 50; sdst[i*4+3] = 255;
        asrc[i*4] = 120; asrc[i*4+1] = 100; asrc[i*4+2] = 80; asrc[i*4+3] = (i & 1) ? 255 : 128;
    }
    SwitchBlitArgs badd = { .dst = adst, .src = asrc, .dst_w = 16, .dst_h = 1, .src_w = 16, .src_h = 1,
                            .width = 16, .height = 1, .m_xx = 1, .m_yy = 1, .tint = 0xffffff, .opacity = 1.0f,
                            .multiply_tint = 1, .blend = SWITCH_BLEND_ADDITIVE };
    switch_accel_blit_rgba(&badd);
    assert(adst[4] == 220 && adst[5] == 255 && adst[6] == 130); // opaque additive saturated
    assert(adst[0] == 160 && adst[1] == 250 && adst[2] == 90);  // alpha 128 additive
    SwitchBlitArgs bsub = badd; bsub.dst = sdst; bsub.blend = SWITCH_BLEND_SUBTRACTIVE;
    switch_accel_blit_rgba(&bsub);
    assert(sdst[4] == 0 && sdst[5] == 100 && sdst[6] == 0);
    assert(sdst[0] == 40 && sdst[1] == 150 && sdst[2] == 10);

    // 3. Verify FragmentUnorm edge case (13 * 128 / 255 = 6.53 -> 6)
    assert(ref_frag_unorm(13.0f * 128.0f / 255.0f) == 6);
    uint8_t mdst[4] = {0, 0, 0, 255}, msrc[4] = {13, 0, 0, 255};
    switch_raster_blit_rgba(mdst, 1, 1, msrc, 1, 1, 0, 0, 1, 1, 1, 0, 0, 1, 0, 0, 0x800000, 0.0f, 1.0f, 1, SWITCH_BLEND_COPY);
    assert(mdst[0] == 6 && mdst[3] == 255);

    // 4. Verify single-pointer fill + transition blend + polygon rasterizer
    uint8_t fdst[64] = {0};
    SwitchFillArgs fa = { .dst = fdst, .dst_w = 4, .dst_h = 4, .width = 2, .height = 2,
                          .m_xx = 1, .m_yy = 1, .m_tx = 1, .m_ty = 1, .color = 0x336699, .opacity = 1.0f };
    switch_accel_fill_rgba(&fa);
    assert(fdst[(1 * 4 + 1) * 4 + 0] == 0x33 && fdst[(1 * 4 + 1) * 4 + 1] == 0x66 && fdst[(1 * 4 + 1) * 4 + 2] == 0x99);
    assert(fdst[0] == 0);

    uint8_t tsrc[16] = {20, 40, 60, 255, 20, 40, 60, 255, 20, 40, 60, 255, 20, 40, 60, 255};
    uint8_t tdst[16] = {220, 240, 160, 255, 220, 240, 160, 255, 220, 240, 160, 255, 220, 240, 160, 255};
    switch_raster_blend_transition(tdst, tsrc, 16, 128);
    assert(tdst[0] == 120 && tdst[1] == 140 && tdst[2] == 110 && tdst[3] == 255);

    // Polygon: untextured flat + 1-tex flat + 2-tex + Gouraud
    uint8_t pdst[8 * 8 * 4];
    memset(pdst, 0, sizeof(pdst));
    SwitchPolygonVertex tri[3] = {
        { .x = 0.0f, .y = 0.0f, .argb = 0xff4080c0u, .u = 0.0f, .v = 0.0f },
        { .x = 8.0f, .y = 0.0f, .argb = 0xff4080c0u, .u = 1.0f, .v = 0.0f },
        { .x = 0.0f, .y = 8.0f, .argb = 0xff4080c0u, .u = 0.0f, .v = 1.0f },
    };
    SwitchPolygonArgs pa = { .dst = pdst, .vertices = tri, .dst_w = 8, .dst_h = 8,
                             .vertex_count = 3, .blend = SWITCH_POLY_BLEND_ALPHA, .opacity = 1.0f };
    switch_accel_draw_polygon(&pa);
    assert(pdst[(1 * 8 + 1) * 4 + 0] == 0x40 && pdst[(1 * 8 + 1) * 4 + 1] == 0x80 && pdst[(1 * 8 + 1) * 4 + 2] == 0xc0);
    assert(pdst[(7 * 8 + 7) * 4 + 3] == 0);
    // Textured polygon with second texture fallback (first==NULL, second!=NULL)
    uint8_t ptex[4] = { 200, 100, 50, 255 };
    memset(pdst, 0, sizeof(pdst));
    pa.first = NULL; pa.second = ptex; pa.second_w = 1; pa.second_h = 1;
    tri[0].argb = tri[1].argb = tri[2].argb = 0xffffffffu;
    switch_accel_draw_polygon(&pa);
    assert(pdst[(1 * 8 + 1) * 4 + 0] == 200 && pdst[(1 * 8 + 1) * 4 + 1] == 100 && pdst[(1 * 8 + 1) * 4 + 2] == 50);

    // 5. Verify Glyph compositor (Mode-3 multi-offset outline + main fill, Sixteenths & Seventeenths)
    uint8_t gdst[16 * 16 * 4];
    memset(gdst, 0, sizeof(gdst));
    uint8_t gcov[4] = { 16, 8, 8, 16 };
    int32_t offs[4] = { -1, 0, 1, 0 };
    SwitchGlyphArgs ga = {
        .dst = gdst, .coverage = gcov, .offsets_xy = offs,
        .dst_w = 16, .dst_h = 16, .mask_w = 2, .mask_h = 2, .mask_stride = 2,
        .origin_x = 0, .origin_y = 2, .baseline_x = 4, .baseline_y = 4,
        .offset_count = 2, .monochrome = 0, .coverage_shift = 0, .coverage_alpha_mode = 0,
        .draw_main = 1, .effect_rgb = 0x102030, .text_rgb = 0xffffff,
    };
    assert(switch_accel_draw_glyph(&ga) == 1);
    // (3,2) gets effect outline at full coverage=16 -> alpha 255, rgb=(0x10,0x20,0x30)
    assert(gdst[(2 * 16 + 3) * 4 + 0] == 0x10 && gdst[(2 * 16 + 3) * 4 + 3] == 255);
    // (4,2) gets main fill at full coverage=16 -> opaque white
    assert(gdst[(2 * 16 + 4) * 4 + 0] == 255 && gdst[(2 * 16 + 4) * 4 + 1] == 255 && gdst[(2 * 16 + 4) * 4 + 3] == 255);

    // 6. Verify LZSS decoder (literal + back-ref + truncated errors)
    // Control 0x07 (bits 0,1,2 literals 'A','B','C'; bit 3 back-ref pos=0xfee len=5 -> "ABCAB")
    uint8_t lz_in[6] = { 0x07, 'A', 'B', 'C', 0xee, 0xf2 };
    uint8_t lz_out[8] = {0};
    SwitchLzssArgs lza = { .src = lz_in, .dst = lz_out, .src_len = 6, .expected_size = 8 };
    assert(switch_accel_lzss_decode(&lza) == 0);
    assert(memcmp(lz_out, "ABCABCAB", 8) == 0);
    lza.src_len = 2; // truncated literal
    assert(switch_accel_lzss_decode(&lza) == -2);
    lza.src_len = 5; // truncated back-ref
    assert(switch_accel_lzss_decode(&lza) == -3);

    // 7. Verify AGF/BMP unpacker (24bpp + 32bpp + 8bpp + 4bpp, NEON >= 8px wide)
    uint8_t bgr24[10 * 3], a_map[10], out_agf[10 * 4];
    for (int x = 0; x < 10; x++) { bgr24[x*3] = (uint8_t)(x*20); bgr24[x*3+1] = (uint8_t)(x*10); bgr24[x*3+2] = (uint8_t)(x*5); a_map[x] = (uint8_t)(100 + x); }
    SwitchAgfConvertArgs aga = { .src = bgr24, .alpha = a_map, .dst = out_agf,
                                 .width = 10, .height = 1, .src_stride = 30, .bpp = 24, .has_alpha = 1 };
    switch_accel_agf_convert(&aga);
    for (int x = 0; x < 10; x++) {
        assert(out_agf[x*4] == (uint8_t)(x*5) && out_agf[x*4+1] == (uint8_t)(x*10)
            && out_agf[x*4+2] == (uint8_t)(x*20) && out_agf[x*4+3] == (uint8_t)(100 + x));
    }
    uint32_t pal[16] = { 0xff112233u, 0xff445566u };
    uint8_t idx4[2] = { 0x01, 0x10 };
    SwitchAgfConvertArgs ag4 = { .src = idx4, .palette = pal, .dst = out_agf,
                                 .width = 4, .height = 1, .src_stride = 2, .bpp = 4, .has_alpha = 0 };
    switch_accel_agf_convert(&ag4);
    assert(out_agf[0] == 0x33 && out_agf[4] == 0x66 && out_agf[8] == 0x66 && out_agf[12] == 0x33);

    // 8. Verify libpng PNG decoder (or -2 fallback when built without libpng)
#ifdef EUSHULLY_HAVE_LIBPNG
    uint8_t png_rgba_in[4 * 4 * 4];
    for (int i = 0; i < 16; i++) {
        png_rgba_in[i*4] = (uint8_t)(i * 15); png_rgba_in[i*4+1] = (uint8_t)(255 - i * 10);
        png_rgba_in[i*4+2] = (uint8_t)(i * 7); png_rgba_in[i*4+3] = (uint8_t)(128 + i * 8);
    }
    PngBuf pbuf;
    make_test_png(&pbuf, 4, 4, PNG_COLOR_TYPE_RGBA, png_rgba_in, 16);
    uint8_t png_out[4 * 4 * 4] = {0};
    SwitchPngDecodeArgs pda = { .png_bytes = pbuf.buf, .png_len = (int)pbuf.len, .probe_only = 1 };
    assert(switch_accel_png_decode(&pda) == 0 && pda.out_w == 4 && pda.out_h == 4);
    pda.out_rgba = png_out; pda.out_cap = -1; pda.probe_only = 0;
    assert(switch_accel_png_decode(&pda) == -2); // SW-03: negative out_cap must not wrap to huge uint64_t
    pda.out_cap = 0;
    assert(switch_accel_png_decode(&pda) == -2);
    pda.out_cap = (int)sizeof(png_out) - 1;
    assert(switch_accel_png_decode(&pda) == -2);
    pda.out_cap = (int)sizeof(png_out);
    assert(switch_accel_png_decode(&pda) == 0);
    assert(memcmp(png_rgba_in, png_out, sizeof(png_rgba_in)) == 0);
    // Corrupt last CRC byte -> must reject with -1!
    pbuf.buf[pbuf.len - 1] ^= 0xff;
    assert(switch_accel_png_decode(&pda) == -1);
#else
    uint8_t dummy_png[8] = { 0x89, 'P', 'N', 'G', 0x0d, 0x0a, 0x1a, 0x0a };
    SwitchPngDecodeArgs pda = { .png_bytes = dummy_png, .png_len = 8, .probe_only = 1 };
    assert(switch_accel_png_decode(&pda) == -2);
#endif

    // 9. Verify RgbaSurfaceOps & MovieMaskSurface kernels
    uint8_t s_dst[16 * 4], s_src[16 * 4], s_bg[16 * 4], s_mask[16];
    memset(s_dst, 0, sizeof(s_dst));
    SwitchSurfaceOpArgs sa = { .dst = s_dst, .op = SWITCH_SURF_FILL_RECT, .dst_w = 16, .dst_h = 1,
                               .dx = 0, .dy = 0, .dw = 16, .dh = 1, .alpha = 255, .color = 0x204060 };
    assert(switch_accel_surface_op(&sa) == 1 && s_dst[0] == 0x20 && s_dst[63] == 255);
    memcpy(s_src, s_dst, sizeof(s_src));
    memcpy(s_bg, s_dst, sizeof(s_bg));
    for (int i = 0; i < 16; i++) { s_src[i*4] = 200; s_src[i*4+1] = 100; s_src[i*4+2] = 50; s_src[i*4+3] = 255; s_mask[i] = 128; }
    sa = (SwitchSurfaceOpArgs){ .dst = s_dst, .src = s_src, .op = SWITCH_SURF_TINT_RECT,
                                .dst_w = 16, .dst_h = 1, .src_w = 16, .src_h = 1,
                                .dx = 0, .dy = 0, .dw = 16, .dh = 1, .alpha = 8, .color = 0x000000 };
    assert(switch_accel_surface_op(&sa) == 1 && s_dst[0] == 100 && s_dst[1] == 50 && s_dst[2] == 25);
    sa = (SwitchSurfaceOpArgs){ .dst = s_dst, .src = s_src, .bg = s_bg, .mask = s_mask,
                                .op = SWITCH_SURF_MASKED_BLEND_OVER,
                                .dst_w = 16, .dst_h = 1, .src_w = 16, .src_h = 1, .bg_w = 16, .bg_h = 1,
                                .mask_w = 16, .mask_h = 1, .sw = 16, .sh = 1 };
    assert(switch_accel_surface_op(&sa) == 1 && s_dst[0] == 116);
    uint8_t m_ext[16] = {0};
    sa = (SwitchSurfaceOpArgs){ .dst = m_ext, .src = s_src, .op = SWITCH_SURF_MOVIE_MASK_EXTRACT,
                                .dst_w = 16, .dst_h = 1, .src_w = 16, .src_h = 1 };
    assert(switch_accel_surface_op(&sa) == 1 && m_ext[0] == 100 && m_ext[15] == 100);
    sa = (SwitchSurfaceOpArgs){ .dst = s_dst, .src = s_src, .mask = m_ext, .op = SWITCH_SURF_MOVIE_MASK_APPLY,
                                .dst_w = 16, .dst_h = 1, .mask_w = 16, .mask_h = 1 };
    assert(switch_accel_surface_op(&sa) == 1 && s_dst[3] == (uint8_t)(((((255u<<24)|(200u<<16)|(100u<<8)|50u)>>8)*100u)>>24));
    // SW-03: negative src dimensions must safely return 0 (no signed->unsigned wrap)
    sa = (SwitchSurfaceOpArgs){ .dst = s_dst, .src = s_src, .op = SWITCH_SURF_SCALE_BLIT_ALPHA_KEY,
                                .dst_w = 16, .dst_h = 1, .src_w = -1, .src_h = -1,
                                .sw = 16, .sh = 1, .dw = 16, .dh = 1, .clip_r = 16, .clip_b = 1 };
    assert(switch_accel_surface_op(&sa) == 0);

    // SWITCH_SURF_MOSAIC_RECT (both in-place src==NULL and two-surface src!=NULL, opaque=0/1, edge validation)
    {
        uint8_t m_src[8 * 8 * 4], m_dst[8 * 8 * 4], m_exp[8 * 8 * 4];
        for (int y = 0; y < 8; y++) {
            for (int x = 0; x < 8; x++) {
                uint8_t *p = m_src + (y * 8 + x) * 4;
                p[0] = (uint8_t)(x * 30 + y); p[1] = (uint8_t)(y * 25 + x);
                p[2] = (uint8_t)(x + y * 10); p[3] = (uint8_t)(50 + x * 20);
            }
        }
        // In-place sub-rect (2, 1, 5x5) with dot=3, opaque=1
        memcpy(m_dst, m_src, sizeof(m_src));
        memcpy(m_exp, m_src, sizeof(m_src));
        for (int y = 0; y < 5; y++) {
            for (int x = 0; x < 5; x++) {
                int sy = 1 + (y - y % 3), sx = 2 + (x - x % 3);
                const uint8_t *sp = m_src + (sy * 8 + sx) * 4;
                uint8_t *dp = m_exp + ((1 + y) * 8 + (2 + x)) * 4;
                dp[0] = sp[0]; dp[1] = sp[1]; dp[2] = sp[2]; dp[3] = 255;
            }
        }
        sa = (SwitchSurfaceOpArgs){ .dst = m_dst, .op = SWITCH_SURF_MOSAIC_RECT,
                                    .dst_w = 8, .dst_h = 8, .dx = 2, .dy = 1, .dw = 5, .dh = 5,
                                    .alpha = 3, .flags = 1 };
        assert(switch_accel_surface_op(&sa) == 1);
        assert(memcmp(m_dst, m_exp, sizeof(m_dst)) == 0);
        // Invalid dot=0 or OOB rect must safely return 0
        sa.alpha = 0; assert(switch_accel_surface_op(&sa) == 0);
        sa.alpha = 3; sa.dx = 5; assert(switch_accel_surface_op(&sa) == 0);
    }

    // 10. Verify direct framebuffer present + letterbox cache reset + FPS HUD
    const int W = 1280, H = 720;
    uint8_t *fb = calloc((size_t)W * H * 4, 1);
    uint8_t *bg = malloc((size_t)W * H * 4);
    uint8_t *sprite = malloc((size_t)600 * 680 * 4);
    uint8_t *ui = malloc((size_t)W * 200 * 4);
    uint8_t *canvas = malloc((size_t)W * H * 4);
    uint8_t *c800 = malloc((size_t)800 * 600 * 4);
    assert(fb && bg && sprite && ui && canvas && c800);
    for (int i = 0; i < W * H * 4; i += 4) { bg[i] = 30; bg[i+1] = 60; bg[i+2] = 90; bg[i+3] = 255; }
    for (int i = 0; i < 600 * 680 * 4; i += 4) {
        sprite[i] = 200; sprite[i+1] = 160; sprite[i+2] = 140;
        sprite[i+3] = ((i >> 2) % 7 == 0) ? 0 : (((i >> 2) % 5 == 0) ? 180 : 255);
    }
    for (int i = 0; i < W * 200 * 4; i += 4) { ui[i] = 20; ui[i+1] = 25; ui[i+2] = 40; ui[i+3] = 192; }
    for (int i = 0; i < 800 * 600 * 4; i += 4) { c800[i] = 10; c800[i+1] = 200; c800[i+2] = 50; c800[i+3] = 255; }

    switch_raster_present_reset_letterbox_cache();
    switch_raster_present_rgba(fb, W, H, W * 4, c800, 800, 600, 160, 0, 960, 720, 1, 640, 360);
    assert(fb[0] == 0 && fb[1] == 0 && fb[2] == 0);
    assert(fb[(360 * W + 160) * 4 + 1] == 200);
    assert(fb[(360 * W + 640) * 4 + 0] == 255 && fb[(360 * W + 640) * 4 + 1] == 255);
    assert(fb[(360 * W + 1200) * 4 + 1] == 0);

    // SW-09: Edge crosshair spills into left letterbox bar -> must invalidate cache so next frame clears it!
    switch_raster_present_rgba(fb, W, H, W * 4, c800, 800, 600, 160, 0, 960, 720, 1, 162, 360);
    assert(fb[(360 * W + 158) * 4 + 0] == 255); // crosshair white arm in left letterbox bar
    switch_raster_present_rgba(fb, W, H, W * 4, c800, 800, 600, 160, 0, 960, 720, 0, 640, 360);
    assert(fb[(360 * W + 158) * 4 + 0] == 0 && fb[(360 * W + 158) * 4 + 3] == 0); // no ghosting!

    // SW-09: FPS HUD rendered in left letterbox bar -> must invalidate cache so next frame clears it!
    switch_raster_draw_hud_text(fb, W, H, W * 4, 12, 12, "60 FPS | S:4.2 P:1.1ms");
    assert(fb[(14 * W + 14) * 4 + 3] == 255);
    switch_raster_present_rgba(fb, W, H, W * 4, c800, 800, 600, 160, 0, 960, 720, 0, 640, 360);
    assert(fb[(14 * W + 14) * 4 + 0] == 0 && fb[(14 * W + 14) * 4 + 3] == 0); // no HUD ghosting!

    // SW-09: Explicit switch_raster_present_invalidate_letterbox(fb) forces re-clear on cached buffer.
    fb[(10 * W + 10) * 4 + 0] = 0xAA;
    switch_raster_present_invalidate_letterbox(fb);
    switch_raster_present_rgba(fb, W, H, W * 4, c800, 800, 600, 160, 0, 960, 720, 0, 640, 360);
    assert(fb[(10 * W + 10) * 4 + 0] == 0);

    // 10b. Verify literal C# BlendKind IDs 3 (Subtractive), 4 (Copy), 5 (CopyAll) across
    //      integer-translated, subpixel-translated, axis-scaled, and rotated blits (save thumbnail fix!).
    {
        uint8_t src_b[16 * 16 * 4];
        for (int y = 0; y < 16; y++) {
            for (int x = 0; x < 16; x++) {
                uint8_t *p = src_b + (y * 16 + x) * 4;
                p[0] = 200; p[1] = 120; p[2] = 60;
                p[3] = (x < 8) ? 0u : 255u; // left half alpha=0 with non-zero RGB, right half alpha=255
            }
        }
        uint8_t rt[32 * 32 * 4];

        // Integer-translated: CopyAll (5) onto zero-cleared RT copies RGB even where a==0 (and even at opacity=0!)
        memset(rt, 0, sizeof(rt));
        switch_raster_blit_rgba(rt, 32, 32, src_b, 16, 16, 0, 0, 16, 16,
                                1, 0, 0, 1, 0, 0, 0xffffff, 0.0f, 1.0f, 1, 5);
        assert(rt[(4 * 32 + 2) * 4 + 0] == 200 && rt[(4 * 32 + 2) * 4 + 1] == 120 &&
               rt[(4 * 32 + 2) * 4 + 2] == 60  && rt[(4 * 32 + 2) * 4 + 3] == 0);
        assert(rt[(4 * 32 + 12) * 4 + 0] == 200 && rt[(4 * 32 + 12) * 4 + 3] == 255);
        memset(rt, 0, sizeof(rt));
        switch_raster_blit_rgba(rt, 32, 32, src_b, 16, 16, 0, 0, 16, 16,
                                1, 0, 0, 1, 0, 0, 0xffffff, 0.0f, 0.0f, 1, 5);
        assert(rt[(4 * 32 + 2) * 4 + 0] == 200 && rt[(4 * 32 + 2) * 4 + 3] == 0);

        // Integer-translated: Copy (4) onto pre-filled RT copies a>0 and skips a==0
        for (int i = 0; i < 32 * 32 * 4; i += 4) { rt[i] = 10; rt[i+1] = 20; rt[i+2] = 30; rt[i+3] = 255; }
        switch_raster_blit_rgba(rt, 32, 32, src_b, 16, 16, 0, 0, 16, 16,
                                1, 0, 0, 1, 0, 0, 0xffffff, 0.0f, 1.0f, 1, 4);
        assert(rt[(4 * 32 + 2) * 4 + 0] == 10 && rt[(4 * 32 + 2) * 4 + 3] == 255);
        assert(rt[(4 * 32 + 12) * 4 + 0] == 200 && rt[(4 * 32 + 12) * 4 + 3] == 255);

        // Integer-translated: Subtractive (3) subtracts from destination
        for (int i = 0; i < 32 * 32 * 4; i += 4) { rt[i] = 240; rt[i+1] = 150; rt[i+2] = 50; rt[i+3] = 255; }
        switch_raster_blit_rgba(rt, 32, 32, src_b, 16, 16, 0, 0, 16, 16,
                                1, 0, 0, 1, 0, 0, 0xffffff, 0.0f, 1.0f, 1, 3);
        assert(rt[(4 * 32 + 2) * 4 + 0] == 240); // a==0 skipped
        assert(rt[(4 * 32 + 12) * 4 + 0] == 40 && rt[(4 * 32 + 12) * 4 + 1] == 30 && rt[(4 * 32 + 12) * 4 + 2] == 0);

        // Axis-aligned scaled: CopyAll (5) preserves RGB on a==0 texels (fixes scaled save thumbnail!)
        memset(rt, 0, sizeof(rt));
        switch_raster_blit_rgba(rt, 32, 32, src_b, 16, 16, 0, 0, 16, 16,
                                2.0, 0, 0, 2.0, 0, 0, 0xffffff, 0.0f, 1.0f, 1, 5);
        assert(rt[(8 * 32 + 4) * 4 + 0] == 200 && rt[(8 * 32 + 4) * 4 + 1] == 120 &&
               rt[(8 * 32 + 4) * 4 + 2] == 60  && rt[(8 * 32 + 4) * 4 + 3] == 0);
        assert(rt[(8 * 32 + 24) * 4 + 0] == 200 && rt[(8 * 32 + 24) * 4 + 3] == 255);

        // Axis-aligned scaled: Copy (4) skips a==0, copies a>0; Subtractive (3) subtracts
        for (int i = 0; i < 32 * 32 * 4; i += 4) { rt[i] = 220; rt[i+1] = 180; rt[i+2] = 40; rt[i+3] = 255; }
        switch_raster_blit_rgba(rt, 32, 32, src_b, 16, 16, 0, 0, 16, 16,
                                2.0, 0, 0, 2.0, 0, 0, 0xffffff, 0.0f, 1.0f, 1, 4);
        assert(rt[(8 * 32 + 4) * 4 + 0] == 220);
        assert(rt[(8 * 32 + 24) * 4 + 0] == 200 && rt[(8 * 32 + 24) * 4 + 1] == 120);
        for (int i = 0; i < 32 * 32 * 4; i += 4) { rt[i] = 220; rt[i+1] = 180; rt[i+2] = 40; rt[i+3] = 255; }
        switch_raster_blit_rgba(rt, 32, 32, src_b, 16, 16, 0, 0, 16, 16,
                                2.0, 0, 0, 2.0, 0, 0, 0xffffff, 0.0f, 1.0f, 1, 3);
        assert(rt[(8 * 32 + 4) * 4 + 0] == 220);
        assert(rt[(8 * 32 + 24) * 4 + 0] == 20 && rt[(8 * 32 + 24) * 4 + 1] == 60 && rt[(8 * 32 + 24) * 4 + 2] == 0);

        // Rotated (90 deg): CopyAll (5) preserves RGB on a==0, Copy (4) skips a==0, Subtractive (3) subtracts
        memset(rt, 0, sizeof(rt));
        switch_raster_blit_rgba(rt, 32, 32, src_b, 16, 16, 0, 0, 16, 16,
                                0.0, 1.0, -1.0, 0.0, 24.0, 4.0, 0xffffff, 0.0f, 1.0f, 1, 5);
        // (u=2, v=4) -> dst (x = 24 - 4 = 20, y = 4 + 2 = 6), a==0, RGB=(200,120,60)
        assert(rt[(6 * 32 + 20) * 4 + 0] == 200 && rt[(6 * 32 + 20) * 4 + 1] == 120 && rt[(6 * 32 + 20) * 4 + 3] == 0);
        // (u=12, v=4) -> dst (x = 20, y = 16), a==255
        assert(rt[(16 * 32 + 20) * 4 + 0] == 200 && rt[(16 * 32 + 20) * 4 + 3] == 255);
        for (int i = 0; i < 32 * 32 * 4; i += 4) { rt[i] = 220; rt[i+1] = 180; rt[i+2] = 40; rt[i+3] = 255; }
        switch_raster_blit_rgba(rt, 32, 32, src_b, 16, 16, 0, 0, 16, 16,
                                0.0, 1.0, -1.0, 0.0, 24.0, 4.0, 0xffffff, 0.0f, 1.0f, 1, 4);
        assert(rt[(6 * 32 + 20) * 4 + 0] == 220 && rt[(16 * 32 + 20) * 4 + 0] == 200);
        for (int i = 0; i < 32 * 32 * 4; i += 4) { rt[i] = 220; rt[i+1] = 180; rt[i+2] = 40; rt[i+3] = 255; }
        switch_raster_blit_rgba(rt, 32, 32, src_b, 16, 16, 0, 0, 16, 16,
                                0.0, 1.0, -1.0, 0.0, 24.0, 4.0, 0xffffff, 0.0f, 1.0f, 1, 3);
        assert(rt[(6 * 32 + 20) * 4 + 0] == 220 && rt[(16 * 32 + 20) * 4 + 0] == 20 && rt[(16 * 32 + 20) * 4 + 2] == 0);

        // effective_mul fix: multiply_tint=1, tint=0xFFFFFF, strength=1.0f MUST NOT wash RGB toward white!
        uint8_t em_dst1[16 * 4], em_dst2[16 * 4], em_src[16 * 4];
        for (int i = 0; i < 16; i++) {
            em_src[i*4] = 40; em_src[i*4+1] = 80; em_src[i*4+2] = 120; em_src[i*4+3] = 255;
        }
        memset(em_dst1, 0, sizeof(em_dst1));
        memset(em_dst2, 0, sizeof(em_dst2));
        switch_raster_blit_rgba(em_dst1, 16, 1, em_src, 16, 1, 0, 0, 16, 1,
                                1, 0, 0, 1, 0, 0, 0xffffff, 1.0f, 1.0f, 1, SWITCH_BLEND_ALPHA);
        switch_raster_blit_rgba(em_dst2, 16, 1, em_src, 16, 1, 0, 0, 16, 1,
                                1, 0, 0, 1, 0, 0, 0xffffff, 0.0f, 1.0f, 0, SWITCH_BLEND_ALPHA);
        assert(memcmp(em_dst1, em_dst2, sizeof(em_dst1)) == 0);
        assert(em_dst1[0] == 40 && em_dst1[1] == 80 && em_dst1[2] == 120);
        // Same with opacity=0.5f so it exercises LUT + NEON modulated path
        memset(em_dst1, 0, sizeof(em_dst1));
        switch_raster_blit_rgba(em_dst1, 16, 1, em_src, 16, 1, 0, 0, 16, 1,
                                1, 0, 0, 1, 0, 0, 0xffffff, 1.0f, 0.5f, 1, SWITCH_BLEND_COPY);
        assert(em_dst1[0] == 40 && em_dst1[1] == 80 && em_dst1[2] == 120);
    }

    // 10c. Verify generalized 1:1 present & Catmull-Rom present across Switch handheld/docked resolutions!
    {
        // Centered 1:1 exact copy (800x600 at (240,60) inside 1280x720)
        uint8_t *fb_1to1 = calloc((size_t)W * H * 4, 1);
        assert(fb_1to1);
        c800[(100 * 800 + 200) * 4 + 0] = 123;
        c800[(100 * 800 + 200) * 4 + 1] = 45;
        c800[(100 * 800 + 200) * 4 + 2] = 67;
        switch_raster_present_reset_letterbox_cache();
        switch_raster_present_rgba(fb_1to1, W, H, W * 4, c800, 800, 600, 240, 60, 800, 600, 0, 0, 0);
        assert(fb_1to1[(160 * W + 440) * 4 + 0] == 123 && fb_1to1[(160 * W + 440) * 4 + 1] == 45 && fb_1to1[(160 * W + 440) * 4 + 2] == 67);
        assert(fb_1to1[(10 * W + 10) * 4 + 3] == 0); // letterbox bar cleared
        free(fb_1to1);

        // Catmull-Rom sharp step-edge + no int16 bright-white overflow across 1024x576->1280x720,
        // 1280x720->1920x1080, and 1280x768->1200x720 (downscale)
        uint8_t *src_step = malloc(1024 * 576 * 4);
        uint8_t *src_768  = malloc(1280 * 768 * 4);
        uint8_t *fb1080   = calloc(1920 * 1080 * 4, 1);
        assert(src_step && src_768 && fb1080);
        for (int y = 0; y < 576; y++) {
            for (int x = 0; x < 1024; x++) {
                uint8_t v = (x >= 512) ? 255u : 0u;
                uint8_t *p = src_step + (y * 1024 + x) * 4;
                p[0] = v; p[1] = v; p[2] = v; p[3] = 255u;
            }
        }
        for (int y = 0; y < 768; y++) {
            for (int x = 0; x < 1280; x++) {
                uint8_t v = (x >= 640) ? 255u : 0u;
                uint8_t *p = src_768 + (y * 1280 + x) * 4;
                p[0] = v; p[1] = v; p[2] = v; p[3] = 255u;
            }
        }
        switch_raster_present_reset_letterbox_cache();
        switch_raster_present_rgba(fb, 1280, 720, 1280 * 4, src_step, 1024, 576, 0, 0, 1280, 720, 0, 0, 0);
        assert(fb[(360 * 1280 + 100) * 4 + 0] == 0   && fb[(360 * 1280 + 100) * 4 + 3] == 255);
        assert(fb[(360 * 1280 + 1100) * 4 + 0] == 255 && fb[(360 * 1280 + 1100) * 4 + 3] == 255);
        // Sharp step edge transition stays within 2 pixels of midpoint x=640!
        assert(fb[(360 * 1280 + 637) * 4 + 0] == 0 && fb[(360 * 1280 + 643) * 4 + 0] == 255);

        switch_raster_present_reset_letterbox_cache();
        switch_raster_present_rgba(fb1080, 1920, 1080, 1920 * 4, fb, 1280, 720, 0, 0, 1920, 1080, 0, 0, 0);
        assert(fb1080[(540 * 1920 + 100) * 4 + 0] == 0   && fb1080[(540 * 1920 + 100) * 4 + 3] == 255);
        assert(fb1080[(540 * 1920 + 1800) * 4 + 0] == 255 && fb1080[(540 * 1920 + 1800) * 4 + 3] == 255);

        switch_raster_present_reset_letterbox_cache();
        switch_raster_present_rgba(fb, 1280, 720, 1280 * 4, src_768, 1280, 768, 40, 0, 1200, 720, 0, 0, 0);
        assert(fb[(360 * 1280 + 10) * 4 + 3] == 0);     // left letterbox bar
        assert(fb[(360 * 1280 + 100) * 4 + 0] == 0   && fb[(360 * 1280 + 100) * 4 + 3] == 255);
        assert(fb[(360 * 1280 + 1100) * 4 + 0] == 255 && fb[(360 * 1280 + 1100) * 4 + 3] == 255);

        // Benchmarks: (a) Catmull-Rom 1024x576->1280x720 and 1280x720->1920x1080
        double tc0 = now_ms();
        for (int f = 0; f < 30; f++)
            switch_raster_present_rgba(fb, 1280, 720, 1280 * 4, src_step, 1024, 576, 0, 0, 1280, 720, 0, 0, 0);
        printf("Switch Catmull-Rom present 1024x576 -> 1280x720: %.2f ms/frame\n", (now_ms() - tc0) / 30.0);
        double tc1 = now_ms();
        for (int f = 0; f < 30; f++)
            switch_raster_present_rgba(fb1080, 1920, 1080, 1920 * 4, bg, 1280, 720, 0, 0, 1920, 1080, 0, 0, 0);
        printf("Switch Catmull-Rom present 1280x720 -> 1920x1080: %.2f ms/frame\n", (now_ms() - tc1) / 30.0);

        free(src_step); free(src_768); free(fb1080);
    }

    // 10d. Verify SWITCH_BUF_REVEAL_RECTS (full-width coalesced, vertical strips, clipped/OOB, invalid args)
    {
        const int RW = 16, RH = 12;
        uint8_t r_dst[16 * 12 * 4], r_src[16 * 12 * 4], r_exp[16 * 12 * 4];
        for (int i = 0; i < RW * RH; i++) {
            r_dst[i*4+0] = 10; r_dst[i*4+1] = 20; r_dst[i*4+2] = 30; r_dst[i*4+3] = 255;
            r_src[i*4+0] = (uint8_t)(100 + (i % 150)); r_src[i*4+1] = (uint8_t)(i & 255);
            r_src[i*4+2] = 220; r_src[i*4+3] = 255;
        }
        memcpy(r_exp, r_dst, sizeof(r_dst));
        int32_t rects[] = {
            0, 1, 16, 3,        // full-width coalesced horizontal band
            3, 4, 7, 10,        // interior vertical strip
            -4, 9, 5, 16,       // clipped negative left & overflowing bottom
            12, -2, 20, 4,      // clipped negative top & overflowing right
            10, 5, 8, 9,        // inverted X -> no-op
            20, 0, 25, 12,      // completely OOB -> no-op
        };
        int nrects = (int)(sizeof(rects) / (4 * sizeof(int32_t)));
        for (int ri = 0; ri < nrects; ri++) {
            int l = rects[ri*4+0], t = rects[ri*4+1], r = rects[ri*4+2], b = rects[ri*4+3];
            if (l < 0) l = 0;
            if (r > RW) r = RW;
            if (t < 0) t = 0;
            if (b > RH) b = RH;
            for (int y = t; y < b; y++)
                for (int x = l; x < r; x++)
                    memcpy(r_exp + (y*RW + x)*4, r_src + (y*RW + x)*4, 4);
        }
        SwitchBufferOpArgs ra = {
            .dst = r_dst, .src = r_src, .op = SWITCH_BUF_REVEAL_RECTS,
            .byte_len = RW * RH * 4, .arg0 = RW, .arg1 = RH, .arg2 = nrects,
            .arg64 = (int64_t)(uintptr_t)rects,
        };
        assert(switch_accel_buffer_op(&ra) == 1);
        assert(memcmp(r_dst, r_exp, sizeof(r_dst)) == 0);
        // Zero rects with NULL rect pointer -> valid no-op
        ra.arg2 = 0; ra.arg64 = 0;
        assert(switch_accel_buffer_op(&ra) == 1);
        // Same dst == src -> valid no-op
        ra.src = r_dst; ra.arg2 = nrects; ra.arg64 = (int64_t)(uintptr_t)rects;
        assert(switch_accel_buffer_op(&ra) == 1);
        // Invalid args must return 0
        ra.src = r_src; ra.byte_len = RW * RH * 4 - 4;
        assert(switch_accel_buffer_op(&ra) == 0);
        ra.byte_len = RW * RH * 4; ra.arg2 = 1; ra.arg64 = 0;
        assert(switch_accel_buffer_op(&ra) == 0);
        ra.arg2 = -1; ra.arg64 = (int64_t)(uintptr_t)rects;
        assert(switch_accel_buffer_op(&ra) == 0);
        ra.arg2 = 1; ra.arg0 = 0;
        assert(switch_accel_buffer_op(&ra) == 0);
    }

    // 10e. Verify ABI v4 switch_accel_lower_leaf: C CreateFromYawPitchRoll + world*view_proj_m,
    //      screen-bounds & subpixel culling, single/multi-material, >2048 heap, out_cap, OOB indices
    {
        float vp_m[16] = {
            0.9f,  0.0f,  0.0f, 0.0f,
            0.0f,  1.2f,  0.0f, 0.0f,
            0.0f,  0.0f,  0.5f, 0.5f,
            0.1f, -0.05f, 1.0f, 2.5f,
        };
        float lights[2 * 6] = {
            0.57735f,  0.57735f, -0.57735f,  0.9f, 0.85f, 0.75f,
           -0.4f,      0.6f,      0.69282f,  0.3f, 0.45f, 0.8f,
        };
        float mats[3 * 7] = {
            0.95f, 0.45f, 0.30f, 0.90f,  0.10f, 0.05f, 0.02f,
            0.35f, 0.85f, 0.40f, 0.75f,  0.05f, 0.12f, 0.03f,
            0.40f, 0.50f, 0.95f, 1.00f,  0.02f, 0.04f, 0.15f,
        };
        const int VC = 23, TC = 16;
        float verts[23 * 6];
        for (int i = 0; i < VC; i++) {
            float a = (float)i * 0.45f;
            verts[i*6 + 0] = cosf(a) * 0.6f;
            verts[i*6 + 1] = sinf(a) * 0.5f;
            verts[i*6 + 2] = (i == 20) ? -10.0f : ((i == 21) ? 100.0f : (sinf(a * 0.7f) * 0.4f));
            verts[i*6 + 3] = cosf(a * 1.3f);
            verts[i*6 + 4] = sinf(a * 1.1f);
            verts[i*6 + 5] = cosf(a * 0.5f);
        }
        int32_t indices[16 * 3];
        int32_t tri_mats_1[16], tri_mats_m[16];
        for (int t = 0; t < TC; t++) {
            indices[t*3 + 0] = (t % 18);
            if (t & 1) {
                indices[t*3 + 1] = ((t + 3) % 18);
                indices[t*3 + 2] = ((t + 7) % 18);
            } else {
                indices[t*3 + 1] = ((t + 7) % 18);
                indices[t*3 + 2] = ((t + 3) % 18);
            }
            tri_mats_1[t] = 0;
            tri_mats_m[t] = t % 3;
        }
        // Inject depth-clipped triangle, OOB vertex index, and OOB material index
        indices[12*3 + 0] = 0; indices[12*3 + 1] = 20; indices[12*3 + 2] = 5;
        indices[13*3 + 0] = -1; indices[13*3 + 1] = 2; indices[13*3 + 2] = 3;
        indices[14*3 + 0] = 1; indices[14*3 + 1] = VC; indices[14*3 + 2] = 4;
        tri_mats_m[15] = 99;

        SwitchPolygonVertex out_nat[64], out_ref[64];
        SwitchLeafArgs la = {
            .vertices = verts, .indices = indices, .tri_materials = tri_mats_1,
            .materials = mats, .view_proj_m = vp_m, .lights = lights,
            .out_verts = out_nat, .vertex_count = VC, .triangle_count = TC,
            .material_count = 1, .light_count = 2, .out_cap = 64,
            .leaf_color_argb = 0xe8ffd8c0u, .viewport_w = 1024.0f, .viewport_h = 576.0f,
            .pos_x = 0.12f, .pos_y = -0.08f, .pos_z = 0.25f,
            .rot_yaw = 0.7f, .rot_pitch = -0.4f, .rot_roll = 1.1f, .scale = 0.85f,
            .fade = 0.82f, .amb_r = 0.25f, .amb_g = 0.22f, .amb_b = 0.30f,
        };
        int32_t n_nat = switch_accel_lower_leaf(&la);
        int32_t n_ref = ref_csharp_lower_leaf(&la, out_ref);
        assert(n_nat > 0 && n_nat == n_ref);
        for (int32_t i = 0; i < n_nat; i++) {
            assert(fabsf(out_nat[i].x - out_ref[i].x) < 1e-4f);
            assert(fabsf(out_nat[i].y - out_ref[i].y) < 1e-4f);
            assert(out_nat[i].argb == out_ref[i].argb);
            assert(out_nat[i].u == 0.0f && out_nat[i].v == 0.0f);
        }

        // Exact .NET Matrix4x4.CreateFromYawPitchRoll(0.7, -0.4, 1.1) + CreateScale(0.85) * R * CreateTranslation(2.5, -1.3, 4.2)
        // verified directly against .NET 10 System.Numerics.Matrix4x4:
        // World * (1, 0, 0, 1) = (0.10484925 + 2.5, 0.6977279 - 1.3, -0.4740068 + 4.2) = (2.6048493, -0.6022721, 3.7259932)
        {
            float id_vp[16] = {
                0.2f, 0, 0, 0,
                0, 0.2f, 0, 0,
                0, 0, 0.1f, 0,
                0, 0, 0.1f, 1.0f,
            };
            float tri_v[3 * 6] = {
                1.0f, 0.0f, 0.0f,  0, 0, 1,
                0.0f, 1.0f, 0.0f,  0, 0, 1,
                0.0f, 0.0f, 1.0f,  0, 0, 1,
            };
            // Ensure CW winding on screen by testing both orders
            int32_t tri_i[6] = { 0, 1, 2,  0, 2, 1 };
            SwitchPolygonVertex v_out[6];
            SwitchLeafArgs ma = {
                .vertices = tri_v, .indices = tri_i, .tri_materials = NULL,
                .materials = mats, .view_proj_m = id_vp, .lights = NULL,
                .out_verts = v_out, .vertex_count = 3, .triangle_count = 2,
                .material_count = 1, .light_count = 0, .out_cap = 6,
                .leaf_color_argb = 0xffffffffu, .viewport_w = 1000.0f, .viewport_h = 1000.0f,
                .pos_x = 2.5f, .pos_y = -1.3f, .pos_z = 4.2f,
                .rot_yaw = 0.7f, .rot_pitch = -0.4f, .rot_roll = 1.1f, .scale = 0.85f,
                .fade = 1.0f, .amb_r = 1.0f, .amb_g = 1.0f, .amb_b = 1.0f,
            };
            int32_t wn = switch_accel_lower_leaf(&ma);
            assert(wn == 3);
            float exp_x0 = (1.0f + 0.2f * (0.10484925f + 2.5f)) * 500.0f + 0.5f;
            float exp_y0 = (1.0f - 0.2f * (0.6977279f - 1.3f)) * 500.0f + 0.5f;
            assert(fabsf(v_out[0].x - exp_x0) < 1e-3f);
            assert(fabsf(v_out[0].y - exp_y0) < 1e-3f);
        }

        // Screen-bounds & zero-coverage subpixel triangle culling verification
        {
            // Identity clip mapping for viewport 100x100: screen_x = (1 + x)*50 + 0.5, screen_y = (1 - y)*50 + 0.5
            // So x = (sx - 0.5)/50 - 1, y = 1 - (sy - 0.5)/50
            float id4[16] = { 1,0,0,0, 0,1,0,0, 0,0,1,0, 0,0,0,1 };
            float cv[18 * 6];
            memset(cv, 0, sizeof(cv));
            // Helper macro for NDC from desired screen coords (sx, sy) on 100x100
            #define SET_SCR(idx, sx_v, sy_v) do { \
                cv[(idx)*6 + 0] = ((sx_v) - 0.5f) / 50.0f - 1.0f; \
                cv[(idx)*6 + 1] = 1.0f - ((sy_v) - 0.5f) / 50.0f; \
                cv[(idx)*6 + 2] = 0.5f; cv[(idx)*6 + 5] = -1.0f; \
            } while (0)
            // Tri 0: completely offscreen left (x in [-10, -1]) -> MUST cull
            SET_SCR(0, -10.0f, 10.0f); SET_SCR(1, -1.0f, 10.0f); SET_SCR(2, -5.0f, 20.0f);
            // Tri 1: completely offscreen right (x in [100.1, 110]) -> MUST cull
            SET_SCR(3, 100.1f, 10.0f); SET_SCR(4, 110.0f, 10.0f); SET_SCR(5, 105.0f, 20.0f);
            // Tri 2: subpixel X between centers 9.5 and 10.5 (x in [9.6, 10.4]) -> MUST cull
            SET_SCR(6, 9.6f, 10.0f); SET_SCR(7, 10.4f, 10.0f); SET_SCR(8, 10.0f, 20.0f);
            // Tri 3: subpixel Y between centers 19.5 and 20.5 (y in [19.6, 20.4]) -> MUST cull
            SET_SCR(9, 10.0f, 19.6f); SET_SCR(10, 20.0f, 19.6f); SET_SCR(11, 15.0f, 20.4f);
            // Tri 4: straddles pixel center (10.5, 20.5) (x in [10.2, 10.8], y in [20.2, 20.8]) -> MUST emit!
            SET_SCR(12, 10.2f, 20.2f); SET_SCR(13, 10.8f, 20.2f); SET_SCR(14, 10.5f, 20.8f);
            // Tri 5: partially overlapping left viewport edge (x in [-5, 5], y in [30, 40]) -> MUST emit!
            SET_SCR(15, -5.0f, 30.0f); SET_SCR(16, 5.0f, 30.0f); SET_SCR(17, 0.0f, 40.0f);
            #undef SET_SCR
            int32_t ci[18];
            for (int k = 0; k < 18; k++) ci[k] = k;
            SwitchPolygonVertex cout_v[18];
            SwitchLeafArgs ca = {
                .vertices = cv, .indices = ci, .tri_materials = NULL,
                .materials = mats, .view_proj_m = id4, .lights = NULL,
                .out_verts = cout_v, .vertex_count = 18, .triangle_count = 6,
                .material_count = 1, .light_count = 0, .out_cap = 18,
                .leaf_color_argb = 0xffffffffu, .viewport_w = 100.0f, .viewport_h = 100.0f,
                .scale = 1.0f, .fade = 1.0f, .amb_r = 1.0f, .amb_g = 1.0f, .amb_b = 1.0f,
            };
            int32_t cn = switch_accel_lower_leaf(&ca);
            assert(cn == 6); // Only Tri 4 and Tri 5 emitted!
            assert(fabsf(cout_v[0].x - 10.2f) < 1e-3f && fabsf(cout_v[3].x - (-5.0f)) < 1e-3f);
        }

        // Multi-material exact match
        la.material_count = 3;
        la.tri_materials = tri_mats_m;
        n_nat = switch_accel_lower_leaf(&la);
        n_ref = ref_csharp_lower_leaf(&la, out_ref);
        assert(n_nat > 0 && n_nat == n_ref);
        for (int32_t i = 0; i < n_nat; i++) {
            assert(fabsf(out_nat[i].x - out_ref[i].x) < 1e-4f);
            assert(fabsf(out_nat[i].y - out_ref[i].y) < 1e-4f);
            assert(out_nat[i].argb == out_ref[i].argb);
        }

        // out_cap truncation guard (cap=5 -> at most 3 emitted, sentinel untouched!)
        memset(out_nat, 0xaa, sizeof(out_nat));
        la.out_cap = 5;
        n_nat = switch_accel_lower_leaf(&la);
        assert(n_nat == 3);
        assert(((uint8_t *)&out_nat[3])[0] == 0xaa);

        // Heap fallback (> 2048 vertices) single-material & multi-material
        const int BIG_V = 2100;
        float *big_verts = malloc((size_t)BIG_V * 6 * sizeof(float));
        int32_t big_idx[9] = { 0, 1000, 2099, 10, 1100, 2050, 20, 1200, 2090 };
        int32_t big_tm[3] = { 0, 1, 2 };
        assert(big_verts);
        for (int i = 0; i < BIG_V; i++) {
            float t = (float)i * 0.01f;
            big_verts[i*6 + 0] = (i % 3 == 0) ? -0.4f : ((i % 3 == 1) ? 0.5f : 0.0f);
            big_verts[i*6 + 1] = (i % 3 == 0) ? -0.4f : ((i % 3 == 1) ? -0.3f : 0.6f);
            big_verts[i*6 + 2] = 0.2f * sinf(t);
            big_verts[i*6 + 3] = cosf(t); big_verts[i*6 + 4] = sinf(t); big_verts[i*6 + 5] = 0.5f;
        }
        SwitchLeafArgs bla = la;
        bla.vertices = big_verts; bla.indices = big_idx; bla.tri_materials = big_tm;
        bla.vertex_count = BIG_V; bla.triangle_count = 3; bla.out_cap = 9;
        bla.material_count = 3;
        n_nat = switch_accel_lower_leaf(&bla);
        n_ref = ref_csharp_lower_leaf(&bla, out_ref);
        assert(n_nat == n_ref);
        for (int32_t i = 0; i < n_nat; i++) assert(out_nat[i].argb == out_ref[i].argb);
        bla.material_count = 1; bla.tri_materials = NULL;
        n_nat = switch_accel_lower_leaf(&bla);
        n_ref = ref_csharp_lower_leaf(&bla, out_ref);
        assert(n_nat == n_ref);
        for (int32_t i = 0; i < n_nat; i++) assert(out_nat[i].argb == out_ref[i].argb);
        free(big_verts);
    }

    // 11. Real sustained benchmarks (including multiply_tint=1, tint=0xFFFFFF matching AGE sprites!)
    const int FRAMES = 60;
    double t0 = now_ms();
    for (int f = 0; f < FRAMES; f++) {
        SwitchBlitArgs l0 = { .dst = canvas, .src = bg, .dst_w = W, .dst_h = H, .src_w = W, .src_h = H,
                              .width = W, .height = H, .m_xx = 1, .m_yy = 1, .tint = 0xffffff, .opacity = 1.0f,
                              .multiply_tint = 1, .blend = SWITCH_BLEND_ALPHA };
        SwitchBlitArgs l1 = { .dst = canvas, .src = sprite, .dst_w = W, .dst_h = H, .src_w = 600, .src_h = 680,
                              .width = 600, .height = 680, .m_xx = 1, .m_yy = 1, .m_tx = 80, .m_ty = 40,
                              .tint = 0xffffff, .opacity = 1.0f, .multiply_tint = 1, .blend = SWITCH_BLEND_ALPHA };
        SwitchBlitArgs l2 = { .dst = canvas, .src = sprite, .dst_w = W, .dst_h = H, .src_w = 600, .src_h = 680,
                              .width = 600, .height = 680, .m_xx = 1, .m_yy = 1, .m_tx = 600, .m_ty = 40,
                              .tint = 0xffffff, .opacity = 0.9f, .multiply_tint = 1, .blend = SWITCH_BLEND_ALPHA };
        SwitchBlitArgs l3 = { .dst = canvas, .src = ui, .dst_w = W, .dst_h = H, .src_w = W, .src_h = 200,
                              .width = W, .height = 200, .m_xx = 1, .m_yy = 1, .m_ty = 520,
                              .tint = 0xffffff, .opacity = 1.0f, .multiply_tint = 1, .blend = SWITCH_BLEND_ALPHA };
        switch_accel_blit_rgba(&l0);
        switch_accel_blit_rgba(&l1);
        switch_accel_blit_rgba(&l2);
        switch_accel_blit_rgba(&l3);
        switch_raster_present_rgba(fb, W, H, W * 4, canvas, W, H, 0, 0, W, H, 1, 640, 360);
    }
    double ms_per_frame = (now_ms() - t0) / FRAMES;
    double fps = 1000.0 / ms_per_frame;
    printf("Switch NEON 1280x720 4-layer (white-mul) + direct present: %.2f ms/frame (%.1f FPS)\n", ms_per_frame, fps);
#ifdef __ARM_NEON
    assert(fps >= 60.0);
#else
    assert(fps >= 25.0);
#endif

    // Benchmark 1280x720 24bpp AGF unpack
    uint8_t *agf_src = malloc((size_t)W * H * 3);
    uint8_t *agf_alpha = malloc((size_t)W * H);
    assert(agf_src && agf_alpha);
    memset(agf_src, 0x55, (size_t)W * H * 3);
    memset(agf_alpha, 0xcc, (size_t)W * H);
    double ta0 = now_ms();
    SwitchAgfConvertArgs agb = { .src = agf_src, .alpha = agf_alpha, .dst = canvas,
                                 .width = W, .height = H, .src_stride = W * 3, .bpp = 24, .has_alpha = 1 };
    for (int i = 0; i < 20; i++) switch_accel_agf_convert(&agb);
    printf("Switch NEON 1280x720 24bpp+ACIF AGF unpack: %.2f ms/image\n", (now_ms() - ta0) / 20.0);

    // Benchmark 50-char 24x24 Mode-3 12-offset dialogue box
    uint8_t cov24[24 * 24];
    memset(cov24, 12, sizeof(cov24));
    int32_t m3offs[24] = { -1,0, 1,0, 0,-1, 0,1, -1,-1, 1,1, -1,0, 1,0, 0,-1, 0,1, -1,-1, 1,1 };
    double tg0 = now_ms();
    for (int ch = 0; ch < 50; ch++) {
        SwitchGlyphArgs g = { .dst = canvas, .coverage = cov24, .offsets_xy = m3offs,
                              .dst_w = W, .dst_h = H, .mask_w = 24, .mask_h = 24, .mask_stride = 24,
                              .origin_x = 0, .origin_y = 20, .baseline_x = 40 + (ch % 25) * 28,
                              .baseline_y = 560 + (ch / 25) * 32, .offset_count = 12,
                              .draw_main = 1, .effect_rgb = 0x000000, .text_rgb = 0xffffff };
        switch_accel_draw_glyph(&g);
    }
    printf("Switch native 50-char Mode-3 12-offset CJK dialogue box: %.2f ms\n", now_ms() - tg0);

    // Benchmark 120-triangle & 600-triangle semi-transparent Live2D textured polygon meshes
    SwitchPolygonVertex mesh[120 * 3];
    for (int t = 0; t < 120; t++) {
        float bx = (float)((t % 12) * 50 + 200), by = (float)((t / 12) * 50 + 80);
        mesh[t*3 + 0] = (SwitchPolygonVertex){ bx, by, 0xffffffffu, 0.1f, 0.1f };
        mesh[t*3 + 1] = (SwitchPolygonVertex){ bx + 48.0f, by, 0xffffffffu, 0.9f, 0.1f };
        mesh[t*3 + 2] = (SwitchPolygonVertex){ bx, by + 48.0f, 0xffffffffu, 0.1f, 0.9f };
    }
    double tp0 = now_ms();
    SwitchPolygonArgs pmesh = { .dst = canvas, .vertices = mesh, .first = sprite,
                                .dst_w = W, .dst_h = H, .vertex_count = 360,
                                .blend = SWITCH_POLY_BLEND_ALPHA, .opacity = 1.0f,
                                .first_w = 600, .first_h = 680 };
    for (int f = 0; f < 20; f++) switch_accel_draw_polygon(&pmesh);
    printf("Switch native 120-tri textured Live2D mesh: %.2f ms/frame\n", (now_ms() - tp0) / 20.0);

    SwitchPolygonVertex mesh600[600 * 3];
    for (int t = 0; t < 600; t++) {
        float bx = (float)((t % 30) * 30 + 150), by = (float)((t / 30) * 28 + 60);
        mesh600[t*3 + 0] = (SwitchPolygonVertex){ bx, by, 0xe0ffe8d0u, 0.1f, 0.1f };
        mesh600[t*3 + 1] = (SwitchPolygonVertex){ bx + 28.0f, by + 4.0f, 0xe0ffe8d0u, 0.9f, 0.15f };
        mesh600[t*3 + 2] = (SwitchPolygonVertex){ bx + 3.0f, by + 26.0f, 0xe0ffe8d0u, 0.15f, 0.9f };
    }
    SwitchPolygonArgs pmesh600 = { .dst = canvas, .vertices = mesh600, .first = sprite,
                                   .dst_w = W, .dst_h = H, .vertex_count = 600 * 3,
                                   .blend = SWITCH_POLY_BLEND_ALPHA, .opacity = 0.8f,
                                   .first_w = 600, .first_h = 680 };
    double tp600 = now_ms();
    for (int f = 0; f < 20; f++) switch_accel_draw_polygon(&pmesh600);
    printf("Switch native 600-tri semi-transparent Live2D mesh: %.2f ms/frame\n", (now_ms() - tp600) / 20.0);

    // Benchmarks: (b) 1280x720 subpixel directional blur / fading additive / rotated sprite
    SwitchBlitArgs b_sub = { .dst = canvas, .src = bg, .dst_w = W, .dst_h = H, .src_w = W, .src_h = H,
                             .width = W, .height = H, .m_xx = 1, .m_yy = 1, .m_tx = 2.35, .m_ty = 1.65,
                             .tint = 0xffffff, .opacity = 0.5f, .multiply_tint = 1, .blend = SWITCH_BLEND_ALPHA };
    double tb_sub = now_ms();
    for (int f = 0; f < 20; f++) switch_accel_blit_rgba(&b_sub);
    printf("Switch NEON 1280x720 subpixel directional blur: %.2f ms/frame\n", (now_ms() - tb_sub) / 20.0);

    SwitchBlitArgs b_add = { .dst = canvas, .src = bg, .dst_w = W, .dst_h = H, .src_w = W, .src_h = H,
                             .width = W, .height = H, .m_xx = 1, .m_yy = 1,
                             .tint = 0xffaa66, .opacity = 0.7f, .multiply_tint = 1, .blend = SWITCH_BLEND_ADDITIVE };
    double tb_add = now_ms();
    for (int f = 0; f < 20; f++) switch_accel_blit_rgba(&b_add);
    printf("Switch NEON 1280x720 fading additive blit: %.2f ms/frame\n", (now_ms() - tb_add) / 20.0);

    double ang = 0.35;
    SwitchBlitArgs b_rot = { .dst = canvas, .src = bg, .dst_w = W, .dst_h = H, .src_w = W, .src_h = H,
                             .width = 640, .height = 480,
                             .m_xx = cos(ang), .m_xy = sin(ang), .m_yx = -sin(ang), .m_yy = cos(ang),
                             .m_tx = 320, .m_ty = 80, .tint = 0xffffff, .opacity = 0.9f,
                             .multiply_tint = 1, .blend = SWITCH_BLEND_ALPHA };
    double tb_rot = now_ms();
    for (int f = 0; f < 20; f++) switch_accel_blit_rgba(&b_rot);
    printf("Switch NEON 640x480 rotated sprite blit: %.2f ms/frame\n", (now_ms() - tb_rot) / 20.0);

    // Benchmarks: (c) Arterial Title Screen workload (30 leaves x 556 tris lower_leaf + Gouraud draw_polygon)
    {
        const int LEAF_COUNT = 30, LEAF_VERTS = 300, LEAF_TRIS = 556;
        float *lverts = malloc((size_t)LEAF_VERTS * 6 * sizeof(float));
        int32_t *lidx = malloc((size_t)LEAF_TRIS * 3 * sizeof(int32_t));
        int32_t *ltm = calloc((size_t)LEAF_TRIS, sizeof(int32_t));
        SwitchPolygonVertex *lout = malloc((size_t)LEAF_COUNT * LEAF_TRIS * 3 * sizeof(SwitchPolygonVertex));
        uint8_t *c1024 = calloc(1024 * 576 * 4, 1);
        uint8_t *t1024a = malloc(1024 * 576 * 4);
        uint8_t *t1024b = malloc(1024 * 576 * 4);
        assert(lverts && lidx && ltm && lout && c1024 && t1024a && t1024b);
        for (int i = 0; i < 1024 * 576; i++) {
            t1024a[i*4+0] = (uint8_t)(i & 255); t1024a[i*4+1] = (uint8_t)((i >> 3) & 255);
            t1024a[i*4+2] = 180; t1024a[i*4+3] = 255;
            t1024b[i*4+0] = 240; t1024b[i*4+1] = (uint8_t)(255 - (i & 255));
            t1024b[i*4+2] = 90;  t1024b[i*4+3] = (uint8_t)(i % 256);
        }
        // Build realistic curved petal mesh (grid of 15x20 = 300 verts, 556 tris)
        for (int gy = 0; gy < 20; gy++) {
            for (int gx = 0; gx < 15; gx++) {
                int vi = gy * 15 + gx;
                float u = ((float)gx / 14.0f - 0.5f) * 0.16f;
                float v = ((float)gy / 19.0f - 0.5f) * 0.18f;
                lverts[vi*6 + 0] = u;
                lverts[vi*6 + 1] = v;
                lverts[vi*6 + 2] = 0.03f * sinf(u * 20.0f);
                lverts[vi*6 + 3] = sinf((float)gx * 0.3f) * 0.5f;
                lverts[vi*6 + 4] = cosf((float)gy * 0.2f) * 0.5f;
                lverts[vi*6 + 5] = -0.8f;
            }
        }
        int ti = 0;
        for (int gy = 0; gy < 19 && ti < LEAF_TRIS; gy++) {
            for (int gx = 0; gx < 14 && ti < LEAF_TRIS; gx++) {
                int v00 = gy * 15 + gx, v10 = v00 + 1, v01 = v00 + 15, v11 = v01 + 1;
                // Half front-facing CW, half back-facing CCW (~8,340 emitted tris across 30 leaves, matching Arterial LEAF0.X!)
                lidx[ti*3+0] = v00; lidx[ti*3+1] = v11; lidx[ti*3+2] = v10; ti++;
                if (ti < LEAF_TRIS) { lidx[ti*3+0] = v00; lidx[ti*3+1] = v11; lidx[ti*3+2] = v01; ti++; }
            }
        }
        while (ti < LEAF_TRIS) { lidx[ti*3+0] = 0; lidx[ti*3+1] = 16; lidx[ti*3+2] = 1; ti++; }
        float lmat[7] = { 0.95f, 0.55f, 0.65f, 0.85f, 0.08f, 0.04f, 0.05f };
        float llights[12] = { 0.5f, 0.6f, -0.6245f, 0.9f, 0.85f, 0.8f, -0.5f, 0.3f, -0.8124f, 0.3f, 0.4f, 0.6f };
        float lvp[16] = {
            0.8f, 0.0f, 0.0f, 0.0f,
            0.0f, 0.9f, 0.0f, 0.0f,
            0.0f, 0.0f, 0.5f, 0.1f,
            0.0f, 0.0f, 0.5f, 1.0f,
        };
        int total_emitted = 0;
        double t_ll0 = now_ms();
        for (int f = 0; f < 20; f++) {
            int off = 0;
            for (int li = 0; li < LEAF_COUNT; li++) {
                SwitchLeafArgs a = {
                    .vertices = lverts, .indices = lidx, .tri_materials = ltm,
                    .materials = lmat, .view_proj_m = lvp, .lights = llights,
                    .out_verts = lout + off, .vertex_count = LEAF_VERTS, .triangle_count = LEAF_TRIS,
                    .material_count = 1, .light_count = 2, .out_cap = LEAF_COUNT * LEAF_TRIS * 3 - off,
                    .leaf_color_argb = 0xffffffffu, .viewport_w = 1024.0f, .viewport_h = 576.0f,
                    .pos_x = -0.8f + 1.6f * ((float)(li % 6) / 5.0f),
                    .pos_y = -0.7f + 1.4f * ((float)(li / 6) / 4.0f),
                    .pos_z = 0.0f,
                    .rot_yaw = 0.1f * (float)(li % 5),
                    .rot_pitch = 0.08f * (float)(li / 6),
                    .rot_roll = 0.12f * (float)(li % 7),
                    .scale = 1.0f,
                    .fade = 0.85f, .amb_r = 0.3f, .amb_g = 0.25f, .amb_b = 0.28f,
                };
                off += switch_accel_lower_leaf(&a);
            }
            total_emitted = off;
        }
        double ll_ms = (now_ms() - t_ll0) / 20.0;
        SwitchPolygonArgs lpoly = {
            .dst = c1024, .vertices = lout, .dst_w = 1024, .dst_h = 576,
            .vertex_count = total_emitted, .blend = SWITCH_POLY_BLEND_ALPHA, .opacity = 1.0f,
        };
        double t_lp0 = now_ms();
        for (int f = 0; f < 20; f++) switch_accel_draw_polygon(&lpoly);
        double lp_ms = (now_ms() - t_lp0) / 20.0;
        printf("Arterial Title 30 leaves x 556 tris (%d emitted tris): lower_leaf %.2f ms + Gouraud draw_polygon %.2f ms = %.2f ms/frame\n",
               total_emitted / 3, ll_ms, lp_ms, ll_ms + lp_ms);

        // Fullscreen 1024x576 Gouraud 1-texture & 2-texture polygon benchmark
        SwitchPolygonVertex fs_gouraud[6] = {
            {    0.0f,   0.0f, 0xd0ff8040u, 0.0f, 0.0f },
            { 1024.0f,   0.0f, 0xe840ff80u, 1.0f, 0.0f },
            {    0.0f, 576.0f, 0xc08040ffu, 0.0f, 1.0f },
            { 1024.0f,   0.0f, 0xe840ff80u, 1.0f, 0.0f },
            { 1024.0f, 576.0f, 0xffffffffu, 1.0f, 1.0f },
            {    0.0f, 576.0f, 0xc08040ffu, 0.0f, 1.0f },
        };
        SwitchPolygonArgs g1 = {
            .dst = c1024, .vertices = fs_gouraud, .first = t1024a,
            .dst_w = 1024, .dst_h = 576, .vertex_count = 6,
            .blend = SWITCH_POLY_BLEND_ALPHA, .opacity = 0.85f,
            .first_w = 1024, .first_h = 576,
        };
        double t_g1 = now_ms();
        for (int f = 0; f < 20; f++) switch_accel_draw_polygon(&g1);
        printf("Fullscreen 1024x576 Gouraud 1-texture polygon: %.2f ms/frame\n", (now_ms() - t_g1) / 20.0);

        SwitchPolygonArgs g2 = g1;
        g2.second = t1024b; g2.second_w = 1024; g2.second_h = 576;
        double t_g2 = now_ms();
        for (int f = 0; f < 20; f++) switch_accel_draw_polygon(&g2);
        printf("Fullscreen 1024x576 Gouraud 2-texture polygon: %.2f ms/frame\n", (now_ms() - t_g2) / 20.0);

        // Benchmarks: (d) surf_scale_copy_rect (1280x720 -> 320x180), surf_movie_mask_apply (1024x576), SWITCH_SURF_MOSAIC_RECT
        uint8_t *thumb320 = malloc(320 * 180 * 4);
        uint8_t *mmask = malloc(1024 * 576);
        assert(thumb320 && mmask);
        memset(mmask, 180, 1024 * 576);
        SwitchSurfaceOpArgs b_sc = {
            .dst = thumb320, .src = bg, .op = SWITCH_SURF_SCALE_COPY_RECT,
            .dst_w = 320, .dst_h = 180, .src_w = W, .src_h = H,
            .sx = 0, .sy = 0, .sw = W, .sh = H, .dx = 0, .dy = 0, .dw = 320, .dh = 180,
            .clip_l = 0, .clip_t = 0, .clip_r = 320, .clip_b = 180, .flags = 1,
        };
        double t_sc = now_ms();
        for (int f = 0; f < 20; f++) switch_accel_surface_op(&b_sc);
        printf("Switch NEON surf_scale_copy_rect 1280x720 -> 320x180: %.2f ms/op\n", (now_ms() - t_sc) / 20.0);

        SwitchSurfaceOpArgs b_ma = {
            .dst = c1024, .src = t1024a, .mask = mmask, .op = SWITCH_SURF_MOVIE_MASK_APPLY,
            .dst_w = 1024, .dst_h = 576, .mask_w = 1024, .mask_h = 576, .dx = 0, .dy = 0,
        };
        double t_ma = now_ms();
        for (int f = 0; f < 20; f++) switch_accel_surface_op(&b_ma);
        printf("Switch NEON surf_movie_mask_apply 1024x576: %.2f ms/frame\n", (now_ms() - t_ma) / 20.0);

        SwitchSurfaceOpArgs b_mr = {
            .dst = c1024, .src = t1024a, .op = SWITCH_SURF_MOSAIC_RECT,
            .dst_w = 1024, .dst_h = 576, .src_w = 1024, .src_h = 576,
            .sx = 64, .sy = 32, .dx = 64, .dy = 32, .dw = 896, .dh = 512, .alpha = 8, .flags = 1,
        };
        double t_mr = now_ms();
        for (int f = 0; f < 20; f++) switch_accel_surface_op(&b_mr);
        printf("Switch NEON SWITCH_SURF_MOSAIC_RECT 896x512 dot=8: %.2f ms/frame\n", (now_ms() - t_mr) / 20.0);

        // Benchmarks: (e) Fukan 1600x900 Catmull-Rom present, Arterial 1,526x 4x13 subpixel dots,
        //             Fukan 1,000-wall AGERC FindClash & PointInPolygons, and 1600x900 SWITCH_SURF_COPY_RECT
        {
            uint8_t *f1600 = malloc(1600 * 900 * 4);
            uint8_t *f1600_dst = malloc(1600 * 900 * 4);
            uint8_t *fb1080_b = calloc(1920 * 1080 * 4, 1);
            assert(f1600 && f1600_dst && fb1080_b);
            memset(f1600, 0x77, 1600 * 900 * 4);

            switch_raster_present_reset_letterbox_cache();
            double tf720 = now_ms();
            for (int f = 0; f < 30; f++)
                switch_raster_present_rgba(fb, 1280, 720, 1280 * 4, f1600, 1600, 900, 0, 0, 1280, 720, 0, 0, 0);
            printf("Fukan Catmull-Rom present 1600x900 -> 1280x720: %.2f ms/frame\n", (now_ms() - tf720) / 30.0);

            switch_raster_present_reset_letterbox_cache();
            double tf1080 = now_ms();
            for (int f = 0; f < 30; f++)
                switch_raster_present_rgba(fb1080_b, 1920, 1080, 1920 * 4, f1600, 1600, 900, 0, 0, 1920, 1080, 0, 0, 0);
            printf("Fukan Catmull-Rom present 1600x900 -> 1920x1080: %.2f ms/frame\n", (now_ms() - tf1080) / 30.0);

            // Arterial 1,526 x 4x13 subpixel tinted road dots
            uint8_t *dot64 = malloc(64 * 64 * 4);
            assert(dot64);
            for (int i = 0; i < 64 * 64; i++) {
                dot64[i*4+0] = (uint8_t)(i & 255); dot64[i*4+1] = 180;
                dot64[i*4+2] = 120; dot64[i*4+3] = (i & 3) ? 200u : 255u;
            }
            const int64_t rtints[4] = { 0x808080, 0x404040, 0xffffff, 0xc0a080 };
            double tdots = now_ms();
            for (int f = 0; f < 10; f++) {
                for (int d = 0; d < 1526; d++) {
                    SwitchBlitArgs bd = {
                        .dst = c1024, .src = dot64, .dst_w = 1024, .dst_h = 576, .src_w = 64, .src_h = 64,
                        .src_x = 8, .src_y = 8, .width = 4, .height = 13,
                        .m_xx = 1.0, .m_yy = 1.0,
                        .m_tx = (double)((d * 17) % 1016) + 0.35, .m_ty = (double)((d * 13) % 560) + 0.45,
                        .tint = rtints[d & 3], .opacity = 1.0f, .multiply_tint = 1, .blend = SWITCH_BLEND_ALPHA,
                    };
                    switch_accel_blit_rgba(&bd);
                }
            }
            printf("Arterial 1,526 x 4x13 subpixel tinted road dots: %.2f ms/frame\n", (now_ms() - tdots) / 10.0);
            free(dot64);

            // Fukan 1,000-wall AGERC FindClash & PointInPolygons
            int32_t *wx = calloc(1000u * 100u, sizeof(int32_t));
            int32_t *wy = calloc(1000u * 100u, sizeof(int32_t));
            int32_t *wp = calloc(1000u * 200u, sizeof(int32_t));
            int32_t *wb = calloc(1000u * 4u, sizeof(int32_t));
            int32_t *wn = calloc(1000u, sizeof(int32_t));
            int32_t *wc = calloc(1000u, sizeof(int32_t));
            assert(wx && wy && wp && wb && wn && wc);
            for (int p = 0; p < 1000; p++) {
                int bx = (p % 40) * 100, by = (p / 40) * 100;
                int32_t pts[4][2] = { {bx, by}, {bx+60, by}, {bx+60, by+60}, {bx, by+60} };
                wn[p] = 4; wc[p] = 1;
                wb[p*4+0] = bx; wb[p*4+1] = by; wb[p*4+2] = bx+60; wb[p*4+3] = by+60;
                for (int k = 0; k < 4; k++) {
                    wx[p*100 + k] = pts[k][0]; wy[p*100 + k] = pts[k][1];
                    wp[p*200 + k*2] = pts[k][0]; wp[p*200 + k*2 + 1] = pts[k][1];
                }
            }
            int32_t ag_out[7];
            SwitchAgercOpArgs ag_fc = {
                .wall_x = wx, .wall_y = wy, .points = wp, .boxes = wb, .point_counts = wn, .wall_collides = wc,
                .out_result = ag_out, .sub_op = SWITCH_AGERC_FIND_CLASH, .count = 1000,
                .from_x = 1970, .from_y = 1230, .to_x = 1995, .to_y = 1230, .radius = 12, .radius_sq = 144,
            };
            SwitchBufferOpArgs ag_ba = { .op = SWITCH_BUF_AGERC_OP, .arg0 = SWITCH_AGERC_FIND_CLASH, .arg64 = (int64_t)(uintptr_t)&ag_fc };
            double tag_fc = now_ms();
            for (int i = 0; i < 2000; i++) (void)switch_accel_buffer_op(&ag_ba);
            printf("Fukan 1,000-wall AGERC FindClash (x2000): %.3f us/call\n", (now_ms() - tag_fc) * 1000.0 / 2000.0);

            SwitchAgercOpArgs ag_pip = {
                .points = wp, .boxes = wb, .point_counts = wn,
                .sub_op = SWITCH_AGERC_POINT_IN_POLYGONS, .count = 1000,
                .query_x = 3930, .query_y = 2430,
            };
            SwitchBufferOpArgs ag_bp = { .op = SWITCH_BUF_AGERC_OP, .arg0 = SWITCH_AGERC_POINT_IN_POLYGONS, .arg64 = (int64_t)(uintptr_t)&ag_pip };
            double tag_pip = now_ms();
            for (int i = 0; i < 2000; i++) assert(switch_accel_buffer_op(&ag_bp) == 999);
            printf("Fukan 1,000-poly AGERC PointInPolygons (x2000): %.3f us/call\n", (now_ms() - tag_pip) * 1000.0 / 2000.0);
            free(wx); free(wy); free(wp); free(wb); free(wn); free(wc);

            // 1600x900 SWITCH_SURF_COPY_RECT
            SwitchSurfaceOpArgs b_cp = {
                .dst = f1600_dst, .src = f1600, .op = SWITCH_SURF_COPY_RECT,
                .dst_w = 1600, .dst_h = 900, .src_w = 1600, .src_h = 900,
                .sx = 0, .sy = 0, .sw = 1600, .sh = 900, .dx = 0, .dy = 0,
            };
            double t_cp = now_ms();
            for (int f = 0; f < 30; f++) assert(switch_accel_surface_op(&b_cp) == 1);
            printf("Fukan 1600x900 SWITCH_SURF_COPY_RECT: %.2f ms/op\n", (now_ms() - t_cp) / 30.0);

            free(f1600); free(f1600_dst); free(fb1080_b);
        }

        free(thumb320); free(mmask);
        free(lverts); free(lidx); free(ltm); free(lout); free(c1024); free(t1024a); free(t1024b);
    }

    free(agf_src); free(agf_alpha);
    free(fb); free(bg); free(sprite); free(ui); free(canvas); free(c800);
    return 0;
}
EOF
"$tmp/test_raster"

# NEON vs scalar parity + ASan/UBSan + thread-safety verification for rasterizer, Catmull-Rom & codecs!
python3 - "$tmp" <<'PY'
import sys
from pathlib import Path

tmp = Path(sys.argv[1])
syms = [
    "switch_raster_set_clip_rect",
    "switch_raster_blit_rgba", "switch_accel_blit_rgba",
    "switch_raster_fill_rgba", "switch_accel_fill_rgba",
    "switch_accel_draw_polygon", "switch_raster_bake_colorkey",
    "switch_raster_blend_transition", "switch_raster_present_rgba",
    "switch_raster_present_reset_letterbox_cache",
    "switch_raster_present_invalidate_letterbox",
    "switch_raster_draw_hud_text",
    "switch_accel_buffer_op", "switch_accel_draw_glyph",
    "switch_accel_lzss_decode", "switch_accel_agf_convert",
    "switch_accel_png_decode", "switch_accel_surface_op",
    "switch_accel_lower_leaf",
]
for fname in ("switch_raster.c", "switch_codecs.c"):
    src = Path(fname).read_text()
    for sym in syms:
        src = src.replace(sym, "ref_" + sym)
    src = '#include "switch_raster.h"\n#include "ref_decls.h"\n' + src.replace('#include "switch_raster.h"', '', 1)
    (tmp / ("ref_" + fname)).write_text(src)
hdr = Path("switch_raster.h").read_text()
for sym in syms:
    hdr = hdr.replace(sym, "ref_" + sym)
decls = "\n".join(line for line in hdr.splitlines() if "ref_switch_" in line and not line.strip().startswith("//"))
(tmp / "ref_decls.h").write_text(
    "#ifndef REF_DECLS_H\n#define REF_DECLS_H\n#include \"switch_raster.h\"\n"
    "void ref_switch_raster_set_clip_rect(int,int,int,int,int);\n"
    "void ref_switch_raster_blit_rgba(uint8_t*,int,int,const uint8_t*,int,int,int,int,int,int,"
    "double,double,double,double,double,double,int64_t,float,float,int,int);\n"
    "void ref_switch_accel_blit_rgba(const SwitchBlitArgs*);\n"
    "void ref_switch_raster_fill_rgba(uint8_t*,int,int,int,int,"
    "double,double,double,double,double,double,int64_t,float);\n"
    "void ref_switch_accel_fill_rgba(const SwitchFillArgs*);\n"
    "void ref_switch_accel_draw_polygon(const SwitchPolygonArgs*);\n"
    "void ref_switch_raster_bake_colorkey(uint8_t*,int,int64_t);\n"
    "void ref_switch_raster_blend_transition(uint8_t*,const uint8_t*,int,int);\n"
    "void ref_switch_raster_present_rgba(uint8_t*,int,int,int,const uint8_t*,int,int,int,int,int,int,int,int,int);\n"
    "void ref_switch_raster_present_reset_letterbox_cache(void);\n"
    "void ref_switch_raster_present_invalidate_letterbox(const uint8_t*);\n"
    "void ref_switch_raster_draw_hud_text(uint8_t*,int,int,int,int,int,const char*);\n"
    "int32_t ref_switch_accel_buffer_op(const SwitchBufferOpArgs*);\n"
    "int32_t ref_switch_accel_draw_glyph(const SwitchGlyphArgs*);\n"
    "int32_t ref_switch_accel_lzss_decode(const SwitchLzssArgs*);\n"
    "void ref_switch_accel_agf_convert(const SwitchAgfConvertArgs*);\n"
    "int32_t ref_switch_accel_png_decode(SwitchPngDecodeArgs*);\n"
    "int32_t ref_switch_accel_surface_op(const SwitchSurfaceOpArgs*);\n"
    "int32_t ref_switch_accel_lower_leaf(const SwitchLeafArgs*);\n"
    "#endif\n"
)
PY

PARITY_ASAN_FLAGS=""
if "${CC:-cc}" -std=c11 -fsanitize=address,undefined -x c - -o "$tmp/asan_probe_p" <<<'int main(void){return 0;}' 2>/dev/null; then
    PARITY_ASAN_FLAGS="-fsanitize=address,undefined -fno-sanitize-recover=all -fno-omit-frame-pointer"
fi

"${CC:-cc}" -std=c11 -O2 -g $PARITY_ASAN_FLAGS -D_POSIX_C_SOURCE=200809L -Wall -Wextra -Werror -I. -I"$tmp" \
    -DSWITCH_RASTER_FORCE_SCALAR -c "$tmp/ref_switch_raster.c" -o "$tmp/ref_raster.o"
"${CC:-cc}" -std=c11 -O2 -g $PARITY_ASAN_FLAGS -D_POSIX_C_SOURCE=200809L -Wall -Wextra -Werror -I. -I"$tmp" $PNG_CFLAGS \
    -DSWITCH_RASTER_FORCE_SCALAR -c "$tmp/ref_switch_codecs.c" -o "$tmp/ref_codecs.o"
"${CC:-cc}" -std=c11 -O2 -g $ARCH_CRC_FLAGS $PARITY_ASAN_FLAGS -D_POSIX_C_SOURCE=200809L -Wall -Wextra -Werror -I. -I"$tmp" $PNG_CFLAGS \
    switch_raster.c switch_codecs.c "$tmp/ref_raster.o" "$tmp/ref_codecs.o" -x c - -lm -lpthread $PNG_LIBS \
    -o "$tmp/test_raster_parity" <<'EOF'
#include "switch_raster.h"
#include "ref_decls.h"
#include <assert.h>
#include <math.h>
#include <pthread.h>
#include <stdint.h>
#include <stdio.h>
#include <stdlib.h>
#include <string.h>

static void fill_pattern(uint8_t *buf, int w, int h, uint32_t seed)
{
    uint32_t s = seed;
    for (int i = 0; i < w * h; i++) {
        s = s * 1664525u + 1013904223u;
        buf[i*4 + 0] = (uint8_t)(s >> 24);
        s = s * 1664525u + 1013904223u;
        buf[i*4 + 1] = (uint8_t)(s >> 24);
        s = s * 1664525u + 1013904223u;
        buf[i*4 + 2] = (uint8_t)(s >> 24);
        s = s * 1664525u + 1013904223u;
        uint8_t sel = (uint8_t)(s >> 29);
        buf[i*4 + 3] = (sel == 0) ? 0u : (sel <= 3 ? 255u : (uint8_t)(1 + ((s >> 16) % 254)));
    }
}

static int max_abs_diff(const uint8_t *a, const uint8_t *b, size_t n)
{
    int m = 0;
    for (size_t i = 0; i < n; i++) {
        int d = (int)a[i] - (int)b[i];
        if (d < 0) d = -d;
        if (d > m) m = d;
    }
    return m;
}

// Independent exact C# SoftwareAffineRasterizer.Polygons.cs double-precision reference!
static uint8_t cs_unorm(float v) { return v <= 0.0f ? 0u : (v >= 255.0f ? 255u : (uint8_t)(v + 0.5f)); }
static uint8_t cs_frag_unorm(float v) { return cs_unorm(floorf(v * (4096.0f / 255.0f)) * (255.0f / 4096.0f)); }
static uint8_t cs_div255(uint32_t x) { uint32_t t = x + 128u; return (uint8_t)((t + (t >> 8)) >> 8); }
static int64_t cs_snap(float c) {
    double s = rint((double)c * 256.0);
    if (s < -(double)(1LL << 30)) s = -(double)(1LL << 30);
    if (s >  (double)(1LL << 30)) s =  (double)(1LL << 30);
    return (int64_t)s;
}
static void cs_sample(const uint8_t *tex, int w, int h, double u, double v,
                      uint8_t *r, uint8_t *g, uint8_t *b, uint8_t *a) {
    double cx = u * (double)w - 0.5, fx = floor(cx);
    int ix = (int)fx; double frx = (cx - fx) * 256.0; int wx = (int)(frx + 0.5);
    if (frx - floor(frx) == 0.5 && (wx & 1)) wx--;
    int xa = ix < 0 ? 0 : (ix > w - 1 ? w - 1 : ix);
    int xb = ix + 1 < 0 ? 0 : (ix + 1 > w - 1 ? w - 1 : ix + 1);
    double cy = v * (double)h - 0.5, fy = floor(cy);
    int iy = (int)fy; double fry = (cy - fy) * 256.0; int wy = (int)(fry + 0.5);
    if (fry - floor(fry) == 0.5 && (wy & 1)) wy--;
    int ya = iy < 0 ? 0 : (iy > h - 1 ? h - 1 : iy);
    int yb = iy + 1 < 0 ? 0 : (iy + 1 > h - 1 ? h - 1 : iy + 1);
    const uint8_t *p00 = tex + (ya * w + xa) * 4;
    const uint8_t *p10 = tex + (ya * w + xb) * 4;
    const uint8_t *p01 = tex + (yb * w + xa) * 4;
    const uint8_t *p11 = tex + (yb * w + xb) * 4;
    uint32_t ux = (uint32_t)(256 - wx), uy = (uint32_t)(256 - wy);
    uint32_t w00 = ux*uy, w10 = (uint32_t)wx*uy, w01 = ux*(uint32_t)wy, w11 = (uint32_t)wx*(uint32_t)wy;
    *r = (uint8_t)((p00[0]*w00 + p10[0]*w10 + p01[0]*w01 + p11[0]*w11 + 32768u) >> 16);
    *g = (uint8_t)((p00[1]*w00 + p10[1]*w10 + p01[1]*w01 + p11[1]*w11 + 32768u) >> 16);
    *b = (uint8_t)((p00[2]*w00 + p10[2]*w10 + p01[2]*w01 + p11[2]*w11 + 32768u) >> 16);
    *a = (uint8_t)((p00[3]*w00 + p10[3]*w10 + p01[3]*w01 + p11[3]*w11 + 32768u) >> 16);
}
static void ref_csharp_draw_polygon(const SwitchPolygonArgs *args) {
    float alpha_scale = args->opacity < 0.0f ? 0.0f : (args->opacity > 1.0f ? 1.0f : args->opacity);
    if (alpha_scale == 0.0f && args->blend != SWITCH_POLY_BLEND_REPLACE) return;
    for (int i = 0; i + 2 < args->vertex_count; i += 3) {
        SwitchPolygonVertex a = args->vertices[i], b = args->vertices[i+1], c = args->vertices[i+2];
        int64_t ax = cs_snap(a.x), ay = cs_snap(a.y), bx = cs_snap(b.x), by = cs_snap(b.y), cx = cs_snap(c.x), cy = cs_snap(c.y);
        int64_t area = (bx - ax)*(cy - ay) - (by - ay)*(cx - ax);
        if (area == 0) continue;
        if (area < 0) { SwitchPolygonVertex tv = b; b = c; c = tv; int64_t t = bx; bx = cx; cx = t; t = by; by = cy; cy = t; area = -area; }
        int64_t min_ab = ((by - ay) < 0 || ((by - ay) == 0 && (bx - ax) > 0)) ? 0 : 1;
        int64_t min_bc = ((cy - by) < 0 || ((cy - by) == 0 && (cx - bx) > 0)) ? 0 : 1;
        int64_t min_ca = ((ay - cy) < 0 || ((ay - cy) == 0 && (ax - cx) > 0)) ? 0 : 1;
        double inv_area = 1.0 / (double)area;
        for (int y = 0; y < args->dst_h; y++) {
            int64_t py = ((int64_t)y << 8) + 128;
            for (int x = 0; x < args->dst_w; x++) {
                int64_t px = ((int64_t)x << 8) + 128;
                int64_t eab = (bx - ax)*(py - ay) - (by - ay)*(px - ax);
                int64_t ebc = (cx - bx)*(py - by) - (cy - by)*(px - bx);
                int64_t eca = (ax - cx)*(py - cy) - (ay - cy)*(px - cx);
                if (eab < min_ab || ebc < min_bc || eca < min_ca) continue;
                double wa = (double)ebc * inv_area, wb = (double)eca * inv_area, wc = (double)eab * inv_area;
                float al = (float)(((a.argb>>24)&0xff)*wa + ((b.argb>>24)&0xff)*wb + ((c.argb>>24)&0xff)*wc);
                float rd = (float)(((a.argb>>16)&0xff)*wa + ((b.argb>>16)&0xff)*wb + ((c.argb>>16)&0xff)*wc);
                float gr = (float)(((a.argb>>8)&0xff)*wa  + ((b.argb>>8)&0xff)*wb  + ((c.argb>>8)&0xff)*wc);
                float bl = (float)((a.argb&0xff)*wa       + (b.argb&0xff)*wb       + (c.argb&0xff)*wc);
                if (args->first) {
                    double u = (double)a.u*wa + (double)b.u*wb + (double)c.u*wc;
                    double v = (double)a.v*wa + (double)b.v*wb + (double)c.v*wc;
                    uint8_t r0, g0, b0, a0;
                    cs_sample(args->first, args->first_w, args->first_h, u, v, &r0, &g0, &b0, &a0);
                    float tr = r0, tg = g0, tb = b0, ta = a0;
                    if (args->second) {
                        uint8_t sr, sg, sb, sa;
                        cs_sample(args->second, args->second_w, args->second_h, u, v, &sr, &sg, &sb, &sa);
                        float ov = sa / 255.0f, un = 1.0f - ov;
                        tr = sr*ov + tr*un; tg = sg*ov + tg*un; tb = sb*ov + tb*un; ta = sa*ov + ta*un;
                    }
                    rd = tr * rd / 255.0f; gr = tg * gr / 255.0f; bl = tb * bl / 255.0f; al = ta * al / 255.0f;
                }
                uint8_t fr = cs_frag_unorm(rd), fg = cs_frag_unorm(gr), fb = cs_frag_unorm(bl), fa = cs_frag_unorm(al * alpha_scale);
                uint8_t *d = args->dst + (y * args->dst_w + x) * 4;
                if (args->blend == SWITCH_POLY_BLEND_REPLACE) { d[0]=fr; d[1]=fg; d[2]=fb; d[3]=fa; }
                else if (fa != 0u) {
                    if (args->blend == SWITCH_POLY_BLEND_ADDITIVE) {
                        uint32_t r1=d[0]+cs_div255(fr*fa), g1=d[1]+cs_div255(fg*fa), b1=d[2]+cs_div255(fb*fa), a1=d[3]+cs_div255(fa*fa);
                        d[0]=r1<255?r1:255; d[1]=g1<255?g1:255; d[2]=b1<255?b1:255; d[3]=a1<255?a1:255;
                    } else if (args->blend == SWITCH_POLY_BLEND_SUBTRACTIVE) {
                        int r1=(int)d[0]-cs_div255(fr*fa), g1=(int)d[1]-cs_div255(fg*fa), b1=(int)d[2]-cs_div255(fb*fa), a1=(int)d[3]-cs_div255(fa*fa);
                        d[0]=r1>0?(uint8_t)r1:0; d[1]=g1>0?(uint8_t)g1:0; d[2]=b1>0?(uint8_t)b1:0; d[3]=a1>0?(uint8_t)a1:0;
                    } else {
                        uint32_t inv = 255u - fa;
                        d[0]=cs_div255(fr*fa+d[0]*inv); d[1]=cs_div255(fg*fa+d[1]*inv);
                        d[2]=cs_div255(fb*fa+d[2]*inv); d[3]=cs_div255(fa*fa+d[3]*inv);
                    }
                }
            }
        }
    }
}

typedef struct {
    const uint8_t *src;
    int tid;
} ThreadBlitCtx;

static void *thread_blit_worker(void *arg)
{
    ThreadBlitCtx *ctx = (ThreadBlitCtx *)arg;
    uint8_t *dst = calloc(128 * 96 * 4, 1);
    assert(dst);
    for (int iter = 0; iter < 40; iter++) {
        double sx = 0.75 + 0.02 * (iter % 15);
        double sy = 0.8 + 0.03 * ((iter + ctx->tid) % 10);
        int64_t tint = ctx->tid ? 0xc0a080 : 0x80c0ff;
        float op = ctx->tid ? 0.65f : 0.85f;
        switch_raster_blit_rgba(dst, 128, 96, ctx->src, 64, 48, 0, 0, 64, 48,
                                sx, 0, 0, sy, 3.25, 2.75, tint, 0.4f, op, iter & 1, iter % 6);
    }
    free(dst);
    return NULL;
}

int main(void)
{
    // 1. Catmull-Rom NEON vs scalar: MUST be 0-diff bit-exact across every resolution & edge size!
    struct { int sw, sh, fw, fh, vx, vy, vw, vh; } pcases[] = {
        { 128, 72, 128, 72, 0, 0, 128, 72 },       // 1:1 full
        { 64, 48, 128, 72, 32, 12, 64, 48 },       // 1:1 letterboxed
        { 1024, 576, 1280, 720, 0, 0, 1280, 720 }, // 1.25x handheld
        { 800, 600, 1280, 720, 160, 0, 960, 720 }, // 4:3 letterboxed
        { 1280, 720, 1920, 1080, 0, 0, 1920, 1080 }, // 1.5x docked 1080p
        { 1280, 768, 1280, 720, 40, 0, 1200, 720 },  // downscale
        { 64, 32, 64, 64, 0, 0, 64, 64 },          // vertical-only scale
        { 1, 1, 17, 13, 0, 0, 17, 13 },            // tiny 1x1
        { 2, 2, 19, 15, 0, 0, 19, 15 },            // tiny 2x2
        { 3, 3, 21, 17, 0, 0, 21, 17 },            // tiny 3x3
        { 5, 3, 23, 19, 2, 1, 19, 17 },            // small odd
        { 1000, 4, 2000, 6, 0, 0, 2000, 6 },       // span_w > 1920 heap fallback
    };
    for (size_t c = 0; c < sizeof(pcases) / sizeof(*pcases); c++) {
        int sw = pcases[c].sw, sh = pcases[c].sh, fw = pcases[c].fw, fh = pcases[c].fh;
        uint8_t *src = malloc((size_t)sw * sh * 4);
        uint8_t *fb_a = calloc((size_t)fw * fh * 4, 1);
        uint8_t *fb_b = calloc((size_t)fw * fh * 4, 1);
        assert(src && fb_a && fb_b);
        fill_pattern(src, sw, sh, (uint32_t)(100 + c));
        switch_raster_present_reset_letterbox_cache();
        ref_switch_raster_present_reset_letterbox_cache();
        switch_raster_present_rgba(fb_a, fw, fh, fw * 4, src, sw, sh,
                                   pcases[c].vx, pcases[c].vy, pcases[c].vw, pcases[c].vh, 1, fw / 2, fh / 2);
        ref_switch_raster_present_rgba(fb_b, fw, fh, fw * 4, src, sw, sh,
                                       pcases[c].vx, pcases[c].vy, pcases[c].vw, pcases[c].vh, 1, fw / 2, fh / 2);
        assert(max_abs_diff(fb_a, fb_b, (size_t)fw * fh * 4) == 0);
        free(src); free(fb_a); free(fb_b);
    }

    // 2. Blit parity: translated, subpixel (H, V, 2D), axis-scaled (up, down, flip), rotated across ALL 6 blends!
    const int DW = 67, DH = 53, SW = 41, SH = 33;
    uint8_t *src = malloc((size_t)SW * SH * 4);
    uint8_t *bg0 = malloc((size_t)DW * DH * 4);
    uint8_t *d_neon = malloc((size_t)DW * DH * 4);
    uint8_t *d_ref  = malloc((size_t)DW * DH * 4);
    assert(src && bg0 && d_neon && d_ref);
    fill_pattern(src, SW, SH, 0x12345u);
    fill_pattern(bg0, DW, DH, 0x6789au);

    struct { double xx, xy, yx, yy, tx, ty; int tol; } xforms[] = {
        { 1.0,  0.0,  0.0,  1.0,  5.0,   4.0,  1 }, // integer translated
        { 1.0,  0.0,  0.0,  1.0,  5.35,  4.0,  1 }, // subpixel X only
        { 1.0,  0.0,  0.0,  1.0,  5.0,   4.65, 1 }, // subpixel Y only
        { 1.0,  0.0,  0.0,  1.0,  5.35,  4.65, 1 }, // subpixel 2D
        { 1.0,  0.0,  0.0,  1.0, -3.25, -2.75, 1 }, // subpixel clipped negative
        { 1.45, 0.0,  0.0,  1.35, 3.2,   2.1,  2 }, // axis upscale
        { 0.65, 0.0,  0.0,  0.72, 8.5,   6.5,  2 }, // axis downscale
        {-1.2,  0.0,  0.0, -1.1, 55.0,  42.0,  2 }, // axis negative flip
        { 0.85, 0.52,-0.52, 0.85,22.0,   5.0,  2 }, // rotated
    };
    struct { int64_t tint; float str, op; int mul; } mods[] = {
        { 0xffffff, 0.0f, 1.0f, 1 }, // unmodulated white-mul
        { 0xffffff, 1.0f, 1.0f, 1 }, // white-mul with strength=1.0 (effective_mul fix!)
        { 0xffffff, 0.0f, 0.6f, 1 }, // opacity-only
        { 0xc08040, 0.0f, 0.75f, 1 }, // multiply RGB + opacity
        { 0x40a0e0, 0.45f, 0.8f, 0 }, // lerp RGB + opacity
        { 0xffffff, 0.0f, 0.0f, 1 }, // zero opacity (tests CopyAll!)
    };
    for (size_t xi = 0; xi < sizeof(xforms) / sizeof(*xforms); xi++) {
        for (size_t mi = 0; mi < sizeof(mods) / sizeof(*mods); mi++) {
            for (int blend = 0; blend <= 5; blend++) {
                memcpy(d_neon, bg0, (size_t)DW * DH * 4);
                memcpy(d_ref,  bg0, (size_t)DW * DH * 4);
                switch_raster_blit_rgba(d_neon, DW, DH, src, SW, SH, 0, 0, SW, SH,
                                        xforms[xi].xx, xforms[xi].xy, xforms[xi].yx, xforms[xi].yy,
                                        xforms[xi].tx, xforms[xi].ty,
                                        mods[mi].tint, mods[mi].str, mods[mi].op, mods[mi].mul, blend);
                ref_switch_raster_blit_rgba(d_ref, DW, DH, src, SW, SH, 0, 0, SW, SH,
                                            xforms[xi].xx, xforms[xi].xy, xforms[xi].yx, xforms[xi].yy,
                                            xforms[xi].tx, xforms[xi].ty,
                                            mods[mi].tint, mods[mi].str, mods[mi].op, mods[mi].mul, blend);
                int diff = max_abs_diff(d_neon, d_ref, (size_t)DW * DH * 4);
                assert(diff <= xforms[xi].tol);
            }
        }
    }

    // 3. Fill parity (integer, axis-aligned scaled, rotated, opaque & semi-transparent): 0-diff!
    for (size_t xi = 0; xi < sizeof(xforms) / sizeof(*xforms); xi++) {
        float ops[2] = { 1.0f, 0.55f };
        for (int oi = 0; oi < 2; oi++) {
            memcpy(d_neon, bg0, (size_t)DW * DH * 4);
            memcpy(d_ref,  bg0, (size_t)DW * DH * 4);
            switch_raster_fill_rgba(d_neon, DW, DH, 25, 19,
                                    xforms[xi].xx, xforms[xi].xy, xforms[xi].yx, xforms[xi].yy,
                                    xforms[xi].tx, xforms[xi].ty, 0x3399cc, ops[oi]);
            ref_switch_raster_fill_rgba(d_ref, DW, DH, 25, 19,
                                        xforms[xi].xx, xforms[xi].xy, xforms[xi].yx, xforms[xi].yy,
                                        xforms[xi].tx, xforms[xi].ty, 0x3399cc, ops[oi]);
            assert(max_abs_diff(d_neon, d_ref, (size_t)DW * DH * 4) == 0);
        }
    }

    // 4. Polygon (draw_triangle) parity: untextured flat (all 4 blends), textured flat (all 4 blends), Gouraud
    SwitchPolygonVertex pverts[6] = {
        {  3.2f,  2.7f, 0xd8c09060u, 0.05f, 0.1f },
        { 58.6f,  7.1f, 0xd8c09060u, 0.95f, 0.2f },
        { 14.3f, 47.4f, 0xd8c09060u, 0.2f,  0.9f },
        { 58.6f,  7.1f, 0xffffffffu, 0.95f, 0.2f },
        { 62.1f, 49.8f, 0xffffffffu, 0.9f,  0.95f },
        { 14.3f, 47.4f, 0xffffffffu, 0.2f,  0.9f },
    };
    for (int blend = 0; blend <= 3; blend++) {
        // Untextured flat -> exact 0-diff!
        memcpy(d_neon, bg0, (size_t)DW * DH * 4);
        memcpy(d_ref,  bg0, (size_t)DW * DH * 4);
        SwitchPolygonArgs pa = { .dst = d_neon, .vertices = pverts, .dst_w = DW, .dst_h = DH,
                                 .vertex_count = 6, .blend = blend, .opacity = 0.75f };
        switch_accel_draw_polygon(&pa);
        pa.dst = d_ref;
        ref_switch_accel_draw_polygon(&pa);
        assert(max_abs_diff(d_neon, d_ref, (size_t)DW * DH * 4) == 0);

        // Textured flat (tests hoisted LUT cache + fixed-point UV + NEON span blend!)
        memcpy(d_neon, bg0, (size_t)DW * DH * 4);
        memcpy(d_ref,  bg0, (size_t)DW * DH * 4);
        pa = (SwitchPolygonArgs){ .dst = d_neon, .vertices = pverts, .first = src,
                                  .dst_w = DW, .dst_h = DH, .vertex_count = 6,
                                  .blend = blend, .opacity = 0.75f, .first_w = SW, .first_h = SH };
        switch_accel_draw_polygon(&pa);
        pa.dst = d_ref;
        ref_switch_accel_draw_polygon(&pa);
        assert(max_abs_diff(d_neon, d_ref, (size_t)DW * DH * 4) <= 2);
    }

    // 4b. ABI v3 Polygon Parity (ASan+UBSan): Gouraud untextured, Gouraud 1-tex, 2-tex flat, 2-tex Gouraud
    //     Verified against BOTH -DSWITCH_RASTER_FORCE_SCALAR AND exact C# double-precision reference (<= 2 LSB)!
    {
        const int SW2 = 29, SH2 = 23;
        uint8_t *src2_same = malloc((size_t)SW * SH * 4);
        uint8_t *src2_diff = malloc((size_t)SW2 * SH2 * 4);
        uint8_t *d_cs = malloc((size_t)DW * DH * 4);
        assert(src2_same && src2_diff && d_cs);
        fill_pattern(src2_same, SW, SH, 0xfeedfaceu);
        fill_pattern(src2_diff, SW2, SH2, 0xcafebabeu);

        // Varying RGBA Gouraud + constant-alpha leaf-like Gouraud + thin sliver triangle
        SwitchPolygonVertex gverts[9] = {
            {  2.4f,  3.1f, 0xf0ff2040u, 0.05f, 0.08f },
            { 61.8f,  6.2f, 0x9020ff60u, 0.92f, 0.15f },
            { 11.7f, 48.9f, 0x403050ffu, 0.18f, 0.94f },
            // Constant-alpha Gouraud (Arterial leaf workload)
            { 58.6f,  7.1f, 0xd8f09030u, 0.95f, 0.20f },
            { 64.2f, 50.3f, 0xd830a0f0u, 0.88f, 0.95f },
            { 14.3f, 47.4f, 0xd8b040c0u, 0.20f, 0.90f },
            // Narrow 1-pixel sliver (exercises extreme dc_dx guard!)
            { 30.1f, 10.0f, 0xff0000ffu, 0.1f,  0.1f },
            { 30.3f, 10.2f, 0x00ff0000u, 0.9f,  0.1f },
            { 30.2f, 40.5f, 0x8000ff00u, 0.5f,  0.9f },
        };
        float ops[2] = { 1.0f, 0.65f };
        for (int oi = 0; oi < 2; oi++) {
            for (int blend = 0; blend <= 3; blend++) {
                // (a) Untextured Gouraud
                memcpy(d_neon, bg0, (size_t)DW * DH * 4);
                memcpy(d_ref,  bg0, (size_t)DW * DH * 4);
                memcpy(d_cs,   bg0, (size_t)DW * DH * 4);
                SwitchPolygonArgs pa = { .dst = d_neon, .vertices = gverts, .dst_w = DW, .dst_h = DH,
                                         .vertex_count = 9, .blend = blend, .opacity = ops[oi] };
                switch_accel_draw_polygon(&pa);
                pa.dst = d_ref; ref_switch_accel_draw_polygon(&pa);
                pa.dst = d_cs;  ref_csharp_draw_polygon(&pa);
                assert(max_abs_diff(d_neon, d_ref, (size_t)DW * DH * 4) == 0);
                assert(max_abs_diff(d_neon, d_cs,  (size_t)DW * DH * 4) <= 2);

                // (b) 1-texture Gouraud
                memcpy(d_neon, bg0, (size_t)DW * DH * 4);
                memcpy(d_ref,  bg0, (size_t)DW * DH * 4);
                memcpy(d_cs,   bg0, (size_t)DW * DH * 4);
                pa = (SwitchPolygonArgs){ .dst = d_neon, .vertices = gverts, .first = src,
                                          .dst_w = DW, .dst_h = DH, .vertex_count = 9,
                                          .blend = blend, .opacity = ops[oi], .first_w = SW, .first_h = SH };
                switch_accel_draw_polygon(&pa);
                pa.dst = d_ref; ref_switch_accel_draw_polygon(&pa);
                pa.dst = d_cs;  ref_csharp_draw_polygon(&pa);
                assert(max_abs_diff(d_neon, d_ref, (size_t)DW * DH * 4) <= 1);
                assert(max_abs_diff(d_neon, d_cs,  (size_t)DW * DH * 4) <= 2);

                // (c) 2-texture Flat (same dims + different dims)
                for (int dm = 0; dm < 2; dm++) {
                    memcpy(d_neon, bg0, (size_t)DW * DH * 4);
                    memcpy(d_ref,  bg0, (size_t)DW * DH * 4);
                    memcpy(d_cs,   bg0, (size_t)DW * DH * 4);
                    pa = (SwitchPolygonArgs){
                        .dst = d_neon, .vertices = pverts, .first = src,
                        .second = dm ? src2_diff : src2_same,
                        .dst_w = DW, .dst_h = DH, .vertex_count = 6,
                        .blend = blend, .opacity = ops[oi],
                        .first_w = SW, .first_h = SH,
                        .second_w = dm ? SW2 : SW, .second_h = dm ? SH2 : SH,
                    };
                    switch_accel_draw_polygon(&pa);
                    pa.dst = d_ref; ref_switch_accel_draw_polygon(&pa);
                    pa.dst = d_cs;  ref_csharp_draw_polygon(&pa);
                    assert(max_abs_diff(d_neon, d_ref, (size_t)DW * DH * 4) <= 2);
                    assert(max_abs_diff(d_neon, d_cs,  (size_t)DW * DH * 4) <= 2);

                    // (d) 2-texture Gouraud (same dims + different dims)
                    memcpy(d_neon, bg0, (size_t)DW * DH * 4);
                    memcpy(d_ref,  bg0, (size_t)DW * DH * 4);
                    memcpy(d_cs,   bg0, (size_t)DW * DH * 4);
                    pa.dst = d_neon; pa.vertices = gverts; pa.vertex_count = 9;
                    switch_accel_draw_polygon(&pa);
                    pa.dst = d_ref; ref_switch_accel_draw_polygon(&pa);
                    pa.dst = d_cs;  ref_csharp_draw_polygon(&pa);
                    assert(max_abs_diff(d_neon, d_ref, (size_t)DW * DH * 4) <= 1);
                    assert(max_abs_diff(d_neon, d_cs,  (size_t)DW * DH * 4) <= 2);
                }
            }
        }
        free(src2_same); free(src2_diff); free(d_cs);
    }

    // 4c. ABI v4 switch_accel_lower_leaf NEON vs scalar parity + SWITCH_BUF_REVEAL_RECTS under ASan+UBSan
    {
        float vp_m[16] = { 0.9f, 0, 0, 0, 0, 1.1f, 0, 0, 0, 0, 0.4f, 0.5f, 0.05f, -0.05f, 1.0f, 2.0f };
        float lights[12] = { 0.5f, 0.5f, -0.707f, 0.8f, 0.7f, 0.6f, -0.3f, 0.8f, 0.52f, 0.4f, 0.5f, 0.9f };
        float mats[14] = { 0.9f, 0.5f, 0.4f, 0.85f, 0.1f, 0.05f, 0.02f,
                           0.3f, 0.9f, 0.6f, 0.70f, 0.04f, 0.1f, 0.08f };
        const int VC = 2053, TC = 40;
        float *lv = malloc((size_t)VC * 6 * sizeof(float));
        int32_t *li = malloc((size_t)TC * 3 * sizeof(int32_t));
        int32_t *ltm = malloc((size_t)TC * sizeof(int32_t));
        SwitchPolygonVertex out_a[120], out_b[120];
        assert(lv && li && ltm);
        for (int i = 0; i < VC; i++) {
            float a = (float)i * 0.17f;
            lv[i*6+0] = cosf(a) * 0.5f; lv[i*6+1] = sinf(a) * 0.5f; lv[i*6+2] = (i % 19 == 0) ? -5.0f : 0.2f * cosf(a);
            lv[i*6+3] = sinf(a); lv[i*6+4] = cosf(a); lv[i*6+5] = 0.3f;
        }
        for (int t = 0; t < TC; t++) {
            li[t*3+0] = t % 100; li[t*3+1] = (t*7 + 1000) % VC; li[t*3+2] = (t*13 + 1900) % VC;
            ltm[t] = t & 1;
        }
        li[38*3+0] = -5; li[39*3+2] = VC + 2;
        for (int mc = 1; mc <= 2; mc++) {
            SwitchLeafArgs la = {
                .vertices = lv, .indices = li, .tri_materials = (mc == 1) ? NULL : ltm,
                .materials = mats, .view_proj_m = vp_m, .lights = lights,
                .out_verts = out_a, .vertex_count = VC, .triangle_count = TC,
                .material_count = mc, .light_count = 2, .out_cap = 120,
                .leaf_color_argb = 0xf0e0d0c0u, .viewport_w = 1024.0f, .viewport_h = 576.0f,
                .pos_x = 0.08f, .pos_y = -0.06f, .pos_z = 0.15f,
                .rot_yaw = 0.55f, .rot_pitch = -0.35f, .rot_roll = 0.95f, .scale = 0.87f,
                .fade = 0.77f, .amb_r = 0.2f, .amb_g = 0.25f, .amb_b = 0.3f,
            };
            int32_t na = switch_accel_lower_leaf(&la);
            la.out_verts = out_b;
            int32_t nb = ref_switch_accel_lower_leaf(&la);
            assert(na > 0 && na == nb);
            for (int32_t i = 0; i < na; i++) {
                assert(fabsf(out_a[i].x - out_b[i].x) < 1e-4f);
                assert(fabsf(out_a[i].y - out_b[i].y) < 1e-4f);
                assert(out_a[i].argb == out_b[i].argb);
            }
        }
        free(lv); free(li); free(ltm);

        // SWITCH_BUF_REVEAL_RECTS under ASan+UBSan
        int32_t rrects[] = { 0, 2, DW, 10, 5, 12, 27, 45, -10, 40, 15, DH + 5, 10, 10, 5, 20 };
        memcpy(d_neon, bg0, (size_t)DW * DH * 4);
        memcpy(d_ref,  bg0, (size_t)DW * DH * 4);
        SwitchBufferOpArgs ra = {
            .dst = d_neon, .src = d_neon, .op = SWITCH_BUF_REVEAL_RECTS,
            .byte_len = DW * DH * 4, .arg0 = DW, .arg1 = DH, .arg2 = 4,
            .arg64 = (int64_t)(uintptr_t)rrects,
        };
        uint8_t *rsrc = malloc((size_t)DW * DH * 4);
        assert(rsrc);
        fill_pattern(rsrc, DW, DH, 0x998877u);
        ra.src = rsrc;
        assert(switch_accel_buffer_op(&ra) == 1);
        ra.dst = d_ref;
        assert(ref_switch_accel_buffer_op(&ra) == 1);
        assert(max_abs_diff(d_neon, d_ref, (size_t)DW * DH * 4) == 0);
        free(rsrc);

        // 4d. Integer H-flip (-1, 1), opaque/transparent span fast paths, dv_fp==0 textured poly, and SWITCH_BUF_SET_CLIP_RECT parity
        uint8_t *hsrc = malloc(64 * 48 * 4);
        assert(hsrc);
        for (int y = 0; y < 48; y++) {
            for (int x = 0; x < 64; x++) {
                size_t p = ((size_t)y * 64u + (size_t)x) * 4u;
                hsrc[p + 0] = (uint8_t)((x * 7 + y * 3) & 255);
                hsrc[p + 1] = (uint8_t)((x * 5 + y * 11) & 255);
                hsrc[p + 2] = (uint8_t)((x * 13 + y * 2) & 255);
                // Mix full-transparent 8px blocks, full-opaque 8px blocks, and partial-alpha blocks
                hsrc[p + 3] = (x < 16) ? 0u : (x < 40 ? 255u : (uint8_t)((x * 19 + y * 23) & 255));
            }
        }
        int hblends[] = { SWITCH_BLEND_ALPHA, SWITCH_BLEND_ADDITIVE, SWITCH_BLEND_SUBTRACTIVE, SWITCH_BLEND_COPY, SWITCH_BLEND_COPY_ALL };
        double htxs[] = { 60.0, 20.0, (double)DW + 12.0 };
        double htys[] = { 4.0, -10.0, (double)DH - 20.0 };
        for (int bi = 0; bi < 5; bi++) {
            for (int ti = 0; ti < 3; ti++) {
                for (int mod = 0; mod < 3; mod++) {
                    int64_t tint = (mod == 0) ? 0xffffff : (mod == 1 ? 0x80a0c0 : 0x40c080);
                    float tstr = (mod == 2) ? 0.4f : 0.0f;
                    float op = (mod == 0) ? 1.0f : (mod == 1 ? 1.0f : 0.65f);
                    int mult = (mod == 1) ? 1 : 0;
                    memcpy(d_neon, bg0, (size_t)DW * DH * 4);
                    memcpy(d_ref,  bg0, (size_t)DW * DH * 4);
                    switch_raster_blit_rgba(d_neon, DW, DH, hsrc, 64, 48, 2, 3, 58, 42,
                        -1.0, 0.0, 0.0, 1.0, htxs[ti], htys[ti], tint, tstr, op, mult, hblends[bi]);
                    ref_switch_raster_blit_rgba(d_ref, DW, DH, hsrc, 64, 48, 2, 3, 58, 42,
                        -1.0, 0.0, 0.0, 1.0, htxs[ti], htys[ti], tint, tstr, op, mult, hblends[bi]);
                    assert(max_abs_diff(d_neon, d_ref, (size_t)DW * DH * 4) <= (mod == 0 ? 0 : (mod == 1 ? 1 : 2)));
                }
            }
        }

        // Tilted dv_fp==0 textured card polygon (opaque & dimmed & additive) NEON vs scalar parity
        SwitchPolygonVertex card_v[6] = {
            { 12.0f, 5.25f, 0xffffffffu, 0.0f, 0.0f }, { 58.0f, 5.25f, 0xffffffffu, 1.0f, 0.0f }, { 6.0f, 44.75f, 0xffffffffu, 0.0f, 1.0f },
            { 58.0f, 5.25f, 0xffffffffu, 1.0f, 0.0f }, { 52.0f, 44.75f, 0xffffffffu, 1.0f, 1.0f }, { 6.0f, 44.75f, 0xffffffffu, 0.0f, 1.0f },
        };
        uint32_t card_cols[3] = { 0xffffffffu, 0xff808080u, 0xb0d0e0f0u };
        int pblends[3] = { SWITCH_POLY_BLEND_ALPHA, SWITCH_POLY_BLEND_ADDITIVE, SWITCH_POLY_BLEND_SUBTRACTIVE };
        for (int ci = 0; ci < 3; ci++) {
            for (int v = 0; v < 6; v++) card_v[v].argb = card_cols[ci];
            for (int pi = 0; pi < 3; pi++) {
                memcpy(d_neon, bg0, (size_t)DW * DH * 4);
                memcpy(d_ref,  bg0, (size_t)DW * DH * 4);
                SwitchPolygonArgs cpa = {
                    .dst = d_neon, .vertices = card_v, .first = hsrc, .second = NULL,
                    .dst_w = DW, .dst_h = DH, .vertex_count = 6,
                    .blend = pblends[pi], .opacity = (ci == 2 ? 0.8f : 1.0f),
                    .first_w = 64, .first_h = 48
                };
                switch_accel_draw_polygon(&cpa);
                cpa.dst = d_ref;
                ref_switch_accel_draw_polygon(&cpa);
                assert(max_abs_diff(d_neon, d_ref, (size_t)DW * DH * 4) <= (ci == 0 ? 0 : 1));
            }
        }

        // SWITCH_BUF_SET_CLIP_RECT parity: clipped blit/fill/polygon matches unclipped inside rect (0-diff!) and preserves outside
        {
            const int CX0 = 13, CY0 = 9, CX1 = 49, CY1 = 37;
            uint8_t *d_full_neon = malloc((size_t)DW * DH * 4);
            uint8_t *d_full_ref  = malloc((size_t)DW * DH * 4);
            assert(d_full_neon && d_full_ref);
            memcpy(d_full_neon, bg0, (size_t)DW * DH * 4);
            memcpy(d_full_ref,  bg0, (size_t)DW * DH * 4);
            memcpy(d_neon, bg0, (size_t)DW * DH * 4);
            memcpy(d_ref,  bg0, (size_t)DW * DH * 4);

            // Unclipped reference sequences (NEON and scalar separately)
            for (int v = 0; v < 6; v++) card_v[v].argb = 0xffffffffu;
            SwitchPolygonArgs cpa = { .dst = d_full_neon, .vertices = card_v, .first = hsrc, .dst_w = DW, .dst_h = DH, .vertex_count = 6, .blend = SWITCH_POLY_BLEND_ALPHA, .opacity = 1.0f, .first_w = 64, .first_h = 48 };
            switch_raster_fill_rgba(d_full_neon, DW, DH, 50, 40, 1.0, 0.0, 0.0, 1.0, 5.0, 5.0, 0x204060, 0.5f);
            switch_raster_blit_rgba(d_full_neon, DW, DH, hsrc, 64, 48, 0, 0, 64, 48, 1.0, 0.0, 0.0, 1.0, 2.0, 2.0, 0xffffff, 0.0f, 1.0f, 0, SWITCH_BLEND_ALPHA);
            switch_raster_blit_rgba(d_full_neon, DW, DH, hsrc, 64, 48, 0, 0, 64, 48, -1.0, 0.0, 0.0, 1.0, 62.0, 3.0, 0x80a0ff, 0.0f, 0.7f, 1, SWITCH_BLEND_ALPHA);
            switch_raster_blit_rgba(d_full_neon, DW, DH, hsrc, 64, 48, 0, 0, 64, 48, 0.9, 0.25, -0.25, 0.9, 12.0, 4.0, 0xffffff, 0.0f, 0.8f, 0, SWITCH_BLEND_ALPHA);
            switch_accel_draw_polygon(&cpa);

            ref_switch_raster_fill_rgba(d_full_ref, DW, DH, 50, 40, 1.0, 0.0, 0.0, 1.0, 5.0, 5.0, 0x204060, 0.5f);
            ref_switch_raster_blit_rgba(d_full_ref, DW, DH, hsrc, 64, 48, 0, 0, 64, 48, 1.0, 0.0, 0.0, 1.0, 2.0, 2.0, 0xffffff, 0.0f, 1.0f, 0, SWITCH_BLEND_ALPHA);
            ref_switch_raster_blit_rgba(d_full_ref, DW, DH, hsrc, 64, 48, 0, 0, 64, 48, -1.0, 0.0, 0.0, 1.0, 62.0, 3.0, 0x80a0ff, 0.0f, 0.7f, 1, SWITCH_BLEND_ALPHA);
            ref_switch_raster_blit_rgba(d_full_ref, DW, DH, hsrc, 64, 48, 0, 0, 64, 48, 0.9, 0.25, -0.25, 0.9, 12.0, 4.0, 0xffffff, 0.0f, 0.8f, 0, SWITCH_BLEND_ALPHA);
            cpa.dst = d_full_ref;
            ref_switch_accel_draw_polygon(&cpa);

            // Clipped via SWITCH_BUF_SET_CLIP_RECT (NEON and scalar ref)
            SwitchBufferOpArgs clip_on = {
                .op = SWITCH_BUF_SET_CLIP_RECT, .arg0 = CX1, .arg1 = CY1, .arg2 = 1,
                .arg64 = (int64_t)(((uint64_t)(uint32_t)CY0 << 32) | (uint32_t)CX0)
            };
            SwitchBufferOpArgs clip_off = { .op = SWITCH_BUF_SET_CLIP_RECT, .arg2 = 0 };
            assert(switch_accel_buffer_op(&clip_on) == 1);
            assert(ref_switch_accel_buffer_op(&clip_on) == 1);

            switch_raster_fill_rgba(d_neon, DW, DH, 50, 40, 1.0, 0.0, 0.0, 1.0, 5.0, 5.0, 0x204060, 0.5f);
            switch_raster_blit_rgba(d_neon, DW, DH, hsrc, 64, 48, 0, 0, 64, 48, 1.0, 0.0, 0.0, 1.0, 2.0, 2.0, 0xffffff, 0.0f, 1.0f, 0, SWITCH_BLEND_ALPHA);
            switch_raster_blit_rgba(d_neon, DW, DH, hsrc, 64, 48, 0, 0, 64, 48, -1.0, 0.0, 0.0, 1.0, 62.0, 3.0, 0x80a0ff, 0.0f, 0.7f, 1, SWITCH_BLEND_ALPHA);
            switch_raster_blit_rgba(d_neon, DW, DH, hsrc, 64, 48, 0, 0, 64, 48, 0.9, 0.25, -0.25, 0.9, 12.0, 4.0, 0xffffff, 0.0f, 0.8f, 0, SWITCH_BLEND_ALPHA);
            cpa.dst = d_neon;
            switch_accel_draw_polygon(&cpa);

            ref_switch_raster_fill_rgba(d_ref, DW, DH, 50, 40, 1.0, 0.0, 0.0, 1.0, 5.0, 5.0, 0x204060, 0.5f);
            ref_switch_raster_blit_rgba(d_ref, DW, DH, hsrc, 64, 48, 0, 0, 64, 48, 1.0, 0.0, 0.0, 1.0, 2.0, 2.0, 0xffffff, 0.0f, 1.0f, 0, SWITCH_BLEND_ALPHA);
            ref_switch_raster_blit_rgba(d_ref, DW, DH, hsrc, 64, 48, 0, 0, 64, 48, -1.0, 0.0, 0.0, 1.0, 62.0, 3.0, 0x80a0ff, 0.0f, 0.7f, 1, SWITCH_BLEND_ALPHA);
            ref_switch_raster_blit_rgba(d_ref, DW, DH, hsrc, 64, 48, 0, 0, 64, 48, 0.9, 0.25, -0.25, 0.9, 12.0, 4.0, 0xffffff, 0.0f, 0.8f, 0, SWITCH_BLEND_ALPHA);
            cpa.dst = d_ref;
            ref_switch_accel_draw_polygon(&cpa);

            assert(switch_accel_buffer_op(&clip_off) == 1);
            assert(ref_switch_accel_buffer_op(&clip_off) == 1);

            for (int y = 0; y < DH; y++) {
                for (int x = 0; x < DW; x++) {
                    size_t off = ((size_t)y * (size_t)DW + (size_t)x) * 4u;
                    int inside = (x >= CX0 && x < CX1 && y >= CY0 && y < CY1);
                    assert(memcmp(d_neon + off, (inside ? d_full_neon : bg0) + off, 4) == 0);
                    assert(memcmp(d_ref  + off, (inside ? d_full_ref  : bg0) + off, 4) == 0);
                }
            }
            free(d_full_neon);
            free(d_full_ref);
        }
        free(hsrc);
    }

    // 5. Codecs surface ops parity: surf_blit_alpha_key, surf_scale_blit_alpha_key, surf_blend_over (0-diff!)
    {
        uint8_t *s_src = malloc((size_t)DW * DH * 4);
        assert(s_src);
        fill_pattern(s_src, DW, DH, 0xabcdefu);
        // Inject explicit colorkey pixels (0x12, 0x34, 0x56)
        for (int i = 0; i < DW * DH; i += 7) {
            s_src[i*4] = 0x12; s_src[i*4+1] = 0x34; s_src[i*4+2] = 0x56; s_src[i*4+3] = 255;
        }
        int64_t keys[2] = { -1, 0x123456 };
        for (int ki = 0; ki < 2; ki++) {
            // surf_blit_alpha_key
            memcpy(d_neon, bg0, (size_t)DW * DH * 4);
            memcpy(d_ref,  bg0, (size_t)DW * DH * 4);
            SwitchSurfaceOpArgs a = { .dst = d_neon, .src = s_src, .op = SWITCH_SURF_BLIT_ALPHA_KEY,
                .dst_w = DW, .dst_h = DH, .src_w = DW, .src_h = DH,
                .sx = 1, .sy = 2, .sw = DW - 3, .sh = DH - 4, .dx = 2, .dy = 1, .color = keys[ki] };
            assert(switch_accel_surface_op(&a) == 1);
            a.dst = d_ref;
            assert(ref_switch_accel_surface_op(&a) == 1);
            assert(max_abs_diff(d_neon, d_ref, (size_t)DW * DH * 4) == 0);

            // surf_scale_blit_alpha_key (upscale + downscale)
            int dws[2] = { DW, 23 }, dhs[2] = { DH, 19 };
            for (int si = 0; si < 2; si++) {
                memcpy(d_neon, bg0, (size_t)DW * DH * 4);
                memcpy(d_ref,  bg0, (size_t)DW * DH * 4);
                a = (SwitchSurfaceOpArgs){ .dst = d_neon, .src = s_src, .op = SWITCH_SURF_SCALE_BLIT_ALPHA_KEY,
                    .dst_w = DW, .dst_h = DH, .src_w = DW, .src_h = DH,
                    .sx = 2, .sy = 1, .sw = 31, .sh = 25, .dx = 3, .dy = 2, .dw = dws[si], .dh = dhs[si],
                    .clip_l = 1, .clip_t = 1, .clip_r = DW - 1, .clip_b = DH - 1, .color = keys[ki] };
                assert(switch_accel_surface_op(&a) == 1);
                a.dst = d_ref;
                assert(ref_switch_accel_surface_op(&a) == 1);
                assert(max_abs_diff(d_neon, d_ref, (size_t)DW * DH * 4) == 0);
            }

            // surf_blend_over (alpha & additive, various alpha values)
            int alphas[4] = { 0, 8, 128, 255 };
            int ops[2] = { SWITCH_SURF_ALPHA_BLEND_OVER, SWITCH_SURF_ADDITIVE_BLEND_OVER };
            for (int oi = 0; oi < 2; oi++) {
                for (int ai = 0; ai < 4; ai++) {
                    memset(d_neon, 0, (size_t)DW * DH * 4);
                    memset(d_ref,  0, (size_t)DW * DH * 4);
                    a = (SwitchSurfaceOpArgs){ .dst = d_neon, .src = s_src, .bg = bg0, .op = ops[oi],
                        .dst_w = DW, .dst_h = DH, .src_w = DW, .src_h = DH, .bg_w = DW, .bg_h = DH,
                        .sx = 1, .sy = 1, .sw = DW - 2, .sh = DH - 2, .dx = 1, .dy = 1,
                        .alpha = alphas[ai], .color = keys[ki] };
                    assert(switch_accel_surface_op(&a) == 1);
                    a.dst = d_ref;
                    assert(ref_switch_accel_surface_op(&a) == 1);
                    assert(max_abs_diff(d_neon, d_ref, (size_t)DW * DH * 4) == 0);
                }
            }
        }

        // 5b. surf_scale_copy_rect NEON vs scalar AND vs exact C# 4-loop area-weighted reference (<= 1 LSB)
        struct { int sx, sy, sw, sh, dx, dy, dw, dh, opaque; } sc_cases[] = {
            { 0, 0, DW, DH, 2, 1, 17, 13, 0 },        // ~4x downscale with alpha
            { 0, 0, DW, DH, 0, 0, 17, 13, 1 },        // ~4x downscale opaque
            { 3, 2, 29, 23, 5, 4, 47, 39, 0 },        // upscale + subrect
            { 1, 1, 55, 43, 4, 3, 21, 17, 1 },        // non-integer downscale (mid_rows >= 1)
            { -4, -3, 40, 30, 1, 1, 25, 19, 0 },      // partially OOB negative source origin
        };
        uint8_t *d_cs_sc = malloc((size_t)DW * DH * 4);
        assert(d_cs_sc);
        for (size_t ci = 0; ci < sizeof(sc_cases) / sizeof(*sc_cases); ci++) {
            memcpy(d_neon,  bg0, (size_t)DW * DH * 4);
            memcpy(d_ref,   bg0, (size_t)DW * DH * 4);
            memcpy(d_cs_sc, bg0, (size_t)DW * DH * 4);
            SwitchSurfaceOpArgs a = {
                .dst = d_neon, .src = s_src, .op = SWITCH_SURF_SCALE_COPY_RECT,
                .dst_w = DW, .dst_h = DH, .src_w = DW, .src_h = DH,
                .sx = sc_cases[ci].sx, .sy = sc_cases[ci].sy, .sw = sc_cases[ci].sw, .sh = sc_cases[ci].sh,
                .dx = sc_cases[ci].dx, .dy = sc_cases[ci].dy, .dw = sc_cases[ci].dw, .dh = sc_cases[ci].dh,
                .clip_l = 1, .clip_t = 1, .clip_r = DW - 1, .clip_b = DH - 1,
                .flags = sc_cases[ci].opaque,
            };
            assert(switch_accel_surface_op(&a) == 1);
            a.dst = d_ref;
            assert(ref_switch_accel_surface_op(&a) == 1);
            // Reference 4-loop matching RgbaSurfaceOps.cs:ScaleCopyRect exactly
            int l = a.clip_l > 0 ? a.clip_l : 0; if (a.dx > l) l = a.dx;
            int t = a.clip_t > 0 ? a.clip_t : 0; if (a.dy > t) t = a.dy;
            int r = DW < a.clip_r ? DW : a.clip_r; if (a.dx + a.dw < r) r = a.dx + a.dw;
            int b = DH < a.clip_b ? DH : a.clip_b; if (a.dy + a.dh < b) b = a.dy + a.dh;
            for (int y = t; y < b; y++) {
                float sy0 = (float)((int64_t)(y - a.dy) * a.sh) / (float)a.dh;
                float sy1 = (float)((int64_t)(y - a.dy + 1) * a.sh) / (float)a.dh;
                int fr = (int)sy0, lr = ((float)(int)sy1 == sy1) ? (int)sy1 : ((int)sy1 + 1);
                for (int x = l; x < r; x++) {
                    float sx0 = (float)((int64_t)(x - a.dx) * a.sw) / (float)a.dw;
                    float sx1 = (float)((int64_t)(x - a.dx + 1) * a.sw) / (float)a.dw;
                    int fc = (int)sx0, lc = ((float)(int)sx1 == sx1) ? (int)sx1 : ((int)sx1 + 1);
                    float tot = 0, rr = 0, gg = 0, bb = 0, aa = 0;
                    for (int sr = fr; sr < lr; sr++) {
                        int ir = a.sy + sr;
                        if (ir < 0 || ir >= DH) continue;
                        float yw = fminf(sy1, (float)(sr + 1)) - fmaxf(sy0, (float)sr);
                        for (int sc = fc; sc < lc; sc++) {
                            int ic = a.sx + sc;
                            if (ic < 0 || ic >= DW) continue;
                            float w = (fminf(sx1, (float)(sc + 1)) - fmaxf(sx0, (float)sc)) * yw;
                            const uint8_t *sp = s_src + (ir * DW + ic) * 4;
                            tot += w; rr += sp[0]*w; gg += sp[1]*w; bb += sp[2]*w; aa += sp[3]*w;
                        }
                    }
                    if (tot <= 0.0f) continue;
                    uint8_t *dp = d_cs_sc + (y * DW + x) * 4;
                    int ir0 = (int)(rr / tot + 0.5f), ig0 = (int)(gg / tot + 0.5f);
                    int ib0 = (int)(bb / tot + 0.5f), ia0 = (int)(aa / tot + 0.5f);
                    dp[0] = (uint8_t)(ir0 < 0 ? 0 : (ir0 > 255 ? 255 : ir0));
                    dp[1] = (uint8_t)(ig0 < 0 ? 0 : (ig0 > 255 ? 255 : ig0));
                    dp[2] = (uint8_t)(ib0 < 0 ? 0 : (ib0 > 255 ? 255 : ib0));
                    dp[3] = a.flags ? 255u : (uint8_t)(ia0 < 0 ? 0 : (ia0 > 255 ? 255 : ia0));
                }
            }
            assert(max_abs_diff(d_neon, d_ref,   (size_t)DW * DH * 4) <= 1);
            assert(max_abs_diff(d_neon, d_cs_sc, (size_t)DW * DH * 4) <= 1);
        }
        // Extreme vertical downscale (> 255 middle rows) under ASan+UBSan
        {
            uint8_t *tall_src = malloc(16 * 300 * 4);
            uint8_t *tall_a = calloc(8 * 1 * 4, 1);
            uint8_t *tall_b = calloc(8 * 1 * 4, 1);
            assert(tall_src && tall_a && tall_b);
            fill_pattern(tall_src, 16, 300, 0x314159u);
            SwitchSurfaceOpArgs ta = {
                .dst = tall_a, .src = tall_src, .op = SWITCH_SURF_SCALE_COPY_RECT,
                .dst_w = 8, .dst_h = 1, .src_w = 16, .src_h = 300,
                .sx = 0, .sy = 0, .sw = 16, .sh = 300, .dx = 0, .dy = 0, .dw = 8, .dh = 1,
                .clip_l = 0, .clip_t = 0, .clip_r = 8, .clip_b = 1, .flags = 0,
            };
            assert(switch_accel_surface_op(&ta) == 1);
            ta.dst = tall_b;
            assert(ref_switch_accel_surface_op(&ta) == 1);
            assert(max_abs_diff(tall_a, tall_b, 8 * 4) <= 1);
            free(tall_src); free(tall_a); free(tall_b);
        }
        free(d_cs_sc);

        // 5c. surf_movie_mask_apply NEON vs scalar (0-diff bit-exact, dst!=src & dst==src, carry edge cases!)
        {
            uint8_t *mm = malloc((size_t)DW * DH);
            assert(mm);
            for (int i = 0; i < DW * DH; i++) mm[i] = (uint8_t)((i * 37 + 13) & 255);
            // Force bit-24 carry edge case: a=1, r=255, g=255, m=255 -> (0x01ffff*255)>>24 == 1!
            s_src[0] = 255; s_src[1] = 255; s_src[2] = 255; s_src[3] = 1; mm[0] = 255;
            s_src[4] = 255; s_src[5] = 255; s_src[6] = 255; s_src[7] = 255; mm[1] = 255;
            // dst != src (preserves dst RGB, only writes alpha)
            memcpy(d_neon, bg0, (size_t)DW * DH * 4);
            memcpy(d_ref,  bg0, (size_t)DW * DH * 4);
            SwitchSurfaceOpArgs ma = {
                .dst = d_neon, .src = s_src, .mask = mm, .op = SWITCH_SURF_MOVIE_MASK_APPLY,
                .dst_w = DW, .dst_h = DH, .mask_w = DW - 4, .mask_h = DH - 4, .dx = 2, .dy = 1,
            };
            assert(switch_accel_surface_op(&ma) == 1);
            ma.dst = d_ref;
            assert(ref_switch_accel_surface_op(&ma) == 1);
            assert(max_abs_diff(d_neon, d_ref, (size_t)DW * DH * 4) == 0);
            // dst == src in-place (dx=0, dy=0 hits carry pixel at index 0!)
            memcpy(d_neon, s_src, (size_t)DW * DH * 4);
            memcpy(d_ref,  s_src, (size_t)DW * DH * 4);
            ma = (SwitchSurfaceOpArgs){
                .dst = d_neon, .src = d_neon, .mask = mm, .op = SWITCH_SURF_MOVIE_MASK_APPLY,
                .dst_w = DW, .dst_h = DH, .mask_w = DW, .mask_h = DH, .dx = 0, .dy = 0,
            };
            assert(switch_accel_surface_op(&ma) == 1);
            ma.dst = d_ref; ma.src = d_ref;
            assert(ref_switch_accel_surface_op(&ma) == 1);
            assert(max_abs_diff(d_neon, d_ref, (size_t)DW * DH * 4) == 0);
            assert(d_neon[3] == 1 && d_neon[7] == 254);
            free(mm);
        }

        // 5d. SWITCH_SURF_MOSAIC_RECT NEON vs scalar vs Graphics.Surfaces.cs:MosaicSurfaceRect (0-diff bit-exact!)
        {
            uint8_t *d_cs_mos = malloc((size_t)DW * DH * 4);
            assert(d_cs_mos);
            int dots[4] = { 1, 3, 7, 100 };
            for (int mode = 0; mode < 2; mode++) { // 0 = two-surface (src!=NULL), 1 = in-place (src==NULL)
                for (int opq = 0; opq < 2; opq++) {
                    for (int di = 0; di < 4; di++) {
                        int dot = dots[di];
                        int sx0 = mode ? 5 : 3, sy0 = mode ? 4 : 2;
                        int dx0 = 5, dy0 = 4, mw = 41, mh = 33;
                        memcpy(d_neon,   mode ? s_src : bg0, (size_t)DW * DH * 4);
                        memcpy(d_ref,    mode ? s_src : bg0, (size_t)DW * DH * 4);
                        memcpy(d_cs_mos, mode ? s_src : bg0, (size_t)DW * DH * 4);
                        const uint8_t *m_from = s_src;
                        for (int y = 0; y < mh; y++) {
                            int sr = (sy0 + (y - y % dot)) * DW + sx0;
                            int dr = (dy0 + y) * DW + dx0;
                            for (int x = 0; x < mw; x++) {
                                int at = (sr + (x - x % dot)) * 4, into = (dr + x) * 4;
                                d_cs_mos[into + 0] = m_from[at + 0];
                                d_cs_mos[into + 1] = m_from[at + 1];
                                d_cs_mos[into + 2] = m_from[at + 2];
                                d_cs_mos[into + 3] = opq ? 255u : m_from[at + 3];
                            }
                        }
                        SwitchSurfaceOpArgs ma = {
                            .dst = d_neon, .src = mode ? NULL : s_src, .op = SWITCH_SURF_MOSAIC_RECT,
                            .dst_w = DW, .dst_h = DH, .src_w = mode ? 0 : DW, .src_h = mode ? 0 : DH,
                            .sx = mode ? 0 : sx0, .sy = mode ? 0 : sy0,
                            .dx = dx0, .dy = dy0, .dw = mw, .dh = mh, .alpha = dot, .flags = opq,
                        };
                        assert(switch_accel_surface_op(&ma) == 1);
                        ma.dst = d_ref;
                        assert(ref_switch_accel_surface_op(&ma) == 1);
                        assert(max_abs_diff(d_neon, d_ref,    (size_t)DW * DH * 4) == 0);
                        assert(max_abs_diff(d_neon, d_cs_mos, (size_t)DW * DH * 4) == 0);
                    }
                }
            }
            free(d_cs_mos);
        }
        free(s_src);
    }

    // 6. Arterial dense map hot paths: narrow 4x13 subpixel-translated sprites with alternating tints
    // (exercises 4-entry TLS ChannelLuts LRU cache & ilen<8 NEON skip) + consecutive polygons with
    // alternating flat colors (exercises TLS PolyFlatLuts cache) — must be 0-diff vs scalar reference!
    {
        uint8_t *dot_src = malloc(64 * 64 * 4);
        assert(dot_src);
        fill_pattern(dot_src, 64, 64, 0x727272u);
        memcpy(d_neon, bg0, (size_t)DW * DH * 4);
        memcpy(d_ref,  bg0, (size_t)DW * DH * 4);
        const int64_t tints[6] = { 0x808080, 0x404040, 0xffffff, 0xff8040, 0x2060a0, 0x404040 };
        for (int i = 0; i < 60; i++) {
            double tx = -1.75 + (double)((i * 7) % (DW - 4)) + 0.25 * (double)(i & 3);
            double ty = -0.5 + (double)((i * 5) % (DH - 12)) + 0.125 * (double)(i & 7);
            int64_t tint = tints[i % 6];
            switch_raster_blit_rgba(d_neon, DW, DH, dot_src, 64, 64, 8, 8, 4, 13,
                1.0, 0.0, 0.0, 1.0, tx, ty, tint, 0.0f, 1.0f, 1, SWITCH_BLEND_ALPHA);
            ref_switch_raster_blit_rgba(d_ref, DW, DH, dot_src, 64, 64, 8, 8, 4, 13,
                1.0, 0.0, 0.0, 1.0, tx, ty, tint, 0.0f, 1.0f, 1, SWITCH_BLEND_ALPHA);
        }
        assert(max_abs_diff(d_neon, d_ref, (size_t)DW * DH * 4) == 0);

        const uint32_t poly_colors[4] = { 0xffffffffu, 0xc080a0ffu, 0xffffffffu, 0x80404040u };
        for (int p = 0; p < 8; p++) {
            float ox = (float)((p * 7) % (DW - 18));
            float oy = (float)((p * 5) % (DH - 14));
            uint32_t c = poly_colors[p & 3];
            SwitchPolygonVertex pv[3] = {
                { ox, oy, c, 0.0f, 0.0f },
                { ox + 16.0f, oy + 2.0f, c, 1.0f, 0.0f },
                { ox + 2.0f, oy + 12.0f, c, 0.0f, 1.0f },
            };
            SwitchPolygonArgs pa = {
                .dst = d_neon, .dst_w = DW, .dst_h = DH,
                .vertices = pv, .vertex_count = 3,
                .blend = SWITCH_POLY_BLEND_ALPHA, .opacity = (p & 1) ? 0.75f : 1.0f,
                .first = dot_src, .first_w = 64, .first_h = 64,
                .second = (p & 2) ? dot_src : NULL, .second_w = 64, .second_h = 64,
            };
            switch_accel_draw_polygon(&pa);
            pa.dst = d_ref;
            ref_switch_accel_draw_polygon(&pa);
        }
        assert(max_abs_diff(d_neon, d_ref, (size_t)DW * DH * 4) <= 2);
        // Verify TLS PolyFlatLuts cache produces 0-diff when the same flat color repeats across draws
        uint8_t *d_poly_repeat = malloc((size_t)DW * DH * 4);
        assert(d_poly_repeat);
        memcpy(d_neon, bg0, (size_t)DW * DH * 4);
        memcpy(d_poly_repeat, bg0, (size_t)DW * DH * 4);
        SwitchPolygonVertex pv_rep[3] = {
            { 4.0f, 4.0f, 0xc080a0ffu, 0.0f, 0.0f },
            { 28.0f, 6.0f, 0xc080a0ffu, 1.0f, 0.0f },
            { 6.0f, 24.0f, 0xc080a0ffu, 0.0f, 1.0f },
        };
        SwitchPolygonVertex pv_flush[3] = {
            { 0.0f, 0.0f, 0x40102030u, 0.0f, 0.0f },
            { 2.0f, 0.0f, 0x40102030u, 1.0f, 0.0f },
            { 0.0f, 2.0f, 0x40102030u, 0.0f, 1.0f },
        };
        uint8_t *scratch_flush = calloc((size_t)DW * DH * 4, 1);
        assert(scratch_flush);
        SwitchPolygonArgs pa_rep = {
            .dst = d_neon, .dst_w = DW, .dst_h = DH, .vertices = pv_rep, .vertex_count = 3,
            .blend = SWITCH_POLY_BLEND_ALPHA, .opacity = 0.75f,
            .first = dot_src, .first_w = 64, .first_h = 64,
        };
        SwitchPolygonArgs pa_flush = {
            .dst = scratch_flush, .dst_w = DW, .dst_h = DH, .vertices = pv_flush, .vertex_count = 3,
            .blend = SWITCH_POLY_BLEND_ALPHA, .opacity = 0.5f,
            .first = dot_src, .first_w = 64, .first_h = 64,
        };
        switch_accel_draw_polygon(&pa_flush); // force cold TLS LUT rebuild
        switch_accel_draw_polygon(&pa_rep);   // builds LUT for 0xc080a0ff @ 0.75f
        pa_rep.dst = d_poly_repeat;
        switch_accel_draw_polygon(&pa_rep);   // hits cached TLS LUT
        assert(max_abs_diff(d_neon, d_poly_repeat, (size_t)DW * DH * 4) == 0);
        free(scratch_flush);
        free(d_poly_repeat);
        free(dot_src);
    }

    // 7. New Fukan/Arterial bit-exact parity tests under ASan+UBSan:
    //    (a) Narrow 4-pixel NEON blit_subpixel_translated (w = 4, 5, 6, 7, 12) across all 6 blends, 4 mod modes, 4 subpixel phases
    {
        uint8_t *nsrc = malloc(32 * 32 * 4);
        assert(nsrc);
        fill_pattern(nsrc, 32, 32, 0x443801u);
        const int widths[5] = { 4, 5, 6, 7, 12 };
        const double subx[4] = { 0.0, 0.3, 0.0, 0.3 };
        const double suby[4] = { 0.0, 0.0, 0.4, 0.4 };
        struct { int64_t tint; float str, op; int mul; } nmods[4] = {
            { 0xffffff, 0.0f, 1.0f, 1 },   // unmodulated
            { 0xffffff, 0.0f, 0.65f, 1 },  // opacity only
            { 0xc08040, 0.0f, 0.85f, 1 },  // multiply RGB + opacity
            { 0x3090e0, 0.5f, 0.75f, 0 },  // lerp RGB + opacity
        };
        for (int wi = 0; wi < 5; wi++) {
            int w = widths[wi];
            for (int si = 0; si < 4; si++) {
                for (int mi = 0; mi < 4; mi++) {
                    for (int blend = 0; blend <= 5; blend++) {
                        memcpy(d_neon, bg0, (size_t)DW * DH * 4);
                        memcpy(d_ref,  bg0, (size_t)DW * DH * 4);
                        switch_raster_blit_rgba(d_neon, DW, DH, nsrc, 32, 32, 2, 3, w, 13,
                            1.0, 0.0, 0.0, 1.0, 7.0 + subx[si], 5.0 + suby[si],
                            nmods[mi].tint, nmods[mi].str, nmods[mi].op, nmods[mi].mul, blend);
                        ref_switch_raster_blit_rgba(d_ref, DW, DH, nsrc, 32, 32, 2, 3, w, 13,
                            1.0, 0.0, 0.0, 1.0, 7.0 + subx[si], 5.0 + suby[si],
                            nmods[mi].tint, nmods[mi].str, nmods[mi].op, nmods[mi].mul, blend);
                        // Narrow w=4..7 (all 4-pixel NEON path) and w=12 unmodulated must be 0-diff bit-exact;
                        // w=12 modulated uses the pre-existing 8-wide uint8 neon_modulate_8 head (<= 2 LSB vs float LUT).
                        int ntol = (w < 8 || mi == 0) ? 0 : 2;
                        assert(max_abs_diff(d_neon, d_ref, (size_t)DW * DH * 4) <= ntol);
                    }
                }
            }
        }
        free(nsrc);
    }

    //    (b) Axis-aligned 1600px-wide scaled blit (width > 1024, zero-heap 2048px stack path)
    {
        const int FW = 1600, FH = 6;
        uint8_t *wsrc = malloc(1280u * FH * 4u);
        uint8_t *wd_n = calloc((size_t)FW * FH * 4u, 1);
        uint8_t *wd_r = calloc((size_t)FW * FH * 4u, 1);
        assert(wsrc && wd_n && wd_r);
        fill_pattern(wsrc, 1280, FH, 0x1600u);
        switch_raster_blit_rgba(wd_n, FW, FH, wsrc, 1280, FH, 0, 0, 1280, FH,
            1.25, 0.0, 0.0, 1.0, 0.0, 0.0, 0xffffff, 0.0f, 1.0f, 1, SWITCH_BLEND_ALPHA);
        ref_switch_raster_blit_rgba(wd_r, FW, FH, wsrc, 1280, FH, 0, 0, 1280, FH,
            1.25, 0.0, 0.0, 1.0, 0.0, 0.0, 0xffffff, 0.0f, 1.0f, 1, SWITCH_BLEND_ALPHA);
        assert(max_abs_diff(wd_n, wd_r, (size_t)FW * FH * 4u) == 0);
        free(wsrc); free(wd_n); free(wd_r);
    }

    //    (c) 4-pixel unrolled Catmull-Rom + cached vertical taps (1600x900->1280x720 & 1600x900->1920x1080 across viewport switch!)
    {
        uint8_t *fsrc = malloc(1600u * 900u * 4u);
        uint8_t *f720_a = calloc(1280u * 720u * 4u, 1);
        uint8_t *f720_b = calloc(1280u * 720u * 4u, 1);
        uint8_t *f1080_a = calloc(1920u * 1080u * 4u, 1);
        uint8_t *f1080_b = calloc(1920u * 1080u * 4u, 1);
        assert(fsrc && f720_a && f720_b && f1080_a && f1080_b);
        fill_pattern(fsrc, 1600, 900, 0x472001u);
        switch_raster_present_reset_letterbox_cache();
        ref_switch_raster_present_reset_letterbox_cache();
        // Frame 1 & Frame 2 at 1280x720 (exercises vertical tap cache hit on Frame 2)
        for (int f = 0; f < 2; f++) {
            fsrc[f * 4] ^= 0x55;
            switch_raster_present_rgba(f720_a, 1280, 720, 1280 * 4, fsrc, 1600, 900, 0, 0, 1280, 720, 0, 0, 0);
            ref_switch_raster_present_rgba(f720_b, 1280, 720, 1280 * 4, fsrc, 1600, 900, 0, 0, 1280, 720, 0, 0, 0);
            assert(max_abs_diff(f720_a, f720_b, 1280u * 720u * 4u) == 0);
        }
        // Switch viewport to 1920x1080 (must rebuild vertical tap cache cleanly!)
        switch_raster_present_rgba(f1080_a, 1920, 1080, 1920 * 4, fsrc, 1600, 900, 0, 0, 1920, 1080, 0, 0, 0);
        ref_switch_raster_present_rgba(f1080_b, 1920, 1080, 1920 * 4, fsrc, 1600, 900, 0, 0, 1920, 1080, 0, 0, 0);
        assert(max_abs_diff(f1080_a, f1080_b, 1920u * 1080u * 4u) == 0);
        free(fsrc); free(f720_a); free(f720_b); free(f1080_a); free(f1080_b);
    }

    //    (d) SWITCH_SURF_COPY_RECT: distinct full/sub-rect, overlapping self-copy up/down/left/right, negative/OOB clipping
    {
        const int CW = 24, CH = 20;
        uint8_t *c_src = malloc((size_t)CW * CH * 4u);
        uint8_t *c_dst = malloc((size_t)CW * CH * 4u);
        uint8_t *c_ref = malloc((size_t)CW * CH * 4u);
        assert(c_src && c_dst && c_ref);
        fill_pattern(c_src, CW, CH, 0xC09701u);

        struct { int self, sx, sy, sw, sh, dx, dy, exp_ok; } cp_cases[] = {
            { 0, 0, 0, CW, CH, 0, 0, 1 },      // distinct full-surface copy
            { 0, 3, 2, 11, 9, 5, 4, 1 },       // distinct sub-rect copy
            { 0, -3, -2, 12, 10, 1, 2, 1 },    // negative src paired clipping
            { 0, 18, 15, 12, 10, -2, -1, 1 },  // negative dst + OOB right/bottom clipping
            { 0, 30, 0, 5, 5, 0, 0, 0 },       // completely OOB -> 0
            { 1, 4, 4, 12, 10, 4, 2, 1 },      // overlapping self-copy UP (dy < sy)
            { 1, 4, 4, 12, 10, 4, 7, 1 },      // overlapping self-copy DOWN (dy > sy)
            { 1, 6, 4, 12, 10, 3, 4, 1 },      // overlapping self-copy LEFT (dy == sy, dx < sx)
            { 1, 4, 4, 12, 10, 8, 4, 1 },      // overlapping self-copy RIGHT (dy == sy, dx > sx)
        };
        for (size_t ci = 0; ci < sizeof(cp_cases) / sizeof(*cp_cases); ci++) {
            fill_pattern(c_dst, CW, CH, 0x112233u + (uint32_t)ci);
            memcpy(c_ref, c_dst, (size_t)CW * CH * 4u);
            const uint8_t *from_buf = cp_cases[ci].self ? c_ref : c_src;
            uint8_t *snap = malloc((size_t)CW * CH * 4u);
            assert(snap);
            memcpy(snap, from_buf, (size_t)CW * CH * 4u);
            int sx = cp_cases[ci].sx, sy = cp_cases[ci].sy, sw = cp_cases[ci].sw, sh = cp_cases[ci].sh;
            int dx = cp_cases[ci].dx, dy = cp_cases[ci].dy;
            int rsx = sx, rsy = sy, rdx = dx, rdy = dy, rw = sw, rh = sh;
            if (rsx < 0) { int n = -rsx; rsx = 0; rdx += n; rw -= n; }
            if (rsy < 0) { int n = -rsy; rsy = 0; rdy += n; rh -= n; }
            if (rdx < 0) { int n = -rdx; rdx = 0; rsx += n; rw -= n; }
            if (rdy < 0) { int n = -rdy; rdy = 0; rsy += n; rh -= n; }
            if (rw > CW - rsx) rw = CW - rsx;
            if (rh > CH - rsy) rh = CH - rsy;
            if (rw > CW - rdx) rw = CW - rdx;
            if (rh > CH - rdy) rh = CH - rdy;
            if (rw > 0 && rh > 0) {
                for (int y = 0; y < rh; y++)
                    memcpy(c_ref + ((size_t)(rdy + y) * CW + (size_t)rdx) * 4u,
                           snap  + ((size_t)(rsy + y) * CW + (size_t)rsx) * 4u, (size_t)rw * 4u);
            }
            free(snap);

            SwitchSurfaceOpArgs ca = {
                .dst = c_dst, .src = cp_cases[ci].self ? c_dst : c_src, .op = SWITCH_SURF_COPY_RECT,
                .dst_w = CW, .dst_h = CH, .src_w = CW, .src_h = CH,
                .sx = sx, .sy = sy, .sw = sw, .sh = sh, .dx = dx, .dy = dy,
            };
            assert(switch_accel_surface_op(&ca) == cp_cases[ci].exp_ok);
            assert(max_abs_diff(c_dst, c_ref, (size_t)CW * CH * 4u) == 0);
        }
        free(c_src); free(c_dst); free(c_ref);
    }

    //    (e) SWITCH_BUF_AGERC_OP: 1,000-wall FindClash, x87 (1<<24)+1, INT32_MIN/-1 DivideFault, count>100 fallback, PointInPolygons
    {
        const int NW = 1000;
        int32_t *wx = calloc((size_t)NW * 100u, sizeof(int32_t));
        int32_t *wy = calloc((size_t)NW * 100u, sizeof(int32_t));
        int32_t *wp = calloc((size_t)NW * 200u, sizeof(int32_t));
        int32_t *wb = calloc((size_t)NW * 4u, sizeof(int32_t));
        int32_t *wn = calloc((size_t)NW, sizeof(int32_t));
        int32_t *wc = calloc((size_t)NW, sizeof(int32_t));
        assert(wx && wy && wp && wb && wn && wc);
        for (int p = 0; p < NW - 3; p++) {
            wx[p*100+0] = -40000 - p*10; wy[p*100+0] = -40000;
            wx[p*100+1] = -40000 - p*10; wy[p*100+1] = -39990;
            wp[p*200+0] = wx[p*100+0]; wp[p*200+1] = wy[p*100+0];
            wp[p*200+2] = wx[p*100+1]; wp[p*200+3] = wy[p*100+1];
            wb[p*4+0] = wx[p*100+0]; wb[p*4+1] = -40000; wb[p*4+2] = wx[p*100+0]; wb[p*4+3] = -39990;
            wn[p] = 2; wc[p] = 1;
        }
        // Poly 997: x87 (1<<24)+1 wall
        const int32_t x87 = (1 << 24) + 1;
        wx[997*100+0] = x87; wy[997*100+0] = -10; wx[997*100+1] = x87; wy[997*100+1] = 10;
        wp[997*200+0] = x87; wp[997*200+1] = -10; wp[997*200+2] = x87; wp[997*200+3] = 10;
        wb[997*4+0] = x87; wb[997*4+1] = -10; wb[997*4+2] = x87; wb[997*4+3] = 10;
        wn[997] = 2; wc[997] = 1;
        // Poly 998: normal square (0,0)-(10,10) for PointInPolygons & crossing/near tests
        int32_t sq[4][2] = { {0,0}, {10,0}, {10,10}, {0,10} };
        for (int k = 0; k < 4; k++) {
            wx[998*100+k] = sq[k][0]; wy[998*100+k] = sq[k][1];
            wp[998*200+k*2] = sq[k][0]; wp[998*200+k*2+1] = sq[k][1];
        }
        wb[998*4+0] = 0; wb[998*4+1] = 0; wb[998*4+2] = 10; wb[998*4+3] = 10;
        wn[998] = 4; wc[998] = 1;
        // Poly 999: vertical wall at x=100, y=[-10, 10]
        wx[999*100+0] = 100; wy[999*100+0] = -10; wx[999*100+1] = 100; wy[999*100+1] = 10;
        wp[999*200+0] = 100; wp[999*200+1] = -10; wp[999*200+2] = 100; wp[999*200+3] = 10;
        wb[999*4+0] = 100; wb[999*4+1] = -10; wb[999*4+2] = 100; wb[999*4+3] = 10;
        wn[999] = 2; wc[999] = 1;

        int32_t out_n[7], out_r[7];
        // Crossing wall 999
        SwitchAgercOpArgs ag = {
            .wall_x = wx, .wall_y = wy, .points = wp, .boxes = wb, .point_counts = wn, .wall_collides = wc,
            .out_result = out_n, .sub_op = SWITCH_AGERC_FIND_CLASH, .count = NW,
            .from_x = 80, .from_y = 0, .to_x = 120, .to_y = 0, .radius = 2, .radius_sq = 4,
        };
        SwitchBufferOpArgs ba = { .op = SWITCH_BUF_AGERC_OP, .arg0 = SWITCH_AGERC_FIND_CLASH, .arg64 = (int64_t)(uintptr_t)&ag };
        assert(switch_accel_buffer_op(&ba) == 1);
        ag.out_result = out_r;
        assert(ref_switch_accel_buffer_op(&ba) == 1);
        assert(memcmp(out_n, out_r, sizeof(out_n)) == 0);
        assert(out_n[0] == 999 && out_n[1] == 0 && out_n[2] == 100 && out_n[3] == 0 && out_n[4] == 100 && out_n[6] == 0);

        // Near-edge hit on wall 999
        ag.out_result = out_n; ag.from_x = 80; ag.to_x = 98; ag.radius = 3; ag.radius_sq = 9;
        assert(switch_accel_buffer_op(&ba) == 1);
        assert(out_n[0] == 999 && out_n[2] == 100 && out_n[4] == 98 && out_n[6] == 0);

        // x87 (1<<24)+1 single-precision rounding -> contact_x == (1<<24)
        ag.from_x = x87 - 7; ag.from_y = 0; ag.to_x = x87 - 2; ag.to_y = 0; ag.radius = 3; ag.radius_sq = 9;
        assert(switch_accel_buffer_op(&ba) == 1);
        assert(out_n[0] == 997 && out_n[2] == (1 << 24) && out_n[3] == 0 && out_n[4] == x87 - 2 && out_n[6] == 0);

        // INT32_MIN / -1 DivideFault -> returns -2!
        // Choose wall (0, -1)-(0, 0) (dx=0, dy=1), move from (-1, 0) to (1, 0)? We need move_dx*dy - move_dy*dx == -1 and move_dx*numerator == INT32_MIN:
        // Wall: x1=0, y1=0, x2=0, y2=-1 (dx=0, dy=-1); move from (-1, 0) to (0, 0) -> move_dx=1, move_dy=0, denom = -1!
        // Wait: numerator = (from_y - y1)*dx - (from_x - x1)*dy = 0 - (-1)*(-1) = -1; instead use move_dx = 1, from_x = -0x80000000? Let's use dy=-1, dx=0, move_dx=1, from_x=INT32_MIN -> -INT32_MIN = INT32_MIN, prod_x = INT32_MIN, denom = -1!
        {
            int32_t dwx[100] = { 0, 0 }, dwy[100] = { 10, 9 }; // dx=0, dy=-1
            int32_t dwp[200] = { 0, 10, 0, 9 };
            int32_t dwb[4] = { INT32_MIN, -100, 100, 100 };
            int32_t dwn[1] = { 2 }, dwc[1] = { 1 };
            // Cross wall (0,10)-(0,9) with from=(INT32_MIN, 9), to=(INT32_MIN+1, 9)? No, let move_dx = INT32_MIN? Wait:
            // Set move_dx = 1, move_dy = 0, dx = 0, dy = -1 -> denom = -1!
            // Set x1 = 0, y1 = 10, x2 = 0, y2 = 9, points = (-10, 0)-(10, 0) so agerc_segments_cross is true for from=(-1, -1) to=(0, 1)!
            // Wait: move_dx = 1, move_dy = 2; dx = 1, dy = 1 -> denom = 1*1 - 2*1 = -1!
            // numerator = (from_y - y1)*1 - (from_x - x1)*1; set from_y - y1 = 0, from_x - x1 = INT32_MIN -> numerator = INT32_MIN, prod_x = 1 * INT32_MIN = INT32_MIN -> INT32_MIN / -1 == -2!
            dwx[0] = 0; dwy[0] = 0; dwx[1] = 1; dwy[1] = 1; // dx=1, dy=1
            dwp[0] = -20; dwp[1] = 0; dwp[2] = 20; dwp[3] = 0; // horizontal segment crossed by from=(-1,-1)->to=(0,1)?
            // To guarantee from_x - x1 == INT32_MIN, set x1 = INT32_MIN, x2 = INT32_MIN + 1 (dx=1, dy=1), from=(0, 0), to=(1, 2):
            // points cross at (-5, 1)-(5, 1), boxes = (-100,-100,100,100):
            dwx[0] = INT32_MIN; dwy[0] = 0; dwx[1] = INT32_MIN + 1; dwy[1] = 1;
            dwp[0] = -5; dwp[1] = 1; dwp[2] = 5; dwp[3] = 1;
            dwb[0] = -100; dwb[1] = -100; dwb[2] = 100; dwb[3] = 100;
            SwitchAgercOpArgs dag = {
                .wall_x = dwx, .wall_y = dwy, .points = dwp, .boxes = dwb, .point_counts = dwn, .wall_collides = dwc,
                .out_result = out_n, .sub_op = SWITCH_AGERC_FIND_CLASH, .count = 1,
                .from_x = 0, .from_y = 0, .to_x = 1, .to_y = 2, .radius = 1, .radius_sq = 1,
            };
            SwitchBufferOpArgs dba = { .op = SWITCH_BUF_AGERC_OP, .arg0 = SWITCH_AGERC_FIND_CLASH, .arg64 = (int64_t)(uintptr_t)&dag };
            assert(switch_accel_buffer_op(&dba) == -2);

            // pt_count > 100 -> FindClash returns -1 fallback, PointInPolygons returns -2 fallback
            dwn[0] = 101;
            assert(switch_accel_buffer_op(&dba) == -1);
            dag.sub_op = SWITCH_AGERC_POINT_IN_POLYGONS;
            dag.query_x = 0; dag.query_y = 0;
            dba.arg0 = SWITCH_AGERC_POINT_IN_POLYGONS;
            assert(switch_accel_buffer_op(&dba) == -2);

            // pt_count == 0 -> safe no-hit (-1), no OOB read under ASan!
            dwn[0] = 0;
            assert(switch_accel_buffer_op(&dba) == -1);
        }

        // PointInPolygons hit on poly 998 & miss outside
        SwitchAgercOpArgs pip = {
            .points = wp, .boxes = wb, .point_counts = wn,
            .sub_op = SWITCH_AGERC_POINT_IN_POLYGONS, .count = NW,
            .query_x = 6, .query_y = 4,
        };
        SwitchBufferOpArgs bp = { .op = SWITCH_BUF_AGERC_OP, .arg0 = SWITCH_AGERC_POINT_IN_POLYGONS, .arg64 = (int64_t)(uintptr_t)&pip };
        assert(switch_accel_buffer_op(&bp) == 998);
        assert(ref_switch_accel_buffer_op(&bp) == 998);
        pip.query_x = 20; pip.query_y = 5;
        assert(switch_accel_buffer_op(&bp) == -1);
        assert(ref_switch_accel_buffer_op(&bp) == -1);

        free(wx); free(wy); free(wp); free(wb); free(wn); free(wc);
    }

    //    (f) ARMv8 hardware CRC32 (SWITCH_BUF_CRC32_REFLECTED) exact parity vs scalar table across 0..67 & 4096 bytes!
    {
        uint8_t *cbuf = malloc(4096);
        assert(cbuf);
        for (int i = 0; i < 4096; i++) cbuf[i] = (uint8_t)((i * 73 + (i >> 3) * 19 + 7) & 255);
        for (int len = 0; len <= 67; len++) {
            SwitchBufferOpArgs ca = { .src = cbuf + (len & 7), .op = SWITCH_BUF_CRC32_REFLECTED, .byte_len = len };
            assert((uint32_t)switch_accel_buffer_op(&ca) == (uint32_t)ref_switch_accel_buffer_op(&ca));
        }
        SwitchBufferOpArgs ca4k = { .src = cbuf, .op = SWITCH_BUF_CRC32_REFLECTED, .byte_len = 4096 };
        assert((uint32_t)switch_accel_buffer_op(&ca4k) == (uint32_t)ref_switch_accel_buffer_op(&ca4k));
        free(cbuf);
    }

    // 6. Multithreaded thread-safety stress test (verifies removal of global s_axis_cols + _Thread_local LUTs!)
    {
        uint8_t *tsrc = malloc(64 * 48 * 4);
        assert(tsrc);
        fill_pattern(tsrc, 64, 48, 0x55aa55u);
        pthread_t t0, t1;
        ThreadBlitCtx c0 = { tsrc, 0 }, c1 = { tsrc, 1 };
        assert(pthread_create(&t0, NULL, thread_blit_worker, &c0) == 0);
        assert(pthread_create(&t1, NULL, thread_blit_worker, &c1) == 0);
        pthread_join(t0, NULL);
        pthread_join(t1, NULL);
        free(tsrc);
    }

    free(src); free(bg0); free(d_neon); free(d_ref);
    printf("Switch NEON vs scalar parity + ASan/UBSan + thread-safety tests passed.\n");
    return 0;
}
EOF
"$tmp/test_raster_parity"

"${CC:-cc}" -std=c11 -O3 -D_POSIX_C_SOURCE=200809L -Wall -Wextra -Werror -I. -x c - \
    -o "$tmp/test_ui" <<'EOF'
#include "switch_ui.h"
#include <assert.h>
#include <stdio.h>
#include <stdlib.h>
#include <string.h>
#include <time.h>

static double ui_now_ms(void) {
    struct timespec ts;
    clock_gettime(CLOCK_MONOTONIC, &ts);
    return (double)ts.tv_sec * 1000.0 + (double)ts.tv_nsec / 1e6;
}

int main(void)
{
    /* 1. Easing & clamping endpoints + monotonicity (no <math.h>) */
    assert(sw_clamp01(-0.5f) == 0.0f && sw_clamp01(0.4f) == 0.4f && sw_clamp01(2.0f) == 1.0f);
    assert(sw_ease_out_cubic(0.0f) == 0.0f && sw_ease_out_cubic(1.0f) == 1.0f);
    assert(sw_ease_out_quint(0.0f) == 0.0f && sw_ease_out_quint(1.0f) == 1.0f);
    assert(sw_ease_in_out_cubic(0.0f) == 0.0f && sw_ease_in_out_cubic(1.0f) == 1.0f);
    assert(sw_ease_out_cubic(0.5f) > 0.8f && sw_ease_out_quint(0.5f) > sw_ease_out_cubic(0.5f));

    /* 2. Exponential damping converges & snaps cleanly */
    float v = 0.0f;
    int steps = 0;
    while (sw_step_exp_f(&v, 1.0f, 16u, 36.0f, 0.01f) && steps < 100) {
        assert(v > 0.0f && v <= 1.0f);
        ++steps;
    }
    assert(steps >= 8 && steps <= 40 && v == 1.0f);
    assert(!sw_step_exp_f(&v, 1.0f, 16u, 36.0f, 0.01f));

    /* 3. RGB24 lerp & smooth step */
    assert(sw_lerp_rgb24(0x102030u, 0xF0E0D0u, 0u) == 0x102030u);
    assert(sw_lerp_rgb24(0x102030u, 0xF0E0D0u, 255u) == 0xF0E0D0u);
    unsigned cur_c = 0x102030u;
    int csteps = 0;
    while (sw_step_rgb24(&cur_c, 0xE14B86u, 16u) && csteps < 40)
        ++csteps;
    assert(cur_c == 0xE14B86u && csteps >= 3 && csteps <= 25);

    /* 4. Cover dominant accent extraction (vibrant cyan vs monochrome fallback) */
    uint8_t cyan_img[64 * 48 * 4];
    uint8_t gray_img[64 * 48 * 4];
    for (int i = 0; i < 64 * 48; ++i) {
        cyan_img[i * 4 + 0] = 24; cyan_img[i * 4 + 1] = 188; cyan_img[i * 4 + 2] = 240; cyan_img[i * 4 + 3] = 255;
        gray_img[i * 4 + 0] = 90; gray_img[i * 4 + 1] = 90;  gray_img[i * 4 + 2] = 90;  gray_img[i * 4 + 3] = 255;
    }
    unsigned acc_cyan = sw_extract_cover_accent_rgba32(cyan_img, 64, 48, 64 * 4, SW_UI_ACCENT_ROSE, false);
    assert((acc_cyan & 0xffu) > ((acc_cyan >> 16) & 0xffu) + 60u);
    assert(sw_extract_cover_accent_rgba32(gray_img, 64, 48, 64 * 4, SW_UI_ACCENT_ROSE, false) == SW_UI_ACCENT_ROSE);
    assert(sw_extract_cover_accent_rgba32(NULL, 64, 48, 64 * 4, SW_UI_PRIMARY, false) == SW_UI_PRIMARY);

    /* 5. Integer sqrt & AA corner symmetry */
    assert(sw_isqrt32(0u) == 0u && sw_isqrt32(15u) == 3u && sw_isqrt32(16u) == 4u && sw_isqrt32(1000000u) == 1000u);
    assert(sw_corner_alpha(0, 0, 100, 100, 20) == 0u);
    assert(sw_corner_alpha(99, 99, 100, 100, 20) == 0u);
    assert(sw_corner_alpha(50, 50, 100, 100, 20) == 255u);
    bool saw_aa = false;
    for (int r = 0; r < 20; ++r) {
        for (int col = 0; col < 20; ++col) {
            unsigned a = sw_corner_alpha(col, r, 100, 100, 20);
            assert(a == sw_corner_alpha(99 - col, r, 100, 100, 20));
            assert(a == sw_corner_alpha(col, 99 - r, 100, 100, 20));
            if (a > 0u && a < 255u) saw_aa = true;
        }
    }
    assert(saw_aa);

    /* 6. Slide + crossfade compositor (header/footer steady, content slides both directions) */
    const int SW = 128, SH = 96;
    uint8_t *prev = calloc((size_t)SW * SH * 4, 1);
    uint8_t *curr = calloc((size_t)SW * SH * 4, 1);
    uint8_t *out  = calloc((size_t)SW * SH * 4, 1);
    assert(prev && curr && out);
    for (int y = 0; y < SH; ++y) {
        for (int x = 0; x < SW; ++x) {
            uint8_t *p = prev + ((size_t)y * SW + x) * 4u;
            uint8_t *q = curr + ((size_t)y * SW + x) * 4u;
            p[0] = (y < 16 || y >= 80) ? 30 : 220; p[1] = 40; p[2] = 60; p[3] = 255;
            q[0] = (y < 16 || y >= 80) ? 30 : 40;  q[1] = (y < 16 || y >= 80) ? 40 : 180; q[2] = 240; q[3] = 255;
        }
    }
    curr[(8 * SW + 10) * 4 + 0] = 255; curr[(8 * SW + 10) * 4 + 1] = 255; curr[(8 * SW + 10) * 4 + 2] = 255;
    curr[(40 * SW + 10) * 4 + 0] = 255; curr[(40 * SW + 10) * 4 + 1] = 255; curr[(40 * SW + 10) * 4 + 2] = 255;
    sw_compose_slide_fade_rgba32(out, SW * 4, prev, curr, SW * 4, SW, SH, 16, 80, 1.0f, +1);
    assert(memcmp(out, curr, (size_t)SW * SH * 4) == 0);
    sw_compose_slide_fade_rgba32(out, SW * 4, prev, curr, SW * 4, SW, SH, 16, 80, 0.0f, +1);
    assert(memcmp(out, prev, (size_t)SW * SH * 4) == 0);
    sw_compose_slide_fade_rgba32(out, SW * 4, prev, curr, SW * 4, SW, SH, 16, 80, 0.25f, +1);
    assert(out[(8 * SW + 10) * 4 + 0] != out[(8 * SW + 11) * 4 + 0]); /* header steady */
    assert(out[(40 * SW + 10) * 4 + 0] == out[(40 * SW + 9) * 4 + 0]); /* content slid right */
    sw_compose_slide_fade_rgba32(out, SW * 4, prev, curr, SW * 4, SW, SH, 16, 80, 0.5f, -1);
    free(prev); free(curr); free(out);

    /* 6b. SW-06: Narrow buffer (w < 44) slide with dir < 0 and dir > 0 + short stride guard */
    static const int narrow_ws[] = { 1, 8, 16, 20, 43 };
    static const float narrow_ps[] = { 0.01f, 0.05f, 0.25f, 0.5f, 0.9f };
    for (size_t wi = 0; wi < sizeof(narrow_ws) / sizeof(*narrow_ws); ++wi) {
        int nw = narrow_ws[wi], nh = 12;
        uint8_t *np = malloc((size_t)nw * nh * 4);
        uint8_t *nc = malloc((size_t)nw * nh * 4);
        uint8_t *no = malloc((size_t)nw * nh * 4);
        assert(np && nc && no);
        memset(np, 0x20, (size_t)nw * nh * 4);
        memset(nc, 0xC0, (size_t)nw * nh * 4);
        memset(no, 0x00, (size_t)nw * nh * 4);
        for (size_t pi = 0; pi < sizeof(narrow_ps) / sizeof(*narrow_ps); ++pi) {
            sw_compose_slide_fade_rgba32(no, nw * 4, np, nc, nw * 4, nw, nh, 2, 10, narrow_ps[pi], -1);
            sw_compose_slide_fade_rgba32(no, nw * 4, np, nc, nw * 4, nw, nh, 2, 10, narrow_ps[pi], +1);
        }
        /* Short stride must safely no-op without touching memory */
        uint8_t guard[4] = { 0x55, 0x66, 0x77, 0x88 };
        sw_compose_slide_fade_rgba32(guard, nw * 4 - 1, np, nc, nw * 4, nw, nh, 0, nh, 0.5f, -1);
        sw_compose_slide_fade_rgba32(guard, nw * 4, np, nc, nw * 4 - 1, nw, nh, 0, nh, 0.5f, -1);
        assert(guard[0] == 0x55 && guard[3] == 0x88);
        free(np); free(nc); free(no);
    }

    /* 6c. SW-08: sw_stroke_aa must draw top & bottom borders when radius < thickness */
    {
        uint8_t sbuf[32 * 32 * 4];
        memset(sbuf, 0, sizeof(sbuf));
        SwCanvas sc = { sbuf, 32, 32, 32 * 4 };
        sw_stroke_aa(&sc, 4, 4, 24, 20, 0, 3, 0xFF8040u, 255u);
        /* Top border rows y=4,5,6 at x=16 */
        for (int y = 4; y <= 6; ++y) {
            uint8_t *p = sbuf + ((size_t)y * 32 + 16) * 4u;
            assert(p[0] == 0xFF && p[1] == 0x80 && p[2] == 0x40);
        }
        /* Bottom border rows y=21,22,23 at x=16 */
        for (int y = 21; y <= 23; ++y) {
            uint8_t *p = sbuf + ((size_t)y * 32 + 16) * 4u;
            assert(p[0] == 0xFF && p[1] == 0x80 && p[2] == 0x40);
        }
        /* Left & right borders at y=14 */
        assert(sbuf[(14 * 32 + 4) * 4 + 0] == 0xFF && sbuf[(14 * 32 + 27) * 4 + 0] == 0xFF);
        /* Interior must stay clear */
        assert(sbuf[(14 * 32 + 16) * 4 + 0] == 0 && sbuf[(14 * 32 + 16) * 4 + 3] == 0);

        /* Also test 0 < radius < thickness (radius=1, thickness=4) */
        memset(sbuf, 0, sizeof(sbuf));
        sw_stroke_aa(&sc, 4, 4, 24, 20, 1, 4, 0x20C060u, 255u);
        assert(sbuf[(4 * 32 + 16) * 4 + 1] == 0xC0);
        assert(sbuf[(7 * 32 + 16) * 4 + 1] == 0xC0);
        assert(sbuf[(20 * 32 + 16) * 4 + 1] == 0xC0);
        assert(sbuf[(23 * 32 + 16) * 4 + 1] == 0xC0);
        assert(sbuf[(14 * 32 + 16) * 4 + 1] == 0);
    }

    /* 7. Full 1280x720 primitives bounds-clipping + speed benchmark */
    const int W = 1280, H = 720;
    uint8_t *fb = calloc((size_t)W * H * 4, 1);
    uint8_t *fb2 = calloc((size_t)W * H * 4, 1);
    uint8_t *fb3 = calloc((size_t)W * H * 4, 1);
    assert(fb && fb2 && fb3);
    SwCanvas c = { fb, W, H, W * 4 };
    sw_ambient_bg(fb, W, H, W * 4, SW_UI_BG_TOP_DARK, SW_UI_BG_BOT_DARK, SW_UI_ACCENT_ROSE, SW_UI_ACCENT_CYAN, false);
    assert(fb[0] != 0 || fb[(100 * W + 200) * 4 + 2] != 0);
    sw_panel_alpha(&c, -20, -15, 60, 50, 16, SW_UI_PRIMARY, 200u);
    sw_gradient_panel(&c, -10, 100, W + 20, 80, 24, 0x1D2335u, 0x151926u, 240u);
    sw_gradient_h_bar(&c, -5, 95, W + 20, 2, SW_UI_ACCENT_ROSE, SW_UI_PRIMARY, SW_UI_ACCENT_CYAN, 255u);
    sw_stroke_aa(&c, -8, -8, 120, 90, 22, 2, SW_UI_ACCENT_ROSE, 255u);
    sw_shadow(&c, 0, 0, 200, 200, 20, 12, 6, 150u);
    sw_cover_placeholder(&c, 64, 248, 252, 200, 16, "IkusaMegamiZERO");
    sw_progress_bar(&c, 256, 366, 768, 14, 65, 0x0F1320u, SW_UI_ACCENT_ROSE, SW_UI_ACCENT_CYAN, 0x313C56u);
    sw_blit_rounded_rgba(&c, -10, -10, 64, 48, 12, cyan_img, 64 * 4);
    sw_dim_rect(&c, -10, -10, W + 20, H + 20, 128u);
    /* Zero/negative no-ops */
    sw_panel_alpha(&c, 10, 10, 0, 10, 4, 0xFFFFFFu, 255u);
    sw_gradient_panel(&c, 10, 10, 10, -5, 4, 0xFFFFFFu, 0x000000u, 255u);
    sw_stroke_aa(&c, 10, 10, 10, 10, 4, 0, 0xFFFFFFu, 255u);

    memcpy(fb2, fb, (size_t)W * H * 4);
    double t0 = ui_now_ms();
    for (int f = 0; f < 30; ++f)
        sw_compose_slide_fade_rgba32(fb3, W * 4, fb, fb2, W * 4, W, H, 97, 628, 0.4f, +1);
    double slide_ms = (ui_now_ms() - t0) / 30.0;
    printf("Switch UI 1280x720 RGBA32 slide+fade transition: %.2f ms/frame (%.1f FPS)\n", slide_ms, 1000.0 / slide_ms);
    free(fb); free(fb2); free(fb3);
    return 0;
}
EOF
"$tmp/test_ui"

# Run ASan + UBSan verification for SW-06 (narrow slide), SW-08 (stroke), and SW-07 (runtime_menu JSON/UTF-8).
ASAN_FLAGS=""
if "${CC:-cc}" -std=c11 -fsanitize=address,undefined -x c - -o "$tmp/asan_probe" <<<'int main(void){return 0;}' 2>/dev/null; then
    ASAN_FLAGS="-fsanitize=address,undefined -fno-omit-frame-pointer"
fi

"${CC:-cc}" -std=c11 -O1 -g $ASAN_FLAGS -D_POSIX_C_SOURCE=200809L -Wall -Wextra -Werror -I. -x c - \
    -o "$tmp/test_ui_asan" <<'EOF'
#include "switch_ui.h"
#include <assert.h>
#include <stdlib.h>
#include <string.h>

int main(void)
{
    /* SW-06 under ASan: exact heap buffers with w < 44 and dir < 0 */
    static const int ws[] = { 1, 5, 16, 21, 43 };
    for (size_t i = 0; i < sizeof(ws) / sizeof(*ws); ++i) {
        int w = ws[i], h = 10;
        uint8_t *prev = malloc((size_t)w * h * 4);
        uint8_t *curr = malloc((size_t)w * h * 4);
        uint8_t *out  = malloc((size_t)w * h * 4);
        assert(prev && curr && out);
        memset(prev, 0x33, (size_t)w * h * 4);
        memset(curr, 0xAA, (size_t)w * h * 4);
        sw_compose_slide_fade_rgba32(out, w * 4, prev, curr, w * 4, w, h, 1, 9, 0.05f, -1);
        sw_compose_slide_fade_rgba32(out, w * 4, prev, curr, w * 4, w, h, 1, 9, 0.50f, -1);
        sw_compose_slide_fade_rgba32(out, w * 4, prev, curr, w * 4, w, h, 1, 9, 0.05f, +1);
        free(prev); free(curr); free(out);
    }
    /* SW-08 under ASan */
    uint8_t *buf = calloc(24 * 24 * 4, 1);
    assert(buf);
    SwCanvas c = { buf, 24, 24, 24 * 4 };
    sw_stroke_aa(&c, 2, 2, 20, 16, 0, 3, 0x112233u, 255u);
    assert(buf[(2 * 24 + 12) * 4 + 0] == 0x11 && buf[(17 * 24 + 12) * 4 + 2] == 0x33);
    free(buf);
    return 0;
}
EOF
"$tmp/test_ui_asan"

# SW-07 under ASan: compile runtime_menu.c directly with minimal self-contained mock headers
mkdir -p "$tmp/mock_inc"
cat > "$tmp/mock_inc/SDL.h" <<'EOF'
#ifndef MOCK_SDL_H
#define MOCK_SDL_H
#include <stdint.h>
typedef uint8_t Uint8;
typedef uint32_t Uint32;
typedef uint64_t Uint64;
typedef struct { Uint8 r, g, b, a; } SDL_Color;
typedef struct { int x, y, w, h; } SDL_Rect;
typedef struct SDL_Renderer SDL_Renderer;
typedef struct SDL_Texture SDL_Texture;
typedef struct { int format; } SDL_PixelFormat_Fake;
typedef struct SDL_Surface {
    struct { int palette; Uint32 format; } *format;
    int w, h, pitch;
    void *pixels;
} SDL_Surface;
static inline int SDL_SetError(const char *fmt, ...) { (void)fmt; return -1; }
#define SDL_PIXELFORMAT_RGBA32 0x16462004u
#define SDL_arraysize(a) (sizeof(a) / sizeof((a)[0]))
#define SDL_min(a, b) ((a) < (b) ? (a) : (b))
#define SDL_clamp(x, a, b) ((x) < (a) ? (a) : ((x) > (b) ? (b) : (x)))
static inline void SDL_SetMainReady(void) {}
static inline int SDL_Init(Uint32 f) { (void)f; return 0; }
static inline void SDL_Quit(void) {}
static inline void SDL_Delay(Uint32 ms) { (void)ms; }
static inline Uint64 SDL_GetTicks64(void) { return 0; }
static inline SDL_Renderer *SDL_CreateSoftwareRenderer(SDL_Surface *s) { (void)s; return 0; }
static inline void SDL_DestroyRenderer(SDL_Renderer *r) { (void)r; }
static inline SDL_Surface *SDL_CreateRGBSurfaceWithFormat(Uint32 f, int w, int h, int d, Uint32 fmt) { (void)f;(void)w;(void)h;(void)d;(void)fmt; return 0; }
static inline SDL_Surface *SDL_ConvertSurfaceFormat(SDL_Surface *s, Uint32 fmt, Uint32 f) { (void)s;(void)fmt;(void)f; return 0; }
static inline int SDL_FillRect(SDL_Surface *s, const SDL_Rect *r, Uint32 c) { (void)s;(void)r;(void)c; return 0; }
static inline Uint32 SDL_MapRGBA(const void *f, Uint8 r, Uint8 g, Uint8 b, Uint8 a) { (void)f;(void)r;(void)g;(void)b;(void)a; return 0; }
static inline int SDL_BlitScaled(SDL_Surface *s, const SDL_Rect *sr, SDL_Surface *d, SDL_Rect *dr) { (void)s;(void)sr;(void)d;(void)dr; return 0; }
static inline void SDL_FreeSurface(SDL_Surface *s) { (void)s; }
static inline SDL_Texture *SDL_CreateTextureFromSurface(SDL_Renderer *r, SDL_Surface *s) { (void)r; (void)s; return 0; }
static inline void SDL_DestroyTexture(SDL_Texture *t) { (void)t; }
static inline int SDL_RenderCopy(SDL_Renderer *r, SDL_Texture *t, const SDL_Rect *a, const SDL_Rect *b) { (void)r;(void)t;(void)a;(void)b; return 0; }
static inline int SDL_RenderFlush(SDL_Renderer *r) { (void)r; return 0; }
static inline void SDL_RenderPresent(SDL_Renderer *r) { (void)r; }
#endif
EOF
cat > "$tmp/mock_inc/SDL_ttf.h" <<'EOF'
#ifndef MOCK_SDL_TTF_H
#define MOCK_SDL_TTF_H
#include <SDL.h>
typedef struct _TTF_Font TTF_Font;
static inline int TTF_Init(void) { return 0; }
static inline void TTF_Quit(void) {}
static inline TTF_Font *TTF_OpenFont(const char *f, int s) { (void)f; (void)s; return 0; }
static inline void TTF_CloseFont(TTF_Font *f) { (void)f; }
static inline int TTF_SizeUTF8(TTF_Font *f, const char *t, int *w, int *h) { (void)f;(void)t; if(w)*w=0; if(h)*h=0; return 0; }
static inline int TTF_MeasureUTF8(TTF_Font *f, const char *t, int mw, int *e, int *c) { (void)f;(void)t;(void)mw; if(e)*e=0; if(c)*c=0; return 0; }
static inline SDL_Surface *TTF_RenderUTF8_Blended(TTF_Font *f, const char *t, SDL_Color c) { (void)f;(void)t;(void)c; return 0; }
static inline SDL_Surface *TTF_RenderUTF8_Blended_Wrapped(TTF_Font *f, const char *t, SDL_Color c, Uint32 w) { (void)f;(void)t;(void)c;(void)w; return 0; }
#endif
EOF
cat > "$tmp/mock_inc/switch.h" <<'EOF'
#ifndef MOCK_SWITCH_H
#define MOCK_SWITCH_H
#include <stdint.h>
#include <stdbool.h>
#include <stddef.h>
typedef uint8_t u8;
typedef uint32_t u32;
typedef uint64_t u64;
typedef int32_t s32;
typedef u32 Result;
typedef u32 Mutex;
#define R_SUCCEEDED(r) ((r) == 0)
#define R_FAILED(r) ((r) != 0)
enum {
    HidNpadButton_A = 1ULL << 0, HidNpadButton_B = 1ULL << 1, HidNpadButton_X = 1ULL << 2, HidNpadButton_Y = 1ULL << 3,
    HidNpadButton_StickL = 1ULL << 4, HidNpadButton_StickR = 1ULL << 5, HidNpadButton_L = 1ULL << 6, HidNpadButton_R = 1ULL << 7,
    HidNpadButton_ZL = 1ULL << 8, HidNpadButton_ZR = 1ULL << 9, HidNpadButton_Plus = 1ULL << 10, HidNpadButton_Minus = 1ULL << 11,
    HidNpadButton_AnyLeft = 1ULL << 16, HidNpadButton_AnyUp = 1ULL << 17, HidNpadButton_AnyRight = 1ULL << 18, HidNpadButton_AnyDown = 1ULL << 19,
};
typedef struct { int dummy; } SwkbdConfig;
enum { SwkbdType_Normal = 0, SwkbdType_NumPad = 1 };
static inline Result swkbdCreate(SwkbdConfig *c, s32 m) { (void)c;(void)m; return 1; }
static inline void swkbdConfigMakePresetDefault(SwkbdConfig *c) { (void)c; }
static inline void swkbdConfigSetType(SwkbdConfig *c, s32 t) { (void)c;(void)t; }
static inline void swkbdConfigSetHeaderText(SwkbdConfig *c, const char *t) { (void)c;(void)t; }
static inline void swkbdConfigSetGuideText(SwkbdConfig *c, const char *t) { (void)c;(void)t; }
static inline void swkbdConfigSetOkButtonText(SwkbdConfig *c, const char *t) { (void)c;(void)t; }
static inline void swkbdConfigSetInitialText(SwkbdConfig *c, const char *t) { (void)c;(void)t; }
static inline void swkbdConfigSetStringLenMax(SwkbdConfig *c, u32 l) { (void)c;(void)l; }
static inline Result swkbdShow(SwkbdConfig *c, char *o, size_t n) { (void)c;(void)o;(void)n; return 1; }
static inline void swkbdClose(SwkbdConfig *c) { (void)c; }
typedef enum { ColorSetId_Light = 0, ColorSetId_Dark = 1 } ColorSetId;
static inline Result setsysInitialize(void) { return 0; }
static inline Result setsysGetColorSetId(ColorSetId *out) { if (out) *out = ColorSetId_Dark; return 0; }
static inline void setsysExit(void) {}
typedef struct { int dummy; } NWindow;
typedef struct { void *buf; u32 width_aligned, height_aligned, stride; bool has_init; } Framebuffer;
enum { PIXEL_FORMAT_RGBA_8888 = 1 };
enum { AppletOperationMode_Handheld = 0, AppletOperationMode_Console = 1 };
static inline NWindow *nwindowGetDefault(void) { return 0; }
static inline Result nwindowSetDimensions(NWindow *w, u32 width, u32 height) { (void)w;(void)width;(void)height; return 0; }
static inline Result nwindowSetCrop(NWindow *w, s32 l, s32 t, s32 r, s32 b) { (void)w;(void)l;(void)t;(void)r;(void)b; return 0; }
static inline Result framebufferCreate(Framebuffer *fb, NWindow *w, u32 width, u32 height, u32 fmt, u32 bufs) { (void)fb;(void)w;(void)width;(void)height;(void)fmt;(void)bufs; return 0; }
static inline Result framebufferMakeLinear(Framebuffer *fb) { (void)fb; return 0; }
static inline void framebufferClose(Framebuffer *fb) { (void)fb; }
static inline void *framebufferBegin(Framebuffer *fb, u32 *stride) { (void)fb; if (stride) *stride = 0; return 0; }
static inline void framebufferEnd(Framebuffer *fb) { (void)fb; }
static inline int appletGetOperationMode(void) { return AppletOperationMode_Handheld; }
static inline void mutexLock(Mutex *m) { (void)m; }
static inline void mutexUnlock(Mutex *m) { (void)m; }
typedef struct { int dummy; } PadState;
enum { HidNpadStyleSet_NpadStandard = 1 };
static inline void padConfigureInput(u32 m, u32 s) { (void)m;(void)s; }
static inline void padInitializeAny(PadState *p) { (void)p; }
static inline void padUpdate(PadState *p) { (void)p; }
static inline u64 padGetButtonsDown(const PadState *p) { (void)p; return 0; }
static inline u64 padGetButtons(const PadState *p) { (void)p; return 0; }
typedef struct { u32 x, y; } HidTouchState;
typedef struct { s32 count; HidTouchState touches[16]; } HidTouchScreenState;
static inline void hidInitializeTouchScreen(void) {}
static inline size_t hidGetTouchScreenStates(HidTouchScreenState *s, size_t n) { (void)s;(void)n; return 0; }
static inline Result socketInitializeDefault(void) { return 0; }
static inline void socketExit(void) {}
typedef struct { int dummy; } Sha256Context;
static inline void sha256ContextCreate(Sha256Context *c) { (void)c; }
static inline void sha256ContextUpdate(Sha256Context *c, const void *d, size_t l) { (void)c;(void)d;(void)l; }
static inline void sha256ContextGetHash(Sha256Context *c, void *h) { (void)c;(void)h; }
#define CUR_THREAD_HANDLE 0xFFFF8000u
static inline Result svcSetThreadPriority(u32 h, u32 p) { (void)h; (void)p; return 0; }
static inline Result svcSetThreadCoreMask(u32 h, s32 c, u64 m) { (void)h; (void)c; (void)m; return 0; }
#endif
EOF
cat > "$tmp/mock_inc/core.h" <<'EOF'
#ifndef MOCK_MONO_CORE_H
#define MOCK_MONO_CORE_H
typedef struct MonoDomain MonoDomain;
typedef struct MonoAssembly MonoAssembly;
typedef struct MonoImage MonoImage;
typedef struct MonoClass MonoClass;
typedef struct MonoMethod MonoMethod;
typedef struct MonoObject MonoObject;
typedef struct MonoString MonoString;
void io_debugf(const char *fmt, ...);
MonoDomain *mono_domain_get(void);
MonoAssembly *mono_domain_assembly_open(MonoDomain *d, const char *p);
MonoImage *mono_assembly_get_image(MonoAssembly *a);
MonoClass *mono_class_from_name(MonoImage *img, const char *ns, const char *name);
MonoMethod *mono_class_get_method_from_name(MonoClass *k, const char *name, int param_count);
MonoObject *mono_runtime_invoke(MonoMethod *m, void *obj, void **params, MonoObject **exc);
MonoString *mono_object_to_string(MonoObject *obj, MonoObject **exc);
char *mono_string_to_utf8(MonoString *s);
void mono_free(void *p);
const char *mono_method_get_name(MonoMethod *m);
void *mono_object_unbox(MonoObject *o);
#endif
EOF

# Compile-check Switch C modules under -std=c11 -O2 -D__SWITCH__ -Wall -Wextra -Werror
CURL_STUB_SRC=""
if pkg-config --exists libcurl 2>/dev/null; then
    CURL_CFLAGS=$(pkg-config --cflags libcurl)
    CURL_LIBS=$(pkg-config --libs libcurl)
else
    CURL_CFLAGS=""
    CURL_LIBS=""
    mkdir -p "$tmp/mock_inc/curl"
    cat > "$tmp/mock_inc/curl/curl.h" <<'EOF'
#ifndef MOCK_CURL_H
#define MOCK_CURL_H
#include <stddef.h>
#include <stdint.h>
#include <time.h>
#define LIBCURL_VERSION_NUM 0x080500
typedef void CURL;
typedef void CURLM;
typedef int64_t curl_off_t;
typedef enum {
    CURLE_OK = 0,
    CURLE_COULDNT_RESOLVE_HOST = 6,
    CURLE_COULDNT_CONNECT = 7,
    CURLE_HTTP2 = 16,
    CURLE_PARTIAL_FILE = 18,
    CURLE_OPERATION_TIMEDOUT = 28,
    CURLE_RANGE_ERROR = 33,
    CURLE_SSL_CONNECT_ERROR = 35,
    CURLE_ABORTED_BY_CALLBACK = 42,
    CURLE_GOT_NOTHING = 52,
    CURLE_SEND_ERROR = 55,
    CURLE_RECV_ERROR = 56,
    CURLE_HTTP2_STREAM = 92
} CURLcode;
typedef enum { CURLM_OK = 0 } CURLMcode;
typedef enum { CURLMSG_NONE = 0, CURLMSG_DONE = 1 } CURLMSG;
typedef struct CURLMsg {
    CURLMSG msg;
    CURL *easy_handle;
    union { void *whatever; CURLcode result; } data;
} CURLMsg;
struct curl_slist { char *data; struct curl_slist *next; };
enum {
    CURL_GLOBAL_DEFAULT = 3,
    CURLAUTH_BASIC = 1,
    CURLPROTO_HTTPS = 2,
    CURLINFO_RESPONSE_CODE = 1,
    CURLINFO_PRIVATE = 2,
    CURLOPT_URL = 1,
    CURLOPT_USERAGENT = 2,
    CURLOPT_FOLLOWLOCATION = 3,
    CURLOPT_MAXREDIRS = 4,
    CURLOPT_CONNECTTIMEOUT = 5,
    CURLOPT_TIMEOUT = 6,
    CURLOPT_LOW_SPEED_LIMIT = 7,
    CURLOPT_LOW_SPEED_TIME = 8,
    CURLOPT_NOSIGNAL = 9,
    CURLOPT_NOPROGRESS = 10,
    CURLOPT_SSL_VERIFYPEER = 11,
    CURLOPT_SSL_VERIFYHOST = 12,
    CURLOPT_PROTOCOLS = 13,
    CURLOPT_PROTOCOLS_STR = 14,
    CURLOPT_REDIR_PROTOCOLS = 15,
    CURLOPT_REDIR_PROTOCOLS_STR = 16,
    CURLOPT_HTTPHEADER = 17,
    CURLOPT_WRITEFUNCTION = 18,
    CURLOPT_WRITEDATA = 19,
    CURLOPT_HEADERFUNCTION = 20,
    CURLOPT_HEADERDATA = 21,
    CURLOPT_READDATA = 22,
    CURLOPT_XFERINFOFUNCTION = 23,
    CURLOPT_XFERINFODATA = 24,
    CURLOPT_RESUME_FROM_LARGE = 25,
    CURLOPT_PRIVATE = 26,
    CURLOPT_CUSTOMREQUEST = 27,
    CURLOPT_HTTPGET = 28,
    CURLOPT_UPLOAD = 29,
    CURLOPT_INFILESIZE_LARGE = 30,
    CURLOPT_HTTPAUTH = 31,
    CURLOPT_USERNAME = 32,
    CURLOPT_PASSWORD = 33
};
CURLcode curl_global_init(long flags);
void curl_global_cleanup(void);
CURL *curl_easy_init(void);
void curl_easy_reset(CURL *c);
void curl_easy_cleanup(CURL *c);
CURLcode curl_easy_setopt(CURL *c, int opt, ...);
CURLcode curl_easy_perform(CURL *c);
CURLcode curl_easy_getinfo(CURL *c, int info, ...);
const char *curl_easy_strerror(CURLcode code);
char *curl_easy_escape(CURL *c, const char *str, int length);
void curl_free(void *p);
time_t curl_getdate(const char *p, const time_t *unused);
struct curl_slist *curl_slist_append(struct curl_slist *list, const char *str);
void curl_slist_free_all(struct curl_slist *list);
CURLM *curl_multi_init(void);
CURLMcode curl_multi_cleanup(CURLM *m);
CURLMcode curl_multi_add_handle(CURLM *m, CURL *e);
CURLMcode curl_multi_remove_handle(CURLM *m, CURL *e);
CURLMcode curl_multi_perform(CURLM *m, int *running);
CURLMcode curl_multi_poll(CURLM *m, void *fds, unsigned nfds, int timeout_ms, int *numfds);
CURLMsg *curl_multi_info_read(CURLM *m, int *msgs);
#endif
EOF
    cat > "$tmp/curl_stub.c" <<'EOF'
#include <curl/curl.h>
#include <stdlib.h>
#include <string.h>
CURLcode curl_global_init(long flags) { (void)flags; return CURLE_OK; }
void curl_global_cleanup(void) {}
CURL *curl_easy_init(void) { return NULL; }
void curl_easy_reset(CURL *c) { (void)c; }
void curl_easy_cleanup(CURL *c) { (void)c; }
CURLcode curl_easy_setopt(CURL *c, int opt, ...) { (void)c; (void)opt; return CURLE_OK; }
CURLcode curl_easy_perform(CURL *c) { (void)c; return CURLE_COULDNT_CONNECT; }
CURLcode curl_easy_getinfo(CURL *c, int info, ...) { (void)c; (void)info; return CURLE_OK; }
const char *curl_easy_strerror(CURLcode code) { (void)code; return "stub"; }
char *curl_easy_escape(CURL *c, const char *str, int length) {
    (void)c;
    size_t n = (length > 0) ? (size_t)length : (str ? strlen(str) : 0);
    char *out = malloc(n + 1);
    if (out) { if (n) memcpy(out, str, n); out[n] = '\0'; }
    return out;
}
void curl_free(void *p) { free(p); }
time_t curl_getdate(const char *p, const time_t *unused) { (void)p; (void)unused; return (time_t)-1; }
struct curl_slist *curl_slist_append(struct curl_slist *list, const char *str) { (void)str; return list; }
void curl_slist_free_all(struct curl_slist *list) { (void)list; }
CURLM *curl_multi_init(void) { return NULL; }
CURLMcode curl_multi_cleanup(CURLM *m) { (void)m; return CURLM_OK; }
CURLMcode curl_multi_add_handle(CURLM *m, CURL *e) { (void)m; (void)e; return CURLM_OK; }
CURLMcode curl_multi_remove_handle(CURLM *m, CURL *e) { (void)m; (void)e; return CURLM_OK; }
CURLMcode curl_multi_perform(CURLM *m, int *running) { (void)m; if (running) *running = 0; return CURLM_OK; }
CURLMcode curl_multi_poll(CURLM *m, void *fds, unsigned nfds, int timeout_ms, int *numfds) { (void)m; (void)fds; (void)nfds; (void)timeout_ms; if (numfds) *numfds = 0; return CURLM_OK; }
CURLMsg *curl_multi_info_read(CURLM *m, int *msgs) { (void)m; if (msgs) *msgs = 0; return NULL; }
EOF
    CURL_STUB_SRC="$tmp/curl_stub.c"
fi
"${CC:-cc}" -std=c11 -O3 -D__SWITCH__ $PNG_CFLAGS -Wall -Wextra -Werror \
    -I"$tmp/mock_inc" -I. -c rename_replace.c -o "$tmp/rename_replace_check.o"
"${CC:-cc}" -std=c11 -O3 -D__SWITCH__ $PNG_CFLAGS -DEUSHULLY_BUILD_COMMIT='"test"' -Wall -Wextra -Werror \
    -I"$tmp/mock_inc" -I. -I../eushully_sdl/src -c mono_bridge.c -o "$tmp/mono_bridge_check.o"
"${CC:-cc}" -std=c11 -O3 -D__SWITCH__ $PNG_CFLAGS -Wall -Wextra -Werror \
    -I"$tmp/mock_inc" -I. -c switch_raster.c -o "$tmp/switch_raster_check.o"
"${CC:-cc}" -std=c11 -O3 -D__SWITCH__ $PNG_CFLAGS -Wall -Wextra -Werror \
    -I"$tmp/mock_inc" -I. -c switch_codecs.c -o "$tmp/switch_codecs_check.o"
for f in library.c preferences.c locale.c runtime_menu.c picker.c online.c webdav_sync.c; do
    "${CC:-cc}" -std=c11 -O2 -D__SWITCH__ -D_POSIX_C_SOURCE=200809L $CURL_CFLAGS -Wall -Wextra -Werror \
        -I"$tmp/mock_inc" -I. -I"$tmp" -I../eushully_sdl/src -c "$f" -o "$tmp/${f%.c}_check.o"
done

# Unit-test WebDAV URL/XML/path/config/conflict helpers + Online mirror fallback JSON translation
"${CC:-cc}" -std=c11 -O1 -g $ASAN_FLAGS -D_POSIX_C_SOURCE=200809L $CURL_CFLAGS -Wall -Wextra -Werror \
    -I"$tmp/mock_inc" -I. -I"$tmp" -I../eushully_sdl/src \
    webdav_sync.c online.c preferences.c $CURL_STUB_SRC -x c - $CURL_LIBS -o "$tmp/test_webdav_online" <<'EOF'
#include "webdav_sync.h"
#include "switch_host.h"
#include <assert.h>
#include <stdio.h>
#include <string.h>

int main(int argc, char **argv)
{
    assert(argc == 2);
    const char *root = argv[1];

    /* WebDAV URL validation */
    assert(switch_webdav_validate_url("https://dav.example.com/dav"));
    assert(switch_webdav_validate_url("http://192.168.1.2:8080/webdav"));
    assert(!switch_webdav_validate_url(""));
    assert(!switch_webdav_validate_url("ftp://example.com"));
    assert(!switch_webdav_validate_url("https://"));
    assert(!switch_webdav_validate_url("https://host with spaces/dav"));

    /* WebDAV safe relative path checks */
    assert(switch_webdav_is_safe_rel_path("save01.sav"));
    assert(switch_webdav_is_safe_rel_path("savedata/slot1.dat"));
    assert(!switch_webdav_is_safe_rel_path(""));
    assert(!switch_webdav_is_safe_rel_path("/abs/path"));
    assert(!switch_webdav_is_safe_rel_path("../escape.sav"));
    assert(!switch_webdav_is_safe_rel_path("a/../b.sav"));
    assert(!switch_webdav_is_safe_rel_path(".hidden"));
    assert(!switch_webdav_is_safe_rel_path("dir/.hidden"));
    assert(!switch_webdav_is_safe_rel_path("bad\\slash.sav"));

    /* WebDAV XML tag & entity extraction */
    const char *xml =
        "<D:response><D:href>/dav/EushullyHub/Saves/bg0/save%201.dat</D:href>"
        "<D:propstat><D:prop><d:getetag>&quot;abc&amp;123&quot;</d:getetag>"
        "<lp1:getlastmodified>Mon, 01 Jan 2026 00:00:00 GMT</lp1:getlastmodified>"
        "</D:prop></D:propstat></D:response>";
    char buf[256];
    assert(switch_webdav_extract_xml_text(xml, xml + strlen(xml), "href", buf, sizeof(buf)));
    assert(strcmp(buf, "/dav/EushullyHub/Saves/bg0/save%201.dat") == 0);
    assert(switch_webdav_extract_xml_text(xml, xml + strlen(xml), "getetag", buf, sizeof(buf)));
    assert(strcmp(buf, "\"abc&123\"") == 0);
    assert(switch_webdav_extract_xml_text(xml, xml + strlen(xml), "getlastmodified", buf, sizeof(buf)));
    assert(strcmp(buf, "Mon, 01 Jan 2026 00:00:00 GMT") == 0);

    /* WebDAV href self-detection */
    assert(switch_webdav_href_is_self("https://dav.example.com/dav/EushullyHub/Saves/My%20Game/",
                                      "/dav/EushullyHub/Saves/My Game"));
    assert(!switch_webdav_href_is_self("https://dav.example.com/dav/EushullyHub/Saves/bg0/",
                                       "/dav/EushullyHub/Saves/bg0/save01.dat"));

    /* WebDAV conflict path generation */
    char conflict[256];
    assert(switch_webdav_conflict_path("/switch/eushullyhub/saves/bg0/save01.dat", (time_t)1767225600, conflict, sizeof(conflict)));
    assert(strcmp(conflict, "/switch/eushullyhub/saves/bg0/save01.conflict-20260101-000000.dat") == 0);
    assert(switch_webdav_conflict_path("/switch/eushullyhub/saves/bg0/SYS4REG", (time_t)1767225600, conflict, sizeof(conflict)));
    assert(strcmp(conflict, "/switch/eushullyhub/saves/bg0/SYS4REG.conflict-20260101-000000") == 0);

    /* Sync protocol ID, URL inference, support & normalization helpers */
    assert(strcmp(switch_sync_protocol_id(SWITCH_SYNC_WEBDAV), "webdav") == 0);
    assert(strcmp(switch_sync_protocol_id(SWITCH_SYNC_SMB), "smb") == 0);
    assert(strcmp(switch_sync_protocol_id(SWITCH_SYNC_SFTP), "sftp") == 0);
    assert(strcmp(switch_sync_protocol_id(SWITCH_SYNC_FTP), "ftp") == 0);
    assert(strcmp(switch_sync_protocol_id(SWITCH_SYNC_NFS), "nfs") == 0);
    assert(switch_sync_protocol_from_id("webdav") == SWITCH_SYNC_WEBDAV);
    assert(switch_sync_protocol_from_id("smb3") == SWITCH_SYNC_SMB);
    assert(switch_sync_protocol_from_id("ssh") == SWITCH_SYNC_SFTP);
    assert(switch_sync_protocol_from_id("ftpes") == SWITCH_SYNC_FTP);
    assert(switch_sync_protocol_from_id("nfs4") == SWITCH_SYNC_NFS);
    assert(switch_sync_protocol_from_id("unknown") == SWITCH_SYNC_WEBDAV);
    assert(switch_sync_protocol_from_url("  https://dav.example.com/dav") == SWITCH_SYNC_WEBDAV);
    assert(switch_sync_protocol_from_url("smb://nas/share") == SWITCH_SYNC_SMB);
    assert(switch_sync_protocol_from_url("sftp://host:22/saves") == SWITCH_SYNC_SFTP);
    assert(switch_sync_protocol_from_url("ftps://host/saves") == SWITCH_SYNC_FTP);
    assert(switch_sync_protocol_from_url("nfs://nas/export") == SWITCH_SYNC_NFS);
    assert(switch_sync_protocol_supported(SWITCH_SYNC_WEBDAV));
    assert(!switch_sync_protocol_supported(SWITCH_SYNC_SMB));
    assert(!switch_sync_protocol_supported(SWITCH_SYNC_SFTP));
    assert(!switch_sync_protocol_supported(SWITCH_SYNC_FTP));
    assert(!switch_sync_protocol_supported(SWITCH_SYNC_NFS));

    char norm_url[512];
    assert(switch_webdav_normalize_url("  dav.example.com/dav///  ", norm_url, sizeof(norm_url)));
    assert(strcmp(norm_url, "https://dav.example.com/dav") == 0);
    assert(switch_webdav_normalize_url("http://192.168.1.2:8080/webdav/", norm_url, sizeof(norm_url)));
    assert(strcmp(norm_url, "http://192.168.1.2:8080/webdav") == 0);
    assert(switch_webdav_normalize_url("   ", norm_url, sizeof(norm_url)) && norm_url[0] == '\0');
    assert(!switch_webdav_normalize_url("ftp://example.com/dav", norm_url, sizeof(norm_url)));
    assert(!switch_webdav_normalize_url("https://", norm_url, sizeof(norm_url)));
    assert(!switch_sync_normalize_url(SWITCH_SYNC_SMB, "smb://nas/share", norm_url, sizeof(norm_url)));

    char norm_dir[128];
    assert(switch_webdav_normalize_remote_dir("\\EushullyHub\\..\\Saves//slot/", norm_dir, sizeof(norm_dir)));
    assert(strcmp(norm_dir, "/EushullyHub/Saves/slot") == 0);
    assert(switch_webdav_normalize_remote_dir("", norm_dir, sizeof(norm_dir)) && norm_dir[0] == '\0');

    /* WebDAV config round-trip + legacy INI compatibility + unsupported protocol guard */
    SwitchWebDavConfig cfg, loaded;
    switch_webdav_defaults(&cfg);
    assert(cfg.protocol == SWITCH_SYNC_WEBDAV && cfg.tls_insecure == false);
    cfg.enabled = true;
    cfg.auto_sync = false;
    cfg.tls_insecure = true;
    snprintf(cfg.url, sizeof(cfg.url), "https://dav.example.com/dav");
    snprintf(cfg.username, sizeof(cfg.username), "alice");
    snprintf(cfg.password, sizeof(cfg.password), "secret");
    snprintf(cfg.remote_dir, sizeof(cfg.remote_dir), "/Custom/Saves");
    assert(switch_webdav_config_save(root, &cfg));
    assert(switch_webdav_config_load(root, &loaded));
    assert(loaded.protocol == SWITCH_SYNC_WEBDAV && loaded.enabled == true);
    assert(loaded.auto_sync == false && loaded.tls_insecure == true);
    assert(strcmp(loaded.url, cfg.url) == 0 && strcmp(loaded.username, "alice") == 0);
    assert(strcmp(loaded.password, "secret") == 0 && strcmp(loaded.remote_dir, "/Custom/Saves") == 0);

    {
        /* Legacy webdav.ini without protocol/tls_insecure keys stays backward compatible */
        char ini_path[512];
        snprintf(ini_path, sizeof(ini_path), "%s/webdav.ini", root);
        FILE *fp = fopen(ini_path, "wb");
        assert(fp != NULL);
        fputs("enabled=1\nauto_sync=1\nurl=https://legacy.example.com/dav\nusername=u\npassword=p\nremote_dir=/EushullyHub/Saves\n", fp);
        assert(fclose(fp) == 0);
        assert(switch_webdav_config_load(root, &loaded));
        assert(loaded.protocol == SWITCH_SYNC_WEBDAV && loaded.enabled && loaded.auto_sync && !loaded.tls_insecure);

        /* Non-WebDAV URL in INI without protocol key infers protocol and fails cleanly */
        fp = fopen(ini_path, "wb");
        assert(fp != NULL);
        fputs("enabled=1\nauto_sync=1\nurl=smb://nas/share\nremote_dir=/EushullyHub/Saves\n", fp);
        assert(fclose(fp) == 0);
        assert(switch_webdav_config_load(root, &loaded));
        assert(loaded.protocol == SWITCH_SYNC_SMB);
        char status_msg[160] = {0};
        assert(switch_webdav_test_connection(&loaded, NULL, status_msg, (int)sizeof(status_msg)) == -1);
        assert(strstr(status_msg, "not enabled") != NULL);
    }

    /* Switch update mirror JSON translation & compare synthesis */
    const char *compact = "{\"commit\":\"0123456789abcdef0123456789abcdef01234567\",\"run_id\":987654}";
    char out_json[1024], sha[41];
    int out_len = switch_translate_mirror_release_json(compact, (int)strlen(compact), out_json, (int)sizeof(out_json), sha);
    assert(out_len > 0);
    assert(strcmp(sha, "0123456789abcdef0123456789abcdef01234567") == 0);
    assert(strstr(out_json, "\"artifacts\"") != NULL && strstr(out_json, "987654") != NULL);

    char cmp_json[128];
    const char *cmp_behind = "https://api.github.com/repos/TomorrowX6/EushullyHub/compare/0123456789abcdef0123456789abcdef01234567...aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa?per_page=1";
    assert(switch_synthesize_compare_json(cmp_behind, sha, cmp_json, (int)sizeof(cmp_json)) > 0);
    assert(strcmp(cmp_json, "{\"status\":\"behind\"}") == 0);
    const char *cmp_same = "https://api.github.com/repos/TomorrowX6/EushullyHub/compare/0123456789abcdef0123456789abcdef01234567...0123456789abcdef0123456789abcdef01234567?per_page=1";
    assert(switch_synthesize_compare_json(cmp_same, sha, cmp_json, (int)sizeof(cmp_json)) > 0);
    assert(strcmp(cmp_json, "{\"status\":\"identical\"}") == 0);

    printf("WebDAV & Switch update mirror fallback checks passed.\n");
    return 0;
}
EOF
"$tmp/test_webdav_online" "$tmp/empty"

"${CC:-cc}" -std=c11 -O1 -g $ASAN_FLAGS -D_POSIX_C_SOURCE=200809L -Wall -Wextra -Werror \
    -I"$tmp/mock_inc" -I. -I../eushully_sdl/src -I"$tmp" \
    preferences.c controller_profile.c modifiers.c locale.c -x c - \
    -o "$tmp/test_runtime_menu_asan" <<'EOF'
#include "runtime_menu.c"
#include <assert.h>

static int g_mock_query_mode = 0;
static float g_mock_bus_vol[4] = {1.0f, 1.0f, 1.0f, 1.0f};
static int g_mock_bus_mute[4] = {0, 0, 0, 0};
static int g_mock_shot_state = 0;

void ome_set_speed(float s) { (void)s; }
void ome_set_ctrl_skip(int h) { (void)h; }
void ome_request_return_to_title(void) {}
void eushully_audio_set_user_bus_volume(int b, float g) { if (b >= 0 && b < 4) g_mock_bus_vol[b] = g; }
void eushully_audio_set_user_bus_muted(int b, int m) { if (b >= 0 && b < 4) g_mock_bus_mute[b] = m ? 1 : 0; }
float eushully_audio_get_user_bus_volume(int b) { return (b >= 0 && b < 4) ? g_mock_bus_vol[b] : 1.0f; }
int eushully_audio_get_user_bus_muted(int b) { return (b >= 0 && b < 4) ? g_mock_bus_mute[b] : 0; }
int eushully_request_screenshot(const char *p) { (void)p; g_mock_shot_state = 1; return 0; }
int eushully_poll_screenshot_result(void) { int r = g_mock_shot_state; g_mock_shot_state = 0; return r; }
int switch_modifier_profile(const char *p, char *o, int c) { (void)p; if (o && c > 0) o[0] = '\0'; return 0; }
int ome_read_global_int(int a, int64_t *o) { (void)a; if (o) *o = 0; return 0; }
int ome_write_global_int(int a, int64_t v) { (void)a; (void)v; return 0; }
int ome_read_global_int_batch(const int *a, int n, int64_t *o) { (void)a; for (int i = 0; i < n; ++i) o[i] = 0; return 0; }
int ome_write_global_int_batch(const int *a, const int64_t *v, int n) { (void)a; (void)v; (void)n; return 0; }
int ome_get_saved_int_limit(void) { return 0; }
int ome_scan_global_ints(int m, int64_t t, int mx, int *oa, int64_t *ov, int mr) { (void)m;(void)t;(void)mx;(void)oa;(void)ov;(void)mr; return 0; }
int ome_query_items_json(int nb, int ns, int no, int sb, int cb, int ab, int a2b, int mn, int mx, char *out, int cap)
{
    (void)nb;(void)ns;(void)no;(void)sb;(void)cb;(void)ab;(void)a2b;(void)mn;(void)mx;
    if (g_mock_query_mode == 1) {
        /* Return written == cap (must be rejected without writing past buffer or reading unterminated buffer) */
        memset(out, 'A', (size_t)cap);
        return cap;
    }
    if (g_mock_query_mode == 2) {
        /* Write valid JSON without writing trailing NUL (tail filled with non-NUL garbage) */
        memset(out, 'Z', (size_t)cap);
        out[0] = '[';
        out[1] = ']';
        return 2;
    }
    return -1;
}

static char *heap_bytes(const char *src, size_t n)
{
    char *p = malloc(n);
    assert(p);
    memcpy(p, src, n);
    return p;
}

int main(void)
{
    char out[64];

    /* SW-07a: parse_json_string on exact-sized heap buffers with truncated \u escapes (ASan catches any OOB read!) */
    static const char *const bad_u[] = {
        "\"\\u",
        "\"\\u1",
        "\"\\u12",
        "\"\\u123",
        "\"\\uD83D\\u",
        "\"\\uD83D\\uD",
        "\"\\uD83D\\uDE",
        "\"\\uD83D\\uDE0",
    };
    for (size_t i = 0; i < sizeof(bad_u) / sizeof(*bad_u); ++i) {
        size_t n = strlen(bad_u[i]) + 1;
        char *buf = heap_bytes(bad_u[i], n);
        const char *p = buf;
        assert(!parse_json_string(&p, out, sizeof(out)));
        free(buf);
    }

    /* Valid BMP \u3042 and surrogate pair \uD83D\uDE00 still decode properly */
    {
        const char *s = "\"\\u3042\\uD83D\\uDE00\"";
        const char *p = s;
        assert(parse_json_string(&p, out, sizeof(out)));
        assert(strcmp(out, "\xE3\x81\x82\xF0\x9F\x98\x80") == 0);
    }

    /* SW-07b: utf8_copy_safe on exact-sized heap buffers with truncated 2/3/4-byte UTF-8 */
    static const char *const trunc_utf8[] = {
        "A\xC3",
        "AB\xE3",
        "AB\xE3\x81",
        "X\xF0",
        "X\xF0\x9F",
        "X\xF0\x9F\x98",
    };
    for (size_t i = 0; i < sizeof(trunc_utf8) / sizeof(*trunc_utf8); ++i) {
        size_t n = strlen(trunc_utf8[i]) + 1;
        char *buf = heap_bytes(trunc_utf8[i], n);
        utf8_copy_safe(out, sizeof(out), buf);
        free(buf);
    }
    utf8_copy_safe(out, 4, "A\xE6\x88\xA6" "B");
    assert(strcmp(out, "A") == 0);
    utf8_copy_safe(out, 5, "A\xE6\x88\xA6" "B");
    assert(strcmp(out, "A\xE6\x88\xA6") == 0);
    utf8_copy_safe(out, sizeof(out), NULL);
    assert(out[0] == '\0');

    /* SW-07c: load_item_bank verifies written < SWITCH_ITEM_JSON_CAP and NUL-terminates json[written] */
    SwitchMenu menu;
    memset(&menu, 0, sizeof(menu));
    menu.item_spec = switch_item_spec("bg0");
    assert(menu.item_spec != NULL);
    g_mock_query_mode = 1;
    assert(!load_item_bank(&menu, false));
    g_mock_query_mode = 2;
    assert(load_item_bank(&menu, false));
    assert(menu.live_item_count == 0);
    free_live_items(&menu);
    return 0;
}
EOF
"$tmp/test_runtime_menu_asan"

python3 - <<'PY'
from pathlib import Path

config = Path("config.ini").read_text()
assert "force_full_application = true" in config
assert "exit_process_on_end = true" in config

main_c = Path("main.c").read_text()
assert "__nx_exception_stack[" in main_c
assert "__nx_exception_stack_size" in main_c
assert "__libnx_exception_stack" not in main_c
assert "AppletHookType_OnResume" in main_c
assert "AppletHookType_OnOperationMode" in main_c
assert "AppletFocusState_Background" in main_c
assert "mono_install_unhandled_exception_hook" in main_c
assert "appletSetCpuBoostMode" in main_c
assert "ApmCpuBoostMode_FastLoad" in main_c
assert "svcSetThreadCoreMask" in main_c
# SW-04: main-thread handoff & CPU boost teardown on early init errors / unhandled exceptions
assert "threadGetSelf()" in main_c
assert "eushully_switch_request_fatal_error" in main_c

codecs_c = Path("switch_codecs.c").read_text()
# SW-02: volatile rows across setjmp
assert "png_bytep *volatile rows = NULL;" in codecs_c
# SW-03: reject signed negative out_cap
assert "args->out_cap <= 0" in codecs_c
assert "SWITCH_BUF_REVEAL_RECTS" in codecs_c
assert "SWITCH_BUF_SET_CLIP_RECT" in codecs_c
assert "SWITCH_BUF_AGERC_OP" in codecs_c
assert "SWITCH_SURF_MOSAIC_RECT" in codecs_c
assert "SWITCH_SURF_COPY_RECT" in codecs_c

bridge_c = Path("mono_bridge.c").read_text()
assert "mono_threads_enter_gc_unsafe_region" in bridge_c
assert "mono_threads_exit_gc_unsafe_region" in bridge_c
assert "mono_object_to_string(exception, NULL)" not in bridge_c
assert "SwitchRegisterNativeAccel" in bridge_c
assert "eushully_switch_get_accel_mask" in bridge_c
assert "GetStepTimings" in bridge_c
assert "crash.log" in bridge_c
assert "switch_configure_engine_thread" in bridge_c
assert "switch_accel_lower_leaf" in bridge_c
assert "FlushSaves" in bridge_c

picker_c = Path("picker.c").read_text()
assert '#include "switch_ui.h"' in picker_c
assert "eushully_switch_video_present_rgba" in picker_c
assert "eushully_switch_video_get_size" in picker_c
assert "eushully_switch_video_sync_mode" in picker_c
assert "nwindowSetDimensions" in picker_c
assert "nwindowSetCrop" in picker_c
assert "AppletOperationMode_Console" in picker_c
assert "PIXEL_FORMAT_RGBA_8888, 3)" in picker_c
assert "padInitializeAny" in picker_c
assert "hidGetTouchScreenStates" in picker_c
assert "switch_raster_draw_hud_text" in picker_c
assert "switch_raster_present_invalidate_letterbox" in picker_c
assert "framebuffer_mutex" in picker_c
assert "char value[96];" in picker_c
assert "g_list_ui.total_count = hub->import_count;" in picker_c
assert "hub.screen == CONTROLS" in picker_c and "hub.screen == MODIFIERS" in picker_c and "hub.screen == TERMS" in picker_c
assert "sw_ambient_bg(" in picker_c
assert "sw_compose_slide_fade_rgba32(" in picker_c
assert "sw_extract_cover_accent_rgba32(" in picker_c
assert "sw_step_exp_f(&view.card_lift[" in picker_c
assert "ART_CACHE = 32" in picker_c
assert "v->art_loaded_this_frame || v->trans_active" in picker_c
assert "view.art_loaded_this_frame = view.trans_active;" in picker_c
assert "redraw || animating || view.art_pending" in picker_c
# Transition snapshot ordering: copy surface->pixels into prev_frame BEFORE draw_hub!
loop_body = picker_c.split("/* Detect screen push/pop", 1)[1]
assert loop_body.index("memcpy(view.prev_frame, surface->pixels") < loop_body.index("draw_hub(&view, &hub, notice, anim_now)")

audio_c = Path("../eushully_sdl/src/audio_mixer.c").read_text()
assert "audoutWaitPlayFinish" in audio_c
assert "svcSetThreadCoreMask" in audio_c

main_sdl_c = Path("../eushully_sdl/src/main_sdl.c").read_text()
assert "eushully_switch_video_present_rgba" in main_sdl_c
assert "padInitializeAny" in main_sdl_c
assert "fps-overlay" in main_sdl_c
assert "switch_menu_is_animating(" in main_sdl_c

raster_h = Path("switch_raster.h").read_text()
assert "SWITCH_BLEND_SUBTRACTIVE = 3," in raster_h
assert "SWITCH_BLEND_COPY = 4," in raster_h
assert "SWITCH_BLEND_COPY_ALL = 5," in raster_h
assert "SWITCH_NATIVE_ACCEL_ABI_VERSION 4" in raster_h
assert "SWITCH_BUF_REVEAL_RECTS = 8," in raster_h
assert "SWITCH_BUF_SET_CLIP_RECT = 9," in raster_h
assert "SWITCH_BUF_AGERC_OP = 10," in raster_h
assert "SWITCH_SURF_MOSAIC_RECT = 10," in raster_h
assert "SWITCH_SURF_COPY_RECT = 11," in raster_h
assert "SwitchLeafArgs" in raster_h
assert "SwitchAgercOpArgs" in raster_h
cmake_txt = Path("CMakeLists.txt").read_text()
assert "-march=armv8-a+crc+crypto" in cmake_txt and "-mtune=cortex-a57" in cmake_txt
raster_c = Path("switch_raster.c").read_text()
assert "s_axis_cols" not in raster_c
assert "switch_accel_lower_leaf" in raster_c
assert "CHANNEL_LUTS_CACHE_SIZE 4" in raster_c
assert "tls_poly_flat_luts" in raster_c
assert "rc == 0 || rc == 2" in main_sdl_c

menu_c = Path("runtime_menu.c").read_text()
assert '#include "switch_ui.h"' in menu_c
assert "FPS overlay" in menu_c
assert "sw_step_exp_f(&menu->anim_focus_y" in menu_c
assert "sw_gradient_h_bar(" in menu_c
print("Switch stability, rasterizer, codecs, boost, threads, UI polish & input guards verified.")
PY
