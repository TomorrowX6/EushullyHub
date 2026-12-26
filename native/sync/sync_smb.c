#include "sync_internal.h"

#ifdef ALICEHUB_SYNC_HAS_SMB

#include <errno.h>
#include <fcntl.h>
#include <stdio.h>
#include <stdlib.h>
#include <string.h>
#include <time.h>

#include <smb2/smb2.h>
#include <smb2/libsmb2.h>

typedef struct {
    struct smb2_context *smb2;
    uint32_t max_read;
    uint32_t max_write;
} SmbImpl;

static AliceSyncResult smb_map_err(struct smb2_context *smb2, int rc, const char *op, char *err, size_t err_cap)
{
    const char *detail = smb2 ? smb2_get_error(smb2) : NULL;
    if (rc == -ENOENT || (detail && (strstr(detail, "OBJECT_NAME_NOT_FOUND") || strstr(detail, "OBJECT_PATH_NOT_FOUND")))) {
        alice_sync_set_err(err, err_cap, "SMB %s: not found", op);
        return ALICE_SYNC_ERR_NOT_FOUND;
    }
    if (rc == -EACCES || rc == -EPERM ||
        (detail && (strstr(detail, "LOGON_FAILURE") || strstr(detail, "ACCESS_DENIED") || strstr(detail, "ACCOUNT_")))) {
        alice_sync_set_err(err, err_cap, "SMB %s failed: %s", op, (detail && *detail) ? detail : "access denied");
        return ALICE_SYNC_ERR_AUTH;
    }
    alice_sync_set_err(err, err_cap, "SMB %s failed: %s", op,
                       (detail && *detail) ? detail : strerror(rc < 0 ? -rc : rc));
    return ALICE_SYNC_ERR_IO;
}

static bool smb_build_path(const char *rel, char *out, size_t cap)
{
    return alice_sync_join_rel(NULL, rel, false, out, cap);
}

static void smb_close(AliceSyncSession *sess)
{
    SmbImpl *impl = (SmbImpl *)sess->impl;
    if (!impl)
        return;
    if (impl->smb2) {
        smb2_disconnect_share(impl->smb2);
        smb2_destroy_context(impl->smb2);
    }
    free(impl);
    sess->impl = NULL;
}

static AliceSyncResult smb_list_dir(AliceSyncSession *sess,
                                    const char *rel_dir,
                                    const char *parent_rel,
                                    AliceSyncEntryList *out,
                                    AliceSyncCancelFn cancel_fn,
                                    void *cancel_ctx,
                                    char *err,
                                    size_t err_cap)
{
    SmbImpl *impl = (SmbImpl *)sess->impl;
    char path[ALICE_SYNC_REL_SIZE];
    if (!smb_build_path(rel_dir, path, sizeof(path))) {
        alice_sync_set_err(err, err_cap, "SMB path too long");
        return ALICE_SYNC_ERR_INVALID;
    }

    struct smb2dir *dir = smb2_opendir(impl->smb2, path);
    if (!dir) {
        struct smb2_stat_64 st;
        int st_rc = smb2_stat(impl->smb2, path, &st);
        if (st_rc == -ENOENT)
            return ALICE_SYNC_ERR_NOT_FOUND;
        return smb_map_err(impl->smb2, st_rc < 0 ? st_rc : -EIO, "opendir", err, err_cap);
    }

    struct smb2dirent *ent = NULL;
    while ((ent = smb2_readdir(impl->smb2, dir)) != NULL) {
        if (alice_sync_is_cancelled(cancel_fn, cancel_ctx)) {
            smb2_closedir(impl->smb2, dir);
            alice_sync_entry_list_free(out);
            alice_sync_set_err(err, err_cap, "Sync cancelled");
            return ALICE_SYNC_ERR_CANCELLED;
        }
        if (!ent->name || !alice_sync_is_safe_segment(ent->name))
            continue;
        if (ent->st.smb2_type != SMB2_TYPE_FILE && ent->st.smb2_type != SMB2_TYPE_DIRECTORY)
            continue;

        AliceSyncEntry item;
        memset(&item, 0, sizeof(item));
        if ((size_t)snprintf(item.name, sizeof(item.name), "%s", ent->name) >= sizeof(item.name))
            continue;
        int n = (parent_rel && *parent_rel)
            ? snprintf(item.rel_path, sizeof(item.rel_path), "%s/%s", parent_rel, ent->name)
            : snprintf(item.rel_path, sizeof(item.rel_path), "%s", ent->name);
        if (n < 0 || (size_t)n >= sizeof(item.rel_path))
            continue;
        item.is_dir = (ent->st.smb2_type == SMB2_TYPE_DIRECTORY);
        item.size = item.is_dir ? -1 : (int64_t)ent->st.smb2_size;
        item.mtime_sec = (int64_t)ent->st.smb2_mtime;
        if (!item.is_dir)
            alice_sync_format_meta_tag_ex(item.mtime_sec, ent->st.smb2_mtime_nsec, ent->st.smb2_ino, item.size, item.meta_tag);
        if (!alice_sync_entry_list_push(out, &item)) {
            smb2_closedir(impl->smb2, dir);
            alice_sync_entry_list_free(out);
            alice_sync_set_err(err, err_cap, "Out of memory");
            return ALICE_SYNC_ERR_IO;
        }
    }
    smb2_closedir(impl->smb2, dir);
    return ALICE_SYNC_OK;
}

static AliceSyncResult smb_stat_file(AliceSyncSession *sess,
                                     const char *rel_path,
                                     AliceSyncEntry *out,
                                     AliceSyncCancelFn cancel_fn,
                                     void *cancel_ctx,
                                     char *err,
                                     size_t err_cap)
{
    (void)cancel_fn;
    (void)cancel_ctx;
    SmbImpl *impl = (SmbImpl *)sess->impl;
    char path[ALICE_SYNC_REL_SIZE];
    if (!smb_build_path(rel_path, path, sizeof(path))) {
        alice_sync_set_err(err, err_cap, "SMB path too long");
        return ALICE_SYNC_ERR_INVALID;
    }

    struct smb2_stat_64 st;
    memset(&st, 0, sizeof(st));
    int rc = smb2_stat(impl->smb2, path, &st);
    if (rc < 0)
        return smb_map_err(impl->smb2, rc, "stat", err, err_cap);

    const char *slash = strrchr(rel_path, '/');
    const char *leaf = slash ? slash + 1 : rel_path;
    snprintf(out->name, sizeof(out->name), "%s", leaf);
    snprintf(out->rel_path, sizeof(out->rel_path), "%s", rel_path);
    out->is_dir = (st.smb2_type == SMB2_TYPE_DIRECTORY);
    out->size = out->is_dir ? -1 : (int64_t)st.smb2_size;
    out->mtime_sec = (int64_t)st.smb2_mtime;
    if (!out->is_dir)
        alice_sync_format_meta_tag_ex(out->mtime_sec, st.smb2_mtime_nsec, st.smb2_ino, out->size, out->meta_tag);
    return ALICE_SYNC_OK;
}

static AliceSyncResult smb_mkdir_one(AliceSyncSession *sess,
                                     const char *rel_dir,
                                     AliceSyncCancelFn cancel_fn,
                                     void *cancel_ctx,
                                     char *err,
                                     size_t err_cap)
{
    (void)cancel_fn;
    (void)cancel_ctx;
    SmbImpl *impl = (SmbImpl *)sess->impl;
    char path[ALICE_SYNC_REL_SIZE];
    if (!smb_build_path(rel_dir, path, sizeof(path))) {
        alice_sync_set_err(err, err_cap, "SMB path too long");
        return ALICE_SYNC_ERR_INVALID;
    }
    if (!path[0])
        return ALICE_SYNC_OK;

    int rc = smb2_mkdir(impl->smb2, path);
    if (rc == 0 || rc == -EEXIST)
        return ALICE_SYNC_OK;

    struct smb2_stat_64 st;
    if (smb2_stat(impl->smb2, path, &st) == 0 && st.smb2_type == SMB2_TYPE_DIRECTORY)
        return ALICE_SYNC_OK;
    return smb_map_err(impl->smb2, rc, "mkdir", err, err_cap);
}

static AliceSyncResult smb_download(AliceSyncSession *sess,
                                    const char *rel_path,
                                    size_t max_bytes,
                                    unsigned char **out_data,
                                    size_t *out_len,
                                    AliceSyncCancelFn cancel_fn,
                                    void *cancel_ctx,
                                    char *err,
                                    size_t err_cap)
{
    SmbImpl *impl = (SmbImpl *)sess->impl;
    char path[ALICE_SYNC_REL_SIZE];
    if (!smb_build_path(rel_path, path, sizeof(path))) {
        alice_sync_set_err(err, err_cap, "SMB path too long");
        return ALICE_SYNC_ERR_INVALID;
    }

    struct smb2fh *fh = smb2_open(impl->smb2, path, O_RDONLY);
    if (!fh)
        return smb_map_err(impl->smb2, -ENOENT, "open", err, err_cap);

    struct smb2_stat_64 st;
    memset(&st, 0, sizeof(st));
    if (smb2_fstat(impl->smb2, fh, &st) < 0) {
        AliceSyncResult rc = smb_map_err(impl->smb2, -EIO, "fstat", err, err_cap);
        smb2_close(impl->smb2, fh);
        return rc;
    }
    if (st.smb2_size > (uint64_t)max_bytes) {
        smb2_close(impl->smb2, fh);
        alice_sync_set_err(err, err_cap, "Remote file exceeds size limit");
        return ALICE_SYNC_ERR_TOO_LARGE;
    }

    size_t cap = st.smb2_size > 0 ? (size_t)st.smb2_size : 1;
    unsigned char *buf = malloc(cap + 1);
    if (!buf) {
        smb2_close(impl->smb2, fh);
        alice_sync_set_err(err, err_cap, "Out of memory");
        return ALICE_SYNC_ERR_IO;
    }

    size_t total = 0;
    uint32_t chunk = impl->max_read;
    for (;;) {
        if (alice_sync_is_cancelled(cancel_fn, cancel_ctx)) {
            free(buf);
            smb2_close(impl->smb2, fh);
            alice_sync_set_err(err, err_cap, "Sync cancelled");
            return ALICE_SYNC_ERR_CANCELLED;
        }
        if (total == cap) {
            if (total >= max_bytes) {
                /* Probe one extra byte to detect file growth beyond limit */
                uint8_t extra = 0;
                int probe = smb2_pread(impl->smb2, fh, &extra, 1, (uint64_t)total);
                if (probe > 0) {
                    free(buf);
                    smb2_close(impl->smb2, fh);
                    alice_sync_set_err(err, err_cap, "Remote file exceeds size limit");
                    return ALICE_SYNC_ERR_TOO_LARGE;
                }
                if (probe < 0) {
                    AliceSyncResult rc = smb_map_err(impl->smb2, probe, "read", err, err_cap);
                    free(buf);
                    smb2_close(impl->smb2, fh);
                    return rc;
                }
                break;
            }
            size_t next_cap = cap * 2;
            if (next_cap > max_bytes) next_cap = max_bytes;
            unsigned char *nb = realloc(buf, next_cap + 1);
            if (!nb) {
                free(buf);
                smb2_close(impl->smb2, fh);
                alice_sync_set_err(err, err_cap, "Out of memory");
                return ALICE_SYNC_ERR_IO;
            }
            buf = nb;
            cap = next_cap;
        }
        size_t avail = cap - total;
        uint32_t want = avail < chunk ? (uint32_t)avail : chunk;
        int n = smb2_pread(impl->smb2, fh, buf + total, want, (uint64_t)total);
        if (n < 0) {
            AliceSyncResult rc = smb_map_err(impl->smb2, n, "read", err, err_cap);
            free(buf);
            smb2_close(impl->smb2, fh);
            return rc;
        }
        if (n == 0)
            break;
        total += (size_t)n;
    }

    smb2_close(impl->smb2, fh);
    buf[total] = '\0';
    *out_data = buf;
    *out_len = total;
    return ALICE_SYNC_OK;
}

static AliceSyncResult smb_write_raw(AliceSyncSession *sess,
                                     const char *rel_path,
                                     const unsigned char *data,
                                     size_t len,
                                     AliceSyncCancelFn cancel_fn,
                                     void *cancel_ctx,
                                     char *err,
                                     size_t err_cap)
{
    SmbImpl *impl = (SmbImpl *)sess->impl;
    char path[ALICE_SYNC_REL_SIZE];
    if (!smb_build_path(rel_path, path, sizeof(path))) {
        alice_sync_set_err(err, err_cap, "SMB path too long");
        return ALICE_SYNC_ERR_INVALID;
    }

    struct smb2fh *fh = smb2_open(impl->smb2, path, O_WRONLY | O_CREAT | O_TRUNC);
    if (!fh)
        return smb_map_err(impl->smb2, -EIO, "create", err, err_cap);

    size_t off = 0;
    uint32_t chunk = impl->max_write;
    while (off < len) {
        if (alice_sync_is_cancelled(cancel_fn, cancel_ctx)) {
            smb2_close(impl->smb2, fh);
            alice_sync_set_err(err, err_cap, "Sync cancelled");
            return ALICE_SYNC_ERR_CANCELLED;
        }
        size_t rem = len - off;
        uint32_t want = rem < chunk ? (uint32_t)rem : chunk;
        int n = smb2_pwrite(impl->smb2, fh, data + off, want, (uint64_t)off);
        if (n < 0) {
            AliceSyncResult rc = smb_map_err(impl->smb2, n, "write", err, err_cap);
            smb2_close(impl->smb2, fh);
            return rc;
        }
        if (n == 0) {
            smb2_close(impl->smb2, fh);
            alice_sync_set_err(err, err_cap, "SMB write stalled");
            return ALICE_SYNC_ERR_IO;
        }
        off += (size_t)n;
    }

    int close_rc = smb2_close(impl->smb2, fh);
    if (close_rc < 0)
        return smb_map_err(impl->smb2, close_rc, "close", err, err_cap);
    return ALICE_SYNC_OK;
}

static AliceSyncResult smb_rename_file(AliceSyncSession *sess,
                                       const char *old_rel,
                                       const char *new_rel,
                                       AliceSyncCancelFn cancel_fn,
                                       void *cancel_ctx,
                                       char *err,
                                       size_t err_cap)
{
    (void)cancel_fn;
    (void)cancel_ctx;
    SmbImpl *impl = (SmbImpl *)sess->impl;
    char oldp[ALICE_SYNC_REL_SIZE], newp[ALICE_SYNC_REL_SIZE];
    if (!smb_build_path(old_rel, oldp, sizeof(oldp)) || !smb_build_path(new_rel, newp, sizeof(newp))) {
        alice_sync_set_err(err, err_cap, "SMB path too long");
        return ALICE_SYNC_ERR_INVALID;
    }

    int rc = smb2_rename(impl->smb2, oldp, newp);
    if (rc == -EEXIST) {
        (void)smb2_unlink(impl->smb2, newp);
        rc = smb2_rename(impl->smb2, oldp, newp);
    }
    if (rc < 0)
        return smb_map_err(impl->smb2, rc, "rename", err, err_cap);
    return ALICE_SYNC_OK;
}

static AliceSyncResult smb_delete_file(AliceSyncSession *sess,
                                       const char *rel_path,
                                       AliceSyncCancelFn cancel_fn,
                                       void *cancel_ctx,
                                       char *err,
                                       size_t err_cap)
{
    (void)cancel_fn;
    (void)cancel_ctx;
    SmbImpl *impl = (SmbImpl *)sess->impl;
    char path[ALICE_SYNC_REL_SIZE];
    if (!smb_build_path(rel_path, path, sizeof(path))) {
        alice_sync_set_err(err, err_cap, "SMB path too long");
        return ALICE_SYNC_ERR_INVALID;
    }
    int rc = smb2_unlink(impl->smb2, path);
    if (rc == -ENOENT)
        return ALICE_SYNC_OK;
    if (rc < 0)
        return smb_map_err(impl->smb2, rc, "unlink", err, err_cap);
    return ALICE_SYNC_OK;
}

static const AliceSyncVtable SMB_VT = {
    .close = smb_close,
    .list_dir = smb_list_dir,
    .stat_file = smb_stat_file,
    .mkdir_one = smb_mkdir_one,
    .download = smb_download,
    .write_raw = smb_write_raw,
    .rename_file = smb_rename_file,
    .delete_file = smb_delete_file,
};

AliceSyncResult alice_sync_smb_open(AliceSyncSession *sess,
                                    AliceSyncCancelFn cancel_fn,
                                    void *cancel_ctx,
                                    char *err,
                                    size_t err_cap)
{
    (void)cancel_fn;
    (void)cancel_ctx;
    if (!alice_sync_net_init()) {
        alice_sync_set_err(err, err_cap, "Network initialization failed");
        return ALICE_SYNC_ERR_IO;
    }
    if (!sess->parsed.root_path[0]) {
        alice_sync_set_err(err, err_cap, "SMB URL must include share name (smb://host/share)");
        return ALICE_SYNC_ERR_INVALID;
    }

    SmbImpl *impl = calloc(1, sizeof(*impl));
    if (!impl) {
        alice_sync_set_err(err, err_cap, "Out of memory");
        return ALICE_SYNC_ERR_IO;
    }
    impl->smb2 = smb2_init_context();
    if (!impl->smb2) {
        free(impl);
        alice_sync_set_err(err, err_cap, "Failed to initialize SMB2 context");
        return ALICE_SYNC_ERR_IO;
    }

    int timeout_sec = (sess->timeout_ms + 999) / 1000;
    if (timeout_sec < 3) timeout_sec = 3;
    smb2_set_timeout(impl->smb2, timeout_sec);
    smb2_set_security_mode(impl->smb2, SMB2_NEGOTIATE_SIGNING_ENABLED);
    smb2_set_authentication(impl->smb2, SMB2_SEC_NTLMSSP);

    char domain[ALICE_SYNC_DOMAIN_SIZE] = {0};
    char user[ALICE_SYNC_USER_SIZE] = {0};
    if (sess->endpoint.smb_domain[0]) {
        snprintf(domain, sizeof(domain), "%s", sess->endpoint.smb_domain);
        snprintf(user, sizeof(user), "%s", sess->endpoint.username);
    } else {
        const char *bs = strchr(sess->endpoint.username, '\\');
        if (bs && bs > sess->endpoint.username) {
            size_t dlen = (size_t)(bs - sess->endpoint.username);
            if (dlen >= sizeof(domain)) dlen = sizeof(domain) - 1;
            memcpy(domain, sess->endpoint.username, dlen);
            domain[dlen] = '\0';
            snprintf(user, sizeof(user), "%s", bs + 1);
        } else {
            snprintf(user, sizeof(user), "%s", sess->endpoint.username);
        }
    }
    if (domain[0])
        smb2_set_domain(impl->smb2, domain);
    const char *eff_user = user[0] ? user : "guest";
    smb2_set_user(impl->smb2, eff_user);
    if (sess->endpoint.password[0] || !user[0])
        smb2_set_password(impl->smb2, sess->endpoint.password);

    char server[ALICE_SYNC_HOST_SIZE + 16];
    bool ipv6 = strchr(sess->parsed.host, ':') != NULL;
    if (sess->parsed.explicit_port && sess->parsed.port != 445) {
        snprintf(server, sizeof(server), ipv6 ? "[%s]:%d" : "%s:%d", sess->parsed.host, sess->parsed.port);
    } else {
        snprintf(server, sizeof(server), "%s", sess->parsed.host);
    }

    int rc = smb2_connect_share(impl->smb2, server, sess->parsed.root_path, eff_user);
    if (rc < 0) {
        AliceSyncResult res = smb_map_err(impl->smb2, rc, "connect", err, err_cap);
        smb2_destroy_context(impl->smb2);
        free(impl);
        return res;
    }

    uint32_t mr = smb2_get_max_read_size(impl->smb2);
    uint32_t mw = smb2_get_max_write_size(impl->smb2);
    if (mr < 4096 || mr > 262144) mr = 65536;
    if (mw < 4096 || mw > 262144) mw = 65536;
    impl->max_read = mr;
    impl->max_write = mw;

    sess->impl = impl;
    sess->vt = &SMB_VT;
    return ALICE_SYNC_OK;
}

#endif /* ALICEHUB_SYNC_HAS_SMB */
