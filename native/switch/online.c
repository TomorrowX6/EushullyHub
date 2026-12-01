#include "switch_host.h"
#include "preferences.h"

#include <curl/curl.h>
#include <stdio.h>
#include <string.h>
#include <switch.h>

typedef struct {
    CURL *curl;
    FILE *file;
    int64_t offset, remaining, received;
} Transfer;

static size_t receive(char *data, size_t size, size_t count, void *context)
{
    Transfer *transfer = context;
    long status = 0;
    curl_easy_getinfo(transfer->curl, CURLINFO_RESPONSE_CODE, &status);
    size_t bytes = size * count;
    if (status != (transfer->offset ? 206 : 200) || bytes > (uint64_t)transfer->remaining)
        return 0;
    size_t written = fwrite(data, 1, bytes, transfer->file);
    transfer->remaining -= written;
    transfer->received += written;
    return written;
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
        int added = 0;
        const char *message = "Could not initialize HTTPS.";
        if (!multi)
            goto cleanup;
        for (int i = 0; i < count; ++i) {
            const SwitchDownload *download = &downloads[i];
            int64_t offset = download->offset;
            CURL *curl = curl_easy_init();
            if (!curl)
                goto cleanup;
            Transfer *transfer = &transfers[i];
            *transfer = (Transfer){.curl = curl, .offset = offset, .remaining = download->limit - offset};
            transfer->file = fopen(download->path, offset ? "ab" : "wb");
            if (!transfer->file) {
                message = "Could not open the download on the SD card.";
                goto cleanup;
            }
            curl_easy_setopt(curl, CURLOPT_URL, download->url);
            curl_easy_setopt(curl, CURLOPT_PROTOCOLS, (long)CURLPROTO_HTTPS);
            curl_easy_setopt(curl, CURLOPT_SSL_VERIFYPEER, 1L);
            curl_easy_setopt(curl, CURLOPT_SSL_VERIFYHOST, 2L);
            curl_easy_setopt(curl, CURLOPT_USERAGENT, "EushullyHub/1.0 (Android)");
            curl_easy_setopt(curl, CURLOPT_CONNECTTIMEOUT, 12L);
            curl_easy_setopt(curl, CURLOPT_LOW_SPEED_LIMIT, 1L);
            curl_easy_setopt(curl, CURLOPT_LOW_SPEED_TIME, 20L);
            curl_easy_setopt(curl, CURLOPT_NOSIGNAL, 1L);
            curl_easy_setopt(curl, CURLOPT_RESUME_FROM_LARGE, (curl_off_t)offset);
            curl_easy_setopt(curl, CURLOPT_WRITEFUNCTION, receive);
            curl_easy_setopt(curl, CURLOPT_WRITEDATA, transfer);
            curl_easy_setopt(curl, CURLOPT_PRIVATE, (char *)transfer);
            if (curl_multi_add_handle(multi, curl) != CURLM_OK)
                goto cleanup;
            ++added;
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
                int closed = fclose(transfer->file);
                transfer->file = NULL;
                if (!closed && transfer->offset && (status == 200 || status == 416 || code == CURLE_RANGE_ERROR))
                    downloads[transfer - transfers].retry = 1;
                else if (code != CURLE_OK || closed || status != (transfer->offset ? 206 : 200)) {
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
            if (i < added)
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
    unsigned char buffer[32768], hash[32];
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

int switch_fetch_release(const char *url, char *data, int cap, int *length, SwitchProgress update)
{
    static const char prefix[] = "https://api.github.com/repos/TomorrowX6/EushullyHub/";
    *length = 0;
    if (strncmp(url, prefix, sizeof(prefix) - 1) || cap <= 0 || !update)
        return -1;
    if (update(0, 0))
        return -2;
    if (R_FAILED(socketInitializeDefault()))
        return -1;
    long status = -1;
    if (curl_global_init(CURL_GLOBAL_DEFAULT) == CURLE_OK) {
        CURL *curl = curl_easy_init();
        if (curl) {
            ReleaseResponse response = {data, 0, (size_t)cap, update};
            curl_easy_setopt(curl, CURLOPT_URL, url);
            curl_easy_setopt(curl, CURLOPT_PROTOCOLS, (long)CURLPROTO_HTTPS);
            curl_easy_setopt(curl, CURLOPT_SSL_VERIFYPEER, 1L);
            curl_easy_setopt(curl, CURLOPT_SSL_VERIFYHOST, 2L);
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
            } else if (code == CURLE_ABORTED_BY_CALLBACK)
                status = -2;
            curl_easy_cleanup(curl);
        }
        curl_global_cleanup();
    }
    socketExit();
    return (int)status;
}
