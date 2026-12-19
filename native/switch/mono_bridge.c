#include "ome_abi.h"
#include "preferences.h"
#include "switch_host.h"
#include "switch_raster.h"
#include "core.h"

#include <stdio.h>
#include <string.h>
#ifdef __SWITCH__
#include <switch.h>
#endif

static void switch_configure_engine_thread(void)
{
#ifdef __SWITCH__
    // libnx pthread_create spawns Mono threads at priority 0x3B on Core 0 (lower than Main 0x2C
    // and Audio 0x24), causing cooperative starvation. Match Main priority and pin to Core 1.
    (void)svcSetThreadPriority(CUR_THREAD_HANDLE, 0x2C);
    (void)svcSetThreadCoreMask(CUR_THREAD_HANDLE, 1, 1u << 1);
#endif
}

static const SwitchNativeAccelTable g_switch_accel_table = {
    .abi_version = SWITCH_NATIVE_ACCEL_ABI_VERSION,
    .pad0 = 0,
    .blit_rgba = switch_accel_blit_rgba,
    .fill_rgba = switch_accel_fill_rgba,
    .draw_polygon = switch_accel_draw_polygon,
    .buffer_op = switch_accel_buffer_op,
    .draw_glyph = switch_accel_draw_glyph,
    .lzss_decode = switch_accel_lzss_decode,
    .agf_convert = switch_accel_agf_convert,
    .png_decode = switch_accel_png_decode,
    .surface_op = switch_accel_surface_op,
    .configure_engine_thread = switch_configure_engine_thread,
    .lower_leaf = switch_accel_lower_leaf,
};

extern void *mono_threads_enter_gc_unsafe_region(void **stackdata);
extern void mono_threads_exit_gc_unsafe_region(void *cookie, void **stackdata);

// The managed methods have the same signatures as the NativeAOT exports. Mono
// takes pointer arguments directly and takes scalar arguments by address.
#define PTR(value) ((void *)(value))
#define ARGS(...) (((void *[]){NULL, __VA_ARGS__}) + 1)
#define METHODS(R, V) \
    R(int, -1, version, Version, 0, (void), ARGS()) \
    R(int, -1, probe_game, ProbeGame, 3, (const char *path, char *out, int cap), ARGS(PTR(path), out, &cap)) \
    R(int, -1, create, Create, 4, (const OmeCreateConfig *cfg, const OmeHostCallbacks *cbs, char *out, int cap), ARGS(PTR(cfg), PTR(cbs), out, &cap)) \
    V(get_canvas_size, GetCanvasSize, 2, (int *w, int *h), ARGS(w, h)) \
    R(int, 0, get_game_title, GetGameTitle, 2, (char *out, int cap), ARGS(out, &cap)) \
    R(int, -2, step_frame, StepFrame, 4, (int timeout, const uint8_t **pixels, int *w, int *h), ARGS(&timeout, pixels, w, h)) \
    V(input_pointer_move, InputPointerMove, 2, (int x, int y), ARGS(&x, &y)) \
    V(input_mouse_button, InputMouseButton, 4, (int b, int pressed, int x, int y), ARGS(&b, &pressed, &x, &y)) \
    V(input_touch_button, InputTouchButton, 4, (int b, int pressed, int x, int y), ARGS(&b, &pressed, &x, &y)) \
    V(input_cancel_touch, InputCancelTouch, 0, (void), ARGS()) \
    V(input_mouse_wheel, InputMouseWheel, 1, (int delta), ARGS(&delta)) \
    V(input_mouse_hwheel, InputMouseHWheel, 1, (int delta), ARGS(&delta)) \
    V(input_key, InputKey, 2, (int key, int pressed), ARGS(&key, &pressed)) \
    V(input_joy_button, InputJoyButton, 2, (int b, int pressed), ARGS(&b, &pressed)) \
    V(input_joy_pov, InputJoyPov, 1, (int pov), ARGS(&pov)) \
    V(input_joy_axis, InputJoyAxis, 2, (int axis, float value), ARGS(&axis, &value)) \
    V(set_speed, SetSpeed, 1, (float speed), ARGS(&speed)) \
    R(float, 1.0f, get_speed, GetSpeed, 0, (void), ARGS()) \
    V(set_ctrl_skip, SetCtrlSkip, 1, (int held), ARGS(&held)) \
    V(request_return_to_title, RequestReturnToTitle, 0, (void), ARGS()) \
    V(request_redraw, RequestRedraw, 0, (void), ARGS()) \
    V(gpu_reset_textures, GpuResetTextures, 0, (void), ARGS()) \
    V(trim_memory, TrimMemory, 1, (int level), ARGS(&level)) \
    V(flush_saves, FlushSaves, 0, (void), ARGS()) \
    V(get_step_timings, GetStepTimings, 2, (int *lower_us, int *draw_us), ARGS(lower_us, draw_us)) \
    R(int, 0, is_waiting, IsWaiting, 0, (void), ARGS()) \
    R(int, -1, get_step_count, GetStepCount, 1, (int64_t *out), ARGS(out)) \
    R(int, 0, get_last_error, GetLastError, 2, (char *out, int cap), ARGS(out, &cap)) \
    R(int, -1, read_global_int, ReadGlobalInt, 2, (int addr, int64_t *out), ARGS(&addr, out)) \
    R(int, -1, write_global_int, WriteGlobalInt, 2, (int addr, int64_t value), ARGS(&addr, &value)) \
    R(int, -1, read_global_string, ReadGlobalString, 3, (int addr, char *out_utf8, int out_cap), ARGS(&addr, out_utf8, &out_cap)) \
    R(int, -1, read_global_int_batch, ReadGlobalIntBatch, 3, (const int *addrs, int count, int64_t *out_vals), ARGS(PTR(addrs), &count, out_vals)) \
    R(int, -1, write_global_int_batch, WriteGlobalIntBatch, 3, (const int *addrs, const int64_t *vals, int count), ARGS(PTR(addrs), PTR(vals), &count)) \
    R(int, -1, query_items_json, QueryItemsJson, 11, (int name_base, int name_stride, int name_offset, int stock_base, int cat_base, int aux_base, int aux2_base, int min_id, int max_id, char *out_json, int out_cap), ARGS(&name_base, &name_stride, &name_offset, &stock_base, &cat_base, &aux_base, &aux2_base, &min_id, &max_id, out_json, &out_cap)) \
    R(int, 0, get_saved_int_limit, GetSavedIntLimit, 0, (void), ARGS()) \
    R(int, -1, scan_global_ints, ScanGlobalInts, 6, (int mode, int64_t target_value, int max_addr, int *out_addrs, int64_t *out_vals, int max_results), ARGS(&mode, &target_value, &max_addr, out_addrs, out_vals, &max_results)) \
    V(set_ai_capture_enabled, SetAiCaptureEnabled, 1, (int enabled), ARGS(&enabled)) \
    V(set_ai_inject_enabled, SetAiInjectEnabled, 2, (int enabled, int prefer_sc), ARGS(&enabled, &prefer_sc)) \
    V(destroy, Destroy, 0, (void), ARGS())

#define DECLARE(name, method, ...) static MonoMethod *managed_##name;
#define DECLARE_RET(type, failure, ...) DECLARE(__VA_ARGS__)
METHODS(DECLARE_RET, DECLARE)
static MonoMethod *managed_save_action;
static MonoMethod *managed_import_action;
static MonoMethod *managed_patch_action;
static MonoMethod *managed_online_action;
static MonoMethod *managed_update_check;
static MonoMethod *managed_modifier_profile;
static MonoMethod *managed_detect_codepage;
static MonoMethod *managed_remember_save_folder;
static MonoMethod *managed_register_native_accel;
static int g_switch_accel_mask = 0;

int eushully_switch_get_accel_mask(void)
{
    return g_switch_accel_mask;
}

static void append_accel_diag_log(int mask, int invoked, int had_exc, const char *exc_msg)
{
    FILE *f = fopen(EUSHULLY_SD_ROOT "/crash.log", "a");
    if (!f)
        return;
    fprintf(f, "SwitchRegisterNativeAccel mask=0x%x (%d) abi=%d invoked=%d exc=%d%s%s\n",
            (unsigned)mask, mask, SWITCH_NATIVE_ACCEL_ABI_VERSION, invoked, had_exc,
            (exc_msg && exc_msg[0]) ? " detail=" : "",
            (exc_msg && exc_msg[0]) ? exc_msg : "");
    fflush(f);
    fclose(f);
}

static int call_unbox_ex(
    MonoMethod *method, void **args, void *out, size_t out_size,
    char *exc_buf, size_t exc_cap, int *had_exception)
{
    if (had_exception)
        *had_exception = 0;
    if (exc_buf && exc_cap > 0)
        exc_buf[0] = '\0';
    if (!method)
        return 0;
    void *stackdata = NULL;
    void *gc_cookie = mono_threads_enter_gc_unsafe_region(&stackdata);
    MonoObject *exception = NULL;
    MonoObject *result = mono_runtime_invoke(method, NULL, args, &exception);
    int ok = 0;
    if (exception) {
        if (had_exception)
            *had_exception = 1;
        MonoObject *to_str_exc = NULL;
        MonoString *text = mono_object_to_string(exception, &to_str_exc);
        if (text && !to_str_exc) {
            char *message = mono_string_to_utf8(text);
            if (message) {
                io_debugf("Engine call %s: %s", mono_method_get_name(method), message);
                if (exc_buf && exc_cap > 0)
                    snprintf(exc_buf, exc_cap, "%s", message);
                mono_free(message);
            }
        } else if (exc_buf && exc_cap > 0) {
            snprintf(exc_buf, exc_cap, "(exception ToString failed)");
        }
    } else if (out && out_size > 0) {
        if (result) {
            memcpy(out, mono_object_unbox(result), out_size);
            ok = 1;
        }
    } else {
        ok = 1;
    }
    mono_threads_exit_gc_unsafe_region(gc_cookie, &stackdata);
    return ok;
}

static int call_unbox(MonoMethod *method, void **args, void *out, size_t out_size)
{
    return call_unbox_ex(method, args, out, out_size, NULL, 0, NULL);
}

static int call_int(MonoMethod *method, void **args, int failure)
{
    int value = failure;
    return call_unbox(method, args, &value, sizeof(value)) ? value : failure;
}

#define WRAP_RET(type, failure, name, method, count, parameters, args) \
    type ome_##name parameters { \
        type ome_ret_ = (failure); \
        return call_unbox(managed_##name, args, &ome_ret_, sizeof(ome_ret_)) ? ome_ret_ : (failure); \
    }
#define WRAP_VOID(name, method, count, parameters, args) \
    void ome_##name parameters { (void)call_unbox(managed_##name, args, NULL, 0); }
METHODS(WRAP_RET, WRAP_VOID)

int switch_save_action(int action, const char *game, const char *name, char *out, int cap)
{
    return call_int(managed_save_action, ARGS(&action, PTR(EUSHULLY_SD_ROOT), PTR(game), PTR(name), out, &cap), -1);
}

int switch_import_action(const char *source, char *out, int cap, SwitchProgress progress)
{
    return call_int(managed_import_action, ARGS(PTR(EUSHULLY_SD_ROOT), PTR(source), out, &cap, PTR(progress)), -1);
}

int switch_patch_action(int action, const char *game, char *out, int cap)
{
    return call_int(managed_patch_action, ARGS(&action, PTR(EUSHULLY_SD_ROOT), PTR(game), out, &cap), -1);
}

static int online_consent(void)
{
    int consent = 0;
    return switch_pref_read(EUSHULLY_SD_ROOT, NULL, EUSHULLY_ONLINE_TERMS, &consent) &&
        consent == EUSHULLY_ONLINE_TERMS_VERSION ? consent : 0;
}

int switch_online_action(int action, const char *id, char *out, int cap, SwitchProgress progress)
{
    int consent = online_consent();
    if (!consent) {
        snprintf(out, cap, "Read and accept the online terms first.");
        return -1;
    }
    int concurrency = switch_download_concurrency(EUSHULLY_SD_ROOT);
    return call_int(managed_online_action, ARGS(&action, &consent, &concurrency, PTR(EUSHULLY_SD_ROOT), PTR(id),
        out, &cap, PTR(switch_http_fetch), PTR(switch_file_sha256), PTR(progress)), -1);
}

int switch_update_check(char *out, int cap, SwitchProgress progress)
{
    int consent = online_consent();
    if (!consent)
        return -1;
    return call_int(managed_update_check, ARGS(&consent, PTR(EUSHULLY_BUILD_COMMIT), out, &cap,
        PTR(switch_fetch_release), PTR(progress)), -1);
}
int eushully_switch_bind_engine(const char *assembly_path)
{
    g_switch_accel_mask = 0;
    MonoAssembly *assembly = mono_domain_assembly_open(mono_domain_get(), assembly_path);
    if (!assembly)
        return 0;
    MonoClass *klass = mono_class_from_name(mono_assembly_get_image(assembly), "Ome.NativeHost", "NativeExports");
    if (!klass)
        return 0;
#define BIND(name, method, count, ...) \
    managed_##name = mono_class_get_method_from_name(klass, #method, count); \
    if (!managed_##name) { \
        io_debugf("Missing managed method %s", #method); \
        return 0; \
    }
#define BIND_RET(type, failure, ...) BIND(__VA_ARGS__)
    METHODS(BIND_RET, BIND)
    BIND(save_action, SwitchSaveAction, 6)
    BIND(import_action, SwitchImportAction, 5)
    BIND(patch_action, SwitchPatchAction, 5)
    BIND(online_action, SwitchOnlineAction, 10)
    BIND(update_check, SwitchUpdateCheck, 6)
    BIND(modifier_profile, SwitchModifierProfile, 3)
    BIND(detect_codepage, SwitchDetectCodePage, 1)
    BIND(remember_save_folder, SwitchRememberSaveFolder, 5)
    BIND(register_native_accel, SwitchRegisterNativeAccel, 1)
    if (ome_version() != 2)
        return 0;
    char exc_msg[512];
    int had_exc = 0;
    int mask = -1;
    int invoked = call_unbox_ex(
        managed_register_native_accel,
        ARGS(PTR(&g_switch_accel_table)),
        &mask, sizeof(mask),
        exc_msg, sizeof(exc_msg),
        &had_exc);
    if (!invoked)
        mask = -1;
    g_switch_accel_mask = mask > 0 ? mask : 0;
    if (had_exc || mask < 0xFFF) {
        io_debugf("SwitchRegisterNativeAccel mask=0x%x (%d) abi=%d invoked=%d exc=%d%s%s",
                  (unsigned)mask, mask, SWITCH_NATIVE_ACCEL_ABI_VERSION, invoked, had_exc,
                  exc_msg[0] ? " detail=" : "",
                  exc_msg[0] ? exc_msg : "");
        append_accel_diag_log(mask, invoked, had_exc, exc_msg);
    }
    return 1;
}

int switch_detect_codepage(const char *path)
{
    return call_int(managed_detect_codepage, ARGS(PTR(path)), 0);
}

int switch_modifier_profile(const char *path, char *out, int cap)
{
    return call_int(managed_modifier_profile, ARGS(PTR(path), out, &cap), 0);
}

int switch_remember_save_folder(const char *game, const char *id, char *out, int cap)
{
    return call_int(managed_remember_save_folder, ARGS(PTR(EUSHULLY_SD_ROOT), PTR(game), PTR(id), out, &cap), -1);
}
