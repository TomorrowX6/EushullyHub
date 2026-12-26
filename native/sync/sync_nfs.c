#include "sync_internal.h"

#ifdef ALICEHUB_SYNC_HAS_NFS

#include <errno.h>
#include <fcntl.h>
#include <stdio.h>
#include <stdlib.h>
#include <string.h>
#include <sys/stat.h>
#include <time.h>

#ifndef S_ISLNK
#define S_ISLNK(m) (((m) & 0170000) == 0120000)
#endif

#include <nfsc/libnfs.h>

#ifndef NFS_V3
#define NFS_V3 3
#endif
#ifndef NFS_V4
#define NFS_V4 4
#endif

/* NF3 file types from RFC 1813 */
#define ALICE_NF3REG 1u
#define ALICE_NF3DIR 2u
#define ALICE_NF3LNK 5u

typedef struct {
    struct nfs_context *nfs;
    int nfs_version;
} NfsImpl;

static AliceSyncResult nfs_map_err(struct nfs_context *nfs, int rc, const char *op, char *err, size_t err_cap)
{
    const char *detail = nfs ? nfs_get_error(nfs) : NULL;
    if (rc == -ENOENT) {
        alice_sync_set_err(err, err_cap, "NFS %s: not found", op);
        return ALICE_SYNC_ERR_NOT_FOUND;
    }
    if (rc == -EACCES || rc == -EPERM) {
        alice_sync_set_err(err, err_cap, "NFS %s: permission denied (%s)", op,
                           (detail && *detail) ? detail : "check export permissions / insecure option");
        return ALICE_SYNC_ERR_AUTH;
    }
    alice_sync_set_err(err, err_cap, "NFS %s failed: %s", op,
                       (detail && *detail) ? detail : strerror(rc < 0 ? -rc : rc));
    return ALICE_SYNC_ERR_IO;
}

static bool nfs_build_path(const char *rel, char *out, size_t cap)
{
    return alice_sync_join_rel(NULL, rel, true, out, cap);
}

static void nfs_session_close(AliceSyncSession *sess)
{
    NfsImpl *impl = (NfsImpl *)sess->impl;
    if (!impl)
        return;
    if (impl->nfs)
        nfs_destroy_context(impl->nfs);
    free(impl);
    sess->impl = NULL;
}

static AliceSyncResult nfs_list_dir(AliceSyncSession *sess,
                                    const char *rel_dir,
                                    const char *parent_rel,
                                    AliceSyncEntryList *out,
                                    AliceSyncCancelFn cancel_fn,
                                    void *cancel_ctx,
                                    char *err,
                                    size_t err_cap)
{
    NfsImpl *impl = (NfsImpl *)sess->impl;
    char path[ALICE_SYNC_REL_SIZE];
    if (!nfs_build_path(rel_dir, path, sizeof(path))) {
        alice_sync_set_err(err, err_cap, "NFS path too long");
        return ALICE_SYNC_ERR_INVALID;
    }

    struct nfsdir *dir = NULL;
    int rc = nfs_opendir(impl->nfs, path, &dir);
    if (rc < 0)
        return nfs_map_err(impl->nfs, rc, "opendir", err, err_cap);

    struct nfsdirent *ent = NULL;
    while ((ent = nfs_readdir(impl->nfs, dir)) != NULL) {
        if (alice_sync_is_cancelled(cancel_fn, cancel_ctx)) {
            nfs_closedir(impl->nfs, dir);
            alice_sync_entry_list_free(out);
            alice_sync_set_err(err, err_cap, "Sync cancelled");
            return ALICE_SYNC_ERR_CANCELLED;
        }
        if (!ent->name || !alice_sync_is_safe_segment(ent->name))
            continue;
        if (ent->type == ALICE_NF3LNK || S_ISLNK(ent->mode))
            continue;
        bool is_dir = (ent->type == ALICE_NF3DIR || S_ISDIR(ent->mode));
        bool is_reg = (ent->type == ALICE_NF3REG || S_ISREG(ent->mode));
        if (!is_dir && !is_reg)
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
        item.is_dir = is_dir;
        item.size = is_dir ? -1 : (int64_t)ent->size;
        item.mtime_sec = (int64_t)ent->mtime.tv_sec;
        if (!is_dir)
            alice_sync_format_meta_tag_ex(item.mtime_sec, ent->mtime_nsec, ent->inode, item.size, item.meta_tag);
        if (!alice_sync_entry_list_push(out, &item)) {
            nfs_closedir(impl->nfs, dir);
            alice_sync_entry_list_free(out);
            alice_sync_set_err(err, err_cap, "Out of memory");
            return ALICE_SYNC_ERR_IO;
        }
    }
    nfs_closedir(impl->nfs, dir);
    return ALICE_SYNC_OK;
}

static AliceSyncResult nfs_stat_file_impl(AliceSyncSession *sess,
                                          const char *rel_path,
                                          AliceSyncEntry *out,
                                          AliceSyncCancelFn cancel_fn,
                                          void *cancel_ctx,
                                          char *err,
                                          size_t err_cap)
{
    (void)cancel_fn;
    (void)cancel_ctx;
    NfsImpl *impl = (NfsImpl *)sess->impl;
    char path[ALICE_SYNC_REL_SIZE];
    if (!nfs_build_path(rel_path, path, sizeof(path))) {
        alice_sync_set_err(err, err_cap, "NFS path too long");
        return ALICE_SYNC_ERR_INVALID;
    }

    struct nfs_stat_64 st;
    memset(&st, 0, sizeof(st));
    int rc = nfs_stat64(impl->nfs, path, &st);
    if (rc < 0)
        return nfs_map_err(impl->nfs, rc, "stat", err, err_cap);

    const char *slash = strrchr(rel_path, '/');
    const char *leaf = slash ? slash + 1 : rel_path;
    snprintf(out->name, sizeof(out->name), "%s", leaf);
    snprintf(out->rel_path, sizeof(out->rel_path), "%s", rel_path);
    out->is_dir = S_ISDIR(st.nfs_mode) != 0;
    out->size = out->is_dir ? -1 : (int64_t)st.nfs_size;
    out->mtime_sec = (int64_t)st.nfs_mtime;
    if (!out->is_dir)
        alice_sync_format_meta_tag_ex(out->mtime_sec, st.nfs_mtime_nsec, st.nfs_ino, out->size, out->meta_tag);
    return ALICE_SYNC_OK;
}

static AliceSyncResult nfs_mkdir_one(AliceSyncSession *sess,
                                     const char *rel_dir,
                                     AliceSyncCancelFn cancel_fn,
                                     void *cancel_ctx,
                                     char *err,
                                     size_t err_cap)
{
    (void)cancel_fn;
    (void)cancel_ctx;
    NfsImpl *impl = (NfsImpl *)sess->impl;
    char path[ALICE_SYNC_REL_SIZE];
    if (!nfs_build_path(rel_dir, path, sizeof(path))) {
        alice_sync_set_err(err, err_cap, "NFS path too long");
        return ALICE_SYNC_ERR_INVALID;
    }
    if (!strcmp(path, "/"))
        return ALICE_SYNC_OK;

    int rc = nfs_mkdir2(impl->nfs, path, 0755);
    if (rc == 0 || rc == -EEXIST)
        return ALICE_SYNC_OK;

    struct nfs_stat_64 st;
    if (nfs_stat64(impl->nfs, path, &st) == 0 && S_ISDIR(st.nfs_mode))
        return ALICE_SYNC_OK;
    return nfs_map_err(impl->nfs, rc, "mkdir", err, err_cap);
}

static AliceSyncResult nfs_download(AliceSyncSession *sess,
                                    const char *rel_path,
                                    size_t max_bytes,
                                    unsigned char **out_data,
                                    size_t *out_len,
                                    AliceSyncCancelFn cancel_fn,
                                    void *cancel_ctx,
                                    char *err,
                                    size_t err_cap)
{
    NfsImpl *impl = (NfsImpl *)sess->impl;
    char path[ALICE_SYNC_REL_SIZE];
    if (!nfs_build_path(rel_path, path, sizeof(path))) {
        alice_sync_set_err(err, err_cap, "NFS path too long");
        return ALICE_SYNC_ERR_INVALID;
    }

    struct nfsfh *fh = NULL;
    int rc = nfs_open(impl->nfs, path, O_RDONLY, &fh);
    if (rc < 0 || !fh)
        return nfs_map_err(impl->nfs, rc < 0 ? rc : -EIO, "open", err, err_cap);

    struct nfs_stat_64 st;
    memset(&st, 0, sizeof(st));
    rc = nfs_fstat64(impl->nfs, fh, &st);
    if (rc < 0) {
        AliceSyncResult res = nfs_map_err(impl->nfs, rc, "fstat", err, err_cap);
        nfs_close(impl->nfs, fh);
        return res;
    }
    if (st.nfs_size > (uint64_t)max_bytes) {
        nfs_close(impl->nfs, fh);
        alice_sync_set_err(err, err_cap, "Remote file exceeds size limit");
        return ALICE_SYNC_ERR_TOO_LARGE;
    }

    size_t cap = st.nfs_size > 0 ? (size_t)st.nfs_size : 1;
    unsigned char *buf = malloc(cap + 1);
    if (!buf) {
        nfs_close(impl->nfs, fh);
        alice_sync_set_err(err, err_cap, "Out of memory");
        return ALICE_SYNC_ERR_IO;
    }

    size_t total = 0;
    for (;;) {
        if (alice_sync_is_cancelled(cancel_fn, cancel_ctx)) {
            free(buf);
            nfs_close(impl->nfs, fh);
            alice_sync_set_err(err, err_cap, "Sync cancelled");
            return ALICE_SYNC_ERR_CANCELLED;
        }
        if (total == cap) {
            if (total >= max_bytes) {
                unsigned char extra = 0;
                int pr = nfs_pread(impl->nfs, fh, &extra, 1, (uint64_t)total);
                if (pr > 0) {
                    free(buf);
                    nfs_close(impl->nfs, fh);
                    alice_sync_set_err(err, err_cap, "Remote file exceeds size limit");
                    return ALICE_SYNC_ERR_TOO_LARGE;
                }
                if (pr < 0) {
                    AliceSyncResult res = nfs_map_err(impl->nfs, pr, "read", err, err_cap);
                    free(buf);
                    nfs_close(impl->nfs, fh);
                    return res;
                }
                break;
            }
            size_t next_cap = cap * 2;
            if (next_cap > max_bytes) next_cap = max_bytes;
            unsigned char *nb = realloc(buf, next_cap + 1);
            if (!nb) {
                free(buf);
                nfs_close(impl->nfs, fh);
                alice_sync_set_err(err, err_cap, "Out of memory");
                return ALICE_SYNC_ERR_IO;
            }
            buf = nb;
            cap = next_cap;
        }
        size_t want = cap - total;
        if (want > 65536) want = 65536;
        int n = nfs_pread(impl->nfs, fh, buf + total, want, (uint64_t)total);
        if (n < 0) {
            AliceSyncResult res = nfs_map_err(impl->nfs, n, "read", err, err_cap);
            free(buf);
            nfs_close(impl->nfs, fh);
            return res;
        }
        if (n == 0)
            break;
        total += (size_t)n;
    }

    nfs_close(impl->nfs, fh);
    buf[total] = '\0';
    *out_data = buf;
    *out_len = total;
    return ALICE_SYNC_OK;
}

static AliceSyncResult nfs_write_raw(AliceSyncSession *sess,
                                     const char *rel_path,
                                     const unsigned char *data,
                                     size_t len,
                                     AliceSyncCancelFn cancel_fn,
                                     void *cancel_ctx,
                                     char *err,
                                     size_t err_cap)
{
    NfsImpl *impl = (NfsImpl *)sess->impl;
    char path[ALICE_SYNC_REL_SIZE];
    if (!nfs_build_path(rel_path, path, sizeof(path))) {
        alice_sync_set_err(err, err_cap, "NFS path too long");
        return ALICE_SYNC_ERR_INVALID;
    }

    struct nfsfh *fh = NULL;
    int rc = nfs_open2(impl->nfs, path, O_WRONLY | O_CREAT | O_TRUNC, 0644, &fh);
    if (rc < 0 || !fh)
        return nfs_map_err(impl->nfs, rc < 0 ? rc : -EIO, "create", err, err_cap);

    size_t off = 0;
    while (off < len) {
        if (alice_sync_is_cancelled(cancel_fn, cancel_ctx)) {
            nfs_close(impl->nfs, fh);
            alice_sync_set_err(err, err_cap, "Sync cancelled");
            return ALICE_SYNC_ERR_CANCELLED;
        }
        size_t want = len - off;
        if (want > 65536) want = 65536;
        int n = nfs_pwrite(impl->nfs, fh, data + off, want, (uint64_t)off);
        if (n < 0) {
            AliceSyncResult res = nfs_map_err(impl->nfs, n, "write", err, err_cap);
            nfs_close(impl->nfs, fh);
            return res;
        }
        if (n == 0) {
            nfs_close(impl->nfs, fh);
            alice_sync_set_err(err, err_cap, "NFS write stalled");
            return ALICE_SYNC_ERR_IO;
        }
        off += (size_t)n;
    }

    int close_rc = nfs_close(impl->nfs, fh);
    if (close_rc < 0)
        return nfs_map_err(impl->nfs, close_rc, "close", err, err_cap);
    return ALICE_SYNC_OK;
}

static AliceSyncResult nfs_rename_file(AliceSyncSession *sess,
                                       const char *old_rel,
                                       const char *new_rel,
                                       AliceSyncCancelFn cancel_fn,
                                       void *cancel_ctx,
                                       char *err,
                                       size_t err_cap)
{
    (void)cancel_fn;
    (void)cancel_ctx;
    NfsImpl *impl = (NfsImpl *)sess->impl;
    char oldp[ALICE_SYNC_REL_SIZE], newp[ALICE_SYNC_REL_SIZE];
    if (!nfs_build_path(old_rel, oldp, sizeof(oldp)) || !nfs_build_path(new_rel, newp, sizeof(newp))) {
        alice_sync_set_err(err, err_cap, "NFS path too long");
        return ALICE_SYNC_ERR_INVALID;
    }
    int rc = nfs_rename(impl->nfs, oldp, newp);
    if (rc < 0)
        return nfs_map_err(impl->nfs, rc, "rename", err, err_cap);
    return ALICE_SYNC_OK;
}

static AliceSyncResult nfs_delete_file(AliceSyncSession *sess,
                                       const char *rel_path,
                                       AliceSyncCancelFn cancel_fn,
                                       void *cancel_ctx,
                                       char *err,
                                       size_t err_cap)
{
    (void)cancel_fn;
    (void)cancel_ctx;
    NfsImpl *impl = (NfsImpl *)sess->impl;
    char path[ALICE_SYNC_REL_SIZE];
    if (!nfs_build_path(rel_path, path, sizeof(path))) {
        alice_sync_set_err(err, err_cap, "NFS path too long");
        return ALICE_SYNC_ERR_INVALID;
    }
    int rc = nfs_unlink(impl->nfs, path);
    if (rc == -ENOENT)
        return ALICE_SYNC_OK;
    if (rc < 0)
        return nfs_map_err(impl->nfs, rc, "unlink", err, err_cap);
    return ALICE_SYNC_OK;
}

static const AliceSyncVtable NFS_VT = {
    .close = nfs_session_close,
    .list_dir = nfs_list_dir,
    .stat_file = nfs_stat_file_impl,
    .mkdir_one = nfs_mkdir_one,
    .download = nfs_download,
    .write_raw = nfs_write_raw,
    .rename_file = nfs_rename_file,
    .delete_file = nfs_delete_file,
};

static struct nfs_context *try_nfs_mount(const AliceSyncSession *sess, int version,
                                         char *err, size_t err_cap)
{
    struct nfs_context *nfs = nfs_init_context();
    if (!nfs) {
        alice_sync_set_err(err, err_cap, "Failed to initialize NFS context");
        return NULL;
    }
    nfs_set_timeout(nfs, sess->timeout_ms);
    if (sess->parsed.explicit_port && sess->parsed.port > 0)
        nfs_set_nfsport(nfs, sess->parsed.port);
    if (nfs_set_version(nfs, version) != 0) {
        nfs_destroy_context(nfs);
        return NULL;
    }
    int rc = nfs_mount(nfs, sess->parsed.host, sess->parsed.root_path);
    if (rc != 0) {
        const char *detail = nfs_get_error(nfs);
        alice_sync_set_err(err, err_cap, "NFSv%d mount failed: %s",
                           version, (detail && *detail) ? detail : strerror(rc < 0 ? -rc : rc));
        nfs_destroy_context(nfs);
        return NULL;
    }
    return nfs;
}

AliceSyncResult alice_sync_nfs_open(AliceSyncSession *sess,
                                    AliceSyncCancelFn cancel_fn,
                                    void *cancel_ctx,
                                    char *err,
                                    size_t err_cap)
{
    if (!alice_sync_net_init()) {
        alice_sync_set_err(err, err_cap, "Network initialization failed");
        return ALICE_SYNC_ERR_IO;
    }
    if (!sess->parsed.root_path[0]) {
        alice_sync_set_err(err, err_cap, "NFS URL must include export path (nfs://host/export)");
        return ALICE_SYNC_ERR_INVALID;
    }
    if (alice_sync_is_cancelled(cancel_fn, cancel_ctx)) {
        alice_sync_set_err(err, err_cap, "Sync cancelled");
        return ALICE_SYNC_ERR_CANCELLED;
    }

    char v4_err[ALICE_SYNC_ERR_SIZE] = {0};
    char v3_err[ALICE_SYNC_ERR_SIZE] = {0};
    /* Prefer NFSv4 first (no privileged port or portmapper needed), then fall back to NFSv3. */
    int chosen_ver = NFS_V4;
    struct nfs_context *nfs = try_nfs_mount(sess, NFS_V4, v4_err, sizeof(v4_err));
    if (!nfs && !alice_sync_is_cancelled(cancel_fn, cancel_ctx)) {
        chosen_ver = NFS_V3;
        nfs = try_nfs_mount(sess, NFS_V3, v3_err, sizeof(v3_err));
    }
    if (!nfs) {
        if (alice_sync_is_cancelled(cancel_fn, cancel_ctx)) {
            alice_sync_set_err(err, err_cap, "Sync cancelled");
            return ALICE_SYNC_ERR_CANCELLED;
        }
        alice_sync_set_err(err, err_cap, "%s (hint: enable NFSv4 or NFSv3 'insecure' export option)",
                           v3_err[0] ? v3_err : v4_err);
        return ALICE_SYNC_ERR_IO;
    }

    NfsImpl *impl = calloc(1, sizeof(*impl));
    if (!impl) {
        nfs_destroy_context(nfs);
        alice_sync_set_err(err, err_cap, "Out of memory");
        return ALICE_SYNC_ERR_IO;
    }
    impl->nfs = nfs;
    impl->nfs_version = chosen_ver;
    sess->impl = impl;
    sess->vt = &NFS_VT;
    return ALICE_SYNC_OK;
}

#endif /* ALICEHUB_SYNC_HAS_NFS */
