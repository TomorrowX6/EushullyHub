#ifdef __ANDROID__
#include <jni.h>
#include <stddef.h>
#include <stdint.h>
#include <string.h>
#include "ome_abi.h"

extern void eushully_sdl_request_quit(void);
__attribute__((weak)) extern void eushully_cancel_all_touches(void);

static JavaVM* g_jvm = NULL;
static jclass g_bridge_cls = NULL;
static jmethodID g_show_text_entry_mid = NULL;

static int jni_clear_if_exception(JNIEnv* env) {
    if ((*env)->ExceptionCheck(env)) {
        (*env)->ExceptionClear(env);
        return 1;
    }
    return 0;
}

static jstring new_jstring_from_utf8(JNIEnv* env, const char* s) {
    if (!s || !s[0]) {
        jstring empty = (*env)->NewStringUTF(env, "");
        if (jni_clear_if_exception(env)) {
            if (empty) (*env)->DeleteLocalRef(env, empty);
            return NULL;
        }
        return empty;
    }
    size_t len = strlen(s);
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
#endif
