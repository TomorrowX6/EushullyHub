#ifndef EUSHULLY_SWITCH_WEBDAV_SYNC_H
#define EUSHULLY_SWITCH_WEBDAV_SYNC_H

#include "switch_host.h"
#include <stdbool.h>
#include <stddef.h>
#include <time.h>

typedef struct {
    bool enabled;
    bool auto_sync;
    char url[512];
    char username[128];
    char password[128];
    char remote_dir[128];
} SwitchWebDavConfig;

void switch_webdav_defaults(SwitchWebDavConfig *cfg);
bool switch_webdav_config_load(const char *root, SwitchWebDavConfig *cfg);
bool switch_webdav_config_save(const char *root, const SwitchWebDavConfig *cfg);

/* Pure validation & parsing helpers (also verified by host unit tests) */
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
