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
    pda.out_rgba = png_out; pda.out_cap = (int)sizeof(png_out); pda.probe_only = 0;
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
    switch_raster_draw_hud_text(fb, W, H, W * 4, 12, 12, "60 FPS | S:4.2 P:1.1ms");
    assert(fb[(14 * W + 14) * 4 + 3] == 255);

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

    // Benchmark 120-triangle Live2D-style textured polygon mesh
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

    free(agf_src); free(agf_alpha);
    free(fb); free(bg); free(sprite); free(ui); free(canvas); free(c800);
    return 0;
}
EOF
"$tmp/test_raster"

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
assert "appletSetCpuBoostMode" in main_c
assert "ApmCpuBoostMode_FastLoad" in main_c
assert "svcSetThreadCoreMask" in main_c

bridge_c = Path("mono_bridge.c").read_text()
assert "mono_threads_enter_gc_unsafe_region" in bridge_c
assert "mono_threads_exit_gc_unsafe_region" in bridge_c
assert "mono_object_to_string(exception, NULL)" not in bridge_c
assert "SwitchRegisterNativeAccel" in bridge_c
assert "switch_configure_engine_thread" in bridge_c

picker_c = Path("picker.c").read_text()
assert '#include "switch_ui.h"' in picker_c
assert "eushully_switch_video_present_rgba" in picker_c
assert "PIXEL_FORMAT_RGBA_8888, 3)" in picker_c
assert "padInitializeAny" in picker_c
assert "hidGetTouchScreenStates" in picker_c
assert "switch_raster_draw_hud_text" in picker_c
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

menu_c = Path("runtime_menu.c").read_text()
assert '#include "switch_ui.h"' in menu_c
assert "FPS overlay" in menu_c
assert "sw_step_exp_f(&menu->anim_focus_y" in menu_c
assert "sw_gradient_h_bar(" in menu_c
print("Switch stability, rasterizer, codecs, boost, threads, UI polish & input guards verified.")
PY
