#ifndef EUSHULLY_SWITCH_RASTER_H
#define EUSHULLY_SWITCH_RASTER_H

#include <stddef.h>
#include <stdint.h>

// Matches Ome.Engine.Model.BlendKind enum values.
enum {
    SWITCH_BLEND_OPAQUE = 0,
    SWITCH_BLEND_ALPHA = 1,
    SWITCH_BLEND_ADDITIVE = 2,
    SWITCH_BLEND_SUBTRACTIVE = 3,
    SWITCH_BLEND_COPY = 4,
    SWITCH_BLEND_COPY_ALL = 5,
};

// Matches Ome.Engine.Devices.FramePolygonBlend enum values.
enum {
    SWITCH_POLY_BLEND_ALPHA = 0,
    SWITCH_POLY_BLEND_ADDITIVE = 1,
    SWITCH_POLY_BLEND_REPLACE = 2,
    SWITCH_POLY_BLEND_SUBTRACTIVE = 3,
};

// Buffer opcodes for SwitchBufferOpArgs.op.
enum {
    SWITCH_BUF_FILL_U32 = 0,
    SWITCH_BUF_BAKE_COLORKEY = 1,
    SWITCH_BUF_SET_ALPHA_OPAQUE = 2,
    SWITCH_BUF_BLEND_TRANSITION = 3,
    SWITCH_BUF_HAS_NON_OPAQUE_ALPHA = 4,
    SWITCH_BUF_MOSAIC = 5,
    SWITCH_BUF_CRC32_MSB = 6,
    SWITCH_BUF_CRC32_REFLECTED = 7,
    SWITCH_BUF_REVEAL_RECTS = 8,
    SWITCH_BUF_SET_CLIP_RECT = 9,
    SWITCH_BUF_AGERC_OP = 10,
};

// AGERC sub-opcodes for SwitchAgercOpArgs.sub_op (dispatched via SWITCH_BUF_AGERC_OP).
enum {
    SWITCH_AGERC_FIND_CLASH = 0,
    SWITCH_AGERC_POINT_IN_POLYGONS = 1,
};

// Surface opcodes for SwitchSurfaceOpArgs.op.
enum {
    SWITCH_SURF_FILL_RECT = 0,
    SWITCH_SURF_BLIT_ALPHA_KEY = 1,
    SWITCH_SURF_SCALE_BLIT_ALPHA_KEY = 2,
    SWITCH_SURF_SCALE_COPY_RECT = 3,
    SWITCH_SURF_TINT_RECT = 4,
    SWITCH_SURF_ALPHA_BLEND_OVER = 5,
    SWITCH_SURF_ADDITIVE_BLEND_OVER = 6,
    SWITCH_SURF_MASKED_BLEND_OVER = 7,
    SWITCH_SURF_MOVIE_MASK_EXTRACT = 8,
    SWITCH_SURF_MOVIE_MASK_APPLY = 9,
    SWITCH_SURF_MOSAIC_RECT = 10,
    SWITCH_SURF_COPY_RECT = 11,
};

// All accel functions take a single pointer argument so Mono-NX's interpreter uses
// MINT_CALLI_NAT_FAST (zero per-call heap allocation / stack-arg marshaling).

typedef struct {
    uint8_t *dst;
    const uint8_t *src;
    int32_t dst_w;
    int32_t dst_h;
    int32_t src_w;
    int32_t src_h;
    int32_t src_x;
    int32_t src_y;
    int32_t width;
    int32_t height;
    double m_xx;
    double m_xy;
    double m_yx;
    double m_yy;
    double m_tx;
    double m_ty;
    int64_t tint;
    float tint_strength;
    float opacity;
    int32_t multiply_tint;
    int32_t blend;
} SwitchBlitArgs;

typedef struct {
    uint8_t *dst;
    int32_t dst_w;
    int32_t dst_h;
    int32_t width;
    int32_t height;
    double m_xx;
    double m_xy;
    double m_yx;
    double m_yy;
    double m_tx;
    double m_ty;
    int64_t color;
    float opacity;
    int32_t pad1;
} SwitchFillArgs;

// Matches Ome.Engine.Devices.FramePolygonVertex (Sequential, 20 bytes).
typedef struct {
    float x;
    float y;
    uint32_t argb;
    float u;
    float v;
} SwitchPolygonVertex;

typedef struct {
    uint8_t *dst;
    const SwitchPolygonVertex *vertices;
    const uint8_t *first;
    const uint8_t *second;
    int32_t dst_w;
    int32_t dst_h;
    int32_t vertex_count;
    int32_t blend;
    float opacity;
    int32_t first_w;
    int32_t first_h;
    int32_t second_w;
    int32_t second_h;
    int32_t pad0;
} SwitchPolygonArgs;

typedef struct {
    uint8_t *dst;
    const uint8_t *src;
    int32_t op;
    int32_t byte_len;
    int32_t arg0;
    int32_t arg1;
    int32_t arg2;
    int32_t pad0;
    int64_t arg64;
} SwitchBufferOpArgs;

typedef struct {
    uint8_t *dst;
    const uint8_t *coverage;
    const int32_t *offsets_xy;
    int32_t dst_w;
    int32_t dst_h;
    int32_t mask_w;
    int32_t mask_h;
    int32_t mask_stride;
    int32_t origin_x;
    int32_t origin_y;
    int32_t baseline_x;
    int32_t baseline_y;
    int32_t offset_count;
    int32_t monochrome;
    int32_t coverage_shift;
    int32_t coverage_alpha_mode; // 0 = Sixteenths (c*255/16), 1 = Seventeenths (c*255/17)
    int32_t draw_main;           // 1 = draw main fill pass at (baseline_x, baseline_y) with text_rgb
    int64_t effect_rgb;
    int64_t text_rgb;
} SwitchGlyphArgs;

typedef struct {
    const uint8_t *src;
    uint8_t *dst;
    int32_t src_len;
    int32_t expected_size;
} SwitchLzssArgs;

typedef struct {
    const uint8_t *src;
    const uint8_t *alpha;
    const uint32_t *palette;
    uint8_t *dst;
    int32_t width;
    int32_t height;
    int32_t src_stride;
    int32_t bpp;
    int32_t has_alpha;
    int32_t top_down;
    int32_t use_src_alpha; // 1 = preserve source byte 3 on 32bpp (BMP), 0 = opaque/alpha map (AGF)
    int32_t pad0;
} SwitchAgfConvertArgs;

typedef struct {
    const uint8_t *png_bytes;
    uint8_t *out_rgba;
    int32_t png_len;
    int32_t out_cap;
    int32_t out_w;
    int32_t out_h;
    int32_t probe_only; // 1 = validate & fill out_w/out_h only, 0 = decode RGBA into out_rgba
    int32_t pad0;
} SwitchPngDecodeArgs;

typedef struct {
    uint8_t *dst;
    const uint8_t *src;
    const uint8_t *bg;
    const uint8_t *mask;
    int32_t op;
    int32_t dst_w;
    int32_t dst_h;
    int32_t src_w;
    int32_t src_h;
    int32_t bg_w;
    int32_t bg_h;
    int32_t mask_w;
    int32_t mask_h;
    int32_t sx;
    int32_t sy;
    int32_t sw;
    int32_t sh;
    int32_t dx;
    int32_t dy;
    int32_t dw;
    int32_t dh;
    int32_t clip_l;
    int32_t clip_t;
    int32_t clip_r;
    int32_t clip_b;
    int32_t alpha;
    int32_t flags;
    int32_t pad0;
    int64_t color;
} SwitchSurfaceOpArgs;

typedef struct {
    const float *vertices;           // vertex_count * 6 floats: (px, py, pz, nx, ny, nz)
    const int32_t *indices;          // triangle_count * 3 int32_t
    const int32_t *tri_materials;    // triangle_count int32_t
    const float *materials;          // material_count * 7 floats: (diffRGBA, emisRGB)
    const float *view_proj_m;        // 16 floats: row-major 4x4 viewProjection matrix
    const float *lights;             // light_count * 6 floats: (toLightXYZ, diffRGB)
    SwitchPolygonVertex *out_verts;  // capacity out_cap SwitchPolygonVertex
    int32_t vertex_count;
    int32_t triangle_count;
    int32_t material_count;
    int32_t light_count;
    int32_t out_cap;
    uint32_t leaf_color_argb;
    float viewport_w;
    float viewport_h;
    float pos_x;
    float pos_y;
    float pos_z;
    float rot_yaw;
    float rot_pitch;
    float rot_roll;
    float scale;
    float fade;
    float amb_r;
    float amb_g;
    float amb_b;
    float pad0;
} SwitchLeafArgs;

typedef struct {
    const int32_t *wall_x;
    const int32_t *wall_y;
    const int32_t *points;
    const int32_t *boxes;
    const int32_t *point_counts;
    const int32_t *wall_collides;
    int32_t *out_result;   // FindClash: [poly, edge, contactX, contactY, toX, toY, atEnd] (7 ints)
    int32_t sub_op;
    int32_t count;
    int32_t from_x;
    int32_t from_y;
    int32_t to_x;
    int32_t to_y;
    int32_t radius;
    int32_t radius_sq;
    int32_t start_poly;
    int32_t start_edge;
    int32_t query_x;
    int32_t query_y;
} SwitchAgercOpArgs;

#if defined(__STDC_VERSION__) && __STDC_VERSION__ >= 201112L && (defined(__LP64__) || defined(_WIN64))
_Static_assert(sizeof(SwitchLeafArgs) == 136, "SwitchLeafArgs size");
_Static_assert(sizeof(SwitchAgercOpArgs) == 104, "SwitchAgercOpArgs size");
#endif

typedef struct {
    int32_t abi_version;
    int32_t pad0;
    void (*blit_rgba)(const SwitchBlitArgs *args);
    void (*fill_rgba)(const SwitchFillArgs *args);
    void (*draw_polygon)(const SwitchPolygonArgs *args);
    int32_t (*buffer_op)(const SwitchBufferOpArgs *args);
    int32_t (*draw_glyph)(const SwitchGlyphArgs *args);
    int32_t (*lzss_decode)(const SwitchLzssArgs *args);
    void (*agf_convert)(const SwitchAgfConvertArgs *args);
    int32_t (*png_decode)(SwitchPngDecodeArgs *args);
    int32_t (*surface_op)(const SwitchSurfaceOpArgs *args);
    void (*configure_engine_thread)(void);
    int32_t (*lower_leaf)(const SwitchLeafArgs *args);
} SwitchNativeAccelTable;

#define SWITCH_NATIVE_ACCEL_ABI_VERSION 4

// Single-pointer accel entry points (fast MINT_CALLI_NAT_FAST ABI).
void switch_accel_blit_rgba(const SwitchBlitArgs *args);
void switch_accel_fill_rgba(const SwitchFillArgs *args);
void switch_accel_draw_polygon(const SwitchPolygonArgs *args);
int32_t switch_accel_buffer_op(const SwitchBufferOpArgs *args);
int32_t switch_accel_draw_glyph(const SwitchGlyphArgs *args);
int32_t switch_accel_lzss_decode(const SwitchLzssArgs *args);
void switch_accel_agf_convert(const SwitchAgfConvertArgs *args);
int32_t switch_accel_png_decode(SwitchPngDecodeArgs *args);
int32_t switch_accel_surface_op(const SwitchSurfaceOpArgs *args);
int32_t switch_accel_lower_leaf(const SwitchLeafArgs *args);

// Direct functions retained for C callers & unit tests.
void switch_raster_set_clip_rect(int enabled, int x0, int y0, int x1, int y1);

void switch_raster_blit_rgba(
    uint8_t *dst, int dst_w, int dst_h,
    const uint8_t *src, int src_w, int src_h,
    int src_x, int src_y, int width, int height,
    double m_xx, double m_xy, double m_yx, double m_yy, double m_tx, double m_ty,
    int64_t tint, float tint_strength, float opacity,
    int multiply_tint, int blend);

void switch_raster_fill_rgba(
    uint8_t *dst, int dst_w, int dst_h,
    int width, int height,
    double m_xx, double m_xy, double m_yx, double m_yy, double m_tx, double m_ty,
    int64_t color, float opacity);

void switch_raster_bake_colorkey(uint8_t *px, int length, int64_t color_key);

void switch_raster_blend_transition(uint8_t *target, const uint8_t *source, int length, int alpha);

// Present RGBA8 canvas directly into the Switch linear framebuffer, optional crosshair & FPS HUD.
void switch_raster_present_rgba(
    uint8_t *fb_pixels, int fb_w, int fb_h, int fb_stride,
    const uint8_t *src_pixels, int src_w, int src_h,
    int vp_x, int vp_y, int vp_w, int vp_h,
    int cursor_visible, int pointer_x, int pointer_y);

// Invalidates cached letterbox-cleared framebuffer tracking (call after full-screen SDL overlay).
void switch_raster_present_reset_letterbox_cache(void);
// Invalidates cached letterbox-cleared state for a single framebuffer (or all if fb == NULL).
void switch_raster_present_invalidate_letterbox(const uint8_t *fb);

// Lightweight 5x7 bitmap ASCII HUD pill rendered directly into RGBA8 framebuffer.
void switch_raster_draw_hud_text(
    uint8_t *fb_pixels, int fb_w, int fb_h, int fb_stride,
    int x, int y, const char *text);

#endif
