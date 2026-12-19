#ifndef EUSHULLY_SWITCH_HOST_H
#define EUSHULLY_SWITCH_HOST_H

#include <stdint.h>

#define EUSHULLY_SD_ROOT "/switch/eushullyhub"
#define EUSHULLY_GAMES EUSHULLY_SD_ROOT "/games"
#define EUSHULLY_SAVES EUSHULLY_SD_ROOT "/saves"
#define EUSHULLY_SAVE_ZIPS EUSHULLY_SD_ROOT "/save-zips"
#define EUSHULLY_FONTS EUSHULLY_SD_ROOT "/fonts"
#define EUSHULLY_RUNTIME EUSHULLY_SD_ROOT "/runtime"
#define EUSHULLY_ONLINE_TERMS "online-terms"
#define EUSHULLY_ONLINE_TERMS_VERSION 1

enum { SWITCH_VIDEO_WIDTH = 1280, SWITCH_VIDEO_HEIGHT = 720 };
struct SDL_Surface;
struct SDL_Surface *eushully_switch_video_surface(void);
void eushully_switch_video_present(const struct SDL_Surface *surface);
void eushully_switch_video_present_rgba(const uint8_t *pixels, int src_w, int src_h,
                                        int vp_x, int vp_y, int vp_w, int vp_h,
                                        int cursor_visible, int pointer_x, int pointer_y,
                                        const char *hud_text);
void eushully_switch_video_close(void);
void eushully_switch_video_get_size(int *out_w, int *out_h);
int  eushully_switch_video_sync_mode(void);
void eushully_switch_video_mark_mode_dirty(void);

int eushully_switch_engine_main(int argc, char **argv);
int eushully_switch_bind_engine(const char *assembly_path);
int eushully_switch_get_accel_mask(void);
enum { SAVE_LIST, SAVE_DELETE, SAVE_EXPORT, SAVE_IMPORT, SAVE_RESTORE };
int switch_save_action(int action, const char *game, const char *name, char *out, int cap);
typedef int (*SwitchProgress)(int phase, int percent);
int switch_import_action(const char *source, char *out, int cap, SwitchProgress progress);
enum { PATCH_STATUS, PATCH_APPLY, PATCH_RESTORE };
enum { PATCH_HAS_ZIP = 1, PATCH_HAS_BACKUP = 2 };
int switch_patch_action(int action, const char *game, char *out, int cap);
int switch_online_action(int action, const char *id, char *out, int cap, SwitchProgress progress);
int switch_update_check(char *out, int cap, SwitchProgress progress);
int switch_fetch_release(const char *url, char *data, int cap, int *length, SwitchProgress progress);
int switch_translate_mirror_release_json(const char *mirror_json, int mirror_len,
                                         char *out, int out_cap, char out_sha[41]);
int switch_synthesize_compare_json(const char *compare_url, const char *mirror_sha,
                                   char *out, int out_cap);
int eushully_request_screenshot(const char *path);
int eushully_poll_screenshot_result(void);
typedef struct {
    const char *url, *path;
    int64_t offset, limit;
    int retry;
} SwitchDownload;
int switch_http_fetch(SwitchDownload *downloads, int count, int64_t base, int64_t total,
                      SwitchProgress update, char *error, int cap);
int switch_file_sha256(const char *path, const uint8_t *expected, SwitchProgress update);
int switch_modifier_profile(const char *path, char *out, int cap);
int switch_detect_codepage(const char *path);
int switch_remember_save_folder(const char *game, const char *id, char *out, int cap);
typedef struct {
    const char *title;
    const char *detail;
} SwitchPickerNotice;

int eushully_switch_pick_game(char *name, int name_cap, int *codepage, SwitchPickerNotice notice);
int eushully_switch_main_loop(void);
void eushully_switch_request_fatal_error(const char *detail);
void eushully_switch_set_paused(int paused);

#endif
