#ifndef EUSHULLY_SWITCH_WEBDAV_SYNC_H
#define EUSHULLY_SWITCH_WEBDAV_SYNC_H

#include "switch_host.h"
#include <stdbool.h>
#include <stddef.h>
#include <time.h>

typedef enum {
    SWITCH_SYNC_WEBDAV = 0,
    SWITCH_SYNC_SMB = 1,
    SWITCH_SYNC_SFTP = 2,
    SWITCH_SYNC_FTP = 3,
    SWITCH_SYNC_NFS = 4,
} SwitchSyncProtocol;

typedef struct {
    SwitchSyncProtocol protocol;
    bool enabled;
    bool auto_sync;
    bool tls_insecure;
    char url[512];
    char username[128];
    char password[128];
    char remote_dir[128];
} SwitchWebDavConfig;

void switch_webdav_defaults(SwitchWebDavConfig *cfg);
bool switch_webdav_config_load(const char *root, SwitchWebDavConfig *cfg);
bool switch_webdav_config_save(const char *root, const SwitchWebDavConfig *cfg);

/* Protocol & pure validation / parsing helpers (also verified by host unit tests) */
const char *switch_sync_protocol_id(SwitchSyncProtocol proto);
SwitchSyncProtocol switch_sync_protocol_from_id(const char *id);
SwitchSyncProtocol switch_sync_protocol_from_url(const char *url);
bool switch_sync_protocol_supported(SwitchSyncProtocol proto);
bool switch_sync_normalize_url(SwitchSyncProtocol proto, const char *raw, char *out, size_t cap);
bool switch_webdav_normalize_url(const char *raw, char *out, size_t cap);
bool switch_webdav_normalize_remote_dir(const char *raw, char *out, size_t cap);
bool switch_webdav_validate_url(const char *url);
bool switch_webdav_is_safe_rel_path(const char *path);
bool switch_webdav_extract_xml_text(const char *start, const char *end,
                                    const char *local_name, char *out, size_t cap);
bool switch_webdav_href_is_self(const char *remote_url, const char *href);
bool switch_webdav_conflict_path(const char *local_path, time_t now, char *out, size_t cap);

/* Network operations (return 0 on success, -1 on error, -2 on user cancel) */
int switch_webdav_test_connection(const SwitchWebDavConfig *cfg, SwitchProgress progress,
                                  char *status, int cap);
int switch_webdav_sync_game(const char *root, const char *game_name, const char *remote_id,
                            SwitchProgress progress, char *status, int cap);

#endif
