#include "switch_host.h"
#include "audio_mixer.h"
#include "locale.h"
#include "modifiers.h"
#include "preferences.h"
#include "webdav_sync.h"
#include "core.h"

#include <errno.h>
#include <limits.h>
#include <stdatomic.h>
#include <stdio.h>
#include <stdlib.h>
#include <string.h>
#include <sys/stat.h>
#include <unistd.h>

#ifdef __SWITCH__
// Override libnx's weak 1 KiB exception stack so faults never double-fault into a hard freeze.
__attribute__((aligned(16))) u8 __nx_exception_stack[0x10000];
u64 __nx_exception_stack_size = sizeof(__nx_exception_stack);

static atomic_int exception_in_progress;
static char crash_buf[512];

static char *crash_append_str(char *p, char *end, const char *s)
{
    if (!s)
        return p;
    while (*s && p < end)
        *p++ = *s++;
    return p;
}

static char *crash_append_hex(char *p, char *end, u64 v)
{
    static const char hex[] = "0123456789abcdef";
    p = crash_append_str(p, end, "0x");
    for (int shift = 60; shift >= 0 && p < end; shift -= 4)
        *p++ = hex[(v >> shift) & 0xfu];
    return p;
}

static void write_crash_log_direct(const char *data, size_t len)
{
    if (!data || !len)
        return;
    svcOutputDebugString(data, len);
    FsFileSystem *sdmc = fsdevGetDeviceFileSystem("sdmc");
    if (!sdmc)
        return;
    static const char log_path[] = EUSHULLY_SD_ROOT "/crash.log";
    (void)fsFsCreateFile(sdmc, log_path, 0, 0);
    FsFile file;
    if (R_SUCCEEDED(fsFsOpenFile(sdmc, log_path, FsOpenMode_Write | FsOpenMode_Append, &file))) {
        if (R_SUCCEEDED(fsFileSetSize(&file, 0)))
            (void)fsFileWrite(&file, 0, data, len, FsWriteOption_Flush);
        fsFileClose(&file);
    }
}

void __libnx_exception_handler(ThreadExceptionDump *ctx)
{
    if (atomic_exchange_explicit(&exception_in_progress, 1, memory_order_acq_rel) != 0)
        return;
    char *p = crash_buf;
    char *end = crash_buf + sizeof(crash_buf) - 1;
    p = crash_append_str(p, end, "EushullyHub Switch Crash\nerror_desc=");
    p = crash_append_hex(p, end, ctx ? ctx->error_desc : 0);
    p = crash_append_str(p, end, "\npc=");
    p = crash_append_hex(p, end, ctx ? ctx->pc.x : 0);
    p = crash_append_str(p, end, "\nlr=");
    p = crash_append_hex(p, end, ctx ? ctx->lr.x : 0);
    p = crash_append_str(p, end, "\nsp=");
    p = crash_append_hex(p, end, ctx ? ctx->sp.x : 0);
    p = crash_append_str(p, end, "\nfar=");
    p = crash_append_hex(p, end, ctx ? ctx->far.x : 0);
    p = crash_append_str(p, end, "\n");
    *p = '\0';
    write_crash_log_direct(crash_buf, (size_t)(p - crash_buf));
}
#endif

static atomic_int exit_requested;
static atomic_int fatal_error_pending;
static atomic_int fatal_error_claimed;
static char fatal_error_detail[2048];
#ifdef __SWITCH__
static Thread *main_thread;
static Mutex cpu_boost_mutex = 0;
#endif
static int cpu_boost_active;

static int is_main_thread(void)
{
#ifdef __SWITCH__
    return threadGetSelf() == main_thread;
#else
    return 1;
#endif
}

static int is_full_application(void)
{
    AppletType type = appletGetAppletType();
    return type == AppletType_Application || type == AppletType_SystemApplication;
}

static void set_cpu_boost(int enable)
{
#ifdef __SWITCH__
    if (!is_full_application())
        return;
    int want = enable ? 1 : 0;
    mutexLock(&cpu_boost_mutex);
    if (want != cpu_boost_active) {
        // FastLoad unlocks 1.785 GHz CPU (+75% over default 1.02 GHz) while throttling the unused GPU.
        if (R_SUCCEEDED(appletSetCpuBoostMode(want ? ApmCpuBoostMode_FastLoad : ApmCpuBoostMode_Normal)))
            cpu_boost_active = want;
    }
    mutexUnlock(&cpu_boost_mutex);
#else
    (void)enable;
#endif
}

void eushully_switch_request_fatal_error(const char *detail)
{
    snprintf(fatal_error_detail, sizeof(fatal_error_detail), "%s",
             (detail && *detail) ? detail : "Unhandled managed exception (no details).");
    atomic_store_explicit(&fatal_error_pending, 1, memory_order_release);
}

static void on_applet_event(AppletHookType event, void *userdata)
{
    (void)userdata;
    if (event == AppletHookType_OnExitRequest) {
        atomic_store_explicit(&exit_requested, 1, memory_order_release);
        set_cpu_boost(0);
    } else if (event == AppletHookType_OnFocusState || event == AppletHookType_OnResume) {
        int background = appletGetFocusState() == AppletFocusState_Background;
        if (atomic_load_explicit(&fatal_error_pending, memory_order_acquire))
            set_cpu_boost(0);
        else
            set_cpu_boost(!background);
        eushully_switch_set_paused(background ? 1 : 0);
    } else if (event == AppletHookType_OnOperationMode) {
        eushully_switch_video_mark_mode_dirty();
    }
}

int eushully_switch_main_loop(void)
{
    return !atomic_load_explicit(&exit_requested, memory_order_acquire) &&
           !atomic_load_explicit(&fatal_error_pending, memory_order_acquire) &&
           appletMainLoop() &&
           !atomic_load_explicit(&exit_requested, memory_order_acquire) &&
           !atomic_load_explicit(&fatal_error_pending, memory_order_acquire);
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
    eushully_switch_video_close();
    // ErrorType_Application crashes or hangs when invoked from Applet mode (Album).
    if (is_full_application()) {
        ErrorApplicationConfig error = {0};
        if (R_SUCCEEDED(errorApplicationCreate(&error, message, detail ? detail : message)) &&
            R_SUCCEEDED(errorApplicationShow(&error)))
            return;
    }

    PrintConsole *console = consoleInit(NULL);
    if (!console->consoleInitialised)
        return;

    // libnx's built-in bitmap console only renders ASCII/CP437; keep fallback legible.
    puts(title);
    if (detail)
        puts(detail);
    puts("\nPress B or + to exit.");

    PadState pad;
    padConfigureInput(8, HidNpadStyleSet_NpadStandard);
    padInitializeAny(&pad);
    padUpdate(&pad);
    while (!atomic_load_explicit(&exit_requested, memory_order_acquire) && appletMainLoop()) {
        padUpdate(&pad);
        if (padGetButtonsDown(&pad) &
            (HidNpadButton_A | HidNpadButton_B | HidNpadButton_Plus | HidNpadButton_Minus))
            break;
        consoleUpdate(console);
    }
    consoleExit(console);
}

static atomic_int unhandled_exception_reported;

extern void *mono_threads_enter_gc_unsafe_region(void **stackdata);
extern void mono_threads_exit_gc_unsafe_region(void *cookie, void **stackdata);

static void on_unhandled_managed_exception(MonoObject *exc, void *userdata)
{
    (void)userdata;
    if (atomic_exchange_explicit(&unhandled_exception_reported, 1, memory_order_acq_rel) != 0) {
        if (!is_main_thread()) {
#ifdef __SWITCH__
            for (;;)
                svcSleepThread(100000000LL);
#endif
        }
        return;
    }
    char *utf8 = NULL;
    if (exc) {
        void *stackdata = NULL;
        void *gc_cookie = mono_threads_enter_gc_unsafe_region(&stackdata);
        MonoObject *to_str_exc = NULL;
        MonoString *exc_str = mono_object_to_string(exc, &to_str_exc);
        if (exc_str && !to_str_exc)
            utf8 = mono_string_to_utf8(exc_str);
        mono_threads_exit_gc_unsafe_region(gc_cookie, &stackdata);
    }
    const char *detail = (utf8 && *utf8) ? utf8 : "Unhandled managed exception (no details).";
#ifdef __SWITCH__
    write_crash_log_direct(detail, strlen(detail));
#endif
    set_cpu_boost(0);
    if (is_main_thread()) {
        atomic_store_explicit(&fatal_error_claimed, 1, memory_order_release);
        show_error("Unhandled engine exception.", detail);
        if (utf8)
            mono_free(utf8);
        application_force_exit();
        return;
    }
    eushully_switch_request_fatal_error(detail);
    if (utf8)
        mono_free(utf8);
#ifdef __SWITCH__
    for (int wait_ms = 0; wait_ms < 8000; wait_ms += 50) {
        if (atomic_load_explicit(&fatal_error_claimed, memory_order_acquire)) {
            for (;;)
                svcSleepThread(100000000LL);
        }
        svcSleepThread(50000000LL);
    }
#endif
    application_force_exit();
}

static SwitchPickerNotice launch_game(const char *name, int codepage)
{
    char game_path[PATH_MAX], save_path[PATH_MAX], log_path[PATH_MAX], codepage_arg[8], speed_arg[16];
    int game_length = snprintf(game_path, sizeof(game_path), EUSHULLY_GAMES "/%s", name);
    int save_length = snprintf(save_path, sizeof(save_path), EUSHULLY_SAVES "/%s", name);
    int log_length = snprintf(log_path, sizeof(log_path), "%s/crash.log", save_path);
    if (game_length < 0 || (size_t)game_length >= sizeof(game_path) ||
        save_length < 0 || (size_t)save_length >= sizeof(save_path) ||
        log_length < 0 || (size_t)log_length >= sizeof(log_path) || !make_dir(save_path)) {
        return (SwitchPickerNotice){"Cannot create the game's save directory.", EUSHULLY_SAVES};
    }
    snprintf(codepage_arg, sizeof(codepage_arg), "%d", codepage);
    int speed = switch_modifier_speed(EUSHULLY_SD_ROOT, name);
    snprintf(speed_arg, sizeof(speed_arg), "%d.%02d", speed / 100, speed % 100);
    for (int bus = 0; bus < SWITCH_AUDIO_BUSES; ++bus) {
        int vol = switch_get_audio_volume(EUSHULLY_SD_ROOT, bus);
        int muted = switch_get_audio_muted(EUSHULLY_SD_ROOT, bus);
        eushully_audio_set_user_bus_volume(bus, (float)vol / 100.0f);
        eushully_audio_set_user_bus_muted(bus, muted);
    }
    char remote_id[64] = {0};
    SwitchWebDavConfig dav_cfg;
    bool auto_dav = switch_webdav_config_load(EUSHULLY_SD_ROOT, &dav_cfg) &&
        dav_cfg.enabled && dav_cfg.auto_sync &&
        switch_sync_protocol_supported(dav_cfg.protocol) &&
        switch_webdav_validate_url(dav_cfg.url);
    if (auto_dav) {
        switch_modifier_profile(game_path, remote_id, (int)sizeof(remote_id));
        char dav_status[160] = {0};
        (void)switch_webdav_sync_game(EUSHULLY_SD_ROOT, name, remote_id[0] ? remote_id : name,
                                      NULL, dav_status, (int)sizeof(dav_status));
    }
    char *args[] = {"EushullyHub", "--game-root", game_path, "--save-dir", save_path,
                    "--codepage", codepage_arg, "--font-dir", EUSHULLY_FONTS,
                    "--crash-log", log_path, "--speed", speed_arg};
    int engine_rc = eushully_switch_engine_main(sizeof(args) / sizeof(*args), args);
    if (auto_dav) {
        char dav_status[160] = {0};
        (void)switch_webdav_sync_game(EUSHULLY_SD_ROOT, name, remote_id[0] ? remote_id : name,
                                      NULL, dav_status, (int)sizeof(dav_status));
    }
    if (engine_rc)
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
#ifdef __SWITCH__
    main_thread = threadGetSelf();
#endif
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
    if (!is_full_application()) {
        show_error("Hold R while launching a game to open EushullyHub in full-memory mode.", NULL);
        return 1;
    }
#ifdef __SWITCH__
    // Pin main render/input thread to Core 0 (engine thread runs on Core 1, audio worker on Core 2).
    (void)svcSetThreadCoreMask(CUR_THREAD_HANDLE, 0, 1u << 0);
#endif
    set_cpu_boost(1);
    if (!application_initialize(EUSHULLY_RUNTIME "/config.ini")) {
        set_cpu_boost(0);
        return 1;
    }

    mono_jit_set_aot_mode(MONO_AOT_MODE_INTERP_ONLY);
    application_configure_mono();
    mono_install_unhandled_exception_hook(on_unhandled_managed_exception, NULL);
    MonoDomain *domain = mono_jit_init("EushullyHub");
    if (!domain || !eushully_switch_bind_engine(EUSHULLY_RUNTIME "/engine/libome_engine.dll")) {
        set_cpu_boost(0);
        show_error("Could not load the AGE engine. Reinstall the complete Switch package.", NULL);
        if (domain)
            mono_jit_cleanup(domain);
        application_terminate();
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
            if (selection < 0 &&
                !atomic_load_explicit(&exit_requested, memory_order_acquire) &&
                !atomic_load_explicit(&fatal_error_pending, memory_order_acquire)) {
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
    set_cpu_boost(0);
    if (atomic_load_explicit(&fatal_error_pending, memory_order_acquire)) {
        atomic_store_explicit(&fatal_error_claimed, 1, memory_order_release);
        show_error("Unhandled engine exception.",
                   fatal_error_detail[0] ? fatal_error_detail : "Unhandled managed exception (no details).");
        application_force_exit();
    }
    eushully_switch_video_close();
    mono_jit_cleanup(domain);
    application_terminate();
    return rc;
}
