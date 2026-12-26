#include <jni.h>
#include <stdatomic.h>
#include <stdbool.h>
#include <stdint.h>
#include <stdio.h>
#include <stdlib.h>
#include <string.h>

#include "sync_transport.h"

typedef struct {
    AliceSyncSession *sess;
    atomic_bool cancelled;
} JniSyncHandle;

static bool jni_cancel_cb(void *ctx)
{
    JniSyncHandle *h = (JniSyncHandle *)ctx;
    return h ? atomic_load(&h->cancelled) : false;
}

static void copy_jstring(JNIEnv *env, jstring jstr, char *dst, size_t dst_cap)
{
    if (!dst || dst_cap == 0)
        return;
    dst[0] = '\0';
    if (!jstr)
        return;
    const char *utf = (*env)->GetStringUTFChars(env, jstr, NULL);
    if (!utf)
        return;
    snprintf(dst, dst_cap, "%s", utf);
    (*env)->ReleaseStringUTFChars(env, jstr, utf);
}

static void set_out_string(JNIEnv *env, jobjectArray arr, jsize index, const char *text)
{
    if (!arr || !text)
        return;
    if ((*env)->GetArrayLength(env, arr) <= index)
        return;
    jstring js = (*env)->NewStringUTF(env, text);
    if (js) {
        (*env)->SetObjectArrayElement(env, arr, index, js);
        (*env)->DeleteLocalRef(env, js);
    }
}

static void set_err_code_msg(JNIEnv *env, jobjectArray err_out, AliceSyncResult code, const char *err_msg)
{
    char formatted[ALICE_SYNC_ERR_SIZE + 32];
    snprintf(formatted, sizeof(formatted), "%d:%s", (int)code,
             (err_msg && err_msg[0]) ? err_msg : "Sync operation failed");
    set_out_string(env, err_out, 0, formatted);
}

static void fill_endpoint(JNIEnv *env,
                          jint protocol,
                          jstring server_url,
                          jstring username,
                          jstring password,
                          jstring remote_path,
                          jstring smb_domain,
                          jstring ssh_key,
                          jboolean tls_insecure,
                          jint timeout_ms,
                          AliceSyncEndpoint *ep)
{
    memset(ep, 0, sizeof(*ep));
    ep->protocol = (AliceSyncProtocol)protocol;
    copy_jstring(env, server_url, ep->server_url, sizeof(ep->server_url));
    copy_jstring(env, username, ep->username, sizeof(ep->username));
    copy_jstring(env, password, ep->password, sizeof(ep->password));
    copy_jstring(env, remote_path, ep->remote_path, sizeof(ep->remote_path));
    copy_jstring(env, smb_domain, ep->smb_domain, sizeof(ep->smb_domain));
    copy_jstring(env, ssh_key, ep->ssh_private_key, sizeof(ep->ssh_private_key));
    ep->tls_insecure = (tls_insecure == JNI_TRUE);
    ep->timeout_ms = timeout_ms > 0 ? (int)timeout_ms : ALICE_SYNC_DEFAULT_TIMEOUT_MS;
}

JNIEXPORT jboolean JNICALL
Java_io_github_eushullyhub_NativeSyncClient_nativeIsProtocolSupported(
    JNIEnv *env, jclass clazz, jint protocol)
{
    (void)env;
    (void)clazz;
    return alice_sync_protocol_is_supported((AliceSyncProtocol)protocol) ? JNI_TRUE : JNI_FALSE;
}

JNIEXPORT jstring JNICALL
Java_io_github_eushullyhub_NativeSyncClient_nativeNormalizeUrl(
    JNIEnv *env, jclass clazz, jint protocol, jstring raw_url)
{
    (void)clazz;
    char raw[ALICE_SYNC_URL_SIZE];
    char norm[ALICE_SYNC_URL_SIZE];
    copy_jstring(env, raw_url, raw, sizeof(raw));
    if (!alice_sync_normalize_url((AliceSyncProtocol)protocol, raw, norm, sizeof(norm)))
        return NULL;
    return (*env)->NewStringUTF(env, norm);
}

JNIEXPORT jstring JNICALL
Java_io_github_eushullyhub_NativeSyncClient_nativeTestConnection(
    JNIEnv *env, jclass clazz,
    jint protocol,
    jstring server_url,
    jstring username,
    jstring password,
    jstring remote_path,
    jstring smb_domain,
    jstring ssh_key,
    jboolean tls_insecure,
    jint timeout_ms)
{
    (void)clazz;
    AliceSyncEndpoint ep;
    fill_endpoint(env, protocol, server_url, username, password, remote_path,
                  smb_domain, ssh_key, tls_insecure, timeout_ms, &ep);
    char err[ALICE_SYNC_ERR_SIZE] = {0};
    AliceSyncResult rc = alice_sync_test(&ep, NULL, NULL, err, sizeof(err));
    if (rc == ALICE_SYNC_OK)
        return NULL;
    char formatted[ALICE_SYNC_ERR_SIZE + 32];
    snprintf(formatted, sizeof(formatted), "%d:%s", (int)rc, err[0] ? err : "Connection failed");
    return (*env)->NewStringUTF(env, formatted);
}

JNIEXPORT jlong JNICALL
Java_io_github_eushullyhub_NativeSyncClient_nativeOpenSession(
    JNIEnv *env, jclass clazz,
    jint protocol,
    jstring server_url,
    jstring username,
    jstring password,
    jstring remote_path,
    jstring smb_domain,
    jstring ssh_key,
    jboolean tls_insecure,
    jint timeout_ms,
    jobjectArray err_out)
{
    (void)clazz;
    JniSyncHandle *h = (JniSyncHandle *)calloc(1, sizeof(*h));
    if (!h) {
        set_err_code_msg(env, err_out, ALICE_SYNC_ERR_IO, "Out of memory");
        return 0;
    }
    atomic_init(&h->cancelled, false);

    AliceSyncEndpoint ep;
    fill_endpoint(env, protocol, server_url, username, password, remote_path,
                  smb_domain, ssh_key, tls_insecure, timeout_ms, &ep);
    char err[ALICE_SYNC_ERR_SIZE] = {0};
    h->sess = alice_sync_session_open(&ep, jni_cancel_cb, h, err, sizeof(err));
    if (!h->sess) {
        /* Heuristic code detection for auth failures from session_open error message */
        AliceSyncResult code = ALICE_SYNC_ERR_IO;
        if (strstr(err, "auth") || strstr(err, "Auth") || strstr(err, "530") || strstr(err, "password"))
            code = ALICE_SYNC_ERR_AUTH;
        set_err_code_msg(env, err_out, code, err[0] ? err : "Failed to connect to sync server");
        free(h);
        return 0;
    }
    return (jlong)(uintptr_t)h;
}

JNIEXPORT void JNICALL
Java_io_github_eushullyhub_NativeSyncClient_nativeCancelSession(
    JNIEnv *env, jclass clazz, jlong handle)
{
    (void)env;
    (void)clazz;
    JniSyncHandle *h = (JniSyncHandle *)(uintptr_t)handle;
    if (h)
        atomic_store(&h->cancelled, true);
}

JNIEXPORT void JNICALL
Java_io_github_eushullyhub_NativeSyncClient_nativeCloseSession(
    JNIEnv *env, jclass clazz, jlong handle)
{
    (void)env;
    (void)clazz;
    JniSyncHandle *h = (JniSyncHandle *)(uintptr_t)handle;
    if (!h)
        return;
    if (h->sess) {
        alice_sync_session_close(h->sess);
        h->sess = NULL;
    }
    free(h);
}

JNIEXPORT jstring JNICALL
Java_io_github_eushullyhub_NativeSyncClient_nativeEnsureDir(
    JNIEnv *env, jclass clazz, jlong handle, jstring rel_dir)
{
    (void)clazz;
    JniSyncHandle *h = (JniSyncHandle *)(uintptr_t)handle;
    if (!h || !h->sess)
        return (*env)->NewStringUTF(env, "-1:Session closed");
    char dir[ALICE_SYNC_REL_SIZE];
    copy_jstring(env, rel_dir, dir, sizeof(dir));
    char err[ALICE_SYNC_ERR_SIZE] = {0};
    AliceSyncResult rc = alice_sync_ensure_dir(h->sess, dir, jni_cancel_cb, h, err, sizeof(err));
    if (rc == ALICE_SYNC_OK)
        return NULL;
    char formatted[ALICE_SYNC_ERR_SIZE + 32];
    snprintf(formatted, sizeof(formatted), "%d:%s", (int)rc, err[0] ? err : "Failed to create remote directory");
    return (*env)->NewStringUTF(env, formatted);
}

JNIEXPORT jobjectArray JNICALL
Java_io_github_eushullyhub_NativeSyncClient_nativeListDir(
    JNIEnv *env, jclass clazz, jlong handle, jstring rel_dir, jstring parent_rel, jobjectArray err_out)
{
    (void)clazz;
    JniSyncHandle *h = (JniSyncHandle *)(uintptr_t)handle;
    if (!h || !h->sess) {
        set_err_code_msg(env, err_out, ALICE_SYNC_ERR_INVALID, "Session closed");
        return NULL;
    }
    char dir[ALICE_SYNC_REL_SIZE];
    char parent[ALICE_SYNC_REL_SIZE];
    copy_jstring(env, rel_dir, dir, sizeof(dir));
    copy_jstring(env, parent_rel, parent, sizeof(parent));

    AliceSyncEntryList list;
    memset(&list, 0, sizeof(list));
    char err[ALICE_SYNC_ERR_SIZE] = {0};
    AliceSyncResult rc = alice_sync_list_dir(h->sess, dir, parent, &list, jni_cancel_cb, h, err, sizeof(err));
    if (rc == ALICE_SYNC_ERR_NOT_FOUND) {
        alice_sync_entry_list_free(&list);
        return NULL;
    }
    if (rc != ALICE_SYNC_OK) {
        alice_sync_entry_list_free(&list);
        set_err_code_msg(env, err_out, rc, err);
        return NULL;
    }

    jclass str_cls = (*env)->FindClass(env, "java/lang/String");
    if (!str_cls) {
        alice_sync_entry_list_free(&list);
        set_err_code_msg(env, err_out, ALICE_SYNC_ERR_IO, "String class lookup failed");
        return NULL;
    }

    jsize total = (jsize)(list.count * 6);
    jobjectArray arr = (*env)->NewObjectArray(env, total, str_cls, NULL);
    (*env)->DeleteLocalRef(env, str_cls);
    if (!arr) {
        alice_sync_entry_list_free(&list);
        set_err_code_msg(env, err_out, ALICE_SYNC_ERR_IO, "Failed to allocate directory listing");
        return NULL;
    }

    char num_buf[64];
    for (size_t i = 0; i < list.count; ++i) {
        const AliceSyncEntry *e = &list.items[i];
        jsize base = (jsize)(i * 6);
        set_out_string(env, arr, base + 0, e->name);
        set_out_string(env, arr, base + 1, e->rel_path);
        set_out_string(env, arr, base + 2, e->is_dir ? "1" : "0");
        snprintf(num_buf, sizeof(num_buf), "%lld", (long long)e->size);
        set_out_string(env, arr, base + 3, num_buf);
        set_out_string(env, arr, base + 4, e->meta_tag);
        if (e->mtime_sec > 0)
            snprintf(num_buf, sizeof(num_buf), "%lld", (long long)e->mtime_sec);
        else
            num_buf[0] = '\0';
        set_out_string(env, arr, base + 5, num_buf);
    }

    alice_sync_entry_list_free(&list);
    return arr;
}

JNIEXPORT jbyteArray JNICALL
Java_io_github_eushullyhub_NativeSyncClient_nativeDownload(
    JNIEnv *env, jclass clazz, jlong handle, jstring rel_path, jobjectArray err_out)
{
    (void)clazz;
    JniSyncHandle *h = (JniSyncHandle *)(uintptr_t)handle;
    if (!h || !h->sess) {
        set_err_code_msg(env, err_out, ALICE_SYNC_ERR_INVALID, "Session closed");
        return NULL;
    }
    char path[ALICE_SYNC_REL_SIZE];
    copy_jstring(env, rel_path, path, sizeof(path));

    unsigned char *data = NULL;
    size_t len = 0;
    char err[ALICE_SYNC_ERR_SIZE] = {0};
    AliceSyncResult rc = alice_sync_download(h->sess, path, ALICE_SYNC_MAX_FILE_BYTES,
                                             &data, &len, jni_cancel_cb, h, err, sizeof(err));
    if (rc != ALICE_SYNC_OK) {
        alice_sync_free(data);
        set_err_code_msg(env, err_out, rc, err);
        return NULL;
    }
    jbyteArray out = (*env)->NewByteArray(env, (jsize)len);
    if (!out) {
        alice_sync_free(data);
        set_err_code_msg(env, err_out, ALICE_SYNC_ERR_IO, "Out of memory allocating download buffer");
        return NULL;
    }
    if (len > 0 && data)
        (*env)->SetByteArrayRegion(env, out, 0, (jsize)len, (const jbyte *)data);
    alice_sync_free(data);
    return out;
}

JNIEXPORT jint JNICALL
Java_io_github_eushullyhub_NativeSyncClient_nativeUpload(
    JNIEnv *env, jclass clazz,
    jlong handle,
    jstring rel_path,
    jbyteArray data,
    jstring expected_meta_tag,
    jboolean create_only,
    jobjectArray out_meta,
    jobjectArray err_out)
{
    (void)clazz;
    JniSyncHandle *h = (JniSyncHandle *)(uintptr_t)handle;
    if (!h || !h->sess) {
        set_err_code_msg(env, err_out, ALICE_SYNC_ERR_INVALID, "Session closed");
        return (jint)ALICE_SYNC_ERR_INVALID;
    }
    char path[ALICE_SYNC_REL_SIZE];
    char expected[ALICE_SYNC_META_SIZE];
    copy_jstring(env, rel_path, path, sizeof(path));
    copy_jstring(env, expected_meta_tag, expected, sizeof(expected));

    jsize len = data ? (*env)->GetArrayLength(env, data) : 0;
    jbyte *bytes = (data && len > 0) ? (*env)->GetByteArrayElements(env, data, NULL) : NULL;
    if (data && len > 0 && !bytes) {
        set_err_code_msg(env, err_out, ALICE_SYNC_ERR_IO, "Failed to read upload buffer");
        return (jint)ALICE_SYNC_ERR_IO;
    }

    AliceSyncEntry entry;
    memset(&entry, 0, sizeof(entry));
    char err[ALICE_SYNC_ERR_SIZE] = {0};
    AliceSyncResult rc = alice_sync_upload(
        h->sess,
        path,
        (const unsigned char *)bytes,
        (size_t)len,
        expected[0] ? expected : NULL,
        create_only == JNI_TRUE,
        &entry,
        jni_cancel_cb,
        h,
        err,
        sizeof(err));

    if (bytes)
        (*env)->ReleaseByteArrayElements(env, data, bytes, JNI_ABORT);

    if (rc != ALICE_SYNC_OK) {
        set_err_code_msg(env, err_out, rc, err);
        return (jint)rc;
    }

    if (out_meta) {
        set_out_string(env, out_meta, 0, entry.meta_tag);
        char mtime_buf[32] = {0};
        if (entry.mtime_sec > 0)
            snprintf(mtime_buf, sizeof(mtime_buf), "%lld", (long long)entry.mtime_sec);
        set_out_string(env, out_meta, 1, mtime_buf);
    }
    return (jint)ALICE_SYNC_OK;
}

JNIEXPORT jstring JNICALL
Java_io_github_eushullyhub_NativeSyncClient_nativeDelete(
    JNIEnv *env, jclass clazz, jlong handle, jstring rel_path)
{
    (void)clazz;
    JniSyncHandle *h = (JniSyncHandle *)(uintptr_t)handle;
    if (!h || !h->sess)
        return (*env)->NewStringUTF(env, "-1:Session closed");
    char path[ALICE_SYNC_REL_SIZE];
    copy_jstring(env, rel_path, path, sizeof(path));
    char err[ALICE_SYNC_ERR_SIZE] = {0};
    AliceSyncResult rc = alice_sync_delete(h->sess, path, jni_cancel_cb, h, err, sizeof(err));
    if (rc == ALICE_SYNC_OK)
        return NULL;
    char formatted[ALICE_SYNC_ERR_SIZE + 32];
    snprintf(formatted, sizeof(formatted), "%d:%s", (int)rc, err[0] ? err : "Failed to delete remote file");
    return (*env)->NewStringUTF(env, formatted);
}
