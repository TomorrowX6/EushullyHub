#include "switch_host.h"
#include "locale.h"
#include "modifiers.h"
#include "core.h"

#include <errno.h>
#include <limits.h>
#include <stdio.h>
#include <sys/stat.h>
#include <unistd.h>

static int exit_requested;

static void on_applet_event(AppletHookType event, void *userdata)
{
    (void)userdata;
    if (event == AppletHookType_OnExitRequest)
        exit_requested = 1;
}

int eushully_switch_main_loop(void)
{
    return !exit_requested && appletMainLoop() && !exit_requested;
}

static int make_dir(const char *path)
{
    struct stat info;
    return mkdir(path, 0755) == 0 ||
        (errno == EEXIST && stat(path, &info) == 0 && S_ISDIR(info.st_mode));
}

static void show_error(const char *title, const char *detail)
{
    int language = switch_language(EUSHULLY_SD_ROOT);
    const char *message = switch_tr(language, title);
    ErrorApplicationConfig error = {0};
    eushully_switch_video_close();
    if (R_SUCCEEDED(errorApplicationCreate(&error, message, detail ? detail : message)) &&
        R_SUCCEEDED(errorApplicationShow(&error)))
        return;

    PrintConsole *console = consoleInit(NULL);
    if (!console->consoleInitialised)
        return;

    puts(message);
    if (detail)
        puts(detail);
    puts(switch_tr(language, "Press B to exit."));

    PadState pad;
    padConfigureInput(1, HidNpadStyleSet_NpadStandard);
    padInitializeDefault(&pad);
    padUpdate(&pad);
    while (eushully_switch_main_loop()) {
        padUpdate(&pad);
        if (padGetButtonsDown(&pad) & HidNpadButton_B)
            break;
        consoleUpdate(console);
    }
    consoleExit(console);
}

static SwitchPickerNotice launch_game(const char *name, int codepage)
{
    char game_path[PATH_MAX], save_path[PATH_MAX], log_path[PATH_MAX], codepage_arg[8], speed_arg[16];
    int game_length = snprintf(game_path, sizeof(game_path), EUSHULLY_GAMES "/%s", name);
    int save_length = snprintf(save_path, sizeof(save_path), EUSHULLY_SAVES "/%s", name);
    int log_length = snprintf(log_path, sizeof(log_path), "%s/crash.log", save_path);
    if (game_length < 0 || game_length >= sizeof(game_path) ||
        save_length < 0 || save_length >= sizeof(save_path) ||
        log_length < 0 || log_length >= sizeof(log_path) || !make_dir(save_path)) {
        return (SwitchPickerNotice){"Cannot create the game's save directory.", EUSHULLY_SAVES};
    }
    snprintf(codepage_arg, sizeof(codepage_arg), "%d", codepage);
    int speed = switch_modifier_speed(EUSHULLY_SD_ROOT, name);
    snprintf(speed_arg, sizeof(speed_arg), "%d.%02d", speed / 100, speed % 100);
    char *args[] = {"EushullyHub", "--game-root", game_path, "--save-dir", save_path,
                    "--codepage", codepage_arg, "--font-dir", EUSHULLY_FONTS,
                    "--crash-log", log_path, "--speed", speed_arg};
    if (eushully_switch_engine_main(sizeof(args) / sizeof(*args), args))
        return (SwitchPickerNotice){"The AGE engine could not run this game.",
                                    "Check the game's files and crash.log in its save folder."};
    return (SwitchPickerNotice){0};
}

static int selftest(void)
{
    char *args[] = {"EushullyHub", "--selftest", "--headless", "--font-dir", EUSHULLY_FONTS,
                    "--codepage", "936", "--max-frames", "30",
                    "--shot", EUSHULLY_SD_ROOT "/selftest.bmp",
                    "--crash-log", EUSHULLY_SD_ROOT "/selftest.log"};
    unlink(EUSHULLY_SD_ROOT "/selftest.bmp");
    unlink(EUSHULLY_SD_ROOT "/selftest.log");
    int rc = eushully_switch_engine_main(sizeof(args) / sizeof(*args), args);
    if (!rc && access(EUSHULLY_SD_ROOT "/selftest.bmp", F_OK) != 0)
        rc = 1;
    return rc;
}

int main(int argc, char **argv)
{
    // Mono's Unix Path APIs need leading slashes, not the devoptab device prefix.
    if (chdir("sdmc:/") != 0 || !make_dir(EUSHULLY_SD_ROOT) ||
        !make_dir(EUSHULLY_GAMES) || !make_dir(EUSHULLY_SAVES)) {
        show_error("Could not open the EushullyHub folders on the SD card.", NULL);
        return 1;
    }
    setenv("HOME", EUSHULLY_SD_ROOT, 1);

    if (access(EUSHULLY_RUNTIME "/config.ini", R_OK) != 0) {
        show_error("EushullyHub runtime is missing. Extract the entire Switch ZIP to the SD card root.", NULL);
        return 1;
    }
    AppletType type = appletGetAppletType();
    if (type != AppletType_Application && type != AppletType_SystemApplication) {
        show_error("Hold R while launching a game to open EushullyHub in full-memory mode.", NULL);
        return 1;
    }
    if (!application_initialize(EUSHULLY_RUNTIME "/config.ini"))
        return 1;

    mono_jit_set_aot_mode(MONO_AOT_MODE_INTERP_ONLY);
    application_configure_mono();
    MonoDomain *domain = mono_jit_init("EushullyHub");
    if (!domain || !eushully_switch_bind_engine(EUSHULLY_RUNTIME "/engine/libome_engine.dll")) {
        show_error("Could not load the AGE engine. Reinstall the complete Switch package.", NULL);
        return 1;
    }

    AppletHookCookie exit_hook;
    appletHook(&exit_hook, on_applet_event, NULL);
    char name[NAME_MAX + 1];
    int codepage = 0;
    int selftest_only = argc == 2 && !strcmp(argv[1], "--selftest");
    int rc = selftest_only ? selftest() : 0;
    SwitchPickerNotice notice = {0};
    while (!selftest_only && eushully_switch_main_loop()) {
        int selection = eushully_switch_pick_game(name, sizeof(name), &codepage, notice);
        if (selection <= 0) {
            if (selection < 0 && !exit_requested) {
                char detail[256];
                snprintf(detail, sizeof(detail), switch_tr(switch_language(EUSHULLY_SD_ROOT),
                    "Check %s or extract the complete Switch ZIP again."), EUSHULLY_FONTS);
                show_error("Could not open the EushullyHub game library.", detail);
                rc = 1;
            }
            break;
        }
        if (selection == 2) {
            notice = selftest()
                ? (SwitchPickerNotice){"Engine self-test failed.", EUSHULLY_SD_ROOT "/selftest.log"}
                : (SwitchPickerNotice){"Engine self-test passed.", EUSHULLY_SD_ROOT "/selftest.bmp"};
        } else {
            notice = launch_game(name, codepage);
        }
    }

    appletUnhook(&exit_hook);
    eushully_switch_video_close();
    mono_jit_cleanup(domain);
    application_terminate();
    return rc;
}
