#ifndef EUSHULLY_OME_ABI_H
#define EUSHULLY_OME_ABI_H

#include <stdint.h>

#ifdef __cplusplus
extern "C" {
#endif

// ---- GPU Renderer ABI (v2) ----
#define OME_BLEND_OPAQUE      0
#define OME_BLEND_ALPHA       1
#define OME_BLEND_ADDITIVE    2
#define OME_BLEND_SUBTRACTIVE 3
#define OME_BLEND_COPY        4
#define OME_BLEND_COPY_ALL    5

#define OME_FILTER_NEAREST    0
#define OME_FILTER_LINEAR     1

#define OME_CMD_QUADS         0
#define OME_CMD_POLYGON       1

#define OME_TRANS_NONE        0
#define OME_TRANS_FADE        1
#define OME_TRANS_PATTERNED   2
#define OME_TRANS_MOSAIC      3

// ---- Global Variable Scanner Modes ----
#define OME_SCAN_RESET          0
#define OME_SCAN_FIRST_EXACT    1
#define OME_SCAN_NEXT_EXACT     2
#define OME_SCAN_NEXT_CHANGED   3
#define OME_SCAN_NEXT_UNCHANGED 4
#define OME_SCAN_NEXT_INCREASED 5
#define OME_SCAN_NEXT_DECREASED 6
#define OME_SCAN_REFRESH        7

typedef struct {
    float x, y;
    float u, v;
    float mr, mg, mb, ma;
    float lr, lg, lb, ls;
} OmeGpuQuadVertex;

typedef struct {
    float x, y;
    float u, v;
    float r, g, b, a;
} OmeGpuPolyVertex;

typedef struct {
    uint64_t tex0;
    uint64_t tex1;
    uint32_t kind;
    uint32_t blend;
    uint32_t filter;
    uint32_t offset;
    uint32_t count;
    uint32_t _pad;
} OmeGpuDrawCmd;

typedef struct {
    int32_t left;
    int32_t top;
    int32_t right;
    int32_t bottom;
} OmeGpuRect;

typedef struct {
    int32_t  canvas_w;
    int32_t  canvas_h;
    uint32_t background_rgb;
    int32_t  preserve_existing;

    const OmeGpuQuadVertex* quad_verts;
    int32_t  quad_vert_count;
    int32_t  _pad0;

    const OmeGpuPolyVertex* poly_verts;
    int32_t  poly_vert_count;
    int32_t  _pad1;

    const OmeGpuDrawCmd* cmds;
    int32_t  cmd_count;
    int32_t  target_cmd_count;

    int32_t  transition_kind;
    uint32_t transition_overlay_rgb;
    int32_t  transition_alpha;
    int32_t  transition_mosaic_dot;

    const OmeGpuRect* reveal_rects;
    int32_t  reveal_rect_count;
    int32_t  _pad2;
} OmeGpuFrame;

typedef struct {
    void (*log_msg)(int level, const char* msg);

    void (*audio_load)(int channel, int bus, const uint8_t* data, int len, int encoding, const char* name);
    void (*audio_play)(int channel, int loop, float volume_db, int play_id);
    void (*audio_stop)(int channel);
    void (*audio_unload)(int channel);
    void (*audio_set_paused)(int channel, int paused);
    void (*audio_set_volume)(int channel, float volume_db);
    void (*audio_set_bus_volume)(int bus, float volume_db);
    void (*audio_set_bus_muted)(int bus, int muted);
    int  (*audio_poll_ended)(int* out_channel, int* out_play_id);

    int  (*font_register_memory)(const char* face_name, const uint8_t* data, int len);
    // Returns 1 on success, 0 on failure, or -2 if out_cov_cap is too small (with *out_width/*out_height set).
    int  (*font_rasterize)(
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
    );

    void (*cursor_set)(const uint8_t* rgba, int w, int h, int hotspot_x, int hotspot_y);
    void (*cursor_clear)(void);
    void (*cursor_warp)(int x, int y);

    void (*window_set_mode)(int windowed);
    void (*dialog_message)(const char* title, const char* body, int is_error);
    int  (*dialog_text_entry)(const char* prompt, const char* initial_utf8, int max_bytes, char* out_buf, int out_buf_cap);

    // Optional GPU renderer callbacks (NULL = software ReferenceRenderer fallback)
    int  (*gpu_tex_upload)(uint64_t tex_id, int w, int h, const uint8_t* rgba, int is_update);
    void (*gpu_tex_delete)(uint64_t tex_id);
    void (*gpu_submit_frame)(const OmeGpuFrame* frame);

    // Optional AI live text capture & in-place translation callbacks (NULL = disabled)
    void (*ai_text_captured)(int kind, const char* utf8, int len);
    int  (*ai_translate_sync)(const char* utf8, int len, int cache_only, char* out_buf, int out_cap);
    void (*ai_prefetch_batch)(const char* payload_utf8, int len, int blocking);
} OmeHostCallbacks;

typedef struct {
    void* (*open)(int sample_rate, int bus, int muted);
    void (*close)(void* stream);
    void (*resume)(void* stream, int resumed);
    int (*free_frames)(void* stream);
    int (*push)(void* stream, const float* stereo, int frames);
    double (*heard)(void* stream);
    int (*underruns)(void* stream);
    void (*rate)(void* stream, double rate);
} OmeMovieAudioCallbacks;

typedef struct {
    const char* game_root;
    const char* save_dir;
    const char* game_id;
    const char* font_dirs;
    int code_page;
    int selftest;
    float initial_speed;
} OmeCreateConfig;

int   ome_version(void);
uint32_t ome_movie_backend_version(void);
int   ome_probe_game(const char* game_root, char* out_json, int out_cap);
int   ome_create(const OmeCreateConfig* cfg, const OmeHostCallbacks* cbs, char* out_err, int out_err_cap);
int   ome_create_with_movies(const OmeCreateConfig* cfg, const OmeHostCallbacks* cbs,
                             const OmeMovieAudioCallbacks* audio, char* out_err, int out_err_cap);
void  ome_get_canvas_size(int* out_w, int* out_h);
int   ome_get_game_title(char* out_buf, int out_cap);
/* Returns 1 if a new frame rendered, 2 if an active script burst/redraw retry is in progress, 0 if idle, <0 on exit/error. */
int   ome_step_frame(int timeout_ms, const uint8_t** out_pixels, int* out_w, int* out_h);

void  ome_input_pointer_move(int x, int y);
void  ome_input_mouse_button(int button, int pressed, int x, int y);
void  ome_input_touch_button(int button, int pressed, int x, int y);
void  ome_input_cancel_touch(void);
void  ome_input_mouse_wheel(int delta);
void  ome_input_mouse_hwheel(int delta);
void  ome_input_key(int win32_vk, int pressed);
void  ome_input_joy_button(int button, int pressed);
void  ome_input_joy_pov(int pov_hundredths_deg);
void  ome_input_joy_axis(int axis, float value);

void  ome_set_speed(float speed);
float ome_get_speed(void);
void  ome_set_ctrl_skip(int held);
void  ome_request_return_to_title(void);
void  ome_request_redraw(void);
void  ome_gpu_reset_textures(void);
void  ome_trim_memory(int level);
void  ome_flush_saves(void);
void  ome_get_step_timings(int *lower_us, int *draw_us);
int   ome_is_waiting(void);
int   ome_is_modal_movie_playing(void);
void  ome_set_movies_paused(int paused);
int   ome_get_step_count(int64_t* out_steps);
int   ome_get_last_error(char* out_buf, int out_cap);

int   ome_read_global_int(int addr, int64_t* out_val);
int   ome_write_global_int(int addr, int64_t val);
int   ome_read_global_string(int addr, char* out_utf8, int out_cap);
int   ome_read_global_int_batch(const int* addrs, int count, int64_t* out_vals);
int   ome_write_global_int_batch(const int* addrs, const int64_t* vals, int count);
int   ome_query_items_json(int name_base, int name_stride, int name_offset,
                           int stock_base, int cat_base, int aux_base, int aux2_base,
                           int min_id, int max_id, char* out_json, int out_cap);
int   ome_get_saved_int_limit(void);
int   ome_scan_global_ints(int mode, int64_t target_value, int max_addr,
                           int* out_addrs, int64_t* out_vals, int max_results);

void  ome_set_ai_capture_enabled(int enabled);
void  ome_set_ai_inject_enabled(int enabled, int prefer_sc);

void  ome_destroy(void);

#ifdef __cplusplus
}
#endif

#endif // EUSHULLY_OME_ABI_H
