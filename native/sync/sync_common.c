#include "sync_internal.h"

#include <ctype.h>
#include <errno.h>
#include <stdio.h>
#include <stdlib.h>
#include <string.h>
#include <time.h>

#ifdef _WIN32
#include <wincrypt.h>
#else
#include <arpa/inet.h>
#include <fcntl.h>
#include <netdb.h>
#include <netinet/in.h>
#include <netinet/tcp.h>
#include <poll.h>
#include <sys/time.h>
#include <unistd.h>
#endif

void alice_sync_set_err(char *err, size_t err_cap, const char *fmt, ...)
{
    if (!err || err_cap == 0)
        return;
    if (!fmt || !*fmt) {
        err[0] = '\0';
        return;
    }
    va_list ap;
    va_start(ap, fmt);
    vsnprintf(err, err_cap, fmt, ap);
    va_end(ap);
}

bool alice_sync_is_cancelled(AliceSyncCancelFn fn, void *ctx)
{
    return fn && fn(ctx);
}

int alice_sync_strcasecmp(const char *a, const char *b)
{
    if (!a && !b) return 0;
    if (!a) return -1;
    if (!b) return 1;
    while (*a && *b) {
        int ca = tolower((unsigned char)*a);
        int cb = tolower((unsigned char)*b);
        if (ca != cb) return ca - cb;
        ++a;
        ++b;
    }
    return tolower((unsigned char)*a) - tolower((unsigned char)*b);
}

int alice_sync_strncasecmp(const char *a, const char *b, size_t n)
{
    for (size_t i = 0; i < n; ++i) {
        int ca = tolower((unsigned char)a[i]);
        int cb = tolower((unsigned char)b[i]);
        if (ca != cb) return ca - cb;
        if (ca == 0) return 0;
    }
    return 0;
}

static void trim_copy(const char *src, char *dst, size_t cap)
{
    if (!dst || cap == 0)
        return;
    dst[0] = '\0';
    if (!src)
        return;
    while (*src && isspace((unsigned char)*src))
        ++src;
    size_t len = strlen(src);
    while (len > 0 && isspace((unsigned char)src[len - 1]))
        --len;
    if (len >= cap)
        len = cap - 1;
    memcpy(dst, src, len);
    dst[len] = '\0';
}

bool alice_sync_has_crlf(const char *s)
{
    if (!s)
        return false;
    for (; *s; ++s) {
        if (*s == '\r' || *s == '\n')
            return true;
    }
    return false;
}

bool alice_sync_is_safe_segment(const char *seg)
{
    if (!seg || !*seg)
        return false;
    if (!strcmp(seg, ".") || !strcmp(seg, ".."))
        return false;
    for (const unsigned char *p = (const unsigned char *)seg; *p; ++p) {
        if (*p < 0x20 || *p == '/' || *p == '\\')
            return false;
    }
    return true;
}

bool alice_sync_is_safe_rel_path(const char *rel, bool allow_empty)
{
    if (!rel || !*rel)
        return allow_empty;
    size_t len = strlen(rel);
    if (len >= ALICE_SYNC_REL_SIZE)
        return false;
    const char *p = rel;
    while (*p == '/')
        ++p;
    if (!*p)
        return allow_empty;
    while (*p) {
        const char *slash = strchr(p, '/');
        size_t slen = slash ? (size_t)(slash - p) : strlen(p);
        if (slen == 0) {
            if (!slash || !slash[1])
                break;
            return false;
        }
        if (slen >= ALICE_SYNC_NAME_SIZE)
            return false;
        char seg[ALICE_SYNC_NAME_SIZE];
        memcpy(seg, p, slen);
        seg[slen] = '\0';
        if (!alice_sync_is_safe_segment(seg))
            return false;
        if (!slash)
            break;
        p = slash + 1;
        if (!*p)
            break;
    }
    return true;
}

void alice_sync_format_meta_tag_ex(int64_t mtime_sec, uint64_t mtime_nsec, uint64_t ino,
                                   int64_t size, char out[ALICE_SYNC_META_SIZE])
{
    if (!out)
        return;
    out[0] = '\0';
    if (mtime_sec <= 0 || size < 0)
        return;
    if (mtime_nsec != 0 || ino != 0) {
        snprintf(out, ALICE_SYNC_META_SIZE, "m:%lld.%09llu:%lld:%llu",
                 (long long)mtime_sec, (unsigned long long)mtime_nsec,
                 (long long)size, (unsigned long long)ino);
        return;
    }
    /* Guard against same-second same-size overwrites on 1-second mtime protocols (FTP/SFTP),
       matching git's racy-file window and Apple SaveSync's SyncFileStamp.isTrusted(). */
    int64_t now = (int64_t)time(NULL);
    if (mtime_sec > now - 2 && mtime_sec <= now + 2)
        return;
    snprintf(out, ALICE_SYNC_META_SIZE, "m:%lld:%lld",
             (long long)mtime_sec, (long long)size);
}

void alice_sync_format_meta_tag(int64_t mtime_sec, int64_t size, char out[ALICE_SYNC_META_SIZE])
{
    alice_sync_format_meta_tag_ex(mtime_sec, 0, 0, size, out);
}

void alice_sync_random_hex(char out[17])
{
    static const char hex[] = "0123456789abcdef";
    unsigned char rnd[8] = {0};
    bool ok = false;
#ifdef _WIN32
    HCRYPTPROV prov = 0;
    if (CryptAcquireContextA(&prov, NULL, NULL, PROV_RSA_FULL, CRYPT_VERIFYCONTEXT)) {
        ok = CryptGenRandom(prov, (DWORD)sizeof(rnd), rnd) != 0;
        CryptReleaseContext(prov, 0);
    }
#else
    FILE *fp = fopen("/dev/urandom", "rb");
    if (fp) {
        ok = fread(rnd, 1, sizeof(rnd), fp) == sizeof(rnd);
        fclose(fp);
    }
#endif
    if (!ok) {
        uint64_t seed = (uint64_t)time(NULL) ^ ((uint64_t)(uintptr_t)out << 17);
        for (int i = 0; i < 8; ++i) {
            seed = seed * 6364136223846793005ULL + 1442695040888963407ULL;
            rnd[i] = (unsigned char)(seed >> 56);
        }
    }
    for (int i = 0; i < 8; ++i) {
        out[i * 2] = hex[rnd[i] >> 4];
        out[i * 2 + 1] = hex[rnd[i] & 0x0f];
    }
    out[16] = '\0';
}

bool alice_sync_join_rel(const char *base, const char *rel, bool leading_slash, char *out, size_t cap)
{
    if (!out || cap < 2)
        return false;
    out[0] = '\0';
    size_t pos = 0;
    const char *parts[2] = {base, rel};
    for (int idx = 0; idx < 2; ++idx) {
        const char *s = parts[idx];
        if (!s || !*s)
            continue;
        while (*s == '/')
            ++s;
        while (*s) {
            const char *slash = strchr(s, '/');
            size_t slen = slash ? (size_t)(slash - s) : strlen(s);
            if (slen > 0) {
                if (slen >= ALICE_SYNC_NAME_SIZE)
                    return false;
                char seg[ALICE_SYNC_NAME_SIZE];
                memcpy(seg, s, slen);
                seg[slen] = '\0';
                if (!alice_sync_is_safe_segment(seg))
                    return false;
                bool need_slash = (pos > 0) || leading_slash;
                if (pos + (need_slash ? 1 : 0) + slen >= cap)
                    return false;
                if (need_slash)
                    out[pos++] = '/';
                memcpy(out + pos, seg, slen);
                pos += slen;
            }
            if (!slash)
                break;
            s = slash + 1;
        }
    }
    if (pos == 0 && leading_slash) {
        out[pos++] = '/';
    }
    out[pos] = '\0';
    return true;
}

bool alice_sync_entry_list_push(AliceSyncEntryList *list, const AliceSyncEntry *entry)
{
    if (!list || !entry)
        return false;
    if (list->count == list->capacity) {
        size_t next_cap = list->capacity ? list->capacity * 2 : 16;
        AliceSyncEntry *next = realloc(list->items, next_cap * sizeof(*next));
        if (!next)
            return false;
        list->items = next;
        list->capacity = next_cap;
    }
    list->items[list->count++] = *entry;
    return true;
}

void alice_sync_entry_list_free(AliceSyncEntryList *list)
{
    if (!list)
        return;
    free(list->items);
    memset(list, 0, sizeof(*list));
}

AliceSyncEntryList *alice_sync_entry_list_new(void)
{
    return calloc(1, sizeof(AliceSyncEntryList));
}

void alice_sync_entry_list_destroy(AliceSyncEntryList *list)
{
    if (!list)
        return;
    alice_sync_entry_list_free(list);
    free(list);
}

size_t alice_sync_entry_list_count(const AliceSyncEntryList *list)
{
    return list ? list->count : 0;
}

bool alice_sync_entry_list_get(const AliceSyncEntryList *list,
                               size_t index,
                               const char **out_name,
                               const char **out_rel_path,
                               bool *out_is_dir,
                               int64_t *out_size,
                               int64_t *out_mtime_sec,
                               const char **out_meta_tag)
{
    if (!list || index >= list->count)
        return false;
    const AliceSyncEntry *e = &list->items[index];
    if (out_name) *out_name = e->name;
    if (out_rel_path) *out_rel_path = e->rel_path;
    if (out_is_dir) *out_is_dir = e->is_dir;
    if (out_size) *out_size = e->size;
    if (out_mtime_sec) *out_mtime_sec = e->mtime_sec;
    if (out_meta_tag) *out_meta_tag = e->meta_tag;
    return true;
}

void alice_sync_endpoint_init(AliceSyncEndpoint *ep,
                              AliceSyncProtocol protocol,
                              const char *server_url,
                              const char *username,
                              const char *password,
                              const char *remote_path,
                              const char *smb_domain,
                              const char *ssh_private_key,
                              bool tls_insecure,
                              int timeout_ms)
{
    if (!ep)
        return;
    memset(ep, 0, sizeof(*ep));
    ep->protocol = protocol;
    if (server_url)
        snprintf(ep->server_url, sizeof(ep->server_url), "%s", server_url);
    if (username)
        snprintf(ep->username, sizeof(ep->username), "%s", username);
    if (password)
        snprintf(ep->password, sizeof(ep->password), "%s", password);
    if (remote_path)
        snprintf(ep->remote_path, sizeof(ep->remote_path), "%s", remote_path);
    if (smb_domain)
        snprintf(ep->smb_domain, sizeof(ep->smb_domain), "%s", smb_domain);
    if (ssh_private_key)
        snprintf(ep->ssh_private_key, sizeof(ep->ssh_private_key), "%s", ssh_private_key);
    ep->tls_insecure = tls_insecure;
    ep->timeout_ms = timeout_ms > 0 ? timeout_ms : ALICE_SYNC_DEFAULT_TIMEOUT_MS;
}

void alice_sync_free(void *ptr)
{
    free(ptr);
}

/* ---------------- Protocol helpers & URL normalization ---------------- */

const char *alice_sync_protocol_name(AliceSyncProtocol proto)
{
    switch (proto) {
    case ALICE_SYNC_PROTO_SMB:  return "smb";
    case ALICE_SYNC_PROTO_SFTP: return "sftp";
    case ALICE_SYNC_PROTO_FTP:  return "ftp";
    case ALICE_SYNC_PROTO_NFS:  return "nfs";
    case ALICE_SYNC_PROTO_WEBDAV:
    default:                    return "webdav";
    }
}

AliceSyncProtocol alice_sync_protocol_from_name(const char *name)
{
    if (!name || !*name)
        return ALICE_SYNC_PROTO_WEBDAV;
    if (!alice_sync_strcasecmp(name, "smb") || !alice_sync_strcasecmp(name, "smb2") || !alice_sync_strcasecmp(name, "smb3"))
        return ALICE_SYNC_PROTO_SMB;
    if (!alice_sync_strcasecmp(name, "sftp") || !alice_sync_strcasecmp(name, "ssh"))
        return ALICE_SYNC_PROTO_SFTP;
    if (!alice_sync_strcasecmp(name, "ftp") || !alice_sync_strcasecmp(name, "ftps") || !alice_sync_strcasecmp(name, "ftpes"))
        return ALICE_SYNC_PROTO_FTP;
    if (!alice_sync_strcasecmp(name, "nfs") || !alice_sync_strcasecmp(name, "nfs3") || !alice_sync_strcasecmp(name, "nfs4"))
        return ALICE_SYNC_PROTO_NFS;
    return ALICE_SYNC_PROTO_WEBDAV;
}

AliceSyncProtocol alice_sync_protocol_from_url(const char *url)
{
    if (!url)
        return ALICE_SYNC_PROTO_WEBDAV;
    while (*url && isspace((unsigned char)*url))
        ++url;
    if (!alice_sync_strncasecmp(url, "smb://", 6))
        return ALICE_SYNC_PROTO_SMB;
    if (!alice_sync_strncasecmp(url, "sftp://", 7))
        return ALICE_SYNC_PROTO_SFTP;
    if (!alice_sync_strncasecmp(url, "ftp://", 6) ||
        !alice_sync_strncasecmp(url, "ftps://", 7) ||
        !alice_sync_strncasecmp(url, "ftpes://", 8))
        return ALICE_SYNC_PROTO_FTP;
    if (!alice_sync_strncasecmp(url, "nfs://", 6))
        return ALICE_SYNC_PROTO_NFS;
    return ALICE_SYNC_PROTO_WEBDAV;
}

bool alice_sync_protocol_is_supported(AliceSyncProtocol proto)
{
    switch (proto) {
    case ALICE_SYNC_PROTO_WEBDAV:
        return true;
    case ALICE_SYNC_PROTO_SMB:
#ifdef ALICEHUB_SYNC_HAS_SMB
        return true;
#else
        return false;
#endif
    case ALICE_SYNC_PROTO_SFTP:
#ifdef ALICEHUB_SYNC_HAS_SFTP
        return true;
#else
        return false;
#endif
    case ALICE_SYNC_PROTO_FTP:
#ifdef ALICEHUB_SYNC_HAS_FTP
        return true;
#else
        return false;
#endif
    case ALICE_SYNC_PROTO_NFS:
#ifdef ALICEHUB_SYNC_HAS_NFS
        return true;
#else
        return false;
#endif
    default:
        return false;
    }
}

static int default_port_for_scheme(const char *scheme)
{
    if (!alice_sync_strcasecmp(scheme, "https")) return 443;
    if (!alice_sync_strcasecmp(scheme, "http"))  return 80;
    if (!alice_sync_strcasecmp(scheme, "smb"))   return 445;
    if (!alice_sync_strcasecmp(scheme, "sftp"))  return 22;
    if (!alice_sync_strcasecmp(scheme, "ftp"))   return 21;
    if (!alice_sync_strcasecmp(scheme, "ftpes")) return 21;
    if (!alice_sync_strcasecmp(scheme, "ftps"))  return 990;
    if (!alice_sync_strcasecmp(scheme, "nfs"))   return 2049;
    return 0;
}

static const char *default_scheme_for_proto(AliceSyncProtocol proto)
{
    switch (proto) {
    case ALICE_SYNC_PROTO_SMB:  return "smb";
    case ALICE_SYNC_PROTO_SFTP: return "sftp";
    case ALICE_SYNC_PROTO_FTP:  return "ftp";
    case ALICE_SYNC_PROTO_NFS:  return "nfs";
    case ALICE_SYNC_PROTO_WEBDAV:
    default:                    return "https";
    }
}

static bool scheme_matches_proto(AliceSyncProtocol proto, const char *scheme)
{
    switch (proto) {
    case ALICE_SYNC_PROTO_WEBDAV:
        return !alice_sync_strcasecmp(scheme, "http") || !alice_sync_strcasecmp(scheme, "https");
    case ALICE_SYNC_PROTO_SMB:
        return !alice_sync_strcasecmp(scheme, "smb");
    case ALICE_SYNC_PROTO_SFTP:
        return !alice_sync_strcasecmp(scheme, "sftp");
    case ALICE_SYNC_PROTO_FTP:
        return !alice_sync_strcasecmp(scheme, "ftp") ||
               !alice_sync_strcasecmp(scheme, "ftpes") ||
               !alice_sync_strcasecmp(scheme, "ftps");
    case ALICE_SYNC_PROTO_NFS:
        return !alice_sync_strcasecmp(scheme, "nfs");
    default:
        return false;
    }
}

bool alice_sync_parse_url(AliceSyncProtocol proto, const char *raw, AliceSyncParsedUrl *out)
{
    if (!out)
        return false;
    memset(out, 0, sizeof(*out));
    if (!raw)
        return false;

    char tmp[ALICE_SYNC_URL_SIZE];
    trim_copy(raw, tmp, sizeof(tmp));
    if (!tmp[0] || alice_sync_has_crlf(tmp))
        return false;

    /* Reject query and fragment to keep URLs canonical & safe */
    if (strchr(tmp, '?') || strchr(tmp, '#'))
        return false;

    const char *sep = strstr(tmp, "://");
    const char *rest = NULL;
    if (sep) {
        size_t slen = (size_t)(sep - tmp);
        if (slen == 0 || slen >= sizeof(out->scheme))
            return false;
        for (size_t i = 0; i < slen; ++i)
            out->scheme[i] = (char)tolower((unsigned char)tmp[i]);
        out->scheme[slen] = '\0';
        if (!scheme_matches_proto(proto, out->scheme))
            return false;
        rest = sep + 3;
    } else {
        snprintf(out->scheme, sizeof(out->scheme), "%s", default_scheme_for_proto(proto));
        rest = tmp;
    }

    const char *slash = strchr(rest, '/');
    size_t auth_len = slash ? (size_t)(slash - rest) : strlen(rest);
    if (auth_len == 0 || auth_len >= ALICE_SYNC_HOST_SIZE + 16)
        return false;

    /* Disallow userinfo@ in URL */
    if (memchr(rest, '@', auth_len) != NULL)
        return false;

    const char *host_start = rest;
    const char *host_end = rest + auth_len;
    out->port = default_port_for_scheme(out->scheme);
    out->explicit_port = false;

    if (*host_start == '[') {
        const char *rb = memchr(host_start + 1, ']', auth_len - 1);
        if (!rb || rb == host_start + 1)
            return false;
        host_start++;
        host_end = rb;
        const char *after = rb + 1;
        if (after < rest + auth_len) {
            if (*after != ':' || after + 1 >= rest + auth_len)
                return false;
            const char *pstr = after + 1;
            size_t plen = (size_t)((rest + auth_len) - pstr);
            for (size_t i = 0; i < plen; ++i) {
                if (!isdigit((unsigned char)pstr[i]))
                    return false;
            }
            long port = strtol(pstr, NULL, 10);
            if (port <= 0 || port > 65535)
                return false;
            out->port = (int)port;
            out->explicit_port = true;
        }
    } else {
        const char *colon = memchr(host_start, ':', auth_len);
        if (colon) {
            /* Multiple colons without brackets is invalid */
            if (memchr(colon + 1, ':', (size_t)((rest + auth_len) - (colon + 1))) != NULL)
                return false;
            host_end = colon;
            const char *pstr = colon + 1;
            size_t plen = (size_t)((rest + auth_len) - pstr);
            if (plen == 0)
                return false;
            for (size_t i = 0; i < plen; ++i) {
                if (!isdigit((unsigned char)pstr[i]))
                    return false;
            }
            long port = strtol(pstr, NULL, 10);
            if (port <= 0 || port > 65535)
                return false;
            out->port = (int)port;
            out->explicit_port = true;
        }
    }

    size_t hlen = (size_t)(host_end - host_start);
    if (hlen == 0 || hlen >= sizeof(out->host))
        return false;
    for (size_t i = 0; i < hlen; ++i) {
        unsigned char c = (unsigned char)host_start[i];
        if (c <= 0x20 || c == '\\' || c == '/')
            return false;
        out->host[i] = (char)c;
    }
    out->host[hlen] = '\0';

    /* Parse trailing path according to protocol rules */
    char clean_path[ALICE_SYNC_PATH_SIZE] = {0};
    if (slash) {
        if (!alice_sync_normalize_remote_path(slash, clean_path, sizeof(clean_path)))
            return false;
    }

    if (proto == ALICE_SYNC_PROTO_SMB) {
        /* SMB requires a share name as the first path segment: smb://host[:port]/share */
        if (clean_path[0] != '/' || !clean_path[1])
            return false;
        const char *share = clean_path + 1;
        /* Share name itself must be a single safe segment (subpaths belong in remote_path) */
        const char *extra = strchr(share, '/');
        if (extra) {
            size_t slen = (size_t)(extra - share);
            if (slen == 0 || slen >= sizeof(out->root_path))
                return false;
            memcpy(out->root_path, share, slen);
            out->root_path[slen] = '\0';
        } else {
            snprintf(out->root_path, sizeof(out->root_path), "%s", share);
        }
        if (!alice_sync_is_safe_segment(out->root_path))
            return false;
    } else if (proto == ALICE_SYNC_PROTO_NFS) {
        /* NFS requires an export path: nfs://host[:port]/export[/sub] */
        if (clean_path[0] != '/' || !clean_path[1])
            return false;
        snprintf(out->root_path, sizeof(out->root_path), "%s", clean_path);
    } else {
        /* WebDAV / SFTP / FTP: optional base path */
        if (clean_path[0])
            snprintf(out->root_path, sizeof(out->root_path), "%s", clean_path);
    }

    out->protocol = proto;
    return true;
}

bool alice_sync_normalize_url(AliceSyncProtocol proto, const char *raw, char *out, size_t out_cap)
{
    if (!out || out_cap == 0)
        return false;
    out[0] = '\0';
    if (!raw)
        return false;
    char trimmed[ALICE_SYNC_URL_SIZE];
    trim_copy(raw, trimmed, sizeof(trimmed));
    if (!trimmed[0])
        return true;

    AliceSyncParsedUrl parsed;
    if (!alice_sync_parse_url(proto, trimmed, &parsed))
        return false;

    bool ipv6 = strchr(parsed.host, ':') != NULL;
    char host_fmt[ALICE_SYNC_HOST_SIZE + 16];
    if (parsed.explicit_port) {
        snprintf(host_fmt, sizeof(host_fmt), ipv6 ? "[%s]:%d" : "%s:%d", parsed.host, parsed.port);
    } else {
        snprintf(host_fmt, sizeof(host_fmt), ipv6 ? "[%s]" : "%s", parsed.host);
    }

    int n = 0;
    if (proto == ALICE_SYNC_PROTO_SMB) {
        n = snprintf(out, out_cap, "%s://%s/%s", parsed.scheme, host_fmt, parsed.root_path);
    } else if (parsed.root_path[0]) {
        n = snprintf(out, out_cap, "%s://%s%s", parsed.scheme, host_fmt, parsed.root_path);
    } else {
        n = snprintf(out, out_cap, "%s://%s", parsed.scheme, host_fmt);
    }
    return n > 0 && (size_t)n < out_cap;
}

bool alice_sync_normalize_remote_path(const char *raw, char *out, size_t out_cap)
{
    if (!out || out_cap == 0)
        return false;
    out[0] = '\0';
    if (!raw || !*raw)
        return true;
    char copy[ALICE_SYNC_PATH_SIZE];
    if ((size_t)snprintf(copy, sizeof(copy), "%s", raw) >= sizeof(copy))
        return false;
    for (char *p = copy; *p; ++p) {
        if (*p == '\\')
            *p = '/';
        if ((unsigned char)*p < 0x20)
            return false;
    }
    size_t pos = 0;
    char *p = copy;
    while (*p) {
        while (*p == '/')
            ++p;
        if (!*p)
            break;
        char *slash = strchr(p, '/');
        if (slash)
            *slash = '\0';
        char seg[ALICE_SYNC_NAME_SIZE];
        trim_copy(p, seg, sizeof(seg));
        if (seg[0] && strcmp(seg, ".") != 0 && strcmp(seg, "..") != 0) {
            if (!alice_sync_is_safe_segment(seg))
                return false;
            int n = snprintf(out + pos, out_cap - pos, "/%s", seg);
            if (n < 0 || (size_t)n >= out_cap - pos)
                return false;
            pos += (size_t)n;
        }
        if (!slash)
            break;
        p = slash + 1;
    }
    return true;
}

/* ---------------- Cross-platform TCP helpers ---------------- */

bool alice_sync_net_init(void)
{
#ifdef _WIN32
    static bool initialized = false;
    if (!initialized) {
        WSADATA wsa;
        if (WSAStartup(MAKEWORD(2, 2), &wsa) != 0)
            return false;
        initialized = true;
    }
#endif
    return true;
}

void alice_sync_socket_close(alice_socket_t fd)
{
    if (fd == ALICE_INVALID_SOCKET)
        return;
#ifdef _WIN32
    closesocket(fd);
#else
    close(fd);
#endif
}

void alice_sync_socket_set_timeouts(alice_socket_t fd, int timeout_ms)
{
    if (fd == ALICE_INVALID_SOCKET || timeout_ms <= 0)
        return;
#ifdef _WIN32
    DWORD tv = (DWORD)timeout_ms;
    setsockopt(fd, SOL_SOCKET, SO_RCVTIMEO, (const char *)&tv, sizeof(tv));
    setsockopt(fd, SOL_SOCKET, SO_SNDTIMEO, (const char *)&tv, sizeof(tv));
#else
    struct timeval tv;
    tv.tv_sec = timeout_ms / 1000;
    tv.tv_usec = (timeout_ms % 1000) * 1000;
    setsockopt(fd, SOL_SOCKET, SO_RCVTIMEO, &tv, sizeof(tv));
    setsockopt(fd, SOL_SOCKET, SO_SNDTIMEO, &tv, sizeof(tv));
#endif
}

int alice_sync_socket_wait(alice_socket_t fd, bool want_write, int timeout_ms,
                           AliceSyncCancelFn cancel_fn, void *cancel_ctx)
{
    int elapsed = 0;
    const int step = 200;
    if (timeout_ms <= 0)
        timeout_ms = ALICE_SYNC_DEFAULT_TIMEOUT_MS;
    while (elapsed < timeout_ms) {
        if (alice_sync_is_cancelled(cancel_fn, cancel_ctx))
            return ALICE_SYNC_ERR_CANCELLED;
        int slice = timeout_ms - elapsed;
        if (slice > step)
            slice = step;
#ifdef _WIN32
        WSAPOLLFD pfd;
        pfd.fd = fd;
        pfd.events = want_write ? POLLOUT : POLLIN;
        pfd.revents = 0;
        int rc = WSAPoll(&pfd, 1, slice);
#else
        struct pollfd pfd;
        pfd.fd = fd;
        pfd.events = want_write ? POLLOUT : POLLIN;
        pfd.revents = 0;
        int rc = poll(&pfd, 1, slice);
#endif
        if (rc > 0)
            return ALICE_SYNC_OK;
        if (rc < 0) {
#ifndef _WIN32
            if (errno == EINTR)
                continue;
#endif
            return ALICE_SYNC_ERR_IO;
        }
        elapsed += slice;
    }
    return ALICE_SYNC_ERR_IO;
}

static bool set_nonblocking(alice_socket_t fd, bool nb)
{
#ifdef _WIN32
    u_long mode = nb ? 1 : 0;
    return ioctlsocket(fd, FIONBIO, &mode) == 0;
#else
    int flags = fcntl(fd, F_GETFL, 0);
    if (flags < 0)
        return false;
    if (nb)
        flags |= O_NONBLOCK;
    else
        flags &= ~O_NONBLOCK;
    return fcntl(fd, F_SETFL, flags) == 0;
#endif
}

alice_socket_t alice_sync_tcp_connect(const char *host, int port, int timeout_ms,
                                      AliceSyncCancelFn cancel_fn, void *cancel_ctx,
                                      char *peer_ip, size_t peer_ip_cap,
                                      char *err, size_t err_cap)
{
    if (!alice_sync_net_init()) {
        alice_sync_set_err(err, err_cap, "Network initialization failed");
        return ALICE_INVALID_SOCKET;
    }
    if (peer_ip && peer_ip_cap > 0)
        peer_ip[0] = '\0';
    if (timeout_ms <= 0)
        timeout_ms = ALICE_SYNC_DEFAULT_TIMEOUT_MS;

    char port_str[16];
    snprintf(port_str, sizeof(port_str), "%d", port);

    struct addrinfo hints;
    memset(&hints, 0, sizeof(hints));
    hints.ai_socktype = SOCK_STREAM;
    hints.ai_family = AF_UNSPEC;

    struct addrinfo *res = NULL;
    int gai = getaddrinfo(host, port_str, &hints, &res);
    if (gai != 0 || !res) {
        alice_sync_set_err(err, err_cap, "Could not resolve host '%s': %s", host, gai_strerror(gai));
        return ALICE_INVALID_SOCKET;
    }

    alice_socket_t sock = ALICE_INVALID_SOCKET;
    int last_err = 0;
    for (struct addrinfo *ai = res; ai; ai = ai->ai_next) {
        if (alice_sync_is_cancelled(cancel_fn, cancel_ctx)) {
            freeaddrinfo(res);
            alice_sync_set_err(err, err_cap, "Sync cancelled");
            return ALICE_INVALID_SOCKET;
        }
        alice_socket_t fd = socket(ai->ai_family, ai->ai_socktype, ai->ai_protocol);
        if (fd == ALICE_INVALID_SOCKET)
            continue;
        set_nonblocking(fd, true);
        int rc = connect(fd, ai->ai_addr, (int)ai->ai_addrlen);
        bool connected = false;
        if (rc == 0) {
            connected = true;
        } else {
#ifdef _WIN32
            int werr = WSAGetLastError();
            bool in_progress = (werr == WSAEWOULDBLOCK || werr == WSAEINPROGRESS);
#else
            int serr = errno;
            bool in_progress = (serr == EINPROGRESS);
#endif
            if (in_progress) {
                int w = alice_sync_socket_wait(fd, true, timeout_ms, cancel_fn, cancel_ctx);
                if (w == ALICE_SYNC_ERR_CANCELLED) {
                    alice_sync_socket_close(fd);
                    freeaddrinfo(res);
                    alice_sync_set_err(err, err_cap, "Sync cancelled");
                    return ALICE_INVALID_SOCKET;
                }
                if (w == ALICE_SYNC_OK) {
                    int so_err = 0;
                    socklen_t so_len = sizeof(so_err);
                    if (getsockopt(fd, SOL_SOCKET, SO_ERROR, (char *)&so_err, &so_len) == 0 && so_err == 0) {
                        connected = true;
                    } else {
                        last_err = so_err;
                    }
                } else {
                    last_err = ETIMEDOUT;
                }
            } else {
#ifdef _WIN32
                last_err = werr;
#else
                last_err = serr;
#endif
            }
        }
        if (connected) {
            set_nonblocking(fd, false);
            int nodelay = 1;
            setsockopt(fd, IPPROTO_TCP, TCP_NODELAY, (const char *)&nodelay, sizeof(nodelay));
            alice_sync_socket_set_timeouts(fd, timeout_ms);
            if (peer_ip && peer_ip_cap > 0) {
                if (ai->ai_family == AF_INET) {
                    const struct sockaddr_in *s4 = (const struct sockaddr_in *)ai->ai_addr;
                    inet_ntop(AF_INET, &s4->sin_addr, peer_ip, (socklen_t)peer_ip_cap);
                } else if (ai->ai_family == AF_INET6) {
                    const struct sockaddr_in6 *s6 = (const struct sockaddr_in6 *)ai->ai_addr;
                    inet_ntop(AF_INET6, &s6->sin6_addr, peer_ip, (socklen_t)peer_ip_cap);
                }
            }
            sock = fd;
            break;
        }
        alice_sync_socket_close(fd);
    }

    freeaddrinfo(res);
    if (sock == ALICE_INVALID_SOCKET) {
        if (last_err == ETIMEDOUT)
            alice_sync_set_err(err, err_cap, "Connection to %s:%d timed out", host, port);
        else if (last_err)
            alice_sync_set_err(err, err_cap, "Connection to %s:%d failed: %s", host, port, strerror(last_err));
        else
            alice_sync_set_err(err, err_cap, "Connection to %s:%d failed", host, port);
    }
    return sock;
}

/* ---------------- Public Session & High-Level Operations ---------------- */

static AliceSyncSession *session_open_ex(const AliceSyncEndpoint *ep,
                                         AliceSyncCancelFn cancel_fn,
                                         void *cancel_ctx,
                                         AliceSyncResult *out_rc,
                                         char *err,
                                         size_t err_cap)
{
    alice_sync_set_err(err, err_cap, "");
    if (out_rc) *out_rc = ALICE_SYNC_ERR_IO;
    if (!ep) {
        alice_sync_set_err(err, err_cap, "Missing sync endpoint configuration");
        if (out_rc) *out_rc = ALICE_SYNC_ERR_INVALID;
        return NULL;
    }
    if (ep->protocol == ALICE_SYNC_PROTO_WEBDAV) {
        alice_sync_set_err(err, err_cap, "WebDAV uses the HTTP WebDAV client");
        if (out_rc) *out_rc = ALICE_SYNC_ERR_INVALID;
        return NULL;
    }
    if (!alice_sync_protocol_is_supported(ep->protocol)) {
        alice_sync_set_err(err, err_cap, "Protocol '%s' is not enabled in this build",
                           alice_sync_protocol_name(ep->protocol));
        if (out_rc) *out_rc = ALICE_SYNC_ERR_UNSUPPORTED;
        return NULL;
    }
    if (alice_sync_is_cancelled(cancel_fn, cancel_ctx)) {
        alice_sync_set_err(err, err_cap, "Sync cancelled");
        if (out_rc) *out_rc = ALICE_SYNC_ERR_CANCELLED;
        return NULL;
    }

    AliceSyncSession *sess = calloc(1, sizeof(*sess));
    if (!sess) {
        alice_sync_set_err(err, err_cap, "Out of memory");
        if (out_rc) *out_rc = ALICE_SYNC_ERR_IO;
        return NULL;
    }
    sess->protocol = ep->protocol;
    sess->endpoint = *ep;
    sess->timeout_ms = ep->timeout_ms > 0 ? ep->timeout_ms : ALICE_SYNC_DEFAULT_TIMEOUT_MS;
    if (!alice_sync_parse_url(ep->protocol, ep->server_url, &sess->parsed)) {
        alice_sync_set_err(err, err_cap, "Invalid %s server URL", alice_sync_protocol_name(ep->protocol));
        memset(sess->endpoint.password, 0, sizeof(sess->endpoint.password));
        memset(sess->endpoint.ssh_private_key, 0, sizeof(sess->endpoint.ssh_private_key));
        free(sess);
        if (out_rc) *out_rc = ALICE_SYNC_ERR_INVALID;
        return NULL;
    }

    AliceSyncResult rc = ALICE_SYNC_ERR_UNSUPPORTED;
    switch (ep->protocol) {
#ifdef ALICEHUB_SYNC_HAS_SMB
    case ALICE_SYNC_PROTO_SMB:
        rc = alice_sync_smb_open(sess, cancel_fn, cancel_ctx, err, err_cap);
        break;
#endif
#ifdef ALICEHUB_SYNC_HAS_SFTP
    case ALICE_SYNC_PROTO_SFTP:
        rc = alice_sync_sftp_open(sess, cancel_fn, cancel_ctx, err, err_cap);
        break;
#endif
#ifdef ALICEHUB_SYNC_HAS_FTP
    case ALICE_SYNC_PROTO_FTP:
        rc = alice_sync_ftp_open(sess, cancel_fn, cancel_ctx, err, err_cap);
        break;
#endif
#ifdef ALICEHUB_SYNC_HAS_NFS
    case ALICE_SYNC_PROTO_NFS:
        rc = alice_sync_nfs_open(sess, cancel_fn, cancel_ctx, err, err_cap);
        break;
#endif
    default:
        alice_sync_set_err(err, err_cap, "Protocol '%s' is not enabled in this build",
                           alice_sync_protocol_name(ep->protocol));
        break;
    }

    if (rc != ALICE_SYNC_OK || !sess->vt) {
        if (sess->vt && sess->vt->close)
            sess->vt->close(sess);
        memset(sess->endpoint.password, 0, sizeof(sess->endpoint.password));
        memset(sess->endpoint.ssh_private_key, 0, sizeof(sess->endpoint.ssh_private_key));
        free(sess);
        if (out_rc) *out_rc = (rc != ALICE_SYNC_OK) ? rc : ALICE_SYNC_ERR_IO;
        return NULL;
    }
    if (out_rc) *out_rc = ALICE_SYNC_OK;
    return sess;
}

AliceSyncSession *alice_sync_session_open(const AliceSyncEndpoint *ep,
                                          AliceSyncCancelFn cancel_fn,
                                          void *cancel_ctx,
                                          char *err,
                                          size_t err_cap)
{
    return session_open_ex(ep, cancel_fn, cancel_ctx, NULL, err, err_cap);
}

AliceSyncSession *alice_sync_session_open_params(AliceSyncProtocol protocol,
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
                                                 size_t err_cap)
{
    AliceSyncEndpoint ep;
    alice_sync_endpoint_init(&ep, protocol, server_url, username, password,
                             remote_path, smb_domain, ssh_private_key,
                             tls_insecure, timeout_ms);
    AliceSyncResult rc = ALICE_SYNC_ERR_IO;
    AliceSyncSession *sess = session_open_ex(&ep, cancel_fn, cancel_ctx, &rc, err, err_cap);
    memset(&ep, 0, sizeof(ep));
    if (out_rc) *out_rc = (int)rc;
    return sess;
}

void alice_sync_session_close(AliceSyncSession *sess)
{
    if (!sess)
        return;
    if (sess->vt && sess->vt->close)
        sess->vt->close(sess);
    memset(sess->endpoint.password, 0, sizeof(sess->endpoint.password));
    memset(sess->endpoint.ssh_private_key, 0, sizeof(sess->endpoint.ssh_private_key));
    free(sess);
}

AliceSyncResult alice_sync_test(const AliceSyncEndpoint *ep,
                                AliceSyncCancelFn cancel_fn,
                                void *cancel_ctx,
                                char *err,
                                size_t err_cap)
{
    alice_sync_set_err(err, err_cap, "");
    AliceSyncResult open_rc = ALICE_SYNC_ERR_IO;
    AliceSyncSession *sess = session_open_ex(ep, cancel_fn, cancel_ctx, &open_rc, err, err_cap);
    if (!sess)
        return open_rc;

    char norm_remote[ALICE_SYNC_PATH_SIZE] = {0};
    if (!alice_sync_normalize_remote_path(ep->remote_path, norm_remote, sizeof(norm_remote))) {
        alice_sync_session_close(sess);
        alice_sync_set_err(err, err_cap, "Invalid remote path");
        return ALICE_SYNC_ERR_INVALID;
    }
    const char *rel = norm_remote[0] == '/' ? norm_remote + 1 : norm_remote;
    AliceSyncResult rc = ALICE_SYNC_OK;
    if (*rel) {
        rc = alice_sync_ensure_dir(sess, rel, cancel_fn, cancel_ctx, err, err_cap);
    } else {
        AliceSyncEntryList list = {0};
        rc = alice_sync_list_dir(sess, "", "", &list, cancel_fn, cancel_ctx, err, err_cap);
        alice_sync_entry_list_free(&list);
    }
    alice_sync_session_close(sess);
    return rc;
}

AliceSyncResult alice_sync_test_params(AliceSyncProtocol protocol,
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
                                       size_t err_cap)
{
    AliceSyncEndpoint ep;
    alice_sync_endpoint_init(&ep, protocol, server_url, username, password,
                             remote_path, smb_domain, ssh_private_key,
                             tls_insecure, timeout_ms);
    AliceSyncResult rc = alice_sync_test(&ep, cancel_fn, cancel_ctx, err, err_cap);
    memset(&ep, 0, sizeof(ep));
    return rc;
}

AliceSyncResult alice_sync_list_dir(AliceSyncSession *sess,
                                    const char *rel_dir,
                                    const char *parent_rel,
                                    AliceSyncEntryList *out,
                                    AliceSyncCancelFn cancel_fn,
                                    void *cancel_ctx,
                                    char *err,
                                    size_t err_cap)
{
    if (!out)
        return ALICE_SYNC_ERR_INVALID;
    memset(out, 0, sizeof(*out));
    if (!sess || !sess->vt || !sess->vt->list_dir)
        return ALICE_SYNC_ERR_INVALID;
    if (!alice_sync_is_safe_rel_path(rel_dir, true)) {
        alice_sync_set_err(err, err_cap, "Unsafe remote directory path");
        return ALICE_SYNC_ERR_INVALID;
    }
    if (alice_sync_is_cancelled(cancel_fn, cancel_ctx)) {
        alice_sync_set_err(err, err_cap, "Sync cancelled");
        return ALICE_SYNC_ERR_CANCELLED;
    }
    return sess->vt->list_dir(sess, rel_dir ? rel_dir : "", parent_rel ? parent_rel : "",
                              out, cancel_fn, cancel_ctx, err, err_cap);
}

AliceSyncResult alice_sync_stat_file(AliceSyncSession *sess,
                                     const char *rel_path,
                                     AliceSyncEntry *out,
                                     AliceSyncCancelFn cancel_fn,
                                     void *cancel_ctx,
                                     char *err,
                                     size_t err_cap)
{
    if (!out)
        return ALICE_SYNC_ERR_INVALID;
    memset(out, 0, sizeof(*out));
    if (!sess || !sess->vt || !sess->vt->stat_file)
        return ALICE_SYNC_ERR_INVALID;
    if (!alice_sync_is_safe_rel_path(rel_path, false)) {
        alice_sync_set_err(err, err_cap, "Unsafe remote file path");
        return ALICE_SYNC_ERR_INVALID;
    }
    if (alice_sync_is_cancelled(cancel_fn, cancel_ctx)) {
        alice_sync_set_err(err, err_cap, "Sync cancelled");
        return ALICE_SYNC_ERR_CANCELLED;
    }
    return sess->vt->stat_file(sess, rel_path, out, cancel_fn, cancel_ctx, err, err_cap);
}

AliceSyncResult alice_sync_ensure_dir(AliceSyncSession *sess,
                                      const char *rel_dir,
                                      AliceSyncCancelFn cancel_fn,
                                      void *cancel_ctx,
                                      char *err,
                                      size_t err_cap)
{
    if (!sess || !sess->vt || !sess->vt->mkdir_one)
        return ALICE_SYNC_ERR_INVALID;
    if (!rel_dir || !*rel_dir)
        return ALICE_SYNC_OK;
    if (!alice_sync_is_safe_rel_path(rel_dir, true)) {
        alice_sync_set_err(err, err_cap, "Unsafe remote directory path");
        return ALICE_SYNC_ERR_INVALID;
    }

    char copy[ALICE_SYNC_REL_SIZE];
    if ((size_t)snprintf(copy, sizeof(copy), "%s", rel_dir) >= sizeof(copy)) {
        alice_sync_set_err(err, err_cap, "Remote path too long");
        return ALICE_SYNC_ERR_INVALID;
    }
    char built[ALICE_SYNC_REL_SIZE] = {0};
    char *p = copy;
    while (*p) {
        while (*p == '/')
            ++p;
        if (!*p)
            break;
        char *slash = strchr(p, '/');
        if (slash)
            *slash = '\0';
        if (!alice_sync_is_safe_segment(p)) {
            alice_sync_set_err(err, err_cap, "Unsafe remote path segment");
            return ALICE_SYNC_ERR_INVALID;
        }
        if (alice_sync_is_cancelled(cancel_fn, cancel_ctx)) {
            alice_sync_set_err(err, err_cap, "Sync cancelled");
            return ALICE_SYNC_ERR_CANCELLED;
        }
        size_t blen = strlen(built);
        int n = snprintf(built + blen, sizeof(built) - blen, "%s%s", blen ? "/" : "", p);
        if (n < 0 || (size_t)n >= sizeof(built) - blen) {
            alice_sync_set_err(err, err_cap, "Remote path too long");
            return ALICE_SYNC_ERR_INVALID;
        }
        AliceSyncResult rc = sess->vt->mkdir_one(sess, built, cancel_fn, cancel_ctx, err, err_cap);
        if (rc != ALICE_SYNC_OK)
            return rc;
        if (!slash)
            break;
        p = slash + 1;
    }
    return ALICE_SYNC_OK;
}

AliceSyncResult alice_sync_download(AliceSyncSession *sess,
                                    const char *rel_path,
                                    size_t max_bytes,
                                    unsigned char **out_data,
                                    size_t *out_len,
                                    AliceSyncCancelFn cancel_fn,
                                    void *cancel_ctx,
                                    char *err,
                                    size_t err_cap)
{
    if (out_data) *out_data = NULL;
    if (out_len) *out_len = 0;
    if (!sess || !sess->vt || !sess->vt->download || !out_data || !out_len)
        return ALICE_SYNC_ERR_INVALID;
    if (!alice_sync_is_safe_rel_path(rel_path, false)) {
        alice_sync_set_err(err, err_cap, "Unsafe remote file path");
        return ALICE_SYNC_ERR_INVALID;
    }
    if (max_bytes == 0 || max_bytes > ALICE_SYNC_MAX_FILE_BYTES)
        max_bytes = ALICE_SYNC_MAX_FILE_BYTES;
    if (alice_sync_is_cancelled(cancel_fn, cancel_ctx)) {
        alice_sync_set_err(err, err_cap, "Sync cancelled");
        return ALICE_SYNC_ERR_CANCELLED;
    }
    return sess->vt->download(sess, rel_path, max_bytes, out_data, out_len,
                              cancel_fn, cancel_ctx, err, err_cap);
}

AliceSyncResult alice_sync_upload(AliceSyncSession *sess,
                                  const char *rel_path,
                                  const unsigned char *data,
                                  size_t len,
                                  const char *expected_meta_tag,
                                  bool create_only,
                                  AliceSyncEntry *out_entry,
                                  AliceSyncCancelFn cancel_fn,
                                  void *cancel_ctx,
                                  char *err,
                                  size_t err_cap)
{
    if (out_entry)
        memset(out_entry, 0, sizeof(*out_entry));
    if (!sess || !sess->vt || !sess->vt->write_raw || !sess->vt->rename_file)
        return ALICE_SYNC_ERR_INVALID;
    if (!alice_sync_is_safe_rel_path(rel_path, false)) {
        alice_sync_set_err(err, err_cap, "Unsafe remote file path");
        return ALICE_SYNC_ERR_INVALID;
    }
    if (len > ALICE_SYNC_MAX_FILE_BYTES) {
        alice_sync_set_err(err, err_cap, "Save file exceeds 64 MB limit");
        return ALICE_SYNC_ERR_TOO_LARGE;
    }
    if (alice_sync_is_cancelled(cancel_fn, cancel_ctx)) {
        alice_sync_set_err(err, err_cap, "Sync cancelled");
        return ALICE_SYNC_ERR_CANCELLED;
    }

    /* Optimistic concurrency check matching WebDAV If-None-Match / If-Match */
    if (create_only || (expected_meta_tag && *expected_meta_tag)) {
        AliceSyncEntry existing;
        char stat_err[ALICE_SYNC_ERR_SIZE] = {0};
        AliceSyncResult sret = sess->vt->stat_file(sess, rel_path, &existing,
                                                   cancel_fn, cancel_ctx, stat_err, sizeof(stat_err));
        if (sret == ALICE_SYNC_OK) {
            if (create_only) {
                alice_sync_set_err(err, err_cap, "Remote file already exists");
                return ALICE_SYNC_ERR_CONFLICT;
            }
            if (expected_meta_tag && *expected_meta_tag &&
                existing.meta_tag[0] && strcmp(existing.meta_tag, expected_meta_tag) != 0) {
                alice_sync_set_err(err, err_cap, "Remote file changed before upload");
                return ALICE_SYNC_ERR_CONFLICT;
            }
        } else if (sret != ALICE_SYNC_ERR_NOT_FOUND) {
            alice_sync_set_err(err, err_cap, "%s", stat_err[0] ? stat_err : "Could not check remote file");
            return sret;
        }
    }

    /* Build sibling temporary staging path: <parent>/.alicehub-<rand>.part */
    char parent[ALICE_SYNC_REL_SIZE] = {0};
    const char *slash = strrchr(rel_path, '/');
    if (slash) {
        size_t plen = (size_t)(slash - rel_path);
        if (plen >= sizeof(parent)) {
            alice_sync_set_err(err, err_cap, "Remote path too long");
            return ALICE_SYNC_ERR_INVALID;
        }
        memcpy(parent, rel_path, plen);
        parent[plen] = '\0';
        AliceSyncResult drc = alice_sync_ensure_dir(sess, parent, cancel_fn, cancel_ctx, err, err_cap);
        if (drc != ALICE_SYNC_OK)
            return drc;
    }

    char rnd[17];
    alice_sync_random_hex(rnd);
    char stage[ALICE_SYNC_REL_SIZE];
    int n = parent[0]
        ? snprintf(stage, sizeof(stage), "%s/.alicehub-%s.part", parent, rnd)
        : snprintf(stage, sizeof(stage), ".alicehub-%s.part", rnd);
    if (n < 0 || (size_t)n >= sizeof(stage)) {
        alice_sync_set_err(err, err_cap, "Remote staging path too long");
        return ALICE_SYNC_ERR_INVALID;
    }

    AliceSyncResult rc = sess->vt->write_raw(sess, stage, data, len, cancel_fn, cancel_ctx, err, err_cap);
    if (rc != ALICE_SYNC_OK) {
        if (sess->vt->delete_file) {
            char ignore[64];
            sess->vt->delete_file(sess, stage, NULL, NULL, ignore, sizeof(ignore));
        }
        return rc;
    }

    rc = sess->vt->rename_file(sess, stage, rel_path, cancel_fn, cancel_ctx, err, err_cap);
    if (rc != ALICE_SYNC_OK) {
        if (sess->vt->delete_file) {
            char ignore[64];
            sess->vt->delete_file(sess, stage, NULL, NULL, ignore, sizeof(ignore));
        }
        return rc;
    }

    if (out_entry) {
        char stat_err[ALICE_SYNC_ERR_SIZE] = {0};
        if (sess->vt->stat_file(sess, rel_path, out_entry, cancel_fn, cancel_ctx, stat_err, sizeof(stat_err)) != ALICE_SYNC_OK) {
            /* Synthesize fallback metadata if post-upload stat failed */
            out_entry->size = (int64_t)len;
            out_entry->mtime_sec = 0;
            out_entry->meta_tag[0] = '\0';
        }
    }
    return ALICE_SYNC_OK;
}

AliceSyncResult alice_sync_upload_flat(AliceSyncSession *sess,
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
                                       size_t err_cap)
{
    if (out_meta_tag && out_meta_cap > 0)
        out_meta_tag[0] = '\0';
    if (out_mtime_sec)
        *out_mtime_sec = 0;
    AliceSyncEntry entry;
    memset(&entry, 0, sizeof(entry));
    AliceSyncResult rc = alice_sync_upload(sess, rel_path, data, len,
                                           expected_meta_tag, create_only, &entry,
                                           cancel_fn, cancel_ctx, err, err_cap);
    if (rc == ALICE_SYNC_OK) {
        if (out_meta_tag && out_meta_cap > 0)
            snprintf(out_meta_tag, out_meta_cap, "%s", entry.meta_tag);
        if (out_mtime_sec)
            *out_mtime_sec = entry.mtime_sec;
    }
    return rc;
}

AliceSyncResult alice_sync_delete(AliceSyncSession *sess,
                                  const char *rel_path,
                                  AliceSyncCancelFn cancel_fn,
                                  void *cancel_ctx,
                                  char *err,
                                  size_t err_cap)
{
    if (!sess || !sess->vt || !sess->vt->delete_file)
        return ALICE_SYNC_ERR_INVALID;
    if (!alice_sync_is_safe_rel_path(rel_path, false)) {
        alice_sync_set_err(err, err_cap, "Unsafe remote file path");
        return ALICE_SYNC_ERR_INVALID;
    }
    if (alice_sync_is_cancelled(cancel_fn, cancel_ctx)) {
        alice_sync_set_err(err, err_cap, "Sync cancelled");
        return ALICE_SYNC_ERR_CANCELLED;
    }
    return sess->vt->delete_file(sess, rel_path, cancel_fn, cancel_ctx, err, err_cap);
}
