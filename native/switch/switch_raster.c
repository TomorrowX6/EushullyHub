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
    *weight = (int)rint((centred - fl) * (double)WEIGHT_ONE);
    int last = size - 1;
    *first = idx < 0 ? 0 : (idx > last ? last : idx);
    int next = idx + 1;
    *second = next < 0 ? 0 : (next > last ? last : next);
}

static inline void sample_bilinear(
    const uint8_t *restrict src, int src_w,
    int xa, int xb, int wx, int ya, int yb, int wy,
    uint8_t *r, uint8_t *g, uint8_t *b, uint8_t *a)
{
    const uint8_t *p00 = src + ((size_t)ya * (size_t)src_w + (size_t)xa) * 4u;
    const uint8_t *p10 = src + ((size_t)ya * (size_t)src_w + (size_t)xb) * 4u;
    const uint8_t *p01 = src + ((size_t)yb * (size_t)src_w + (size_t)xa) * 4u;
    const uint8_t *p11 = src + ((size_t)yb * (size_t)src_w + (size_t)xb) * 4u;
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

// Blend `count` RGBA pixels (src over dst) where every pixel uses its own src alpha (unmodulated).
// Processes 8 pixels per NEON iteration for semi-transparent runs.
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

// Blend `count` RGBA pixels with a uniform alpha `ua` (e.g. opaque source run with layer opacity < 1).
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
    luts->identity_rgb = (strength == 0.0f && !multiply_tint);
    float keep = 1.0f - strength;
    for (int i = 0; i < 256; i++) {
        luts->a[i] = fragment_unorm((float)i * alpha_scale);
        if (luts->identity_rgb) {
            luts->r[i] = (uint8_t)i;
            luts->g[i] = (uint8_t)i;
            luts->b[i] = (uint8_t)i;
        } else if (multiply_tint) {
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
    int unmodulated = (alpha_scale == 1.0f && strength == 0.0f && !multiply_tint &&
                       (blend == SWITCH_BLEND_ALPHA || blend == SWITCH_BLEND_OPAQUE));

    ChannelLuts luts;
    if (!unmodulated)
        build_channel_luts(&luts, tr, tg, tb, strength, alpha_scale, multiply_tint);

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
        int span_w = x1 - x0;
        for (int y = y0; y < y1; y++) {
            const uint8_t *srow = src + ((size_t)(src_y + y - ty) * (size_t)src_w + (size_t)(src_x + x0 - tx)) * 4u;
            uint8_t *drow = dst + ((size_t)y * (size_t)dst_w + (size_t)x0) * 4u;
            for (int x = 0; x < span_w; x++) {
                const uint8_t *sp = srow + (size_t)x * 4u;
                uint8_t sa = luts.a[sp[3]];
                if (sa == 0u && blend != SWITCH_BLEND_COPY_ALL) continue;
                blend_pixel_u8(drow + (size_t)x * 4u, luts.r[sp[0]], luts.g[sp[1]], luts.b[sp[2]], sa, blend);
            }
        }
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
        int stack_cols[4096 * 3];
        int *cols = (count <= 4096) ? stack_cols : (int *)malloc((size_t)count * 3u * sizeof(int));
        if (!cols) return;
        for (int x = x0; x < x1; x++) {
            double u = (x + 0.5) * ixx + (y0 + 0.5) * iyx + itx;
            int slot = (x - x0) * 3;
            if (!(u >= 0.0 && u < (double)width)) {
                cols[slot] = -1;
                continue;
            }
            compute_tap((double)src_x + u, src_w, &cols[slot], &cols[slot + 1], &cols[slot + 2]);
        }
        for (int y = y0; y < y1; y++) {
            double v = (x0 + 0.5) * ixy + (y + 0.5) * iyy + ity;
            if (!(v >= 0.0 && v < (double)height)) continue;
            int ya, yb, wy;
            compute_tap((double)src_y + v, src_h, &ya, &yb, &wy);
            uint8_t *drow = dst + ((size_t)y * (size_t)dst_w + (size_t)x0) * 4u;
            for (int i = 0; i < count; i++) {
                int slot = i * 3;
                int xa = cols[slot];
                if (xa < 0) continue;
                uint8_t r, g, b, a;
                sample_bilinear(src, src_w, xa, cols[slot + 1], cols[slot + 2], ya, yb, wy, &r, &g, &b, &a);
                if (unmodulated) {
                    if (a == 0u) continue;
                    blend_pixel_u8(drow + (size_t)i * 4u, r, g, b, a, SWITCH_BLEND_ALPHA);
                } else {
                    uint8_t sa = luts.a[a];
                    if (sa == 0u && blend != SWITCH_BLEND_COPY_ALL) continue;
                    blend_pixel_u8(drow + (size_t)i * 4u, luts.r[r], luts.g[g], luts.b[b], sa, blend);
                }
            }
        }
        if (cols != stack_cols) free(cols);
        return;
    }

    for (int y = y0; y < y1; y++) {
        double dy = y + 0.5;
        uint8_t *drow = dst + (size_t)y * (size_t)dst_w * 4u;
        for (int x = x0; x < x1; x++) {
            double dx = x + 0.5;
            double px = dx * ixx + dy * iyx + itx;
            double py = dx * ixy + dy * iyy + ity;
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
            for (int y = y0; y < y1; y++) {
                uint32_t *drow = (uint32_t *)(dst + ((size_t)y * (size_t)dst_w + (size_t)x0) * 4u);
                for (int x = 0; x < span_w; x++) drow[x] = packed;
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
        for (int x = x0; x < x1; x++) {
            double u = (x + 0.5) * ixx + (y0 + 0.5) * iyx + itx;
            included[x - x0] = (u >= 0.0 && u < (double)width) ? 1u : 0u;
        }
        for (int y = y0; y < y1; y++) {
            double v = (x0 + 0.5) * ixy + (y + 0.5) * iyy + ity;
            if (v < 0.0 || v >= (double)height) continue;
            uint8_t *drow = dst + ((size_t)y * (size_t)dst_w + (size_t)x0) * 4u;
            for (int i = 0; i < count; i++) {
                if (included[i])
                    blend_pixel_u8(drow + (size_t)i * 4u, r, g, b, a, SWITCH_BLEND_ALPHA);
            }
        }
        return;
    }

    for (int y = y0; y < y1; y++) {
        double dy = y + 0.5;
        uint8_t *drow = dst + (size_t)y * (size_t)dst_w * 4u;
        for (int x = x0; x < x1; x++) {
            double dx = x + 0.5;
            double px = dx * ixx + dy * iyx + itx;
            double py = dx * ixy + dy * iyy + ity;
            if (px >= 0.0 && px < (double)width && py >= 0.0 && py < (double)height)
                blend_pixel_u8(drow + (size_t)x * 4u, r, g, b, a, SWITCH_BLEND_ALPHA);
        }
    }
}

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
    const uint32_t dark  = 0xff32231eu; // RGBA(30, 35, 50, 255)
    const uint32_t white = 0xffffffffu; // RGBA(255, 255, 255, 255)
    draw_fb_rect_outline(fb, fb_w, fb_h, fb_stride, px - 7, py - 1, 15, 3, dark);
    draw_fb_rect_outline(fb, fb_w, fb_h, fb_stride, px - 1, py - 7, 3, 15, dark);
    for (int x = px - 6; x <= px + 6; x++)
        put_fb_pixel(fb, fb_w, fb_h, fb_stride, x, py, white);
    for (int y = py - 6; y <= py + 6; y++)
        put_fb_pixel(fb, fb_w, fb_h, fb_stride, px, y, white);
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

    // Clear top & bottom letterbox bars only.
    for (int y = 0; y < dst_y0; y++)
        memset(fb_pixels + (size_t)y * (size_t)fb_stride, 0, fb_row_bytes);
    for (int y = dst_y1; y < fb_h; y++)
        memset(fb_pixels + (size_t)y * (size_t)fb_stride, 0, fb_row_bytes);

    int span_w = dst_x1 - dst_x0;
    if (span_w > 0 && dst_y1 > dst_y0) {
        // Cache horizontal source index map across frames for identical geometry.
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
            if (left_pad_bytes > 0)
                memset(dst_line, 0, left_pad_bytes);
            if (right_pad_bytes > 0)
                memset(dst_line + (size_t)dst_x1 * 4u, 0, right_pad_bytes);

            int sy = (int)(((int64_t)(y - vp_y) * (int64_t)src_h) / (int64_t)vp_h);
            if (sy < 0) sy = 0;
            if (sy >= src_h) sy = src_h - 1;

            uint8_t *dst_span = dst_line + left_pad_bytes;
            if (sy == last_sy && last_dst_row != NULL) {
                memcpy(dst_span, last_dst_row, span_bytes);
            } else {
                const uint32_t *src_row = (const uint32_t *)(src_pixels + (size_t)sy * (size_t)src_w * 4u);
                uint32_t *dst_u32 = (uint32_t *)dst_span;
                for (int i = 0; i < span_w; i++)
                    dst_u32[i] = src_row[x_lut[i]];
                last_sy = sy;
                last_dst_row = dst_span;
            }
        }
        free(heap_lut);
    }

    if (cursor_visible)
        draw_fb_crosshair(fb_pixels, fb_w, fb_h, fb_stride, pointer_x, pointer_y);
}
