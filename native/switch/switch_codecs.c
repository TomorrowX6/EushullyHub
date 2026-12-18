#include "switch_raster.h"

#include <limits.h>
#include <stdlib.h>
#include <string.h>

#if defined(__ARM_NEON) && !defined(SWITCH_RASTER_FORCE_SCALAR)
#include <arm_neon.h>
#define CODECS_USE_NEON 1
#else
#define CODECS_USE_NEON 0
#endif

#ifdef EUSHULLY_HAVE_LIBPNG
#include <png.h>
#include <setjmp.h>
#endif

// ---- CRC32 (MSB 0x04c11db7 + Reflected 0xedb88320) ----

static uint32_t s_crc_msb_table[256];
static uint32_t s_crc_ref_table[256];
static int s_crc_tables_init = 0;

static void init_crc_tables(void)
{
    if (s_crc_tables_init)
        return;
    for (uint32_t i = 0; i < 256u; i++) {
        uint32_t cm = i << 24;
        uint32_t cr = i;
        for (int b = 0; b < 8; b++) {
            cm = (cm & 0x80000000u) ? ((cm << 1) ^ 0x04c11db7u) : (cm << 1);
            cr = (cr & 1u) ? ((cr >> 1) ^ 0xedb88320u) : (cr >> 1);
        }
        s_crc_msb_table[i] = cm;
        s_crc_ref_table[i] = cr;
    }
    s_crc_tables_init = 1;
}

static uint32_t crc32_msb_bytes(const uint8_t *data, int len)
{
    init_crc_tables();
    uint32_t crc = 0xffffffffu;
    for (int i = 0; i < len; i++)
        crc = (crc << 8) ^ s_crc_msb_table[(uint8_t)(crc >> 24) ^ data[i]];
    return ~crc;
}

static uint32_t crc32_ref_bytes(const uint8_t *data, int len)
{
    init_crc_tables();
    uint32_t crc = 0xffffffffu;
    for (int i = 0; i < len; i++)
        crc = (crc >> 8) ^ s_crc_ref_table[(uint8_t)(crc ^ data[i])];
    return ~crc;
}

// ---- Buffer Operations ----

static void fill_u32_buffer(uint8_t *dst, int byte_len, uint32_t packed)
{
    if (!dst || byte_len <= 0) return;
    if (packed == 0u) {
        memset(dst, 0, (size_t)byte_len);
        return;
    }
    int count = byte_len >> 2;
    uint32_t *words = (uint32_t *)dst;
    int i = 0;
#if CODECS_USE_NEON
    uint32x4_t vp = vdupq_n_u32(packed);
    for (; i + 4 <= count; i += 4)
        vst1q_u32(words + i, vp);
#endif
    for (; i < count; i++)
        words[i] = packed;
}

static void set_alpha_opaque_buffer(uint8_t *dst, int byte_len)
{
    if (!dst || byte_len < 4) return;
    int count = byte_len >> 2;
    uint32_t *words = (uint32_t *)dst;
    int i = 0;
#if CODECS_USE_NEON
    uint32x4_t va = vdupq_n_u32(0xff000000u);
    for (; i + 4 <= count; i += 4)
        vst1q_u32(words + i, vorrq_u32(vld1q_u32(words + i), va));
#endif
    for (; i < count; i++)
        words[i] |= 0xff000000u;
}

static int32_t has_non_opaque_alpha_buffer(const uint8_t *src, int byte_len)
{
    if (!src || byte_len < 4) return 0;
    int count = byte_len >> 2;
    const uint32_t *words = (const uint32_t *)src;
    int i = 0;
#if CODECS_USE_NEON
    uint32x4_t vmask = vdupq_n_u32(0xff000000u);
    for (; i + 4 <= count; i += 4) {
        uint32x4_t w = vandq_u32(vld1q_u32(words + i), vmask);
        uint32x4_t eq = vceqq_u32(w, vmask);
        if (vminvq_u32(eq) == 0u)
            return 1;
    }
#endif
    for (; i < count; i++) {
        if ((words[i] & 0xff000000u) != 0xff000000u)
            return 1;
    }
    return 0;
}

static void mosaic_rgba_buffer(uint8_t *pixels, int width, int height, int dot)
{
    if (!pixels || width <= 0 || height <= 0 || dot <= 1) return;
    size_t stride = (size_t)width * 4u;
    for (int y = 0; y < height; y++) {
        uint8_t *row_bytes = pixels + (size_t)y * stride;
        if (y % dot != 0) {
            memcpy(row_bytes, pixels + (size_t)(y - (y % dot)) * stride, stride);
            continue;
        }
        uint32_t *row = (uint32_t *)row_bytes;
        for (int x = 0; x < width; x += dot) {
            uint32_t sample = row[x];
            int end = x + dot;
            if (end > width) end = width;
            for (int k = x + 1; k < end; k++)
                row[k] = sample;
        }
    }
}

static int32_t reveal_rects_rgba_buffer(
    uint8_t *dst, const uint8_t *src, int32_t byte_len,
    int32_t width, int32_t height, int32_t rect_count, const int32_t *rects)
{
    if (!dst || !src || width <= 0 || height <= 0 || rect_count < 0 || byte_len < 4)
        return 0;
    if ((uint64_t)(uint32_t)width * (uint64_t)(uint32_t)height > ((uint64_t)(uint32_t)byte_len >> 2))
        return 0;
    if (rect_count == 0)
        return 1;
    if (!rects)
        return 0;
    if (dst == src)
        return 1;

    size_t stride = (size_t)width * 4u;
    for (int32_t i = 0; i < rect_count; i++) {
        size_t base = (size_t)i * 4u;
        int32_t l = rects[base + 0u];
        int32_t t = rects[base + 1u];
        int32_t r = rects[base + 2u];
        int32_t b = rects[base + 3u];
        if (l < 0) l = 0;
        if (r > width) r = width;
        if (t < 0) t = 0;
        if (b > height) b = height;
        if (l >= r || t >= b) continue;
        if (l == 0 && r == width) {
            size_t off = (size_t)t * stride;
            memcpy(dst + off, src + off, (size_t)(b - t) * stride);
        } else {
            size_t x_off = (size_t)l * 4u;
            size_t copy_bytes = (size_t)(r - l) * 4u;
            for (int32_t y = t; y < b; y++) {
                size_t off = (size_t)y * stride + x_off;
                memcpy(dst + off, src + off, copy_bytes);
            }
        }
    }
    return 1;
}

int32_t switch_accel_buffer_op(const SwitchBufferOpArgs *args)
{
    if (!args) return 0;
    switch (args->op) {
    case SWITCH_BUF_FILL_U32:
        fill_u32_buffer(args->dst, args->byte_len, (uint32_t)args->arg0);
        return 0;
    case SWITCH_BUF_BAKE_COLORKEY:
        switch_raster_bake_colorkey(args->dst, args->byte_len, args->arg64);
        return 0;
    case SWITCH_BUF_SET_ALPHA_OPAQUE:
        set_alpha_opaque_buffer(args->dst, args->byte_len);
        return 0;
    case SWITCH_BUF_BLEND_TRANSITION:
        switch_raster_blend_transition(args->dst, args->src, args->byte_len, args->arg0);
        return 0;
    case SWITCH_BUF_HAS_NON_OPAQUE_ALPHA:
        return has_non_opaque_alpha_buffer(args->src ? args->src : args->dst, args->byte_len);
    case SWITCH_BUF_MOSAIC:
        mosaic_rgba_buffer(args->dst, args->arg0, args->arg1, args->arg2);
        return 0;
    case SWITCH_BUF_CRC32_MSB:
        if (!args->src || args->byte_len < 0) return 0;
        return (int32_t)crc32_msb_bytes(args->src, args->byte_len);
    case SWITCH_BUF_CRC32_REFLECTED:
        if (!args->src || args->byte_len < 0) return 0;
        return (int32_t)crc32_ref_bytes(args->src, args->byte_len);
    case SWITCH_BUF_REVEAL_RECTS:
        return reveal_rects_rgba_buffer(
            args->dst, args->src, args->byte_len,
            args->arg0, args->arg1, args->arg2,
            (const int32_t *)(uintptr_t)(uint64_t)args->arg64);
    default:
        return 0;
    }
}

// ---- Glyph Mask Compositor (matches AgeGlyphMaskCompositor.cs bit-for-bit) ----

static inline void blend_text_pixel_u8(uint8_t *restrict p, uint8_t r, uint8_t g, uint8_t b, uint8_t a)
{
    uint8_t da = p[3];
    if (a == 255u || da == 0u) {
        p[0] = r;
        p[1] = g;
        p[2] = b;
        p[3] = a;
        return;
    }
    uint32_t inv = 255u - (uint32_t)a;
    uint32_t rr = (uint32_t)p[0] * inv + (uint32_t)r * (uint32_t)a;
    uint32_t gg = (uint32_t)p[1] * inv + (uint32_t)g * (uint32_t)a;
    uint32_t bb = (uint32_t)p[2] * inv + (uint32_t)b * (uint32_t)a;
    p[0] = (uint8_t)((rr + 1u + (rr >> 8)) >> 8);
    p[1] = (uint8_t)((gg + 1u + (gg >> 8)) >> 8);
    p[2] = (uint8_t)((bb + 1u + (bb >> 8)) >> 8);
    p[3] = da > a ? da : a;
}

static int draw_single_glyph_mask(
    uint8_t *restrict dst, int dst_w, int dst_h,
    const uint8_t *restrict cov, int mask_w, int mask_h, int mask_stride,
    int origin_x, int origin_y,
    int baseline_x, int baseline_y,
    int64_t rgb, int monochrome, int shift, int alpha_mode)
{
    int left = baseline_x + origin_x;
    int top = baseline_y - origin_y;
    int64_t r0 = -(int64_t)top; if (r0 < 0) r0 = 0;
    int64_t r1 = (int64_t)dst_h - (int64_t)top; if (r1 > mask_h) r1 = mask_h;
    int64_t c0 = -(int64_t)left; if (c0 < 0) c0 = 0;
    int64_t c1 = (int64_t)dst_w - (int64_t)left; if (c1 > mask_w) c1 = mask_w;
    if (r0 >= r1 || c0 >= c1) return 0;

    int row_start = (int)r0, row_end = (int)r1;
    int col_start = (int)c0, col_end = (int)c1;
    uint8_t red = (uint8_t)((rgb >> 16) & 0xff);
    uint8_t green = (uint8_t)((rgb >> 8) & 0xff);
    uint8_t blue = (uint8_t)(rgb & 0xff);
    int changed = 0;

    if (monochrome) {
        uint32_t packed = (uint32_t)red | ((uint32_t)green << 8) | ((uint32_t)blue << 16) | 0xff000000u;
        for (int row = row_start; row < row_end; row++) {
            const uint8_t *srow = cov + (size_t)row * (size_t)mask_stride;
            uint32_t *drow = (uint32_t *)(dst + ((size_t)(top + row) * (size_t)dst_w + (size_t)left) * 4u);
            for (int col = col_start; col < col_end; col++) {
                if ((srow[col] >> shift) == 0) continue;
                drow[col] = packed;
                changed = 1;
            }
        }
        return changed;
    }

    static const uint8_t alpha16[17] = {
        0, 15, 31, 47, 63, 79, 95, 111, 127, 143, 159, 175, 191, 207, 223, 239, 255
    };
    static const uint8_t alpha17[17] = {
        0, 15, 30, 45, 60, 75, 90, 105, 120, 135, 150, 165, 180, 195, 210, 225, 240
    };
    const uint8_t *atable = alpha_mode ? alpha17 : alpha16;
    int divisor = alpha_mode ? 17 : 16;

    for (int row = row_start; row < row_end; row++) {
        const uint8_t *srow = cov + (size_t)row * (size_t)mask_stride;
        uint8_t *drow = dst + ((size_t)(top + row) * (size_t)dst_w + (size_t)left) * 4u;
        for (int col = col_start; col < col_end; col++) {
            int level = srow[col] >> shift;
            if (level == 0) continue;
            uint8_t alpha = (unsigned)level < 17u ? atable[level] : (uint8_t)(level * 255 / divisor);
            blend_text_pixel_u8(drow + (size_t)col * 4u, red, green, blue, alpha);
            changed = 1;
        }
    }
    return changed;
}

int32_t switch_accel_draw_glyph(const SwitchGlyphArgs *args)
{
    if (!args || !args->dst || !args->coverage || args->dst_w <= 0 || args->dst_h <= 0 ||
        args->mask_w <= 0 || args->mask_h <= 0 || args->mask_stride <= 0)
        return 0;

    int changed = 0;
    if (args->offsets_xy && args->offset_count > 0) {
        for (int i = 0; i < args->offset_count; i++) {
            int ox = args->offsets_xy[i * 2];
            int oy = args->offsets_xy[i * 2 + 1];
            changed |= draw_single_glyph_mask(
                args->dst, args->dst_w, args->dst_h,
                args->coverage, args->mask_w, args->mask_h, args->mask_stride,
                args->origin_x, args->origin_y,
                args->baseline_x + ox, args->baseline_y + oy,
                args->effect_rgb, args->monochrome, 0, args->coverage_alpha_mode);
        }
    }
    if (args->draw_main) {
        changed |= draw_single_glyph_mask(
            args->dst, args->dst_w, args->dst_h,
            args->coverage, args->mask_w, args->mask_h, args->mask_stride,
            args->origin_x, args->origin_y,
            args->baseline_x, args->baseline_y,
            args->text_rgb, args->monochrome, args->coverage_shift, args->coverage_alpha_mode);
    }
    return changed ? 1 : 0;
}

// ---- Eushully 4 KiB Ring LZSS Decoder (matches LzssDecoder.DecodeInto bit-for-bit) ----

int32_t switch_accel_lzss_decode(const SwitchLzssArgs *args)
{
    if (!args || !args->dst || args->expected_size < 0 || args->src_len < 0)
        return -1;
    if (args->expected_size == 0)
        return 0;
    if (!args->src)
        return -1;

    uint8_t frame[0x1000];
    memset(frame, 0, sizeof(frame));
    const uint8_t *restrict src = args->src;
    uint8_t *restrict dst = args->dst;
    int src_len = args->src_len;
    int expected = args->expected_size;
    int frame_pos = 0xfee;
    int input = 0;
    int output = 0;

    int safe_src_end = src_len - 17;
    int safe_dst_end = expected - 144;
    while (output <= safe_dst_end && input <= safe_src_end) {
        unsigned control = src[input++];
        for (int bit = 0; bit < 8; bit++, control >>= 1) {
            if (control & 1u) {
                uint8_t v = src[input++];
                dst[output++] = v;
                frame[frame_pos] = v;
                frame_pos = (frame_pos + 1) & 0xfff;
            } else {
                unsigned lo = src[input++];
                unsigned hi = src[input++];
                int read_pos = (int)(((hi & 0xf0u) << 4) | lo);
                int length = 3 + (int)(hi & 0x0fu);
                for (int j = 0; j < length; j++) {
                    uint8_t v = frame[read_pos & 0xfff];
                    read_pos++;
                    dst[output++] = v;
                    frame[frame_pos] = v;
                    frame_pos = (frame_pos + 1) & 0xfff;
                }
            }
        }
    }

    while (output < expected) {
        if (input >= src_len) return -1;
        unsigned control = src[input++];
        for (unsigned bit = 1u; bit <= 0x80u && output < expected; bit <<= 1) {
            if (control & bit) {
                if (input >= src_len) return -2;
                uint8_t v = src[input++];
                dst[output++] = v;
                frame[frame_pos] = v;
                frame_pos = (frame_pos + 1) & 0xfff;
            } else {
                if (input > src_len - 2) return -3;
                unsigned lo = src[input++];
                unsigned hi = src[input++];
                int read_pos = (int)(((hi & 0xf0u) << 4) | lo);
                int length = 3 + (int)(hi & 0x0fu);
                int remaining = expected - output;
                if (length > remaining) length = remaining;
                for (int j = 0; j < length; j++) {
                    uint8_t v = frame[read_pos & 0xfff];
                    read_pos++;
                    dst[output++] = v;
                    frame[frame_pos] = v;
                    frame_pos = (frame_pos + 1) & 0xfff;
                }
            }
        }
    }
    return 0;
}

// ---- AGF & BMP Pixel Unpacker (ARM64 NEON for 24bpp/32bpp) ----

void switch_accel_agf_convert(const SwitchAgfConvertArgs *args)
{
    if (!args || !args->src || !args->dst || args->width <= 0 || args->height <= 0 || args->src_stride <= 0)
        return;

    const uint8_t *restrict src = args->src;
    const uint8_t *restrict alpha = args->alpha;
    const uint32_t *restrict pal = args->palette;
    uint8_t *restrict dst = args->dst;
    int width = args->width;
    int height = args->height;
    int stride = args->src_stride;
    int has_alpha = args->has_alpha && alpha != NULL;
    int top_down = args->top_down;

    if (args->bpp == 24) {
        for (int y = 0; y < height; y++) {
            int sy = top_down ? y : (height - 1 - y);
            const uint8_t *srow = src + (size_t)sy * (size_t)stride;
            uint8_t *drow = dst + (size_t)y * (size_t)width * 4u;
            int x = 0;
            if (!has_alpha) {
#if CODECS_USE_NEON
                uint8x8_t v255 = vdup_n_u8(255);
                for (; x + 8 <= width; x += 8) {
                    uint8x8x3_t bgr = vld3_u8(srow + (size_t)x * 3u);
                    uint8x8x4_t rgba;
                    rgba.val[0] = bgr.val[2];
                    rgba.val[1] = bgr.val[1];
                    rgba.val[2] = bgr.val[0];
                    rgba.val[3] = v255;
                    vst4_u8(drow + (size_t)x * 4u, rgba);
                }
#endif
                for (; x < width; x++) {
                    const uint8_t *sp = srow + (size_t)x * 3u;
                    uint8_t *dp = drow + (size_t)x * 4u;
                    dp[0] = sp[2]; dp[1] = sp[1]; dp[2] = sp[0]; dp[3] = 255u;
                }
            } else {
                const uint8_t *arow = alpha + (size_t)y * (size_t)width;
#if CODECS_USE_NEON
                for (; x + 8 <= width; x += 8) {
                    uint8x8x3_t bgr = vld3_u8(srow + (size_t)x * 3u);
                    uint8x8x4_t rgba;
                    rgba.val[0] = bgr.val[2];
                    rgba.val[1] = bgr.val[1];
                    rgba.val[2] = bgr.val[0];
                    rgba.val[3] = vld1_u8(arow + x);
                    vst4_u8(drow + (size_t)x * 4u, rgba);
                }
#endif
                for (; x < width; x++) {
                    const uint8_t *sp = srow + (size_t)x * 3u;
                    uint8_t *dp = drow + (size_t)x * 4u;
                    dp[0] = sp[2]; dp[1] = sp[1]; dp[2] = sp[0]; dp[3] = arow[x];
                }
            }
        }
        return;
    }

    if (args->bpp == 32) {
        int use_src_a = args->use_src_alpha && !has_alpha;
        for (int y = 0; y < height; y++) {
            int sy = top_down ? y : (height - 1 - y);
            const uint8_t *srow = src + (size_t)sy * (size_t)stride;
            uint8_t *drow = dst + (size_t)y * (size_t)width * 4u;
            int x = 0;
            if (has_alpha) {
                const uint8_t *arow = alpha + (size_t)y * (size_t)width;
#if CODECS_USE_NEON
                for (; x + 8 <= width; x += 8) {
                    uint8x8x4_t bgra = vld4_u8(srow + (size_t)x * 4u);
                    uint8x8x4_t rgba;
                    rgba.val[0] = bgra.val[2];
                    rgba.val[1] = bgra.val[1];
                    rgba.val[2] = bgra.val[0];
                    rgba.val[3] = vld1_u8(arow + x);
                    vst4_u8(drow + (size_t)x * 4u, rgba);
                }
#endif
                for (; x < width; x++) {
                    const uint8_t *sp = srow + (size_t)x * 4u;
                    uint8_t *dp = drow + (size_t)x * 4u;
                    dp[0] = sp[2]; dp[1] = sp[1]; dp[2] = sp[0]; dp[3] = arow[x];
                }
            } else if (use_src_a) {
#if CODECS_USE_NEON
                for (; x + 8 <= width; x += 8) {
                    uint8x8x4_t bgra = vld4_u8(srow + (size_t)x * 4u);
                    uint8x8x4_t rgba;
                    rgba.val[0] = bgra.val[2];
                    rgba.val[1] = bgra.val[1];
                    rgba.val[2] = bgra.val[0];
                    rgba.val[3] = bgra.val[3];
                    vst4_u8(drow + (size_t)x * 4u, rgba);
                }
#endif
                for (; x < width; x++) {
                    const uint8_t *sp = srow + (size_t)x * 4u;
                    uint8_t *dp = drow + (size_t)x * 4u;
                    dp[0] = sp[2]; dp[1] = sp[1]; dp[2] = sp[0]; dp[3] = sp[3];
                }
            } else {
#if CODECS_USE_NEON
                uint8x8_t v255 = vdup_n_u8(255);
                for (; x + 8 <= width; x += 8) {
                    uint8x8x4_t bgra = vld4_u8(srow + (size_t)x * 4u);
                    uint8x8x4_t rgba;
                    rgba.val[0] = bgra.val[2];
                    rgba.val[1] = bgra.val[1];
                    rgba.val[2] = bgra.val[0];
                    rgba.val[3] = v255;
                    vst4_u8(drow + (size_t)x * 4u, rgba);
                }
#endif
                for (; x < width; x++) {
                    const uint8_t *sp = srow + (size_t)x * 4u;
                    uint8_t *dp = drow + (size_t)x * 4u;
                    dp[0] = sp[2]; dp[1] = sp[1]; dp[2] = sp[0]; dp[3] = 255u;
                }
            }
        }
        return;
    }

    if (args->bpp == 8 && pal) {
        for (int y = 0; y < height; y++) {
            int sy = top_down ? y : (height - 1 - y);
            const uint8_t *srow = src + (size_t)sy * (size_t)stride;
            uint32_t *drow = (uint32_t *)(dst + (size_t)y * (size_t)width * 4u);
            if (!has_alpha) {
                for (int x = 0; x < width; x++)
                    drow[x] = pal[srow[x]];
            } else {
                const uint8_t *arow = alpha + (size_t)y * (size_t)width;
                for (int x = 0; x < width; x++)
                    drow[x] = (pal[srow[x]] & 0x00ffffffu) | ((uint32_t)arow[x] << 24);
            }
        }
        return;
    }

    if (args->bpp == 4 && pal) {
        for (int y = 0; y < height; y++) {
            int sy = top_down ? y : (height - 1 - y);
            const uint8_t *srow = src + (size_t)sy * (size_t)stride;
            uint32_t *drow = (uint32_t *)(dst + (size_t)y * (size_t)width * 4u);
            if (!has_alpha) {
                for (int x = 0; x < width; x++) {
                    int idx = (srow[x >> 1] >> ((x & 1) == 0 ? 4 : 0)) & 0x0f;
                    drow[x] = pal[idx];
                }
            } else {
                const uint8_t *arow = alpha + (size_t)y * (size_t)width;
                for (int x = 0; x < width; x++) {
                    int idx = (srow[x >> 1] >> ((x & 1) == 0 ? 4 : 0)) & 0x0f;
                    drow[x] = (pal[idx] & 0x00ffffffu) | ((uint32_t)arow[x] << 24);
                }
            }
        }
    }
}

// ---- Native libpng PNG Decoder (zero-copy memory read into RGBA8) ----

#ifdef EUSHULLY_HAVE_LIBPNG
typedef struct {
    const uint8_t *data;
    size_t len;
    size_t pos;
} PngMemReader;

static void png_mem_read_cb(png_structp png_ptr, png_bytep out, png_size_t count)
{
    PngMemReader *r = (PngMemReader *)png_get_io_ptr(png_ptr);
    if (!r || count > r->len - r->pos) {
        png_error(png_ptr, "PNG truncated");
        return;
    }
    memcpy(out, r->data + r->pos, count);
    r->pos += count;
}

static void png_silent_error(png_structp png_ptr, png_const_charp msg)
{
    (void)msg;
    png_longjmp(png_ptr, 1);
}

static void png_silent_warn(png_structp png_ptr, png_const_charp msg)
{
    (void)png_ptr;
    (void)msg;
}

int32_t switch_accel_png_decode(SwitchPngDecodeArgs *args)
{
    if (!args || !args->png_bytes || args->png_len < 8)
        return -1;
    if (png_sig_cmp(args->png_bytes, 0, 8) != 0)
        return -1;

    png_structp png = png_create_read_struct(PNG_LIBPNG_VER_STRING, NULL, png_silent_error, png_silent_warn);
    if (!png) return -2;
    png_infop info = png_create_info_struct(png);
    if (!info) {
        png_destroy_read_struct(&png, NULL, NULL);
        return -2;
    }

    png_bytep *volatile rows = NULL;
    if (setjmp(png_jmpbuf(png))) {
        free((void *)rows);
        png_destroy_read_struct(&png, &info, NULL);
        return -1;
    }

    // Strict CRC checking on all critical & ancillary chunks, matching PngDecoder.cs.
    png_set_crc_action(png, PNG_CRC_ERROR_QUIT, PNG_CRC_ERROR_QUIT);

    PngMemReader reader = {args->png_bytes, (size_t)args->png_len, 0};
    png_set_read_fn(png, &reader, png_mem_read_cb);
    png_read_info(png, info);

    png_uint_32 w = 0, h = 0;
    int bit_depth = 0, color_type = 0, interlace = 0;
    png_get_IHDR(png, info, &w, &h, &bit_depth, &color_type, &interlace, NULL, NULL);
    if (w == 0 || h == 0 || w > 16384u || h > 16384u) {
        png_destroy_read_struct(&png, &info, NULL);
        return -1;
    }
    uint64_t needed = (uint64_t)w * (uint64_t)h * 4ULL;
    if (needed > (uint64_t)INT_MAX) {
        png_destroy_read_struct(&png, &info, NULL);
        return -1;
    }
    args->out_w = (int32_t)w;
    args->out_h = (int32_t)h;

    if (args->probe_only) {
        png_destroy_read_struct(&png, &info, NULL);
        return 0;
    }
    if (!args->out_rgba || args->out_cap <= 0 || (uint64_t)args->out_cap < needed) {
        png_destroy_read_struct(&png, &info, NULL);
        return -2;
    }

    int has_trns = png_get_valid(png, info, PNG_INFO_tRNS) != 0;
    if (bit_depth == 16)
        png_set_strip_16(png);
    if (color_type == PNG_COLOR_TYPE_PALETTE)
        png_set_palette_to_rgb(png);
    if (color_type == PNG_COLOR_TYPE_GRAY && bit_depth < 8)
        png_set_expand_gray_1_2_4_to_8(png);
    if (has_trns)
        png_set_tRNS_to_alpha(png);
    if (color_type == PNG_COLOR_TYPE_GRAY || color_type == PNG_COLOR_TYPE_GRAY_ALPHA)
        png_set_gray_to_rgb(png);
    if (!has_trns && (color_type == PNG_COLOR_TYPE_RGB || color_type == PNG_COLOR_TYPE_GRAY || color_type == PNG_COLOR_TYPE_PALETTE))
        png_set_filler(png, 0xff, PNG_FILLER_AFTER);
    png_read_update_info(png, info);

    size_t row_bytes = (size_t)w * 4u;
    if (png_get_rowbytes(png, info) != row_bytes) {
        png_destroy_read_struct(&png, &info, NULL);
        return -2;
    }

    png_bytep *row_ptrs = (png_bytep *)malloc((size_t)h * sizeof(png_bytep));
    if (!row_ptrs) {
        png_destroy_read_struct(&png, &info, NULL);
        return -2;
    }
    for (png_uint_32 y = 0; y < h; y++)
        row_ptrs[y] = args->out_rgba + (size_t)y * row_bytes;
    rows = row_ptrs;
    png_read_image(png, row_ptrs);
    png_read_end(png, NULL);

    free((void *)rows);
    png_destroy_read_struct(&png, &info, NULL);
    return 0;
}
#else
int32_t switch_accel_png_decode(SwitchPngDecodeArgs *args)
{
    (void)args;
    return -2; // Fallback to managed PngDecoder when libpng is unavailable.
}
#endif

// ---- RgbaSurfaceOps & MovieMaskSurface Kernels ----

static inline uint8_t div255_127(uint32_t x)
{
    uint32_t t = x + 128u;
    return (uint8_t)((t + (t >> 8)) >> 8);
}

#if CODECS_USE_NEON
static inline uint8x8_t codecs_neon_div255_u16(uint16x8_t x)
{
    uint16x8_t t = vaddq_u16(x, vdupq_n_u16(128));
    return vshrn_n_u16(vaddq_u16(t, vshrq_n_u16(t, 8)), 8);
}
#endif

static inline int ck_matches(uint8_t r, uint8_t g, uint8_t b, int64_t color_key)
{
    return r == (uint8_t)((color_key >> 16) & 0xff) &&
           g == (uint8_t)((color_key >> 8) & 0xff) &&
           b == (uint8_t)(color_key & 0xff);
}

static inline int surf_ceil_f(float edge)
{
    int tr = (int)edge;
    return ((float)tr == edge) ? tr : (tr + 1);
}

static inline uint8_t surf_avg_byte(float sum, float total)
{
    float half = (sum / total) + 0.5f;
    int v = (int)half;
    if (v < 0) return 0u;
    if (v > 255) return 255u;
    return (uint8_t)v;
}

static int32_t surf_fill_rect(const SwitchSurfaceOpArgs *a)
{
    if (!a->dst || a->dst_w <= 0 || a->dst_h <= 0 || a->dw <= 0 || a->dh <= 0)
        return 0;
    int64_t left = a->dx > 0 ? a->dx : 0;
    int64_t top = a->dy > 0 ? a->dy : 0;
    int64_t right = (int64_t)a->dx + (int64_t)a->dw;
    int64_t bottom = (int64_t)a->dy + (int64_t)a->dh;
    if (right > a->dst_w) right = a->dst_w;
    if (bottom > a->dst_h) bottom = a->dst_h;
    if (right <= left || bottom <= top) return 0;

    int fill_w = (int)(right - left);
    uint8_t r = (uint8_t)((a->color >> 16) & 0xff);
    uint8_t g = (uint8_t)((a->color >> 8) & 0xff);
    uint8_t b = (uint8_t)(a->color & 0xff);
    uint8_t al = (uint8_t)(a->alpha & 0xff);
    uint32_t packed = (uint32_t)r | ((uint32_t)g << 8) | ((uint32_t)b << 16) | ((uint32_t)al << 24);
#if CODECS_USE_NEON
    uint32x4_t vp = vdupq_n_u32(packed);
#endif
    for (int row = (int)top; row < (int)bottom; row++) {
        uint32_t *drow = (uint32_t *)(a->dst + ((size_t)row * (size_t)a->dst_w + (size_t)left) * 4u);
        int x = 0;
#if CODECS_USE_NEON
        for (; x + 4 <= fill_w; x += 4)
            vst1q_u32(drow + x, vp);
#endif
        for (; x < fill_w; x++)
            drow[x] = packed;
    }
    return 1;
}

static int32_t surf_blit_alpha_key(const SwitchSurfaceOpArgs *a)
{
    if (!a->dst || !a->src || a->dst_w <= 0 || a->dst_h <= 0 || a->src_w <= 0 || a->src_h <= 0 ||
        a->sw <= 0 || a->sh <= 0)
        return 0;
    int64_t sx = a->sx, sy = a->sy, dx = a->dx, dy = a->dy, w = a->sw, h = a->sh;
    if (sx < 0) { int64_t n = -sx; sx = 0; dx += n; w -= n; }
    if (sy < 0) { int64_t n = -sy; sy = 0; dy += n; h -= n; }
    if (dx < 0) { int64_t n = -dx; dx = 0; sx += n; w -= n; }
    if (dy < 0) { int64_t n = -dy; dy = 0; sy += n; h -= n; }
    if (w > a->src_w - sx) w = a->src_w - sx;
    if (h > a->src_h - sy) h = a->src_h - sy;
    if (w > a->dst_w - dx) w = a->dst_w - dx;
    if (h > a->dst_h - dy) h = a->dst_h - dy;
    if (w <= 0 || h <= 0) return 0;

    int cw = (int)w, ch = (int)h;
    int has_key = (a->color >= 0);
    int same_buf = (a->dst == a->src);

    if (!has_key) {
#if CODECS_USE_NEON
        const uint8x8_t v255 = vdup_n_u8(255);
#endif
        for (int row = 0; row < ch; row++) {
            const uint32_t *srow32 = (const uint32_t *)(a->src + ((size_t)(sy + row) * (size_t)a->src_w + (size_t)sx) * 4u);
            uint32_t *drow32 = (uint32_t *)(a->dst + ((size_t)(dy + row) * (size_t)a->dst_w + (size_t)dx) * 4u);
            int col = 0;
            while (col < cw) {
                uint32_t px = srow32[col];
                if (px >= 0xff000000u) {
                    int start = col++;
                    while (col < cw && srow32[col] >= 0xff000000u) col++;
                    size_t bytes = (size_t)(col - start) * 4u;
                    if (same_buf)
                        memmove(drow32 + start, srow32 + start, bytes);
                    else
                        memcpy(drow32 + start, srow32 + start, bytes);
                } else if ((px & 0xff000000u) == 0u) {
                    col++;
                    while (col < cw && (srow32[col] & 0xff000000u) == 0u) col++;
                } else {
                    int start = col++;
                    while (col < cw) {
                        uint32_t p = srow32[col];
                        if (p >= 0xff000000u || (p & 0xff000000u) == 0u) break;
                        col++;
                    }
                    int k = start;
#if CODECS_USE_NEON
                    for (; k + 8 <= col; k += 8) {
                        uint8x8x4_t s = vld4_u8((const uint8_t *)(srow32 + k));
                        uint8x8x4_t d = vld4_u8((const uint8_t *)(drow32 + k));
                        uint8x8_t sa = s.val[3];
                        uint8x8_t inv = vsub_u8(v255, sa);
                        d.val[0] = codecs_neon_div255_u16(vmlal_u8(vmull_u8(s.val[0], sa), d.val[0], inv));
                        d.val[1] = codecs_neon_div255_u16(vmlal_u8(vmull_u8(s.val[1], sa), d.val[1], inv));
                        d.val[2] = codecs_neon_div255_u16(vmlal_u8(vmull_u8(s.val[2], sa), d.val[2], inv));
                        d.val[3] = vqadd_u8(sa, codecs_neon_div255_u16(vmull_u8(d.val[3], inv)));
                        vst4_u8((uint8_t *)(drow32 + k), d);
                    }
#endif
                    for (; k < col; k++) {
                        const uint8_t *sp = (const uint8_t *)(srow32 + k);
                        uint8_t *dp = (uint8_t *)(drow32 + k);
                        uint8_t sa = sp[3];
                        uint32_t inv = 255u - (uint32_t)sa;
                        dp[0] = div255_127((uint32_t)sp[0] * sa + (uint32_t)dp[0] * inv);
                        dp[1] = div255_127((uint32_t)sp[1] * sa + (uint32_t)dp[1] * inv);
                        dp[2] = div255_127((uint32_t)sp[2] * sa + (uint32_t)dp[2] * inv);
                        uint32_t out_a = (uint32_t)sa + div255_127((uint32_t)dp[3] * inv);
                        dp[3] = (uint8_t)(out_a < 255u ? out_a : 255u);
                    }
                }
            }
        }
        return 1;
    }

#if CODECS_USE_NEON
    const uint8x8_t v255 = vdup_n_u8(255);
    const uint8x8_t vkr = vdup_n_u8((uint8_t)((a->color >> 16) & 0xff));
    const uint8x8_t vkg = vdup_n_u8((uint8_t)((a->color >> 8) & 0xff));
    const uint8x8_t vkb = vdup_n_u8((uint8_t)(a->color & 0xff));
#endif
    for (int row = 0; row < ch; row++) {
        const uint8_t *srow = a->src + ((size_t)(sy + row) * (size_t)a->src_w + (size_t)sx) * 4u;
        uint8_t *drow = a->dst + ((size_t)(dy + row) * (size_t)a->dst_w + (size_t)dx) * 4u;
        int col = 0;
#if CODECS_USE_NEON
        for (; col + 8 <= cw; col += 8) {
            uint8x8x4_t s = vld4_u8(srow + (size_t)col * 4u);
            uint8x8_t is_key = vand_u8(vand_u8(vceq_u8(s.val[0], vkr), vceq_u8(s.val[1], vkg)),
                                       vceq_u8(s.val[2], vkb));
            uint8x8_t eff_sa = vbic_u8(s.val[3], is_key);
            uint64_t mask64 = vget_lane_u64(vreinterpret_u64_u8(eff_sa), 0);
            if (mask64 == 0ULL)
                continue;
            if (mask64 == 0xffffffffffffffffULL) {
                vst4_u8(drow + (size_t)col * 4u, s);
                continue;
            }
            uint8x8x4_t d = vld4_u8(drow + (size_t)col * 4u);
            uint8x8_t inv = vsub_u8(v255, eff_sa);
            d.val[0] = codecs_neon_div255_u16(vmlal_u8(vmull_u8(s.val[0], eff_sa), d.val[0], inv));
            d.val[1] = codecs_neon_div255_u16(vmlal_u8(vmull_u8(s.val[1], eff_sa), d.val[1], inv));
            d.val[2] = codecs_neon_div255_u16(vmlal_u8(vmull_u8(s.val[2], eff_sa), d.val[2], inv));
            d.val[3] = vqadd_u8(eff_sa, codecs_neon_div255_u16(vmull_u8(d.val[3], inv)));
            vst4_u8(drow + (size_t)col * 4u, d);
        }
#endif
        for (; col < cw; col++) {
            const uint8_t *sp = srow + (size_t)col * 4u;
            uint8_t sa = sp[3];
            if (sa == 0u) continue;
            uint8_t sr = sp[0], sg = sp[1], sb = sp[2];
            if (ck_matches(sr, sg, sb, a->color)) continue;
            uint8_t *dp = drow + (size_t)col * 4u;
            if (sa == 255u) {
                dp[0] = sr; dp[1] = sg; dp[2] = sb; dp[3] = 255u;
            } else {
                uint32_t inv = 255u - (uint32_t)sa;
                dp[0] = div255_127((uint32_t)sr * sa + (uint32_t)dp[0] * inv);
                dp[1] = div255_127((uint32_t)sg * sa + (uint32_t)dp[1] * inv);
                dp[2] = div255_127((uint32_t)sb * sa + (uint32_t)dp[2] * inv);
                uint32_t out_a = (uint32_t)sa + div255_127((uint32_t)dp[3] * inv);
                dp[3] = (uint8_t)(out_a < 255u ? out_a : 255u);
            }
        }
    }
    return 1;
}

static int32_t surf_scale_blit_alpha_key(const SwitchSurfaceOpArgs *a)
{
    if (!a->dst || !a->src || a->dst_w <= 0 || a->dst_h <= 0 || a->src_w <= 0 || a->src_h <= 0 ||
        a->sw <= 0 || a->sh <= 0 || a->dw <= 0 || a->dh <= 0)
        return 0;
    int64_t left = a->clip_l > 0 ? a->clip_l : 0;
    if (a->dx > left) left = a->dx;
    int64_t top = a->clip_t > 0 ? a->clip_t : 0;
    if (a->dy > top) top = a->dy;
    int64_t right = a->dst_w < a->clip_r ? a->dst_w : a->clip_r;
    if ((int64_t)a->dx + (int64_t)a->dw < right) right = (int64_t)a->dx + (int64_t)a->dw;
    int64_t bottom = a->dst_h < a->clip_b ? a->dst_h : a->clip_b;
    if ((int64_t)a->dy + (int64_t)a->dh < bottom) bottom = (int64_t)a->dy + (int64_t)a->dh;
    if (right <= left || bottom <= top) return 0;

    int has_key = (a->color >= 0);
    int x0 = (int)left, x1 = (int)right, y0 = (int)top, y1 = (int)bottom;
    int span_w = x1 - x0;
    int32_t stack_xlut[1024];
    int32_t *heap_xlut = NULL;
    int32_t *x_lut = stack_xlut;
    if (span_w > 1024) {
        heap_xlut = (int32_t *)malloc((size_t)span_w * sizeof(int32_t));
        if (!heap_xlut) return 0;
        x_lut = heap_xlut;
    }

    int all_valid = 1;
    for (int i = 0; i < span_w; i++) {
        int src_x = a->sx + (int)(((int64_t)(x0 + i - a->dx) * (int64_t)a->sw) / (int64_t)a->dw);
        if ((unsigned)src_x >= (unsigned)a->src_w) {
            x_lut[i] = -1;
            all_valid = 0;
        } else {
            x_lut[i] = src_x;
        }
    }

    int same_buf = (a->dst == a->src);
    int last_src_y = -1;
    int last_row_opaque = 0;
    const uint8_t *last_drow = NULL;
    size_t span_bytes = (size_t)span_w * 4u;

    for (int y = y0; y < y1; y++) {
        int src_y = a->sy + (int)(((int64_t)(y - a->dy) * (int64_t)a->sh) / (int64_t)a->dh);
        if ((unsigned)src_y >= (unsigned)a->src_h) continue;
        uint8_t *dspan = a->dst + ((size_t)y * (size_t)a->dst_w + (size_t)x0) * 4u;
        if (src_y == last_src_y && last_row_opaque && last_drow && !same_buf) {
            memcpy(dspan, last_drow, span_bytes);
            continue;
        }
        const uint32_t *srow32 = (const uint32_t *)(a->src + (size_t)src_y * (size_t)a->src_w * 4u);
        uint32_t *drow32 = (uint32_t *)dspan;
        if (all_valid && !has_key) {
            int row_opaque = 1;
            for (int i = 0; i < span_w; i++) {
                uint32_t px = srow32[x_lut[i]];
                if (px >= 0xff000000u) {
                    drow32[i] = px;
                } else if ((px & 0xff000000u) == 0u) {
                    row_opaque = 0;
                } else {
                    row_opaque = 0;
                    uint8_t *dp = (uint8_t *)(drow32 + i);
                    uint8_t sr = (uint8_t)(px & 0xffu);
                    uint8_t sg = (uint8_t)((px >> 8) & 0xffu);
                    uint8_t sb = (uint8_t)((px >> 16) & 0xffu);
                    uint8_t sa = (uint8_t)(px >> 24);
                    uint32_t inv = 255u - (uint32_t)sa;
                    dp[0] = div255_127((uint32_t)sr * sa + (uint32_t)dp[0] * inv);
                    dp[1] = div255_127((uint32_t)sg * sa + (uint32_t)dp[1] * inv);
                    dp[2] = div255_127((uint32_t)sb * sa + (uint32_t)dp[2] * inv);
                    dp[3] = 255u;
                }
            }
            last_src_y = src_y;
            last_row_opaque = row_opaque;
            last_drow = dspan;
        } else {
            int row_opaque = all_valid;
            for (int i = 0; i < span_w; i++) {
                int src_x = x_lut[i];
                if (src_x < 0) continue;
                uint32_t px = srow32[src_x];
                uint8_t sa = (uint8_t)(px >> 24);
                if (sa == 0u) { row_opaque = 0; continue; }
                uint8_t sr = (uint8_t)(px & 0xffu);
                uint8_t sg = (uint8_t)((px >> 8) & 0xffu);
                uint8_t sb = (uint8_t)((px >> 16) & 0xffu);
                if (has_key && ck_matches(sr, sg, sb, a->color)) { row_opaque = 0; continue; }
                if (sa == 255u) {
                    drow32[i] = px;
                } else {
                    row_opaque = 0;
                    uint8_t *dp = (uint8_t *)(drow32 + i);
                    uint32_t inv = 255u - (uint32_t)sa;
                    dp[0] = div255_127((uint32_t)sr * sa + (uint32_t)dp[0] * inv);
                    dp[1] = div255_127((uint32_t)sg * sa + (uint32_t)dp[1] * inv);
                    dp[2] = div255_127((uint32_t)sb * sa + (uint32_t)dp[2] * inv);
                    dp[3] = 255u;
                }
            }
            last_src_y = src_y;
            last_row_opaque = row_opaque;
            last_drow = dspan;
        }
    }
    free(heap_xlut);
    return 1;
}

static int32_t surf_scale_copy_rect(const SwitchSurfaceOpArgs *a)
{
    if (!a->dst || !a->src || a->dst_w <= 0 || a->dst_h <= 0 || a->src_w <= 0 || a->src_h <= 0 ||
        a->sw <= 0 || a->sh <= 0 || a->dw <= 0 || a->dh <= 0)
        return 0;
    int64_t left = a->clip_l > 0 ? a->clip_l : 0;
    if (a->dx > left) left = a->dx;
    int64_t top = a->clip_t > 0 ? a->clip_t : 0;
    if (a->dy > top) top = a->dy;
    int64_t right = a->dst_w < a->clip_r ? a->dst_w : a->clip_r;
    if ((int64_t)a->dx + (int64_t)a->dw < right) right = (int64_t)a->dx + (int64_t)a->dw;
    int64_t bottom = a->dst_h < a->clip_b ? a->dst_h : a->clip_b;
    if ((int64_t)a->dy + (int64_t)a->dh < bottom) bottom = (int64_t)a->dy + (int64_t)a->dh;
    if (right <= left || bottom <= top) return 0;

    int opaque_src = (a->flags & 1) != 0;
    int wrote = 0;
    for (int y = (int)top; y < (int)bottom; y++) {
        int64_t row = (int64_t)y - (int64_t)a->dy;
        float sy0 = (float)(row * (int64_t)a->sh) / (float)a->dh;
        float sy1 = (float)((row + 1) * (int64_t)a->sh) / (float)a->dh;
        int first_row = (int)sy0, last_row = surf_ceil_f(sy1);
        for (int x = (int)left; x < (int)right; x++) {
            int64_t col = (int64_t)x - (int64_t)a->dx;
            float sx0 = (float)(col * (int64_t)a->sw) / (float)a->dw;
            float sx1 = (float)((col + 1) * (int64_t)a->sw) / (float)a->dw;
            int first_col = (int)sx0, last_col = surf_ceil_f(sx1);

            float total = 0.0f, alpha = 0.0f, red = 0.0f, green = 0.0f, blue = 0.0f;
            for (int sr = first_row; sr < last_row; sr++) {
                int64_t img_r = (int64_t)a->sy + (int64_t)sr;
                if (img_r < 0 || img_r >= a->src_h) continue;
                float y_hi = sy1 < (float)(sr + 1) ? sy1 : (float)(sr + 1);
                float y_lo = sy0 > (float)sr ? sy0 : (float)sr;
                float yw = y_hi - y_lo;
                const uint8_t *srow = a->src + (size_t)img_r * (size_t)a->src_w * 4u;
                for (int sc = first_col; sc < last_col; sc++) {
                    int64_t img_c = (int64_t)a->sx + (int64_t)sc;
                    if (img_c < 0 || img_c >= a->src_w) continue;
                    float x_hi = sx1 < (float)(sc + 1) ? sx1 : (float)(sc + 1);
                    float x_lo = sx0 > (float)sc ? sx0 : (float)sc;
                    float w = (x_hi - x_lo) * yw;
                    const uint8_t *sp = srow + (size_t)img_c * 4u;
                    total += w;
                    alpha += (float)sp[3] * w;
                    red   += (float)sp[0] * w;
                    green += (float)sp[1] * w;
                    blue  += (float)sp[2] * w;
                }
            }
            if (total <= 0.0f) continue;
            uint8_t *dp = a->dst + ((size_t)y * (size_t)a->dst_w + (size_t)x) * 4u;
            dp[0] = surf_avg_byte(red, total);
            dp[1] = surf_avg_byte(green, total);
            dp[2] = surf_avg_byte(blue, total);
            dp[3] = opaque_src ? 255u : surf_avg_byte(alpha, total);
            wrote = 1;
        }
    }
    return wrote;
}

static int32_t surf_tint_rect(const SwitchSurfaceOpArgs *a)
{
    if (!a->dst || !a->src || a->dst_w <= 0 || a->dst_h <= 0 || a->src_w <= 0 || a->src_h <= 0 ||
        a->dw <= 0 || a->dh <= 0)
        return 0;
    int64_t left = a->dx > 0 ? a->dx : 0;
    int64_t top = a->dy > 0 ? a->dy : 0;
    int64_t min_w = a->src_w < a->dst_w ? a->src_w : a->dst_w;
    int64_t min_h = a->src_h < a->dst_h ? a->src_h : a->dst_h;
    int64_t right = (int64_t)a->dx + (int64_t)a->dw; if (right > min_w) right = min_w;
    int64_t bottom = (int64_t)a->dy + (int64_t)a->dh; if (bottom > min_h) bottom = min_h;
    if (right <= left || bottom <= top) return 0;

    int alpha = a->alpha;
    int a256 = alpha <= 16 ? ((alpha < 0 ? 0 : alpha) * 16) : (alpha > 255 ? 255 : alpha);
    int inv = 256 - a256;
    uint8_t tr = (uint8_t)((a->color >> 16) & 0xff);
    uint8_t tg = (uint8_t)((a->color >> 8) & 0xff);
    uint8_t tb = (uint8_t)(a->color & 0xff);
    int span = (int)(right - left);

#if CODECS_USE_NEON
    uint16x8_t v_tr = vdupq_n_u16((uint16_t)tr * (uint16_t)a256);
    uint16x8_t v_tg = vdupq_n_u16((uint16_t)tg * (uint16_t)a256);
    uint16x8_t v_tb = vdupq_n_u16((uint16_t)tb * (uint16_t)a256);
    uint8x8_t v_255 = vdup_n_u8(255);
#endif
    for (int row = (int)top; row < (int)bottom; row++) {
        const uint8_t *srow = a->src + ((size_t)row * (size_t)a->src_w + (size_t)left) * 4u;
        uint8_t *drow = a->dst + ((size_t)row * (size_t)a->dst_w + (size_t)left) * 4u;
        int col = 0;
#if CODECS_USE_NEON
        if (inv < 256) {
            uint8x8_t v_inv = vdup_n_u8((uint8_t)inv);
            for (; col + 8 <= span; col += 8) {
                uint8x8x4_t s = vld4_u8(srow + (size_t)col * 4u);
                uint8x8x4_t d;
                d.val[0] = vshrn_n_u16(vmlal_u8(v_tr, s.val[0], v_inv), 8);
                d.val[1] = vshrn_n_u16(vmlal_u8(v_tg, s.val[1], v_inv), 8);
                d.val[2] = vshrn_n_u16(vmlal_u8(v_tb, s.val[2], v_inv), 8);
                d.val[3] = v_255;
                vst4_u8(drow + (size_t)col * 4u, d);
            }
        }
#endif
        for (; col < span; col++) {
            const uint8_t *sp = srow + (size_t)col * 4u;
            uint8_t *dp = drow + (size_t)col * 4u;
            dp[0] = (uint8_t)((sp[0] * inv + tr * a256) >> 8);
            dp[1] = (uint8_t)((sp[1] * inv + tg * a256) >> 8);
            dp[2] = (uint8_t)((sp[2] * inv + tb * a256) >> 8);
            dp[3] = 255u;
        }
    }
    return 1;
}

static int32_t surf_blend_over(const SwitchSurfaceOpArgs *a, int additive)
{
    if (!a->dst || !a->src || !a->bg || a->dst_w <= 0 || a->dst_h <= 0 || a->src_w <= 0 || a->src_h <= 0 ||
        a->bg_w <= 0 || a->bg_h <= 0 || a->sw <= 0 || a->sh <= 0)
        return 0;
    int64_t sx = a->sx, sy = a->sy, dx = a->dx, dy = a->dy, w = a->sw, h = a->sh;
    if (sx < 0) { int64_t n = -sx; sx = 0; dx += n; w -= n; }
    if (sy < 0) { int64_t n = -sy; sy = 0; dy += n; h -= n; }
    if (dx < 0) { int64_t n = -dx; dx = 0; sx += n; w -= n; }
    if (dy < 0) { int64_t n = -dy; dy = 0; sy += n; h -= n; }
    if (w > a->src_w - sx) w = a->src_w - sx;
    if (h > a->src_h - sy) h = a->src_h - sy;
    int64_t min_w = a->bg_w < a->dst_w ? a->bg_w : a->dst_w;
    int64_t min_h = a->bg_h < a->dst_h ? a->bg_h : a->dst_h;
    if (w > min_w - dx) w = min_w - dx;
    if (h > min_h - dy) h = min_h - dy;
    if (w <= 0 || h <= 0) return 0;

    int cw = (int)w, ch = (int)h;
    int alpha = a->alpha;
    int global_a = alpha <= 16 ? ((alpha < 0 ? 0 : alpha) * 255 / 16) : (alpha > 255 ? 255 : alpha);
    int has_key = (a->color >= 0);

#if CODECS_USE_NEON
    const uint8x8_t v255 = vdup_n_u8(255);
    const uint8x8_t v_ga = vdup_n_u8((uint8_t)global_a);
    const uint8x8_t vkr = vdup_n_u8((uint8_t)((a->color >> 16) & 0xff));
    const uint8x8_t vkg = vdup_n_u8((uint8_t)((a->color >> 8) & 0xff));
    const uint8x8_t vkb = vdup_n_u8((uint8_t)(a->color & 0xff));
#endif
    for (int row = 0; row < ch; row++) {
        const uint8_t *srow = a->src + ((size_t)(sy + row) * (size_t)a->src_w + (size_t)sx) * 4u;
        const uint8_t *brow = a->bg + ((size_t)(dy + row) * (size_t)a->bg_w + (size_t)dx) * 4u;
        uint8_t *drow = a->dst + ((size_t)(dy + row) * (size_t)a->dst_w + (size_t)dx) * 4u;
        int col = 0;
#if CODECS_USE_NEON
        if (!additive) {
            for (; col + 8 <= cw; col += 8) {
                uint8x8x4_t s = vld4_u8(srow + (size_t)col * 4u);
                uint8x8x4_t b = vld4_u8(brow + (size_t)col * 4u);
                uint8x8_t eff_sa = s.val[3];
                if (has_key) {
                    uint8x8_t is_key = vand_u8(vand_u8(vceq_u8(s.val[0], vkr), vceq_u8(s.val[1], vkg)),
                                               vceq_u8(s.val[2], vkb));
                    eff_sa = vbic_u8(eff_sa, is_key);
                }
                uint8x8_t eff_a = (global_a == 255) ? eff_sa : codecs_neon_div255_u16(vmull_u8(eff_sa, v_ga));
                uint8x8_t inv = vsub_u8(v255, eff_a);
                uint8x8x4_t d;
                d.val[0] = codecs_neon_div255_u16(vmlal_u8(vmull_u8(s.val[0], eff_a), b.val[0], inv));
                d.val[1] = codecs_neon_div255_u16(vmlal_u8(vmull_u8(s.val[1], eff_a), b.val[1], inv));
                d.val[2] = codecs_neon_div255_u16(vmlal_u8(vmull_u8(s.val[2], eff_a), b.val[2], inv));
                d.val[3] = v255;
                vst4_u8(drow + (size_t)col * 4u, d);
            }
        } else {
            for (; col + 8 <= cw; col += 8) {
                uint8x8x4_t s = vld4_u8(srow + (size_t)col * 4u);
                uint8x8x4_t b = vld4_u8(brow + (size_t)col * 4u);
                uint8x8_t eff_sa = s.val[3];
                if (has_key) {
                    uint8x8_t is_key = vand_u8(vand_u8(vceq_u8(s.val[0], vkr), vceq_u8(s.val[1], vkg)),
                                               vceq_u8(s.val[2], vkb));
                    eff_sa = vbic_u8(eff_sa, is_key);
                }
                uint8x8_t eff_a = (global_a == 255) ? eff_sa : codecs_neon_div255_u16(vmull_u8(eff_sa, v_ga));
                uint8x8x4_t d;
                d.val[0] = vqadd_u8(b.val[0], codecs_neon_div255_u16(vmull_u8(s.val[0], eff_a)));
                d.val[1] = vqadd_u8(b.val[1], codecs_neon_div255_u16(vmull_u8(s.val[1], eff_a)));
                d.val[2] = vqadd_u8(b.val[2], codecs_neon_div255_u16(vmull_u8(s.val[2], eff_a)));
                d.val[3] = v255;
                vst4_u8(drow + (size_t)col * 4u, d);
            }
        }
#endif
        for (; col < cw; col++) {
            const uint8_t *sp = srow + (size_t)col * 4u;
            const uint8_t *bp = brow + (size_t)col * 4u;
            uint8_t *dp = drow + (size_t)col * 4u;
            uint8_t sr = sp[0], sg = sp[1], sb = sp[2], sa = sp[3];
            uint8_t br = bp[0], bg = bp[1], bb = bp[2];
            if (sa == 0u || global_a == 0 || (has_key && ck_matches(sr, sg, sb, a->color))) {
                dp[0] = br; dp[1] = bg; dp[2] = bb; dp[3] = 255u;
                continue;
            }
            uint32_t eff_a = (sa == 255u) ? (uint32_t)global_a : div255_127((uint32_t)sa * (uint32_t)global_a);
            if (!additive) {
                uint32_t inv = 255u - eff_a;
                dp[0] = div255_127((uint32_t)sr * eff_a + (uint32_t)br * inv);
                dp[1] = div255_127((uint32_t)sg * eff_a + (uint32_t)bg * inv);
                dp[2] = div255_127((uint32_t)sb * eff_a + (uint32_t)bb * inv);
                dp[3] = 255u;
            } else {
                uint32_t rr = (uint32_t)br + div255_127((uint32_t)sr * eff_a);
                uint32_t gg = (uint32_t)bg + div255_127((uint32_t)sg * eff_a);
                uint32_t bb_out = (uint32_t)bb + div255_127((uint32_t)sb * eff_a);
                dp[0] = (uint8_t)(rr < 255u ? rr : 255u);
                dp[1] = (uint8_t)(gg < 255u ? gg : 255u);
                dp[2] = (uint8_t)(bb_out < 255u ? bb_out : 255u);
                dp[3] = 255u;
            }
        }
    }
    return 1;
}

static int32_t surf_masked_blend_over(const SwitchSurfaceOpArgs *a)
{
    if (!a->dst || !a->src || !a->bg || !a->mask || a->dst_w <= 0 || a->dst_h <= 0 ||
        a->src_w <= 0 || a->src_h <= 0 || a->bg_w <= 0 || a->bg_h <= 0 ||
        a->mask_w <= 0 || a->mask_h <= 0 || a->sw <= 0 || a->sh <= 0)
        return 0;
    int64_t sx = a->sx, sy = a->sy, dx = a->dx, dy = a->dy, w = a->sw, h = a->sh;
    if (sx < 0) { int64_t n = -sx; sx = 0; dx += n; w -= n; }
    if (sy < 0) { int64_t n = -sy; sy = 0; dy += n; h -= n; }
    if (dx < 0) { int64_t n = -dx; dx = 0; sx += n; w -= n; }
    if (dy < 0) { int64_t n = -dy; dy = 0; sy += n; h -= n; }
    int64_t min_sw = a->src_w < a->mask_w ? a->src_w : a->mask_w;
    int64_t min_sh = a->src_h < a->mask_h ? a->src_h : a->mask_h;
    int64_t min_dw = a->bg_w < a->dst_w ? a->bg_w : a->dst_w;
    int64_t min_dh = a->bg_h < a->dst_h ? a->bg_h : a->dst_h;
    if (w > min_sw - sx) w = min_sw - sx;
    if (h > min_sh - sy) h = min_sh - sy;
    if (w > min_dw - dx) w = min_dw - dx;
    if (h > min_dh - dy) h = min_dh - dy;
    if (w <= 0 || h <= 0) return 0;

    int cw = (int)w, ch = (int)h;
#if CODECS_USE_NEON
    uint8x8_t v255 = vdup_n_u8(255);
#endif
    for (int row = 0; row < ch; row++) {
        const uint8_t *mrow = a->mask + (size_t)(sy + row) * (size_t)a->mask_w + (size_t)sx;
        const uint8_t *srow = a->src + ((size_t)(sy + row) * (size_t)a->src_w + (size_t)sx) * 4u;
        const uint8_t *brow = a->bg + ((size_t)(dy + row) * (size_t)a->bg_w + (size_t)dx) * 4u;
        uint8_t *drow = a->dst + ((size_t)(dy + row) * (size_t)a->dst_w + (size_t)dx) * 4u;
        int col = 0;
#if CODECS_USE_NEON
        for (; col + 8 <= cw; col += 8) {
            uint8x8_t ma = vld1_u8(mrow + col);
            uint8x8_t inv = vsub_u8(v255, ma);
            uint8x8x4_t s = vld4_u8(srow + (size_t)col * 4u);
            uint8x8x4_t b = vld4_u8(brow + (size_t)col * 4u);
            uint8x8x4_t d;
            uint16x8_t t0 = vaddq_u16(vmlal_u8(vmull_u8(s.val[0], ma), b.val[0], inv), vdupq_n_u16(128));
            uint16x8_t t1 = vaddq_u16(vmlal_u8(vmull_u8(s.val[1], ma), b.val[1], inv), vdupq_n_u16(128));
            uint16x8_t t2 = vaddq_u16(vmlal_u8(vmull_u8(s.val[2], ma), b.val[2], inv), vdupq_n_u16(128));
            d.val[0] = vshrn_n_u16(vaddq_u16(t0, vshrq_n_u16(t0, 8)), 8);
            d.val[1] = vshrn_n_u16(vaddq_u16(t1, vshrq_n_u16(t1, 8)), 8);
            d.val[2] = vshrn_n_u16(vaddq_u16(t2, vshrq_n_u16(t2, 8)), 8);
            d.val[3] = v255;
            vst4_u8(drow + (size_t)col * 4u, d);
        }
#endif
        for (; col < cw; col++) {
            uint32_t ma = mrow[col];
            uint32_t inv = 255u - ma;
            const uint8_t *sp = srow + (size_t)col * 4u;
            const uint8_t *bp = brow + (size_t)col * 4u;
            uint8_t *dp = drow + (size_t)col * 4u;
            dp[0] = div255_127((uint32_t)sp[0] * ma + (uint32_t)bp[0] * inv);
            dp[1] = div255_127((uint32_t)sp[1] * ma + (uint32_t)bp[1] * inv);
            dp[2] = div255_127((uint32_t)sp[2] * ma + (uint32_t)bp[2] * inv);
            dp[3] = 255u;
        }
    }
    return 1;
}

static int32_t surf_movie_mask_extract(const SwitchSurfaceOpArgs *a)
{
    if (!a->dst || !a->src || a->dst_w <= 0 || a->dst_h <= 0 || a->src_w <= 0 || a->src_h <= 0)
        return 0;
    int copy_w = a->dst_w < a->src_w ? a->dst_w : a->src_w;
    int copy_h = a->dst_h < a->src_h ? a->dst_h : a->src_h;
    for (int row = 0; row < copy_h; row++) {
        const uint8_t *srow = a->src + (size_t)row * (size_t)a->src_w * 4u;
        uint8_t *drow = a->dst + (size_t)row * (size_t)a->dst_w;
        int col = 0;
#if CODECS_USE_NEON
        for (; col + 8 <= copy_w; col += 8) {
            uint8x8x4_t px = vld4_u8(srow + (size_t)col * 4u);
            vst1_u8(drow + col, px.val[1]);
        }
#endif
        for (; col < copy_w; col++)
            drow[col] = srow[(size_t)col * 4u + 1u];
    }
    return 1;
}

static int32_t surf_movie_mask_apply(const SwitchSurfaceOpArgs *a)
{
    if (!a->dst || !a->src || !a->mask || a->dst_w <= 0 || a->dst_h <= 0 || a->mask_w <= 0 || a->mask_h <= 0)
        return 0;
    int64_t left = a->dx > 0 ? a->dx : 0;
    int64_t top = a->dy > 0 ? a->dy : 0;
    int64_t right = (int64_t)a->dx + (int64_t)a->mask_w; if (right > a->dst_w) right = a->dst_w;
    int64_t bottom = (int64_t)a->dy + (int64_t)a->mask_h; if (bottom > a->dst_h) bottom = a->dst_h;
    if (right <= left || bottom <= top) return 0;

    for (int y = (int)top; y < (int)bottom; y++) {
        int my = y - a->dy;
        const uint8_t *srow = a->src + (size_t)y * (size_t)a->dst_w * 4u;
        const uint8_t *mrow = a->mask + (size_t)my * (size_t)a->mask_w;
        uint8_t *drow = a->dst + (size_t)y * (size_t)a->dst_w * 4u;
        for (int x = (int)left; x < (int)right; x++) {
            const uint8_t *sp = srow + (size_t)x * 4u;
            uint32_t argb = ((uint32_t)sp[3] << 24) | ((uint32_t)sp[0] << 16) | ((uint32_t)sp[1] << 8) | (uint32_t)sp[2];
            uint32_t product = (argb >> 8) * (uint32_t)mrow[x - a->dx];
            drow[(size_t)x * 4u + 3u] = (uint8_t)(product >> 24);
        }
    }
    return 1;
}

int32_t switch_accel_surface_op(const SwitchSurfaceOpArgs *args)
{
    if (!args) return 0;
    switch (args->op) {
    case SWITCH_SURF_FILL_RECT:          return surf_fill_rect(args);
    case SWITCH_SURF_BLIT_ALPHA_KEY:     return surf_blit_alpha_key(args);
    case SWITCH_SURF_SCALE_BLIT_ALPHA_KEY: return surf_scale_blit_alpha_key(args);
    case SWITCH_SURF_SCALE_COPY_RECT:    return surf_scale_copy_rect(args);
    case SWITCH_SURF_TINT_RECT:          return surf_tint_rect(args);
    case SWITCH_SURF_ALPHA_BLEND_OVER:   return surf_blend_over(args, 0);
    case SWITCH_SURF_ADDITIVE_BLEND_OVER: return surf_blend_over(args, 1);
    case SWITCH_SURF_MASKED_BLEND_OVER:  return surf_masked_blend_over(args);
    case SWITCH_SURF_MOVIE_MASK_EXTRACT: return surf_movie_mask_extract(args);
    case SWITCH_SURF_MOVIE_MASK_APPLY:   return surf_movie_mask_apply(args);
    default: return 0;
    }
}
