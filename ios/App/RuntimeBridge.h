#pragma once

#include "ome_abi.h"
#include "ZipImport.h"

int eushully_ios_play(const char *root, const char *saves, const char *profile,
                     const char *fonts, int codepage, double speed);
int eushully_ios_selftest(const char *shot);

struct SDL_Window;
void eushully_ios_show_window(struct SDL_Window *window);
