#if !defined(_WIN32) && !defined(_GNU_SOURCE)
#define _GNU_SOURCE
#endif

#include "ome_abi.h"
#include "audio_mixer.h"
#include "font_ft.h"
#include "gpu_gl.h"
#include "keymap_vk.h"

#include <SDL.h>
#include <stdint.h>
#include <stdio.h>
#include <stdlib.h>
#include <string.h>
#include <time.h>

#ifdef __SWITCH__
#include <math.h>
#include <switch.h>
#include "runtime_menu.h"
#include "locale.h"
#include "switch_host.h"
#include "switch_raster.h"
#endif

#ifdef EUSHULLY_IOS
#include "RuntimeBridge.h"
#endif

#if !defined(_WIN32)
#include <errno.h>
#include <fcntl.h>
#ifndef __SWITCH__
#include <poll.h>
#endif
#include <pthread.h>
#include <signal.h>
#include <stdatomic.h>
#include <sys/stat.h>
#include <unistd.h>
#else
#include <direct.h>
#endif

extern void eushully_font_set_prefer_sc(int prefer_sc);

#ifdef __ANDROID__
extern int eushully_android_text_entry_dialog(const char* title, const char* prompt,
                                              const char* initial_utf8, int max_chars,
                                              char* out_utf8, int out_cap);
extern void eushully_ai_text_captured(int kind, const char* utf8, int len);
extern int  eushully_ai_translate_sync(const char* utf8, int len, int cache_only, char* out_buf, int out_cap);
extern void eushully_ai_prefetch_batch(const char* payload_utf8, int len, int blocking);
extern void eushully_ai_apply_desired_state(void);
#endif

#define EUSHULLY_USEREVENT_CANCEL_TOUCH 0x45544348 /* 'ETCH' */

#ifdef __ANDROID__
#include <android/log.h>
#define LOGI(...) __android_log_print(ANDROID_LOG_INFO, "EushullySDL", __VA_ARGS__)
#define LOGW(...) __android_log_print(ANDROID_LOG_WARN, "EushullySDL", __VA_ARGS__)
#define LOGE(...) __android_log_print(ANDROID_LOG_ERROR, "EushullySDL", __VA_ARGS__)
#else
#define LOGI(...) do { fprintf(stdout, "[I] " __VA_ARGS__); fputc('\n', stdout); fflush(stdout); } while (0)
#define LOGW(...) do { fprintf(stderr, "[W] " __VA_ARGS__); fputc('\n', stderr); fflush(stderr); } while (0)
#define LOGE(...) do { fprintf(stderr, "[E] " __VA_ARGS__); fputc('\n', stderr); fflush(stderr); } while (0)
#endif

#define CRASH_PATH_CAP        1024u
#define CRASH_ID_CAP          256u
#define CRASH_LOG_RING_SLOTS  64u
#define CRASH_LOG_RING_LINE   256u

static SDL_Window* g_window = NULL;
static SDL_GLContext g_gl_ctx = NULL;
static SDL_Renderer* g_renderer = NULL;
static SDL_Texture* g_texture = NULL;
#ifdef __SWITCH__
static SDL_Surface* g_switch_surface = NULL;
#endif
static int g_use_gpu = 0;
static int g_canvas_w = 800;
static int g_canvas_h = 600;
static int g_win_w = 800;
static int g_win_h = 600;
static int g_draw_w = 800;
static int g_draw_h = 600;
static SDL_Rect g_viewport = { 0, 0, 800, 600 };
#if !defined(_WIN32)
static _Atomic int g_running = 1;
static _Atomic int g_app_paused = 0;
static _Atomic int g_needs_present = 0;
static _Atomic int g_metrics_dirty = 0;
static _Atomic int g_touch_cancel_requested = 0;
static _Atomic int g_sdl_events_ready = 0;
static _Atomic int g_pending_window_mode = -1;
static _Atomic int g_pending_trim_level = 0;
static _Atomic int g_pending_save_flush = 0;
static _Atomic int g_session_active = 0;
static _Atomic int g_initial_prefer_sc = 0;
#define ATOMIC_LOAD_ACQ(v)       atomic_load_explicit(&(v), memory_order_acquire)
#define ATOMIC_STORE_REL(v, val) atomic_store_explicit(&(v), (val), memory_order_release)
#define ATOMIC_XCHG_ACQREL(v, val) atomic_exchange_explicit(&(v), (val), memory_order_acq_rel)
#else
static volatile int g_running = 1;
static volatile int g_app_paused = 0;
static volatile int g_needs_present = 0;
static volatile int g_metrics_dirty = 0;
static volatile int g_touch_cancel_requested = 0;
static volatile int g_sdl_events_ready = 0;
static volatile int g_pending_window_mode = -1;
static volatile int g_pending_trim_level = 0;
static volatile int g_pending_save_flush = 0;
static volatile int g_session_active = 0;
static volatile int g_initial_prefer_sc = 0;
#define ATOMIC_LOAD_ACQ(v)       (v)
#define ATOMIC_STORE_REL(v, val) ((v) = (val))
static inline int win32_xchg_int(volatile int* p, int val) { int old = *p; *p = val; return old; }
#define ATOMIC_XCHG_ACQREL(v, val) win32_xchg_int(&(v), (val))
#endif
static int g_headless = 0;

/* Static crash metadata & lock-free recent-log ring buffer (async-signal-safe). */
static char g_crash_log_path[CRASH_PATH_CAP];
static char g_crash_save_dir[CRASH_PATH_CAP];
static char g_crash_game_root[CRASH_PATH_CAP];
static char g_crash_game_id[CRASH_ID_CAP];
static int  g_crash_abi_version = 2;

static char g_log_ring[CRASH_LOG_RING_SLOTS][CRASH_LOG_RING_LINE];
#if !defined(_WIN32)
static atomic_int g_quit_requested = 0;
static atomic_uint g_log_ring_next = 0;
static atomic_uint g_log_ring_gen[CRASH_LOG_RING_SLOTS];
static atomic_int g_in_crash_handler = 0;
static atomic_uintptr_t g_crash_owner_thread = 0;
#ifndef __SWITCH__
_Alignas(16) static unsigned char g_crash_alt_stack[65536];
static atomic_int g_suppress_crash_reports = 0;
static const int g_crash_signals[] = { SIGSEGV, SIGABRT, SIGBUS, SIGFPE, SIGILL };
#define NR_CRASH_SIGNALS (sizeof(g_crash_signals) / sizeof(g_crash_signals[0]))
static struct sigaction g_old_sigactions[NR_CRASH_SIGNALS];
static struct sigaction g_crash_sigaction;
static int g_crash_handlers_installed = 0;
#endif
#else
static volatile int g_quit_requested = 0;
static volatile unsigned int g_log_ring_next = 0;
#endif

static size_t crash_strlen(const char* s) {
    if (!s) return 0;
    size_t n = 0;
    while (s[n] != '\0') n++;
    return n;
}

static void crash_copy_str(char* dst, size_t cap, const char* src) {
    if (!dst || cap == 0) return;
    dst[0] = '\0';
    if (!src || !src[0]) return;
    size_t len = crash_strlen(src);
    if (len + 1 > cap) return;
    for (size_t i = 0; i < len; i++) {
        dst[i] = src[i];
    }
    dst[len] = '\0';
}

static void crash_log_ring_push(int level, const char* msg) {
    if (!msg || !msg[0]) return;
    char tmp[CRASH_LOG_RING_LINE];
    const char* prefix = (level >= 2) ? "[E] " : ((level == 1) ? "[W] " : "[I] ");
    size_t pos = 0;
    while (prefix[pos] != '\0' && pos + 1 < CRASH_LOG_RING_LINE) {
        tmp[pos] = prefix[pos];
        pos++;
    }
    size_t i = 0;
    for (; msg[i] != '\0' && pos + 1 < CRASH_LOG_RING_LINE; i++) {
        char ch = msg[i];
        if (ch == '\r' || ch == '\n') ch = ' ';
        tmp[pos++] = ch;
    }
    if (msg[i] != '\0' && (((unsigned char)msg[i] & 0xC0u) == 0x80u)) {
        while (pos > 0 && (((unsigned char)tmp[pos - 1] & 0xC0u) == 0x80u)) {
            pos--;
        }
        if (pos > 0 && (((unsigned char)tmp[pos - 1] & 0xC0u) == 0xC0u)) {
            pos--;
        }
    }
    tmp[pos] = '\0';
#if !defined(_WIN32)
    unsigned int seq = atomic_fetch_add_explicit(&g_log_ring_next, 1u, memory_order_acq_rel);
    unsigned int slot = seq % CRASH_LOG_RING_SLOTS;
    unsigned int gen = atomic_fetch_add_explicit(&g_log_ring_gen[slot], 1u, memory_order_acq_rel);
    atomic_thread_fence(memory_order_release);
    char* dst = g_log_ring[slot];
    memcpy(dst, tmp, pos + 1);
    dst[CRASH_LOG_RING_LINE - 1] = '\0';
    atomic_thread_fence(memory_order_release);
    atomic_store_explicit(&g_log_ring_gen[slot], (gen + 2u) & ~1u, memory_order_release);
#else
    unsigned int seq = g_log_ring_next++;
    char* dst = g_log_ring[seq % CRASH_LOG_RING_SLOTS];
    memcpy(dst, tmp, pos + 1);
    dst[CRASH_LOG_RING_LINE - 1] = '\0';
#endif
}

#if !defined(_WIN32)
static int crash_streq(const char* a, const char* b) {
    if (!a || !b) return 0;
    size_t i = 0;
    while (a[i] != '\0' && b[i] != '\0') {
        if (a[i] != b[i]) return 0;
        i++;
    }
    return a[i] == b[i];
}

static int crash_ends_with(const char* s, size_t len, const char* suffix, size_t suffix_len) {
    if (len < suffix_len) return 0;
    for (size_t i = 0; i < suffix_len; i++) {
        if (s[len - suffix_len + i] != suffix[i]) return 0;
    }
    return 1;
}

static void crash_join_path(char* dst, size_t dst_cap, const char* dir, const char* file) {
    if (!dst || dst_cap == 0) return;
    dst[0] = '\0';
    if (!dir || !dir[0] || !file || !file[0]) return;
    size_t dlen = crash_strlen(dir);
    while (dlen > 1 && dir[dlen - 1] == '/') {
        dlen--;
    }
    size_t flen = crash_strlen(file);
    int need_slash = (dlen > 0 && dir[dlen - 1] != '/') ? 1 : 0;
    if (dlen + (size_t)need_slash + flen + 1 > dst_cap) return;
    size_t pos = 0;
    for (size_t i = 0; i < dlen; i++) dst[pos++] = dir[i];
    if (need_slash) dst[pos++] = '/';
    for (size_t i = 0; i < flen; i++) dst[pos++] = file[i];
    dst[pos] = '\0';
}

static int crash_path_in_list(char paths[][CRASH_PATH_CAP], int count, const char* candidate) {
    for (int i = 0; i < count; i++) {
        if (crash_streq(paths[i], candidate)) return 1;
    }
    return 0;
}

static int crash_write_all(int fd, const char* buf, size_t len) {
    size_t off = 0;
    while (off < len) {
        ssize_t n = write(fd, buf + off, len - off);
        if (n < 0) {
            if (errno == EINTR) continue;
            return -1;
        }
        if (n == 0) return -1;
        off += (size_t)n;
    }
    return 0;
}

static int crash_write_str(int fd, const char* s) {
    if (!s || !s[0]) return 0;
    return crash_write_all(fd, s, crash_strlen(s));
}

static void crash_write_str_bounded(int fd, const char* s, size_t max_len) {
    if (!s || max_len == 0) return;
    size_t len = 0;
    while (len < max_len && s[len] != '\0') len++;
    if (len > 0) {
        (void)crash_write_all(fd, s, len);
    }
}

static void crash_write_uint(int fd, uint64_t val) {
    char tmp[24];
    size_t pos = sizeof(tmp);
    do {
        tmp[--pos] = (char)('0' + (val % 10u));
        val /= 10u;
    } while (val != 0u && pos > 0);
    (void)crash_write_all(fd, tmp + pos, sizeof(tmp) - pos);
}

static void crash_write_hex(int fd, uintptr_t val) {
    static const char hex_digits[] = "0123456789abcdef";
    char tmp[2 + sizeof(uintptr_t) * 2];
    tmp[0] = '0';
    tmp[1] = 'x';
    for (size_t i = sizeof(uintptr_t) * 2; i > 0; i--) {
        tmp[1 + i] = hex_digits[val & 0xFu];
        val >>= 4;
    }
    (void)crash_write_all(fd, tmp, sizeof(tmp));
}

static const char* crash_signal_name(int sig) {
    switch (sig) {
        case SIGSEGV: return "SIGSEGV";
        case SIGABRT: return "SIGABRT";
        case SIGBUS:  return "SIGBUS";
        case SIGFPE:  return "SIGFPE";
        case SIGILL:  return "SIGILL";
        default:      return "UNKNOWN";
    }
}

static int crash_build_history_path(const char* crash_path, char* out, size_t out_cap) {
    if (!crash_path || !crash_path[0] || !out || out_cap == 0) return -1;
    out[0] = '\0';
    size_t len = crash_strlen(crash_path);
    static const char crash_suffix[] = "crash.log";
    static const char hist_suffix[]  = "crash_history.log";
    static const char log_suffix[]   = ".log";
    static const char repl_suffix[]  = "_history.log";
    static const char add_suffix[]   = "_history";
    const size_t crash_suffix_len = sizeof(crash_suffix) - 1;
    const size_t hist_suffix_len  = sizeof(hist_suffix) - 1;
    const size_t log_suffix_len   = sizeof(log_suffix) - 1;
    const size_t repl_suffix_len  = sizeof(repl_suffix) - 1;
    const size_t add_suffix_len   = sizeof(add_suffix) - 1;

    if (crash_ends_with(crash_path, len, crash_suffix, crash_suffix_len)) {
        size_t prefix_len = len - crash_suffix_len;
        if (prefix_len + hist_suffix_len + 1 > out_cap) return -1;
        for (size_t i = 0; i < prefix_len; i++) out[i] = crash_path[i];
        for (size_t i = 0; i < hist_suffix_len; i++) out[prefix_len + i] = hist_suffix[i];
        out[prefix_len + hist_suffix_len] = '\0';
        return 0;
    }
    if (len > log_suffix_len && crash_path[len - log_suffix_len - 1] != '/' &&
        crash_ends_with(crash_path, len, log_suffix, log_suffix_len)) {
        size_t prefix_len = len - log_suffix_len;
        if (prefix_len + repl_suffix_len + 1 > out_cap) return -1;
        for (size_t i = 0; i < prefix_len; i++) out[i] = crash_path[i];
        for (size_t i = 0; i < repl_suffix_len; i++) out[prefix_len + i] = repl_suffix[i];
        out[prefix_len + repl_suffix_len] = '\0';
        return 0;
    }
    if (len + add_suffix_len + 1 > out_cap) return -1;
    for (size_t i = 0; i < len; i++) out[i] = crash_path[i];
    for (size_t i = 0; i < add_suffix_len; i++) out[len + i] = add_suffix[i];
    out[len + add_suffix_len] = '\0';
    return 0;
}

static uint64_t crash_now_epoch_sec(void) {
    struct timespec ts;
    ts.tv_sec = 0;
    ts.tv_nsec = 0;
    if (clock_gettime(CLOCK_REALTIME, &ts) == 0 && ts.tv_sec > 0) {
        return (uint64_t)ts.tv_sec;
    }
    time_t now_sec = time(NULL);
    return now_sec > 0 ? (uint64_t)now_sec : 0u;
}

static void crash_write_game_label(int fd) {
    if (g_crash_game_id[0]) {
        (void)crash_write_str(fd, g_crash_game_id);
        return;
    }
    if (g_crash_game_root[0]) {
        size_t end = crash_strlen(g_crash_game_root);
        while (end > 0 && (g_crash_game_root[end - 1] == '/' || g_crash_game_root[end - 1] == '\\')) {
            end--;
        }
        size_t start = end;
        while (start > 0 && g_crash_game_root[start - 1] != '/' && g_crash_game_root[start - 1] != '\\') {
            start--;
        }
        if (end > start) {
            (void)crash_write_all(fd, g_crash_game_root + start, end - start);
            return;
        }
        (void)crash_write_str(fd, g_crash_game_root);
        return;
    }
    (void)crash_write_str(fd, "unknown");
}

static int crash_emit_report(int fd,
                             int is_signal, int sig, uintptr_t fault_addr,
                             const char* summary, const char* detail,
                             uint64_t epoch_sec) {
    if (crash_write_str(fd, "=== EushullyHub Crash Report ===\n") != 0) return -1;
    (void)crash_write_str(fd, "Timestamp   : epoch:");
    crash_write_uint(fd, epoch_sec);
    (void)crash_write_str(fd, "\nEngine      : OpenMaidEngine (OME ABI v");
    crash_write_uint(fd, g_crash_abi_version > 0 ? (uint64_t)g_crash_abi_version : 2u);
    (void)crash_write_str(fd, ")\nGame        : ");
    crash_write_game_label(fd);
    (void)crash_write_str(fd, "\nGame Root   : ");
    (void)crash_write_str(fd, g_crash_game_root[0] ? g_crash_game_root : "(unset)");
    (void)crash_write_str(fd, "\nSave Dir    : ");
    (void)crash_write_str(fd, g_crash_save_dir[0] ? g_crash_save_dir : "(unset)");
    (void)crash_write_str(fd, "\nCrash Type  : ");
    if (is_signal) {
        (void)crash_write_str(fd, "FATAL SIGNAL\nSignal      : ");
        (void)crash_write_str(fd, crash_signal_name(sig));
        (void)crash_write_str(fd, " (");
        crash_write_uint(fd, sig > 0 ? (uint64_t)sig : 0u);
        (void)crash_write_str(fd, ")\nFault Addr  : ");
        crash_write_hex(fd, fault_addr);
        (void)crash_write_str(fd, "\n");
    } else {
        (void)crash_write_str(fd, "FATAL ERROR\nMessage     : ");
        if (summary && summary[0]) {
            (void)crash_write_str(fd, summary);
            if (detail && detail[0]) {
                (void)crash_write_str(fd, ": ");
                (void)crash_write_str(fd, detail);
                size_t dlen = crash_strlen(detail);
                if (detail[dlen - 1] != '\n') {
                    (void)crash_write_str(fd, "\n");
                }
            } else {
                size_t slen = crash_strlen(summary);
                if (summary[slen - 1] != '\n') {
                    (void)crash_write_str(fd, "\n");
                }
            }
        } else if (detail && detail[0]) {
            (void)crash_write_str(fd, detail);
            size_t dlen = crash_strlen(detail);
            if (detail[dlen - 1] != '\n') {
                (void)crash_write_str(fd, "\n");
            }
        } else {
            (void)crash_write_str(fd, "Unknown fatal error\n");
        }
    }

    (void)crash_write_str(fd, "\n[Recent Engine Log]\n");
    unsigned int total = atomic_load_explicit(&g_log_ring_next, memory_order_acquire);
    unsigned int count = (total < CRASH_LOG_RING_SLOTS) ? total : CRASH_LOG_RING_SLOTS;
    unsigned int start = (total > CRASH_LOG_RING_SLOTS) ? (total - CRASH_LOG_RING_SLOTS) : 0u;
    if (count == 0u) {
        (void)crash_write_str(fd, "(none)\n");
    } else {
        int emitted_any = 0;
        char snap[CRASH_LOG_RING_LINE];
        for (unsigned int i = 0; i < count; i++) {
            unsigned int target_seq = start + i;
            unsigned int slot = target_seq % CRASH_LOG_RING_SLOTS;
            unsigned int g1 = atomic_load_explicit(&g_log_ring_gen[slot], memory_order_acquire);
            if (g1 == 0u || (g1 & 1u) != 0u) {
                continue;
            }
            memcpy(snap, g_log_ring[slot], CRASH_LOG_RING_LINE);
            atomic_thread_fence(memory_order_acquire);
            unsigned int g2 = atomic_load_explicit(&g_log_ring_gen[slot], memory_order_acquire);
            if (g1 != g2) {
                continue;
            }
            snap[CRASH_LOG_RING_LINE - 1] = '\0';
            if (snap[0] != '\0') {
                crash_write_str_bounded(fd, snap, CRASH_LOG_RING_LINE - 1);
                (void)crash_write_str(fd, "\n");
                emitted_any = 1;
            }
        }
        if (!emitted_any) {
            (void)crash_write_str(fd, "(none)\n");
        }
    }
    return crash_write_str(fd, "=== End of Report ===\n\n");
}

static int crash_write_to_path(const char* path,
                               int is_signal, int sig, uintptr_t fault_addr,
                               const char* summary, const char* detail,
                               uint64_t epoch_sec) {
    if (!path || !path[0]) return -1;
    int wrote = 0;
    int fd = open(path, O_CREAT | O_WRONLY | O_TRUNC, 0600);
    if (fd >= 0) {
        if (crash_emit_report(fd, is_signal, sig, fault_addr, summary, detail, epoch_sec) == 0) {
            wrote = 1;
        }
        (void)fsync(fd);
        (void)close(fd);
    }

    char hist_path[CRASH_PATH_CAP];
    if (crash_build_history_path(path, hist_path, sizeof(hist_path)) == 0 &&
        !crash_streq(path, hist_path)) {
        int hfd = open(hist_path, O_CREAT | O_WRONLY | O_APPEND, 0600);
        if (hfd >= 0) {
            (void)crash_emit_report(hfd, is_signal, sig, fault_addr, summary, detail, epoch_sec);
            (void)fsync(hfd);
            (void)close(hfd);
        }
    }
    return wrote ? 0 : -1;
}

static void crash_write_all_targets(int is_signal, int sig, uintptr_t fault_addr,
                                    const char* summary, const char* detail,
                                    uint64_t epoch_sec) {
    char targets[4][CRASH_PATH_CAP];
    int target_count = 0;

    if (g_crash_log_path[0]) {
        crash_copy_str(targets[target_count++], CRASH_PATH_CAP, g_crash_log_path);
    }
    if (g_crash_save_dir[0]) {
        char p[CRASH_PATH_CAP];
        crash_join_path(p, sizeof(p), g_crash_save_dir, "crash.log");
        if (p[0] && !crash_path_in_list(targets, target_count, p)) {
            crash_copy_str(targets[target_count++], CRASH_PATH_CAP, p);
        }
    }
    if (g_crash_game_root[0]) {
        char p[CRASH_PATH_CAP];
        crash_join_path(p, sizeof(p), g_crash_game_root, "crash.log");
        if (p[0] && !crash_path_in_list(targets, target_count, p)) {
            crash_copy_str(targets[target_count++], CRASH_PATH_CAP, p);
        }
    }
#ifdef __ANDROID__
    if (!g_crash_log_path[0]) {
        static const char android_fallback[] =
            "/storage/emulated/0/Android/data/io.github.eushullyhub/files/crash.log";
        if (!crash_path_in_list(targets, target_count, android_fallback)) {
            crash_copy_str(targets[target_count++], CRASH_PATH_CAP, android_fallback);
        }
    }
#endif

    for (int i = 0; i < target_count; i++) {
        (void)crash_write_to_path(targets[i], is_signal, sig, fault_addr, summary, detail, epoch_sec);
    }
}

#ifndef __SWITCH__
static void crash_signal_handler(int sig, siginfo_t* info, void* ucontext);

static int sigaction_has_chained_handler(const struct sigaction* prev) {
    if (!prev) return 0;
    if (prev->sa_flags & SA_SIGINFO) {
        return prev->sa_sigaction != NULL && prev->sa_sigaction != crash_signal_handler;
    }
    return prev->sa_handler != SIG_DFL && prev->sa_handler != SIG_IGN && prev->sa_handler != NULL;
}

static void crash_signal_handler(int sig, siginfo_t* info, void* ucontext) {
    int suppressed = atomic_load_explicit(&g_suppress_crash_reports, memory_order_acquire) != 0;

    // On SIGSEGV and SIGFPE, ART and .NET NativeAOT raise recoverable hardware faults
    // (null checks, divide-by-zero/overflow, GC barriers, stack probes) and handle them
    // internally before returning. Chain to prev FIRST without mutating process-wide
    // sigaction (avoiding multithreaded sigaction races). If prev recovers the fault it
    // returns leaving crash_signal_handler installed; if fatal it either calls abort()
    // (SIGABRT -> logged below) or replaces the handler (e.g. SIG_DFL / debuggerd) before
    // returning (detected and logged below).
    if (sig == SIGSEGV || sig == SIGFPE) {
        const struct sigaction* prev = NULL;
        for (size_t i = 0; i < NR_CRASH_SIGNALS; i++) {
            if (g_crash_signals[i] == sig) {
                prev = &g_old_sigactions[i];
                break;
            }
        }
        if (sigaction_has_chained_handler(prev)) {
            if (prev->sa_flags & SA_SIGINFO) {
                prev->sa_sigaction(sig, info, ucontext);
            } else {
                prev->sa_handler(sig);
            }
            struct sigaction cur;
            memset(&cur, 0, sizeof(cur));
            int still_installed = 0;
            if (sigaction(sig, NULL, &cur) == 0) {
                still_installed = ((cur.sa_flags & SA_SIGINFO) && cur.sa_sigaction == crash_signal_handler);
            }
            if (still_installed) {
                return;
            }
            // prev uninstalled crash_signal_handler (e.g. reset to SIG_DFL / debuggerd for a fatal fault)
            // and returned to die: record crash.log now before returning to the faulting instruction.
            if (!suppressed && atomic_exchange_explicit(&g_in_crash_handler, 1, memory_order_acq_rel) == 0) {
                atomic_store_explicit(&g_crash_owner_thread, (uintptr_t)pthread_self(), memory_order_release);
                uintptr_t fault_addr = info ? (uintptr_t)info->si_addr : 0u;
                uint64_t epoch_sec = crash_now_epoch_sec();
                crash_write_all_targets(1, sig, fault_addr, NULL, NULL, epoch_sec);
                (void)crash_emit_report(STDERR_FILENO, 1, sig, fault_addr, NULL, NULL, epoch_sec);
            }
            return;
        }
    }

    uintptr_t self = (uintptr_t)pthread_self();
    if (atomic_exchange_explicit(&g_in_crash_handler, 1, memory_order_acq_rel) != 0) {
        if (atomic_load_explicit(&g_crash_owner_thread, memory_order_acquire) != self) {
            /* Another thread is flushing crash.log; wait briefly so we don't truncate it. */
            (void)poll(NULL, 0, 500);
            (void)poll(NULL, 0, 500);
        }
        sigset_t unblock_re;
        sigemptyset(&unblock_re);
        sigaddset(&unblock_re, sig);
        (void)sigprocmask(SIG_UNBLOCK, &unblock_re, NULL);
        signal(sig, SIG_DFL);
        raise(sig);
        _exit(128 + sig);
    }
    atomic_store_explicit(&g_crash_owner_thread, self, memory_order_release);

    if (!suppressed) {
        uintptr_t fault_addr = info ? (uintptr_t)info->si_addr : 0u;
        uint64_t epoch_sec = crash_now_epoch_sec();
        crash_write_all_targets(1, sig, fault_addr, NULL, NULL, epoch_sec);
        (void)crash_emit_report(STDERR_FILENO, 1, sig, fault_addr, NULL, NULL, epoch_sec);
    }

    for (size_t i = 0; i < NR_CRASH_SIGNALS; i++) {
        if (g_crash_signals[i] != sig) continue;
        const struct sigaction* prev = &g_old_sigactions[i];
        (void)sigaction(sig, prev, NULL);
        if ((prev->sa_flags & SA_SIGINFO) && prev->sa_sigaction &&
            prev->sa_sigaction != crash_signal_handler) {
            prev->sa_sigaction(sig, info, ucontext);
            /* Only re-arm if the chained handler kept itself installed (recoverable fault)
               and crash reporting has not been suppressed during clean shutdown. */
            struct sigaction cur;
            memset(&cur, 0, sizeof(cur));
            if (sigaction(sig, NULL, &cur) == 0 &&
                (cur.sa_flags & SA_SIGINFO) &&
                cur.sa_sigaction == prev->sa_sigaction) {
                if (!suppressed && atomic_load_explicit(&g_suppress_crash_reports, memory_order_acquire) == 0) {
                    (void)sigaction(sig, &g_crash_sigaction, NULL);
                }
                atomic_store_explicit(&g_crash_owner_thread, 0u, memory_order_release);
                atomic_store_explicit(&g_in_crash_handler, 0, memory_order_release);
            }
            return;
        }
        if (!(prev->sa_flags & SA_SIGINFO) &&
            prev->sa_handler != SIG_DFL && prev->sa_handler != SIG_IGN &&
            prev->sa_handler != NULL) {
            prev->sa_handler(sig);
            struct sigaction cur;
            memset(&cur, 0, sizeof(cur));
            if (sigaction(sig, NULL, &cur) == 0 &&
                !(cur.sa_flags & SA_SIGINFO) &&
                cur.sa_handler == prev->sa_handler) {
                if (!suppressed && atomic_load_explicit(&g_suppress_crash_reports, memory_order_acquire) == 0) {
                    (void)sigaction(sig, &g_crash_sigaction, NULL);
                }
                atomic_store_explicit(&g_crash_owner_thread, 0u, memory_order_release);
                atomic_store_explicit(&g_in_crash_handler, 0, memory_order_release);
            }
            return;
        }
        break;
    }

    sigset_t unblock;
    sigemptyset(&unblock);
    sigaddset(&unblock, sig);
    (void)sigprocmask(SIG_UNBLOCK, &unblock, NULL);
    signal(sig, SIG_DFL);
    raise(sig);
    _exit(128 + sig);
}

static void install_crash_signal_handlers(void) {
    atomic_store_explicit(&g_suppress_crash_reports, 0, memory_order_release);
    stack_t ss;
    memset(&ss, 0, sizeof(ss));
    ss.ss_sp = g_crash_alt_stack;
    ss.ss_size = sizeof(g_crash_alt_stack);
    ss.ss_flags = 0;
    (void)sigaltstack(&ss, NULL);

    memset(&g_crash_sigaction, 0, sizeof(g_crash_sigaction));
    g_crash_sigaction.sa_sigaction = crash_signal_handler;
    sigemptyset(&g_crash_sigaction.sa_mask);
    g_crash_sigaction.sa_flags = SA_ONSTACK | SA_SIGINFO;

    for (size_t i = 0; i < NR_CRASH_SIGNALS; i++) {
        (void)sigaction(g_crash_signals[i], &g_crash_sigaction, &g_old_sigactions[i]);
    }
    g_crash_handlers_installed = 1;
}

static void restore_crash_signal_handlers(void) {
    atomic_store_explicit(&g_suppress_crash_reports, 1, memory_order_release);
    if (!g_crash_handlers_installed) return;
    for (size_t i = 0; i < NR_CRASH_SIGNALS; i++) {
        (void)sigaction(g_crash_signals[i], &g_old_sigactions[i], NULL);
    }
    g_crash_handlers_installed = 0;
}
#else
static void install_crash_signal_handlers(void) {}
static void restore_crash_signal_handlers(void) {}
#endif
#else
static void restore_crash_signal_handlers(void) {}
#endif /* !defined(_WIN32) */

static void write_fatal_error_report(const char* summary, const char* detail) {
#if !defined(_WIN32)
    if (atomic_exchange_explicit(&g_in_crash_handler, 1, memory_order_acq_rel) != 0) return;
    atomic_store_explicit(&g_crash_owner_thread, (uintptr_t)pthread_self(), memory_order_release);
    uint64_t epoch_sec = crash_now_epoch_sec();
    crash_write_all_targets(0, 0, 0u, summary, detail, epoch_sec);
    atomic_store_explicit(&g_crash_owner_thread, 0u, memory_order_release);
    atomic_store_explicit(&g_in_crash_handler, 0, memory_order_release);
#else
    (void)summary;
    (void)detail;
#endif
}

static void cb_log_msg(int level, const char* msg) {
    if (!msg) return;
    crash_log_ring_push(level, msg);
    if (level >= 2) LOGE("%s", msg);
    else if (level == 1) LOGW("%s", msg);
    else LOGI("%s", msg);
}

static void cb_cursor_set(const uint8_t* rgba, int w, int h, int hx, int hy) {
    (void)rgba; (void)w; (void)h; (void)hx; (void)hy;
    // Custom OS cursor optional on desktop; touch/virtual cursor handled by hub on mobile.
}

static void cb_cursor_clear(void) {}
static void cb_cursor_warp(int x, int y) { (void)x; (void)y; }

static void cb_window_set_mode(int windowed) {
#if defined(__ANDROID__) || defined(EUSHULLY_IOS) || defined(__SWITCH__)
    (void)windowed;
    // Mobile/Switch always run fullscreen; avoid calling SDL window APIs from the engine background thread.
#else
    // Defer SDL_SetWindowFullscreen to the main SDL thread (calling Xlib/Cocoa from ome-engine aborts).
    ATOMIC_STORE_REL(g_pending_window_mode, windowed ? 1 : 0);
#endif
}

static void cb_dialog_message(const char* title, const char* body, int is_error) {
    // Invoked from the C# ome-engine background thread where SDL_ShowSimpleMessageBox is unsafe
    // across X11, Cocoa, and Android/iOS Looper; always log safely instead.
    if (is_error) {
        LOGE("[dialog] %s: %s", title ? title : "", body ? body : "");
    } else {
        LOGI("[dialog] %s: %s", title ? title : "", body ? body : "");
    }
}

static int is_quit_requested(void);

#ifdef __SWITCH__
typedef struct {
    SDL_mutex* mtx;
    SDL_cond*  cond;
    int pending;
    int done;
    int cancelled;
    int result;
    char prompt[256];
    char initial_utf8[1024];
    int max_chars;
    char out_utf8[1024];
} SwitchTextEntryReq;

static SwitchTextEntryReq g_switch_text_entry = {0};
static atomic_int g_switch_text_entry_pending = 0;

static void switch_text_entry_init(void) {
    // Keep mtx and cond alive for the entire process lifetime: ome_destroy() may
    // time out while the engine thread is still unwinding out of cb_dialog_text_entry(),
    // and Switch relaunches reuse the same synchronization primitives.
    if (!g_switch_text_entry.mtx && !g_switch_text_entry.cond) {
        SDL_mutex* mtx = SDL_CreateMutex();
        SDL_cond* cond = mtx ? SDL_CreateCond() : NULL;
        if (mtx && cond) {
            g_switch_text_entry.mtx = mtx;
            g_switch_text_entry.cond = cond;
        } else {
            if (cond) SDL_DestroyCond(cond);
            if (mtx) SDL_DestroyMutex(mtx);
        }
    }
    if (g_switch_text_entry.mtx) {
        SDL_LockMutex(g_switch_text_entry.mtx);
    }
    atomic_store_explicit(&g_switch_text_entry_pending, 0, memory_order_release);
    g_switch_text_entry.pending = 0;
    g_switch_text_entry.done = 0;
    g_switch_text_entry.cancelled = 0;
    g_switch_text_entry.result = 0;
    g_switch_text_entry.max_chars = 0;
    memset(g_switch_text_entry.prompt, 0, sizeof(g_switch_text_entry.prompt));
    memset(g_switch_text_entry.initial_utf8, 0, sizeof(g_switch_text_entry.initial_utf8));
    memset(g_switch_text_entry.out_utf8, 0, sizeof(g_switch_text_entry.out_utf8));
    if (g_switch_text_entry.mtx) {
        SDL_UnlockMutex(g_switch_text_entry.mtx);
    }
}

static void switch_text_entry_cancel_all(void) {
    atomic_store_explicit(&g_switch_text_entry_pending, 0, memory_order_release);
    if (!g_switch_text_entry.mtx) return;
    SDL_LockMutex(g_switch_text_entry.mtx);
    g_switch_text_entry.cancelled = 1;
    g_switch_text_entry.pending = 0;
    g_switch_text_entry.result = 0;
    g_switch_text_entry.done = 1;
    atomic_store_explicit(&g_switch_text_entry_pending, 0, memory_order_release);
    if (g_switch_text_entry.cond) {
        SDL_CondBroadcast(g_switch_text_entry.cond);
    }
    SDL_UnlockMutex(g_switch_text_entry.mtx);
}

static void switch_text_entry_destroy(void) {
    // Never destroy mtx/cond here: a timed-out engine thread may still be inside
    // cb_dialog_text_entry() and Switch relaunches reuse these primitives.
    switch_text_entry_cancel_all();
}
#endif

static int cb_dialog_text_entry(const char* prompt, const char* initial_utf8, int max_chars,
                                char* out_buf, int out_buf_cap) {
#ifdef __ANDROID__
    if (!g_headless) {
        return eushully_android_text_entry_dialog(
            "",
            prompt ? prompt : "",
            initial_utf8 ? initial_utf8 : "",
            max_chars,
            out_buf,
            out_buf_cap);
    }
#elif defined(__SWITCH__)
    if (!g_headless && out_buf && out_buf_cap > 0) {
        if (!g_switch_text_entry.mtx || !g_switch_text_entry.cond)
            return 0;
        SDL_LockMutex(g_switch_text_entry.mtx);
        if (g_switch_text_entry.cancelled || is_quit_requested() || !ATOMIC_LOAD_ACQ(g_running)) {
            SDL_UnlockMutex(g_switch_text_entry.mtx);
            return 0;
        }
        snprintf(g_switch_text_entry.prompt, sizeof(g_switch_text_entry.prompt),
                 "%s", prompt ? prompt : "");
        snprintf(g_switch_text_entry.initial_utf8, sizeof(g_switch_text_entry.initial_utf8),
                 "%s", initial_utf8 ? initial_utf8 : "");
        g_switch_text_entry.max_chars = max_chars;
        g_switch_text_entry.out_utf8[0] = '\0';
        g_switch_text_entry.result = 0;
        g_switch_text_entry.done = 0;
        g_switch_text_entry.pending = 1;
        atomic_store_explicit(&g_switch_text_entry_pending, 1, memory_order_release);
        SDL_CondBroadcast(g_switch_text_entry.cond);

        while (!g_switch_text_entry.done) {
            if (g_switch_text_entry.cancelled || is_quit_requested() || !ATOMIC_LOAD_ACQ(g_running)) {
                g_switch_text_entry.pending = 0;
                atomic_store_explicit(&g_switch_text_entry_pending, 0, memory_order_release);
                SDL_UnlockMutex(g_switch_text_entry.mtx);
                return 0;
            }
            SDL_CondWaitTimeout(g_switch_text_entry.cond, g_switch_text_entry.mtx, 50);
        }

        int ok = (!g_switch_text_entry.cancelled && g_switch_text_entry.result) ? 1 : 0;
        if (ok) {
            snprintf(out_buf, (size_t)out_buf_cap, "%s", g_switch_text_entry.out_utf8);
        }
        SDL_UnlockMutex(g_switch_text_entry.mtx);
        return ok;
    }
#endif
    (void)prompt; (void)max_chars;
    if (out_buf && out_buf_cap > 0) {
        snprintf(out_buf, (size_t)out_buf_cap, "%s", initial_utf8 ? initial_utf8 : "");
    }
    return 1;
}

static SDL_Rect compute_viewport_for_size(int win_w, int win_h) {
    SDL_Rect vp = { 0, 0, win_w > 0 ? win_w : 1, win_h > 0 ? win_h : 1 };
    if (win_w <= 0 || win_h <= 0 || g_canvas_w <= 0 || g_canvas_h <= 0) return vp;
    double scale_x = (double)win_w / (double)g_canvas_w;
    double scale_y = (double)win_h / (double)g_canvas_h;
    double scale = scale_x < scale_y ? scale_x : scale_y;
    int dst_w = (int)(g_canvas_w * scale + 0.5);
    int dst_h = (int)(g_canvas_h * scale + 0.5);
    vp.x = (win_w - dst_w) / 2;
    vp.y = (win_h - dst_h) / 2;
    vp.w = dst_w > 0 ? dst_w : 1;
    vp.h = dst_h > 0 ? dst_h : 1;
    return vp;
}

static void compute_viewport(int win_w, int win_h) {
    if (win_w <= 0 || win_h <= 0 || g_canvas_w <= 0 || g_canvas_h <= 0) return;
    g_viewport = compute_viewport_for_size(win_w, win_h);
}

static void refresh_window_metrics(void) {
#ifdef __SWITCH__
    int sw = SWITCH_VIDEO_WIDTH, sh = SWITCH_VIDEO_HEIGHT;
    eushully_switch_video_get_size(&sw, &sh);
    g_draw_w = sw > 0 ? sw : SWITCH_VIDEO_WIDTH;
    g_draw_h = sh > 0 ? sh : SWITCH_VIDEO_HEIGHT;
    g_win_w = g_draw_w;
    g_win_h = g_draw_h;
#else
    int ww = 0, wh = 0;
    if (g_window) {
        SDL_GetWindowSize(g_window, &ww, &wh);
    } else {
        ww = g_canvas_w;
        wh = g_canvas_h;
    }
    g_win_w = ww > 0 ? ww : 1;
    g_win_h = wh > 0 ? wh : 1;

    int dw = 0, dh = 0;
    if (g_use_gpu && g_window) {
        SDL_GL_GetDrawableSize(g_window, &dw, &dh);
    } else if (g_renderer) {
        SDL_GetRendererOutputSize(g_renderer, &dw, &dh);
    } else {
        dw = g_win_w;
        dh = g_win_h;
    }
    g_draw_w = dw > 0 ? dw : 1;
    g_draw_h = dh > 0 ? dh : 1;
#endif

    compute_viewport(g_draw_w, g_draw_h);
}

static void map_window_to_canvas(int wx, int wy, int* cx, int* cy) {
    double nx = (double)(wx - g_viewport.x) / (double)g_viewport.w;
    double ny = (double)(wy - g_viewport.y) / (double)g_viewport.h;
    int x = (int)(nx * g_canvas_w);
    int y = (int)(ny * g_canvas_h);
    if (x < 0) x = 0;
    if (x >= g_canvas_w) x = g_canvas_w - 1;
    if (y < 0) y = 0;
    if (y >= g_canvas_h) y = g_canvas_h - 1;
    *cx = x;
    *cy = y;
}

static int save_rgba_bmp(const char* path, const uint8_t* rgba, int w, int h) {
    if (!path || !rgba || w <= 0 || h <= 0) return -1;
    SDL_Surface* surf = SDL_CreateRGBSurfaceWithFormatFrom(
        (void*)rgba, w, h, 32, w * 4, SDL_PIXELFORMAT_ABGR8888);
    if (!surf) {
        LOGE("[shot] surface create failed: %s", SDL_GetError());
        return -1;
    }
    int status = SDL_SaveBMP(surf, path);
    if (status == 0) {
        LOGI("[shot] saved %dx%d BMP -> %s", w, h, path);
    } else {
        LOGE("[shot] SDL_SaveBMP failed: %s", SDL_GetError());
    }
    SDL_FreeSurface(surf);
    return status;
}

#ifdef EUSHULLY_HAVE_LIBPNG
#include <png.h>
#endif

static const uint8_t* g_last_sw_frame = NULL;
static int g_last_sw_w = 0;
static int g_last_sw_h = 0;
static char g_shot_req_path[1024] = { 0 };
#if !defined(_WIN32)
static _Atomic int g_shot_req_state = 0; // 0=idle, 1=pending, 2=ok, -1=err
#else
static volatile int g_shot_req_state = 0; // 0=idle, 1=pending, 2=ok, -1=err
#endif

#ifdef EUSHULLY_HAVE_LIBPNG
static int save_rgba_png(const char* path, const uint8_t* rgba, int w, int h) {
    if (!path || !rgba || w <= 0 || h <= 0) return -1;
    FILE* fp = fopen(path, "wb");
    if (!fp) return -1;
    png_structp png = png_create_write_struct(PNG_LIBPNG_VER_STRING, NULL, NULL, NULL);
    if (!png) { fclose(fp); return -1; }
    png_infop info = png_create_info_struct(png);
    if (!info) { png_destroy_write_struct(&png, NULL); fclose(fp); return -1; }
    if (setjmp(png_jmpbuf(png))) {
        png_destroy_write_struct(&png, &info);
        fclose(fp);
        return -1;
    }
    png_init_io(png, fp);
    png_set_IHDR(png, info, (png_uint_32)w, (png_uint_32)h, 8,
                 PNG_COLOR_TYPE_RGBA, PNG_INTERLACE_NONE,
                 PNG_COMPRESSION_TYPE_DEFAULT, PNG_FILTER_TYPE_DEFAULT);
    png_write_info(png, info);
    for (int y = 0; y < h; y++) {
        png_write_row(png, (png_const_bytep)(rgba + (size_t)y * (size_t)w * 4));
    }
    png_write_end(png, NULL);
    png_destroy_write_struct(&png, &info);
    fclose(fp);
    return 0;
}
#endif

static int save_rgba_image(const char* path, const uint8_t* rgba, int w, int h) {
#ifdef EUSHULLY_HAVE_LIBPNG
    size_t len = path ? strlen(path) : 0;
    if (len >= 4 && (strcmp(path + len - 4, ".png") == 0 || strcmp(path + len - 4, ".PNG") == 0)) {
        return save_rgba_png(path, rgba, w, h);
    }
#endif
    return save_rgba_bmp(path, rgba, w, h);
}

int eushully_request_screenshot(const char* path) {
    if (!path || !path[0] || strlen(path) >= sizeof(g_shot_req_path)) return -1;
    if (ATOMIC_LOAD_ACQ(g_shot_req_state) == 1) return -1;
    snprintf(g_shot_req_path, sizeof(g_shot_req_path), "%s", path);
    ATOMIC_STORE_REL(g_shot_req_state, 1);
    return 0;
}

int eushully_poll_screenshot_result(void) {
    int st = ATOMIC_LOAD_ACQ(g_shot_req_state);
    if (st == 2) {
        ATOMIC_STORE_REL(g_shot_req_state, 0);
        return 1;
    }
    if (st == -1) {
        ATOMIC_STORE_REL(g_shot_req_state, 0);
        return -1;
    }
    return 0;
}

static void service_pending_screenshot(void) {
    if (ATOMIC_LOAD_ACQ(g_shot_req_state) != 1) return;
    int status = -1;
    if (g_canvas_w > 0 && g_canvas_h > 0) {
        if (g_use_gpu) {
            uint8_t* pixels = (uint8_t*)malloc((size_t)g_canvas_w * (size_t)g_canvas_h * 4);
            if (pixels) {
                if (gpu_gl_read_canvas(pixels, g_canvas_w, g_canvas_h) == 0) {
                    status = save_rgba_image(g_shot_req_path, pixels, g_canvas_w, g_canvas_h);
                }
                free(pixels);
            }
        } else if (g_last_sw_frame && g_last_sw_w > 0 && g_last_sw_h > 0) {
            status = save_rgba_image(g_shot_req_path, g_last_sw_frame, g_last_sw_w, g_last_sw_h);
        }
    }
    ATOMIC_STORE_REL(g_shot_req_state, status == 0 ? 2 : -1);
}

#ifdef EUSHULLY_IOS
int eushully_ios_screenshot(const char* path) {
    if (!g_window || g_canvas_w <= 0 || g_canvas_h <= 0) return -1;
    if (!g_use_gpu) return save_rgba_bmp(path, g_last_sw_frame, g_last_sw_w > 0 ? g_last_sw_w : g_canvas_w, g_last_sw_h > 0 ? g_last_sw_h : g_canvas_h);
    uint8_t* pixels = malloc((size_t)g_canvas_w * (size_t)g_canvas_h * 4);
    if (!pixels) return -1;
    int status = gpu_gl_read_canvas(pixels, g_canvas_w, g_canvas_h);
    if (status == 0) status = save_rgba_bmp(path, pixels, g_canvas_w, g_canvas_h);
    free(pixels);
    return status;
}
#endif

static void ensure_dir_exists(const char* dir) {
    if (!dir || !dir[0]) return;
    char tmp[1024];
    size_t len = strlen(dir);
    if (len >= sizeof(tmp)) return;
    memcpy(tmp, dir, len + 1);
    while (len > 1 && tmp[len - 1] == '/') {
        tmp[--len] = '\0';
    }
    for (char* p = tmp + 1; *p; p++) {
        if (*p == '/') {
            *p = '\0';
#if defined(_WIN32)
            (void)_mkdir(tmp);
#else
            (void)mkdir(tmp, 0755);
#endif
            *p = '/';
        }
    }
#if defined(_WIN32)
    (void)_mkdir(tmp);
#else
    (void)mkdir(tmp, 0755);
#endif
}

static void set_gl_attributes(void) {
#if defined(__ANDROID__) || defined(EUSHULLY_IOS)
    SDL_GL_SetAttribute(SDL_GL_CONTEXT_PROFILE_MASK, SDL_GL_CONTEXT_PROFILE_ES);
    SDL_GL_SetAttribute(SDL_GL_CONTEXT_MAJOR_VERSION, 3);
    SDL_GL_SetAttribute(SDL_GL_CONTEXT_MINOR_VERSION, 0);
#else
    SDL_GL_SetAttribute(SDL_GL_CONTEXT_PROFILE_MASK, SDL_GL_CONTEXT_PROFILE_CORE);
    SDL_GL_SetAttribute(SDL_GL_CONTEXT_MAJOR_VERSION, 3);
    SDL_GL_SetAttribute(SDL_GL_CONTEXT_MINOR_VERSION, 3);
#endif
    SDL_GL_SetAttribute(SDL_GL_RED_SIZE, 8);
    SDL_GL_SetAttribute(SDL_GL_GREEN_SIZE, 8);
    SDL_GL_SetAttribute(SDL_GL_BLUE_SIZE, 8);
    SDL_GL_SetAttribute(SDL_GL_ALPHA_SIZE, 8);
    SDL_GL_SetAttribute(SDL_GL_DEPTH_SIZE, 0);
    SDL_GL_SetAttribute(SDL_GL_STENCIL_SIZE, 0);
    SDL_GL_SetAttribute(SDL_GL_DOUBLEBUFFER, 1);
}

// Returns 0 if GL context is healthy, 1 if context was lost and successfully recovered, -1 on recovery failure.
static int recover_gpu_context_if_lost(int force_recover, int deep_validate) {
    if (!g_use_gpu || g_headless || !g_window) return 0;

    if (!force_recover) {
        if (SDL_GL_GetCurrentContext() == NULL && g_gl_ctx != NULL) {
            (void)SDL_GL_MakeCurrent(g_window, g_gl_ctx);
        }
        if (!(deep_validate ? gpu_gl_validate_context() : gpu_gl_check_context_lost())) {
            return 0;
        }
    }

    LOGW("[render] GL/EGL context lost or invalidated; rebuilding GL context and resources");
    crash_log_ring_push(1, "[render] GL/EGL context lost; recovering");

    gpu_gl_handle_context_lost();
    if (g_gl_ctx) {
        SDL_GL_DeleteContext(g_gl_ctx);
        g_gl_ctx = NULL;
    }

    set_gl_attributes();
    g_gl_ctx = SDL_GL_CreateContext(g_window);
    if (!g_gl_ctx || SDL_GL_MakeCurrent(g_window, g_gl_ctx) != 0 || gpu_gl_init() != 0) {
        LOGE("[render] GL/EGL context recovery failed: %s", SDL_GetError());
        if (g_gl_ctx) {
            gpu_gl_handle_context_lost();
            SDL_GL_DeleteContext(g_gl_ctx);
            g_gl_ctx = NULL;
        }
        return -1;
    }

    SDL_GL_SetSwapInterval(1);
    refresh_window_metrics();
    ome_gpu_reset_textures();
    ATOMIC_STORE_REL(g_needs_present, 1);
    ome_request_redraw();
    LOGI("[render] GL/EGL context recovered");
    return 1;
}

static void request_pending_trim(int level) {
#if !defined(_WIN32)
    int cur = atomic_load_explicit(&g_pending_trim_level, memory_order_acquire);
    while (cur < level &&
           !atomic_compare_exchange_weak_explicit(
               &g_pending_trim_level, &cur, level,
               memory_order_acq_rel, memory_order_acquire)) {
    }
#else
    if (g_pending_trim_level < level) {
        g_pending_trim_level = level;
    }
#endif
}

#ifdef __SWITCH__
static _Atomic int g_switch_redraw_requested = 0;

void eushully_switch_set_paused(int paused) {
    if (paused) {
        ATOMIC_STORE_REL(g_app_paused, 1);
        ATOMIC_STORE_REL(g_touch_cancel_requested, 1);
        ATOMIC_STORE_REL(g_pending_save_flush, 1);
        eushully_audio_set_global_paused(1);
        request_pending_trim(1);
    } else {
        ATOMIC_STORE_REL(g_app_paused, 0);
        eushully_audio_set_global_paused(0);
        ATOMIC_STORE_REL(g_needs_present, 1);
        // Defer ome_request_redraw() to the engine main loop so appletMainLoop()
        // callbacks (including picker progress hooks inside Mono) never re-enter Mono.
        ATOMIC_STORE_REL(g_switch_redraw_requested, 1);
    }
}
#endif

static int SDLCALL lifecycle_event_watch(void* userdata, SDL_Event* ev) {
    (void)userdata;
    if (!ev) return 1;
    if (ev->type == SDL_APP_WILLENTERBACKGROUND) {
        ATOMIC_STORE_REL(g_app_paused, 1);
        ATOMIC_STORE_REL(g_touch_cancel_requested, 1);
        ATOMIC_STORE_REL(g_pending_save_flush, 1);
        request_pending_trim(1);
#ifdef EUSHULLY_IOS
        // Flush GL immediately while still inside UIKit's applicationDidEnterBackground: on the main thread
        // to avoid gpus_ReturnNotPermittedKillClient when iOS revokes GPU access after returning.
        if (g_use_gpu) {
            gpu_gl_flush_before_background();
        }
#endif
    } else if (ev->type == SDL_APP_DIDENTERFOREGROUND) {
        ATOMIC_STORE_REL(g_app_paused, 0);
        ATOMIC_STORE_REL(g_metrics_dirty, 1);
        ATOMIC_STORE_REL(g_needs_present, 1);
    } else if (ev->type == SDL_APP_LOWMEMORY) {
        request_pending_trim(2);
    } else if (ev->type == SDL_APP_TERMINATING) {
        ATOMIC_STORE_REL(g_running, 0);
    }
    return 1;
}

#define MAX_TOUCH_FINGERS 16

typedef struct {
    SDL_FingerID finger_ids[MAX_TOUCH_FINGERS];
    int finger_count;
    int two_finger_gesture;
    int dragging;
    int down_x;
    int down_y;
    int last_touch_x;
    int last_touch_y;
#ifdef __SWITCH__
    int pointer_updated;
#endif
} TouchState;

static void touch_set_pointer(TouchState* touch, int x, int y) {
    touch->last_touch_x = x;
    touch->last_touch_y = y;
#ifdef __SWITCH__
    touch->pointer_updated = 1;
#elif defined(EUSHULLY_IOS)
    eushully_ios_pointer_moved(x, y);
#endif
}

static int touch_find_finger(const TouchState* touch, SDL_FingerID id) {
    for (int i = 0; i < touch->finger_count; i++) {
        if (touch->finger_ids[i] == id) return i;
    }
    return -1;
}

static int touch_add_finger(TouchState* touch, SDL_FingerID id) {
    if (touch_find_finger(touch, id) >= 0) return 0;
    if (touch->finger_count >= MAX_TOUCH_FINGERS) return 0;
    touch->finger_ids[touch->finger_count++] = id;
    return 1;
}

static int touch_remove_finger(TouchState* touch, SDL_FingerID id) {
    int idx = touch_find_finger(touch, id);
    if (idx < 0) return 0;
    for (int i = idx; i + 1 < touch->finger_count; i++) {
        touch->finger_ids[i] = touch->finger_ids[i + 1];
    }
    touch->finger_count--;
    return 1;
}

static void cancel_touch_state(TouchState* touch) {
    touch->finger_count = 0;
    touch->two_finger_gesture = 0;
    touch->dragging = 0;
    // State-only cancellation clears both held LMB and synthetic RMB in the VM without
    // routing a CLICKONUP release click.
    ome_input_cancel_touch();
}

static void drain_pending_touch_cancel(TouchState* touch) {
    if (ATOMIC_XCHG_ACQREL(g_touch_cancel_requested, 0) != 0) {
        cancel_touch_state(touch);
    }
}

void eushully_cancel_all_touches(void) {
    ATOMIC_STORE_REL(g_touch_cancel_requested, 1);
    ome_input_cancel_touch();
    if (ATOMIC_LOAD_ACQ(g_sdl_events_ready) != 0) {
        SDL_Event ev;
        memset(&ev, 0, sizeof(ev));
        ev.type = SDL_USEREVENT;
        ev.user.code = EUSHULLY_USEREVENT_CANCEL_TOUCH;
        SDL_PushEvent(&ev);
    }
}

// Returns 1 if the event represents user input or redraw activity (should exit idle pacing).
static int handle_sdl_event(const SDL_Event* ev, TouchState* touch) {
    switch (ev->type) {
        case SDL_QUIT:
        case SDL_APP_TERMINATING:
            ATOMIC_STORE_REL(g_running, 0);
            return 0;
        case SDL_APP_WILLENTERBACKGROUND: {
            ATOMIC_STORE_REL(g_app_paused, 1);
            cancel_touch_state(touch);
#ifndef __SWITCH__
            ome_set_movies_paused(1);
#endif
            if (ATOMIC_XCHG_ACQREL(g_pending_save_flush, 0) != 0) {
                ome_flush_saves();
            }
#ifndef EUSHULLY_IOS
            if (g_use_gpu) {
                gpu_gl_flush_before_background();
            }
#endif
            int pending_trim = ATOMIC_XCHG_ACQREL(g_pending_trim_level, 0);
            if (pending_trim > 0) {
                ome_trim_memory(pending_trim);
            }
            return 0;
        }
        case SDL_APP_LOWMEMORY: {
            int pending_trim = ATOMIC_XCHG_ACQREL(g_pending_trim_level, 0);
            if (pending_trim > 0) {
                ome_trim_memory(pending_trim);
            }
            return 0;
        }
        case SDL_APP_DIDENTERFOREGROUND: {
            ATOMIC_STORE_REL(g_app_paused, 0);
#ifndef __SWITCH__
            ome_set_movies_paused(0);
#endif
            ATOMIC_STORE_REL(g_metrics_dirty, 0);
            refresh_window_metrics();
            if (g_use_gpu) {
                (void)recover_gpu_context_if_lost(/*force_recover=*/0, /*deep_validate=*/1);
            }
            ATOMIC_STORE_REL(g_needs_present, 1);
            ome_request_redraw();
            return 1;
        }
        case SDL_RENDER_DEVICE_RESET:
        case SDL_RENDER_TARGETS_RESET:
            if (!g_use_gpu && g_renderer) {
                if (g_texture) {
                    SDL_DestroyTexture(g_texture);
                    g_texture = NULL;
                }
                g_texture = SDL_CreateTexture(g_renderer, SDL_PIXELFORMAT_ABGR8888,
                                              SDL_TEXTUREACCESS_STREAMING, g_canvas_w, g_canvas_h);
                refresh_window_metrics();
                ATOMIC_STORE_REL(g_needs_present, 1);
                ome_request_redraw();
                return 1;
            }
            return 0;
        case SDL_WINDOWEVENT:
            if (ev->window.event == SDL_WINDOWEVENT_FOCUS_LOST) {
                cancel_touch_state(touch);
                return 0;
            }
            if (ev->window.event == SDL_WINDOWEVENT_SIZE_CHANGED ||
                ev->window.event == SDL_WINDOWEVENT_RESIZED ||
                ev->window.event == SDL_WINDOWEVENT_EXPOSED ||
                ev->window.event == SDL_WINDOWEVENT_RESTORED) {
                ATOMIC_STORE_REL(g_metrics_dirty, 0);
                refresh_window_metrics();
                if (g_use_gpu && ev->window.event == SDL_WINDOWEVENT_RESTORED) {
                    (void)recover_gpu_context_if_lost(/*force_recover=*/0, /*deep_validate=*/1);
                }
                ATOMIC_STORE_REL(g_needs_present, 1);
                ome_request_redraw();
                return 1;
            }
            return 0;
        case SDL_USEREVENT:
            if (ev->user.code == EUSHULLY_USEREVENT_CANCEL_TOUCH) {
                ATOMIC_STORE_REL(g_touch_cancel_requested, 0);
                cancel_touch_state(touch);
            }
            return 0;
        case SDL_MOUSEMOTION: {
            int cx, cy;
            int sx = (int)((double)ev->motion.x * g_draw_w / g_win_w);
            int sy = (int)((double)ev->motion.y * g_draw_h / g_win_h);
            map_window_to_canvas(sx, sy, &cx, &cy);
#ifdef EUSHULLY_IOS
            eushully_ios_pointer_moved(cx, cy);
#endif
            ome_input_pointer_move(cx, cy);
            return 1;
        }
        case SDL_MOUSEBUTTONDOWN:
        case SDL_MOUSEBUTTONUP: {
            if (ev->button.button == SDL_BUTTON_LEFT || ev->button.button == SDL_BUTTON_RIGHT) {
                int cx, cy;
                int sx = (int)((double)ev->button.x * g_draw_w / g_win_w);
                int sy = (int)((double)ev->button.y * g_draw_h / g_win_h);
                map_window_to_canvas(sx, sy, &cx, &cy);
#ifdef EUSHULLY_IOS
                eushully_ios_pointer_moved(cx, cy);
#endif
                int btn = (ev->button.button == SDL_BUTTON_LEFT) ? 0 : 1;
                ome_input_mouse_button(btn, ev->type == SDL_MOUSEBUTTONDOWN ? 1 : 0, cx, cy);
                return 1;
            }
            return 0;
        }
        case SDL_MOUSEWHEEL:
            if (ev->wheel.y != 0) ome_input_mouse_wheel(ev->wheel.y * 120);
            if (ev->wheel.x != 0) ome_input_mouse_hwheel(ev->wheel.x * 120);
            return (ev->wheel.y != 0 || ev->wheel.x != 0) ? 1 : 0;
        case SDL_FINGERDOWN: {
            if (!touch_add_finger(touch, ev->tfinger.fingerId)) {
                return 1;
            }
            int sx = (int)(ev->tfinger.x * g_draw_w);
            int sy = (int)(ev->tfinger.y * g_draw_h);
            int x = 0, y = 0;
            map_window_to_canvas(sx, sy, &x, &y);
            if (touch->finger_count == 1) {
                touch_set_pointer(touch, x, y);
                touch->down_x = x;
                touch->down_y = y;
                touch->dragging = 0;
                touch->two_finger_gesture = 0;
                ome_input_pointer_move(x, y);
                ome_input_touch_button(0, 1, x, y);
            } else if (touch->finger_count == 2 && !touch->two_finger_gesture) {
                touch_set_pointer(touch, x, y);
                touch->two_finger_gesture = 1;
                touch->dragging = 0;
                ome_input_cancel_touch();
                ome_input_mouse_button(1, 1, x, y);
            }
            return 1;
        }
        case SDL_FINGERMOTION: {
            if (touch_find_finger(touch, ev->tfinger.fingerId) < 0) {
                return 1;
            }
            if (touch->finger_count == 1 && !touch->two_finger_gesture) {
                int sx = (int)(ev->tfinger.x * g_draw_w);
                int sy = (int)(ev->tfinger.y * g_draw_h);
                int x = 0, y = 0;
                map_window_to_canvas(sx, sy, &x, &y);
                int dx = x - touch->down_x;
                int dy = y - touch->down_y;
                if (!touch->dragging) {
                    if (dx * dx + dy * dy <= 144) {
                        // Hold pointer pinned at down_x/down_y within 12px logical slop so finger jitter
                        // does not trip tight drag thresholds (e.g. amayui ALLMAP.BIN dist2 > 4).
                        return 1;
                    }
                    touch->dragging = 1;
                }
                touch_set_pointer(touch, x, y);
                ome_input_pointer_move(x, y);
            }
            return 1;
        }
        case SDL_FINGERUP: {
            if (!touch_remove_finger(touch, ev->tfinger.fingerId)) {
                // Orphan SDL_FINGERUP (e.g. synthesized after ACTION_CANCEL): silently ignore.
                return 1;
            }
            int sx = (int)(ev->tfinger.x * g_draw_w);
            int sy = (int)(ev->tfinger.y * g_draw_h);
            int x = 0, y = 0;
            map_window_to_canvas(sx, sy, &x, &y);
            if (touch->finger_count == 0) {
                if (touch->two_finger_gesture) {
                    ome_input_mouse_button(1, 0, touch->last_touch_x, touch->last_touch_y);
                    touch->two_finger_gesture = 0;
                    touch->dragging = 0;
                } else {
                    int up_x = touch->dragging ? x : touch->down_x;
                    int up_y = touch->dragging ? y : touch->down_y;
                    touch_set_pointer(touch, up_x, up_y);
                    touch->dragging = 0;
                    ome_input_touch_button(0, 0, up_x, up_y);
                }
            }
            return 1;
        }
        case SDL_KEYDOWN:
        case SDL_KEYUP: {
            if (!ev->key.repeat) {
                int vk = sdl_scancode_to_win32_vk(ev->key.keysym.scancode);
                if (vk != 0) {
                    ome_input_key(vk, ev->type == SDL_KEYDOWN ? 1 : 0);
                    return 1;
                }
            }
            return 0;
        }
#ifndef EUSHULLY_IOS
        case SDL_CONTROLLERBUTTONDOWN:
        case SDL_CONTROLLERBUTTONUP:
            ome_input_joy_button(ev->cbutton.button, ev->type == SDL_CONTROLLERBUTTONDOWN ? 1 : 0);
            return 1;
        case SDL_CONTROLLERAXISMOTION:
            ome_input_joy_axis(ev->caxis.axis, (float)ev->caxis.value / 32767.0f);
            return 1;
#endif
        default:
            return 0;
    }
}

#ifdef __SWITCH__
static const HidTouchState* switch_find_touch(const HidTouchScreenState* screen, u32 id) {
    for (int i = 0; i < screen->count; i++) {
        if (screen->touches[i].finger_id == id) return &screen->touches[i];
    }
    return NULL;
}

static void switch_touch_event(Uint32 type, const HidTouchState* finger, TouchState* touch) {
    SDL_Event event = {0};
    event.type = type;
    event.tfinger.fingerId = finger->finger_id;
    event.tfinger.x = (float)finger->x / SWITCH_VIDEO_WIDTH;
    event.tfinger.y = (float)finger->y / SWITCH_VIDEO_HEIGHT;
    handle_sdl_event(&event, touch);
}

static void switch_poll_touch(HidTouchScreenState* previous, TouchState* touch) {
    HidTouchScreenState current;
    if (!hidGetTouchScreenStates(&current, 1)) return;
    for (int i = 0; i < previous->count; i++) {
        const HidTouchState* finger = &previous->touches[i];
        if (!switch_find_touch(&current, finger->finger_id))
            switch_touch_event(SDL_FINGERUP, finger, touch);
    }
    for (int i = 0; i < current.count; i++) {
        const HidTouchState* finger = &current.touches[i];
        const HidTouchState* old = switch_find_touch(previous, finger->finger_id);
        if (!old)
            switch_touch_event(SDL_FINGERDOWN, finger, touch);
        else if (finger->x != old->x || finger->y != old->y)
            switch_touch_event(SDL_FINGERMOTION, finger, touch);
    }
    *previous = current;
}
#endif

static int init_video_window(int force_software) {
#ifdef __SWITCH__
    (void)force_software;
    g_switch_surface = eushully_switch_video_surface();
    g_renderer = g_switch_surface ? SDL_CreateSoftwareRenderer(g_switch_surface) : NULL;
    if (!g_renderer) {
        write_fatal_error_report("Could not start the Switch renderer", SDL_GetError());
        SDL_FreeSurface(g_switch_surface);
        g_switch_surface = NULL;
        return -1;
    }
    return 0;
#else
    SDL_SetHint(SDL_HINT_RENDER_SCALE_QUALITY, "linear");
    SDL_SetHint(SDL_HINT_TOUCH_MOUSE_EVENTS, "0");

    Uint32 base_flags = SDL_WINDOW_SHOWN | SDL_WINDOW_RESIZABLE | SDL_WINDOW_ALLOW_HIGHDPI;
#if defined(__ANDROID__) || defined(EUSHULLY_IOS)
    base_flags |= SDL_WINDOW_FULLSCREEN;
#endif

    if (!force_software) {
        set_gl_attributes();

        g_window = SDL_CreateWindow("EushullyHub", SDL_WINDOWPOS_CENTERED, SDL_WINDOWPOS_CENTERED,
                                    g_canvas_w, g_canvas_h, base_flags | SDL_WINDOW_OPENGL);
        if (g_window) {
            g_gl_ctx = SDL_GL_CreateContext(g_window);
            if (g_gl_ctx && gpu_gl_init() == 0) {
                g_use_gpu = 1;
                SDL_GL_SetSwapInterval(1);
                LOGI("[render] hardware OpenGL GPU renderer initialized");
                crash_log_ring_push(0, "[render] hardware OpenGL GPU renderer initialized");
                return 0;
            }
            LOGW("[render] GL context/init failed (%s); falling back to software renderer", SDL_GetError());
            crash_log_ring_push(1, "[render] GL context/init failed; falling back to software renderer");
            if (g_gl_ctx) {
                gpu_gl_shutdown();
                SDL_GL_DeleteContext(g_gl_ctx);
                g_gl_ctx = NULL;
            }
            SDL_DestroyWindow(g_window);
            g_window = NULL;
        } else {
            LOGW("[render] OpenGL window creation failed (%s); falling back to software renderer", SDL_GetError());
            crash_log_ring_push(1, "[render] OpenGL window creation failed; falling back to software renderer");
        }
    }

    g_use_gpu = 0;
    g_window = SDL_CreateWindow("EushullyHub", SDL_WINDOWPOS_CENTERED, SDL_WINDOWPOS_CENTERED,
                                g_canvas_w, g_canvas_h, base_flags);
    if (!g_window) {
        const char* sdl_err = SDL_GetError();
        LOGE("SDL_CreateWindow failed: %s", sdl_err);
        crash_log_ring_push(2, (sdl_err && sdl_err[0]) ? sdl_err : "SDL_CreateWindow failed");
        write_fatal_error_report("SDL_CreateWindow failed", sdl_err);
        return -1;
    }
    g_renderer = SDL_CreateRenderer(g_window, -1, SDL_RENDERER_ACCELERATED | SDL_RENDERER_PRESENTVSYNC);
    if (!g_renderer) {
        g_renderer = SDL_CreateRenderer(g_window, -1, SDL_RENDERER_SOFTWARE);
    }
    if (!g_renderer) {
        const char* sdl_err = SDL_GetError();
        LOGE("SDL_CreateRenderer failed: %s", sdl_err);
        crash_log_ring_push(2, (sdl_err && sdl_err[0]) ? sdl_err : "SDL_CreateRenderer failed");
        write_fatal_error_report("SDL_CreateRenderer failed", sdl_err);
        SDL_DestroyWindow(g_window);
        g_window = NULL;
        return -1;
    }
    LOGI("[render] software ReferenceRenderer + SDL_Renderer active");
    crash_log_ring_push(0, "[render] software ReferenceRenderer + SDL_Renderer active");
    return 0;
#endif
}

static int is_quit_requested(void) {
#if !defined(_WIN32)
    return atomic_load_explicit(&g_quit_requested, memory_order_acquire) != 0;
#else
    return g_quit_requested != 0;
#endif
}

void eushully_sdl_request_quit(void) {
#if !defined(_WIN32)
    atomic_store_explicit(&g_quit_requested, 1, memory_order_release);
#else
    g_quit_requested = 1;
#endif
    ATOMIC_STORE_REL(g_running, 0);
}

int eushully_sdl_is_stopping(void) {
    return is_quit_requested() || !ATOMIC_LOAD_ACQ(g_running);
}

int eushully_sdl_is_session_active(void) {
#if !defined(_WIN32)
    return atomic_load_explicit(&g_session_active, memory_order_seq_cst) != 0;
#else
    return g_session_active != 0;
#endif
}

int eushully_sdl_get_initial_prefer_sc(void) {
    return ATOMIC_LOAD_ACQ(g_initial_prefer_sc);
}

#ifdef EUSHULLY_IOS
void eushully_ios_canvas_size(int *width, int *height) {
    *width = g_canvas_w;
    *height = g_canvas_h;
}
#endif

#ifdef __SWITCH__
typedef struct {
    int pending[2];
    Uint64 deadline[2];
    int x[2];
    int y[2];
    int held[2];
    int held_x[2];
    int held_y[2];
    float cursor_fx;
    float cursor_fy;
    Uint64 dpad_hold_start;
    Uint64 rstick_next_wheel;
    u64 menu_repeat_dir;
    Uint64 menu_repeat_next;
} SwitchDeferredMouseRelease;

static SwitchDeferredMouseRelease g_switch_deferred_release = {0};

static void switch_flush_deferred_releases(void) {
    for (int btn = 0; btn < 2; btn++) {
        if (g_switch_deferred_release.pending[btn]) {
            g_switch_deferred_release.pending[btn] = 0;
            g_switch_deferred_release.held[btn] = 0;
            ome_input_mouse_button(btn, 0, g_switch_deferred_release.x[btn], g_switch_deferred_release.y[btn]);
        } else if (g_switch_deferred_release.held[btn]) {
            g_switch_deferred_release.held[btn] = 0;
            ome_input_mouse_button(btn, 0, g_switch_deferred_release.held_x[btn], g_switch_deferred_release.held_y[btn]);
        }
    }
    g_switch_deferred_release.dpad_hold_start = 0;
}

static int switch_service_text_entry(PadState* pad, TouchState* touch) {
    if (!atomic_load_explicit(&g_switch_text_entry_pending, memory_order_acquire))
        return 0;
    if (!g_switch_text_entry.mtx || !g_switch_text_entry.cond)
        return 0;

    char prompt[sizeof(g_switch_text_entry.prompt)];
    char initial_utf8[sizeof(g_switch_text_entry.initial_utf8)];
    int max_chars = 0;

    SDL_LockMutex(g_switch_text_entry.mtx);
    if (!g_switch_text_entry.pending || g_switch_text_entry.cancelled) {
        atomic_store_explicit(&g_switch_text_entry_pending, 0, memory_order_release);
        SDL_UnlockMutex(g_switch_text_entry.mtx);
        return 0;
    }
    memcpy(prompt, g_switch_text_entry.prompt, sizeof(prompt));
    memcpy(initial_utf8, g_switch_text_entry.initial_utf8, sizeof(initial_utf8));
    max_chars = g_switch_text_entry.max_chars;
    g_switch_text_entry.pending = 0;
    atomic_store_explicit(&g_switch_text_entry_pending, 0, memory_order_release);
    SDL_UnlockMutex(g_switch_text_entry.mtx);

    switch_flush_deferred_releases();
    if (touch) {
        cancel_touch_state(touch);
    }

    int language = switch_language(EUSHULLY_SD_ROOT);
    char kind = 'T', guide[180];
    int limit = 0, extra = 0, validation = 0;
    if (sscanf(prompt, "%c %d %d %d", &kind, &limit, &extra, &validation) < 3)
        kind = 'T';
    switch (kind) {
    case 'F':
        snprintf(guide, sizeof(guide), switch_tr(language, "Full-width only: up to %d characters (%d bytes)."), limit, extra);
        break;
    case 'B':
        snprintf(guide, sizeof(guide), switch_tr(language, "Up to %d bytes (CP%d)."), limit, extra);
        break;
    case 'W':
        snprintf(guide, sizeof(guide), switch_tr(language, "Up to %d full-width characters."), limit);
        break;
    default:
        snprintf(guide, sizeof(guide), "%s", switch_tr(language, "Enter text"));
        break;
    }

    char result_buf[sizeof(g_switch_text_entry.out_utf8)] = {0};
    int ok = 0;

    eushully_audio_set_global_paused(1);
    SwkbdConfig keyboard;
    if (R_SUCCEEDED(swkbdCreate(&keyboard, 0))) {
        swkbdConfigMakePresetDefault(&keyboard);
        if (validation)
            swkbdConfigSetHeaderText(&keyboard, switch_tr(language, validation == 1 ?
                "Text is too long." : "Use full-width characters only."));
        swkbdConfigSetGuideText(&keyboard, guide);
        swkbdConfigSetOkButtonText(&keyboard, switch_tr(language, "Confirm"));
        swkbdConfigSetInitialText(&keyboard, initial_utf8);
        if (max_chars > 0)
            swkbdConfigSetStringLenMax(&keyboard, max_chars);
        Result shown = swkbdShow(&keyboard, result_buf, sizeof(result_buf));
        swkbdClose(&keyboard);
        ok = R_SUCCEEDED(shown) ? 1 : 0;
    }
    if (pad) {
        padUpdate(pad);
    }
    eushully_audio_set_global_paused(ATOMIC_LOAD_ACQ(g_app_paused) ? 1 : 0);

    SDL_LockMutex(g_switch_text_entry.mtx);
    if (!g_switch_text_entry.cancelled) {
        snprintf(g_switch_text_entry.out_utf8, sizeof(g_switch_text_entry.out_utf8), "%s", result_buf);
        g_switch_text_entry.result = ok;
    } else {
        g_switch_text_entry.out_utf8[0] = '\0';
        g_switch_text_entry.result = 0;
    }
    g_switch_text_entry.done = 1;
    SDL_CondBroadcast(g_switch_text_entry.cond);
    SDL_UnlockMutex(g_switch_text_entry.mtx);

    ATOMIC_STORE_REL(g_needs_present, 1);
    ome_request_redraw();
    return 1;
}

static int switch_input(PadState* pad, SwitchMenu* menu, TouchState* touch, HidTouchScreenState* previous_touch,
                        int* cursor_x, int* cursor_y, int* visible, Uint64* last_update) {
    padUpdate(pad);
    u64 down = padGetButtonsDown(pad), up = padGetButtonsUp(pad), held = padGetButtons(pad);
    Uint64 now = SDL_GetTicks64();
    u64 chord = HidNpadButton_L | HidNpadButton_R;
    bool opening = menu->page == IN_GAME && !menu->wait_release &&
        ((down & HidNpadButton_Plus) || ((held & chord) == chord && (down & chord)));
    if (opening) {
        menu->pending_shoulder = 0;
        g_switch_deferred_release.menu_repeat_dir = 0;
        switch_flush_deferred_releases();
        ome_set_ctrl_skip(menu->latched_skip);
        cancel_touch_state(touch);
        switch_menu_open(menu);
    }
    if (menu->page != IN_GAME || menu->wait_release) {
        switch_flush_deferred_releases();
        hidGetTouchScreenStates(previous_touch, 1);
        *last_update = now;
        u64 menu_repeat_mask = HidNpadButton_AnyUp | HidNpadButton_AnyDown |
                               HidNpadButton_AnyLeft | HidNpadButton_AnyRight;
        u64 menu_down = down;
        if (menu->page != IN_GAME && !menu->wait_release) {
            u64 held_dirs = held & menu_repeat_mask;
            if (down & menu_repeat_mask) {
                g_switch_deferred_release.menu_repeat_dir = down & menu_repeat_mask;
                g_switch_deferred_release.menu_repeat_next = now + 300;
            } else if (g_switch_deferred_release.menu_repeat_dir &&
                       (held_dirs & g_switch_deferred_release.menu_repeat_dir)) {
                if (now >= g_switch_deferred_release.menu_repeat_next) {
                    menu_down |= (held_dirs & g_switch_deferred_release.menu_repeat_dir);
                    g_switch_deferred_release.menu_repeat_next = now + 70;
                }
            } else {
                g_switch_deferred_release.menu_repeat_dir = 0;
            }
        } else {
            g_switch_deferred_release.menu_repeat_dir = 0;
        }
        if (switch_menu_input(menu, menu_down, held))
            ATOMIC_STORE_REL(g_running, 0);
        if (opening || menu_down || switch_menu_is_animating(menu))
            ATOMIC_STORE_REL(g_needs_present, 1);
        return 1;
    }

    int deferred_fired = 0;
    for (int btn = 0; btn < 2; btn++) {
        if (g_switch_deferred_release.pending[btn] && now >= g_switch_deferred_release.deadline[btn]) {
            g_switch_deferred_release.pending[btn] = 0;
            g_switch_deferred_release.held[btn] = 0;
            ome_input_mouse_button(btn, 0, g_switch_deferred_release.x[btn], g_switch_deferred_release.y[btn]);
            deferred_fired = 1;
        }
    }

    u64 new_shoulder = down & chord;
    u64 delayed_down = 0;
    int delayed_x = menu->shoulder_x, delayed_y = menu->shoulder_y;
    if (new_shoulder)
        down &= ~new_shoulder;
    if (menu->pending_shoulder && ((up & menu->pending_shoulder) || now >= menu->shoulder_deadline)) {
        delayed_down = menu->pending_shoulder;
        down |= delayed_down;
        menu->pending_shoulder = 0;
    }
    if (new_shoulder) {
        menu->pending_shoulder = new_shoulder;
        menu->shoulder_deadline = now + 75;
    }

    switch_poll_touch(previous_touch, touch);
    if (touch->pointer_updated) {
        touch->pointer_updated = 0;
        *cursor_x = touch->last_touch_x;
        *cursor_y = touch->last_touch_y;
        g_switch_deferred_release.cursor_fx = (float)*cursor_x;
        g_switch_deferred_release.cursor_fy = (float)*cursor_y;
        if (*visible) {
            *visible = 0;
            ATOMIC_STORE_REL(g_needs_present, 1);
        }
    }

    int elapsed = (int)SDL_min(now - *last_update, 40);
    *last_update = now;
    float dt = (float)elapsed * 0.001f;
    float scale = (float)g_canvas_w / 800.0f;
    if (scale < 0.75f) scale = 0.75f;
    if (scale > 2.0f) scale = 2.0f;

    // Sub-pixel smooth analog cursor with radial deadzone and quadratic response curve.
    HidAnalogStickState stick = padGetStickPos(pad, 0);
    float sx = (float)stick.x / 32767.0f;
    float sy = -(float)stick.y / 32767.0f;
    float mag = sqrtf(sx * sx + sy * sy);
    float fdx = 0.0f, fdy = 0.0f;
    const float deadzone = 0.16f;
    if (mag > deadzone) {
        float norm = (mag - deadzone) / (1.0f - deadzone);
        if (norm > 1.0f) norm = 1.0f;
        float speed = 640.0f * scale * powf(norm, 1.6f);
        fdx = (sx / mag) * speed * dt;
        fdy = (sy / mag) * speed * dt;
    }

    // Precision D-Pad cursor: gentle initial step with smooth ramp after 250 ms hold.
    u64 dpad_mask = HidNpadButton_Left | HidNpadButton_Right | HidNpadButton_Up | HidNpadButton_Down;
    u64 dpad_held = held & dpad_mask;
    if (dpad_held) {
        if (!g_switch_deferred_release.dpad_hold_start)
            g_switch_deferred_release.dpad_hold_start = now;
        float hold_s = (float)(now - g_switch_deferred_release.dpad_hold_start) * 0.001f;
        float ramp = hold_s < 0.25f ? (hold_s / 0.25f) : 1.0f;
        float dspeed = (240.0f + 440.0f * ramp) * scale;
        float ddx = 0.0f, ddy = 0.0f;
        if (dpad_held & HidNpadButton_Left)  ddx -= 1.0f;
        if (dpad_held & HidNpadButton_Right) ddx += 1.0f;
        if (dpad_held & HidNpadButton_Up)    ddy -= 1.0f;
        if (dpad_held & HidNpadButton_Down)  ddy += 1.0f;
        if (ddx != 0.0f && ddy != 0.0f) {
            ddx *= 0.70710678f;
            ddy *= 0.70710678f;
        }
        fdx = ddx * dspeed * dt;
        fdy = ddy * dspeed * dt;
    } else {
        g_switch_deferred_release.dpad_hold_start = 0;
    }

    int cursor_moved = 0;
    if (fdx != 0.0f || fdy != 0.0f) {
        float nx = g_switch_deferred_release.cursor_fx + fdx;
        float ny = g_switch_deferred_release.cursor_fy + fdy;
        if (nx < 0.0f) nx = 0.0f;
        if (nx > (float)(g_canvas_w - 1)) nx = (float)(g_canvas_w - 1);
        if (ny < 0.0f) ny = 0.0f;
        if (ny > (float)(g_canvas_h - 1)) ny = (float)(g_canvas_h - 1);
        g_switch_deferred_release.cursor_fx = nx;
        g_switch_deferred_release.cursor_fy = ny;
        int ix = (int)(nx + 0.5f);
        int iy = (int)(ny + 0.5f);
        if (ix != *cursor_x || iy != *cursor_y) {
            *cursor_x = ix;
            *cursor_y = iy;
            ome_input_pointer_move(*cursor_x, *cursor_y);
            cursor_moved = 1;
        } else if (!*visible) {
            cursor_moved = 1;
        }
    }

    // Right Stick vertical axis scrolls backlog / wheel smoothly without conflicting with remapped buttons.
    int rstick_scrolled = 0;
    HidAnalogStickState rstick = padGetStickPos(pad, 1);
    if (abs(rstick.y) > 12000) {
        if (now >= g_switch_deferred_release.rstick_next_wheel) {
            ome_input_mouse_wheel(rstick.y > 0 ? 120 : -120);
            Uint64 interval = abs(rstick.y) > 26000 ? 90 : 160;
            g_switch_deferred_release.rstick_next_wheel = now + interval;
            rstick_scrolled = 1;
        }
    } else {
        g_switch_deferred_release.rstick_next_wheel = 0;
    }

    if (new_shoulder) {
        menu->shoulder_x = *cursor_x;
        menu->shoulder_y = *cursor_y;
    }
    u64 skip = switch_bound_button(menu, PAD_SKIP), click = switch_bound_button(menu, PAD_CLICK);
    u64 right_click = switch_bound_button(menu, PAD_RIGHT_CLICK);
    u64 wheel_up = switch_bound_button(menu, PAD_WHEEL_UP), wheel_down = switch_bound_button(menu, PAD_WHEEL_DOWN);
    if (menu->skip_enabled && (down & skip))
        ome_set_ctrl_skip(1);
    if (menu->skip_enabled && (up & skip))
        ome_set_ctrl_skip(menu->latched_skip);
    if (down & wheel_up) ome_input_mouse_wheel(120);
    if (down & wheel_down) ome_input_mouse_wheel(-120);
    if (down & click) {
        if (g_switch_deferred_release.pending[0]) {
            g_switch_deferred_release.pending[0] = 0;
            ome_input_mouse_button(0, 0, g_switch_deferred_release.x[0], g_switch_deferred_release.y[0]);
        }
        int cx = (delayed_down & click) ? delayed_x : *cursor_x;
        int cy = (delayed_down & click) ? delayed_y : *cursor_y;
        g_switch_deferred_release.held[0] = 1;
        g_switch_deferred_release.held_x[0] = cx;
        g_switch_deferred_release.held_y[0] = cy;
        ome_input_mouse_button(0, 1, cx, cy);
    }
    if (up & click) {
        if (down & click) {
            // Defer synthetic quick-tap release ~50 ms so raw mouse polling scripts (op 0x108) observe the press.
            g_switch_deferred_release.pending[0] = 1;
            g_switch_deferred_release.deadline[0] = now + 50;
            g_switch_deferred_release.x[0] = *cursor_x;
            g_switch_deferred_release.y[0] = *cursor_y;
        } else {
            g_switch_deferred_release.pending[0] = 0;
            g_switch_deferred_release.held[0] = 0;
            ome_input_mouse_button(0, 0, *cursor_x, *cursor_y);
        }
    }
    if (down & right_click) {
        if (g_switch_deferred_release.pending[1]) {
            g_switch_deferred_release.pending[1] = 0;
            ome_input_mouse_button(1, 0, g_switch_deferred_release.x[1], g_switch_deferred_release.y[1]);
        }
        int cx = (delayed_down & right_click) ? delayed_x : *cursor_x;
        int cy = (delayed_down & right_click) ? delayed_y : *cursor_y;
        g_switch_deferred_release.held[1] = 1;
        g_switch_deferred_release.held_x[1] = cx;
        g_switch_deferred_release.held_y[1] = cy;
        ome_input_mouse_button(1, 1, cx, cy);
    }
    if (up & right_click) {
        if (down & right_click) {
            g_switch_deferred_release.pending[1] = 1;
            g_switch_deferred_release.deadline[1] = now + 50;
            g_switch_deferred_release.x[1] = *cursor_x;
            g_switch_deferred_release.y[1] = *cursor_y;
        } else {
            g_switch_deferred_release.pending[1] = 0;
            g_switch_deferred_release.held[1] = 0;
            ome_input_mouse_button(1, 0, *cursor_x, *cursor_y);
        }
    }
    if ((delayed_down & (click | right_click)) && (delayed_x != *cursor_x || delayed_y != *cursor_y))
        ome_input_pointer_move(*cursor_x, *cursor_y);
    if (cursor_moved || ((down | up) & (click | right_click))) {
        *visible = 1;
        ATOMIC_STORE_REL(g_needs_present, 1);
        return 1;
    }
    return deferred_fired || rstick_scrolled ||
           g_switch_deferred_release.pending[0] || g_switch_deferred_release.pending[1] ||
           ((down | up) & (skip | wheel_up | wheel_down)) != 0;
}

int eushully_switch_engine_main(int argc, char** argv) {
    memset(&g_switch_deferred_release, 0, sizeof(g_switch_deferred_release));
    g_headless = 0;
    g_use_gpu = 0;
    g_canvas_w = 800;
    g_canvas_h = 600;
    atomic_store_explicit(&g_log_ring_next, 0, memory_order_relaxed);
    atomic_store_explicit(&g_quit_requested, 0, memory_order_release);
    ATOMIC_STORE_REL(g_running, 1);
    ATOMIC_STORE_REL(g_app_paused, appletGetFocusState() == AppletFocusState_Background ? 1 : 0);
    ATOMIC_STORE_REL(g_switch_redraw_requested, 0);
    ATOMIC_STORE_REL(g_metrics_dirty, 0);
    SDL_SetMainReady();
#elif defined(EUSHULLY_IOS)
int eushully_sdl_main(int argc, char** argv) {
    ATOMIC_STORE_REL(g_quit_requested, 0);
    ATOMIC_STORE_REL(g_app_paused, 0);
    g_headless = 0;
    g_use_gpu = 0;
    g_canvas_w = 800;
    g_canvas_h = 600;
    g_last_sw_frame = NULL;
    g_last_sw_w = 0;
    g_last_sw_h = 0;
#else
int main(int argc, char** argv) {
    g_use_gpu = 0;
#endif
    ATOMIC_STORE_REL(g_pending_window_mode, -1);
    ATOMIC_STORE_REL(g_pending_trim_level, 0);
    ATOMIC_STORE_REL(g_pending_save_flush, 0);
#if !defined(_WIN32)
    atomic_store_explicit(&g_session_active, 0, memory_order_seq_cst);
#else
    g_session_active = 0;
#endif
    ATOMIC_STORE_REL(g_initial_prefer_sc, 0);
    OmeCreateConfig cfg;
    memset(&cfg, 0, sizeof(cfg));
    cfg.code_page = 0;
    cfg.initial_speed = 1.0f;

    const char* crash_log_arg = NULL;
    const char* shot_path = NULL;
    const char* shot_dir = NULL;
    int shot_every = 30;
    int auto_click_every = 0;
    int click_at_frame = -1, click_x = 0, click_y = 0;
    int touch_at_frame = -1, touch_x = 0, touch_y = 0;
    int max_frames = 0;
    int probe_only = 0;
    int force_software = 0;

    for (int i = 1; i < argc; i++) {
        if (strcmp(argv[i], "--game-root") == 0 && i + 1 < argc) cfg.game_root = argv[++i];
        else if (strcmp(argv[i], "--save-dir") == 0 && i + 1 < argc) cfg.save_dir = argv[++i];
        else if (strcmp(argv[i], "--game") == 0 && i + 1 < argc) cfg.game_id = argv[++i];
        else if (strcmp(argv[i], "--crash-log") == 0 && i + 1 < argc) crash_log_arg = argv[++i];
        else if (strcmp(argv[i], "--font-dir") == 0 && i + 1 < argc) cfg.font_dirs = argv[++i];
        else if (strcmp(argv[i], "--codepage") == 0 && i + 1 < argc) cfg.code_page = atoi(argv[++i]);
        else if (strcmp(argv[i], "--speed") == 0 && i + 1 < argc) cfg.initial_speed = (float)atof(argv[++i]);
        else if (strcmp(argv[i], "--selftest") == 0) cfg.selftest = 1;
        else if (strcmp(argv[i], "--headless") == 0) g_headless = 1;
        else if (strcmp(argv[i], "--software") == 0) force_software = 1;
        else if (strcmp(argv[i], "--probe") == 0) probe_only = 1;
        else if (strcmp(argv[i], "--shot") == 0 && i + 1 < argc) shot_path = argv[++i];
        else if (strcmp(argv[i], "--shot-dir") == 0 && i + 1 < argc) shot_dir = argv[++i];
        else if (strcmp(argv[i], "--shot-every") == 0 && i + 1 < argc) shot_every = atoi(argv[++i]);
        else if (strcmp(argv[i], "--auto-click") == 0 && i + 1 < argc) auto_click_every = atoi(argv[++i]);
        else if (strcmp(argv[i], "--click-at") == 0 && i + 1 < argc) {
            sscanf(argv[++i], "%d:%d:%d", &click_at_frame, &click_x, &click_y);
        }
        else if (strcmp(argv[i], "--touch-at") == 0 && i + 1 < argc) {
            sscanf(argv[++i], "%d:%d:%d", &touch_at_frame, &touch_x, &touch_y);
        }
        else if (strcmp(argv[i], "--max-frames") == 0 && i + 1 < argc) max_frames = atoi(argv[++i]);
        else if (argv[i][0] != '-' && !cfg.game_root) cfg.game_root = argv[i];
    }

    if (!crash_log_arg || !crash_log_arg[0]) {
        crash_log_arg = getenv("EUSHULLY_CRASH_LOG_PATH");
    }
    crash_copy_str(g_crash_log_path, sizeof(g_crash_log_path), crash_log_arg);
    crash_copy_str(g_crash_save_dir, sizeof(g_crash_save_dir), cfg.save_dir);
    crash_copy_str(g_crash_game_root, sizeof(g_crash_game_root), cfg.game_root);
    crash_copy_str(g_crash_game_id, sizeof(g_crash_game_id), cfg.game_id);

#if !defined(_WIN32)
    if (!probe_only) {
        install_crash_signal_handlers();
    }
#endif

    g_crash_abi_version = ome_version();
    {
        char boot_msg[128];
        snprintf(boot_msg, sizeof(boot_msg), "EushullyHub Native SDL2 Runner (OME ABI v%d)", g_crash_abi_version);
        crash_log_ring_push(0, boot_msg);
        LOGI("%s", boot_msg);
    }

    if (probe_only) {
        if (!cfg.game_root) {
            LOGE("--probe requires --game-root <dir>");
            return 2;
        }
        char json[2048] = { 0 };
        int rc = ome_probe_game(cfg.game_root, json, sizeof(json));
        printf("%s\n", json);
        return rc == 0 ? 0 : 1;
    }

    if (is_quit_requested()) {
        restore_crash_signal_handlers();
        return 0;
    }

    if (shot_dir && shot_dir[0]) {
        ensure_dir_exists(shot_dir);
    }

    ATOMIC_STORE_REL(g_touch_cancel_requested, 0);

    Uint32 sdl_flags = SDL_INIT_EVENTS;
#ifndef __SWITCH__
    if (!g_headless) {
        sdl_flags |= SDL_INIT_AUDIO | SDL_INIT_VIDEO | SDL_INIT_GAMECONTROLLER;
    }
#endif
    if (SDL_Init(sdl_flags) != 0) {
        const char* sdl_err = SDL_GetError();
        LOGE("SDL_Init failed: %s", sdl_err);
        crash_log_ring_push(2, (sdl_err && sdl_err[0]) ? sdl_err : "SDL_Init failed");
        write_fatal_error_report("SDL initialization failed", sdl_err);
        restore_crash_signal_handlers();
        return 1;
    }
    ATOMIC_STORE_REL(g_sdl_events_ready, 1);

    if (!g_headless) {
        SDL_AddEventWatch(lifecycle_event_watch, NULL);
        if (init_video_window(force_software) != 0) {
            ATOMIC_STORE_REL(g_sdl_events_ready, 0);
            restore_crash_signal_handlers();
            SDL_DelEventWatch(lifecycle_event_watch, NULL);
#ifndef __ANDROID__
            SDL_Quit();
#endif
            return 3;
        }
#ifdef EUSHULLY_IOS
        eushully_ios_show_window(g_window);
#endif
    }

    eushully_font_init(cfg.font_dirs);
    int initial_prefer_sc = (cfg.code_page == 936 || cfg.code_page == 65001) ? 1 : 0;
    ATOMIC_STORE_REL(g_initial_prefer_sc, initial_prefer_sc);
    eushully_font_set_prefer_sc(initial_prefer_sc);
    if (!g_headless) {
        eushully_audio_init();
    }

    OmeHostCallbacks cbs;
    memset(&cbs, 0, sizeof(cbs));
    cbs.log_msg = cb_log_msg;
    cbs.audio_load = eushully_audio_load;
    cbs.audio_play = eushully_audio_play;
    cbs.audio_stop = eushully_audio_stop;
    cbs.audio_unload = eushully_audio_unload;
    cbs.audio_set_paused = eushully_audio_set_paused;
    cbs.audio_set_volume = eushully_audio_set_volume;
    cbs.audio_set_bus_volume = eushully_audio_set_bus_volume;
    cbs.audio_set_bus_muted = eushully_audio_set_bus_muted;
    cbs.audio_poll_ended = eushully_audio_poll_ended;
    cbs.font_register_memory = eushully_font_register_memory;
    cbs.font_rasterize = eushully_font_rasterize;
    cbs.cursor_set = cb_cursor_set;
    cbs.cursor_clear = cb_cursor_clear;
    cbs.cursor_warp = cb_cursor_warp;
    cbs.window_set_mode = cb_window_set_mode;
    cbs.dialog_message = cb_dialog_message;
    cbs.dialog_text_entry = cb_dialog_text_entry;
    if (!g_headless && g_use_gpu) {
        cbs.gpu_tex_upload = gpu_gl_tex_upload;
        cbs.gpu_tex_delete = gpu_gl_tex_delete;
        cbs.gpu_submit_frame = gpu_gl_submit_frame;
    }
#ifdef __ANDROID__
    cbs.ai_text_captured = eushully_ai_text_captured;
    cbs.ai_translate_sync = eushully_ai_translate_sync;
    cbs.ai_prefetch_batch = eushully_ai_prefetch_batch;
#endif

#ifdef __SWITCH__
    switch_text_entry_init();
#endif

    char err_buf[4096] = { 0 };
#ifndef __SWITCH__
    int create_status = ome_create_with_movies(&cfg, &cbs, g_headless ? NULL : &eushully_movie_audio,
                                              err_buf, (int)sizeof(err_buf));
#else
    int create_status = ome_create(&cfg, &cbs, err_buf, (int)sizeof(err_buf));
#endif
#ifdef __ANDROID__
    if (create_status == 0) {
        uint32_t movie_abi = ome_movie_backend_version();
        if (movie_abi == 3) {
            LOGI("FFmpeg movie backend ready (ABI v%u)", movie_abi);
        } else {
            char movie_err[1024] = { 0 };
            ome_get_last_error(movie_err, (int)sizeof(movie_err));
            LOGE("FFmpeg movie backend unavailable (ABI=%u): %s", movie_abi, movie_err);
        }
    }
#endif
    if (create_status != 0) {
        char last_err[4096] = { 0 };
        ome_get_last_error(last_err, (int)sizeof(last_err));
        const char* detail = last_err[0] ? last_err : err_buf;
        LOGE("ome_create failed: %s", detail);
        crash_log_ring_push(2, detail[0] ? detail : "ome_create failed");
        write_fatal_error_report("Engine initialization failed", detail);
        restore_crash_signal_handlers();
        if (!g_headless) {
            SDL_DelEventWatch(lifecycle_event_watch, NULL);
#if !defined(__ANDROID__) && !defined(_WIN32)
            const char* disp = getenv("DISPLAY");
            const char* wayland = getenv("WAYLAND_DISPLAY");
            if ((disp && disp[0]) || (wayland && wayland[0])) {
                SDL_ShowSimpleMessageBox(SDL_MESSAGEBOX_ERROR, "EushullyHub", detail, g_window);
            }
#elif defined(_WIN32)
            SDL_ShowSimpleMessageBox(SDL_MESSAGEBOX_ERROR, "EushullyHub", detail, g_window);
#endif
        }
#ifdef __ANDROID__
        if (!ATOMIC_LOAD_ACQ(g_app_paused)) {
            eushully_audio_shutdown();
        }
#else
        eushully_audio_shutdown();
#endif
#ifdef __SWITCH__
        switch_text_entry_destroy();
#endif
        ATOMIC_STORE_REL(g_sdl_events_ready, 0);
        if (g_use_gpu) {
            gpu_gl_shutdown();
            if (g_gl_ctx) { SDL_GL_DeleteContext(g_gl_ctx); g_gl_ctx = NULL; }
            g_use_gpu = 0;
        }
        if (g_renderer) { SDL_DestroyRenderer(g_renderer); g_renderer = NULL; }
#ifdef __SWITCH__
        SDL_FreeSurface(g_switch_surface);
        g_switch_surface = NULL;
#endif
        if (g_window) { SDL_DestroyWindow(g_window); g_window = NULL; }
        eushully_font_shutdown();
#ifndef __ANDROID__
        SDL_Quit();
#endif
        return 2;
    }

#if !defined(_WIN32)
    atomic_store_explicit(&g_session_active, 1, memory_order_seq_cst);
#else
    g_session_active = 1;
#endif
#ifdef __ANDROID__
    eushully_ai_apply_desired_state();
#endif

    ome_get_canvas_size(&g_canvas_w, &g_canvas_h);
    char title_buf[256] = "EushullyHub";
    ome_get_game_title(title_buf, sizeof(title_buf));
    LOGI("Game started: %s (%dx%d, backend=%s)",
         title_buf, g_canvas_w, g_canvas_h,
         g_headless ? "headless-sw" : (g_use_gpu ? "gpu-gl" : "sdl-sw"));

    if (!g_headless) {
        if (g_window) {
            SDL_SetWindowTitle(g_window, title_buf);
#if !defined(__ANDROID__) && !defined(EUSHULLY_IOS) && !defined(__SWITCH__)
            SDL_SetWindowSize(g_window, g_canvas_w, g_canvas_h);
            SDL_SetWindowPosition(g_window, SDL_WINDOWPOS_CENTERED, SDL_WINDOWPOS_CENTERED);
#endif
        }
        if (!g_use_gpu && g_renderer) {
            g_texture = SDL_CreateTexture(g_renderer, SDL_PIXELFORMAT_ABGR8888,
                                          SDL_TEXTUREACCESS_STREAMING, g_canvas_w, g_canvas_h);
        }
        refresh_window_metrics();
    }

    ATOMIC_STORE_REL(g_running, is_quit_requested() ? 0 : 1);
    ATOMIC_STORE_REL(g_needs_present, 0);
    int frame_count = 0;
    int shot_saved = 0;
    int consecutive_idle = 0;
    int vm_fatal_error = 0;
    TouchState touch;
    memset(&touch, 0, sizeof(touch));

#ifndef __SWITCH__
    const Uint64 perf_freq = SDL_GetPerformanceFrequency();
    // 15.5 ms pacing target: zero extra wait on 60 Hz VSync, locks 120 Hz phones to 60 FPS
    const Uint64 min_frame_ticks = (perf_freq * 155) / 10000;
    const Uint64 max_cap_wait_ticks = (perf_freq * 20) / 1000;
#endif
    Uint64 last_present_ticks = SDL_GetPerformanceCounter();
    (void)last_present_ticks;

#ifdef __SWITCH__
    PadState pad;
    HidTouchScreenState previous_touch = {0};
    padConfigureInput(8, HidNpadStyleSet_NpadStandard);
    padInitializeAny(&pad);
    padUpdate(&pad);
    if (!g_headless) hidInitializeTouchScreen();
    int cursor_x = g_canvas_w / 2, cursor_y = g_canvas_h / 2, cursor_visible = 0;
    g_switch_deferred_release.cursor_fx = (float)cursor_x;
    g_switch_deferred_release.cursor_fy = (float)cursor_y;
    const uint8_t* switch_last_pixels = NULL;
    int switch_last_w = 0, switch_last_h = 0;
    Uint64 last_pad_update = SDL_GetTicks64();
    const char* profile_game = cfg.game_root ? strrchr(cfg.game_root, '/') : NULL;
    profile_game = profile_game ? profile_game + 1 : cfg.game_root;
    int fps_overlay_pref = 0;
    (void)switch_pref_read(EUSHULLY_SD_ROOT, NULL, "fps-overlay", &fps_overlay_pref);
    SwitchMenu switch_menu = {
        .profile = switch_profile_load(EUSHULLY_SD_ROOT, profile_game),
        .game = profile_game, .speed = (int)(ome_get_speed() * 100 + 0.5f),
        .language = switch_language(EUSHULLY_SD_ROOT),
        .fps_overlay = fps_overlay_pref != 0,
        .live_enabled = switch_modifier_enabled(EUSHULLY_SD_ROOT, SWITCH_LIVE_MODIFIER),
        .skip_enabled = switch_modifier_enabled(EUSHULLY_SD_ROOT, SWITCH_CTRL_SKIP),
    };
    const Uint64 switch_perf_freq = SDL_GetPerformanceFrequency();
    Uint64 switch_fps_window_start = SDL_GetPerformanceCounter();
    int64_t switch_lower_us_acc = 0;
    int64_t switch_draw_us_acc = 0;
    Uint64 switch_present_ticks_acc = 0;
    int switch_fps_frames = 0;
    char switch_hud_buf[80] = "";
    if (cfg.game_root && switch_menu.live_enabled) {
        char id[64] = {0};
        switch_modifier_profile(cfg.game_root, id, sizeof(id));
        switch_menu.presets = switch_presets(id, &switch_menu.preset_count);
        switch_menu.char_spec = switch_character_spec(id);
        switch_menu.char_index = -1;
    }
#endif
    while (ATOMIC_LOAD_ACQ(g_running) && !is_quit_requested()) {
#ifdef __SWITCH__
        if (!eushully_switch_main_loop()) break;
#endif
        drain_pending_touch_cancel(&touch);

        if (!g_headless && ATOMIC_LOAD_ACQ(g_app_paused)) {
#ifdef __SWITCH__
            if (appletGetFocusState() != AppletFocusState_Background) {
                eushully_switch_set_paused(0);
            } else {
                if (ATOMIC_XCHG_ACQREL(g_pending_save_flush, 0) != 0) {
                    ome_flush_saves();
                }
                int pending_trim = ATOMIC_XCHG_ACQREL(g_pending_trim_level, 0);
                if (pending_trim > 0) {
                    ome_trim_memory(pending_trim);
                }
                switch_flush_deferred_releases();
                drain_pending_touch_cancel(&touch);
                SDL_Delay(16);
                last_present_ticks = SDL_GetPerformanceCounter();
                continue;
            }
#else
            if (ATOMIC_XCHG_ACQREL(g_pending_save_flush, 0) != 0) {
                ome_flush_saves();
            }
            int pending_trim = ATOMIC_XCHG_ACQREL(g_pending_trim_level, 0);
            if (pending_trim > 0) {
                ome_trim_memory(pending_trim);
            }
            SDL_Event ev;
            if (SDL_WaitEventTimeout(&ev, 100)) {
                if (handle_sdl_event(&ev, &touch)) consecutive_idle = 0;
                while (SDL_PollEvent(&ev)) {
                    if (handle_sdl_event(&ev, &touch)) consecutive_idle = 0;
                }
            }
            drain_pending_touch_cancel(&touch);
            last_present_ticks = SDL_GetPerformanceCounter();
            continue;
#endif
        }

#ifdef __SWITCH__
        if (ATOMIC_XCHG_ACQREL(g_switch_redraw_requested, 0) != 0) {
            ome_request_redraw();
        }
#endif

        if (ATOMIC_XCHG_ACQREL(g_pending_save_flush, 0) != 0) {
            ome_flush_saves();
        }
        {
            int pending_trim = ATOMIC_XCHG_ACQREL(g_pending_trim_level, 0);
            if (pending_trim > 0) {
                ome_trim_memory(pending_trim);
            }
        }
#if !defined(__ANDROID__) && !defined(EUSHULLY_IOS) && !defined(__SWITCH__)
        if (!g_headless && g_window) {
            int pending_mode = ATOMIC_XCHG_ACQREL(g_pending_window_mode, -1);
            if (pending_mode >= 0) {
                SDL_SetWindowFullscreen(g_window, pending_mode ? 0 : SDL_WINDOW_FULLSCREEN_DESKTOP);
                refresh_window_metrics();
                ATOMIC_STORE_REL(g_needs_present, 1);
            }
        }
#endif

        if (!g_headless && ATOMIC_XCHG_ACQREL(g_metrics_dirty, 0) != 0) {
            refresh_window_metrics();
        }
#ifdef __SWITCH__
        if (!g_headless && eushully_switch_video_sync_mode()) {
            refresh_window_metrics();
            ATOMIC_STORE_REL(g_needs_present, 1);
        }
#endif

        SDL_Event ev;
        while (!g_headless && SDL_PollEvent(&ev)) {
            if (handle_sdl_event(&ev, &touch)) {
                consecutive_idle = 0;
            }
        }
#ifdef __SWITCH__
        if (!g_headless) {
            if (switch_service_text_entry(&pad, &touch)) {
                consecutive_idle = 0;
                last_pad_update = SDL_GetTicks64();
            }
            if (switch_input(&pad, &switch_menu, &touch, &previous_touch,
                             &cursor_x, &cursor_y, &cursor_visible, &last_pad_update))
                consecutive_idle = 0;
        }
#endif
        drain_pending_touch_cancel(&touch);
        if (!ATOMIC_LOAD_ACQ(g_running) || is_quit_requested()) break;
        // Re-check pause AFTER draining SDL_PollEvent so GLES work is never submitted after backgrounding.
        if (!g_headless && ATOMIC_LOAD_ACQ(g_app_paused)) {
            last_present_ticks = SDL_GetPerformanceCounter();
            continue;
        }
        // Ensure GL context is current and healthy BEFORE ome_step_frame() runs GpuFrameSubmitter.
        if (!g_headless && g_use_gpu) {
            int rec = recover_gpu_context_if_lost(/*force_recover=*/0, /*deep_validate=*/0);
            if (rec < 0) {
                ATOMIC_STORE_REL(g_needs_present, 1);
                if (SDL_WaitEventTimeout(&ev, 16)) {
                    if (handle_sdl_event(&ev, &touch)) consecutive_idle = 0;
                }
                last_present_ticks = SDL_GetPerformanceCounter();
                continue;
            }
        }

#ifdef EUSHULLY_IOS
        if (!g_headless) eushully_ios_tick();
#endif
        if (click_at_frame > 0 && frame_count == click_at_frame) {
            ome_input_pointer_move(click_x, click_y);
            ome_input_mouse_button(0, 1, click_x, click_y);
            consecutive_idle = 0;
        } else if (click_at_frame > 0 && frame_count == click_at_frame + 2) {
            ome_input_mouse_button(0, 0, click_x, click_y);
            consecutive_idle = 0;
        }
        if (touch_at_frame > 0 && frame_count == touch_at_frame) {
            ome_input_pointer_move(touch_x, touch_y);
            ome_input_touch_button(0, 1, touch_x, touch_y);
            consecutive_idle = 0;
        } else if (touch_at_frame > 0 && frame_count == touch_at_frame + 2) {
            ome_input_touch_button(0, 0, touch_x, touch_y);
            consecutive_idle = 0;
        }
        if (auto_click_every > 0 && frame_count > 0 && (frame_count % auto_click_every) == 0) {
            ome_input_mouse_button(0, 1, 400, 300);
            consecutive_idle = 0;
        } else if (auto_click_every > 0 && frame_count > 2 && (frame_count % auto_click_every) == 2) {
            ome_input_mouse_button(0, 0, 400, 300);
            consecutive_idle = 0;
        }

        const uint8_t* pixels = NULL;
        int fw = 0, fh = 0;
#ifdef __SWITCH__
        int step_timeout = (consecutive_idle < 4) ? 12 : 4;
        int rc = ome_step_frame(step_timeout, &pixels, &fw, &fh);
        if (switch_menu.fps_overlay && rc == 1) {
            int lu = 0, du = 0;
            ome_get_step_timings(&lu, &du);
            switch_lower_us_acc += (int64_t)lu;
            switch_draw_us_acc += (int64_t)du;
        }
#else
        int step_timeout = (consecutive_idle < 4) ? 8 : 4;
        int rc = ome_step_frame(step_timeout, &pixels, &fw, &fh);
#endif

        if (rc == 1) {
            consecutive_idle = 0;
            if (fw > 0 && fh > 0 && (fw != g_canvas_w || fh != g_canvas_h)) {
                g_canvas_w = fw;
                g_canvas_h = fh;
                if (!g_headless && !g_use_gpu && g_renderer) {
                    if (g_texture) SDL_DestroyTexture(g_texture);
                    g_texture = SDL_CreateTexture(g_renderer, SDL_PIXELFORMAT_ABGR8888,
                                                  SDL_TEXTUREACCESS_STREAMING, g_canvas_w, g_canvas_h);
                }
                if (!g_headless) {
                    refresh_window_metrics();
                }
            }

            int want_shot = (shot_path && !shot_saved);
            int want_dir_shot = (shot_dir && shot_every > 0 && (frame_count % shot_every) == 0);
            if ((want_shot || want_dir_shot) && fw > 0 && fh > 0) {
                const uint8_t* shot_px = pixels;
                uint8_t* readback = NULL;
                if (!shot_px && g_use_gpu) {
                    readback = (uint8_t*)malloc((size_t)fw * (size_t)fh * 4);
                    if (readback && gpu_gl_read_canvas(readback, fw, fh) == 0) {
                        shot_px = readback;
                    }
                }
                if (shot_px) {
                    if (want_shot) {
                        save_rgba_bmp(shot_path, shot_px, fw, fh);
                        shot_saved = 1;
                        if (g_headless && !shot_dir) {
                            ATOMIC_STORE_REL(g_running, 0);
                        }
                    }
                    if (want_dir_shot) {
                        char out_f[512];
                        snprintf(out_f, sizeof(out_f), "%s/frame_%04d.bmp", shot_dir, frame_count);
                        save_rgba_bmp(out_f, shot_px, fw, fh);
                    }
                }
                free(readback);
            }

            if (!g_headless && !g_use_gpu && pixels) {
                g_last_sw_frame = pixels;
                g_last_sw_w = fw;
                g_last_sw_h = fh;
#ifdef __SWITCH__
                switch_last_pixels = pixels;
                switch_last_w = fw;
                switch_last_h = fh;
#else
                if (g_renderer && g_texture) {
                    SDL_UpdateTexture(g_texture, NULL, pixels, fw * 4);
                }
#endif
            }
            ATOMIC_STORE_REL(g_needs_present, 1);
        } else if (rc < 0) {
            if (rc == -2) {
                char err[4096] = { 0 };
                ome_get_last_error(err, (int)sizeof(err));
                LOGE("VM halted with error: %s", err);
                crash_log_ring_push(2, err[0] ? err : "VM halted with error");
                write_fatal_error_report("VM runtime error", err);
                vm_fatal_error = 1;
            } else {
                LOGI("VM exited cleanly");
            }
            ATOMIC_STORE_REL(g_running, 0);
            break;
        }

        if (!g_headless && !ATOMIC_LOAD_ACQ(g_app_paused)) {
            service_pending_screenshot();
        }
        if (!g_headless && !ATOMIC_LOAD_ACQ(g_app_paused) && ATOMIC_LOAD_ACQ(g_needs_present)) {
            int skip_clear_present = 0;
#ifdef __SWITCH__
            int pointer_x = g_viewport.x + cursor_x * g_viewport.w / g_canvas_w;
            int pointer_y = g_viewport.y + cursor_y * g_viewport.h / g_canvas_h;
#endif
            if (g_use_gpu) {
                int rec = recover_gpu_context_if_lost(/*force_recover=*/0, /*deep_validate=*/0);
                if (rec == 0) {
                    if (gpu_gl_present(g_draw_w, g_draw_h, g_viewport.x, g_viewport.y, g_viewport.w, g_viewport.h) != 0) {
                        if (recover_gpu_context_if_lost(/*force_recover=*/1, /*deep_validate=*/0) != 0) {
                            skip_clear_present = 1;
                        }
                    } else {
                        SDL_ClearError();
                        SDL_GL_SwapWindow(g_window);
                        const char* swap_err = SDL_GetError();
                        int has_swap_err = (swap_err && swap_err[0] != '\0');
                        int swap_lost = (has_swap_err &&
                            (strstr(swap_err, "EGL_CONTEXT_LOST") != NULL ||
                             strstr(swap_err, "0x300e") != NULL ||
                             strstr(swap_err, "0x300E") != NULL ||
                             strstr(swap_err, "context") != NULL ||
                             strstr(swap_err, "eglSwapBuffers") != NULL));
                        if (swap_lost) {
                            gpu_gl_mark_context_lost();
                        }
                        if (swap_lost || (has_swap_err ? gpu_gl_validate_context() : gpu_gl_check_context_lost())) {
                            if (recover_gpu_context_if_lost(/*force_recover=*/1, /*deep_validate=*/0) != 0) {
                                skip_clear_present = 1;
                            }
                        }
                    }
                } else {
                    // Both rec == 1 (rebuilt, wait for fresh redraw) and rec == -1 (transient recovery
                    // failure) must preserve g_needs_present so static frames keep retrying recovery.
                    skip_clear_present = 1;
                }
            } else if (g_renderer && g_texture) {
#ifdef __SWITCH__
                if (switch_menu.page == IN_GAME && switch_last_pixels && switch_last_w > 0 && switch_last_h > 0) {
                    // Direct single-pass copy/scale into Switch linear framebuffer (skips 3 intermediate full-screen copies).
                    Uint64 pres_t0 = switch_menu.fps_overlay ? SDL_GetPerformanceCounter() : 0;
                    eushully_switch_video_present_rgba(
                        switch_last_pixels, switch_last_w, switch_last_h,
                        g_viewport.x, g_viewport.y, g_viewport.w, g_viewport.h,
                        cursor_visible, pointer_x, pointer_y,
                        switch_menu.fps_overlay ? switch_hud_buf : NULL);
                    if (switch_menu.fps_overlay) {
                        Uint64 now_perf = SDL_GetPerformanceCounter();
                        switch_present_ticks_acc += now_perf - pres_t0;
                        switch_fps_frames++;
                        Uint64 win_ticks = now_perf - switch_fps_window_start;
                        if (win_ticks >= switch_perf_freq / 2 && switch_fps_frames > 0) {
                            double win_sec = (double)win_ticks / (double)switch_perf_freq;
                            int fps = (int)((double)switch_fps_frames / win_sec + 0.5);
                            double avg_lower = ((double)switch_lower_us_acc / 1000.0) / (double)switch_fps_frames;
                            double avg_draw = ((double)switch_draw_us_acc / 1000.0) / (double)switch_fps_frames;
                            double avg_pres = ((double)switch_present_ticks_acc * 1000.0 / (double)switch_perf_freq) / (double)switch_fps_frames;
                            snprintf(switch_hud_buf, sizeof(switch_hud_buf), "%d FPS | L:%.1f R:%.1f P:%.1fms A:%X",
                                     fps, avg_lower, avg_draw, avg_pres, (unsigned int)eushully_switch_get_accel_mask());
                            switch_fps_window_start = now_perf;
                            switch_lower_us_acc = 0;
                            switch_draw_us_acc = 0;
                            switch_present_ticks_acc = 0;
                            switch_fps_frames = 0;
                        }
                    }
                } else if (g_switch_surface && g_switch_surface->pixels) {
                    SDL_RenderFlush(g_renderer);
                    if (switch_last_pixels && switch_last_w > 0 && switch_last_h > 0 &&
                        g_switch_surface->format &&
                        g_switch_surface->format->format == SDL_PIXELFORMAT_RGBA32) {
                        SDL_Rect surf_vp = compute_viewport_for_size(g_switch_surface->w, g_switch_surface->h);
                        switch_raster_present_invalidate_letterbox((const uint8_t*)g_switch_surface->pixels);
                        switch_raster_present_rgba(
                            (uint8_t*)g_switch_surface->pixels,
                            g_switch_surface->w, g_switch_surface->h, g_switch_surface->pitch,
                            switch_last_pixels, switch_last_w, switch_last_h,
                            surf_vp.x, surf_vp.y, surf_vp.w, surf_vp.h,
                            0, 0, 0);
                    } else {
                        SDL_SetRenderDrawColor(g_renderer, 0, 0, 0, 255);
                        SDL_RenderClear(g_renderer);
                        SDL_RenderFlush(g_renderer);
                    }
                    if (switch_menu.page != IN_GAME) {
                        switch_menu_draw(&switch_menu, g_renderer, g_switch_surface);
                    } else if (cursor_visible) {
                        SDL_Rect surf_vp = compute_viewport_for_size(g_switch_surface->w, g_switch_surface->h);
                        int spx = surf_vp.x + cursor_x * surf_vp.w / g_canvas_w;
                        int spy = surf_vp.y + cursor_y * surf_vp.h / g_canvas_h;
                        SDL_Rect horizontal = {spx - 7, spy - 1, 15, 3};
                        SDL_Rect vertical = {spx - 1, spy - 7, 3, 15};
                        SDL_SetRenderDrawColor(g_renderer, 30, 35, 50, 255);
                        SDL_RenderDrawRect(g_renderer, &horizontal);
                        SDL_RenderDrawRect(g_renderer, &vertical);
                        SDL_SetRenderDrawColor(g_renderer, 255, 255, 255, 255);
                        SDL_RenderDrawLine(g_renderer, spx - 6, spy, spx + 6, spy);
                        SDL_RenderDrawLine(g_renderer, spx, spy - 6, spx, spy + 6);
                    }
                    SDL_RenderPresent(g_renderer);
                    eushully_switch_video_present(g_switch_surface);
                }
#else
                SDL_SetRenderDrawColor(g_renderer, 0, 0, 0, 255);
                SDL_RenderClear(g_renderer);
                SDL_RenderCopy(g_renderer, g_texture, NULL, &g_viewport);
                SDL_RenderPresent(g_renderer);
#endif
            }
            if (!skip_clear_present) {
                ATOMIC_STORE_REL(g_needs_present, 0);
            }

#ifdef __SWITCH__
            // framebufferEnd() already hardware-paces at 60 Hz VSync on Switch; avoid double-wait stutter.
            last_present_ticks = SDL_GetPerformanceCounter();
#else
            // 60 FPS frame cap when active (prevents 120 Hz phones from spinning at 120 FPS).
            // Drain any SDL events woken during pacing and anchor target_ticks to prevent timer drift.
            Uint64 now = SDL_GetPerformanceCounter();
            Uint64 target_ticks = last_present_ticks + min_frame_ticks;
            if (now < target_ticks) {
                if (target_ticks - now > max_cap_wait_ticks) {
                    target_ticks = now + max_cap_wait_ticks;
                }
                while (ATOMIC_LOAD_ACQ(g_running) && !ATOMIC_LOAD_ACQ(g_app_paused) && !is_quit_requested()) {
                    now = SDL_GetPerformanceCounter();
                    if (now >= target_ticks) break;
                    Uint32 rem_ms = (Uint32)(((target_ticks - now) * 1000) / perf_freq);
                    if (rem_ms == 0) break;
                    if (SDL_WaitEventTimeout(&ev, (int)rem_ms)) {
                        if (handle_sdl_event(&ev, &touch)) consecutive_idle = 0;
                        while (SDL_PollEvent(&ev)) {
                            if (handle_sdl_event(&ev, &touch)) consecutive_idle = 0;
                        }
                    }
                    drain_pending_touch_cancel(&touch);
                }
                now = SDL_GetPerformanceCounter();
                if (now >= target_ticks && (now - target_ticks) < (min_frame_ticks / 2)) {
                    last_present_ticks = target_ticks;
                } else {
                    last_present_ticks = now;
                }
            } else {
                last_present_ticks = now;
            }
#endif
        } else if (rc == 0 || rc == 2) {
            if (rc == 2) {
                // Engine thread is actively executing a script burst (or retrying a GPU resident-miss redraw):
                // keep consecutive_idle reset so the next explicit present is caught without a 16 ms stall.
                consecutive_idle = 0;
            }
            // Adaptive active/idle sleep: keep wait tiny during brief engine stalls/loads
            // so active animations never drop to 30/20 FPS, then ramp up to 16 ms when truly idle.
            int idle_wait_ms;
            if (consecutive_idle < 4) {
#ifdef __SWITCH__
                idle_wait_ms = 1;
#else
                idle_wait_ms = 2;
#endif
            } else if (consecutive_idle < 6) {
                idle_wait_ms = 4;
            } else if (consecutive_idle < 8) {
                idle_wait_ms = 8;
            } else {
                idle_wait_ms = 16;
            }
            if (consecutive_idle < 1000) consecutive_idle++;

            if (!g_headless) {
#ifdef __SWITCH__
                SDL_Delay((Uint32)idle_wait_ms);
#else
                if (SDL_WaitEventTimeout(&ev, idle_wait_ms)) {
                    if (handle_sdl_event(&ev, &touch)) consecutive_idle = 0;
                    while (SDL_PollEvent(&ev)) {
                        if (handle_sdl_event(&ev, &touch)) consecutive_idle = 0;
                    }
                }
#endif
                drain_pending_touch_cancel(&touch);
            } else {
                SDL_Delay((Uint32)idle_wait_ms);
            }
        } else if (g_headless) {
            SDL_Delay(16);
        }

        frame_count++;
        if (max_frames > 0 && frame_count >= max_frames) {
            LOGI("Reached max-frames=%d", max_frames);
            ATOMIC_STORE_REL(g_running, 0);
        }
    }

    int64_t steps = 0;
    if (ome_get_step_count(&steps) == 0) {
        LOGI("Shutting down after %lld VM steps (%d frames)", (long long)steps, frame_count);
    }

    ATOMIC_STORE_REL(g_sdl_events_ready, 0);

    if (vm_fatal_error) {
        // Preserve the real VM fatal report; do not let shutdown signals overwrite it.
        restore_crash_signal_handlers();
    }

    // Destroy engine session BEFORE tearing down GL context so GpuFrameSubmitter frees GL textures cleanly.
    // Keep lifecycle_event_watch registered through ome_destroy() so g_app_paused stays accurate on Android
    // before the AAudio pause-lock guard below.
#ifdef __SWITCH__
    switch_text_entry_cancel_all();
#endif
    g_last_sw_frame = NULL;
    g_last_sw_w = 0;
    g_last_sw_h = 0;
#if !defined(_WIN32)
    atomic_store_explicit(&g_session_active, 0, memory_order_seq_cst);
#else
    g_session_active = 0;
#endif
    ome_destroy();
#ifdef __SWITCH__
    switch_text_entry_destroy();
#endif

    // Engine session & persistence flush completed cleanly; restore signal handlers before SDL/GL/audio teardown
    // so platform teardown (AAudio/EGL/dlclose) never creates a false-positive crash report on normal exit.
    restore_crash_signal_handlers();

#ifdef __ANDROID__
    // Stop audio before GL/window teardown only when not paused (avoids SDL2 AAudio pause-lock race).
    if (!ATOMIC_LOAD_ACQ(g_app_paused)) {
        eushully_audio_shutdown();
    }
#endif
    if (!g_headless) {
        SDL_DelEventWatch(lifecycle_event_watch, NULL);
    }
    if (g_use_gpu) {
        gpu_gl_shutdown();
        if (g_gl_ctx) {
            SDL_GL_DeleteContext(g_gl_ctx);
            g_gl_ctx = NULL;
        }
        g_use_gpu = 0;
    }
#ifdef __SWITCH__
    // Destroy cached menu text textures BEFORE tearing down g_renderer.
    switch_menu_close(&switch_menu);
#endif
    if (g_texture) {
        SDL_DestroyTexture(g_texture);
        g_texture = NULL;
    }
    if (g_renderer) {
        SDL_DestroyRenderer(g_renderer);
        g_renderer = NULL;
    }
#ifdef __SWITCH__
    SDL_FreeSurface(g_switch_surface);
    g_switch_surface = NULL;
#endif
    if (g_window) {
        SDL_DestroyWindow(g_window);
        g_window = NULL;
    }
#ifndef __ANDROID__
    eushully_audio_shutdown();
#endif
    eushully_font_shutdown();
#ifndef __ANDROID__
    SDL_Quit();
#endif
#if defined(__SWITCH__)
    return vm_fatal_error ? 4 : 0;
#elif defined(EUSHULLY_IOS)
    return vm_fatal_error ? 2 : 0;
#else
    return 0;
#endif
}
