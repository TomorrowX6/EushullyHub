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
} FontSlot;

static FT_Library g_ft = NULL;
static SDL_mutex* g_font_mtx = NULL;
static FontSlot g_slots[MAX_FONT_SLOTS];
// 0 = sans JP, 1 = serif JP, 2 = sans SC, 3 = serif SC, >=4 = game/fallback fonts
static int g_slot_count = 4;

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
    g_slots[slot].face = face;
    g_slots[slot].mem_copy = NULL;
    g_slots[slot].active = 1;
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
            g_slots[i].face = NULL;
            g_slots[i].mem_copy = NULL;
            g_slots[i].active = 0;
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
    g_slots[id].face = face;
    g_slots[id].mem_copy = copy;
    g_slots[id].active = 1;
    SDL_Log("[font_ft] registered memory font slot %d: %s (%d bytes)", id, face_name ? face_name : "?", len);
    SDL_UnlockMutex(g_font_mtx);
    return id;
}

static FT_Face select_face_with_glyph(int preferred_slot, int unicode_scalar, FT_UInt* out_glyph_index) {
    int order[MAX_FONT_SLOTS];
    int count = 0;

    if (preferred_slot >= 0 && preferred_slot < MAX_FONT_SLOTS && g_slots[preferred_slot].active)
        order[count++] = preferred_slot;
    int base_order[4];
    if (preferred_slot == 2 || preferred_slot == 3) {
        base_order[0] = 2; base_order[1] = 3; base_order[2] = 0; base_order[3] = 1;
    } else {
        base_order[0] = 0; base_order[1] = 1; base_order[2] = 2; base_order[3] = 3;
    }
    for (int b = 0; b < 4; b++) {
        int s = base_order[b];
        if (s != preferred_slot && g_slots[s].active)
            order[count++] = s;
    }
    for (int i = 4; i < g_slot_count; i++) {
        if (i != preferred_slot && g_slots[i].active)
            order[count++] = i;
    }

    for (int i = 0; i < count; i++) {
        FT_Face f = g_slots[order[i]].face;
        FT_UInt gi = FT_Get_Char_Index(f, (FT_ULong)unicode_scalar);
        if (gi != 0) {
            *out_glyph_index = gi;
            return f;
        }
    }
    if (count > 0) {
        *out_glyph_index = 0;
        return g_slots[order[0]].face;
    }
    *out_glyph_index = 0;
    return NULL;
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
    FT_Face face = select_face_with_glyph(font_id, unicode_scalar, &glyph_index);
    if (!face) {
        SDL_UnlockMutex(g_font_mtx);
        return 0;
    }

    if (FT_Set_Pixel_Sizes(face, 0, (FT_UInt)pixel_height) != 0) {
        SDL_UnlockMutex(g_font_mtx);
        return 0;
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

    if (bm->pixel_mode == FT_PIXEL_MODE_MONO) {
        for (int y = 0; y < h; y++) {
            const uint8_t* row = bm->buffer + y * bm->pitch;
            for (int x = 0; x < w; x++) {
                int bit = (row[x >> 3] >> (7 - (x & 7))) & 1;
                out_cov[y * w + x] = bit ? 16 : 0;
            }
        }
    } else if (bm->pixel_mode == FT_PIXEL_MODE_GRAY) {
        for (int y = 0; y < h; y++) {
            const uint8_t* row = bm->buffer + y * bm->pitch;
            for (int x = 0; x < w; x++) {
                uint8_t v = row[x];
                out_cov[y * w + x] = (uint8_t)((v * 16 + 127) / 255);
            }
        }
    } else {
        memset(out_cov, 0, (size_t)(w * h));
    }

    int asc = (int)((face->size->metrics.ascender + 32) >> 6);
    int desc = (int)((-face->size->metrics.descender + 32) >> 6);
    if (asc < 0) asc = 0;
    if (desc < 0) desc = 0;
    // Normalize inflated CJK hhea metrics (e.g. NotoSansCJK 1160/-288 = 1448/1000 em) to OS/2 typographic
    // ascent/descent (880/-120 = 1000/1000 em, matching GDI MS Gothic 220/256) so bottom strokes are not clipped.
    if (asc + desc > pixel_height && face->units_per_EM > 0) {
        const TT_OS2* os2 = (const TT_OS2*)FT_Get_Sfnt_Table(face, FT_SFNT_OS2);
        if (os2 && os2->sTypoAscender > 0) {
            int typo_asc = (int)(((int64_t)os2->sTypoAscender * pixel_height + face->units_per_EM / 2) / face->units_per_EM);
            int typo_desc = os2->sTypoDescender < 0
                ? (int)(((int64_t)(-os2->sTypoDescender) * pixel_height + face->units_per_EM / 2) / face->units_per_EM)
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

    *out_width = w;
    *out_height = h;
    *out_origin_x = slot->bitmap_left;
    *out_origin_y = slot->bitmap_top;
    *out_advance_x = (int)((slot->advance.x + 32) >> 6);
    *out_ascent = asc;
    *out_descent = desc;

    SDL_UnlockMutex(g_font_mtx);
    return 1;
}
