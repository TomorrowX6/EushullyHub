#include "switch_host.h"

#include <curl/curl.h>
#include <stdio.h>
#include <string.h>
#include <switch.h>

typedef struct {
    CURL *curl;
    FILE *file;
    int64_t offset, remaining, base, total;
    SwitchProgress progress;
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
    return written;
}

static int progress(void *context, curl_off_t total, curl_off_t done, curl_off_t utotal, curl_off_t udone)
{
    (void)total;
    (void)utotal;
    (void)udone;
    Transfer *transfer = context;
    int percent = transfer->total > 0
        ? (int)(100 * (transfer->base + transfer->offset + done) / transfer->total) : 0;
    return transfer->progress(transfer->total ? 1 : 0, percent > 100 ? 100 : percent);
}

int switch_http_fetch(const char *url, const char *path, int64_t offset, int64_t limit, int64_t base,
                      int64_t total, SwitchProgress update, char *error, int cap)
{
    if (strncmp(url, "https://eushully.000.moe/", 25) || !update || offset < 0 || limit < offset) {
        snprintf(error, cap, "Invalid download request.");
        return -1;
    }
    if (update(total ? 1 : 0, 0))
        return -2;
    if (R_FAILED(socketInitializeDefault())) {
        snprintf(error, cap, "Switch network service could not start.");
        return -1;
    }
    int result = -1;
    if (curl_global_init(CURL_GLOBAL_DEFAULT) == CURLE_OK) {
        CURL *curl = curl_easy_init();
        FILE *file = curl ? fopen(path, offset ? "ab" : "wb") : NULL;
        if (file) {
            Transfer transfer = {curl, file, offset, limit - offset, base, total, update};
            curl_easy_setopt(curl, CURLOPT_URL, url);
            curl_easy_setopt(curl, CURLOPT_PROTOCOLS, (long)CURLPROTO_HTTPS);
            curl_easy_setopt(curl, CURLOPT_SSL_VERIFYPEER, 1L);
            curl_easy_setopt(curl, CURLOPT_SSL_VERIFYHOST, 2L);
            curl_easy_setopt(curl, CURLOPT_USERAGENT, "EushullyHub/1.0 (Android)");
            curl_easy_setopt(curl, CURLOPT_CONNECTTIMEOUT, 12L);
            curl_easy_setopt(curl, CURLOPT_LOW_SPEED_LIMIT, 1L);
            curl_easy_setopt(curl, CURLOPT_LOW_SPEED_TIME, 20L);
            curl_easy_setopt(curl, CURLOPT_NOSIGNAL, 1L);
            curl_easy_setopt(curl, CURLOPT_RESUME_FROM_LARGE, (curl_off_t)offset);
            curl_easy_setopt(curl, CURLOPT_NOPROGRESS, 0L);
            curl_easy_setopt(curl, CURLOPT_XFERINFOFUNCTION, progress);
            curl_easy_setopt(curl, CURLOPT_XFERINFODATA, &transfer);
            curl_easy_setopt(curl, CURLOPT_WRITEFUNCTION, receive);
            curl_easy_setopt(curl, CURLOPT_WRITEDATA, &transfer);
            CURLcode code = curl_easy_perform(curl);
            long status = 0;
            curl_easy_getinfo(curl, CURLINFO_RESPONSE_CODE, &status);
            int closed = fclose(file);
            if (code == CURLE_ABORTED_BY_CALLBACK)
                result = -2;
            else if (offset && (status == 200 || status == 416 || code == CURLE_RANGE_ERROR))
                result = -3;
            else if (code == CURLE_OK && !closed && status == (offset ? 206 : 200))
                result = 0;
            else {
                fprintf(stderr, "HTTPS request failed (HTTP %ld): %s\n", status, curl_easy_strerror(code));
                snprintf(error, cap, "HTTPS request failed.");
            }
        } else {
            snprintf(error, cap, "Could not open the download on the SD card.");
        }
        if (curl)
            curl_easy_cleanup(curl);
        curl_global_cleanup();
    } else {
        snprintf(error, cap, "Could not initialize HTTPS.");
    }
    socketExit();
    return result;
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
