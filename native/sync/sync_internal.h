#ifndef ALICEHUB_SYNC_INTERNAL_H
#define ALICEHUB_SYNC_INTERNAL_H

#include "sync_transport.h"

#include <stdarg.h>
#include <stdbool.h>
#include <stddef.h>
#include <stdint.h>

#ifdef _WIN32
#ifndef _WIN32_WINNT
#define _WIN32_WINNT 0x0601
#endif
#ifndef WIN32_LEAN_AND_MEAN
#define WIN32_LEAN_AND_MEAN
#endif
#include <winsock2.h>
#include <ws2tcpip.h>
#include <sys/types.h>
typedef SOCKET alice_socket_t;
#define ALICE_INVALID_SOCKET INVALID_SOCKET
#else
#include <sys/socket.h>
typedef int alice_socket_t;
#define ALICE_INVALID_SOCKET (-1)
#endif

typedef struct AliceSyncVtable AliceSyncVtable;

struct AliceSyncSession {
    AliceSyncProtocol protocol;
    AliceSyncEndpoint endpoint;
    AliceSyncParsedUrl parsed;
    int timeout_ms;
    const AliceSyncVtable *vt;
    void *impl;
};

struct AliceSyncVtable {
    void (*close)(AliceSyncSession *sess);
    AliceSyncResult (*list_dir)(AliceSyncSession *sess,
                                const char *rel_dir,
                                const char *parent_rel,
                                AliceSyncEntryList *out,
                                AliceSyncCancelFn cancel_fn,
                                void *cancel_ctx,
                                char *err,
                                size_t err_cap);
    AliceSyncResult (*stat_file)(AliceSyncSession *sess,
                                 const char *rel_path,
                                 AliceSyncEntry *out,
                                 AliceSyncCancelFn cancel_fn,
                                 void *cancel_ctx,
                                 char *err,
                                 size_t err_cap);
    AliceSyncResult (*mkdir_one)(AliceSyncSession *sess,
                                 const char *rel_dir,
                                 AliceSyncCancelFn cancel_fn,
                                 void *cancel_ctx,
                                 char *err,
                                 size_t err_cap);
    AliceSyncResult (*download)(AliceSyncSession *sess,
                                const char *rel_path,
                                size_t max_bytes,
                                unsigned char **out_data,
                                size_t *out_len,
                                AliceSyncCancelFn cancel_fn,
                                void *cancel_ctx,
                                char *err,
                                size_t err_cap);
    AliceSyncResult (*write_raw)(AliceSyncSession *sess,
                                 const char *rel_path,
                                 const unsigned char *data,
                                 size_t len,
                                 AliceSyncCancelFn cancel_fn,
                                 void *cancel_ctx,
                                 char *err,
                                 size_t err_cap);
    AliceSyncResult (*rename_file)(AliceSyncSession *sess,
                                   const char *old_rel,
                                   const char *new_rel,
                                   AliceSyncCancelFn cancel_fn,
                                   void *cancel_ctx,
                                   char *err,
                                   size_t err_cap);
    AliceSyncResult (*delete_file)(AliceSyncSession *sess,
                                   const char *rel_path,
                                   AliceSyncCancelFn cancel_fn,
                                   void *cancel_ctx,
                                   char *err,
                                   size_t err_cap);
};

/* Common helpers in sync_common.c */
void alice_sync_set_err(char *err, size_t err_cap, const char *fmt, ...);
bool alice_sync_is_cancelled(AliceSyncCancelFn fn, void *ctx);
bool alice_sync_is_safe_segment(const char *seg);
bool alice_sync_is_safe_rel_path(const char *rel, bool allow_empty);
bool alice_sync_entry_list_push(AliceSyncEntryList *list, const AliceSyncEntry *entry);
void alice_sync_format_meta_tag(int64_t mtime_sec, int64_t size, char out[ALICE_SYNC_META_SIZE]);
void alice_sync_format_meta_tag_ex(int64_t mtime_sec, uint64_t mtime_nsec, uint64_t ino, int64_t size, char out[ALICE_SYNC_META_SIZE]);
void alice_sync_random_hex(char out[17]);
bool alice_sync_join_rel(const char *base, const char *rel, bool leading_slash, char *out, size_t cap);
bool alice_sync_has_crlf(const char *s);
int alice_sync_strcasecmp(const char *a, const char *b);
int alice_sync_strncasecmp(const char *a, const char *b, size_t n);

/* Cross-platform TCP helpers */
bool alice_sync_net_init(void);
void alice_sync_socket_close(alice_socket_t fd);
int alice_sync_socket_wait(alice_socket_t fd, bool want_write, int timeout_ms,
                           AliceSyncCancelFn cancel_fn, void *cancel_ctx);
alice_socket_t alice_sync_tcp_connect(const char *host, int port, int timeout_ms,
                                      AliceSyncCancelFn cancel_fn, void *cancel_ctx,
                                      char *peer_ip, size_t peer_ip_cap,
                                      char *err, size_t err_cap);
void alice_sync_socket_set_timeouts(alice_socket_t fd, int timeout_ms);

/* Backend constructors */
#ifdef ALICEHUB_SYNC_HAS_SMB
AliceSyncResult alice_sync_smb_open(AliceSyncSession *sess, AliceSyncCancelFn cancel_fn, void *cancel_ctx, char *err, size_t err_cap);
#endif
#ifdef ALICEHUB_SYNC_HAS_SFTP
AliceSyncResult alice_sync_sftp_open(AliceSyncSession *sess, AliceSyncCancelFn cancel_fn, void *cancel_ctx, char *err, size_t err_cap);
#endif
#ifdef ALICEHUB_SYNC_HAS_FTP
AliceSyncResult alice_sync_ftp_open(AliceSyncSession *sess, AliceSyncCancelFn cancel_fn, void *cancel_ctx, char *err, size_t err_cap);
#endif
#ifdef ALICEHUB_SYNC_HAS_NFS
AliceSyncResult alice_sync_nfs_open(AliceSyncSession *sess, AliceSyncCancelFn cancel_fn, void *cancel_ctx, char *err, size_t err_cap);
#endif

#endif /* ALICEHUB_SYNC_INTERNAL_H */
