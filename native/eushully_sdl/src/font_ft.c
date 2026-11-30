#include "font_ft.h"

#include <ft2build.h>
#include FT_FREETYPE_H
#include FT_TRUETYPE_TABLES_H

#include <SDL.h>
#include <stdio.h>
#include <stdlib.h>
#include <string.h>

#define MAX_FONT_SLOTS 32

typedef struct {
    FT_Face face;
    uint8_t* mem_copy;
    int active;
    int last_pixel_size;
    int cached_ascent;
    int cached_descent;
    int has_os2;
    int typo_ascender;
    int typo_descender;
} FontSlot;

static FT_Library g_ft = NULL;
static SDL_mutex* g_font_mtx = NULL;
static FontSlot g_slots[MAX_FONT_SLOTS];
// 0 = sans JP, 1 = serif JP, 2 = sans SC, 3 = serif SC, >=4 = game/fallback fonts
static int g_slot_count = 4;

static void init_slot_face(int slot, FT_Face face, uint8_t* mem_copy) {
    FontSlot* fs = &g_slots[slot];
    fs->face = face;
    fs->mem_copy = mem_copy;
    fs->active = 1;
    fs->last_pixel_size = 0;
    fs->cached_ascent = 0;
    fs->cached_descent = 0;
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
        || strstr(name, "WenQuanYi") != NULL;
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

int eushully_font_init(const char* font_dirs_colon) {
    if (g_ft) return 0;
    if (FT_Init_FreeType(&g_ft) != 0) {
        SDL_LogError(SDL_LOG_CATEGORY_APPLICATION, "[font_ft] FT_Init_FreeType failed");
        return -1;
    }
    g_font_mtx = SDL_CreateMutex();
    memset(g_slots, 0, sizeof(g_slots));
    g_slot_count = 4;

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

    // 2. Android & Linux system CJK font fallbacks
    static const char* sys_sans[] = {
        "/system/fonts/NotoSansCJK-Regular.ttc",
        "/system/fonts/NotoSansSC-Regular.otf",
        "/system/fonts/NotoSansJP-Regular.otf",
        "/system/fonts/DroidSansFallback.ttf",
        "/system/fonts/Roboto-Regular.ttf",
        "/usr/share/fonts/opentype/noto/NotoSansCJK-Regular.ttc",
        "/usr/share/fonts/truetype/noto/NotoSansCJK-Regular.ttc",
        "/usr/share/fonts/truetype/wqy/wqy-microhei.ttc",
        "/usr/share/fonts/truetype/wqy/wqy-zenhei.ttc",
        "/usr/share/fonts/truetype/dejavu/DejaVuSans.ttf",
        NULL
    };
    static const char* sys_serif[] = {
        "/system/fonts/NotoSerifCJK-Regular.ttc",
        "/usr/share/fonts/opentype/noto/NotoSerifCJK-Regular.ttc",
        "/usr/share/fonts/truetype/noto/NotoSerifCJK-Regular.ttc",
        "/usr/share/fonts/truetype/dejavu/DejaVuSerif.ttf",
        NULL
    };

    for (int i = 0; sys_sans[i] && !g_slots[0].active; i++)
        try_load_file_into_slot(0, sys_sans[i], 0);
    for (int i = 0; sys_serif[i] && !g_slots[1].active; i++)
        try_load_file_into_slot(1, sys_serif[i], 0);
    for (int i = 0; sys_sans[i] && !g_slots[2].active; i++)
        try_load_file_into_slot(2, sys_sans[i], 1);
    for (int i = 0; sys_serif[i] && !g_slots[3].active; i++)
        try_load_file_into_slot(3, sys_serif[i], 1);

    // Also register system CJK as an extra fallback slot only when slot 0 was NOT already loaded
    if (!g_slots[0].active) {
        for (int i = 0; sys_sans[i] && g_slot_count < MAX_FONT_SLOTS; i++) {
            if (try_load_file_into_slot(g_slot_count, sys_sans[i], 0)) {
                g_slot_count++;
                break;
            }
        }
    }

    if (!g_slots[0].active && g_slots[1].active) {
        g_slots[0] = g_slots[1];
        g_slots[1].active = 0;
    }
    return 0;
}

void eushully_font_shutdown(void) {
    if (g_font_mtx) SDL_LockMutex(g_font_mtx);
    for (int i = 0; i < MAX_FONT_SLOTS; i++) {
        if (g_slots[i].active) {
            if (g_slots[i].face) FT_Done_Face(g_slots[i].face);
            if (g_slots[i].mem_copy) free(g_slots[i].mem_copy);
            memset(&g_slots[i], 0, sizeof(g_slots[i]));
        }
    }
    if (g_ft) {
        FT_Done_FreeType(g_ft);
        g_ft = NULL;
    }
    if (g_font_mtx) {
        SDL_UnlockMutex(g_font_mtx);
        SDL_DestroyMutex(g_font_mtx);
        g_font_mtx = NULL;
    }
}

int eushully_font_register_memory(const char* face_name, const uint8_t* data, int len) {
    if (!g_ft || !data || len <= 0) return -1;
    SDL_LockMutex(g_font_mtx);
    if (g_slot_count >= MAX_FONT_SLOTS) {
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
    int id = g_slot_count++;
    init_slot_face(id, face, copy);
    SDL_Log("[font_ft] registered memory font slot %d: %s (%d bytes)", id, face_name ? face_name : "?", len);
    SDL_UnlockMutex(g_font_mtx);
    return id;
}

static int select_slot_with_glyph(int preferred_slot, int unicode_scalar, FT_UInt* out_glyph_index) {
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
    if (preferred_slot == 2 || preferred_slot == 3) {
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
    (void)weight;
    if (!g_ft || pixel_height <= 0 || !out_cov || out_cov_cap <= 0) return 0;

    SDL_LockMutex(g_font_mtx);
    FT_UInt glyph_index = 0;
    int slot_idx = select_slot_with_glyph(font_id, unicode_scalar, &glyph_index);
    if (slot_idx < 0) {
        SDL_UnlockMutex(g_font_mtx);
        return 0;
    }

    FontSlot* fs = &g_slots[slot_idx];
    FT_Face face = fs->face;

    // Only invoke FT_Set_Pixel_Sizes and recompute vertical metrics when pixel_height changes.
    if (fs->last_pixel_size != pixel_height) {
        if (FT_Set_Pixel_Sizes(face, 0, (FT_UInt)pixel_height) != 0) {
            fs->last_pixel_size = 0;
            SDL_UnlockMutex(g_font_mtx);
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
        fs->last_pixel_size = pixel_height;
        fs->cached_ascent = asc;
        fs->cached_descent = desc;
    }

    FT_Int32 load_flags = antialias
        ? (FT_LOAD_RENDER | FT_LOAD_TARGET_NORMAL)
        : (FT_LOAD_RENDER | FT_LOAD_TARGET_MONO | FT_LOAD_MONOCHROME);

    if (FT_Load_Glyph(face, glyph_index, load_flags) != 0) {
        SDL_UnlockMutex(g_font_mtx);
        return 0;
    }

    FT_GlyphSlot slot = face->glyph;
    FT_Bitmap* bm = &slot->bitmap;
    int w = (int)bm->width;
    int h = (int)bm->rows;
    if (w * h > out_cov_cap) {
        SDL_UnlockMutex(g_font_mtx);
        return 0;
    }

    if (w > 0 && h > 0) {
        if (bm->pixel_mode == FT_PIXEL_MODE_MONO) {
            for (int y = 0; y < h; y++) {
                const uint8_t* row = bm->buffer + y * bm->pitch;
                uint8_t* dst = out_cov + (size_t)y * (size_t)w;
                for (int x = 0; x < w; x++) {
                    int bit = (row[x >> 3] >> (7 - (x & 7))) & 1;
                    dst[x] = bit ? 16 : 0;
                }
            }
        } else if (bm->pixel_mode == FT_PIXEL_MODE_GRAY) {
            for (int y = 0; y < h; y++) {
                const uint8_t* row = bm->buffer + y * bm->pitch;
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
