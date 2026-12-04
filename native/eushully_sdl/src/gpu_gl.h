#ifndef EUSHULLY_GPU_GL_H
#define EUSHULLY_GPU_GL_H

#include "ome_abi.h"
#include <stdint.h>

#ifdef __cplusplus
extern "C" {
#endif

// Initialize GLES 3.0 (Android) / OpenGL 3.3 Core (Desktop) renderer on the current SDL GL context.
// Returns 0 on success, non-zero on failure (caller falls back to software SDL_Renderer).
int  gpu_gl_init(void);
void gpu_gl_shutdown(void);
void gpu_gl_handle_context_lost(void);
int  gpu_gl_check_context_lost(void);
int  gpu_gl_validate_context(void);
void gpu_gl_mark_context_lost(void);
void gpu_gl_flush_before_background(void);

// OmeHostCallbacks GPU hooks (invoked on the main SDL thread with active GL context).
// gpu_gl_tex_upload returns 1 on success, 0 on GL/OOM/context failure.
int  gpu_gl_tex_upload(uint64_t tex_id, int w, int h, const uint8_t* rgba, int is_update);
void gpu_gl_tex_delete(uint64_t tex_id);
void gpu_gl_submit_frame(const OmeGpuFrame* frame);

// Present the persistent canvas FBO onto the default framebuffer (0) with forced alpha=1.0.
// vp_x/vp_y/vp_w/vp_h are in SDL top-down drawable coordinates; win_w/win_h are drawable dimensions.
// Returns 0 on success, -1 if GL/EGL context was lost.
int  gpu_gl_present(int win_w, int win_h, int vp_x, int vp_y, int vp_w, int vp_h);

// Read back the persistent canvas FBO into a top-down RGBA8 buffer (w * h * 4 bytes) for --shot.
// Returns 0 on success, non-zero if canvas FBO does not match (w, h) or has no frame yet.
int  gpu_gl_read_canvas(uint8_t* out_rgba, int w, int h);

#ifdef __cplusplus
}
#endif

#endif // EUSHULLY_GPU_GL_H
