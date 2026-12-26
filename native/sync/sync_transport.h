#ifndef ALICEHUB_SYNC_TRANSPORT_H
#define ALICEHUB_SYNC_TRANSPORT_H

#include <stdbool.h>
#include <stddef.h>
#include <stdint.h>

#ifdef __cplusplus
extern "C" {
#endif

#if defined(_WIN32) && defined(ALICE_SYNC_BUILD_DLL)
#define ALICE_SYNC_API __declspec(dllexport)
#elif defined(_WIN32) && defined(ALICE_SYNC_USE_DLL)
#define ALICE_SYNC_API __declspec(dllimport)
#else
#define ALICE_SYNC_API
#endif

#define ALICE_SYNC_URL_SIZE 512
#define ALICE_SYNC_HOST_SIZE 256
#define ALICE_SYNC_USER_SIZE 160
#define ALICE_SYNC_PASS_SIZE 256
#define ALICE_SYNC_DOMAIN_SIZE 128
#define ALICE_SYNC_PATH_SIZE 256
#define ALICE_SYNC_KEY_SIZE 8192
#define ALICE_SYNC_NAME_SIZE 256
#define ALICE_SYNC_REL_SIZE 512
#define ALICE_SYNC_META_SIZE 192
#define ALICE_SYNC_ERR_SIZE 256
#define ALICE_SYNC_DEFAULT_TIMEOUT_MS 15000
#define ALICE_SYNC_MAX_FILE_BYTES (64u * 1024u * 1024u)

typedef enum {
    ALICE_SYNC_PROTO_WEBDAV = 0,
    ALICE_SYNC_PROTO_SMB = 1,
    ALICE_SYNC_PROTO_SFTP = 2,
    ALICE_SYNC_PROTO_FTP = 3,
    ALICE_SYNC_PROTO_NFS = 4,
} AliceSyncProtocol;

typedef enum {
    ALICE_SYNC_OK = 0,
    ALICE_SYNC_ERR_INVALID = -1,
    ALICE_SYNC_ERR_NOT_FOUND = -2,
    ALICE_SYNC_ERR_AUTH = -3,
    ALICE_SYNC_ERR_CONFLICT = -4,
    ALICE_SYNC_ERR_TOO_LARGE = -5,
    ALICE_SYNC_ERR_CANCELLED = -6,
    ALICE_SYNC_ERR_UNSUPPORTED = -7,
    ALICE_SYNC_ERR_IO = -8,
} AliceSyncResult;

typedef struct {
    AliceSyncProtocol protocol;
    char server_url[ALICE_SYNC_URL_SIZE];
    char username[ALICE_SYNC_USER_SIZE];
    char password[ALICE_SYNC_PASS_SIZE];
    char remote_path[ALICE_SYNC_PATH_SIZE];
    char smb_domain[ALICE_SYNC_DOMAIN_SIZE];
    char ssh_private_key[ALICE_SYNC_KEY_SIZE];
    bool tls_insecure;
    int timeout_ms;
} AliceSyncEndpoint;

typedef struct {
    AliceSyncProtocol protocol;
    char scheme[16];
    char host[ALICE_SYNC_HOST_SIZE];
    int port;
    bool explicit_port;
    /* SMB: share name (no slashes); NFS: export path (starts with '/');
       WebDAV/SFTP/FTP: optional base path (empty or starts with '/'). */
    char root_path[ALICE_SYNC_PATH_SIZE];
} AliceSyncParsedUrl;

typedef struct {
    char name[ALICE_SYNC_NAME_SIZE];
    char rel_path[ALICE_SYNC_REL_SIZE];
    bool is_dir;
    int64_t size;
    int64_t mtime_sec;
    char meta_tag[ALICE_SYNC_META_SIZE];
} AliceSyncEntry;

typedef struct {
    AliceSyncEntry *items;
    size_t count;
    size_t capacity;
} AliceSyncEntryList;

typedef bool (*AliceSyncCancelFn)(void *ctx);

typedef struct AliceSyncSession AliceSyncSession;

/* Protocol metadata & URL helpers */
ALICE_SYNC_API const char *alice_sync_protocol_name(AliceSyncProtocol proto);
ALICE_SYNC_API AliceSyncProtocol alice_sync_protocol_from_name(const char *name);
ALICE_SYNC_API AliceSyncProtocol alice_sync_protocol_from_url(const char *url);
ALICE_SYNC_API bool alice_sync_protocol_is_supported(AliceSyncProtocol proto);

ALICE_SYNC_API bool alice_sync_normalize_url(AliceSyncProtocol proto,
                                             const char *raw,
                                             char *out,
                                             size_t out_cap);

ALICE_SYNC_API bool alice_sync_parse_url(AliceSyncProtocol proto,
                                         const char *url,
                                         AliceSyncParsedUrl *out);

ALICE_SYNC_API bool alice_sync_normalize_remote_path(const char *raw,
                                                     char *out,
                                                     size_t out_cap);

ALICE_SYNC_API void alice_sync_entry_list_free(AliceSyncEntryList *list);

ALICE_SYNC_API void alice_sync_endpoint_init(AliceSyncEndpoint *ep,
                                             AliceSyncProtocol protocol,
                                             const char *server_url,
                                             const char *username,
                                             const char *password,
                                             const char *remote_path,
                                             const char *smb_domain,
                                             const char *ssh_private_key,
                                             bool tls_insecure,
                                             int timeout_ms);

/* Session lifecycle & transport operations (SMB, SFTP, FTP/FTPS, NFS).
   WebDAV continues to use each platform's dedicated WebDAV client. */
ALICE_SYNC_API AliceSyncSession *alice_sync_session_open(const AliceSyncEndpoint *ep,
                                                         AliceSyncCancelFn cancel_fn,
                                                         void *cancel_ctx,
                                                         char *err,
                                                         size_t err_cap);

ALICE_SYNC_API void alice_sync_session_close(AliceSyncSession *sess);

ALICE_SYNC_API AliceSyncResult alice_sync_test(const AliceSyncEndpoint *ep,
                                               AliceSyncCancelFn cancel_fn,
                                               void *cancel_ctx,
                                               char *err,
                                               size_t err_cap);

ALICE_SYNC_API AliceSyncResult alice_sync_list_dir(AliceSyncSession *sess,
                                                   const char *rel_dir,
                                                   const char *parent_rel,
                                                   AliceSyncEntryList *out,
                                                   AliceSyncCancelFn cancel_fn,
                                                   void *cancel_ctx,
                                                   char *err,
                                                   size_t err_cap);

ALICE_SYNC_API AliceSyncResult alice_sync_stat_file(AliceSyncSession *sess,
                                                    const char *rel_path,
                                                    AliceSyncEntry *out,
                                                    AliceSyncCancelFn cancel_fn,
                                                    void *cancel_ctx,
                                                    char *err,
                                                    size_t err_cap);

ALICE_SYNC_API AliceSyncResult alice_sync_ensure_dir(AliceSyncSession *sess,
                                                     const char *rel_dir,
                                                     AliceSyncCancelFn cancel_fn,
                                                     void *cancel_ctx,
                                                     char *err,
                                                     size_t err_cap);

ALICE_SYNC_API AliceSyncResult alice_sync_download(AliceSyncSession *sess,
                                                   const char *rel_path,
                                                   size_t max_bytes,
                                                   unsigned char **out_data,
                                                   size_t *out_len,
                                                   AliceSyncCancelFn cancel_fn,
                                                   void *cancel_ctx,
                                                   char *err,
                                                   size_t err_cap);

ALICE_SYNC_API AliceSyncResult alice_sync_upload(AliceSyncSession *sess,
                                                 const char *rel_path,
                                                 const unsigned char *data,
                                                 size_t len,
                                                 const char *expected_meta_tag,
                                                 bool create_only,
                                                 AliceSyncEntry *out_entry,
                                                 AliceSyncCancelFn cancel_fn,
                                                 void *cancel_ctx,
                                                 char *err,
                                                 size_t err_cap);

ALICE_SYNC_API AliceSyncResult alice_sync_delete(AliceSyncSession *sess,
                                                 const char *rel_path,
                                                 AliceSyncCancelFn cancel_fn,
                                                 void *cancel_ctx,
                                                 char *err,
                                                 size_t err_cap);

ALICE_SYNC_API void alice_sync_free(void *ptr);

/* Flat parameter & opaque entry-list helpers for FFI / P/Invoke bindings */
ALICE_SYNC_API AliceSyncSession *alice_sync_session_open_params(AliceSyncProtocol protocol,
                                                                const char *server_url,
                                                                const char *username,
                                                                const char *password,
                                                                const char *remote_path,
                                                                const char *smb_domain,
                                                                const char *ssh_private_key,
                                                                bool tls_insecure,
                                                                int timeout_ms,
                                                                AliceSyncCancelFn cancel_fn,
                                                                void *cancel_ctx,
                                                                int *out_rc,
                                                                char *err,
                                                                size_t err_cap);

ALICE_SYNC_API AliceSyncResult alice_sync_test_params(AliceSyncProtocol protocol,
                                                      const char *server_url,
                                                      const char *username,
                                                      const char *password,
                                                      const char *remote_path,
                                                      const char *smb_domain,
                                                      const char *ssh_private_key,
                                                      bool tls_insecure,
                                                      int timeout_ms,
                                                      AliceSyncCancelFn cancel_fn,
                                                      void *cancel_ctx,
                                                      char *err,
                                                      size_t err_cap);

ALICE_SYNC_API AliceSyncEntryList *alice_sync_entry_list_new(void);
ALICE_SYNC_API void alice_sync_entry_list_destroy(AliceSyncEntryList *list);
ALICE_SYNC_API size_t alice_sync_entry_list_count(const AliceSyncEntryList *list);
ALICE_SYNC_API bool alice_sync_entry_list_get(const AliceSyncEntryList *list,
                                              size_t index,
                                              const char **out_name,
                                              const char **out_rel_path,
                                              bool *out_is_dir,
                                              int64_t *out_size,
                                              int64_t *out_mtime_sec,
                                              const char **out_meta_tag);

ALICE_SYNC_API AliceSyncResult alice_sync_upload_flat(AliceSyncSession *sess,
                                                      const char *rel_path,
                                                      const unsigned char *data,
                                                      size_t len,
                                                      const char *expected_meta_tag,
                                                      bool create_only,
                                                      char *out_meta_tag,
                                                      size_t out_meta_cap,
                                                      int64_t *out_mtime_sec,
                                                      AliceSyncCancelFn cancel_fn,
                                                      void *cancel_ctx,
                                                      char *err,
                                                      size_t err_cap);

#ifdef __cplusplus
}
#endif

#endif /* ALICEHUB_SYNC_TRANSPORT_H */
