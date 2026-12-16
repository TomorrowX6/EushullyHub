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

static int32_t g_key_info;
static int32_t g_key_sibling;
static int g_null_dtor_calls;
static int g_info_dtor_calls;
static void *g_seen_sibling_in_dtor;

static void info_dtor(void *arg)
{
    if (!arg) {
        ++g_null_dtor_calls;
        return;
    }
    ++g_info_dtor_calls;
    // Mirrors Mono's thread_info_key_dtor: re-stores arg while unregistering, reads sibling TLS, then clears to NULL.
    assert(mono_native_tls_set_value(g_key_info, arg));
    assert(mono_native_tls_get_value(g_key_info) == arg);
    g_seen_sibling_in_dtor = mono_native_tls_get_value(g_key_sibling);
    assert(mono_native_tls_set_value(g_key_info, NULL));
}

int main(void)
{
    mono_tls_init_gc_keys();
    mono_tls_init_runtime_keys();
    for (int i = 0; i < 5; ++i)
        assert(mono_tls_offsets[i] == -1);
    assert(g_alloc_count == 1);

    assert(mono_native_tls_alloc(&g_key_info, (void *)info_dtor));
    assert(mono_native_tls_alloc(&g_key_sibling, NULL));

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

    // Thread 3: exits while g_key_info is still set. Must invoke info_dtor(&thread_info) with sibling key visible.
    int sibling = 99;
    assert(mono_native_tls_set_value(g_key_sibling, &sibling));
    assert(mono_native_tls_set_value(g_key_info, &thread_info));
    simulate_thread_exit();
    assert(g_null_dtor_calls == 0 && g_info_dtor_calls == 1);
    assert(g_seen_sibling_in_dtor == &sibling);
    assert(g_slot_val == NULL);

    mono_native_tls_free(g_key_info);
    mono_native_tls_free(g_key_sibling);
    return 0;
}
EOF
"$tmp/test_tls"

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
assert "AppletFocusState_Background" in main_c
assert "mono_install_unhandled_exception_hook" in main_c

bridge_c = Path("mono_bridge.c").read_text()
assert "mono_threads_enter_gc_unsafe_region" in bridge_c
assert "mono_threads_exit_gc_unsafe_region" in bridge_c
assert "mono_object_to_string(exception, NULL)" not in bridge_c
print("Switch stability guards verified.")
PY
