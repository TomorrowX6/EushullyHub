#if !defined(_WIN32) && !defined(_GNU_SOURCE)
#define _GNU_SOURCE
#endif

#include "font_ft.h"

#include <ft2build.h>
#include FT_FREETYPE_H
#include FT_TRUETYPE_TABLES_H
#include FT_SIZES_H
#include FT_SYNTHESIS_H
#include FT_OUTLINE_H

#include <SDL.h>
#include <limits.h>
#include <stdio.h>
#include <stdlib.h>
#include <string.h>

#if !defined(_WIN32)
#include <dirent.h>
#endif

#define MAX_FONT_SLOTS 32
#define FONT_SIZE_CACHE_CAP 4

typedef struct {
    FT_Size size;
    int pixel_size;
    int ascent;
    int descent;
    uint64_t last_used;
} FontSizeEntry;

typedef struct {
    FT_Face face;
    uint8_t* mem_copy;
    int mem_len;
    char face_name[128];
    int active;
    int last_pixel_size;
    int cached_ascent;
    int cached_descent;
    FontSizeEntry size_cache[FONT_SIZE_CACHE_CAP];
    uint64_t size_use_counter;
    int active_size_idx;
    int has_os2;
    int typo_ascender;
    int typo_descender;
} FontSlot;

static FT_Library g_ft = NULL;
static SDL_mutex* g_font_mtx = NULL;
static FontSlot g_slots[MAX_FONT_SLOTS];
// 0 = sans JP, 1 = serif JP, 2 = sans SC, 3 = serif SC, >=4 = game/fallback fonts
static int g_slot_count = 4;
static int g_base_slot_count = 4;
static int g_prefer_sc = 0;

void eushully_font_set_prefer_sc(int prefer_sc) {
    __atomic_store_n(&g_prefer_sc, prefer_sc ? 1 : 0, __ATOMIC_RELEASE);
}

static void done_slot_locked(FontSlot* fs) {
    if (!fs || !fs->active) return;
    for (int k = 0; k < FONT_SIZE_CACHE_CAP; k++) {
        if (fs->size_cache[k].size) {
            FT_Done_Size(fs->size_cache[k].size);
            fs->size_cache[k].size = NULL;
        }
    }
    if (fs->face) FT_Done_Face(fs->face);
    if (fs->mem_copy) free(fs->mem_copy);
    memset(fs, 0, sizeof(*fs));
    fs->active_size_idx = -1;
}

static void reset_memory_slots_locked(void) {
    if (!g_ft) return;
    int start = (g_base_slot_count >= 4 && g_base_slot_count <= MAX_FONT_SLOTS) ? g_base_slot_count : 4;
    for (int i = start; i < MAX_FONT_SLOTS; i++) {
        done_slot_locked(&g_slots[i]);
    }
    g_slot_count = start;
}

void eushully_font_reset_memory_slots(void) {
    if (!g_font_mtx) return;
    SDL_LockMutex(g_font_mtx);
    reset_memory_slots_locked();
    SDL_UnlockMutex(g_font_mtx);
}

static void init_slot_face(int slot, FT_Face face, uint8_t* mem_copy) {
    FontSlot* fs = &g_slots[slot];
    fs->face = face;
    fs->mem_copy = mem_copy;
    fs->active = 1;
    fs->last_pixel_size = 0;
    fs->cached_ascent = 0;
    fs->cached_descent = 0;
    memset(fs->size_cache, 0, sizeof(fs->size_cache));
    fs->size_use_counter = 0;
    fs->active_size_idx = -1;
    const TT_OS2* os2 = (const TT_OS2*)FT_Get_Sfnt_Table(face, FT_SFNT_OS2);
    if (os2 && os2->sTypoAscender > 0) {
        fs->has_os2 = 1;
        fs->typo_ascender = (int)os2->sTypoAscender;
        fs->typo_descender = (int)os2->sTypoDescender;
    } else {
        fs->has_os2 = 0;
        fs->typo_ascender = 0;
        fs->typo_descender = 0;
    }
}

static int face_name_is_sc(const char* name) {
    if (!name) return 0;
    return strstr(name, " SC") != NULL
        || strstr(name, "SC ") != NULL
        || strstr(name, "Hans") != NULL
        || strstr(name, "SimHei") != NULL
        || strstr(name, "SimSun") != NULL
        || strstr(name, "WenQuanYi") != NULL
        || strstr(name, "MiSans") != NULL
        || strstr(name, "HarmonyOS") != NULL;
}

static char ascii_lower(char c) {
    return (c >= 'A' && c <= 'Z') ? (char)(c + ('a' - 'A')) : c;
}

static int ascii_starts_with_ci(const char* s, const char* prefix) {
    if (!s || !prefix) return 0;
    while (*prefix) {
        if (!*s || ascii_lower(*s) != ascii_lower(*prefix)) return 0;
        s++;
        prefix++;
    }
    return 1;
}

static int ascii_ends_with_ci(const char* s, const char* suffix) {
    if (!s || !suffix) return 0;
    size_t slen = strlen(s);
    size_t suflen = strlen(suffix);
    if (slen < suflen) return 0;
    const char* tail = s + (slen - suflen);
    for (size_t i = 0; i < suflen; i++) {
        if (ascii_lower(tail[i]) != ascii_lower(suffix[i])) return 0;
    }
    return 1;
}

static int ascii_contains_ci(const char* s, const char* needle) {
    if (!s || !needle || !needle[0]) return 0;
    size_t nlen = strlen(needle);
    for (size_t i = 0; s[i]; i++) {
        size_t j = 0;
        while (j < nlen && s[i + j] && ascii_lower(s[i + j]) == ascii_lower(needle[j])) {
            j++;
        }
        if (j == nlen) return 1;
    }
    return 0;
}

static int is_font_file_ext(const char* name) {
    return ascii_ends_with_ci(name, ".ttf")
        || ascii_ends_with_ci(name, ".otf")
        || ascii_ends_with_ci(name, ".ttc")
        || ascii_ends_with_ci(name, ".otc");
}

static int try_load_file_into_slot(int slot, const char* path, int prefer_sc) {
    if (!path || !path[0] || slot < 0 || slot >= MAX_FONT_SLOTS) return 0;
    if (g_slots[slot].active) return 1;

    FT_Face face = NULL;
    if (FT_New_Face(g_ft, path, 0, &face) != 0 || !face) {
        return 0;
    }

    if (prefer_sc && face->num_faces > 1 && !face_name_is_sc(face->family_name)) {
        FT_Long num = face->num_faces;
        for (FT_Long i = 1; i < num; i++) {
            FT_Face cand = NULL;
            if (FT_New_Face(g_ft, path, i, &cand) == 0 && cand) {
                if (face_name_is_sc(cand->family_name) &&
                    (!cand->family_name || strstr(cand->family_name, "Mono") == NULL)) {
                    FT_Done_Face(face);
                    face = cand;
                    break;
                }
                FT_Done_Face(cand);
            }
        }
    }

    FT_Select_Charmap(face, FT_ENCODING_UNICODE);
    init_slot_face(slot, face, NULL);
    SDL_Log("[font_ft] loaded slot %d: %s (%s, face_idx=%ld)",
            slot, path, face->family_name ? face->family_name : "?", (long)face->face_index);
    return 1;
}

static void probe_candidates_in_dir(const char* dir) {
    if (!dir || !dir[0]) return;
    static const char* sans_names[] = {
        "MTLc3m.ttf",
        "NotoSansCJK-Regular.ttc",
        "NotoSansSC-Regular.otf",
        "NotoSansJP-Regular.otf",
        "DroidSansFallback.ttf",
        "wqy-microhei.ttc",
        "wqy-zenhei.ttc",
        NULL
    };
    static const char* serif_names[] = {
        "mincho.ttf",
        "NotoSerifCJK-Regular.ttc",
        "NotoSerifSC-Regular.otf",
        "NotoSerifJP-Regular.otf",
        NULL
    };
    static const char* sans_sc_names[] = {
        "NotoSansCJK-Regular.ttc",
        "NotoSansSC-Regular.otf",
        "SourceHanSansSC-Regular.otf",
        "wqy-microhei.ttc",
        "wqy-zenhei.ttc",
        "DroidSansFallback.ttf",
        NULL
    };
    static const char* serif_sc_names[] = {
        "NotoSerifCJK-Regular.ttc",
        "NotoSerifSC-Regular.otf",
        "SourceHanSerifSC-Regular.otf",
        NULL
    };

    char path[1024];
    for (int i = 0; sans_names[i] && !g_slots[0].active; i++) {
        snprintf(path, sizeof(path), "%s/%s", dir, sans_names[i]);
        try_load_file_into_slot(0, path, 0);
    }
    for (int i = 0; serif_names[i] && !g_slots[1].active; i++) {
        snprintf(path, sizeof(path), "%s/%s", dir, serif_names[i]);
        try_load_file_into_slot(1, path, 0);
    }
    for (int i = 0; sans_sc_names[i] && !g_slots[2].active; i++) {
        snprintf(path, sizeof(path), "%s/%s", dir, sans_sc_names[i]);
        try_load_file_into_slot(2, path, 1);
    }
    for (int i = 0; serif_sc_names[i] && !g_slots[3].active; i++) {
        snprintf(path, sizeof(path), "%s/%s", dir, serif_sc_names[i]);
        try_load_file_into_slot(3, path, 1);
    }
}

static void probe_oem_cjk_dir_into_slot(int slot, const char* dir, int prefer_sc, int want_serif) {
#if !defined(_WIN32)
    if (!dir || !dir[0] || slot < 0 || slot >= MAX_FONT_SLOTS || g_slots[slot].active) return;

    static const char* const sans_prefixes[] = {
        "NotoSansCJK", "NotoSansSC", "NotoSansJP",
        "MiSans", "HarmonyOS_Sans", "SEC_CJK", "SECCJK",
        "SourceHanSans", "OPPOSans", "OPlusSans", "SysSans",
        "HwChinese", "MiLanPro", "DroidSansFallback",
        NULL
    };
    static const char* const serif_prefixes[] = {
        "NotoSerifCJK", "NotoSerifSC", "NotoSerifJP",
        "SourceHanSerif", "HarmonyOS_Serif", "SEC_Serif",
        NULL
    };
    const char* const* prefixes = want_serif ? serif_prefixes : sans_prefixes;

    DIR* dp = opendir(dir);
    if (!dp) return;

    char best_name[256] = { 0 };
    int best_score = -100000;
    struct dirent* ent;
    while ((ent = readdir(dp)) != NULL) {
        const char* name = ent->d_name;
        if (!name || name[0] == '.' || !is_font_file_ext(name)) continue;

        int matched_idx = -1;
        for (int p = 0; prefixes[p]; p++) {
            if (ascii_starts_with_ci(name, prefixes[p])) {
                matched_idx = p;
                break;
            }
        }
        if (matched_idx < 0) continue;

        // Higher score wins: prefer earlier family priority, Regular/VF upright non-Mono faces.
        int score = 1000 - matched_idx * 40;
        if (ascii_contains_ci(name, "Regular") || ascii_contains_ci(name, "VF")) score += 30;
        if (prefer_sc && (ascii_contains_ci(name, "SC") || ascii_contains_ci(name, "Hans"))) score += 25;
        if (!prefer_sc && ascii_contains_ci(name, "JP")) score += 20;
        if (ascii_contains_ci(name, "Bold")) score -= 60;
        if (ascii_contains_ci(name, "Italic") || ascii_contains_ci(name, "Oblique")) score -= 60;
        if (ascii_contains_ci(name, "Thin") || ascii_contains_ci(name, "Light") || ascii_contains_ci(name, "Heavy")) score -= 40;
        if (ascii_contains_ci(name, "Mono")) score -= 80;
        if (ascii_contains_ci(name, "Condensed")) score -= 30;

        if (score > best_score && strlen(name) < sizeof(best_name)) {
            best_score = score;
            snprintf(best_name, sizeof(best_name), "%s", name);
        }
    }
    closedir(dp);

    if (best_name[0]) {
        char path[1024];
        snprintf(path, sizeof(path), "%s/%s", dir, best_name);
        try_load_file_into_slot(slot, path, prefer_sc);
    }
#else
    (void)slot; (void)dir; (void)prefer_sc; (void)want_serif;
#endif
}

int eushully_font_init(const char* font_dirs_colon) {
    if (!g_font_mtx) {
        g_font_mtx = SDL_CreateMutex();
        if (!g_font_mtx) {
            SDL_LogError(SDL_LOG_CATEGORY_APPLICATION, "[font_ft] SDL_CreateMutex failed");
            return -1;
        }
    }
    SDL_LockMutex(g_font_mtx);
    if (g_ft) {
        reset_memory_slots_locked();
        SDL_UnlockMutex(g_font_mtx);
        return 0;
    }
    if (FT_Init_FreeType(&g_ft) != 0) {
        SDL_LogError(SDL_LOG_CATEGORY_APPLICATION, "[font_ft] FT_Init_FreeType failed");
        g_ft = NULL;
        SDL_UnlockMutex(g_font_mtx);
        return -1;
    }
    memset(g_slots, 0, sizeof(g_slots));
    g_slot_count = 4;
    g_base_slot_count = 4;

    // 1. User/app-supplied colon-separated font dirs (bundled CJK/JP fonts first)
    if (font_dirs_colon && font_dirs_colon[0]) {
        char* copy = strdup(font_dirs_colon);
        if (copy) {
            char* saveptr = NULL;
            for (char* tok = strtok_r(copy, ":", &saveptr); tok; tok = strtok_r(NULL, ":", &saveptr)) {
                probe_candidates_in_dir(tok);
            }
            free(copy);
        }
    }

#ifndef __SWITCH__
    // 2. Android (AOSP + OEM Chinese ROMs: MIUI/HyperOS, HarmonyOS, OneUI) & Linux system CJK font fallbacks
    static const char* sys_sans_cjk[] = {
        "/system/fonts/NotoSansCJK-Regular.ttc",
        "/system/fonts/NotoSansSC-Regular.otf",
        "/system/fonts/NotoSansJP-Regular.otf",
        "/system/fonts/MiSans-Regular.ttf",
        "/system/fonts/MiSans-Regular.otf",
        "/system/fonts/MiSansVF.ttf",
        "/system/fonts/HarmonyOS_Sans_SC.ttf",
        "/system/fonts/HarmonyOS_Sans_SC_Regular.ttf",
        "/system/fonts/HarmonyOS_Sans_Regular.ttf",
        "/system/fonts/HarmonyOS_Sans.ttf",
        "/system/fonts/SEC_CJK_Regular.ttf",
        "/system/fonts/SEC_CJK_Regular.otf",
        "/system/fonts/SECCJK-Regular.ttc",
        "/system/fonts/DroidSansFallback.ttf",
        "/usr/share/fonts/opentype/noto/NotoSansCJK-Regular.ttc",
        "/usr/share/fonts/truetype/noto/NotoSansCJK-Regular.ttc",
        "/usr/share/fonts/truetype/wqy/wqy-microhei.ttc",
        "/usr/share/fonts/truetype/wqy/wqy-zenhei.ttc",
        NULL
    };
    static const char* sys_serif_cjk[] = {
        "/system/fonts/NotoSerifCJK-Regular.ttc",
        "/system/fonts/NotoSerifSC-Regular.otf",
        "/system/fonts/NotoSerifJP-Regular.otf",
        "/usr/share/fonts/opentype/noto/NotoSerifCJK-Regular.ttc",
        "/usr/share/fonts/truetype/noto/NotoSerifCJK-Regular.ttc",
        NULL
    };
    static const char* sys_sans_latin[] = {
        "/system/fonts/Roboto-Regular.ttf",
        "/usr/share/fonts/truetype/dejavu/DejaVuSans.ttf",
        NULL
    };
    static const char* sys_serif_latin[] = {
        "/usr/share/fonts/truetype/dejavu/DejaVuSerif.ttf",
        NULL
    };

    for (int i = 0; sys_sans_cjk[i] && !g_slots[0].active; i++)
        try_load_file_into_slot(0, sys_sans_cjk[i], 0);
    for (int i = 0; sys_serif_cjk[i] && !g_slots[1].active; i++)
        try_load_file_into_slot(1, sys_serif_cjk[i], 0);
    for (int i = 0; sys_sans_cjk[i] && !g_slots[2].active; i++)
        try_load_file_into_slot(2, sys_sans_cjk[i], 1);
    for (int i = 0; sys_serif_cjk[i] && !g_slots[3].active; i++)
        try_load_file_into_slot(3, sys_serif_cjk[i], 1);

    // 3. Wildcard probe in /system/fonts for OEM-named CJK fonts (MiSans*.ttf/otf, HarmonyOS_Sans*.ttf/otf, SEC_CJK*.ttf/otf)
    if (!g_slots[0].active) probe_oem_cjk_dir_into_slot(0, "/system/fonts", 0, 0);
    if (!g_slots[1].active) probe_oem_cjk_dir_into_slot(1, "/system/fonts", 0, 1);
    if (!g_slots[2].active) probe_oem_cjk_dir_into_slot(2, "/system/fonts", 1, 0);
    if (!g_slots[3].active) probe_oem_cjk_dir_into_slot(3, "/system/fonts", 1, 1);

    // 4. Last-resort Latin fallbacks only if no CJK font was found at all
    for (int i = 0; sys_sans_latin[i] && !g_slots[0].active; i++)
        try_load_file_into_slot(0, sys_sans_latin[i], 0);
    for (int i = 0; sys_serif_latin[i] && !g_slots[1].active; i++)
        try_load_file_into_slot(1, sys_serif_latin[i], 0);
    for (int i = 0; sys_sans_latin[i] && !g_slots[2].active; i++)
        try_load_file_into_slot(2, sys_sans_latin[i], 1);
    for (int i = 0; sys_serif_latin[i] && !g_slots[3].active; i++)
        try_load_file_into_slot(3, sys_serif_latin[i], 1);
#endif

    if (!g_slots[0].active && g_slots[1].active) {
        g_slots[0] = g_slots[1];
        memset(&g_slots[1], 0, sizeof(g_slots[1]));
        g_slots[1].active_size_idx = -1;
    }
    g_base_slot_count = g_slot_count;
    SDL_UnlockMutex(g_font_mtx);
    return 0;
}

void eushully_font_shutdown(void) {
    if (!g_font_mtx) return;
    SDL_LockMutex(g_font_mtx);
    for (int i = 0; i < MAX_FONT_SLOTS; i++) {
        done_slot_locked(&g_slots[i]);
    }
    g_slot_count = 4;
    g_base_slot_count = 4;
    __atomic_store_n(&g_prefer_sc, 0, __ATOMIC_RELEASE);
    if (g_ft) {
        FT_Done_FreeType(g_ft);
        g_ft = NULL;
    }
    SDL_UnlockMutex(g_font_mtx);
    // Keep g_font_mtx allocated for process lifetime so a lingering engine thread after
    // ome_destroy()'s 5s timeout never locks a destroyed mutex.
}

int eushully_font_register_memory(const char* face_name, const uint8_t* data, int len) {
    if (!g_font_mtx || !data || len <= 0) return -1;
    SDL_LockMutex(g_font_mtx);
    if (!g_ft) {
        SDL_UnlockMutex(g_font_mtx);
        return -1;
    }

    int reuse_slot = -1;
    int start = (g_base_slot_count >= 4 && g_base_slot_count <= MAX_FONT_SLOTS) ? g_base_slot_count : 4;
    if (face_name && face_name[0]) {
        for (int i = start; i < g_slot_count; i++) {
            if (g_slots[i].active && g_slots[i].face_name[0] &&
                strcmp(g_slots[i].face_name, face_name) == 0) {
                if (g_slots[i].mem_copy && g_slots[i].mem_len == len &&
                    memcmp(g_slots[i].mem_copy, data, (size_t)len) == 0) {
                    SDL_UnlockMutex(g_font_mtx);
                    return i;
                }
                reuse_slot = i;
                break;
            }
        }
    }

    if (reuse_slot < 0 && g_slot_count >= MAX_FONT_SLOTS) {
        SDL_UnlockMutex(g_font_mtx);
        return -1;
    }

    uint8_t* copy = (uint8_t*)malloc((size_t)len);
    if (!copy) {
        SDL_UnlockMutex(g_font_mtx);
        return -1;
    }
    memcpy(copy, data, (size_t)len);

    FT_Face face = NULL;
    if (FT_New_Memory_Face(g_ft, copy, len, 0, &face) != 0 || !face) {
        free(copy);
        SDL_UnlockMutex(g_font_mtx);
        return -1;
    }
    FT_Select_Charmap(face, FT_ENCODING_UNICODE);

    int id;
    if (reuse_slot >= 0) {
        done_slot_locked(&g_slots[reuse_slot]);
        id = reuse_slot;
    } else {
        id = g_slot_count++;
    }

    init_slot_face(id, face, copy);
    g_slots[id].mem_len = len;
    if (face_name && face_name[0]) {
        snprintf(g_slots[id].face_name, sizeof(g_slots[id].face_name), "%s", face_name);
    }
    SDL_Log("[font_ft] registered memory font slot %d: %s (%d bytes)", id, face_name ? face_name : "?", len);
    SDL_UnlockMutex(g_font_mtx);
    return id;
}

static int select_slot_with_glyph(int preferred_slot, int prefer_sc, int unicode_scalar, FT_UInt* out_glyph_index) {
    int fallback_slot = -1;

    // Fast path: check preferred_slot directly without constructing a fallback array.
    if (preferred_slot >= 0 && preferred_slot < MAX_FONT_SLOTS && g_slots[preferred_slot].active) {
        FT_UInt gi = FT_Get_Char_Index(g_slots[preferred_slot].face, (FT_ULong)unicode_scalar);
        if (gi != 0) {
            *out_glyph_index = gi;
            return preferred_slot;
        }
        fallback_slot = preferred_slot;
    }

    int base_order[4];
    if (preferred_slot == 2 || preferred_slot == 3 || (preferred_slot >= 4 && prefer_sc)) {
        base_order[0] = 2; base_order[1] = 3; base_order[2] = 0; base_order[3] = 1;
    } else {
        base_order[0] = 0; base_order[1] = 1; base_order[2] = 2; base_order[3] = 3;
    }

    for (int b = 0; b < 4; b++) {
        int s = base_order[b];
        if (s == preferred_slot || !g_slots[s].active) continue;
        if (fallback_slot < 0) fallback_slot = s;
        FT_UInt gi = FT_Get_Char_Index(g_slots[s].face, (FT_ULong)unicode_scalar);
        if (gi != 0) {
            *out_glyph_index = gi;
            return s;
        }
    }
    for (int i = 4; i < g_slot_count; i++) {
        if (i == preferred_slot || !g_slots[i].active) continue;
        if (fallback_slot < 0) fallback_slot = i;
        FT_UInt gi = FT_Get_Char_Index(g_slots[i].face, (FT_ULong)unicode_scalar);
        if (gi != 0) {
            *out_glyph_index = gi;
            return i;
        }
    }

    *out_glyph_index = 0;
    return fallback_slot;
}

static int activate_slot_size_locked(FontSlot* fs, int pixel_height) {
    FT_Face face = fs->face;
    if (fs->last_pixel_size == pixel_height && fs->active_size_idx >= 0 &&
        fs->active_size_idx < FONT_SIZE_CACHE_CAP &&
        fs->size_cache[fs->active_size_idx].size != NULL) {
        fs->size_cache[fs->active_size_idx].last_used = ++fs->size_use_counter;
        return 1;
    }

    int hit_idx = -1;
    int empty_idx = -1;
    int lru_idx = 0;
    for (int k = 0; k < FONT_SIZE_CACHE_CAP; k++) {
        if (fs->size_cache[k].size != NULL) {
            if (fs->size_cache[k].pixel_size == pixel_height) {
                hit_idx = k;
                break;
            }
            if (fs->size_cache[k].last_used < fs->size_cache[lru_idx].last_used) {
                lru_idx = k;
            }
        } else if (empty_idx < 0) {
            empty_idx = k;
        }
    }

    if (hit_idx >= 0) {
        FontSizeEntry* entry = &fs->size_cache[hit_idx];
        if (fs->active_size_idx != hit_idx) {
            if (FT_Activate_Size(entry->size) != 0) {
                fs->active_size_idx = -1;
                fs->last_pixel_size = 0;
                return 0;
            }
            fs->active_size_idx = hit_idx;
        }
        entry->last_used = ++fs->size_use_counter;
        fs->last_pixel_size = pixel_height;
        fs->cached_ascent = entry->ascent;
        fs->cached_descent = entry->descent;
        return 1;
    }

    int target_idx = (empty_idx >= 0) ? empty_idx : lru_idx;
    FontSizeEntry* entry = &fs->size_cache[target_idx];
    if (entry->size == NULL) {
        if (FT_New_Size(face, &entry->size) != 0 || entry->size == NULL) {
            entry->size = NULL;
            return 0;
        }
    }
    if (FT_Activate_Size(entry->size) != 0) {
        fs->active_size_idx = -1;
        fs->last_pixel_size = 0;
        return 0;
    }
    if (FT_Set_Pixel_Sizes(face, 0, (FT_UInt)pixel_height) != 0) {
        entry->pixel_size = 0;
        fs->active_size_idx = -1;
        fs->last_pixel_size = 0;
        return 0;
    }

    int asc = (int)((face->size->metrics.ascender + 32) >> 6);
    int desc = (int)((-face->size->metrics.descender + 32) >> 6);
    if (asc < 0) asc = 0;
    if (desc < 0) desc = 0;
    // Normalize inflated CJK hhea metrics (e.g. NotoSansCJK 1160/-288 = 1448/1000 em) to OS/2 typographic
    // ascent/descent (880/-120 = 1000/1000 em, matching GDI MS Gothic 220/256) so bottom strokes are not clipped.
    if (asc + desc > pixel_height && face->units_per_EM > 0) {
        if (fs->has_os2) {
            int typo_asc = (int)(((int64_t)fs->typo_ascender * pixel_height + face->units_per_EM / 2) / face->units_per_EM);
            int typo_desc = fs->typo_descender < 0
                ? (int)(((int64_t)(-fs->typo_descender) * pixel_height + face->units_per_EM / 2) / face->units_per_EM)
                : 0;
            if (typo_asc > 0 && typo_asc + typo_desc <= pixel_height + 1) {
                asc = typo_asc;
                desc = pixel_height - typo_asc;
                if (desc < 0) desc = 0;
            }
        }
        if (asc + desc > pixel_height) {
            int total = asc + desc;
            asc = (asc * pixel_height + total / 2) / total;
            desc = pixel_height - asc;
        }
    }

    entry->pixel_size = pixel_height;
    entry->ascent = asc;
    entry->descent = desc;
    entry->last_used = ++fs->size_use_counter;
    fs->active_size_idx = target_idx;
    fs->last_pixel_size = pixel_height;
    fs->cached_ascent = asc;
    fs->cached_descent = desc;
    return 1;
}

int eushully_font_rasterize(
    int font_id,
    const char* font_face_utf8,
    int pixel_height,
    int weight,
    int unicode_scalar,
    int antialias,
    int* out_width,
    int* out_height,
    int* out_origin_x,
    int* out_origin_y,
    int* out_advance_x,
    int* out_ascent,
    int* out_descent,
    uint8_t* out_cov,
    int out_cov_cap
) {
    (void)font_face_utf8;
    if (!g_font_mtx || pixel_height <= 0 || !out_cov || out_cov_cap <= 0) return 0;

    int aa = (antialias & 1) != 0;
    int prefer_sc = (antialias & 4)
        ? ((antialias & 2) != 0)
        : (__atomic_load_n(&g_prefer_sc, __ATOMIC_ACQUIRE) != 0);

    SDL_LockMutex(g_font_mtx);
    if (!g_ft) {
        SDL_UnlockMutex(g_font_mtx);
        return 0;
    }
    FT_UInt glyph_index = 0;
    int slot_idx = select_slot_with_glyph(font_id, prefer_sc, unicode_scalar, &glyph_index);
    if (slot_idx < 0) {
        SDL_UnlockMutex(g_font_mtx);
        return 0;
    }

    FontSlot* fs = &g_slots[slot_idx];
    FT_Face face = fs->face;

    if (!activate_slot_size_locked(fs, pixel_height)) {
        SDL_UnlockMutex(g_font_mtx);
        return 0;
    }

    int want_embolden = (weight >= 600) && ((face->style_flags & FT_STYLE_FLAG_BOLD) == 0);
    FT_Int32 load_flags = aa
        ? FT_LOAD_TARGET_NORMAL
        : (FT_LOAD_TARGET_MONO | FT_LOAD_MONOCHROME);
    if (!want_embolden) {
        load_flags |= FT_LOAD_RENDER;
    }

    if (FT_Load_Glyph(face, glyph_index, load_flags) != 0) {
        SDL_UnlockMutex(g_font_mtx);
        return 0;
    }

    FT_GlyphSlot slot = face->glyph;
    if (want_embolden) {
        if (slot->format == FT_GLYPH_FORMAT_OUTLINE) {
            // Horizontal-only outline emboldening keeps 16-22px bold CJK strokes sharp without vertical bloom.
            FT_Pos x_strength = FT_MulFix(face->units_per_EM, face->size->metrics.y_scale) / 24;
            if (x_strength < 64) x_strength = 64;
            if (FT_Outline_EmboldenXY(&slot->outline, x_strength, 0) == 0) {
                if (slot->advance.x) {
                    slot->advance.x += x_strength;
                }
                slot->metrics.width += x_strength;
                slot->metrics.horiAdvance += x_strength;
            }
        } else {
            FT_GlyphSlot_Embolden(slot);
        }
        if (FT_Render_Glyph(slot, aa ? FT_RENDER_MODE_NORMAL : FT_RENDER_MODE_MONO) != 0) {
            SDL_UnlockMutex(g_font_mtx);
            return 0;
        }
    }

    FT_Bitmap* bm = &slot->bitmap;
    if (bm->width > (unsigned)INT_MAX || bm->rows > (unsigned)INT_MAX) {
        SDL_UnlockMutex(g_font_mtx);
        return 0;
    }
    if ((uint64_t)bm->width * (uint64_t)bm->rows > (uint64_t)out_cov_cap) {
        if (out_width) *out_width = (int)bm->width;
        if (out_height) *out_height = (int)bm->rows;
        SDL_UnlockMutex(g_font_mtx);
        return -2;
    }
    int w = (int)bm->width;
    int h = (int)bm->rows;
    if (w > 0 && h > 0 && !bm->buffer) {
        SDL_UnlockMutex(g_font_mtx);
        return 0;
    }

    if (w > 0 && h > 0) {
        size_t abs_pitch = bm->pitch >= 0 ? (size_t)bm->pitch : (size_t)(-(int64_t)bm->pitch);
        if (bm->pixel_mode == FT_PIXEL_MODE_MONO) {
            for (int y = 0; y < h; y++) {
                size_t src_y = bm->pitch >= 0 ? (size_t)y : (size_t)(h - 1 - y);
                const uint8_t* row = bm->buffer + src_y * abs_pitch;
                uint8_t* dst = out_cov + (size_t)y * (size_t)w;
                for (int x = 0; x < w; x++) {
                    int bit = (row[x >> 3] >> (7 - (x & 7))) & 1;
                    dst[x] = bit ? 16 : 0;
                }
            }
        } else if (bm->pixel_mode == FT_PIXEL_MODE_GRAY) {
            for (int y = 0; y < h; y++) {
                size_t src_y = bm->pitch >= 0 ? (size_t)y : (size_t)(h - 1 - y);
                const uint8_t* row = bm->buffer + src_y * abs_pitch;
                uint8_t* dst = out_cov + (size_t)y * (size_t)w;
                for (int x = 0; x < w; x++) {
                    dst[x] = (uint8_t)(((unsigned)row[x] * 16u + 127u) / 255u);
                }
            }
        } else {
            memset(out_cov, 0, (size_t)w * (size_t)h);
        }
    }

    *out_width = w;
    *out_height = h;
    *out_origin_x = slot->bitmap_left;
    *out_origin_y = slot->bitmap_top;
    *out_advance_x = (int)((slot->advance.x + 32) >> 6);
    *out_ascent = fs->cached_ascent;
    *out_descent = fs->cached_descent;

    SDL_UnlockMutex(g_font_mtx);
    return 1;
}
