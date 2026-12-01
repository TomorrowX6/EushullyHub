#include "runtime_menu.h"
#include "switch_host.h"
#include "ome_abi.h"

#include <stdio.h>

enum { RESUME, SPEED, SKIP, REMAP, RETURN_TO_TITLE, EXIT, MENU_ROWS };

static const char *const options[MENU_ROWS] = {
    "Resume", "Game speed", "Ctrl skip", "Remap controller", "Return to title", "Return to library",
};
static const u64 masks[PAD_BUTTONS] = {
    HidNpadButton_A, HidNpadButton_B, HidNpadButton_X, HidNpadButton_Y, HidNpadButton_L, HidNpadButton_R,
    HidNpadButton_ZL, HidNpadButton_ZR, HidNpadButton_StickL, HidNpadButton_StickR, HidNpadButton_Minus,
};

u64 switch_bound_button(const SwitchMenu *menu, PadAction action)
{
    return masks[menu->profile.button[action]];
}

void switch_menu_open(SwitchMenu *menu)
{
    menu->page = GAME_MENU;
    menu->focus = 0;
    menu->wait_release = true;
}

static void resume(SwitchMenu *menu)
{
    menu->page = IN_GAME;
    menu->wait_release = true;
}

bool switch_menu_input(SwitchMenu *menu, u64 down, u64 held)
{
    if (menu->wait_release) {
        if (!held)
            menu->wait_release = false;
        return false;
    }
    if (down & HidNpadButton_B) {
        if (menu->page == REMAP_MENU || menu->page == EXIT_PROMPT) {
            menu->focus = menu->page == REMAP_MENU ? REMAP : EXIT;
            menu->page = GAME_MENU;
        } else
            resume(menu);
        return false;
    }
    int delta = down & HidNpadButton_AnyRight ? 1 : down & HidNpadButton_AnyLeft ? -1 : 0;
    if (menu->page == EXIT_PROMPT)
        return (down & HidNpadButton_A) != 0;
    int count = menu->page == REMAP_MENU ? PAD_ACTIONS : MENU_ROWS;
    if ((down & HidNpadButton_AnyDown) && menu->focus + 1 < count)
        ++menu->focus;
    if ((down & HidNpadButton_AnyUp) && menu->focus > 0)
        --menu->focus;
    bool confirm = (down & HidNpadButton_A) != 0;
    if (menu->page == REMAP_MENU) {
        if (delta || confirm) {
            SwitchProfile next = menu->profile;
            int current = next.button[menu->focus];
            switch_profile_bind(&next, menu->focus, (current + PAD_BUTTONS + (delta ? delta : 1)) % PAD_BUTTONS);
            menu->write_failed = !switch_profile_save(EUSHULLY_SD_ROOT, menu->game, next);
            if (!menu->write_failed)
                menu->profile = next;
        }
        return false;
    }
    switch (menu->focus) {
    case RESUME: if (confirm) resume(menu); break;
    case SPEED:
        if (delta || confirm) {
            menu->speed = SDL_clamp(menu->speed + 25 * (delta ? delta : 1), 50, 800);
            ome_set_speed(menu->speed / 100.0f);
        }
        break;
    case SKIP:
        if (confirm) {
            menu->latched_skip = !menu->latched_skip;
            ome_set_ctrl_skip(menu->latched_skip);
        }
        break;
    case REMAP:
        if (confirm) {
            menu->focus = 0;
            menu->page = REMAP_MENU;
            menu->write_failed = false;
        }
        break;
    case RETURN_TO_TITLE:
        if (confirm) {
            ome_request_return_to_title();
            resume(menu);
        }
        break;
    case EXIT: if (confirm) menu->page = EXIT_PROMPT; break;
    }
    return false;
}

static void rectangle(SDL_Renderer *renderer, SDL_Rect area, Uint8 r, Uint8 g, Uint8 b, Uint8 a)
{
    SDL_SetRenderDrawColor(renderer, r, g, b, a);
    SDL_RenderFillRect(renderer, &area);
}

static void label(SDL_Renderer *renderer, TTF_Font *font, const char *value, int x, int y, SDL_Color color)
{
    if (!font)
        return;
    SDL_Surface *text = TTF_RenderUTF8_Blended(font, value, color);
    if (!text)
        return;
    SDL_Texture *texture = SDL_CreateTextureFromSurface(renderer, text);
    if (texture) {
        SDL_Rect target = {x, y, text->w, text->h};
        SDL_RenderCopy(renderer, texture, NULL, &target);
        SDL_DestroyTexture(texture);
    }
    SDL_FreeSurface(text);
}

void switch_menu_draw(SwitchMenu *menu, SDL_Renderer *renderer)
{
    if (!menu->font) {
        if (TTF_Init() != 0)
            return;
        menu->font = TTF_OpenFont(EUSHULLY_FONTS "/NotoSansCJK-Regular.ttc", 24);
        if (!menu->font) {
            TTF_Quit();
            return;
        }
    }
    SDL_SetRenderDrawBlendMode(renderer, SDL_BLENDMODE_BLEND);
    rectangle(renderer, (SDL_Rect){0, 0, SWITCH_VIDEO_WIDTH, SWITCH_VIDEO_HEIGHT}, 8, 12, 21, 167);
    SDL_SetRenderDrawBlendMode(renderer, SDL_BLENDMODE_NONE);
    rectangle(renderer, (SDL_Rect){290, 108, 700, 504}, 55, 63, 85, 255);
    rectangle(renderer, (SDL_Rect){292, 110, 696, 500}, 24, 29, 43, 255);
    const SDL_Color ink = {240, 241, 248, 255}, accent = {172, 196, 255, 255};
    const char *heading = menu->page == REMAP_MENU ? "Controller profile" :
        menu->page == EXIT_PROMPT ? "Return to the library?" : "In-game menu";
    label(renderer, menu->font, heading, 325, 130, accent);
    if (menu->page != EXIT_PROMPT) {
        const int count = menu->page == REMAP_MENU ? PAD_ACTIONS : MENU_ROWS;
        for (int i = 0; i < count; ++i) {
            int y = 186 + i * 57;
            if (i == menu->focus)
                rectangle(renderer, (SDL_Rect){315, y, 650, 50}, 38, 53, 88, 255);
            label(renderer, menu->font, menu->page == REMAP_MENU ? switch_pad_actions[i] : options[i], 335, y + 8, ink);
            const char *value = NULL;
            char speed[16];
            if (menu->page == REMAP_MENU)
                value = switch_pad_buttons[menu->profile.button[i]];
            else if (i == SPEED) {
                snprintf(speed, sizeof(speed), "%d%%", menu->speed);
                value = speed;
            } else if (i == SKIP)
                value = menu->latched_skip ? "On" : "Off";
            if (value)
                label(renderer, menu->font, value, 696, y + 8, accent);
        }
    }
    const char *footer = menu->page == EXIT_PROMPT ? "A  Confirm     B  Cancel" :
        menu->page == REMAP_MENU ? (menu->write_failed ? "Could not save profile. Check the SD card." :
                                  "Left / Right  Change     B  Back") :
                                  "A  Select     Left / Right  Adjust     B  Resume";
    label(renderer, menu->font, footer, 325, 553, accent);
}

void switch_menu_close(SwitchMenu *menu)
{
    if (menu->font) {
        TTF_CloseFont(menu->font);
        TTF_Quit();
    }
}
