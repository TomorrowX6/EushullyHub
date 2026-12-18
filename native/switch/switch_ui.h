#ifndef EUSHULLY_SWITCH_UI_H
#define EUSHULLY_SWITCH_UI_H

#include <stdbool.h>
#include <stddef.h>
#include <stdint.h>
#include <string.h>

#ifdef __ARM_NEON
#include <arm_neon.h>
#endif

/* AliceHub-inspired Obsidian & Frosted Glass UI toolkit for RGBA8888 (R,G,B,A) canvases.
 * Header-only, zero <math.h> dependency, bounds-clipped for ASan safety, ARM64 NEON accelerated. */

enum {
    SW_UI_BG_TOP_DARK    = 0x131729u,
    SW_UI_BG_BOT_DARK    = 0x0A0C12u,
    SW_UI_BG_TOP_LIGHT   = 0xF5F7FFu,
    SW_UI_BG_BOT_LIGHT   = 0xE4E9F7u,
    SW_UI_PRIMARY        = 0x8EA4FFu,
    SW_UI_ON_PRIMARY     = 0x0B1238u,
    SW_UI_ACCENT_ROSE    = 0xE14B86u,
    SW_UI_ACCENT_CYAN    = 0x38BDF8u,
    SW_UI_ACCENT_AMBER   = 0xF59E0Bu,
    SW_UI_ACCENT_GREEN   = 0x4ADE80u,
    SW_UI_WARN           = 0xFFCB6Bu,
    SW_UI_SHADOW_RGB     = 0x040509u,
};

typedef struct {
    uint8_t *pixels; /* RGBA8888 byte order: [R, G, B, A] */
    int w;
    int h;
    int stride;      /* bytes per row */
} SwCanvas;

/* ---- Animation & Color Math (no <math.h>) ---- */

static inline float sw_absf(float v)
{
    return v < 0.0f ? -v : v;
}

static inline float sw_clamp01(float t)
{
    if (t <= 0.0f) return 0.0f;
    if (t >= 1.0f) return 1.0f;
    return t;
}

static inline float sw_ease_out_cubic(float t)
{
    float u = 1.0f - sw_clamp01(t);
    return 1.0f - u * u * u;
}

static inline float sw_ease_out_quint(float t)
{
    float u = 1.0f - sw_clamp01(t);
    float u2 = u * u;
    return 1.0f - u2 * u2 * u;
}

static inline float sw_ease_in_out_cubic(float t)
{
    t = sw_clamp01(t);
    if (t < 0.5f) return 4.0f * t * t * t;
    float u = -2.0f * t + 2.0f;
    return 1.0f - (u * u * u) * 0.5f;
}

static inline float sw_lerp_f(float a, float b, float t)
{
    t = sw_clamp01(t);
    return a + (b - a) * t;
}

static inline int sw_lerp_i(int a, int b, float t)
{
    float v = sw_lerp_f((float)a, (float)b, t);
    return (int)(v >= 0.0f ? (v + 0.5f) : (v - 0.5f));
}

/* Frame-rate-independent exponential ease toward target (matches AliceHub ui_anim.h). */
static inline bool sw_step_exp_f(float *current, float target, uint64_t dt_ms, float half_life_ms, float eps)
{
    float diff = target - *current;
    if (sw_absf(diff) <= eps) {
        *current = target;
        return false;
    }
    if (dt_ms == 0)
        return true;
    if (dt_ms > 100u)
        dt_ms = 100u;
    float hl = half_life_ms > 1.0f ? half_life_ms : 1.0f;
    float x = ((float)dt_ms * 0.69314718f) / hl;
    float factor;
    if (x >= 7.0f) {
        factor = 1.0f;
    } else {
        float exp_x = 1.0f + x * (1.0f + x * (0.5f + x * (0.16666667f + x * 0.04166667f)));
        factor = 1.0f - (1.0f / exp_x);
    }
    *current += diff * factor;
    if (sw_absf(target - *current) <= eps) {
        *current = target;
        return false;
    }
    return true;
}

static inline unsigned sw_lerp_rgb24(unsigned from, unsigned to, unsigned alpha)
{
    if (alpha == 0u) return from & 0xffffffu;
    if (alpha >= 255u) return to & 0xffffffu;
    unsigned inv = 255u - alpha;
    unsigned r = (((from >> 16) & 0xffu) * inv + ((to >> 16) & 0xffu) * alpha + 127u) / 255u;
    unsigned g = (((from >> 8) & 0xffu) * inv + ((to >> 8) & 0xffu) * alpha + 127u) / 255u;
    unsigned b = ((from & 0xffu) * inv + (to & 0xffu) * alpha + 127u) / 255u;
    return (r << 16) | (g << 8) | b;
}

static inline bool sw_rgb_is_light(unsigned rgb)
{
    unsigned r = (rgb >> 16) & 0xffu;
    unsigned g = (rgb >> 8) & 0xffu;
    unsigned b = rgb & 0xffu;
    return (r * 3u + g * 6u + b) > 1280u;
}

/* Step current RGB24 color smoothly toward target (~140 ms transition, zero stall). */
static inline bool sw_step_rgb24(unsigned *current, unsigned target, uint64_t dt_ms)
{
    target &= 0xffffffu;
    if ((*current & 0xffffffu) == target)
        return false;
    if (dt_ms == 0)
        return true;
    unsigned step = dt_ms >= 140u ? 255u : (unsigned)((dt_ms * 255u) / 75u);
    if (step < 18u) step = 18u;
    if (step > 255u) step = 255u;
    *current = sw_lerp_rgb24(*current, target, step);
    /* Snap if within 2 levels per channel to avoid trailing tail. */
    int dr = (int)((*current >> 16) & 0xffu) - (int)((target >> 16) & 0xffu);
    int dg = (int)((*current >> 8) & 0xffu) - (int)((target >> 8) & 0xffu);
    int db = (int)(*current & 0xffu) - (int)(target & 0xffu);
    if (dr >= -2 && dr <= 2 && dg >= -2 && dg <= 2 && db >= -2 && db <= 2) {
        *current = target;
        return false;
    }
    return true;
}

/* ---- Dominant Cover Accent Extraction (RGBA32) ---- */

static inline unsigned sw_extract_cover_accent_rgba32(
    const uint8_t *rgba, int w, int h, int stride, unsigned fallback, bool light_theme)
{
    if (!rgba || w <= 0 || h <= 0 || stride < w * 4)
        return fallback & 0xffffffu;
    uint64_t r_sum = 0, g_sum = 0, b_sum = 0, w_sum = 0;
    int step_x = w > 64 ? w / 28 : 2;
    int step_y = h > 64 ? h / 24 : 2;
    if (step_x < 1) step_x = 1;
    if (step_y < 1) step_y = 1;
    for (int y = step_y; y < h - step_y; y += step_y) {
        const uint8_t *row = rgba + (size_t)y * (size_t)stride;
        for (int x = step_x; x < w - step_x; x += step_x) {
            const uint8_t *p = row + (size_t)x * 4u;
            if (p[3] < 128u) continue;
            unsigned r = p[0], g = p[1], b = p[2];
            unsigned hi = r > g ? (r > b ? r : b) : (g > b ? g : b);
            unsigned lo = r < g ? (r < b ? r : b) : (g < b ? g : b);
            unsigned sat = hi - lo;
            if (hi < 48u || lo > 225u || sat < 26u)
                continue;
            unsigned weight = sat * sat;
            r_sum += (uint64_t)r * weight;
            g_sum += (uint64_t)g * weight;
            b_sum += (uint64_t)b * weight;
            w_sum += weight;
        }
    }
    if (w_sum == 0)
        return fallback & 0xffffffu;
    unsigned r = (unsigned)(r_sum / w_sum);
    unsigned g = (unsigned)(g_sum / w_sum);
    unsigned b = (unsigned)(b_sum / w_sum);
    unsigned hi = r > g ? (r > b ? r : b) : (g > b ? g : b);
    if (!light_theme && hi > 0u && hi < 190u) {
        unsigned scale = (190u * 256u) / hi;
        r = (r * scale) >> 8;
        g = (g * scale) >> 8;
        b = (b * scale) >> 8;
        if (r > 255u) r = 255u;
        if (g > 255u) g = 255u;
        if (b > 255u) b = 255u;
    } else if (light_theme && hi > 175u) {
        unsigned scale = (175u * 256u) / hi;
        r = (r * scale) >> 8;
        g = (g * scale) >> 8;
        b = (b * scale) >> 8;
    }
    unsigned extracted = (r << 16) | (g << 8) | b;
    return sw_lerp_rgb24(extracted, fallback, 46u);
}

/* ---- Integer Geometry & Pixel Helpers ---- */

static inline uint32_t sw_isqrt32(uint32_t v)
{
    uint32_t res = 0;
    uint32_t bit = 1u << 30;
    while (bit > v) bit >>= 2;
    while (bit != 0) {
        if (v >= res + bit) {
            v -= res + bit;
            res = (res >> 1) + bit;
        } else {
            res >>= 1;
        }
        bit >>= 2;
    }
    return res;
}

/* Exact 1/16 px Euclidean anti-aliased corner coverage (matches AliceHub picker_renderer.h). */
static inline unsigned sw_corner_alpha(int col, int row, int w, int h, int radius)
{
    if (radius <= 0) return 255u;
    if (radius * 2 > w) radius = w / 2;
    if (radius * 2 > h) radius = h / 2;
    if (radius <= 0) return 255u;

    int dx = 0, dy = 0;
    if (col < radius) dx = radius - col - 1;
    else if (col >= w - radius) dx = col - (w - radius);
    else return 255u;

    if (row < radius) dy = radius - row - 1;
    else if (row >= h - radius) dy = row - (h - radius);
    else return 255u;

    uint32_t r16 = (uint32_t)radius * 16u;
    uint32_t sx = (uint32_t)dx * 16u + 8u;
    uint32_t sy = (uint32_t)dy * 16u + 8u;
    uint32_t d2 = sx * sx + sy * sy;
    uint32_t inner = r16 > 8u ? (r16 - 8u) : 0u;
    uint32_t outer = r16 + 8u;
    if (d2 <= inner * inner) return 255u;
    if (d2 >= outer * outer) return 0u;
    uint32_t dist = sw_isqrt32(d2);
    if (dist >= outer) return 0u;
    uint32_t a = ((outer - dist) * 255u) / 16u;
    return a > 255u ? 255u : a;
}

static inline uint32_t sw_pack_rgba(unsigned rgb)
{
    return ((rgb >> 16) & 0xffu) | (((rgb >> 8) & 0xffu) << 8) | ((rgb & 0xffu) << 16) | 0xff000000u;
}

static inline void sw_blend_px(uint8_t *p, uint8_t r, uint8_t g, uint8_t b, unsigned alpha)
{
    if (alpha == 0u) return;
    if (alpha >= 255u) {
        p[0] = r; p[1] = g; p[2] = b; p[3] = 255u;
        return;
    }
    unsigned inv = 255u - alpha;
    p[0] = (uint8_t)((p[0] * inv + r * alpha + 127u) / 255u);
    p[1] = (uint8_t)((p[1] * inv + g * alpha + 127u) / 255u);
    p[2] = (uint8_t)((p[2] * inv + b * alpha + 127u) / 255u);
    p[3] = 255u;
}

static inline void sw_fill_span(uint8_t *row, int x0, int x1, unsigned rgb, unsigned alpha)
{
    if (x0 >= x1 || alpha == 0u) return;
    uint8_t r = (uint8_t)((rgb >> 16) & 0xffu);
    uint8_t g = (uint8_t)((rgb >> 8) & 0xffu);
    uint8_t b = (uint8_t)(rgb & 0xffu);
    int n = x1 - x0;
    if (alpha >= 255u) {
        uint32_t packed = sw_pack_rgba(rgb);
        uint32_t *dst = (uint32_t *)(row + (size_t)x0 * 4u);
        int i = 0;
#ifdef __ARM_NEON
        uint32x4_t vp = vdupq_n_u32(packed);
        for (; i + 4 <= n; i += 4)
            vst1q_u32(dst + i, vp);
#endif
        for (; i < n; ++i)
            dst[i] = packed;
        return;
    }
    uint8_t *p = row + (size_t)x0 * 4u;
    int i = 0;
#ifdef __ARM_NEON
    uint8x8_t va = vdup_n_u8((uint8_t)alpha);
    uint8x8_t vinv = vdup_n_u8((uint8_t)(255u - alpha));
    uint16x8_t vr_src = vmull_u8(vdup_n_u8(r), va);
    uint16x8_t vg_src = vmull_u8(vdup_n_u8(g), va);
    uint16x8_t vb_src = vmull_u8(vdup_n_u8(b), va);
    uint8x8_t v255 = vdup_n_u8(255u);
    for (; i + 8 <= n; i += 8) {
        uint8x8x4_t d = vld4_u8(p + (size_t)i * 4u);
        uint16x8_t tr = vaddq_u16(vmlal_u8(vr_src, d.val[0], vinv), vdupq_n_u16(128));
        uint16x8_t tg = vaddq_u16(vmlal_u8(vg_src, d.val[1], vinv), vdupq_n_u16(128));
        uint16x8_t tb = vaddq_u16(vmlal_u8(vb_src, d.val[2], vinv), vdupq_n_u16(128));
        d.val[0] = vshrn_n_u16(vaddq_u16(tr, vshrq_n_u16(tr, 8)), 8);
        d.val[1] = vshrn_n_u16(vaddq_u16(tg, vshrq_n_u16(tg, 8)), 8);
        d.val[2] = vshrn_n_u16(vaddq_u16(tb, vshrq_n_u16(tb, 8)), 8);
        d.val[3] = v255;
        vst4_u8(p + (size_t)i * 4u, d);
    }
#endif
    for (; i < n; ++i)
        sw_blend_px(p + (size_t)i * 4u, r, g, b, alpha);
}

/* ---- Ambient Aurora Backdrop (Cached once per accent change) ---- */

static inline void sw_ambient_bg(
    uint8_t *buf, int w, int h, int stride,
    unsigned bg_top, unsigned bg_bot,
    unsigned orb_left_rgb, unsigned orb_right_rgb,
    bool light_theme)
{
    if (!buf || w <= 0 || h <= 0 || stride < w * 4) return;
    int lx = (w * 15) / 100, ly = (h * 6) / 100;
    int rx = (w * 86) / 100, ry = (h * 10) / 100;
    int rad = (w >= 1000) ? 460 : (w / 2);
    if (rad < 64) rad = 64;
    int64_t rad2 = (int64_t)rad * (int64_t)rad;
    unsigned max_a_l = light_theme ? 34u : 44u;
    unsigned max_a_r = light_theme ? 24u : 30u;

    for (int y = 0; y < h; ++y) {
        unsigned t = h > 1 ? (unsigned)((y * 255) / (h - 1)) : 0u;
        unsigned base = sw_lerp_rgb24(bg_top, bg_bot, t);
        int dy_l = y - ly;
        int dy_r = y - ry;
        int64_t dy_l2 = (int64_t)dy_l * dy_l;
        int64_t dy_r2 = (int64_t)dy_r * dy_r;
        uint8_t *row = buf + (size_t)y * (size_t)stride;
        if (dy_l2 >= rad2 && dy_r2 >= rad2) {
            sw_fill_span(row, 0, w, base, 255u);
            continue;
        }
        for (int x = 0; x < w; ++x) {
            unsigned c = base;
            if (dy_l2 < rad2) {
                int dx = x - lx;
                int64_t d2 = (int64_t)dx * dx + dy_l2;
                if (d2 < rad2) {
                    uint64_t rem = (uint64_t)(rad2 - d2);
                    uint64_t q = (rem * 256ULL) / (uint64_t)rad2;
                    unsigned a = (unsigned)((q * q * max_a_l) >> 16);
                    if (a > 0u) c = sw_lerp_rgb24(c, orb_left_rgb, a);
                }
            }
            if (dy_r2 < rad2) {
                int dx = x - rx;
                int64_t d2 = (int64_t)dx * dx + dy_r2;
                if (d2 < rad2) {
                    uint64_t rem = (uint64_t)(rad2 - d2);
                    uint64_t q = (rem * 256ULL) / (uint64_t)rad2;
                    unsigned a = (unsigned)((q * q * max_a_r) >> 16);
                    if (a > 0u) c = sw_lerp_rgb24(c, orb_right_rgb, a);
                }
            }
            uint8_t *p = row + (size_t)x * 4u;
            p[0] = (uint8_t)((c >> 16) & 0xffu);
            p[1] = (uint8_t)((c >> 8) & 0xffu);
            p[2] = (uint8_t)(c & 0xffu);
            p[3] = 255u;
        }
    }
}

/* ---- Core Rounded AA Primitives ---- */

static inline void sw_panel_alpha(const SwCanvas *c, int x, int y, int w, int h, int radius,
                                  unsigned rgb, unsigned alpha)
{
    if (!c || !c->pixels || w <= 0 || h <= 0 || alpha == 0u) return;
    if (radius < 0) radius = 0;
    if (radius * 2 > w) radius = w / 2;
    if (radius * 2 > h) radius = h / 2;
    int x0 = x < 0 ? 0 : x;
    int y0 = y < 0 ? 0 : y;
    int x1 = (x + w) > c->w ? c->w : (x + w);
    int y1 = (y + h) > c->h ? c->h : (y + h);
    if (x0 >= x1 || y0 >= y1) return;

    uint8_t r = (uint8_t)((rgb >> 16) & 0xffu);
    uint8_t g = (uint8_t)((rgb >> 8) & 0xffu);
    uint8_t b = (uint8_t)(rgb & 0xffu);
    int left_in = x + radius;
    int right_in = x + w - radius;

    for (int py = y0; py < y1; ++py) {
        int ry = py - y;
        uint8_t *row = c->pixels + (size_t)py * (size_t)c->stride;
        if (radius == 0 || (ry >= radius && ry < h - radius)) {
            sw_fill_span(row, x0, x1, rgb, alpha);
            continue;
        }
        int lx1 = left_in < x1 ? left_in : x1;
        for (int px = x0; px < lx1; ++px) {
            unsigned ca = sw_corner_alpha(px - x, ry, w, h, radius);
            if (ca > 0u)
                sw_blend_px(row + (size_t)px * 4u, r, g, b, (ca * alpha + 127u) / 255u);
        }
        int mid0 = x0 > left_in ? x0 : left_in;
        int mid1 = x1 < right_in ? x1 : right_in;
        if (mid0 < mid1)
            sw_fill_span(row, mid0, mid1, rgb, alpha);
        int rx0 = right_in > x0 ? right_in : x0;
        for (int px = rx0; px < x1; ++px) {
            unsigned ca = sw_corner_alpha(px - x, ry, w, h, radius);
            if (ca > 0u)
                sw_blend_px(row + (size_t)px * 4u, r, g, b, (ca * alpha + 127u) / 255u);
        }
    }
}

static inline void sw_gradient_panel(const SwCanvas *c, int x, int y, int w, int h, int radius,
                                     unsigned top_rgb, unsigned bot_rgb, unsigned alpha)
{
    if (!c || !c->pixels || w <= 0 || h <= 0 || alpha == 0u) return;
    if ((top_rgb & 0xffffffu) == (bot_rgb & 0xffffffu)) {
        sw_panel_alpha(c, x, y, w, h, radius, top_rgb, alpha);
        return;
    }
    if (radius < 0) radius = 0;
    if (radius * 2 > w) radius = w / 2;
    if (radius * 2 > h) radius = h / 2;
    int x0 = x < 0 ? 0 : x;
    int y0 = y < 0 ? 0 : y;
    int x1 = (x + w) > c->w ? c->w : (x + w);
    int y1 = (y + h) > c->h ? c->h : (y + h);
    if (x0 >= x1 || y0 >= y1) return;

    int left_in = x + radius;
    int right_in = x + w - radius;

    for (int py = y0; py < y1; ++py) {
        int ry = py - y;
        unsigned t = h > 1 ? (unsigned)((ry * 255) / (h - 1)) : 0u;
        unsigned rgb = sw_lerp_rgb24(top_rgb, bot_rgb, t);
        uint8_t r = (uint8_t)((rgb >> 16) & 0xffu);
        uint8_t g = (uint8_t)((rgb >> 8) & 0xffu);
        uint8_t b = (uint8_t)(rgb & 0xffu);
        uint8_t *row = c->pixels + (size_t)py * (size_t)c->stride;
        if (radius == 0 || (ry >= radius && ry < h - radius)) {
            sw_fill_span(row, x0, x1, rgb, alpha);
            continue;
        }
        int lx1 = left_in < x1 ? left_in : x1;
        for (int px = x0; px < lx1; ++px) {
            unsigned ca = sw_corner_alpha(px - x, ry, w, h, radius);
            if (ca > 0u)
                sw_blend_px(row + (size_t)px * 4u, r, g, b, (ca * alpha + 127u) / 255u);
        }
        int mid0 = x0 > left_in ? x0 : left_in;
        int mid1 = x1 < right_in ? x1 : right_in;
        if (mid0 < mid1)
            sw_fill_span(row, mid0, mid1, rgb, alpha);
        int rx0 = right_in > x0 ? right_in : x0;
        for (int px = rx0; px < x1; ++px) {
            unsigned ca = sw_corner_alpha(px - x, ry, w, h, radius);
            if (ca > 0u)
                sw_blend_px(row + (size_t)px * 4u, r, g, b, (ca * alpha + 127u) / 255u);
        }
    }
}

static inline void sw_gradient_h_bar(const SwCanvas *c, int x, int y, int w, int h,
                                     unsigned left_rgb, unsigned mid_rgb, unsigned right_rgb, unsigned alpha)
{
    if (!c || !c->pixels || w <= 0 || h <= 0 || alpha == 0u) return;
    int x0 = x < 0 ? 0 : x;
    int y0 = y < 0 ? 0 : y;
    int x1 = (x + w) > c->w ? c->w : (x + w);
    int y1 = (y + h) > c->h ? c->h : (y + h);
    if (x0 >= x1 || y0 >= y1) return;

    int half = w > 1 ? w / 2 : 1;
    for (int py = y0; py < y1; ++py) {
        uint8_t *row = c->pixels + (size_t)py * (size_t)c->stride;
        for (int px = x0; px < x1; ++px) {
            int rx = px - x;
            unsigned rgb;
            if (rx < half) {
                unsigned t = (unsigned)((rx * 255) / half);
                rgb = sw_lerp_rgb24(left_rgb, mid_rgb, t);
            } else {
                int span = w - half;
                unsigned t = span > 1 ? (unsigned)(((rx - half) * 255) / (span - 1)) : 255u;
                rgb = sw_lerp_rgb24(mid_rgb, right_rgb, t);
            }
            sw_blend_px(row + (size_t)px * 4u,
                        (uint8_t)((rgb >> 16) & 0xffu),
                        (uint8_t)((rgb >> 8) & 0xffu),
                        (uint8_t)(rgb & 0xffu), alpha);
        }
    }
}

static inline void sw_stroke_aa(const SwCanvas *c, int x, int y, int w, int h,
                                int radius, int thickness, unsigned rgb, unsigned alpha)
{
    if (!c || !c->pixels || w <= 0 || h <= 0 || thickness <= 0 || alpha == 0u) return;
    if (radius < 0) radius = 0;
    if (radius * 2 > w) radius = w / 2;
    if (radius * 2 > h) radius = h / 2;
    int x0 = x < 0 ? 0 : x;
    int y0 = y < 0 ? 0 : y;
    int x1 = (x + w) > c->w ? c->w : (x + w);
    int y1 = (y + h) > c->h ? c->h : (y + h);
    if (x0 >= x1 || y0 >= y1) return;

    int iw = w - 2 * thickness;
    int ih = h - 2 * thickness;
    int ir = radius > thickness ? (radius - thickness) : 0;
    int band = radius > thickness ? radius : thickness;
    uint8_t r = (uint8_t)((rgb >> 16) & 0xffu);
    uint8_t g = (uint8_t)((rgb >> 8) & 0xffu);
    uint8_t b = (uint8_t)(rgb & 0xffu);

    for (int py = y0; py < y1; ++py) {
        int ry = py - y;
        uint8_t *row = c->pixels + (size_t)py * (size_t)c->stride;
        if (ry >= band && ry < h - band && iw > 0 && ih > 0) {
            int l0 = x0;
            int l1 = (x + thickness) < x1 ? (x + thickness) : x1;
            if (l0 < l1) sw_fill_span(row, l0, l1, rgb, alpha);
            int r0 = (x + w - thickness) > x0 ? (x + w - thickness) : x0;
            int r1 = x1;
            if (r0 < r1) sw_fill_span(row, r0, r1, rgb, alpha);
            continue;
        }
        for (int px = x0; px < x1; ++px) {
            int rx = px - x;
            unsigned outer = sw_corner_alpha(rx, ry, w, h, radius);
            if (outer == 0u) continue;
            unsigned inner = 0u;
            if (iw > 0 && ih > 0 &&
                rx >= thickness && rx < w - thickness &&
                ry >= thickness && ry < h - thickness) {
                inner = sw_corner_alpha(rx - thickness, ry - thickness, iw, ih, ir);
            }
            if (outer > inner) {
                unsigned cov = outer - inner;
                sw_blend_px(row + (size_t)px * 4u, r, g, b, (cov * alpha + 127u) / 255u);
            }
        }
    }
}

static inline void sw_shadow(const SwCanvas *c, int x, int y, int w, int h, int radius,
                             int spread, int offset_y, unsigned max_alpha)
{
    if (!c || !c->pixels || w <= 0 || h <= 0 || spread <= 0 || max_alpha == 0u) return;
    int rings = spread >= 8 ? 3 : 2;
    for (int i = rings; i >= 1; --i) {
        int pad = (spread * i) / rings;
        unsigned a = (max_alpha * (unsigned)(rings - i + 1)) / (unsigned)(rings * 2);
        if (a == 0u) continue;
        sw_panel_alpha(c, x - pad, y + offset_y - pad / 2,
                       w + 2 * pad, h + pad + pad / 2,
                       radius + pad, SW_UI_SHADOW_RGB, a);
    }
}

static inline void sw_spec_line(const SwCanvas *c, int x, int y, int w, unsigned rgb, unsigned alpha)
{
    if (!c || !c->pixels || w <= 0 || y < 0 || y >= c->h || alpha == 0u) return;
    int x0 = x < 0 ? 0 : x;
    int x1 = (x + w) > c->w ? c->w : (x + w);
    if (x0 >= x1) return;
    sw_fill_span(c->pixels + (size_t)y * (size_t)c->stride, x0, x1, rgb, alpha);
}

static inline void sw_dim_rect(const SwCanvas *c, int x, int y, int w, int h, unsigned alpha)
{
    if (!c || !c->pixels || w <= 0 || h <= 0 || alpha == 0u) return;
    int x0 = x < 0 ? 0 : x;
    int y0 = y < 0 ? 0 : y;
    int x1 = (x + w) > c->w ? c->w : (x + w);
    int y1 = (y + h) > c->h ? c->h : (y + h);
    if (x0 >= x1 || y0 >= y1) return;
    if (alpha > 255u) alpha = 255u;
    unsigned keep = 255u - alpha;
    int span = x1 - x0;
    for (int py = y0; py < y1; ++py) {
        uint8_t *p = c->pixels + (size_t)py * (size_t)c->stride + (size_t)x0 * 4u;
        int i = 0;
#ifdef __ARM_NEON
        uint8x8_t vkeep = vdup_n_u8((uint8_t)keep);
        uint8x8_t v255 = vdup_n_u8(255u);
        for (; i + 8 <= span; i += 8) {
            uint8x8x4_t d = vld4_u8(p + (size_t)i * 4u);
            uint16x8_t tr = vaddq_u16(vmull_u8(d.val[0], vkeep), vdupq_n_u16(128));
            uint16x8_t tg = vaddq_u16(vmull_u8(d.val[1], vkeep), vdupq_n_u16(128));
            uint16x8_t tb = vaddq_u16(vmull_u8(d.val[2], vkeep), vdupq_n_u16(128));
            d.val[0] = vshrn_n_u16(vaddq_u16(tr, vshrq_n_u16(tr, 8)), 8);
            d.val[1] = vshrn_n_u16(vaddq_u16(tg, vshrq_n_u16(tg, 8)), 8);
            d.val[2] = vshrn_n_u16(vaddq_u16(tb, vshrq_n_u16(tb, 8)), 8);
            d.val[3] = v255;
            vst4_u8(p + (size_t)i * 4u, d);
        }
#endif
        for (; i < span; ++i) {
            uint8_t *q = p + (size_t)i * 4u;
            q[0] = (uint8_t)((q[0] * keep + 127u) / 255u);
            q[1] = (uint8_t)((q[1] * keep + 127u) / 255u);
            q[2] = (uint8_t)((q[2] * keep + 127u) / 255u);
            q[3] = 255u;
        }
    }
}

static inline void sw_blit_rounded_rgba(const SwCanvas *c, int x, int y, int w, int h, int radius,
                                        const uint8_t *src, int src_stride)
{
    if (!c || !c->pixels || !src || w <= 0 || h <= 0 || src_stride < w * 4) return;
    if (radius < 0) radius = 0;
    if (radius * 2 > w) radius = w / 2;
    if (radius * 2 > h) radius = h / 2;
    int x0 = x < 0 ? 0 : x;
    int y0 = y < 0 ? 0 : y;
    int x1 = (x + w) > c->w ? c->w : (x + w);
    int y1 = (y + h) > c->h ? c->h : (y + h);
    if (x0 >= x1 || y0 >= y1) return;

    int left_in = x + radius;
    int right_in = x + w - radius;

    for (int py = y0; py < y1; ++py) {
        int ry = py - y;
        uint8_t *drow = c->pixels + (size_t)py * (size_t)c->stride;
        const uint8_t *srow = src + (size_t)ry * (size_t)src_stride;
        if (radius == 0 || (ry >= radius && ry < h - radius)) {
            memcpy(drow + (size_t)x0 * 4u, srow + (size_t)(x0 - x) * 4u, (size_t)(x1 - x0) * 4u);
            continue;
        }
        int lx1 = left_in < x1 ? left_in : x1;
        for (int px = x0; px < lx1; ++px) {
            unsigned ca = sw_corner_alpha(px - x, ry, w, h, radius);
            if (ca == 0u) continue;
            const uint8_t *sp = srow + (size_t)(px - x) * 4u;
            sw_blend_px(drow + (size_t)px * 4u, sp[0], sp[1], sp[2], ca);
        }
        int mid0 = x0 > left_in ? x0 : left_in;
        int mid1 = x1 < right_in ? x1 : right_in;
        if (mid0 < mid1)
            memcpy(drow + (size_t)mid0 * 4u, srow + (size_t)(mid0 - x) * 4u, (size_t)(mid1 - mid0) * 4u);
        int rx0 = right_in > x0 ? right_in : x0;
        for (int px = rx0; px < x1; ++px) {
            unsigned ca = sw_corner_alpha(px - x, ry, w, h, radius);
            if (ca == 0u) continue;
            const uint8_t *sp = srow + (size_t)(px - x) * 4u;
            sw_blend_px(drow + (size_t)px * 4u, sp[0], sp[1], sp[2], ca);
        }
    }
}

/* Deterministic name-hashed gradient placeholder with concentric frosted rings (AliceHub style). */
static inline void sw_cover_placeholder(const SwCanvas *c, int x, int y, int w, int h,
                                        int radius, const char *seed)
{
    if (!c || !c->pixels || w <= 0 || h <= 0) return;
    static const unsigned grads[4][2] = {
        {0x4E397Eu, 0x1D173Au},
        {0x1F5D6Bu, 0x102C39u},
        {0x7A325Au, 0x2F172Fu},
        {0x2F4E88u, 0x152242u},
    };
    uint32_t hval = 0;
    if (seed) {
        for (const unsigned char *s = (const unsigned char *)seed; *s; ++s)
            hval = hval * 31u + (uint32_t)*s;
    }
    unsigned idx = hval & 3u;
    sw_gradient_panel(c, x, y, w, h, radius, grads[idx][0], grads[idx][1], 255u);

    /* Subtle frosted concentric rings clipped by rounded corners. */
    int cx = x + (w * 3) / 4;
    int cy = y + (h * 3) / 10;
    int x0 = x < 0 ? 0 : x;
    int y0 = y < 0 ? 0 : y;
    int x1 = (x + w) > c->w ? c->w : (x + w);
    int y1 = (y + h) > c->h ? c->h : (y + h);
    for (int py = y0; py < y1; ++py) {
        int dy = py - cy;
        int ry = py - y;
        uint8_t *row = c->pixels + (size_t)py * (size_t)c->stride;
        for (int px = x0; px < x1; ++px) {
            int dx = px - cx;
            int d2 = dx * dx + dy * dy;
            if ((d2 >= 66 * 66 && d2 <= 68 * 68) || (d2 >= 98 * 98 && d2 <= 100 * 100)) {
                unsigned ca = sw_corner_alpha(px - x, ry, w, h, radius);
                if (ca > 0u)
                    sw_blend_px(row + (size_t)px * 4u, 255u, 255u, 255u, (38u * ca + 127u) / 255u);
            }
        }
    }
}

/* Sleek rounded progress bar with recessed well, tri-tone gradient fill, and specular sheen. */
static inline void sw_progress_bar(const SwCanvas *c, int x, int y, int w, int h, int percent,
                                   unsigned track_rgb, unsigned fill_l, unsigned fill_r, unsigned outline_rgb)
{
    if (!c || !c->pixels || w <= 0 || h <= 0) return;
    if (percent < 0) percent = 0;
    if (percent > 100) percent = 100;
    int r = h / 2;
    sw_panel_alpha(c, x, y, w, h, r, track_rgb, 255u);
    sw_stroke_aa(c, x, y, w, h, r, 1, outline_rgb, 160u);
    int fw = (w * percent) / 100;
    if (fw > 0) {
        if (fw < h && percent > 0) fw = h < w ? h : w;
        unsigned mid = sw_lerp_rgb24(fill_l, fill_r, 128u);
        sw_gradient_panel(c, x + 1, y + 1, fw > 2 ? fw - 2 : fw, h > 2 ? h - 2 : h,
                          r > 1 ? r - 1 : r, sw_lerp_rgb24(fill_l, 0xFFFFFFu, 36u), mid, 255u);
        if (fw > 6 && h >= 6)
            sw_spec_line(c, x + r, y + 2, fw - 2 * r > 0 ? fw - 2 * r : 0, 0xFFFFFFu, 72u);
    }
}

/* ---- Smooth Horizontal Slide + Cross-Fade Transition (RGBA32, NEON accelerated) ---- */

static inline void sw_blend_row_rgba32(uint8_t *dst, const uint8_t *prev, const uint8_t *curr,
                                       int w, unsigned alpha)
{
    unsigned inv = 255u - alpha;
    int x = 0;
#ifdef __ARM_NEON
    uint8x8_t va = vdup_n_u8((uint8_t)alpha);
    uint8x8_t vinv = vdup_n_u8((uint8_t)inv);
    uint8x8_t v255 = vdup_n_u8(255u);
    for (; x + 8 <= w; x += 8) {
        uint8x8x4_t p = vld4_u8(prev + (size_t)x * 4u);
        uint8x8x4_t q = vld4_u8(curr + (size_t)x * 4u);
        uint8x8x4_t out;
        uint16x8_t r = vaddq_u16(vmlal_u8(vmull_u8(p.val[0], vinv), q.val[0], va), vdupq_n_u16(128));
        uint16x8_t g = vaddq_u16(vmlal_u8(vmull_u8(p.val[1], vinv), q.val[1], va), vdupq_n_u16(128));
        uint16x8_t b = vaddq_u16(vmlal_u8(vmull_u8(p.val[2], vinv), q.val[2], va), vdupq_n_u16(128));
        out.val[0] = vshrn_n_u16(vaddq_u16(r, vshrq_n_u16(r, 8)), 8);
        out.val[1] = vshrn_n_u16(vaddq_u16(g, vshrq_n_u16(g, 8)), 8);
        out.val[2] = vshrn_n_u16(vaddq_u16(b, vshrq_n_u16(b, 8)), 8);
        out.val[3] = v255;
        vst4_u8(dst + (size_t)x * 4u, out);
    }
#endif
    for (; x < w; ++x) {
        const uint8_t *pr = prev + (size_t)x * 4u;
        const uint8_t *cr = curr + (size_t)x * 4u;
        uint8_t *o = dst + (size_t)x * 4u;
        o[0] = (uint8_t)((pr[0] * inv + cr[0] * alpha + 127u) / 255u);
        o[1] = (uint8_t)((pr[1] * inv + cr[1] * alpha + 127u) / 255u);
        o[2] = (uint8_t)((pr[2] * inv + cr[2] * alpha + 127u) / 255u);
        o[3] = 255u;
    }
}

static inline void sw_compose_slide_fade_rgba32(
    uint8_t *dst, int dst_stride,
    const uint8_t *prev, const uint8_t *curr, int src_stride,
    int w, int h, int y_start, int y_end, float progress, int dir)
{
    if (!dst || !curr || w <= 0 || h <= 0 ||
        (int64_t)dst_stride < (int64_t)w * 4 || (int64_t)src_stride < (int64_t)w * 4)
        return;
    float p = sw_ease_out_cubic(progress);
    unsigned alpha = (unsigned)(p * 255.0f + 0.5f);
    if (!prev || alpha >= 255u) {
        for (int y = 0; y < h; ++y)
            memcpy(dst + (size_t)y * (size_t)dst_stride, curr + (size_t)y * (size_t)src_stride, (size_t)w * 4u);
        return;
    }
    if (alpha == 0u) {
        for (int y = 0; y < h; ++y)
            memcpy(dst + (size_t)y * (size_t)dst_stride, prev + (size_t)y * (size_t)src_stride, (size_t)w * 4u);
        return;
    }
    if (y_start < 0) y_start = 0;
    if (y_end > h) y_end = h;
    if (y_start > y_end) y_start = y_end;

    /* Steady header & footer: cross-fade in place with 0px shift. */
    for (int y = 0; y < y_start; ++y)
        sw_blend_row_rgba32(dst + (size_t)y * (size_t)dst_stride,
                            prev + (size_t)y * (size_t)src_stride,
                            curr + (size_t)y * (size_t)src_stride, w, alpha);
    for (int y = y_end; y < h; ++y)
        sw_blend_row_rgba32(dst + (size_t)y * (size_t)dst_stride,
                            prev + (size_t)y * (size_t)src_stride,
                            curr + (size_t)y * (size_t)src_stride, w, alpha);

    /* Content band: 2:1 parallax horizontal slide + cross-fade. */
    int sign = dir >= 0 ? 1 : -1;
    int curr_shift = sw_lerp_i(sign * 44, 0, p);
    int prev_shift = sw_lerp_i(0, -sign * 22, p);
    unsigned inv = 255u - alpha;
    /* Interior range where both (x - prev_shift) and (x - curr_shift) are strictly in [0, w). */
    int fast_x0 = 0;
    if (prev_shift > fast_x0) fast_x0 = prev_shift;
    if (curr_shift > fast_x0) fast_x0 = curr_shift;
    if (fast_x0 > w) fast_x0 = w;
    int fast_x1 = w;
    if (w + prev_shift < fast_x1) fast_x1 = w + prev_shift;
    if (w + curr_shift < fast_x1) fast_x1 = w + curr_shift;
    if (fast_x1 < 0) fast_x1 = 0;
    if (fast_x0 > fast_x1) fast_x0 = fast_x1;

    for (int y = y_start; y < y_end; ++y) {
        uint8_t *out = dst + (size_t)y * (size_t)dst_stride;
        const uint8_t *pr = prev + (size_t)y * (size_t)src_stride;
        const uint8_t *cr = curr + (size_t)y * (size_t)src_stride;
        for (int x = 0; x < fast_x0; ++x) {
            int sp = x - prev_shift; if (sp < 0) sp = 0; else if (sp >= w) sp = w - 1;
            int sc = x - curr_shift; if (sc < 0) sc = 0; else if (sc >= w) sc = w - 1;
            const uint8_t *p0 = pr + (size_t)sp * 4u;
            const uint8_t *c0 = cr + (size_t)sc * 4u;
            uint8_t *o = out + (size_t)x * 4u;
            o[0] = (uint8_t)((p0[0] * inv + c0[0] * alpha + 127u) / 255u);
            o[1] = (uint8_t)((p0[1] * inv + c0[1] * alpha + 127u) / 255u);
            o[2] = (uint8_t)((p0[2] * inv + c0[2] * alpha + 127u) / 255u);
            o[3] = 255u;
        }
        if (fast_x1 > fast_x0) {
            sw_blend_row_rgba32(out + (size_t)fast_x0 * 4u,
                                pr + (size_t)(fast_x0 - prev_shift) * 4u,
                                cr + (size_t)(fast_x0 - curr_shift) * 4u,
                                fast_x1 - fast_x0, alpha);
        }
        for (int x = fast_x1; x < w; ++x) {
            int sp = x - prev_shift; if (sp < 0) sp = 0; else if (sp >= w) sp = w - 1;
            int sc = x - curr_shift; if (sc < 0) sc = 0; else if (sc >= w) sc = w - 1;
            const uint8_t *p0 = pr + (size_t)sp * 4u;
            const uint8_t *c0 = cr + (size_t)sc * 4u;
            uint8_t *o = out + (size_t)x * 4u;
            o[0] = (uint8_t)((p0[0] * inv + c0[0] * alpha + 127u) / 255u);
            o[1] = (uint8_t)((p0[1] * inv + c0[1] * alpha + 127u) / 255u);
            o[2] = (uint8_t)((p0[2] * inv + c0[2] * alpha + 127u) / 255u);
            o[3] = 255u;
        }
    }
}

#endif
