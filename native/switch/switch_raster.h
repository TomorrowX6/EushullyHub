#ifndef EUSHULLY_SWITCH_RASTER_H
#define EUSHULLY_SWITCH_RASTER_H

#include <stdint.h>

#ifdef __cplusplus
extern "C" {
#endif

// BlendKind values matching Ome.Engine.Devices.BlendKind:
// 0=Opaque, 1=Alpha, 2=Additive, 3=Subtractive, 4=Copy, 5=CopyAll
enum {
    SWITCH_BLEND_OPAQUE      = 0,
    SWITCH_BLEND_ALPHA       = 1,
    SWITCH_BLEND_ADDITIVE    = 2,
    SWITCH_BLEND_SUBTRACTIVE = 3,
    SWITCH_BLEND_COPY        = 4,
    SWITCH_BLEND_COPY_ALL    = 5,
};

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

// Present RGBA8888 canvas pixels directly into a linear RGBA8888 framebuffer,
// handling 1:1 copy or nearest-neighbor viewport scaling, letterbox/pillarbox
// black clearing, and optional Switch virtual crosshair overlay in a single pass.
void switch_raster_present_rgba(
    uint8_t *fb_pixels, int fb_w, int fb_h, int fb_stride,
    const uint8_t *src_pixels, int src_w, int src_h,
    int vp_x, int vp_y, int vp_w, int vp_h,
    int cursor_visible, int pointer_x, int pointer_y);

#ifdef __cplusplus
}
#endif

#endif
