#include "controller_profile.h"
#include "preferences.h"

const char *const switch_pad_actions[PAD_ACTIONS] = {
    "Left click", "Right click", "Wheel up", "Wheel down", "Hold to skip",
};
const char *const switch_pad_buttons[PAD_BUTTONS] = {
    "A", "B", "X", "Y", "L", "R", "ZL", "ZR", "Left stick press", "Right stick press", "Minus",
};

static bool valid(SwitchProfile profile)
{
    unsigned seen = 0;
    for (int i = 0; i < PAD_ACTIONS; ++i) {
        if ((unsigned)profile.button[i] >= PAD_BUTTONS || (seen & (1u << profile.button[i])))
            return false;
        seen |= 1u << profile.button[i];
    }
    return true;
}

SwitchProfile switch_profile_load(const char *root, const char *game)
{
    SwitchProfile profile;
    int value;
    if (switch_pref_read(root, game, "controller", &value) && ((unsigned)value >> (4 * PAD_ACTIONS)) == 0) {
        for (int i = 0; i < PAD_ACTIONS; ++i)
            profile.button[i] = ((unsigned)value >> (i * 4)) & 15;
        if (valid(profile))
            return profile;
    }
    if (game)
        return switch_profile_load(root, 0);
    return (SwitchProfile){{PAD_A, PAD_B, PAD_L, PAD_R, PAD_ZR}};
}

bool switch_profile_save(const char *root, const char *game, SwitchProfile profile)
{
    if (!valid(profile))
        return false;
    unsigned value = 0;
    for (int i = 0; i < PAD_ACTIONS; ++i)
        value |= (unsigned)profile.button[i] << (i * 4);
    return switch_pref_write(root, game, "controller", (int)value);
}

void switch_profile_bind(SwitchProfile *profile, PadAction action, PadButton button)
{
    if ((unsigned)action >= PAD_ACTIONS || (unsigned)button >= PAD_BUTTONS)
        return;
    for (int i = 0; i < PAD_ACTIONS; ++i)
        if (profile->button[i] == button)
            profile->button[i] = profile->button[action];
    profile->button[action] = button;
}

PadButton switch_profile_candidate(SwitchProfile profile, PadAction action, int delta)
{
    return (profile.button[action] + delta) % PAD_BUTTONS;
}
