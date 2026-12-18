#include "switch_raster.h"

#include <limits.h>
#include <math.h>
#include <stdlib.h>
#include <string.h>

#ifdef __ARM_NEON
#include <arm_neon.h>
#endif

#define WEIGHT_ONE 256
#define FRAGMENT_STEPS 4096.0f
#define POLY_SUBPIXEL_BITS 8
#define POLY_SUBPIXEL_ONE (1LL << POLY_SUBPIXEL_BITS)

static inline uint8_t unorm_f(float value)
{
    if (value <= 0.0f) return 0u;
    if (value >= 255.0f) return 255u;
    return (uint8_t)(value + 0.5f);
}

static inline uint8_t fragment_unorm(float value)
{
    return unorm_f(floorf(value * (FRAGMENT_STEPS / 255.0f)) * (255.0f / FRAGMENT_STEPS));
}

// Exact rounded division by 255 for x in [0, 65025]: equals (x + 127) / 255.
static inline uint8_t div255_round(uint32_t x)
{
    uint32_t t = x + 128u;
    return (uint8_t)((t + (t >> 8)) >> 8);
}

static inline int try_integer_translation(
    double xx, double xy, double yx, double yy, double tx, double ty,
    int *out_tx, int *out_ty)
{
    if (xx != 1.0 || xy != 0.0 || yx != 0.0 || yy != 1.0 ||
        tx != trunc(tx) || ty != trunc(ty) ||
        tx < (double)INT_MIN || tx > (double)INT_MAX ||
        ty < (double)INT_MIN || ty > (double)INT_MAX) {
        return 0;
    }
    *out_tx = (int)tx;
    *out_ty = (int)ty;
    return 1;
}

static inline int try_inverse(
    double xx, double xy, double yx, double yy, double tx, double ty,
    double *ixx, double *ixy, double *iyx, double *iyy, double *itx, double *ity)
{
    double det = xx * yy - xy * yx;
    if (fabs(det) < 1e-12)
        return 0;
    double rxx = yy / det;
    double rxy = -xy / det;
    double ryx = -yx / det;
    double ryy = xx / det;
    *ixx = rxx;
    *ixy = rxy;
    *iyx = ryx;
    *iyy = ryy;
    *itx = -(tx * rxx + ty * ryx);
    *ity = -(tx * rxy + ty * ryy);
    return 1;
}

static inline void compute_bounds(
    double xx, double xy, double yx, double yy, double tx, double ty,
    int w, int h, int dw, int dh,
    int *x0, int *y0, int *x1, int *y1)
{
    double ax = tx, ay = ty;
    double bx = w * xx + tx, by = w * xy + ty;
    double cx = h * yx + tx, cy = h * yy + ty;
    double dx = w * xx + h * yx + tx, dy = w * xy + h * yy + ty;

    double min_x = fmin(fmin(ax, bx), fmin(cx, dx));
    double min_y = fmin(fmin(ay, by), fmin(cy, dy));
    double max_x = fmax(fmax(ax, bx), fmax(cx, dx));
    double max_y = fmax(fmax(ay, by), fmax(cy, dy));

    int lx = (int)floor(min_x);
    int ly = (int)floor(min_y);
    int rx = (int)ceil(max_x);
    int ry = (int)ceil(max_y);

    *x0 = lx > 0 ? lx : 0;
    *y0 = ly > 0 ? ly : 0;
    *x1 = rx < dw ? rx : dw;
    *y1 = ry < dh ? ry : dh;
}

static inline void compute_tap(double position, int size, int *first, int *second, int *weight)
{
    double centred = position - 0.5;
    double fl = floor(centred);
    int idx = (int)fl;
    double frac = (centred - fl) * (double)WEIGHT_ONE;
    int w = (int)(frac + 0.5);
    // Match IEEE round-to-even on exact half-integers.
    if (frac - floor(frac) == 0.5 && (w & 1))
        w--;
    *weight = w;
    int last = size - 1;
    *first = idx < 0 ? 0 : (idx > last ? last : idx);
    int next = idx + 1;
    *second = next < 0 ? 0 : (next > last ? last : next);
}

static inline void sample_bilinear_rows(
    const uint32_t *restrict row_a, const uint32_t *restrict row_b,
    int xa, int xb, int wx, int wy,
    uint8_t *r, uint8_t *g, uint8_t *b, uint8_t *a)
{
    uint32_t u00 = row_a[xa];
    uint32_t u10 = row_a[xb];
    uint32_t u01 = row_b[xa];
    uint32_t u11 = row_b[xb];
    if (((u00 | u10 | u01 | u11) & 0xff000000u) == 0u) {
        *r = *g = *b = *a = 0u;
        return;
    }
    if (wx == 0 && wy == 0) {
        *r = (uint8_t)(u00 & 0xffu);
        *g = (uint8_t)((u00 >> 8) & 0xffu);
        *b = (uint8_t)((u00 >> 16) & 0xffu);
        *a = (uint8_t)(u00 >> 24);
        return;
    }
    const uint8_t *p00 = (const uint8_t *)&u00;
    const uint8_t *p10 = (const uint8_t *)&u10;
    const uint8_t *p01 = (const uint8_t *)&u01;
    const uint8_t *p11 = (const uint8_t *)&u11;
    uint32_t ux = (uint32_t)(WEIGHT_ONE - wx);
    uint32_t uy = (uint32_t)(WEIGHT_ONE - wy);
    uint32_t w00 = ux * uy;
    uint32_t w10 = (uint32_t)wx * uy;
    uint32_t w01 = ux * (uint32_t)wy;
    uint32_t w11 = (uint32_t)wx * (uint32_t)wy;
    const uint32_t half = (WEIGHT_ONE * WEIGHT_ONE) / 2u;
    *r = (uint8_t)((p00[0] * w00 + p10[0] * w10 + p01[0] * w01 + p11[0] * w11 + half) >> 16);
    *g = (uint8_t)((p00[1] * w00 + p10[1] * w10 + p01[1] * w01 + p11[1] * w11 + half) >> 16);
    *b = (uint8_t)((p00[2] * w00 + p10[2] * w10 + p01[2] * w01 + p11[2] * w11 + half) >> 16);
    *a = (uint8_t)((p00[3] * w00 + p10[3] * w10 + p01[3] * w01 + p11[3] * w11 + half) >> 16);
}

static inline void sample_bilinear(
    const uint8_t *restrict src, int src_w,
    int xa, int xb, int wx, int ya, int yb, int wy,
    uint8_t *r, uint8_t *g, uint8_t *b, uint8_t *a)
{
    const uint32_t *row_a = (const uint32_t *)(src + (size_t)ya * (size_t)src_w * 4u);
    const uint32_t *row_b = (const uint32_t *)(src + (size_t)yb * (size_t)src_w * 4u);
    sample_bilinear_rows(row_a, row_b, xa, xb, wx, wy, r, g, b, a);
}

static inline void blend_pixel_u8(uint8_t *restrict d, uint8_t r, uint8_t g, uint8_t b, uint8_t a, int blend)
{
    if (blend == SWITCH_BLEND_COPY || blend == SWITCH_BLEND_COPY_ALL) {
        d[0] = r;
        d[1] = g;
        d[2] = b;
        d[3] = a;
        return;
    }
    if (blend == SWITCH_BLEND_SUBTRACTIVE) {
        int dr = (int)d[0] - (int)div255_round((uint32_t)r * a);
        int dg = (int)d[1] - (int)div255_round((uint32_t)g * a);
        int db = (int)d[2] - (int)div255_round((uint32_t)b * a);
        int da = (int)d[3] - (int)div255_round((uint32_t)a * a);
        d[0] = (uint8_t)(dr > 0 ? dr : 0);
        d[1] = (uint8_t)(dg > 0 ? dg : 0);
        d[2] = (uint8_t)(db > 0 ? db : 0);
        d[3] = (uint8_t)(da > 0 ? da : 0);
        return;
    }
    if (blend == SWITCH_BLEND_ADDITIVE) {
        uint32_t dr = (uint32_t)d[0] + div255_round((uint32_t)r * a);
        uint32_t dg = (uint32_t)d[1] + div255_round((uint32_t)g * a);
        uint32_t db = (uint32_t)d[2] + div255_round((uint32_t)b * a);
        uint32_t da = (uint32_t)d[3] + div255_round((uint32_t)a * a);
        d[0] = (uint8_t)(dr < 255u ? dr : 255u);
        d[1] = (uint8_t)(dg < 255u ? dg : 255u);
        d[2] = (uint8_t)(db < 255u ? db : 255u);
        d[3] = (uint8_t)(da < 255u ? da : 255u);
        return;
    }
    if (a == 255u) {
        d[0] = r;
        d[1] = g;
        d[2] = b;
        d[3] = 255u;
        return;
    }
    uint32_t inv = 255u - (uint32_t)a;
    d[0] = div255_round((uint32_t)r * a + (uint32_t)d[0] * inv);
    d[1] = div255_round((uint32_t)g * a + (uint32_t)d[1] * inv);
    d[2] = div255_round((uint32_t)b * a + (uint32_t)d[2] * inv);
    d[3] = div255_round((uint32_t)a * a + (uint32_t)d[3] * inv);
}

#ifdef __ARM_NEON
static inline uint8x8_t neon_div255_round_u16(uint16x8_t x)
{
    uint16x8_t t = vaddq_u16(x, vdupq_n_u16(128));
    return vshrn_n_u16(vaddq_u16(t, vshrq_n_u16(t, 8)), 8);
}

static inline void neon_blend_span_alpha(uint8_t *restrict dst, const uint8_t *restrict src, int count)
{
    int i = 0;
    const uint8x8_t v255 = vdup_n_u8(255);
    for (; i + 8 <= count; i += 8) {
        uint8x8x4_t s = vld4_u8(src + (size_t)i * 4u);
        uint8x8x4_t d = vld4_u8(dst + (size_t)i * 4u);
        uint8x8_t a = s.val[3];
        uint8x8_t inv = vsub_u8(v255, a);
        d.val[0] = neon_div255_round_u16(vmlal_u8(vmull_u8(s.val[0], a), d.val[0], inv));
        d.val[1] = neon_div255_round_u16(vmlal_u8(vmull_u8(s.val[1], a), d.val[1], inv));
        d.val[2] = neon_div255_round_u16(vmlal_u8(vmull_u8(s.val[2], a), d.val[2], inv));
        d.val[3] = neon_div255_round_u16(vmlal_u8(vmull_u8(a, a), d.val[3], inv));
        vst4_u8(dst + (size_t)i * 4u, d);
    }
    for (; i < count; i++) {
        const uint8_t *sp = src + (size_t)i * 4u;
        blend_pixel_u8(dst + (size_t)i * 4u, sp[0], sp[1], sp[2], sp[3], SWITCH_BLEND_ALPHA);
    }
}

static inline void neon_blend_span_const_alpha(uint8_t *restrict dst, const uint8_t *restrict src, int count, uint8_t ua)
{
    int i = 0;
    const uint8x8_t a = vdup_n_u8(ua);
    const uint8x8_t inv = vdup_n_u8((uint8_t)(255u - ua));
    for (; i + 8 <= count; i += 8) {
        uint8x8x4_t s = vld4_u8(src + (size_t)i * 4u);
        uint8x8x4_t d = vld4_u8(dst + (size_t)i * 4u);
        d.val[0] = neon_div255_round_u16(vmlal_u8(vmull_u8(s.val[0], a), d.val[0], inv));
        d.val[1] = neon_div255_round_u16(vmlal_u8(vmull_u8(s.val[1], a), d.val[1], inv));
        d.val[2] = neon_div255_round_u16(vmlal_u8(vmull_u8(s.val[2], a), d.val[2], inv));
        d.val[3] = neon_div255_round_u16(vmlal_u8(vmull_u8(a, a), d.val[3], inv));
        vst4_u8(dst + (size_t)i * 4u, d);
    }
    for (; i < count; i++) {
        const uint8_t *sp = src + (size_t)i * 4u;
        blend_pixel_u8(dst + (size_t)i * 4u, sp[0], sp[1], sp[2], ua, SWITCH_BLEND_ALPHA);
    }
}

static inline void neon_blend_span_additive_unmod(uint8_t *restrict dst, const uint8_t *restrict src, int count)
{
    int i = 0;
    for (; i + 8 <= count; i += 8) {
        uint8x8x4_t s = vld4_u8(src + (size_t)i * 4u);
        uint8x8x4_t d = vld4_u8(dst + (size_t)i * 4u);
        uint8x8_t a = s.val[3];
        d.val[0] = vqadd_u8(d.val[0], neon_div255_round_u16(vmull_u8(s.val[0], a)));
        d.val[1] = vqadd_u8(d.val[1], neon_div255_round_u16(vmull_u8(s.val[1], a)));
        d.val[2] = vqadd_u8(d.val[2], neon_div255_round_u16(vmull_u8(s.val[2], a)));
        d.val[3] = vqadd_u8(d.val[3], neon_div255_round_u16(vmull_u8(a, a)));
        vst4_u8(dst + (size_t)i * 4u, d);
    }
    for (; i < count; i++) {
        const uint8_t *sp = src + (size_t)i * 4u;
        blend_pixel_u8(dst + (size_t)i * 4u, sp[0], sp[1], sp[2], sp[3], SWITCH_BLEND_ADDITIVE);
    }
}

static inline void neon_blend_span_subtractive_unmod(uint8_t *restrict dst, const uint8_t *restrict src, int count)
{
    int i = 0;
    for (; i + 8 <= count; i += 8) {
        uint8x8x4_t s = vld4_u8(src + (size_t)i * 4u);
        uint8x8x4_t d = vld4_u8(dst + (size_t)i * 4u);
        uint8x8_t a = s.val[3];
        d.val[0] = vqsub_u8(d.val[0], neon_div255_round_u16(vmull_u8(s.val[0], a)));
        d.val[1] = vqsub_u8(d.val[1], neon_div255_round_u16(vmull_u8(s.val[1], a)));
        d.val[2] = vqsub_u8(d.val[2], neon_div255_round_u16(vmull_u8(s.val[2], a)));
        d.val[3] = vqsub_u8(d.val[3], neon_div255_round_u16(vmull_u8(a, a)));
        vst4_u8(dst + (size_t)i * 4u, d);
    }
    for (; i < count; i++) {
        const uint8_t *sp = src + (size_t)i * 4u;
        blend_pixel_u8(dst + (size_t)i * 4u, sp[0], sp[1], sp[2], sp[3], SWITCH_BLEND_SUBTRACTIVE);
    }
}
#endif

typedef struct {
    uint8_t r[256];
    uint8_t g[256];
    uint8_t b[256];
    uint8_t a[256];
    int identity_rgb;
} ChannelLuts;

static void build_channel_luts(ChannelLuts *luts, int tr, int tg, int tb,
                               float strength, float alpha_scale, int multiply_tint)
{
    int effective_mul = multiply_tint && !(tr == 255 && tg == 255 && tb == 255);
    luts->identity_rgb = (strength == 0.0f && !effective_mul);
    float keep = 1.0f - strength;
    for (int i = 0; i < 256; i++) {
        luts->a[i] = fragment_unorm((float)i * alpha_scale);
        if (luts->identity_rgb) {
            luts->r[i] = (uint8_t)i;
            luts->g[i] = (uint8_t)i;
            luts->b[i] = (uint8_t)i;
        } else if (effective_mul) {
            luts->r[i] = fragment_unorm((float)(i * tr) / 255.0f);
            luts->g[i] = fragment_unorm((float)(i * tg) / 255.0f);
            luts->b[i] = fragment_unorm((float)(i * tb) / 255.0f);
        } else {
            luts->r[i] = fragment_unorm((float)i * keep + (float)tr * strength);
            luts->g[i] = fragment_unorm((float)i * keep + (float)tg * strength);
            luts->b[i] = fragment_unorm((float)i * keep + (float)tb * strength);
        }
    }
}

static void blit_translated_unmodulated(
    uint8_t *restrict dst, int dst_w,
    const uint8_t *restrict src, int src_w,
    int src_x, int src_y, int tx, int ty,
    int x0, int y0, int x1, int y1)
{
    int span_w = x1 - x0;
    if (span_w <= 0 || y1 <= y0) return;

    int src_base_x = src_x + x0 - tx;
    for (int y = y0; y < y1; y++) {
        const uint32_t *srow = (const uint32_t *)(src + ((size_t)(src_y + y - ty) * (size_t)src_w + (size_t)src_base_x) * 4u);
        uint32_t *drow = (uint32_t *)(dst + ((size_t)y * (size_t)dst_w + (size_t)x0) * 4u);
        int x = 0;
        while (x < span_w) {
            uint32_t px = srow[x];
            if (px >= 0xff000000u) {
                int start = x++;
                while (x < span_w && srow[x] >= 0xff000000u) x++;
                memcpy(drow + start, srow + start, (size_t)(x - start) * sizeof(uint32_t));
            } else if ((px & 0xff000000u) == 0u) {
                x++;
                while (x < span_w && (srow[x] & 0xff000000u) == 0u) x++;
            } else {
                int start = x++;
                while (x < span_w) {
                    uint32_t p = srow[x];
                    if (p >= 0xff000000u || (p & 0xff000000u) == 0u) break;
                    x++;
                }
#ifdef __ARM_NEON
                int run = x - start;
                if (run >= 8) {
                    neon_blend_span_alpha((uint8_t *)(drow + start), (const uint8_t *)(srow + start), run);
                } else
#endif
                {
                    for (int k = start; k < x; k++) {
                        uint32_t p = srow[k];
                        blend_pixel_u8((uint8_t *)(drow + k),
                                       (uint8_t)(p & 0xffu),
                                       (uint8_t)((p >> 8) & 0xffu),
                                       (uint8_t)((p >> 16) & 0xffu),
                                       (uint8_t)(p >> 24),
                                       SWITCH_BLEND_ALPHA);
                    }
                }
            }
        }
    }
}

static void blit_translated_opacity_only(
    uint8_t *restrict dst, int dst_w,
    const uint8_t *restrict src, int src_w,
    int src_x, int src_y, int tx, int ty,
    int x0, int y0, int x1, int y1,
    const uint8_t *lut_a)
{
    int span_w = x1 - x0;
    if (span_w <= 0 || y1 <= y0) return;

    uint8_t opaque_a = lut_a[255];
    int src_base_x = src_x + x0 - tx;
    for (int y = y0; y < y1; y++) {
        const uint32_t *srow = (const uint32_t *)(src + ((size_t)(src_y + y - ty) * (size_t)src_w + (size_t)src_base_x) * 4u);
        uint32_t *drow = (uint32_t *)(dst + ((size_t)y * (size_t)dst_w + (size_t)x0) * 4u);
        int x = 0;
        while (x < span_w) {
            uint32_t px = srow[x];
            if ((px & 0xff000000u) == 0u) {
                x++;
                while (x < span_w && (srow[x] & 0xff000000u) == 0u) x++;
            } else if (px >= 0xff000000u) {
                int start = x++;
                while (x < span_w && srow[x] >= 0xff000000u) x++;
#ifdef __ARM_NEON
                int run = x - start;
                if (run >= 8) {
                    neon_blend_span_const_alpha((uint8_t *)(drow + start), (const uint8_t *)(srow + start), run, opaque_a);
                } else
#endif
                {
                    for (int k = start; k < x; k++) {
                        const uint8_t *sp = (const uint8_t *)(srow + k);
                        blend_pixel_u8((uint8_t *)(drow + k), sp[0], sp[1], sp[2], opaque_a, SWITCH_BLEND_ALPHA);
                    }
                }
            } else {
                uint8_t sa = lut_a[px >> 24];
                if (sa) {
                    const uint8_t *sp = (const uint8_t *)(srow + x);
                    blend_pixel_u8((uint8_t *)(drow + x), sp[0], sp[1], sp[2], sa, SWITCH_BLEND_ALPHA);
                }
                x++;
            }
        }
    }
}

static void blit_translated_lut_span(
    uint8_t *restrict dst, int dst_w,
    const uint8_t *restrict src, int src_w,
    int src_x, int src_y, int tx, int ty,
    int x0, int y0, int x1, int y1,
    const ChannelLuts *luts, int blend)
{
    int span_w = x1 - x0;
    if (span_w <= 0 || y1 <= y0) return;

    int src_base_x = src_x + x0 - tx;
    int skip_zero = (blend != SWITCH_BLEND_COPY_ALL);
#ifdef __ARM_NEON
    int unmod_add_sub = (luts->identity_rgb && luts->a[255] == 255u && luts->a[128] == 128u &&
                         (blend == SWITCH_BLEND_ADDITIVE || blend == SWITCH_BLEND_SUBTRACTIVE));
#endif

    for (int y = y0; y < y1; y++) {
        const uint32_t *srow = (const uint32_t *)(src + ((size_t)(src_y + y - ty) * (size_t)src_w + (size_t)src_base_x) * 4u);
        uint8_t *drow = dst + ((size_t)y * (size_t)dst_w + (size_t)x0) * 4u;
        int x = 0;
        while (x < span_w) {
            if (skip_zero && (srow[x] & 0xff000000u) == 0u) {
                x++;
                while (x < span_w && (srow[x] & 0xff000000u) == 0u) x++;
                continue;
            }
#ifdef __ARM_NEON
            if (unmod_add_sub) {
                int start = x++;
                while (x < span_w && (srow[x] & 0xff000000u) != 0u) x++;
                int run = x - start;
                if (blend == SWITCH_BLEND_ADDITIVE)
                    neon_blend_span_additive_unmod(drow + (size_t)start * 4u, (const uint8_t *)(srow + start), run);
                else
                    neon_blend_span_subtractive_unmod(drow + (size_t)start * 4u, (const uint8_t *)(srow + start), run);
                continue;
            }
#endif
            const uint8_t *sp = (const uint8_t *)(srow + x);
            uint8_t sa = luts->a[sp[3]];
            if (sa != 0u || !skip_zero) {
                blend_pixel_u8(drow + (size_t)x * 4u, luts->r[sp[0]], luts->g[sp[1]], luts->b[sp[2]], sa, blend);
            }
            x++;
        }
    }
}

// Reusable axis-aligned column tap buffer (avoids 48 KiB stack allocation per blit call).
static int s_axis_cols[4096 * 3];

void switch_raster_blit_rgba(
    uint8_t *dst, int dst_w, int dst_h,
    const uint8_t *src, int src_w, int src_h,
    int src_x, int src_y, int width, int height,
    double m_xx, double m_xy, double m_yx, double m_yy, double m_tx, double m_ty,
    int64_t tint, float tint_strength, float opacity,
    int multiply_tint, int blend)
{
    if (!dst || !src || dst_w <= 0 || dst_h <= 0 || src_w <= 0 || src_h <= 0 || width <= 0 || height <= 0)
        return;
    if (src_x < 0 || src_y < 0 || (int64_t)src_x + (int64_t)width > src_w ||
        (int64_t)src_y + (int64_t)height > src_h)
        return;

    float strength = tint_strength < 0.0f ? 0.0f : (tint_strength > 1.0f ? 1.0f : tint_strength);
    float alpha_scale = opacity < 0.0f ? 0.0f : (opacity > 1.0f ? 1.0f : opacity);
    if (alpha_scale == 0.0f && blend != SWITCH_BLEND_COPY_ALL)
        return;

    int tr = (int)((tint >> 16) & 255);
    int tg = (int)((tint >> 8) & 255);
    int tb = (int)(tint & 255);
    // GfxState.Presentation passes multiplyTint=true with tint=0xFFFFFF (identity white) on most objects.
    int effective_mul = multiply_tint && !(tr == 255 && tg == 255 && tb == 255);
    int identity_rgb = (strength == 0.0f && !effective_mul);
    int unmodulated = (alpha_scale == 1.0f && identity_rgb &&
                       (blend == SWITCH_BLEND_ALPHA || blend == SWITCH_BLEND_OPAQUE));

    ChannelLuts luts;
    if (!unmodulated)
        build_channel_luts(&luts, tr, tg, tb, strength, alpha_scale, effective_mul);

    int tx = 0, ty = 0;
    if (try_integer_translation(m_xx, m_xy, m_yx, m_yy, m_tx, m_ty, &tx, &ty)) {
        int x0 = tx > 0 ? tx : 0;
        int y0 = ty > 0 ? ty : 0;
        int64_t ex = (int64_t)tx + (int64_t)width;
        int64_t ey = (int64_t)ty + (int64_t)height;
        int x1 = ex < (int64_t)dst_w ? (int)ex : dst_w;
        int y1 = ey < (int64_t)dst_h ? (int)ey : dst_h;
        if (x1 <= x0 || y1 <= y0) return;

        if (unmodulated) {
            blit_translated_unmodulated(dst, dst_w, src, src_w, src_x, src_y, tx, ty, x0, y0, x1, y1);
            return;
        }
        if (luts.identity_rgb && (blend == SWITCH_BLEND_ALPHA || blend == SWITCH_BLEND_OPAQUE)) {
            blit_translated_opacity_only(dst, dst_w, src, src_w, src_x, src_y, tx, ty, x0, y0, x1, y1, luts.a);
            return;
        }
        blit_translated_lut_span(dst, dst_w, src, src_w, src_x, src_y, tx, ty, x0, y0, x1, y1, &luts, blend);
        return;
    }

    double ixx, ixy, iyx, iyy, itx, ity;
    if (!try_inverse(m_xx, m_xy, m_yx, m_yy, m_tx, m_ty, &ixx, &ixy, &iyx, &iyy, &itx, &ity))
        return;

    int x0, y0, x1, y1;
    compute_bounds(m_xx, m_xy, m_yx, m_yy, m_tx, m_ty, width, height, dst_w, dst_h, &x0, &y0, &x1, &y1);
    if (x1 <= x0 || y1 <= y0) return;

    if (m_xy == 0.0 && m_yx == 0.0) {
        int count = x1 - x0;
        int *heap_cols = NULL;
        int *cols = s_axis_cols;
        if (count > 4096) {
            heap_cols = (int *)malloc((size_t)count * 3u * sizeof(int));
            if (!heap_cols) return;
            cols = heap_cols;
        }
        double u = (x0 + 0.5) * ixx + (y0 + 0.5) * iyx + itx;
        for (int i = 0; i < count; i++, u += ixx) {
            int slot = i * 3;
            if (!(u >= 0.0 && u < (double)width)) {
                cols[slot] = -1;
                continue;
            }
            compute_tap((double)src_x + u, src_w, &cols[slot], &cols[slot + 1], &cols[slot + 2]);
        }
        double v = (x0 + 0.5) * ixy + (y0 + 0.5) * iyy + ity;
        for (int y = y0; y < y1; y++, v += iyy) {
            if (!(v >= 0.0 && v < (double)height)) continue;
            int ya, yb, wy;
            compute_tap((double)src_y + v, src_h, &ya, &yb, &wy);
            const uint32_t *row_a = (const uint32_t *)(src + (size_t)ya * (size_t)src_w * 4u);
            const uint32_t *row_b = (const uint32_t *)(src + (size_t)yb * (size_t)src_w * 4u);
            uint8_t *drow = dst + ((size_t)y * (size_t)dst_w + (size_t)x0) * 4u;
            if (unmodulated) {
                for (int i = 0; i < count; i++) {
                    int slot = i * 3;
                    int xa = cols[slot];
                    if (xa < 0) continue;
                    uint8_t r, g, b, a;
                    sample_bilinear_rows(row_a, row_b, xa, cols[slot + 1], cols[slot + 2], wy, &r, &g, &b, &a);
                    if (a == 0u) continue;
                    blend_pixel_u8(drow + (size_t)i * 4u, r, g, b, a, SWITCH_BLEND_ALPHA);
                }
            } else {
                for (int i = 0; i < count; i++) {
                    int slot = i * 3;
                    int xa = cols[slot];
                    if (xa < 0) continue;
                    uint8_t r, g, b, a;
                    sample_bilinear_rows(row_a, row_b, xa, cols[slot + 1], cols[slot + 2], wy, &r, &g, &b, &a);
                    uint8_t sa = luts.a[a];
                    if (sa == 0u && blend != SWITCH_BLEND_COPY_ALL) continue;
                    blend_pixel_u8(drow + (size_t)i * 4u, luts.r[r], luts.g[g], luts.b[b], sa, blend);
                }
            }
        }
        free(heap_cols);
        return;
    }

    double base_px = (x0 + 0.5) * ixx + (y0 + 0.5) * iyx + itx;
    double base_py = (x0 + 0.5) * ixy + (y0 + 0.5) * iyy + ity;
    for (int y = y0; y < y1; y++, base_px += iyx, base_py += iyy) {
        double px = base_px;
        double py = base_py;
        uint8_t *drow = dst + (size_t)y * (size_t)dst_w * 4u;
        for (int x = x0; x < x1; x++, px += ixx, py += ixy) {
            if (!(px >= 0.0 && px < (double)width && py >= 0.0 && py < (double)height))
                continue;
            int xa, xb, wx, ya, yb, wy;
            compute_tap((double)src_x + px, src_w, &xa, &xb, &wx);
            compute_tap((double)src_y + py, src_h, &ya, &yb, &wy);
            uint8_t r, g, b, a;
            sample_bilinear(src, src_w, xa, xb, wx, ya, yb, wy, &r, &g, &b, &a);
            if (unmodulated) {
                if (a == 0u) continue;
                blend_pixel_u8(drow + (size_t)x * 4u, r, g, b, a, SWITCH_BLEND_ALPHA);
            } else {
                uint8_t sa = luts.a[a];
                if (sa == 0u && blend != SWITCH_BLEND_COPY_ALL) continue;
                blend_pixel_u8(drow + (size_t)x * 4u, luts.r[r], luts.g[g], luts.b[b], sa, blend);
            }
        }
    }
}

void switch_accel_blit_rgba(const SwitchBlitArgs *a)
{
    if (!a) return;
    switch_raster_blit_rgba(
        a->dst, a->dst_w, a->dst_h,
        a->src, a->src_w, a->src_h,
        a->src_x, a->src_y, a->width, a->height,
        a->m_xx, a->m_xy, a->m_yx, a->m_yy, a->m_tx, a->m_ty,
        a->tint, a->tint_strength, a->opacity,
        a->multiply_tint, a->blend);
}

void switch_raster_fill_rgba(
    uint8_t *dst, int dst_w, int dst_h,
    int width, int height,
    double m_xx, double m_xy, double m_yx, double m_yy, double m_tx, double m_ty,
    int64_t color, float opacity)
{
    if (!dst || dst_w <= 0 || dst_h <= 0 || width <= 0 || height <= 0)
        return;
    float op = opacity < 0.0f ? 0.0f : (opacity > 1.0f ? 1.0f : opacity);
    uint8_t a = fragment_unorm(op * 255.0f);
    if (a == 0u) return;

    uint8_t r = (uint8_t)((color >> 16) & 255);
    uint8_t g = (uint8_t)((color >> 8) & 255);
    uint8_t b = (uint8_t)(color & 255);

    int tx = 0, ty = 0;
    if (try_integer_translation(m_xx, m_xy, m_yx, m_yy, m_tx, m_ty, &tx, &ty)) {
        int x0 = tx > 0 ? tx : 0;
        int y0 = ty > 0 ? ty : 0;
        int64_t ex = (int64_t)tx + (int64_t)width;
        int64_t ey = (int64_t)ty + (int64_t)height;
        int x1 = ex < (int64_t)dst_w ? (int)ex : dst_w;
        int y1 = ey < (int64_t)dst_h ? (int)ey : dst_h;
        int span_w = x1 - x0;
        if (span_w <= 0 || y1 <= y0) return;

        if (a == 255u) {
            uint32_t packed = (uint32_t)r | ((uint32_t)g << 8) | ((uint32_t)b << 16) | 0xff000000u;
#ifdef __ARM_NEON
            uint32x4_t vp = vdupq_n_u32(packed);
#endif
            for (int y = y0; y < y1; y++) {
                uint32_t *drow = (uint32_t *)(dst + ((size_t)y * (size_t)dst_w + (size_t)x0) * 4u);
                int x = 0;
#ifdef __ARM_NEON
                for (; x + 4 <= span_w; x += 4)
                    vst1q_u32(drow + x, vp);
#endif
                for (; x < span_w; x++) drow[x] = packed;
            }
            return;
        }
#ifdef __ARM_NEON
        uint16x8_t ra = vdupq_n_u16((uint16_t)r * a);
        uint16x8_t ga = vdupq_n_u16((uint16_t)g * a);
        uint16x8_t ba = vdupq_n_u16((uint16_t)b * a);
        uint16x8_t aa = vdupq_n_u16((uint16_t)a * a);
        uint8x8_t inv = vdup_n_u8((uint8_t)(255u - a));
        for (int y = y0; y < y1; y++) {
            uint8_t *drow = dst + ((size_t)y * (size_t)dst_w + (size_t)x0) * 4u;
            int x = 0;
            for (; x + 8 <= span_w; x += 8) {
                uint8x8x4_t d = vld4_u8(drow + (size_t)x * 4u);
                d.val[0] = neon_div255_round_u16(vmlal_u8(ra, d.val[0], inv));
                d.val[1] = neon_div255_round_u16(vmlal_u8(ga, d.val[1], inv));
                d.val[2] = neon_div255_round_u16(vmlal_u8(ba, d.val[2], inv));
                d.val[3] = neon_div255_round_u16(vmlal_u8(aa, d.val[3], inv));
                vst4_u8(drow + (size_t)x * 4u, d);
            }
            for (; x < span_w; x++)
                blend_pixel_u8(drow + (size_t)x * 4u, r, g, b, a, SWITCH_BLEND_ALPHA);
        }
#else
        for (int y = y0; y < y1; y++) {
            uint8_t *drow = dst + ((size_t)y * (size_t)dst_w + (size_t)x0) * 4u;
            for (int x = 0; x < span_w; x++)
                blend_pixel_u8(drow + (size_t)x * 4u, r, g, b, a, SWITCH_BLEND_ALPHA);
        }
#endif
        return;
    }

    double ixx, ixy, iyx, iyy, itx, ity;
    if (!try_inverse(m_xx, m_xy, m_yx, m_yy, m_tx, m_ty, &ixx, &ixy, &iyx, &iyy, &itx, &ity))
        return;

    int x0, y0, x1, y1;
    compute_bounds(m_xx, m_xy, m_yx, m_yy, m_tx, m_ty, width, height, dst_w, dst_h, &x0, &y0, &x1, &y1);
    if (x1 <= x0 || y1 <= y0) return;

    if (m_xy == 0.0 && m_yx == 0.0 && (x1 - x0) <= 4096) {
        int count = x1 - x0;
        uint8_t included[4096];
        double u = (x0 + 0.5) * ixx + (y0 + 0.5) * iyx + itx;
        for (int i = 0; i < count; i++, u += ixx)
            included[i] = (u >= 0.0 && u < (double)width) ? 1u : 0u;
        double v = (x0 + 0.5) * ixy + (y0 + 0.5) * iyy + ity;
        for (int y = y0; y < y1; y++, v += iyy) {
            if (v < 0.0 || v >= (double)height) continue;
            uint8_t *drow = dst + ((size_t)y * (size_t)dst_w + (size_t)x0) * 4u;
            for (int i = 0; i < count; i++) {
                if (included[i])
                    blend_pixel_u8(drow + (size_t)i * 4u, r, g, b, a, SWITCH_BLEND_ALPHA);
            }
        }
        return;
    }

    double base_px = (x0 + 0.5) * ixx + (y0 + 0.5) * iyx + itx;
    double base_py = (x0 + 0.5) * ixy + (y0 + 0.5) * iyy + ity;
    for (int y = y0; y < y1; y++, base_px += iyx, base_py += iyy) {
        double px = base_px, py = base_py;
        uint8_t *drow = dst + (size_t)y * (size_t)dst_w * 4u;
        for (int x = x0; x < x1; x++, px += ixx, py += ixy) {
            if (px >= 0.0 && px < (double)width && py >= 0.0 && py < (double)height)
                blend_pixel_u8(drow + (size_t)x * 4u, r, g, b, a, SWITCH_BLEND_ALPHA);
        }
    }
}

void switch_accel_fill_rgba(const SwitchFillArgs *a)
{
    if (!a) return;
    switch_raster_fill_rgba(
        a->dst, a->dst_w, a->dst_h,
        a->width, a->height,
        a->m_xx, a->m_xy, a->m_yx, a->m_yy, a->m_tx, a->m_ty,
        a->color, a->opacity);
}

// ---- Native Polygon Rasterizer (matches SoftwareAffineRasterizer.Polygons.cs) ----

static inline int64_t poly_snap(float coord)
{
    double scaled = rint((double)coord * (double)POLY_SUBPIXEL_ONE);
    const double lim = (double)(1LL << 30);
    if (scaled < -lim) scaled = -lim;
    if (scaled > lim) scaled = lim;
    return (int64_t)scaled;
}

static inline int poly_top_left(int64_t dx, int64_t dy)
{
    return (dy < 0) || (dy == 0 && dx > 0);
}

static inline float poly_channel(uint32_t a, uint32_t b, uint32_t c, int shift, double wa, double wb, double wc)
{
    double v = (double)((a >> shift) & 0xffu) * wa
             + (double)((b >> shift) & 0xffu) * wb
             + (double)((c >> shift) & 0xffu) * wc;
    if (v <= 0.0) return 0.0f;
    if (v >= 255.0) return 255.0f;
    return (float)v;
}

static inline void poly_sample_clamped(const uint8_t *tex, int w, int h, double u, double v,
                                       uint8_t *r, uint8_t *g, uint8_t *b, uint8_t *a)
{
    int xa, xb, wx, ya, yb, wy;
    compute_tap(u * (double)w, w, &xa, &xb, &wx);
    compute_tap(v * (double)h, h, &ya, &yb, &wy);
    sample_bilinear(tex, w, xa, xb, wx, ya, yb, wy, r, g, b, a);
}

static inline void poly_blend(uint8_t *d, uint8_t r, uint8_t g, uint8_t b, uint8_t a, int blend)
{
    switch (blend) {
    case SWITCH_POLY_BLEND_REPLACE:
        d[0] = r; d[1] = g; d[2] = b; d[3] = a;
        return;
    case SWITCH_POLY_BLEND_ADDITIVE:
        if (a != 0u) blend_pixel_u8(d, r, g, b, a, SWITCH_BLEND_ADDITIVE);
        return;
    case SWITCH_POLY_BLEND_SUBTRACTIVE:
        if (a != 0u) blend_pixel_u8(d, r, g, b, a, SWITCH_BLEND_SUBTRACTIVE);
        return;
    default:
        if (a != 0u) blend_pixel_u8(d, r, g, b, a, SWITCH_BLEND_ALPHA);
        return;
    }
}

static void draw_triangle(
    uint8_t *restrict dst, int dst_w, int dst_h,
    SwitchPolygonVertex a, SwitchPolygonVertex b, SwitchPolygonVertex c,
    int blend, float alpha_scale,
    const uint8_t *first, int first_w, int first_h,
    const uint8_t *second, int second_w, int second_h)
{
    int64_t ax = poly_snap(a.x), ay = poly_snap(a.y);
    int64_t bx = poly_snap(b.x), by = poly_snap(b.y);
    int64_t cx = poly_snap(c.x), cy = poly_snap(c.y);
    int64_t area = (bx - ax) * (cy - ay) - (by - ay) * (cx - ax);
    if (area == 0) return;
    if (area < 0) {
        SwitchPolygonVertex tv = b; b = c; c = tv;
        int64_t tx = bx; bx = cx; cx = tx;
        int64_t ty = by; by = cy; cy = ty;
        area = -area;
    }

    int64_t min_x = ax < bx ? (ax < cx ? ax : cx) : (bx < cx ? bx : cx);
    int64_t min_y = ay < by ? (ay < cy ? ay : cy) : (by < cy ? by : cy);
    int64_t max_x = ax > bx ? (ax > cx ? ax : cx) : (bx > cx ? bx : cx);
    int64_t max_y = ay > by ? (ay > cy ? ay : cy) : (by > cy ? by : cy);

    int64_t x0l = min_x >> POLY_SUBPIXEL_BITS;
    int64_t y0l = min_y >> POLY_SUBPIXEL_BITS;
    int64_t x1l = max_x >> POLY_SUBPIXEL_BITS;
    int64_t y1l = max_y >> POLY_SUBPIXEL_BITS;
    int x0 = x0l > 0 ? (int)x0l : 0;
    int y0 = y0l > 0 ? (int)y0l : 0;
    int x1 = x1l < (int64_t)(dst_w - 1) ? (int)x1l : (dst_w - 1);
    int y1 = y1l < (int64_t)(dst_h - 1) ? (int)y1l : (dst_h - 1);
    if (x1 < x0 || y1 < y0) return;

    int64_t min_ab = poly_top_left(bx - ax, by - ay) ? 0 : 1;
    int64_t min_bc = poly_top_left(cx - bx, cy - by) ? 0 : 1;
    int64_t min_ca = poly_top_left(ax - cx, ay - cy) ? 0 : 1;
    double inv_area = 1.0 / (double)area;

    int64_t ab_step_x = -(by - ay) << POLY_SUBPIXEL_BITS;
    int64_t ab_step_y =  (bx - ax) << POLY_SUBPIXEL_BITS;
    int64_t bc_step_x = -(cy - by) << POLY_SUBPIXEL_BITS;
    int64_t bc_step_y =  (cx - bx) << POLY_SUBPIXEL_BITS;
    int64_t ca_step_x = -(ay - cy) << POLY_SUBPIXEL_BITS;
    int64_t ca_step_y =  (ax - cx) << POLY_SUBPIXEL_BITS;

    int64_t px0 = ((int64_t)x0 << POLY_SUBPIXEL_BITS) + POLY_SUBPIXEL_ONE / 2;
    int64_t py0 = ((int64_t)y0 << POLY_SUBPIXEL_BITS) + POLY_SUBPIXEL_ONE / 2;
    int64_t ab_row = (bx - ax) * (py0 - ay) - (by - ay) * (px0 - ax);
    int64_t bc_row = (cx - bx) * (py0 - by) - (cy - by) * (px0 - bx);
    int64_t ca_row = (ax - cx) * (py0 - cy) - (ay - cy) * (px0 - cx);

    uint32_t ca_col = a.argb, cb_col = b.argb, cc_col = c.argb;
    if (ca_col == cb_col && cb_col == cc_col) {
        float flat_a = (float)((ca_col >> 24) & 0xffu);
        float flat_r = (float)((ca_col >> 16) & 0xffu);
        float flat_g = (float)((ca_col >> 8) & 0xffu);
        float flat_b = (float)(ca_col & 0xffu);

        if (!first) {
            uint8_t fr = fragment_unorm(flat_r);
            uint8_t fg = fragment_unorm(flat_g);
            uint8_t fb = fragment_unorm(flat_b);
            uint8_t fa = fragment_unorm(flat_a * alpha_scale);
            if (fa == 0u && blend != SWITCH_POLY_BLEND_REPLACE) return;
            for (int y = y0; y <= y1; y++) {
                int64_t ab = ab_row, bc = bc_row, ca2 = ca_row;
                uint8_t *drow = dst + (size_t)y * (size_t)dst_w * 4u;
                int entered = 0;
                for (int x = x0; x <= x1; x++) {
                    if (ab >= min_ab && bc >= min_bc && ca2 >= min_ca) {
                        entered = 1;
                        poly_blend(drow + (size_t)x * 4u, fr, fg, fb, fa, blend);
                    } else if (entered) break;
                    ab += ab_step_x; bc += bc_step_x; ca2 += ca_step_x;
                }
                ab_row += ab_step_y; bc_row += bc_step_y; ca_row += ca_step_y;
            }
            return;
        }

        if (flat_a == 0.0f && blend != SWITCH_POLY_BLEND_REPLACE) return;
        double du_dx = ((double)a.u * (double)bc_step_x + (double)b.u * (double)ca_step_x + (double)c.u * (double)ab_step_x) * inv_area;
        double dv_dx = ((double)a.v * (double)bc_step_x + (double)b.v * (double)ca_step_x + (double)c.v * (double)ab_step_x) * inv_area;

        if (!second) {
            int white_rgb = ((ca_col & 0x00ffffffu) == 0x00ffffffu);
            int unit_a = (flat_a == 255.0f && alpha_scale == 1.0f);
            uint8_t r_lut[256], g_lut[256], b_lut[256], a_lut[256];
            if (!white_rgb) {
                for (int i = 0; i < 256; i++) {
                    r_lut[i] = fragment_unorm((float)i * flat_r / 255.0f);
                    g_lut[i] = fragment_unorm((float)i * flat_g / 255.0f);
                    b_lut[i] = fragment_unorm((float)i * flat_b / 255.0f);
                }
            }
            if (!unit_a) {
                for (int i = 0; i < 256; i++)
                    a_lut[i] = fragment_unorm(((float)i * flat_a / 255.0f) * alpha_scale);
            }
            double du_w_dx = du_dx * (double)first_w;
            double dv_h_dx = dv_dx * (double)first_h;
            for (int y = y0; y <= y1; y++) {
                int64_t ab = ab_row, bc = bc_row, ca2 = ca_row;
                double u_w = ((double)a.u * (double)bc_row + (double)b.u * (double)ca_row + (double)c.u * (double)ab_row) * inv_area * (double)first_w;
                double v_h = ((double)a.v * (double)bc_row + (double)b.v * (double)ca_row + (double)c.v * (double)ab_row) * inv_area * (double)first_h;
                uint8_t *drow = dst + (size_t)y * (size_t)dst_w * 4u;
                int entered = 0;
                for (int x = x0; x <= x1; x++) {
                    if (ab >= min_ab && bc >= min_bc && ca2 >= min_ca) {
                        entered = 1;
                        int xa, xb, wx, ya, yb, wy;
                        compute_tap(u_w, first_w, &xa, &xb, &wx);
                        compute_tap(v_h, first_h, &ya, &yb, &wy);
                        uint8_t r0, g0, b0, a0;
                        sample_bilinear(first, first_w, xa, xb, wx, ya, yb, wy, &r0, &g0, &b0, &a0);
                        uint8_t fa = unit_a ? a0 : a_lut[a0];
                        if (fa != 0u || blend == SWITCH_POLY_BLEND_REPLACE) {
                            uint8_t fr = white_rgb ? r0 : r_lut[r0];
                            uint8_t fg = white_rgb ? g0 : g_lut[g0];
                            uint8_t fb = white_rgb ? b0 : b_lut[b0];
                            poly_blend(drow + (size_t)x * 4u, fr, fg, fb, fa, blend);
                        }
                    } else if (entered) break;
                    ab += ab_step_x; bc += bc_step_x; ca2 += ca_step_x;
                    u_w += du_w_dx; v_h += dv_h_dx;
                }
                ab_row += ab_step_y; bc_row += bc_step_y; ca_row += ca_step_y;
            }
            return;
        }

        for (int y = y0; y <= y1; y++) {
            int64_t ab = ab_row, bc = bc_row, ca2 = ca_row;
            double u = ((double)a.u * (double)bc_row + (double)b.u * (double)ca_row + (double)c.u * (double)ab_row) * inv_area;
            double v = ((double)a.v * (double)bc_row + (double)b.v * (double)ca_row + (double)c.v * (double)ab_row) * inv_area;
            uint8_t *drow = dst + (size_t)y * (size_t)dst_w * 4u;
            int entered = 0;
            for (int x = x0; x <= x1; x++) {
                if (ab >= min_ab && bc >= min_bc && ca2 >= min_ca) {
                    entered = 1;
                    uint8_t r0, g0, b0, a0, sr, sg, sb, sa;
                    poly_sample_clamped(first, first_w, first_h, u, v, &r0, &g0, &b0, &a0);
                    poly_sample_clamped(second, second_w, second_h, u, v, &sr, &sg, &sb, &sa);
                    float over = (float)sa / 255.0f, under = 1.0f - over;
                    float tr = (float)sr * over + (float)r0 * under;
                    float tg = (float)sg * over + (float)g0 * under;
                    float tb = (float)sb * over + (float)b0 * under;
                    float ta = (float)sa * over + (float)a0 * under;
                    poly_blend(drow + (size_t)x * 4u,
                               fragment_unorm(tr * flat_r / 255.0f),
                               fragment_unorm(tg * flat_g / 255.0f),
                               fragment_unorm(tb * flat_b / 255.0f),
                               fragment_unorm((ta * flat_a / 255.0f) * alpha_scale),
                               blend);
                } else if (entered) break;
                ab += ab_step_x; bc += bc_step_x; ca2 += ca_step_x;
                u += du_dx; v += dv_dx;
            }
            ab_row += ab_step_y; bc_row += bc_step_y; ca_row += ca_step_y;
        }
        return;
    }

    double g_du_dx = first ? ((double)a.u * (double)bc_step_x + (double)b.u * (double)ca_step_x + (double)c.u * (double)ab_step_x) * inv_area : 0.0;
    double g_dv_dx = first ? ((double)a.v * (double)bc_step_x + (double)b.v * (double)ca_step_x + (double)c.v * (double)ab_step_x) * inv_area : 0.0;
    for (int y = y0; y <= y1; y++) {
        int64_t ab = ab_row, bc = bc_row, ca2 = ca_row;
        double u = first ? ((double)a.u * (double)bc_row + (double)b.u * (double)ca_row + (double)c.u * (double)ab_row) * inv_area : 0.0;
        double v = first ? ((double)a.v * (double)bc_row + (double)b.v * (double)ca_row + (double)c.v * (double)ab_row) * inv_area : 0.0;
        uint8_t *drow = dst + (size_t)y * (size_t)dst_w * 4u;
        int entered = 0;
        for (int x = x0; x <= x1; x++) {
            if (ab >= min_ab && bc >= min_bc && ca2 >= min_ca) {
                entered = 1;
                double wa = (double)bc * inv_area, wb = (double)ca2 * inv_area, wc = (double)ab * inv_area;
                float alpha = poly_channel(ca_col, cb_col, cc_col, 24, wa, wb, wc);
                float red   = poly_channel(ca_col, cb_col, cc_col, 16, wa, wb, wc);
                float green = poly_channel(ca_col, cb_col, cc_col, 8,  wa, wb, wc);
                float blue  = poly_channel(ca_col, cb_col, cc_col, 0,  wa, wb, wc);
                if (first) {
                    uint8_t r0, g0, b0, a0;
                    poly_sample_clamped(first, first_w, first_h, u, v, &r0, &g0, &b0, &a0);
                    float tr = (float)r0, tg = (float)g0, tb = (float)b0, ta = (float)a0;
                    if (second) {
                        uint8_t sr, sg, sb, sa;
                        poly_sample_clamped(second, second_w, second_h, u, v, &sr, &sg, &sb, &sa);
                        float over = (float)sa / 255.0f, under = 1.0f - over;
                        tr = (float)sr * over + tr * under;
                        tg = (float)sg * over + tg * under;
                        tb = (float)sb * over + tb * under;
                        ta = (float)sa * over + ta * under;
                    }
                    red   = tr * red / 255.0f;
                    green = tg * green / 255.0f;
                    blue  = tb * blue / 255.0f;
                    alpha = ta * alpha / 255.0f;
                }
                poly_blend(drow + (size_t)x * 4u,
                           fragment_unorm(red), fragment_unorm(green), fragment_unorm(blue),
                           fragment_unorm(alpha * alpha_scale), blend);
            } else if (entered) break;
            ab += ab_step_x; bc += bc_step_x; ca2 += ca_step_x;
            u += g_du_dx; v += g_dv_dx;
        }
        ab_row += ab_step_y; bc_row += bc_step_y; ca_row += ca_step_y;
    }
}

void switch_accel_draw_polygon(const SwitchPolygonArgs *args)
{
    if (!args || !args->dst || !args->vertices || args->dst_w <= 0 || args->dst_h <= 0 || args->vertex_count < 3)
        return;
    float alpha_scale = args->opacity < 0.0f ? 0.0f : (args->opacity > 1.0f ? 1.0f : args->opacity);
    if (alpha_scale == 0.0f && args->blend != SWITCH_POLY_BLEND_REPLACE)
        return;

    const uint8_t *first = args->first;
    int first_w = args->first_w, first_h = args->first_h;
    const uint8_t *second = args->second;
    int second_w = args->second_w, second_h = args->second_h;
    if (!first || first_w <= 0 || first_h <= 0) {
        first = second; first_w = second_w; first_h = second_h;
        second = NULL; second_w = 0; second_h = 0;
    }
    if (second && (second_w <= 0 || second_h <= 0)) second = NULL;
    if (first && (first_w <= 0 || first_h <= 0)) first = NULL;

    for (int i = 0; i + 2 < args->vertex_count; i += 3) {
        draw_triangle(args->dst, args->dst_w, args->dst_h,
                      args->vertices[i], args->vertices[i + 1], args->vertices[i + 2],
                      args->blend, alpha_scale,
                      first, first_w, first_h,
                      second, second_w, second_h);
    }
}

// ---- Buffer Kernels ----

void switch_raster_bake_colorkey(uint8_t *px, int length, int64_t color_key)
{
    if (!px || length < 4) return;
    uint32_t key_rgb = (uint32_t)(((color_key >> 16) & 0xff)
                                | (((color_key >> 8) & 0xff) << 8)
                                | ((color_key & 0xff) << 16));
    uint32_t *words = (uint32_t *)px;
    int count = length >> 2;
    int i = 0;
#ifdef __ARM_NEON
    uint32x4_t vmask = vdupq_n_u32(0x00ffffffu);
    uint32x4_t vkey = vdupq_n_u32(key_rgb);
    for (; i + 4 <= count; i += 4) {
        uint32x4_t w = vld1q_u32(words + i);
        uint32x4_t eq = vceqq_u32(vandq_u32(w, vmask), vkey);
        vst1q_u32(words + i, vbslq_u32(eq, vkey, w));
    }
#endif
    for (; i < count; i++) {
        if ((words[i] & 0x00ffffffu) == key_rgb)
            words[i] = key_rgb;
    }
}

void switch_raster_blend_transition(uint8_t *target, const uint8_t *source, int length, int alpha)
{
    if (!target || !source || length < 4) return;
    if (alpha < 0) alpha = 0;
    if (alpha > 256) alpha = 256;
    int keep = 256 - alpha;
    int n = length & ~3;
    int i = 0;
#ifdef __ARM_NEON
    if (alpha < 256 && keep < 256) {
        uint8x8_t va = vdup_n_u8((uint8_t)alpha);
        uint8x8_t vk = vdup_n_u8((uint8_t)keep);
        uint8x8_t v255 = vdup_n_u8(255);
        for (; i + 32 <= n; i += 32) {
            uint8x8x4_t s = vld4_u8(source + i);
            uint8x8x4_t t = vld4_u8(target + i);
            t.val[0] = vshrn_n_u16(vmlal_u8(vmull_u8(s.val[0], vk), t.val[0], va), 8);
            t.val[1] = vshrn_n_u16(vmlal_u8(vmull_u8(s.val[1], vk), t.val[1], va), 8);
            t.val[2] = vshrn_n_u16(vmlal_u8(vmull_u8(s.val[2], vk), t.val[2], va), 8);
            t.val[3] = v255;
            vst4_u8(target + i, t);
        }
    }
#endif
    for (; i < n; i += 4) {
        target[i]     = (uint8_t)((source[i]     * keep + target[i]     * alpha) >> 8);
        target[i + 1] = (uint8_t)((source[i + 1] * keep + target[i + 1] * alpha) >> 8);
        target[i + 2] = (uint8_t)((source[i + 2] * keep + target[i + 2] * alpha) >> 8);
        target[i + 3] = 255u;
    }
}

// ---- Direct Framebuffer Present & Lightweight 5x7 Bitmap FPS HUD ----

static inline void put_fb_pixel(uint8_t *fb, int fb_w, int fb_h, int fb_stride, int x, int y, uint32_t abgr)
{
    if ((unsigned)x >= (unsigned)fb_w || (unsigned)y >= (unsigned)fb_h)
        return;
    *(uint32_t *)(fb + (size_t)y * (size_t)fb_stride + (size_t)x * 4u) = abgr;
}

static void draw_fb_rect_outline(uint8_t *fb, int fb_w, int fb_h, int fb_stride,
                                 int x, int y, int w, int h, uint32_t abgr)
{
    for (int i = 0; i < w; i++) {
        put_fb_pixel(fb, fb_w, fb_h, fb_stride, x + i, y, abgr);
        put_fb_pixel(fb, fb_w, fb_h, fb_stride, x + i, y + h - 1, abgr);
    }
    for (int j = 0; j < h; j++) {
        put_fb_pixel(fb, fb_w, fb_h, fb_stride, x, y + j, abgr);
        put_fb_pixel(fb, fb_w, fb_h, fb_stride, x + w - 1, y + j, abgr);
    }
}

static void draw_fb_crosshair(uint8_t *fb, int fb_w, int fb_h, int fb_stride, int px, int py)
{
    const uint32_t dark  = 0xff32231eu;
    const uint32_t white = 0xffffffffu;
    draw_fb_rect_outline(fb, fb_w, fb_h, fb_stride, px - 7, py - 1, 15, 3, dark);
    draw_fb_rect_outline(fb, fb_w, fb_h, fb_stride, px - 1, py - 7, 3, 15, dark);
    for (int x = px - 6; x <= px + 6; x++)
        put_fb_pixel(fb, fb_w, fb_h, fb_stride, x, py, white);
    for (int y = py - 6; y <= py + 6; y++)
        put_fb_pixel(fb, fb_w, fb_h, fb_stride, px, y, white);
}

// Track up to 4 triple-buffered framebuffer pointers whose static letterbox bars are already black.
static struct {
    const uint8_t *fb[4];
    int count;
    int fb_w, fb_h, vp_x, vp_y, vp_w, vp_h;
} s_lb_cache;

void switch_raster_present_reset_letterbox_cache(void)
{
    s_lb_cache.count = 0;
}

void switch_raster_present_invalidate_letterbox(const uint8_t *fb)
{
    if (!fb) {
        s_lb_cache.count = 0;
        return;
    }
    for (int i = 0; i < s_lb_cache.count; i++) {
        if (s_lb_cache.fb[i] == fb) {
            s_lb_cache.fb[i] = s_lb_cache.fb[--s_lb_cache.count];
            return;
        }
    }
}

static int letterbox_already_cleared(const uint8_t *fb, int fb_w, int fb_h, int vp_x, int vp_y, int vp_w, int vp_h)
{
    if (s_lb_cache.fb_w != fb_w || s_lb_cache.fb_h != fb_h ||
        s_lb_cache.vp_x != vp_x || s_lb_cache.vp_y != vp_y ||
        s_lb_cache.vp_w != vp_w || s_lb_cache.vp_h != vp_h) {
        s_lb_cache.fb_w = fb_w;
        s_lb_cache.fb_h = fb_h;
        s_lb_cache.vp_x = vp_x;
        s_lb_cache.vp_y = vp_y;
        s_lb_cache.vp_w = vp_w;
        s_lb_cache.vp_h = vp_h;
        s_lb_cache.count = 0;
        return 0;
    }
    for (int i = 0; i < s_lb_cache.count; i++) {
        if (s_lb_cache.fb[i] == fb)
            return 1;
    }
    return 0;
}

static void letterbox_mark_cleared(const uint8_t *fb)
{
    for (int i = 0; i < s_lb_cache.count; i++) {
        if (s_lb_cache.fb[i] == fb)
            return;
    }
    if (s_lb_cache.count < 4)
        s_lb_cache.fb[s_lb_cache.count++] = fb;
}

void switch_raster_present_rgba(
    uint8_t *fb_pixels, int fb_w, int fb_h, int fb_stride,
    const uint8_t *src_pixels, int src_w, int src_h,
    int vp_x, int vp_y, int vp_w, int vp_h,
    int cursor_visible, int pointer_x, int pointer_y)
{
    if (!fb_pixels || !src_pixels || fb_w <= 0 || fb_h <= 0 || fb_stride < fb_w * 4 ||
        src_w <= 0 || src_h <= 0 || vp_w <= 0 || vp_h <= 0)
        return;

    // 1:1 native 1280x720 fast path: single memcpy per row (or whole frame if contiguous).
    if (src_w == fb_w && src_h == fb_h && vp_x == 0 && vp_y == 0 && vp_w == fb_w && vp_h == fb_h) {
        size_t row_bytes = (size_t)fb_w * 4u;
        if ((size_t)fb_stride == row_bytes) {
            memcpy(fb_pixels, src_pixels, row_bytes * (size_t)fb_h);
        } else {
            for (int y = 0; y < fb_h; y++)
                memcpy(fb_pixels + (size_t)y * (size_t)fb_stride,
                       src_pixels + (size_t)y * row_bytes, row_bytes);
        }
        if (cursor_visible)
            draw_fb_crosshair(fb_pixels, fb_w, fb_h, fb_stride, pointer_x, pointer_y);
        return;
    }

    int dst_x0 = vp_x > 0 ? vp_x : 0;
    int dst_y0 = vp_y > 0 ? vp_y : 0;
    int dst_x1 = (vp_x + vp_w) < fb_w ? (vp_x + vp_w) : fb_w;
    int dst_y1 = (vp_y + vp_h) < fb_h ? (vp_y + vp_h) : fb_h;
    size_t fb_row_bytes = (size_t)fb_w * 4u;

    int crosshair_outside_vp = cursor_visible &&
        (pointer_x - 7 < dst_x0 || pointer_x + 7 >= dst_x1 ||
         pointer_y - 7 < dst_y0 || pointer_y + 7 >= dst_y1);

    int clear_bars = !letterbox_already_cleared(fb_pixels, fb_w, fb_h, vp_x, vp_y, vp_w, vp_h);
    // If cursor is visible near/inside letterbox bars, clear bars so crosshair never ghosts outside viewport.
    if (crosshair_outside_vp) {
        clear_bars = 1;
    }

    if (clear_bars) {
        for (int y = 0; y < dst_y0; y++)
            memset(fb_pixels + (size_t)y * (size_t)fb_stride, 0, fb_row_bytes);
        for (int y = dst_y1; y < fb_h; y++)
            memset(fb_pixels + (size_t)y * (size_t)fb_stride, 0, fb_row_bytes);
    }

    int span_w = dst_x1 - dst_x0;
    if (span_w > 0 && dst_y1 > dst_y0) {
        static int s_cached_src_w = 0, s_cached_vp_x = 0, s_cached_vp_w = 0, s_cached_x0 = 0, s_cached_span = 0;
        static uint16_t s_x_lut[1920];
        uint16_t *x_lut = s_x_lut;
        uint16_t *heap_lut = NULL;
        if (span_w > 1920) {
            heap_lut = (uint16_t *)malloc((size_t)span_w * sizeof(uint16_t));
            if (!heap_lut) return;
            x_lut = heap_lut;
            for (int i = 0; i < span_w; i++) {
                int sx = (int)(((int64_t)(dst_x0 + i - vp_x) * (int64_t)src_w) / (int64_t)vp_w);
                if (sx < 0) sx = 0;
                if (sx >= src_w) sx = src_w - 1;
                x_lut[i] = (uint16_t)sx;
            }
        } else if (s_cached_src_w != src_w || s_cached_vp_x != vp_x || s_cached_vp_w != vp_w ||
                   s_cached_x0 != dst_x0 || s_cached_span != span_w) {
            for (int i = 0; i < span_w; i++) {
                int sx = (int)(((int64_t)(dst_x0 + i - vp_x) * (int64_t)src_w) / (int64_t)vp_w);
                if (sx < 0) sx = 0;
                if (sx >= src_w) sx = src_w - 1;
                x_lut[i] = (uint16_t)sx;
            }
            s_cached_src_w = src_w;
            s_cached_vp_x = vp_x;
            s_cached_vp_w = vp_w;
            s_cached_x0 = dst_x0;
            s_cached_span = span_w;
        }

        int last_sy = -1;
        uint8_t *last_dst_row = NULL;
        size_t left_pad_bytes = (size_t)dst_x0 * 4u;
        size_t right_pad_bytes = (size_t)(fb_w - dst_x1) * 4u;
        size_t span_bytes = (size_t)span_w * 4u;

        for (int y = dst_y0; y < dst_y1; y++) {
            uint8_t *dst_line = fb_pixels + (size_t)y * (size_t)fb_stride;
            if (clear_bars) {
                if (left_pad_bytes > 0)
                    memset(dst_line, 0, left_pad_bytes);
                if (right_pad_bytes > 0)
                    memset(dst_line + (size_t)dst_x1 * 4u, 0, right_pad_bytes);
            }

            int sy = (int)(((int64_t)(y - vp_y) * (int64_t)src_h) / (int64_t)vp_h);
            if (sy < 0) sy = 0;
            if (sy >= src_h) sy = src_h - 1;

            uint8_t *dst_span = dst_line + left_pad_bytes;
            if (sy == last_sy && last_dst_row != NULL) {
                memcpy(dst_span, last_dst_row, span_bytes);
            } else {
                const uint32_t *src_row = (const uint32_t *)(src_pixels + (size_t)sy * (size_t)src_w * 4u);
                uint32_t *dst_u32 = (uint32_t *)dst_span;
                int i = 0;
                for (; i + 4 <= span_w; i += 4) {
                    dst_u32[i]     = src_row[x_lut[i]];
                    dst_u32[i + 1] = src_row[x_lut[i + 1]];
                    dst_u32[i + 2] = src_row[x_lut[i + 2]];
                    dst_u32[i + 3] = src_row[x_lut[i + 3]];
                }
                for (; i < span_w; i++)
                    dst_u32[i] = src_row[x_lut[i]];
                last_sy = sy;
                last_dst_row = dst_span;
            }
        }
        free(heap_lut);
    }
    if (crosshair_outside_vp)
        switch_raster_present_invalidate_letterbox(fb_pixels);
    else if (clear_bars)
        letterbox_mark_cleared(fb_pixels);

    if (cursor_visible)
        draw_fb_crosshair(fb_pixels, fb_w, fb_h, fb_stride, pointer_x, pointer_y);
}

// Compact 5x7 monochrome glyphs for uppercase ASCII, digits, and HUD punctuation.
static const uint8_t *hud_glyph_rows(char ch)
{
    static const uint8_t g_space[7] = {0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00};
    static const uint8_t g_dot[7]   = {0x00, 0x00, 0x00, 0x00, 0x00, 0x0c, 0x0c};
    static const uint8_t g_colon[7] = {0x00, 0x0c, 0x0c, 0x00, 0x0c, 0x0c, 0x00};
    static const uint8_t g_pipe[7]  = {0x04, 0x04, 0x04, 0x04, 0x04, 0x04, 0x04};
    static const uint8_t g_slash[7] = {0x01, 0x02, 0x02, 0x04, 0x08, 0x08, 0x10};
    static const uint8_t g_dash[7]  = {0x00, 0x00, 0x00, 0x1f, 0x00, 0x00, 0x00};
    static const uint8_t g_digits[10][7] = {
        {0x0e, 0x11, 0x13, 0x15, 0x19, 0x11, 0x0e}, // 0
        {0x04, 0x0c, 0x04, 0x04, 0x04, 0x04, 0x0e}, // 1
        {0x0e, 0x11, 0x01, 0x06, 0x08, 0x10, 0x1f}, // 2
        {0x1e, 0x01, 0x01, 0x0e, 0x01, 0x01, 0x1e}, // 3
        {0x02, 0x06, 0x0a, 0x12, 0x1f, 0x02, 0x02}, // 4
        {0x1f, 0x10, 0x1e, 0x01, 0x01, 0x11, 0x0e}, // 5
        {0x06, 0x08, 0x10, 0x1e, 0x11, 0x11, 0x0e}, // 6
        {0x1f, 0x01, 0x02, 0x04, 0x08, 0x08, 0x08}, // 7
        {0x0e, 0x11, 0x11, 0x0e, 0x11, 0x11, 0x0e}, // 8
        {0x0e, 0x11, 0x11, 0x0f, 0x01, 0x02, 0x0c}, // 9
    };
    static const uint8_t g_letters[26][7] = {
        {0x0e, 0x11, 0x11, 0x1f, 0x11, 0x11, 0x11}, // A
        {0x1e, 0x11, 0x11, 0x1e, 0x11, 0x11, 0x1e}, // B
        {0x0e, 0x11, 0x10, 0x10, 0x10, 0x11, 0x0e}, // C
        {0x1c, 0x12, 0x11, 0x11, 0x11, 0x12, 0x1c}, // D
        {0x1f, 0x10, 0x10, 0x1e, 0x10, 0x10, 0x1f}, // E
        {0x1f, 0x10, 0x10, 0x1e, 0x10, 0x10, 0x10}, // F
        {0x0e, 0x11, 0x10, 0x17, 0x11, 0x11, 0x0f}, // G
        {0x11, 0x11, 0x11, 0x1f, 0x11, 0x11, 0x11}, // H
        {0x0e, 0x04, 0x04, 0x04, 0x04, 0x04, 0x0e}, // I
        {0x07, 0x02, 0x02, 0x02, 0x12, 0x12, 0x0c}, // J
        {0x11, 0x12, 0x14, 0x18, 0x14, 0x12, 0x11}, // K
        {0x10, 0x10, 0x10, 0x10, 0x10, 0x10, 0x1f}, // L
        {0x11, 0x1b, 0x15, 0x15, 0x11, 0x11, 0x11}, // M
        {0x11, 0x19, 0x15, 0x13, 0x11, 0x11, 0x11}, // N
        {0x0e, 0x11, 0x11, 0x11, 0x11, 0x11, 0x0e}, // O
        {0x1e, 0x11, 0x11, 0x1e, 0x10, 0x10, 0x10}, // P
        {0x0e, 0x11, 0x11, 0x11, 0x15, 0x12, 0x0d}, // Q
        {0x1e, 0x11, 0x11, 0x1e, 0x14, 0x12, 0x11}, // R
        {0x0f, 0x10, 0x10, 0x0e, 0x01, 0x01, 0x1e}, // S
        {0x1f, 0x04, 0x04, 0x04, 0x04, 0x04, 0x04}, // T
        {0x11, 0x11, 0x11, 0x11, 0x11, 0x11, 0x0e}, // U
        {0x11, 0x11, 0x11, 0x11, 0x11, 0x0a, 0x04}, // V
        {0x11, 0x11, 0x11, 0x15, 0x15, 0x1b, 0x11}, // W
        {0x11, 0x11, 0x0a, 0x04, 0x0a, 0x11, 0x11}, // X
        {0x11, 0x11, 0x0a, 0x04, 0x04, 0x04, 0x04}, // Y
        {0x1f, 0x01, 0x02, 0x04, 0x08, 0x10, 0x1f}, // Z
    };
    if (ch >= '0' && ch <= '9') return g_digits[ch - '0'];
    if (ch >= 'A' && ch <= 'Z') return g_letters[ch - 'A'];
    if (ch >= 'a' && ch <= 'z') return g_letters[ch - 'a'];
    if (ch == '.') return g_dot;
    if (ch == ':') return g_colon;
    if (ch == '|') return g_pipe;
    if (ch == '/') return g_slash;
    if (ch == '-') return g_dash;
    return g_space;
}

void switch_raster_draw_hud_text(
    uint8_t *fb_pixels, int fb_w, int fb_h, int fb_stride,
    int x, int y, const char *text)
{
    if (!fb_pixels || !text || !*text || fb_w <= 0 || fb_h <= 0 || fb_stride < fb_w * 4)
        return;
    int len = (int)strlen(text);
    if (len > 80) len = 80;
    const int scale = 2;
    const int pad_x = 8, pad_y = 6;
    const int box_w = len * 6 * scale + pad_x * 2;
    const int box_h = 7 * scale + pad_y * 2;

    int bx0 = x > 0 ? x : 0;
    int by0 = y > 0 ? y : 0;
    int bx1 = (x + box_w) < fb_w ? (x + box_w) : fb_w;
    int by1 = (y + box_h) < fb_h ? (y + box_h) : fb_h;
    for (int py = by0; py < by1; py++) {
        uint8_t *row = fb_pixels + (size_t)py * (size_t)fb_stride;
        for (int px = bx0; px < bx1; px++) {
            uint8_t *p = row + (size_t)px * 4u;
            p[0] = (uint8_t)((p[0] >> 2) + 8);
            p[1] = (uint8_t)((p[1] >> 2) + 10);
            p[2] = (uint8_t)((p[2] >> 2) + 16);
            p[3] = 255u;
        }
    }

    const uint32_t fg = 0xff7dffb8u; // Crisp mint green ABGR (R=184, G=255, B=125)
    for (int i = 0; i < len; i++) {
        const uint8_t *rows = hud_glyph_rows(text[i]);
        int gx = x + pad_x + i * 6 * scale;
        int gy = y + pad_y;
        for (int ry = 0; ry < 7; ry++) {
            uint8_t bits = rows[ry];
            for (int rx = 0; rx < 5; rx++) {
                if (bits & (1u << (4 - rx))) {
                    for (int sy = 0; sy < scale; sy++)
                        for (int sx = 0; sx < scale; sx++)
                            put_fb_pixel(fb_pixels, fb_w, fb_h, fb_stride, gx + rx * scale + sx, gy + ry * scale + sy, fg);
                }
            }
        }
    }
    if (s_lb_cache.count > 0 &&
        (bx0 < s_lb_cache.vp_x || bx1 > s_lb_cache.vp_x + s_lb_cache.vp_w ||
         by0 < s_lb_cache.vp_y || by1 > s_lb_cache.vp_y + s_lb_cache.vp_h)) {
        switch_raster_present_invalidate_letterbox(fb_pixels);
    }
}
