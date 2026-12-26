#include "sync_internal.h"

#ifdef ALICEHUB_SYNC_HAS_SFTP

#include <errno.h>
#include <stdatomic.h>
#include <stdio.h>
#include <stdlib.h>
#include <string.h>

#include <libssh2.h>
#include <libssh2_sftp.h>

typedef struct {
    alice_socket_t sock;
    LIBSSH2_SESSION *session;
    LIBSSH2_SFTP *sftp;
    char base_dir[ALICE_SYNC_PATH_SIZE];
    char password[ALICE_SYNC_PASS_SIZE];
} SftpImpl;

static atomic_int g_ssh2_init_state = 0;

static bool ensure_ssh2_init(void)
{
    int state = atomic_load(&g_ssh2_init_state);
    if (state == 2)
        return true;
    int expected = 0;
    if (atomic_compare_exchange_strong(&g_ssh2_init_state, &expected, 1)) {
        int rc = libssh2_init(0);
        atomic_store(&g_ssh2_init_state, rc == 0 ? 2 : 0);
        return rc == 0;
    }
    while ((state = atomic_load(&g_ssh2_init_state)) == 1) {
        /* Spin briefly until concurrent init completes */
    }
    return state == 2;
}

static void kbd_interactive_cb(const char *name, int name_len,
                               const char *instruction, int instruction_len,
                               int num_prompts,
                               const LIBSSH2_USERAUTH_KBDINT_PROMPT *prompts,
                               LIBSSH2_USERAUTH_KBDINT_RESPONSE *responses,
                               void **abstract)
{
    (void)name;
    (void)name_len;
    (void)instruction;
    (void)instruction_len;
    (void)prompts;
    const SftpImpl *impl = (abstract && *abstract) ? (const SftpImpl *)*abstract : NULL;
    const char *pw = impl ? impl->password : "";
    size_t pw_len = strlen(pw);
    for (int i = 0; i < num_prompts; ++i) {
        char *copy = malloc(pw_len + 1);
        if (copy) {
            memcpy(copy, pw, pw_len + 1);
            responses[i].text = copy;
            responses[i].length = (unsigned int)pw_len;
        }
    }
}

static AliceSyncResult sftp_map_err(SftpImpl *impl, const char *op, char *err, size_t err_cap)
{
    unsigned long fx = impl->sftp ? libssh2_sftp_last_error(impl->sftp) : 0;
    if (fx == LIBSSH2_FX_NO_SUCH_FILE) {
        alice_sync_set_err(err, err_cap, "SFTP %s: not found", op);
        return ALICE_SYNC_ERR_NOT_FOUND;
    }
    if (fx == LIBSSH2_FX_PERMISSION_DENIED) {
        alice_sync_set_err(err, err_cap, "SFTP %s: permission denied", op);
        return ALICE_SYNC_ERR_AUTH;
    }
    char *msg = NULL;
    int mlen = 0;
    if (impl->session)
        libssh2_session_last_error(impl->session, &msg, &mlen, 0);
    if (msg && *msg) {
        alice_sync_set_err(err, err_cap, "SFTP %s failed: %s (fx=%lu)", op, msg, fx);
    } else {
        alice_sync_set_err(err, err_cap, "SFTP %s failed (fx=%lu)", op, fx);
    }
    return ALICE_SYNC_ERR_IO;
}

static bool sftp_build_path(const SftpImpl *impl, const char *rel, char *out, size_t cap)
{
    return alice_sync_join_rel(impl->base_dir, rel, true, out, cap);
}

static void sftp_close(AliceSyncSession *sess)
{
    SftpImpl *impl = (SftpImpl *)sess->impl;
    if (!impl)
        return;
    if (impl->sftp)
        libssh2_sftp_shutdown(impl->sftp);
    if (impl->session) {
        libssh2_session_disconnect(impl->session, "Normal Shutdown");
        libssh2_session_free(impl->session);
    }
    if (impl->sock != ALICE_INVALID_SOCKET)
        alice_sync_socket_close(impl->sock);
    memset(impl->password, 0, sizeof(impl->password));
    free(impl);
    sess->impl = NULL;
}

static AliceSyncResult sftp_list_dir(AliceSyncSession *sess,
                                     const char *rel_dir,
                                     const char *parent_rel,
                                     AliceSyncEntryList *out,
                                     AliceSyncCancelFn cancel_fn,
                                     void *cancel_ctx,
                                     char *err,
                                     size_t err_cap)
{
    SftpImpl *impl = (SftpImpl *)sess->impl;
    char path[ALICE_SYNC_REL_SIZE + ALICE_SYNC_PATH_SIZE];
    if (!sftp_build_path(impl, rel_dir, path, sizeof(path))) {
        alice_sync_set_err(err, err_cap, "SFTP path too long");
        return ALICE_SYNC_ERR_INVALID;
    }

    LIBSSH2_SFTP_HANDLE *dir = libssh2_sftp_opendir(impl->sftp, path);
    if (!dir)
        return sftp_map_err(impl, "opendir", err, err_cap);

    char name[ALICE_SYNC_NAME_SIZE];
    LIBSSH2_SFTP_ATTRIBUTES attrs;
    for (;;) {
        if (alice_sync_is_cancelled(cancel_fn, cancel_ctx)) {
            libssh2_sftp_closedir(dir);
            alice_sync_entry_list_free(out);
            alice_sync_set_err(err, err_cap, "Sync cancelled");
            return ALICE_SYNC_ERR_CANCELLED;
        }
        memset(&attrs, 0, sizeof(attrs));
        int rc = libssh2_sftp_readdir_ex(dir, name, sizeof(name) - 1, NULL, 0, &attrs);
        if (rc == 0)
            break;
        if (rc < 0) {
            AliceSyncResult err_rc = sftp_map_err(impl, "readdir", err, err_cap);
            libssh2_sftp_closedir(dir);
            alice_sync_entry_list_free(out);
            return err_rc;
        }
        name[rc] = '\0';
        if (!alice_sync_is_safe_segment(name))
            continue;

        bool is_dir = false;
        bool is_reg = true;
        if (attrs.flags & LIBSSH2_SFTP_ATTR_PERMISSIONS) {
            unsigned long ftype = attrs.permissions & LIBSSH2_SFTP_S_IFMT;
            if (ftype == LIBSSH2_SFTP_S_IFLNK)
                continue;
            is_dir = (ftype == LIBSSH2_SFTP_S_IFDIR);
            is_reg = (ftype == LIBSSH2_SFTP_S_IFREG || ftype == 0);
        }
        if (!is_dir && !is_reg)
            continue;

        AliceSyncEntry item;
        memset(&item, 0, sizeof(item));
        snprintf(item.name, sizeof(item.name), "%s", name);
        int n = (parent_rel && *parent_rel)
            ? snprintf(item.rel_path, sizeof(item.rel_path), "%s/%s", parent_rel, name)
            : snprintf(item.rel_path, sizeof(item.rel_path), "%s", name);
        if (n < 0 || (size_t)n >= sizeof(item.rel_path))
            continue;
        item.is_dir = is_dir;
        item.size = (!is_dir && (attrs.flags & LIBSSH2_SFTP_ATTR_SIZE)) ? (int64_t)attrs.filesize : -1;
        item.mtime_sec = (attrs.flags & LIBSSH2_SFTP_ATTR_ACMODTIME) ? (int64_t)attrs.mtime : 0;
        if (!is_dir)
            alice_sync_format_meta_tag(item.mtime_sec, item.size, item.meta_tag);
        if (!alice_sync_entry_list_push(out, &item)) {
            libssh2_sftp_closedir(dir);
            alice_sync_entry_list_free(out);
            alice_sync_set_err(err, err_cap, "Out of memory");
            return ALICE_SYNC_ERR_IO;
        }
    }
    libssh2_sftp_closedir(dir);
    return ALICE_SYNC_OK;
}

static AliceSyncResult sftp_stat_file(AliceSyncSession *sess,
                                      const char *rel_path,
                                      AliceSyncEntry *out,
                                      AliceSyncCancelFn cancel_fn,
                                      void *cancel_ctx,
                                      char *err,
                                      size_t err_cap)
{
    (void)cancel_fn;
    (void)cancel_ctx;
    SftpImpl *impl = (SftpImpl *)sess->impl;
    char path[ALICE_SYNC_REL_SIZE + ALICE_SYNC_PATH_SIZE];
    if (!sftp_build_path(impl, rel_path, path, sizeof(path))) {
        alice_sync_set_err(err, err_cap, "SFTP path too long");
        return ALICE_SYNC_ERR_INVALID;
    }

    LIBSSH2_SFTP_ATTRIBUTES attrs;
    memset(&attrs, 0, sizeof(attrs));
    if (libssh2_sftp_stat(impl->sftp, path, &attrs) != 0)
        return sftp_map_err(impl, "stat", err, err_cap);

    const char *slash = strrchr(rel_path, '/');
    const char *leaf = slash ? slash + 1 : rel_path;
    snprintf(out->name, sizeof(out->name), "%s", leaf);
    snprintf(out->rel_path, sizeof(out->rel_path), "%s", rel_path);
    out->is_dir = ((attrs.flags & LIBSSH2_SFTP_ATTR_PERMISSIONS) &&
                   (attrs.permissions & LIBSSH2_SFTP_S_IFMT) == LIBSSH2_SFTP_S_IFDIR);
    out->size = (!out->is_dir && (attrs.flags & LIBSSH2_SFTP_ATTR_SIZE)) ? (int64_t)attrs.filesize : -1;
    out->mtime_sec = (attrs.flags & LIBSSH2_SFTP_ATTR_ACMODTIME) ? (int64_t)attrs.mtime : 0;
    if (!out->is_dir)
        alice_sync_format_meta_tag(out->mtime_sec, out->size, out->meta_tag);
    return ALICE_SYNC_OK;
}

static AliceSyncResult sftp_mkdir_one(AliceSyncSession *sess,
                                      const char *rel_dir,
                                      AliceSyncCancelFn cancel_fn,
                                      void *cancel_ctx,
                                      char *err,
                                      size_t err_cap)
{
    (void)cancel_fn;
    (void)cancel_ctx;
    SftpImpl *impl = (SftpImpl *)sess->impl;
    char path[ALICE_SYNC_REL_SIZE + ALICE_SYNC_PATH_SIZE];
    if (!sftp_build_path(impl, rel_dir, path, sizeof(path))) {
        alice_sync_set_err(err, err_cap, "SFTP path too long");
        return ALICE_SYNC_ERR_INVALID;
    }

    int rc = libssh2_sftp_mkdir(impl->sftp, path, 0755);
    if (rc == 0)
        return ALICE_SYNC_OK;

    LIBSSH2_SFTP_ATTRIBUTES attrs;
    memset(&attrs, 0, sizeof(attrs));
    if (libssh2_sftp_stat(impl->sftp, path, &attrs) == 0 &&
        (attrs.flags & LIBSSH2_SFTP_ATTR_PERMISSIONS) &&
        (attrs.permissions & LIBSSH2_SFTP_S_IFMT) == LIBSSH2_SFTP_S_IFDIR)
        return ALICE_SYNC_OK;

    return sftp_map_err(impl, "mkdir", err, err_cap);
}

static AliceSyncResult sftp_download(AliceSyncSession *sess,
                                     const char *rel_path,
                                     size_t max_bytes,
                                     unsigned char **out_data,
                                     size_t *out_len,
                                     AliceSyncCancelFn cancel_fn,
                                     void *cancel_ctx,
                                     char *err,
                                     size_t err_cap)
{
    SftpImpl *impl = (SftpImpl *)sess->impl;
    char path[ALICE_SYNC_REL_SIZE + ALICE_SYNC_PATH_SIZE];
    if (!sftp_build_path(impl, rel_path, path, sizeof(path))) {
        alice_sync_set_err(err, err_cap, "SFTP path too long");
        return ALICE_SYNC_ERR_INVALID;
    }

    LIBSSH2_SFTP_HANDLE *fh = libssh2_sftp_open(impl->sftp, path, LIBSSH2_FXF_READ, 0);
    if (!fh)
        return sftp_map_err(impl, "open", err, err_cap);

    LIBSSH2_SFTP_ATTRIBUTES attrs;
    memset(&attrs, 0, sizeof(attrs));
    size_t cap = 4096;
    if (libssh2_sftp_fstat(fh, &attrs) == 0 && (attrs.flags & LIBSSH2_SFTP_ATTR_SIZE)) {
        if (attrs.filesize > max_bytes) {
            libssh2_sftp_close(fh);
            alice_sync_set_err(err, err_cap, "Remote file exceeds size limit");
            return ALICE_SYNC_ERR_TOO_LARGE;
        }
        cap = attrs.filesize > 0 ? (size_t)attrs.filesize : 1;
    }

    unsigned char *buf = malloc(cap + 1);
    if (!buf) {
        libssh2_sftp_close(fh);
        alice_sync_set_err(err, err_cap, "Out of memory");
        return ALICE_SYNC_ERR_IO;
    }

    size_t total = 0;
    for (;;) {
        if (alice_sync_is_cancelled(cancel_fn, cancel_ctx)) {
            free(buf);
            libssh2_sftp_close(fh);
            alice_sync_set_err(err, err_cap, "Sync cancelled");
            return ALICE_SYNC_ERR_CANCELLED;
        }
        if (total == cap) {
            if (total >= max_bytes) {
                char probe = 0;
                ssize_t pr = libssh2_sftp_read(fh, &probe, 1);
                if (pr > 0) {
                    free(buf);
                    libssh2_sftp_close(fh);
                    alice_sync_set_err(err, err_cap, "Remote file exceeds size limit");
                    return ALICE_SYNC_ERR_TOO_LARGE;
                }
                if (pr < 0) {
                    AliceSyncResult rc = sftp_map_err(impl, "read", err, err_cap);
                    free(buf);
                    libssh2_sftp_close(fh);
                    return rc;
                }
                break;
            }
            size_t next_cap = cap * 2;
            if (next_cap > max_bytes) next_cap = max_bytes;
            unsigned char *nb = realloc(buf, next_cap + 1);
            if (!nb) {
                free(buf);
                libssh2_sftp_close(fh);
                alice_sync_set_err(err, err_cap, "Out of memory");
                return ALICE_SYNC_ERR_IO;
            }
            buf = nb;
            cap = next_cap;
        }
        size_t want = cap - total;
        if (want > 65536) want = 65536;
        ssize_t n = libssh2_sftp_read(fh, (char *)(buf + total), want);
        if (n < 0) {
            AliceSyncResult rc = sftp_map_err(impl, "read", err, err_cap);
            free(buf);
            libssh2_sftp_close(fh);
            return rc;
        }
        if (n == 0)
            break;
        total += (size_t)n;
    }

    libssh2_sftp_close(fh);
    buf[total] = '\0';
    *out_data = buf;
    *out_len = total;
    return ALICE_SYNC_OK;
}

static AliceSyncResult sftp_write_raw(AliceSyncSession *sess,
                                      const char *rel_path,
                                      const unsigned char *data,
                                      size_t len,
                                      AliceSyncCancelFn cancel_fn,
                                      void *cancel_ctx,
                                      char *err,
                                      size_t err_cap)
{
    SftpImpl *impl = (SftpImpl *)sess->impl;
    char path[ALICE_SYNC_REL_SIZE + ALICE_SYNC_PATH_SIZE];
    if (!sftp_build_path(impl, rel_path, path, sizeof(path))) {
        alice_sync_set_err(err, err_cap, "SFTP path too long");
        return ALICE_SYNC_ERR_INVALID;
    }

    LIBSSH2_SFTP_HANDLE *fh = libssh2_sftp_open(
        impl->sftp, path,
        LIBSSH2_FXF_WRITE | LIBSSH2_FXF_CREAT | LIBSSH2_FXF_TRUNC,
        0644);
    if (!fh)
        return sftp_map_err(impl, "create", err, err_cap);

    size_t off = 0;
    while (off < len) {
        if (alice_sync_is_cancelled(cancel_fn, cancel_ctx)) {
            libssh2_sftp_close(fh);
            alice_sync_set_err(err, err_cap, "Sync cancelled");
            return ALICE_SYNC_ERR_CANCELLED;
        }
        size_t want = len - off;
        if (want > 32768) want = 32768;
        ssize_t n = libssh2_sftp_write(fh, (const char *)(data + off), want);
        if (n < 0) {
            AliceSyncResult rc = sftp_map_err(impl, "write", err, err_cap);
            libssh2_sftp_close(fh);
            return rc;
        }
        if (n == 0) {
            libssh2_sftp_close(fh);
            alice_sync_set_err(err, err_cap, "SFTP write stalled");
            return ALICE_SYNC_ERR_IO;
        }
        off += (size_t)n;
    }

    if (libssh2_sftp_close(fh) != 0)
        return sftp_map_err(impl, "close", err, err_cap);
    return ALICE_SYNC_OK;
}

static AliceSyncResult sftp_rename_file(AliceSyncSession *sess,
                                        const char *old_rel,
                                        const char *new_rel,
                                        AliceSyncCancelFn cancel_fn,
                                        void *cancel_ctx,
                                        char *err,
                                        size_t err_cap)
{
    (void)cancel_fn;
    (void)cancel_ctx;
    SftpImpl *impl = (SftpImpl *)sess->impl;
    char oldp[ALICE_SYNC_REL_SIZE + ALICE_SYNC_PATH_SIZE];
    char newp[ALICE_SYNC_REL_SIZE + ALICE_SYNC_PATH_SIZE];
    if (!sftp_build_path(impl, old_rel, oldp, sizeof(oldp)) ||
        !sftp_build_path(impl, new_rel, newp, sizeof(newp))) {
        alice_sync_set_err(err, err_cap, "SFTP path too long");
        return ALICE_SYNC_ERR_INVALID;
    }

    int rc = libssh2_sftp_rename_ex(
        impl->sftp,
        oldp, (unsigned int)strlen(oldp),
        newp, (unsigned int)strlen(newp),
        LIBSSH2_SFTP_RENAME_OVERWRITE | LIBSSH2_SFTP_RENAME_ATOMIC | LIBSSH2_SFTP_RENAME_NATIVE);
    if (rc != 0) {
        /* SFTP v3 (including OpenSSH sftp-server) fails rename if destination exists. */
        (void)libssh2_sftp_unlink(impl->sftp, newp);
        rc = libssh2_sftp_rename_ex(
            impl->sftp,
            oldp, (unsigned int)strlen(oldp),
            newp, (unsigned int)strlen(newp),
            LIBSSH2_SFTP_RENAME_OVERWRITE | LIBSSH2_SFTP_RENAME_ATOMIC | LIBSSH2_SFTP_RENAME_NATIVE);
    }
    if (rc != 0)
        return sftp_map_err(impl, "rename", err, err_cap);
    return ALICE_SYNC_OK;
}

static AliceSyncResult sftp_delete_file(AliceSyncSession *sess,
                                        const char *rel_path,
                                        AliceSyncCancelFn cancel_fn,
                                        void *cancel_ctx,
                                        char *err,
                                        size_t err_cap)
{
    (void)cancel_fn;
    (void)cancel_ctx;
    SftpImpl *impl = (SftpImpl *)sess->impl;
    char path[ALICE_SYNC_REL_SIZE + ALICE_SYNC_PATH_SIZE];
    if (!sftp_build_path(impl, rel_path, path, sizeof(path))) {
        alice_sync_set_err(err, err_cap, "SFTP path too long");
        return ALICE_SYNC_ERR_INVALID;
    }
    if (libssh2_sftp_unlink(impl->sftp, path) != 0) {
        if (libssh2_sftp_last_error(impl->sftp) == LIBSSH2_FX_NO_SUCH_FILE)
            return ALICE_SYNC_OK;
        return sftp_map_err(impl, "unlink", err, err_cap);
    }
    return ALICE_SYNC_OK;
}

static const AliceSyncVtable SFTP_VT = {
    .close = sftp_close,
    .list_dir = sftp_list_dir,
    .stat_file = sftp_stat_file,
    .mkdir_one = sftp_mkdir_one,
    .download = sftp_download,
    .write_raw = sftp_write_raw,
    .rename_file = sftp_rename_file,
    .delete_file = sftp_delete_file,
};

AliceSyncResult alice_sync_sftp_open(AliceSyncSession *sess,
                                     AliceSyncCancelFn cancel_fn,
                                     void *cancel_ctx,
                                     char *err,
                                     size_t err_cap)
{
    if (!ensure_ssh2_init()) {
        alice_sync_set_err(err, err_cap, "Failed to initialize libssh2");
        return ALICE_SYNC_ERR_IO;
    }
    if (!sess->endpoint.username[0]) {
        alice_sync_set_err(err, err_cap, "SFTP requires a username");
        return ALICE_SYNC_ERR_AUTH;
    }

    SftpImpl *impl = calloc(1, sizeof(*impl));
    if (!impl) {
        alice_sync_set_err(err, err_cap, "Out of memory");
        return ALICE_SYNC_ERR_IO;
    }
    impl->sock = ALICE_INVALID_SOCKET;
    snprintf(impl->password, sizeof(impl->password), "%s", sess->endpoint.password);

    impl->sock = alice_sync_tcp_connect(sess->parsed.host, sess->parsed.port, sess->timeout_ms,
                                        cancel_fn, cancel_ctx, NULL, 0, err, err_cap);
    if (impl->sock == ALICE_INVALID_SOCKET) {
        memset(impl->password, 0, sizeof(impl->password));
        free(impl);
        return alice_sync_is_cancelled(cancel_fn, cancel_ctx) ? ALICE_SYNC_ERR_CANCELLED : ALICE_SYNC_ERR_IO;
    }

    impl->session = libssh2_session_init_ex(NULL, NULL, NULL, impl);
    if (!impl->session) {
        alice_sync_set_err(err, err_cap, "Failed to create SSH session");
        goto fail;
    }
    libssh2_session_set_blocking(impl->session, 1);
    libssh2_session_set_timeout(impl->session, sess->timeout_ms);

    if (libssh2_session_handshake(impl->session, (libssh2_socket_t)impl->sock) != 0) {
        char *msg = NULL;
        libssh2_session_last_error(impl->session, &msg, NULL, 0);
        alice_sync_set_err(err, err_cap, "SSH handshake failed: %s", (msg && *msg) ? msg : "unknown error");
        goto fail;
    }

    if (alice_sync_is_cancelled(cancel_fn, cancel_ctx)) {
        alice_sync_set_err(err, err_cap, "Sync cancelled");
        goto fail_cancel;
    }

    const char *user = sess->endpoint.username;
    size_t ulen = strlen(user);
    bool authed = false;

    if (sess->endpoint.ssh_private_key[0]) {
        int arc = libssh2_userauth_publickey_frommemory(
            impl->session,
            user, ulen,
            NULL, 0,
            sess->endpoint.ssh_private_key, strlen(sess->endpoint.ssh_private_key),
            sess->endpoint.password[0] ? sess->endpoint.password : NULL);
        if (arc == 0) {
            authed = true;
        } else {
            char *msg = NULL;
            libssh2_session_last_error(impl->session, &msg, NULL, 0);
            alice_sync_set_err(err, err_cap, "SSH key authentication failed: %s", (msg && *msg) ? msg : "invalid key or passphrase");
            goto fail_auth;
        }
    } else {
        const char *methods = libssh2_userauth_list(impl->session, user, (unsigned int)ulen);
        if (!methods && libssh2_userauth_authenticated(impl->session)) {
            authed = true;
        }
        if (!authed && (!methods || strstr(methods, "password") != NULL)) {
            if (libssh2_userauth_password(impl->session, user, impl->password) == 0)
                authed = true;
        }
        if (!authed && methods && strstr(methods, "keyboard-interactive") != NULL) {
            if (libssh2_userauth_keyboard_interactive(impl->session, user, kbd_interactive_cb) == 0)
                authed = true;
        }
        if (!authed) {
            char *msg = NULL;
            libssh2_session_last_error(impl->session, &msg, NULL, 0);
            alice_sync_set_err(err, err_cap, "SFTP authentication failed: %s", (msg && *msg) ? msg : "invalid credentials");
            goto fail_auth;
        }
    }

    impl->sftp = libssh2_sftp_init(impl->session);
    if (!impl->sftp) {
        alice_sync_set_err(err, err_cap, "Failed to start SFTP subsystem on server");
        goto fail;
    }

    if (sess->parsed.root_path[0]) {
        snprintf(impl->base_dir, sizeof(impl->base_dir), "%s", sess->parsed.root_path);
    } else {
        char home[ALICE_SYNC_PATH_SIZE] = {0};
        int rlen = libssh2_sftp_realpath(impl->sftp, ".", home, sizeof(home) - 1);
        if (rlen > 0) {
            home[rlen] = '\0';
            while (rlen > 1 && home[rlen - 1] == '/')
                home[--rlen] = '\0';
            snprintf(impl->base_dir, sizeof(impl->base_dir), "%s", home);
        } else {
            snprintf(impl->base_dir, sizeof(impl->base_dir), "/");
        }
    }

    sess->impl = impl;
    sess->vt = &SFTP_VT;
    return ALICE_SYNC_OK;

fail_cancel:
    sess->impl = impl;
    sftp_close(sess);
    return ALICE_SYNC_ERR_CANCELLED;
fail_auth:
    sess->impl = impl;
    sftp_close(sess);
    return ALICE_SYNC_ERR_AUTH;
fail:
    sess->impl = impl;
    sftp_close(sess);
    return ALICE_SYNC_ERR_IO;
}

#endif /* ALICEHUB_SYNC_HAS_SFTP */
