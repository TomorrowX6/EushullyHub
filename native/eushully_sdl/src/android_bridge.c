#ifdef __ANDROID__
#if !defined(_GNU_SOURCE)
#define _GNU_SOURCE
#endif
#include <errno.h>
#include <jni.h>
#include <pthread.h>
#include <stddef.h>
#include <stdint.h>
#include <stdio.h>
#include <stdlib.h>
#include <string.h>
#include <time.h>
#include "ome_abi.h"
#include "audio_mixer.h"

_Static_assert(sizeof(jint) == sizeof(int), "jint must match int");
_Static_assert(sizeof(jlong) == sizeof(int64_t), "jlong must match int64_t");

extern void eushully_sdl_request_quit(void);
extern int  eushully_sdl_is_stopping(void);
extern int  eushully_sdl_is_session_active(void);
extern int  eushully_sdl_get_initial_prefer_sc(void);
extern void eushully_font_set_prefer_sc(int prefer_sc);
extern int  eushully_request_screenshot(const char* path);
extern int  eushully_poll_screenshot_result(void);
__attribute__((weak)) extern void eushully_cancel_all_touches(void);

static JavaVM* g_jvm = NULL;
static jclass g_bridge_cls = NULL;
static jmethodID g_show_text_entry_mid = NULL;

#define AI_CAPTURE_RING_CAP   64
#define AI_CAPTURE_ENTRY_MAX  4096

typedef struct {
    int64_t seq;
    char kind;
    uint16_t len;
    char text[AI_CAPTURE_ENTRY_MAX];
} AiCaptureEntry;

static int g_ai_capture_enabled = 0;
static int g_ai_inject_enabled = 0;
static pthread_mutex_t g_ai_capture_lock = PTHREAD_MUTEX_INITIALIZER;
static AiCaptureEntry g_ai_capture_ring[AI_CAPTURE_RING_CAP];
static int g_ai_capture_head = 0;
static int g_ai_capture_count = 0;
static int64_t g_ai_capture_seq = 0;

static pthread_mutex_t g_ai_jni_lock = PTHREAD_MUTEX_INITIALIZER;
static jclass g_ai_bridge_cls = NULL;
static jmethodID g_ai_translate_mid = NULL;
static jmethodID g_ai_begin_mid = NULL;
static jmethodID g_ai_poll_mid = NULL;
static jmethodID g_ai_prefetch_mid = NULL;

static int jni_clear_if_exception(JNIEnv* env) {
    if ((*env)->ExceptionCheck(env)) {
        (*env)->ExceptionClear(env);
        return 1;
    }
    return 0;
}

static jstring new_jstring_from_utf8_len(JNIEnv* env, const char* s, size_t len) {
    if (!s || len == 0) {
        jstring empty = (*env)->NewStringUTF(env, "");
        if (jni_clear_if_exception(env)) {
            if (empty) (*env)->DeleteLocalRef(env, empty);
            return NULL;
        }
        return empty;
    }
    if (len > (size_t)INT32_MAX) return NULL;
    jbyteArray bytes = (*env)->NewByteArray(env, (jsize)len);
    if (jni_clear_if_exception(env) || !bytes) {
        if (bytes) (*env)->DeleteLocalRef(env, bytes);
        return NULL;
    }
    (*env)->SetByteArrayRegion(env, bytes, 0, (jsize)len, (const jbyte*)s);
    if (jni_clear_if_exception(env)) {
        (*env)->DeleteLocalRef(env, bytes);
        return NULL;
    }

    jclass str_cls = (*env)->FindClass(env, "java/lang/String");
    if (jni_clear_if_exception(env) || !str_cls) {
        if (str_cls) (*env)->DeleteLocalRef(env, str_cls);
        (*env)->DeleteLocalRef(env, bytes);
        return NULL;
    }
    jmethodID ctor = (*env)->GetMethodID(env, str_cls, "<init>", "([BLjava/lang/String;)V");
    if (jni_clear_if_exception(env) || !ctor) {
        (*env)->DeleteLocalRef(env, str_cls);
        (*env)->DeleteLocalRef(env, bytes);
        return NULL;
    }
    jstring utf8_name = (*env)->NewStringUTF(env, "UTF-8");
    if (jni_clear_if_exception(env) || !utf8_name) {
        if (utf8_name) (*env)->DeleteLocalRef(env, utf8_name);
        (*env)->DeleteLocalRef(env, str_cls);
        (*env)->DeleteLocalRef(env, bytes);
        return NULL;
    }
    jstring res = (jstring)(*env)->NewObject(env, str_cls, ctor, bytes, utf8_name);
    if (jni_clear_if_exception(env)) {
        if (res) {
            (*env)->DeleteLocalRef(env, res);
            res = NULL;
        }
    }
    (*env)->DeleteLocalRef(env, utf8_name);
    (*env)->DeleteLocalRef(env, str_cls);
    (*env)->DeleteLocalRef(env, bytes);
    return res;
}

static jstring new_jstring_from_utf8(JNIEnv* env, const char* s) {
    return new_jstring_from_utf8_len(env, s, s ? strlen(s) : 0u);
}

static int copy_jstring_to_utf8(JNIEnv* env, jstring jstr, char* out_utf8, int out_cap) {
    if (!out_utf8 || out_cap <= 0) return 1;
    out_utf8[0] = '\0';
    if (!jstr) return 0;

    jbyteArray bytes = NULL;
    jclass str_cls = (*env)->FindClass(env, "java/lang/String");
    if (jni_clear_if_exception(env)) {
        if (str_cls) { (*env)->DeleteLocalRef(env, str_cls); str_cls = NULL; }
    }
    jmethodID get_bytes = NULL;
    if (str_cls) {
        get_bytes = (*env)->GetMethodID(env, str_cls, "getBytes", "(Ljava/lang/String;)[B");
        if (jni_clear_if_exception(env)) get_bytes = NULL;
    }
    jstring utf8_name = NULL;
    if (str_cls && get_bytes) {
        utf8_name = (*env)->NewStringUTF(env, "UTF-8");
        if (jni_clear_if_exception(env)) {
            if (utf8_name) { (*env)->DeleteLocalRef(env, utf8_name); utf8_name = NULL; }
        }
    }
    if (str_cls && get_bytes && utf8_name) {
        bytes = (jbyteArray)(*env)->CallObjectMethod(env, jstr, get_bytes, utf8_name);
        if (jni_clear_if_exception(env)) {
            if (bytes) {
                (*env)->DeleteLocalRef(env, bytes);
                bytes = NULL;
            }
        }
    }
    if (utf8_name) (*env)->DeleteLocalRef(env, utf8_name);
    if (str_cls) (*env)->DeleteLocalRef(env, str_cls);

    if (!bytes) {
        const char* fallback = (*env)->GetStringUTFChars(env, jstr, NULL);
        if (jni_clear_if_exception(env) || !fallback) {
            if (fallback) (*env)->ReleaseStringUTFChars(env, jstr, fallback);
            return 0;
        }
        size_t len = strlen(fallback);
        size_t max_copy = (size_t)(out_cap - 1);
        if (len > max_copy) {
            len = max_copy;
            while (len > 0 && (((unsigned char)fallback[len] & 0xC0u) == 0x80u)) {
                len--;
            }
        }
        if (len > 0) memcpy(out_utf8, fallback, len);
        out_utf8[len] = '\0';
        (*env)->ReleaseStringUTFChars(env, jstr, fallback);
        return 1;
    }

    jsize blen = (*env)->GetArrayLength(env, bytes);
    jbyte* raw = (*env)->GetByteArrayElements(env, bytes, NULL);
    if (jni_clear_if_exception(env) || !raw) {
        if (raw) (*env)->ReleaseByteArrayElements(env, bytes, raw, JNI_ABORT);
        (*env)->DeleteLocalRef(env, bytes);
        return 0;
    }
    size_t len = blen > 0 ? (size_t)blen : 0u;
    size_t max_copy = (size_t)(out_cap - 1);
    if (len > max_copy) {
        len = max_copy;
        while (len > 0 && (((unsigned char)raw[len] & 0xC0u) == 0x80u)) {
            len--;
        }
    }
    if (len > 0) memcpy(out_utf8, raw, len);
    out_utf8[len] = '\0';
    (*env)->ReleaseByteArrayElements(env, bytes, raw, JNI_ABORT);
    (*env)->DeleteLocalRef(env, bytes);
    return 1;
}

static void ai_cache_jni_ids_locked(JNIEnv* env, jclass cls_hint) {
    if (!env) return;
    if (!g_ai_bridge_cls) {
        if (cls_hint) {
            g_ai_bridge_cls = (jclass)(*env)->NewGlobalRef(env, cls_hint);
            if (jni_clear_if_exception(env)) {
                g_ai_bridge_cls = NULL;
            }
        } else {
            jclass local = (*env)->FindClass(env, "io/github/eushullyhub/AiTranslateBridge");
            if (jni_clear_if_exception(env) || !local) {
                if (local) (*env)->DeleteLocalRef(env, local);
            } else {
                g_ai_bridge_cls = (jclass)(*env)->NewGlobalRef(env, local);
                (*env)->DeleteLocalRef(env, local);
                if (jni_clear_if_exception(env)) {
                    g_ai_bridge_cls = NULL;
                }
            }
        }
    }
    if (!g_ai_bridge_cls) return;

    if (!g_ai_translate_mid) {
        g_ai_translate_mid = (*env)->GetStaticMethodID(
            env, g_ai_bridge_cls, "translateForInject", "([BZ)[B");
        if (jni_clear_if_exception(env)) g_ai_translate_mid = NULL;
    }
    if (!g_ai_begin_mid) {
        g_ai_begin_mid = (*env)->GetStaticMethodID(
            env, g_ai_bridge_cls, "beginTranslateForInject", "([BZ)[B");
        if (jni_clear_if_exception(env)) g_ai_begin_mid = NULL;
    }
    if (!g_ai_poll_mid) {
        g_ai_poll_mid = (*env)->GetStaticMethodID(
            env, g_ai_bridge_cls, "pollTranslateForInject", "([B)[B");
        if (jni_clear_if_exception(env)) g_ai_poll_mid = NULL;
    }
    if (!g_ai_prefetch_mid) {
        g_ai_prefetch_mid = (*env)->GetStaticMethodID(
            env, g_ai_bridge_cls, "prefetchBatchForInject", "([BZ)V");
        if (jni_clear_if_exception(env)) g_ai_prefetch_mid = NULL;
    }
}

JNIEXPORT jint JNICALL JNI_OnLoad(JavaVM* vm, void* reserved) {
    (void)reserved;
    g_jvm = vm;
    JNIEnv* env = NULL;
    if ((*vm)->GetEnv(vm, (void**)&env, JNI_VERSION_1_6) == JNI_OK && env != NULL) {
        jclass local_cls = (*env)->FindClass(env, "io/github/eushullyhub/EushullyBridge");
        if (local_cls != NULL) {
            g_bridge_cls = (jclass)(*env)->NewGlobalRef(env, local_cls);
            (*env)->DeleteLocalRef(env, local_cls);
            if (g_bridge_cls != NULL) {
                g_show_text_entry_mid = (*env)->GetStaticMethodID(
                    env,
                    g_bridge_cls,
                    "showTextEntryDialog",
                    "(Ljava/lang/String;Ljava/lang/String;Ljava/lang/String;I)Ljava/lang/String;"
                );
                if ((*env)->ExceptionCheck(env)) {
                    (*env)->ExceptionClear(env);
                    g_show_text_entry_mid = NULL;
                }
            }
        } else if ((*env)->ExceptionCheck(env)) {
            (*env)->ExceptionClear(env);
        }

        pthread_mutex_lock(&g_ai_jni_lock);
        ai_cache_jni_ids_locked(env, NULL);
        pthread_mutex_unlock(&g_ai_jni_lock);
    }
    return JNI_VERSION_1_6;
}

int eushully_android_text_entry_dialog(const char* title, const char* prompt,
                                       const char* initial_utf8, int max_chars,
                                       char* out_utf8, int out_cap) {
    if (out_utf8 && out_cap > 0) {
        out_utf8[0] = '\0';
    }
    if (!g_jvm || !g_bridge_cls || !g_show_text_entry_mid) {
        return 0;
    }

    JNIEnv* env = NULL;
    int did_attach = 0;
    jint env_rc = (*g_jvm)->GetEnv(g_jvm, (void**)&env, JNI_VERSION_1_6);
    if (env_rc == JNI_EDETACHED) {
        if ((*g_jvm)->AttachCurrentThread(g_jvm, &env, NULL) != JNI_OK || !env) {
            return 0;
        }
        did_attach = 1;
    } else if (env_rc != JNI_OK || !env) {
        return 0;
    }

    int accepted = 0;
    jstring j_title = new_jstring_from_utf8(env, title ? title : "");
    jstring j_prompt = new_jstring_from_utf8(env, prompt ? prompt : "");
    jstring j_initial = new_jstring_from_utf8(env, initial_utf8 ? initial_utf8 : "");

    if (j_title && j_prompt && j_initial) {
        jstring j_res = (jstring)(*env)->CallStaticObjectMethod(
            env, g_bridge_cls, g_show_text_entry_mid,
            j_title, j_prompt, j_initial, (jint)max_chars
        );
        if ((*env)->ExceptionCheck(env)) {
            (*env)->ExceptionClear(env);
        } else if (j_res != NULL) {
            accepted = copy_jstring_to_utf8(env, j_res, out_utf8, out_cap);
            (*env)->DeleteLocalRef(env, j_res);
        }
    }

    if (j_title) (*env)->DeleteLocalRef(env, j_title);
    if (j_prompt) (*env)->DeleteLocalRef(env, j_prompt);
    if (j_initial) (*env)->DeleteLocalRef(env, j_initial);

    if (did_attach) {
        (*g_jvm)->DetachCurrentThread(g_jvm);
    }
    return accepted;
}

JNIEXPORT jint JNICALL
Java_io_github_eushullyhub_EushullyBridge_nativeEngineVersion(JNIEnv* env, jclass cls) {
    (void)env; (void)cls;
    return (jint)ome_version();
}

JNIEXPORT jstring JNICALL
Java_io_github_eushullyhub_EushullyBridge_nativeProbeGame(JNIEnv* env, jclass cls, jstring jGameRoot) {
    (void)cls;
    if (!jGameRoot) return NULL;
    char root[4096] = { 0 };
    if (!copy_jstring_to_utf8(env, jGameRoot, root, (int)sizeof(root)) || !root[0]) {
        return NULL;
    }
    char buf[2048] = { 0 };
    int rc = ome_probe_game(root, buf, sizeof(buf));
    if (rc != 0) return NULL;
    return new_jstring_from_utf8(env, buf);
}

JNIEXPORT jintArray JNICALL
Java_io_github_eushullyhub_EushullyBridge_nativeGetCanvasSize(JNIEnv* env, jclass cls) {
    (void)cls;
    int w = 0, h = 0;
    ome_get_canvas_size(&w, &h);
    jintArray out = (*env)->NewIntArray(env, 2);
    if (!out) return NULL;
    jint vals[2] = { (jint)w, (jint)h };
    (*env)->SetIntArrayRegion(env, out, 0, 2, vals);
    return out;
}

JNIEXPORT void JNICALL
Java_io_github_eushullyhub_EushullyBridge_nativeSetSpeed(JNIEnv* env, jclass cls, jfloat speed) {
    (void)env; (void)cls;
    ome_set_speed(speed);
}

JNIEXPORT jfloat JNICALL
Java_io_github_eushullyhub_EushullyBridge_nativeGetSpeed(JNIEnv* env, jclass cls) {
    (void)env; (void)cls;
    return (jfloat)ome_get_speed();
}

JNIEXPORT void JNICALL
Java_io_github_eushullyhub_EushullyBridge_nativeSetCtrlSkip(JNIEnv* env, jclass cls, jboolean held) {
    (void)env; (void)cls;
    ome_set_ctrl_skip(held ? 1 : 0);
}

JNIEXPORT void JNICALL
Java_io_github_eushullyhub_EushullyBridge_nativeRequestRedraw(JNIEnv* env, jclass cls) {
    (void)env; (void)cls;
    ome_request_redraw();
}

JNIEXPORT void JNICALL
Java_io_github_eushullyhub_EushullyBridge_nativeTrimMemory(JNIEnv* env, jclass cls, jint level) {
    (void)env; (void)cls;
    ome_trim_memory((int)level);
}

JNIEXPORT void JNICALL
Java_io_github_eushullyhub_EushullyBridge_nativeReturnToTitle(JNIEnv* env, jclass cls) {
    (void)env; (void)cls;
    ome_request_return_to_title();
}

JNIEXPORT void JNICALL
Java_io_github_eushullyhub_EushullyBridge_nativeRequestQuit(JNIEnv* env, jclass cls) {
    (void)env; (void)cls;
    eushully_sdl_request_quit();
}

JNIEXPORT void JNICALL
Java_io_github_eushullyhub_EushullyBridge_nativeInjectKey(JNIEnv* env, jclass cls, jint win32Vk, jboolean pressed) {
    (void)env; (void)cls;
    ome_input_key((int)win32Vk, pressed ? 1 : 0);
}

JNIEXPORT void JNICALL
Java_io_github_eushullyhub_EushullyBridge_nativeInjectMouse(JNIEnv* env, jclass cls,
                                                            jint button, jboolean pressed, jint x, jint y) {
    (void)env; (void)cls;
    ome_input_mouse_button((int)button, pressed ? 1 : 0, (int)x, (int)y);
}

JNIEXPORT void JNICALL
Java_io_github_eushullyhub_EushullyBridge_nativeInjectPointerMove(JNIEnv* env, jclass cls, jint x, jint y) {
    (void)env; (void)cls;
    ome_input_pointer_move((int)x, (int)y);
}

JNIEXPORT void JNICALL
Java_io_github_eushullyhub_EushullyBridge_nativeInjectMouseWheel(JNIEnv* env, jclass cls, jint delta) {
    (void)env; (void)cls;
    if (delta == 0) return;
    int scaled = (delta > -120 && delta < 120) ? ((int)delta * 120) : (int)delta;
    ome_input_mouse_wheel(scaled);
}

JNIEXPORT void JNICALL
Java_io_github_eushullyhub_EushullyBridge_nativeInjectJoyButton(JNIEnv* env, jclass cls, jint button, jboolean pressed) {
    (void)env; (void)cls;
    ome_input_joy_button((int)button, pressed ? 1 : 0);
}

JNIEXPORT void JNICALL
Java_io_github_eushullyhub_EushullyBridge_nativeInjectJoyAxis(JNIEnv* env, jclass cls, jint axis, jfloat value) {
    (void)env; (void)cls;
    ome_input_joy_axis((int)axis, (float)value);
}

JNIEXPORT void JNICALL
Java_io_github_eushullyhub_EushullyBridge_nativeInjectJoyPov(JNIEnv* env, jclass cls, jint povHundredthsDeg) {
    (void)env; (void)cls;
    ome_input_joy_pov((int)povHundredthsDeg);
}

JNIEXPORT void JNICALL
Java_io_github_eushullyhub_EushullyBridge_nativeCancelTouch(JNIEnv* env, jclass cls) {
    (void)env; (void)cls;
    if (eushully_cancel_all_touches) {
        eushully_cancel_all_touches();
    }
}

JNIEXPORT void JNICALL
Java_io_github_eushullyhub_EushullyBridge_nativeSetUserBusVolume(JNIEnv* env, jclass cls, jint bus, jfloat linearGain) {
    (void)env; (void)cls;
    eushully_audio_set_user_bus_volume((int)bus, (float)linearGain);
}

JNIEXPORT void JNICALL
Java_io_github_eushullyhub_EushullyBridge_nativeSetUserBusMuted(JNIEnv* env, jclass cls, jint bus, jboolean muted) {
    (void)env; (void)cls;
    eushully_audio_set_user_bus_muted((int)bus, muted == JNI_TRUE ? 1 : 0);
}

JNIEXPORT jfloat JNICALL
Java_io_github_eushullyhub_EushullyBridge_nativeGetUserBusVolume(JNIEnv* env, jclass cls, jint bus) {
    (void)env; (void)cls;
    return (jfloat)eushully_audio_get_user_bus_volume((int)bus);
}

JNIEXPORT jboolean JNICALL
Java_io_github_eushullyhub_EushullyBridge_nativeGetUserBusMuted(JNIEnv* env, jclass cls, jint bus) {
    (void)env; (void)cls;
    return eushully_audio_get_user_bus_muted((int)bus) ? JNI_TRUE : JNI_FALSE;
}

JNIEXPORT jint JNICALL
Java_io_github_eushullyhub_EushullyBridge_nativeRequestScreenshot(JNIEnv* env, jclass cls, jstring jPath) {
    (void)cls;
    if (!jPath) return -1;
    char path[4096] = { 0 };
    if (!copy_jstring_to_utf8(env, jPath, path, (int)sizeof(path)) || !path[0]) {
        return -1;
    }
    return (jint)eushully_request_screenshot(path);
}

JNIEXPORT jint JNICALL
Java_io_github_eushullyhub_EushullyBridge_nativePollScreenshotResult(JNIEnv* env, jclass cls) {
    (void)env; (void)cls;
    return (jint)eushully_poll_screenshot_result();
}

JNIEXPORT jlong JNICALL
Java_io_github_eushullyhub_EushullyBridge_nativeReadGlobalInt(JNIEnv* env, jclass cls, jint addr) {
    (void)env; (void)cls;
    int64_t val = 0;
    if (ome_read_global_int((int)addr, &val) != 0) return INT64_MIN;
    return (jlong)val;
}

JNIEXPORT jboolean JNICALL
Java_io_github_eushullyhub_EushullyBridge_nativeWriteGlobalInt(JNIEnv* env, jclass cls, jint addr, jlong val) {
    (void)env; (void)cls;
    return ome_write_global_int((int)addr, (int64_t)val) == 0 ? JNI_TRUE : JNI_FALSE;
}

JNIEXPORT jstring JNICALL
Java_io_github_eushullyhub_EushullyBridge_nativeReadGlobalString(JNIEnv* env, jclass cls, jint addr) {
    (void)cls;
    char buf[4096];
    buf[0] = '\0';
    int rc = ome_read_global_string((int)addr, buf, (int)sizeof(buf));
    if (rc < 0) return NULL;
    return new_jstring_from_utf8_len(env, buf, (size_t)rc);
}

JNIEXPORT jlongArray JNICALL
Java_io_github_eushullyhub_EushullyBridge_nativeReadGlobalIntBatch(JNIEnv* env, jclass cls, jintArray jAddrs) {
    (void)cls;
    if (!jAddrs) return NULL;
    jsize raw_len = (*env)->GetArrayLength(env, jAddrs);
    if (jni_clear_if_exception(env)) return NULL;
    if (raw_len <= 0) {
        if (ome_read_global_int_batch(NULL, 0, NULL) < 0) return NULL;
        jlongArray empty = (*env)->NewLongArray(env, 0);
        if (jni_clear_if_exception(env)) {
            if (empty) (*env)->DeleteLocalRef(env, empty);
            return NULL;
        }
        return empty;
    }

    int count = raw_len > 16384 ? 16384 : (int)raw_len;
    int* addrs = (int*)malloc((size_t)count * sizeof(int));
    int64_t* vals = (int64_t*)malloc((size_t)count * sizeof(int64_t));
    if (!addrs || !vals) {
        free(addrs);
        free(vals);
        return NULL;
    }

    (*env)->GetIntArrayRegion(env, jAddrs, 0, (jsize)count, (jint*)addrs);
    if (jni_clear_if_exception(env)) {
        free(addrs);
        free(vals);
        return NULL;
    }

    int read_n = ome_read_global_int_batch(addrs, count, vals);
    free(addrs);
    if (read_n < 0) {
        free(vals);
        return NULL;
    }

    jlongArray out = (*env)->NewLongArray(env, (jsize)read_n);
    if (jni_clear_if_exception(env) || !out) {
        if (out) (*env)->DeleteLocalRef(env, out);
        free(vals);
        return NULL;
    }
    if (read_n > 0) {
        (*env)->SetLongArrayRegion(env, out, 0, (jsize)read_n, (const jlong*)vals);
        if (jni_clear_if_exception(env)) {
            (*env)->DeleteLocalRef(env, out);
            free(vals);
            return NULL;
        }
    }
    free(vals);
    return out;
}

JNIEXPORT jint JNICALL
Java_io_github_eushullyhub_EushullyBridge_nativeWriteGlobalIntBatch(
    JNIEnv* env, jclass cls, jintArray jAddrs, jlongArray jVals) {
    (void)cls;
    if (!jAddrs || !jVals) return -1;
    jsize addr_len = (*env)->GetArrayLength(env, jAddrs);
    if (jni_clear_if_exception(env)) return -1;
    jsize val_len = (*env)->GetArrayLength(env, jVals);
    if (jni_clear_if_exception(env)) return -1;
    jsize min_len = addr_len < val_len ? addr_len : val_len;
    if (min_len <= 0) {
        return (jint)ome_write_global_int_batch(NULL, NULL, 0);
    }

    int count = min_len > 16384 ? 16384 : (int)min_len;
    int* addrs = (int*)malloc((size_t)count * sizeof(int));
    int64_t* vals = (int64_t*)malloc((size_t)count * sizeof(int64_t));
    if (!addrs || !vals) {
        free(addrs);
        free(vals);
        return -1;
    }

    (*env)->GetIntArrayRegion(env, jAddrs, 0, (jsize)count, (jint*)addrs);
    if (jni_clear_if_exception(env)) {
        free(addrs);
        free(vals);
        return -1;
    }
    (*env)->GetLongArrayRegion(env, jVals, 0, (jsize)count, (jlong*)vals);
    if (jni_clear_if_exception(env)) {
        free(addrs);
        free(vals);
        return -1;
    }

    int written = ome_write_global_int_batch(addrs, vals, count);
    free(addrs);
    free(vals);
    return (jint)written;
}

JNIEXPORT jstring JNICALL
Java_io_github_eushullyhub_EushullyBridge_nativeQueryItemsJson(
    JNIEnv* env, jclass cls,
    jint nameBase, jint nameStride, jint nameOffset,
    jint stockBase, jint catBase, jint auxBase, jint aux2Base,
    jint minId, jint maxId) {
    (void)cls;
    int cap = 2 * 1024 * 1024;
    char* buf = (char*)malloc((size_t)cap);
    if (!buf) {
        cap = 512 * 1024;
        buf = (char*)malloc((size_t)cap);
        if (!buf) return NULL;
    }
    buf[0] = '\0';

    int rc = ome_query_items_json(
        (int)nameBase, (int)nameStride, (int)nameOffset,
        (int)stockBase, (int)catBase, (int)auxBase, (int)aux2Base,
        (int)minId, (int)maxId, buf, cap);
    if (rc < 0) {
        free(buf);
        return NULL;
    }

    jstring res = new_jstring_from_utf8_len(env, buf, (size_t)rc);
    free(buf);
    return res;
}

JNIEXPORT jint JNICALL
Java_io_github_eushullyhub_EushullyBridge_nativeGetSavedIntLimit(JNIEnv* env, jclass cls) {
    (void)env; (void)cls;
    return (jint)ome_get_saved_int_limit();
}

JNIEXPORT jint JNICALL
Java_io_github_eushullyhub_EushullyBridge_nativeScanGlobalInts(
    JNIEnv* env, jclass cls,
    jint mode, jlong targetValue, jint maxAddr,
    jintArray jOutAddrs, jlongArray jOutVals, jint maxResults) {
    (void)cls;
    int cap = maxResults > 0 ? (int)maxResults : 0;
    if (cap > 100000) cap = 100000;

    int addrs_cap = 0;
    int vals_cap = 0;
    if (jOutAddrs && cap > 0) {
        jsize len = (*env)->GetArrayLength(env, jOutAddrs);
        if (jni_clear_if_exception(env)) return -1;
        if (len > 0) addrs_cap = len < cap ? (int)len : cap;
    }
    if (jOutVals && cap > 0) {
        jsize len = (*env)->GetArrayLength(env, jOutVals);
        if (jni_clear_if_exception(env)) return -1;
        if (len > 0) vals_cap = len < cap ? (int)len : cap;
    }

    int fetch_cap = addrs_cap > vals_cap ? addrs_cap : vals_cap;
    int* addrs = NULL;
    int64_t* vals = NULL;
    if (addrs_cap > 0) {
        addrs = (int*)malloc((size_t)fetch_cap * sizeof(int));
        if (!addrs) return -1;
    }
    if (vals_cap > 0) {
        vals = (int64_t*)malloc((size_t)fetch_cap * sizeof(int64_t));
        if (!vals) {
            free(addrs);
            return -1;
        }
    }

    int total = ome_scan_global_ints(
        (int)mode, (int64_t)targetValue, (int)maxAddr,
        addrs, vals, fetch_cap);

    if (total < 0) {
        free(addrs);
        free(vals);
        return -1;
    }

    int ok = 1;
    if (addrs && total > 0) {
        int copy_n = total < addrs_cap ? total : addrs_cap;
        (*env)->SetIntArrayRegion(env, jOutAddrs, 0, (jsize)copy_n, (const jint*)addrs);
        if (jni_clear_if_exception(env)) ok = 0;
    }
    if (ok && vals && total > 0) {
        int copy_n = total < vals_cap ? total : vals_cap;
        (*env)->SetLongArrayRegion(env, jOutVals, 0, (jsize)copy_n, (const jlong*)vals);
        if (jni_clear_if_exception(env)) ok = 0;
    }

    free(addrs);
    free(vals);
    return ok ? (jint)total : -1;
}

static uint64_t ai_monotonic_ms(void) {
    struct timespec ts;
    if (clock_gettime(CLOCK_MONOTONIC, &ts) == 0) {
        return (uint64_t)ts.tv_sec * 1000ULL + (uint64_t)(ts.tv_nsec / 1000000L);
    }
    return 0ULL;
}

static void ai_sleep_ms(int ms) {
    if (ms <= 0) return;
    struct timespec req;
    req.tv_sec = ms / 1000;
    req.tv_nsec = (long)(ms % 1000) * 1000000L;
    while (nanosleep(&req, &req) == -1 && errno == EINTR) {
    }
}

static int ai_copy_jbytearray_to_utf8(JNIEnv* env, jbyteArray arr, char* out_buf, int out_cap) {
    if (!arr || !out_buf || out_cap <= 1) return 0;
    jsize raw_len = (*env)->GetArrayLength(env, arr);
    if (jni_clear_if_exception(env) || raw_len <= 0) return 0;

    int max_copy = out_cap - 1;
    int copy_len = (raw_len > max_copy) ? max_copy : (int)raw_len;
    (*env)->GetByteArrayRegion(env, arr, 0, (jsize)copy_len, (jbyte*)out_buf);
    if (jni_clear_if_exception(env)) {
        out_buf[0] = '\0';
        return 0;
    }
    if (raw_len > max_copy) {
        jbyte next_byte = 0;
        (*env)->GetByteArrayRegion(env, arr, (jsize)max_copy, 1, &next_byte);
        if (jni_clear_if_exception(env)) {
            out_buf[0] = '\0';
            return 0;
        }
        if (((unsigned char)next_byte & 0xC0u) == 0x80u) {
            while (copy_len > 0 && (((unsigned char)out_buf[copy_len - 1] & 0xC0u) == 0x80u)) {
                copy_len--;
            }
            if (copy_len > 0 && (((unsigned char)out_buf[copy_len - 1] & 0xC0u) == 0xC0u)) {
                copy_len--;
            }
        }
    }
    out_buf[copy_len] = '\0';
    return copy_len;
}

void eushully_ai_apply_desired_state(void) {
    pthread_mutex_lock(&g_ai_capture_lock);
    g_ai_capture_head = 0;
    g_ai_capture_count = 0;
    pthread_mutex_unlock(&g_ai_capture_lock);

    int cap = __atomic_load_n(&g_ai_capture_enabled, __ATOMIC_SEQ_CST) ? 1 : 0;
    int inj = __atomic_load_n(&g_ai_inject_enabled, __ATOMIC_SEQ_CST) ? 1 : 0;
    ome_set_ai_capture_enabled(cap);
    eushully_font_set_prefer_sc(inj ? 1 : eushully_sdl_get_initial_prefer_sc());
    ome_set_ai_inject_enabled(inj, inj ? 1 : 0);
}

void eushully_ai_text_captured(int kind, const char* utf8, int len) {
    if (!__atomic_load_n(&g_ai_capture_enabled, __ATOMIC_ACQUIRE)) {
        return;
    }
    char k = (kind == 'F') ? 'F' : 'L';
    size_t utf_len = (utf8 && len > 0) ? (size_t)len : 0u;
    while (utf_len > 0 && ((unsigned char)utf8[0] <= 0x20u)) {
        utf8++;
        utf_len--;
    }
    while (utf_len > 0 && ((unsigned char)utf8[utf_len - 1] <= 0x20u)) {
        utf_len--;
    }
    if (k != 'F' && utf_len == 0) {
        return;
    }
    if (utf_len > AI_CAPTURE_ENTRY_MAX) {
        utf_len = AI_CAPTURE_ENTRY_MAX;
        while (utf_len > 0 && (((unsigned char)utf8[utf_len] & 0xC0u) == 0x80u)) {
            utf_len--;
        }
        if (k != 'F' && utf_len == 0) {
            return;
        }
    }

    pthread_mutex_lock(&g_ai_capture_lock);
    int slot = (g_ai_capture_head + g_ai_capture_count) % AI_CAPTURE_RING_CAP;
    if (g_ai_capture_count == AI_CAPTURE_RING_CAP) {
        g_ai_capture_head = (g_ai_capture_head + 1) % AI_CAPTURE_RING_CAP;
    } else {
        g_ai_capture_count++;
    }
    g_ai_capture_seq++;
    AiCaptureEntry* ent = &g_ai_capture_ring[slot];
    ent->seq = g_ai_capture_seq;
    ent->kind = k;
    ent->len = (uint16_t)utf_len;
    for (size_t i = 0; i < utf_len; i++) {
        unsigned char ch = (unsigned char)utf8[i];
        ent->text[i] = (ch == 0x1eu || ch == 0x00u) ? ' ' : (char)ch;
    }
    pthread_mutex_unlock(&g_ai_capture_lock);
}

int eushully_ai_translate_sync(const char* utf8, int len, int cache_only, char* out_buf, int out_cap) {
    if (out_buf && out_cap > 0) {
        out_buf[0] = '\0';
    }
    if (!utf8 || len <= 0 || !out_buf || out_cap <= 1) {
        return 0;
    }
    if (!__atomic_load_n(&g_ai_inject_enabled, __ATOMIC_ACQUIRE) || eushully_sdl_is_stopping()) {
        return 0;
    }

    JavaVM* jvm = g_jvm;
    jclass cls = NULL;
    jmethodID begin_mid = NULL;
    jmethodID poll_mid = NULL;
    jmethodID sync_mid = NULL;
    pthread_mutex_lock(&g_ai_jni_lock);
    cls = g_ai_bridge_cls;
    begin_mid = g_ai_begin_mid;
    poll_mid = g_ai_poll_mid;
    sync_mid = g_ai_translate_mid;
    pthread_mutex_unlock(&g_ai_jni_lock);
    if (!jvm || !cls || (!begin_mid && !sync_mid)) {
        return 0;
    }

    JNIEnv* env = NULL;
    int did_attach = 0;
    jint env_rc = (*jvm)->GetEnv(jvm, (void**)&env, JNI_VERSION_1_6);
    if (env_rc == JNI_EDETACHED) {
        if ((*jvm)->AttachCurrentThread(jvm, &env, NULL) != JNI_OK || !env) {
            return 0;
        }
        did_attach = 1;
    } else if (env_rc != JNI_OK || !env) {
        return 0;
    }

    int written = 0;
    jbyteArray in_arr = (*env)->NewByteArray(env, (jsize)len);
    if (jni_clear_if_exception(env) || !in_arr) {
        if (in_arr) (*env)->DeleteLocalRef(env, in_arr);
        if (did_attach) (*jvm)->DetachCurrentThread(jvm);
        return 0;
    }
    (*env)->SetByteArrayRegion(env, in_arr, 0, (jsize)len, (const jbyte*)utf8);
    if (!jni_clear_if_exception(env)) {
        jboolean j_cache_only = cache_only ? JNI_TRUE : JNI_FALSE;
        if (begin_mid && poll_mid) {
            jbyteArray out_arr = (jbyteArray)(*env)->CallStaticObjectMethod(
                env, cls, begin_mid, in_arr, j_cache_only);
            int pending = 0;
            if (jni_clear_if_exception(env)) {
                if (out_arr) {
                    (*env)->DeleteLocalRef(env, out_arr);
                    out_arr = NULL;
                }
            } else if (out_arr) {
                jsize alen = (*env)->GetArrayLength(env, out_arr);
                if (!jni_clear_if_exception(env)) {
                    if (alen > 0) {
                        written = ai_copy_jbytearray_to_utf8(env, out_arr, out_buf, out_cap);
                    } else {
                        pending = 1;
                    }
                }
                (*env)->DeleteLocalRef(env, out_arr);
            }

            if (pending && !cache_only) {
                uint64_t start_ms = ai_monotonic_ms();
                while (__atomic_load_n(&g_ai_inject_enabled, __ATOMIC_ACQUIRE) &&
                       !eushully_sdl_is_stopping() &&
                       eushully_sdl_is_session_active()) {
                    uint64_t elapsed = ai_monotonic_ms() - start_ms;
                    if (elapsed >= 65000ULL) {
                        break;
                    }
                    ai_sleep_ms(6);
                    if (!__atomic_load_n(&g_ai_inject_enabled, __ATOMIC_ACQUIRE) ||
                        eushully_sdl_is_stopping() ||
                        !eushully_sdl_is_session_active()) {
                        break;
                    }
                    jbyteArray poll_arr = (jbyteArray)(*env)->CallStaticObjectMethod(
                        env, cls, poll_mid, in_arr);
                    int still_running = 0;
                    if (jni_clear_if_exception(env)) {
                        if (poll_arr) {
                            (*env)->DeleteLocalRef(env, poll_arr);
                            poll_arr = NULL;
                        }
                    } else if (poll_arr) {
                        jsize plen = (*env)->GetArrayLength(env, poll_arr);
                        if (!jni_clear_if_exception(env)) {
                            if (plen > 0) {
                                written = ai_copy_jbytearray_to_utf8(env, poll_arr, out_buf, out_cap);
                            } else {
                                still_running = 1;
                            }
                        }
                        (*env)->DeleteLocalRef(env, poll_arr);
                    }
                    if (written > 0 || !still_running) {
                        break;
                    }
                }
            }
        } else if (sync_mid) {
            jbyteArray out_arr = (jbyteArray)(*env)->CallStaticObjectMethod(
                env, cls, sync_mid, in_arr, j_cache_only);
            if (!jni_clear_if_exception(env) && out_arr) {
                written = ai_copy_jbytearray_to_utf8(env, out_arr, out_buf, out_cap);
            }
            if (out_arr) {
                (*env)->DeleteLocalRef(env, out_arr);
            }
        }
    }

    (*env)->DeleteLocalRef(env, in_arr);
    if (did_attach) {
        (*jvm)->DetachCurrentThread(jvm);
    }
    return written;
}

void eushully_ai_prefetch_batch(const char* payload_utf8, int len, int blocking) {
    if (!payload_utf8 || len <= 0) return;
    if (!__atomic_load_n(&g_ai_inject_enabled, __ATOMIC_ACQUIRE) || eushully_sdl_is_stopping()) {
        return;
    }

    JavaVM* jvm = g_jvm;
    jclass cls = NULL;
    jmethodID prefetch_mid = NULL;
    pthread_mutex_lock(&g_ai_jni_lock);
    cls = g_ai_bridge_cls;
    prefetch_mid = g_ai_prefetch_mid;
    pthread_mutex_unlock(&g_ai_jni_lock);
    if (!jvm || !cls || !prefetch_mid) {
        return;
    }

    JNIEnv* env = NULL;
    int did_attach = 0;
    jint env_rc = (*jvm)->GetEnv(jvm, (void**)&env, JNI_VERSION_1_6);
    if (env_rc == JNI_EDETACHED) {
        if ((*jvm)->AttachCurrentThread(jvm, &env, NULL) != JNI_OK || !env) {
            return;
        }
        did_attach = 1;
    } else if (env_rc != JNI_OK || !env) {
        return;
    }

    jbyteArray in_arr = (*env)->NewByteArray(env, (jsize)len);
    if (!jni_clear_if_exception(env) && in_arr) {
        (*env)->SetByteArrayRegion(env, in_arr, 0, (jsize)len, (const jbyte*)payload_utf8);
        if (!jni_clear_if_exception(env)) {
            (*env)->CallStaticVoidMethod(
                env, cls, prefetch_mid, in_arr, blocking ? JNI_TRUE : JNI_FALSE);
            (void)jni_clear_if_exception(env);
        }
    }
    if (in_arr) {
        (*env)->DeleteLocalRef(env, in_arr);
    }
    if (did_attach) {
        (*jvm)->DetachCurrentThread(jvm);
    }
}

JNIEXPORT void JNICALL
Java_io_github_eushullyhub_AiTranslateBridge_nativeSetTextCaptureEnabled(
    JNIEnv* env, jclass cls, jboolean enabled) {
    (void)env;
    (void)cls;
    int val = (enabled == JNI_TRUE) ? 1 : 0;
    __atomic_store_n(&g_ai_capture_enabled, val, __ATOMIC_SEQ_CST);
    if (eushully_sdl_is_session_active()) {
        ome_set_ai_capture_enabled(val);
    }
}

JNIEXPORT void JNICALL
Java_io_github_eushullyhub_AiTranslateBridge_nativeSetInjectEnabled(
    JNIEnv* env, jclass cls, jboolean enabled) {
    pthread_mutex_lock(&g_ai_jni_lock);
    if (!g_jvm) {
        (*env)->GetJavaVM(env, &g_jvm);
    }
    ai_cache_jni_ids_locked(env, cls);
    pthread_mutex_unlock(&g_ai_jni_lock);

    int val = (enabled == JNI_TRUE) ? 1 : 0;
    __atomic_store_n(&g_ai_inject_enabled, val, __ATOMIC_SEQ_CST);
    if (eushully_sdl_is_session_active()) {
        eushully_font_set_prefer_sc(val ? 1 : eushully_sdl_get_initial_prefer_sc());
        ome_set_ai_inject_enabled(val, val ? 1 : 0);
    }
}

JNIEXPORT jbyteArray JNICALL
Java_io_github_eushullyhub_AiTranslateBridge_nativePollCapturedText(
    JNIEnv* env, jclass cls, jlong afterSeq) {
    (void)cls;
    pthread_mutex_lock(&g_ai_capture_lock);
    if (g_ai_capture_count == 0 || g_ai_capture_seq <= (int64_t)afterSeq) {
        pthread_mutex_unlock(&g_ai_capture_lock);
        return NULL;
    }

    char header[32];
    int hlen = snprintf(header, sizeof(header), "%lld\n", (long long)g_ai_capture_seq);
    if (hlen <= 0) {
        pthread_mutex_unlock(&g_ai_capture_lock);
        return NULL;
    }

    size_t total = (size_t)hlen;
    int matched = 0;
    for (int i = 0; i < g_ai_capture_count; i++) {
        int idx = (g_ai_capture_head + i) % AI_CAPTURE_RING_CAP;
        const AiCaptureEntry* ent = &g_ai_capture_ring[idx];
        if (ent->seq > (int64_t)afterSeq && (ent->kind == 'F' || ent->len > 0)) {
            if (matched > 0) total += 1u;
            total += 2u + (size_t)ent->len;
            matched++;
        }
    }
    if (matched == 0) {
        pthread_mutex_unlock(&g_ai_capture_lock);
        return NULL;
    }

    uint8_t* buf = (uint8_t*)malloc(total);
    if (!buf) {
        pthread_mutex_unlock(&g_ai_capture_lock);
        return NULL;
    }
    size_t pos = 0;
    memcpy(buf + pos, header, (size_t)hlen);
    pos += (size_t)hlen;
    int emitted = 0;
    for (int i = 0; i < g_ai_capture_count; i++) {
        int idx = (g_ai_capture_head + i) % AI_CAPTURE_RING_CAP;
        const AiCaptureEntry* ent = &g_ai_capture_ring[idx];
        if (ent->seq > (int64_t)afterSeq && (ent->kind == 'F' || ent->len > 0)) {
            if (emitted > 0) buf[pos++] = 0x1eu;
            buf[pos++] = (uint8_t)ent->kind;
            buf[pos++] = (uint8_t)'\t';
            if (ent->len > 0) {
                memcpy(buf + pos, ent->text, (size_t)ent->len);
                pos += (size_t)ent->len;
            }
            emitted++;
        }
    }
    pthread_mutex_unlock(&g_ai_capture_lock);

    jbyteArray arr = (*env)->NewByteArray(env, (jsize)pos);
    if (jni_clear_if_exception(env) || !arr) {
        if (arr) (*env)->DeleteLocalRef(env, arr);
        free(buf);
        return NULL;
    }
    (*env)->SetByteArrayRegion(env, arr, 0, (jsize)pos, (const jbyte*)buf);
    free(buf);
    if (jni_clear_if_exception(env)) {
        (*env)->DeleteLocalRef(env, arr);
        return NULL;
    }
    return arr;
}
#endif
