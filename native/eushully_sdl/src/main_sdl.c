#include "ome_abi.h"
#include "audio_mixer.h"
#include "font_ft.h"
#include "keymap_vk.h"

#include <SDL.h>
#include <stdio.h>
#include <stdlib.h>
#include <string.h>

#ifdef __ANDROID__
#include <android/log.h>
#define LOGI(...) __android_log_print(ANDROID_LOG_INFO, "EushullySDL", __VA_ARGS__)
#define LOGW(...) __android_log_print(ANDROID_LOG_WARN, "EushullySDL", __VA_ARGS__)
#define LOGE(...) __android_log_print(ANDROID_LOG_ERROR, "EushullySDL", __VA_ARGS__)
#else
#define LOGI(...) do { fprintf(stdout, "[I] " __VA_ARGS__); fputc('\n', stdout); fflush(stdout); } while (0)
#define LOGW(...) do { fprintf(stderr, "[W] " __VA_ARGS__); fputc('\n', stderr); fflush(stderr); } while (0)
#define LOGE(...) do { fprintf(stderr, "[E] " __VA_ARGS__); fputc('\n', stderr); fflush(stderr); } while (0)
#endif

static SDL_Window* g_window = NULL;
static SDL_Renderer* g_renderer = NULL;
static SDL_Texture* g_texture = NULL;
static int g_canvas_w = 800;
static int g_canvas_h = 600;
static SDL_Rect g_viewport = { 0, 0, 800, 600 };
static volatile int g_running = 1;
static int g_headless = 0;

static void cb_log_msg(int level, const char* msg) {
    if (!msg) return;
    if (level >= 2) LOGE("%s", msg);
    else if (level == 1) LOGW("%s", msg);
    else LOGI("%s", msg);
}

static void cb_cursor_set(const uint8_t* rgba, int w, int h, int hx, int hy) {
    (void)rgba; (void)w; (void)h; (void)hx; (void)hy;
    // Custom OS cursor optional on desktop; touch/virtual cursor handled by hub on mobile.
}

static void cb_cursor_clear(void) {}
static void cb_cursor_warp(int x, int y) { (void)x; (void)y; }

static void cb_window_set_mode(int windowed) {
    if (!g_window || g_headless) return;
    SDL_SetWindowFullscreen(g_window, windowed ? 0 : SDL_WINDOW_FULLSCREEN_DESKTOP);
}

static void cb_dialog_message(const char* title, const char* body, int is_error) {
    LOGI("[dialog] %s: %s", title ? title : "", body ? body : "");
    if (!g_headless && g_window) {
        SDL_ShowSimpleMessageBox(
            is_error ? SDL_MESSAGEBOX_ERROR : SDL_MESSAGEBOX_INFORMATION,
            title ? title : "EushullyHub",
            body ? body : "",
            g_window);
    }
}

static int cb_dialog_text_entry(const char* prompt, const char* initial_utf8, int max_bytes,
                                char* out_buf, int out_buf_cap) {
    (void)prompt; (void)max_bytes;
    if (out_buf && out_buf_cap > 0) {
        snprintf(out_buf, (size_t)out_buf_cap, "%s", initial_utf8 ? initial_utf8 : "");
    }
    return 1;
}

static void compute_viewport(int win_w, int win_h) {
    if (win_w <= 0 || win_h <= 0 || g_canvas_w <= 0 || g_canvas_h <= 0) return;
    double scale_x = (double)win_w / (double)g_canvas_w;
    double scale_y = (double)win_h / (double)g_canvas_h;
    double scale = scale_x < scale_y ? scale_x : scale_y;
    int dst_w = (int)(g_canvas_w * scale + 0.5);
    int dst_h = (int)(g_canvas_h * scale + 0.5);
    g_viewport.x = (win_w - dst_w) / 2;
    g_viewport.y = (win_h - dst_h) / 2;
    g_viewport.w = dst_w > 0 ? dst_w : 1;
    g_viewport.h = dst_h > 0 ? dst_h : 1;
}

static void map_window_to_canvas(int wx, int wy, int* cx, int* cy) {
    double nx = (double)(wx - g_viewport.x) / (double)g_viewport.w;
    double ny = (double)(wy - g_viewport.y) / (double)g_viewport.h;
    int x = (int)(nx * g_canvas_w);
    int y = (int)(ny * g_canvas_h);
    if (x < 0) x = 0;
    if (x >= g_canvas_w) x = g_canvas_w - 1;
    if (y < 0) y = 0;
    if (y >= g_canvas_h) y = g_canvas_h - 1;
    *cx = x;
    *cy = y;
}

static void save_rgba_bmp(const char* path, const uint8_t* rgba, int w, int h) {
    if (!path || !rgba || w <= 0 || h <= 0) return;
    SDL_Surface* surf = SDL_CreateRGBSurfaceWithFormatFrom(
        (void*)rgba, w, h, 32, w * 4, SDL_PIXELFORMAT_ABGR8888);
    if (!surf) {
        LOGE("[shot] surface create failed: %s", SDL_GetError());
        return;
    }
    if (SDL_SaveBMP(surf, path) == 0) {
        LOGI("[shot] saved %dx%d BMP -> %s", w, h, path);
    } else {
        LOGE("[shot] SDL_SaveBMP failed: %s", SDL_GetError());
    }
    SDL_FreeSurface(surf);
}

void eushully_sdl_request_quit(void) {
    g_running = 0;
}

int main(int argc, char** argv) {
    OmeCreateConfig cfg;
    memset(&cfg, 0, sizeof(cfg));
    cfg.code_page = 932;
    cfg.initial_speed = 1.0f;

    const char* shot_path = NULL;
    const char* shot_dir = NULL;
    int shot_every = 30;
    int auto_click_every = 0;
    int click_at_frame = -1, click_x = 0, click_y = 0;
    int max_frames = 0;
    int probe_only = 0;

    for (int i = 1; i < argc; i++) {
        if (strcmp(argv[i], "--game-root") == 0 && i + 1 < argc) cfg.game_root = argv[++i];
        else if (strcmp(argv[i], "--save-dir") == 0 && i + 1 < argc) cfg.save_dir = argv[++i];
        else if (strcmp(argv[i], "--game") == 0 && i + 1 < argc) cfg.game_id = argv[++i];
        else if (strcmp(argv[i], "--font-dir") == 0 && i + 1 < argc) cfg.font_dirs = argv[++i];
        else if (strcmp(argv[i], "--codepage") == 0 && i + 1 < argc) cfg.code_page = atoi(argv[++i]);
        else if (strcmp(argv[i], "--speed") == 0 && i + 1 < argc) cfg.initial_speed = (float)atof(argv[++i]);
        else if (strcmp(argv[i], "--selftest") == 0) cfg.selftest = 1;
        else if (strcmp(argv[i], "--headless") == 0) g_headless = 1;
        else if (strcmp(argv[i], "--probe") == 0) probe_only = 1;
        else if (strcmp(argv[i], "--shot") == 0 && i + 1 < argc) shot_path = argv[++i];
        else if (strcmp(argv[i], "--shot-dir") == 0 && i + 1 < argc) shot_dir = argv[++i];
        else if (strcmp(argv[i], "--shot-every") == 0 && i + 1 < argc) shot_every = atoi(argv[++i]);
        else if (strcmp(argv[i], "--auto-click") == 0 && i + 1 < argc) auto_click_every = atoi(argv[++i]);
        else if (strcmp(argv[i], "--click-at") == 0 && i + 1 < argc) {
            sscanf(argv[++i], "%d:%d:%d", &click_at_frame, &click_x, &click_y);
        }
        else if (strcmp(argv[i], "--max-frames") == 0 && i + 1 < argc) max_frames = atoi(argv[++i]);
        else if (argv[i][0] != '-' && !cfg.game_root) cfg.game_root = argv[i];
    }

    LOGI("EushullyHub Native SDL2 Runner (OME ABI v%d)", ome_version());

    if (probe_only) {
        if (!cfg.game_root) {
            LOGE("--probe requires --game-root <dir>");
            return 2;
        }
        char json[2048];
        int rc = ome_probe_game(cfg.game_root, json, sizeof(json));
        printf("%s\n", json);
        return rc == 0 ? 0 : 1;
    }

    Uint32 sdl_flags = g_headless ? SDL_INIT_EVENTS : (SDL_INIT_VIDEO | SDL_INIT_AUDIO | SDL_INIT_GAMECONTROLLER);
    if (SDL_Init(sdl_flags) != 0) {
        LOGE("SDL_Init failed: %s", SDL_GetError());
        return 1;
    }

    eushully_font_init(cfg.font_dirs);
    if (!g_headless) {
        eushully_audio_init();
    }

    OmeHostCallbacks cbs;
    memset(&cbs, 0, sizeof(cbs));
    cbs.log_msg = cb_log_msg;
    cbs.audio_load = eushully_audio_load;
    cbs.audio_play = eushully_audio_play;
    cbs.audio_stop = eushully_audio_stop;
    cbs.audio_unload = eushully_audio_unload;
    cbs.audio_set_paused = eushully_audio_set_paused;
    cbs.audio_set_volume = eushully_audio_set_volume;
    cbs.audio_set_bus_volume = eushully_audio_set_bus_volume;
    cbs.audio_set_bus_muted = eushully_audio_set_bus_muted;
    cbs.audio_poll_ended = eushully_audio_poll_ended;
    cbs.font_register_memory = eushully_font_register_memory;
    cbs.font_rasterize = eushully_font_rasterize;
    cbs.cursor_set = cb_cursor_set;
    cbs.cursor_clear = cb_cursor_clear;
    cbs.cursor_warp = cb_cursor_warp;
    cbs.window_set_mode = cb_window_set_mode;
    cbs.dialog_message = cb_dialog_message;
    cbs.dialog_text_entry = cb_dialog_text_entry;

    char err_buf[2048] = { 0 };
    if (ome_create(&cfg, &cbs, err_buf, sizeof(err_buf)) != 0) {
        LOGE("ome_create failed: %s", err_buf);
        if (!g_headless) {
            SDL_ShowSimpleMessageBox(SDL_MESSAGEBOX_ERROR, "EushullyHub", err_buf, NULL);
        }
        eushully_audio_shutdown();
        eushully_font_shutdown();
        SDL_Quit();
        return 2;
    }

    ome_get_canvas_size(&g_canvas_w, &g_canvas_h);
    char title_buf[256] = "EushullyHub";
    ome_get_game_title(title_buf, sizeof(title_buf));
    LOGI("Game started: %s (%dx%d)", title_buf, g_canvas_w, g_canvas_h);

    if (!g_headless) {
        SDL_SetHint(SDL_HINT_RENDER_SCALE_QUALITY, "linear");
        SDL_SetHint(SDL_HINT_TOUCH_MOUSE_EVENTS, "0");
        Uint32 win_flags = SDL_WINDOW_SHOWN | SDL_WINDOW_RESIZABLE | SDL_WINDOW_ALLOW_HIGHDPI;
#ifdef __ANDROID__
        win_flags |= SDL_WINDOW_FULLSCREEN;
#endif
        g_window = SDL_CreateWindow(title_buf, SDL_WINDOWPOS_CENTERED, SDL_WINDOWPOS_CENTERED,
                                    g_canvas_w, g_canvas_h, win_flags);
        if (!g_window) {
            LOGE("SDL_CreateWindow failed: %s", SDL_GetError());
            ome_destroy();
            eushully_audio_shutdown();
            eushully_font_shutdown();
            SDL_Quit();
            return 3;
        }
        g_renderer = SDL_CreateRenderer(g_window, -1, SDL_RENDERER_ACCELERATED | SDL_RENDERER_PRESENTVSYNC);
        if (!g_renderer) {
            g_renderer = SDL_CreateRenderer(g_window, -1, SDL_RENDERER_SOFTWARE);
        }
        g_texture = SDL_CreateTexture(g_renderer, SDL_PIXELFORMAT_ABGR8888,
                                      SDL_TEXTUREACCESS_STREAMING, g_canvas_w, g_canvas_h);
        int rw = g_canvas_w, rh = g_canvas_h;
        SDL_GetRendererOutputSize(g_renderer, &rw, &rh);
        compute_viewport(rw, rh);
    }

    g_running = 1;
    int frame_count = 0;
    int shot_saved = 0;
    int active_fingers = 0;
    int two_finger_gesture = 0;
    int last_touch_x = 0, last_touch_y = 0;

    while (g_running) {
        SDL_Event ev;
        while (!g_headless && SDL_PollEvent(&ev)) {
            switch (ev.type) {
                case SDL_QUIT:
                case SDL_APP_TERMINATING:
                    g_running = 0;
                    break;
                case SDL_WINDOWEVENT:
                    if (ev.window.event == SDL_WINDOWEVENT_SIZE_CHANGED ||
                        ev.window.event == SDL_WINDOWEVENT_RESIZED ||
                        ev.window.event == SDL_WINDOWEVENT_EXPOSED) {
                        int rw = 0, rh = 0;
                        SDL_GetRendererOutputSize(g_renderer, &rw, &rh);
                        compute_viewport(rw, rh);
                        ome_request_redraw();
                    }
                    break;
                case SDL_MOUSEMOTION: {
                    int cx, cy;
                    int win_w = 1, win_h = 1, out_w = 1, out_h = 1;
                    SDL_GetWindowSize(g_window, &win_w, &win_h);
                    SDL_GetRendererOutputSize(g_renderer, &out_w, &out_h);
                    int sx = (int)((double)ev.motion.x * out_w / win_w);
                    int sy = (int)((double)ev.motion.y * out_h / win_h);
                    map_window_to_canvas(sx, sy, &cx, &cy);
                    ome_input_pointer_move(cx, cy);
                    break;
                }
                case SDL_MOUSEBUTTONDOWN:
                case SDL_MOUSEBUTTONUP: {
                    if (ev.button.button == SDL_BUTTON_LEFT || ev.button.button == SDL_BUTTON_RIGHT) {
                        int cx, cy;
                        int win_w = 1, win_h = 1, out_w = 1, out_h = 1;
                        SDL_GetWindowSize(g_window, &win_w, &win_h);
                        SDL_GetRendererOutputSize(g_renderer, &out_w, &out_h);
                        int sx = (int)((double)ev.button.x * out_w / win_w);
                        int sy = (int)((double)ev.button.y * out_h / win_h);
                        map_window_to_canvas(sx, sy, &cx, &cy);
                        int btn = (ev.button.button == SDL_BUTTON_LEFT) ? 0 : 1;
                        ome_input_mouse_button(btn, ev.type == SDL_MOUSEBUTTONDOWN ? 1 : 0, cx, cy);
                    }
                    break;
                }
                case SDL_MOUSEWHEEL:
                    if (ev.wheel.y != 0) ome_input_mouse_wheel(ev.wheel.y * 120);
                    if (ev.wheel.x != 0) ome_input_mouse_hwheel(ev.wheel.x * 120);
                    break;
                case SDL_FINGERDOWN: {
                    int out_w = 1, out_h = 1;
                    SDL_GetRendererOutputSize(g_renderer, &out_w, &out_h);
                    int sx = (int)(ev.tfinger.x * out_w);
                    int sy = (int)(ev.tfinger.y * out_h);
                    map_window_to_canvas(sx, sy, &last_touch_x, &last_touch_y);
                    active_fingers++;
                    if (active_fingers == 1) {
                        two_finger_gesture = 0;
                        ome_input_pointer_move(last_touch_x, last_touch_y);
                        ome_input_mouse_button(0, 1, last_touch_x, last_touch_y);
                    } else if (active_fingers == 2) {
                        two_finger_gesture = 1;
                        ome_input_mouse_button(0, 0, last_touch_x, last_touch_y);
                        ome_input_mouse_button(1, 1, last_touch_x, last_touch_y);
                    }
                    break;
                }
                case SDL_FINGERMOTION: {
                    int out_w = 1, out_h = 1;
                    SDL_GetRendererOutputSize(g_renderer, &out_w, &out_h);
                    int sx = (int)(ev.tfinger.x * out_w);
                    int sy = (int)(ev.tfinger.y * out_h);
                    map_window_to_canvas(sx, sy, &last_touch_x, &last_touch_y);
                    ome_input_pointer_move(last_touch_x, last_touch_y);
                    break;
                }
                case SDL_FINGERUP: {
                    int out_w = 1, out_h = 1;
                    SDL_GetRendererOutputSize(g_renderer, &out_w, &out_h);
                    int sx = (int)(ev.tfinger.x * out_w);
                    int sy = (int)(ev.tfinger.y * out_h);
                    map_window_to_canvas(sx, sy, &last_touch_x, &last_touch_y);
                    if (active_fingers > 0) active_fingers--;
                    if (two_finger_gesture) {
                        if (active_fingers == 0) {
                            ome_input_mouse_button(1, 0, last_touch_x, last_touch_y);
                            two_finger_gesture = 0;
                        }
                    } else if (active_fingers == 0) {
                        ome_input_mouse_button(0, 0, last_touch_x, last_touch_y);
                    }
                    break;
                }
                case SDL_KEYDOWN:
                case SDL_KEYUP: {
                    if (!ev.key.repeat) {
                        int vk = sdl_scancode_to_win32_vk(ev.key.keysym.scancode);
                        if (vk != 0) ome_input_key(vk, ev.type == SDL_KEYDOWN ? 1 : 0);
                    }
                    break;
                }
                case SDL_CONTROLLERBUTTONDOWN:
                case SDL_CONTROLLERBUTTONUP:
                    ome_input_joy_button(ev.cbutton.button, ev.type == SDL_CONTROLLERBUTTONDOWN ? 1 : 0);
                    break;
                case SDL_CONTROLLERAXISMOTION:
                    ome_input_joy_axis(ev.caxis.axis, (float)ev.caxis.value / 32767.0f);
                    break;
                default:
                    break;
            }
        }

        const uint8_t* pixels = NULL;
        int fw = 0, fh = 0;
        if (click_at_frame > 0 && frame_count == click_at_frame) {
            ome_input_pointer_move(click_x, click_y);
            ome_input_mouse_button(0, 1, click_x, click_y);
        } else if (click_at_frame > 0 && frame_count == click_at_frame + 2) {
            ome_input_mouse_button(0, 0, click_x, click_y);
        }
        if (auto_click_every > 0 && frame_count > 0 && (frame_count % auto_click_every) == 0) {
            ome_input_mouse_button(0, 1, 400, 300);
        } else if (auto_click_every > 0 && frame_count > 2 && (frame_count % auto_click_every) == 2) {
            ome_input_mouse_button(0, 0, 400, 300);
        }
        int rc = ome_step_frame(16, &pixels, &fw, &fh);
        if (rc == 1 && pixels != NULL) {
            if (shot_path && !shot_saved) {
                save_rgba_bmp(shot_path, pixels, fw, fh);
                shot_saved = 1;
                if (g_headless && !shot_dir) {
                    g_running = 0;
                }
            }
            if (shot_dir && shot_every > 0 && (frame_count % shot_every) == 0) {
                char out_f[512];
                snprintf(out_f, sizeof(out_f), "%s/frame_%04d.bmp", shot_dir, frame_count);
                save_rgba_bmp(out_f, pixels, fw, fh);
            }
            if (!g_headless && g_renderer && g_texture) {
                if (fw != g_canvas_w || fh != g_canvas_h) {
                    g_canvas_w = fw;
                    g_canvas_h = fh;
                    SDL_DestroyTexture(g_texture);
                    g_texture = SDL_CreateTexture(g_renderer, SDL_PIXELFORMAT_ABGR8888,
                                                  SDL_TEXTUREACCESS_STREAMING, g_canvas_w, g_canvas_h);
                    int rw = 0, rh = 0;
                    SDL_GetRendererOutputSize(g_renderer, &rw, &rh);
                    compute_viewport(rw, rh);
                }
                SDL_UpdateTexture(g_texture, NULL, pixels, fw * 4);
                SDL_SetRenderDrawColor(g_renderer, 0, 0, 0, 255);
                SDL_RenderClear(g_renderer);
                SDL_RenderCopy(g_renderer, g_texture, NULL, &g_viewport);
                SDL_RenderPresent(g_renderer);
            } else if (g_headless) {
                SDL_Delay(16);
            }
        } else if (rc < 0) {
            if (rc == -2) {
                char err[1024] = { 0 };
                ome_get_last_error(err, sizeof(err));
                LOGE("VM halted with error: %s", err);
            } else {
                LOGI("VM exited cleanly");
            }
            g_running = 0;
        } else {
            if (!g_headless && g_renderer && g_texture) {
                SDL_SetRenderDrawColor(g_renderer, 0, 0, 0, 255);
                SDL_RenderClear(g_renderer);
                SDL_RenderCopy(g_renderer, g_texture, NULL, &g_viewport);
                SDL_RenderPresent(g_renderer);
            } else {
                SDL_Delay(16);
            }
        }

        frame_count++;
        if (max_frames > 0 && frame_count >= max_frames) {
            LOGI("Reached max-frames=%d", max_frames);
            g_running = 0;
        }
    }

    int64_t steps = 0;
    if (ome_get_step_count(&steps) == 0) {
        LOGI("Shutting down after %lld VM steps (%d frames)", (long long)steps, frame_count);
    }

    ome_destroy();
    if (g_texture) SDL_DestroyTexture(g_texture);
    if (g_renderer) SDL_DestroyRenderer(g_renderer);
    if (g_window) SDL_DestroyWindow(g_window);
    eushully_audio_shutdown();
    eushully_font_shutdown();
    SDL_Quit();
    return 0;
}
