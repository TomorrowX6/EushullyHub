#pragma once

#include "ome_abi.h"
#include "ZipImport.h"
#include "sync_transport.h"

#ifdef __OBJC__
@class UIViewController;
typedef void (^EushullyRuntimeSetup)(UIViewController * _Nonnull);
typedef void (^EushullyRuntimeTick)(void);
typedef void (^EushullyRuntimePointer)(int x, int y);
int eushully_ios_play(const char *root, const char *saves, const char *profile,
                     const char *fonts, int codepage, double speed, EushullyRuntimeSetup _Nonnull setup,
                     EushullyRuntimeTick _Nonnull tick, EushullyRuntimePointer _Nonnull pointer);
#endif
int eushully_ios_selftest(const char *shot);
int eushully_ios_windowed_selftest(const char *shot, const char *fonts);
void eushully_ios_exit_game(void);
void eushully_ios_tick(void);
void eushully_ios_pointer_moved(int x, int y);
void eushully_ios_canvas_size(int *width, int *height);
int eushully_ios_screenshot(const char *path);
int eushully_request_screenshot(const char *path);
int eushully_poll_screenshot_result(void);

void eushully_audio_set_user_bus_volume(int bus, float linear_gain);
void eushully_audio_set_user_bus_muted(int bus, int muted);
float eushully_audio_get_user_bus_volume(int bus);
int eushully_audio_get_user_bus_muted(int bus);

struct SDL_Window;
void eushully_ios_show_window(struct SDL_Window *window);
