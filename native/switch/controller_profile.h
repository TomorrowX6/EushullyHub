#ifndef EUSHULLY_SWITCH_CONTROLLER_PROFILE_H
#define EUSHULLY_SWITCH_CONTROLLER_PROFILE_H

#include <stdbool.h>

typedef enum { PAD_CLICK, PAD_RIGHT_CLICK, PAD_WHEEL_UP, PAD_WHEEL_DOWN, PAD_SKIP, PAD_ACTIONS } PadAction;
typedef enum { PAD_A, PAD_B, PAD_X, PAD_Y, PAD_L, PAD_R, PAD_ZL, PAD_ZR, PAD_LSTICK, PAD_RSTICK, PAD_MINUS, PAD_BUTTONS } PadButton;
typedef struct { PadButton button[PAD_ACTIONS]; } SwitchProfile;

extern const char *const switch_pad_actions[PAD_ACTIONS];
extern const char *const switch_pad_buttons[PAD_BUTTONS];
SwitchProfile switch_profile_load(const char *root, const char *game);
bool switch_profile_save(const char *root, const char *game, SwitchProfile profile);
void switch_profile_bind(SwitchProfile *profile, PadAction action, PadButton button);
PadButton switch_profile_candidate(SwitchProfile profile, PadAction action, int delta);

#endif
