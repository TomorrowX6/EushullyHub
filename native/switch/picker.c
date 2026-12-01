#include "library.h"
#include "switch_host.h"

#include <SDL.h>
#include <SDL_ttf.h>
#include <stdio.h>
#include <stdlib.h>
#include <string.h>
#include <switch.h>

enum { ROW_Y = 160, ROW_H = 56, ROWS = 8 };
static const int codepages[] = {0, 932, 936};
static const char *const codepage_names[] = {"Auto", "Japanese / CP932", "Chinese / CP936"};
static Framebuffer framebuffer;

static void text(SDL_Renderer *renderer, TTF_Font *font, const char *label,
                 int x, int y, int max_width, SDL_Color color)
{
    SDL_Surface *surface = TTF_RenderUTF8_Blended(font, label, color);
    if (!surface)
        return;
    SDL_Texture *texture = SDL_CreateTextureFromSurface(renderer, surface);
    if (texture) {
        int width = SDL_min(surface->w, max_width);
        SDL_Rect src = {0, 0, width, surface->h};
        SDL_Rect dst = {x, y, width, surface->h};
        SDL_RenderCopy(renderer, texture, &src, &dst);
        SDL_DestroyTexture(texture);
    }
    SDL_FreeSurface(surface);
}

static void draw_list(SDL_Renderer *renderer, TTF_Font *font, const SwitchGame *games,
                      size_t count, size_t selected, size_t first, int encoding, int read_error,
                      SwitchPickerNotice notice)
{
    const SDL_Color foreground = {240, 241, 248, 255};
    const SDL_Color dim = {175, 183, 207, 255};
    const SDL_Color accent = {153, 181, 255, 255};
    SDL_SetRenderDrawColor(renderer, 20, 24, 39, 255);
    SDL_RenderClear(renderer);
    text(renderer, font, "EushullyHub  /  Nintendo Switch", 56, 31, 1168, foreground);
    text(renderer, font, notice.title ? notice.title : "AGE SYS3 & SYS4  /  SD card library",
         56, 79, 1168, accent);
    if (notice.detail)
        text(renderer, font, notice.detail, 56, 115, 1168, dim);
    if (!count) {
        text(renderer, font, read_error ? "Could not read the library." : "No installed games found.",
             56, ROW_Y, 1168, foreground);
        text(renderer, font, "Copy an extracted game folder to " EUSHULLY_GAMES, 56, ROW_Y + ROW_H, 1168, dim);
        text(renderer, font, "The folder must contain SYS3INI.BIN or SYS4INI.BIN.", 56, ROW_Y + 2 * ROW_H, 1168, dim);
    }
    for (size_t row = 0; row < ROWS && row + first < count; row++) {
        size_t i = row + first;
        int y = ROW_Y + (int)row * ROW_H;
        SDL_Rect box = {48, y, 1184, ROW_H - 4};
        SDL_SetRenderDrawColor(renderer, i == selected ? 59 : 32, i == selected ? 77 : 39,
                               i == selected ? 133 : 59, 255);
        SDL_RenderFillRect(renderer, &box);
        text(renderer, font, games[i].name, 70, y + 5, 1010, foreground);
        text(renderer, font, games[i].system == 4 ? "SYS4" : "SYS3", 1130, y + 5, 90, accent);
    }
    char options[256];
    snprintf(options, sizeof(options), "A  Play     X  Encoding: %s     Y  Self-test     B  Exit", codepage_names[encoding]);
    text(renderer, font, options, 56, 650, 1168, dim);
    SDL_RenderPresent(renderer);
}

SDL_Surface *eushully_switch_video_surface(void)
{
    if (!framebuffer.has_init) {
        NWindow *window = nwindowGetDefault();
        if (R_FAILED(framebufferCreate(&framebuffer, window, SWITCH_VIDEO_WIDTH, SWITCH_VIDEO_HEIGHT,
                                       PIXEL_FORMAT_RGBA_8888, 2)) ||
            R_FAILED(framebufferMakeLinear(&framebuffer))) {
            eushully_switch_video_close();
            SDL_SetError("Could not open the Switch framebuffer");
            return NULL;
        }
    }
    return SDL_CreateRGBSurfaceWithFormat(0, SWITCH_VIDEO_WIDTH, SWITCH_VIDEO_HEIGHT,
                                          32, SDL_PIXELFORMAT_RGBA32);
}

void eushully_switch_video_close(void)
{
    if (framebuffer.has_init) framebufferClose(&framebuffer);
}

void eushully_switch_video_present(const SDL_Surface *surface)
{
    u32 stride;
    uint8_t *pixels = framebufferBegin(&framebuffer, &stride);
    for (int y = 0; y < surface->h; y++)
        memcpy(pixels + y * stride, (const uint8_t *)surface->pixels + y * surface->pitch,
               surface->w * sizeof(uint32_t));
    framebufferEnd(&framebuffer);
}

int eushully_switch_pick_game(char *name, int name_cap, int *codepage, SwitchPickerNotice notice)
{
    SwitchGame *games = NULL;
    size_t count = 0;
    int read_error = switch_read_library(EUSHULLY_GAMES, &games, &count);
    size_t selected = 0, first = 0;
    static int encoding;
    int result = -1;

    SDL_SetMainReady();
    if (SDL_Init(0) < 0)
        goto done;
    if (TTF_Init() < 0)
        goto quit_sdl;
    TTF_Font *font = TTF_OpenFont(EUSHULLY_FONTS "/NotoSansCJK-Regular.ttc", 26);
    SDL_Surface *surface = eushully_switch_video_surface();
    SDL_Renderer *renderer = surface ? SDL_CreateSoftwareRenderer(surface) : NULL;
    if (!font || !renderer)
        goto quit_ui;
    result = 0;

    PadState pad;
    padConfigureInput(1, HidNpadStyleSet_NpadStandard);
    padInitializeDefault(&pad);
    padUpdate(&pad); // Ignore the buttons held while returning from the game.
    int redraw = 1;
    while (eushully_switch_main_loop()) {
        padUpdate(&pad);
        u64 pressed = padGetButtonsDown(&pad);
        if (pressed & HidNpadButton_B)
            break;
        if (pressed & HidNpadButton_Y) {
            result = 2;
            break;
        }
        if (pressed & HidNpadButton_X) {
            encoding = (encoding + 1) % SDL_arraysize(codepages);
            redraw = 1;
        }
        size_t prior = selected;
        if ((pressed & (HidNpadButton_AnyUp)) && selected > 0)
            selected--;
        if ((pressed & (HidNpadButton_AnyDown)) && selected + 1 < count)
            selected++;
        if (selected < first)
            first = selected;
        if (selected >= first + ROWS)
            first = selected - ROWS + 1;
        if ((pressed & HidNpadButton_A) && count && strlen(games[selected].name) < (size_t)name_cap) {
            strcpy(name, games[selected].name);
            *codepage = codepages[encoding];
            result = 1;
            break;
        }
        if (redraw || prior != selected) {
            draw_list(renderer, font, games, count, selected, first, encoding, read_error, notice);
            redraw = 0;
        }
        eushully_switch_video_present(surface);
        SDL_Delay(16);
    }
quit_ui:
    if (renderer) SDL_DestroyRenderer(renderer);
    if (surface) SDL_FreeSurface(surface);
    if (font) TTF_CloseFont(font);
    TTF_Quit();
quit_sdl:
    SDL_Quit();
done:
    free(games);
    return result;
}
