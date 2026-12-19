#include "switch_host.h"
#include "preferences.h"

#include <ctype.h>
#include <curl/curl.h>
#include <inttypes.h>
#include <stdbool.h>
#include <stdio.h>
#include <stdlib.h>
#include <string.h>
#include <switch.h>

enum { MAX_TRANSIENT_ATTEMPTS = 3 };

typedef struct {
    CURL *curl;
    FILE *file;
    const SwitchDownload *download;
    int64_t offset, remaining, received;
    int range_ok;
    int attempts;
    bool active;
} Transfer;

static int ascii_strncasecmp(const char *a, const char *b, size_t n)
{
    for (size_t i = 0; i < n; ++i) {
        unsigned char ca = (unsigned char)a[i];
        unsigned char cb = (unsigned char)b[i];
        if (ca >= 'A' && ca <= 'Z') ca += 'a' - 'A';
        if (cb >= 'A' && cb <= 'Z') cb += 'a' - 'A';
        if (ca != cb) return (int)ca - (int)cb;
        if (!ca) return 0;
    }
    return 0;
}

static size_t receive_header(char *data, size_t size, size_t count, void *context)
{
    Transfer *transfer = context;
    size_t bytes = size * count;
    if (bytes >= 5 && !ascii_strncasecmp(data, "HTTP/", 5)) {
        transfer->range_ok = 0;
        return bytes;
    }
    static const char prefix[] = "content-range:";
    const size_t plen = sizeof(prefix) - 1;
    if (bytes > plen && !ascii_strncasecmp(data, prefix, plen)) {
        const char *p = data + plen;
        const char *end = data + bytes;
        while (p < end && (*p == ' ' || *p == '\t'))
            ++p;
        char expected[64];
        int elen = snprintf(expected, sizeof(expected), "bytes %" PRId64 "-", transfer->offset);
        if (elen > 0 && (size_t)(end - p) >= (size_t)elen &&
            !ascii_strncasecmp(p, expected, (size_t)elen))
            transfer->range_ok = 1;
        else
            transfer->range_ok = -1;
    }
    return bytes;
}

static size_t receive(char *data, size_t size, size_t count, void *context)
{
    Transfer *transfer = context;
    long status = 0;
    curl_easy_getinfo(transfer->curl, CURLINFO_RESPONSE_CODE, &status);
    size_t bytes = size * count;
    if (status != (transfer->offset ? 206 : 200) || bytes > (uint64_t)transfer->remaining)
        return 0;
    if (transfer->offset && transfer->range_ok != 1)
        return 0;
    size_t written = fwrite(data, 1, bytes, transfer->file);
    transfer->remaining -= written;
    transfer->received += written;
    return written;
}

static bool is_transient_error(CURLcode code, long status)
{
    if (status == 408 || status == 429 || (status >= 500 && status <= 599))
        return true;
    switch (code) {
    case CURLE_COULDNT_RESOLVE_HOST:
    case CURLE_COULDNT_CONNECT:
    case CURLE_PARTIAL_FILE:
    case CURLE_OPERATION_TIMEDOUT:
    case CURLE_SSL_CONNECT_ERROR:
    case CURLE_GOT_NOTHING:
    case CURLE_SEND_ERROR:
    case CURLE_RECV_ERROR:
#if LIBCURL_VERSION_NUM >= 0x072602
    case CURLE_HTTP2:
#endif
#if LIBCURL_VERSION_NUM >= 0x073100
    case CURLE_HTTP2_STREAM:
#endif
        return true;
    default:
        return false;
    }
}

static void configure_https_redirect(CURL *curl)
{
    curl_easy_setopt(curl, CURLOPT_FOLLOWLOCATION, 1L);
    curl_easy_setopt(curl, CURLOPT_MAXREDIRS, 5L);
#if LIBCURL_VERSION_NUM >= 0x075500
    curl_easy_setopt(curl, CURLOPT_PROTOCOLS_STR, "https");
    curl_easy_setopt(curl, CURLOPT_REDIR_PROTOCOLS_STR, "https");
#else
    curl_easy_setopt(curl, CURLOPT_PROTOCOLS, (long)CURLPROTO_HTTPS);
    curl_easy_setopt(curl, CURLOPT_REDIR_PROTOCOLS, (long)CURLPROTO_HTTPS);
#endif
    curl_easy_setopt(curl, CURLOPT_SSL_VERIFYPEER, 1L);
    curl_easy_setopt(curl, CURLOPT_SSL_VERIFYHOST, 2L);
}

static bool start_transfer(CURLM *multi, Transfer *transfer, const char **message)
{
    if (!transfer->curl) {
        transfer->curl = curl_easy_init();
        if (!transfer->curl)
            return false;
    } else {
        curl_easy_reset(transfer->curl);
    }
    transfer->range_ok = 0;
    transfer->received = 0;
    transfer->file = fopen(transfer->download->path, transfer->offset ? "ab" : "wb");
    if (!transfer->file) {
        *message = "Could not open the download on the SD card.";
        return false;
    }
    CURL *curl = transfer->curl;
    curl_easy_setopt(curl, CURLOPT_URL, transfer->download->url);
    configure_https_redirect(curl);
    curl_easy_setopt(curl, CURLOPT_USERAGENT, "EushullyHub/1.0 (Android)");
    curl_easy_setopt(curl, CURLOPT_CONNECTTIMEOUT, 12L);
    curl_easy_setopt(curl, CURLOPT_LOW_SPEED_LIMIT, 1L);
    curl_easy_setopt(curl, CURLOPT_LOW_SPEED_TIME, 20L);
    curl_easy_setopt(curl, CURLOPT_NOSIGNAL, 1L);
    curl_easy_setopt(curl, CURLOPT_RESUME_FROM_LARGE, (curl_off_t)transfer->offset);
    curl_easy_setopt(curl, CURLOPT_HEADERFUNCTION, receive_header);
    curl_easy_setopt(curl, CURLOPT_HEADERDATA, transfer);
    curl_easy_setopt(curl, CURLOPT_WRITEFUNCTION, receive);
    curl_easy_setopt(curl, CURLOPT_WRITEDATA, transfer);
    curl_easy_setopt(curl, CURLOPT_PRIVATE, (char *)transfer);
    if (curl_multi_add_handle(multi, curl) != CURLM_OK) {
        fclose(transfer->file);
        transfer->file = NULL;
        return false;
    }
    transfer->active = true;
    return true;
}

int switch_http_fetch(SwitchDownload *downloads, int count, int64_t base, int64_t total,
                      SwitchProgress update, char *error, int cap)
{
    if (!update || count < 1 || count > SWITCH_DOWNLOAD_MAX)
        goto invalid;
    for (int i = 0; i < count; ++i) {
        SwitchDownload *download = &downloads[i];
        if (strncmp(download->url, "https://eushully.000.moe/", sizeof("https://eushully.000.moe/") - 1) ||
            download->offset < 0 || download->limit < download->offset)
            goto invalid;
        download->retry = 0;
    }
    if (update(total ? 1 : 0, 0))
        return -2;
    if (R_FAILED(socketInitializeDefault())) {
        snprintf(error, cap, "Switch network service could not start.");
        return -1;
    }
    int result = -1;
    if (curl_global_init(CURL_GLOBAL_DEFAULT) == CURLE_OK) {
        CURLM *multi = curl_multi_init();
        Transfer transfers[SWITCH_DOWNLOAD_MAX] = {0};
        const char *message = "Could not initialize HTTPS.";
        if (!multi)
            goto cleanup;
        for (int i = 0; i < count; ++i) {
            const SwitchDownload *download = &downloads[i];
            Transfer *transfer = &transfers[i];
            *transfer = (Transfer){
                .download = download,
                .offset = download->offset,
                .remaining = download->limit - download->offset,
                .attempts = 1,
            };
            if (!start_transfer(multi, transfer, &message))
                goto cleanup;
        }
        message = "HTTPS request failed.";
        int running;
        do {
            if (curl_multi_perform(multi, &running) != CURLM_OK)
                goto cleanup;
            int remaining;
            CURLMsg *completed;
            while ((completed = curl_multi_info_read(multi, &remaining))) {
                if (completed->msg != CURLMSG_DONE)
                    continue;
                char *context = NULL;
                curl_easy_getinfo(completed->easy_handle, CURLINFO_PRIVATE, &context);
                Transfer *transfer = (Transfer *)context;
                long status = 0;
                curl_easy_getinfo(transfer->curl, CURLINFO_RESPONSE_CODE, &status);
                CURLcode code = completed->data.result;
                curl_multi_remove_handle(multi, transfer->curl);
                transfer->active = false;
                int closed = fclose(transfer->file);
                transfer->file = NULL;
                bool range_mismatch = transfer->offset && (status == 200 || status == 416 ||
                    code == CURLE_RANGE_ERROR || (status == 206 && transfer->range_ok != 1));
                if (!closed && range_mismatch) {
                    downloads[transfer - transfers].retry = 1;
                } else if (code == CURLE_OK && !closed &&
                           status == (transfer->offset ? 206 : 200) &&
                           (!transfer->offset || transfer->range_ok == 1)) {
                    transfer->offset += transfer->received;
                    transfer->received = 0;
                } else if (!closed && transfer->attempts < MAX_TRANSIENT_ATTEMPTS &&
                           is_transient_error(code, status)) {
                    transfer->offset += transfer->received;
                    transfer->received = 0;
                    ++transfer->attempts;
                    if (transfer->remaining > 0) {
                        if (!start_transfer(multi, transfer, &message))
                            goto cleanup;
                        running = 1;
                    }
                } else {
                    fprintf(stderr, "HTTPS request failed (HTTP %ld): %s\n", status, curl_easy_strerror(code));
                    goto cleanup;
                }
            }
            int64_t bytes = base;
            for (int i = 0; i < count; ++i)
                if (!downloads[i].retry)
                    bytes += transfers[i].offset + transfers[i].received;
            int percent = total ? (int)(100 * bytes / total) : 0;
            if (update(total ? 1 : 0, percent > 100 ? 100 : percent)) {
                result = -2;
                goto cleanup;
            }
            if (running && curl_multi_poll(multi, NULL, 0, 50, NULL) != CURLM_OK)
                goto cleanup;
        } while (running);
        result = 0;
    cleanup:
        for (int i = 0; i < count; ++i) {
            Transfer *transfer = &transfers[i];
            if (transfer->active && multi && transfer->curl)
                curl_multi_remove_handle(multi, transfer->curl);
            if (transfer->curl)
                curl_easy_cleanup(transfer->curl);
            if (transfer->file)
                fclose(transfer->file);
        }
        if (multi)
            curl_multi_cleanup(multi);
        if (result == -1)
            snprintf(error, cap, "%s", message);
        curl_global_cleanup();
    } else {
        snprintf(error, cap, "Could not initialize HTTPS.");
    }
    socketExit();
    return result;
invalid:
    snprintf(error, cap, "Invalid download request.");
    return -1;
}

int switch_file_sha256(const char *path, const uint8_t *expected, SwitchProgress update)
{
    FILE *file = fopen(path, "rb");
    if (!file)
        return -1;
    unsigned char buffer[32768], hash[32] = {0};
    Sha256Context ctx;
    sha256ContextCreate(&ctx);
    size_t length;
    while ((length = fread(buffer, 1, sizeof(buffer), file)) != 0) {
        sha256ContextUpdate(&ctx, buffer, length);
        if (update(2, 0)) {
            fclose(file);
            return -2;
        }
    }
    int ok = !ferror(file);
    fclose(file);
    sha256ContextGetHash(&ctx, hash);
    return ok && !memcmp(expected, hash, sizeof(hash)) ? 0 : -1;
}

typedef struct {
    char *data;
    size_t length, capacity;
    SwitchProgress update;
} ReleaseResponse;

static size_t receive_release(char *data, size_t size, size_t count, void *context)
{
    ReleaseResponse *response = context;
    size_t bytes = size * count;
    if (bytes > response->capacity - response->length)
        return 0;
    memcpy(response->data + response->length, data, bytes);
    response->length += bytes;
    return bytes;
}

static int release_progress(void *context, curl_off_t total, curl_off_t done, curl_off_t sent_total, curl_off_t sent)
{
    (void)total; (void)done; (void)sent_total; (void)sent;
    ReleaseResponse *response = context;
    return response->update(0, 0);
}

static int is_hex_sha40(const char *s, size_t n)
{
    if (!s || n != 40)
        return 0;
    for (size_t i = 0; i < 40; ++i) {
        if (!isxdigit((unsigned char)s[i]))
            return 0;
    }
    return 1;
}

static int find_json_string_field(const char *json, size_t len, const char *key, char *out, size_t cap)
{
    char needle[64];
    int nlen = snprintf(needle, sizeof(needle), "\"%s\"", key);
    if (nlen <= 0 || (size_t)nlen >= sizeof(needle))
        return 0;
    const char *end = json + len;
    const char *p = json;
    while (p < end) {
        const char *hit = strstr(p, needle);
        if (!hit || hit >= end)
            return 0;
        const char *q = hit + nlen;
        while (q < end && (*q == ' ' || *q == '\t' || *q == '\r' || *q == '\n'))
            ++q;
        if (q < end && *q == ':') {
            ++q;
            while (q < end && (*q == ' ' || *q == '\t' || *q == '\r' || *q == '\n'))
                ++q;
            if (q < end && *q == '"') {
                ++q;
                size_t out_len = 0;
                while (q < end && *q != '"' && *q != '\\') {
                    if (out_len + 1 < cap)
                        out[out_len++] = *q;
                    ++q;
                }
                if (q < end && *q == '"') {
                    out[out_len] = '\0';
                    return 1;
                }
            }
        }
        p = hit + 1;
    }
    return 0;
}

static int find_json_int64_field(const char *json, size_t len, const char *key, int64_t *out)
{
    char needle[64];
    int nlen = snprintf(needle, sizeof(needle), "\"%s\"", key);
    if (nlen <= 0 || (size_t)nlen >= sizeof(needle))
        return 0;
    const char *end = json + len;
    const char *p = json;
    while (p < end) {
        const char *hit = strstr(p, needle);
        if (!hit || hit >= end)
            return 0;
        const char *q = hit + nlen;
        while (q < end && (*q == ' ' || *q == '\t' || *q == '\r' || *q == '\n'))
            ++q;
        if (q < end && *q == ':') {
            ++q;
            while (q < end && (*q == ' ' || *q == '\t' || *q == '\r' || *q == '\n'))
                ++q;
            if (q < end && *q >= '0' && *q <= '9') {
                char *num_end = NULL;
                long long v = strtoll(q, &num_end, 10);
                if (num_end > q && v > 0) {
                    *out = (int64_t)v;
                    return 1;
                }
            }
        }
        p = hit + 1;
    }
    return 0;
}

int switch_translate_mirror_release_json(const char *mirror_json, int mirror_len,
                                         char *out, int out_cap, char out_sha[41])
{
    if (!mirror_json || mirror_len <= 0 || !out || out_cap <= 0)
        return -1;
    if (out_sha)
        out_sha[0] = '\0';

    char *copy = malloc((size_t)mirror_len + 1);
    if (!copy)
        return -1;
    memcpy(copy, mirror_json, (size_t)mirror_len);
    copy[mirror_len] = '\0';

    char sha[64] = {0};
    static const char *const sha_keys[] = {"head_sha", "commit", "sha", "version"};
    for (size_t i = 0; i < sizeof(sha_keys) / sizeof(*sha_keys); ++i) {
        if (find_json_string_field(copy, (size_t)mirror_len, sha_keys[i], sha, sizeof(sha)) &&
            is_hex_sha40(sha, strlen(sha))) {
            break;
        }
        sha[0] = '\0';
    }

    if (out_sha && is_hex_sha40(sha, strlen(sha))) {
        memcpy(out_sha, sha, 41);
    }

    /* If mirror already supplies GitHub Actions compatible artifacts JSON, pass through directly. */
    if (strstr(copy, "\"artifacts\"") != NULL && mirror_len <= out_cap) {
        memcpy(out, copy, (size_t)mirror_len);
        free(copy);
        return mirror_len;
    }

    if (!is_hex_sha40(sha, strlen(sha))) {
        free(copy);
        return -1;
    }

    int64_t run_id = 1;
    static const char *const id_keys[] = {"run_id", "id", "build_id", "build"};
    for (size_t i = 0; i < sizeof(id_keys) / sizeof(*id_keys); ++i) {
        if (find_json_int64_field(copy, (size_t)mirror_len, id_keys[i], &run_id))
            break;
    }
    free(copy);

    int written = snprintf(out, (size_t)out_cap,
        "{\"artifacts\":[{\"expired\":false,\"name\":\"EushullyHub-Switch\","
        "\"workflow_run\":{\"head_branch\":\"main\",\"repository_id\":1,"
        "\"head_repository_id\":1,\"head_sha\":\"%s\",\"id\":%" PRId64 "}}]}",
        sha, run_id);
    if (written <= 0 || written >= out_cap)
        return -1;
    return written;
}

int switch_synthesize_compare_json(const char *compare_url, const char *mirror_sha,
                                   char *out, int out_cap)
{
    if (!compare_url || !mirror_sha || !out || out_cap <= 0 || !is_hex_sha40(mirror_sha, strlen(mirror_sha)))
        return -1;
    const char *cmp = strstr(compare_url, "/compare/");
    if (!cmp)
        return -1;
    const char *target = cmp + 9;
    const char *dots = strstr(target, "...");
    if (!dots || (size_t)(dots - target) != 40 || !is_hex_sha40(target, 40))
        return -1;
    const char *current = dots + 3;
    if (strlen(current) < 40 || !is_hex_sha40(current, 40))
        return -1;
    if (ascii_strncasecmp(target, mirror_sha, 40) != 0)
        return -1;
    const char *status = ascii_strncasecmp(current, mirror_sha, 40) == 0 ? "identical" : "behind";
    int written = snprintf(out, (size_t)out_cap, "{\"status\":\"%s\"}", status);
    if (written <= 0 || written >= out_cap)
        return -1;
    return written;
}

static long perform_release_get(const char *url, char *data, int cap, int *length, SwitchProgress update)
{
    long status = -1;
    *length = 0;
    CURL *curl = curl_easy_init();
    if (!curl)
        return -1;
    ReleaseResponse response = {data, 0, (size_t)cap, update};
    curl_easy_setopt(curl, CURLOPT_URL, url);
    configure_https_redirect(curl);
    curl_easy_setopt(curl, CURLOPT_USERAGENT, "EushullyHub-Switch");
    curl_easy_setopt(curl, CURLOPT_TIMEOUT, 8L);
    curl_easy_setopt(curl, CURLOPT_NOSIGNAL, 1L);
    curl_easy_setopt(curl, CURLOPT_NOPROGRESS, 0L);
    curl_easy_setopt(curl, CURLOPT_XFERINFOFUNCTION, release_progress);
    curl_easy_setopt(curl, CURLOPT_XFERINFODATA, &response);
    curl_easy_setopt(curl, CURLOPT_WRITEFUNCTION, receive_release);
    curl_easy_setopt(curl, CURLOPT_WRITEDATA, &response);
    CURLcode code = curl_easy_perform(curl);
    if (code == CURLE_OK) {
        curl_easy_getinfo(curl, CURLINFO_RESPONSE_CODE, &status);
        *length = (int)response.length;
    } else if (code == CURLE_ABORTED_BY_CALLBACK) {
        status = -2;
    }
    curl_easy_cleanup(curl);
    return status;
}

static char g_mirror_latest_sha[41];

int switch_fetch_release(const char *url, char *data, int cap, int *length, SwitchProgress update)
{
    static const char gh_prefix[] = "https://api.github.com/repos/TomorrowX6/EushullyHub/";
    static const char mirror_url[] = "https://eushully.000.moe/store/files/switch/latest.json";
    *length = 0;
    if (!url || (strncmp(url, gh_prefix, sizeof(gh_prefix) - 1) != 0 && strcmp(url, mirror_url) != 0) ||
        cap <= 0 || !update)
        return -1;
    if (update(0, 0))
        return -2;
    if (R_FAILED(socketInitializeDefault()))
        return -1;
    long status = -1;
    if (curl_global_init(CURL_GLOBAL_DEFAULT) == CURLE_OK) {
        status = perform_release_get(url, data, cap, length, update);
        if (status != 200 && status != -2 && strncmp(url, gh_prefix, sizeof(gh_prefix) - 1) == 0) {
            /* GitHub API unreachable or rate-limited: fall back to https://eushully.000.moe/store/files/switch/latest.json */
            if (strstr(url, "/actions/artifacts") != NULL) {
                enum { MIRROR_CAP = 65536 };
                char *mirror_buf = malloc(MIRROR_CAP);
                if (mirror_buf) {
                    int mirror_len = 0;
                    long mstatus = perform_release_get(mirror_url, mirror_buf, MIRROR_CAP, &mirror_len, update);
                    if (mstatus == -2) {
                        status = -2;
                    } else if (mstatus == 200 && mirror_len > 0) {
                        char sha[41] = {0};
                        int out_len = switch_translate_mirror_release_json(mirror_buf, mirror_len, data, cap, sha);
                        if (out_len > 0) {
                            if (sha[0])
                                memcpy(g_mirror_latest_sha, sha, sizeof(g_mirror_latest_sha));
                            *length = out_len;
                            status = 200;
                        }
                    }
                    free(mirror_buf);
                }
            } else if (strstr(url, "/compare/") != NULL) {
                if (!g_mirror_latest_sha[0]) {
                    enum { MIRROR_CAP = 65536 };
                    char *mirror_buf = malloc(MIRROR_CAP);
                    if (mirror_buf) {
                        int mirror_len = 0;
                        long mstatus = perform_release_get(mirror_url, mirror_buf, MIRROR_CAP, &mirror_len, update);
                        if (mstatus == -2) {
                            status = -2;
                        } else if (mstatus == 200 && mirror_len > 0) {
                            char tmp[512];
                            (void)switch_translate_mirror_release_json(mirror_buf, mirror_len,
                                                                       tmp, (int)sizeof(tmp), g_mirror_latest_sha);
                        }
                        free(mirror_buf);
                    }
                }
                if (status != -2 && g_mirror_latest_sha[0]) {
                    int out_len = switch_synthesize_compare_json(url, g_mirror_latest_sha, data, cap);
                    if (out_len > 0) {
                        *length = out_len;
                        status = 200;
                    }
                }
            }
        }
        curl_global_cleanup();
    }
    socketExit();
    return (int)status;
}
