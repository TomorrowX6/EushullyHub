#pragma once

#include "ome_abi.h"
#include "ZipImport.h"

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

struct SDL_Window;
void eushully_ios_show_window(struct SDL_Window *window);
