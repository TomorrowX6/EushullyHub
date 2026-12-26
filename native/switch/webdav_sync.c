#if !defined(_POSIX_C_SOURCE) && !defined(_GNU_SOURCE) && !defined(_DEFAULT_SOURCE) && !defined(__NEWLIB__)
#define _POSIX_C_SOURCE 200809L
#endif

#include "webdav_sync.h"

#include <ctype.h>
#include <curl/curl.h>
#include <dirent.h>
#include <errno.h>
#include <inttypes.h>
#include <limits.h>
#include <stdio.h>
#include <stdlib.h>
#include <string.h>
#include <strings.h>
#include <sys/stat.h>
#include <unistd.h>

#ifdef __SWITCH__
#include <switch.h>
#endif

enum {
    WEBDAV_MAX_DEPTH = 8,
    WEBDAV_XML_LIMIT = 512 * 1024,
    WEBDAV_URL_CAP = 1024,
};

/* ---------- Filesystem Helpers ---------- */

static bool make_dir_p(const char *dir)
{
    if (!dir || !*dir)
        return false;
    char buf[PATH_MAX];
    int n = snprintf(buf, sizeof(buf), "%s", dir);
    if (n <= 0 || (size_t)n >= sizeof(buf))
        return false;
    for (char *p = buf + 1; *p; ++p) {
        if (*p == '/') {
            *p = '\0';
            struct stat st;
            if (mkdir(buf, 0755) != 0 && !(errno == EEXIST && stat(buf, &st) == 0 && S_ISDIR(st.st_mode)))
                return false;
            *p = '/';
        }
    }
    struct stat st;
    return mkdir(buf, 0755) == 0 || (errno == EEXIST && stat(buf, &st) == 0 && S_ISDIR(st.st_mode));
}

static bool atomic_replace_file(const char *src_tmp, const char *dst)
{
    char old[PATH_MAX];
    int n = snprintf(old, sizeof(old), "%s.old", dst);
    if (n <= 0 || (size_t)n >= sizeof(old))
        return false;
    struct stat st;
    bool had_dst = (stat(dst, &st) == 0);
    if (had_dst) {
        if (!S_ISREG(st.st_mode))
            return false;
        (void)unlink(old);
        if (rename(dst, old) != 0)
            return false;
    }
    if (rename(src_tmp, dst) != 0) {
        if (had_dst)
            (void)rename(old, dst);
        return false;
    }
    if (had_dst)
        (void)unlink(old);
    return true;
}

static bool copy_file_bytes(const char *src, const char *dst)
{
    FILE *in = fopen(src, "rb");
    if (!in)
        return false;
    FILE *out = fopen(dst, "wb");
    if (!out) {
        fclose(in);
        return false;
    }
    unsigned char buf[16384];
    bool ok = true;
    for (;;) {
        size_t rd = fread(buf, 1, sizeof(buf), in);
        if (rd > 0 && fwrite(buf, 1, rd, out) != rd) {
            ok = false;
            break;
        }
        if (rd < sizeof(buf)) {
            if (ferror(in))
                ok = false;
            break;
        }
    }
    if (fclose(out) != 0)
        ok = false;
    fclose(in);
    if (!ok)
        (void)unlink(dst);
    return ok;
}

/* ---------- Config Persistence (webdav.ini) ---------- */

void switch_webdav_defaults(SwitchWebDavConfig *cfg)
{
    if (!cfg)
        return;
    memset(cfg, 0, sizeof(*cfg));
    cfg->protocol = SWITCH_SYNC_WEBDAV;
    cfg->auto_sync = true;
    cfg->tls_insecure = false;
    snprintf(cfg->remote_dir, sizeof(cfg->remote_dir), "/EushullyHub/Saves");
}

const char *switch_sync_protocol_id(SwitchSyncProtocol proto)
{
    switch (proto) {
    case SWITCH_SYNC_SMB:  return "smb";
    case SWITCH_SYNC_SFTP: return "sftp";
    case SWITCH_SYNC_FTP:  return "ftp";
    case SWITCH_SYNC_NFS:  return "nfs";
    case SWITCH_SYNC_WEBDAV:
    default:               return "webdav";
    }
}

SwitchSyncProtocol switch_sync_protocol_from_id(const char *id)
{
    if (!id || !*id)
        return SWITCH_SYNC_WEBDAV;
    if (!strcasecmp(id, "smb") || !strcasecmp(id, "smb2") || !strcasecmp(id, "smb3"))
        return SWITCH_SYNC_SMB;
    if (!strcasecmp(id, "sftp") || !strcasecmp(id, "ssh"))
        return SWITCH_SYNC_SFTP;
    if (!strcasecmp(id, "ftp") || !strcasecmp(id, "ftps") || !strcasecmp(id, "ftpes"))
        return SWITCH_SYNC_FTP;
    if (!strcasecmp(id, "nfs") || !strcasecmp(id, "nfs3") || !strcasecmp(id, "nfs4"))
        return SWITCH_SYNC_NFS;
    return SWITCH_SYNC_WEBDAV;
}

SwitchSyncProtocol switch_sync_protocol_from_url(const char *url)
{
    if (!url)
        return SWITCH_SYNC_WEBDAV;
    while (*url && isspace((unsigned char)*url))
        ++url;
    if (!strncasecmp(url, "smb://", 6))
        return SWITCH_SYNC_SMB;
    if (!strncasecmp(url, "sftp://", 7))
        return SWITCH_SYNC_SFTP;
    if (!strncasecmp(url, "ftp://", 6) || !strncasecmp(url, "ftps://", 7) || !strncasecmp(url, "ftpes://", 8))
        return SWITCH_SYNC_FTP;
    if (!strncasecmp(url, "nfs://", 6))
        return SWITCH_SYNC_NFS;
    return SWITCH_SYNC_WEBDAV;
}

bool switch_sync_protocol_supported(SwitchSyncProtocol proto)
{
    return proto == SWITCH_SYNC_WEBDAV;
}

static bool config_path(const char *root, char out[PATH_MAX])
{
    int n = snprintf(out, PATH_MAX, "%s/webdav.ini", root);
    return n > 0 && (size_t)n < PATH_MAX;
}

bool switch_webdav_config_load(const char *root, SwitchWebDavConfig *cfg)
{
    if (!root || !cfg)
        return false;
    switch_webdav_defaults(cfg);
    char path[PATH_MAX];
    if (!config_path(root, path))
        return false;
    FILE *fp = fopen(path, "rb");
    if (!fp)
        return errno == ENOENT;
    bool has_protocol = false;
    char line[640];
    while (fgets(line, sizeof(line), fp)) {
        line[strcspn(line, "\r\n")] = '\0';
        char *eq = strchr(line, '=');
        if (!eq)
            continue;
        *eq = '\0';
        const char *k = line;
        const char *v = eq + 1;
        if (strcmp(k, "protocol") == 0) {
            cfg->protocol = switch_sync_protocol_from_id(v);
            has_protocol = true;
        }
        else if (strcmp(k, "enabled") == 0) cfg->enabled = (strcmp(v, "1") == 0);
        else if (strcmp(k, "auto_sync") == 0) cfg->auto_sync = (strcmp(v, "1") == 0);
        else if (strcmp(k, "tls_insecure") == 0) cfg->tls_insecure = (strcmp(v, "1") == 0);
        else if (strcmp(k, "url") == 0) snprintf(cfg->url, sizeof(cfg->url), "%s", v);
        else if (strcmp(k, "username") == 0) snprintf(cfg->username, sizeof(cfg->username), "%s", v);
        else if (strcmp(k, "password") == 0) snprintf(cfg->password, sizeof(cfg->password), "%s", v);
        else if (strcmp(k, "remote_dir") == 0 && *v) snprintf(cfg->remote_dir, sizeof(cfg->remote_dir), "%s", v);
    }
    fclose(fp);
    if (!has_protocol && cfg->url[0])
        cfg->protocol = switch_sync_protocol_from_url(cfg->url);
    return true;
}

bool switch_webdav_config_save(const char *root, const SwitchWebDavConfig *cfg)
{
    if (!root || !cfg || !make_dir_p(root))
        return false;
    char path[PATH_MAX], tmp[PATH_MAX];
    if (!config_path(root, path))
        return false;
    int tn = snprintf(tmp, sizeof(tmp), "%s.new", path);
    if (tn <= 0 || (size_t)tn >= sizeof(tmp))
        return false;
    FILE *fp = fopen(tmp, "wb");
    if (!fp)
        return false;
    int written = fprintf(fp,
                          "protocol=%s\nenabled=%d\nauto_sync=%d\ntls_insecure=%d\nurl=%s\nusername=%s\npassword=%s\nremote_dir=%s\n",
                          switch_sync_protocol_id(cfg->protocol),
                          cfg->enabled ? 1 : 0, cfg->auto_sync ? 1 : 0, cfg->tls_insecure ? 1 : 0,
                          cfg->url, cfg->username, cfg->password,
                          cfg->remote_dir[0] ? cfg->remote_dir : "/EushullyHub/Saves");
    bool ok = (written > 0 && fclose(fp) == 0);
    if (!ok || !atomic_replace_file(tmp, path)) {
        (void)unlink(tmp);
        return false;
    }
    return true;
}

/* ---------- Pure Validation & XML / Path Helpers ---------- */

static void trim_inplace(char *s)
{
    if (!s || !*s)
        return;
    char *start = s;
    while (*start && isspace((unsigned char)*start))
        ++start;
    if (start != s)
        memmove(s, start, strlen(start) + 1);
    size_t len = strlen(s);
    while (len > 0 && isspace((unsigned char)s[len - 1]))
        s[--len] = '\0';
}

bool switch_sync_normalize_url(SwitchSyncProtocol proto, const char *raw, char *out, size_t cap)
{
    if (!out || cap == 0)
        return false;
    out[0] = '\0';
    if (!raw || !switch_sync_protocol_supported(proto))
        return false;
    char tmp[512];
    int n = snprintf(tmp, sizeof(tmp), "%s", raw);
    if (n < 0 || (size_t)n >= sizeof(tmp))
        return false;
    trim_inplace(tmp);
    if (!tmp[0])
        return true;
    const char *sep = strstr(tmp, "://");
    int wn;
    if (sep) {
        size_t slen = (size_t)(sep - tmp);
        if (!((slen == 4 && strncasecmp(tmp, "http", 4) == 0) ||
              (slen == 5 && strncasecmp(tmp, "https", 5) == 0)))
            return false;
        wn = snprintf(out, cap, "%s", tmp);
    } else {
        wn = snprintf(out, cap, "https://%s", tmp);
    }
    if (wn < 0 || (size_t)wn >= cap) {
        out[0] = '\0';
        return false;
    }
    size_t len = (size_t)wn;
    while (len > 0 && out[len - 1] == '/') {
        if (len >= 3 && out[len - 2] == '/' && out[len - 3] == ':')
            break;
        out[--len] = '\0';
    }
    if (!switch_webdav_validate_url(out)) {
        out[0] = '\0';
        return false;
    }
    return true;
}

bool switch_webdav_normalize_url(const char *raw, char *out, size_t cap)
{
    return switch_sync_normalize_url(SWITCH_SYNC_WEBDAV, raw, out, cap);
}

bool switch_webdav_normalize_remote_dir(const char *raw, char *out, size_t cap)
{
    if (!out || cap == 0)
        return false;
    out[0] = '\0';
    if (!raw || !*raw)
        return true;
    char copy[256];
    int n = snprintf(copy, sizeof(copy), "%s", raw);
    if (n < 0 || (size_t)n >= sizeof(copy))
        return false;
    for (char *p = copy; *p; ++p) {
        if (*p == '\\')
            *p = '/';
    }
    size_t pos = 0;
    char *saveptr = NULL;
    for (char *tok = strtok_r(copy, "/", &saveptr); tok; tok = strtok_r(NULL, "/", &saveptr)) {
        trim_inplace(tok);
        if (!*tok || strcmp(tok, ".") == 0 || strcmp(tok, "..") == 0)
            continue;
        int wn = snprintf(out + pos, cap - pos, "/%s", tok);
        if (wn < 0 || (size_t)wn >= cap - pos) {
            out[0] = '\0';
            return false;
        }
        pos += (size_t)wn;
    }
    return true;
}

bool switch_webdav_validate_url(const char *url)
{
    if (!url || !*url)
        return false;
    const char *rest = NULL;
    if (strncasecmp(url, "https://", 8) == 0)
        rest = url + 8;
    else if (strncasecmp(url, "http://", 7) == 0)
        rest = url + 7;
    else
        return false;
    if (!*rest || *rest == '/' || *rest == '?' || *rest == '#')
        return false;
    for (const unsigned char *p = (const unsigned char *)url; *p; ++p) {
        if (*p <= 0x20 || *p >= 0x7Fu)
            return false;
    }
    return true;
}

bool switch_webdav_is_safe_rel_path(const char *path)
{
    if (!path || !*path || path[0] == '/' || path[0] == '.')
        return false;
    const char *p = path;
    while (*p) {
        const char *slash = strchr(p, '/');
        size_t seg_len = slash ? (size_t)(slash - p) : strlen(p);
        if (seg_len == 0)
            return false;
        if ((seg_len == 1 && p[0] == '.') || (seg_len == 2 && p[0] == '.' && p[1] == '.') || p[0] == '.')
            return false;
        for (size_t i = 0; i < seg_len; ++i) {
            unsigned char ch = (unsigned char)p[i];
            if (ch < 0x20 || ch == '\\')
                return false;
        }
        if (!slash)
            break;
        p = slash + 1;
    }
    return true;
}

static const char *find_xml_tag_open(const char *xml, const char *end,
                                     const char *local_name, const char **after_open)
{
    size_t nlen = strlen(local_name);
    for (const char *p = xml; p < end; ++p) {
        if (*p != '<' || p + 1 >= end || p[1] == '/' || p[1] == '?' || p[1] == '!')
            continue;
        const char *name_start = p + 1;
        const char *q = name_start;
        while (q < end && *q != '>' && *q != ' ' && *q != '\t' && *q != '\r' && *q != '\n' && *q != '/')
            ++q;
        const char *colon = memchr(name_start, ':', (size_t)(q - name_start));
        const char *loc = colon ? colon + 1 : name_start;
        size_t loc_len = (size_t)(q - loc);
        if (loc_len == nlen && strncasecmp(loc, local_name, nlen) == 0) {
            const char *gt = memchr(q, '>', (size_t)(end - q));
            if (!gt)
                return NULL;
            if (after_open)
                *after_open = gt + 1;
            return p;
        }
    }
    return NULL;
}

static const char *find_xml_tag_close(const char *xml, const char *end,
                                      const char *local_name, const char **after_close)
{
    size_t nlen = strlen(local_name);
    for (const char *p = xml; p + 2 < end; ++p) {
        if (p[0] != '<' || p[1] != '/')
            continue;
        const char *name_start = p + 2;
        const char *q = name_start;
        while (q < end && *q != '>' && *q != ' ' && *q != '\t' && *q != '\r' && *q != '\n')
            ++q;
        const char *colon = memchr(name_start, ':', (size_t)(q - name_start));
        const char *loc = colon ? colon + 1 : name_start;
        size_t loc_len = (size_t)(q - loc);
        if (loc_len == nlen && strncasecmp(loc, local_name, nlen) == 0) {
            const char *gt = memchr(q, '>', (size_t)(end - q));
            if (!gt)
                return NULL;
            if (after_close)
                *after_close = gt + 1;
            return p;
        }
    }
    return NULL;
}

bool switch_webdav_extract_xml_text(const char *start, const char *end,
                                    const char *local_name, char *out, size_t cap)
{
    if (!start || !end || end < start || !local_name || !out || cap == 0)
        return false;
    out[0] = '\0';
    const char *inner = NULL;
    if (!find_xml_tag_open(start, end, local_name, &inner))
        return false;
    const char *close = find_xml_tag_close(inner, end, local_name, NULL);
    if (!close || close < inner)
        return false;
    while (inner < close && (*inner == ' ' || *inner == '\t' || *inner == '\r' || *inner == '\n'))
        ++inner;
    while (close > inner && (close[-1] == ' ' || close[-1] == '\t' || close[-1] == '\r' || close[-1] == '\n'))
        --close;

    size_t len = 0;
    const char *p = inner;
    while (p < close && len + 1 < cap) {
        if (*p == '&') {
            size_t rem = (size_t)(close - p);
            if (rem >= 5 && memcmp(p, "&amp;", 5) == 0) { out[len++] = '&'; p += 5; continue; }
            if (rem >= 6 && memcmp(p, "&apos;", 6) == 0) { out[len++] = '\''; p += 6; continue; }
            if (rem >= 6 && memcmp(p, "&quot;", 6) == 0) { out[len++] = '"'; p += 6; continue; }
            if (rem >= 4 && memcmp(p, "&lt;", 4) == 0) { out[len++] = '<'; p += 4; continue; }
            if (rem >= 4 && memcmp(p, "&gt;", 4) == 0) { out[len++] = '>'; p += 4; continue; }
            if (rem >= 4 && p[1] == '#') {
                const char *semi = memchr(p + 2, ';', rem - 2 > 10 ? 10 : rem - 2);
                if (semi && semi > p + 2) {
                    bool is_hex = (p[2] == 'x' || p[2] == 'X');
                    const char *d = is_hex ? p + 3 : p + 2;
                    unsigned long cp = 0;
                    bool valid = (d < semi);
                    for (; d < semi; ++d) {
                        unsigned digit = 0;
                        if (*d >= '0' && *d <= '9') digit = (unsigned)(*d - '0');
                        else if (is_hex && *d >= 'a' && *d <= 'f') digit = (unsigned)(*d - 'a' + 10);
                        else if (is_hex && *d >= 'A' && *d <= 'F') digit = (unsigned)(*d - 'A' + 10);
                        else { valid = false; break; }
                        cp = cp * (is_hex ? 16u : 10u) + digit;
                        if (cp > 0x7Fu) { valid = false; break; }
                    }
                    if (valid && cp >= 1u && cp <= 0x7Fu) {
                        out[len++] = (char)cp;
                        p = semi + 1;
                        continue;
                    }
                }
            }
        }
        out[len++] = *p++;
    }
    out[len] = '\0';
    return len > 0;
}

static void url_path_tail(const char *url, char *out, size_t cap)
{
    if (!out || cap == 0)
        return;
    const char *p = strstr(url, "://");
    if (p) {
        p = strchr(p + 3, '/');
        if (!p) p = "";
    } else {
        p = url;
    }
    size_t len = strlen(p);
    while (len > 0 && p[len - 1] == '/')
        --len;
    if (len >= cap)
        len = cap - 1;
    memcpy(out, p, len);
    out[len] = '\0';
}

static bool percent_decode_path(const char *raw, char *out, size_t cap)
{
    if (!raw || !out || cap == 0)
        return false;
    size_t len = 0;
    for (const char *p = raw; *p; ++p) {
        if (len + 1 >= cap)
            return false;
        if (*p == '%' && isxdigit((unsigned char)p[1]) && isxdigit((unsigned char)p[2])) {
            unsigned hi = (unsigned)(isdigit((unsigned char)p[1]) ? p[1] - '0' : tolower((unsigned char)p[1]) - 'a' + 10);
            unsigned lo = (unsigned)(isdigit((unsigned char)p[2]) ? p[2] - '0' : tolower((unsigned char)p[2]) - 'a' + 10);
            unsigned byte = (hi << 4) | lo;
            if (byte == 0)
                return false;
            out[len++] = (char)byte;
            p += 2;
        } else {
            out[len++] = *p;
        }
    }
    while (len > 0 && out[len - 1] == '/')
        --len;
    out[len] = '\0';
    return true;
}

bool switch_webdav_href_is_self(const char *remote_url, const char *href)
{
    if (!remote_url || !href)
        return false;
    char self_raw[WEBDAV_URL_CAP], href_raw[WEBDAV_URL_CAP];
    char self_norm[WEBDAV_URL_CAP], href_norm[WEBDAV_URL_CAP];
    url_path_tail(remote_url, self_raw, sizeof(self_raw));
    url_path_tail(href, href_raw, sizeof(href_raw));
    if (!percent_decode_path(self_raw, self_norm, sizeof(self_norm)) ||
        !percent_decode_path(href_raw, href_norm, sizeof(href_norm)))
        return false;
    return strcasecmp(self_norm, href_norm) == 0;
}

bool switch_webdav_conflict_path(const char *local_path, time_t now, char *out, size_t cap)
{
    if (!local_path || !*local_path || !out || cap == 0)
        return false;
    struct tm tm_buf;
    struct tm *tm_ptr = gmtime_r(&now, &tm_buf);
    char stamp[80];
    if (tm_ptr)
        snprintf(stamp, sizeof(stamp), "%04d%02d%02d-%02d%02d%02d",
                 tm_ptr->tm_year + 1900, tm_ptr->tm_mon + 1, tm_ptr->tm_mday,
                 tm_ptr->tm_hour, tm_ptr->tm_min, tm_ptr->tm_sec);
    else
        snprintf(stamp, sizeof(stamp), "%lld", (long long)now);

    const char *slash = strrchr(local_path, '/');
    const char *base = slash ? slash + 1 : local_path;
    const char *dot = strrchr(base, '.');
    int n;
    if (dot && dot > base) {
        size_t prefix_len = (size_t)(dot - local_path);
        n = snprintf(out, cap, "%.*s.conflict-%s%s", (int)prefix_len, local_path, stamp, dot);
    } else {
        n = snprintf(out, cap, "%s.conflict-%s", local_path, stamp);
    }
    return n > 0 && (size_t)n < cap;
}

/* ---------- Curl Primitives ---------- */

typedef struct {
    SwitchProgress progress;
    bool cancelled;
} DavContext;

typedef struct {
    char *buf;
    size_t len;
    size_t cap;
    size_t limit;
    DavContext *ctx;
} XmlBuf;

static int dav_xfer_cb(void *ud, curl_off_t dltotal, curl_off_t dlnow,
                       curl_off_t ultotal, curl_off_t ulnow)
{
    (void)dltotal; (void)dlnow; (void)ultotal; (void)ulnow;
    DavContext *ctx = ud;
    if (ctx && ctx->progress && ctx->progress(0, 0)) {
        ctx->cancelled = true;
        return 1;
    }
    return 0;
}

static size_t discard_write(void *ptr, size_t size, size_t nmemb, void *ud)
{
    (void)ptr;
    DavContext *ctx = ud;
    if (ctx && ctx->cancelled)
        return 0;
    return size * nmemb;
}

static size_t xml_write_cb(void *ptr, size_t size, size_t nmemb, void *ud)
{
    XmlBuf *xb = ud;
    size_t n = size * nmemb;
    if ((xb->ctx && xb->ctx->cancelled) || xb->len + n > xb->limit)
        return 0;
    if (xb->len + n + 1 > xb->cap) {
        size_t next = xb->cap ? xb->cap * 2 : 8192;
        while (next < xb->len + n + 1)
            next *= 2;
        if (next > xb->limit + 1)
            next = xb->limit + 1;
        char *grown = realloc(xb->buf, next);
        if (!grown)
            return 0;
        xb->buf = grown;
        xb->cap = next;
    }
    memcpy(xb->buf + xb->len, ptr, n);
    xb->len += n;
    xb->buf[xb->len] = '\0';
    return n;
}

typedef struct {
    FILE *fp;
    DavContext *ctx;
} FileDownload;

static size_t file_dl_write_cb(void *ptr, size_t size, size_t nmemb, void *ud)
{
    FileDownload *fd = ud;
    if (fd->ctx && fd->ctx->cancelled)
        return 0;
    return fwrite(ptr, size, nmemb, fd->fp);
}

static void configure_curl(CURL *curl, const SwitchWebDavConfig *cfg, DavContext *ctx)
{
    curl_easy_setopt(curl, CURLOPT_USERAGENT, "EushullyHub-Switch/1.0");
    curl_easy_setopt(curl, CURLOPT_NOSIGNAL, 1L);
    curl_easy_setopt(curl, CURLOPT_FOLLOWLOCATION, 1L);
    curl_easy_setopt(curl, CURLOPT_MAXREDIRS, 5L);
    curl_easy_setopt(curl, CURLOPT_CONNECTTIMEOUT, 10L);
    curl_easy_setopt(curl, CURLOPT_TIMEOUT, 25L);
    curl_easy_setopt(curl, CURLOPT_SSL_VERIFYPEER, cfg->tls_insecure ? 0L : 1L);
    curl_easy_setopt(curl, CURLOPT_SSL_VERIFYHOST, cfg->tls_insecure ? 0L : 2L);
    curl_easy_setopt(curl, CURLOPT_NOPROGRESS, 0L);
    curl_easy_setopt(curl, CURLOPT_XFERINFOFUNCTION, dav_xfer_cb);
    curl_easy_setopt(curl, CURLOPT_XFERINFODATA, ctx);
    if (cfg->username[0]) {
        curl_easy_setopt(curl, CURLOPT_HTTPAUTH, CURLAUTH_BASIC);
        curl_easy_setopt(curl, CURLOPT_USERNAME, cfg->username);
        curl_easy_setopt(curl, CURLOPT_PASSWORD, cfg->password);
    }
}

static bool append_escaped_segment(CURL *curl, char *url, size_t cap, const char *seg, size_t seg_len)
{
    if (!seg || seg_len == 0)
        return true;
    char *esc = curl_easy_escape(curl, seg, (int)seg_len);
    if (!esc)
        return false;
    size_t cur = strlen(url);
    int n = snprintf(url + cur, cap - cur, "/%s", esc);
    curl_free(esc);
    return n > 0 && cur + (size_t)n < cap;
}

static void webdav_mkcol(CURL *curl, DavContext *ctx, const char *url)
{
    if (ctx && ctx->cancelled)
        return;
    curl_easy_setopt(curl, CURLOPT_URL, url);
    curl_easy_setopt(curl, CURLOPT_CUSTOMREQUEST, "MKCOL");
    curl_easy_setopt(curl, CURLOPT_HTTPHEADER, NULL);
    curl_easy_setopt(curl, CURLOPT_UPLOAD, 0L);
    curl_easy_setopt(curl, CURLOPT_WRITEFUNCTION, discard_write);
    curl_easy_setopt(curl, CURLOPT_WRITEDATA, ctx);
    (void)curl_easy_perform(curl);
    curl_easy_setopt(curl, CURLOPT_CUSTOMREQUEST, NULL);
}

static bool build_remote_base(CURL *curl, DavContext *ctx, const SwitchWebDavConfig *cfg,
                              const char *game_key, bool create_cols, char out[WEBDAV_URL_CAP])
{
    if (!curl || !cfg || !switch_webdav_validate_url(cfg->url))
        return false;
    size_t ulen = strlen(cfg->url);
    while (ulen > 0 && cfg->url[ulen - 1] == '/')
        --ulen;
    if (ulen == 0 || ulen >= WEBDAV_URL_CAP)
        return false;
    memcpy(out, cfg->url, ulen);
    out[ulen] = '\0';

    const char *p = cfg->remote_dir[0] ? cfg->remote_dir : "/EushullyHub/Saves";
    while (*p) {
        while (*p == '/')
            ++p;
        if (!*p)
            break;
        const char *slash = strchr(p, '/');
        size_t slen = slash ? (size_t)(slash - p) : strlen(p);
        if (!append_escaped_segment(curl, out, WEBDAV_URL_CAP, p, slen))
            return false;
        if (create_cols)
            webdav_mkcol(curl, ctx, out);
        p += slen;
    }

    if (game_key && *game_key) {
        if (!append_escaped_segment(curl, out, WEBDAV_URL_CAP, game_key, strlen(game_key)))
            return false;
        if (create_cols)
            webdav_mkcol(curl, ctx, out);
    }
    return true;
}

static bool upload_file(CURL *curl, DavContext *ctx, const char *local_path, const char *remote_url)
{
    if (ctx && ctx->cancelled)
        return false;
    struct stat st;
    if (stat(local_path, &st) != 0 || !S_ISREG(st.st_mode))
        return false;
    FILE *fp = fopen(local_path, "rb");
    if (!fp)
        return false;
    curl_easy_setopt(curl, CURLOPT_URL, remote_url);
    curl_easy_setopt(curl, CURLOPT_CUSTOMREQUEST, NULL);
    curl_easy_setopt(curl, CURLOPT_HTTPHEADER, NULL);
    curl_easy_setopt(curl, CURLOPT_UPLOAD, 1L);
    curl_easy_setopt(curl, CURLOPT_READDATA, fp);
    curl_easy_setopt(curl, CURLOPT_INFILESIZE_LARGE, (curl_off_t)st.st_size);
    curl_easy_setopt(curl, CURLOPT_WRITEFUNCTION, discard_write);
    curl_easy_setopt(curl, CURLOPT_WRITEDATA, ctx);
    CURLcode res = curl_easy_perform(curl);
    long code = 0;
    curl_easy_getinfo(curl, CURLINFO_RESPONSE_CODE, &code);
    fclose(fp);
    curl_easy_setopt(curl, CURLOPT_UPLOAD, 0L);
    return !(ctx && ctx->cancelled) && res == CURLE_OK && code >= 200 && code < 300;
}

static bool download_file(CURL *curl, DavContext *ctx, const char *remote_url, const char *local_path)
{
    if (ctx && ctx->cancelled)
        return false;
    char tmp[PATH_MAX];
    int tn = snprintf(tmp, sizeof(tmp), "%s.webdav.tmp", local_path);
    if (tn <= 0 || (size_t)tn >= sizeof(tmp))
        return false;
    FILE *fp = fopen(tmp, "wb");
    if (!fp)
        return false;
    FileDownload fd = {.fp = fp, .ctx = ctx};
    curl_easy_setopt(curl, CURLOPT_URL, remote_url);
    curl_easy_setopt(curl, CURLOPT_CUSTOMREQUEST, NULL);
    curl_easy_setopt(curl, CURLOPT_HTTPHEADER, NULL);
    curl_easy_setopt(curl, CURLOPT_UPLOAD, 0L);
    curl_easy_setopt(curl, CURLOPT_HTTPGET, 1L);
    curl_easy_setopt(curl, CURLOPT_WRITEFUNCTION, file_dl_write_cb);
    curl_easy_setopt(curl, CURLOPT_WRITEDATA, &fd);
    CURLcode res = curl_easy_perform(curl);
    long code = 0;
    curl_easy_getinfo(curl, CURLINFO_RESPONSE_CODE, &code);
    bool close_ok = (fclose(fp) == 0);
    if ((ctx && ctx->cancelled) || res != CURLE_OK || !close_ok || code < 200 || code >= 300) {
        (void)unlink(tmp);
        return false;
    }
    if (!atomic_replace_file(tmp, local_path)) {
        (void)unlink(tmp);
        return false;
    }
    return true;
}

/* ---------- Sync State & Conflict-Preserving Two-Way Sync ---------- */

typedef struct {
    char rel[256];
    int64_t local_size;
    int64_t local_mtime;
    char etag[96];
} SyncStateEntry;

typedef struct {
    SyncStateEntry *items;
    size_t count;
    size_t cap;
} SyncState;

static void sync_state_free(SyncState *st)
{
    free(st->items);
    st->items = NULL;
    st->count = 0;
    st->cap = 0;
}

static SyncStateEntry *sync_state_find(SyncState *st, const char *rel)
{
    for (size_t i = 0; i < st->count; ++i)
        if (strcasecmp(st->items[i].rel, rel) == 0)
            return &st->items[i];
    return NULL;
}

static void sync_state_upsert(SyncState *st, const char *rel, int64_t sz, int64_t mt, const char *etag)
{
    SyncStateEntry *e = sync_state_find(st, rel);
    if (!e) {
        if (st->count == st->cap) {
            size_t next = st->cap ? st->cap * 2 : 32;
            SyncStateEntry *grown = realloc(st->items, next * sizeof(*grown));
            if (!grown)
                return;
            st->items = grown;
            st->cap = next;
        }
        e = &st->items[st->count++];
        memset(e, 0, sizeof(*e));
        snprintf(e->rel, sizeof(e->rel), "%s", rel);
    }
    e->local_size = sz;
    e->local_mtime = mt;
    snprintf(e->etag, sizeof(e->etag), "%s", etag ? etag : "");
}

static void sync_state_load(const char *save_dir, SyncState *st)
{
    char path[PATH_MAX];
    int n = snprintf(path, sizeof(path), "%s/.webdav_sync_state", save_dir);
    if (n <= 0 || (size_t)n >= sizeof(path))
        return;
    FILE *fp = fopen(path, "rb");
    if (!fp)
        return;
    char line[512];
    while (fgets(line, sizeof(line), fp)) {
        line[strcspn(line, "\r\n")] = '\0';
        char *t1 = strchr(line, '\t');
        if (!t1) continue;
        *t1 = '\0';
        char *t2 = strchr(t1 + 1, '\t');
        if (!t2) continue;
        *t2 = '\0';
        char *t3 = strchr(t2 + 1, '\t');
        if (!t3) continue;
        *t3 = '\0';
        long long sz = strtoll(t1 + 1, NULL, 10);
        long long mt = strtoll(t2 + 1, NULL, 10);
        sync_state_upsert(st, line, (int64_t)sz, (int64_t)mt, t3 + 1);
    }
    fclose(fp);
}

static void sync_state_save(const char *save_dir, const SyncState *st)
{
    char path[PATH_MAX], tmp[PATH_MAX];
    int n = snprintf(path, sizeof(path), "%s/.webdav_sync_state", save_dir);
    if (n <= 0 || (size_t)n >= sizeof(path))
        return;
    int tn = snprintf(tmp, sizeof(tmp), "%s.new", path);
    if (tn <= 0 || (size_t)tn >= sizeof(tmp))
        return;
    FILE *fp = fopen(tmp, "wb");
    if (!fp)
        return;
    for (size_t i = 0; i < st->count; ++i) {
        fprintf(fp, "%s\t%" PRId64 "\t%" PRId64 "\t%s\n",
                st->items[i].rel, st->items[i].local_size,
                st->items[i].local_mtime, st->items[i].etag);
    }
    if (fclose(fp) == 0) {
        if (!atomic_replace_file(tmp, path))
            (void)unlink(tmp);
    } else {
        (void)unlink(tmp);
    }
}

typedef struct {
    char rel[256];
    time_t remote_mtime;
    bool has_mtime;
    char etag[96];
    bool downloaded;
    bool download_failed;
} RemoteFileInfo;

typedef struct {
    RemoteFileInfo *items;
    size_t count;
    size_t cap;
} RemoteFileList;

static void remote_list_free(RemoteFileList *list)
{
    free(list->items);
    list->items = NULL;
    list->count = 0;
    list->cap = 0;
}

static void remote_list_add(RemoteFileList *list, const char *rel, bool has_mt, time_t mt,
                            const char *etag, bool downloaded, bool failed)
{
    if (list->count == list->cap) {
        size_t next = list->cap ? list->cap * 2 : 32;
        RemoteFileInfo *grown = realloc(list->items, next * sizeof(*grown));
        if (!grown)
            return;
        list->items = grown;
        list->cap = next;
    }
    RemoteFileInfo *info = &list->items[list->count++];
    memset(info, 0, sizeof(*info));
    snprintf(info->rel, sizeof(info->rel), "%s", rel);
    info->has_mtime = has_mt;
    info->remote_mtime = mt;
    snprintf(info->etag, sizeof(info->etag), "%s", etag ? etag : "");
    info->downloaded = downloaded;
    info->download_failed = failed;
}

static const RemoteFileInfo *remote_list_find(const RemoteFileList *list, const char *rel)
{
    for (size_t i = 0; i < list->count; ++i)
        if (strcasecmp(list->items[i].rel, rel) == 0)
            return &list->items[i];
    return NULL;
}

static bool has_log_extension(const char *name)
{
    size_t len = strlen(name);
    return len >= 4 && strcasecmp(name + len - 4, ".log") == 0;
}

static void sync_download_rec(CURL *curl, DavContext *ctx, const char *remote_url,
                              const char *local_dir, const char *rel_prefix, unsigned depth,
                              SyncState *state, RemoteFileList *remote_files,
                              size_t *downloaded, size_t *conflicts, size_t *failed)
{
    if (depth > WEBDAV_MAX_DEPTH || (ctx && ctx->cancelled))
        return;

    XmlBuf xb = {.limit = WEBDAV_XML_LIMIT, .ctx = ctx};
    curl_easy_setopt(curl, CURLOPT_URL, remote_url);
    curl_easy_setopt(curl, CURLOPT_CUSTOMREQUEST, "PROPFIND");
    curl_easy_setopt(curl, CURLOPT_UPLOAD, 0L);
    struct curl_slist *hdrs = curl_slist_append(NULL, "Depth: 1");
    curl_easy_setopt(curl, CURLOPT_HTTPHEADER, hdrs);
    curl_easy_setopt(curl, CURLOPT_WRITEFUNCTION, xml_write_cb);
    curl_easy_setopt(curl, CURLOPT_WRITEDATA, &xb);
    CURLcode res = curl_easy_perform(curl);
    long code = 0;
    curl_easy_getinfo(curl, CURLINFO_RESPONSE_CODE, &code);
    curl_slist_free_all(hdrs);
    curl_easy_setopt(curl, CURLOPT_HTTPHEADER, NULL);
    curl_easy_setopt(curl, CURLOPT_CUSTOMREQUEST, NULL);

    if (res != CURLE_OK || (code != 207 && code != 200) || !xb.buf) {
        free(xb.buf);
        ++(*failed);
        return;
    }

    (void)make_dir_p(local_dir);

    const char *cur = xb.buf;
    const char *xml_end = xb.buf + xb.len;
    while (!(ctx && ctx->cancelled) && cur < xml_end) {
        const char *resp_inner = NULL;
        if (!find_xml_tag_open(cur, xml_end, "response", &resp_inner))
            break;
        const char *resp_after = NULL;
        const char *resp_close = find_xml_tag_close(resp_inner, xml_end, "response", &resp_after);
        if (!resp_close)
            break;
        cur = resp_after;

        char href[WEBDAV_URL_CAP], lastmod[96], etag[96];
        if (!switch_webdav_extract_xml_text(resp_inner, resp_close, "href", href, sizeof(href)))
            continue;
        if (switch_webdav_href_is_self(remote_url, href))
            continue;

        char href_path[WEBDAV_URL_CAP];
        url_path_tail(href, href_path, sizeof(href_path));
        const char *slash = strrchr(href_path, '/');
        const char *raw_leaf = slash ? slash + 1 : href_path;
        if (!raw_leaf[0])
            continue;

        char leaf[256];
        if (!percent_decode_path(raw_leaf, leaf, sizeof(leaf)))
            continue;
        if (!switch_webdav_is_safe_rel_path(leaf) || has_log_extension(leaf))
            continue;

        bool is_col = false;
        const char *rt_inner = NULL;
        if (find_xml_tag_open(resp_inner, resp_close, "resourcetype", &rt_inner)) {
            const char *rt_close = find_xml_tag_close(rt_inner, resp_close, "resourcetype", NULL);
            if (rt_close && find_xml_tag_open(rt_inner, rt_close, "collection", NULL))
                is_col = true;
        }
        if (!is_col && href[strlen(href) - 1] == '/')
            is_col = true;

        char child_rel[256], child_local[PATH_MAX], child_url[WEBDAV_URL_CAP];
        int rn = rel_prefix[0]
            ? snprintf(child_rel, sizeof(child_rel), "%s/%s", rel_prefix, leaf)
            : snprintf(child_rel, sizeof(child_rel), "%s", leaf);
        int ln = snprintf(child_local, sizeof(child_local), "%s/%s", local_dir, leaf);
        if (rn <= 0 || (size_t)rn >= sizeof(child_rel) || ln <= 0 || (size_t)ln >= sizeof(child_local))
            continue;
        snprintf(child_url, sizeof(child_url), "%s", remote_url);
        if (!append_escaped_segment(curl, child_url, sizeof(child_url), leaf, strlen(leaf)))
            continue;

        if (is_col) {
            (void)make_dir_p(child_local);
            sync_download_rec(curl, ctx, child_url, child_local, child_rel, depth + 1,
                              state, remote_files, downloaded, conflicts, failed);
        } else {
            etag[0] = '\0';
            (void)switch_webdav_extract_xml_text(resp_inner, resp_close, "getetag", etag, sizeof(etag));
            bool has_mt = false;
            time_t remote_mt = (time_t)-1;
            if (switch_webdav_extract_xml_text(resp_inner, resp_close, "getlastmodified", lastmod, sizeof(lastmod))) {
                remote_mt = curl_getdate(lastmod, NULL);
                has_mt = (remote_mt != (time_t)-1);
            }

            SyncStateEntry *prev = sync_state_find(state, child_rel);
            struct stat st;
            bool local_exists = (stat(child_local, &st) == 0 && S_ISREG(st.st_mode));
            bool local_changed = local_exists && (!prev ||
                prev->local_size != (int64_t)st.st_size || prev->local_mtime != (int64_t)st.st_mtime);
            bool remote_changed = !prev ||
                (etag[0] && prev->etag[0] && strcmp(prev->etag, etag) != 0) ||
                (!etag[0] && has_mt && local_exists && remote_mt > st.st_mtime + 2);

            bool should_dl = !local_exists ||
                (!local_changed && remote_changed) ||
                (local_changed && remote_changed && (!has_mt || remote_mt > st.st_mtime + 2));

            bool dl_ok = false, dl_failed = false;
            if (should_dl) {
                if (local_exists && local_changed && remote_changed) {
                    char conflict[PATH_MAX];
                    if (switch_webdav_conflict_path(child_local, time(NULL), conflict, sizeof(conflict))) {
                        if (copy_file_bytes(child_local, conflict))
                            ++(*conflicts);
                    }
                }
                if (download_file(curl, ctx, child_url, child_local)) {
                    ++(*downloaded);
                    dl_ok = true;
                    struct stat after_st;
                    if (stat(child_local, &after_st) == 0)
                        sync_state_upsert(state, child_rel, (int64_t)after_st.st_size,
                                          (int64_t)after_st.st_mtime, etag);
                } else {
                    ++(*failed);
                    dl_failed = true;
                }
            }
            remote_list_add(remote_files, child_rel, has_mt, remote_mt, etag, dl_ok, dl_failed);
        }
    }

    free(xb.buf);
}

static void sync_upload_rec(CURL *curl, DavContext *ctx, const char *local_dir,
                            const char *remote_url, const char *rel_prefix, unsigned depth,
                            SyncState *state, const RemoteFileList *remote_files,
                            size_t *uploaded, size_t *failed)
{
    if (depth > WEBDAV_MAX_DEPTH || (ctx && ctx->cancelled))
        return;
    DIR *dir = opendir(local_dir);
    if (!dir)
        return;
    struct dirent *ent;
    while (!(ctx && ctx->cancelled) && (ent = readdir(dir)) != NULL) {
        if (ent->d_name[0] == '.' || has_log_extension(ent->d_name))
            continue;
        char full[PATH_MAX], child_rel[256], child_url[WEBDAV_URL_CAP];
        int fn = snprintf(full, sizeof(full), "%s/%s", local_dir, ent->d_name);
        int rn = rel_prefix[0]
            ? snprintf(child_rel, sizeof(child_rel), "%s/%s", rel_prefix, ent->d_name)
            : snprintf(child_rel, sizeof(child_rel), "%s", ent->d_name);
        if (fn <= 0 || (size_t)fn >= sizeof(full) || rn <= 0 || (size_t)rn >= sizeof(child_rel))
            continue;
        if (!switch_webdav_is_safe_rel_path(child_rel))
            continue;
        snprintf(child_url, sizeof(child_url), "%s", remote_url);
        if (!append_escaped_segment(curl, child_url, sizeof(child_url), ent->d_name, strlen(ent->d_name)))
            continue;

        struct stat st;
        if (lstat(full, &st) != 0)
            continue;
        if (S_ISDIR(st.st_mode)) {
            webdav_mkcol(curl, ctx, child_url);
            sync_upload_rec(curl, ctx, full, child_url, child_rel, depth + 1,
                            state, remote_files, uploaded, failed);
        } else if (S_ISREG(st.st_mode)) {
            const RemoteFileInfo *rf = remote_list_find(remote_files, child_rel);
            SyncStateEntry *prev = sync_state_find(state, child_rel);
            if (rf) {
                if (rf->downloaded || rf->download_failed)
                    continue;
                bool local_unchanged = prev &&
                    prev->local_size == (int64_t)st.st_size &&
                    prev->local_mtime == (int64_t)st.st_mtime;
                if (local_unchanged)
                    continue;
                if (rf->has_mtime && st.st_mtime <= rf->remote_mtime + 2 && !prev)
                    continue;
            }
            if (upload_file(curl, ctx, full, child_url)) {
                ++(*uploaded);
                sync_state_upsert(state, child_rel, (int64_t)st.st_size, (int64_t)st.st_mtime,
                                  rf ? rf->etag : "");
            } else {
                ++(*failed);
            }
        }
    }
    closedir(dir);
}

int switch_webdav_test_connection(const SwitchWebDavConfig *cfg, SwitchProgress progress,
                                  char *status, int cap)
{
    if (!cfg) {
        if (status && cap > 0) snprintf(status, (size_t)cap, "Invalid WebDAV server URL.");
        return -1;
    }
    if (!switch_sync_protocol_supported(cfg->protocol)) {
        if (status && cap > 0) snprintf(status, (size_t)cap, "Selected sync protocol is not enabled in this build.");
        return -1;
    }
    if (!switch_webdav_validate_url(cfg->url)) {
        if (status && cap > 0) snprintf(status, (size_t)cap, "Invalid WebDAV server URL.");
        return -1;
    }
    if (progress && progress(0, 0))
        return -2;
#ifdef __SWITCH__
    if (R_FAILED(socketInitializeDefault())) {
        if (status && cap > 0) snprintf(status, (size_t)cap, "Switch network service could not start.");
        return -1;
    }
#endif
    int rc = -1;
    if (curl_global_init(CURL_GLOBAL_DEFAULT) == CURLE_OK) {
        CURL *curl = curl_easy_init();
        if (curl) {
            DavContext ctx = {.progress = progress, .cancelled = false};
            configure_curl(curl, cfg, &ctx);
            char target_url[WEBDAV_URL_CAP];
            if (!build_remote_base(curl, &ctx, cfg, NULL, false, target_url)) {
                if (status && cap > 0) snprintf(status, (size_t)cap, "Invalid WebDAV server URL.");
            } else {
                curl_easy_setopt(curl, CURLOPT_URL, target_url);
                curl_easy_setopt(curl, CURLOPT_CUSTOMREQUEST, "PROPFIND");
                struct curl_slist *hdrs = curl_slist_append(NULL, "Depth: 0");
                curl_easy_setopt(curl, CURLOPT_HTTPHEADER, hdrs);
                curl_easy_setopt(curl, CURLOPT_WRITEFUNCTION, discard_write);
                curl_easy_setopt(curl, CURLOPT_WRITEDATA, &ctx);
                CURLcode res = curl_easy_perform(curl);
                long code = 0;
                curl_easy_getinfo(curl, CURLINFO_RESPONSE_CODE, &code);
                curl_slist_free_all(hdrs);
                curl_easy_setopt(curl, CURLOPT_HTTPHEADER, NULL);
                curl_easy_setopt(curl, CURLOPT_CUSTOMREQUEST, NULL);

                if (ctx.cancelled) {
                    rc = -2;
                } else if (res != CURLE_OK) {
                    if (status && cap > 0)
                        snprintf(status, (size_t)cap, "Connection failed: %s", curl_easy_strerror(res));
                } else if (code == 404) {
                    (void)build_remote_base(curl, &ctx, cfg, NULL, true, target_url);
                    rc = ctx.cancelled ? -2 : 0;
                    if (rc == 0 && status && cap > 0)
                        snprintf(status, (size_t)cap, "Connected (created remote folder)");
                } else if ((code >= 200 && code < 300) || code == 207) {
                    rc = 0;
                    if (status && cap > 0)
                        snprintf(status, (size_t)cap, "Connected (HTTP %ld)", code);
                } else {
                    if (status && cap > 0)
                        snprintf(status, (size_t)cap, "Server returned HTTP %ld", code);
                }
            }
            curl_easy_cleanup(curl);
        }
        curl_global_cleanup();
    }
#ifdef __SWITCH__
    socketExit();
#endif
    return rc;
}

int switch_webdav_sync_game(const char *root, const char *game_name, const char *remote_id,
                            SwitchProgress progress, char *status, int cap)
{
    if (!root || !game_name || !*game_name)
        return -1;
    SwitchWebDavConfig cfg;
    if (!switch_webdav_config_load(root, &cfg) || !cfg.enabled) {
        if (status && cap > 0) snprintf(status, (size_t)cap, "WebDAV is not configured.");
        return -1;
    }
    if (!switch_sync_protocol_supported(cfg.protocol)) {
        if (status && cap > 0) snprintf(status, (size_t)cap, "Selected sync protocol is not enabled in this build.");
        return -1;
    }
    if (!switch_webdav_validate_url(cfg.url)) {
        if (status && cap > 0) snprintf(status, (size_t)cap, "WebDAV is not configured.");
        return -1;
    }
    char save_dir[PATH_MAX];
    int sn = snprintf(save_dir, sizeof(save_dir), "%s/saves/%s", root, game_name);
    if (sn <= 0 || (size_t)sn >= sizeof(save_dir) || !make_dir_p(save_dir)) {
        if (status && cap > 0) snprintf(status, (size_t)cap, "Could not open the game's save directory.");
        return -1;
    }
    if (progress && progress(0, 0))
        return -2;

#ifdef __SWITCH__
    if (R_FAILED(socketInitializeDefault())) {
        if (status && cap > 0) snprintf(status, (size_t)cap, "Switch network service could not start.");
        return -1;
    }
#endif

    int rc = -1;
    size_t downloaded = 0, uploaded = 0, conflicts = 0, failed = 0;
    if (curl_global_init(CURL_GLOBAL_DEFAULT) == CURLE_OK) {
        CURL *curl = curl_easy_init();
        if (curl) {
            DavContext ctx = {.progress = progress, .cancelled = false};
            configure_curl(curl, &cfg, &ctx);
            const char *game_key = (remote_id && *remote_id) ? remote_id : game_name;
            char base_url[WEBDAV_URL_CAP];
            if (!build_remote_base(curl, &ctx, &cfg, game_key, true, base_url)) {
                if (status && cap > 0) snprintf(status, (size_t)cap, "Invalid WebDAV server URL.");
            } else {
                SyncState state = {0};
                RemoteFileList remote_files = {0};
                sync_state_load(save_dir, &state);
                if (!ctx.cancelled)
                    sync_download_rec(curl, &ctx, base_url, save_dir, "", 0,
                                      &state, &remote_files, &downloaded, &conflicts, &failed);
                if (!ctx.cancelled && failed == 0)
                    sync_upload_rec(curl, &ctx, save_dir, base_url, "", 0,
                                    &state, &remote_files, &uploaded, &failed);
                sync_state_save(save_dir, &state);
                remote_list_free(&remote_files);
                sync_state_free(&state);
                rc = ctx.cancelled ? -2 : (failed == 0 ? 0 : -1);
            }
            curl_easy_cleanup(curl);
        }
        curl_global_cleanup();
    }
#ifdef __SWITCH__
    socketExit();
#endif

    if (status && cap > 0) {
        if (rc == -2)
            snprintf(status, (size_t)cap, "Sync canceled");
        else if (rc == 0) {
            if (conflicts > 0)
                snprintf(status, (size_t)cap, "Down %zu / Up %zu / Conflicts %zu", downloaded, uploaded, conflicts);
            else if (downloaded > 0 || uploaded > 0)
                snprintf(status, (size_t)cap, "Down %zu / Up %zu", downloaded, uploaded);
            else
                snprintf(status, (size_t)cap, "Already up to date");
        } else if (!status[0]) {
            snprintf(status, (size_t)cap, "Sync failed (%zu errors)", failed ? failed : (size_t)1);
        }
    }
    return rc;
}
