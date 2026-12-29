#include "switch_raster.h"

#include <limits.h>
#include <math.h>
#include <stdlib.h>
#include <string.h>

#if defined(__ARM_NEON) && !defined(SWITCH_RASTER_FORCE_SCALAR)
#include <arm_neon.h>
#define RASTER_USE_NEON 1
#else
#define RASTER_USE_NEON 0
#endif

#define WEIGHT_ONE 256
#define FRAGMENT_STEPS 4096.0f
#define POLY_SUBPIXEL_BITS 8
#define POLY_SUBPIXEL_ONE (1LL << POLY_SUBPIXEL_BITS)
#define FP_SHIFT 24
#define FP_ONE (1LL << FP_SHIFT)
#define FP_HALF_TAP (1LL << (FP_SHIFT - 9))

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

// Inline half-away-from-zero round for bounded finite doubles (|x| < 2^52); avoids libm bl llround + NEON spills.
static inline int64_t fast_llround(double x)
{
    return (int64_t)(x + (x >= 0.0 ? 0.5 : -0.5));
}

typedef struct {
    int enabled;
    int x0, y0, x1, y1;
} SwitchClipRect;

static _Thread_local SwitchClipRect tls_clip;

void switch_raster_set_clip_rect(int enabled, int x0, int y0, int x1, int y1)
{
    tls_clip.enabled = enabled ? 1 : 0;
    tls_clip.x0 = x0;
    tls_clip.y0 = y0;
    tls_clip.x1 = x1;
    tls_clip.y1 = y1;
}

static inline int get_clip_bounds(int dst_w, int dst_h, int *cx0, int *cy0, int *cx1, int *cy1)
{
    if (!tls_clip.enabled) {
        *cx0 = 0; *cy0 = 0; *cx1 = dst_w; *cy1 = dst_h;
        return dst_w > 0 && dst_h > 0;
    }
    int x0 = tls_clip.x0 > 0 ? tls_clip.x0 : 0;
    int y0 = tls_clip.y0 > 0 ? tls_clip.y0 : 0;
    int x1 = tls_clip.x1 < dst_w ? tls_clip.x1 : dst_w;
    int y1 = tls_clip.y1 < dst_h ? tls_clip.y1 : dst_h;
    *cx0 = x0; *cy0 = y0; *cx1 = x1; *cy1 = y1;
    return x1 > x0 && y1 > y0;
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

static inline int try_integer_hflip(
    double xx, double xy, double yx, double yy, double tx, double ty,
    int *out_tx, int *out_ty)
{
    if (xx != -1.0 || xy != 0.0 || yx != 0.0 || yy != 1.0 ||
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
    int w, int h, int cx0, int cy0, int cx1, int cy1,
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

    *x0 = lx > cx0 ? lx : cx0;
    *y0 = ly > cy0 ? ly : cy0;
    *x1 = rx < cx1 ? rx : cx1;
    *y1 = ry < cy1 ? ry : cy1;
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

// Fast 24-bit fractional fixed-point tap extraction (matches compute_tap with zero floor() calls).
static inline void tap_from_fp24(int64_t fp_centered, int last, int *xa, int *xb, int *wx)
{
    int64_t t = fp_centered + FP_HALF_TAP;
    if (t <= 0) {
        *xa = 0;
        *xb = 0;
        *wx = 0;
    } else {
        int64_t max_t = (int64_t)last << FP_SHIFT;
        if (t >= max_t) {
            *xa = last;
            *xb = last;
            *wx = 0;
        } else {
            int idx = (int)(t >> FP_SHIFT);
            *xa = idx;
            *xb = idx + 1;
            *wx = (int)((t >> (FP_SHIFT - 8)) & 0xff);
        }
    }
}

// Analytically clip integer k in [*k0, *k1] so that p0 + k * step lies in [0, limit).
static inline int clip_affine_span(double p0, double step, double limit, int *k0, int *k1)
{
    if (step == 0.0)
        return (p0 >= 0.0 && p0 < limit);
    double t_lo, t_hi;
    if (step > 0.0) {
        t_lo = -p0 / step;
        t_hi = (limit - p0) / step;
    } else {
        t_lo = (limit - p0) / step;
        t_hi = -p0 / step;
    }
    double lo_d = floor(t_lo) - 1.0;
    double hi_d = ceil(t_hi) + 1.0;
    if (hi_d < (double)*k0 || lo_d > (double)*k1)
        return 0;
    if (lo_d > (double)*k0) *k0 = (int)lo_d;
    if (hi_d < (double)*k1) *k1 = (int)hi_d;
    while (*k0 <= *k1) {
        double v = p0 + (double)(*k0) * step;
        if (v >= 0.0 && v < limit) break;
        (*k0)++;
    }
    while (*k1 >= *k0) {
        double v = p0 + (double)(*k1) * step;
        if (v >= 0.0 && v < limit) break;
        (*k1)--;
    }
    return *k0 <= *k1;
}

static inline uint32_t sample_bilinear_u32(
    const uint32_t *restrict row_a, const uint32_t *restrict row_b,
    int xa, int xb, int wx, int wy, int allow_zero_alpha_skip)
{
    uint32_t u00 = row_a[xa];
    uint32_t u10 = row_a[xb];
    uint32_t u01 = row_b[xa];
    uint32_t u11 = row_b[xb];
    if (allow_zero_alpha_skip && ((u00 | u10 | u01 | u11) & 0xff000000u) == 0u)
        return 0u;
    if (wx == 0 && wy == 0)
        return u00;
    if (wy == 0) {
        uint32_t ux = (uint32_t)(WEIGHT_ONE - wx);
        uint32_t rb = ((u00 & 0x00ff00ffu) * ux + (u10 & 0x00ff00ffu) * (uint32_t)wx + 0x00800080u) & 0xff00ff00u;
        uint32_t ga = (((u00 >> 8) & 0x00ff00ffu) * ux + ((u10 >> 8) & 0x00ff00ffu) * (uint32_t)wx + 0x00800080u) & 0xff00ff00u;
        return (rb >> 8) | ga;
    }
    if (wx == 0) {
        uint32_t uy = (uint32_t)(WEIGHT_ONE - wy);
        uint32_t rb = ((u00 & 0x00ff00ffu) * uy + (u01 & 0x00ff00ffu) * (uint32_t)wy + 0x00800080u) & 0xff00ff00u;
        uint32_t ga = (((u00 >> 8) & 0x00ff00ffu) * uy + ((u01 >> 8) & 0x00ff00ffu) * (uint32_t)wy + 0x00800080u) & 0xff00ff00u;
        return (rb >> 8) | ga;
    }
    uint64_t ux = (uint64_t)(uint32_t)(WEIGHT_ONE - wx);
    uint64_t uy = (uint64_t)(uint32_t)(WEIGHT_ONE - wy);
    uint64_t w00 = ux * uy;
    uint64_t w10 = (uint64_t)(uint32_t)wx * uy;
    uint64_t w01 = ux * (uint64_t)(uint32_t)wy;
    uint64_t w11 = (uint64_t)(uint32_t)wx * (uint64_t)(uint32_t)wy;
    uint64_t rb = (((uint64_t)(u00 & 0xffu)) | ((uint64_t)((u00 >> 16) & 0xffu) << 32)) * w00
                + (((uint64_t)(u10 & 0xffu)) | ((uint64_t)((u10 >> 16) & 0xffu) << 32)) * w10
                + (((uint64_t)(u01 & 0xffu)) | ((uint64_t)((u01 >> 16) & 0xffu) << 32)) * w01
                + (((uint64_t)(u11 & 0xffu)) | ((uint64_t)((u11 >> 16) & 0xffu) << 32)) * w11
                + 0x0000800000008000ULL;
    uint64_t ga = (((uint64_t)((u00 >> 8) & 0xffu)) | ((uint64_t)(u00 >> 24) << 32)) * w00
                + (((uint64_t)((u10 >> 8) & 0xffu)) | ((uint64_t)(u10 >> 24) << 32)) * w10
                + (((uint64_t)((u01 >> 8) & 0xffu)) | ((uint64_t)(u01 >> 24) << 32)) * w01
                + (((uint64_t)((u11 >> 8) & 0xffu)) | ((uint64_t)(u11 >> 24) << 32)) * w11
                + 0x0000800000008000ULL;
    return (uint32_t)((rb >> 16) & 0xffu)
         | ((uint32_t)((ga >> 16) & 0xffu) << 8)
         | ((uint32_t)((rb >> 48) & 0xffu) << 16)
         | ((uint32_t)((ga >> 48) & 0xffu) << 24);
}

static inline void sample_bilinear_rows(
    const uint32_t *restrict row_a, const uint32_t *restrict row_b,
    int xa, int xb, int wx, int wy, int allow_zero_alpha_skip,
    uint8_t *r, uint8_t *g, uint8_t *b, uint8_t *a)
{
    uint32_t u00 = row_a[xa];
    uint32_t u10 = row_a[xb];
    uint32_t u01 = row_b[xa];
    uint32_t u11 = row_b[xb];
    if (allow_zero_alpha_skip && ((u00 | u10 | u01 | u11) & 0xff000000u) == 0u) {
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
    int xa, int xb, int wx, int ya, int yb, int wy, int allow_zero_alpha_skip,
    uint8_t *r, uint8_t *g, uint8_t *b, uint8_t *a)
{
    const uint32_t *row_a = (const uint32_t *)(src + (size_t)ya * (size_t)src_w * 4u);
    const uint32_t *row_b = (const uint32_t *)(src + (size_t)yb * (size_t)src_w * 4u);
    sample_bilinear_rows(row_a, row_b, xa, xb, wx, wy, allow_zero_alpha_skip, r, g, b, a);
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

typedef struct {
    uint8_t r[256];
    uint8_t g[256];
    uint8_t b[256];
    uint8_t a[256];
    int identity_rgb;
} ChannelLuts;

typedef struct {
    int rgb_mode;      // 0 = identity, 1 = multiply, 2 = lerp
    int unit_alpha;    // 1 if alpha_scale == 1.0f
    uint8_t tr, tg, tb;
    uint8_t strength_u8;
    uint8_t keep_u8;
    uint8_t alpha_u8;
} ModParams;

static void build_channel_luts(ChannelLuts *luts, int tr, int tg, int tb,
                               float strength, float alpha_scale, int multiply_tint)
{
    int identity_rgb = multiply_tint ? (tr == 255 && tg == 255 && tb == 255) : (strength == 0.0f);
    luts->identity_rgb = identity_rgb;
    float keep = 1.0f - strength;
    for (int i = 0; i < 256; i++) {
        luts->a[i] = fragment_unorm((float)i * alpha_scale);
        if (identity_rgb) {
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

typedef struct {
    int valid;
    int tr, tg, tb;
    uint32_t strength_bits;
    uint32_t alpha_bits;
    int multiply_tint;
    uint32_t last_used;
    ChannelLuts luts;
} CachedChannelLuts;

// Thread-local 4-entry LRU cache avoids rebuilding 1024 floorf() entries when dense maps alternate tints
// (e.g. Arterial DRAWMAP alternating 0x808080 and 0x404040 road dots). Safe on Core 0 + Core 1.
#define CHANNEL_LUTS_CACHE_SIZE 4
static _Thread_local CachedChannelLuts tls_luts_cache[CHANNEL_LUTS_CACHE_SIZE];
static _Thread_local uint32_t tls_luts_clock;

static const ChannelLuts *get_cached_channel_luts(
    int tr, int tg, int tb, float strength, float alpha_scale, int multiply_tint)
{
    int mul_key = multiply_tint ? 1 : 0;
    uint32_t str_bits = 0u, alpha_bits = 0u;
    if (!mul_key)
        memcpy(&str_bits, &strength, sizeof(uint32_t));
    memcpy(&alpha_bits, &alpha_scale, sizeof(uint32_t));
    int victim = 0;
    uint32_t oldest = UINT32_MAX;
    for (int i = 0; i < CHANNEL_LUTS_CACHE_SIZE; i++) {
        CachedChannelLuts *e = &tls_luts_cache[i];
        if (e->valid) {
            if (e->tr == tr &&
                e->tg == tg &&
                e->tb == tb &&
                e->strength_bits == str_bits &&
                e->alpha_bits == alpha_bits &&
                e->multiply_tint == mul_key) {
                e->last_used = ++tls_luts_clock;
                return &e->luts;
            }
            if (e->last_used < oldest) {
                oldest = e->last_used;
                victim = i;
            }
        } else if (oldest != 0u) {
            oldest = 0u;
            victim = i;
        }
    }
    CachedChannelLuts *dst = &tls_luts_cache[victim];
    build_channel_luts(&dst->luts, tr, tg, tb, strength, alpha_scale, mul_key);
    dst->valid = 1;
    dst->tr = tr;
    dst->tg = tg;
    dst->tb = tb;
    dst->strength_bits = str_bits;
    dst->alpha_bits = alpha_bits;
    dst->multiply_tint = mul_key;
    dst->last_used = ++tls_luts_clock;
    return &dst->luts;
}

static inline ModParams make_mod_params(
    int tr, int tg, int tb, float strength, float alpha_scale,
    int multiply_tint, int identity_rgb, uint8_t alpha_u8)
{
    ModParams mp;
    mp.rgb_mode = identity_rgb ? 0 : (multiply_tint ? 1 : 2);
    mp.unit_alpha = (alpha_scale == 1.0f);
    mp.tr = (uint8_t)tr;
    mp.tg = (uint8_t)tg;
    mp.tb = (uint8_t)tb;
    int s8 = (int)(strength * 255.0f + 0.5f);
    if (s8 < 0) s8 = 0;
    if (s8 > 255) s8 = 255;
    mp.strength_u8 = (uint8_t)s8;
    mp.keep_u8 = (uint8_t)(255 - s8);
    mp.alpha_u8 = alpha_u8;
    return mp;
}

#if RASTER_USE_NEON
static inline int neon_all_zero_u8x8(uint8x8_t v)
{
    return vget_lane_u64(vreinterpret_u64_u8(v), 0) == 0ULL;
}

static inline int neon_all_255_u8x8(uint8x8_t v)
{
    return vget_lane_u64(vreinterpret_u64_u8(v), 0) == 0xffffffffffffffffULL;
}

static inline uint8x8_t neon_div255_round_u16(uint16x8_t x)
{
    uint16x8_t t = vaddq_u16(x, vdupq_n_u16(128));
    return vshrn_n_u16(vaddq_u16(t, vshrq_n_u16(t, 8)), 8);
}

static inline uint8x8_t neon_bilerp_2d_u8(
    uint8x8_t p00, uint8x8_t p10, uint8x8_t p01, uint8x8_t p11,
    uint8x8_t v_ux, uint8x8_t v_wx, uint16_t uy, uint16_t wy)
{
    uint16x8_t ha = vmlal_u8(vmull_u8(p00, v_ux), p10, v_wx);
    uint16x8_t hb = vmlal_u8(vmull_u8(p01, v_ux), p11, v_wx);
    uint32x4_t lo = vmlal_n_u16(vmull_n_u16(vget_low_u16(ha), uy), vget_low_u16(hb), wy);
    uint32x4_t hi = vmlal_n_u16(vmull_n_u16(vget_high_u16(ha), uy), vget_high_u16(hb), wy);
    return vmovn_u16(vcombine_u16(vrshrn_n_u32(lo, 16), vrshrn_n_u32(hi, 16)));
}

// Pack 4 per-pixel 8-bit weights into a 16-byte RGBA lane weight vector without stack STLF stalls.
static inline uint8x16_t neon_splat_wx4_packed(uint32_t wx_pack)
{
#if defined(__aarch64__)
    static const uint8_t k_splat4[16] = {
        0, 0, 0, 0,  1, 1, 1, 1,  2, 2, 2, 2,  3, 3, 3, 3
    };
    return vqtbl1q_u8(vreinterpretq_u8_u32(vdupq_n_u32(wx_pack)), vld1q_u8(k_splat4));
#else
    uint32x4_t v = vdupq_n_u32((wx_pack & 0xffu) * 0x01010101u);
    v = vsetq_lane_u32(((wx_pack >> 8) & 0xffu) * 0x01010101u, v, 1);
    v = vsetq_lane_u32(((wx_pack >> 16) & 0xffu) * 0x01010101u, v, 2);
    v = vsetq_lane_u32((wx_pack >> 24) * 0x01010101u, v, 3);
    return vreinterpretq_u8_u32(v);
#endif
}

static inline uint8x16_t neon_splat_wx4(uint8_t w0, uint8_t w1, uint8_t w2, uint8_t w3)
{
    uint32_t pack = (uint32_t)w0 | ((uint32_t)w1 << 8) | ((uint32_t)w2 << 16) | ((uint32_t)w3 << 24);
    return neon_splat_wx4_packed(pack);
}

// 4-wide NEON horizontal linear interpolation (4 RGBA pixels per vector, wx in [0, 255]).
// Uses exact identity p0*(256-w) + p1*w = p0*(255-w) + p1*w + p0 with vmull_u8/vmlal_u8/vaddw_u8/vrshrn_n_u16.
static inline uint32x4_t neon_lerp_h4_vec(uint32x4_t u0, uint32x4_t u1, uint8x16_t vwx)
{
    uint8x16_t p0 = vreinterpretq_u8_u32(u0);
    uint8x16_t p1 = vreinterpretq_u8_u32(u1);
    uint8x8_t wx_lo = vget_low_u8(vwx), wx_hi = vget_high_u8(vwx);
    uint8x8_t ux_lo = vmvn_u8(wx_lo),   ux_hi = vmvn_u8(wx_hi);
    uint8x8_t p0_lo = vget_low_u8(p0),  p0_hi = vget_high_u8(p0);
    uint16x8_t acc_lo = vaddw_u8(vmlal_u8(vmull_u8(p0_lo, ux_lo), vget_low_u8(p1),  wx_lo), p0_lo);
    uint16x8_t acc_hi = vaddw_u8(vmlal_u8(vmull_u8(p0_hi, ux_hi), vget_high_u8(p1), wx_hi), p0_hi);
    return vreinterpretq_u32_u8(vcombine_u8(vrshrn_n_u16(acc_lo, 8), vrshrn_n_u16(acc_hi, 8)));
}

// 4-wide NEON 2D bilinear sampler (4 RGBA pixels per vector, wx/wy in [0, 255]).
// Bit-exact (0-diff) to scalar 64-bit sample_bilinear_u32 for all inputs, zero stack spills!
static inline uint32x4_t neon_bilerp_2d_4x_vec(
    uint32x4_t u00, uint32x4_t u10, uint32x4_t u01, uint32x4_t u11,
    uint8x16_t vwx, uint16x4_t vwy)
{
    uint8x16_t p00 = vreinterpretq_u8_u32(u00);
    uint8x16_t p10 = vreinterpretq_u8_u32(u10);
    uint8x16_t p01 = vreinterpretq_u8_u32(u01);
    uint8x16_t p11 = vreinterpretq_u8_u32(u11);

    uint8x8_t wx_lo = vget_low_u8(vwx), wx_hi = vget_high_u8(vwx);
    uint8x8_t ux_lo = vmvn_u8(wx_lo),   ux_hi = vmvn_u8(wx_hi);

    uint8x8_t a0 = vget_low_u8(p00), a1 = vget_high_u8(p00);
    uint8x8_t b0 = vget_low_u8(p01), b1 = vget_high_u8(p01);
    uint16x8_t h0_lo = vaddw_u8(vmlal_u8(vmull_u8(a0, ux_lo), vget_low_u8(p10),  wx_lo), a0);
    uint16x8_t h0_hi = vaddw_u8(vmlal_u8(vmull_u8(a1, ux_hi), vget_high_u8(p10), wx_hi), a1);
    uint16x8_t h1_lo = vaddw_u8(vmlal_u8(vmull_u8(b0, ux_lo), vget_low_u8(p11),  wx_lo), b0);
    uint16x8_t h1_hi = vaddw_u8(vmlal_u8(vmull_u8(b1, ux_hi), vget_high_u8(p11), wx_hi), b1);

    uint16x4_t vuy = vsub_u16(vdup_n_u16(256), vwy);
    uint32x4_t v0 = vmlal_lane_u16(vmull_lane_u16(vget_low_u16(h0_lo),  vuy, 0), vget_low_u16(h1_lo),  vwy, 0);
    uint32x4_t v1 = vmlal_lane_u16(vmull_lane_u16(vget_high_u16(h0_lo), vuy, 1), vget_high_u16(h1_lo), vwy, 1);
    uint32x4_t v2 = vmlal_lane_u16(vmull_lane_u16(vget_low_u16(h0_hi),  vuy, 2), vget_low_u16(h1_hi),  vwy, 2);
    uint32x4_t v3 = vmlal_lane_u16(vmull_lane_u16(vget_high_u16(h0_hi), vuy, 3), vget_high_u16(h1_hi), vwy, 3);

    uint8x8_t out_lo = vmovn_u16(vcombine_u16(vrshrn_n_u32(v0, 16), vrshrn_n_u32(v1, 16)));
    uint8x8_t out_hi = vmovn_u16(vcombine_u16(vrshrn_n_u32(v2, 16), vrshrn_n_u32(v3, 16)));
    return vreinterpretq_u32_u8(vcombine_u8(out_lo, out_hi));
}

// Constant-wy variant of neon_bilerp_2d_4x_vec (bit-exact 0-diff): used on dv_fp == 0 scanlines.
static inline uint32x4_t neon_bilerp_2d_4x_const_wy(
    uint32x4_t u00, uint32x4_t u10, uint32x4_t u01, uint32x4_t u11,
    uint8x16_t vwx, uint16_t uy, uint16_t wy)
{
    uint8x16_t p00 = vreinterpretq_u8_u32(u00);
    uint8x16_t p10 = vreinterpretq_u8_u32(u10);
    uint8x16_t p01 = vreinterpretq_u8_u32(u01);
    uint8x16_t p11 = vreinterpretq_u8_u32(u11);

    uint8x8_t wx_lo = vget_low_u8(vwx), wx_hi = vget_high_u8(vwx);
    uint8x8_t ux_lo = vmvn_u8(wx_lo),   ux_hi = vmvn_u8(wx_hi);

    uint8x8_t a0 = vget_low_u8(p00), a1 = vget_high_u8(p00);
    uint8x8_t b0 = vget_low_u8(p01), b1 = vget_high_u8(p01);
    uint16x8_t h0_lo = vaddw_u8(vmlal_u8(vmull_u8(a0, ux_lo), vget_low_u8(p10),  wx_lo), a0);
    uint16x8_t h0_hi = vaddw_u8(vmlal_u8(vmull_u8(a1, ux_hi), vget_high_u8(p10), wx_hi), a1);
    uint16x8_t h1_lo = vaddw_u8(vmlal_u8(vmull_u8(b0, ux_lo), vget_low_u8(p11),  wx_lo), b0);
    uint16x8_t h1_hi = vaddw_u8(vmlal_u8(vmull_u8(b1, ux_hi), vget_high_u8(p11), wx_hi), b1);

    uint32x4_t v0 = vmlal_n_u16(vmull_n_u16(vget_low_u16(h0_lo),  uy), vget_low_u16(h1_lo),  wy);
    uint32x4_t v1 = vmlal_n_u16(vmull_n_u16(vget_high_u16(h0_lo), uy), vget_high_u16(h1_lo), wy);
    uint32x4_t v2 = vmlal_n_u16(vmull_n_u16(vget_low_u16(h0_hi),  uy), vget_low_u16(h1_hi),  wy);
    uint32x4_t v3 = vmlal_n_u16(vmull_n_u16(vget_high_u16(h0_hi), uy), vget_high_u16(h1_hi), wy);

    uint8x8_t out_lo = vmovn_u16(vcombine_u16(vrshrn_n_u32(v0, 16), vrshrn_n_u32(v1, 16)));
    uint8x8_t out_hi = vmovn_u16(vcombine_u16(vrshrn_n_u32(v2, 16), vrshrn_n_u32(v3, 16)));
    return vreinterpretq_u32_u8(vcombine_u8(out_lo, out_hi));
}

static inline uint32_t neon_sample_1tex_chunk_fp24(
    uint32_t *restrict chunk32, int len,
    const uint32_t *restrict tex32, int tex_w, int last_w, int last_h,
    int64_t *io_u_fp, int64_t *io_v_fp, int64_t du_fp, int64_t dv_fp,
    int allow_zero_skip)
{
    int64_t u_fp = *io_u_fp;
    int64_t v_fp = *io_v_fp;
    uint32x4_t v_any = vdupq_n_u32(0);
    int k = 0;

    if (dv_fp == 0) {
        int ya, yb, wy;
        tap_from_fp24(v_fp, last_h, &ya, &yb, &wy);
        const uint32_t *ra = tex32 + (size_t)ya * (size_t)tex_w;
        if (wy == 0) {
            // Fast 1:1 exact-texel contiguous copy (fullscreen quads, UI panels, unscaled sprites).
            if (du_fp == FP_ONE && len > 0) {
                int64_t t0 = u_fp + FP_HALF_TAP;
                int64_t t_end = t0 + (int64_t)(len - 1) * FP_ONE;
                int64_t max_ok = ((int64_t)last_w << FP_SHIFT) + ((1LL << (FP_SHIFT - 8)) - 1);
                if (t0 >= 0 && t_end <= max_ok && ((t0 >> (FP_SHIFT - 8)) & 0xff) == 0) {
                    const uint32_t *src_p = ra + (size_t)(t0 >> FP_SHIFT);
                    for (; k + 4 <= len; k += 4) {
                        uint32x4_t px4 = vld1q_u32(src_p + k);
                        vst1q_u32(chunk32 + k, px4);
                        v_any = vorrq_u32(v_any, px4);
                    }
                    uint32_t any_a = vgetq_lane_u32(v_any, 0) | vgetq_lane_u32(v_any, 1)
                                   | vgetq_lane_u32(v_any, 2) | vgetq_lane_u32(v_any, 3);
                    for (; k < len; k++) {
                        uint32_t px = src_p[k];
                        chunk32[k] = px;
                        any_a |= px;
                    }
                    *io_u_fp = u_fp + (int64_t)len * FP_ONE;
                    return any_a;
                }
            }
            for (; k + 4 <= len; k += 4) {
                int xa, xb, wx;
                uint32x4_t u0 = vdupq_n_u32(0), u1 = vdupq_n_u32(0);
                uint32_t wx_pack = 0;
                tap_from_fp24(u_fp, last_w, &xa, &xb, &wx); u_fp += du_fp;
                u0 = vld1q_lane_u32(ra + xa, u0, 0); u1 = vld1q_lane_u32(ra + xb, u1, 0); wx_pack = (uint32_t)wx;
                tap_from_fp24(u_fp, last_w, &xa, &xb, &wx); u_fp += du_fp;
                u0 = vld1q_lane_u32(ra + xa, u0, 1); u1 = vld1q_lane_u32(ra + xb, u1, 1); wx_pack |= (uint32_t)wx << 8;
                tap_from_fp24(u_fp, last_w, &xa, &xb, &wx); u_fp += du_fp;
                u0 = vld1q_lane_u32(ra + xa, u0, 2); u1 = vld1q_lane_u32(ra + xb, u1, 2); wx_pack |= (uint32_t)wx << 16;
                tap_from_fp24(u_fp, last_w, &xa, &xb, &wx); u_fp += du_fp;
                u0 = vld1q_lane_u32(ra + xa, u0, 3); u1 = vld1q_lane_u32(ra + xb, u1, 3); wx_pack |= (uint32_t)wx << 24;
                uint32x4_t px4 = (wx_pack == 0u) ? u0 : neon_lerp_h4_vec(u0, u1, neon_splat_wx4_packed(wx_pack));
                vst1q_u32(chunk32 + k, px4);
                v_any = vorrq_u32(v_any, px4);
            }
        } else {
            const uint32_t *rb = tex32 + (size_t)yb * (size_t)tex_w;
            uint16_t uy16 = (uint16_t)(WEIGHT_ONE - wy);
            uint16_t wy16 = (uint16_t)wy;
#if defined(__aarch64__)
            int64_t t0 = u_fp + FP_HALF_TAP;
            int64_t t_end = t0 + (int64_t)(len - 1) * du_fp;
            int64_t max_t = (int64_t)last_w << FP_SHIFT;
            if (len >= 4 && t0 > 0 && t0 < max_t && t_end > 0 && t_end < max_t) {
                int64_t t = t0;
                for (; k + 4 <= len; k += 4) {
                    int i0 = (int)(t >> FP_SHIFT); uint32_t wx_pack = (uint32_t)((t >> (FP_SHIFT - 8)) & 0xff); t += du_fp;
                    int i1 = (int)(t >> FP_SHIFT); wx_pack |= (uint32_t)((t >> (FP_SHIFT - 8)) & 0xff) << 8;  t += du_fp;
                    int i2 = (int)(t >> FP_SHIFT); wx_pack |= (uint32_t)((t >> (FP_SHIFT - 8)) & 0xff) << 16; t += du_fp;
                    int i3 = (int)(t >> FP_SHIFT); wx_pack |= (uint32_t)((t >> (FP_SHIFT - 8)) & 0xff) << 24; t += du_fp;
                    uint32x4_t a01 = vcombine_u32(vld1_u32(ra + i0), vld1_u32(ra + i1));
                    uint32x4_t a23 = vcombine_u32(vld1_u32(ra + i2), vld1_u32(ra + i3));
                    uint32x4_t b01 = vcombine_u32(vld1_u32(rb + i0), vld1_u32(rb + i1));
                    uint32x4_t b23 = vcombine_u32(vld1_u32(rb + i2), vld1_u32(rb + i3));
                    uint32x4_t px4 = neon_bilerp_2d_4x_const_wy(
                        vuzp1q_u32(a01, a23), vuzp2q_u32(a01, a23),
                        vuzp1q_u32(b01, b23), vuzp2q_u32(b01, b23),
                        neon_splat_wx4_packed(wx_pack), uy16, wy16);
                    vst1q_u32(chunk32 + k, px4);
                    v_any = vorrq_u32(v_any, px4);
                }
                u_fp = t - FP_HALF_TAP;
            }
#endif
            for (; k + 4 <= len; k += 4) {
                int xa, xb, wx;
                uint32x4_t u00 = vdupq_n_u32(0), u10 = vdupq_n_u32(0);
                uint32x4_t u01 = vdupq_n_u32(0), u11 = vdupq_n_u32(0);
                uint32_t wx_pack = 0;
                tap_from_fp24(u_fp, last_w, &xa, &xb, &wx); u_fp += du_fp;
                u00 = vld1q_lane_u32(ra + xa, u00, 0); u10 = vld1q_lane_u32(ra + xb, u10, 0);
                u01 = vld1q_lane_u32(rb + xa, u01, 0); u11 = vld1q_lane_u32(rb + xb, u11, 0);
                wx_pack = (uint32_t)wx;
                tap_from_fp24(u_fp, last_w, &xa, &xb, &wx); u_fp += du_fp;
                u00 = vld1q_lane_u32(ra + xa, u00, 1); u10 = vld1q_lane_u32(ra + xb, u10, 1);
                u01 = vld1q_lane_u32(rb + xa, u01, 1); u11 = vld1q_lane_u32(rb + xb, u11, 1);
                wx_pack |= (uint32_t)wx << 8;
                tap_from_fp24(u_fp, last_w, &xa, &xb, &wx); u_fp += du_fp;
                u00 = vld1q_lane_u32(ra + xa, u00, 2); u10 = vld1q_lane_u32(ra + xb, u10, 2);
                u01 = vld1q_lane_u32(rb + xa, u01, 2); u11 = vld1q_lane_u32(rb + xb, u11, 2);
                wx_pack |= (uint32_t)wx << 16;
                tap_from_fp24(u_fp, last_w, &xa, &xb, &wx); u_fp += du_fp;
                u00 = vld1q_lane_u32(ra + xa, u00, 3); u10 = vld1q_lane_u32(ra + xb, u10, 3);
                u01 = vld1q_lane_u32(rb + xa, u01, 3); u11 = vld1q_lane_u32(rb + xb, u11, 3);
                wx_pack |= (uint32_t)wx << 24;
                uint32x4_t px4 = neon_bilerp_2d_4x_const_wy(u00, u10, u01, u11, neon_splat_wx4_packed(wx_pack), uy16, wy16);
                vst1q_u32(chunk32 + k, px4);
                v_any = vorrq_u32(v_any, px4);
            }
        }
        uint32_t any_alpha = vgetq_lane_u32(v_any, 0) | vgetq_lane_u32(v_any, 1)
                           | vgetq_lane_u32(v_any, 2) | vgetq_lane_u32(v_any, 3);
        const uint32_t *rb = tex32 + (size_t)yb * (size_t)tex_w;
        for (; k < len; k++, u_fp += du_fp) {
            int xa, xb, wx;
            tap_from_fp24(u_fp, last_w, &xa, &xb, &wx);
            uint32_t px = sample_bilinear_u32(ra, rb, xa, xb, wx, wy, allow_zero_skip);
            chunk32[k] = px;
            any_alpha |= px;
        }
        *io_u_fp = u_fp;
        return any_alpha;
    }

    for (; k + 4 <= len; k += 4) {
        int xa, xb, wx, ya, yb, wy;
        const uint32_t *ra, *rb;
        uint32x4_t u00 = vdupq_n_u32(0), u10 = vdupq_n_u32(0);
        uint32x4_t u01 = vdupq_n_u32(0), u11 = vdupq_n_u32(0);
        uint16x4_t vwy = vdup_n_u16(0);
        uint32_t wx_pack = 0;

        tap_from_fp24(u_fp, last_w, &xa, &xb, &wx); tap_from_fp24(v_fp, last_h, &ya, &yb, &wy); u_fp += du_fp; v_fp += dv_fp;
        ra = tex32 + (size_t)ya * (size_t)tex_w; rb = tex32 + (size_t)yb * (size_t)tex_w;
        u00 = vld1q_lane_u32(ra + xa, u00, 0); u10 = vld1q_lane_u32(ra + xb, u10, 0);
        u01 = vld1q_lane_u32(rb + xa, u01, 0); u11 = vld1q_lane_u32(rb + xb, u11, 0);
        wx_pack = (uint32_t)wx; vwy = vset_lane_u16((uint16_t)wy, vwy, 0);

        tap_from_fp24(u_fp, last_w, &xa, &xb, &wx); tap_from_fp24(v_fp, last_h, &ya, &yb, &wy); u_fp += du_fp; v_fp += dv_fp;
        ra = tex32 + (size_t)ya * (size_t)tex_w; rb = tex32 + (size_t)yb * (size_t)tex_w;
        u00 = vld1q_lane_u32(ra + xa, u00, 1); u10 = vld1q_lane_u32(ra + xb, u10, 1);
        u01 = vld1q_lane_u32(rb + xa, u01, 1); u11 = vld1q_lane_u32(rb + xb, u11, 1);
        wx_pack |= (uint32_t)wx << 8; vwy = vset_lane_u16((uint16_t)wy, vwy, 1);

        tap_from_fp24(u_fp, last_w, &xa, &xb, &wx); tap_from_fp24(v_fp, last_h, &ya, &yb, &wy); u_fp += du_fp; v_fp += dv_fp;
        ra = tex32 + (size_t)ya * (size_t)tex_w; rb = tex32 + (size_t)yb * (size_t)tex_w;
        u00 = vld1q_lane_u32(ra + xa, u00, 2); u10 = vld1q_lane_u32(ra + xb, u10, 2);
        u01 = vld1q_lane_u32(rb + xa, u01, 2); u11 = vld1q_lane_u32(rb + xb, u11, 2);
        wx_pack |= (uint32_t)wx << 16; vwy = vset_lane_u16((uint16_t)wy, vwy, 2);

        tap_from_fp24(u_fp, last_w, &xa, &xb, &wx); tap_from_fp24(v_fp, last_h, &ya, &yb, &wy); u_fp += du_fp; v_fp += dv_fp;
        ra = tex32 + (size_t)ya * (size_t)tex_w; rb = tex32 + (size_t)yb * (size_t)tex_w;
        u00 = vld1q_lane_u32(ra + xa, u00, 3); u10 = vld1q_lane_u32(ra + xb, u10, 3);
        u01 = vld1q_lane_u32(rb + xa, u01, 3); u11 = vld1q_lane_u32(rb + xb, u11, 3);
        wx_pack |= (uint32_t)wx << 24; vwy = vset_lane_u16((uint16_t)wy, vwy, 3);

        uint32x4_t px4 = neon_bilerp_2d_4x_vec(u00, u10, u01, u11, neon_splat_wx4_packed(wx_pack), vwy);
        vst1q_u32(chunk32 + k, px4);
        v_any = vorrq_u32(v_any, px4);
    }
    uint32_t any_alpha = vgetq_lane_u32(v_any, 0) | vgetq_lane_u32(v_any, 1)
                       | vgetq_lane_u32(v_any, 2) | vgetq_lane_u32(v_any, 3);
    for (; k < len; k++, u_fp += du_fp, v_fp += dv_fp) {
        int xa, xb, wx, ya, yb, wy;
        tap_from_fp24(u_fp, last_w, &xa, &xb, &wx);
        tap_from_fp24(v_fp, last_h, &ya, &yb, &wy);
        const uint32_t *ra = tex32 + (size_t)ya * (size_t)tex_w;
        const uint32_t *rb = tex32 + (size_t)yb * (size_t)tex_w;
        uint32_t px = sample_bilinear_u32(ra, rb, xa, xb, wx, wy, allow_zero_skip);
        chunk32[k] = px;
        any_alpha |= px;
    }
    *io_u_fp = u_fp;
    *io_v_fp = v_fp;
    return any_alpha;
}

static inline void neon_blend_span_alpha(uint8_t *restrict dst, const uint8_t *restrict src, int count)
{
    int i = 0;
    const uint8x8_t v255 = vdup_n_u8(255);
    for (; i + 8 <= count; i += 8) {
        const uint32_t *sp32 = (const uint32_t *)(src + (size_t)i * 4u);
#if defined(__aarch64__)
        uint32x4_t p0 = vld1q_u32(sp32);
        uint32x4_t p1 = vld1q_u32(sp32 + 4);
        if (vminvq_u32(vandq_u32(p0, p1)) >= 0xff000000u) {
            uint32_t *dp32 = (uint32_t *)(dst + (size_t)i * 4u);
            vst1q_u32(dp32, p0);
            vst1q_u32(dp32 + 4, p1);
            continue;
        }
        if (vmaxvq_u32(vorrq_u32(p0, p1)) < 0x01000000u)
            continue;
#endif
        uint8x8x4_t s = vld4_u8((const uint8_t *)sp32);
        uint8x8_t a = s.val[3];
#if !defined(__aarch64__)
        if (neon_all_zero_u8x8(a))
            continue;
        if (neon_all_255_u8x8(a)) {
            vst4_u8(dst + (size_t)i * 4u, s);
            continue;
        }
#endif
        uint8x8x4_t d = vld4_u8(dst + (size_t)i * 4u);
        uint8x8_t inv = vsub_u8(v255, a);
        d.val[0] = neon_div255_round_u16(vmlal_u8(vmull_u8(s.val[0], a), d.val[0], inv));
        d.val[1] = neon_div255_round_u16(vmlal_u8(vmull_u8(s.val[1], a), d.val[1], inv));
        d.val[2] = neon_div255_round_u16(vmlal_u8(vmull_u8(s.val[2], a), d.val[2], inv));
        d.val[3] = neon_div255_round_u16(vmlal_u8(vmull_u8(a, a), d.val[3], inv));
        vst4_u8(dst + (size_t)i * 4u, d);
    }
    for (; i < count; i++) {
        const uint8_t *sp = src + (size_t)i * 4u;
        uint8_t a = sp[3];
        if (a == 255u) {
            memcpy(dst + (size_t)i * 4u, sp, 4u);
        } else if (a != 0u) {
            blend_pixel_u8(dst + (size_t)i * 4u, sp[0], sp[1], sp[2], a, SWITCH_BLEND_ALPHA);
        }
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

static inline void neon_blend_span_scaled_alpha(
    uint8_t *restrict dst, const uint8_t *restrict src, int count, uint8_t alpha_u8, const uint8_t *lut_a)
{
    int i = 0;
    const uint8x8_t v255 = vdup_n_u8(255);
    const uint8x8_t va = vdup_n_u8(alpha_u8);
    for (; i + 8 <= count; i += 8) {
        uint8x8x4_t s = vld4_u8(src + (size_t)i * 4u);
        if (neon_all_zero_u8x8(s.val[3]))
            continue;
        uint8x8_t eff_a = neon_div255_round_u16(vmull_u8(s.val[3], va));
        if (neon_all_zero_u8x8(eff_a))
            continue;
        uint8x8x4_t d = vld4_u8(dst + (size_t)i * 4u);
        uint8x8_t inv = vsub_u8(v255, eff_a);
        d.val[0] = neon_div255_round_u16(vmlal_u8(vmull_u8(s.val[0], eff_a), d.val[0], inv));
        d.val[1] = neon_div255_round_u16(vmlal_u8(vmull_u8(s.val[1], eff_a), d.val[1], inv));
        d.val[2] = neon_div255_round_u16(vmlal_u8(vmull_u8(s.val[2], eff_a), d.val[2], inv));
        d.val[3] = neon_div255_round_u16(vmlal_u8(vmull_u8(eff_a, eff_a), d.val[3], inv));
        vst4_u8(dst + (size_t)i * 4u, d);
    }
    for (; i < count; i++) {
        const uint8_t *sp = src + (size_t)i * 4u;
        uint8_t sa = lut_a[sp[3]];
        if (sa)
            blend_pixel_u8(dst + (size_t)i * 4u, sp[0], sp[1], sp[2], sa, SWITCH_BLEND_ALPHA);
    }
}

typedef struct {
    int rgb_mode;
    int unit_alpha;
    uint8x8_t v255;
    uint8x8_t vzero;
    uint8x8_t v_tr, v_tg, v_tb;
    uint16x8_t v_tr_s, v_tg_s, v_tb_s;
    uint8x8_t v_keep;
    uint8x8_t v_alpha;
} NeonModCtx;

static inline NeonModCtx neon_mod_ctx_init(const ModParams *mp)
{
    NeonModCtx ctx;
    ctx.rgb_mode = mp->rgb_mode;
    ctx.unit_alpha = mp->unit_alpha;
    ctx.v255 = vdup_n_u8(255);
    ctx.vzero = vdup_n_u8(0);
    ctx.v_tr = vdup_n_u8(mp->tr);
    ctx.v_tg = vdup_n_u8(mp->tg);
    ctx.v_tb = vdup_n_u8(mp->tb);
    ctx.v_tr_s = vdupq_n_u16((uint16_t)mp->tr * (uint16_t)mp->strength_u8);
    ctx.v_tg_s = vdupq_n_u16((uint16_t)mp->tg * (uint16_t)mp->strength_u8);
    ctx.v_tb_s = vdupq_n_u16((uint16_t)mp->tb * (uint16_t)mp->strength_u8);
    ctx.v_keep = vdup_n_u8(mp->keep_u8);
    ctx.v_alpha = vdup_n_u8(mp->alpha_u8);
    return ctx;
}

static inline uint8x8x4_t neon_modulate_8(uint8x8x4_t s, const NeonModCtx *ctx)
{
    if (ctx->rgb_mode == 1) {
        s.val[0] = neon_div255_round_u16(vmull_u8(s.val[0], ctx->v_tr));
        s.val[1] = neon_div255_round_u16(vmull_u8(s.val[1], ctx->v_tg));
        s.val[2] = neon_div255_round_u16(vmull_u8(s.val[2], ctx->v_tb));
    } else if (ctx->rgb_mode == 2) {
        s.val[0] = neon_div255_round_u16(vmlal_u8(ctx->v_tr_s, s.val[0], ctx->v_keep));
        s.val[1] = neon_div255_round_u16(vmlal_u8(ctx->v_tg_s, s.val[1], ctx->v_keep));
        s.val[2] = neon_div255_round_u16(vmlal_u8(ctx->v_tb_s, s.val[2], ctx->v_keep));
    }
    if (!ctx->unit_alpha) {
        s.val[3] = neon_div255_round_u16(vmull_u8(s.val[3], ctx->v_alpha));
    }
    return s;
}

static inline void neon_store_blended_8(uint8_t *restrict dst, uint8x8x4_t s, const NeonModCtx *ctx, int blend)
{
    if (blend == SWITCH_BLEND_COPY_ALL) {
        vst4_u8(dst, s);
        return;
    }
    uint8x8_t a = s.val[3];
    if (neon_all_zero_u8x8(a))
        return;
    if ((blend == SWITCH_BLEND_ALPHA || blend == SWITCH_BLEND_OPAQUE) && neon_all_255_u8x8(a)) {
        vst4_u8(dst, s);
        return;
    }
    uint8x8x4_t d = vld4_u8(dst);
    if (blend == SWITCH_BLEND_COPY) {
        uint8x8_t mask = vcgt_u8(a, ctx->vzero);
        d.val[0] = vbsl_u8(mask, s.val[0], d.val[0]);
        d.val[1] = vbsl_u8(mask, s.val[1], d.val[1]);
        d.val[2] = vbsl_u8(mask, s.val[2], d.val[2]);
        d.val[3] = vbsl_u8(mask, a, d.val[3]);
    } else if (blend == SWITCH_BLEND_ADDITIVE) {
        d.val[0] = vqadd_u8(d.val[0], neon_div255_round_u16(vmull_u8(s.val[0], a)));
        d.val[1] = vqadd_u8(d.val[1], neon_div255_round_u16(vmull_u8(s.val[1], a)));
        d.val[2] = vqadd_u8(d.val[2], neon_div255_round_u16(vmull_u8(s.val[2], a)));
        d.val[3] = vqadd_u8(d.val[3], neon_div255_round_u16(vmull_u8(a, a)));
    } else if (blend == SWITCH_BLEND_SUBTRACTIVE) {
        d.val[0] = vqsub_u8(d.val[0], neon_div255_round_u16(vmull_u8(s.val[0], a)));
        d.val[1] = vqsub_u8(d.val[1], neon_div255_round_u16(vmull_u8(s.val[1], a)));
        d.val[2] = vqsub_u8(d.val[2], neon_div255_round_u16(vmull_u8(s.val[2], a)));
        d.val[3] = vqsub_u8(d.val[3], neon_div255_round_u16(vmull_u8(a, a)));
    } else {
        uint8x8_t inv = vsub_u8(ctx->v255, a);
        d.val[0] = neon_div255_round_u16(vmlal_u8(vmull_u8(s.val[0], a), d.val[0], inv));
        d.val[1] = neon_div255_round_u16(vmlal_u8(vmull_u8(s.val[1], a), d.val[1], inv));
        d.val[2] = neon_div255_round_u16(vmlal_u8(vmull_u8(s.val[2], a), d.val[2], inv));
        d.val[3] = neon_div255_round_u16(vmlal_u8(vmull_u8(a, a), d.val[3], inv));
    }
    vst4_u8(dst, d);
}

#if RASTER_USE_NEON && defined(__aarch64__)
// 4-pixel NEON modulation + blend for narrow subpixel-translated sprites (e.g. Arterial's 1,526 4x13 road dots)
// and 4..7px remainder tails. Bit-exact (0-diff) to scalar FragmentUnorm ChannelLuts + blend_pixel_u8.
static inline void neon_blend_4px_rgba(
    uint8_t *restrict dst, uint32x4_t px4, int unmodulated,
    const ChannelLuts *luts, const ModParams *mp, int blend)
{
    static const uint8_t kAlphaIdx[16] = {
        3, 3, 3, 3, 7, 7, 7, 7, 11, 11, 11, 11, 15, 15, 15, 15
    };
    uint8x16_t s8 = vreinterpretq_u8_u32(px4);
    if (!unmodulated) {
        uint8_t tmp[16];
        vst1q_u8(tmp, s8);
        if (mp->rgb_mode != 0) {
            const uint8_t *lr = luts->r, *lg = luts->g, *lb = luts->b;
            tmp[0]  = lr[tmp[0]];  tmp[1]  = lg[tmp[1]];  tmp[2]  = lb[tmp[2]];
            tmp[4]  = lr[tmp[4]];  tmp[5]  = lg[tmp[5]];  tmp[6]  = lb[tmp[6]];
            tmp[8]  = lr[tmp[8]];  tmp[9]  = lg[tmp[9]];  tmp[10] = lb[tmp[10]];
            tmp[12] = lr[tmp[12]]; tmp[13] = lg[tmp[13]]; tmp[14] = lb[tmp[14]];
        }
        if (!mp->unit_alpha) {
            const uint8_t *la = luts->a;
            tmp[3] = la[tmp[3]]; tmp[7] = la[tmp[7]]; tmp[11] = la[tmp[11]]; tmp[15] = la[tmp[15]];
        }
        s8 = vld1q_u8(tmp);
        px4 = vreinterpretq_u32_u8(s8);
    }

    if (blend == SWITCH_BLEND_COPY_ALL) {
        vst1q_u8(dst, s8);
        return;
    }
    if (vmaxvq_u32(px4) < 0x01000000u)
        return;
    if ((unmodulated || blend == SWITCH_BLEND_ALPHA || blend == SWITCH_BLEND_OPAQUE)
        && vminvq_u32(px4) >= 0xff000000u) {
        vst1q_u8(dst, s8);
        return;
    }

    uint8x16_t a8 = vqtbl1q_u8(s8, vld1q_u8(kAlphaIdx));
    uint8x16_t d8 = vld1q_u8(dst);
    uint8x16_t out;
    if (!unmodulated && blend == SWITCH_BLEND_COPY) {
        uint8x16_t mask = vcgtq_u8(a8, vdupq_n_u8(0));
        out = vbslq_u8(mask, s8, d8);
    } else if (!unmodulated && blend == SWITCH_BLEND_ADDITIVE) {
        uint8x8_t lo = neon_div255_round_u16(vmull_u8(vget_low_u8(s8), vget_low_u8(a8)));
        uint8x8_t hi = neon_div255_round_u16(vmull_u8(vget_high_u8(s8), vget_high_u8(a8)));
        out = vqaddq_u8(d8, vcombine_u8(lo, hi));
    } else if (!unmodulated && blend == SWITCH_BLEND_SUBTRACTIVE) {
        uint8x8_t lo = neon_div255_round_u16(vmull_u8(vget_low_u8(s8), vget_low_u8(a8)));
        uint8x8_t hi = neon_div255_round_u16(vmull_u8(vget_high_u8(s8), vget_high_u8(a8)));
        out = vqsubq_u8(d8, vcombine_u8(lo, hi));
    } else {
        uint8x16_t inv8 = vsubq_u8(vdupq_n_u8(255), a8);
        uint8x8_t lo = neon_div255_round_u16(
            vmlal_u8(vmull_u8(vget_low_u8(s8), vget_low_u8(a8)), vget_low_u8(d8), vget_low_u8(inv8)));
        uint8x8_t hi = neon_div255_round_u16(
            vmlal_u8(vmull_u8(vget_high_u8(s8), vget_high_u8(a8)), vget_high_u8(d8), vget_high_u8(inv8)));
        out = vcombine_u8(lo, hi);
    }
    vst1q_u8(dst, out);
}
#endif

static inline void neon_store_poly_8(uint8_t *restrict dst, uint8x8x4_t s, int blend)
{
    if (blend == SWITCH_POLY_BLEND_REPLACE) {
        vst4_u8(dst, s);
        return;
    }
    uint8x8_t a = s.val[3];
    if (neon_all_zero_u8x8(a))
        return;
    if (blend == SWITCH_POLY_BLEND_ALPHA && neon_all_255_u8x8(a)) {
        vst4_u8(dst, s);
        return;
    }
    uint8x8x4_t d = vld4_u8(dst);
    if (blend == SWITCH_POLY_BLEND_ADDITIVE) {
        d.val[0] = vqadd_u8(d.val[0], neon_div255_round_u16(vmull_u8(s.val[0], a)));
        d.val[1] = vqadd_u8(d.val[1], neon_div255_round_u16(vmull_u8(s.val[1], a)));
        d.val[2] = vqadd_u8(d.val[2], neon_div255_round_u16(vmull_u8(s.val[2], a)));
        d.val[3] = vqadd_u8(d.val[3], neon_div255_round_u16(vmull_u8(a, a)));
    } else if (blend == SWITCH_POLY_BLEND_SUBTRACTIVE) {
        d.val[0] = vqsub_u8(d.val[0], neon_div255_round_u16(vmull_u8(s.val[0], a)));
        d.val[1] = vqsub_u8(d.val[1], neon_div255_round_u16(vmull_u8(s.val[1], a)));
        d.val[2] = vqsub_u8(d.val[2], neon_div255_round_u16(vmull_u8(s.val[2], a)));
        d.val[3] = vqsub_u8(d.val[3], neon_div255_round_u16(vmull_u8(a, a)));
    } else {
        uint8x8_t inv = vsub_u8(vdup_n_u8(255), a);
        d.val[0] = neon_div255_round_u16(vmlal_u8(vmull_u8(s.val[0], a), d.val[0], inv));
        d.val[1] = neon_div255_round_u16(vmlal_u8(vmull_u8(s.val[1], a), d.val[1], inv));
        d.val[2] = neon_div255_round_u16(vmlal_u8(vmull_u8(s.val[2], a), d.val[2], inv));
        d.val[3] = neon_div255_round_u16(vmlal_u8(vmull_u8(a, a), d.val[3], inv));
    }
    vst4_u8(dst, d);
}

static void neon_blend_span_mod(
    uint8_t *restrict dst, const uint8_t *restrict src, int count,
    const ModParams *mp, const ChannelLuts *luts, int blend)
{
    if (blend == SWITCH_BLEND_COPY_ALL && mp->rgb_mode == 0 && mp->unit_alpha) {
        memcpy(dst, src, (size_t)count * 4u);
        return;
    }
    NeonModCtx ctx = neon_mod_ctx_init(mp);
    int i = 0;
    if (blend == SWITCH_BLEND_COPY_ALL) {
        for (; i + 8 <= count; i += 8) {
            uint8x8x4_t s = neon_modulate_8(vld4_u8(src + (size_t)i * 4u), &ctx);
            vst4_u8(dst + (size_t)i * 4u, s);
        }
    } else if (blend == SWITCH_BLEND_COPY) {
        for (; i + 8 <= count; i += 8) {
            uint8x8x4_t raw = vld4_u8(src + (size_t)i * 4u);
            if (neon_all_zero_u8x8(raw.val[3]))
                continue;
            uint8x8x4_t s = neon_modulate_8(raw, &ctx);
            uint8x8_t a = s.val[3];
            if (!ctx.unit_alpha && neon_all_zero_u8x8(a))
                continue;
            if (neon_all_255_u8x8(a)) {
                vst4_u8(dst + (size_t)i * 4u, s);
                continue;
            }
            uint8x8x4_t d = vld4_u8(dst + (size_t)i * 4u);
            uint8x8_t mask = vcgt_u8(a, ctx.vzero);
            d.val[0] = vbsl_u8(mask, s.val[0], d.val[0]);
            d.val[1] = vbsl_u8(mask, s.val[1], d.val[1]);
            d.val[2] = vbsl_u8(mask, s.val[2], d.val[2]);
            d.val[3] = vbsl_u8(mask, a, d.val[3]);
            vst4_u8(dst + (size_t)i * 4u, d);
        }
    } else if (blend == SWITCH_BLEND_ADDITIVE) {
        for (; i + 8 <= count; i += 8) {
            uint8x8x4_t raw = vld4_u8(src + (size_t)i * 4u);
            if (neon_all_zero_u8x8(raw.val[3]))
                continue;
            uint8x8x4_t s = neon_modulate_8(raw, &ctx);
            uint8x8_t a = s.val[3];
            if (!ctx.unit_alpha && neon_all_zero_u8x8(a))
                continue;
            uint8x8x4_t d = vld4_u8(dst + (size_t)i * 4u);
            d.val[0] = vqadd_u8(d.val[0], neon_div255_round_u16(vmull_u8(s.val[0], a)));
            d.val[1] = vqadd_u8(d.val[1], neon_div255_round_u16(vmull_u8(s.val[1], a)));
            d.val[2] = vqadd_u8(d.val[2], neon_div255_round_u16(vmull_u8(s.val[2], a)));
            d.val[3] = vqadd_u8(d.val[3], neon_div255_round_u16(vmull_u8(a, a)));
            vst4_u8(dst + (size_t)i * 4u, d);
        }
    } else if (blend == SWITCH_BLEND_SUBTRACTIVE) {
        for (; i + 8 <= count; i += 8) {
            uint8x8x4_t raw = vld4_u8(src + (size_t)i * 4u);
            if (neon_all_zero_u8x8(raw.val[3]))
                continue;
            uint8x8x4_t s = neon_modulate_8(raw, &ctx);
            uint8x8_t a = s.val[3];
            if (!ctx.unit_alpha && neon_all_zero_u8x8(a))
                continue;
            uint8x8x4_t d = vld4_u8(dst + (size_t)i * 4u);
            d.val[0] = vqsub_u8(d.val[0], neon_div255_round_u16(vmull_u8(s.val[0], a)));
            d.val[1] = vqsub_u8(d.val[1], neon_div255_round_u16(vmull_u8(s.val[1], a)));
            d.val[2] = vqsub_u8(d.val[2], neon_div255_round_u16(vmull_u8(s.val[2], a)));
            d.val[3] = vqsub_u8(d.val[3], neon_div255_round_u16(vmull_u8(a, a)));
            vst4_u8(dst + (size_t)i * 4u, d);
        }
    } else {
        for (; i + 8 <= count; i += 8) {
            uint8x8x4_t raw = vld4_u8(src + (size_t)i * 4u);
            if (neon_all_zero_u8x8(raw.val[3]))
                continue;
            uint8x8x4_t s = neon_modulate_8(raw, &ctx);
            uint8x8_t a = s.val[3];
            if (!ctx.unit_alpha && neon_all_zero_u8x8(a))
                continue;
            if (neon_all_255_u8x8(a)) {
                vst4_u8(dst + (size_t)i * 4u, s);
                continue;
            }
            uint8x8x4_t d = vld4_u8(dst + (size_t)i * 4u);
            uint8x8_t inv = vsub_u8(ctx.v255, a);
            d.val[0] = neon_div255_round_u16(vmlal_u8(vmull_u8(s.val[0], a), d.val[0], inv));
            d.val[1] = neon_div255_round_u16(vmlal_u8(vmull_u8(s.val[1], a), d.val[1], inv));
            d.val[2] = neon_div255_round_u16(vmlal_u8(vmull_u8(s.val[2], a), d.val[2], inv));
            d.val[3] = neon_div255_round_u16(vmlal_u8(vmull_u8(a, a), d.val[3], inv));
            vst4_u8(dst + (size_t)i * 4u, d);
        }
    }
    int skip_zero = (blend != SWITCH_BLEND_COPY_ALL);
    for (; i < count; i++) {
        const uint8_t *sp = src + (size_t)i * 4u;
        uint8_t sa = luts->a[sp[3]];
        if (sa != 0u || !skip_zero) {
            blend_pixel_u8(dst + (size_t)i * 4u, luts->r[sp[0]], luts->g[sp[1]], luts->b[sp[2]], sa, blend);
        }
    }
}

static inline void neon_lerp_rows_u8(
    uint8_t *restrict out, const uint8_t *restrict row_a, const uint8_t *restrict row_b,
    int pixel_count, int wy)
{
    int bytes = pixel_count * 4;
    int i = 0;
    uint8x8_t v_uy = vdup_n_u8((uint8_t)(WEIGHT_ONE - wy));
    uint8x8_t v_wy = vdup_n_u8((uint8_t)wy);
    for (; i + 16 <= bytes; i += 16) {
        uint8x16_t a = vld1q_u8(row_a + i);
        uint8x16_t b = vld1q_u8(row_b + i);
        uint8x8_t lo = vrshrn_n_u16(vmlal_u8(vmull_u8(vget_low_u8(a), v_uy), vget_low_u8(b), v_wy), 8);
        uint8x8_t hi = vrshrn_n_u16(vmlal_u8(vmull_u8(vget_high_u8(a), v_uy), vget_high_u8(b), v_wy), 8);
        vst1q_u8(out + i, vcombine_u8(lo, hi));
    }
    for (; i + 8 <= bytes; i += 8) {
        uint8x8_t a = vld1_u8(row_a + i);
        uint8x8_t b = vld1_u8(row_b + i);
        vst1_u8(out + i, vrshrn_n_u16(vmlal_u8(vmull_u8(a, v_uy), b, v_wy), 8));
    }
    uint32_t uy = (uint32_t)(WEIGHT_ONE - wy);
    uint32_t wy32 = (uint32_t)wy;
    for (; i < bytes; i++)
        out[i] = (uint8_t)((row_a[i] * uy + row_b[i] * wy32 + 128u) >> 8);
}
#endif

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
#if RASTER_USE_NEON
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
#if RASTER_USE_NEON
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
                int start = x++;
                while (x < span_w) {
                    uint32_t p = srow[x];
                    if (p >= 0xff000000u || (p & 0xff000000u) == 0u) break;
                    x++;
                }
#if RASTER_USE_NEON
                int run = x - start;
                if (run >= 8) {
                    neon_blend_span_scaled_alpha((uint8_t *)(drow + start), (const uint8_t *)(srow + start),
                                                 run, opaque_a, lut_a);
                } else
#endif
                {
                    for (int k = start; k < x; k++) {
                        const uint8_t *sp = (const uint8_t *)(srow + k);
                        uint8_t sa = lut_a[sp[3]];
                        if (sa)
                            blend_pixel_u8((uint8_t *)(drow + k), sp[0], sp[1], sp[2], sa, SWITCH_BLEND_ALPHA);
                    }
                }
            }
        }
    }
}

static void blit_translated_lut_span(
    uint8_t *restrict dst, int dst_w,
    const uint8_t *restrict src, int src_w,
    int src_x, int src_y, int tx, int ty,
    int x0, int y0, int x1, int y1,
    const ChannelLuts *luts, const ModParams *mp, int blend)
{
    int span_w = x1 - x0;
    if (span_w <= 0 || y1 <= y0) return;

    int src_base_x = src_x + x0 - tx;
    int skip_zero = (blend != SWITCH_BLEND_COPY_ALL);
#if !RASTER_USE_NEON
    (void)mp;
#endif

    for (int y = y0; y < y1; y++) {
        const uint32_t *srow = (const uint32_t *)(src + ((size_t)(src_y + y - ty) * (size_t)src_w + (size_t)src_base_x) * 4u);
        uint8_t *drow = dst + ((size_t)y * (size_t)dst_w + (size_t)x0) * 4u;
        if (!skip_zero) {
            if (luts->identity_rgb && luts->a[255] == 255u && luts->a[1] == 1u) {
                memcpy(drow, srow, (size_t)span_w * 4u);
                continue;
            }
#if RASTER_USE_NEON
            if (span_w >= 8) {
                neon_blend_span_mod(drow, (const uint8_t *)srow, span_w, mp, luts, blend);
                continue;
            }
#endif
            for (int x = 0; x < span_w; x++) {
                const uint8_t *sp = (const uint8_t *)(srow + x);
                blend_pixel_u8(drow + (size_t)x * 4u, luts->r[sp[0]], luts->g[sp[1]], luts->b[sp[2]], luts->a[sp[3]], blend);
            }
            continue;
        }

        int x = 0;
        while (x < span_w) {
            if ((srow[x] & 0xff000000u) == 0u) {
                x++;
                while (x < span_w && (srow[x] & 0xff000000u) == 0u) x++;
                continue;
            }
            int start = x++;
            while (x < span_w && (srow[x] & 0xff000000u) != 0u) x++;
            int run = x - start;
#if RASTER_USE_NEON
            if (run >= 8) {
                neon_blend_span_mod(drow + (size_t)start * 4u, (const uint8_t *)(srow + start), run, mp, luts, blend);
                continue;
            }
#endif
            for (int k = start; k < start + run; k++) {
                const uint8_t *sp = (const uint8_t *)(srow + k);
                uint8_t sa = luts->a[sp[3]];
                if (sa != 0u)
                    blend_pixel_u8(drow + (size_t)k * 4u, luts->r[sp[0]], luts->g[sp[1]], luts->b[sp[2]], sa, blend);
            }
        }
    }
}

static void blit_subpixel_translated(
    uint8_t *restrict dst, int dst_w,
    const uint8_t *restrict src, int src_w, int src_h,
    int src_x, int src_y, int width, int height,
    double m_tx, double m_ty, int x0, int y0, int x1, int y1,
    int unmodulated, const ChannelLuts *luts, const ModParams *mp, int blend)
{
    int vx0 = x0, vx1 = x1;
    while (vx0 < vx1) {
        double u = (vx0 + 0.5) - m_tx;
        if (u >= 0.0 && u < (double)width) break;
        vx0++;
    }
    while (vx1 > vx0) {
        double u = (vx1 - 1 + 0.5) - m_tx;
        if (u >= 0.0 && u < (double)width) break;
        vx1--;
    }
    int vy0 = y0, vy1 = y1;
    while (vy0 < vy1) {
        double v = (vy0 + 0.5) - m_ty;
        if (v >= 0.0 && v < (double)height) break;
        vy0++;
    }
    while (vy1 > vy0) {
        double v = (vy1 - 1 + 0.5) - m_ty;
        if (v >= 0.0 && v < (double)height) break;
        vy1--;
    }
    if (vx1 <= vx0 || vy1 <= vy0) return;

    double fx = floor(-m_tx);
    double fy = floor(-m_ty);
    double frac_x = (-m_tx - fx) * (double)WEIGHT_ONE;
    int wx = (int)(frac_x + 0.5);
    if (frac_x - floor(frac_x) == 0.5 && (wx & 1)) wx--;
    int base_sx = src_x + (int)fx;
    if (wx >= WEIGHT_ONE) { wx = 0; base_sx++; }

    double frac_y = (-m_ty - fy) * (double)WEIGHT_ONE;
    int wy = (int)(frac_y + 0.5);
    if (frac_y - floor(frac_y) == 0.5 && (wy & 1)) wy--;
    int base_sy = src_y + (int)fy;
    if (wy >= WEIGHT_ONE) { wy = 0; base_sy++; }

    int need_right = (wx != 0) ? 1 : 0;
    int ix0 = vx0;
    if (base_sx + ix0 < 0) ix0 = -base_sx;
    if (ix0 > vx1) ix0 = vx1;
    int ix1 = vx1;
    if (base_sx + (ix1 - 1) + need_right >= src_w) ix1 = src_w - need_right - base_sx;
    if (ix1 < ix0) ix1 = ix0;

    int allow_zero_skip = (blend != SWITCH_BLEND_COPY_ALL);
    int last_x = src_w - 1;
    int last_y = src_h - 1;
#if RASTER_USE_NEON
    int ilen = ix1 - ix0;
#if defined(__aarch64__)
    if (ilen < 4) {
#else
    if (ilen < 8) {
#endif
        for (int y = vy0; y < vy1; y++) {
            int sy0 = base_sy + y;
            int ya = sy0 < 0 ? 0 : (sy0 > last_y ? last_y : sy0);
            int sy1 = sy0 + 1;
            int yb = sy1 < 0 ? 0 : (sy1 > last_y ? last_y : sy1);
            const uint32_t *row_a = (const uint32_t *)(src + (size_t)ya * (size_t)src_w * 4u);
            const uint32_t *row_b = (const uint32_t *)(src + (size_t)yb * (size_t)src_w * 4u);
            uint8_t *drow = dst + (size_t)y * (size_t)dst_w * 4u;
            for (int x = vx0; x < ix0; x++) {
                int sx = base_sx + x;
                int xa = sx < 0 ? 0 : (sx > last_x ? last_x : sx);
                int xb = (sx + 1) < 0 ? 0 : ((sx + 1) > last_x ? last_x : (sx + 1));
                uint8_t r, g, b, a;
                sample_bilinear_rows(row_a, row_b, xa, xb, wx, wy, allow_zero_skip, &r, &g, &b, &a);
                if (unmodulated) {
                    if (a != 0u) blend_pixel_u8(drow + (size_t)x * 4u, r, g, b, a, SWITCH_BLEND_ALPHA);
                } else {
                    uint8_t sa = luts->a[a];
                    if (sa != 0u || !allow_zero_skip)
                        blend_pixel_u8(drow + (size_t)x * 4u, luts->r[r], luts->g[g], luts->b[b], sa, blend);
                }
            }
            for (int x = ix0; x < ix1; x++) {
                int sx = base_sx + x;
                uint8_t r, g, b, a;
                sample_bilinear_rows(row_a, row_b, sx, sx + need_right, wx, wy, allow_zero_skip, &r, &g, &b, &a);
                if (unmodulated) {
                    if (a != 0u) blend_pixel_u8(drow + (size_t)x * 4u, r, g, b, a, SWITCH_BLEND_ALPHA);
                } else {
                    uint8_t sa = luts->a[a];
                    if (sa != 0u || !allow_zero_skip)
                        blend_pixel_u8(drow + (size_t)x * 4u, luts->r[r], luts->g[g], luts->b[b], sa, blend);
                }
            }
            for (int x = ix1; x < vx1; x++) {
                int sx = base_sx + x;
                int xa = sx < 0 ? 0 : (sx > last_x ? last_x : sx);
                int xb = (sx + 1) < 0 ? 0 : ((sx + 1) > last_x ? last_x : (sx + 1));
                uint8_t r, g, b, a;
                sample_bilinear_rows(row_a, row_b, xa, xb, wx, wy, allow_zero_skip, &r, &g, &b, &a);
                if (unmodulated) {
                    if (a != 0u) blend_pixel_u8(drow + (size_t)x * 4u, r, g, b, a, SWITCH_BLEND_ALPHA);
                } else {
                    uint8_t sa = luts->a[a];
                    if (sa != 0u || !allow_zero_skip)
                        blend_pixel_u8(drow + (size_t)x * 4u, luts->r[r], luts->g[g], luts->b[b], sa, blend);
                }
            }
        }
        return;
    }
    NeonModCtx ctx;
    if (!unmodulated)
        ctx = neon_mod_ctx_init(mp);
    const uint8x8_t v255 = vdup_n_u8(255);
    const uint8x8_t v_ux = vdup_n_u8((uint8_t)(WEIGHT_ONE - wx));
    const uint8x8_t v_wx = vdup_n_u8((uint8_t)wx);
    const uint8x8_t v_uy8 = vdup_n_u8((uint8_t)(WEIGHT_ONE - wy));
    const uint8x8_t v_wy8 = vdup_n_u8((uint8_t)wy);
    const uint16_t uy16 = (uint16_t)(WEIGHT_ONE - wy);
    const uint16_t wy16 = (uint16_t)wy;
#if defined(__aarch64__)
    const uint8x16_t v_wx16 = vdupq_n_u8((uint8_t)wx);
    const uint8x16_t v_wy16 = vdupq_n_u8((uint8_t)wy);
#endif
#else
    (void)mp;
#endif

    for (int y = vy0; y < vy1; y++) {
        int sy0 = base_sy + y;
        int ya = sy0 < 0 ? 0 : (sy0 > last_y ? last_y : sy0);
        int sy1 = sy0 + 1;
        int yb = sy1 < 0 ? 0 : (sy1 > last_y ? last_y : sy1);
        const uint32_t *row_a = (const uint32_t *)(src + (size_t)ya * (size_t)src_w * 4u);
        const uint32_t *row_b = (const uint32_t *)(src + (size_t)yb * (size_t)src_w * 4u);
        uint8_t *drow = dst + (size_t)y * (size_t)dst_w * 4u;

        // Left clamped edge (typically 0-1 pixel).
        for (int x = vx0; x < ix0; x++) {
            int sx = base_sx + x;
            int xa = sx < 0 ? 0 : (sx > last_x ? last_x : sx);
            int xb = (sx + 1) < 0 ? 0 : ((sx + 1) > last_x ? last_x : (sx + 1));
            uint8_t r, g, b, a;
            sample_bilinear_rows(row_a, row_b, xa, xb, wx, wy, allow_zero_skip, &r, &g, &b, &a);
            if (unmodulated) {
                if (a != 0u) blend_pixel_u8(drow + (size_t)x * 4u, r, g, b, a, SWITCH_BLEND_ALPHA);
            } else {
                uint8_t sa = luts->a[a];
                if (sa != 0u || !allow_zero_skip)
                    blend_pixel_u8(drow + (size_t)x * 4u, luts->r[r], luts->g[g], luts->b[b], sa, blend);
            }
        }

        // Interior span [ix0, ix1): sx and sx + need_right strictly in [0, src_w - 1].
        int x = ix0;
#if RASTER_USE_NEON
        if (ilen >= 8) {
            if (wx == 0 && (wy == 0 || ya == yb)) {
                const uint8_t *sp = (const uint8_t *)(row_a + (base_sx + ix0));
                if (unmodulated)
                    neon_blend_span_alpha(drow + (size_t)ix0 * 4u, sp, ilen);
                else
                    neon_blend_span_mod(drow + (size_t)ix0 * 4u, sp, ilen, mp, luts, blend);
                x = ix1;
            } else if (wy == 0 || ya == yb) {
                for (; x + 8 <= ix1; x += 8) {
                    int sx = base_sx + x;
                    uint8x8x4_t p0 = vld4_u8((const uint8_t *)(row_a + sx));
                    uint8x8x4_t p1 = vld4_u8((const uint8_t *)(row_a + sx + 1));
                    uint8x8x4_t s;
                    s.val[3] = vrshrn_n_u16(vmlal_u8(vmull_u8(p0.val[3], v_ux), p1.val[3], v_wx), 8);
                    if (allow_zero_skip && neon_all_zero_u8x8(s.val[3]))
                        continue;
                    s.val[0] = vrshrn_n_u16(vmlal_u8(vmull_u8(p0.val[0], v_ux), p1.val[0], v_wx), 8);
                    s.val[1] = vrshrn_n_u16(vmlal_u8(vmull_u8(p0.val[1], v_ux), p1.val[1], v_wx), 8);
                    s.val[2] = vrshrn_n_u16(vmlal_u8(vmull_u8(p0.val[2], v_ux), p1.val[2], v_wx), 8);
                    if (unmodulated) {
                        uint8x8x4_t d = vld4_u8(drow + (size_t)x * 4u);
                        uint8x8_t a = s.val[3];
                        uint8x8_t inv = vsub_u8(v255, a);
                        d.val[0] = neon_div255_round_u16(vmlal_u8(vmull_u8(s.val[0], a), d.val[0], inv));
                        d.val[1] = neon_div255_round_u16(vmlal_u8(vmull_u8(s.val[1], a), d.val[1], inv));
                        d.val[2] = neon_div255_round_u16(vmlal_u8(vmull_u8(s.val[2], a), d.val[2], inv));
                        d.val[3] = neon_div255_round_u16(vmlal_u8(vmull_u8(a, a), d.val[3], inv));
                        vst4_u8(drow + (size_t)x * 4u, d);
                    } else {
                        neon_store_blended_8(drow + (size_t)x * 4u, neon_modulate_8(s, &ctx), &ctx, blend);
                    }
                }
            } else if (wx == 0) {
                for (; x + 8 <= ix1; x += 8) {
                    int sx = base_sx + x;
                    uint8x8x4_t pa = vld4_u8((const uint8_t *)(row_a + sx));
                    uint8x8x4_t pb = vld4_u8((const uint8_t *)(row_b + sx));
                    uint8x8x4_t s;
                    s.val[3] = vrshrn_n_u16(vmlal_u8(vmull_u8(pa.val[3], v_uy8), pb.val[3], v_wy8), 8);
                    if (allow_zero_skip && neon_all_zero_u8x8(s.val[3]))
                        continue;
                    s.val[0] = vrshrn_n_u16(vmlal_u8(vmull_u8(pa.val[0], v_uy8), pb.val[0], v_wy8), 8);
                    s.val[1] = vrshrn_n_u16(vmlal_u8(vmull_u8(pa.val[1], v_uy8), pb.val[1], v_wy8), 8);
                    s.val[2] = vrshrn_n_u16(vmlal_u8(vmull_u8(pa.val[2], v_uy8), pb.val[2], v_wy8), 8);
                    if (unmodulated) {
                        uint8x8x4_t d = vld4_u8(drow + (size_t)x * 4u);
                        uint8x8_t a = s.val[3];
                        uint8x8_t inv = vsub_u8(v255, a);
                        d.val[0] = neon_div255_round_u16(vmlal_u8(vmull_u8(s.val[0], a), d.val[0], inv));
                        d.val[1] = neon_div255_round_u16(vmlal_u8(vmull_u8(s.val[1], a), d.val[1], inv));
                        d.val[2] = neon_div255_round_u16(vmlal_u8(vmull_u8(s.val[2], a), d.val[2], inv));
                        d.val[3] = neon_div255_round_u16(vmlal_u8(vmull_u8(a, a), d.val[3], inv));
                        vst4_u8(drow + (size_t)x * 4u, d);
                    } else {
                        neon_store_blended_8(drow + (size_t)x * 4u, neon_modulate_8(s, &ctx), &ctx, blend);
                    }
                }
            } else {
                for (; x + 8 <= ix1; x += 8) {
                    int sx = base_sx + x;
                    uint8x8x4_t p00 = vld4_u8((const uint8_t *)(row_a + sx));
                    uint8x8x4_t p10 = vld4_u8((const uint8_t *)(row_a + sx + 1));
                    uint8x8x4_t p01 = vld4_u8((const uint8_t *)(row_b + sx));
                    uint8x8x4_t p11 = vld4_u8((const uint8_t *)(row_b + sx + 1));
                    uint8x8x4_t s;
                    s.val[3] = neon_bilerp_2d_u8(p00.val[3], p10.val[3], p01.val[3], p11.val[3], v_ux, v_wx, uy16, wy16);
                    if (allow_zero_skip && neon_all_zero_u8x8(s.val[3]))
                        continue;
                    s.val[0] = neon_bilerp_2d_u8(p00.val[0], p10.val[0], p01.val[0], p11.val[0], v_ux, v_wx, uy16, wy16);
                    s.val[1] = neon_bilerp_2d_u8(p00.val[1], p10.val[1], p01.val[1], p11.val[1], v_ux, v_wx, uy16, wy16);
                    s.val[2] = neon_bilerp_2d_u8(p00.val[2], p10.val[2], p01.val[2], p11.val[2], v_ux, v_wx, uy16, wy16);
                    if (unmodulated) {
                        uint8x8x4_t d = vld4_u8(drow + (size_t)x * 4u);
                        uint8x8_t a = s.val[3];
                        uint8x8_t inv = vsub_u8(v255, a);
                        d.val[0] = neon_div255_round_u16(vmlal_u8(vmull_u8(s.val[0], a), d.val[0], inv));
                        d.val[1] = neon_div255_round_u16(vmlal_u8(vmull_u8(s.val[1], a), d.val[1], inv));
                        d.val[2] = neon_div255_round_u16(vmlal_u8(vmull_u8(s.val[2], a), d.val[2], inv));
                        d.val[3] = neon_div255_round_u16(vmlal_u8(vmull_u8(a, a), d.val[3], inv));
                        vst4_u8(drow + (size_t)x * 4u, d);
                    } else {
                        neon_store_blended_8(drow + (size_t)x * 4u, neon_modulate_8(s, &ctx), &ctx, blend);
                    }
                }
            }
        }
#if defined(__aarch64__)
        if (x + 4 <= ix1) {
            int sx = base_sx + x;
            uint32x4_t px4;
            if (wx == 0 && (wy == 0 || ya == yb)) {
                px4 = vld1q_u32(row_a + sx);
            } else if (wy == 0 || ya == yb) {
                px4 = neon_lerp_h4_vec(vld1q_u32(row_a + sx), vld1q_u32(row_a + sx + 1), v_wx16);
            } else if (wx == 0) {
                px4 = neon_lerp_h4_vec(vld1q_u32(row_a + sx), vld1q_u32(row_b + sx), v_wy16);
            } else {
                px4 = neon_bilerp_2d_4x_const_wy(
                    vld1q_u32(row_a + sx), vld1q_u32(row_a + sx + 1),
                    vld1q_u32(row_b + sx), vld1q_u32(row_b + sx + 1),
                    v_wx16, uy16, wy16);
            }
            if (!(allow_zero_skip && vmaxvq_u32(px4) < 0x01000000u))
                neon_blend_4px_rgba(drow + (size_t)x * 4u, px4, unmodulated, luts, mp, blend);
            x += 4;
        }
#endif
#endif
        for (; x < ix1; x++) {
            int sx = base_sx + x;
            uint8_t r, g, b, a;
            sample_bilinear_rows(row_a, row_b, sx, sx + need_right, wx, wy, allow_zero_skip, &r, &g, &b, &a);
            if (unmodulated) {
                if (a != 0u) blend_pixel_u8(drow + (size_t)x * 4u, r, g, b, a, SWITCH_BLEND_ALPHA);
            } else {
                uint8_t sa = luts->a[a];
                if (sa != 0u || !allow_zero_skip)
                    blend_pixel_u8(drow + (size_t)x * 4u, luts->r[r], luts->g[g], luts->b[b], sa, blend);
            }
        }

        // Right clamped edge (typically 0-1 pixel).
        for (int x = ix1; x < vx1; x++) {
            int sx = base_sx + x;
            int xa = sx < 0 ? 0 : (sx > last_x ? last_x : sx);
            int xb = (sx + 1) < 0 ? 0 : ((sx + 1) > last_x ? last_x : (sx + 1));
            uint8_t r, g, b, a;
            sample_bilinear_rows(row_a, row_b, xa, xb, wx, wy, allow_zero_skip, &r, &g, &b, &a);
            if (unmodulated) {
                if (a != 0u) blend_pixel_u8(drow + (size_t)x * 4u, r, g, b, a, SWITCH_BLEND_ALPHA);
            } else {
                uint8_t sa = luts->a[a];
                if (sa != 0u || !allow_zero_skip)
                    blend_pixel_u8(drow + (size_t)x * 4u, luts->r[r], luts->g[g], luts->b[b], sa, blend);
            }
        }
    }
}

static void blit_integer_hflip(
    uint8_t *restrict dst, int dst_w,
    const uint8_t *restrict src, int src_w,
    int src_x, int src_y, int tx, int ty,
    int x0, int y0, int x1, int y1,
    int unmodulated, const ChannelLuts *luts, const ModParams *mp, int blend)
{
    int span_w = x1 - x0;
    if (span_w <= 0 || y1 <= y0) return;

    int allow_zero_skip = (blend != SWITCH_BLEND_COPY_ALL);
#if !RASTER_USE_NEON
    (void)mp;
#endif
    int64_t sx_base_hi = (int64_t)src_x + (int64_t)tx - (int64_t)x0 - 1;
    uint32_t rev[64];

    for (int y = y0; y < y1; y++) {
        const uint32_t *srow = (const uint32_t *)(src + (size_t)(src_y + (y - ty)) * (size_t)src_w * 4u);
        uint8_t *drow = dst + ((size_t)y * (size_t)dst_w + (size_t)x0) * 4u;
        for (int base = 0; base < span_w; base += 64) {
            int len = span_w - base;
            if (len > 64) len = 64;
            int64_t sx_hi = sx_base_hi - (int64_t)base;
            int k = 0;
#if RASTER_USE_NEON
            uint32x4_t v_any = vdupq_n_u32(0);
            for (; k + 4 <= len; k += 4) {
                uint32x4_t v = vld1q_u32(srow + (sx_hi - k - 3));
                uint32x4_t r64 = vrev64q_u32(v);
                uint32x4_t r = vextq_u32(r64, r64, 2);
                vst1q_u32(rev + k, r);
                v_any = vorrq_u32(v_any, r);
            }
            uint32_t any_alpha = vgetq_lane_u32(v_any, 0) | vgetq_lane_u32(v_any, 1)
                               | vgetq_lane_u32(v_any, 2) | vgetq_lane_u32(v_any, 3);
#else
            uint32_t any_alpha = 0u;
#endif
            for (; k < len; k++) {
                uint32_t px = srow[sx_hi - k];
                rev[k] = px;
                any_alpha |= px;
            }
            if (allow_zero_skip && (any_alpha & 0xff000000u) == 0u)
                continue;
            uint8_t *dp = drow + (size_t)base * 4u;
#if RASTER_USE_NEON
            if (unmodulated) {
                neon_blend_span_alpha(dp, (const uint8_t *)rev, len);
            } else {
                neon_blend_span_mod(dp, (const uint8_t *)rev, len, mp, luts, blend);
            }
#else
            if (unmodulated) {
                for (int j = 0; j < len; j++) {
                    uint32_t p = rev[j];
                    uint8_t a = (uint8_t)(p >> 24);
                    if (a == 255u) {
                        memcpy(dp + (size_t)j * 4u, &p, 4u);
                    } else if (a != 0u) {
                        blend_pixel_u8(dp + (size_t)j * 4u, (uint8_t)p, (uint8_t)(p >> 8),
                                       (uint8_t)(p >> 16), a, SWITCH_BLEND_ALPHA);
                    }
                }
            } else {
                for (int j = 0; j < len; j++) {
                    const uint8_t *sp = (const uint8_t *)(rev + j);
                    uint8_t sa = luts->a[sp[3]];
                    if (sa != 0u || !allow_zero_skip)
                        blend_pixel_u8(dp + (size_t)j * 4u, luts->r[sp[0]], luts->g[sp[1]], luts->b[sp[2]], sa, blend);
                }
            }
#endif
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

    int cx0, cy0, cx1, cy1;
    if (!get_clip_bounds(dst_w, dst_h, &cx0, &cy0, &cx1, &cy1))
        return;

    float strength = tint_strength < 0.0f ? 0.0f : (tint_strength > 1.0f ? 1.0f : tint_strength);
    float alpha_scale = opacity < 0.0f ? 0.0f : (opacity > 1.0f ? 1.0f : opacity);
    if (alpha_scale == 0.0f && blend != SWITCH_BLEND_COPY_ALL)
        return;

    int tr = (int)((tint >> 16) & 255);
    int tg = (int)((tint >> 8) & 255);
    int tb = (int)(tint & 255);
    // multiply_tint=1 with tint=0xFFFFFF is identity RGB regardless of tint_strength.
    int identity_rgb = multiply_tint ? (tr == 255 && tg == 255 && tb == 255) : (strength == 0.0f);
    int unmodulated = (alpha_scale == 1.0f && identity_rgb &&
                       (blend == SWITCH_BLEND_ALPHA || blend == SWITCH_BLEND_OPAQUE));

    const ChannelLuts *luts = NULL;
    ModParams mp;
    memset(&mp, 0, sizeof(mp));
    if (!unmodulated) {
        luts = get_cached_channel_luts(tr, tg, tb, strength, alpha_scale, multiply_tint);
        mp = make_mod_params(tr, tg, tb, strength, alpha_scale, multiply_tint, identity_rgb, luts->a[255]);
    }

    int tx = 0, ty = 0;
    if (try_integer_translation(m_xx, m_xy, m_yx, m_yy, m_tx, m_ty, &tx, &ty)) {
        int x0 = tx > cx0 ? tx : cx0;
        int y0 = ty > cy0 ? ty : cy0;
        int64_t ex = (int64_t)tx + (int64_t)width;
        int64_t ey = (int64_t)ty + (int64_t)height;
        int x1 = ex < (int64_t)cx1 ? (int)ex : cx1;
        int y1 = ey < (int64_t)cy1 ? (int)ey : cy1;
        if (x1 <= x0 || y1 <= y0) return;

        if (unmodulated) {
            blit_translated_unmodulated(dst, dst_w, src, src_w, src_x, src_y, tx, ty, x0, y0, x1, y1);
            return;
        }
        if (luts->identity_rgb && (blend == SWITCH_BLEND_ALPHA || blend == SWITCH_BLEND_OPAQUE)) {
            blit_translated_opacity_only(dst, dst_w, src, src_w, src_x, src_y, tx, ty, x0, y0, x1, y1, luts->a);
            return;
        }
        blit_translated_lut_span(dst, dst_w, src, src_w, src_x, src_y, tx, ty, x0, y0, x1, y1, luts, &mp, blend);
        return;
    }

    if (try_integer_hflip(m_xx, m_xy, m_yx, m_yy, m_tx, m_ty, &tx, &ty)) {
        int64_t sx0 = (int64_t)tx - (int64_t)width;
        int64_t ex = (int64_t)tx;
        int64_t sy0 = (int64_t)ty;
        int64_t ey = (int64_t)ty + (int64_t)height;
        int x0 = sx0 > (int64_t)cx0 ? (int)sx0 : cx0;
        int x1 = ex < (int64_t)cx1 ? (int)ex : cx1;
        int y0 = sy0 > (int64_t)cy0 ? (int)sy0 : cy0;
        int y1 = ey < (int64_t)cy1 ? (int)ey : cy1;
        if (x1 <= x0 || y1 <= y0) return;
        blit_integer_hflip(dst, dst_w, src, src_w, src_x, src_y, tx, ty, x0, y0, x1, y1,
                           unmodulated, luts, &mp, blend);
        return;
    }

    // Fast NEON subpixel translation (smooth pans, directional blurs, camera sway, subpixel map dots):
    // dispatch BEFORE 64-bit matrix inversion and 4-corner projection since the transform is pure translation.
    if (m_xx == 1.0 && m_yy == 1.0 && m_xy == 0.0 && m_yx == 0.0 &&
        isfinite(m_tx) && isfinite(m_ty) && fabs(m_tx) < 1e9 && fabs(m_ty) < 1e9) {
        int x0 = (int)floor(m_tx);
        int y0 = (int)floor(m_ty);
        int x1 = (int)ceil(m_tx + (double)width);
        int y1 = (int)ceil(m_ty + (double)height);
        if (x0 < cx0) x0 = cx0;
        if (y0 < cy0) y0 = cy0;
        if (x1 > cx1) x1 = cx1;
        if (y1 > cy1) y1 = cy1;
        if (x1 <= x0 || y1 <= y0) return;
        blit_subpixel_translated(dst, dst_w, src, src_w, src_h, src_x, src_y, width, height,
                                 m_tx, m_ty, x0, y0, x1, y1, unmodulated, luts, &mp, blend);
        return;
    }

    double ixx, ixy, iyx, iyy, itx, ity;
    if (!try_inverse(m_xx, m_xy, m_yx, m_yy, m_tx, m_ty, &ixx, &ixy, &iyx, &iyy, &itx, &ity))
        return;

    int x0, y0, x1, y1;
    compute_bounds(m_xx, m_xy, m_yx, m_yy, m_tx, m_ty, width, height, cx0, cy0, cx1, cy1, &x0, &y0, &x1, &y1);
    if (x1 <= x0 || y1 <= y0) return;

    int allow_zero_skip = (blend != SWITCH_BLEND_COPY_ALL);

    // Axis-aligned scaling (zoom animations, radial blurs, flips): thread-safe stack buffer + separable NEON vertical pass.
    if (m_xy == 0.0 && m_yx == 0.0) {
        int count = x1 - x0;
        int stack_cols[2048 * 3];
        int *heap_cols = NULL;
        int *cols = stack_cols;
        if (count > 2048) {
            heap_cols = (int *)malloc((size_t)count * 3u * sizeof(int));
            if (!heap_cols) return;
            cols = heap_cols;
        }
        double u = (x0 + 0.5) * ixx + (y0 + 0.5) * iyx + itx;
        int valid_i0 = count, valid_i1 = 0;
        int min_sx = src_w, max_sx = -1;
        for (int i = 0; i < count; i++, u += ixx) {
            int slot = i * 3;
            if (!(u >= 0.0 && u < (double)width)) {
                cols[slot] = -1;
                continue;
            }
            int xa, xb, wx;
            compute_tap((double)src_x + u, src_w, &xa, &xb, &wx);
            if (wx >= WEIGHT_ONE) {
                xa = xb;
                wx = 0;
            }
            cols[slot] = xa;
            cols[slot + 1] = xb;
            cols[slot + 2] = wx;
            if (i < valid_i0) valid_i0 = i;
            valid_i1 = i + 1;
            if (xa < min_sx) min_sx = xa;
            if (xb < min_sx) min_sx = xb;
            if (xa > max_sx) max_sx = xa;
            if (xb > max_sx) max_sx = xb;
        }
        if (valid_i0 >= valid_i1 || max_sx < min_sx) {
            free(heap_cols);
            return;
        }

        int src_span = max_sx - min_sx + 1;
        uint8_t stack_vrow[2048 * 4];
        uint8_t *heap_vrow = NULL;
        uint8_t *vrow_buf = stack_vrow;
        if (src_span > 2048) {
            heap_vrow = (uint8_t *)malloc((size_t)src_span * 4u);
            if (!heap_vrow) {
                free(heap_cols);
                return;
            }
            vrow_buf = heap_vrow;
        }

        double v = (x0 + 0.5) * ixy + (y0 + 0.5) * iyy + ity;
        for (int y = y0; y < y1; y++, v += iyy) {
            if (!(v >= 0.0 && v < (double)height)) continue;
            int ya, yb, wy;
            compute_tap((double)src_y + v, src_h, &ya, &yb, &wy);
            if (wy >= WEIGHT_ONE) {
                ya = yb;
                wy = 0;
            }
            const uint32_t *row_a = (const uint32_t *)(src + (size_t)ya * (size_t)src_w * 4u);
            const uint32_t *row_b = (const uint32_t *)(src + (size_t)yb * (size_t)src_w * 4u);
            uint8_t *drow = dst + ((size_t)y * (size_t)dst_w + (size_t)x0) * 4u;

#if RASTER_USE_NEON
            const uint32_t *vrow;
            if (wy == 0 || ya == yb) {
                vrow = row_a + min_sx;
            } else {
                neon_lerp_rows_u8(vrow_buf,
                                  (const uint8_t *)(row_a + min_sx),
                                  (const uint8_t *)(row_b + min_sx),
                                  src_span, wy);
                vrow = (const uint32_t *)vrow_buf;
            }
            uint32_t chunk32[64];
            for (int base = valid_i0; base < valid_i1; base += 64) {
                int len = valid_i1 - base;
                if (len > 64) len = 64;
                uint32x4_t v_any = vdupq_n_u32(0);
                int k = 0;
                for (; k + 4 <= len; k += 4) {
                    int s0 = (base + k + 0) * 3;
                    int s1 = (base + k + 1) * 3;
                    int s2 = (base + k + 2) * 3;
                    int s3 = (base + k + 3) * 3;
                    int xa0 = cols[s0], xa1 = cols[s1], xa2 = cols[s2], xa3 = cols[s3];
                    if ((xa0 | xa1 | xa2 | xa3) >= 0) {
                        uint32x4_t u0 = vdupq_n_u32(0), u1 = vdupq_n_u32(0);
                        u0 = vld1q_lane_u32(vrow + (xa0 - min_sx), u0, 0);
                        u0 = vld1q_lane_u32(vrow + (xa1 - min_sx), u0, 1);
                        u0 = vld1q_lane_u32(vrow + (xa2 - min_sx), u0, 2);
                        u0 = vld1q_lane_u32(vrow + (xa3 - min_sx), u0, 3);
                        u1 = vld1q_lane_u32(vrow + (cols[s0 + 1] - min_sx), u1, 0);
                        u1 = vld1q_lane_u32(vrow + (cols[s1 + 1] - min_sx), u1, 1);
                        u1 = vld1q_lane_u32(vrow + (cols[s2 + 1] - min_sx), u1, 2);
                        u1 = vld1q_lane_u32(vrow + (cols[s3 + 1] - min_sx), u1, 3);
                        uint32x4_t px4 = neon_lerp_h4_vec(
                            u0, u1,
                            neon_splat_wx4((uint8_t)cols[s0 + 2], (uint8_t)cols[s1 + 2],
                                           (uint8_t)cols[s2 + 2], (uint8_t)cols[s3 + 2]));
                        vst1q_u32(chunk32 + k, px4);
                        v_any = vorrq_u32(v_any, px4);
                    } else {
                        for (int j = 0; j < 4; j++) {
                            int slot = (base + k + j) * 3;
                            int xa = cols[slot];
                            if (xa < 0) {
                                chunk32[k + j] = 0u;
                                continue;
                            }
                            int rx0 = xa - min_sx;
                            int wx = cols[slot + 2];
                            uint32_t px;
                            if (wx == 0) {
                                px = vrow[rx0];
                            } else {
                                uint32_t u0p = vrow[rx0];
                                uint32_t u1p = vrow[cols[slot + 1] - min_sx];
                                uint32_t ux = (uint32_t)(WEIGHT_ONE - wx);
                                uint32_t rb = ((u0p & 0x00ff00ffu) * ux + (u1p & 0x00ff00ffu) * (uint32_t)wx + 0x00800080u) & 0xff00ff00u;
                                uint32_t ga = (((u0p >> 8) & 0x00ff00ffu) * ux + ((u1p >> 8) & 0x00ff00ffu) * (uint32_t)wx + 0x00800080u) & 0xff00ff00u;
                                px = (rb >> 8) | ga;
                            }
                            chunk32[k + j] = px;
                            v_any = vorrq_u32(v_any, vdupq_n_u32(px));
                        }
                    }
                }
                uint32_t any_alpha = vgetq_lane_u32(v_any, 0) | vgetq_lane_u32(v_any, 1)
                                   | vgetq_lane_u32(v_any, 2) | vgetq_lane_u32(v_any, 3);
                for (; k < len; k++) {
                    int slot = (base + k) * 3;
                    int xa = cols[slot];
                    if (xa < 0) {
                        chunk32[k] = 0u;
                        continue;
                    }
                    int rx0 = xa - min_sx;
                    int wx = cols[slot + 2];
                    uint32_t px;
                    if (wx == 0) {
                        px = vrow[rx0];
                    } else {
                        uint32_t u0p = vrow[rx0];
                        uint32_t u1p = vrow[cols[slot + 1] - min_sx];
                        if (allow_zero_skip && ((u0p | u1p) & 0xff000000u) == 0u) {
                            px = 0u;
                        } else {
                            uint32_t ux = (uint32_t)(WEIGHT_ONE - wx);
                            uint32_t rb = ((u0p & 0x00ff00ffu) * ux + (u1p & 0x00ff00ffu) * (uint32_t)wx + 0x00800080u) & 0xff00ff00u;
                            uint32_t ga = (((u0p >> 8) & 0x00ff00ffu) * ux + ((u1p >> 8) & 0x00ff00ffu) * (uint32_t)wx + 0x00800080u) & 0xff00ff00u;
                            px = (rb >> 8) | ga;
                        }
                    }
                    chunk32[k] = px;
                    any_alpha |= px;
                }
                if (allow_zero_skip && (any_alpha & 0xff000000u) == 0u)
                    continue;
                if (unmodulated) {
                    neon_blend_span_alpha(drow + (size_t)base * 4u, (const uint8_t *)chunk32, len);
                } else {
                    neon_blend_span_mod(drow + (size_t)base * 4u, (const uint8_t *)chunk32, len, &mp, luts, blend);
                }
            }
#else
            (void)vrow_buf;
            if (unmodulated) {
                for (int i = valid_i0; i < valid_i1; i++) {
                    int slot = i * 3;
                    int xa = cols[slot];
                    if (xa < 0) continue;
                    uint8_t r, g, b, a;
                    sample_bilinear_rows(row_a, row_b, xa, cols[slot + 1], cols[slot + 2], wy, 1, &r, &g, &b, &a);
                    if (a == 0u) continue;
                    blend_pixel_u8(drow + (size_t)i * 4u, r, g, b, a, SWITCH_BLEND_ALPHA);
                }
            } else {
                for (int i = valid_i0; i < valid_i1; i++) {
                    int slot = i * 3;
                    int xa = cols[slot];
                    if (xa < 0) continue;
                    uint8_t r, g, b, a;
                    sample_bilinear_rows(row_a, row_b, xa, cols[slot + 1], cols[slot + 2], wy, allow_zero_skip, &r, &g, &b, &a);
                    uint8_t sa = luts->a[a];
                    if (sa == 0u && allow_zero_skip) continue;
                    blend_pixel_u8(drow + (size_t)i * 4u, luts->r[r], luts->g[g], luts->b[b], sa, blend);
                }
            }
#endif
        }
        free(heap_vrow);
        free(heap_cols);
        return;
    }

    // General rotated / sheared blits: analytical scanline clipping + 24-bit fixed-point UV stepping.
    int max_k = x1 - x0 - 1;
    double base_px = (x0 + 0.5) * ixx + (y0 + 0.5) * iyx + itx;
    double base_py = (x0 + 0.5) * ixy + (y0 + 0.5) * iyy + ity;
    int can_fp = (isfinite(ixx) && isfinite(ixy) && fabs(ixx) < 1e6 && fabs(ixy) < 1e6);
    int64_t du_fp = can_fp ? fast_llround(ixx * (double)FP_ONE) : 0;
    int64_t dv_fp = can_fp ? fast_llround(ixy * (double)FP_ONE) : 0;
    int last_x = src_w - 1;
    int last_y = src_h - 1;

    for (int y = y0; y < y1; y++, base_px += iyx, base_py += iyy) {
        int k0 = 0, k1 = max_k;
        if (!clip_affine_span(base_px, ixx, (double)width, &k0, &k1) ||
            !clip_affine_span(base_py, ixy, (double)height, &k0, &k1)) {
            continue;
        }
        uint8_t *drow = dst + ((size_t)y * (size_t)dst_w + (size_t)(x0 + k0)) * 4u;
        int span = k1 - k0 + 1;
        double sx_start = (double)src_x + (base_px + (double)k0 * ixx) - 0.5;
        double sy_start = (double)src_y + (base_py + (double)k0 * ixy) - 0.5;
        if (can_fp && isfinite(sx_start) && isfinite(sy_start) &&
            fabs(sx_start) < 1e8 && fabs(sy_start) < 1e8) {
            int64_t u_fp = fast_llround(sx_start * (double)FP_ONE);
            int64_t v_fp = fast_llround(sy_start * (double)FP_ONE);
            const uint32_t *src32 = (const uint32_t *)src;
#if RASTER_USE_NEON
            if (span >= 8) {
                uint32_t chunk32[64];
                for (int base = 0; base < span; base += 64) {
                    int len = span - base;
                    if (len > 64) len = 64;
                    uint32_t any_alpha = neon_sample_1tex_chunk_fp24(
                        chunk32, len, src32, src_w, last_x, last_y,
                        &u_fp, &v_fp, du_fp, dv_fp, allow_zero_skip);
                    if (allow_zero_skip && (any_alpha & 0xff000000u) == 0u)
                        continue;
                    if (unmodulated)
                        neon_blend_span_alpha(drow + (size_t)base * 4u, (const uint8_t *)chunk32, len);
                    else
                        neon_blend_span_mod(drow + (size_t)base * 4u, (const uint8_t *)chunk32, len, &mp, luts, blend);
                }
                continue;
            }
#endif
            if (unmodulated) {
                for (int i = 0; i < span; i++, u_fp += du_fp, v_fp += dv_fp) {
                    int xa, xb, wx, ya, yb, wy;
                    tap_from_fp24(u_fp, last_x, &xa, &xb, &wx);
                    tap_from_fp24(v_fp, last_y, &ya, &yb, &wy);
                    const uint32_t *ra = src32 + (size_t)ya * (size_t)src_w;
                    const uint32_t *rb = src32 + (size_t)yb * (size_t)src_w;
                    uint32_t px = sample_bilinear_u32(ra, rb, xa, xb, wx, wy, 1);
                    if ((px & 0xff000000u) == 0u) continue;
                    blend_pixel_u8(drow + (size_t)i * 4u, (uint8_t)px, (uint8_t)(px >> 8),
                                   (uint8_t)(px >> 16), (uint8_t)(px >> 24), SWITCH_BLEND_ALPHA);
                }
            } else {
                for (int i = 0; i < span; i++, u_fp += du_fp, v_fp += dv_fp) {
                    int xa, xb, wx, ya, yb, wy;
                    tap_from_fp24(u_fp, last_x, &xa, &xb, &wx);
                    tap_from_fp24(v_fp, last_y, &ya, &yb, &wy);
                    const uint32_t *ra = src32 + (size_t)ya * (size_t)src_w;
                    const uint32_t *rb = src32 + (size_t)yb * (size_t)src_w;
                    uint32_t px = sample_bilinear_u32(ra, rb, xa, xb, wx, wy, allow_zero_skip);
                    uint8_t sa = luts->a[px >> 24];
                    if (sa == 0u && allow_zero_skip) continue;
                    blend_pixel_u8(drow + (size_t)i * 4u, luts->r[px & 0xffu],
                                   luts->g[(px >> 8) & 0xffu], luts->b[(px >> 16) & 0xffu], sa, blend);
                }
            }
        } else {
            double px = base_px + (double)k0 * ixx;
            double py = base_py + (double)k0 * ixy;
            for (int i = 0; i < span; i++, px += ixx, py += ixy) {
                int xa, xb, wx, ya, yb, wy;
                compute_tap((double)src_x + px, src_w, &xa, &xb, &wx);
                compute_tap((double)src_y + py, src_h, &ya, &yb, &wy);
                uint8_t r, g, b, a;
                sample_bilinear(src, src_w, xa, xb, wx, ya, yb, wy, allow_zero_skip, &r, &g, &b, &a);
                if (unmodulated) {
                    if (a == 0u) continue;
                    blend_pixel_u8(drow + (size_t)i * 4u, r, g, b, a, SWITCH_BLEND_ALPHA);
                } else {
                    uint8_t sa = luts->a[a];
                    if (sa == 0u && allow_zero_skip) continue;
                    blend_pixel_u8(drow + (size_t)i * 4u, luts->r[r], luts->g[g], luts->b[b], sa, blend);
                }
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

static void fill_span_rgba_alpha(uint8_t *restrict drow, int span_w, uint8_t r, uint8_t g, uint8_t b, uint8_t a)
{
    if (span_w <= 0) return;
    if (a == 255u) {
        uint32_t packed = (uint32_t)r | ((uint32_t)g << 8) | ((uint32_t)b << 16) | 0xff000000u;
        uint32_t *d32 = (uint32_t *)drow;
        int x = 0;
#if RASTER_USE_NEON
        uint32x4_t vp = vdupq_n_u32(packed);
        for (; x + 4 <= span_w; x += 4)
            vst1q_u32(d32 + x, vp);
#endif
        for (; x < span_w; x++) d32[x] = packed;
        return;
    }
    int x = 0;
#if RASTER_USE_NEON
    uint16x8_t ra = vdupq_n_u16((uint16_t)r * a);
    uint16x8_t ga = vdupq_n_u16((uint16_t)g * a);
    uint16x8_t ba = vdupq_n_u16((uint16_t)b * a);
    uint16x8_t aa = vdupq_n_u16((uint16_t)a * a);
    uint8x8_t inv = vdup_n_u8((uint8_t)(255u - a));
    for (; x + 8 <= span_w; x += 8) {
        uint8x8x4_t d = vld4_u8(drow + (size_t)x * 4u);
        d.val[0] = neon_div255_round_u16(vmlal_u8(ra, d.val[0], inv));
        d.val[1] = neon_div255_round_u16(vmlal_u8(ga, d.val[1], inv));
        d.val[2] = neon_div255_round_u16(vmlal_u8(ba, d.val[2], inv));
        d.val[3] = neon_div255_round_u16(vmlal_u8(aa, d.val[3], inv));
        vst4_u8(drow + (size_t)x * 4u, d);
    }
#endif
    for (; x < span_w; x++)
        blend_pixel_u8(drow + (size_t)x * 4u, r, g, b, a, SWITCH_BLEND_ALPHA);
}

static void fill_rect_rgba_alpha(
    uint8_t *restrict dst, int dst_w, int x0, int y0, int x1, int y1,
    uint8_t r, uint8_t g, uint8_t b, uint8_t a)
{
    int span_w = x1 - x0;
    if (span_w <= 0 || y1 <= y0) return;
    for (int y = y0; y < y1; y++)
        fill_span_rgba_alpha(dst + ((size_t)y * (size_t)dst_w + (size_t)x0) * 4u, span_w, r, g, b, a);
}

void switch_raster_fill_rgba(
    uint8_t *dst, int dst_w, int dst_h,
    int width, int height,
    double m_xx, double m_xy, double m_yx, double m_yy, double m_tx, double m_ty,
    int64_t color, float opacity)
{
    if (!dst || dst_w <= 0 || dst_h <= 0 || width <= 0 || height <= 0)
        return;
    int cx0, cy0, cx1, cy1;
    if (!get_clip_bounds(dst_w, dst_h, &cx0, &cy0, &cx1, &cy1))
        return;
    float op = opacity < 0.0f ? 0.0f : (opacity > 1.0f ? 1.0f : opacity);
    uint8_t a = fragment_unorm(op * 255.0f);
    if (a == 0u) return;

    uint8_t r = (uint8_t)((color >> 16) & 255);
    uint8_t g = (uint8_t)((color >> 8) & 255);
    uint8_t b = (uint8_t)(color & 255);

    int tx = 0, ty = 0;
    if (try_integer_translation(m_xx, m_xy, m_yx, m_yy, m_tx, m_ty, &tx, &ty)) {
        int x0 = tx > cx0 ? tx : cx0;
        int y0 = ty > cy0 ? ty : cy0;
        int64_t ex = (int64_t)tx + (int64_t)width;
        int64_t ey = (int64_t)ty + (int64_t)height;
        int x1 = ex < (int64_t)cx1 ? (int)ex : cx1;
        int y1 = ey < (int64_t)cy1 ? (int)ey : cy1;
        fill_rect_rgba_alpha(dst, dst_w, x0, y0, x1, y1, r, g, b, a);
        return;
    }

    double ixx, ixy, iyx, iyy, itx, ity;
    if (!try_inverse(m_xx, m_xy, m_yx, m_yy, m_tx, m_ty, &ixx, &ixy, &iyx, &iyy, &itx, &ity))
        return;

    int x0, y0, x1, y1;
    compute_bounds(m_xx, m_xy, m_yx, m_yy, m_tx, m_ty, width, height, cx0, cy0, cx1, cy1, &x0, &y0, &x1, &y1);
    if (x1 <= x0 || y1 <= y0) return;

    // Axis-aligned fill: compute single contiguous [fx0, fx1) x [fy0, fy1) analytically and reuse NEON span fill!
    if (m_xy == 0.0 && m_yx == 0.0) {
        int kx0 = 0, kx1 = x1 - x0 - 1;
        int ky0 = 0, ky1 = y1 - y0 - 1;
        double u0 = (x0 + 0.5) * ixx + itx;
        double v0 = (y0 + 0.5) * iyy + ity;
        if (clip_affine_span(u0, ixx, (double)width, &kx0, &kx1) &&
            clip_affine_span(v0, iyy, (double)height, &ky0, &ky1)) {
            fill_rect_rgba_alpha(dst, dst_w, x0 + kx0, y0 + ky0, x0 + kx1 + 1, y0 + ky1 + 1, r, g, b, a);
        }
        return;
    }

    int max_k = x1 - x0 - 1;
    double base_px = (x0 + 0.5) * ixx + (y0 + 0.5) * iyx + itx;
    double base_py = (x0 + 0.5) * ixy + (y0 + 0.5) * iyy + ity;
    for (int y = y0; y < y1; y++, base_px += iyx, base_py += iyy) {
        int k0 = 0, k1 = max_k;
        if (!clip_affine_span(base_px, ixx, (double)width, &k0, &k1) ||
            !clip_affine_span(base_py, ixy, (double)height, &k0, &k1)) {
            continue;
        }
        fill_span_rgba_alpha(dst + ((size_t)y * (size_t)dst_w + (size_t)(x0 + k0)) * 4u,
                             k1 - k0 + 1, r, g, b, a);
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

typedef struct {
    int valid;
    uint32_t last_argb;
    float last_alpha_scale;
    int white_rgb;
    int unit_a;
    ChannelLuts luts;
    ModParams mp;
} PolyFlatLuts;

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

// Exact integer scanline clipping of edge inequality: e0 + dx * step >= min_e for dx in [*dx0, *dx1].
static inline int poly_clip_edge_span(int64_t e0, int64_t step, int64_t min_e, int *dx0, int *dx1)
{
    if (step == 0)
        return e0 >= min_e;
    if (step > 0) {
        int64_t need = min_e - e0;
        if (need > 0) {
            int64_t lo = (need - 1) / step + 1;
            if (lo > *dx1) return 0;
            if (lo > *dx0) *dx0 = (int)lo;
        }
    } else {
        int64_t rhs = e0 - min_e;
        if (rhs < 0) return 0;
        int64_t hi = rhs / (-step);
        if (hi < *dx0) return 0;
        if (hi < *dx1) *dx1 = (int)hi;
    }
    return *dx0 <= *dx1;
}

static inline uint8_t fp16_to_u8(int32_t v)
{
    if (v <= 0) return 0u;
    uint32_t q = ((uint32_t)v + 32768u) >> 16;
    return q >= 255u ? 255u : (uint8_t)q;
}

static inline uint32_t poly_combine_stage1_u32(uint32_t px0, uint32_t px1)
{
    uint32_t sa = px1 >> 24;
    if (sa == 0u) return px0;
    if (sa == 255u) return px1;
    uint32_t inv = 255u - sa;
    uint32_t r = div255_round((px1 & 0xffu) * sa + (px0 & 0xffu) * inv);
    uint32_t g = div255_round(((px1 >> 8) & 0xffu) * sa + ((px0 >> 8) & 0xffu) * inv);
    uint32_t b = div255_round(((px1 >> 16) & 0xffu) * sa + ((px0 >> 16) & 0xffu) * inv);
    uint32_t a = div255_round(sa * sa + (px0 >> 24) * inv);
    return r | (g << 8) | (b << 16) | (a << 24);
}

static inline uint32_t poly_sample_two_tex_fp24(
    const uint32_t *restrict tex1, int w1, int last_w1, int last_h1, int64_t u1_fp, int64_t v1_fp,
    const uint32_t *restrict tex2, int w2, int last_w2, int last_h2, int64_t u2_fp, int64_t v2_fp,
    int same_dims, int allow_zero_skip)
{
    int xa2, xb2, wx2, ya2, yb2, wy2;
    if (same_dims) {
        tap_from_fp24(u1_fp, last_w1, &xa2, &xb2, &wx2);
        tap_from_fp24(v1_fp, last_h1, &ya2, &yb2, &wy2);
        const uint32_t *ra2 = tex2 + (size_t)ya2 * (size_t)w2;
        const uint32_t *rb2 = tex2 + (size_t)yb2 * (size_t)w2;
        uint32_t px1 = sample_bilinear_u32(ra2, rb2, xa2, xb2, wx2, wy2, 1);
        uint32_t sa = px1 >> 24;
        if (sa == 255u) return px1;
        const uint32_t *ra1 = tex1 + (size_t)ya2 * (size_t)w1;
        const uint32_t *rb1 = tex1 + (size_t)yb2 * (size_t)w1;
        uint32_t px0 = sample_bilinear_u32(ra1, rb1, xa2, xb2, wx2, wy2, sa == 0u ? allow_zero_skip : 0);
        return sa == 0u ? px0 : poly_combine_stage1_u32(px0, px1);
    }
    tap_from_fp24(u2_fp, last_w2, &xa2, &xb2, &wx2);
    tap_from_fp24(v2_fp, last_h2, &ya2, &yb2, &wy2);
    const uint32_t *ra2 = tex2 + (size_t)ya2 * (size_t)w2;
    const uint32_t *rb2 = tex2 + (size_t)yb2 * (size_t)w2;
    uint32_t px1 = sample_bilinear_u32(ra2, rb2, xa2, xb2, wx2, wy2, 1);
    uint32_t sa = px1 >> 24;
    if (sa == 255u) return px1;
    int xa1, xb1, wx1, ya1, yb1, wy1;
    tap_from_fp24(u1_fp, last_w1, &xa1, &xb1, &wx1);
    tap_from_fp24(v1_fp, last_h1, &ya1, &yb1, &wy1);
    const uint32_t *ra1 = tex1 + (size_t)ya1 * (size_t)w1;
    const uint32_t *rb1 = tex1 + (size_t)yb1 * (size_t)w1;
    uint32_t px0 = sample_bilinear_u32(ra1, rb1, xa1, xb1, wx1, wy1, sa == 0u ? allow_zero_skip : 0);
    return sa == 0u ? px0 : poly_combine_stage1_u32(px0, px1);
}

#if RASTER_USE_NEON
static inline uint32x4_t neon_combine_stage1_4x(uint32x4_t px0, uint32x4_t px1)
{
#if defined(__aarch64__)
    static const uint8_t k_alpha_splat[16] = {
        3, 3, 3, 3,  7, 7, 7, 7,  11, 11, 11, 11,  15, 15, 15, 15
    };
    uint8x16_t b0 = vreinterpretq_u8_u32(px0);
    uint8x16_t b1 = vreinterpretq_u8_u32(px1);
    uint8x16_t sa = vqtbl1q_u8(b1, vld1q_u8(k_alpha_splat));
    uint8x16_t inv = vmvnq_u8(sa);
    uint16x8_t lo = vmlal_u8(vmull_u8(vget_low_u8(b1), vget_low_u8(sa)),
                             vget_low_u8(b0), vget_low_u8(inv));
    uint16x8_t hi = vmlal_u8(vmull_u8(vget_high_u8(b1), vget_high_u8(sa)),
                             vget_high_u8(b0), vget_high_u8(inv));
    return vreinterpretq_u32_u8(vcombine_u8(neon_div255_round_u16(lo),
                                            neon_div255_round_u16(hi)));
#else
    uint32_t out[4], a0[4], a1[4];
    vst1q_u32(a0, px0);
    vst1q_u32(a1, px1);
    for (int j = 0; j < 4; j++)
        out[j] = poly_combine_stage1_u32(a0[j], a1[j]);
    return vld1q_u32(out);
#endif
}

static inline uint32_t neon_sample_2tex_chunk_fp24(
    uint32_t *restrict chunk32, int len,
    const uint32_t *restrict tex1, int w1, int last_w1, int last_h1,
    int64_t *io_u1_fp, int64_t *io_v1_fp, int64_t du1_fp, int64_t dv1_fp,
    const uint32_t *restrict tex2, int w2, int last_w2, int last_h2,
    int64_t *io_u2_fp, int64_t *io_v2_fp, int64_t du2_fp, int64_t dv2_fp,
    int same_dims, int allow_zero_skip)
{
    int64_t u1_fp = *io_u1_fp, v1_fp = *io_v1_fp;
    int64_t u2_fp = *io_u2_fp, v2_fp = *io_v2_fp;
    uint32x4_t v_any = vdupq_n_u32(0);
    int k = 0;

    if (same_dims && dv1_fp == 0) {
        int ya, yb, wy;
        tap_from_fp24(v1_fp, last_h1, &ya, &yb, &wy);
        const uint32_t *ra2 = tex2 + (size_t)ya * (size_t)w2;
        const uint32_t *ra1 = tex1 + (size_t)ya * (size_t)w1;
        if (wy == 0) {
            if (du1_fp == FP_ONE) {
                int64_t t0 = u1_fp + FP_HALF_TAP;
                int64_t t_end = t0 + (int64_t)(len - 1) * FP_ONE;
                int64_t max_ok = ((int64_t)last_w1 << FP_SHIFT) + ((1LL << (FP_SHIFT - 8)) - 1);
                if (t0 >= 0 && t_end <= max_ok && ((t0 >> (FP_SHIFT - 8)) & 0xff) == 0) {
                    size_t off = (size_t)(t0 >> FP_SHIFT);
                    const uint32_t *src2_p = ra2 + off;
                    const uint32_t *src1_p = ra1 + off;
                    for (; k + 4 <= len; k += 4) {
                        uint32x4_t px1_4 = vld1q_u32(src2_p + k);
#if defined(__aarch64__)
                        int all_opaque = (vminvq_u32(px1_4) >= 0xff000000u);
                        int all_clear = (vmaxvq_u32(px1_4) < 0x01000000u);
#else
                        uint32_t t1[4];
                        vst1q_u32(t1, px1_4);
                        int all_opaque = ((t1[0] & t1[1] & t1[2] & t1[3]) >= 0xff000000u);
                        int all_clear = (((t1[0] | t1[1] | t1[2] | t1[3]) & 0xff000000u) == 0u);
#endif
                        uint32x4_t out4;
                        if (all_opaque) {
                            out4 = px1_4;
                        } else {
                            uint32x4_t px0_4 = vld1q_u32(src1_p + k);
                            out4 = all_clear ? px0_4 : neon_combine_stage1_4x(px0_4, px1_4);
                        }
                        vst1q_u32(chunk32 + k, out4);
                        v_any = vorrq_u32(v_any, out4);
                    }
                    uint32_t any_a = vgetq_lane_u32(v_any, 0) | vgetq_lane_u32(v_any, 1)
                                   | vgetq_lane_u32(v_any, 2) | vgetq_lane_u32(v_any, 3);
                    for (; k < len; k++) {
                        uint32_t px1 = src2_p[k];
                        uint32_t sa = px1 >> 24;
                        uint32_t px = (sa == 255u) ? px1 : (sa == 0u ? src1_p[k] : poly_combine_stage1_u32(src1_p[k], px1));
                        chunk32[k] = px;
                        any_a |= px;
                    }
                    *io_u1_fp = u1_fp + (int64_t)len * FP_ONE;
                    *io_u2_fp = u2_fp + (int64_t)len * du2_fp;
                    *io_v2_fp = v2_fp + (int64_t)len * dv2_fp;
                    return any_a;
                }
            }
            for (; k + 4 <= len; k += 4) {
                int xa0, xb0, wx0, xa1, xb1, wx1, xa2, xb2, wx2, xa3, xb3, wx3;
                tap_from_fp24(u1_fp, last_w1, &xa0, &xb0, &wx0); u1_fp += du1_fp;
                tap_from_fp24(u1_fp, last_w1, &xa1, &xb1, &wx1); u1_fp += du1_fp;
                tap_from_fp24(u1_fp, last_w1, &xa2, &xb2, &wx2); u1_fp += du1_fp;
                tap_from_fp24(u1_fp, last_w1, &xa3, &xb3, &wx3); u1_fp += du1_fp;
                int zero_wx = ((wx0 | wx1 | wx2 | wx3) == 0);
                uint32x4_t u0_2 = vdupq_n_u32(0);
                u0_2 = vld1q_lane_u32(ra2 + xa0, u0_2, 0);
                u0_2 = vld1q_lane_u32(ra2 + xa1, u0_2, 1);
                u0_2 = vld1q_lane_u32(ra2 + xa2, u0_2, 2);
                u0_2 = vld1q_lane_u32(ra2 + xa3, u0_2, 3);
                uint32x4_t px1_4;
                uint8x16_t wx_vec = vdupq_n_u8(0);
                if (zero_wx) {
                    px1_4 = u0_2;
                } else {
                    uint32x4_t u1_2 = vdupq_n_u32(0);
                    u1_2 = vld1q_lane_u32(ra2 + xb0, u1_2, 0);
                    u1_2 = vld1q_lane_u32(ra2 + xb1, u1_2, 1);
                    u1_2 = vld1q_lane_u32(ra2 + xb2, u1_2, 2);
                    u1_2 = vld1q_lane_u32(ra2 + xb3, u1_2, 3);
                    wx_vec = neon_splat_wx4((uint8_t)wx0, (uint8_t)wx1, (uint8_t)wx2, (uint8_t)wx3);
                    px1_4 = neon_lerp_h4_vec(u0_2, u1_2, wx_vec);
                }
#if defined(__aarch64__)
                int all_opaque = (vminvq_u32(px1_4) >= 0xff000000u);
                int all_clear = (vmaxvq_u32(px1_4) < 0x01000000u);
#else
                uint32_t t1[4];
                vst1q_u32(t1, px1_4);
                int all_opaque = ((t1[0] & t1[1] & t1[2] & t1[3]) >= 0xff000000u);
                int all_clear = (((t1[0] | t1[1] | t1[2] | t1[3]) & 0xff000000u) == 0u);
#endif
                uint32x4_t out4;
                if (all_opaque) {
                    out4 = px1_4;
                } else {
                    uint32x4_t u0_1 = vdupq_n_u32(0);
                    u0_1 = vld1q_lane_u32(ra1 + xa0, u0_1, 0);
                    u0_1 = vld1q_lane_u32(ra1 + xa1, u0_1, 1);
                    u0_1 = vld1q_lane_u32(ra1 + xa2, u0_1, 2);
                    u0_1 = vld1q_lane_u32(ra1 + xa3, u0_1, 3);
                    uint32x4_t px0_4;
                    if (zero_wx) {
                        px0_4 = u0_1;
                    } else {
                        uint32x4_t u1_1 = vdupq_n_u32(0);
                        u1_1 = vld1q_lane_u32(ra1 + xb0, u1_1, 0);
                        u1_1 = vld1q_lane_u32(ra1 + xb1, u1_1, 1);
                        u1_1 = vld1q_lane_u32(ra1 + xb2, u1_1, 2);
                        u1_1 = vld1q_lane_u32(ra1 + xb3, u1_1, 3);
                        px0_4 = neon_lerp_h4_vec(u0_1, u1_1, wx_vec);
                    }
                    out4 = all_clear ? px0_4 : neon_combine_stage1_4x(px0_4, px1_4);
                }
                vst1q_u32(chunk32 + k, out4);
                v_any = vorrq_u32(v_any, out4);
            }
        } else {
            const uint32_t *rb2 = tex2 + (size_t)yb * (size_t)w2;
            const uint32_t *rb1 = tex1 + (size_t)yb * (size_t)w1;
            uint16x4_t vwy = vdup_n_u16((uint16_t)wy);
            for (; k + 4 <= len; k += 4) {
                int xa0, xb0, wx0, xa1, xb1, wx1, xa2, xb2, wx2, xa3, xb3, wx3;
                tap_from_fp24(u1_fp, last_w1, &xa0, &xb0, &wx0); u1_fp += du1_fp;
                tap_from_fp24(u1_fp, last_w1, &xa1, &xb1, &wx1); u1_fp += du1_fp;
                tap_from_fp24(u1_fp, last_w1, &xa2, &xb2, &wx2); u1_fp += du1_fp;
                tap_from_fp24(u1_fp, last_w1, &xa3, &xb3, &wx3); u1_fp += du1_fp;
                uint32x4_t u00_2 = vdupq_n_u32(0), u10_2 = vdupq_n_u32(0);
                uint32x4_t u01_2 = vdupq_n_u32(0), u11_2 = vdupq_n_u32(0);
                u00_2 = vld1q_lane_u32(ra2 + xa0, u00_2, 0); u10_2 = vld1q_lane_u32(ra2 + xb0, u10_2, 0);
                u00_2 = vld1q_lane_u32(ra2 + xa1, u00_2, 1); u10_2 = vld1q_lane_u32(ra2 + xb1, u10_2, 1);
                u00_2 = vld1q_lane_u32(ra2 + xa2, u00_2, 2); u10_2 = vld1q_lane_u32(ra2 + xb2, u10_2, 2);
                u00_2 = vld1q_lane_u32(ra2 + xa3, u00_2, 3); u10_2 = vld1q_lane_u32(ra2 + xb3, u10_2, 3);
                u01_2 = vld1q_lane_u32(rb2 + xa0, u01_2, 0); u11_2 = vld1q_lane_u32(rb2 + xb0, u11_2, 0);
                u01_2 = vld1q_lane_u32(rb2 + xa1, u01_2, 1); u11_2 = vld1q_lane_u32(rb2 + xb1, u11_2, 1);
                u01_2 = vld1q_lane_u32(rb2 + xa2, u01_2, 2); u11_2 = vld1q_lane_u32(rb2 + xb2, u11_2, 2);
                u01_2 = vld1q_lane_u32(rb2 + xa3, u01_2, 3); u11_2 = vld1q_lane_u32(rb2 + xb3, u11_2, 3);
                uint8x16_t wx_vec = neon_splat_wx4((uint8_t)wx0, (uint8_t)wx1, (uint8_t)wx2, (uint8_t)wx3);
                uint32x4_t px1_4 = neon_bilerp_2d_4x_vec(u00_2, u10_2, u01_2, u11_2, wx_vec, vwy);
#if defined(__aarch64__)
                int all_opaque = (vminvq_u32(px1_4) >= 0xff000000u);
                int all_clear = (vmaxvq_u32(px1_4) < 0x01000000u);
#else
                uint32_t t1[4];
                vst1q_u32(t1, px1_4);
                int all_opaque = ((t1[0] & t1[1] & t1[2] & t1[3]) >= 0xff000000u);
                int all_clear = (((t1[0] | t1[1] | t1[2] | t1[3]) & 0xff000000u) == 0u);
#endif
                uint32x4_t out4;
                if (all_opaque) {
                    out4 = px1_4;
                } else {
                    uint32x4_t u00_1 = vdupq_n_u32(0), u10_1 = vdupq_n_u32(0);
                    uint32x4_t u01_1 = vdupq_n_u32(0), u11_1 = vdupq_n_u32(0);
                    u00_1 = vld1q_lane_u32(ra1 + xa0, u00_1, 0); u10_1 = vld1q_lane_u32(ra1 + xb0, u10_1, 0);
                    u00_1 = vld1q_lane_u32(ra1 + xa1, u00_1, 1); u10_1 = vld1q_lane_u32(ra1 + xb1, u10_1, 1);
                    u00_1 = vld1q_lane_u32(ra1 + xa2, u00_1, 2); u10_1 = vld1q_lane_u32(ra1 + xb2, u10_1, 2);
                    u00_1 = vld1q_lane_u32(ra1 + xa3, u00_1, 3); u10_1 = vld1q_lane_u32(ra1 + xb3, u10_1, 3);
                    u01_1 = vld1q_lane_u32(rb1 + xa0, u01_1, 0); u11_1 = vld1q_lane_u32(rb1 + xb0, u11_1, 0);
                    u01_1 = vld1q_lane_u32(rb1 + xa1, u01_1, 1); u11_1 = vld1q_lane_u32(rb1 + xb1, u11_1, 1);
                    u01_1 = vld1q_lane_u32(rb1 + xa2, u01_1, 2); u11_1 = vld1q_lane_u32(rb1 + xb2, u11_1, 2);
                    u01_1 = vld1q_lane_u32(rb1 + xa3, u01_1, 3); u11_1 = vld1q_lane_u32(rb1 + xb3, u11_1, 3);
                    uint32x4_t px0_4 = neon_bilerp_2d_4x_vec(u00_1, u10_1, u01_1, u11_1, wx_vec, vwy);
                    out4 = all_clear ? px0_4 : neon_combine_stage1_4x(px0_4, px1_4);
                }
                vst1q_u32(chunk32 + k, out4);
                v_any = vorrq_u32(v_any, out4);
            }
        }
        uint32_t any_alpha = vgetq_lane_u32(v_any, 0) | vgetq_lane_u32(v_any, 1)
                           | vgetq_lane_u32(v_any, 2) | vgetq_lane_u32(v_any, 3);
        const uint32_t *rb2 = tex2 + (size_t)yb * (size_t)w2;
        const uint32_t *rb1 = tex1 + (size_t)yb * (size_t)w1;
        for (; k < len; k++, u1_fp += du1_fp) {
            int xa, xb, wx;
            tap_from_fp24(u1_fp, last_w1, &xa, &xb, &wx);
            uint32_t px1 = sample_bilinear_u32(ra2, rb2, xa, xb, wx, wy, 1);
            uint32_t sa = px1 >> 24;
            uint32_t px;
            if (sa == 255u) {
                px = px1;
            } else {
                uint32_t px0 = sample_bilinear_u32(ra1, rb1, xa, xb, wx, wy, sa == 0u ? allow_zero_skip : 0);
                px = sa == 0u ? px0 : poly_combine_stage1_u32(px0, px1);
            }
            chunk32[k] = px;
            any_alpha |= px;
        }
        *io_u1_fp = u1_fp;
        *io_u2_fp = u2_fp + (int64_t)len * du2_fp;
        *io_v2_fp = v2_fp + (int64_t)len * dv2_fp;
        return any_alpha;
    }

    for (; k + 4 <= len; k += 4) {
        int xa0, xb0, wx0, ya0, yb0, wy0;
        int xa1, xb1, wx1, ya1, yb1, wy1;
        int xa2, xb2, wx2, ya2, yb2, wy2;
        int xa3, xb3, wx3, ya3, yb3, wy3;
        if (same_dims) {
            tap_from_fp24(u1_fp, last_w1, &xa0, &xb0, &wx0); tap_from_fp24(v1_fp, last_h1, &ya0, &yb0, &wy0); u1_fp += du1_fp; v1_fp += dv1_fp;
            tap_from_fp24(u1_fp, last_w1, &xa1, &xb1, &wx1); tap_from_fp24(v1_fp, last_h1, &ya1, &yb1, &wy1); u1_fp += du1_fp; v1_fp += dv1_fp;
            tap_from_fp24(u1_fp, last_w1, &xa2, &xb2, &wx2); tap_from_fp24(v1_fp, last_h1, &ya2, &yb2, &wy2); u1_fp += du1_fp; v1_fp += dv1_fp;
            tap_from_fp24(u1_fp, last_w1, &xa3, &xb3, &wx3); tap_from_fp24(v1_fp, last_h1, &ya3, &yb3, &wy3); u1_fp += du1_fp; v1_fp += dv1_fp;
            u2_fp += du2_fp * 4;
            v2_fp += dv2_fp * 4;
        } else {
            tap_from_fp24(u2_fp, last_w2, &xa0, &xb0, &wx0); tap_from_fp24(v2_fp, last_h2, &ya0, &yb0, &wy0); u2_fp += du2_fp; v2_fp += dv2_fp;
            tap_from_fp24(u2_fp, last_w2, &xa1, &xb1, &wx1); tap_from_fp24(v2_fp, last_h2, &ya1, &yb1, &wy1); u2_fp += du2_fp; v2_fp += dv2_fp;
            tap_from_fp24(u2_fp, last_w2, &xa2, &xb2, &wx2); tap_from_fp24(v2_fp, last_h2, &ya2, &yb2, &wy2); u2_fp += du2_fp; v2_fp += dv2_fp;
            tap_from_fp24(u2_fp, last_w2, &xa3, &xb3, &wx3); tap_from_fp24(v2_fp, last_h2, &ya3, &yb3, &wy3); u2_fp += du2_fp; v2_fp += dv2_fp;
        }
        const uint32_t *ra2_0 = tex2 + (size_t)ya0 * (size_t)w2;
        const uint32_t *ra2_1 = tex2 + (size_t)ya1 * (size_t)w2;
        const uint32_t *ra2_2 = tex2 + (size_t)ya2 * (size_t)w2;
        const uint32_t *ra2_3 = tex2 + (size_t)ya3 * (size_t)w2;
        uint32x4_t u00_2 = vdupq_n_u32(0);
        u00_2 = vld1q_lane_u32(ra2_0 + xa0, u00_2, 0);
        u00_2 = vld1q_lane_u32(ra2_1 + xa1, u00_2, 1);
        u00_2 = vld1q_lane_u32(ra2_2 + xa2, u00_2, 2);
        u00_2 = vld1q_lane_u32(ra2_3 + xa3, u00_2, 3);
        int exact2 = (((wx0 | wx1 | wx2 | wx3) | (wy0 | wy1 | wy2 | wy3)) == 0);
        uint8x16_t wx2_vec = vdupq_n_u8(0);
        uint32x4_t px1_4;
        if (exact2) {
            px1_4 = u00_2;
        } else {
            const uint32_t *rb2_0 = tex2 + (size_t)yb0 * (size_t)w2;
            const uint32_t *rb2_1 = tex2 + (size_t)yb1 * (size_t)w2;
            const uint32_t *rb2_2 = tex2 + (size_t)yb2 * (size_t)w2;
            const uint32_t *rb2_3 = tex2 + (size_t)yb3 * (size_t)w2;
            uint32x4_t u10_2 = vdupq_n_u32(0), u01_2 = vdupq_n_u32(0), u11_2 = vdupq_n_u32(0);
            u10_2 = vld1q_lane_u32(ra2_0 + xb0, u10_2, 0); u01_2 = vld1q_lane_u32(rb2_0 + xa0, u01_2, 0); u11_2 = vld1q_lane_u32(rb2_0 + xb0, u11_2, 0);
            u10_2 = vld1q_lane_u32(ra2_1 + xb1, u10_2, 1); u01_2 = vld1q_lane_u32(rb2_1 + xa1, u01_2, 1); u11_2 = vld1q_lane_u32(rb2_1 + xb1, u11_2, 1);
            u10_2 = vld1q_lane_u32(ra2_2 + xb2, u10_2, 2); u01_2 = vld1q_lane_u32(rb2_2 + xa2, u01_2, 2); u11_2 = vld1q_lane_u32(rb2_2 + xb2, u11_2, 2);
            u10_2 = vld1q_lane_u32(ra2_3 + xb3, u10_2, 3); u01_2 = vld1q_lane_u32(rb2_3 + xa3, u01_2, 3); u11_2 = vld1q_lane_u32(rb2_3 + xb3, u11_2, 3);
            wx2_vec = neon_splat_wx4((uint8_t)wx0, (uint8_t)wx1, (uint8_t)wx2, (uint8_t)wx3);
            uint16x4_t vwy2 = vdup_n_u16((uint16_t)wy0);
            vwy2 = vset_lane_u16((uint16_t)wy1, vwy2, 1);
            vwy2 = vset_lane_u16((uint16_t)wy2, vwy2, 2);
            vwy2 = vset_lane_u16((uint16_t)wy3, vwy2, 3);
            px1_4 = neon_bilerp_2d_4x_vec(u00_2, u10_2, u01_2, u11_2, wx2_vec, vwy2);
        }
#if defined(__aarch64__)
        int all_opaque = (vminvq_u32(px1_4) >= 0xff000000u);
        int all_clear = (vmaxvq_u32(px1_4) < 0x01000000u);
#else
        uint32_t t1[4];
        vst1q_u32(t1, px1_4);
        int all_opaque = ((t1[0] & t1[1] & t1[2] & t1[3]) >= 0xff000000u);
        int all_clear = (((t1[0] | t1[1] | t1[2] | t1[3]) & 0xff000000u) == 0u);
#endif
        uint32x4_t out4;
        if (all_opaque) {
            if (!same_dims) {
                u1_fp += du1_fp * 4;
                v1_fp += dv1_fp * 4;
            }
            out4 = px1_4;
        } else {
            uint32x4_t px0_4;
            if (same_dims) {
                const uint32_t *ra1_0 = tex1 + (size_t)ya0 * (size_t)w1;
                const uint32_t *ra1_1 = tex1 + (size_t)ya1 * (size_t)w1;
                const uint32_t *ra1_2 = tex1 + (size_t)ya2 * (size_t)w1;
                const uint32_t *ra1_3 = tex1 + (size_t)ya3 * (size_t)w1;
                uint32x4_t u00_1 = vdupq_n_u32(0);
                u00_1 = vld1q_lane_u32(ra1_0 + xa0, u00_1, 0);
                u00_1 = vld1q_lane_u32(ra1_1 + xa1, u00_1, 1);
                u00_1 = vld1q_lane_u32(ra1_2 + xa2, u00_1, 2);
                u00_1 = vld1q_lane_u32(ra1_3 + xa3, u00_1, 3);
                if (exact2) {
                    px0_4 = u00_1;
                } else {
                    const uint32_t *rb1_0 = tex1 + (size_t)yb0 * (size_t)w1;
                    const uint32_t *rb1_1 = tex1 + (size_t)yb1 * (size_t)w1;
                    const uint32_t *rb1_2 = tex1 + (size_t)yb2 * (size_t)w1;
                    const uint32_t *rb1_3 = tex1 + (size_t)yb3 * (size_t)w1;
                    uint32x4_t u10_1 = vdupq_n_u32(0), u01_1 = vdupq_n_u32(0), u11_1 = vdupq_n_u32(0);
                    u10_1 = vld1q_lane_u32(ra1_0 + xb0, u10_1, 0); u01_1 = vld1q_lane_u32(rb1_0 + xa0, u01_1, 0); u11_1 = vld1q_lane_u32(rb1_0 + xb0, u11_1, 0);
                    u10_1 = vld1q_lane_u32(ra1_1 + xb1, u10_1, 1); u01_1 = vld1q_lane_u32(rb1_1 + xa1, u01_1, 1); u11_1 = vld1q_lane_u32(rb1_1 + xb1, u11_1, 1);
                    u10_1 = vld1q_lane_u32(ra1_2 + xb2, u10_1, 2); u01_1 = vld1q_lane_u32(rb1_2 + xa2, u01_1, 2); u11_1 = vld1q_lane_u32(rb1_2 + xb2, u11_1, 2);
                    u10_1 = vld1q_lane_u32(ra1_3 + xb3, u10_1, 3); u01_1 = vld1q_lane_u32(rb1_3 + xa3, u01_1, 3); u11_1 = vld1q_lane_u32(rb1_3 + xb3, u11_1, 3);
                    uint16x4_t vwy1 = vdup_n_u16((uint16_t)wy0);
                    vwy1 = vset_lane_u16((uint16_t)wy1, vwy1, 1);
                    vwy1 = vset_lane_u16((uint16_t)wy2, vwy1, 2);
                    vwy1 = vset_lane_u16((uint16_t)wy3, vwy1, 3);
                    px0_4 = neon_bilerp_2d_4x_vec(u00_1, u10_1, u01_1, u11_1, wx2_vec, vwy1);
                }
            } else {
                int sxa, sxb, swx, sya, syb, swy;
                const uint32_t *ra1, *rb1;
                uint32x4_t u00_1 = vdupq_n_u32(0), u10_1 = vdupq_n_u32(0);
                uint32x4_t u01_1 = vdupq_n_u32(0), u11_1 = vdupq_n_u32(0);
                uint16x4_t vwy1 = vdup_n_u16(0);
                uint32_t swx_pack = 0;

                tap_from_fp24(u1_fp, last_w1, &sxa, &sxb, &swx); tap_from_fp24(v1_fp, last_h1, &sya, &syb, &swy); u1_fp += du1_fp; v1_fp += dv1_fp;
                ra1 = tex1 + (size_t)sya * (size_t)w1; rb1 = tex1 + (size_t)syb * (size_t)w1;
                u00_1 = vld1q_lane_u32(ra1 + sxa, u00_1, 0); u10_1 = vld1q_lane_u32(ra1 + sxb, u10_1, 0);
                u01_1 = vld1q_lane_u32(rb1 + sxa, u01_1, 0); u11_1 = vld1q_lane_u32(rb1 + sxb, u11_1, 0);
                swx_pack = (uint32_t)swx; vwy1 = vset_lane_u16((uint16_t)swy, vwy1, 0);

                tap_from_fp24(u1_fp, last_w1, &sxa, &sxb, &swx); tap_from_fp24(v1_fp, last_h1, &sya, &syb, &swy); u1_fp += du1_fp; v1_fp += dv1_fp;
                ra1 = tex1 + (size_t)sya * (size_t)w1; rb1 = tex1 + (size_t)syb * (size_t)w1;
                u00_1 = vld1q_lane_u32(ra1 + sxa, u00_1, 1); u10_1 = vld1q_lane_u32(ra1 + sxb, u10_1, 1);
                u01_1 = vld1q_lane_u32(rb1 + sxa, u01_1, 1); u11_1 = vld1q_lane_u32(rb1 + sxb, u11_1, 1);
                swx_pack |= (uint32_t)swx << 8; vwy1 = vset_lane_u16((uint16_t)swy, vwy1, 1);

                tap_from_fp24(u1_fp, last_w1, &sxa, &sxb, &swx); tap_from_fp24(v1_fp, last_h1, &sya, &syb, &swy); u1_fp += du1_fp; v1_fp += dv1_fp;
                ra1 = tex1 + (size_t)sya * (size_t)w1; rb1 = tex1 + (size_t)syb * (size_t)w1;
                u00_1 = vld1q_lane_u32(ra1 + sxa, u00_1, 2); u10_1 = vld1q_lane_u32(ra1 + sxb, u10_1, 2);
                u01_1 = vld1q_lane_u32(rb1 + sxa, u01_1, 2); u11_1 = vld1q_lane_u32(rb1 + sxb, u11_1, 2);
                swx_pack |= (uint32_t)swx << 16; vwy1 = vset_lane_u16((uint16_t)swy, vwy1, 2);

                tap_from_fp24(u1_fp, last_w1, &sxa, &sxb, &swx); tap_from_fp24(v1_fp, last_h1, &sya, &syb, &swy); u1_fp += du1_fp; v1_fp += dv1_fp;
                ra1 = tex1 + (size_t)sya * (size_t)w1; rb1 = tex1 + (size_t)syb * (size_t)w1;
                u00_1 = vld1q_lane_u32(ra1 + sxa, u00_1, 3); u10_1 = vld1q_lane_u32(ra1 + sxb, u10_1, 3);
                u01_1 = vld1q_lane_u32(rb1 + sxa, u01_1, 3); u11_1 = vld1q_lane_u32(rb1 + sxb, u11_1, 3);
                swx_pack |= (uint32_t)swx << 24; vwy1 = vset_lane_u16((uint16_t)swy, vwy1, 3);

                px0_4 = neon_bilerp_2d_4x_vec(u00_1, u10_1, u01_1, u11_1, neon_splat_wx4_packed(swx_pack), vwy1);
            }
            out4 = all_clear ? px0_4 : neon_combine_stage1_4x(px0_4, px1_4);
        }
        vst1q_u32(chunk32 + k, out4);
        v_any = vorrq_u32(v_any, out4);
    }
    uint32_t any_alpha = vgetq_lane_u32(v_any, 0) | vgetq_lane_u32(v_any, 1)
                       | vgetq_lane_u32(v_any, 2) | vgetq_lane_u32(v_any, 3);
    for (; k < len; k++, u1_fp += du1_fp, v1_fp += dv1_fp, u2_fp += du2_fp, v2_fp += dv2_fp) {
        uint32_t px = poly_sample_two_tex_fp24(
            tex1, w1, last_w1, last_h1, u1_fp, v1_fp,
            tex2, w2, last_w2, last_h2, u2_fp, v2_fp,
            same_dims, allow_zero_skip);
        chunk32[k] = px;
        any_alpha |= px;
    }
    *io_u1_fp = u1_fp; *io_v1_fp = v1_fp;
    *io_u2_fp = u2_fp; *io_v2_fp = v2_fp;
    return any_alpha;
}
#endif

static inline void poly_sample_clamped(const uint8_t *tex, int w, int h, double u, double v,
                                       int allow_zero_skip,
                                       uint8_t *r, uint8_t *g, uint8_t *b, uint8_t *a)
{
    int xa, xb, wx, ya, yb, wy;
    compute_tap(u * (double)w, w, &xa, &xb, &wx);
    compute_tap(v * (double)h, h, &ya, &yb, &wy);
    sample_bilinear(tex, w, xa, xb, wx, ya, yb, wy, allow_zero_skip, r, g, b, a);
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

static void poly_fill_flat_span(uint8_t *restrict dspan, int span_len,
                                uint8_t fr, uint8_t fg, uint8_t fb, uint8_t fa, int blend)
{
    if (span_len <= 0) return;
    if (blend == SWITCH_POLY_BLEND_REPLACE) {
        uint32_t packed = (uint32_t)fr | ((uint32_t)fg << 8) | ((uint32_t)fb << 16) | ((uint32_t)fa << 24);
        uint32_t *d32 = (uint32_t *)dspan;
        int x = 0;
#if RASTER_USE_NEON
        uint32x4_t vp = vdupq_n_u32(packed);
        for (; x + 4 <= span_len; x += 4)
            vst1q_u32(d32 + x, vp);
#endif
        for (; x < span_len; x++) d32[x] = packed;
        return;
    }
    if (fa == 0u) return;
    if (blend == SWITCH_POLY_BLEND_ADDITIVE) {
        uint8_t ar = div255_round((uint32_t)fr * fa);
        uint8_t ag = div255_round((uint32_t)fg * fa);
        uint8_t ab = div255_round((uint32_t)fb * fa);
        uint8_t aa = div255_round((uint32_t)fa * fa);
        int x = 0;
#if RASTER_USE_NEON
        uint32_t packed = (uint32_t)ar | ((uint32_t)ag << 8) | ((uint32_t)ab << 16) | ((uint32_t)aa << 24);
        uint8x16_t vadd = vreinterpretq_u8_u32(vdupq_n_u32(packed));
        for (; x + 4 <= span_len; x += 4) {
            uint8_t *p = dspan + (size_t)x * 4u;
            vst1q_u8(p, vqaddq_u8(vld1q_u8(p), vadd));
        }
#endif
        for (; x < span_len; x++) {
            uint8_t *p = dspan + (size_t)x * 4u;
            uint32_t r0 = (uint32_t)p[0] + ar;
            uint32_t g0 = (uint32_t)p[1] + ag;
            uint32_t b0 = (uint32_t)p[2] + ab;
            uint32_t a0 = (uint32_t)p[3] + aa;
            p[0] = (uint8_t)(r0 < 255u ? r0 : 255u);
            p[1] = (uint8_t)(g0 < 255u ? g0 : 255u);
            p[2] = (uint8_t)(b0 < 255u ? b0 : 255u);
            p[3] = (uint8_t)(a0 < 255u ? a0 : 255u);
        }
        return;
    }
    if (blend == SWITCH_POLY_BLEND_SUBTRACTIVE) {
        uint8_t sr = div255_round((uint32_t)fr * fa);
        uint8_t sg = div255_round((uint32_t)fg * fa);
        uint8_t sb = div255_round((uint32_t)fb * fa);
        uint8_t sa = div255_round((uint32_t)fa * fa);
        int x = 0;
#if RASTER_USE_NEON
        uint32_t packed = (uint32_t)sr | ((uint32_t)sg << 8) | ((uint32_t)sb << 16) | ((uint32_t)sa << 24);
        uint8x16_t vsub = vreinterpretq_u8_u32(vdupq_n_u32(packed));
        for (; x + 4 <= span_len; x += 4) {
            uint8_t *p = dspan + (size_t)x * 4u;
            vst1q_u8(p, vqsubq_u8(vld1q_u8(p), vsub));
        }
#endif
        for (; x < span_len; x++) {
            uint8_t *p = dspan + (size_t)x * 4u;
            p[0] = p[0] > sr ? (uint8_t)(p[0] - sr) : 0u;
            p[1] = p[1] > sg ? (uint8_t)(p[1] - sg) : 0u;
            p[2] = p[2] > sb ? (uint8_t)(p[2] - sb) : 0u;
            p[3] = p[3] > sa ? (uint8_t)(p[3] - sa) : 0u;
        }
        return;
    }
    fill_span_rgba_alpha(dspan, span_len, fr, fg, fb, fa);
}

static void poly_flat_luts_ensure(PolyFlatLuts *pl, uint32_t argb, float alpha_scale)
{
    if (pl->valid && pl->last_argb == argb && pl->last_alpha_scale == alpha_scale)
        return;
    int fr_i = (int)((argb >> 16) & 0xffu);
    int fg_i = (int)((argb >> 8) & 0xffu);
    int fb_i = (int)(argb & 0xffu);
    float flat_a = (float)((argb >> 24) & 0xffu);
    float flat_r = (float)fr_i;
    float flat_g = (float)fg_i;
    float flat_b = (float)fb_i;
    pl->white_rgb = ((argb & 0x00ffffffu) == 0x00ffffffu);
    pl->unit_a = (flat_a == 255.0f && alpha_scale == 1.0f);
    pl->luts.identity_rgb = pl->white_rgb;
    for (int i = 0; i < 256; i++) {
        if (pl->white_rgb) {
            pl->luts.r[i] = (uint8_t)i;
            pl->luts.g[i] = (uint8_t)i;
            pl->luts.b[i] = (uint8_t)i;
        } else {
            pl->luts.r[i] = fragment_unorm((float)i * flat_r / 255.0f);
            pl->luts.g[i] = fragment_unorm((float)i * flat_g / 255.0f);
            pl->luts.b[i] = fragment_unorm((float)i * flat_b / 255.0f);
        }
        pl->luts.a[i] = pl->unit_a ? (uint8_t)i : fragment_unorm(((float)i * flat_a / 255.0f) * alpha_scale);
    }
    pl->mp.rgb_mode = pl->white_rgb ? 0 : 1;
    pl->mp.unit_alpha = pl->unit_a;
    pl->mp.tr = (uint8_t)fr_i;
    pl->mp.tg = (uint8_t)fg_i;
    pl->mp.tb = (uint8_t)fb_i;
    pl->mp.strength_u8 = 0u;
    pl->mp.keep_u8 = 255u;
    pl->mp.alpha_u8 = pl->luts.a[255];
    pl->last_argb = argb;
    pl->last_alpha_scale = alpha_scale;
    pl->valid = 1;
}

static void draw_triangle(
    uint8_t *restrict dst, int dst_w, int dst_h,
    SwitchPolygonVertex a, SwitchPolygonVertex b, SwitchPolygonVertex c,
    int blend, float alpha_scale,
    const uint8_t *first, int first_w, int first_h,
    const uint8_t *second, int second_w, int second_h,
    PolyFlatLuts *flat_luts)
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

    int cx0, cy0, cx1, cy1;
    if (!get_clip_bounds(dst_w, dst_h, &cx0, &cy0, &cx1, &cy1)) return;

    const int64_t half_sub = POLY_SUBPIXEL_ONE / 2;
    if (max_x < half_sub || max_y < half_sub) return;
    int64_t x0l = (min_x > half_sub) ? ((min_x + half_sub - 1) >> POLY_SUBPIXEL_BITS) : 0;
    int64_t y0l = (min_y > half_sub) ? ((min_y + half_sub - 1) >> POLY_SUBPIXEL_BITS) : 0;
    int64_t x1l = (max_x - half_sub) >> POLY_SUBPIXEL_BITS;
    int64_t y1l = (max_y - half_sub) >> POLY_SUBPIXEL_BITS;
    if (x0l >= (int64_t)cx1 || y0l >= (int64_t)cy1 || x1l < (int64_t)cx0 || y1l < (int64_t)cy0) return;
    int x0 = x0l > (int64_t)cx0 ? (int)x0l : cx0;
    int y0 = y0l > (int64_t)cy0 ? (int)y0l : cy0;
    int x1 = x1l < (int64_t)(cx1 - 1) ? (int)x1l : (cx1 - 1);
    int y1 = y1l < (int64_t)(cy1 - 1) ? (int)y1l : (cy1 - 1);
    if (x1 < x0 || y1 < y0) return;

    int64_t min_ab = poly_top_left(bx - ax, by - ay) ? 0 : 1;
    int64_t min_bc = poly_top_left(cx - bx, cy - by) ? 0 : 1;
    int64_t min_ca = poly_top_left(ax - cx, ay - cy) ? 0 : 1;
    double inv_area = 1.0 / (double)area;

    int64_t ab_step_x = -(by - ay) * POLY_SUBPIXEL_ONE;
    int64_t ab_step_y =  (bx - ax) * POLY_SUBPIXEL_ONE;
    int64_t bc_step_x = -(cy - by) * POLY_SUBPIXEL_ONE;
    int64_t bc_step_y =  (cx - bx) * POLY_SUBPIXEL_ONE;
    int64_t ca_step_x = -(ay - cy) * POLY_SUBPIXEL_ONE;
    int64_t ca_step_y =  (ax - cx) * POLY_SUBPIXEL_ONE;

    int64_t px0 = ((int64_t)x0 << POLY_SUBPIXEL_BITS) + POLY_SUBPIXEL_ONE / 2;
    int64_t py0 = ((int64_t)y0 << POLY_SUBPIXEL_BITS) + POLY_SUBPIXEL_ONE / 2;
    int64_t ab_row = (bx - ax) * (py0 - ay) - (by - ay) * (px0 - ax);
    int64_t bc_row = (cx - bx) * (py0 - by) - (cy - by) * (px0 - bx);
    int64_t ca_row = (ax - cx) * (py0 - cy) - (ay - cy) * (px0 - cx);

    int max_dx = x1 - x0;
    int allow_zero_skip = (blend != SWITCH_POLY_BLEND_REPLACE);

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
            for (int y = y0; y <= y1; y++, ab_row += ab_step_y, bc_row += bc_step_y, ca_row += ca_step_y) {
                int dx0 = 0, dx1 = max_dx;
                if (!poly_clip_edge_span(ab_row, ab_step_x, min_ab, &dx0, &dx1) ||
                    !poly_clip_edge_span(bc_row, bc_step_x, min_bc, &dx0, &dx1) ||
                    !poly_clip_edge_span(ca_row, ca_step_x, min_ca, &dx0, &dx1)) {
                    continue;
                }
                uint8_t *dspan = dst + ((size_t)y * (size_t)dst_w + (size_t)(x0 + dx0)) * 4u;
                poly_fill_flat_span(dspan, dx1 - dx0 + 1, fr, fg, fb, fa, blend);
            }
            return;
        }

        if (flat_a == 0.0f && blend != SWITCH_POLY_BLEND_REPLACE) return;
        double du_dx = ((double)a.u * (double)bc_step_x + (double)b.u * (double)ca_step_x + (double)c.u * (double)ab_step_x) * inv_area;
        double dv_dx = ((double)a.v * (double)bc_step_x + (double)b.v * (double)ca_step_x + (double)c.v * (double)ab_step_x) * inv_area;

        if (!second) {
            poly_flat_luts_ensure(flat_luts, ca_col, alpha_scale);
            int white_rgb = flat_luts->white_rgb;
            int unit_a = flat_luts->unit_a;
            double du_w_dx = du_dx * (double)first_w;
            double dv_h_dx = dv_dx * (double)first_h;
            int can_fp = (isfinite(du_w_dx) && isfinite(dv_h_dx) && fabs(du_w_dx) < 1e6 && fabs(dv_h_dx) < 1e6);
            int64_t du_fp = can_fp ? fast_llround(du_w_dx * (double)FP_ONE) : 0;
            int64_t dv_fp = can_fp ? fast_llround(dv_h_dx * (double)FP_ONE) : 0;
            int last_w = first_w - 1;
            int last_h = first_h - 1;

            for (int y = y0; y <= y1; y++, ab_row += ab_step_y, bc_row += bc_step_y, ca_row += ca_step_y) {
                int dx0 = 0, dx1 = max_dx;
                if (!poly_clip_edge_span(ab_row, ab_step_x, min_ab, &dx0, &dx1) ||
                    !poly_clip_edge_span(bc_row, bc_step_x, min_bc, &dx0, &dx1) ||
                    !poly_clip_edge_span(ca_row, ca_step_x, min_ca, &dx0, &dx1)) {
                    continue;
                }
                int span_len = dx1 - dx0 + 1;
                uint8_t *dspan = dst + ((size_t)y * (size_t)dst_w + (size_t)(x0 + dx0)) * 4u;
                double u_w = ((double)a.u * (double)bc_row + (double)b.u * (double)ca_row + (double)c.u * (double)ab_row) * inv_area * (double)first_w
                           + (double)dx0 * du_w_dx;
                double v_h = ((double)a.v * (double)bc_row + (double)b.v * (double)ca_row + (double)c.v * (double)ab_row) * inv_area * (double)first_h
                           + (double)dx0 * dv_h_dx;

                if (can_fp && isfinite(u_w) && isfinite(v_h) && fabs(u_w) < 1e8 && fabs(v_h) < 1e8) {
                    int64_t u_fp = fast_llround((u_w - 0.5) * (double)FP_ONE);
                    int64_t v_fp = fast_llround((v_h - 0.5) * (double)FP_ONE);
                    const uint32_t *tex32 = (const uint32_t *)first;
#if RASTER_USE_NEON
                    if (span_len >= 8) {
                        int blit_blend = (blend == SWITCH_POLY_BLEND_REPLACE) ? SWITCH_BLEND_COPY_ALL :
                                         (blend == SWITCH_POLY_BLEND_ADDITIVE) ? SWITCH_BLEND_ADDITIVE :
                                         (blend == SWITCH_POLY_BLEND_SUBTRACTIVE) ? SWITCH_BLEND_SUBTRACTIVE :
                                         SWITCH_BLEND_ALPHA;
                        uint32_t chunk32[64];
                        for (int base = 0; base < span_len; base += 64) {
                            int len = span_len - base;
                            if (len > 64) len = 64;
                            uint32_t any_alpha = neon_sample_1tex_chunk_fp24(
                                chunk32, len, tex32, first_w, last_w, last_h,
                                &u_fp, &v_fp, du_fp, dv_fp, allow_zero_skip);
                            if (allow_zero_skip && (any_alpha & 0xff000000u) == 0u)
                                continue;
                            if (white_rgb && unit_a && blit_blend == SWITCH_BLEND_ALPHA)
                                neon_blend_span_alpha(dspan + (size_t)base * 4u, (const uint8_t *)chunk32, len);
                            else
                                neon_blend_span_mod(dspan + (size_t)base * 4u, (const uint8_t *)chunk32, len,
                                                    &flat_luts->mp, &flat_luts->luts, blit_blend);
                        }
                        continue;
                    }
#endif
                    if (white_rgb && unit_a && blend == SWITCH_POLY_BLEND_ALPHA) {
                        for (int k = 0; k < span_len; k++, u_fp += du_fp, v_fp += dv_fp) {
                            int xa, xb, wx, ya, yb, wy;
                            tap_from_fp24(u_fp, last_w, &xa, &xb, &wx);
                            tap_from_fp24(v_fp, last_h, &ya, &yb, &wy);
                            const uint32_t *ra = tex32 + (size_t)ya * (size_t)first_w;
                            const uint32_t *rb = tex32 + (size_t)yb * (size_t)first_w;
                            uint32_t px = sample_bilinear_u32(ra, rb, xa, xb, wx, wy, 1);
                            if ((px & 0xff000000u) != 0u)
                                blend_pixel_u8(dspan + (size_t)k * 4u, (uint8_t)px, (uint8_t)(px >> 8),
                                               (uint8_t)(px >> 16), (uint8_t)(px >> 24), SWITCH_BLEND_ALPHA);
                        }
                    } else {
                        for (int k = 0; k < span_len; k++, u_fp += du_fp, v_fp += dv_fp) {
                            int xa, xb, wx, ya, yb, wy;
                            tap_from_fp24(u_fp, last_w, &xa, &xb, &wx);
                            tap_from_fp24(v_fp, last_h, &ya, &yb, &wy);
                            const uint32_t *ra = tex32 + (size_t)ya * (size_t)first_w;
                            const uint32_t *rb = tex32 + (size_t)yb * (size_t)first_w;
                            uint32_t px = sample_bilinear_u32(ra, rb, xa, xb, wx, wy, allow_zero_skip);
                            uint8_t fa = unit_a ? (uint8_t)(px >> 24) : flat_luts->luts.a[px >> 24];
                            if (fa != 0u || !allow_zero_skip) {
                                uint8_t fr = white_rgb ? (uint8_t)(px & 0xffu) : flat_luts->luts.r[px & 0xffu];
                                uint8_t fg = white_rgb ? (uint8_t)((px >> 8) & 0xffu) : flat_luts->luts.g[(px >> 8) & 0xffu];
                                uint8_t fb = white_rgb ? (uint8_t)((px >> 16) & 0xffu) : flat_luts->luts.b[(px >> 16) & 0xffu];
                                poly_blend(dspan + (size_t)k * 4u, fr, fg, fb, fa, blend);
                            }
                        }
                    }
                } else {
                    for (int k = 0; k < span_len; k++, u_w += du_w_dx, v_h += dv_h_dx) {
                        int xa, xb, wx, ya, yb, wy;
                        compute_tap(u_w, first_w, &xa, &xb, &wx);
                        compute_tap(v_h, first_h, &ya, &yb, &wy);
                        uint8_t r0, g0, b0, a0;
                        sample_bilinear(first, first_w, xa, xb, wx, ya, yb, wy, allow_zero_skip, &r0, &g0, &b0, &a0);
                        uint8_t fa = unit_a ? a0 : flat_luts->luts.a[a0];
                        if (fa != 0u || !allow_zero_skip) {
                            uint8_t fr = white_rgb ? r0 : flat_luts->luts.r[r0];
                            uint8_t fg = white_rgb ? g0 : flat_luts->luts.g[g0];
                            uint8_t fb = white_rgb ? b0 : flat_luts->luts.b[b0];
                            poly_blend(dspan + (size_t)k * 4u, fr, fg, fb, fa, blend);
                        }
                    }
                }
            }
            return;
        }

        poly_flat_luts_ensure(flat_luts, ca_col, alpha_scale);
        int white_rgb = flat_luts->white_rgb;
        int unit_a = flat_luts->unit_a;
        double du1_w_dx = du_dx * (double)first_w;
        double dv1_h_dx = dv_dx * (double)first_h;
        double du2_w_dx = du_dx * (double)second_w;
        double dv2_h_dx = dv_dx * (double)second_h;
        int can_fp = (isfinite(du1_w_dx) && isfinite(dv1_h_dx) && fabs(du1_w_dx) < 1e6 && fabs(dv1_h_dx) < 1e6 &&
                      isfinite(du2_w_dx) && isfinite(dv2_h_dx) && fabs(du2_w_dx) < 1e6 && fabs(dv2_h_dx) < 1e6);
        int64_t du1_fp = can_fp ? fast_llround(du1_w_dx * (double)FP_ONE) : 0;
        int64_t dv1_fp = can_fp ? fast_llround(dv1_h_dx * (double)FP_ONE) : 0;
        int64_t du2_fp = can_fp ? fast_llround(du2_w_dx * (double)FP_ONE) : 0;
        int64_t dv2_fp = can_fp ? fast_llround(dv2_h_dx * (double)FP_ONE) : 0;
        int last_w1 = first_w - 1, last_h1 = first_h - 1;
        int last_w2 = second_w - 1, last_h2 = second_h - 1;
        int same_dims = (second_w == first_w && second_h == first_h);
        const uint32_t *tex1_32 = (const uint32_t *)first;
        const uint32_t *tex2_32 = (const uint32_t *)second;

        for (int y = y0; y <= y1; y++, ab_row += ab_step_y, bc_row += bc_step_y, ca_row += ca_step_y) {
            int dx0 = 0, dx1 = max_dx;
            if (!poly_clip_edge_span(ab_row, ab_step_x, min_ab, &dx0, &dx1) ||
                !poly_clip_edge_span(bc_row, bc_step_x, min_bc, &dx0, &dx1) ||
                !poly_clip_edge_span(ca_row, ca_step_x, min_ca, &dx0, &dx1)) {
                continue;
            }
            int span_len = dx1 - dx0 + 1;
            double u = ((double)a.u * (double)bc_row + (double)b.u * (double)ca_row + (double)c.u * (double)ab_row) * inv_area
                     + (double)dx0 * du_dx;
            double v = ((double)a.v * (double)bc_row + (double)b.v * (double)ca_row + (double)c.v * (double)ab_row) * inv_area
                     + (double)dx0 * dv_dx;
            double u1_w = u * (double)first_w, v1_h = v * (double)first_h;
            double u2_w = u * (double)second_w, v2_h = v * (double)second_h;
            uint8_t *dspan = dst + ((size_t)y * (size_t)dst_w + (size_t)(x0 + dx0)) * 4u;

            if (can_fp && isfinite(u1_w) && isfinite(v1_h) && fabs(u1_w) < 1e8 && fabs(v1_h) < 1e8 &&
                isfinite(u2_w) && isfinite(v2_h) && fabs(u2_w) < 1e8 && fabs(v2_h) < 1e8) {
                int64_t u1_fp = fast_llround((u1_w - 0.5) * (double)FP_ONE);
                int64_t v1_fp = fast_llround((v1_h - 0.5) * (double)FP_ONE);
                int64_t u2_fp = fast_llround((u2_w - 0.5) * (double)FP_ONE);
                int64_t v2_fp = fast_llround((v2_h - 0.5) * (double)FP_ONE);
#if RASTER_USE_NEON
                if (span_len >= 8) {
                    int blit_blend = (blend == SWITCH_POLY_BLEND_REPLACE) ? SWITCH_BLEND_COPY_ALL :
                                     (blend == SWITCH_POLY_BLEND_ADDITIVE) ? SWITCH_BLEND_ADDITIVE :
                                     (blend == SWITCH_POLY_BLEND_SUBTRACTIVE) ? SWITCH_BLEND_SUBTRACTIVE :
                                     SWITCH_BLEND_ALPHA;
                    uint32_t chunk32[64];
                    for (int base = 0; base < span_len; base += 64) {
                        int len = span_len - base;
                        if (len > 64) len = 64;
                        uint32_t any_alpha = neon_sample_2tex_chunk_fp24(
                            chunk32, len,
                            tex1_32, first_w, last_w1, last_h1, &u1_fp, &v1_fp, du1_fp, dv1_fp,
                            tex2_32, second_w, last_w2, last_h2, &u2_fp, &v2_fp, du2_fp, dv2_fp,
                            same_dims, allow_zero_skip);
                        if (allow_zero_skip && (any_alpha & 0xff000000u) == 0u)
                            continue;
                        if (white_rgb && unit_a && blit_blend == SWITCH_BLEND_ALPHA)
                            neon_blend_span_alpha(dspan + (size_t)base * 4u, (const uint8_t *)chunk32, len);
                        else
                            neon_blend_span_mod(dspan + (size_t)base * 4u, (const uint8_t *)chunk32, len,
                                                &flat_luts->mp, &flat_luts->luts, blit_blend);
                    }
                    continue;
                }
#endif
                for (int k = 0; k < span_len; k++, u1_fp += du1_fp, v1_fp += dv1_fp, u2_fp += du2_fp, v2_fp += dv2_fp) {
                    uint32_t px = poly_sample_two_tex_fp24(
                        tex1_32, first_w, last_w1, last_h1, u1_fp, v1_fp,
                        tex2_32, second_w, last_w2, last_h2, u2_fp, v2_fp,
                        same_dims, allow_zero_skip);
                    uint8_t fa = unit_a ? (uint8_t)(px >> 24) : flat_luts->luts.a[px >> 24];
                    if (fa != 0u || !allow_zero_skip) {
                        uint8_t fr = white_rgb ? (uint8_t)(px & 0xffu) : flat_luts->luts.r[px & 0xffu];
                        uint8_t fg = white_rgb ? (uint8_t)((px >> 8) & 0xffu) : flat_luts->luts.g[(px >> 8) & 0xffu];
                        uint8_t fb = white_rgb ? (uint8_t)((px >> 16) & 0xffu) : flat_luts->luts.b[(px >> 16) & 0xffu];
                        poly_blend(dspan + (size_t)k * 4u, fr, fg, fb, fa, blend);
                    }
                }
            } else {
                for (int k = 0; k < span_len; k++, u += du_dx, v += dv_dx) {
                    uint8_t r0, g0, b0, a0, sr, sg, sb, sa;
                    poly_sample_clamped(second, second_w, second_h, u, v, 1, &sr, &sg, &sb, &sa);
                    uint32_t px1 = (uint32_t)sr | ((uint32_t)sg << 8) | ((uint32_t)sb << 16) | ((uint32_t)sa << 24);
                    uint32_t px;
                    if (sa == 255u) {
                        px = px1;
                    } else {
                        poly_sample_clamped(first, first_w, first_h, u, v, sa == 0u ? allow_zero_skip : 0, &r0, &g0, &b0, &a0);
                        uint32_t px0 = (uint32_t)r0 | ((uint32_t)g0 << 8) | ((uint32_t)b0 << 16) | ((uint32_t)a0 << 24);
                        px = sa == 0u ? px0 : poly_combine_stage1_u32(px0, px1);
                    }
                    uint8_t fa = unit_a ? (uint8_t)(px >> 24) : flat_luts->luts.a[px >> 24];
                    if (fa != 0u || !allow_zero_skip) {
                        uint8_t fr = white_rgb ? (uint8_t)(px & 0xffu) : flat_luts->luts.r[px & 0xffu];
                        uint8_t fg = white_rgb ? (uint8_t)((px >> 8) & 0xffu) : flat_luts->luts.g[(px >> 8) & 0xffu];
                        uint8_t fb = white_rgb ? (uint8_t)((px >> 16) & 0xffu) : flat_luts->luts.b[(px >> 16) & 0xffu];
                        poly_blend(dspan + (size_t)k * 4u, fr, fg, fb, fa, blend);
                    }
                }
            }
        }
        return;
    }

    // Gouraud-shaded triangles: exact 16.16 affine color stepping + 8.24 FP UV + NEON span blending!
    int const_alpha = ((ca_col >> 24) == (cb_col >> 24) && (cb_col >> 24) == (cc_col >> 24));
    double a_a = (double)((ca_col >> 24) & 0xffu) * (double)alpha_scale;
    double b_a = const_alpha ? a_a : (double)((cb_col >> 24) & 0xffu) * (double)alpha_scale;
    double c_a = const_alpha ? a_a : (double)((cc_col >> 24) & 0xffu) * (double)alpha_scale;
    uint8_t flat_a = const_alpha ? fp16_to_u8((int32_t)fast_llround(a_a * 65536.0)) : 0u;
    if (allow_zero_skip) {
        if (const_alpha) {
            if (flat_a == 0u) return;
        } else if (a_a == 0.0 && b_a == 0.0 && c_a == 0.0) {
            return;
        }
    }
    double a_r = (double)((ca_col >> 16) & 0xffu);
    double b_r = (double)((cb_col >> 16) & 0xffu);
    double c_r = (double)((cc_col >> 16) & 0xffu);
    double a_g = (double)((ca_col >> 8) & 0xffu);
    double b_g = (double)((cb_col >> 8) & 0xffu);
    double c_g = (double)((cc_col >> 8) & 0xffu);
    double a_b = (double)(ca_col & 0xffu);
    double b_b = (double)(cb_col & 0xffu);
    double c_b = (double)(cc_col & 0xffu);

    double dr_dx = (a_r * (double)bc_step_x + b_r * (double)ca_step_x + c_r * (double)ab_step_x) * inv_area;
    double dg_dx = (a_g * (double)bc_step_x + b_g * (double)ca_step_x + c_g * (double)ab_step_x) * inv_area;
    double db_dx = (a_b * (double)bc_step_x + b_b * (double)ca_step_x + c_b * (double)ab_step_x) * inv_area;
    double da_dx = const_alpha ? 0.0 : (a_a * (double)bc_step_x + b_a * (double)ca_step_x + c_a * (double)ab_step_x) * inv_area;
    // Any span with >= 2 covered pixels satisfies |dc_dx| <= 255.0; 1-pixel spans never add d*_fp.
    int can_col_fp = (isfinite(dr_dx) && isfinite(dg_dx) && isfinite(db_dx) &&
                      fabs(dr_dx) <= 512.0 && fabs(dg_dx) <= 512.0 && fabs(db_dx) <= 512.0 &&
                      (const_alpha || (isfinite(da_dx) && fabs(da_dx) <= 512.0)));
    int32_t dr_fp = can_col_fp ? (int32_t)fast_llround(dr_dx * 65536.0) : 0;
    int32_t dg_fp = can_col_fp ? (int32_t)fast_llround(dg_dx * 65536.0) : 0;
    int32_t db_fp = can_col_fp ? (int32_t)fast_llround(db_dx * 65536.0) : 0;
    int32_t da_fp = (can_col_fp && !const_alpha) ? (int32_t)fast_llround(da_dx * 65536.0) : 0;

    // Incremental per-scanline 16.16 fixed-point color stepping (eliminates per-scanline rounding!).
    double dr_dy = (a_r * (double)bc_step_y + b_r * (double)ca_step_y + c_r * (double)ab_step_y) * inv_area;
    double dg_dy = (a_g * (double)bc_step_y + b_g * (double)ca_step_y + c_g * (double)ab_step_y) * inv_area;
    double db_dy = (a_b * (double)bc_step_y + b_b * (double)ca_step_y + c_b * (double)ab_step_y) * inv_area;
    double da_dy = const_alpha ? 0.0 : (a_a * (double)bc_step_y + b_a * (double)ca_step_y + c_a * (double)ab_step_y) * inv_area;
    double wa0 = (double)bc_row * inv_area;
    double wb0 = (double)ca_row * inv_area;
    double wc0 = (double)ab_row * inv_area;
    double r0_d = a_r * wa0 + b_r * wb0 + c_r * wc0;
    double g0_d = a_g * wa0 + b_g * wb0 + c_g * wc0;
    double b0_d = a_b * wa0 + b_b * wb0 + c_b * wc0;
    double a0_d = const_alpha ? 0.0 : (a_a * wa0 + b_a * wb0 + c_a * wc0);
    int can_inc_fp = (can_col_fp &&
                      isfinite(dr_dy) && isfinite(dg_dy) && isfinite(db_dy) &&
                      fabs(dr_dy) <= 512.0 && fabs(dg_dy) <= 512.0 && fabs(db_dy) <= 512.0 &&
                      isfinite(r0_d) && isfinite(g0_d) && isfinite(b0_d) &&
                      fabs(r0_d) <= 1e7 && fabs(g0_d) <= 1e7 && fabs(b0_d) <= 1e7 &&
                      (const_alpha || (isfinite(da_dy) && fabs(da_dy) <= 512.0 && isfinite(a0_d) && fabs(a0_d) <= 1e7)) &&
                      (y1 - y0) <= 4096 && max_dx <= 4096);
    int64_t r_row = can_inc_fp ? fast_llround(r0_d * 65536.0) : 0;
    int64_t g_row = can_inc_fp ? fast_llround(g0_d * 65536.0) : 0;
    int64_t b_row = can_inc_fp ? fast_llround(b0_d * 65536.0) : 0;
    int64_t a_row = const_alpha ? ((int64_t)flat_a << 16) : (can_inc_fp ? fast_llround(a0_d * 65536.0) : 0);
    int64_t dr_dy_fp = can_inc_fp ? fast_llround(dr_dy * 65536.0) : 0;
    int64_t dg_dy_fp = can_inc_fp ? fast_llround(dg_dy * 65536.0) : 0;
    int64_t db_dy_fp = can_inc_fp ? fast_llround(db_dy * 65536.0) : 0;
    int64_t da_dy_fp = (can_inc_fp && !const_alpha) ? fast_llround(da_dy * 65536.0) : 0;

    if (!first) {
        int fast_const_alpha_blend = (const_alpha && blend == SWITCH_POLY_BLEND_ALPHA && flat_a != 0u);
        uint32_t fa32 = flat_a;
        uint32_t fa_inv = 255u - fa32;
        uint32_t fa_sq = fa32 * fa32;
        // Fast small-span path (1-7px wide triangles, e.g. 3D leaves): skips all NEON vector setup!
        if (max_dx < 7) {
            for (int y = y0; y <= y1; y++, ab_row += ab_step_y, bc_row += bc_step_y, ca_row += ca_step_y,
                                           r_row += dr_dy_fp, g_row += dg_dy_fp, b_row += db_dy_fp, a_row += da_dy_fp) {
                int dx0 = 0, dx1 = max_dx;
                if (!poly_clip_edge_span(ab_row, ab_step_x, min_ab, &dx0, &dx1) ||
                    !poly_clip_edge_span(bc_row, bc_step_x, min_bc, &dx0, &dx1) ||
                    !poly_clip_edge_span(ca_row, ca_step_x, min_ca, &dx0, &dx1)) {
                    continue;
                }
                int span_len = dx1 - dx0 + 1;
                int32_t r_fp, g_fp, b_fp, a_fp;
                if (can_inc_fp) {
                    r_fp = (int32_t)(r_row + (int64_t)dx0 * dr_fp);
                    g_fp = (int32_t)(g_row + (int64_t)dx0 * dg_fp);
                    b_fp = (int32_t)(b_row + (int64_t)dx0 * db_fp);
                    a_fp = const_alpha ? ((int32_t)flat_a << 16)
                                       : (int32_t)(a_row + (int64_t)dx0 * da_fp);
                } else {
                    double wa_s = (double)(bc_row + (int64_t)dx0 * bc_step_x) * inv_area;
                    double wb_s = (double)(ca_row + (int64_t)dx0 * ca_step_x) * inv_area;
                    double wc_s = (double)(ab_row + (int64_t)dx0 * ab_step_x) * inv_area;
                    r_fp = (int32_t)fast_llround((a_r * wa_s + b_r * wb_s + c_r * wc_s) * 65536.0);
                    g_fp = (int32_t)fast_llround((a_g * wa_s + b_g * wb_s + c_g * wc_s) * 65536.0);
                    b_fp = (int32_t)fast_llround((a_b * wa_s + b_b * wb_s + c_b * wc_s) * 65536.0);
                    a_fp = const_alpha ? ((int32_t)flat_a << 16)
                                       : (int32_t)fast_llround((a_a * wa_s + b_a * wb_s + c_a * wc_s) * 65536.0);
                }
                uint8_t *dspan = dst + ((size_t)y * (size_t)dst_w + (size_t)(x0 + dx0)) * 4u;
                if (fast_const_alpha_blend) {
                    if (flat_a == 255u) {
                        uint32_t *d32 = (uint32_t *)dspan;
                        for (int k = 0; k < span_len; k++, r_fp += dr_fp, g_fp += dg_fp, b_fp += db_fp) {
                            d32[k] = (uint32_t)fp16_to_u8(r_fp)
                                   | ((uint32_t)fp16_to_u8(g_fp) << 8)
                                   | ((uint32_t)fp16_to_u8(b_fp) << 16)
                                   | 0xff000000u;
                        }
                    } else {
                        for (int k = 0; k < span_len; k++, r_fp += dr_fp, g_fp += dg_fp, b_fp += db_fp) {
                            uint8_t *dp = dspan + (size_t)k * 4u;
                            dp[0] = div255_round((uint32_t)fp16_to_u8(r_fp) * fa32 + (uint32_t)dp[0] * fa_inv);
                            dp[1] = div255_round((uint32_t)fp16_to_u8(g_fp) * fa32 + (uint32_t)dp[1] * fa_inv);
                            dp[2] = div255_round((uint32_t)fp16_to_u8(b_fp) * fa32 + (uint32_t)dp[2] * fa_inv);
                            dp[3] = div255_round(fa_sq + (uint32_t)dp[3] * fa_inv);
                        }
                    }
                } else {
                    for (int k = 0; k < span_len; k++, r_fp += dr_fp, g_fp += dg_fp, b_fp += db_fp, a_fp += da_fp) {
                        uint8_t pa = const_alpha ? flat_a : fp16_to_u8(a_fp);
                        if (pa != 0u || !allow_zero_skip)
                            poly_blend(dspan + (size_t)k * 4u, fp16_to_u8(r_fp), fp16_to_u8(g_fp), fp16_to_u8(b_fp), pa, blend);
                    }
                }
            }
            return;
        }
#if RASTER_USE_NEON
        static const int32_t k_ramp0[4] = { 0, 1, 2, 3 };
        static const int32_t k_ramp1[4] = { 4, 5, 6, 7 };
        const int32x4_t v_ramp0 = vld1q_s32(k_ramp0);
        const int32x4_t v_ramp1 = vld1q_s32(k_ramp1);
        const int32x4_t vdr8 = vdupq_n_s32(dr_fp * 8);
        const int32x4_t vdg8 = vdupq_n_s32(dg_fp * 8);
        const int32x4_t vdb8 = vdupq_n_s32(db_fp * 8);
        const int32x4_t vda8 = vdupq_n_s32(da_fp * 8);
        const uint8x8_t v_flata = vdup_n_u8(flat_a);
#endif
        for (int y = y0; y <= y1; y++, ab_row += ab_step_y, bc_row += bc_step_y, ca_row += ca_step_y,
                                       r_row += dr_dy_fp, g_row += dg_dy_fp, b_row += db_dy_fp, a_row += da_dy_fp) {
            int dx0 = 0, dx1 = max_dx;
            if (!poly_clip_edge_span(ab_row, ab_step_x, min_ab, &dx0, &dx1) ||
                !poly_clip_edge_span(bc_row, bc_step_x, min_bc, &dx0, &dx1) ||
                !poly_clip_edge_span(ca_row, ca_step_x, min_ca, &dx0, &dx1)) {
                continue;
            }
            int span_len = dx1 - dx0 + 1;
            int32_t r_fp, g_fp, b_fp, a_fp;
            if (can_inc_fp) {
                r_fp = (int32_t)(r_row + (int64_t)dx0 * dr_fp);
                g_fp = (int32_t)(g_row + (int64_t)dx0 * dg_fp);
                b_fp = (int32_t)(b_row + (int64_t)dx0 * db_fp);
                a_fp = const_alpha ? ((int32_t)flat_a << 16)
                                   : (int32_t)(a_row + (int64_t)dx0 * da_fp);
            } else {
                double wa_s = (double)(bc_row + (int64_t)dx0 * bc_step_x) * inv_area;
                double wb_s = (double)(ca_row + (int64_t)dx0 * ca_step_x) * inv_area;
                double wc_s = (double)(ab_row + (int64_t)dx0 * ab_step_x) * inv_area;
                r_fp = (int32_t)fast_llround((a_r * wa_s + b_r * wb_s + c_r * wc_s) * 65536.0);
                g_fp = (int32_t)fast_llround((a_g * wa_s + b_g * wb_s + c_g * wc_s) * 65536.0);
                b_fp = (int32_t)fast_llround((a_b * wa_s + b_b * wb_s + c_b * wc_s) * 65536.0);
                a_fp = const_alpha ? ((int32_t)flat_a << 16)
                                   : (int32_t)fast_llround((a_a * wa_s + b_a * wb_s + c_a * wc_s) * 65536.0);
            }
            uint8_t *dspan = dst + ((size_t)y * (size_t)dst_w + (size_t)(x0 + dx0)) * 4u;
            int k = 0;
#if RASTER_USE_NEON
            if (span_len >= 8) {
                int32x4_t vr0 = vmlaq_n_s32(vdupq_n_s32(r_fp), v_ramp0, dr_fp);
                int32x4_t vr1 = vmlaq_n_s32(vdupq_n_s32(r_fp), v_ramp1, dr_fp);
                int32x4_t vg0 = vmlaq_n_s32(vdupq_n_s32(g_fp), v_ramp0, dg_fp);
                int32x4_t vg1 = vmlaq_n_s32(vdupq_n_s32(g_fp), v_ramp1, dg_fp);
                int32x4_t vb0 = vmlaq_n_s32(vdupq_n_s32(b_fp), v_ramp0, db_fp);
                int32x4_t vb1 = vmlaq_n_s32(vdupq_n_s32(b_fp), v_ramp1, db_fp);
                int32x4_t va0 = const_alpha ? vdupq_n_s32(0) : vmlaq_n_s32(vdupq_n_s32(a_fp), v_ramp0, da_fp);
                int32x4_t va1 = const_alpha ? vdupq_n_s32(0) : vmlaq_n_s32(vdupq_n_s32(a_fp), v_ramp1, da_fp);
                for (; k + 8 <= span_len; k += 8) {
                    uint8x8x4_t s;
                    s.val[0] = vqmovun_s16(vcombine_s16(vqrshrn_n_s32(vr0, 16), vqrshrn_n_s32(vr1, 16)));
                    s.val[1] = vqmovun_s16(vcombine_s16(vqrshrn_n_s32(vg0, 16), vqrshrn_n_s32(vg1, 16)));
                    s.val[2] = vqmovun_s16(vcombine_s16(vqrshrn_n_s32(vb0, 16), vqrshrn_n_s32(vb1, 16)));
                    s.val[3] = const_alpha ? v_flata
                                           : vqmovun_s16(vcombine_s16(vqrshrn_n_s32(va0, 16), vqrshrn_n_s32(va1, 16)));
                    vr0 = vaddq_s32(vr0, vdr8); vr1 = vaddq_s32(vr1, vdr8);
                    vg0 = vaddq_s32(vg0, vdg8); vg1 = vaddq_s32(vg1, vdg8);
                    vb0 = vaddq_s32(vb0, vdb8); vb1 = vaddq_s32(vb1, vdb8);
                    if (!const_alpha) { va0 = vaddq_s32(va0, vda8); va1 = vaddq_s32(va1, vda8); }
                    if (const_alpha && flat_a == 255u && blend == SWITCH_POLY_BLEND_ALPHA)
                        vst4_u8(dspan + (size_t)k * 4u, s);
                    else
                        neon_store_poly_8(dspan + (size_t)k * 4u, s, blend);
                }
                r_fp += (int32_t)((int64_t)k * dr_fp);
                g_fp += (int32_t)((int64_t)k * dg_fp);
                b_fp += (int32_t)((int64_t)k * db_fp);
                if (!const_alpha) a_fp += (int32_t)((int64_t)k * da_fp);
            }
#endif
            if (fast_const_alpha_blend) {
                if (flat_a == 255u) {
                    uint32_t *d32 = (uint32_t *)dspan;
                    for (; k < span_len; k++, r_fp += dr_fp, g_fp += dg_fp, b_fp += db_fp) {
                        d32[k] = (uint32_t)fp16_to_u8(r_fp)
                               | ((uint32_t)fp16_to_u8(g_fp) << 8)
                               | ((uint32_t)fp16_to_u8(b_fp) << 16)
                               | 0xff000000u;
                    }
                } else {
                    for (; k < span_len; k++, r_fp += dr_fp, g_fp += dg_fp, b_fp += db_fp) {
                        uint8_t *dp = dspan + (size_t)k * 4u;
                        dp[0] = div255_round((uint32_t)fp16_to_u8(r_fp) * fa32 + (uint32_t)dp[0] * fa_inv);
                        dp[1] = div255_round((uint32_t)fp16_to_u8(g_fp) * fa32 + (uint32_t)dp[1] * fa_inv);
                        dp[2] = div255_round((uint32_t)fp16_to_u8(b_fp) * fa32 + (uint32_t)dp[2] * fa_inv);
                        dp[3] = div255_round(fa_sq + (uint32_t)dp[3] * fa_inv);
                    }
                }
            } else {
                for (; k < span_len; k++, r_fp += dr_fp, g_fp += dg_fp, b_fp += db_fp, a_fp += da_fp) {
                    uint8_t pa = const_alpha ? flat_a : fp16_to_u8(a_fp);
                    if (pa != 0u || !allow_zero_skip)
                        poly_blend(dspan + (size_t)k * 4u, fp16_to_u8(r_fp), fp16_to_u8(g_fp), fp16_to_u8(b_fp), pa, blend);
                }
            }
        }
        return;
    }

    // Textured Gouraud (1-texture and 2-texture)
    double g_du_dx = ((double)a.u * (double)bc_step_x + (double)b.u * (double)ca_step_x + (double)c.u * (double)ab_step_x) * inv_area;
    double g_dv_dx = ((double)a.v * (double)bc_step_x + (double)b.v * (double)ca_step_x + (double)c.v * (double)ab_step_x) * inv_area;
    double du1_w_dx = g_du_dx * (double)first_w;
    double dv1_h_dx = g_dv_dx * (double)first_h;
    double du2_w_dx = second ? g_du_dx * (double)second_w : 0.0;
    double dv2_h_dx = second ? g_dv_dx * (double)second_h : 0.0;
    int can_fp = (isfinite(du1_w_dx) && isfinite(dv1_h_dx) && fabs(du1_w_dx) < 1e6 && fabs(dv1_h_dx) < 1e6 &&
                  (!second || (isfinite(du2_w_dx) && isfinite(dv2_h_dx) && fabs(du2_w_dx) < 1e6 && fabs(dv2_h_dx) < 1e6)));
    int64_t du1_fp = can_fp ? fast_llround(du1_w_dx * (double)FP_ONE) : 0;
    int64_t dv1_fp = can_fp ? fast_llround(dv1_h_dx * (double)FP_ONE) : 0;
    int64_t du2_fp = (can_fp && second) ? fast_llround(du2_w_dx * (double)FP_ONE) : 0;
    int64_t dv2_fp = (can_fp && second) ? fast_llround(dv2_h_dx * (double)FP_ONE) : 0;
    int last_w1 = first_w - 1, last_h1 = first_h - 1;
    int last_w2 = second ? second_w - 1 : 0, last_h2 = second ? second_h - 1 : 0;
    int same_dims = (second != NULL && second_w == first_w && second_h == first_h);
    const uint32_t *tex1_32 = (const uint32_t *)first;
    const uint32_t *tex2_32 = (const uint32_t *)second;
#if RASTER_USE_NEON
    static const int32_t k_tramp0[4] = { 0, 1, 2, 3 };
    static const int32_t k_tramp1[4] = { 4, 5, 6, 7 };
    const int32x4_t v_tramp0 = vld1q_s32(k_tramp0);
    const int32x4_t v_tramp1 = vld1q_s32(k_tramp1);
    const int32x4_t vdr8 = vdupq_n_s32(dr_fp * 8);
    const int32x4_t vdg8 = vdupq_n_s32(dg_fp * 8);
    const int32x4_t vdb8 = vdupq_n_s32(db_fp * 8);
    const int32x4_t vda8 = vdupq_n_s32(da_fp * 8);
#endif

    for (int y = y0; y <= y1; y++, ab_row += ab_step_y, bc_row += bc_step_y, ca_row += ca_step_y,
                                   r_row += dr_dy_fp, g_row += dg_dy_fp, b_row += db_dy_fp, a_row += da_dy_fp) {
        int dx0 = 0, dx1 = max_dx;
        if (!poly_clip_edge_span(ab_row, ab_step_x, min_ab, &dx0, &dx1) ||
            !poly_clip_edge_span(bc_row, bc_step_x, min_bc, &dx0, &dx1) ||
            !poly_clip_edge_span(ca_row, ca_step_x, min_ca, &dx0, &dx1)) {
            continue;
        }
        int span_len = dx1 - dx0 + 1;
        double wa_s = (double)(bc_row + (int64_t)dx0 * bc_step_x) * inv_area;
        double wb_s = (double)(ca_row + (int64_t)dx0 * ca_step_x) * inv_area;
        double wc_s = (double)(ab_row + (int64_t)dx0 * ab_step_x) * inv_area;
        int32_t r_fp, g_fp, b_fp, a_fp;
        if (can_inc_fp) {
            r_fp = (int32_t)(r_row + (int64_t)dx0 * dr_fp);
            g_fp = (int32_t)(g_row + (int64_t)dx0 * dg_fp);
            b_fp = (int32_t)(b_row + (int64_t)dx0 * db_fp);
            a_fp = (int32_t)(a_row + (int64_t)dx0 * da_fp);
        } else {
            r_fp = (int32_t)fast_llround((a_r * wa_s + b_r * wb_s + c_r * wc_s) * 65536.0);
            g_fp = (int32_t)fast_llround((a_g * wa_s + b_g * wb_s + c_g * wc_s) * 65536.0);
            b_fp = (int32_t)fast_llround((a_b * wa_s + b_b * wb_s + c_b * wc_s) * 65536.0);
            a_fp = const_alpha ? ((int32_t)flat_a << 16)
                               : (int32_t)fast_llround((a_a * wa_s + b_a * wb_s + c_a * wc_s) * 65536.0);
        }
        double u = (double)a.u * wa_s + (double)b.u * wb_s + (double)c.u * wc_s;
        double v = (double)a.v * wa_s + (double)b.v * wb_s + (double)c.v * wc_s;
        double u1_w = u * (double)first_w, v1_h = v * (double)first_h;
        double u2_w = second ? u * (double)second_w : 0.0;
        double v2_h = second ? v * (double)second_h : 0.0;
        uint8_t *dspan = dst + ((size_t)y * (size_t)dst_w + (size_t)(x0 + dx0)) * 4u;

        if (can_fp && isfinite(u1_w) && isfinite(v1_h) && fabs(u1_w) < 1e8 && fabs(v1_h) < 1e8 &&
            (!second || (isfinite(u2_w) && isfinite(v2_h) && fabs(u2_w) < 1e8 && fabs(v2_h) < 1e8))) {
            int64_t u1_fp = fast_llround((u1_w - 0.5) * (double)FP_ONE);
            int64_t v1_fp = fast_llround((v1_h - 0.5) * (double)FP_ONE);
            int64_t u2_fp = second ? fast_llround((u2_w - 0.5) * (double)FP_ONE) : 0;
            int64_t v2_fp = second ? fast_llround((v2_h - 0.5) * (double)FP_ONE) : 0;
#if RASTER_USE_NEON
            if (span_len >= 8) {
                uint32_t chunk32[64];
                for (int base = 0; base < span_len; base += 64) {
                    int len = span_len - base;
                    if (len > 64) len = 64;
                    uint32_t any_alpha;
                    if (!second) {
                        any_alpha = neon_sample_1tex_chunk_fp24(
                            chunk32, len, tex1_32, first_w, last_w1, last_h1,
                            &u1_fp, &v1_fp, du1_fp, dv1_fp, allow_zero_skip);
                    } else {
                        any_alpha = neon_sample_2tex_chunk_fp24(
                            chunk32, len,
                            tex1_32, first_w, last_w1, last_h1, &u1_fp, &v1_fp, du1_fp, dv1_fp,
                            tex2_32, second_w, last_w2, last_h2, &u2_fp, &v2_fp, du2_fp, dv2_fp,
                            same_dims, allow_zero_skip);
                    }
                    if (allow_zero_skip && (any_alpha & 0xff000000u) == 0u) {
                        r_fp += (int32_t)((int64_t)len * dr_fp);
                        g_fp += (int32_t)((int64_t)len * dg_fp);
                        b_fp += (int32_t)((int64_t)len * db_fp);
                        a_fp += (int32_t)((int64_t)len * da_fp);
                        continue;
                    }
                    int32x4_t vr0 = vmlaq_n_s32(vdupq_n_s32(r_fp), v_tramp0, dr_fp);
                    int32x4_t vr1 = vmlaq_n_s32(vdupq_n_s32(r_fp), v_tramp1, dr_fp);
                    int32x4_t vg0 = vmlaq_n_s32(vdupq_n_s32(g_fp), v_tramp0, dg_fp);
                    int32x4_t vg1 = vmlaq_n_s32(vdupq_n_s32(g_fp), v_tramp1, dg_fp);
                    int32x4_t vb0 = vmlaq_n_s32(vdupq_n_s32(b_fp), v_tramp0, db_fp);
                    int32x4_t vb1 = vmlaq_n_s32(vdupq_n_s32(b_fp), v_tramp1, db_fp);
                    int32x4_t va0 = vmlaq_n_s32(vdupq_n_s32(a_fp), v_tramp0, da_fp);
                    int32x4_t va1 = vmlaq_n_s32(vdupq_n_s32(a_fp), v_tramp1, da_fp);
                    int k = 0;
                    for (; k + 8 <= len; k += 8) {
                        uint8x8x4_t t = vld4_u8((const uint8_t *)(chunk32 + k));
                        uint8x8_t vr = vqmovun_s16(vcombine_s16(vqrshrn_n_s32(vr0, 16), vqrshrn_n_s32(vr1, 16)));
                        uint8x8_t vg = vqmovun_s16(vcombine_s16(vqrshrn_n_s32(vg0, 16), vqrshrn_n_s32(vg1, 16)));
                        uint8x8_t vb = vqmovun_s16(vcombine_s16(vqrshrn_n_s32(vb0, 16), vqrshrn_n_s32(vb1, 16)));
                        uint8x8_t va = vqmovun_s16(vcombine_s16(vqrshrn_n_s32(va0, 16), vqrshrn_n_s32(va1, 16)));
                        vr0 = vaddq_s32(vr0, vdr8); vr1 = vaddq_s32(vr1, vdr8);
                        vg0 = vaddq_s32(vg0, vdg8); vg1 = vaddq_s32(vg1, vdg8);
                        vb0 = vaddq_s32(vb0, vdb8); vb1 = vaddq_s32(vb1, vdb8);
                        va0 = vaddq_s32(va0, vda8); va1 = vaddq_s32(va1, vda8);
                        t.val[0] = neon_div255_round_u16(vmull_u8(t.val[0], vr));
                        t.val[1] = neon_div255_round_u16(vmull_u8(t.val[1], vg));
                        t.val[2] = neon_div255_round_u16(vmull_u8(t.val[2], vb));
                        t.val[3] = neon_div255_round_u16(vmull_u8(t.val[3], va));
                        neon_store_poly_8(dspan + (size_t)(base + k) * 4u, t, blend);
                    }
                    r_fp += (int32_t)((int64_t)k * dr_fp);
                    g_fp += (int32_t)((int64_t)k * dg_fp);
                    b_fp += (int32_t)((int64_t)k * db_fp);
                    a_fp += (int32_t)((int64_t)k * da_fp);
                    for (; k < len; k++, r_fp += dr_fp, g_fp += dg_fp, b_fp += db_fp, a_fp += da_fp) {
                        uint32_t px = chunk32[k];
                        uint8_t pa = div255_round((px >> 24) * (uint32_t)fp16_to_u8(a_fp));
                        if (pa != 0u || !allow_zero_skip) {
                            uint8_t pr = div255_round((px & 0xffu) * (uint32_t)fp16_to_u8(r_fp));
                            uint8_t pg = div255_round(((px >> 8) & 0xffu) * (uint32_t)fp16_to_u8(g_fp));
                            uint8_t pb = div255_round(((px >> 16) & 0xffu) * (uint32_t)fp16_to_u8(b_fp));
                            poly_blend(dspan + (size_t)(base + k) * 4u, pr, pg, pb, pa, blend);
                        }
                    }
                }
                continue;
            }
#endif
            if (!second) {
                for (int k = 0; k < span_len; k++, u1_fp += du1_fp, v1_fp += dv1_fp, r_fp += dr_fp, g_fp += dg_fp, b_fp += db_fp, a_fp += da_fp) {
                    int xa, xb, wx, ya, yb, wy;
                    tap_from_fp24(u1_fp, last_w1, &xa, &xb, &wx);
                    tap_from_fp24(v1_fp, last_h1, &ya, &yb, &wy);
                    const uint32_t *ra = tex1_32 + (size_t)ya * (size_t)first_w;
                    const uint32_t *rb = tex1_32 + (size_t)yb * (size_t)first_w;
                    uint32_t px = sample_bilinear_u32(ra, rb, xa, xb, wx, wy, allow_zero_skip);
                    uint8_t pa = div255_round((px >> 24) * (uint32_t)fp16_to_u8(a_fp));
                    if (pa != 0u || !allow_zero_skip) {
                        uint8_t pr = div255_round((px & 0xffu) * (uint32_t)fp16_to_u8(r_fp));
                        uint8_t pg = div255_round(((px >> 8) & 0xffu) * (uint32_t)fp16_to_u8(g_fp));
                        uint8_t pb = div255_round(((px >> 16) & 0xffu) * (uint32_t)fp16_to_u8(b_fp));
                        poly_blend(dspan + (size_t)k * 4u, pr, pg, pb, pa, blend);
                    }
                }
            } else {
                for (int k = 0; k < span_len; k++, u1_fp += du1_fp, v1_fp += dv1_fp, u2_fp += du2_fp, v2_fp += dv2_fp, r_fp += dr_fp, g_fp += dg_fp, b_fp += db_fp, a_fp += da_fp) {
                    uint32_t px = poly_sample_two_tex_fp24(
                        tex1_32, first_w, last_w1, last_h1, u1_fp, v1_fp,
                        tex2_32, second_w, last_w2, last_h2, u2_fp, v2_fp,
                        same_dims, allow_zero_skip);
                    uint8_t pa = div255_round((px >> 24) * (uint32_t)fp16_to_u8(a_fp));
                    if (pa != 0u || !allow_zero_skip) {
                        uint8_t pr = div255_round((px & 0xffu) * (uint32_t)fp16_to_u8(r_fp));
                        uint8_t pg = div255_round(((px >> 8) & 0xffu) * (uint32_t)fp16_to_u8(g_fp));
                        uint8_t pb = div255_round(((px >> 16) & 0xffu) * (uint32_t)fp16_to_u8(b_fp));
                        poly_blend(dspan + (size_t)k * 4u, pr, pg, pb, pa, blend);
                    }
                }
            }
        } else {
            for (int k = 0; k < span_len; k++, u += g_du_dx, v += g_dv_dx, r_fp += dr_fp, g_fp += dg_fp, b_fp += db_fp, a_fp += da_fp) {
                uint32_t px;
                if (second) {
                    uint8_t r0, g0, b0, a0, sr, sg, sb, sa;
                    poly_sample_clamped(second, second_w, second_h, u, v, 1, &sr, &sg, &sb, &sa);
                    uint32_t px1 = (uint32_t)sr | ((uint32_t)sg << 8) | ((uint32_t)sb << 16) | ((uint32_t)sa << 24);
                    if (sa == 255u) {
                        px = px1;
                    } else {
                        poly_sample_clamped(first, first_w, first_h, u, v, sa == 0u ? allow_zero_skip : 0, &r0, &g0, &b0, &a0);
                        uint32_t px0 = (uint32_t)r0 | ((uint32_t)g0 << 8) | ((uint32_t)b0 << 16) | ((uint32_t)a0 << 24);
                        px = sa == 0u ? px0 : poly_combine_stage1_u32(px0, px1);
                    }
                } else {
                    uint8_t r0, g0, b0, a0;
                    poly_sample_clamped(first, first_w, first_h, u, v, allow_zero_skip, &r0, &g0, &b0, &a0);
                    px = (uint32_t)r0 | ((uint32_t)g0 << 8) | ((uint32_t)b0 << 16) | ((uint32_t)a0 << 24);
                }
                uint8_t pa = div255_round((px >> 24) * (uint32_t)fp16_to_u8(a_fp));
                if (pa != 0u || !allow_zero_skip) {
                    uint8_t pr = div255_round((px & 0xffu) * (uint32_t)fp16_to_u8(r_fp));
                    uint8_t pg = div255_round(((px >> 8) & 0xffu) * (uint32_t)fp16_to_u8(g_fp));
                    uint8_t pb = div255_round(((px >> 16) & 0xffu) * (uint32_t)fp16_to_u8(b_fp));
                    poly_blend(dspan + (size_t)k * 4u, pr, pg, pb, pa, blend);
                }
            }
        }
    }
}

// ---- Native 3D Leaf Lowering (matches Graphics.Scene3DLowering.cs:AppendLeafVertices) ----

static inline uint32_t leaf_unit_byte(float value)
{
    if (!(value > 0.0f)) return 0u;
    if (value >= 1.0f) return 255u;
    return (uint32_t)(value * 255.0f + 0.5f);
}

#define LEAF_STACK_VERTS 2048

int32_t switch_accel_lower_leaf(const SwitchLeafArgs *args)
{
    if (!args || !args->vertices || !args->indices || !args->materials ||
        !args->view_proj_m || !args->out_verts)
        return 0;
    int32_t v_count = args->vertex_count;
    int32_t tri_count = args->triangle_count;
    int32_t mat_count = args->material_count;
    int32_t light_count = args->light_count;
    int32_t out_cap = args->out_cap;
    if (v_count <= 0 || tri_count <= 0 || mat_count <= 0 || light_count < 0 || out_cap < 3)
        return 0;
    if (!(args->viewport_w > 0.0f) || !(args->viewport_h > 0.0f))
        return 0;
    if (light_count > 0 && !args->lights)
        return 0;
    if (mat_count > 1 && !args->tri_materials)
        return 0;
    if ((uint64_t)(uint32_t)v_count > (uint64_t)INT32_MAX / 24u)
        return 0;

    // Exact .NET Matrix4x4.CreateFromYawPitchRoll(rot_yaw, rot_pitch, rot_roll):
    // Quaternion.CreateFromYawPitchRoll + Matrix4x4.CreateFromQuaternion.
    float half_roll  = args->rot_roll  * 0.5f;
    float sr = sinf(half_roll),  cr = cosf(half_roll);
    float half_pitch = args->rot_pitch * 0.5f;
    float sp = sinf(half_pitch), cp = cosf(half_pitch);
    float half_yaw   = args->rot_yaw   * 0.5f;
    float sy = sinf(half_yaw),   cy = cosf(half_yaw);

    float qx = cy * sp * cr + sy * cp * sr;
    float qy = sy * cp * cr - cy * sp * sr;
    float qz = cy * cp * sr - sy * sp * cr;
    float qw = cy * cp * cr + sy * sp * sr;

    float xx = qx * qx, yy = qy * qy, zz = qz * qz;
    float xy = qx * qy, wz = qz * qw, xz = qz * qx;
    float wy = qy * qw, yz = qy * qz, wx = qx * qw;

    float r00 = 1.0f - 2.0f * (yy + zz), r01 = 2.0f * (xy + wz),        r02 = 2.0f * (xz - wy);
    float r10 = 2.0f * (xy - wz),        r11 = 1.0f - 2.0f * (zz + xx), r12 = 2.0f * (yz + wx);
    float r20 = 2.0f * (xz + wy),        r21 = 2.0f * (yz - wx),        r22 = 1.0f - 2.0f * (yy + xx);

    // world = CreateScale(scale) * rotation * CreateTranslation(pos_x, pos_y, pos_z)
    // clip_m = world * view_proj_m
    float scale = args->scale;
    float w00 = scale * r00, w01 = scale * r01, w02 = scale * r02;
    float w10 = scale * r10, w11 = scale * r11, w12 = scale * r12;
    float w20 = scale * r20, w21 = scale * r21, w22 = scale * r22;
    float tx = args->pos_x, ty = args->pos_y, tz = args->pos_z;
    const float *vp = args->view_proj_m;
    float cm[16];
    for (int c = 0; c < 4; c++) {
        cm[0  + c] = w00 * vp[0 + c] + w01 * vp[4 + c] + w02 * vp[8 + c];
        cm[4  + c] = w10 * vp[0 + c] + w11 * vp[4 + c] + w12 * vp[8 + c];
        cm[8  + c] = w20 * vp[0 + c] + w21 * vp[4 + c] + w22 * vp[8 + c];
        cm[12 + c] = tx  * vp[0 + c] + ty  * vp[4 + c] + tz  * vp[8 + c] + vp[12 + c];
    }

    float inv_scale = (scale != 0.0f) ? (1.0f / scale) : 0.0f;
    if (!isfinite(inv_scale))
        inv_scale = 0.0f;

    int single_mat = (mat_count == 1);
    float stack_sx[LEAF_STACK_VERTS];
    float stack_sy[LEAF_STACK_VERTS];
    uint8_t stack_ind[LEAF_STACK_VERTS];
    union {
        uint32_t argb[LEAF_STACK_VERTS];
        float light[LEAF_STACK_VERTS * 3];
    } stack_col;

    uint8_t *heap_buf = NULL;
    float *sx = stack_sx;
    float *sy_arr = stack_sy;
    uint8_t *in_depth = stack_ind;
    uint32_t *v_argb = stack_col.argb;
    float *lr = stack_col.light;
    float *lg = stack_col.light + LEAF_STACK_VERTS;
    float *lb = stack_col.light + LEAF_STACK_VERTS * 2;

    if (v_count > LEAF_STACK_VERTS) {
        size_t vc = (size_t)v_count;
        size_t bytes = single_mat ? (vc * 13u) : (vc * 21u);
        heap_buf = (uint8_t *)malloc(bytes);
        if (!heap_buf) return 0;
        sx = (float *)heap_buf;
        sy_arr = sx + vc;
        if (single_mat) {
            v_argb = (uint32_t *)(sy_arr + vc);
            in_depth = (uint8_t *)(v_argb + vc);
            lr = lg = lb = NULL;
        } else {
            lr = sy_arr + vc;
            lg = lr + vc;
            lb = lg + vc;
            in_depth = (uint8_t *)(lb + vc);
            v_argb = NULL;
        }
    }

    const float *lights = args->lights;
    const float *vertices = args->vertices;
    const float *mats = args->materials;

    float vp_w = args->viewport_w;
    float vp_h = args->viewport_h;
    float half_w = vp_w * 0.5f;
    float half_h = vp_h * 0.5f;
    float fade = args->fade;
    float amb_r = args->amb_r;
    float amb_g = args->amb_g;
    float amb_b = args->amb_b;

    uint32_t largb = args->leaf_color_argb;
    float tr = (float)((largb >> 16) & 0xffu) / 255.0f;
    float tg = (float)((largb >> 8) & 0xffu) / 255.0f;
    float tb = (float)(largb & 0xffu) / 255.0f;
    float ta = (float)(largb >> 24) / 255.0f;

    uint32_t single_alpha_hi = single_mat ? (leaf_unit_byte(mats[3] * fade * ta) << 24) : 0u;
    float sm_dr = single_mat ? mats[0] : 0.0f;
    float sm_dg = single_mat ? mats[1] : 0.0f;
    float sm_db = single_mat ? mats[2] : 0.0f;
    float sm_er = single_mat ? mats[4] : 0.0f;
    float sm_eg = single_mat ? mats[5] : 0.0f;
    float sm_eb = single_mat ? mats[6] : 0.0f;

    int32_t i = 0;
#if RASTER_USE_NEON && defined(__aarch64__)
    const float32x4_t vzero = vdupq_n_f32(0.0f);
    const float32x4_t vone = vdupq_n_f32(1.0f);
    const float32x4_t vhalf = vdupq_n_f32(0.5f);
    const float32x4_t v255f = vdupq_n_f32(255.0f);
    const float32x4_t v_half_w = vdupq_n_f32(half_w);
    const float32x4_t v_half_h = vdupq_n_f32(half_h);
    const float32x4_t v_inv_scale = vdupq_n_f32(inv_scale);
    const float32x4_t v_amb_r = vdupq_n_f32(amb_r);
    const float32x4_t v_amb_g = vdupq_n_f32(amb_g);
    const float32x4_t v_amb_b = vdupq_n_f32(amb_b);
    const float32x4_t cm00 = vdupq_n_f32(cm[0]),  cm01 = vdupq_n_f32(cm[1]),  cm02 = vdupq_n_f32(cm[2]),  cm03 = vdupq_n_f32(cm[3]);
    const float32x4_t cm10 = vdupq_n_f32(cm[4]),  cm11 = vdupq_n_f32(cm[5]),  cm12 = vdupq_n_f32(cm[6]),  cm13 = vdupq_n_f32(cm[7]);
    const float32x4_t cm20 = vdupq_n_f32(cm[8]),  cm21 = vdupq_n_f32(cm[9]),  cm22 = vdupq_n_f32(cm[10]), cm23 = vdupq_n_f32(cm[11]);
    const float32x4_t cm30 = vdupq_n_f32(cm[12]), cm31 = vdupq_n_f32(cm[13]), cm32 = vdupq_n_f32(cm[14]), cm33 = vdupq_n_f32(cm[15]);
    const float32x4_t rm00 = vdupq_n_f32(r00), rm01 = vdupq_n_f32(r01), rm02 = vdupq_n_f32(r02);
    const float32x4_t rm10 = vdupq_n_f32(r10), rm11 = vdupq_n_f32(r11), rm12 = vdupq_n_f32(r12);
    const float32x4_t rm20 = vdupq_n_f32(r20), rm21 = vdupq_n_f32(r21), rm22 = vdupq_n_f32(r22);
    const float32x4_t v_tr = vdupq_n_f32(tr), v_tg = vdupq_n_f32(tg), v_tb = vdupq_n_f32(tb);
    const float32x4_t v_dr = vdupq_n_f32(sm_dr), v_dg = vdupq_n_f32(sm_dg), v_db = vdupq_n_f32(sm_db);
    const float32x4_t v_er = vdupq_n_f32(sm_er), v_eg = vdupq_n_f32(sm_eg), v_eb = vdupq_n_f32(sm_eb);
    const uint32x4_t v_alpha_hi = vdupq_n_u32(single_alpha_hi);

    for (; i + 4 <= v_count; i += 4) {
        const float *v0 = vertices + (size_t)i * 6u;
        const float *v1 = v0 + 6;
        const float *v2 = v0 + 12;
        const float *v3 = v0 + 18;
        float px_a[4] = { v0[0], v1[0], v2[0], v3[0] };
        float py_a[4] = { v0[1], v1[1], v2[1], v3[1] };
        float pz_a[4] = { v0[2], v1[2], v2[2], v3[2] };
        float32x4_t px = vld1q_f32(px_a);
        float32x4_t py = vld1q_f32(py_a);
        float32x4_t pz = vld1q_f32(pz_a);

        float32x4_t cx = vaddq_f32(vfmaq_f32(vfmaq_f32(vmulq_f32(px, cm00), py, cm10), pz, cm20), cm30);
        float32x4_t cy_c = vaddq_f32(vfmaq_f32(vfmaq_f32(vmulq_f32(px, cm01), py, cm11), pz, cm21), cm31);
        float32x4_t cz = vaddq_f32(vfmaq_f32(vfmaq_f32(vmulq_f32(px, cm02), py, cm12), pz, cm22), cm32);
        float32x4_t cw = vaddq_f32(vfmaq_f32(vfmaq_f32(vmulq_f32(px, cm03), py, cm13), pz, cm23), cm33);

        uint32x4_t in_mask = vandq_u32(vcgtq_f32(cw, vzero),
                                       vandq_u32(vcgeq_f32(cz, vzero), vcleq_f32(cz, cw)));
        uint32_t mask_bits[4];
        vst1q_u32(mask_bits, in_mask);
        in_depth[i + 0] = (uint8_t)(mask_bits[0] & 1u);
        in_depth[i + 1] = (uint8_t)(mask_bits[1] & 1u);
        in_depth[i + 2] = (uint8_t)(mask_bits[2] & 1u);
        in_depth[i + 3] = (uint8_t)(mask_bits[3] & 1u);
        if ((mask_bits[0] | mask_bits[1] | mask_bits[2] | mask_bits[3]) == 0u)
            continue;

        float32x4_t safe_cw = vbslq_f32(in_mask, cw, vone);
        float32x4_t inv_w = vdivq_f32(vone, safe_cw);
        vst1q_f32(sx + i, vfmaq_f32(vhalf, vaddq_f32(vone, vmulq_f32(cx, inv_w)), v_half_w));
        vst1q_f32(sy_arr + i, vfmaq_f32(vhalf, vsubq_f32(vone, vmulq_f32(cy_c, inv_w)), v_half_h));

        float nx_a[4] = { v0[3], v1[3], v2[3], v3[3] };
        float ny_a[4] = { v0[4], v1[4], v2[4], v3[4] };
        float nz_a[4] = { v0[5], v1[5], v2[5], v3[5] };
        float32x4_t nx = vld1q_f32(nx_a);
        float32x4_t ny = vld1q_f32(ny_a);
        float32x4_t nz = vld1q_f32(nz_a);
        float32x4_t tnx = vmulq_f32(vfmaq_f32(vfmaq_f32(vmulq_f32(nx, rm00), ny, rm10), nz, rm20), v_inv_scale);
        float32x4_t tny = vmulq_f32(vfmaq_f32(vfmaq_f32(vmulq_f32(nx, rm01), ny, rm11), nz, rm21), v_inv_scale);
        float32x4_t tnz = vmulq_f32(vfmaq_f32(vfmaq_f32(vmulq_f32(nx, rm02), ny, rm12), nz, rm22), v_inv_scale);

        float32x4_t lrv = v_amb_r, lgv = v_amb_g, lbv = v_amb_b;
        for (int32_t l = 0; l < light_count; l++) {
            const float *lp = lights + (size_t)l * 6u;
            float32x4_t lit = vfmaq_f32(vfmaq_f32(vmulq_f32(tnx, vdupq_n_f32(lp[0])),
                                                  tny, vdupq_n_f32(lp[1])),
                                        tnz, vdupq_n_f32(lp[2]));
            lit = vmaxnmq_f32(lit, vzero);
            lrv = vfmaq_f32(lrv, vdupq_n_f32(lp[3]), lit);
            lgv = vfmaq_f32(lgv, vdupq_n_f32(lp[4]), lit);
            lbv = vfmaq_f32(lbv, vdupq_n_f32(lp[5]), lit);
        }
        if (single_mat) {
            float32x4_t cr_c = vmulq_f32(vfmaq_f32(v_er, v_dr, lrv), v_tr);
            float32x4_t cg_c = vmulq_f32(vfmaq_f32(v_eg, v_dg, lgv), v_tg);
            float32x4_t cb_c = vmulq_f32(vfmaq_f32(v_eb, v_db, lbv), v_tb);
            cr_c = vminnmq_f32(vmaxnmq_f32(cr_c, vzero), vone);
            cg_c = vminnmq_f32(vmaxnmq_f32(cg_c, vzero), vone);
            cb_c = vminnmq_f32(vmaxnmq_f32(cb_c, vzero), vone);
            uint32x4_t ur = vcvtq_u32_f32(vfmaq_f32(vhalf, cr_c, v255f));
            uint32x4_t ug = vcvtq_u32_f32(vfmaq_f32(vhalf, cg_c, v255f));
            uint32x4_t ub = vcvtq_u32_f32(vfmaq_f32(vhalf, cb_c, v255f));
            uint32x4_t packed = vorrq_u32(v_alpha_hi,
                                vorrq_u32(vshlq_n_u32(ur, 16),
                                vorrq_u32(vshlq_n_u32(ug, 8), ub)));
            vst1q_u32(v_argb + i, packed);
        } else {
            vst1q_f32(lr + i, lrv);
            vst1q_f32(lg + i, lgv);
            vst1q_f32(lb + i, lbv);
        }
    }
#endif
    for (; i < v_count; i++) {
        const float *vp_v = vertices + (size_t)i * 6u;
        float px = vp_v[0], py = vp_v[1], pz = vp_v[2];
        float cx = px * cm[0] + py * cm[4] + pz * cm[8]  + cm[12];
        float cy_c = px * cm[1] + py * cm[5] + pz * cm[9]  + cm[13];
        float cz = px * cm[2] + py * cm[6] + pz * cm[10] + cm[14];
        float cw = px * cm[3] + py * cm[7] + pz * cm[11] + cm[15];
        uint8_t ind = (cw > 0.0f && cz >= 0.0f && cz <= cw) ? 1u : 0u;
        in_depth[i] = ind;
        if (!ind) continue;

        float inv_w = 1.0f / cw;
        sx[i] = (1.0f + cx * inv_w) * half_w + 0.5f;
        sy_arr[i] = (1.0f - cy_c * inv_w) * half_h + 0.5f;

        float nx = vp_v[3], ny = vp_v[4], nz = vp_v[5];
        float tnx = (nx * r00 + ny * r10 + nz * r20) * inv_scale;
        float tny = (nx * r01 + ny * r11 + nz * r21) * inv_scale;
        float tnz = (nx * r02 + ny * r12 + nz * r22) * inv_scale;

        float lrv = amb_r, lgv = amb_g, lbv = amb_b;
        for (int32_t l = 0; l < light_count; l++) {
            const float *lp = lights + (size_t)l * 6u;
            float lit = tnx * lp[0] + tny * lp[1] + tnz * lp[2];
            if (lit > 0.0f) {
                lrv += lp[3] * lit;
                lgv += lp[4] * lit;
                lbv += lp[5] * lit;
            }
        }
        if (single_mat) {
            float cr_c = (sm_er + sm_dr * lrv) * tr;
            float cg_c = (sm_eg + sm_dg * lgv) * tg;
            float cb_c = (sm_eb + sm_db * lbv) * tb;
            v_argb[i] = single_alpha_hi
                      | (leaf_unit_byte(cr_c) << 16)
                      | (leaf_unit_byte(cg_c) << 8)
                      |  leaf_unit_byte(cb_c);
        } else {
            lr[i] = lrv;
            lg[i] = lgv;
            lb[i] = lbv;
        }
    }

    int32_t emitted = 0;
    const int32_t *indices = args->indices;
    const int32_t *tri_mats = args->tri_materials;
    SwitchPolygonVertex *out = args->out_verts;
    if (single_mat) {
        for (int32_t tri = 0; tri < tri_count; tri++) {
            int32_t i0 = indices[(size_t)tri * 3u + 0u];
            int32_t i1 = indices[(size_t)tri * 3u + 1u];
            int32_t i2 = indices[(size_t)tri * 3u + 2u];
            if ((uint32_t)i0 >= (uint32_t)v_count ||
                (uint32_t)i1 >= (uint32_t)v_count ||
                (uint32_t)i2 >= (uint32_t)v_count)
                continue;
            if (!in_depth[i0] || !in_depth[i1] || !in_depth[i2])
                continue;
            float x0 = sx[i0], y0 = sy_arr[i0];
            float x1 = sx[i1], y1 = sy_arr[i1];
            float x2 = sx[i2], y2 = sy_arr[i2];
            if ((x1 - x0) * (y2 - y0) - (y1 - y0) * (x2 - x0) <= 0.0f)
                continue;
            // Screen-bounds + zero-coverage subpixel triangle culling (matches pixel centers x+0.5, y+0.5).
            float min_x = x0 < x1 ? (x0 < x2 ? x0 : x2) : (x1 < x2 ? x1 : x2);
            float max_x = x0 > x1 ? (x0 > x2 ? x0 : x2) : (x1 > x2 ? x1 : x2);
            if (max_x < 0.0f || min_x >= vp_w)
                continue;
            float min_y = y0 < y1 ? (y0 < y2 ? y0 : y2) : (y1 < y2 ? y1 : y2);
            float max_y = y0 > y1 ? (y0 > y2 ? y0 : y2) : (y1 > y2 ? y1 : y2);
            if (max_y < 0.0f || min_y >= vp_h)
                continue;
            if (ceilf(min_x - 0.5f) > floorf(max_x - 0.5f) ||
                ceilf(min_y - 0.5f) > floorf(max_y - 0.5f))
                continue;
            if (tri_mats && tri_mats[tri] != 0)
                continue;
            if (emitted > out_cap - 3)
                break;
            out[emitted + 0] = (SwitchPolygonVertex){ x0, y0, v_argb[i0], 0.0f, 0.0f };
            out[emitted + 1] = (SwitchPolygonVertex){ x1, y1, v_argb[i1], 0.0f, 0.0f };
            out[emitted + 2] = (SwitchPolygonVertex){ x2, y2, v_argb[i2], 0.0f, 0.0f };
            emitted += 3;
        }
    } else {
        int32_t last_mat = -1;
        uint32_t mat_a_hi = 0u;
        float m_dr = 0.0f, m_dg = 0.0f, m_db = 0.0f;
        float m_er = 0.0f, m_eg = 0.0f, m_eb = 0.0f;
        for (int32_t tri = 0; tri < tri_count; tri++) {
            int32_t i0 = indices[(size_t)tri * 3u + 0u];
            int32_t i1 = indices[(size_t)tri * 3u + 1u];
            int32_t i2 = indices[(size_t)tri * 3u + 2u];
            if ((uint32_t)i0 >= (uint32_t)v_count ||
                (uint32_t)i1 >= (uint32_t)v_count ||
                (uint32_t)i2 >= (uint32_t)v_count)
                continue;
            if (!in_depth[i0] || !in_depth[i1] || !in_depth[i2])
                continue;
            float x0 = sx[i0], y0 = sy_arr[i0];
            float x1 = sx[i1], y1 = sy_arr[i1];
            float x2 = sx[i2], y2 = sy_arr[i2];
            if ((x1 - x0) * (y2 - y0) - (y1 - y0) * (x2 - x0) <= 0.0f)
                continue;
            float min_x = x0 < x1 ? (x0 < x2 ? x0 : x2) : (x1 < x2 ? x1 : x2);
            float max_x = x0 > x1 ? (x0 > x2 ? x0 : x2) : (x1 > x2 ? x1 : x2);
            if (max_x < 0.0f || min_x >= vp_w)
                continue;
            float min_y = y0 < y1 ? (y0 < y2 ? y0 : y2) : (y1 < y2 ? y1 : y2);
            float max_y = y0 > y1 ? (y0 > y2 ? y0 : y2) : (y1 > y2 ? y1 : y2);
            if (max_y < 0.0f || min_y >= vp_h)
                continue;
            if (ceilf(min_x - 0.5f) > floorf(max_x - 0.5f) ||
                ceilf(min_y - 0.5f) > floorf(max_y - 0.5f))
                continue;
            int32_t mat_idx = tri_mats[tri];
            if ((uint32_t)mat_idx >= (uint32_t)mat_count)
                continue;
            if (emitted > out_cap - 3)
                break;
            if (mat_idx != last_mat) {
                const float *m = mats + (size_t)mat_idx * 7u;
                m_dr = m[0]; m_dg = m[1]; m_db = m[2];
                mat_a_hi = leaf_unit_byte(m[3] * fade * ta) << 24;
                m_er = m[4]; m_eg = m[5]; m_eb = m[6];
                last_mat = mat_idx;
            }
            uint32_t c0 = mat_a_hi | (leaf_unit_byte((m_er + m_dr * lr[i0]) * tr) << 16)
                                   | (leaf_unit_byte((m_eg + m_dg * lg[i0]) * tg) << 8)
                                   |  leaf_unit_byte((m_eb + m_db * lb[i0]) * tb);
            uint32_t c1 = mat_a_hi | (leaf_unit_byte((m_er + m_dr * lr[i1]) * tr) << 16)
                                   | (leaf_unit_byte((m_eg + m_dg * lg[i1]) * tg) << 8)
                                   |  leaf_unit_byte((m_eb + m_db * lb[i1]) * tb);
            uint32_t c2 = mat_a_hi | (leaf_unit_byte((m_er + m_dr * lr[i2]) * tr) << 16)
                                   | (leaf_unit_byte((m_eg + m_dg * lg[i2]) * tg) << 8)
                                   |  leaf_unit_byte((m_eb + m_db * lb[i2]) * tb);
            out[emitted + 0] = (SwitchPolygonVertex){ x0, y0, c0, 0.0f, 0.0f };
            out[emitted + 1] = (SwitchPolygonVertex){ x1, y1, c1, 0.0f, 0.0f };
            out[emitted + 2] = (SwitchPolygonVertex){ x2, y2, c2, 0.0f, 0.0f };
            emitted += 3;
        }
    }

    free(heap_buf);
    return emitted;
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

    // Reuse thread-local flat-color channel LUTs across consecutive polygon draws (e.g. 120 road polygons/frame).
    static _Thread_local PolyFlatLuts tls_poly_flat_luts;

    for (int i = 0; i + 2 < args->vertex_count; i += 3) {
        draw_triangle(args->dst, args->dst_w, args->dst_h,
                      args->vertices[i], args->vertices[i + 1], args->vertices[i + 2],
                      args->blend, alpha_scale,
                      first, first_w, first_h,
                      second, second_w, second_h,
                      &tls_poly_flat_luts);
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
#if RASTER_USE_NEON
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
#if RASTER_USE_NEON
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

// ---- Direct Framebuffer Present (Separable NEON Catmull-Rom) & Lightweight 5x7 Bitmap FPS HUD ----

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

// Catmull-Rom bicubic (B=0, C=0.5) 4-tap entry (16 bytes).
typedef struct {
    uint16_t x0, x1, x2, x3;
    int16_t  w[4];
} CatmullTap;

typedef struct {
    uint16_t y0, y1, y2, y3;
    int16_t  w[4];
} CatmullVTap;

// Pre-replicated 2-pixel unsigned weight bundle for contiguous horizontal NEON pass.
typedef struct {
    uint16_t x0a, x0b;
    uint8_t  nw0[8];
    uint8_t  w1[8];
    uint8_t  w2[8];
    uint8_t  nw3[8];
} CatmullPair;

static inline int clamp_i(int v, int lo, int hi)
{
    return v < lo ? lo : (v > hi ? hi : v);
}

static inline void catmull_rom_weights_128(double t, int16_t w[4])
{
    double t2 = t * t;
    double t3 = t2 * t;
    double f0 = -0.5 * t + t2 - 0.5 * t3;
    double f1 =  1.0 - 2.5 * t2 + 1.5 * t3;
    double f2 =  0.5 * t + 2.0 * t2 - 1.5 * t3;
    double f3 = -0.5 * t2 + 0.5 * t3;
    int w0 = (int)fast_llround(f0 * 128.0);
    int w1 = (int)fast_llround(f1 * 128.0);
    int w2 = (int)fast_llround(f2 * 128.0);
    int w3 = (int)fast_llround(f3 * 128.0);
    int err = 128 - (w0 + w1 + w2 + w3);
    if (w1 >= w2) w1 += err;
    else          w2 += err;
    w[0] = (int16_t)w0;
    w[1] = (int16_t)w1;
    w[2] = (int16_t)w2;
    w[3] = (int16_t)w3;
}

static void build_catmull_h_taps(
    CatmullTap *taps, CatmullPair *pairs, int src_w, int vp_w, int vp_x, int dst_x0, int span_w,
    int *out_contig_start, int *out_contig_end)
{
    int last = src_w - 1;
    int c_start = span_w, c_end = 0;
    int prev_contig = 0;
    double scale = (double)src_w / (double)vp_w;
    for (int i = 0; i < span_w; i++) {
        double pos = ((double)(dst_x0 + i - vp_x) + 0.5) * scale - 0.5;
        double fl = floor(pos);
        int base = (int)fl;
        double t = pos - fl;
        int x0 = clamp_i(base - 1, 0, last);
        int x1 = clamp_i(base,     0, last);
        int x2 = clamp_i(base + 1, 0, last);
        int x3 = clamp_i(base + 2, 0, last);
        taps[i].x0 = (uint16_t)x0;
        taps[i].x1 = (uint16_t)x1;
        taps[i].x2 = (uint16_t)x2;
        taps[i].x3 = (uint16_t)x3;
        catmull_rom_weights_128(t, taps[i].w);
        int is_contig = (x0 + 3 <= last && x1 == x0 + 1 && x2 == x0 + 2 && x3 == x0 + 3);
        if (is_contig) {
            if (!prev_contig && c_start == span_w)
                c_start = i;
            if (c_start < span_w)
                c_end = i + 1;
        }
        prev_contig = is_contig;
    }
    if (c_start > c_end) {
        c_start = 0;
        c_end = 0;
    }
    if (pairs) {
        int p = 0;
        for (int i = c_start; i + 2 <= c_end; i += 2, p++) {
            const CatmullTap *ta = &taps[i];
            const CatmullTap *tb = &taps[i + 1];
            pairs[p].x0a = ta->x0;
            pairs[p].x0b = tb->x0;
            uint8_t a_nw0 = (uint8_t)(-ta->w[0]), b_nw0 = (uint8_t)(-tb->w[0]);
            uint8_t a_w1  = (uint8_t)(ta->w[1]),  b_w1  = (uint8_t)(tb->w[1]);
            uint8_t a_w2  = (uint8_t)(ta->w[2]),  b_w2  = (uint8_t)(tb->w[2]);
            uint8_t a_nw3 = (uint8_t)(-ta->w[3]), b_nw3 = (uint8_t)(-tb->w[3]);
            for (int c = 0; c < 4; c++) {
                pairs[p].nw0[c] = a_nw0; pairs[p].nw0[c + 4] = b_nw0;
                pairs[p].w1[c]  = a_w1;  pairs[p].w1[c + 4]  = b_w1;
                pairs[p].w2[c]  = a_w2;  pairs[p].w2[c + 4]  = b_w2;
                pairs[p].nw3[c] = a_nw3; pairs[p].nw3[c + 4] = b_nw3;
            }
        }
    }
    *out_contig_start = c_start;
    *out_contig_end = c_end;
}

static inline uint8_t catmull_eval_scalar_ch(uint8_t p0, uint8_t p1, uint8_t p2, uint8_t p3, const int16_t w[4])
{
    int32_t s = (int32_t)p0 * w[0] + (int32_t)p1 * w[1] + (int32_t)p2 * w[2] + (int32_t)p3 * w[3] + 64;
    if (s <= 0) return 0u;
    int32_t v = s >> 7;
    return (uint8_t)(v > 255 ? 255 : v);
}

static inline void catmull_resample_h_pixel(uint8_t *out, const uint32_t *src_row, const CatmullTap *t)
{
    const uint8_t *p0 = (const uint8_t *)(src_row + t->x0);
    const uint8_t *p1 = (const uint8_t *)(src_row + t->x1);
    const uint8_t *p2 = (const uint8_t *)(src_row + t->x2);
    const uint8_t *p3 = (const uint8_t *)(src_row + t->x3);
    out[0] = catmull_eval_scalar_ch(p0[0], p1[0], p2[0], p3[0], t->w);
    out[1] = catmull_eval_scalar_ch(p0[1], p1[1], p2[1], p3[1], t->w);
    out[2] = catmull_eval_scalar_ch(p0[2], p1[2], p2[2], p3[2], t->w);
    out[3] = 255u;
}

static void catmull_resample_row_h(
    uint8_t *restrict dst_row, const uint32_t *restrict src_row,
    const CatmullTap *restrict taps, const CatmullPair *restrict pairs,
    int span_w, int contig_start, int contig_end)
{
    int i = 0;
    for (; i < contig_start; i++)
        catmull_resample_h_pixel(dst_row + (size_t)i * 4u, src_row, &taps[i]);

#if RASTER_USE_NEON
    // Catmull-Rom always has w1,w2 >= 0 and w0,w3 <= 0, so unsigned vmull/vmlal + vqsubq_u16 + vqrshrn_n_u16
    // never overflows uint16 (max pos = 255*144 = 36720) and is bit-for-bit identical to int32 scalar!
    if (pairs) {
        const uint32x4_t valpha4 = vdupq_n_u32(0xff000000u);
        const uint32x2_t valpha2 = vdup_n_u32(0xff000000u);
        int p = 0;
        for (; i + 4 <= contig_end; i += 4, p += 2) {
            const CatmullPair *pr0 = &pairs[p];
            const CatmullPair *pr1 = &pairs[p + 1];
            uint32x4_t ra0 = vld1q_u32(src_row + pr0->x0a);
            uint32x4_t rb0 = vld1q_u32(src_row + pr0->x0b);
            uint32x4_t ra1 = vld1q_u32(src_row + pr1->x0a);
            uint32x4_t rb1 = vld1q_u32(src_row + pr1->x0b);

            uint8x8_t p0_0 = vreinterpret_u8_u32(vzip1_u32(vget_low_u32(ra0), vget_low_u32(rb0)));
            uint8x8_t p1_0 = vreinterpret_u8_u32(vzip2_u32(vget_low_u32(ra0), vget_low_u32(rb0)));
            uint8x8_t p2_0 = vreinterpret_u8_u32(vzip1_u32(vget_high_u32(ra0), vget_high_u32(rb0)));
            uint8x8_t p3_0 = vreinterpret_u8_u32(vzip2_u32(vget_high_u32(ra0), vget_high_u32(rb0)));
            uint16x8_t pos0 = vmlal_u8(vmull_u8(p1_0, vld1_u8(pr0->w1)), p2_0, vld1_u8(pr0->w2));
            uint16x8_t neg0 = vmlal_u8(vmull_u8(p0_0, vld1_u8(pr0->nw0)), p3_0, vld1_u8(pr0->nw3));
            uint8x8_t out_lo = vqrshrn_n_u16(vqsubq_u16(pos0, neg0), 7);

            uint8x8_t p0_1 = vreinterpret_u8_u32(vzip1_u32(vget_low_u32(ra1), vget_low_u32(rb1)));
            uint8x8_t p1_1 = vreinterpret_u8_u32(vzip2_u32(vget_low_u32(ra1), vget_low_u32(rb1)));
            uint8x8_t p2_1 = vreinterpret_u8_u32(vzip1_u32(vget_high_u32(ra1), vget_high_u32(rb1)));
            uint8x8_t p3_1 = vreinterpret_u8_u32(vzip2_u32(vget_high_u32(ra1), vget_high_u32(rb1)));
            uint16x8_t pos1 = vmlal_u8(vmull_u8(p1_1, vld1_u8(pr1->w1)), p2_1, vld1_u8(pr1->w2));
            uint16x8_t neg1 = vmlal_u8(vmull_u8(p0_1, vld1_u8(pr1->nw0)), p3_1, vld1_u8(pr1->nw3));
            uint8x8_t out_hi = vqrshrn_n_u16(vqsubq_u16(pos1, neg1), 7);

            uint8x16_t out = vcombine_u8(out_lo, out_hi);
            out = vreinterpretq_u8_u32(vorrq_u32(vreinterpretq_u32_u8(out), valpha4));
            vst1q_u8(dst_row + (size_t)i * 4u, out);
        }
        for (; i + 2 <= contig_end; i += 2, p++) {
            const CatmullPair *pr = &pairs[p];
            uint32x4_t ra = vld1q_u32(src_row + pr->x0a);
            uint32x4_t rb = vld1q_u32(src_row + pr->x0b);
            uint8x8_t p0 = vreinterpret_u8_u32(vzip1_u32(vget_low_u32(ra), vget_low_u32(rb)));
            uint8x8_t p1 = vreinterpret_u8_u32(vzip2_u32(vget_low_u32(ra), vget_low_u32(rb)));
            uint8x8_t p2 = vreinterpret_u8_u32(vzip1_u32(vget_high_u32(ra), vget_high_u32(rb)));
            uint8x8_t p3 = vreinterpret_u8_u32(vzip2_u32(vget_high_u32(ra), vget_high_u32(rb)));
            uint16x8_t pos = vmlal_u8(vmull_u8(p1, vld1_u8(pr->w1)), p2, vld1_u8(pr->w2));
            uint16x8_t neg = vmlal_u8(vmull_u8(p0, vld1_u8(pr->nw0)), p3, vld1_u8(pr->nw3));
            uint8x8_t out = vqrshrn_n_u16(vqsubq_u16(pos, neg), 7);
            out = vreinterpret_u8_u32(vorr_u32(vreinterpret_u32_u8(out), valpha2));
            vst1_u8(dst_row + (size_t)i * 4u, out);
        }
    }
#else
    (void)pairs;
    (void)contig_end;
#endif
    for (; i < span_w; i++)
        catmull_resample_h_pixel(dst_row + (size_t)i * 4u, src_row, &taps[i]);
}

static void catmull_blend_row_v(
    uint8_t *restrict dst_span,
    const uint8_t *restrict r0, const uint8_t *restrict r1,
    const uint8_t *restrict r2, const uint8_t *restrict r3,
    int span_w, const int16_t wy[4], int rows_opaque)
{
    if (wy[1] == 128 && wy[0] == 0 && wy[2] == 0 && wy[3] == 0) {
        if (rows_opaque) {
            memcpy(dst_span, r1, (size_t)span_w * 4u);
            return;
        }
        int i = 0;
        const uint32_t *s32 = (const uint32_t *)r1;
        uint32_t *d32 = (uint32_t *)dst_span;
#if RASTER_USE_NEON
        uint32x4_t valpha = vdupq_n_u32(0xff000000u);
        for (; i + 4 <= span_w; i += 4)
            vst1q_u32(d32 + i, vorrq_u32(vld1q_u32(s32 + i), valpha));
#endif
        for (; i < span_w; i++)
            d32[i] = s32[i] | 0xff000000u;
        return;
    }

    int i = 0;
#if RASTER_USE_NEON
    const uint8x8_t v_nw0 = vdup_n_u8((uint8_t)(-wy[0]));
    const uint8x8_t v_w1  = vdup_n_u8((uint8_t)(wy[1]));
    const uint8x8_t v_w2  = vdup_n_u8((uint8_t)(wy[2]));
    const uint8x8_t v_nw3 = vdup_n_u8((uint8_t)(-wy[3]));
    const uint32x4_t valpha = vdupq_n_u32(0xff000000u);
    for (; i + 4 <= span_w; i += 4) {
        size_t off = (size_t)i * 4u;
        uint8x16_t p0 = vld1q_u8(r0 + off);
        uint8x16_t p1 = vld1q_u8(r1 + off);
        uint8x16_t p2 = vld1q_u8(r2 + off);
        uint8x16_t p3 = vld1q_u8(r3 + off);

        uint16x8_t pos_lo = vmlal_u8(vmull_u8(vget_low_u8(p1), v_w1), vget_low_u8(p2), v_w2);
        uint16x8_t pos_hi = vmlal_u8(vmull_u8(vget_high_u8(p1), v_w1), vget_high_u8(p2), v_w2);
        uint16x8_t neg_lo = vmlal_u8(vmull_u8(vget_low_u8(p0), v_nw0), vget_low_u8(p3), v_nw3);
        uint16x8_t neg_hi = vmlal_u8(vmull_u8(vget_high_u8(p0), v_nw0), vget_high_u8(p3), v_nw3);

        uint8x8_t out_lo = vqrshrn_n_u16(vqsubq_u16(pos_lo, neg_lo), 7);
        uint8x8_t out_hi = vqrshrn_n_u16(vqsubq_u16(pos_hi, neg_hi), 7);
        uint8x16_t out = vcombine_u8(out_lo, out_hi);
        out = vreinterpretq_u8_u32(vorrq_u32(vreinterpretq_u32_u8(out), valpha));
        vst1q_u8(dst_span + off, out);
    }
#endif
    for (; i < span_w; i++) {
        size_t off = (size_t)i * 4u;
        dst_span[off + 0] = catmull_eval_scalar_ch(r0[off + 0], r1[off + 0], r2[off + 0], r3[off + 0], wy);
        dst_span[off + 1] = catmull_eval_scalar_ch(r0[off + 1], r1[off + 1], r2[off + 1], r3[off + 1], wy);
        dst_span[off + 2] = catmull_eval_scalar_ch(r0[off + 2], r1[off + 2], r2[off + 2], r3[off + 2], wy);
        dst_span[off + 3] = 255u;
    }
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

    // 1:1 full-screen native fast path: single memcpy per row (or whole frame if contiguous).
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
        size_t left_pad_bytes = (size_t)dst_x0 * 4u;
        size_t right_pad_bytes = (size_t)(fb_w - dst_x1) * 4u;
        size_t span_bytes = (size_t)span_w * 4u;

        // Generalized 1:1 fast path (centered/letterboxed/cropped exact pixel copy).
        if (src_w == vp_w && src_h == vp_h) {
            int sx0 = dst_x0 - vp_x;
            for (int y = dst_y0; y < dst_y1; y++) {
                uint8_t *dst_line = fb_pixels + (size_t)y * (size_t)fb_stride;
                if (clear_bars) {
                    if (left_pad_bytes > 0)
                        memset(dst_line, 0, left_pad_bytes);
                    if (right_pad_bytes > 0)
                        memset(dst_line + (size_t)dst_x1 * 4u, 0, right_pad_bytes);
                }
                int sy = y - vp_y;
                memcpy(dst_line + left_pad_bytes,
                       src_pixels + ((size_t)sy * (size_t)src_w + (size_t)sx0) * 4u,
                       span_bytes);
            }
        } else {
            // Separable 2-pass NEON Catmull-Rom Bicubic (B=0, C=0.5) scaler with 4-row ring buffer.
            static int s_cached_src_w = 0, s_cached_vp_x = 0, s_cached_vp_w = 0;
            static int s_cached_x0 = 0, s_cached_span = 0;
            static int s_cached_cstart = 0, s_cached_cend = 0;
            static CatmullTap s_h_taps[1920];
            static CatmullPair s_h_pairs[960];
            static uint8_t s_ring_buf[4 * 1920 * 4];

            int horiz_copy = (src_w == vp_w);
            CatmullTap *h_taps = NULL;
            CatmullTap *heap_taps = NULL;
            CatmullPair *h_pairs = NULL;
            CatmullPair *heap_pairs = NULL;
            uint8_t *ring_buf = NULL;
            uint8_t *heap_ring = NULL;
            int contig_start = 0, contig_end = 0;

            if (!horiz_copy) {
                if (span_w > 1920) {
                    heap_taps = (CatmullTap *)malloc((size_t)span_w * sizeof(CatmullTap));
                    heap_pairs = (CatmullPair *)malloc((size_t)(span_w / 2 + 1) * sizeof(CatmullPair));
                    heap_ring = (uint8_t *)malloc((size_t)span_w * 16u);
                    if (!heap_taps || !heap_pairs || !heap_ring) {
                        free(heap_taps);
                        free(heap_pairs);
                        free(heap_ring);
                        return;
                    }
                    h_taps = heap_taps;
                    h_pairs = heap_pairs;
                    ring_buf = heap_ring;
                    build_catmull_h_taps(h_taps, h_pairs, src_w, vp_w, vp_x, dst_x0, span_w, &contig_start, &contig_end);
                } else {
                    h_taps = s_h_taps;
                    h_pairs = s_h_pairs;
                    ring_buf = s_ring_buf;
                    if (s_cached_src_w != src_w || s_cached_vp_x != vp_x || s_cached_vp_w != vp_w ||
                        s_cached_x0 != dst_x0 || s_cached_span != span_w) {
                        build_catmull_h_taps(h_taps, h_pairs, src_w, vp_w, vp_x, dst_x0, span_w, &s_cached_cstart, &s_cached_cend);
                        s_cached_src_w = src_w;
                        s_cached_vp_x = vp_x;
                        s_cached_vp_w = vp_w;
                        s_cached_x0 = dst_x0;
                        s_cached_span = span_w;
                    }
                    contig_start = s_cached_cstart;
                    contig_end = s_cached_cend;
                }
            }

            static int s_v_src_h = 0, s_v_vp_y = 0, s_v_vp_h = 0, s_v_y0 = 0, s_v_y1 = 0;
            static CatmullVTap s_v_taps[1080];

            int span_h = dst_y1 - dst_y0;
            CatmullVTap *v_taps = NULL;
            CatmullVTap *heap_v_taps = NULL;
            int last_y = src_h - 1;
            double scale_y = (double)src_h / (double)vp_h;
            if (span_h > 1080) {
                heap_v_taps = (CatmullVTap *)malloc((size_t)span_h * sizeof(CatmullVTap));
                if (!heap_v_taps) {
                    free(heap_taps);
                    free(heap_pairs);
                    free(heap_ring);
                    return;
                }
                v_taps = heap_v_taps;
                for (int r = 0; r < span_h; r++) {
                    double pos_y = ((double)(dst_y0 + r - vp_y) + 0.5) * scale_y - 0.5;
                    double fl_y = floor(pos_y);
                    int base_y = (int)fl_y;
                    v_taps[r].y0 = (uint16_t)clamp_i(base_y - 1, 0, last_y);
                    v_taps[r].y1 = (uint16_t)clamp_i(base_y,     0, last_y);
                    v_taps[r].y2 = (uint16_t)clamp_i(base_y + 1, 0, last_y);
                    v_taps[r].y3 = (uint16_t)clamp_i(base_y + 2, 0, last_y);
                    catmull_rom_weights_128(pos_y - fl_y, v_taps[r].w);
                }
            } else {
                v_taps = s_v_taps;
                if (s_v_src_h != src_h || s_v_vp_y != vp_y || s_v_vp_h != vp_h ||
                    s_v_y0 != dst_y0 || s_v_y1 != dst_y1) {
                    for (int r = 0; r < span_h; r++) {
                        double pos_y = ((double)(dst_y0 + r - vp_y) + 0.5) * scale_y - 0.5;
                        double fl_y = floor(pos_y);
                        int base_y = (int)fl_y;
                        v_taps[r].y0 = (uint16_t)clamp_i(base_y - 1, 0, last_y);
                        v_taps[r].y1 = (uint16_t)clamp_i(base_y,     0, last_y);
                        v_taps[r].y2 = (uint16_t)clamp_i(base_y + 1, 0, last_y);
                        v_taps[r].y3 = (uint16_t)clamp_i(base_y + 2, 0, last_y);
                        catmull_rom_weights_128(pos_y - fl_y, v_taps[r].w);
                    }
                    s_v_src_h = src_h;
                    s_v_vp_y = vp_y;
                    s_v_vp_h = vp_h;
                    s_v_y0 = dst_y0;
                    s_v_y1 = dst_y1;
                }
            }

            int ring_sy[4] = {-1, -1, -1, -1};
            int sx0_copy = dst_x0 - vp_x;

            for (int y = dst_y0; y < dst_y1; y++) {
                uint8_t *dst_line = fb_pixels + (size_t)y * (size_t)fb_stride;
                if (clear_bars) {
                    if (left_pad_bytes > 0)
                        memset(dst_line, 0, left_pad_bytes);
                    if (right_pad_bytes > 0)
                        memset(dst_line + (size_t)dst_x1 * 4u, 0, right_pad_bytes);
                }

                const CatmullVTap *vt = &v_taps[y - dst_y0];
                const int sy_idx[4] = { vt->y0, vt->y1, vt->y2, vt->y3 };

                const uint8_t *rows[4];
                if (horiz_copy) {
                    for (int k = 0; k < 4; k++)
                        rows[k] = src_pixels + ((size_t)sy_idx[k] * (size_t)src_w + (size_t)sx0_copy) * 4u;
                } else {
                    for (int k = 0; k < 4; k++) {
                        int sy = sy_idx[k];
                        int slot = sy & 3;
                        uint8_t *slot_ptr = ring_buf + (size_t)slot * span_bytes;
                        if (ring_sy[slot] != sy) {
                            const uint32_t *src_row = (const uint32_t *)(src_pixels + (size_t)sy * (size_t)src_w * 4u);
                            catmull_resample_row_h(slot_ptr, src_row, h_taps, h_pairs, span_w, contig_start, contig_end);
                            ring_sy[slot] = sy;
                        }
                        rows[k] = slot_ptr;
                    }
                }

                catmull_blend_row_v(dst_line + left_pad_bytes, rows[0], rows[1], rows[2], rows[3],
                                    span_w, vt->w, !horiz_copy);
            }

            free(heap_v_taps);
            free(heap_taps);
            free(heap_pairs);
            free(heap_ring);
        }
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
