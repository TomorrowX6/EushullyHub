#ifdef __ANDROID__
#include <jni.h>
#include <stdint.h>
#include <string.h>
#include "ome_abi.h"

extern void eushully_sdl_request_quit(void);

JNIEXPORT jint JNICALL
Java_io_github_eushullyhub_EushullyBridge_nativeEngineVersion(JNIEnv* env, jclass cls) {
    (void)env; (void)cls;
    return (jint)ome_version();
}

JNIEXPORT jstring JNICALL
Java_io_github_eushullyhub_EushullyBridge_nativeProbeGame(JNIEnv* env, jclass cls, jstring jGameRoot) {
    (void)cls;
    if (!jGameRoot) return NULL;
    const char* root = (*env)->GetStringUTFChars(env, jGameRoot, NULL);
    if (!root) return NULL;
    char buf[2048] = { 0 };
    int rc = ome_probe_game(root, buf, sizeof(buf));
    (*env)->ReleaseStringUTFChars(env, jGameRoot, root);
    if (rc != 0) return NULL;
    return (*env)->NewStringUTF(env, buf);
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
