#ifndef EUSHULLY_OME_ABI_H
#define EUSHULLY_OME_ABI_H

#include <stdint.h>

#ifdef __cplusplus
extern "C" {
#endif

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
} OmeHostCallbacks;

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
int   ome_probe_game(const char* game_root, char* out_json, int out_cap);
int   ome_create(const OmeCreateConfig* cfg, const OmeHostCallbacks* cbs, char* out_err, int out_err_cap);
void  ome_get_canvas_size(int* out_w, int* out_h);
int   ome_get_game_title(char* out_buf, int out_cap);
int   ome_step_frame(int timeout_ms, const uint8_t** out_pixels, int* out_w, int* out_h);

void  ome_input_pointer_move(int x, int y);
void  ome_input_mouse_button(int button, int pressed, int x, int y);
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
int   ome_is_waiting(void);
int   ome_get_step_count(int64_t* out_steps);
int   ome_get_last_error(char* out_buf, int out_cap);

int   ome_read_global_int(int addr, int64_t* out_val);
int   ome_write_global_int(int addr, int64_t val);

void  ome_destroy(void);

#ifdef __cplusplus
}
#endif

#endif // EUSHULLY_OME_ABI_H
