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

"${CC:-cc}" -std=c11 -O3 -D_POSIX_C_SOURCE=200809L -Wall -Wextra -Werror -I. $PNG_CFLAGS \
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
_Static_assert(sizeof(SwitchNativeAccelTable) == 88, "SwitchNativeAccelTable size mismatch");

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
"${CC:-cc}" -std=c11 -O2 -g $PARITY_ASAN_FLAGS -D_POSIX_C_SOURCE=200809L -Wall -Wextra -Werror -I. -I"$tmp" $PNG_CFLAGS \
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
        free(s_src);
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
typedef struct { int w, h, pitch; void *pixels; } SDL_Surface;
#define SDL_clamp(x, a, b) ((x) < (a) ? (a) : ((x) > (b) ? (b) : (x)))
static inline Uint64 SDL_GetTicks64(void) { return 0; }
static inline void SDL_FreeSurface(SDL_Surface *s) { (void)s; }
static inline SDL_Texture *SDL_CreateTextureFromSurface(SDL_Renderer *r, SDL_Surface *s) { (void)r; (void)s; return 0; }
static inline void SDL_DestroyTexture(SDL_Texture *t) { (void)t; }
static inline int SDL_RenderCopy(SDL_Renderer *r, SDL_Texture *t, const SDL_Rect *a, const SDL_Rect *b) { (void)r;(void)t;(void)a;(void)b; return 0; }
static inline int SDL_RenderFlush(SDL_Renderer *r) { (void)r; return 0; }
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
static inline SDL_Surface *TTF_RenderUTF8_Blended(TTF_Font *f, const char *t, SDL_Color c) { (void)f;(void)t;(void)c; return 0; }
#endif
EOF
cat > "$tmp/mock_inc/switch.h" <<'EOF'
#ifndef MOCK_SWITCH_H
#define MOCK_SWITCH_H
#include <stdint.h>
#include <stdbool.h>
#include <stddef.h>
typedef uint32_t u32;
typedef uint64_t u64;
typedef int32_t s32;
typedef u32 Result;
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
#endif
EOF

"${CC:-cc}" -std=c11 -O1 -g $ASAN_FLAGS -D_POSIX_C_SOURCE=200809L -Wall -Wextra -Werror \
    -I"$tmp/mock_inc" -I. -I../eushully_sdl/src -I"$tmp" \
    preferences.c controller_profile.c modifiers.c locale.c -x c - \
    -o "$tmp/test_runtime_menu_asan" <<'EOF'
#include "runtime_menu.c"
#include <assert.h>

static int g_mock_query_mode = 0;

void ome_set_speed(float s) { (void)s; }
void ome_set_ctrl_skip(int h) { (void)h; }
void ome_request_return_to_title(void) {}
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

bridge_c = Path("mono_bridge.c").read_text()
assert "mono_threads_enter_gc_unsafe_region" in bridge_c
assert "mono_threads_exit_gc_unsafe_region" in bridge_c
assert "mono_object_to_string(exception, NULL)" not in bridge_c
assert "SwitchRegisterNativeAccel" in bridge_c
assert "switch_configure_engine_thread" in bridge_c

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
raster_c = Path("switch_raster.c").read_text()
assert "s_axis_cols" not in raster_c

menu_c = Path("runtime_menu.c").read_text()
assert '#include "switch_ui.h"' in menu_c
assert "FPS overlay" in menu_c
assert "sw_step_exp_f(&menu->anim_focus_y" in menu_c
assert "sw_gradient_h_bar(" in menu_c
print("Switch stability, rasterizer, codecs, boost, threads, UI polish & input guards verified.")
PY
